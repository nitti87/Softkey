using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

// The worker and the Startup preview share this passive display. Only the worker can launch SoftKey.
sealed class EdgeLaunchFlyout : Window
{
    const int CardWidth = 224, CardHeight = 62;
    readonly Border marker = new()
    {
        Background = new SolidColorBrush(Color.FromArgb(0x6A, 0x49, 0x9D, 0xDF)),
        BorderBrush = SoftKeyPopupDesign.ActionBorder, BorderThickness = new Thickness(1.5),
        CornerRadius = new CornerRadius(5)
    };
    readonly TextBlock label = new()
    {
        FontSize = 14, FontWeight = FontWeights.SemiBold, Text = "Starta SoftKey"
    };
    readonly TextBlock remaining = new()
    {
        FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.Accent,
        VerticalAlignment = VerticalAlignment.Center
    };
    readonly ProgressBar progress = new()
    {
        Minimum = 0, Maximum = 1, Height = 5, Margin = new Thickness(0, 7, 0, 0),
        Template = SoftKeyPopupDesign.ProgressTemplate, BorderThickness = new Thickness(0),
        Foreground = SoftKeyPopupDesign.Accent, Background = SoftKeyKeyDesign.TraySurface
    };
    readonly Viewbox card;
    int duration;

    internal EdgeLaunchFlyout()
    {
        Title = "Starta SoftKey";
        ShowActivated = ShowInTaskbar = false;
        Topmost = true;
        SoftKeyPopupDesign.ConfigureWindow(this);
        SizeToContent = SizeToContent.Manual;
        WindowStartupLocation = WindowStartupLocation.Manual;
        SourceInitialized += (_, _) => Native.MakePassiveOverlay(new WindowInteropHelper(this).Handle);

        var icon = new Border
        {
            Width = 38, Height = 38, CornerRadius = new CornerRadius(9),
            Margin = new Thickness(0, 0, 10, 0), Background = SoftKeyPopupDesign.ActionSurface,
            Child = new Image { Width = 24, Height = 24, Source = DragKeySymbols.KeyboardImage(24, SoftKeyPopupDesign.Accent) }
        };
        DockPanel.SetDock(remaining, Dock.Right);
        Typography.SetNumeralAlignment(remaining, FontNumeralAlignment.Tabular);
        var header = new DockPanel { Children = { remaining, label } };
        var details = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { header, progress } };
        var face = new Border
        {
            Width = CardWidth, Height = CardHeight, CornerRadius = new CornerRadius(12),
            Background = SoftKeyPopupDesign.CardSurface, BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1), Padding = new Thickness(11, 0, 11, 0),
            Child = new DockPanel { Children = { icon, details } }
        };
        var shadow = new Border
        {
            CornerRadius = face.CornerRadius, Background = face.Background,
            Effect = new DropShadowEffect
            {
                Color = ((SolidColorBrush)SoftKeyPopupDesign.PrimaryText).Color,
                Opacity = 0.22, BlurRadius = 10, ShadowDepth = 2, Direction = 270
            }
        };
        card = new Viewbox { Child = new Grid { Children = { shadow, face } }, StretchDirection = StretchDirection.DownOnly };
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
        var work = Local(area);
        var zone = Local(settings.Target(area));
        var info = CardBounds(work, zone, settings.Position);
        var bounds = Rect.Union(zone, info);
        bounds.Inflate(10, 10);
        bounds.Intersect(work);
        void Place(FrameworkElement element, Rect rect)
        {
            element.Width = rect.Width;
            element.Height = rect.Height;
            Canvas.SetLeft(element, rect.X - bounds.X);
            Canvas.SetTop(element, rect.Y - bounds.Y);
        }
        duration = settings.HoldMilliseconds;
        Place(marker, zone);
        Place(card, info);
        Width = bounds.Width;
        Height = bounds.Height;
        UpdateLayout();
        return Native.ResizeWithoutActivation(handle, area.Left + (int)Math.Round(bounds.Left * sx),
            area.Top + (int)Math.Round(bounds.Top * sy), (int)Math.Round(Width * sx), (int)Math.Round(Height * sy));
    }

    internal void UpdateCountdown(int elapsed, bool paused = false)
    {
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
}
