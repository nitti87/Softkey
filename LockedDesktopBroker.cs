using System;
using System.Diagnostics;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using Microsoft.Win32;

// Runs only on the user's Default desktop. Windows owns the SYSTEM keyboard on Winlogon.
static class LockedDesktopBroker
{
    internal static string InstanceMutexName(string sid) => @"Local\SoftKey.Logon.Idle.v1." + sid;
    internal static string PauseEventName(string sid) => @"Local\SoftKey.Logon.Pause.v1." + sid;

    internal static bool IsUpdatePaused(string sid) => IsUpdatePausedCore(PauseEventName(sid));

    internal static bool IsUpdatePausedCore(string pauseName)
    {
        try
        {
            if (!EventWaitHandleAcl.TryOpenExisting(pauseName, EventWaitHandleRights.Synchronize, out var pause))
                return false;
            using (pause) return pause.WaitOne(0);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or WaitHandleCannotBeOpenedException)
        {
            return false;
        }
    }

    internal static EventWaitHandle PauseForUpdate(string sid, out bool wasRunning, int waitMilliseconds = 5000) =>
        PauseForUpdateCore(sid, InstanceMutexName(sid), PauseEventName(sid), out wasRunning, waitMilliseconds);

    // Hold this signal until file replacement has finished so any Default-desktop broker exits cooperatively.
    internal static EventWaitHandle PauseForUpdateCore(string sid, string mutexName, string pauseName,
        out bool wasRunning, int waitMilliseconds = 5000)
    {
        var access = new EventWaitHandleSecurity();
        access.AddAccessRule(new EventWaitHandleAccessRule(
            new SecurityIdentifier(sid),
            EventWaitHandleRights.FullControl, AccessControlType.Allow));
        access.AddAccessRule(new EventWaitHandleAccessRule(
            new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null),
            EventWaitHandleRights.FullControl, AccessControlType.Allow));
        access.AddAccessRule(new EventWaitHandleAccessRule(
            new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
            EventWaitHandleRights.FullControl, AccessControlType.Allow));
        var signal = EventWaitHandleAcl.Create(false, EventResetMode.ManualReset, pauseName, out _, access);
        try
        {
            using (var probe = SingleInstance.UserAndAdmins(mutexName, sid, waitMilliseconds: 0))
                wasRunning = !probe.IsOwner;
            signal.Set();
            using var check = SingleInstance.UserAndAdmins(mutexName, sid, waitMilliseconds: waitMilliseconds);
            if (!check.IsOwner) throw new IOException("SoftKeys låsskärmsdel kunde inte pausas.");
            return signal;
        }
        catch
        {
            try { signal.Reset(); } catch { }
            signal.Dispose();
            throw;
        }
    }

    internal static void ReleaseUpdatePause(ref EventWaitHandle signal)
    {
        if (signal == null) return;
        var handle = signal;
        signal = null;
        try { handle.Reset(); } catch { }
        handle.Dispose();
    }

    public static void Run()
    {
        using var identity = WindowsIdentity.GetCurrent();
        if (identity.IsSystem || !string.Equals(DesktopContext.CurrentName, "Default", StringComparison.OrdinalIgnoreCase)) return;
        string userSid = identity.User.Value;
        if (IsUpdatePaused(userSid)) return;
        using var brokerProcess = Process.GetCurrentProcess();
        int sessionId = brokerProcess.SessionId;
        using var store = new WindowsStartupStore(userSid);
        var installation = StartupInstallation.Current(store);
        string lockedDirectory = installation.LogonDirectory;
        using var instance = SingleInstance.UserAndAdmins(InstanceMutexName(userSid), userSid);
        if (!instance.IsOwner || IsUpdatePaused(userSid)) return;
        using var ready = DesktopStartupReady.Create(userSid, loginBroker: true);
        bool signalledReady = false;
        bool stopping = false;
        Process child = null;
        long nextAttempt = 0;
        bool? previousLocked = null;
        bool? previousActive = null;
        var handoff = new StartupHandoff();
        Task<bool> handoffTask = null;
        var secureReturn = new SecureDesktopReturn(() => LogonRegistration.ReadSecureKeyboardVisit(sessionId));
        Task<bool> secureReturnLaunch = null;
        void SyncLiveSignInTheme()
        {
            if (SignInThemeSettings.ReadInstalled() is not { FollowWindows: true } installed) return;
            bool dark = SignInThemeSettings.ReadWindowsAppsDark() ?? installed.Dark;
            ThemeAccent accent = SignInThemeSettings.ReadWindowsAccent() ?? installed.Accent;
            SignInThemeSettings.TryWriteLiveState(dark, accent);
        }
        void Check()
        {
            if (stopping) return;
            if (IsUpdatePaused(userSid))
            {
                stopping = true;
                LogonDiagnostics.Record("broker-paused-for-update");
                Dispatcher.CurrentDispatcher.BeginInvokeShutdown(DispatcherPriority.Background);
                return;
            }
            bool? registered = LogonRegistration.ReadState();
            if (registered == false) { Dispatcher.CurrentDispatcher.BeginInvokeShutdown(DispatcherPriority.Background); return; }
            if (registered == null) return;
            if (!signalledReady)
            {
                ready?.Set();
                signalledReady = true;
            }
            // Tell the installer the broker initialized. Activate the keyboard once the verified files are committed.
            bool updating = SoftKeyUpdateInstaller.HasPendingRecovery();
            if (updating && (LockSession.IsLocked != true || !DesktopContext.IsCurrentInputDesktop)) return;
            string activeLockedDirectory = updating ? SoftKeyUpdateInstaller.PendingSignInDirectory() : lockedDirectory;
            if (activeLockedDirectory == null) return;
            bool? locked = LockSession.IsLocked;
            bool active = DesktopContext.IsCurrentInputDesktop;
            if (locked != previousLocked)
            {
                previousLocked = locked;
                SyncLiveSignInTheme();
                LogonDiagnostics.Record(locked == true ? "broker-session-locked" : locked == false ? "broker-session-unlocked" : "broker-session-unknown");
            }
            if (active != previousActive)
            {
                previousActive = active;
                LogonDiagnostics.Record(active ? "broker-default-active" : "broker-default-inactive");
            }
            if (handoffTask?.IsCompleted == true)
            {
                if (handoffTask.Status == TaskStatus.RanToCompletion && handoffTask.Result) handoff.Complete();
                else { _ = handoffTask.Exception; LogonDiagnostics.Record("desktop-handoff-retry"); }
                handoffTask = null;
            }
            if (!updating && handoffTask == null && handoff.ShouldAttempt(locked, active, Environment.TickCount64))
                handoffTask = Task.Run(() => StartupLauncher.Handoff(userSid));
            if (secureReturnLaunch?.IsCompleted == true)
            {
                if (secureReturnLaunch.Status == TaskStatus.RanToCompletion && secureReturnLaunch.Result)
                {
                    secureReturn.Complete();
                    LogonDiagnostics.Record("secure-return-desktop-restore-complete");
                }
                else if (secureReturnLaunch.Exception != null) LogonDiagnostics.Record("secure-return-desktop-restore-failed");
                secureReturnLaunch = null;
            }
            long now = Environment.TickCount64;
            if (!updating && secureReturn.ShouldAttempt(locked, active, now) && secureReturnLaunch == null)
            {
                secureReturn.Attempted(now);
                LogonDiagnostics.Record("secure-return-desktop-restore-requested");
                secureReturnLaunch = Task.Run(() => StartupLauncher.RestoreAfterSecureDesktop(userSid));
            }
            if (locked != true || !active) return;
            try
            {
                if (child != null && !child.HasExited) return;
                if (now < nextAttempt) return;
                nextAttempt = now + 5000;
                if (child != null) LogonDiagnostics.Record("locked-keyboard-exited-" + child.ExitCode);
                child?.Dispose();
                StartupTrust.ProtectedDirectory(activeLockedDirectory);
                StartupTrust.Verify(Path.Combine(activeLockedDirectory, "SoftKey.Locked.exe"));
                StartupTrust.Verify(Path.Combine(activeLockedDirectory, "SoftKey.Locked.dll"));
                child = Process.Start(new ProcessStartInfo(Path.Combine(activeLockedDirectory, "SoftKey.Locked.exe"))
                {
                    Arguments = "--locked-desktop", UseShellExecute = true, WorkingDirectory = activeLockedDirectory
                });
                LogonDiagnostics.Record("locked-keyboard-requested");
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
            {
                child?.Dispose(); child = null;
                nextAttempt = Environment.TickCount64 + 5000;
                LogonDiagnostics.Record("locked-keyboard-launch-failed-" + ex.GetType().Name);
            }
        }
        LogonDiagnostics.Record("broker-started");
        var dispatcher = Dispatcher.CurrentDispatcher;
        SyncLiveSignInTheme();
        UserPreferenceChangedEventHandler onUserPreferenceChanged = (_, _) =>
            dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(SyncLiveSignInTheme));
        SessionEndingEventHandler onSessionEnding = (_, _) => SyncLiveSignInTheme();
        SystemEvents.UserPreferenceChanged += onUserPreferenceChanged;
        SystemEvents.SessionEnding += onSessionEnding;
        var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(250) };
        timer.Tick += (_, _) => Check();
        dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(Check));
        timer.Start();
        try { Dispatcher.Run(); }
        finally
        {
            SystemEvents.SessionEnding -= onSessionEnding;
            SystemEvents.UserPreferenceChanged -= onUserPreferenceChanged;
            timer.Stop();
            child?.Dispose();
        }
    }
}

sealed class SecureDesktopReturn(Func<long?> readSecureVisit)
{
    long? handledVisit = readSecureVisit();
    long ignoreVisitsThrough, deadline, nextAttempt;

    public bool ShouldAttempt(bool? locked, bool active, long now)
    {
        if (locked != false)
        {
            ignoreVisitsThrough = now;
            Complete();
            return false;
        }
        if (!active) return false;
        // Windows can switch away and back between two broker checks. The protected
        // report from Winlogon is the evidence of the visit, even in that case.
        if (readSecureVisit() is long visit && visit != handledVisit && visit <= now)
        {
            handledVisit = visit;
            if (visit > ignoreVisitsThrough)
            {
                deadline = now + 7000;
                nextAttempt = 0;
            }
        }
        if (now >= deadline)
        {
            Complete();
            return false;
        }
        return now >= nextAttempt;
    }

    public void Attempted(long now) => nextAttempt = now + 1000;
    public void Complete()
    {
        deadline = nextAttempt = 0;
    }
}
