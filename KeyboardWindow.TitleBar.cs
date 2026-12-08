using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;

// Custom Varm Sten & Skiffer desktop title bar for KeyboardWindow.
partial class KeyboardWindow
{
    const double DesktopTitleBarHeight = 36;
    const double DesktopTitleBarDividerHeight = 1;
    const double DesktopTitleBarTotalHeight = DesktopTitleBarHeight + DesktopTitleBarDividerHeight;
    const double DesktopTitleBarResizeStripDip = 5;

    static readonly Brush TitleBarDragGripBrush = FrozenBrush(0xC0, 0xBB, 0xB0);
    static readonly Brush TitleBarClosePressedBrush = FrozenBrush(0x72, 0x20, 0x17);
    static readonly Geometry KeyboardOutlineGlyph = FrozenGeometry(
        "M 1.8,4.2 Q 1.8,3 3,3 H 13 Q 14.2,3 14.2,4.2 V 11.8 Q 14.2,13 13,13 H 3 Q 1.8,13 1.8,11.8 Z " +
        "M 4.2,6.2 H 5.4 M 7.4,6.2 H 8.6 M 10.6,6.2 H 11.8 M 5.2,10.2 H 10.8");
    static readonly Geometry MinimizeCaptionGlyph = FrozenGeometry("M 1,5.5 H 11");
    static readonly Geometry CloseCaptionGlyph = FrozenGeometry("M 1.5,1.5 L 10.5,10.5 M 10.5,1.5 L 1.5,10.5");
    static readonly ControlTemplate TitleBarButtonTemplate = KeyButtonTemplate(cornerRadius: 7);

    StackPanel desktopTitleBar;
    Grid desktopTitleBarSurface;
    Button desktopMinimizeButton, desktopCloseButton;
    Grid desktopBodyRoot;

    bool IsDesktopTitleBarVisible => !secureMode && desktopTitleBar?.Visibility == Visibility.Visible;
    double DesktopTitleBarVisibleHeight => IsDesktopTitleBarVisible ? DesktopTitleBarTotalHeight : 0;

