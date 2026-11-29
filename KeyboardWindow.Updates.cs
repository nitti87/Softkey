using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Interop;
using System.Windows.Threading;

partial class KeyboardWindow
{
    const int WmPowerBroadcast = 0x0218;
    const int PbtApmResumeSuspend = 0x0007;
    const int PbtApmResumeAutomatic = 0x0012;
    const long MenuOpenCheckCooldownMs = 15_000;
    static readonly TimeSpan InitialUpdateDelay = TimeSpan.FromSeconds(2);
    static readonly TimeSpan PowerWakeRetryDelay = TimeSpan.FromSeconds(10);
    static readonly TimeSpan OfflineStatusInterval = TimeSpan.FromSeconds(10);
    static readonly TimeSpan UpdateCheckInterval = TimeSpan.FromMinutes(2);
    readonly CancellationTokenSource updateCancellation = new();
    Func<CancellationToken, Task<SoftKeyUpdates.Preview>> fetchUpdate;
    Func<bool> hasUpdateInternetAccess = SoftKeyUpdates.HasInternetAccess;
    DispatcherTimer updateTimer;
    HwndSource updatePowerSource;
    bool updateCheckDeferred;
    bool powerWakeRetryPending;
    long lastUpdateCheckTick = long.MinValue / 2;
    SoftKeyUpdateWindow updateWindow;
    SoftKeyUpdates.Preview availableUpdate;
    Task<SoftKeyUpdates.Preview> pendingUpdateCheck;

    internal void EnableUpdateChecks(Func<CancellationToken, Task<SoftKeyUpdates.Preview>> fetch = null, Func<bool> hasInternetAccess = null)
    {
        if (secureMode || updateTimer != null || (fetch == null && !SoftKeyUpdates.CanInstall)) return;
        fetchUpdate = fetch ?? SoftKeyUpdates.CheckAsync;
        hasUpdateInternetAccess = hasInternetAccess ?? SoftKeyUpdates.HasInternetAccess;
        updateTimer = new DispatcherTimer(DispatcherPriority.Background);
        updateTimer.Tick += CheckForUpdateOnTimer;
        AttachUpdatePowerHook();
        SourceInitialized += AttachUpdatePowerHookOnSourceInitialized;
        Closed += (_, _) =>
        {
            SourceInitialized -= AttachUpdatePowerHookOnSourceInitialized;
            updatePowerSource?.RemoveHook(ObserveUpdatePowerMessage);
            updatePowerSource = null;
            updateTimer.Stop();
            updateTimer.Tick -= CheckForUpdateOnTimer;
            updateCancellation.Cancel();
            updateCancellation.Dispose();
        };
        ScheduleUpdateCheck(InitialUpdateDelay);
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
        if (updateTimer == null || desktopSessionSuspended || availableUpdate != null
            || pendingUpdateCheck?.IsCompleted == false) return;
        if (Environment.TickCount64 - lastUpdateCheckTick < MenuOpenCheckCooldownMs) return;
        ScheduleUpdateCheck(TimeSpan.FromMilliseconds(1));
    }

    void ScheduleUpdateCheck(TimeSpan delay)
    {
        updateCheckDeferred = desktopSessionSuspended;
        if (updateCheckDeferred) return;
        updateTimer.Interval = delay;
        updateTimer.Start();
    }

    void ResumeUpdateChecks()
    {
        if (updateCheckDeferred || updateTimer?.IsEnabled == true)
        {
            updateTimer.Stop();
            ScheduleUpdateCheck(InitialUpdateDelay);
        }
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
        if (pendingUpdateCheck?.IsCompleted == false) return pendingUpdateCheck;
        updateTimer?.Stop();
        if (!hasUpdateInternetAccess())
        {
            if (updateTimer != null) ScheduleUpdateCheck(OfflineStatusInterval);
            return Task.FromException<SoftKeyUpdates.Preview>(new SoftKeyUpdates.OfflineException());
        }
        return pendingUpdateCheck = FetchAndDisplayUpdateAsync();
    }

    async Task<SoftKeyUpdates.Preview> FetchAndDisplayUpdateAsync()
    {
        var cancel = updateCancellation.Token;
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
        finally
        {
            if (!cancel.IsCancellationRequested && updateTimer != null)
            {
                var nextDelay = !succeeded && powerWakeRetryPending ? PowerWakeRetryDelay : UpdateCheckInterval;
                powerWakeRetryPending = false;
                ScheduleUpdateCheck(nextDelay);
            }
        }
    }

    void OpenUpdateSettings()
    {
        if (secureMode || desktopSessionSuspended) return;
        if (updateWindow != null) { Native.KeepOnTop(new WindowInteropHelper(updateWindow).Handle); return; }
        updateWindow = new SoftKeyUpdateWindow(availableUpdate, CheckForUpdateAsync, async (preview, progress) =>
        {
            string package = await SoftKeyUpdates.DownloadAsync(preview, progress, updateCancellation.Token);
            if (desktopSessionSuspended || !DesktopContext.IsCurrentInputDesktop || !CancelMouseAction() || !ReleaseHeldModifiers() || !SaveSettings())
                throw new InvalidOperationException("Uppdatera från det aktiva Windows-skrivbordet.");
            progress.Report(new SoftKeyUpdates.Progress(59, "Väntar på Windows godkännande", "Bekräfta i Windows för att fortsätta installationen."));
            var dialog = updateWindow;
            await SoftKeyUpdates.StartInstallAsync(preview, package, dialog.Left, dialog.Top, Math.Max(280, dialog.ActualWidth - 18));
            _ = Dispatcher.BeginInvoke(new Action(CloseForDesktopTransition), DispatcherPriority.ApplicationIdle);
        }) { Owner = this, Topmost = cfg.AlwaysOnTop };
        updateWindow.Closed += (_, _) => updateWindow = null;
        updateWindow.Show();
    }
}
