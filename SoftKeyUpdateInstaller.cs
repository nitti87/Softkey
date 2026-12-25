using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

// Native C# elevated updater executed by signed SoftKey.Startup.exe without spawning PowerShell.
static class SoftKeyUpdateInstaller
{
    internal const string DarkArgument = "--dark";
    const string ThemePrefix = "--theme=";
    internal static string ThemeArgument(SignInThemeSettings value) =>
        ThemePrefix + unchecked((uint)value.Encode()).ToString(CultureInfo.InvariantCulture);
    public const string ApplyArgument = "--apply-update";
    public const string StagedArgument = "--apply-update-staged";
    internal const string RecoveryArgument = "--recover-update";

    const string RunnerPrefix = ".update-runner-";
    const string BackupDirectoryPrefix = SoftKeyUpdateRecovery.StagePrefix;
    const string PreviousBuildMarker = "previous-build";
    const string LoginBrokerPrefix = "SoftKey-LoginBroker-";
    const string AccessibilityPath = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Accessibility";
    const string CiPolicyPath = @"SYSTEM\CurrentControlSet\Control\CI\Policy";
    static readonly Regex CommitPattern = new("^[0-9a-f]{40}$", RegexOptions.Compiled);
    static readonly string[] RunnerFiles =
    {
        "SoftKey.Startup.exe", "SoftKey.Startup.dll", "SoftKey.Startup.deps.json", "SoftKey.Startup.runtimeconfig.json"
    };
    static readonly Guid FolderIdLocalAppData = new("F1B32785-6FBA-4FCF-9D55-7B8E7F157091");

    internal sealed record InstallRequest(long BuildNumber, string Commit, long InstalledBuild,
        int DesktopPid, long DesktopStartedTicks, double Left, double Top, double Width, string CacheDirectory, bool Dark,
        SignInThemeSettings? Theme = null);

    sealed record StagedFile(string Name, string NextPath, string DestinationPath, bool SignIn, string ExpectedHash);

    public static int StageAndLaunch(string[] args)
    {
        if (!IsAdministrator()) return 3;
        if (!TryParseRequest(args, hasCache: false, out var request)) return 2;

        string main = ExpectedMainDirectory();
        string current = Path.GetFullPath(AppContext.BaseDirectory).TrimEnd(Path.DirectorySeparatorChar);
        if (!string.Equals(current, main, StringComparison.OrdinalIgnoreCase)) return 3;

        StartupTrust.ProtectedDirectory(main);
        StartupTrust.Verify(Path.Combine(main, "SoftKey.Startup.exe"));
        StartupTrust.Verify(Path.Combine(main, "SoftKey.Startup.dll"));

        if (SoftKeyUpdateRecovery.IsPending(main)) return 4;

        string cacheDirectory = ResolveUserCacheDirectory(request.DesktopPid, request.DesktopStartedTicks, Path.Combine(main, "SoftKey.exe"));
        string runnerDir = Path.Combine(main, RunnerPrefix + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(runnerDir);
        try
        {
            foreach (string file in RunnerFiles)
            {
                string source = Path.Combine(main, file);
                AssertNotReparsePoint(source);
                string target = Path.Combine(runnerDir, file);
                File.Copy(source, target, overwrite: false);
                if (file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                    StartupTrust.Verify(target);
            }

            string stagedExe = Path.Combine(runnerDir, "SoftKey.Startup.exe");
            var start = new ProcessStartInfo(stagedExe)
            {
                UseShellExecute = false,
                WorkingDirectory = runnerDir
            };
            start.ArgumentList.Add(StagedArgument);
            start.ArgumentList.Add(request.BuildNumber.ToString(CultureInfo.InvariantCulture));
            start.ArgumentList.Add(request.Commit);
            start.ArgumentList.Add(request.InstalledBuild.ToString(CultureInfo.InvariantCulture));
            start.ArgumentList.Add(request.DesktopPid.ToString(CultureInfo.InvariantCulture));
            start.ArgumentList.Add(request.DesktopStartedTicks.ToString(CultureInfo.InvariantCulture));
            start.ArgumentList.Add(request.Left.ToString("R", CultureInfo.InvariantCulture));
            start.ArgumentList.Add(request.Top.ToString("R", CultureInfo.InvariantCulture));
            start.ArgumentList.Add(request.Width.ToString("R", CultureInfo.InvariantCulture));
            start.ArgumentList.Add(cacheDirectory);
            if (request.Theme is { } theme) start.ArgumentList.Add(ThemeArgument(theme));
            else if (request.Dark) start.ArgumentList.Add(DarkArgument);

            using var launched = Process.Start(start);
            return launched != null ? 0 : 1;
        }
        catch
        {
            TryDeleteDirectory(runnerDir, main);
            throw;
        }
    }

    internal static (Window Window, SoftKeyUpdateProgressView Progress) CreateProgressWindow(InstallRequest request)
    {
        // The elevated runner can belong to a different account. Only pass the palette choice,
        // and fall back cleanly to the default light palette if a theme cannot be applied.
        try
        {
            SoftKeyTheme.Apply(request.Theme is { } theme ? ThemeChoice.From(theme) : new ThemeChoice(request.Dark));
        }
        catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex))
        {
            Trace.TraceWarning("SoftKey updater fell back to the default theme ({0}).", ex.GetType().Name);
            SoftKeyTheme.Apply(false);
        }
        var progressView = new SoftKeyUpdateProgressView();
        progressView.Show(new SoftKeyUpdates.Progress(60, "Förbereder installationen", "Kontrollerar det signerade paketet."));
        double width = Math.Clamp(request.Width, 280, SoftKeySettingsDesign.Width);
        var body = new Border { Width = width, Child = progressView.Content, Padding = new Thickness(16) };
        var window = new Window
        {
            Title = "Uppdaterar SoftKey",
            Left = request.Left,
            Top = request.Top,
            Topmost = true
        };
        SoftKeyPopupDesign.ConfigureWindow(window);
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Content = SoftKeyPopupDesign.Frame(window.Title, body, null, null);
        return (window, progressView);
    }

