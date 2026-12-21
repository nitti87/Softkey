using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;

static class StartupLauncher
{
    public static int Run()
    {
        using var identity = WindowsIdentity.GetCurrent();
        if (identity.IsSystem || !string.Equals(DesktopContext.CurrentName, "Default", StringComparison.OrdinalIgnoreCase)) return 2;
        string sid = identity.User.Value;
        using (var instance = new SingleInstance(LaunchMutex(sid)))
        {
            if (!instance.IsOwner) return 0;
            try { if (LaunchAtSignIn(identity) == 0) return 0; }
            catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex))
            {
                LogonDiagnostics.Record("desktop-autostart-failed");
            }
        }
        // Release the launch mutex before displaying anything. The main process and its
        // watcher must remain free to recover while the user is choosing a keyboard.
        return OfferReserveKeyboard(sid);
    }

    internal static bool NeedsReserve(bool enabled, bool unlocked, bool ready, bool updating)
        => enabled && unlocked && !ready && !updating;

    static int OfferReserveKeyboard(string sid)
    {
        using var store = new WindowsStartupStore(sid);
        var installation = StartupInstallation.Current(store);
        installation.Validate(login: false, automatic: false);
        var tasks = new WindowsStartupTasks(sid);
        bool Enabled() => StartupTask.ReadDesktop(tasks.Read(), installation, sid) is { } triggers
            && (triggers.Automatic || triggers.AfterUnlock);
        if (!Enabled() || DesktopReserve.TryStart(sid) || !Enabled()) return 0;
        return OfferEmergency(installation, sid) ? 0 : 1;
    }

    // The watcher, failed autostart and edge helper can all notice the same failure.
    // Only one owns the dialog. Never hold the desktop launch mutex while awaiting input.
    internal static bool OfferEmergency(StartupInstallation installation, string sid)
    {
        using var prompt = new SingleInstance(@"Local\SoftKey.Startup.Reserve.v1." + sid);
        if (!prompt.IsOwner) return true;
        string installLock = Path.Combine(installation.Root, ".install.lock");
        bool Needed() => NeedsReserve(!File.Exists(installLock), IsUnlockedDesktop(),
            DesktopStartupReady.IsSet(sid), SoftKeyUpdateInstaller.HasPendingRecovery());
        if (!Needed()) return DesktopStartupReady.IsSet(sid);
        var timing = new Settings();
        try
        {
            var profile = SoftKeyStorage.Default.Load("settings.json", new Settings());
            profile.Normalize();
            timing = profile;
        }
        catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex)) { }

        bool Retry(CancellationToken token)
        {
            bool Allowed() => !token.IsCancellationRequested && Needed();
            if (!Allowed()) return false;
            try
            {
                using var launch = new SingleInstance(LaunchMutex(sid), waitMilliseconds: 1500);
                if (!launch.IsOwner || !Allowed()) return false;
                // A manual retry must not replenish the automatic crash budget.
                string args = FormattableString.Invariant($"{DesktopCrashRecovery.RestartArgument} {DesktopCrashRecovery.MaxRestarts}");
                if (TryLaunchDesktop(installation, sid, Allowed, arguments: args, cancel: token)) return true;
            }
            catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex)) { }
            return Allowed() && DesktopReserve.TryStart(sid, token);
        }

        SoftKeyTheme.Apply(ThemeChoice.From(timing));
        var dialog = new DesktopRecoveryWindow(Needed, token => Task.Run(() => Retry(token), token),
            () => Needed() && DesktopCrashRecovery.OpenWindowsKeyboard(),
            () => Needed() && RequestComputerRestart(), timing.DwellMs, timing.JitterPx);
        if (Needed()) dialog.ShowDialog();
        // Keep the scheduled task eligible for retry if locking or an installation
        // interrupted the prompt. Respect a user who deliberately closed the dialog.
        return EmergencyHandled(dialog.OpenedWindowsKeyboard, DesktopStartupReady.IsSet(sid), Needed());
    }

    internal static bool EmergencyHandled(bool openedKeyboard, bool ready, bool stillNeeded)
        => openedKeyboard || ready || stillNeeded;

    // A nonzero timeout would implicitly force applications to close.
    internal static ProcessStartInfo RestartCommand() => new(Path.Combine(Environment.SystemDirectory, "shutdown.exe"))
    {
        UseShellExecute = false, CreateNoWindow = true, Arguments = "/r /t 0"
    };

    static bool RequestComputerRestart()
    {
        using var request = Process.Start(RestartCommand());
        return request != null && request.WaitForExit(3000) && request.ExitCode == 0;
    }

    static int LaunchAtSignIn(WindowsIdentity identity)
    {
        using var store = new WindowsStartupStore(identity.User.Value);
        var installation = StartupInstallation.Current(store);
        var configuration = new StartupConfiguration(store, installation, new WindowsStartupTasks(identity.User.Value), new WindowsStartupTasks(identity.User.Value, true));
        var brokerTask = new WindowsStartupTasks(identity.User.Value, true);
        var choices = configuration.Read();
        if (choices.Login && StartupTask.MatchesBroker(brokerTask.Read(), installation, identity.User.Value)) brokerTask.Run();
        var wait = Stopwatch.StartNew();
        long nextConfigurationCheck = 0, nextAttempt = 0, deadline = 10 * 60 * 1000;
        while (wait.ElapsedMilliseconds < deadline)
        {
            if (wait.ElapsedMilliseconds >= nextConfigurationCheck)
            {
                choices = configuration.Read();
                if (!choices.StartsOnDesktop) return 0;
                nextConfigurationCheck = wait.ElapsedMilliseconds + 1000;
            }
            if (wait.ElapsedMilliseconds >= nextAttempt && IsUnlockedDesktop())
            {
                // The broker and logon trigger can arrive together. The launch mutex remains held
                // until the app has initialized; its own mutex protects against manual starts too.
                // A fast unlock can arrive while the desktop app is still saving and closing.
                if (TryLaunchDesktop(installation, identity.User.Value, () => configuration.Read().StartsOnDesktop, choices.AfterUnlock ? 1000 : 0))
                {
                    if (choices.AfterUnlock) SoftKeyDriftStatus.RecordUnlockResult(ready: true);
                    LogonDiagnostics.Record("desktop-autostart-complete");
                    return 0;
                }
                // Windows can change the input desktop while the signed package is being verified.
                // Keep the task alive through that transition, then let Task Scheduler retry on failure.
                LogonDiagnostics.Record("desktop-autostart-retry");
                long now = wait.ElapsedMilliseconds;
                deadline = Math.Min(deadline, now + 15000);
                nextAttempt = now + 1000;
            }
            Thread.Sleep(100);
        }
        if (choices.AfterUnlock && IsUnlockedDesktop()) SoftKeyDriftStatus.RecordUnlockResult(ready: false);
        LogonDiagnostics.Record("desktop-autostart-timed-out");
        return 1;
    }

    internal static string LaunchMutex(string sid) => @"Local\SoftKey.Startup.Launch.v1." + sid;

    internal static bool IsUnlockedDesktop() => LockSession.IsLocked == false && DesktopContext.IsCurrentInputDesktop;

    internal static bool LaunchFromCorner(StartupInstallation installation, string sid, int retry, CancellationToken cancel)
    {
        using var launch = new SingleInstance(LaunchMutex(sid));
        if (!launch.IsOwner || cancel.IsCancellationRequested || !IsUnlockedDesktop()) return false;
        using (var keyboard = new SingleInstance())
            if (!keyboard.IsOwner) return true;
        installation.Validate(false, true);
        bool CanLaunch() => !cancel.IsCancellationRequested && IsUnlockedDesktop()
            && !DesktopStartupReady.IsSet(sid) && !DesktopStartupReady.IsSplashShown(sid)
            && !System.IO.File.Exists(System.IO.Path.Combine(installation.Root, ".install.lock"))
            && !SoftKeyUpdateInstaller.HasPendingRecovery();
        if (!CanLaunch()) return false;
        if (retry == 0) return LaunchFromExplorer(installation, EdgeLaunch.DesktopArgument);
        // Share the desktop recovery budget and the verified non-Explorer startup path.
        string arguments = FormattableString.Invariant($"{EdgeLaunch.DesktopArgument} {retry}");
        return LaunchWithoutExplorer(installation, arguments) || (CanLaunch() && LaunchFromExplorer(installation, arguments));
    }

    static bool TryLaunchDesktop(StartupInstallation installation, string sid, Func<bool> enabled, int waitMilliseconds = 0,
        string arguments = "", CancellationToken cancel = default)
    {
        bool existing;
        using (var running = new SingleInstance(waitMilliseconds: waitMilliseconds)) existing = !running.IsOwner;
        if (!existing)
        {
            installation.Validate(false, true);
            if (!enabled() || !IsUnlockedDesktop()
                || !(LaunchFromExplorer(installation, arguments)
                    || (arguments.Length > 0 && enabled() && LaunchWithoutExplorer(installation, arguments)))) return false;
        }
        var wait = Stopwatch.StartNew();
        while (!cancel.IsCancellationRequested && wait.ElapsedMilliseconds < 10000 && IsUnlockedDesktop())
        {
            if (DesktopStartupReady.IsSet(sid)) return true;
            if (existing)
            {
                using var running = new SingleInstance();
                if (running.IsOwner) return false;
            }
            Thread.Sleep(100);
        }
        return false;
    }

    internal static bool LaunchFromExplorer(StartupInstallation installation, string arguments)
    {
        // Keep the keyboard independent of the scheduled task's process lifetime.
        object windows = null, desktop = null, view = null, shell = null;
        try
        {
            windows = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39"), true));
            object location = 0, root = 0;
            desktop = ((dynamic)windows).FindWindowSW(ref location, ref root, 8, out int handle, 1); // SWC_DESKTOP, SWFO_NEEDDISPATCH
            if (desktop == null || handle == 0) return false;
            view = ((dynamic)desktop).Document;
            shell = ((dynamic)view).Application;
            ((dynamic)shell).ShellExecute(installation.MainExecutable, arguments, installation.Root, "open", 1);
            return true;
        }
        catch (COMException) { return false; }
        finally
        {
            foreach (var component in new[] { shell, view, desktop, windows })
                if (component != null) Marshal.ReleaseComObject(component);
        }
    }

    public static bool RestartCrashedDesktop(StartupInstallation installation, string sid, int attempt)
    {
        if (!IsUnlockedDesktop()) return false;
        // A preceding launch may still be waiting up to ten seconds for its ready signal.
        using var instance = new SingleInstance(LaunchMutex(sid), waitMilliseconds: 11_000);
        if (!instance.IsOwner || !IsUnlockedDesktop()) return false;
        string arguments = FormattableString.Invariant($"{DesktopCrashRecovery.RestartArgument} {attempt}");
        try { return TryLaunchDesktop(installation, sid, () => true, arguments: arguments); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException
            or System.IO.IOException or UnauthorizedAccessException or System.Security.Cryptography.CryptographicException)
        { return false; }
    }

    internal static bool LaunchWithoutExplorer(StartupInstallation installation, string arguments)
    {
        using var identity = WindowsIdentity.GetCurrent();
        if (identity.IsSystem || new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator)
            || !IsUnlockedDesktop()) return false;
        using var process = Process.Start(new ProcessStartInfo(installation.MainExecutable)
        {
            Arguments = arguments, WorkingDirectory = installation.Root, UseShellExecute = true
        });
        return process != null;
    }

    // Only the signed-in user's broker calls this after a reported secure-keyboard visit.
    public static bool RestoreAfterSecureDesktop(string sid)
    {
        if (!IsUnlockedDesktop()) return false;
        using var instance = new SingleInstance(LaunchMutex(sid));
        if (!instance.IsOwner) return false;
        using var store = new WindowsStartupStore(sid);
        var brokerTask = new WindowsStartupTasks(sid, true);
        string xml = brokerTask.Read(), root = StartupTask.InstallationRoot(xml);
        if (root == null) return false;
        var installation = StartupInstallation.Current(store, root);
        var configuration = new StartupConfiguration(store, installation, new WindowsStartupTasks(sid), brokerTask);
        if (!StartupTask.MatchesBroker(xml, installation, sid)) return false;
        return TryLaunchDesktop(installation, sid, () => configuration.Read().Login);
    }

    // Called only by the normal user's Default-desktop broker, never by the SYSTEM keyboard.
    public static bool Handoff(string sid)
    {
        var tasks = new WindowsStartupTasks(sid);
        string xml = tasks.Read(), root = StartupTask.InstallationRoot(xml);
        if (root == null) return true; // Automatic startup is disabled.
        using var store = new WindowsStartupStore(sid);
        var installation = StartupInstallation.Current(store, root);
        if (StartupTask.ReadDesktop(xml, installation, sid)?.Automatic != true) return true;
        installation.Validate(false, true);
        if (!IsUnlockedDesktop()) return false;
        using var process = Process.Start(new ProcessStartInfo(installation.HelperExecutable)
        { Arguments = "--launch", UseShellExecute = true, WorkingDirectory = installation.Root, WindowStyle = ProcessWindowStyle.Hidden });
        return process != null;
    }
}

sealed class StartupHandoff
{
    bool completed;
    bool observedLock;
    long nextAttempt;
    public bool ShouldAttempt(bool? locked, bool active, long now)
    {
        if (locked == true) observedLock = true;
        if (locked == false && !observedLock) completed = true;
        if (completed || locked != false || !active || now < nextAttempt) return false;
        nextAttempt = now + 5000;
        return true;
    }
    public void Complete() => completed = true;
}
