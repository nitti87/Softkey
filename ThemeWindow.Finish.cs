using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;

sealed partial class ThemeWindow
{
    readonly List<RadioButton> profiles = new();
    readonly List<Action<KeyFinish>> refreshControls = new();
    readonly Button profilesModeButton = CreateSegmentButton();
    readonly Button finishToggle = CreateSegmentButton();
    readonly Ellipse customFinishDot = new()
    {
        Width = 6, Height = 6, Fill = SoftKeyPopupDesign.ActionBorder,
        Margin = new Thickness(5, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
        Visibility = Visibility.Collapsed, IsHitTestVisible = false
    };
    readonly Button resetFinish = SoftKeyButtonDesign.Action("Återställ profil");
    readonly StackPanel fineTuning = new();
    Border styles;
    StackPanel profilesView;
    Run baseProfileNameRun, baseProfileCustomRun;
    bool showingFineTuning;

    static string ProfileName(KeyProfile profile) => profile switch
    {
        KeyProfile.Mechanical => "Mekanisk",
        KeyProfile.Porcelain => "Porslin",
        KeyProfile.Nordic => "Nordisk",
        _ => "Standard"
    };

    static string ProfileSubtitle(KeyProfile profile) => profile switch
    {
        KeyProfile.Mechanical => "Matt & skålad",
        KeyProfile.Porcelain => "Blank & rund",
        KeyProfile.Nordic => "Låg & ren",
        _ => "Ursprunglig"
    };

    static Button CreateSegmentButton() => new()
    {
        Template = SoftKeyButtonDesign.ButtonTemplate(6),
        Height = 26, Padding = new Thickness(11, 0, 11, 0),
        Margin = new Thickness(0), FontSize = 11.5, FontWeight = FontWeights.SemiBold,
        BorderThickness = new Thickness(1), Background = Brushes.Transparent,
        BorderBrush = Brushes.Transparent, Foreground = SoftKeyPopupDesign.SecondaryText
    };

    void PaintSegment(Button button, bool active, bool animate)
    {
        bool over = button.IsMouseOver || button.IsKeyboardFocusWithin;
        Brush bg = active ? SoftKeyPopupDesign.CardSurface
            : over ? SoftKeyPopupDesign.CardHoverSurface : Brushes.Transparent;
        Brush edge = active ? SoftKeyPopupDesign.ActionBorder
            : over ? SoftKeyPopupDesign.CardBorder : Brushes.Transparent;
        Brush fg = active ? SoftKeyPopupDesign.ActionText
            : over ? SoftKeyPopupDesign.PrimaryText : SoftKeyPopupDesign.SecondaryText;
        SoftKeyHoverTransition.Apply(button, Control.BackgroundProperty, bg, animate);
        SoftKeyHoverTransition.Apply(button, Control.BorderBrushProperty, edge, animate);
        SoftKeyHoverTransition.Apply(button, Control.ForegroundProperty, fg, animate);
    }

    void SetSurfaceMode(bool tuning, bool animate = true)
    {
        showingFineTuning = tuning;
        profilesView.Visibility = tuning ? Visibility.Hidden : Visibility.Visible;
        fineTuning.Visibility = tuning ? Visibility.Visible : Visibility.Hidden;
        PaintSegment(profilesModeButton, !tuning, animate);
        PaintSegment(finishToggle, tuning, animate);
    }

    void ChangeFinish(KeyFinish value)
    {
        if (!syncingStyles)
            Change(pending with { Options = pending.Options with { Finish = value.Validated() } });
    }

    void RefreshFinish(KeyFinish value)
    {
        foreach (var radio in profiles) radio.IsChecked = (KeyProfile)radio.Tag == value.Profile;
        foreach (var refresh in refreshControls) refresh(value);
        customFinishDot.Visibility = value.Custom ? Visibility.Visible : Visibility.Collapsed;
        if (baseProfileNameRun != null) baseProfileNameRun.Text = ProfileName(value.Profile);
        if (baseProfileCustomRun != null) baseProfileCustomRun.Text = value.Custom ? " (anpassad)" : "";
        resetFinish.IsEnabled = value.Custom;
        resetFinish.Opacity = value.Custom ? 1 : 0.45;
    }

    static Canvas ProfileSilhouette(KeyProfile profile, out Action<Brush> paintStroke)
    {
        var canvas = new Canvas
        {
            Width = 26, Height = 22, HorizontalAlignment = HorizontalAlignment.Center,
            IsHitTestVisible = false
        };
        var shapes = new List<Shape>();
        Rectangle Rect(double x, double y, double w, double h, double r, double strokeThickness, double opacity = 1, Brush fill = null)
        {
            var rect = new Rectangle
            {
                Width = w, Height = h, RadiusX = r, RadiusY = r,
                StrokeThickness = strokeThickness, Opacity = opacity,
                Fill = fill ?? Brushes.Transparent, Stroke = SoftKeyPopupDesign.SecondaryText
            };
            Canvas.SetLeft(rect, x);
            Canvas.SetTop(rect, y);
            shapes.Add(rect);
            canvas.Children.Add(rect);
            return rect;
        }
        Path Stroke(string data, double thickness)
        {
            var path = new Path
            {
                Data = Geometry.Parse(data), StrokeThickness = thickness,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                Stroke = SoftKeyPopupDesign.SecondaryText
            };
            shapes.Add(path);
            canvas.Children.Add(path);
            return path;
        }

        switch (profile)
        {
            case KeyProfile.Mechanical:
                Rect(2, 3, 22, 16, 3, 1.5, 0.45);
                Rect(4, 2, 18, 12, 2.5, 1.5, 1, SoftKeyPopupDesign.CardSurface);
                Stroke("M 7.5,6.5 Q 13,10.5 18.5,6.5", 1.4);
                break;
            case KeyProfile.Porcelain:
                Rect(2.5, 4.5, 21, 14, 6, 1.5, 0.4);
                Rect(2.5, 2.5, 21, 13.5, 6, 1.5, 1, SoftKeyPopupDesign.CardSurface);
                Stroke("M 8.5,6.2 C 10.5,5 13,5 15,5.4", 1.5);
                break;
            case KeyProfile.Nordic:
                Rect(2.5, 8, 21, 10, 2, 1.4, 0.35);
                Rect(2.5, 6.5, 21, 9.5, 2, 1.5, 1, SoftKeyPopupDesign.CardSurface);
                break;
            default:
                Rect(2.5, 5, 21, 13.5, 4, 1.5, 0.4);
                Rect(2.5, 2.5, 21, 13.5, 4, 1.5, 1, SoftKeyPopupDesign.CardSurface);
                break;
        }

        paintStroke = brush => { foreach (var s in shapes) s.Stroke = brush; };
        return canvas;
    }

    RadioButton ProfileChoice(KeyProfile profile)
    {
        var hoverOverlay = new Border
        {
            CornerRadius = new CornerRadius(8), Background = SoftKeyPopupDesign.CardHoverSurface,
            Opacity = 0, IsHitTestVisible = false
        };
        var selectedOverlay = new Border
        {
            CornerRadius = new CornerRadius(8), Background = OptionSelectedFill,
            Opacity = 0, IsHitTestVisible = false
        };
        var check = CheckGlyph(9.5, SoftKeyPopupDesign.IconAccent, 2.1);
        check.Margin = new Thickness(4, 1, 0, 0);
        check.VerticalAlignment = VerticalAlignment.Center;
        var silhouette = ProfileSilhouette(profile, out var paintStroke);
        string name = ProfileName(profile);

        var inner = new StackPanel
        {
            Margin = new Thickness(6, 7, 6, 7),
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                silhouette,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 4, 0, 0),
                    Children =
                    {
                        new TextBlock { Text = name, FontSize = 12, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center },
                        check
                    }
                },
                new TextBlock
                {
                    Text = ProfileSubtitle(profile), FontSize = 10.5,
                    Foreground = SoftKeyPopupDesign.SecondaryText, HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 1, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis
                }
            }
        };
        var face = new Border
        {
            CornerRadius = new CornerRadius(9), BorderThickness = new Thickness(1),
            Background = SoftKeyPopupDesign.DialogSurface, ClipToBounds = true,
            Child = new Grid { Children = { hoverOverlay, selectedOverlay, inner } }
        };
        var radio = new RadioButton
        {
            Template = OptionTemplate, Content = face, Tag = profile, GroupName = nameof(KeyProfile),
            Foreground = SoftKeyPopupDesign.PrimaryText, MinHeight = 76,
            HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch,
            Margin = new Thickness(profile == KeyProfile.Standard ? 0 : 3, 0, profile == KeyProfile.Nordic ? 0 : 3, 0)
        };
        AutomationProperties.SetName(radio, name);
        AutomationProperties.SetHelpText(radio, profile switch
        {
            KeyProfile.Mechanical => "Matt yta med skålade tangenter och tydliga kanter.",
            KeyProfile.Porcelain => "Rundade tangenter med mjuka reflexer.",
            KeyProfile.Nordic => "Låg profil med diskret skugga.",
            _ => "SoftKeys ursprungliga tangentform."
        });
        void Paint(bool animate)
        {
            bool on = radio.IsChecked == true;
            bool over = radio.IsMouseOver || radio.IsKeyboardFocusWithin;
            check.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            paintStroke(on ? SoftKeyPopupDesign.IconAccent : SoftKeyPopupDesign.SecondaryText);
            face.BorderBrush = on ? SoftKeyPopupDesign.ActionBorder
                : over ? SoftKeyPopupDesign.ControlOutline : SoftKeyPopupDesign.CardBorder;
            AnimateOpacity(selectedOverlay, on ? 1.0 : 0.0, animate);
            AnimateOpacity(hoverOverlay, !on && over ? 1.0 : 0.0, animate);
        }
        radio.Checked += (_, _) => { Paint(animate: !syncingStyles); ChangeFinish(new KeyFinish(profile)); };
        radio.Unchecked += (_, _) => Paint(animate: !syncingStyles);
        radio.MouseEnter += (_, _) => Paint(animate: true);
        radio.MouseLeave += (_, _) => Paint(animate: true);
        radio.IsKeyboardFocusWithinChanged += (_, _) => Paint(animate: true);
        profiles.Add(radio);
        Paint(animate: false);
        return radio;
    }

    Border BuildFinishTile(string name, Func<KeyFinish, int> read, Func<KeyFinish, int, KeyFinish> write, int index)
    {
        var slider = new Slider { Margin = new Thickness(6, 0, 6, 0) };
        SoftKeySettingsDesign.ConfigureSlider(slider, name, read(pending.Options.Finish), 0, 100, KeyFinish.Step);
        slider.Height = 28;
        var down = SoftKeySettingsDesign.CreateStepButton("−", "Minska " + name.ToLowerInvariant(), () => slider.Value -= KeyFinish.Step);
        var up = SoftKeySettingsDesign.CreateStepButton("+", "Öka " + name.ToLowerInvariant(), () => slider.Value += KeyFinish.Step);
        down.Width = down.Height = up.Width = up.Height = 28;
        down.FontSize = up.FontSize = 14;
        var label = new TextBlock
        {
            Text = name, FontSize = 12, FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.PrimaryText, VerticalAlignment = VerticalAlignment.Center
        };
        var percent = new TextBlock
        {
            FontSize = 11.5, FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.ActionText, VerticalAlignment = VerticalAlignment.Center
        };
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 2), LastChildFill = false };
        DockPanel.SetDock(label, Dock.Left);
        DockPanel.SetDock(percent, Dock.Right);
        header.Children.Add(label);
        header.Children.Add(percent);
        var rail = new DockPanel();
        DockPanel.SetDock(down, Dock.Left);
        DockPanel.SetDock(up, Dock.Right);
        rail.Children.Add(down);
        rail.Children.Add(up);
        rail.Children.Add(slider);

        slider.ValueChanged += (_, _) => ChangeFinish(write(pending.Options.Finish, (int)slider.Value));
        refreshControls.Add(value =>
        {
            int v = read(value);
            slider.Value = v;
            percent.Text = $"{v} %";
            down.IsEnabled = v > 0;
            up.IsEnabled = v < 100;
            down.Opacity = down.IsEnabled ? 1 : 0.45;
            up.Opacity = up.IsEnabled ? 1 : 0.45;
        });

        return new Border
        {
            Background = SoftKeyPopupDesign.DialogSurface,
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(9, 6, 9, 6),
            Margin = new Thickness(index % 2 == 0 ? 0 : 4, index < 2 ? 0 : 4, index % 2 == 0 ? 4 : 0, index < 2 ? 4 : 0),
            Child = new StackPanel { Children = { header, rail } }
        };
    }

    Border BuildSurfaceCard(UIElement depthSection)
    {
        profilesModeButton.Content = new TextBlock { Text = "Profiler", VerticalAlignment = VerticalAlignment.Center };
        finishToggle.Margin = new Thickness(2, 0, 0, 0);
        finishToggle.Content = new StackPanel
        {
            Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center,
            Children = { new TextBlock { Text = "Finjustera", VerticalAlignment = VerticalAlignment.Center }, customFinishDot }
        };
        AutomationProperties.SetName(profilesModeButton, "Profiler");
        AutomationProperties.SetName(finishToggle, "Finjustera tangentprofil");

        var segmentTrack = new Border
        {
            Background = SoftKeyKeyDesign.ModifierFace,
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(2),
            Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { profilesModeButton, finishToggle } }
        };
        var heading = new TextBlock
        {
            Text = "Tangentform & djup", FontSize = 13.5, FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center, Foreground = SoftKeyPopupDesign.PrimaryText
        };
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 10), LastChildFill = false };
        DockPanel.SetDock(heading, Dock.Left);
        DockPanel.SetDock(segmentTrack, Dock.Right);
        header.Children.Add(heading);
        header.Children.Add(segmentTrack);

        var row = new UniformGrid { Rows = 1, Columns = 4 };
        foreach (var profile in Enum.GetValues<KeyProfile>()) row.Children.Add(ProfileChoice(profile));
        profilesView = new StackPanel
        {
            Children = { row, SoftKeyPopupDesign.Separator(new Thickness(0, 10, 0, 9)), depthSection }
        };

        var grid = new UniformGrid { Rows = 2, Columns = 2 };
        grid.Children.Add(BuildFinishTile("Glans", f => f.Values.Gloss, (f, n) => f with { Gloss = n }, 0));
        grid.Children.Add(BuildFinishTile("Skuggstyrka", f => f.Values.Shadow, (f, n) => f with { Shadow = n }, 1));
        grid.Children.Add(BuildFinishTile("Hörnradie", f => f.Values.Rounding, (f, n) => f with { Rounding = n }, 2));
        grid.Children.Add(BuildFinishTile("Skålning", f => f.Values.Dish, (f, n) => f with { Dish = n }, 3));

        baseProfileNameRun = new Run { FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.PrimaryText };
        baseProfileCustomRun = new Run();
        var baseProfileText = new TextBlock
        {
            FontSize = 11.5, Foreground = SoftKeyPopupDesign.SecondaryText, VerticalAlignment = VerticalAlignment.Center
        };
        baseProfileText.Inlines.Add(new Run("Basprofil: "));
        baseProfileText.Inlines.Add(baseProfileNameRun);
        baseProfileText.Inlines.Add(baseProfileCustomRun);
        resetFinish.Width = 112;
        resetFinish.Height = 28;
        resetFinish.Margin = new Thickness(0);
        resetFinish.Click += (_, _) => ChangeFinish(new KeyFinish(pending.Options.Finish.Profile));
        var resetRow = new DockPanel { LastChildFill = false };
        DockPanel.SetDock(baseProfileText, Dock.Left);
        DockPanel.SetDock(resetFinish, Dock.Right);
        resetRow.Children.Add(baseProfileText);
        resetRow.Children.Add(resetFinish);
        var resetBar = new Border
        {
            Margin = new Thickness(0, 8, 0, 0),
            Padding = new Thickness(0, 8, 0, 0),
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = resetRow
        };
        fineTuning.Children.Clear();
        fineTuning.Children.Add(grid);
        fineTuning.Children.Add(resetBar);

        profilesModeButton.Click += (_, _) => SetSurfaceMode(false);
        finishToggle.Click += (_, _) => SetSurfaceMode(true);
        foreach (var (btn, isTune) in new[] { (profilesModeButton, false), (finishToggle, true) })
        {
            btn.MouseEnter += (_, _) => PaintSegment(btn, showingFineTuning == isTune, true);
            btn.MouseLeave += (_, _) => PaintSegment(btn, showingFineTuning == isTune, true);
            btn.IsKeyboardFocusWithinChanged += (_, _) => PaintSegment(btn, showingFineTuning == isTune, true);
        }

        var views = new Grid { Children = { profilesView, fineTuning } };
        SetSurfaceMode(false, animate: false);

        var card = SoftKeySettingsDesign.Card(new StackPanel { Children = { header, views } });
        card.Margin = new Thickness(0, 8, 0, 0);
        return card;
    }
}
