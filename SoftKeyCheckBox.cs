using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;

// Gemensam checkbox med layout för menyer och inställningsrutor.
class SoftKeyCheckBox : CheckBox
{
    static readonly Brush ToggleOffTrack = Rgb(0x82, 0x88, 0x89);
    static readonly Brush ToggleOffBorder = Rgb(0x76, 0x7E, 0x80);
    public static readonly DependencyProperty MenuIconProperty = DependencyProperty.RegisterAttached(
        "MenuIcon", typeof(Geometry), typeof(SoftKeyCheckBox), new PropertyMetadata(null));
    static readonly ControlTemplate MenuTemplate = CreateTemplate(menu: true);
    static readonly ControlTemplate OptionTemplate = CreateTemplate(menu: false);
    static readonly ControlTemplate SettingsRowTemplate = CreateTemplate(menu: false, settingsRow: true);
    static readonly ControlTemplate InlineSwitchTemplate = CreateTemplate(menu: false, settingsRow: true, inlineSwitch: true);
    static readonly ControlTemplate RadioRowTemplate = CreateTemplate(menu: false, settingsRow: true, radio: true);
    static readonly ControlTemplate PreviewTemplate = CreateTemplate(menu: false, settingsRow: true, radio: true, preview: true);

    static Brush Rgb(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    SoftKeyCheckBox()
    {
        Foreground = SoftKeyPopupDesign.PrimaryText;
        VerticalContentAlignment = VerticalAlignment.Center;
    }

    public static SoftKeyCheckBox Menu(string title, double fontSize, Geometry icon = null)
    {
        var item = new SoftKeyCheckBox
        {
            Content = new TextBlock { Text = title },
            Template = MenuTemplate,
            Padding = SoftKeyPopupDesign.MenuRowPadding,
            Margin = SoftKeyPopupDesign.MenuRowMargin,
            MinHeight = SoftKeyPopupDesign.MenuRowHeight,
            FontSize = fontSize,
            Focusable = false
        };
        if (icon != null) item.SetValue(MenuIconProperty, icon);
        return item;
    }

    public static SoftKeyCheckBox Option(string title, string description) => new()
    {
        Content = OptionContent(title, description),
        Template = OptionTemplate,
        Padding = new Thickness(10, 7, 10, 7),
        FontSize = 13
    };

    public static SoftKeyCheckBox SettingsRow(string title, string description) => SettingsRow(OptionContent(title, description));

    public static SoftKeyCheckBox SettingsRow(UIElement content) => new()
    {
        Content = content, Template = SettingsRowTemplate,
        Padding = new Thickness(10, 10, 10, 10), MinHeight = 56, FontSize = 13,
        Margin = new Thickness(0, 4, 0, 4),
        HorizontalContentAlignment = HorizontalAlignment.Stretch
    };

    public static SoftKeyCheckBox InlineSwitch(string title, string description) => InlineSwitch(OptionContent(title, description));

    public static SoftKeyCheckBox InlineSwitch(UIElement content, double horizontalPadding = 6, double verticalPadding = 5) => new()
    {
        Content = content, Template = InlineSwitchTemplate,
        Padding = new Thickness(horizontalPadding, verticalPadding, horizontalPadding, verticalPadding),
        MinHeight = 36, FontSize = 13,
        HorizontalContentAlignment = HorizontalAlignment.Stretch
    };

    public static RadioButton RadioRow(string groupName, UIElement content, bool preview = false) => new()
    {
        GroupName = groupName, Content = content, Template = preview ? PreviewTemplate : RadioRowTemplate, Foreground = SoftKeyPopupDesign.PrimaryText,
        Padding = new Thickness(10, 7, 10, 7), MinHeight = 46, FontSize = 13,
        HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Center
    };

    static UIElement OptionContent(string title, string description)
    {
        var content = new StackPanel();
        content.Children.Add(new TextBlock
        {
            Text = title, FontSize = 13, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap
        });
        content.Children.Add(new TextBlock
        {
            Text = description, FontSize = 11,
            Foreground = SoftKeyPopupDesign.SecondaryText,
            Margin = new Thickness(0, 2, 0, 0), TextWrapping = TextWrapping.Wrap
        });
        return content;
    }

    static ControlTemplate CreateMenuTemplate()
    {
        var template = new ControlTemplate(typeof(SoftKeyCheckBox));
        Binding TemplateBinding(string property) => new(property)
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
        };

        var container = new FrameworkElementFactory(typeof(Grid));
        var root = new FrameworkElementFactory(typeof(Border), "Root");
        root.SetValue(SoftKeyHoverTransition.BackgroundProperty, SoftKeyPopupDesign.MenuSurface);
        root.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
        root.SetValue(UIElement.SnapsToDevicePixelsProperty, true);
        container.AppendChild(root);

        var accentBar = new FrameworkElementFactory(typeof(Border), "AccentBar");
        accentBar.SetValue(FrameworkElement.WidthProperty, 3.0);
        accentBar.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
        accentBar.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 5, 0, 5));
        accentBar.SetValue(Border.CornerRadiusProperty, new CornerRadius(1.5));
        accentBar.SetValue(Border.BackgroundProperty, SoftKeyPopupDesign.Accent);
        accentBar.SetValue(UIElement.OpacityProperty, 0.0);
        accentBar.SetValue(UIElement.IsHitTestVisibleProperty, false);
        container.AppendChild(accentBar);

        var contentFrame = new FrameworkElementFactory(typeof(Border));
        contentFrame.SetBinding(Border.PaddingProperty, TemplateBinding("Padding"));
        var row = new FrameworkElementFactory(typeof(DockPanel));

        var iconPath = new FrameworkElementFactory(typeof(Path), "IconPath");
        iconPath.SetValue(DockPanel.DockProperty, Dock.Left);
        iconPath.SetValue(FrameworkElement.WidthProperty, 16.0);
        iconPath.SetValue(FrameworkElement.HeightProperty, 16.0);
        iconPath.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        iconPath.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 10, 0));
        iconPath.SetValue(Shape.StretchProperty, Stretch.Uniform);
        iconPath.SetValue(Shape.StrokeProperty, SoftKeyPopupDesign.ActionText);
        iconPath.SetValue(Shape.StrokeThicknessProperty, 1.55);
        iconPath.SetValue(Shape.StrokeStartLineCapProperty, PenLineCap.Round);
        iconPath.SetValue(Shape.StrokeEndLineCapProperty, PenLineCap.Round);
        iconPath.SetValue(Shape.StrokeLineJoinProperty, PenLineJoin.Round);
        iconPath.SetValue(UIElement.IsHitTestVisibleProperty, false);
        iconPath.SetBinding(Path.DataProperty, new Binding { Path = new PropertyPath(MenuIconProperty), RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
        row.AppendChild(iconPath);

        var box = new FrameworkElementFactory(typeof(Border), "Box");
        box.SetValue(DockPanel.DockProperty, Dock.Right);
        box.SetValue(FrameworkElement.WidthProperty, 36.0);
        box.SetValue(FrameworkElement.HeightProperty, 20.0);
        box.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        box.SetValue(FrameworkElement.MarginProperty, new Thickness(14, 0, 0, 0));
        box.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
        box.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        box.SetValue(Border.BorderBrushProperty, ToggleOffBorder);
        box.SetValue(Border.BackgroundProperty, ToggleOffTrack);

        var mark = new FrameworkElementFactory(typeof(Ellipse), "Mark");
        mark.SetValue(FrameworkElement.WidthProperty, 14.0);
        mark.SetValue(FrameworkElement.HeightProperty, 14.0);
        mark.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
        mark.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        mark.SetValue(FrameworkElement.MarginProperty, new Thickness(2, 0, 0, 0));
        mark.SetValue(Shape.FillProperty, SoftKeyPopupDesign.OnAccentText);
        box.AppendChild(mark);
        row.AppendChild(box);

        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
        content.SetBinding(ContentPresenter.ContentProperty, TemplateBinding("Content"));
        row.AppendChild(content);

        contentFrame.AppendChild(row);
        container.AppendChild(contentFrame);
        template.VisualTree = container;

        var noIcon = new Trigger { Property = MenuIconProperty, Value = null };
        noIcon.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Collapsed, "IconPath"));
        template.Triggers.Add(noIcon);

        var checkedSwitch = new Trigger { Property = IsCheckedProperty, Value = true };
        checkedSwitch.Setters.Add(new Setter(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right, "Mark"));
        checkedSwitch.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(0, 0, 2, 0), "Mark"));
        checkedSwitch.Setters.Add(new Setter(Border.BackgroundProperty, SoftKeyPopupDesign.Accent, "Box"));
        checkedSwitch.Setters.Add(new Setter(Border.BorderBrushProperty, SoftKeyPopupDesign.Accent, "Box"));
        template.Triggers.Add(checkedSwitch);

        var switchHover = new MultiTrigger { Conditions = { new(IsMouseOverProperty, true), new(IsEnabledProperty, true) } };
        switchHover.Setters.Add(new Setter(SoftKeyHoverTransition.BackgroundProperty, SoftKeyPopupDesign.CardHoverSurface, "Root"));
        switchHover.Setters.Add(new Setter(UIElement.OpacityProperty, 1.0, "AccentBar"));
        template.Triggers.Add(switchHover);

        var switchPressed = new Trigger { Property = IsPressedProperty, Value = true };
        switchPressed.Setters.Add(new Setter(SoftKeyHoverTransition.BackgroundProperty, SoftKeyPopupDesign.ActionHover, "Root"));
        template.Triggers.Add(switchPressed);

        var switchDisabled = new Trigger { Property = IsEnabledProperty, Value = false };
        switchDisabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.5, "Root"));
        template.Triggers.Add(switchDisabled);
        return template;
    }

    static ControlTemplate CreateTemplate(bool menu, bool settingsRow = false, bool radio = false, bool inlineSwitch = false, bool preview = false)
    {
        var template = new ControlTemplate(radio ? typeof(RadioButton) : typeof(SoftKeyCheckBox));
        Binding TemplateBinding(string property) => new(property)
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
        };

        if (menu) return CreateMenuTemplate();

        var root = new FrameworkElementFactory(typeof(Border));
        root.Name = "Root";
        var rowBackground = SoftKeyHoverTransition.BackgroundProperty;
        var rowBorder = SoftKeyHoverTransition.BorderBrushProperty;
        root.SetValue(rowBackground, inlineSwitch ? Brushes.Transparent : SoftKeyPopupDesign.CardSurface);
        root.SetValue(rowBorder, inlineSwitch ? Brushes.Transparent : SoftKeyPopupDesign.CardBorder);
        root.SetValue(Border.CornerRadiusProperty, new CornerRadius(inlineSwitch ? 8 : SoftKeyPopupDesign.CardCornerRadius));
        root.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        root.SetValue(UIElement.SnapsToDevicePixelsProperty, true);
        if (!preview) root.SetBinding(Border.PaddingProperty, TemplateBinding("Padding"));

        var row = new FrameworkElementFactory(preview ? typeof(Grid) : typeof(DockPanel));
        bool toggleSwitch = settingsRow && !radio;

        var box = new FrameworkElementFactory(typeof(Border));
        box.Name = "Box";
        box.SetValue(DockPanel.DockProperty, settingsRow ? Dock.Right : Dock.Left);
        box.SetValue(FrameworkElement.WidthProperty, toggleSwitch ? 42.0 : 20.0);
        box.SetValue(FrameworkElement.HeightProperty, toggleSwitch ? 22.0 : 20.0);
        box.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        box.SetValue(FrameworkElement.MarginProperty, settingsRow
            ? new Thickness(inlineSwitch ? 8 : 12, 0, 0, 0)
            : new Thickness(0, 0, 10, 0));
        box.SetValue(Border.CornerRadiusProperty, new CornerRadius(toggleSwitch ? 11 : radio ? 10 : 5));
        box.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        box.SetValue(Border.BorderBrushProperty, settingsRow ? ToggleOffBorder : SoftKeyPopupDesign.ControlOutline);
        box.SetValue(Border.BackgroundProperty, toggleSwitch ? ToggleOffTrack : SoftKeyPopupDesign.CardSurface);

        if (preview)
        {
            box.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right);
            box.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Top);
            box.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 6, 6, 0));
            box.SetValue(FrameworkElement.WidthProperty, 16d);
            box.SetValue(FrameworkElement.HeightProperty, 16d);
        }
        bool dot = radio && !preview;
        var mark = new FrameworkElementFactory(toggleSwitch || dot ? typeof(Ellipse) : typeof(Path));
        mark.Name = "Mark";
        mark.SetValue(FrameworkElement.WidthProperty, toggleSwitch ? 16.0 : preview ? 10.0 : dot ? 8.0 : 13.0);
        mark.SetValue(FrameworkElement.HeightProperty, toggleSwitch ? 16.0 : preview ? 8.0 : dot ? 8.0 : 10.0);
        mark.SetValue(FrameworkElement.HorizontalAlignmentProperty, toggleSwitch ? HorizontalAlignment.Left : HorizontalAlignment.Center);
        mark.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        if (toggleSwitch)
        {
            mark.SetValue(FrameworkElement.MarginProperty, new Thickness(2, 0, 0, 0));
            mark.SetValue(Shape.FillProperty, SoftKeyPopupDesign.OnAccentText);
        }
        else if (dot)
        {
            mark.SetValue(Shape.FillProperty, SoftKeyPopupDesign.OnAccentText);
            mark.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed);
        }
        else
        {
            mark.SetValue(Path.DataProperty, Geometry.Parse("M 0,4 L 3.5,7.5 L 10,0"));
            mark.SetValue(Path.StrokeProperty, SoftKeyPopupDesign.OnAccentText);
            mark.SetValue(Path.StrokeThicknessProperty, 2.0);
            mark.SetValue(Path.StretchProperty, Stretch.Uniform);
            mark.SetValue(Path.StrokeStartLineCapProperty, PenLineCap.Round);
            mark.SetValue(Path.StrokeEndLineCapProperty, PenLineCap.Round);
            mark.SetValue(Path.StrokeLineJoinProperty, PenLineJoin.Round);
            mark.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed);
        }
        box.AppendChild(mark);
        row.AppendChild(box);

        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        if (preview) content.SetBinding(FrameworkElement.MarginProperty, TemplateBinding("Padding"));
        content.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
        content.SetBinding(ContentPresenter.ContentProperty, TemplateBinding("Content"));
        row.AppendChild(content);
        root.AppendChild(row);
        template.VisualTree = root;

        var checkedState = new Trigger { Property = IsCheckedProperty, Value = true };
        if (toggleSwitch)
        {
            checkedState.Setters.Add(new Setter(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right, "Mark"));
            checkedState.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(0, 0, 2, 0), "Mark"));
        }
        else
        {
            checkedState.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "Mark"));
        }
        checkedState.Setters.Add(new Setter(Border.BackgroundProperty, SoftKeyPopupDesign.Accent, "Box"));
        checkedState.Setters.Add(new Setter(Border.BorderBrushProperty, SoftKeyPopupDesign.Accent, "Box"));
        if (radio)
            checkedState.Setters.Add(new Setter(rowBorder, SoftKeyPopupDesign.ActionBorder, "Root"));
        else if (!settingsRow)
        {
            checkedState.Setters.Add(new Setter(rowBackground, SoftKeyPopupDesign.FieldSelected, "Root"));
            checkedState.Setters.Add(new Setter(rowBorder, SoftKeyPopupDesign.ActionBorder, "Root"));
        }
        template.Triggers.Add(checkedState);

        var hovered = new MultiTrigger { Conditions = { new(IsMouseOverProperty, true), new(IsEnabledProperty, true) } };
        hovered.Setters.Add(new Setter(rowBackground, SoftKeyPopupDesign.CardHoverSurface, "Root"));
        hovered.Setters.Add(new Setter(rowBorder, SoftKeyPopupDesign.CardHoverBorder, "Root"));
        template.Triggers.Add(hovered);

        var pressed = new Trigger { Property = IsPressedProperty, Value = true };
        pressed.Setters.Add(new Setter(rowBackground, SoftKeyPopupDesign.ActionPressed, "Root"));
        template.Triggers.Add(pressed);

        var focused = new Trigger { Property = IsKeyboardFocusedProperty, Value = true };
        focused.Setters.Add(new Setter(rowBorder, SoftKeyPopupDesign.Accent, "Root"));
        template.Triggers.Add(focused);

        var disabled = new Trigger { Property = IsEnabledProperty, Value = false };
        disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.5, "Root"));
        template.Triggers.Add(disabled);
        return template;
    }
}
