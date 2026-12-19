using System;
using System.Collections.Concurrent;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using Microsoft.Win32.SafeHandles;

enum UpdateStage { Download, Verification, Installation }
enum UpdateOutcome { Running, Succeeded, Failed, Cancelled, Interrupted }
enum UpdateRollback { None, Restored, Pending, Unknown }
enum DesktopRecoveryState { WaitingForDesktop = 1, Restarting, Restarted, Exhausted }

sealed record UpdateActivity(long BuildNumber, DateTimeOffset TimeUtc, UpdateStage Stage, UpdateOutcome Outcome,
    UpdateRollback Rollback = UpdateRollback.None);

static class SoftKeyDriftStatus
{
    const string ClientFile = "update-client-status.json";
    const string InstallerFile = "update-install-status.json";
    const string UnlockFile = "desktop-unlock-status.json";
    const string DesktopRecoveryFile = "desktop-recovery-status.json";
    static readonly ConcurrentDictionary<string, (long Length, DateTime LastWriteUtc, byte[] Hash)> FileHashCache = new(StringComparer.OrdinalIgnoreCase);
    static readonly ConcurrentDictionary<string, (long Length, DateTime LastWriteUtc, bool Valid)> SignatureCache = new(StringComparer.OrdinalIgnoreCase);
    static readonly JsonFileStorage UserStorage = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SoftKey"));

    sealed record LegacyError(long BuildNumber, DateTimeOffset TimeUtc, string Step);
    internal sealed record UnlockActivity(string LogonId, long LockTick, DateTimeOffset LockTimeUtc,
        DateTimeOffset? ConfirmedTimeUtc, DateTimeOffset? FailedTimeUtc = null);
    internal sealed record DesktopRecoveryActivity(DesktopRecoveryState State, DateTimeOffset TimeUtc, string LogonId);
    internal sealed record Item(string State, string Detail, bool Good = false, bool Warning = false);
    internal sealed record Snapshot(
        long InstalledBuild,
        UpdateActivity Update,
        Item Unlock,
        Item SignIn,
        Item AutoclickAndPrivilege = null,
        DateTimeOffset? CheckedAtUtc = null,
        Item EdgeLaunch = null,
        Item DesktopRecovery = null,
        Item SigningCertificate = null,
        Item ReserveCopy = null);

