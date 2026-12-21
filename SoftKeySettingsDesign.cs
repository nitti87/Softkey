using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;

static class SoftKeySettingsDesign
{
    public const double Width = 488;
    public const string LockGlyph = "M 6,10 V 7 A 4,4 0 0 1 14,7 V 10 M 6,10 H 14 Q 16,10 16,12 V 16 Q 16,18 14,18 H 6 Q 4,18 4,16 V 12 Q 4,10 6,10 Z M 10,13 V 15";
    static readonly Brush IconTileUnchecked = SoftKeyTheme.Paint(0xEBEAE5, 0x303845);
    static readonly Brush IconTileHighlightedChecked = SoftKeyTheme.Paint(0xD2E4F2, 0x294C6C, ThemeInk.SecondarySurface);
    static readonly Brush SliderTrack = SoftKeyTheme.Paint(0xDFDED8, 0x343D4B);
    static readonly Brush SliderThumbFill = SoftKeyTheme.Paint(0xFFFEFB, 0x2E3846);
    static readonly Brush SliderThumbBorder = SoftKeyTheme.Paint(0x285879, 0x7EC2F8, ThemeInk.Secondary);
    static readonly Style IconTileStyle = CreateAncestorCheckedStyle(typeof(Border),
        Border.BackgroundProperty, IconTileUnchecked, SoftKeyPopupDesign.ActionSurface);
    static readonly Style HighlightedIconTileStyle = CreateAncestorCheckedStyle(typeof(Border),
        Border.BackgroundProperty, IconTileUnchecked, IconTileHighlightedChecked);
    static readonly Style IconGlyphStyle = CreateAncestorCheckedStyle(typeof(Path),
        Shape.StrokeProperty, SoftKeyPopupDesign.SecondaryText, SoftKeyPopupDesign.IconAccent);

