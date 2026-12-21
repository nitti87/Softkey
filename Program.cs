using System;
using System.Diagnostics;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

// Startpunkten: skapar programmet och öppnar tangentbordsfönstret.
static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        if (args is [DesktopReserve.ProbeArgument])
        {
            Environment.ExitCode = VerifyUpdateStartup(safe: true) ? 0 : 3;
            return;
        }
        if (args.Length == 1 && args[0] == "--verify-secure-attention") { Environment.ExitCode = SecureAttention.Probe() ? 0 : 3; return; }
        if (args.Length == 2 && args[0] == "--verify-update-startup")
        {
            Environment.ExitCode = long.TryParse(args[1], out long build) && build > 0 && SoftKeyUpdates.BuildNumber == build
                && VerifyUpdateStartup() ? 0 : 3;
            return;
        }
        int recoveryAttempt = 0;
        bool fromEdge = args is [EdgeLaunch.DesktopArgument]
            || (args.Length == 2 && args[0] == EdgeLaunch.DesktopArgument
                && DesktopCrashRecovery.TryReadAttempt(args[1], out recoveryAttempt));
        bool safe = args is [DesktopReserve.SafeArgument];
        if (safe && (DesktopContext.IsSecure || !StartupLauncher.IsUnlockedDesktop())) { Environment.ExitCode = 2; return; }
        if (!safe && !fromEdge && args.Length != 0 && (args.Length != 2 || args[0] != DesktopCrashRecovery.RestartArgument
            || !DesktopCrashRecovery.TryReadAttempt(args[1], out recoveryAttempt))) { Environment.ExitCode = 2; return; }
        if (!SoftKeyUpdateInstaller.WaitForPendingRecovery())
        {
            if (!safe) SoftKeyTheme.LoadDesktopPreference();
            new SoftKeyNoticeWindow("SoftKey", "En tidigare uppdatering behöver återställas. Starta om Windows för att försöka igen.").ShowDialog();
            Environment.ExitCode = 1;
            return;
        }
        StartupPriority.Apply();
        SingleInstance instance;
        try
        {
            instance = new SingleInstance();
        }
        catch (UnauthorizedAccessException)
        {
            if (!safe) SoftKeyTheme.LoadDesktopPreference();
            new SoftKeyNoticeWindow("SoftKey", "SoftKey kunde inte kontrollera om programmet redan körs. Stäng en eventuell befintlig instans och försök igen.").ShowDialog();
            return;
        }
        using (instance)
        {
            if (!instance.IsOwner) { SingleInstance.NotifyExisting(); return; }
            using var identity = WindowsIdentity.GetCurrent();
            using var ready = DesktopStartupReady.Create(identity.User.Value);
            using var heartbeat = DesktopCrashRecovery.StartWatching(recoveryAttempt, safe);
            using var appShutdown = new CancellationTokenSource();
            var pulse = heartbeat == null ? null : new DispatcherTimer(DispatcherPriority.Background)
                { Interval = TimeSpan.FromSeconds(1) };
            if (pulse != null) pulse.Tick += (_, _) => heartbeat.Set();
            // A responsive splash is not a usable keyboard. Only the rendered desktop callback
            // below may arm the pulse, including when a dispatcher recovers from an error.

            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            KeyboardWindow window = null;
            SoftKeyResilience.Attach(app, "desktop", () => window?.RecoverFromTransientError());
            app.SessionEnding += (_, _) => appShutdown.Cancel();

            if (safe)
            {
                try
                {
                    window = KeyboardWindow.CreateSafeDesktop();
                    window.EnableDesktopSessionTracking(startupReady: () =>
                    {
                        ready?.Set();
                        heartbeat?.Set();
                        pulse?.Start();
                    });
                    app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                    Environment.ExitCode = app.Run(window);
                }
                catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex))
                {
                    Trace.TraceWarning("SoftKey safe startup failed ({0}).", ex.GetType().Name);
                    Environment.ExitCode = 1;
                }
                return;
            }

            var initialSettings = SoftKeyTheme.LoadDesktopPreference();
            var splash = new SoftKeyStartupSplashWindow(SoftKeyUpdates.CurrentBuildNumber, fromEdge);
            using var splashShown = fromEdge ? splash.SignalEdgeLaunchWhenRendered(identity.User.Value) : null;
            bool edgeLaunchHandledInSplash = false;

            void InitializeKeyboard(KeyboardWindow kb)
            {
                kb.EnableUpdateChecks();
                kb.EnableDesktopSessionTracking(startupReady: () =>
                {
                    ready?.Set();
                    splashShown?.Reset();
                    _ = kb.Dispatcher.InvokeAsync(() =>
                    {
                        if (kb.IsLoaded && !appShutdown.IsCancellationRequested)
                            kb.EnableRecovery(RecoveryPoints.ForCurrentUser());
                    }, DispatcherPriority.Background);
                    if (!edgeLaunchHandledInSplash) _ = Task.Run(() => EdgeLaunch.EnsureRunning());
                    heartbeat?.Set();
                    pulse?.Start();
                    LogonDiagnostics.Record("desktop-keyboard-shown");
                    _ = Task.Run(SoftKeyUpdates.PruneInstalledPackageCache);
                });
            }

            splash.Loaded += async (_, _) =>
            {
                SoftKeyStartupResult result = null;
                try
                {
                    var runner = new SoftKeyStartupRunner();
                    result = await runner.RunAsync(
                        splash,
                        preloadSettings: () =>
                        {
                            var preloaded = initialSettings ?? SoftKeyStorage.Default.Load("settings.json", new Settings());
                            preloaded.Normalize();
                            _ = splash.Dispatcher.BeginInvoke(new Action(() =>
                                splash.ConfigureDwell(preloaded.DwellMs, preloaded.JitterPx)));
                        },
                        createKeyboardWindow: () =>
                        {
                            window = new KeyboardWindow();
                            InitializeKeyboard(window);
                            return window;
                        },
                        ensureEdgeLaunch: cancel =>
                        {
                            if (!KeyboardLayoutSettings.IsInstalled) return true;
                            bool started = EdgeLaunch.EnsureRunning(cancel);
                            if (started) edgeLaunchHandledInSplash = true;
                            return started;
                        },
                        readDriftStatus: (kb, _) => kb != null ? SoftKeyDriftStatus.Read(kb.CurrentSettingsSnapshot()) : null,
                        shutdownToken: appShutdown.Token,
                        isSessionLocked: () => LockSession.IsLocked == true);
                }
                catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex))
                {
                    Trace.TraceWarning("SoftKey startup splash failed ({0}).", ex.GetType().Name);
                    if (fromEdge && window == null && LockSession.IsLocked == false)
                        await splash.PrepareKeyboardFallbackAsync(appShutdown.Token);
                }
                finally
                {
                    if (LockSession.IsLocked == true || appShutdown.IsCancellationRequested)
                    {
                        splash.AllowCloseAndClose();
                        app.Shutdown();
                    }
                    else
                    {
                        try
                        {
                            window ??= new KeyboardWindow();
                            InitializeKeyboard(window);
                            window.EnableDriftStatusChecks(initialSnapshot: result?.InitialDrift);
                            app.MainWindow = window;
                            app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                            window.Show();
                            splash.AllowCloseAndClose();
                        }
                        catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex))
                        {
                            // A handled dispatcher exception would leave a responsive splash but no keyboard.
                            // Let the existing desktop watcher recover a failed startup instead.
                            Trace.TraceWarning("SoftKey could not open its keyboard ({0}).", ex.GetType().Name);
                            splash.AllowCloseAndClose();
                            app.Shutdown(1);
                        }
                    }
                }
            };

            try { Environment.ExitCode = app.Run(splash); }
            finally
            {
                appShutdown.Cancel();
                pulse?.Stop();
            }
        }
    }

    static bool VerifyUpdateStartup(bool safe = false)
    {
        try
        {
            if (DesktopContext.IsSecure) return false;
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            var probe = safe ? KeyboardWindow.CreateSafeDesktop() :
                new KeyboardWindow(null, true, new Settings { AutoClick = false });
            var content = (FrameworkElement)probe.Content;
            content.Measure(new Size(probe.Width, probe.Height));
            bool built = content.DesiredSize.Width > 0 && content.DesiredSize.Height > 0;
            app.Shutdown();
            return built;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex.GetType().Name); return false; }
    }
}