    internal static Item ReserveItem(DesktopReserveStore store)
    {
        if (!store.HasCatalog)
            return new("Saknas", "Installera om SoftKey för att skapa en separat reservkopia.", Warning: true);
        try
        {
            var catalog = store.Read();
            store.Verified(catalog.Current);
            if (!store.IsCurrent(catalog.Current))
                return new("Äldre version", "En äldre kopia finns men den kan inte reparera den här versionen.", Warning: true);
            if (store.Damaged(catalog.Current).Count != 0)
                return new("Avvikelse", "Reservkopian och de installerade programfilerna skiljer sig åt.", Warning: true);
            if (catalog.Previous == null) return new("Klar", "Den aktuella versionens reservkopia är kontrollerad.", Good: true);
            try { store.Verified(catalog.Previous); }
            catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex))
            {
                return new("En kopia klar", "Den aktuella kopian fungerar. Den äldre kunde inte verifieras.", Warning: true);
            }
            return new("Klar", "Både den aktuella och den föregående reservkopian är kontrollerade.", Good: true);
        }
        catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex))
        {
            return new("Ej verifierad", "Reservkopian kunde inte kontrolleras. Installera om SoftKey för att skapa en ny.", Warning: true);
        }
    }

    internal static void RecordDesktopRecovery(DesktopRecoveryState state) =>
        UserStorage.Save(DesktopRecoveryFile, new DesktopRecoveryActivity(state, DateTimeOffset.UtcNow, CurrentLogonId()));

    internal static Item DesktopRecoveryItem(DesktopRecoveryActivity activity) => activity?.State switch
    {
        DesktopRecoveryState.WaitingForDesktop => new("Väntar", "Återstarten fortsätter när skrivbordet är tillgängligt."),
        DesktopRecoveryState.Restarting => new("Startar om", "SoftKey försöker öppna tangentbordet igen."),
        DesktopRecoveryState.Restarted => new("Återstartad", "Tangentbordet svarade efter återstarten.", Good: true),
        DesktopRecoveryState.Exhausted => new("Avbruten", "Den senaste återstarten nådde gränsen för försök.", Warning: true),
        _ => null
    };

    internal sealed class UpdateAttempt : IProgress<SoftKeyUpdates.Progress>
    {
        readonly IProgress<SoftKeyUpdates.Progress> display;
        readonly bool persist;
        UpdateActivity activity;

        public UpdateAttempt(long build, IProgress<SoftKeyUpdates.Progress> display, bool persist)
        {
            this.display = display;
            this.persist = persist;
            activity = new(build, DateTimeOffset.UtcNow, UpdateStage.Download, UpdateOutcome.Running);
            Save();
        }

        void Save() { if (persist) UserStorage.Save(ClientFile, activity); }

        public void Report(SoftKeyUpdates.Progress value)
        {
            if (value.Stage is { } stage && stage > activity.Stage)
            {
                activity = activity with { Stage = stage };
                Save();
            }
            display?.Report(value);
        }

        public void Finish(UpdateOutcome outcome)
        {
            activity = activity with { Outcome = outcome };
            Save();
        }
    }

    internal static void RecordInstaller(string main, UpdateActivity activity)
    {
        try { SoftKeyUpdateRecovery.WriteDurably(Path.Combine(main, InstallerFile), JsonSerializer.SerializeToUtf8Bytes(activity), overwrite: true); }
        catch (Exception ex) when (IsReadError(ex) || ex is Win32Exception)
        {
            System.Diagnostics.Trace.WriteLine($"SoftKey driftstatus: {ex.GetType().Name}");
        }
    }

    internal static UpdateActivity ReadInstaller(string main) =>
        ReadReport<UpdateActivity>(main, InstallerFile, 2048);

    static T ReadReport<T>(string directory, string name, int maximum) where T : class
    {
        try
        {
            using var stream = File.OpenRead(Path.Combine(directory, name));
            return stream.Length <= maximum ? JsonSerializer.Deserialize<T>(stream) : null;
        }
        catch (Exception ex) when (IsReadError(ex) || ex is JsonException) { return null; }
    }

    internal static UpdateStage InstallerStage(string step) => step is "verify-archive" or "extract-and-verify"
        ? UpdateStage.Verification : UpdateStage.Installation;

    internal static UpdateActivity ResolveUpdate(long installedBuild, UpdateActivity client, UpdateActivity installer, bool pending)
    {
        var latest = installer != null && (client == null || installer.TimeUtc >= client.TimeUtc) ? installer : client;
        if (latest == null) return null;
        if (latest.Outcome == UpdateOutcome.Running)
        {
            bool committed = !pending && latest.BuildNumber > 0 && installedBuild == latest.BuildNumber
                && latest.Stage == UpdateStage.Installation;
            return latest with { Outcome = committed ? UpdateOutcome.Succeeded : UpdateOutcome.Interrupted,
                Rollback = pending ? UpdateRollback.Pending : UpdateRollback.None };
        }
        if (pending && latest.Rollback != UpdateRollback.Pending && latest.Stage == UpdateStage.Installation)
            return latest with { Rollback = UpdateRollback.Pending };
        return latest;
    }

    internal static Snapshot Read(Settings settings = null)
    {
        string main = AppContext.BaseDirectory;
        long build;
        try { build = SoftKeyUpdates.CurrentBuildNumber; }
        catch (Exception ex) when (IsReadError(ex)) { build = SoftKeyUpdates.BuildNumber; }
        var client = SoftKeyUpdates.CanInstall ? UserStorage.Load<UpdateActivity>(ClientFile, null) : null;
        var installer = ReadInstaller(main);
        var legacy = ReadReport<LegacyError>(main, "update-install-error.json", 32 * 1024);
        if (legacy != null && (installer == null || legacy.TimeUtc > installer.TimeUtc))
            installer = new(legacy.BuildNumber, legacy.TimeUtc, InstallerStage(legacy.Step), UpdateOutcome.Failed, UpdateRollback.Unknown);
        bool pending = SoftKeyUpdateRecovery.IsPending(main);
        var update = ResolveUpdate(build, client, installer, pending);

        var unknown = new Item("Okänd", "Windows kunde inte lämna någon status.", Warning: true);
        Item unlock = unknown, signIn = unknown;
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            string sid = identity.User.Value;
            using var store = new WindowsStartupStore(sid);
            var installation = StartupInstallation.Current(store, main);
            var tasks = new WindowsStartupTasks(sid);
            var broker = new WindowsStartupTasks(sid, true);
            try
            {
                var startup = new StartupConfiguration(store, installation, tasks, broker).Read();
                unlock = UnlockItem(startup.AfterUnlock, UserStorage.Load<UnlockActivity>(UnlockFile, null));
            }
            catch (Exception ex) when (IsReadError(ex) || ex is COMException or InvalidOperationException) { }
            try { signIn = SignInItem(installation, store); }
            catch (Exception ex) when (IsReadError(ex)) { }
        }
        catch (Exception ex) when (IsReadError(ex) || ex is COMException) { }
        var autoclick = AutoclickItem(settings, ReadProcessUIAccess(), SoftKeyUpdates.CanInstall);
        Item edgeLaunch = null;
        if (SoftKeyUpdates.CanInstall)
        {
            try
            {
                var health = global::EdgeLaunch.CheckHealth();
                edgeLaunch = EdgeLaunchItem(health.Enabled, health.Running, health.Settings);
            }
            catch (Exception ex) when (IsReadError(ex) || ex is COMException) { }
        }
        var activity = SoftKeyUpdates.CanInstall ? UserStorage.Load<DesktopRecoveryActivity>(DesktopRecoveryFile, null) : null;
        var recovery = activity?.State is DesktopRecoveryState.WaitingForDesktop or DesktopRecoveryState.Restarting
            && (activity.LogonId == null || activity.LogonId != CurrentLogonId()) ? null : DesktopRecoveryItem(activity);
        var reserve = SoftKeyUpdates.CanInstall && !pending && !File.Exists(Path.Combine(main, ".install.lock"))
            ? ReserveItem(new DesktopReserveStore(main, StartupTrust.ProtectedDirectory, path =>
            {
                if (!VerifyBinarySignature(path)) throw new InvalidDataException();
            })) : null;
        return new(build, update, unlock, signIn, autoclick, DateTimeOffset.UtcNow, edgeLaunch, recovery,
            SoftKeyUpdates.CanInstall ? SigningCertificateWarning() : null, reserve);
    }

    static Item SigningCertificateWarning()
    {
        try
        {
            using var certificate = SoftKeyUpdateArchive.LoadTrustedCertificate();
            return CertificateWarning(certificate.NotBefore, certificate.NotAfter, DateTimeOffset.UtcNow);
        }
        catch (Exception ex) when (IsReadError(ex) || ex is CryptographicException)
        {
            return new("Ej verifierat", "SoftKeys signeringscertifikat kunde inte läsas.", Warning: true);
        }
    }

    internal static Item CertificateWarning(DateTimeOffset start, DateTimeOffset end, DateTimeOffset now)
    {
        if (now < start) return new("Ej giltigt ännu", "Kontrollera datorns datum och tid.", Warning: true);
        if (now >= end) return new("Utgånget", "Signeringscertifikatet har löpt ut. Kontrollera uppdateringsvägen.", Warning: true);
        return (end - now).TotalDays <= 180
            ? new("Förnya", $"Förbered certifikatbytet före {end.ToLocalTime():yyyy-MM-dd}.", Warning: true)
            : null;
    }

    internal static Item EdgeLaunchItem(bool enabled, bool running, EdgeLaunchSettings settings = null)
    {
        if (!enabled) return new("Av", "Reservstart med mus är avstängd.");
        var safe = (settings ?? EdgeLaunchSettings.Default).Normalize();
        if (running) return new("Aktiv", $"Redo vid {PositionLabel(safe.Position)} ({safe.SizePercent} %) om SoftKey stängs.", Good: true);
        return new("Vilande", "Reservstart är aktiverad men bakgrundsprocessen svarar inte.", Warning: true);
    }

    static string PositionLabel(EdgeLaunchPosition position) => position switch
    {
        EdgeLaunchPosition.TopLeft => "övre vänstra hörnet",
        EdgeLaunchPosition.Top => "övre kanten",
        EdgeLaunchPosition.TopRight => "övre högra hörnet",
        EdgeLaunchPosition.Left => "vänstra kanten",
        EdgeLaunchPosition.Right => "högra kanten",
        EdgeLaunchPosition.BottomLeft => "nedre vänstra hörnet",
        EdgeLaunchPosition.Bottom => "nedre kanten",
        _ => "nedre högra hörnet"
    };

    internal static Item AutoclickItem(Settings settings, bool? uiAccess, bool installedPath)
    {
        string timing = settings != null
            ? $"{settings.DwellMs} ms · {settings.JitterPx} px · {(settings.MotionFilter == DwellMotionFilter.Off ? "Filter av" : "Filter på")}"
            : null;
        if (uiAccess == null)
            return new("Okänd", "Behörighetsläget kunde inte läsas.", Warning: true);
        if (uiAccess == false && installedPath)
            return new("Begränsad", "UIAccess saknas – kan inte styra administratörsfönster.", Warning: true);
        if (uiAccess == false)
            return new("Begränsad", timing != null ? $"Kör utan UIAccess · {timing}" : "Kör utan UIAccess.");
        if (settings is { AutoClick: false })
            return new("Autoklick av", $"UIAccess aktivt · {timing}");
        return new("Aktivt", timing != null ? $"UIAccess aktivt · {timing}" : "UIAccess aktivt.", Good: true);
    }

    internal static Item UpdateSummary(UpdateActivity update)
    {
        if (update == null) return new("Ingen historik", "Inget uppdateringsförsök har registrerats.");
        if (update.Outcome == UpdateOutcome.Succeeded) return new("Klar", $"SoftKey {update.BuildNumber} installerades.", Good: true);
        string detail = update.Rollback switch
        {
            UpdateRollback.Restored => "Föregående version återställd.",
            UpdateRollback.Pending => "Windows försöker återställa föregående version vid nästa omstart.",
            UpdateRollback.Unknown => "Det finns inga uppgifter om återställningen.",
            _ => update.Stage switch
            {
                UpdateStage.Download => "Uppdateringen stannade vid hämtningen.",
                UpdateStage.Verification => "Uppdateringen stannade vid verifieringen.",
                _ => "Uppdateringen stannade vid installationen."
            }
        };
        return new(UpdateStatusText(update.Outcome), detail, Warning: update.Outcome != UpdateOutcome.Cancelled);
    }

    internal static string UpdateStatusText(UpdateOutcome outcome) => outcome switch
    {
        UpdateOutcome.Failed => "Misslyckades",
        UpdateOutcome.Cancelled => "Avbröts",
        UpdateOutcome.Interrupted => "Avbruten",
        _ => "Pågår"
    };

    internal static Item UpdateStageItem(UpdateActivity update, UpdateStage stage)
    {
        if (stage < update.Stage || update.Outcome == UpdateOutcome.Succeeded) return new("Klar", "", Good: true);
        if (stage > update.Stage) return new("Ej startad", "");
        return new(UpdateStatusText(update.Outcome), "", Warning: update.Outcome != UpdateOutcome.Cancelled);
    }

    internal static Item UpdateRollbackItem(UpdateRollback rollback) => rollback switch
    {
        UpdateRollback.Restored => new("Klar", "", Good: true),
        UpdateRollback.Pending => new("Väntar", "", Warning: true),
        UpdateRollback.Unknown => new("Okänd", ""),
        _ => new("Behövdes ej", "")
    };

    internal static int WarningCount(Snapshot snapshot)
    {
        if (snapshot == null) return 0;
        int count = 0;
        if (UpdateSummary(snapshot.Update).Warning) count++;
        if (snapshot.Unlock?.Warning == true) count++;
        if (snapshot.SignIn?.Warning == true) count++;
        if (snapshot.AutoclickAndPrivilege?.Warning == true) count++;
        if (snapshot.EdgeLaunch?.Warning == true) count++;
        if (snapshot.DesktopRecovery?.Warning == true) count++;
        if (snapshot.ReserveCopy?.Warning == true) count++;
        if (snapshot.SigningCertificate?.Warning == true) count++;
        return count;
    }

    internal static bool HasWarning(Snapshot snapshot) => WarningCount(snapshot) > 0;

    internal static string CheckedTimeLabel(DateTimeOffset? checkedAtUtc)
    {
        if (checkedAtUtc is not { } time) return "nyss";
        var local = time.ToLocalTime();
        if (local.Date == DateTimeOffset.Now.Date)
            return $"idag {local.ToString("HH:mm", CultureInfo.GetCultureInfo("sv-SE"))}";
        return LocalTime(time);
    }

    internal static string FormatReport(Snapshot snapshot)
    {
        if (snapshot == null) return "";
        var sb = new StringBuilder();
        sb.AppendLine("SoftKey Driftstatus");
        sb.AppendLine($"Bygge: {(snapshot.InstalledBuild > 0 ? snapshot.InstalledBuild.ToString(CultureInfo.InvariantCulture) : "Saknas")}");
        sb.AppendLine($"Kontrollerad: {CheckedTimeLabel(snapshot.CheckedAtUtc)}");
        var update = UpdateSummary(snapshot.Update);
        sb.AppendLine($"Uppdatering: {update.State} – {update.Detail}");
        if (snapshot.Unlock != null)
            sb.AppendLine($"Start efter upplåsning: {snapshot.Unlock.State} – {snapshot.Unlock.Detail}");
        if (snapshot.SignIn != null)
            sb.AppendLine($"Inloggningskopian: {snapshot.SignIn.State} – {snapshot.SignIn.Detail}");
        if (snapshot.AutoclickAndPrivilege != null)
            sb.AppendLine($"Autoklick & behörighet: {snapshot.AutoclickAndPrivilege.State} – {snapshot.AutoclickAndPrivilege.Detail}");
        if (snapshot.EdgeLaunch != null)
            sb.AppendLine($"Reservstart med mus: {snapshot.EdgeLaunch.State} – {snapshot.EdgeLaunch.Detail}");
        if (snapshot.SigningCertificate != null)
            sb.AppendLine($"Signeringscertifikat: {snapshot.SigningCertificate.State} – {snapshot.SigningCertificate.Detail}");
        if (snapshot.ReserveCopy != null)
            sb.AppendLine($"Reservkopia av SoftKey: {snapshot.ReserveCopy.State} – {snapshot.ReserveCopy.Detail}");
        if (snapshot.DesktopRecovery != null)
            sb.AppendLine($"Återstart efter krasch: {snapshot.DesktopRecovery.State} – {snapshot.DesktopRecovery.Detail}");
        if (snapshot.Update != null)
        {
            sb.AppendLine();
            sb.AppendLine($"Senaste uppdatering: SoftKey {snapshot.Update.BuildNumber} ({LocalTime(snapshot.Update.TimeUtc)})");
            sb.AppendLine($"  Hämtning: {UpdateStageItem(snapshot.Update, UpdateStage.Download).State}");
            sb.AppendLine($"  Verifiering: {UpdateStageItem(snapshot.Update, UpdateStage.Verification).State}");
            sb.AppendLine($"  Installation: {UpdateStageItem(snapshot.Update, UpdateStage.Installation).State}");
            sb.AppendLine($"  Återställning: {UpdateRollbackItem(snapshot.Update.Rollback).State}");
        }
        return sb.ToString().TrimEnd();
    }

    static bool? ReadProcessUIAccess()
    {
        try
        {
            if (!OpenProcessToken(GetCurrentProcess(), 0x0008, out var token)) return null;
            using (token)
            {
                const int TokenUIAccess = 26;
                return GetTokenInformation(token, TokenUIAccess, out uint uiAccess, sizeof(uint), out _)
                    ? uiAccess != 0 : null;
            }
        }
        catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or Win32Exception)
        {
            return null;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct TokenGroupsHeader
    {
        public uint GroupCount;
        public IntPtr FirstSid;
        public uint FirstAttributes;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct TokenStatistics
    {
        public long TokenId;
        public long AuthenticationId;
        public long ExpirationTime;
        public int TokenType;
        public int ImpersonationLevel;
        public uint DynamicCharged;
        public uint DynamicAvailable;
        public uint GroupCount;
        public uint PrivilegeCount;
        public long ModifiedId;
    }

    [DllImport("kernel32.dll")]
    static extern IntPtr GetCurrentProcess();

    [DllImport("advapi32.dll", SetLastError = true)]
    static extern bool OpenProcessToken(IntPtr processHandle, uint desiredAccess, out SafeAccessTokenHandle tokenHandle);

    [DllImport("advapi32.dll", SetLastError = true)]
    static extern bool GetTokenInformation(SafeAccessTokenHandle tokenHandle, int tokenInformationClass,
        out uint tokenInformation, int tokenInformationLength, out int returnLength);

    [DllImport("advapi32.dll", SetLastError = true)]
    static extern bool GetTokenInformation(SafeAccessTokenHandle tokenHandle, int tokenInformationClass,
        IntPtr tokenInformation, int tokenInformationLength, out int returnLength);

    [DllImport("advapi32.dll", SetLastError = true)]
    static extern bool GetTokenInformation(SafeAccessTokenHandle tokenHandle, int tokenInformationClass,
        out TokenStatistics tokenInformation, int tokenInformationLength, out int returnLength);

    internal static Item UnlockItem(bool enabled, UnlockActivity activity)
    {
        if (!enabled) return new("Av", "Start efter upplåsning är avstängd.");
        if (activity?.FailedTimeUtc is { } failure && failure >= activity.LockTimeUtc && !(activity.ConfirmedTimeUtc >= failure))
            return new("Startfel", $"Senaste startförsöket tog för lång tid {LocalTime(failure)}.", Warning: true);
        if (activity?.ConfirmedTimeUtc is { } time && time >= activity.LockTimeUtc)
            return new("Fungerar", $"Senast bekräftad {LocalTime(time)}", Good: true);
        return new("Ej bekräftad", "SoftKey väntar på en bekräftad start efter upplåsning.");
    }

    static Item SignInItem(StartupInstallation installation, IStartupStore store)
    {
        var registered = LogonRegistration.ReadState();
        if (registered == null) return new("Okänd", "Inloggningsregistreringen kunde inte läsas.", Warning: true);
        if (registered == false) return new("Av", "SoftKey är inte registrerat för Windows-inloggningen.");
        var configured = store.Read(StartupHive.Machine, StartupConfiguration.AtPath, "StartExe")?.Value as string;
        if (!string.Equals(configured, installation.LogonExecutable, StringComparison.OrdinalIgnoreCase))
            return new("Kontrollera", "Windows pekar på en annan inloggningskopia.", Warning: true);
        var files = SoftKeyUpdateArchive.ExpectedFiles.Where(name => name.StartsWith("SoftKey.Logon.", StringComparison.Ordinal)
            || name.StartsWith("SoftKey.Locked.", StringComparison.Ordinal));
        bool separate = !string.Equals(Path.TrimEndingDirectorySeparator(installation.Root),
            Path.TrimEndingDirectorySeparator(installation.LogonDirectory), StringComparison.OrdinalIgnoreCase);
        foreach (string file in files)
        {
            string main = Path.Combine(installation.Root, file);
            string copy = Path.Combine(installation.LogonDirectory, file);
            if (!File.Exists(copy)) return new("Filer saknas", "Den registrerade inloggningskopian är ofullständig.", Warning: true);
            if (SoftKeyUpdates.CanInstall
                && (file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                && !VerifyBinarySignature(copy))
                return new("Ogiltig signatur", "Inloggningskopians signatur kunde inte verifieras.", Warning: true);
            if (!separate) continue;
            if (!File.Exists(main)) return new("Ej verifierad", "Motsvarande filer saknas i skrivbordsinstallationen.");
            if (!CachedFileHash(main).AsSpan().SequenceEqual(CachedFileHash(copy)))
                return new("Ur synk", "Programfilerna skiljer sig från skrivbordsinstallationen.", Warning: true);
        }
        return separate ? new("I synk", "Samma programfiler som SoftKey.", Good: true)
            : new("I synk", "Använder samma installation som SoftKey.", Good: true);
    }

    internal static byte[] CachedFileHash(string path)
    {
        var info = new FileInfo(path);
        long length = info.Length;
        var mtime = info.LastWriteTimeUtc;
        if (FileHashCache.TryGetValue(path, out var cached) && cached.Length == length && cached.LastWriteUtc == mtime)
            return cached.Hash;
        using var stream = File.OpenRead(path);
        var hash = SHA256.HashData(stream);
        if (FileHashCache.Count >= 128) FileHashCache.Clear();
        FileHashCache[path] = (length, mtime, hash);
        return hash;
    }

    internal static bool VerifyBinarySignature(string path)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists) return false;
            long length = info.Length;
            var mtime = info.LastWriteTimeUtc;
            if (SignatureCache.TryGetValue(path, out var cached) && cached.Length == length && cached.LastWriteUtc == mtime)
                return cached.Valid;
            bool valid;
            try
            {
                StartupTrust.Verify(path);
                valid = true;
            }
            catch (Exception ex) when (ex is InvalidOperationException or CryptographicException
                or IOException or UnauthorizedAccessException or SecurityException or Win32Exception)
            {
                valid = false;
            }
            if (SignatureCache.Count >= 128) SignatureCache.Clear();
            SignatureCache[path] = (length, mtime, valid);
            return valid;
        }
        catch (Exception ex) when (IsReadError(ex) || ex is Win32Exception)
        {
            return false;
        }
    }

    internal static void RecordLock() => RecordLock(UserStorage, SoftKeyUpdates.CanInstall);

    internal static void RecordLock(JsonFileStorage storage, bool enabled = true)
    {
        if (!enabled) return;
        string logonId = CurrentLogonId();
        if (logonId == null) return;
        var previous = storage.Load<UnlockActivity>(UnlockFile, null);
        storage.Save(UnlockFile, new UnlockActivity(logonId, Environment.TickCount64, DateTimeOffset.UtcNow, previous?.ConfirmedTimeUtc));
    }

    internal static void RecordUnlockResult(bool ready) => RecordUnlockResult(UserStorage, ready, SoftKeyUpdates.CanInstall);

    internal static void RecordUnlockResult(JsonFileStorage storage, bool ready, bool enabled = true)
    {
        if (!enabled) return;
        var activity = storage.Load<UnlockActivity>(UnlockFile, null);
        long now = Environment.TickCount64;
        var time = DateTimeOffset.UtcNow;
        if (activity != null && activity.LogonId == CurrentLogonId()
            && activity.LockTick >= 0 && activity.LockTick <= now && activity.LockTimeUtc >= time.AddMilliseconds(-now).AddSeconds(-5)
            && (activity.ConfirmedTimeUtc == null || activity.ConfirmedTimeUtc < activity.LockTimeUtc))
            storage.Save(UnlockFile, ready ? activity with { ConfirmedTimeUtc = time, FailedTimeUtc = null }
                : activity with { FailedTimeUtc = time });
    }

    internal static string LocalTime(DateTimeOffset time) =>
        time.ToLocalTime().ToString("d MMM HH:mm", CultureInfo.GetCultureInfo("sv-SE"));

    internal static string CurrentLogonId()
    {
        try
        {
            if (!OpenProcessToken(GetCurrentProcess(), 0x0008, out var token)) return null;
            using (token)
                return ReadTokenLogonSid(token) ?? ReadTokenAuthenticationId(token);
        }
        catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or Win32Exception or ArgumentException)
        {
            return null;
        }
    }

    static string ReadTokenLogonSid(SafeAccessTokenHandle token)
    {
        const int TokenLogonSid = 28;
        GetTokenInformation(token, TokenLogonSid, IntPtr.Zero, 0, out int size);
        if (size < Marshal.SizeOf<TokenGroupsHeader>()) return null;
        IntPtr buffer = Marshal.AllocHGlobal(size);
        try
        {
            if (!GetTokenInformation(token, TokenLogonSid, buffer, size, out _)) return null;
            var header = Marshal.PtrToStructure<TokenGroupsHeader>(buffer);
            return header.GroupCount > 0 && header.FirstSid != IntPtr.Zero
                ? new SecurityIdentifier(header.FirstSid).Value
                : null;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    static string ReadTokenAuthenticationId(SafeAccessTokenHandle token)
    {
        const int TokenStatisticsInfo = 10;
        if (!GetTokenInformation(token, TokenStatisticsInfo, out TokenStatistics stats, Marshal.SizeOf<TokenStatistics>(), out _)
            || stats.AuthenticationId == 0)
            return null;
        return FormattableString.Invariant($"LUID:{stats.AuthenticationId:X16}");
    }

    static bool IsReadError(Exception error) => error is IOException or UnauthorizedAccessException or SecurityException;
}
