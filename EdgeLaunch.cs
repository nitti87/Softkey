using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security;
using System.Security.Principal;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;

sealed class EdgeLaunchGesture(EdgeLaunchSettings settings)
{
    const int MaxSampleGapMilliseconds = 350;
    const int GraceMilliseconds = 300, GracePixels = 9;
    bool armed, counting;
    int elapsed;
    long lastSample;
    long? pausedAt;
    internal bool Paused => pausedAt.HasValue;

    // A new session starts unarmed. Closing SoftKey with the pointer inside
    // the zone must never count as a new entry.
    internal int? Observe(Native.RECT zone, Native.POINT point, long now)
    {
        bool inside = EdgeLaunchSettings.Contains(zone, point);
        long delta = now - lastSample;
        lastSample = now;
        if (delta > MaxSampleGapMilliseconds || (Paused && now - pausedAt.Value >= GraceMilliseconds))
        {
            counting = false;
            pausedAt = null;
        }
        if (!inside)
        {
            if (counting && settings.MovementTolerance && EdgeLaunchSettings.Contains(zone, point, GracePixels))
            {
                pausedAt ??= now;
                return elapsed;
            }
            armed = true;
            counting = false;
            pausedAt = null;
            return null;
        }
        if (!armed) return null;
        // Only add time between two consecutive samples inside the zone.
        if (!counting) elapsed = 0;
        else if (!Paused) elapsed += (int)delta;
        counting = true;
        pausedAt = null;
        if (elapsed < settings.HoldMilliseconds) return elapsed;
        armed = counting = false;
        return settings.HoldMilliseconds;
    }
}

// One completed gesture owns the flyout until the splash takes over or the attempt ends.
sealed class EdgeLaunchAttempt : IDisposable
{
    const int TimeoutMs = 15000, NoticeMs = 2600, RetryDelayMs = 750;
    readonly CancellationTokenSource cancel = new();
    readonly EdgeLaunchFlyout panel;
    readonly Func<int, CancellationToken, bool> launch;
    readonly Func<CancellationToken, bool> rescue;
    bool rescuing;
    internal bool Exhausted { get; private set; }
    long nextLaunch, started;
    int retries;
    bool scheduled = true;
    long? noticeAt;
    enum Result { Busy, Accepted, Failed }
    volatile Result result;

    internal EdgeLaunchAttempt(EdgeLaunchFlyout panel, long now, bool soundEnabled, Action play,
        Func<int, CancellationToken, bool> launch, Func<CancellationToken, bool> rescue = null)
    {
        this.panel = panel;
        this.launch = launch;
        this.rescue = rescue;
        if (soundEnabled) play();
        panel.ShowStarting();
        nextLaunch = now + (SystemParameters.ClientAreaAnimation ? EdgeLaunchFlyout.TransitionMs : 0);
    }

    void Start(long now)
    {
        scheduled = false;
        started = now;
        result = Result.Busy;
        // Never block the animation or dispatch another command while Explorer is still busy.
        var token = cancel.Token;
        int number = retries;
        var worker = new Thread(() =>
        {
            try
            {
                bool sent = !token.IsCancellationRequested && (rescuing ? rescue(token) : launch(number, token));
                result = sent ? Result.Accepted : Result.Failed;
            }
            catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex))
            {
                Trace.TraceWarning("SoftKey corner launch failed ({0}).", ex.GetType().Name);
                result = Result.Failed;
            }
        }) { IsBackground = true, Name = "SoftKey edge launch" };
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
    }

    internal bool IsPending(long now)
    {
        if (noticeAt is long shown) return now - shown < NoticeMs;
        if (scheduled)
        {
            if (now >= nextLaunch) Start(now);
            return true;
        }
        var state = result;
        bool timedOut = state != Result.Failed;
        if (timedOut && now - started < (rescuing ? 30000 : TimeoutMs)) return true;
        if (state != Result.Busy && DesktopCrashRecovery.NextStartupAttempt(retries) is int next)
        {
            retries = next;
            panel.ShowRetry(next, timedOut);
            scheduled = true;
            nextLaunch = now + RetryDelayMs;
            return true;
        }
        if (state != Result.Busy && !rescuing && rescue != null)
        {
            rescuing = true;
            panel.ShowSafeMode();
            Start(now);
            return true;
        }
        cancel.Cancel();
        // A blocked Explorer request cannot safely be retried in parallel.
        // Hand control to Starthjälp if no keyboard has appeared after the notice.
        Exhausted = true;
        noticeAt = now;
        panel.ShowLaunchProblem(timedOut);
        return true;
    }

    public void Dispose()
    {
        cancel.Cancel();
        cancel.Dispose();
        if (panel.IsVisible) panel.Hide();
        panel.ResetStatus();
    }
}

