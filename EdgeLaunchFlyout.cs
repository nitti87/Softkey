using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;

// The worker and the Startup preview share this passive display. Only the worker can launch SoftKey.
sealed class EdgeLaunchFlyout : Window
{
    const int CardWidth = EdgeStartupCard.SmallWidth, CardHeight = EdgeStartupCard.SmallHeight;
    readonly Border marker = new()
    {
        Background = new SolidColorBrush(Color.FromArgb(0x6A, 0x49, 0x9D, 0xDF)),
        BorderBrush = SoftKeyPopupDesign.ActionBorder, BorderThickness = new Thickness(1.5),
        CornerRadius = new CornerRadius(5)
    };
    readonly EdgeStartupCard surface = new();
    readonly Viewbox card;
    readonly TextBlock label, remaining;
    readonly ProgressBar progress;
    Rect work, zone, origin, bounds;
    Native.RECT pixels;
    int duration;
    internal const int TransitionMs = 480;
    static readonly DependencyProperty TravelProperty = DependencyProperty.Register(
        "Travel", typeof(double), typeof(EdgeLaunchFlyout),
        new PropertyMetadata(0d, (obj, args) => ((EdgeLaunchFlyout)obj).ArrangeTransition((double)args.NewValue)));

    internal EdgeLaunchFlyout()
    {
        Title = "Starta SoftKey";
        ShowActivated = ShowInTaskbar = false;
        Topmost = true;
        SoftKeyPopupDesign.ConfigureWindow(this);
        SizeToContent = SizeToContent.Manual;
        WindowStartupLocation = WindowStartupLocation.Manual;
        SourceInitialized += (_, _) => Native.MakePassiveOverlay(new WindowInteropHelper(this).Handle);

        label = surface.Heading;
        remaining = surface.Remaining;
        progress = surface.Progress;
        surface.Countdown();
        card = new Viewbox { Child = surface, StretchDirection = StretchDirection.DownOnly };
        Content = new Canvas { Children = { marker, card }, IsHitTestVisible = false };
    }

    // Keep the marker at the exact hit area, with the readable card alongside it.
    internal static Rect CardBounds(Rect work, Rect zone, EdgeLaunchPosition position)
    {
        const double gap = 10;
        bool left = position is EdgeLaunchPosition.Left or EdgeLaunchPosition.TopLeft or EdgeLaunchPosition.BottomLeft;
        bool right = position is EdgeLaunchPosition.Right or EdgeLaunchPosition.TopRight or EdgeLaunchPosition.BottomRight;
        bool top = position is EdgeLaunchPosition.Top or EdgeLaunchPosition.TopLeft or EdgeLaunchPosition.TopRight;
        bool bottom = position is EdgeLaunchPosition.Bottom or EdgeLaunchPosition.BottomLeft or EdgeLaunchPosition.BottomRight;
        bool beside = (left || right) && (!(top || bottom) || work.Width >= CardWidth + zone.Width + 2 * gap);
        double width = Math.Min(CardWidth, Math.Max(1, work.Width - 2 * gap - (beside ? zone.Width : 0)));
        double height = Math.Min(CardHeight, Math.Max(1, work.Height - 2 * gap - (beside ? 0 : zone.Height)));
        double dx = gap + (beside ? zone.Width : 0), dy = gap + (beside ? 0 : zone.Height);
        double x = left ? work.Left + dx : right ? work.Right - width - dx : work.Left + (work.Width - width) / 2;
        double y = top ? work.Top + dy : bottom ? work.Bottom - height - dy : work.Top + (work.Height - height) / 2;
        return new Rect(x, y, width, height);
    }

    internal bool Position(Native.RECT area, EdgeLaunchSettings settings)
    {
        var handle = new WindowInteropHelper(this).EnsureHandle();
        if (!Native.MoveWithoutActivation(handle, area.Left, area.Top)) return false;
        var dpi = VisualTreeHelper.GetDpi(this);
        double sx = dpi.DpiScaleX, sy = dpi.DpiScaleY;
        Rect Local(Native.RECT r) => new((r.Left - area.Left) / sx, (r.Top - area.Top) / sy,
            (r.Right - r.Left) / sx, (r.Bottom - r.Top) / sy);
        pixels = area;
        work = Local(area);
        zone = Local(settings.Target(area));
        origin = CardBounds(work, zone, settings.Position);
        duration = settings.HoldMilliseconds;
        return SetBounds(Rect.Union(zone, origin));
    }