    public static int RunStaged(string[] args)
    {
        if (!IsAdministrator()) return 3;
        if (!TryParseRequest(args, hasCache: true, out var request)) return 2;

        string main = ExpectedMainDirectory();
        string current = Path.GetFullPath(AppContext.BaseDirectory).TrimEnd(Path.DirectorySeparatorChar);
        if (!IsRunnerDirectory(main, current)) return 3;

        StartupTrust.ProtectedDirectory(main);

        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var (window, progressView) = CreateProgressWindow(request);

        bool allowClose = false;
        window.Closing += (_, e) => { if (!allowClose) e.Cancel = true; };

        void Report(double percent, string status, string detail)
        {
            if (window.Dispatcher.HasShutdownStarted) return;
            window.Dispatcher.BeginInvoke(new Action(() =>
                progressView.Show(new SoftKeyUpdates.Progress(percent, status, detail))));
        }

        int exitCode = 1;
        window.Loaded += (_, _) =>
        {
            _ = Task.Run(() =>
            {
                bool succeeded = false;
                string step = "init";
                bool restored = false;
                try
                {
                    ApplyUpdateCore(main, request, Report, s => step = s, () => restored = true);
                    TryDeleteFile(Path.Combine(main, "update-install-error.json"));
                    succeeded = true;
                    exitCode = 0;
                    SoftKeyDriftStatus.RecordInstaller(main, new(request.BuildNumber, DateTimeOffset.UtcNow,
                        UpdateStage.Installation, UpdateOutcome.Succeeded));
                    Report(100, "Installationen är klar", "Startar om SoftKey.");
                    Thread.Sleep(600);
                }
                catch (Exception ex)
                {
                    Trace.TraceWarning("SoftKey update installation failed at {0} ({1}).", step, ex.GetType().Name);
                    WriteInstallError(main, request.BuildNumber, step, ex);
                    bool pending = SoftKeyUpdateRecovery.IsPending(main);
                    var rollback = restored ? UpdateRollback.Restored : pending ? UpdateRollback.Pending : UpdateRollback.None;
                    SoftKeyDriftStatus.RecordInstaller(main, new(request.BuildNumber, DateTimeOffset.UtcNow,
                        SoftKeyDriftStatus.InstallerStage(step), UpdateOutcome.Failed, rollback));
                    Report(60, "Uppdateringen kunde inte slutföras", pending
                        ? "Tidigare version har ännu inte kunnat återställas. Starta om Windows för att försöka igen."
                        : "Startar den senast fungerande versionen av SoftKey.");
                    Thread.Sleep(3500);
                }
                finally
                {
                    if (!SoftKeyUpdateRecovery.IsPending(main)) RelaunchDesktop(main);
                    window.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        allowClose = true;
                        window.Close();
                        app.Shutdown(succeeded ? 0 : 1);
                    }));
                }
            });
        };

        window.Show();
        app.Run();
        return exitCode;
    }

    static void ApplyUpdateCore(string main, InstallRequest request, Action<double, string, string> report, Action<string> setStep,
        Action markRestored)
    {
        string programFiles = Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
        string logon = Path.Combine(programFiles, "SoftKey-Logon-Test");
        string desktopExe = Path.Combine(main, "SoftKey.exe");
        string installedVersionPath = Path.Combine(main, SoftKeyUpdateRecovery.VersionFile);

        setStep("verify-paths");
        AssertNotReparsePoint(programFiles);
        AssertNotReparsePoint(main);
        AssertNotReparsePoint(desktopExe);
        StartupTrust.Verify(desktopExe);

        setStep("verify-protection-before");
        int initialSac = ReadSmartAppControlState();
        AssertWindowsProtection(initialSac);

        Process oldDesktop = null;
        try
        {
            setStep("check-desktop-process");
            oldDesktop = TryOpenDesktopProcess(request.DesktopPid, request.DesktopStartedTicks, desktopExe);

            setStep("acquire-install-lock");
            using var installLock = AcquireInstallLock(main);
            using var configurationLock = AcquireStartupConfigurationLock();
            if (SoftKeyUpdateRecovery.IsPending(main))
                throw new InvalidOperationException("En tidigare uppdatering behöver återställas vid omstart.");
            setStep("read-logon-registration");
            var (logonEnabled, separateLogon) = ReadLogonRegistration(main, logon);
            if (separateLogon) StartupTrust.ProtectedDirectory(logon);
            string runner = Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
            CleanupOldRunners(main, runner);
            using var installerIdentity = WindowsIdentity.GetCurrent();
            string userSid = ResolveDesktopUserSid(oldDesktop) ?? installerIdentity.User.Value;
            using var cornerPause = EdgeLaunch.PauseForUpdate(userSid);

            string stage = Path.Combine(main, BackupDirectoryPrefix + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            string pausedBroker = null;
            EventWaitHandle brokerPause = null;
            bool brokerRestartRequested = false;
            bool completed = false;
            bool recoveryRegistered = false;
            SoftKeyUpdateRecovery.Journal journal = null;
            long installedBuild = request.InstalledBuild;

            try
            {
                setStep("verify-archive");
                string packageName = FormattableString.Invariant($"SoftKey-update-{request.BuildNumber}.zip");
                report(62, "Verifierar uppdateringen", packageName);

                if (File.Exists(installedVersionPath))
                {
                    AssertNotReparsePoint(installedVersionPath);
                    if (long.TryParse(File.ReadAllText(installedVersionPath).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out long diskBuild))
                        installedBuild = Math.Max(installedBuild, diskBuild);
                }

                string cacheDir = Path.GetFullPath(request.CacheDirectory);
                string sourcePackage = Path.Combine(cacheDir, packageName);
                AssertNotReparsePoint(Path.GetDirectoryName(cacheDir));
                AssertNotReparsePoint(cacheDir);
                AssertNotReparsePoint(sourcePackage);

                string stageArchive = Path.Combine(stage, "package.zip");
                using (var input = new FileStream(sourcePackage, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    if (input.Length < 1 || input.Length > 64L * 1024 * 1024)
                        throw new InvalidDataException("Uppdateringspaketets storlek är ogiltig.");
                    using var copy = new FileStream(stageArchive, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                    input.CopyTo(copy);
                }

                using var trustedCert = SoftKeyUpdateArchive.LoadTrustedCertificate();
                var manifest = SoftKeyUpdateArchive.ReadVerified(stageArchive, trustedCert, installedBuild);
                if (manifest.BuildNumber != request.BuildNumber || !string.Equals(manifest.Commit, request.Commit, StringComparison.Ordinal))
                    throw new InvalidOperationException("Det valda uppdateringspaketet har ändrats.");

                setStep("extract-and-verify");
                report(65, "Förbereder programfilerna", "Kontrollerar SoftKeys signerade programdelar.");
                var files = new List<StagedFile>();
                using (var archiveStream = new FileStream(stageArchive, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var zip = new ZipArchive(archiveStream, ZipArchiveMode.Read, leaveOpen: true))
                {
                    foreach (var record in manifest.Files)
                    {
                        bool isLogonComponent = record.Name.StartsWith("SoftKey.Logon.", StringComparison.Ordinal)
                            || record.Name.StartsWith("SoftKey.Locked.", StringComparison.Ordinal);
                        var targets = separateLogon && isLogonComponent ? new[] { main, logon } : new[] { main };
                        foreach (string targetDir in targets)
                        {
                            string destination = Path.Combine(targetDir, record.Name);
                            AssertNotReparsePoint(destination);
                            int index = files.Count;
                            string next = Path.Combine(stage, $"{index}-{record.Name}");
                            var entry = zip.GetEntry(record.Name) ?? throw new InvalidDataException("Saknad fil i paketet.");
                            using (var src = entry.Open())
                            using (var dst = new FileStream(next, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
                            {
                                src.CopyTo(dst);
                                dst.Flush(flushToDisk: true);
                            }

                            if (record.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                                || record.Name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                            {
                                StartupTrust.Verify(next);
                                StartupTrust.Verify(destination);
                            }
                            files.Add(new StagedFile(record.Name, next, destination, targetDir == logon, record.SHA256));
                        }
                    }
                }

                setStep("wait-desktop-exit");
                report(70, "Förbereder installationen", "Väntar på att SoftKey stängs.");
                if (oldDesktop != null && !oldDesktop.WaitForExit(20000))
                    throw new TimeoutException("Skrivbordstangentbordet hann inte stängas före uppdateringen.");

                setStep("stop-brokers");
                PauseRunningLoginBroker(main, ref pausedBroker);
                brokerPause = LockedDesktopBroker.PauseForUpdate(userSid, out bool activeBrokerPaused);
                if (pausedBroker == null && activeBrokerPaused)
                    pausedBroker = FindRegisteredLoginBroker(main, userSid);
                setStep("wait-processes");
                WaitForSoftKeyProcessesToExit(Environment.ProcessId, TimeSpan.FromSeconds(10));

                setStep("prepare-recovery");
                report(71, "Förbereder återställning", "Sparar den fungerande versionen innan programfilerna byts.");
                // An older updater may have installed a reserve-capable build without creating its first copy.
                try { DesktopReserve.SeedMissing(main); }
                catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex))
                {
                    LogonDiagnostics.Record("desktop-reserve-seed-failed");
                }
                journal = SoftKeyUpdateRecovery.Prepare(main, logon, stage, separateLogon,
                    files.Select(file => (file.Name, file.SignIn)), guardSignIn: logonEnabled);
                SoftKeyUpdateRecovery.RegisterTask(runner);
                recoveryRegistered = true;
                SoftKeyDriftStatus.RecordInstaller(main, new(request.BuildNumber, DateTimeOffset.UtcNow,
                    UpdateStage.Installation, UpdateOutcome.Running));
                SoftKeyUpdateRecovery.Begin(main, journal);
                SoftKeyUpdateRecovery.SetSignInReserve(main, logon, journal, active: true);

                for (int i = 0; i < files.Count; i++)
                {
                    var file = files[i];
                    setStep($"replace-{file.Name}");
                    report(72 + 21.0 * (i + 1) / files.Count, "Installerar programfiler", $"{file.Name}  ·  {i + 1} av {files.Count}");
                    ReplaceFileWithRetry(file.NextPath, file.DestinationPath, null);
                }

                setStep("verify-installed-files");
                report(94, "Kontrollerar installationen", "Verifierar programfilerna och provar programstarten.");
                foreach (var file in files)
                {
                    string actualHash = ComputeFileSha256(file.DestinationPath);
                    if (!string.Equals(actualHash, file.ExpectedHash, StringComparison.Ordinal))
                        throw new InvalidOperationException("En installerad uppdateringsfil har ändrats.");
                    if (file.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                        || file.Name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                    {
                        StartupTrust.Verify(file.DestinationPath);
                    }
                }

                setStep("probe-desktop");
                RunStartupProbe(desktopExe, new[] { "--verify-update-startup", manifest.BuildNumber.ToString(CultureInfo.InvariantCulture) }, expectedExitCode: 0);
                if (logonEnabled)
                {
                    string signInRoot = separateLogon ? logon : main;
                    setStep("probe-logon");
                    RunStartupProbe(Path.Combine(signInRoot, "SoftKey.Logon.exe"), new[] { "--verify-update-boundary" }, expectedExitCode: 2);
                    setStep("probe-locked");
                    RunStartupProbe(Path.Combine(signInRoot, "SoftKey.Locked.exe"), new[] { "--verify-uiaccess" }, expectedExitCode: 0);
                }

                setStep("verify-protection-after");
                AssertWindowsProtection(initialSac);
                SoftKeyUpdateRecovery.Commit(main, stage, manifest.BuildNumber, installedBuild, confirmStartup: () =>
                {
                    LockedDesktopBroker.ReleaseUpdatePause(ref brokerPause);
                    if (pausedBroker != null)
                    {
                        setStep("restart-lock-screen");
                        report(97, "Kontrollerar låsskärmsdelen", "Väntar på att SoftKeys bakgrundsprocess ska bli klar.");
                        brokerRestartRequested = true;
                        RestartLoginBroker(main, pausedBroker, confirmReady: true);
                    }
                    setStep("write-installed-build");
                }, finishSignIn: () => SoftKeyUpdateRecovery.SetSignInReserve(main, logon, journal, active: false));
                completed = true;
                // Only an explicit desktop snapshot may update the shared sign-in choice.
                // Legacy runners supplied only a light/dark flag. Keep their saved accent.
                if (logonEnabled && request.Theme is { } theme
                    && !theme.IsSyncedWith(SignInThemeSettings.ReadInstalled(),
                        SignInThemeSettings.ReadLiveDark(), SignInThemeSettings.ReadLiveAccent()))
                {
                    try
                    {
                        using var store = new WindowsStartupStore(userSid);
                        theme.WriteInstalled(store);
                    }
                    catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex))
                    {
                        Trace.TraceWarning("Sign-in theme sync pending ({0}).", ex.GetType().Name);
                    }
                }
                // A failed reserve refresh must not roll back an already committed update.
                try
                {
                    report(98, "Kontrollerar reservkopian", "Provar det felsäkra tangentbordet.");
                    DesktopReserve.PublishInstalled(main);
                }
                catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex))
                {
                    LogonDiagnostics.Record("desktop-reserve-publish-failed");
                }
                DeleteUnusedSignInReserve(stage);
                PruneCompletedBackups(main, stage, installedBuild, files.Count);
            }
            catch (Exception installError)
            {
                if (journal != null && SoftKeyUpdateRecovery.IsPending(main))
                {
                    report(85, "Återställer tidigare programfiler", "Uppdateringen kunde inte slutföras.");
                    try
                    {
                        if (brokerRestartRequested) WithLoginBroker(main, pausedBroker, StopLoginBroker);
                        SoftKeyUpdateRecovery.Restore(main, logon, journal);
                        markRestored();
                    }
                    catch (Exception recoveryError)
                    {
                        throw new AggregateException("Tidigare version kunde inte återställas. Windows försöker igen vid nästa start.",
                            installError, recoveryError);
                    }
                }
                throw;
            }
            finally
            {
                LockedDesktopBroker.ReleaseUpdatePause(ref brokerPause);
                if (!SoftKeyUpdateRecovery.IsPending(main))
                {
                    if (recoveryRegistered) SoftKeyUpdateRecovery.RemoveTask();
                    if (!completed) TryDeleteDirectory(stage, main);
                    if (!completed && pausedBroker != null)
                    {
                        try { RestartLoginBroker(main, pausedBroker, confirmReady: false); }
                        catch (Exception ex) { Trace.TraceWarning("SoftKey could not restart the lock-screen broker ({0}).", ex.GetType().Name); }
                    }
                }
            }
        }
        finally
        {
            oldDesktop?.Dispose();
        }
    }

    internal static int RecoverInterruptedUpdate()
    {
        string main = ExpectedMainDirectory();
        string runner = Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
        if (!IsAdministrator() || !IsRunnerDirectory(main, runner)) return 3;
        StartupTrust.ProtectedDirectory(main);
        StartupTrust.ProtectedDirectory(runner);
        StartupTrust.Verify(Path.Combine(runner, "SoftKey.Startup.exe"));
        StartupTrust.Verify(Path.Combine(runner, "SoftKey.Startup.dll"));
        using var installLock = AcquireInstallLock(main);
        using var configurationLock = AcquireStartupConfigurationLock();
        if (SoftKeyUpdateRecovery.IsPending(main))
        {
            long build = SoftKeyDriftStatus.ReadInstaller(main)?.BuildNumber ?? 0;
            try
            {
                var journal = SoftKeyUpdateRecovery.Read(main);
                string logon = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "SoftKey-Logon-Test");
                if (journal.SeparateSignIn) StartupTrust.ProtectedDirectory(logon);
                SoftKeyUpdateRecovery.Restore(main, logon, journal);
                SoftKeyDriftStatus.RecordInstaller(main, new(build, DateTimeOffset.UtcNow, UpdateStage.Installation,
                    UpdateOutcome.Interrupted, UpdateRollback.Restored));
                TryDeleteDirectory(SoftKeyUpdateRecovery.StagePath(main, journal), main);
            }
            catch (Exception ex)
            {
                WriteInstallError(main, 0, "recover-after-reboot", ex);
                SoftKeyDriftStatus.RecordInstaller(main, new(build, DateTimeOffset.UtcNow, UpdateStage.Installation,
                    UpdateOutcome.Interrupted, UpdateRollback.Pending));
                return 1;
            }
        }
        SoftKeyUpdateRecovery.RemoveTask();
        return 0;
    }

    internal static bool WaitForPendingRecovery()
    {
        var wait = Stopwatch.StartNew();
        while (HasPendingRecovery() && wait.Elapsed < TimeSpan.FromSeconds(15))
            Thread.Sleep(100);
        return !HasPendingRecovery();
    }

    internal static bool HasPendingRecovery() => KeyboardLayoutSettings.IsInstalled
        && SoftKeyUpdateRecovery.IsPending(ExpectedMainDirectory());

    internal static bool CanStartSignIn(string directory)
    {
        if (!HasPendingRecovery()) return true;
        string main = ExpectedMainDirectory();
        return CanUseRegisteredSignIn(main, directory, LogonRegistration.ReadExecutable());
    }

    internal static bool CanUseRegisteredSignIn(string main, string directory, string registeredExecutable) =>
        File.Exists(Path.Combine(main, SoftKeyUpdateRecovery.PendingFile))
        && !File.Exists(Path.Combine(main, SoftKeyUpdateRecovery.LegacyPendingFile))
        && string.Equals(Path.Combine(directory, "SoftKey.Logon.exe"), registeredExecutable, StringComparison.OrdinalIgnoreCase);

    internal static string PendingSignInDirectory()
    {
        try
        {
            string main = ExpectedMainDirectory();
            if (!File.Exists(Path.Combine(main, SoftKeyUpdateRecovery.PendingFile))) return null;
            string executable = LogonRegistration.ReadExecutable();
            if (string.IsNullOrEmpty(executable)) return null;
            var journal = SoftKeyUpdateRecovery.Read(main);
            string reserve = SoftKeyUpdateRecovery.SignInReserve(main, journal);
            return journal.GuardSignIn && CanUseRegisteredSignIn(main, reserve, executable) ? reserve : null;
        }
        catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex)) { return null; }
    }

    static SingleInstance AcquireStartupConfigurationLock()
    {
        var instance = new SingleInstance(@"Global\SoftKey.Startup.Configuration.v1", waitMilliseconds: 30000);
        if (instance.IsOwner) return instance;
        instance.Dispose();
        throw new TimeoutException("En ändring av SoftKeys startinställningar pågår.");
    }

    internal static FileStream AcquireInstallLock(string main) => new(Path.Combine(main, ".install.lock"),
        FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 4096, FileOptions.DeleteOnClose);

    static bool IsRunnerDirectory(string main, string path)
    {
        var dir = new DirectoryInfo(path);
        return dir.Exists && string.Equals(dir.Parent?.FullName, main, StringComparison.OrdinalIgnoreCase)
            && dir.Name.StartsWith(RunnerPrefix, StringComparison.Ordinal)
            && Guid.TryParseExact(dir.Name.AsSpan(RunnerPrefix.Length), "N", out _)
            && (dir.Attributes & FileAttributes.ReparsePoint) == 0;
    }

    internal static bool TryParseRequest(string[] args, bool hasCache, out InstallRequest request)
    {
        request = null;
        int count = hasCache ? 10 : 9;
        if ((args.Length != count && args.Length != count + 1)
            || args[0] != (hasCache ? StagedArgument : ApplyArgument)) return false;
        SignInThemeSettings? theme = null;
        bool dark = args.Length == count + 1 && args[^1] == DarkArgument;
        if (args.Length == count + 1 && !dark)
        {
            string flag = args[^1];
            if (flag == null || !flag.StartsWith(ThemePrefix, StringComparison.Ordinal))
                return false;
            var payload = flag.AsSpan(ThemePrefix.Length);
            if (uint.TryParse(payload, NumberStyles.None, CultureInfo.InvariantCulture, out uint encoded)
                && SignInThemeSettings.Decode(unchecked((int)encoded)) is { } parsed
                && flag == ThemeArgument(parsed))
            {
                theme = parsed;
                dark = parsed.Dark;
            }
            else if (int.TryParse(payload, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int signedEncoded)
                && SignInThemeSettings.Decode(signedEncoded) is { } legacyParsed
                && flag == ThemePrefix + signedEncoded.ToString(CultureInfo.InvariantCulture))
            {
                theme = legacyParsed;
                dark = legacyParsed.Dark;
            }
            else
            {
                // A malformed or future-version cosmetic theme flag must never block an update.
                Trace.TraceWarning("SoftKey updater ignored an unrecognized theme argument and used the default theme.");
                theme = null;
                dark = false;
            }
        }
        if (!long.TryParse(args[1], NumberStyles.None, CultureInfo.InvariantCulture, out long build) || build < 1
            || !CommitPattern.IsMatch(args[2])
            || !long.TryParse(args[3], NumberStyles.None, CultureInfo.InvariantCulture, out long installedBuild) || installedBuild < 0
            || !int.TryParse(args[4], NumberStyles.None, CultureInfo.InvariantCulture, out int desktopPid) || desktopPid <= 0
            || !long.TryParse(args[5], NumberStyles.None, CultureInfo.InvariantCulture, out long desktopStartedTicks) || desktopStartedTicks <= 0
            || !double.TryParse(args[6], NumberStyles.Float, CultureInfo.InvariantCulture, out double left) || double.IsNaN(left) || double.IsInfinity(left)
            || !double.TryParse(args[7], NumberStyles.Float, CultureInfo.InvariantCulture, out double top) || double.IsNaN(top) || double.IsInfinity(top)
            || !double.TryParse(args[8], NumberStyles.Float, CultureInfo.InvariantCulture, out double width) || double.IsNaN(width) || double.IsInfinity(width))
            return false;

        string cache = hasCache ? args[9] : null;
        if (hasCache && string.IsNullOrWhiteSpace(cache)) return false;
        request = new InstallRequest(build, args[2], installedBuild, desktopPid, desktopStartedTicks, left, top, width, cache, dark, theme);
        return true;
    }

    internal static string ExpectedMainDirectory() =>
        Path.GetFullPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "SoftKey-UIAccess-Test"))
            .TrimEnd(Path.DirectorySeparatorChar);

    internal static bool IsAdministrator()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return identity.IsSystem || new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    static void AssertNotReparsePoint(string path)
    {
        if (string.IsNullOrEmpty(path)) throw new InvalidOperationException("Ogiltig sökväg.");
        var attrs = File.GetAttributes(path);
        if ((attrs & FileAttributes.ReparsePoint) != 0)
            throw new InvalidOperationException("En installationssökväg får inte vara en länk.");
    }

    static int ReadSmartAppControlState()
    {
        using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var key = hklm.OpenSubKey(CiPolicyPath, writable: false);
        if (key?.GetValue("VerifiedAndReputablePolicyState") is int state && state is 0 or 1 or 2)
            return state;
        throw new InvalidOperationException("Smart App Control-läget kunde inte kontrolleras.");
    }

    static void AssertWindowsProtection(int expectedSac)
    {
        int currentSac = ReadSmartAppControlState();
        if (currentSac != expectedSac)
            throw new InvalidOperationException("Smart App Control-läget ändrades under uppdateringen.");

        Exception last = null;
        for (int attempt = 0; attempt < 2; attempt++)
        {
            object locator = null, service = null, results = null;
            try
            {
                locator = Activator.CreateInstance(Type.GetTypeFromProgID("WbemScripting.SWbemLocator", true));
                service = ((dynamic)locator).ConnectServer(".", @"root\Microsoft\Windows\Defender");
                results = ((dynamic)service).ExecQuery("SELECT AntivirusEnabled, RealTimeProtectionEnabled FROM MSFT_MpComputerStatus");
                bool verified = false;
                foreach (var item in (System.Collections.IEnumerable)results)
                {
                    try
                    {
                        bool av = Convert.ToBoolean(((dynamic)item).Properties_.Item("AntivirusEnabled").Value, CultureInfo.InvariantCulture);
                        bool rtp = Convert.ToBoolean(((dynamic)item).Properties_.Item("RealTimeProtectionEnabled").Value, CultureInfo.InvariantCulture);
                        if (!av || !rtp) throw new InvalidOperationException("Microsoft Defender antivirus eller realtidsskydd är inte aktivt.");
                        verified = true;
                    }
                    finally { if (Marshal.IsComObject(item)) Marshal.FinalReleaseComObject(item); }
                }
                if (!verified) throw new InvalidOperationException("Windows-skyddet kunde inte verifieras.");
                return;
            }
            catch (COMException ex) when (attempt == 0)
            {
                last = ex;
                Thread.Sleep(300);
            }
            finally
            {
                foreach (var com in new[] { results, service, locator })
                    if (com != null && Marshal.IsComObject(com)) Marshal.FinalReleaseComObject(com);
            }
        }
        throw last ?? new InvalidOperationException("Windows-skyddet kunde inte verifieras.");
    }

    static Process TryOpenDesktopProcess(int pid, long startedTicks, string expectedExe)
    {
        Process process;
        try { process = Process.GetProcessById(pid); }
        catch (ArgumentException) { return null; }
        try
        {
            if (process.HasExited) { process.Dispose(); return null; }
            if (!string.Equals(process.MainModule.FileName, expectedExe, StringComparison.OrdinalIgnoreCase)
                || process.StartTime.ToUniversalTime().Ticks != startedTicks)
            {
                process.Dispose();
                throw new InvalidOperationException("Skrivbordsprocessen ändrades innan uppdateringen kunde börja.");
            }
            return process;
        }
        catch (InvalidOperationException) when (process.HasExited)
        {
            process.Dispose();
            return null;
        }
    }

    static string ResolveUserCacheDirectory(int desktopPid, long startedTicks, string expectedExe)
    {
        try
        {
            using var desktop = TryOpenDesktopProcess(desktopPid, startedTicks, expectedExe);
            if (desktop != null && OpenProcessToken(desktop.Handle, 0x0008 | 0x0004, out var token))
            {
                using (token)
                {
                    if (SHGetKnownFolderPath(FolderIdLocalAppData, 0, token.DangerousGetHandle(), out IntPtr pathPtr) == 0 && pathPtr != IntPtr.Zero)
                    {
                        try
                        {
                            string localAppData = Marshal.PtrToStringUni(pathPtr);
                            if (!string.IsNullOrWhiteSpace(localAppData))
                                return Path.Combine(localAppData, "SoftKey", "Updates");
                        }
                        finally { Marshal.FreeCoTaskMem(pathPtr); }
                    }
                }
            }
        }
        catch { }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SoftKey", "Updates");
    }

    static string ResolveDesktopUserSid(Process desktop)
    {
        try
        {
            if (desktop == null || desktop.HasExited || !OpenProcessToken(desktop.Handle, 0x0008, out var token))
                return null;
            using (token)
            using (var identity = new WindowsIdentity(token.DangerousGetHandle()))
                return identity.User?.Value;
        }
        catch { return null; }
    }

    static (bool Enabled, bool Separate) ReadLogonRegistration(string main, string logon)
    {
        using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var acc = hklm.OpenSubKey(AccessibilityPath, writable: false);
        string config = acc?.GetValue("Configuration") as string ?? "";
        bool enabled = config.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Any(item => string.Equals(item.Trim(), "SoftKey_Logon_v1", StringComparison.OrdinalIgnoreCase));
        if (!enabled) return (false, false);

        using var at = hklm.OpenSubKey(AccessibilityPath + @"\ATs\SoftKey_Logon_v1", writable: false);
        string startExe = at?.GetValue("StartExe") as string ?? "";
        string mainLogon = Path.Combine(main, "SoftKey.Logon.exe");
        string separateLogon = Path.Combine(logon, "SoftKey.Logon.exe");
        if (string.Equals(startExe, mainLogon, StringComparison.OrdinalIgnoreCase)) return (true, false);
        if (string.Equals(startExe, separateLogon, StringComparison.OrdinalIgnoreCase)) return (true, true);
        throw new InvalidOperationException("Den registrerade inloggningsvägen känns inte igen.");
    }

    static void PauseRunningLoginBroker(string main, ref string paused)
    {
        string candidate = null;
        object service = null, folder = null, tasks = null;
        try
        {
            service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true));
            ((dynamic)service).Connect();
            folder = ((dynamic)service).GetFolder(@"\");
            tasks = ((dynamic)folder).GetTasks(0);
            foreach (var task in (System.Collections.IEnumerable)tasks)
            {
                try
                {
                    string name = (string)((dynamic)task).Name;
                    if (!name.StartsWith(LoginBrokerPrefix, StringComparison.OrdinalIgnoreCase)
                        || !LoginBrokerIsScheduled(task)) continue;
                    if (candidate != null)
                        throw new InvalidOperationException("Fler än en av SoftKeys låsskärmsuppgifter körs samtidigt.");
                    candidate = name;
                }
                finally { if (Marshal.IsComObject(task)) Marshal.FinalReleaseComObject(task); }
            }
        }
        finally
        {
            foreach (var com in new[] { tasks, folder, service })
                if (com != null && Marshal.IsComObject(com)) Marshal.FinalReleaseComObject(com);
        }
        if (candidate == null) return;
        paused = candidate;
        WithLoginBroker(main, candidate, StopLoginBroker);
    }

    static bool LoginBrokerIsScheduled(object task) => (int)((dynamic)task).State is 2 or 4; // Queued or running.

    static void StopLoginBroker(object task)
    {
        if (!LoginBrokerIsScheduled(task)) return;
        ((dynamic)task).Stop(0);
        var wait = Stopwatch.StartNew();
        while (LoginBrokerIsScheduled(task) && wait.Elapsed < TimeSpan.FromSeconds(5))
            Thread.Sleep(100);
        if (LoginBrokerIsScheduled(task))
            throw new TimeoutException("Windows kunde inte stoppa SoftKeys låsskärmsuppgift.");
    }

    static void RestartLoginBroker(string main, string name, bool confirmReady) => WithLoginBroker(main, name, task =>
    {
        if (!LoginBrokerIsScheduled(task))
        {
            object running = ((dynamic)task).Run(null);
            if (running != null && Marshal.IsComObject(running)) Marshal.FinalReleaseComObject(running);
        }
        if (!confirmReady) return;
        string sid = name[LoginBrokerPrefix.Length..];
        var wait = Stopwatch.StartNew();
        do
        {
            if ((int)((dynamic)task).State == 4 && DesktopStartupReady.IsSet(sid, loginBroker: true)) return;
            Thread.Sleep(100);
        } while (wait.Elapsed < TimeSpan.FromSeconds(10));
        throw new TimeoutException("SoftKeys låsskärmsdel bekräftade inte att den hade startat.");
    });

    static string FindRegisteredLoginBroker(string main, string sid)
    {
        if (string.IsNullOrEmpty(sid)) return null;
        string name = LoginBrokerPrefix + sid;
        try
        {
            WithLoginBroker(main, name, _ => { });
            return name;
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or FileNotFoundException or IdentityNotMappedException)
        {
            return null;
        }
    }

    static void WithLoginBroker(string main, string name, Action<object> action)
    {
        object service = null, folder = null, task = null;
        try
        {
            service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true));
            ((dynamic)service).Connect();
            folder = ((dynamic)service).GetFolder(@"\");
            task = ((dynamic)folder).GetTask(name);
            string sid = new SecurityIdentifier(name[LoginBrokerPrefix.Length..]).Value;
            string xml = ((dynamic)task).Xml;
            if (!StartupTask.MatchesBroker(xml, new StartupInstallation(main, main), sid))
                throw new InvalidOperationException("Den registrerade låsskärmsuppgiften matchar inte SoftKey.");
            action(task);
        }
        finally
        {
            foreach (var com in new[] { task, folder, service })
                if (com != null && Marshal.IsComObject(com)) Marshal.FinalReleaseComObject(com);
        }
    }

    static void WaitForSoftKeyProcessesToExit(int selfPid, TimeSpan timeout)
    {
        string[] names = { "SoftKey", "SoftKey.Startup", "SoftKey.Logon", "SoftKey.Locked" };
        var watch = Stopwatch.StartNew();
        while (true)
        {
            var remaining = new List<string>();
            foreach (string name in names)
            {
                bool active = false;
                foreach (var process in Process.GetProcessesByName(name))
                {
                    try
                    {
                        if (process.Id != selfPid && !process.HasExited) active = true;
                    }
                    catch (System.ComponentModel.Win32Exception)
                    {
                        // A running protected/UIAccess/SYSTEM SoftKey process may reject HasExited queries.
                        active = true;
                    }
                    catch (InvalidOperationException) { }
                    catch (ArgumentException) { }
                    finally { process.Dispose(); }
                }
                if (active) remaining.Add(name);
            }
            if (remaining.Count == 0) return;
            if (watch.Elapsed >= timeout)
                throw new TimeoutException(remaining.Count > 0
                    ? $"SoftKey är fortfarande aktivt ({string.Join(", ", remaining)}). Försök uppdatera igen."
                    : "SoftKey är fortfarande aktivt. Försök uppdatera igen.");
            Thread.Sleep(150);
        }
    }

    internal static void ReplaceFileWithRetry(string sourcePath, string destinationPath, string backupPath)
    {
        const int maxAttempts = 15;
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                File.Replace(sourcePath, destinationPath, backupPath);
                return;
            }
            catch (Exception ex) when (attempt + 1 < maxAttempts && (ex is IOException or UnauthorizedAccessException))
            {
                Thread.Sleep(Math.Min(250, 75 + attempt * 25));
            }
        }
    }

    internal static void RunStartupProbe(string executable, string[] arguments, int expectedExitCode)
    {
        // UseShellExecute = true uses ShellExecuteEx so Windows AppInfo grants uiAccess="true" tokens.
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = true,
            WindowStyle = ProcessWindowStyle.Hidden,
            WorkingDirectory = Path.GetDirectoryName(executable),
            Arguments = string.Join(" ", arguments)
        };
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Kunde inte starta kontrollprocessen.");
        if (!process.WaitForExit(12000))
        {
            try { process.Kill(); process.WaitForExit(); } catch { }
            throw new TimeoutException("Startkontrollen för den nya versionen avslutades inte i tid.");
        }
        if (process.ExitCode != expectedExitCode)
            throw new InvalidOperationException($"Startkontrollen misslyckades för {Path.GetFileName(executable)} (kod {process.ExitCode}, förväntade {expectedExitCode}).");
    }

    static void WriteInstallError(string main, long buildNumber, string step, Exception ex)
    {
        try
        {
            // Installer-only diagnostics: contains no typed text, personal words or credentials.
            string path = Path.Combine(main, "update-install-error.json");
            string json = JsonSerializer.Serialize(new
            {
                TimeUtc = DateTime.UtcNow.ToString("o"),
                BuildNumber = buildNumber,
                Step = step,
                Type = ex.GetType().Name,
                HResult = ex.HResult,
                Message = ex.Message
            });
            File.WriteAllText(path, json);
        }
        catch { }
    }

    static void TryDeleteFile(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch { }
    }

    static string ComputeFileSha256(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    static void RelaunchDesktop(string main)
    {
        try
        {
            if (Process.GetProcessesByName("SoftKey").Length > 0) return;
            var installation = new StartupInstallation(main, main);
            if (!StartupLauncher.LaunchFromExplorer(installation, ""))
            {
                Process.Start(new ProcessStartInfo(installation.MainExecutable)
                { UseShellExecute = true, WorkingDirectory = main });
            }
        }
        catch { }
    }

    internal static void CleanupOldRunners(string main, string current)
    {
        try
        {
            if (SoftKeyUpdateRecovery.IsPending(main)) return;
            string active = string.IsNullOrEmpty(current) ? null : Path.TrimEndingDirectorySeparator(current);
            foreach (string dir in Directory.EnumerateDirectories(main, RunnerPrefix + "*"))
                if (!string.Equals(Path.TrimEndingDirectorySeparator(dir), active, StringComparison.OrdinalIgnoreCase)
                    && IsRunnerDirectory(main, dir))
                    TryDeleteDirectory(dir, main);
        }
        catch { }
    }

    internal static void PruneCompletedBackups(string main, string retainedPath, long previousBuild, int expectedBackupCount)
    {
        try
        {
            var root = new DirectoryInfo(main);
            var retained = new DirectoryInfo(retainedPath);
            if (previousBuild < 0 || expectedBackupCount < SoftKeyUpdateArchive.ExpectedFiles.Length
                || (root.Attributes & FileAttributes.ReparsePoint) != 0
                || !IsBackupDirectory(retained, root)) return;

            var retainedFiles = retained.GetFileSystemInfos();
            if (!retainedFiles.All(IsKnownBackupFile) || !retainedFiles.Any(file => file.Name == "package.zip")
                || retainedFiles.Count(file => file.Extension == ".backup") != expectedBackupCount) return;

            string markerPath = Path.Combine(retained.FullName, PreviousBuildMarker);
            // A first installation may have had no version stamp for File.Replace to back up.
            if (!File.Exists(markerPath))
            {
                using var marker = new StreamWriter(new FileStream(markerPath, FileMode.CreateNew, FileAccess.Write, FileShare.None));
                marker.Write(previousBuild.ToString(CultureInfo.InvariantCulture));
            }
            if (!TryReadBackupVersion(new FileInfo(markerPath), out long retainedBuild) || retainedBuild != previousBuild) return;

            foreach (var backup in root.EnumerateDirectories(BackupDirectoryPrefix + "*"))
            {
                try
                {
                    if (!IsBackupDirectory(backup, root)
                        || string.Equals(backup.FullName, retained.FullName, StringComparison.OrdinalIgnoreCase)) continue;

                    var marker = new FileInfo(Path.Combine(backup.FullName, PreviousBuildMarker));
                    if (!TryReadBackupVersion(marker, out long oldBuild) || oldBuild >= previousBuild) continue;

                    // Completed stages are flat. Keep recovery folders, links and unfamiliar files.
                    DeleteUnusedSignInReserve(backup.FullName);
                    var entries = backup.GetFileSystemInfos();
                    if (!entries.All(IsKnownBackupFile)) continue;
                    foreach (var file in entries)
                        if (file.Name != PreviousBuildMarker) File.Delete(file.FullName);
                    // Leave the marker until the end so a locked file can be retried on the next update.
                    marker.Delete();
                    backup.Delete();
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning("SoftKey backup cleanup skipped ({0}).", ex.GetType().Name);
        }
    }

    static bool IsBackupDirectory(DirectoryInfo directory, DirectoryInfo root) =>
        directory.Exists && (directory.Attributes & FileAttributes.ReparsePoint) == 0
        && string.Equals(directory.Parent?.FullName, root.FullName.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase)
        && directory.Name.StartsWith(BackupDirectoryPrefix, StringComparison.Ordinal)
        && Guid.TryParseExact(directory.Name.AsSpan(BackupDirectoryPrefix.Length), "N", out _);

    static bool TryReadBackupVersion(FileInfo marker, out long build)
    {
        build = 0;
        return marker.Exists && (marker.Attributes & FileAttributes.ReparsePoint) == 0 && marker.Length <= 32
            && long.TryParse(File.ReadAllText(marker.FullName).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out build);
    }

    static bool IsKnownBackupFile(FileSystemInfo entry) =>
        entry is FileInfo && (entry.Attributes & FileAttributes.ReparsePoint) == 0
        && (entry.Name is "package.zip" or PreviousBuildMarker
            || (entry.Extension == ".backup"
                && int.TryParse(entry.Name.AsSpan(0, entry.Name.Length - entry.Extension.Length),
                    NumberStyles.None, CultureInfo.InvariantCulture, out _)));

    static void DeleteUnusedSignInReserve(string stage)
    {
        try
        {
            var reserve = new DirectoryInfo(Path.Combine(stage, SoftKeyUpdateRecovery.SignInReserveFolder));
            if (!reserve.Exists || (reserve.Attributes & FileAttributes.ReparsePoint) != 0) return;
            if (string.Equals(LogonRegistration.ReadExecutable(), Path.Combine(reserve.FullName, "SoftKey.Logon.exe"),
                StringComparison.OrdinalIgnoreCase)) return;
            var entries = reserve.GetFileSystemInfos();
            if (!entries.All(file => file is FileInfo && (file.Attributes & FileAttributes.ReparsePoint) == 0
                && (file.Name == SoftKeyUpdateRecovery.SignInSettingsFile
                    || (SoftKeyUpdateArchive.ExpectedFiles.Contains(file.Name) && SoftKeyUpdateRecovery.IsSignInFile(file.Name))))) return;
            foreach (var file in entries) file.Delete();
            reserve.Delete();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    static void TryDeleteDirectory(string path, string expectedParent)
    {
        try
        {
            if (!Directory.Exists(path)) return;
            var info = new DirectoryInfo(path);
            if (info.Parent != null
                && string.Equals(info.Parent.FullName.TrimEnd(Path.DirectorySeparatorChar), expectedParent.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase)
                && (info.Attributes & FileAttributes.ReparsePoint) == 0)
            {
                Directory.Delete(info.FullName, recursive: true);
            }
        }
        catch { }
    }

    [DllImport("advapi32.dll", SetLastError = true)]
    static extern bool OpenProcessToken(IntPtr process, uint access, out Microsoft.Win32.SafeHandles.SafeAccessTokenHandle token);

    [DllImport("shell32.dll")]
    static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid rfid, uint flags, IntPtr token, out IntPtr path);
}
