using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

static class DesktopCrashRecovery
{
    public const string RestartArgument = "--desktop-recovered";
    public const string WatchArgument = "--watch-desktop";
    internal const string GuardArgument = "--guard-desktop-watcher";
    internal const int MaxRestarts = 2;
    internal enum ExitAction { Close, Recover, Emergency }
    internal static ExitAction OnExit(uint code, bool safe) =>
        code == 0 ? ExitAction.Close : safe ? ExitAction.Emergency : ExitAction.Recover;
    const long StableRunMs = 60_000;
    const long RecoveryPromptIntervalMs = 60_000;
    const uint WaitTimeout = 258;
    const uint RestartUnresponsiveExitCode = 1;
    static string HeartbeatName(int processId, long creationTime)
        => FormattableString.Invariant($@"Local\SoftKey.DesktopHeartbeat.v1.{processId}.{creationTime}");

    internal static bool TryReadAttempt(string value, out int attempt) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out attempt) && attempt is >= 1 and <= MaxRestarts;

    internal static int? NextAttempt(uint exitCode, int attempted, long runMs, bool userRequested = false)
    {
        if (exitCode == 0) return null;
        if (runMs >= StableRunMs) attempted = 0;
        return NextStartupAttempt(attempted) ?? (userRequested ? MaxRestarts : null);
    }

    internal static int? NextStartupAttempt(int attempted)
    {
        return attempted < MaxRestarts ? attempted + 1 : null;
    }

    internal static string WatchMode(int attempted, bool safe) =>
        safe ? "safe" : attempted.ToString(CultureInfo.InvariantCulture);

    internal static bool TryWatchMode(string value, out int attempted, out bool safe)
    {
        attempted = 0;
        safe = value == "safe";
        return safe || value == "0" || TryReadAttempt(value, out attempted);
    }

    public static EventWaitHandle StartWatching(int attempted, bool safe = false)
    {
        if (!KeyboardLayoutSettings.IsInstalled) return null;
        using var current = Process.GetCurrentProcess();
        int processId = current.Id;
        long creationTime = current.StartTime.ToFileTimeUtc();
        EventWaitHandle heartbeat = null;
        try { heartbeat = new EventWaitHandle(false, EventResetMode.AutoReset, HeartbeatName(processId, creationTime)); }
        catch (Exception ex) when (ex is UnauthorizedAccessException or WaitHandleCannotBeOpenedException)
        { Trace.TraceWarning("SoftKey kunde inte skapa sin signal till kraschbevakaren ({0}).", ex.GetType().Name); }
        _ = Task.Run(() =>
        {
            try
            {
                string root = AppContext.BaseDirectory;
                var installation = new StartupInstallation(root, root);
                installation.Validate(login: false, automatic: false);
                var start = new ProcessStartInfo(installation.HelperExecutable)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = root
                };
                start.ArgumentList.Add(GuardArgument);
                start.ArgumentList.Add(processId.ToString(CultureInfo.InvariantCulture));
                start.ArgumentList.Add(creationTime.ToString(CultureInfo.InvariantCulture));
                start.ArgumentList.Add(WatchMode(attempted, safe));
                using var watcher = Process.Start(start);
            }
            catch (Exception ex) when (ex is Win32Exception or IOException or UnauthorizedAccessException
                or InvalidOperationException or SecurityException or CryptographicException)
            {
                Trace.TraceWarning("SoftKeys kraschövervakning kunde inte starta ({0}).", ex.GetType().Name);
            }
        });
        return heartbeat;
    }

    // Independent of the keyboard dispatcher. Never restart a desktop on a watcher's exit.
    // The watcher alone owns restart decisions, even when the keyboard exits during a retry.
    internal static int Guard(int processId, long creationTime, int attempted, bool safe = false)
    {
        using var identity = WindowsIdentity.GetCurrent();
        if (identity.IsSystem || DesktopContext.CurrentName != "Default") return 2;
        string sid = identity.User.Value;
        using var owner = new SingleInstance(FormattableString.Invariant(
            $@"Local\SoftKey.WatcherGuard.v1.{sid}.{processId}.{creationTime}"));
        if (!owner.IsOwner) return 0;
        string root = AppContext.BaseDirectory;
        var installation = new StartupInstallation(root, root);
        installation.Validate(login: false, automatic: true);
        using var current = Process.GetCurrentProcess();
        using var desktop = OpenObservedProcess(processId, creationTime, current.SessionId, sid, installation.MainExecutable);
        if (desktop == null) return 2;

        string installRoot = safe ? SoftKeyUpdateInstaller.ExpectedMainDirectory() : root;
        return SuperviseWatcher(() => WaitForSingleObject(desktop, 0) == WaitTimeout,
            () => File.Exists(Path.Combine(installRoot, ".install.lock")) || SoftKeyUpdateInstaller.HasPendingRecovery(),
            () =>
            {
                installation.Validate(false, false);
                var info = new ProcessStartInfo(installation.HelperExecutable)
                {
                    WorkingDirectory = root, UseShellExecute = false, CreateNoWindow = true,
                    Arguments = FormattableString.Invariant($"{WatchArgument} {processId} {creationTime} {WatchMode(attempted, safe)}")
                };
                using var watcher = Process.Start(info) ?? throw new InvalidOperationException();
                watcher.WaitForExit();
            }, Thread.Sleep) ? 0 : 1;
    }

    internal static bool SuperviseWatcher(Func<bool> alive, Func<bool> updating, Action run, Action<int> wait)
    {
        for (int attempt = 0; attempt <= MaxRestarts; attempt++)
        {
            if (attempt > 0) wait(attempt * 1000);
            if (!alive() || updating()) return true;
            try { run(); }
            catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex))
            {
                Trace.TraceWarning("SoftKey watcher failed ({0}).", ex.GetType().Name);
            }
            if (!alive()) return true;
        }
        return false;
    }

    public static int Watch(int processId, long creationTime, int attempted, bool safe = false)
    {
        using var identity = WindowsIdentity.GetCurrent();
        if (identity.IsSystem || DesktopContext.CurrentName != "Default") return 2;
        string sid = identity.User.Value;
        using var owner = new SingleInstance(FormattableString.Invariant($@"Local\SoftKey.DesktopRecovery.v1.{sid}.{processId}.{creationTime}"));
        if (!owner.IsOwner) return 0;
        string root = AppContext.BaseDirectory;
        var installation = new StartupInstallation(root, root);
        installation.Validate(login: false, automatic: true);
        using var process = Process.GetCurrentProcess();
        using var observed = OpenObservedProcess(processId, creationTime, process.SessionId, sid, installation.MainExecutable);
        if (observed == null) return 2;
        LogonDiagnostics.Record("desktop-recovery-watching");
        var run = Stopwatch.StartNew();
        var monitor = new DesktopHangMonitor();
        using var heartbeat = OpenHeartbeat(processId, creationTime);
        bool userRequested = false;
        if (heartbeat != null)
        {
            try { userRequested = WatchForUnresponsiveDesktop(observed, heartbeat, processId, creationTime, process.SessionId, sid, installation, attempted, run, monitor, safe); }
            catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex))
            { Trace.TraceWarning("SoftKeys reservdialog kunde inte visas ({0}).", ex.GetType().Name); }
        }
        if (WaitForExit(observed) is not uint exitCode) return 1;
        var action = OnExit(exitCode, safe);
        if (action == ExitAction.Close) return 0;
        if (action == ExitAction.Emergency)
        {
            // The original launcher may still be trying the next verified copy.
            // Never recurse into another automatic recovery cycle from safe mode.
            using (var launch = new SingleInstance(StartupLauncher.LaunchMutex(sid), waitMilliseconds: 30000))
            {
                if (DesktopStartupReady.IsSet(sid)) return 0;
            }
            string main = SoftKeyUpdateInstaller.ExpectedMainDirectory();
            LogonDiagnostics.Record("desktop-recovery-safe-failed");
            StartupLauncher.OfferEmergency(new StartupInstallation(main, main), sid);
            return 0;
        }
        if (NextAttempt(exitCode, attempted, monitor.ResponsiveLifetime(), userRequested) is not int next)
        {
            if (DesktopReserve.TryStart(sid))
            {
                LogonDiagnostics.Record("desktop-recovery-safe-mode");
                return 0;
            }
            SoftKeyDriftStatus.RecordDesktopRecovery(DesktopRecoveryState.Exhausted);
            LogonDiagnostics.Record("desktop-recovery-retry-limit");
            StartupLauncher.OfferEmergency(installation, sid);
            return 0;
        }
        bool restarted = RecoverWhenReady(StartupLauncher.IsUnlockedDesktop,
            () => StartupLauncher.RestartCrashedDesktop(installation, sid, next),
            SoftKeyDriftStatus.RecordDesktopRecovery);
        if (!restarted) restarted = DesktopReserve.TryStart(sid);
        LogonDiagnostics.Record(restarted ? "desktop-recovery-available" : "desktop-recovery-unavailable");
        if (!restarted) StartupLauncher.OfferEmergency(installation, sid);
        return restarted ? 0 : 1;
    }

    internal static bool RecoverWhenReady(Func<bool> ready, Func<bool> restart, Action<DesktopRecoveryState> publish,
        Action<int> sleep = null)
    {
        var pause = sleep ?? Thread.Sleep;
        DesktopRecoveryState? lastState = null;
        void SetState(DesktopRecoveryState state)
        {
            if (state == lastState) return;
            lastState = state;
            publish(state);
        }

        int failures = 0;
        while (failures < 3)
        {
            if (!ready())
            {
                SetState(DesktopRecoveryState.WaitingForDesktop);
                pause(1000);
                continue;
            }
            SetState(DesktopRecoveryState.Restarting);
            pause(failures == 0 ? 750 : 2000);
            if (!ready()) continue;
            if (restart())
            {
                SetState(DesktopRecoveryState.Restarted);
                return true;
            }
            if (ready()) failures++;
        }
        SetState(DesktopRecoveryState.Exhausted);
        return false;
    }

    static EventWaitHandle OpenHeartbeat(int processId, long creationTime)
    {
        try
        {
            return EventWaitHandleAcl.TryOpenExisting(HeartbeatName(processId, creationTime), EventWaitHandleRights.Synchronize,
                out var heartbeat) ? heartbeat : null;
        }
        catch (UnauthorizedAccessException) { return null; }
    }

    static bool WatchForUnresponsiveDesktop(SafeProcessHandle observed, EventWaitHandle heartbeat, int processId,
        long creationTime, int sessionId, string sid, StartupInstallation installation, int attempted, Stopwatch run, DesktopHangMonitor monitor, bool safe)
    {
        long nextOffer = 0;
        bool Unresponsive()
        {
            bool active = LockSession.IsLocked == false && DesktopContext.IsCurrentInputDesktop;
            bool hung = monitor.Observe(run.ElapsedMilliseconds, heartbeat.WaitOne(0), active);
            if (!hung) nextOffer = 0;
            return hung && WaitForSingleObject(observed, 0) == WaitTimeout;
        }

        bool ConfirmRestart()
        {
            if (!Unresponsive()) return false;
            using var restart = OpenObservedProcess(processId, creationTime, sessionId, sid, installation.MainExecutable, canTerminate: true);
            bool stopped = restart != null && Unresponsive() && TerminateProcess(restart, RestartUnresponsiveExitCode);
            LogonDiagnostics.Record(stopped ? "desktop-recovery-restart-confirmed" : "desktop-recovery-restart-failed");
            return stopped;
        }

        while (WaitForSingleObject(observed, 1000) == WaitTimeout)
        {
            if (!Unresponsive() || run.ElapsedMilliseconds < nextOffer) continue;
            LogonDiagnostics.Record("desktop-recovery-unresponsive");
            var timing = SoftKeyStorage.Default.Load("settings.json", new Settings());
            timing.Normalize();
            if (!safe) SoftKeyTheme.Apply(ThemeChoice.From(timing));
            bool limitReached = safe || !NextAttempt(RestartUnresponsiveExitCode, attempted, monitor.ResponsiveLifetime()).HasValue;
            var dialog = new DesktopRecoveryWindow(Unresponsive, ConfirmRestart, timing.DwellMs, timing.JitterPx,
                limitReached ? OpenWindowsKeyboard : null, safe);
            if (dialog.ShowDialog() == true) return true;
            if (Unresponsive())
                nextOffer = dialog.OpenedWindowsKeyboard ? long.MaxValue : run.ElapsedMilliseconds + RecoveryPromptIntervalMs;
        }
        return false;
    }

    internal static bool OpenWindowsKeyboard()
    {
        if (!StartupLauncher.IsUnlockedDesktop()) return false;
        try
        {
            string path = Path.Combine(Environment.SystemDirectory, "osk.exe");
            using var keyboard = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            return true;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            LogonDiagnostics.Record("desktop-recovery-windows-keyboard-failed");
            return false;
        }
    }

    internal static SafeProcessHandle OpenObservedProcess(int pid, long creationTime, int sessionId, string sid, string expectedPath,
        bool canTerminate = false)
    {
        const uint Synchronize = 0x100000, QueryLimitedInformation = 0x1000, TokenQuery = 8, ProcessTerminate = 1;
        uint access = Synchronize | QueryLimitedInformation;
        if (canTerminate) access |= ProcessTerminate;
        var handle = OpenProcess(access, false, pid);
        var image = new StringBuilder(32_768);
        uint length = (uint)image.Capacity;
        if (!handle.IsInvalid && GetProcessTimes(handle, out long created, out _, out _, out _) && created == creationTime
            && ProcessIdToSessionId(pid, out int session) && session == sessionId
            && QueryFullProcessImageName(handle, 0, image, ref length)
            && string.Equals(image.ToString(), expectedPath, StringComparison.OrdinalIgnoreCase)
            && OpenProcessToken(handle, TokenQuery, out var token))
        {
            using (token)
            using (var identity = new WindowsIdentity(token.DangerousGetHandle()))
                if (identity.User.Value == sid) return handle;
        }
        handle.Dispose();
        return null;
    }

    internal static uint? WaitForExit(SafeProcessHandle handle) =>
        WaitForSingleObject(handle, uint.MaxValue) == 0 && GetExitCodeProcess(handle, out uint exitCode) ? exitCode : null;

    [DllImport("kernel32.dll")] static extern SafeProcessHandle OpenProcess(uint access, bool inherit, int processId);
    [DllImport("kernel32.dll")] static extern bool GetProcessTimes(SafeProcessHandle process, out long created, out long exited, out long kernel, out long user);
    [DllImport("kernel32.dll")] static extern bool ProcessIdToSessionId(int process, out int session);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern bool QueryFullProcessImageName(SafeProcessHandle process, uint flags, StringBuilder image, ref uint length);
    [DllImport("advapi32.dll")] static extern bool OpenProcessToken(SafeProcessHandle process, uint access, out SafeAccessTokenHandle token);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(SafeProcessHandle handle, uint milliseconds);
    [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(SafeProcessHandle process, out uint exitCode);
    [DllImport("kernel32.dll")] static extern bool TerminateProcess(SafeProcessHandle process, uint exitCode);
}

sealed class DesktopHangMonitor
{
    const long StartupTimeoutMs = 45_000, UnresponsiveMs = 30_000, MaxObservationGapMs = 3_000;
    long? lastObservation, silenceSince, firstResponse, responsiveSince, lastHeartbeat;
    long responsiveRun;

    internal long ResponsiveLifetime() => responsiveRun;

    public bool Observe(long now, bool heartbeat, bool active)
    {
        if (!active || (lastHeartbeat is long previous && now - previous > MaxObservationGapMs))
            responsiveSince = lastHeartbeat = null;
        if (heartbeat && active)
        {
            firstResponse ??= now;
            responsiveSince ??= now;
            lastHeartbeat = now;
            responsiveRun = Math.Max(responsiveRun, now - responsiveSince.Value);
        }
        if (!active) silenceSince = null;
        else if (heartbeat || silenceSince == null || now - lastObservation > MaxObservationGapMs) silenceSince = now;
        lastObservation = now;
        return silenceSince is long since && now - since >= (firstResponse.HasValue ? UnresponsiveMs : StartupTimeoutMs);
    }
}
