using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;

// Protected, restartable rollback for the desktop and the optional separate sign-in installation.
static class SoftKeyUpdateRecovery
{
    // Older signed sign-in copies only stop for the legacy journal. A reserve
    // must be able to run its complete previous payload during a v2 rollback.
    internal const string PendingFile = ".update-pending-v2.json";
    internal const string LegacyPendingFile = ".update-pending.json";
    internal const string SignInReserveFolder = "sign-in";
    internal const string SignInSettingsFile = "logon-settings.json";
    internal const string VersionFile = "installed-update-build.txt";
    internal const string StagePrefix = "update-";
    const string TaskName = "SoftKey-RecoverUpdate";
    const string SystemSid = "S-1-5-18";
    const string PreviousBuildFile = "previous-build";
    const int MaxJournalBytes = 16 * 1024;
    static readonly XNamespace TaskNamespace = "http://schemas.microsoft.com/windows/2004/02/mit/task";

    internal sealed record FileSnapshot(string Name, bool SignIn, string Hash);
    internal sealed record Journal(string StageId, bool SeparateSignIn, FileSnapshot[] Files, byte[] PreviousVersion,
        bool GuardSignIn = false);

    internal static bool IsPending(string main) => File.Exists(Path.Combine(main, PendingFile))
        || File.Exists(Path.Combine(main, LegacyPendingFile));

