using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Data;
using System.Windows.Shapes;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;

// Reusable visual language for compact SoftKey popup/settings windows.
static class SoftKeyPopupDesign
{
    // Let a straight diagonal shaft bisect the arrowhead before the circular arc begins.
    internal const string RetryOutline = "M 2.3,7.9 L 5.5,4.7 A 7.5,7.5 0 1 1 3.75,12.57 M 2.3,2.7 V 7.9 H 7.5";
    public static readonly Brush DialogSurface = SoftKeyKeyDesign.WindowSurface;
    public static readonly Brush TitleBarSurface = SoftKeyKeyDesign.FunctionFace;
    // The draggable parts of SoftKey, DragKey and the emoji picker share feedback in both modes.
    public static readonly Brush TitleHover = SoftKeyTheme.Paint(0xDDEBF5, 0x262F3B, ThemeInk.Accent);
    public static readonly Brush GripHover = SoftKeyTheme.Paint(0x285879, 0x96D3FF, ThemeInk.Accent);
    public static readonly Brush EdgeHover = SoftKeyTheme.Paint(0x386C93, 0x72B2E4, ThemeInk.Accent);
    public static readonly Brush TopSheen = SoftKeyTheme.Paint(Color.FromArgb(0xA0, 255, 255, 255), Color.FromArgb(0x16, 255, 255, 255));
    public static readonly Brush DialogFooter = SoftKeyKeyDesign.FunctionFace;
    public static readonly Brush CardSurface = SoftKeyKeyDesign.LetterFace;
    public static readonly Brush CardBorder = SoftKeyKeyDesign.MutedDivider;
    public static readonly Brush WindowBorder = SoftKeyTheme.Paint(0xD9D7D0, 0x627288);
    public static readonly Brush Border = SoftKeyKeyDesign.Outline;
    public static readonly Brush ControlOutline = SoftKeyTheme.Paint(0x798389, 0x7C8DA0);
    public static readonly Brush PrimaryText = SoftKeyKeyDesign.PrimaryText;
    public static readonly Brush SecondaryText = SoftKeyKeyDesign.SecondaryText;
    public static readonly Brush OnAccentText = Brushes.White;
    public static readonly Brush PrimaryAccent = SoftKeyKeyDesign.EnterFace;
    public static readonly Brush SecondaryAccent = SoftKeyKeyDesign.SlateOutline;
    public static readonly Brush Accent = SoftKeyKeyDesign.SlateAccent;
    public static readonly Brush ActionText = SoftKeyKeyDesign.SlateAccentText;
    public static readonly Brush IconAccent = SoftKeyTheme.Paint(0x194965, 0x96D3FF, ThemeInk.IconAccent);
    public static readonly Brush ActionSurface = SoftKeyKeyDesign.AccentFace;
    public static readonly Brush ActionHover = SoftKeyTheme.Paint(0xC3D6E6, 0x315477, ThemeInk.Accent);
    public static readonly Brush ActionPressed = SoftKeyTheme.Paint(0xBACDDC, 0x30516C, ThemeInk.Accent);
    public static readonly Brush ActionBorder = SoftKeyKeyDesign.SlateOutline;
    public static readonly Brush FieldSelected = ActionSurface;
    public static readonly Brush CardHoverSurface = SoftKeyTheme.Paint(0xE5EFF6, 0x35495E, ThemeInk.SecondarySurface);
    public static readonly Brush CardHoverBorder = ActionBorder;
    public static readonly Brush SuccessSurface = SoftKeyTheme.Paint(0xE7F1EB, 0x193B35);
    public static readonly Brush SuccessBorder = SoftKeyTheme.Paint(0xB9D5C4, 0x377B68);
    public static readonly Brush SuccessText = SoftKeyKeyDesign.StatusReadyDot;
    public static readonly Brush PracticeSurface = SoftKeyTheme.Paint(0xEDF3F6, 0x181F28);
    public static readonly Brush MenuSurface = CardSurface;
    public static readonly Brush MenuHover = SoftKeyKeyDesign.HeaderHover;
    public static readonly Brush MenuPressed = SoftKeyKeyDesign.ModifierFace;
    public static readonly Brush ErrorText = SoftKeyTheme.Paint(0x9F3024, 0xFF9184);
    public static readonly Brush ErrorSurface = SoftKeyTheme.Paint(0xFAECE6, 0x43282B);
    public static readonly Brush ErrorBorder = SoftKeyTheme.Paint(0xD8A99B, 0x905655);
    public static readonly Thickness MenuRowPadding = new(12, 6, 12, 6);
    public static readonly Thickness MenuRowMargin = new(0, 1, 0, 1);
    public const double MenuRowHeight = 39;
    public static readonly DependencyProperty MenuIconSizeProperty = DependencyProperty.RegisterAttached(
        "MenuIconSize", typeof(double), typeof(SoftKeyPopupDesign), new PropertyMetadata(16.0));
    public const double TitleFontSize = 12;
    public const double CardCornerRadius = 10;
    const double FrameCornerRadius = 11;

