using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shapes;
using System.Windows.Media;

// Shared button appearance and placement for SoftKey popup windows.
static class SoftKeyButtonDesign
{
    internal static readonly Brush DestructiveFace = SoftKeyTheme.Paint(0x9F3024, 0xB83B30);
    static readonly Brush DestructiveHover = SoftKeyTheme.Paint(0x88281D, 0xCE463A);
    internal static readonly Brush DestructivePressed = SoftKeyTheme.Paint(0x722017, 0x992D24);
    static readonly Brush DestructiveBorder = SoftKeyTheme.Paint(0x82251B, 0xDF6D62);
    static readonly Brush DestructiveHoverBorder = SoftKeyTheme.Paint(0xDA796D, 0xF0857B);
    static readonly Style ActionFocusStyle = CreateFocusStyle();

    public static Button Destructive(string text)
    {
        var button = new Button
        {
            Content = text, Width = 90, Height = 34, FontSize = 12, FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(6, 0, 0, 0), Padding = new Thickness(6, 3, 6, 3),
            Background = DestructiveFace, Foreground = SoftKeyPopupDesign.OnAccentText,
            BorderBrush = DestructiveBorder, BorderThickness = new Thickness(1),
            FocusVisualStyle = ActionFocusStyle, Template = ButtonTemplate(8, HorizontalAlignment.Center)
        };
        void ChangeHover(bool hovered)
        {
            SoftKeyHoverTransition.Apply(button, Control.BackgroundProperty, hovered ? DestructiveHover : DestructiveFace);
            SoftKeyHoverTransition.Apply(button, Control.BorderBrushProperty, hovered ? DestructiveHoverBorder : DestructiveBorder);
        }
        button.MouseEnter += (_, _) => ChangeHover(true);
        button.PreviewMouseLeftButtonDown += (_, _) => button.Background = DestructivePressed;
        button.PreviewMouseLeftButtonUp += (_, _) => ChangeHover(button.IsMouseOver);
        button.MouseLeave += (_, _) => ChangeHover(false);
        return button;
    }

    public static Button Apply(bool primary = false)
    {
        var button = Action("Verkställ", primary);
        SetApplyState(button, hasChanges: false);
        return button;
    }

    public static void SetApplyState(Button button, bool hasChanges, bool saving = false)
    {
        button.IsEnabled = hasChanges && !saving;
        button.Opacity = button.IsEnabled ? 1 : 0.55;
        button.Content = saving ? "Sparar…" : "Verkställ";
    }

    public sealed record ActionColors(Brush Face, Brush Text, Brush Border, Brush Hover, Brush Pressed);

    public static Button Action(string text, bool primary = false,
        HorizontalAlignment contentAlignment = HorizontalAlignment.Center, bool animateHover = true,
        ActionColors colors = null)
    {
        var button = new Button
        {
            Content = text, Width = 90, Height = 34, FontSize = 12,
            FontWeight = primary ? FontWeights.SemiBold : FontWeights.Normal,
            Margin = new Thickness(6, 0, 0, 0), Padding = new Thickness(6, 3, 6, 3),
            Background = colors?.Face ?? (primary ? SoftKeyPopupDesign.PrimaryAccent : SoftKeyPopupDesign.CardSurface),
            Foreground = colors?.Text ?? (primary ? SoftKeyPopupDesign.OnAccentText : SoftKeyPopupDesign.PrimaryText),
            BorderBrush = colors?.Border ?? (primary ? SoftKeyKeyDesign.EnterBorder : SoftKeyPopupDesign.CardBorder),
            BorderThickness = new Thickness(1), FocusVisualStyle = ActionFocusStyle,
            Template = ButtonTemplate(animateHover ? 8 : 4, contentAlignment)
        };
        Brush normal = button.Background;
        Brush border = button.BorderBrush;
        Brush hover = colors?.Hover ?? (primary ? SoftKeyKeyDesign.EnterHover : SoftKeyPopupDesign.CardHoverSurface);
        Brush pressed = colors?.Pressed ?? (primary ? SoftKeyKeyDesign.EnterPressed : SoftKeyPopupDesign.ActionPressed);

        void ChangeHover(bool hovered)
        {
            SoftKeyHoverTransition.Apply(button, Control.BackgroundProperty, hovered ? hover : normal, animateHover);
            if (animateHover)
                SoftKeyHoverTransition.Apply(button, Control.BorderBrushProperty,
                    hovered && !primary && colors == null ? SoftKeyPopupDesign.CardHoverBorder : border);
        }

        button.MouseEnter += (_, _) => ChangeHover(true);
        button.PreviewMouseLeftButtonDown += (_, _) => button.Background = pressed;
        button.PreviewMouseLeftButtonUp += (_, _) => ChangeHover(button.IsMouseOver);
        button.MouseLeave += (_, _) => ChangeHover(false);
        return button;
    }

    // Keep the visible face identical even where the surrounding hit area is taller.
    internal const double CrossWidth = 40, CrossHeight = 26;
    internal static readonly ControlTemplate CrossTemplate = CreateCrossTemplate();