static class EdgeLaunch
{
    internal const string Argument = "--corner-launcher";
    internal const string DesktopArgument = "--from-edge";
    const string RunPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    const string RunValue = "SoftKeyCornerLauncher";
    const string SettingsFile = "edge-launch.json";
    static string MutexName(string sid) => @"Local\SoftKey.CornerLauncher." + sid;
    static string PauseName(string sid) => @"Local\SoftKey.CornerPause." + sid;
    static string Command(string root) => $"\"{Path.Combine(root, "SoftKey.Startup.exe")}\" {Argument}";

    static EdgeLaunchSettings ReadSettings() =>
        SoftKeyStorage.Default.Load(SettingsFile, EdgeLaunchSettings.Default).Normalize();

    internal readonly record struct EdgeLaunchHealth(bool Enabled, bool Running, EdgeLaunchSettings Settings);

    internal static EdgeLaunchConfiguration ReadConfiguration() =>
        new(IsEnabled(AppContext.BaseDirectory), ReadSettings());

    internal static EdgeLaunchConfiguration ReadForBackup()
    {
        var storage = SoftKeyStorage.Default;
        var result = storage.ReadCurrent(SettingsFile, out EdgeLaunchSettings settings);
        if (result != JsonFileStorage.ReadResult.Valid)
        {
            var backup = storage.ReadCurrent(SettingsFile + ".bak", out settings);
            if (backup != JsonFileStorage.ReadResult.Valid)
            {
                if (result != JsonFileStorage.ReadResult.Missing || backup != JsonFileStorage.ReadResult.Missing)
                    throw new InvalidOperationException("Inställningarna för Kantstart kunde inte läsas.");
                settings = EdgeLaunchSettings.Default;
            }
        }
        return new(ReadEnabled(AppContext.BaseDirectory), settings.Normalize());
    }

    internal static EdgeLaunchHealth CheckHealth()
    {
        var root = AppContext.BaseDirectory;
        var settings = ReadSettings();
        if (!IsEnabled(root)) return new(false, false, settings);
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            using var probe = new SingleInstance(MutexName(identity.User.Value), waitMilliseconds: 0);
            return new(true, !probe.IsOwner, settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException or Win32Exception)
        {
            return new(true, false, settings);
        }
    }

    internal static bool ApplyConfiguration(EdgeLaunchConfiguration desired)
    {
        var previous = ReadConfiguration();
        var settings = desired.Settings.Normalize();
        bool changedSettings = settings != previous.Settings;
        if (changedSettings && !SoftKeyStorage.Default.Save(SettingsFile, settings)) return false;
        if (desired.Enabled == previous.Enabled || SetEnabled(desired.Enabled)) return true;
        if (changedSettings) SoftKeyStorage.Default.Save(SettingsFile, previous.Settings);
        return false;
    }

    static bool IsEnabled(string root)
    {
        try { return ReadEnabled(root); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException) { return false; }
    }