    static readonly Style TextBoxStyle = InputStyle(typeof(TextBox));
    static readonly Style PasswordBoxStyle = InputStyle(typeof(PasswordBox));

    // Scale the stroke and the gap next to the icon together with the menu label.
    public static FrameworkElementFactory MenuIconSlot(DependencyProperty dataProperty)
    {
        var slot = new FrameworkElementFactory(typeof(Viewbox), "IconSlot");
        slot.SetValue(DockPanel.DockProperty, Dock.Left);
        slot.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        slot.SetValue(FrameworkElement.HeightProperty, new TemplateBindingExtension(MenuIconSizeProperty));

        var iconPath = new FrameworkElementFactory(typeof(Path), "IconPath");
        iconPath.SetValue(FrameworkElement.WidthProperty, 16.0);
        iconPath.SetValue(FrameworkElement.HeightProperty, 16.0);
        iconPath.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        iconPath.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 10, 0));
        iconPath.SetValue(Shape.StretchProperty, Stretch.Uniform);
        iconPath.SetValue(Shape.StrokeProperty, IconAccent);
        iconPath.SetValue(Shape.StrokeThicknessProperty, 1.55);
        iconPath.SetValue(Shape.StrokeStartLineCapProperty, PenLineCap.Round);
        iconPath.SetValue(Shape.StrokeEndLineCapProperty, PenLineCap.Round);
        iconPath.SetValue(Shape.StrokeLineJoinProperty, PenLineJoin.Round);
        iconPath.SetValue(UIElement.IsHitTestVisibleProperty, false);
        iconPath.SetBinding(Path.DataProperty, new Binding { Path = new PropertyPath(dataProperty), RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
        slot.AppendChild(iconPath);
        return slot;
    }

    public static readonly ControlTemplate ProgressTemplate = (ControlTemplate)XamlReader.Parse("""
        <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                         xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="{x:Type ProgressBar}">
            <Border x:Name="PART_Track" Background="{TemplateBinding Background}" CornerRadius="3" ClipToBounds="True">
                <Grid x:Name="PART_Indicator" HorizontalAlignment="Left" ClipToBounds="True">
                    <Border x:Name="Fill" Background="{TemplateBinding Foreground}" CornerRadius="3"/>
                    <Border x:Name="PART_GlowRect" Width="84" HorizontalAlignment="Left" CornerRadius="3"
                            Background="{TemplateBinding Foreground}" Visibility="Collapsed"/>
                </Grid>
            </Border>
            <ControlTemplate.Triggers>
                <Trigger Property="IsIndeterminate" Value="True">
                    <Setter TargetName="Fill" Property="Visibility" Value="Collapsed"/>
                    <Setter TargetName="PART_GlowRect" Property="Visibility" Value="Visible"/>
                </Trigger>
            </ControlTemplate.Triggers>
        </ControlTemplate>
        """);

    static Style InputStyle(Type type)
    {
        var style = new Style(type);
        style.Setters.Add(new Setter(Control.BackgroundProperty, CardSurface));
        style.Setters.Add(new Setter(Control.ForegroundProperty, PrimaryText));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, ControlOutline));
        style.Setters.Add(new Setter(TextBox.SelectionBrushProperty, Accent));
        style.Setters.Add(new Setter(TextBox.SelectionTextBrushProperty, OnAccentText));
        style.Setters.Add(new Setter(TextBox.CaretBrushProperty, PrimaryText));
        return style;
    }

    public static void ConfigureWindow(Window window, Action<Size> fitToWorkArea = null)
    {
        window.Foreground = PrimaryText;
        window.FontFamily = new FontFamily("Segoe UI");
        window.WindowStyle = WindowStyle.None;
        window.AllowsTransparency = true;
        window.Background = Brushes.Transparent;
        window.UseLayoutRounding = true;
        window.ResizeMode = ResizeMode.NoResize;
        window.SizeToContent = SizeToContent.WidthAndHeight;
        window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        window.Resources[typeof(TextBox)] = TextBoxStyle;
        window.Resources[typeof(PasswordBox)] = PasswordBoxStyle;
        window.Resources[typeof(ScrollBar)] = SoftKeyScrollDesign.ScrollBarStyle;
        window.Loaded += CenterOnLoad;

        void CenterOnLoad(object sender, RoutedEventArgs args)
        {
            window.Loaded -= CenterOnLoad;
            if (window.WindowStartupLocation != WindowStartupLocation.CenterScreen) return;
            CenterOnOwnerMonitor(window, fitToWorkArea);
        }
    }

    internal static void CenterOnOwnerMonitor(Window window, Action<Size> fitToWorkArea = null)
    {
        // Follow the main SoftKey window even when another dialog owns this one.
        var anchor = window;
        while (anchor.Owner != null) anchor = anchor.Owner;
        var anchorHandle = new WindowInteropHelper(anchor).Handle;
        if (!Native.GetWindowRect(anchorHandle, out var anchorBounds)
            || !WindowPositioning.TryWorkArea(anchorBounds, out var area)) return;

        if (fitToWorkArea != null)
        {
            var dpi = VisualTreeHelper.GetDpi(anchor);
            fitToWorkArea(new Size((area.Right - area.Left) / dpi.DpiScaleX, (area.Bottom - area.Top) / dpi.DpiScaleY));
            window.UpdateLayout();
        }

        var handle = new WindowInteropHelper(window).Handle;
        if (!Native.GetWindowRect(handle, out var bounds)) return;
        int x = area.Left + Math.Max(0, (area.Right - area.Left - (bounds.Right - bounds.Left)) / 2);
        int y = area.Top + Math.Max(0, (area.Bottom - area.Top - (bounds.Bottom - bounds.Top)) / 2);
        Native.MoveWithoutActivation(handle, x, y);
    }

    public static void KeepResizeInWorkArea(Window window)
    {
        window.SizeChanged += (_, _) =>
        {
            if (window.IsLoaded) window.Dispatcher.InvokeAsync(KeepInsideWorkArea, DispatcherPriority.Loaded);
        };

        void KeepInsideWorkArea()
        {
            if (!window.IsVisible) return;
            var handle = new WindowInteropHelper(window).Handle;
            if (!Native.GetWindowRect(handle, out var bounds)) return;
            // Use the monitor with the title bar even when expanding across its edge.
            var titleEdge = bounds;
            titleEdge.Bottom = bounds.Top + 1;
            if (!WindowPositioning.TryWorkArea(titleEdge, out var area)) return;
            int left = Math.Clamp(bounds.Left, area.Left, Math.Max(area.Left, area.Right - (bounds.Right - bounds.Left)));
            int top = Math.Clamp(bounds.Top, area.Top, Math.Max(area.Top, area.Bottom - (bounds.Bottom - bounds.Top)));
            if (left != bounds.Left || top != bounds.Top) Native.MoveWithoutActivation(handle, left, top);
        }
    }

    public static Border Frame(string title, UIElement body, Action close, Action beginDrag,
        UIElement titleIcon = null, UIElement titleBadge = null)
    {
        var titleBar = new DockPanel
        {
            Height = 40, Background = TitleBarSurface, Margin = new Thickness(7, 1, 7, 0), LastChildFill = false
        };
        if (close != null)
        {
            var closeButton = SoftKeyButtonDesign.Close(close);
            DockPanel.SetDock(closeButton, Dock.Right);
            titleBar.Children.Add(closeButton);
        }
        if (titleIcon != null)
        {
            if (titleIcon is FrameworkElement iconElement)
            {
                iconElement.VerticalAlignment = VerticalAlignment.Center;
                iconElement.Margin = new Thickness(9, 0, 0, 0);
                iconElement.IsHitTestVisible = false;
            }
            DockPanel.SetDock(titleIcon, Dock.Left);
            titleBar.Children.Add(titleIcon);
        }
        var titleLabel = new TextBlock
        {
            Text = title, FontSize = TitleFontSize, FontWeight = FontWeights.SemiBold, Foreground = PrimaryText,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(titleIcon == null ? 9 : 8, 0, 0, 0),
            IsHitTestVisible = false
        };
        DockPanel.SetDock(titleLabel, Dock.Left);
        titleBar.Children.Add(titleLabel);
        if (titleBadge != null)
        {
            if (titleBadge is FrameworkElement badgeElement)
            {
                badgeElement.VerticalAlignment = VerticalAlignment.Center;
                badgeElement.Margin = new Thickness(8, 0, 0, 0);
                badgeElement.IsHitTestVisible = false;
            }
            DockPanel.SetDock(titleBadge, Dock.Left);
            titleBar.Children.Add(titleBadge);
        }
        titleBar.MouseLeftButtonDown += (_, e) =>
        {
            if (e.OriginalSource is Button) return;
            if (e.LeftButton == MouseButtonState.Pressed) beginDrag?.Invoke();
        };

        var bodySurface = new Border
        {
            Background = DialogSurface, CornerRadius = new CornerRadius(0, 0, CardCornerRadius, CardCornerRadius),
            Child = body
        };
        return SurfaceFrame(new StackPanel { Children = { titleBar, bodySurface } }, TitleBarSurface);
    }

    public static Border SurfaceFrame(UIElement content, Brush surface) => new()
    {
        Margin = new Thickness(8), CornerRadius = new CornerRadius(FrameCornerRadius),
        Background = surface, BorderBrush = WindowBorder, BorderThickness = new Thickness(1),
        Effect = SoftKeyTheme.Shadow(0.18, 0.62),
        Child = content
    };

    public static StackPanel Sections(double width, UIElement content, UIElement footer, Thickness? contentPadding = null)
    {
        var panel = new StackPanel { Width = width };
        panel.Children.Add(new Border
        {
            Padding = contentPadding ?? new Thickness(16, 14, 16, 14), Child = content
        });
        panel.Children.Add(new Border
        {
            Background = DialogFooter, BorderBrush = CardBorder, BorderThickness = new Thickness(0, 1, 0, 0),
            CornerRadius = new CornerRadius(0, 0, CardCornerRadius, CardCornerRadius),
            Padding = new Thickness(16, 10, 16, 12), Child = footer
        });
        return panel;
    }

    public static Border Separator(Thickness margin) => new()
    {
        Height = 1, Background = Border, Opacity = 0.6, Margin = margin, IsHitTestVisible = false
    };

    public static Border Group(string title, string description, params UIElement[] controls)
    {
        var content = new StackPanel();
        if (!string.IsNullOrWhiteSpace(title))
            content.Children.Add(new TextBlock
            {
                Text = title, FontSize = 13, FontWeight = FontWeights.SemiBold,
                Foreground = PrimaryText, Margin = new Thickness(0, 0, 0, 8)
            });
        if (!string.IsNullOrWhiteSpace(description))
            content.Children.Add(new TextBlock
            {
                Text = description, FontSize = 11,
                Foreground = SecondaryText,
                Margin = new Thickness(0, -2, 0, 7)
            });
        foreach (var control in controls) content.Children.Add(control);
        return new Border
        {
            Background = CardSurface, BorderBrush = CardBorder, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(CardCornerRadius), Padding = new Thickness(11, 9, 11, 8),
            Margin = new Thickness(0, 0, 0, 9), Child = content
        };
    }

    public static Border PromptCard(Brush tileBackground, Brush iconStroke, string iconOutline,
        UIElement heading, string detail = null)
    {
        var iconCanvas = new Canvas
        {
            Width = 20, Height = 20,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        iconCanvas.Children.Add(new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse(iconOutline), Stroke = iconStroke, StrokeThickness = 1.6,
            StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
        });
        var tile = new Border
        {
            Width = 40, Height = 40, CornerRadius = new CornerRadius(9),
            Background = tileBackground, Margin = new Thickness(0, 1, 13, 0),
            VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false, Child = iconCanvas
        };
        DockPanel.SetDock(tile, Dock.Left);

        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(heading);
        if (!string.IsNullOrWhiteSpace(detail))
            text.Children.Add(new TextBlock
            {
                Text = detail, FontSize = 12, Foreground = SecondaryText,
                TextWrapping = TextWrapping.Wrap, LineHeight = 17, Margin = new Thickness(0, 4, 0, 0)
            });

        return new Border
        {
            Background = CardSurface, BorderBrush = CardBorder, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(CardCornerRadius), Padding = new Thickness(14, 13, 14, 13),
            Child = new DockPanel { Children = { tile, text } }
        };
    }

    public static Viewbox TitleIcon(Geometry geometry) => new()
    {
        Width = 16, Height = 16, Stretch = Stretch.Uniform, IsHitTestVisible = false,
        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        Child = new System.Windows.Shapes.Path
        {
            Data = geometry, Stroke = IconAccent, StrokeThickness = 1.55,
            Width = 16, Height = 16, Stretch = Stretch.Uniform,
            StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
        }
    };
}
