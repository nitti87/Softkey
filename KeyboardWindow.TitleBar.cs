using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

// Custom Varm Sten & Skiffer desktop title bar for KeyboardWindow.
partial class KeyboardWindow
{
    const double DesktopTitleBarHeight = 36;
    const double DesktopTitleBarDividerHeight = 1;
    const double DesktopTitleBarTotalHeight = DesktopTitleBarHeight + DesktopTitleBarDividerHeight;
    const double DesktopTitleBarResizeStripDip = 5;

    static readonly Brush TitleBarDragGripBrush = SoftKeyTheme.Paint(0xB9B9B4, 0x8D9EB5);
    static readonly Brush TitleBarDragGripHoverBrush = SoftKeyTheme.Paint(0xB9B9B4, 0x96D3FF, ThemeInk.Accent);
    static readonly Brush TitleBarIconStroke = SoftKeyTheme.Paint(0x285879, 0x96D3FF, ThemeInk.IconAccent);
    static readonly Brush TitleBarHoverOverlayBrush = SoftKeyTheme.Paint(Color.FromArgb(0, 0, 0, 0), SoftKeyTheme.Rgb(0x262F3B), ThemeInk.Accent);
    static readonly Brush DesktopWin11InnerRimBrush = SoftKeyTheme.Paint(Color.FromArgb(0, 0, 0, 0), Color.FromArgb(0x52, 0x8A, 0x9F, 0xBA));
    static readonly Brush DesktopWin10OuterRimBrush = SoftKeyTheme.Paint(Color.FromArgb(0, 0, 0, 0), SoftKeyTheme.Rgb(0x627288));
    static readonly Brush DesktopTopSheenBrush = SoftKeyTheme.Paint(Color.FromArgb(0, 255, 255, 255), Color.FromArgb(0x16, 255, 255, 255));
    static readonly Brush DesktopEdgeHoverBrush = SoftKeyTheme.Paint(Color.FromArgb(0, 0, 0, 0), SoftKeyTheme.Rgb(0x72B2E4), ThemeInk.Accent);
    static readonly Brush DesktopCornerHoverBrush = SoftKeyTheme.Paint(Color.FromArgb(0, 0, 0, 0), SoftKeyTheme.Rgb(0x96D3FF), ThemeInk.Accent);
    static readonly Brush TitleBarClosePressedBrush = SoftKeyButtonDesign.DestructivePressed;
    static readonly Geometry KeyboardOutlineGlyph = FrozenGeometry(
        "M 1.8,4.2 Q 1.8,3 3,3 H 13 Q 14.2,3 14.2,4.2 V 11.8 Q 14.2,13 13,13 H 3 Q 1.8,13 1.8,11.8 Z " +
        "M 4.2,6.2 H 5.4 M 7.4,6.2 H 8.6 M 10.6,6.2 H 11.8 M 5.2,10.2 H 10.8");
    static readonly Geometry MinimizeCaptionGlyph = FrozenGeometry("M 1,5.5 H 11");
    static readonly Geometry CloseCaptionGlyph = FrozenGeometry("M 1.5,1.5 L 10.5,10.5 M 10.5,1.5 L 1.5,10.5");
    static readonly ControlTemplate TitleBarButtonTemplate = KeyButtonTemplate(cornerRadius: 7);

    StackPanel desktopTitleBar;
    Grid desktopTitleBarSurface;
    Border desktopTitleBarHoverOverlay, desktopTitleBarDragPill;
    Border desktopTopEdgeHighlight, desktopBottomEdgeHighlight, desktopLeftEdgeHighlight, desktopRightEdgeHighlight;
    Border desktopTopLeftCornerHighlight, desktopTopRightCornerHighlight, desktopBottomLeftCornerHighlight, desktopBottomRightCornerHighlight;
    bool trackingNonClientLeave;
    int desktopHoverHitTest;
    (bool TitleHovered, WindowResizeEdges Edges)? appliedDesktopFrameHover;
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