    static ControlTemplate CreateCrossTemplate()
    {
        var target = new FrameworkElementFactory(typeof(Border));
        target.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        var face = new FrameworkElementFactory(typeof(Border), "CrossFace");
        face.SetValue(FrameworkElement.WidthProperty, CrossWidth);
        face.SetValue(FrameworkElement.HeightProperty, CrossHeight);
        face.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        face.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        face.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
        face.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        face.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        face.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));

        var cross = new FrameworkElementFactory(typeof(Path), "CrossGlyph");
        cross.SetValue(Path.DataProperty, Geometry.Parse("M 1.5,1.5 L 10.5,10.5 M 10.5,1.5 L 1.5,10.5"));
        cross.SetValue(FrameworkElement.WidthProperty, 12d);
        cross.SetValue(FrameworkElement.HeightProperty, 12d);
        cross.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        cross.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        cross.SetValue(Shape.StretchProperty, Stretch.None);
        cross.SetValue(Shape.StrokeProperty, new TemplateBindingExtension(Control.ForegroundProperty));
        cross.SetValue(Shape.StrokeThicknessProperty, 1.5);
        cross.SetValue(Shape.StrokeStartLineCapProperty, PenLineCap.Round);
        cross.SetValue(Shape.StrokeEndLineCapProperty, PenLineCap.Round);
        cross.SetValue(UIElement.IsHitTestVisibleProperty, false);
        face.AppendChild(cross);
        target.AppendChild(face);
        return new ControlTemplate(typeof(Button)) { VisualTree = target };
    }

    public static Button Close(Action close)
    {
        var button = new Button
        {
            Width = 46, Height = 36, VerticalAlignment = VerticalAlignment.Center,
            Cursor = Cursors.Arrow, Focusable = false, ToolTip = "Stäng",
            Foreground = SoftKeyPopupDesign.PrimaryText, Background = Brushes.Transparent,
            BorderBrush = Brushes.Transparent, BorderThickness = new Thickness(0), Template = CrossTemplate
        };
        AutomationProperties.SetName(button, "Stäng");
        AutomationProperties.SetAutomationId(button, "CloseWindow");
        void Paint(bool hovered, bool pressed = false)
        {
            Brush background = pressed ? DestructivePressed : hovered ? DestructiveFace : Brushes.Transparent;
            SoftKeyHoverTransition.Apply(button, Control.BackgroundProperty, background, animate: !pressed);
            button.Foreground = hovered || pressed ? SoftKeyPopupDesign.OnAccentText : SoftKeyPopupDesign.PrimaryText;
        }
        button.MouseEnter += (_, _) => { if (button.IsEnabled) Paint(true, button.IsPressed); };
        button.MouseLeave += (_, _) => Paint(false);
        button.PreviewMouseLeftButtonDown += (_, _) => { if (button.IsEnabled) Paint(true, true); };
        button.PreviewMouseLeftButtonUp += (_, _) => { if (button.IsEnabled) Paint(button.IsMouseOver); };
        button.Click += (_, _) => close();
        return button;
    }

    public static Button ClearSearch(double height, Thickness margin)
    {
        var button = new Button
        {
            Width = CrossWidth, Height = height, Margin = margin,
            VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed,
            Focusable = false, ToolTip = "Rensa sökning", Template = CrossTemplate,
            Background = Brushes.Transparent, Foreground = SoftKeyPopupDesign.SecondaryText,
            BorderThickness = new Thickness(0)
        };
        AutomationProperties.SetName(button, "Rensa sökning");
        void Paint(bool hover, bool pressed = false) => SoftKeyHoverTransition.Apply(button, Control.BackgroundProperty,
            pressed ? SoftKeyPopupDesign.ActionPressed : hover ? SoftKeyPopupDesign.ActionSurface : Brushes.Transparent, !pressed);
        button.MouseEnter += (_, _) => Paint(true, button.IsPressed);
        button.MouseLeave += (_, _) => Paint(false);
        button.PreviewMouseLeftButtonDown += (_, _) => Paint(true, true);
        button.PreviewMouseLeftButtonUp += (_, _) => Paint(button.IsMouseOver);
        return button;
    }

    public static StackPanel Row(params Button[] buttons)
    {
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        for (int i = 0; i < buttons.Length; i++)
        {
            if (i == 0) buttons[i].Margin = new Thickness(0);
            row.Children.Add(buttons[i]);
        }
        return row;
    }

    static Style CreateFocusStyle()
    {
        var outline = new FrameworkElementFactory(typeof(Border));
        outline.SetValue(Border.BorderBrushProperty, SoftKeyPopupDesign.Accent);
        outline.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        outline.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
        outline.SetValue(FrameworkElement.MarginProperty, new Thickness(-3));
        var style = new Style(typeof(Control));
        style.Setters.Add(new Setter(Control.TemplateProperty, new ControlTemplate(typeof(Control)) { VisualTree = outline }));
        return style;
    }

    internal static ControlTemplate ButtonTemplate(double radius, HorizontalAlignment contentAlignment = HorizontalAlignment.Center)
    {
        var template = new ControlTemplate(typeof(Button));
        System.Windows.Data.Binding TemplateBinding(string path) => new(path)
        {
            RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)
        };
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
        border.SetValue(Border.SnapsToDevicePixelsProperty, true);
        border.SetBinding(Border.BackgroundProperty, TemplateBinding("Background"));
        border.SetBinding(Border.BorderBrushProperty, TemplateBinding("BorderBrush"));
        border.SetBinding(Border.BorderThicknessProperty, TemplateBinding("BorderThickness"));
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(ContentPresenter.HorizontalAlignmentProperty, contentAlignment);
        content.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
        content.SetBinding(ContentPresenter.ContentProperty, TemplateBinding("Content"));
        content.SetBinding(FrameworkElement.MarginProperty, TemplateBinding("Padding"));
        border.AppendChild(content);
        template.VisualTree = border;
        return template;
    }
}
