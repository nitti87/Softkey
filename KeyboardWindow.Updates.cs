using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

partial class KeyboardWindow
{
    const int WmPowerBroadcast = 0x0218;
    const int PbtApmResumeSuspend = 0x0007;
    const int PbtApmResumeAutomatic = 0x0012;
    const long MenuOpenCheckCooldownMs = 15_000;
    const long MenuOpenDriftCooldownMs = 10_000;
    static readonly TimeSpan InitialUpdateDelay = TimeSpan.FromSeconds(2);
    static readonly TimeSpan InitialDriftCheckDelay = TimeSpan.FromSeconds(4);
    static readonly TimeSpan PowerWakeRetryDelay = TimeSpan.FromSeconds(10);
    static readonly TimeSpan ConnectivityStatusInterval = TimeSpan.FromSeconds(2);
    static readonly TimeSpan UpdateCheckInterval = TimeSpan.FromMinutes(2);
    static readonly TimeSpan DriftCheckInterval = TimeSpan.FromMinutes(1);
    readonly CancellationTokenSource updateCancellation = new();
    Func<CancellationToken, Task<SoftKeyUpdates.Preview>> fetchUpdate;
    Func<SoftKeyUpdates.Preview, IProgress<SoftKeyUpdates.Progress>, CancellationToken, Task<string>> downloadUpdate;
    Func<bool> hasUpdateInternetAccess = SoftKeyUpdates.HasInternetAccess;
    Func<Settings, SoftKeyDriftStatus.Snapshot> readDriftStatus;
    DispatcherTimer updateTimer;
    DispatcherTimer connectivityTimer;
    DispatcherTimer driftStatusTimer;
    HwndSource updatePowerSource;
    bool updateCheckDeferred;
    bool driftCheckDeferred;
    bool powerWakeRetryPending;
    bool updateOffline;
    bool updateCancellationDisposed;
    long lastUpdateCheckTick = long.MinValue / 2;
    long lastDriftCheckTick = long.MinValue / 2;
    SoftKeyUpdateWindow updateWindow;
    SoftKeyDriftStatusWindow driftStatusWindow;
    SoftKeyUpdates.Preview availableUpdate;
    SoftKeyDriftStatus.Snapshot latestDriftSnapshot;
    Task<SoftKeyUpdates.Preview> pendingUpdateCheck;
    Task<SoftKeyDriftStatus.Snapshot> pendingDriftCheck;
    CancellationTokenSource activeUpdateCheck;
    CancellationTokenSource activeUpdateDownload;