        desktopTitleBarHoverOverlay = new Border
        {
            Background = TitleBarHoverOverlayBrush,
            Opacity = 0,
            IsHitTestVisible = false
        };
        desktopTitleBarSurface.Children.Add(desktopTitleBarHoverOverlay);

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
            SnapsToDevicePixels = true,
            Child = new Viewbox
            {
                Width = 19,
                Height = 19,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new Path
                {
                    Width = 16,
                    Height = 16,
                    Data = KeyboardOutlineGlyph,
                    Stroke = TitleBarIconStroke,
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

        desktopTitleBarDragPill = new Border
        {
            Width = SoftKeyTheme.Dark ? 44 : 38,
            Height = 4,
            CornerRadius = new CornerRadius(2),
            Background = TitleBarDragGripBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };
        desktopTitleBarSurface.Children.Add(desktopTitleBarDragPill);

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

    UIElement BuildDesktopWindowChrome(UIElement shell)
    {
        bool win11 = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000);
        var desktopOuterRim = new Border
        {
            IsHitTestVisible = false,
            BorderThickness = new Thickness(1),
            CornerRadius = win11 ? new CornerRadius(7) : new CornerRadius(0),
            BorderBrush = win11 ? DesktopWin11InnerRimBrush : DesktopWin10OuterRimBrush
        };
        var desktopTopSheen = new Border
        {
            IsHitTestVisible = false,
            Height = 1,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(6, 1, 6, 0),
            Background = DesktopTopSheenBrush
        };

        desktopTopEdgeHighlight = CreateEdgeHighlight(HorizontalAlignment.Stretch, VerticalAlignment.Top, double.NaN, 2, new Thickness(7, 0, 7, 0));
        desktopBottomEdgeHighlight = CreateEdgeHighlight(HorizontalAlignment.Stretch, VerticalAlignment.Bottom, double.NaN, 2, new Thickness(7, 0, 7, 0));
        desktopLeftEdgeHighlight = CreateEdgeHighlight(HorizontalAlignment.Left, VerticalAlignment.Stretch, 2, double.NaN, new Thickness(0, 7, 0, 7));
        desktopRightEdgeHighlight = CreateEdgeHighlight(HorizontalAlignment.Right, VerticalAlignment.Stretch, 2, double.NaN, new Thickness(0, 7, 0, 7));

        desktopTopLeftCornerHighlight = CreateCornerHighlight(HorizontalAlignment.Left, VerticalAlignment.Top, new Thickness(2, 2, 0, 0), new CornerRadius(7, 0, 0, 0));
        desktopTopRightCornerHighlight = CreateCornerHighlight(HorizontalAlignment.Right, VerticalAlignment.Top, new Thickness(0, 2, 2, 0), new CornerRadius(0, 7, 0, 0));
        desktopBottomLeftCornerHighlight = CreateCornerHighlight(HorizontalAlignment.Left, VerticalAlignment.Bottom, new Thickness(2, 0, 0, 2), new CornerRadius(0, 0, 0, 7));
        desktopBottomRightCornerHighlight = CreateCornerHighlight(HorizontalAlignment.Right, VerticalAlignment.Bottom, new Thickness(0, 0, 2, 2), new CornerRadius(0, 0, 7, 0));

        var chrome = new Grid { SnapsToDevicePixels = true, UseLayoutRounding = true };
        chrome.Children.Add(shell);
        chrome.Children.Add(desktopOuterRim);
        chrome.Children.Add(desktopTopSheen);
        chrome.Children.Add(desktopTopEdgeHighlight);
        chrome.Children.Add(desktopBottomEdgeHighlight);
        chrome.Children.Add(desktopLeftEdgeHighlight);
        chrome.Children.Add(desktopRightEdgeHighlight);
        chrome.Children.Add(desktopTopLeftCornerHighlight);
        chrome.Children.Add(desktopTopRightCornerHighlight);
        chrome.Children.Add(desktopBottomLeftCornerHighlight);
        chrome.Children.Add(desktopBottomRightCornerHighlight);
        return chrome;
    }

    static Border CreateEdgeHighlight(HorizontalAlignment horizontal, VerticalAlignment vertical, double width, double height, Thickness margin) => new()
    {
        HorizontalAlignment = horizontal,
        VerticalAlignment = vertical,
        Width = width,
        Height = height,
        Margin = margin,
        CornerRadius = new CornerRadius(1),
        Background = DesktopEdgeHoverBrush,
        Opacity = 0,
        IsHitTestVisible = false
    };

    static Border CreateCornerHighlight(HorizontalAlignment horizontal, VerticalAlignment vertical, Thickness thickness, CornerRadius radius) => new()
    {
        HorizontalAlignment = horizontal,
        VerticalAlignment = vertical,
        Width = 14,
        Height = 14,
        BorderThickness = thickness,
        CornerRadius = radius,
        BorderBrush = DesktopCornerHoverBrush,
        Opacity = 0,
        IsHitTestVisible = false
    };

    void SetDesktopFrameHover(int hitTest)
    {
        desktopHoverHitTest = hitTest;
        RefreshDesktopFrameHover(animate: true);
    }

    void RefreshDesktopFrameTheme()
    {
        appliedDesktopFrameHover = null;
        if (!SoftKeyTheme.Dark) desktopHoverHitTest = 0;
        RefreshDesktopFrameHover(animate: false);
    }

    void RefreshDesktopFrameHover(bool animate = true)
    {
        if (desktopTitleBarDragPill == null) return;
        bool active = SoftKeyTheme.Dark && !secureMode && !safeDesktop && !mainWindowActionsLocked
            && !desktopSessionSuspended && WindowState == WindowState.Normal;
        WindowResizeEdges edges = active
            ? (windowResizeEdges != WindowResizeEdges.None ? windowResizeEdges : WindowResizeGeometry.FromHitTest(desktopHoverHitTest))
            : WindowResizeEdges.None;
        bool titleHovered = active && IsDesktopTitleBarVisible && edges == WindowResizeEdges.None
            && (desktopHoverHitTest == Native.HtCaption || (mouseActions.IsWindowDragging && draggedWindow == this));
        if (appliedDesktopFrameHover == (titleHovered, edges)) return;
        appliedDesktopFrameHover = (titleHovered, edges);

        AnimateFrameDouble(desktopTitleBarHoverOverlay, OpacityProperty, titleHovered ? 1.0 : 0.0, animate);
        AnimateFrameDouble(desktopTitleBarDragPill, WidthProperty, titleHovered ? 56.0 : (SoftKeyTheme.Dark ? 44.0 : 38.0), animate);
        desktopTitleBarDragPill.Background = titleHovered ? TitleBarDragGripHoverBrush : TitleBarDragGripBrush;

        AnimateFrameDouble(desktopTopEdgeHighlight, OpacityProperty, edges.HasFlag(WindowResizeEdges.Top) ? 1.0 : titleHovered ? 0.85 : 0.0, animate);
        AnimateFrameDouble(desktopBottomEdgeHighlight, OpacityProperty, edges.HasFlag(WindowResizeEdges.Bottom) ? 1.0 : 0.0, animate);
        AnimateFrameDouble(desktopLeftEdgeHighlight, OpacityProperty, edges.HasFlag(WindowResizeEdges.Left) ? 1.0 : 0.0, animate);
        AnimateFrameDouble(desktopRightEdgeHighlight, OpacityProperty, edges.HasFlag(WindowResizeEdges.Right) ? 1.0 : 0.0, animate);

        AnimateFrameDouble(desktopTopLeftCornerHighlight, OpacityProperty, edges.HasFlag(WindowResizeEdges.Top | WindowResizeEdges.Left) ? 1.0 : 0.0, animate);
        AnimateFrameDouble(desktopTopRightCornerHighlight, OpacityProperty, edges.HasFlag(WindowResizeEdges.Top | WindowResizeEdges.Right) ? 1.0 : 0.0, animate);
        AnimateFrameDouble(desktopBottomLeftCornerHighlight, OpacityProperty, edges.HasFlag(WindowResizeEdges.Bottom | WindowResizeEdges.Left) ? 1.0 : 0.0, animate);
        AnimateFrameDouble(desktopBottomRightCornerHighlight, OpacityProperty, edges.HasFlag(WindowResizeEdges.Bottom | WindowResizeEdges.Right) ? 1.0 : 0.0, animate);
    }

    void AnimateFrameDouble(FrameworkElement element, DependencyProperty property, double to, bool animate)
    {
        if (element == null) return;
        double from = (double)element.GetValue(property);
        var duration = SoftKeyHoverTransition.Duration;
        if (!animate || !IsLoaded || duration == TimeSpan.Zero || Math.Abs(from - to) <= 0.01)
        {
            element.BeginAnimation(property, null);
            element.SetValue(property, to);
            return;
        }
        element.SetValue(property, to);
        element.BeginAnimation(property, new DoubleAnimation(from, to, duration)
        {
            EasingFunction = SoftKeyHoverTransition.Easing(),
            FillBehavior = FillBehavior.Stop
        });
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
                    ? (destructive ? SoftKeyButtonDesign.DestructiveFace : SoftKeyKeyDesign.AccentFace)
                    : Brushes.Transparent;
            Brush nextBorder = pressed
                ? (destructive ? TitleBarClosePressedBrush : SoftKeyKeyDesign.SlateOutline)
                : hovered
                    ? (destructive ? SoftKeyButtonDesign.DestructiveFace : SoftKeyKeyDesign.SlateOutline)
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
        if (!available) SetDesktopFrameHover(0);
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