    void Place(FrameworkElement element, Rect rect)
    {
        element.Width = rect.Width;
        element.Height = rect.Height;
        Canvas.SetLeft(element, rect.X - bounds.X);
        Canvas.SetTop(element, rect.Y - bounds.Y);
    }

    bool SetBounds(Rect extent)
    {
        var handle = new WindowInteropHelper(this).Handle;
        var dpi = VisualTreeHelper.GetDpi(this);
        double sx = dpi.DpiScaleX, sy = dpi.DpiScaleY;
        var area = pixels;
        bounds = extent;
        bounds.Inflate(EdgeStartupCard.Shadow, EdgeStartupCard.Shadow);
        bounds.Intersect(work);
        Place(marker, zone);
        Place(card, origin);
        Width = bounds.Width;
        Height = bounds.Height;
        UpdateLayout();
        return Native.ResizeWithoutActivation(handle, area.Left + (int)Math.Round(bounds.Left * sx),
            area.Top + (int)Math.Round(bounds.Top * sy), (int)Math.Round(Width * sx), (int)Math.Round(Height * sy));
    }

    internal void UpdateCountdown(int elapsed, bool paused = false)
    {
        if (remaining.Visibility != Visibility.Visible) ResetStatus();
        int ms = Math.Max(0, duration - elapsed);
        remaining.Text = EdgeLaunchSettings.Seconds(Math.Min(duration, (ms + 99) / 100 * 100));
        label.Text = paused ? "Pausad" : "Starta SoftKey";
        double value = 1 - (double)ms / duration;
        if (paused || !SystemParameters.ClientAreaAnimation)
        {
            if (progress.HasAnimatedProperties) progress.BeginAnimation(RangeBase.ValueProperty, null);
            progress.Value = value;
        }
        else if (elapsed == 0 || !progress.HasAnimatedProperties)
        {
            progress.BeginAnimation(RangeBase.ValueProperty, new DoubleAnimation(value, 1, TimeSpan.FromMilliseconds(ms)));
        }
    }

    internal static Rect CenterBounds(Rect work)
    {
        const double padding = 2 * EdgeStartupCard.Shadow;
        double scale = Math.Min(1, Math.Min(work.Width / (EdgeStartupCard.FullWidth + padding),
            work.Height / (EdgeStartupCard.FullHeight + padding)));
        double w = EdgeStartupCard.FullWidth * scale, h = EdgeStartupCard.FullHeight * scale;
        return new Rect(work.Left + (work.Width - w) / 2, work.Top + (work.Height - h) / 2, w, h);
    }

    void ArrangeTransition(double t)
    {
        var target = CenterBounds(work);
        double grow = Math.Clamp((t - .32) / .68, 0, 1);
        grow = grow * grow * (3 - 2 * grow);
        double w = origin.Width + (target.Width - origin.Width) * grow;
        double h = origin.Height + (target.Height - origin.Height) * grow;
        double cx = origin.X + origin.Width / 2, cy = origin.Y + origin.Height / 2;
        cx += (work.Width / 2 - cx) * t;
        cy += (work.Height / 2 - cy) * t;
        surface.Expand(grow);
        marker.Opacity = Math.Max(0, 1 - 2 * t);
        Place(card, new Rect(cx - w / 2, cy - h / 2, w, h));
    }

    internal void ShowStarting()
    {
        surface.Starting();
        // Keep the native window stationary throughout the motion, including on fractional DPI.
        SetBounds(Rect.Union(Rect.Union(zone, origin), CenterBounds(work)));
        if (!IsVisible) Show();
        if (SystemParameters.ClientAreaAnimation)
            BeginAnimation(TravelProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(TransitionMs))
                { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut } });
        else SetValue(TravelProperty, 1d);
    }

    internal void ShowRetry(int attempt, bool timedOut) => surface.Starting(attempt, timedOut);
    internal void ShowSafeMode() => surface.SafeMode();
    internal void ShowLaunchProblem(bool timedOut) => surface.Problem(timedOut);

    internal void ResetStatus()
    {
        BeginAnimation(TravelProperty, null);
        SetValue(TravelProperty, 0d);
        marker.Opacity = 1;
        Place(card, origin);
        surface.Countdown();
    }
}