    internal void EnableUpdateChecks(
        Func<CancellationToken, Task<SoftKeyUpdates.Preview>> fetch = null,
        Func<bool> hasInternetAccess = null,
        Func<SoftKeyUpdates.Preview, IProgress<SoftKeyUpdates.Progress>, CancellationToken, Task<string>> download = null)
    {
        if (secureMode || updateTimer != null || (fetch == null && !SoftKeyUpdates.CanInstall)) return;
        fetchUpdate = fetch ?? SoftKeyUpdates.CheckAsync;
        downloadUpdate = download;
        hasUpdateInternetAccess = hasInternetAccess ?? SoftKeyUpdates.HasInternetAccess;
        updateTimer = new DispatcherTimer(DispatcherPriority.Background);
        updateTimer.Tick += CheckForUpdateOnTimer;
        connectivityTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = ConnectivityStatusInterval };
        connectivityTimer.Tick += RefreshUpdateConnectivityOnTimer;
        AttachUpdatePowerHook();
        SourceInitialized += AttachUpdatePowerHookOnSourceInitialized;
        Closed += (_, _) =>
        {
            SourceInitialized -= AttachUpdatePowerHookOnSourceInitialized;
            updatePowerSource?.RemoveHook(ObserveUpdatePowerMessage);
            updatePowerSource = null;
            updateTimer.Stop();
            updateTimer.Tick -= CheckForUpdateOnTimer;
            connectivityTimer.Stop();
            connectivityTimer.Tick -= RefreshUpdateConnectivityOnTimer;
            DisposeUpdateCancellation();
        };
        connectivityTimer.Start();
        RefreshUpdateConnectivityOnTimer(null, EventArgs.Empty);
        ScheduleUpdateCheck(InitialUpdateDelay);
    }

    internal void EnableDriftStatusChecks(
        Func<Settings, SoftKeyDriftStatus.Snapshot> reader = null,
        SoftKeyDriftStatus.Snapshot initialSnapshot = null)
    {
        if (secureMode || driftStatusTimer != null) return;
        // A custom reader must not start the installed edge launcher.
        readDriftStatus = reader;
        driftStatusTimer = new DispatcherTimer(DispatcherPriority.Background);
        driftStatusTimer.Tick += CheckDriftStatusOnTimer;
        Closed += (_, _) =>
        {
            driftStatusTimer.Stop();
            driftStatusTimer.Tick -= CheckDriftStatusOnTimer;
            DisposeUpdateCancellation();
        };
        if (initialSnapshot != null)
        {
            latestDriftSnapshot = initialSnapshot;
            lastDriftCheckTick = Environment.TickCount64;
            RefreshUpdateIndicator();
            ScheduleDriftCheck(DriftCheckInterval);
        }
        else
        {
            ScheduleDriftCheck(InitialDriftCheckDelay);
        }
    }

    void DisposeUpdateCancellation()
    {
        if (updateCancellationDisposed) return;
        updateCancellationDisposed = true;
        updateCancellation.Cancel();
        updateCancellation.Dispose();
    }

    void AttachUpdatePowerHookOnSourceInitialized(object sender, EventArgs e) => AttachUpdatePowerHook();

    void AttachUpdatePowerHook()
    {
        if (updatePowerSource != null) return;
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero) return;
        updatePowerSource = HwndSource.FromHwnd(handle);
        updatePowerSource?.AddHook(ObserveUpdatePowerMessage);
    }

    IntPtr ObserveUpdatePowerMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == WmPowerBroadcast)
        {
            long code = wParam.ToInt64();
            if (code is PbtApmResumeAutomatic or PbtApmResumeSuspend) HandlePowerResume();
        }
        return IntPtr.Zero;
    }

    internal void HandlePowerResume()
    {
        if (updateTimer == null) return;
        powerWakeRetryPending = true;
        ResumeUpdateChecks();
    }

    internal void CheckUpdateOnMenuOpen()
    {
        if (updateTimer == null || desktopSessionSuspended || updateOffline || availableUpdate != null
            || pendingUpdateCheck?.IsCompleted == false) return;
        if (Environment.TickCount64 - lastUpdateCheckTick < MenuOpenCheckCooldownMs) return;
        ScheduleUpdateCheck(TimeSpan.FromMilliseconds(1));
    }

    void ScheduleUpdateCheck(TimeSpan delay)
    {
        updateCheckDeferred = desktopSessionSuspended;
        if (updateCheckDeferred || updateOffline) return;
        updateTimer.Interval = delay;
        updateTimer.Start();
    }

    void ResumeUpdateChecks()
    {
        if (updateTimer == null || !RefreshUpdateConnectivity()) return;
        if (updateCheckDeferred || updateTimer.IsEnabled)
        {
            updateTimer.Stop();
            ScheduleUpdateCheck(InitialUpdateDelay);
        }
    }

    void RefreshUpdateConnectivityOnTimer(object sender, EventArgs e)
    {
        if (!desktopSessionSuspended) RefreshUpdateConnectivity();
    }

    bool RefreshUpdateConnectivity()
    {
        bool offline = !hasUpdateInternetAccess();
        if (offline == updateOffline) return !offline;

        updateOffline = offline;
        updateConnectionStatus.Visibility = offline ? Visibility.Visible : Visibility.Collapsed;
        updateWindow?.SetOffline(offline);
        if (offline)
        {
            updateTimer?.Stop();
            activeUpdateCheck?.Cancel();
            activeUpdateDownload?.Cancel();
        }
        else if (updateTimer != null && pendingUpdateCheck?.IsCompleted != false)
        {
            ScheduleUpdateCheck(InitialUpdateDelay);
        }
        return !offline;
    }

    async void CheckForUpdateOnTimer(object sender, EventArgs e)
    {
        updateTimer.Stop();
        if (desktopSessionSuspended)
        {
            updateCheckDeferred = true;
            return;
        }
        try { await CheckForUpdateAsync(); }
        catch (OperationCanceledException) when (updateCancellation.IsCancellationRequested) { }
        catch (SoftKeyUpdates.OfflineException) { }
        catch (Exception ex) { Trace.TraceWarning("SoftKey update check failed ({0}).", ex.GetType().Name); }
    }

    Task<SoftKeyUpdates.Preview> CheckForUpdateAsync()
    {
        if (!RefreshUpdateConnectivity()) return Task.FromException<SoftKeyUpdates.Preview>(new SoftKeyUpdates.OfflineException());
        if (pendingUpdateCheck?.IsCompleted == false) return pendingUpdateCheck;
        updateTimer?.Stop();
        return pendingUpdateCheck = FetchAndDisplayUpdateAsync();
    }

    async Task<SoftKeyUpdates.Preview> FetchAndDisplayUpdateAsync()
    {
        using var requestCancellation = CancellationTokenSource.CreateLinkedTokenSource(updateCancellation.Token);
        activeUpdateCheck = requestCancellation;
        var cancel = requestCancellation.Token;
        lastUpdateCheckTick = Environment.TickCount64;
        bool succeeded = false;
        try
        {
            var preview = await (fetchUpdate ?? SoftKeyUpdates.CheckAsync)(cancel);
            cancel.ThrowIfCancellationRequested();
            succeeded = true;
            powerWakeRetryPending = false;
            availableUpdate = preview;
            RefreshUpdateIndicator();
            updateWindow?.SetAvailable(preview);
            return preview;
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested && !updateCancellation.IsCancellationRequested)
        {
            throw new SoftKeyUpdates.OfflineException();
        }
        catch (Exception ex) when (ex is IOException or HttpRequestException && !updateCancellation.IsCancellationRequested && !RefreshUpdateConnectivity())
        {
            throw new SoftKeyUpdates.OfflineException();
        }
        finally
        {
            if (ReferenceEquals(activeUpdateCheck, requestCancellation))
                activeUpdateCheck = null;
            if (!updateCancellation.IsCancellationRequested && updateTimer != null)
            {
                var nextDelay = cancel.IsCancellationRequested ? InitialUpdateDelay
                    : !succeeded && powerWakeRetryPending ? PowerWakeRetryDelay : UpdateCheckInterval;
                powerWakeRetryPending = false;
                ScheduleUpdateCheck(nextDelay);
            }
        }
    }

    internal async Task<string> DownloadUpdatePackageAsync(SoftKeyUpdates.Preview preview, IProgress<SoftKeyUpdates.Progress> progress)
    {
        if (!RefreshUpdateConnectivity()) throw new SoftKeyUpdates.OfflineException();
        using var requestCancellation = CancellationTokenSource.CreateLinkedTokenSource(updateCancellation.Token);
        activeUpdateDownload = requestCancellation;
        var cancel = requestCancellation.Token;
        try
        {
            string package = await (downloadUpdate ?? SoftKeyUpdates.DownloadAsync)(preview, progress, cancel);
            cancel.ThrowIfCancellationRequested();
            return package;
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested && !updateCancellation.IsCancellationRequested)
        {
            throw new SoftKeyUpdates.OfflineException();
        }
        catch (Exception ex) when (ex is IOException or HttpRequestException && !updateCancellation.IsCancellationRequested && !RefreshUpdateConnectivity())
        {
            throw new SoftKeyUpdates.OfflineException();
        }
        finally
        {
            if (ReferenceEquals(activeUpdateDownload, requestCancellation))
                activeUpdateDownload = null;
        }
    }

    void OpenUpdateSettings()
    {
        if (secureMode || desktopSessionSuspended) return;
        RefreshUpdateConnectivity();
        if (updateWindow != null) { Native.KeepOnTop(new WindowInteropHelper(updateWindow).Handle); return; }
        updateWindow = new SoftKeyUpdateWindow(availableUpdate, CheckForUpdateAsync, async (preview, progress) =>
        {
            var attempt = new SoftKeyDriftStatus.UpdateAttempt(preview.BuildNumber, progress, SoftKeyUpdates.CanInstall && downloadUpdate == null);
            try
            {
                string package = await DownloadUpdatePackageAsync(preview, attempt);
                attempt.Report(new SoftKeyUpdates.Progress(59, "Väntar på Windows godkännande",
                    "Bekräfta i Windows för att fortsätta installationen.", UpdateStage.Installation));
                if (desktopSessionSuspended || !DesktopContext.IsCurrentInputDesktop || !CancelMouseAction() || !ReleaseHeldModifiers() || !SaveSettings())
                    throw new InvalidOperationException("Uppdatera från det aktiva Windows-skrivbordet.");
                var dialog = updateWindow;
                await SoftKeyUpdates.StartInstallAsync(preview, package, dialog.Left, dialog.Top, Math.Max(280, dialog.ActualWidth - 18));
            }
            catch (Exception ex)
            {
                attempt.Finish(ex switch
                {
                    Win32Exception { NativeErrorCode: 1223 } => UpdateOutcome.Cancelled,
                    SoftKeyUpdates.OfflineException or OperationCanceledException => UpdateOutcome.Interrupted,
                    _ => UpdateOutcome.Failed
                });
                throw;
            }
            _ = Dispatcher.BeginInvoke(new Action(CloseForDesktopTransition), DispatcherPriority.ApplicationIdle);
        }, offline: updateOffline, canInstall: downloadUpdate != null ? true : (bool?)null) { Owner = this, Topmost = cfg.AlwaysOnTop };
        updateWindow.Closed += (_, _) => updateWindow = null;
        updateWindow.Show();
    }

    void OpenDriftStatus()
    {
        if (secureMode || desktopSessionSuspended) return;
        if (driftStatusWindow != null)
        {
            Native.KeepOnTop(new WindowInteropHelper(driftStatusWindow).Handle);
            return;
        }
        driftStatusWindow = new SoftKeyDriftStatusWindow(
            initialSnapshot: latestDriftSnapshot,
            refreshAsync: RefreshDriftStatusAsync,
            openUpdate: OpenUpdateSettings,
            openStartup: OpenStartupSettings) { Owner = this, Topmost = cfg.AlwaysOnTop };
        driftStatusWindow.Closed += (_, _) => driftStatusWindow = null;
        driftStatusWindow.Show();
    }

    internal void CheckDriftStatusOnMenuOpen()
    {
        if (driftStatusTimer == null || desktopSessionSuspended) return;
        if (latestDriftSnapshot != null && Environment.TickCount64 - lastDriftCheckTick < MenuOpenDriftCooldownMs) return;
        _ = RefreshDriftStatusAsync();
    }

    void ScheduleDriftCheck(TimeSpan delay)
    {
        if (driftStatusTimer == null) return;
        driftCheckDeferred = desktopSessionSuspended;
        if (driftCheckDeferred) return;
        driftStatusTimer.Interval = delay;
        driftStatusTimer.Start();
    }

    void ResumeDriftStatusChecks()
    {
        if (driftStatusTimer == null) return;
        if (driftCheckDeferred || driftStatusTimer.IsEnabled)
        {
            driftStatusTimer.Stop();
            bool recentSnapshot = latestDriftSnapshot != null && Environment.TickCount64 - lastDriftCheckTick < 30_000;
            ScheduleDriftCheck(recentSnapshot ? DriftCheckInterval : InitialDriftCheckDelay);
        }
    }

    async void CheckDriftStatusOnTimer(object sender, EventArgs e)
    {
        driftStatusTimer.Stop();
        if (desktopSessionSuspended)
        {
            driftCheckDeferred = true;
            return;
        }
        try { await RefreshDriftStatusAsync(); }
        catch (OperationCanceledException) when (updateCancellationDisposed || updateCancellation.IsCancellationRequested) { }
        catch (Exception ex) { Trace.TraceWarning("SoftKey drift status check failed ({0}).", ex.GetType().Name); }
    }

    internal Task<SoftKeyDriftStatus.Snapshot> RefreshDriftStatusAsync()
    {
        if (secureMode || updateCancellationDisposed || updateCancellation.IsCancellationRequested)
            return Task.FromResult(latestDriftSnapshot);
        if (pendingDriftCheck?.IsCompleted == false) return pendingDriftCheck;
        driftStatusTimer?.Stop();
        return pendingDriftCheck = ReadAndApplyDriftStatusAsync();
    }

    async Task<SoftKeyDriftStatus.Snapshot> ReadAndApplyDriftStatusAsync()
    {
        var settingsCopy = cfg.Clone();
        var reader = readDriftStatus ?? SoftKeyDriftStatus.Read;
        bool ensureEdgeLaunch = useInstalledLayout && readDriftStatus == null && !desktopSessionSuspended;
        var cancellation = updateCancellation.Token;
        try
        {
            var snapshot = await Task.Run(() =>
            {
                if (ensureEdgeLaunch) EdgeLaunch.EnsureRunning(cancellation);
                return reader(settingsCopy);
            });
            if (updateCancellationDisposed || updateCancellation.IsCancellationRequested) return latestDriftSnapshot;
            latestDriftSnapshot = snapshot;
            lastDriftCheckTick = Environment.TickCount64;
            RefreshUpdateIndicator();
            driftStatusWindow?.ApplySnapshot(snapshot);
            recoveryWindow?.RefreshStatus(BuildRecoveryStatus());
            return snapshot;
        }
        finally
        {
            if (!updateCancellationDisposed && !updateCancellation.IsCancellationRequested && driftStatusTimer != null)
                ScheduleDriftCheck(DriftCheckInterval);
        }
    }
}