    internal static Journal Prepare(string main, string logon, string stage, bool separateSignIn,
        IEnumerable<(string Name, bool SignIn)> files, bool guardSignIn = false)
    {
        var journal = new Journal(Path.GetFileName(stage)[StagePrefix.Length..], separateSignIn,
            files.Select(file => new FileSnapshot(file.Name, file.SignIn, null)).ToArray(), ReadVersion(main), guardSignIn);
        Validate(journal, requireHashes: false);
        if (!string.Equals(StagePath(main, journal), stage, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Ogiltig mapp för uppdateringens återställningskopior.");

        string reserve = Path.Combine(stage, SignInReserveFolder);
        if (guardSignIn) Directory.CreateDirectory(reserve);
        for (int i = 0; i < journal.Files.Length; i++)
        {
            var file = journal.Files[i];
            string backup = BackupPath(stage, i);
            CopyDurably(Destination(main, logon, file), backup);
            journal.Files[i] = file with { Hash = Hash(backup) };
            if (guardSignIn && file.SignIn == separateSignIn && IsSignInFile(file.Name))
                CopyDurably(backup, Path.Combine(reserve, file.Name));
        }
        if (guardSignIn)
        {
            var settings = new FileInfo(Path.Combine(separateSignIn ? logon : main, SignInSettingsFile));
            if (settings.Exists && settings.Length <= 4096)
                CopyDurably(settings.FullName, Path.Combine(reserve, SignInSettingsFile));
        }
        return journal;
    }

    internal static bool IsSignInFile(string name) =>
        name.StartsWith("SoftKey.Logon.", StringComparison.Ordinal) || name.StartsWith("SoftKey.Locked.", StringComparison.Ordinal);

    internal static string SignInReserve(string main, Journal journal) => Path.Combine(StagePath(main, journal), SignInReserveFolder);

    internal static void SetSignInReserve(string main, string logon, Journal journal, bool active,
        Action<string, string> switchExecutable = null, Action<string> verifyDirectory = null)
    {
        if (!journal.GuardSignIn) return;
        Validate(journal, requireHashes: true);
        string reserve = SignInReserve(main, journal);
        if (active)
        {
            (verifyDirectory ?? StartupTrust.ProtectedDirectory)(reserve);
            foreach (var file in journal.Files.Where(file => file.SignIn == journal.SeparateSignIn && IsSignInFile(file.Name)))
                if (!string.Equals(Hash(Path.Combine(reserve, file.Name)), file.Hash, StringComparison.Ordinal))
                    throw new InvalidDataException("SoftKeys reserv för inloggning är skadad.");
        }
        string original = Path.Combine(journal.SeparateSignIn ? logon : main, "SoftKey.Logon.exe");
        string fallback = Path.Combine(reserve, "SoftKey.Logon.exe");
        (switchExecutable ?? LogonRegistration.SwitchUpdateExecutable)(active ? original : fallback, active ? fallback : original);
    }

    internal static void Begin(string main, Journal journal) =>
        WriteDurably(Path.Combine(main, PendingFile), JsonSerializer.SerializeToUtf8Bytes(journal));

    internal static Journal Read(string main)
    {
        string path = Path.Combine(main, PendingFile);
        if (!File.Exists(path)) path = Path.Combine(main, LegacyPendingFile);
        AssertOrdinaryFile(path);
        using var stream = File.OpenRead(path);
        if (stream.Length is < 1 or > MaxJournalBytes) throw new InvalidDataException("Ogiltig uppdateringsjournal.");
        var journal = JsonSerializer.Deserialize<Journal>(stream);
        Validate(journal, requireHashes: true);
        return journal;
    }

    internal static void Restore(string main, string logon, Journal journal, Action<bool> setSignInReserve = null)
    {
        Validate(journal, requireHashes: true);
        string stage = StagePath(main, journal);
        if ((File.GetAttributes(stage) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException("Uppdateringens återställningsmapp får inte vara en länk.");

        // Check the entire backup before modifying any installation files.
        for (int i = 0; i < journal.Files.Length; i++)
        {
            if (!string.Equals(Hash(BackupPath(stage, i)), journal.Files[i].Hash, StringComparison.Ordinal))
                throw new InvalidDataException("En återställningskopia för SoftKey är skadad.");
        }
        setSignInReserve ??= active =>
        {
            // If Windows already points away from the destination, verified backups can
            // repair the installation even if the temporary copy later became unreadable.
            if (active && journal.GuardSignIn && string.Equals(LogonRegistration.ReadExecutable(),
                Path.Combine(SignInReserve(main, journal), "SoftKey.Logon.exe"), StringComparison.OrdinalIgnoreCase)) return;
            SetSignInReserve(main, logon, journal, active);
        };
        setSignInReserve(true);
        for (int i = 0; i < journal.Files.Length; i++)
        {
            var file = journal.Files[i];
            string destination = Destination(main, logon, file);
            if (File.Exists(destination) && Hash(destination) == file.Hash) continue;
            ReplaceFromBackup(BackupPath(stage, i), destination);
        }

        string version = Path.Combine(main, VersionFile);
        if (journal.PreviousVersion == null) File.Delete(version);
        else WriteDurably(version, journal.PreviousVersion, overwrite: true);
        File.Delete(Path.Combine(stage, PreviousBuildFile));
        setSignInReserve(false);
        ClearJournal(main);
    }

    internal static void Commit(string main, string stage, long build, long previousBuild, Action confirmStartup = null,
        Action finishSignIn = null)
    {
        confirmStartup?.Invoke();
        WriteDurably(Path.Combine(main, VersionFile), Encoding.ASCII.GetBytes(build.ToString(CultureInfo.InvariantCulture)), overwrite: true);
        WriteDurably(Path.Combine(stage, PreviousBuildFile), Encoding.ASCII.GetBytes(previousBuild.ToString(CultureInfo.InvariantCulture)));
        finishSignIn?.Invoke();
        ClearJournal(main);
    }

    static void ClearJournal(string main)
    {
        File.Delete(Path.Combine(main, LegacyPendingFile));
        File.Delete(Path.Combine(main, PendingFile));
    }

    internal static string StagePath(string main, Journal journal) => Path.Combine(main, StagePrefix + journal.StageId);
    static string BackupPath(string stage, int index) => Path.Combine(stage, FormattableString.Invariant($"{index}.backup"));
    static string Destination(string main, string logon, FileSnapshot file) => Path.Combine(file.SignIn ? logon : main, file.Name);

    static void Validate(Journal journal, bool requireHashes)
    {
        var desktop = SoftKeyUpdateArchive.ExpectedFiles;
        var signIn = desktop.Where(IsSignInFile);
        var expected = desktop.Select(name => (name, false)).ToHashSet();
        if (journal?.SeparateSignIn == true) expected.UnionWith(signIn.Select(name => (name, true)));
        if (journal == null || !Guid.TryParseExact(journal.StageId, "N", out _)
            || journal.PreviousVersion?.Length > 64 || journal.Files?.Length != expected.Count
            || journal.Files.Any(file => file == null || !expected.Remove((file.Name, file.SignIn))
                || (requireHashes && (file.Hash?.Length != 64 || !file.Hash.All(Uri.IsHexDigit)))))
            throw new InvalidDataException("Ogiltiga uppgifter i uppdateringsjournalen.");
    }

    static byte[] ReadVersion(string main)
    {
        string path = Path.Combine(main, VersionFile);
        if (!File.Exists(path)) return null;
        AssertOrdinaryFile(path);
        using var stream = File.OpenRead(path);
        if (stream.Length > 64) throw new InvalidDataException("Ogiltig fil för installerat byggnummer.");
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    }

    static void AssertOrdinaryFile(string path)
    {
        if ((File.GetAttributes(path) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
            throw new InvalidDataException("En uppdateringsfil måste vara en vanlig fil.");
    }

    static string Hash(string path)
    {
        AssertOrdinaryFile(path);
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    static void CopyDurably(string from, string to)
    {
        AssertOrdinaryFile(from);
        using var input = File.OpenRead(from);
        using var output = new FileStream(to, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough);
        input.CopyTo(output);
        output.Flush(flushToDisk: true);
    }

    static void ReplaceFromBackup(string backup, string destination)
    {
        string temporary = destination + ".softkey-restore";
        File.Delete(temporary);
        try
        {
            CopyDurably(backup, temporary);
            if (File.Exists(destination)) SoftKeyUpdateInstaller.ReplaceFileWithRetry(temporary, destination, null);
            else MoveDurably(temporary, destination, overwrite: false);
        }
        finally { File.Delete(temporary); }
    }

    internal static void WriteDurably(string destination, byte[] bytes, bool overwrite = false)
    {
        string temporary = destination + ".new";
        File.Delete(temporary);
        using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
        {
            stream.Write(bytes);
            stream.Flush(flushToDisk: true);
        }
        MoveDurably(temporary, destination, overwrite);
    }

    static void MoveDurably(string source, string destination, bool overwrite)
    {
        const int ReplaceExisting = 1, WriteThrough = 8;
        if (!MoveFileEx(source, destination, WriteThrough | (overwrite ? ReplaceExisting : 0)))
            throw new IOException("Uppdateringens data kunde inte flyttas.", new System.ComponentModel.Win32Exception());
    }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool MoveFileEx(string existing, string destination, int flags);

    internal static string CreateTaskXml(string runner)
    {
        XElement E(string name, params object[] contents) => new(TaskNamespace + name, contents);
        return new XElement(TaskNamespace + "Task", new XAttribute("version", "1.2"),
            E("RegistrationInfo", E("Description", "Återställ SoftKeys senast fungerande version efter en avbruten uppdatering.")),
            E("Triggers", E("BootTrigger", E("Enabled", "true"))),
            E("Principals", E("Principal", new XAttribute("id", "Recovery"), E("UserId", SystemSid), E("RunLevel", "HighestAvailable"))),
            E("Settings", E("MultipleInstancesPolicy", "IgnoreNew"), E("DisallowStartIfOnBatteries", "false"),
                E("StopIfGoingOnBatteries", "false"), E("ExecutionTimeLimit", "PT5M"),
                E("RestartOnFailure", E("Interval", "PT1M"), E("Count", "3"))),
            E("Actions", new XAttribute("Context", "Recovery"), E("Exec",
                E("Command", Path.Combine(runner, "SoftKey.Startup.exe")), E("Arguments", SoftKeyUpdateInstaller.RecoveryArgument),
                E("WorkingDirectory", runner)))).ToString(SaveOptions.DisableFormatting);
    }

    internal static void RegisterTask(string runner) => WithTaskFolder(folder =>
        folder.RegisterTask(TaskName, CreateTaskXml(runner), 6, SystemSid, null, 5, "D:P(A;;GA;;;SY)(A;;GA;;;BA)"));

    internal static void RemoveTask()
    {
        try { WithTaskFolder(folder => { folder.DeleteTask(TaskName, 0); return null; }); }
        catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex))
        { System.Diagnostics.Trace.TraceWarning("SoftKey recovery task cleanup skipped (0x{0:X8}).", ex.HResult); }
    }

    static void WithTaskFolder(Func<dynamic, object> action)
    {
        object service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true));
        object folder = null, task = null;
        try
        {
            ((dynamic)service).Connect();
            folder = ((dynamic)service).GetFolder(@"\");
            task = action(folder);
        }
        finally
        {
            foreach (var component in new[] { task, folder, service })
                if (component != null) Marshal.FinalReleaseComObject(component);
        }
    }
}