    static Brush FrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    UIElement BuildDesktopTitleBar()
    {
        desktopTitleBarSurface = new Grid
        {
            Height = DesktopTitleBarHeight,
            Background = SoftKeyPopupDesign.TitleBarSurface,
            SnapsToDevicePixels = true,
            UseLayoutRounding = true
        };
        TextOptions.SetTextFormattingMode(desktopTitleBarSurface, TextFormattingMode.Display);
        TextOptions.SetTextRenderingMode(desktopTitleBarSurface, TextRenderingMode.Grayscale);

        var identity = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 0, 0, 0),
            IsHitTestVisible = false
        };
        identity.Children.Add(new Border
        {
            Width = 22,
            Height = 22,
            CornerRadius = new CornerRadius(6),
            Background = SoftKeyKeyDesign.AccentFace,
            BorderBrush = SoftKeyKeyDesign.SlateOutline,
            BorderThickness = new Thickness(1),
            SnapsToDevicePixels = true,
            Child = new Viewbox
            {
                Width = 13,
                Height = 13,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new Path
                {
                    Width = 16,
                    Height = 16,
                    Data = KeyboardOutlineGlyph,
                    Stroke = SoftKeyKeyDesign.SlateAccent,
                    StrokeThickness = 1.5,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    StrokeLineJoin = PenLineJoin.Round
                }
            }
        });
        identity.Children.Add(new TextBlock
        {
            Text = "SoftKey",
            FontSize = 12.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.PrimaryText,
            Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        });
        desktopTitleBarSurface.Children.Add(identity);

        desktopTitleBarSurface.Children.Add(new Border
        {
            Width = 38,
            Height = 4,
            CornerRadius = new CornerRadius(2),
            Background = TitleBarDragGripBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        });

        desktopMinimizeButton = CreateTitleBarCaptionButton("Minimera", MinimizeCaptionGlyph, destructive: false, OnDesktopMinimizeClick);
        desktopCloseButton = CreateTitleBarCaptionButton("Stäng", CloseCaptionGlyph, destructive: true, OnDesktopCloseClick);
        var captionButtons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 9, 0),
            Children =
            {
                desktopMinimizeButton,
                new FrameworkElement { Width = 4 },
                desktopCloseButton
            }
        };
        desktopTitleBarSurface.Children.Add(captionButtons);

        var divider = new Border
        {
            Height = DesktopTitleBarDividerHeight,
            Background = SoftKeyKeyDesign.MutedDivider,
            IsHitTestVisible = false,
            SnapsToDevicePixels = true
        };
        desktopTitleBar = new StackPanel { Children = { desktopTitleBarSurface, divider } };
        return desktopTitleBar;
    }

    Button CreateTitleBarCaptionButton(string label, Geometry glyph, bool destructive, Action onClick)
    {
        var button = new Button
        {
            Width = 40,
            Height = 26,
            Background = Brushes.Transparent,
            BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(1),
            Foreground = SoftKeyPopupDesign.PrimaryText,
            Padding = new Thickness(0),
            Focusable = false,
            ToolTip = label,
            Template = TitleBarButtonTemplate
        };
        AutomationProperties.SetName(button, label);

        var glyphPath = new Path
        {
            Width = 12,
            Height = 12,
            Stretch = Stretch.None,
            Data = glyph,
            StrokeThickness = 1.5,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };
        glyphPath.SetBinding(Shape.StrokeProperty, new Binding("Foreground")
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Button), 1)
        });
        button.Content = glyphPath;

        void ApplyState(bool hovered, bool pressed, bool animate = true)
        {
            Brush nextBg = pressed
                ? (destructive ? TitleBarClosePressedBrush : SoftKeyPopupDesign.ActionPressed)
                : hovered
                    ? (destructive ? SoftKeyPopupDesign.ErrorText : SoftKeyKeyDesign.AccentFace)
                    : Brushes.Transparent;
            Brush nextBorder = pressed
                ? (destructive ? TitleBarClosePressedBrush : SoftKeyKeyDesign.SlateOutline)
                : hovered
                    ? (destructive ? SoftKeyPopupDesign.ErrorText : SoftKeyKeyDesign.SlateOutline)
                    : Brushes.Transparent;
            Brush nextFg = (hovered || pressed)
                ? (destructive ? SoftKeyPopupDesign.OnAccentText : SoftKeyKeyDesign.SlateAccentText)
                : SoftKeyPopupDesign.PrimaryText;
            SoftKeyHoverTransition.Apply(button, BackgroundProperty, nextBg, animate);
            SoftKeyHoverTransition.Apply(button, BorderBrushProperty, nextBorder, animate);
            button.Foreground = nextFg;
        }

        button.MouseEnter += (_, _) => { if (button.IsEnabled) ApplyState(true, button.IsPressed); };
        button.PreviewMouseLeftButtonDown += (_, _) => { if (button.IsEnabled) ApplyState(true, true, animate: false); };
        button.PreviewMouseLeftButtonUp += (_, _) => { if (button.IsEnabled) ApplyState(button.IsMouseOver, false); };
        button.MouseLeave += (_, _) => ApplyState(false, false);
        button.Click += (_, _) => onClick();
        return button;
    }

    void OnDesktopMinimizeClick()
    {
        if (mainWindowActionsLocked || desktopSessionSuspended) return;
        CloseMenu();
        WindowState = WindowState.Minimized;
    }

    void OnDesktopCloseClick()
    {
        if (mainWindowActionsLocked || desktopSessionSuspended) return;
        Close();
    }

    void SetDesktopTitleBarButtonsAvailable(bool available)
    {
        if (desktopMinimizeButton == null || desktopCloseButton == null) return;
        foreach (var button in new[] { desktopMinimizeButton, desktopCloseButton })
        {
            button.IsEnabled = available;
            button.Opacity = available ? 1 : 0.42;
            if (!available)
            {
                SoftKeyHoverTransition.Apply(button, BackgroundProperty, Brushes.Transparent, animate: false);
                SoftKeyHoverTransition.Apply(button, BorderBrushProperty, Brushes.Transparent, animate: false);
                button.Foreground = SoftKeyPopupDesign.PrimaryText;
            }
        }
    }

    bool IsDesktopTitleBarButtonAt(Point screen)
        => IsDesktopTitleBarVisible && (IsPointInside(desktopMinimizeButton, screen) || IsPointInside(desktopCloseButton, screen));

    bool IsPointOnDesktopTitleBar(Point screen)
        => IsDesktopTitleBarVisible && IsPointInside(desktopTitleBarSurface, screen);

    int HitTestDesktopTitleBar(IntPtr window, Native.POINT pointer)
    {
        Point screen = new(pointer.X, pointer.Y);
        if (IsDesktopTitleBarButtonAt(screen)) return Native.HtClient;
        var resizeFrame = compactFrame;
        if (IsDesktopTitleBarVisible)
        {
            double scale = VisualTreeHelper.GetDpi(this).DpiScaleY;
            int topStrip = Math.Max(4, (int)Math.Round(DesktopTitleBarResizeStripDip * scale, MidpointRounding.AwayFromZero));
            resizeFrame.Top = -Math.Min(Math.Abs(compactFrame.Top), topStrip);
        }
        int edge = Native.HitTestResizeBorder(window, pointer, resizeFrame);
        if (edge != 0)
        {
            if (!IsDesktopTitleBarVisible && edge == Native.HtTop && IsDesktopHeaderAt(screen))
                return Native.HtClient;
            return edge;
        }
        if (IsPointOnDesktopTitleBar(screen)) return Native.HtCaption;
        return 0;
    }
}