    static Style CreateAncestorCheckedStyle(Type targetType, DependencyProperty property, Brush uncheckedBrush, Brush checkedBrush)
    {
        var style = new Style(targetType);
        style.Setters.Add(new Setter(property, uncheckedBrush));
        var checkedTrigger = new DataTrigger
        {
            Binding = new Binding
            {
                Path = new PropertyPath(ToggleButton.IsCheckedProperty),
                RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(ToggleButton), 1),
                FallbackValue = false
            },
            Value = true
        };
        checkedTrigger.Setters.Add(new Setter(property, checkedBrush));
        style.Triggers.Add(checkedTrigger);
        style.Seal();
        return style;
    }

    public static TextBlock Heading(string label) => new()
    {
        Text = label, FontSize = 13.5, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(2, 0, 0, 8)
    };

    public static SoftKeyCheckBox CheckOption(string label, string detail, UIElement icon, bool inline = false)
    {
        var content = OptionContent(label, detail, icon);
        var option = inline ? SoftKeyCheckBox.InlineSwitch(content) : SoftKeyCheckBox.SettingsRow(content);
        FormatOption(option, label, detail);
        return option;
    }

    public static RadioButton RadioOption(string group, string label, string detail, UIElement icon)
    {
        var option = SoftKeyCheckBox.RadioRow(group, OptionContent(label, detail, icon));
        FormatOption(option, label, detail);
        return option;
    }

    static void FormatOption(ToggleButton option, string label, string detail)
    {
        option.MinHeight = 68;
        option.Padding = new Thickness(13, 10, 14, 10);
        option.Margin = new Thickness(0);
        AutomationProperties.SetName(option, label);
        AutomationProperties.SetHelpText(option, detail);
    }

    static DockPanel OptionContent(string label, string detail, UIElement icon)
    {
        var text = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock { Text = label, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap },
                new TextBlock
                {
                    Text = detail, FontSize = 12, Foreground = SoftKeyPopupDesign.SecondaryText,
                    TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2.5, 0, 0)
                }
            }
        };
        DockPanel.SetDock(icon, Dock.Left);
        return new DockPanel { Children = { icon, text } };
    }

    public static Border Icon(string outline, bool highlightedCard = false) => Icon(new Path
    {
        Data = Geometry.Parse(outline), Style = IconGlyphStyle, StrokeThickness = 1.6,
        Width = 20, Height = 20, Stretch = Stretch.Uniform, StrokeLineJoin = PenLineJoin.Round,
        StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
    }, highlightedCard);

    public static Border Icon(UIElement artwork, bool highlightedCard = false) => new()
    {
        MinWidth = 38, Height = 38, CornerRadius = new CornerRadius(8), Padding = new Thickness(7, 0, 7, 0),
        Margin = new Thickness(0, 0, 13, 0), VerticalAlignment = VerticalAlignment.Center,
        Style = highlightedCard ? HighlightedIconTileStyle : IconTileStyle, Child = artwork, IsHitTestVisible = false
    };

    public static Border Card(UIElement content) => new()
    {
        Background = SoftKeyPopupDesign.CardSurface, BorderBrush = SoftKeyPopupDesign.CardBorder,
        BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(SoftKeyPopupDesign.CardCornerRadius),
        Padding = new Thickness(12, 10, 12, 10), Child = content
    };

    public static void FitDialog(Window window, StackPanel panel, ScrollViewer scroll, double footerReserve, params Button[] actions)
    {
        double preferredWidth = panel.Width;
        SoftKeyPopupDesign.ConfigureWindow(window, available =>
        {
            panel.Width = Math.Min(preferredWidth, Math.Max(280, available.Width - 20));
            scroll.MaxHeight = Math.Max(80, available.Height - footerReserve);
            foreach (var action in actions) action.Width = Math.Min(90, (panel.Width - 44) / actions.Length);
        });
    }

    internal static void ConfigureSlider(Slider slider, string label, int value, int minimum, int maximum, int step)
    {
        slider.Minimum = minimum;
        slider.Maximum = maximum;
        slider.Value = Math.Clamp(value, minimum, maximum);
        slider.SmallChange = step;
        slider.LargeChange = step;
        slider.TickFrequency = step;
        slider.IsSnapToTickEnabled = true;
        slider.IsMoveToPointEnabled = true;
        slider.Template = SliderTemplate;
        slider.Height = 36;
        slider.Background = SliderTrack;
        slider.Foreground = SoftKeyPopupDesign.Accent;
        slider.Resources["SliderThumb"] = SliderThumbFill;
        slider.Resources["SliderThumbHover"] = SoftKeyPopupDesign.ActionSurface;
        slider.Resources["SliderThumbPressed"] = SoftKeyPopupDesign.ActionHover;
        slider.Resources["SliderThumbBorder"] = SliderThumbBorder;
        AutomationProperties.SetName(slider, label);
    }

    internal static Button CreateStepButton(string text, string help, Action onClick)
    {
        var button = SoftKeyButtonDesign.Action(text);
        button.Width = button.Height = 36;
        button.FontSize = 16;
        button.FontWeight = FontWeights.SemiBold;
        button.Margin = new Thickness(0);
        button.ToolTip = help;
        AutomationProperties.SetName(button, help);
        button.Click += (_, _) => onClick();
        return button;
    }

    public static FrameworkElement SliderRow(string label, Slider slider, int value, int minimum, int maximum,
        int step, string unit, Slider scaleWith = null, Func<int, string> formatValue = null, Border rowIcon = null,
        string headingIcon = null, string shortLabel = null)
    {
        ConfigureSlider(slider, label, value, minimum, maximum, step);

        var amount = new TextBlock { FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.PrimaryText };
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        var badge = new Border
        {
            MinWidth = 52, CornerRadius = new CornerRadius(8), Padding = new Thickness(8, 2, 8, 2),
            Background = SoftKeyPopupDesign.DialogFooter, BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1), Child = amount
        };
        amount.TextAlignment = TextAlignment.Center;
        DockPanel.SetDock(badge, Dock.Right);
        header.Children.Add(rowIcon ?? badge);
        if (headingIcon != null)
        {
            badge.Background = SoftKeyPopupDesign.ActionSurface;
            badge.BorderBrush = SoftKeyPopupDesign.ActionBorder;
            badge.CornerRadius = new CornerRadius(12);
            amount.Foreground = SoftKeyPopupDesign.ActionText;
            amount.FontSize = 13;
            header.Children.Add(new TextBlock
            {
                Text = headingIcon, Width = 32, FontSize = 17, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.IconAccent,
                VerticalAlignment = VerticalAlignment.Center
            });
        }
        header.Children.Add(new TextBlock
        {
            Text = shortLabel ?? label, FontSize = headingIcon == null ? 13 : 14, FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center, TextWrapping = headingIcon == null ? TextWrapping.NoWrap : TextWrapping.Wrap
        });
        var stepDown = CreateStepButton("−", "Minska " + label.ToLowerInvariant(), () => slider.Value -= step);
        var stepUp = CreateStepButton("+", "Öka " + label.ToLowerInvariant(), () => slider.Value += step);
        void ShowValue()
        {
            int chosen = (int)slider.Value;
            int scaled = scaleWith is { Value: > 0 } ? KeyboardLayout.ScaledGap(chosen, (int)scaleWith.Value) : chosen;
            amount.Text = formatValue?.Invoke(chosen) ?? (scaled == chosen ? $"{chosen} {unit}" : $"{chosen} → {scaled} {unit}");
            stepDown.IsEnabled = slider.Value > slider.Minimum;
            stepUp.IsEnabled = slider.Value < slider.Maximum;
            stepDown.Opacity = stepDown.IsEnabled ? 1 : 0.45;
            stepUp.Opacity = stepUp.IsEnabled ? 1 : 0.45;
        }
        slider.ValueChanged += (_, _) => ShowValue();
        if (scaleWith != null) scaleWith.ValueChanged += (_, _) => ShowValue();
        ShowValue();

        var rail = new DockPanel();
        DockPanel.SetDock(stepDown, Dock.Left);
        DockPanel.SetDock(stepUp, Dock.Right);
        rail.Children.Add(stepDown);
        rail.Children.Add(stepUp);
        slider.Margin = new Thickness(8, 0, 8, 0);
        rail.Children.Add(slider);
        if (rowIcon == null) return new StackPanel { Children = { header, rail } };

        header.Margin = new Thickness(0);
        badge.MinWidth = 62;
        badge.VerticalAlignment = VerticalAlignment.Center;
        var row = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto } },
            RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition { Height = GridLength.Auto } },
            Children = { header, rail, badge }
        };
        Grid.SetColumn(badge, 2);
        void ArrangeRow(bool narrow)
        {
            row.ColumnDefinitions[0].Width = narrow ? new GridLength(1, GridUnitType.Star) : new GridLength(166);
            row.ColumnDefinitions[1].Width = new GridLength(narrow ? 0 : 1, GridUnitType.Star);
            Grid.SetRow(rail, narrow ? 1 : 0);
            Grid.SetColumn(rail, narrow ? 0 : 1);
            Grid.SetColumnSpan(rail, narrow ? 3 : 1);
            badge.Margin = new Thickness(narrow ? 0 : 12, 0, 0, 0);
            header.Margin = new Thickness(0, 0, 0, narrow ? 5 : 0);
        }
        ArrangeRow(false);
        row.SizeChanged += (_, e) => { if (e.WidthChanged) ArrangeRow(e.NewSize.Width < 440); };
        return row;
    }

    static readonly ControlTemplate SliderTemplate = (ControlTemplate)XamlReader.Parse("""
        <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                         xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="{x:Type Slider}">
            <Grid Background="Transparent">
                <Border Background="{TemplateBinding Background}" CornerRadius="3" Height="6"
                        VerticalAlignment="Center" Margin="10,0"/>
                <Track x:Name="PART_Track">
                    <Track.DecreaseRepeatButton>
                        <RepeatButton Command="{x:Static Slider.DecreaseLarge}" Focusable="False">
                            <RepeatButton.Template>
                                <ControlTemplate TargetType="{x:Type RepeatButton}">
                                    <Grid Background="Transparent">
                                        <Border Height="6" VerticalAlignment="Center" CornerRadius="3"
                                                Background="{Binding Foreground, RelativeSource={RelativeSource AncestorType=Slider}}"/>
                                    </Grid>
                                </ControlTemplate>
                            </RepeatButton.Template>
                        </RepeatButton>
                    </Track.DecreaseRepeatButton>
                    <Track.Thumb>
                        <Thumb Width="24">
                            <Thumb.Template>
                                <ControlTemplate TargetType="{x:Type Thumb}">
                                    <Grid Background="Transparent">
                                        <Ellipse x:Name="Handle" Width="19" Height="19" Fill="{DynamicResource SliderThumb}" StrokeThickness="2"
                                                 Stroke="{DynamicResource SliderThumbBorder}"/>
                                    </Grid>
                                    <ControlTemplate.Triggers>
                                        <Trigger Property="IsMouseOver" Value="True">
                                            <Setter TargetName="Handle" Property="Fill" Value="{DynamicResource SliderThumbHover}"/>
                                        </Trigger>
                                        <Trigger Property="IsDragging" Value="True">
                                            <Setter TargetName="Handle" Property="Fill" Value="{DynamicResource SliderThumbPressed}"/>
                                        </Trigger>
                                    </ControlTemplate.Triggers>
                                </ControlTemplate>
                            </Thumb.Template>
                        </Thumb>
                    </Track.Thumb>
                    <Track.IncreaseRepeatButton>
                        <RepeatButton Command="{x:Static Slider.IncreaseLarge}" Focusable="False">
                            <RepeatButton.Template>
                                <ControlTemplate TargetType="{x:Type RepeatButton}">
                                    <Border Background="Transparent"/>
                                </ControlTemplate>
                            </RepeatButton.Template>
                        </RepeatButton>
                    </Track.IncreaseRepeatButton>
                </Track>
            </Grid>
        </ControlTemplate>
        """);
}
