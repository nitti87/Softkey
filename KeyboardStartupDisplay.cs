using System;
using System.Windows;
using System.Windows.Interop;
using System.Threading;
using System.Windows.Threading;

// A failed dispatcher tick may never reschedule itself. A separate timer can
// rearm it once the dispatcher accepts work again. Never launch another process.
sealed class SignInMonitorRecovery : IDisposable
{
    readonly Dispatcher dispatcher;
    readonly Action recover;
    readonly Timer timer;
    long lastTick;
    int queued, stopped;

    public SignInMonitorRecovery(Dispatcher dispatcher, Action recover)
    {
        this.dispatcher = dispatcher;
        this.recover = recover;
        Pulse();
        timer = new Timer(_ => Check(Environment.TickCount64), null, 1000, 1000);
    }

    public void Pulse() => Interlocked.Exchange(ref lastTick, Environment.TickCount64);

    internal void Check(long now)
    {
        long observed = Interlocked.Read(ref lastTick);
        if (Volatile.Read(ref stopped) != 0 || now - observed < 5000 || dispatcher.HasShutdownStarted
            || Interlocked.CompareExchange(ref queued, 1, 0) != 0) return;
        try
        {
            dispatcher.BeginInvoke(DispatcherPriority.Send, new Action(() =>
            {
                try
                {
                    if (Volatile.Read(ref stopped) != 0 || observed != Interlocked.Read(ref lastTick)) return;
                    Pulse();
                    recover();
                }
                finally { Volatile.Write(ref queued, 0); }
            }));
        }
        catch (InvalidOperationException) when (dispatcher.HasShutdownStarted) { }
    }

    public void Dispose()
    {
        Interlocked.Exchange(ref stopped, 1);
        timer.Dispose();
    }
}

// Observe from the existing session monitor, after WPF has rendered on the right desktop.
sealed class KeyboardStartupDisplay
{
    readonly Window window;
    readonly Action shown;
    bool rendered, reported;

    public KeyboardStartupDisplay(Window window, Action shown)
    {
        this.window = window;
        this.shown = shown;
        window.ContentRendered += (_, _) => rendered = true;
    }

    public void Observe(bool active)
    {
        if (reported || !rendered || !active || !window.IsVisible || window.WindowState == WindowState.Minimized
            || !Native.WindowIsVisible(new WindowInteropHelper(window).Handle)) return;
        if (window is KeyboardWindow keyboard && !keyboard.CanReportStartup) return;
        reported = true;
        shown();
    }

    internal static bool VisibleOnMonitor(Window window, FrameworkElement keys)
    {
        if (!Native.GetWindowRect(new WindowInteropHelper(window).Handle, out var rect)
            || !WindowPositioning.TryWorkArea(rect, out var area)) return false;
        var topLeft = keys.PointToScreen(new Point());
        var bottomRight = keys.PointToScreen(new Point(keys.ActualWidth, keys.ActualHeight));
        return Math.Min(bottomRight.X, area.Right) - Math.Max(topLeft.X, area.Left) >= 64
            && Math.Min(bottomRight.Y, area.Bottom) - Math.Max(topLeft.Y, area.Top) >= 48;
    }
}