    static bool ReadEnabled(string root)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunPath);
        return string.Equals(key?.GetValue(RunValue) as string, Command(root), StringComparison.OrdinalIgnoreCase);
    }

    static bool SetEnabled(bool enable)
    {
        try
        {
            var root = AppContext.BaseDirectory;
            using var key = Registry.CurrentUser.CreateSubKey(RunPath);
            if (!enable) { key.DeleteValue(RunValue, false); return true; }
            var installation = new StartupInstallation(root, root);
            installation.Validate(false, true);
            key.SetValue(RunValue, Command(root), RegistryValueKind.String);
            if (EnsureRunning()) return true;
            key.DeleteValue(RunValue, false);
            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException or InvalidOperationException) { return false; }
    }

    internal static bool EnsureRunning() => EnsureRunning(CancellationToken.None);

    internal static bool EnsureRunning(CancellationToken cancel)
    {
        var root = AppContext.BaseDirectory;
        if (!IsEnabled(root) || cancel.IsCancellationRequested) return false;
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            string sid = identity.User.Value;
            string mutexName = MutexName(sid);
            bool IsLauncherRunning()
            {
                using var probe = new SingleInstance(mutexName, waitMilliseconds: 0);
                return !probe.IsOwner;
            }

            Process started = null;
            try
            {
                return EnsureRunningCore(IsLauncherRunning, () =>
                {
                    var installation = new StartupInstallation(root, root);
                    installation.Validate(false, true);
                    started = Process.Start(new ProcessStartInfo(installation.HelperExecutable)
                        { Arguments = Argument, UseShellExecute = true, WorkingDirectory = root, WindowStyle = ProcessWindowStyle.Hidden });
                    return started != null;
                }, cancel, hasExited: () =>
                {
                    try { return started?.HasExited == true; }
                    catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or NotSupportedException) { return false; }
                });
            }
            finally
            {
                started?.Dispose();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException
            or InvalidOperationException or Win32Exception) { return false; }
    }

    internal static bool EnsureRunningCore(
        Func<bool> isRunning,
        Func<bool> startProcess,
        CancellationToken cancel = default,
        int maxWaitMs = 3000,
        int pollMs = 50,
        Action<int> sleep = null,
        Func<bool> hasExited = null)
    {
        if (isRunning()) return true;
        if (cancel.IsCancellationRequested || !startProcess()) return false;
        var pause = sleep ?? Thread.Sleep;
        var wait = Stopwatch.StartNew();
        long simulatedElapsed = 0;
        while (!cancel.IsCancellationRequested)
        {
            if (isRunning()) return true;
            if (hasExited?.Invoke() == true) return isRunning();
            long elapsed = Math.Max(wait.ElapsedMilliseconds, simulatedElapsed);
            long remaining = maxWaitMs - elapsed;
            if (remaining <= 0) break;
            int step = (int)Math.Min(Math.Max(1, pollMs), remaining);
            pause(step);
            simulatedElapsed += step;
        }
        return isRunning();
    }

    // Hold this signal until file replacement has finished. The signed worker exits cooperatively.
    internal static EventWaitHandle PauseForUpdate(string sid)
    {
        var signal = new EventWaitHandle(false, EventResetMode.ManualReset, PauseName(sid));
        try
        {
            signal.Set();
            using var check = new SingleInstance(MutexName(sid), waitMilliseconds: 5000);
            if (!check.IsOwner) throw new IOException("SoftKeys kantstart kunde inte pausas.");
            return signal;
        }
        catch { signal.Dispose(); throw; }
    }

    internal static int Run()
    {
        var root = AppContext.BaseDirectory;
        string installLock = Path.Combine(root, ".install.lock");
        if (!IsEnabled(root) || DesktopContext.IsSecure) return 0;
        using var identity = WindowsIdentity.GetCurrent();
        string sid = identity.User.Value;
        using var paused = new EventWaitHandle(false, EventResetMode.ManualReset, PauseName(sid));
        using var instance = new SingleInstance(MutexName(sid), waitMilliseconds: 1000);
        if (!instance.IsOwner || paused.WaitOne(0) || File.Exists(installLock)) return 0;
        var installation = new StartupInstallation(root, root);
        // Verify the executing helper here. Each actual launch verifies the desktop payload
        // separately so a broken desktop cannot prevent the reserve control from opening.
        installation.Validate(false, false);

        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        EdgeLaunchGesture gesture = null;
        EdgeLaunchSettings settings = null;
        Native.RECT lastArea = default;
        long lastInstallCheck = long.MinValue / 2;
        var activeInterval = TimeSpan.FromMilliseconds(100);
        var idleInterval = TimeSpan.FromMilliseconds(500);
        var countingInterval = TimeSpan.FromMilliseconds(50);
        var panel = new EdgeLaunchFlyout();
        EdgeLaunchAttempt attempt = null;
        var timer = new DispatcherTimer { Interval = activeInterval };
        void Reset()
        {
            attempt?.Dispose();
            attempt = null;
            gesture = null;
            settings = null;
            if (panel.IsVisible) panel.Hide();
        }
        SoftKeyResilience.Attach(app, "edge-launch", Reset);
        timer.Tick += (_, _) =>
        {
            if (paused.WaitOne(0)) { app.Shutdown(); return; }
            long now = Environment.TickCount64;
            if (now - lastInstallCheck >= 2000)
            {
                lastInstallCheck = now;
                if (File.Exists(installLock) || !IsEnabled(root)) { app.Shutdown(); return; }
            }
            bool available = !DesktopStartupReady.IsSet(sid) && !DesktopStartupReady.IsSplashShown(sid)
                && StartupLauncher.IsUnlockedDesktop();
            var desiredInterval = !available ? idleInterval : panel.IsVisible ? countingInterval : activeInterval;
            if (timer.Interval != desiredInterval) timer.Interval = desiredInterval;
            if (attempt != null)
            {
                // Once the timer reaches zero, moving the pointer cannot dismiss or restart the launch.
                if (!available) Reset();
                else if (!attempt.IsPending(now))
                {
                    bool exhausted = attempt.Exhausted;
                    Reset();
                    if (exhausted)
                    {
                        // ShowDialog pumps dispatcher messages. Suppress further edge gestures.
                        timer.Stop();
                        try { StartupLauncher.OfferEmergency(installation, sid); }
                        finally { timer.Start(); }
                    }
                }
                return;
            }
            if (!available || Native.LeftMouseButtonDown || !Native.GetCursorPos(out var point)
                || !WindowPositioning.TryPrimaryWorkArea(out var area))
            {
                Reset();
                return;
            }
            if (gesture == null || !lastArea.Equals(area))
            {
                if (panel.IsVisible) panel.Hide();
                if (settings == null) SoftKeyTheme.LoadDesktopPreference();
                settings ??= ReadSettings();
                if (!panel.Position(area, settings)) { Reset(); return; }
                lastArea = area;
                gesture = new EdgeLaunchGesture(settings);
            }
            var elapsed = gesture.Observe(settings.Target(area), point, Environment.TickCount64);
            if (elapsed == null)
            {
                if (panel.IsVisible) panel.Hide();
                return;
            }
            if (elapsed == settings.HoldMilliseconds)
            {
                if (File.Exists(installLock) || !IsEnabled(root)) { app.Shutdown(); return; }
                attempt = new EdgeLaunchAttempt(panel, now, settings.PlayStartupSound, EdgeLaunchSound.Play,
                    (retry, token) => StartupLauncher.LaunchFromCorner(installation, sid, retry, token),
                    token => DesktopReserve.TryStart(sid, token));
                return;
            }
            panel.UpdateCountdown(elapsed.Value, gesture.Paused);
            if (!panel.IsVisible) panel.Show();
        };
        timer.Start();
        try { return app.Run(); }
        finally { timer.Stop(); attempt?.Dispose(); }
    }
}
