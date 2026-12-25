using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

sealed partial class ThemeWindow
{
    readonly List<RadioButton> profiles = new();
    readonly List<Action<ThemeOptions>> refreshControls = new();
    readonly List<Action<ThemeOptions>> refreshDetails = new();
    readonly Button profilesModeButton = CreateSegmentButton();
    readonly Button detailsModeButton = CreateSegmentButton();
    readonly Button finishToggle = CreateSegmentButton();
    readonly Ellipse customDetailsDot = CreateModeDot();
    readonly Ellipse customFinishDot = CreateModeDot();
    readonly Button resetFinish = SoftKeyButtonDesign.Action("Återställ profil");
    readonly Button resetDetails = SoftKeyButtonDesign.Action("Återställ detaljer");
    readonly Button restoreDepthButton = SoftKeyButtonDesign.Action("Sätt 3D till 60 %", primary: true);
    readonly StackPanel fineTuning = new();
    readonly StackPanel detailsView = new();
    Border styles;
    Border resetBar, flatNoticeBar;
    StackPanel profilesView;
    Run baseProfileNameRun, baseProfileCustomRun;
    TextBlock detailsStatusText;
    int surfaceMode;

    static Ellipse CreateModeDot() => new()
    {
        Width = 6, Height = 6, Fill = SoftKeyPopupDesign.ActionBorder,
        Margin = new Thickness(5, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
        Visibility = Visibility.Collapsed, IsHitTestVisible = false
    };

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

    static Button CreateSegmentButton(double height = 26, double paddingX = 10) => new()
    {
        Template = SoftKeyButtonDesign.ButtonTemplate(6),
        Height = height, Padding = new Thickness(paddingX, 0, paddingX, 0),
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

    void SetSurfaceMode(int mode, bool animate = true)
    {
        surfaceMode = mode;
        profilesView.Visibility = mode == 0 ? Visibility.Visible : Visibility.Hidden;
        detailsView.Visibility = mode == 1 ? Visibility.Visible : Visibility.Hidden;
        fineTuning.Visibility = mode == 2 ? Visibility.Visible : Visibility.Hidden;
        PaintSegment(profilesModeButton, mode == 0, animate);
        PaintSegment(detailsModeButton, mode == 1, animate);
        PaintSegment(finishToggle, mode == 2, animate);
    }

    void ChangeFinish(KeyFinish value)
    {
        if (!syncingStyles)
        {
            var next = value.Validated();
            var nextDetails = pending.Options.Details.Validated(pending.Options.Style, next.Profile);
            Change(pending with { Options = pending.Options with { Finish = next, Details = nextDetails } });
        }
    }

    void ChangeDetails(Func<ThemeOptions, ThemeOptions> update)
    {
        if (!syncingStyles)
            Change(pending with { Options = update(pending.Options).Validated() });
    }

    void RefreshFinish(ThemeOptions options)
    {
        var value = options.Finish;
        bool flat = options.EffectiveDepth3D == 0;
        bool detailsCustom = options.Details.HasCustom(options.Style, value.Profile);
        foreach (var radio in profiles) radio.IsChecked = (KeyProfile)radio.Tag == value.Profile;
        foreach (var refresh in refreshControls) refresh(options);
        foreach (var refresh in refreshDetails) refresh(options);
        customDetailsDot.Visibility = detailsCustom ? Visibility.Visible : Visibility.Collapsed;
        customFinishDot.Visibility = value.Custom ? Visibility.Visible : Visibility.Collapsed;
        if (baseProfileNameRun != null) baseProfileNameRun.Text = ProfileName(value.Profile);
        if (baseProfileCustomRun != null) baseProfileCustomRun.Text = value.Custom ? " (anpassad)" : "";
        resetFinish.IsEnabled = value.Custom;
        resetFinish.Opacity = value.Custom ? 1 : 0.45;
        if (resetBar != null && flatNoticeBar != null)
        {
            resetBar.Visibility = flat ? Visibility.Hidden : Visibility.Visible;
            flatNoticeBar.Visibility = flat ? Visibility.Visible : Visibility.Hidden;
        }
        if (detailsStatusText != null)
            detailsStatusText.Text = detailsCustom
                ? "Anpassade detaljer"
                : $"Standard för {ThemePalette.StyleName(options.Style)} · {ProfileName(value.Profile)}";
        resetDetails.IsEnabled = detailsCustom;
        resetDetails.Opacity = detailsCustom ? 1 : 0.45;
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

    static readonly Brush SwitchTrackOff = SoftKeyTheme.Paint(0xC8C6BE, 0x3D4654);

    ToggleButton BuildSwitchCard(string label, Func<ThemeOptions, bool> read, Func<ThemeOptions, bool, ThemeOptions> write, bool left)
    {
        var knobMove = new TranslateTransform(0, 0);
        var knob = new Ellipse
        {
            Width = 14, Height = 14, Fill = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(2, 0, 0, 0), RenderTransform = knobMove, IsHitTestVisible = false
        };
        var track = new Border
        {
            Width = 34, Height = 20, CornerRadius = new CornerRadius(10),
            Background = SwitchTrackOff, VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false, Child = knob
        };
        var text = new TextBlock
        {
            Text = label, FontSize = 12, FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.PrimaryText, VerticalAlignment = VerticalAlignment.Center
        };
        var row = new DockPanel { LastChildFill = false };
        DockPanel.SetDock(text, Dock.Left);
        DockPanel.SetDock(track, Dock.Right);
        row.Children.Add(text);
        row.Children.Add(track);
        var face = new Border
        {
            Background = SoftKeyPopupDesign.DialogSurface, BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 6, 10, 6), Height = 34, Child = row
        };
        var toggle = new CheckBox
        {
            Content = face, Template = new ControlTemplate(typeof(CheckBox)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) },
            IsChecked = read(pending.Options),
            Margin = new Thickness(left ? 0 : 4, 0, left ? 4 : 0, 0),
            HorizontalContentAlignment = HorizontalAlignment.Stretch
        };
        AutomationProperties.SetName(toggle, label);

        void Paint(bool animate)
        {
            bool on = toggle.IsChecked == true;
            bool over = toggle.IsMouseOver || toggle.IsKeyboardFocusWithin;
            SoftKeyHoverTransition.Apply(face, Border.BackgroundProperty, over ? SoftKeyPopupDesign.CardHoverSurface : SoftKeyPopupDesign.DialogSurface, animate);
            SoftKeyHoverTransition.Apply(face, Border.BorderBrushProperty, over ? SoftKeyPopupDesign.ActionBorder : SoftKeyPopupDesign.CardBorder, animate);
            SoftKeyHoverTransition.Apply(track, Border.BackgroundProperty, on ? SoftKeyPopupDesign.Accent : SwitchTrackOff, animate);
            double target = on ? 14.0 : 0.0;
            if (animate && toggle.IsLoaded && SoftKeyHoverTransition.Duration != TimeSpan.Zero)
            {
                double from = knobMove.X;
                knobMove.X = target;
                knobMove.BeginAnimation(TranslateTransform.XProperty,
                    new DoubleAnimation(from, target, SoftKeyHoverTransition.Duration)
                    { EasingFunction = SoftKeyHoverTransition.Easing(), FillBehavior = FillBehavior.Stop });
            }
            else
            {
                knobMove.BeginAnimation(TranslateTransform.XProperty, null);
                knobMove.X = target;
            }
        }

        bool paintedOn = read(pending.Options);
        toggle.Click += (_, _) =>
        {
            bool next = toggle.IsChecked == true;
            paintedOn = next;
            Paint(animate: true);
            ChangeDetails(o => write(o, next));
        };
        toggle.MouseEnter += (_, _) => Paint(animate: true);
        toggle.MouseLeave += (_, _) => Paint(animate: true);
        toggle.IsKeyboardFocusWithinChanged += (_, _) => Paint(animate: true);
        refreshDetails.Add(opts =>
        {
            bool next = read(opts);
            if (next != paintedOn || toggle.IsChecked != next)
            {
                toggle.IsChecked = next;
                paintedOn = next;
                Paint(animate: false);
            }
        });
        Paint(animate: false);
        return toggle;
    }

    Border BuildChoiceCard(string title, string firstLabel, string secondLabel,
        Func<ThemeOptions, bool> readSecond, Func<ThemeOptions, bool, ThemeOptions> writeSecond, bool left)
    {
        var first = CreateSegmentButton(height: 22, paddingX: 6);
        var second = CreateSegmentButton(height: 22, paddingX: 6);
        first.Content = new TextBlock { Text = firstLabel, VerticalAlignment = VerticalAlignment.Center };
        second.Content = new TextBlock { Text = secondLabel, VerticalAlignment = VerticalAlignment.Center };
        second.Margin = new Thickness(2, 0, 0, 0);
        AutomationProperties.SetName(first, $"{title}: {firstLabel}");
        AutomationProperties.SetName(second, $"{title}: {secondLabel}");

        var choicesGrid = new UniformGrid { Rows = 1, Columns = 2, Children = { first, second } };
        var track = new Border
        {
            Background = SoftKeyKeyDesign.ModifierFace, BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(7),
            Padding = new Thickness(2), Child = choicesGrid
        };
        var heading = new TextBlock
        {
            Text = title, FontSize = 11.5, FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.PrimaryText, Margin = new Thickness(0, 0, 0, 3)
        };

        void Paint(bool isSecond, bool animate)
        {
            PaintSegment(first, !isSecond, animate);
            PaintSegment(second, isSecond, animate);
        }
        bool paintedSecond = readSecond(pending.Options);
        void Choose(bool isSecond)
        {
            if (paintedSecond == isSecond) return;
            paintedSecond = isSecond;
            Paint(isSecond, true);
            ChangeDetails(o => writeSecond(o, isSecond));
        }
        first.Click += (_, _) => Choose(false);
        second.Click += (_, _) => Choose(true);
        foreach (var (btn, isBtnSecond) in new[] { (first, false), (second, true) })
        {
            btn.MouseEnter += (_, _) => PaintSegment(btn, readSecond(pending.Options) == isBtnSecond, true);
            btn.MouseLeave += (_, _) => PaintSegment(btn, readSecond(pending.Options) == isBtnSecond, true);
            btn.IsKeyboardFocusWithinChanged += (_, _) => PaintSegment(btn, readSecond(pending.Options) == isBtnSecond, true);
        }
        refreshDetails.Add(opts =>
        {
            bool next = readSecond(opts);
            if (next != paintedSecond)
            {
                paintedSecond = next;
                Paint(next, false);
            }
        });
        Paint(paintedSecond, false);

        return new Border
        {
            Background = SoftKeyPopupDesign.DialogSurface, BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8),
            Padding = new Thickness(8, 4, 8, 5),
            Margin = new Thickness(left ? 0 : 4, 5, left ? 4 : 0, 0),
            Child = new StackPanel { Children = { heading, track } }
        };
    }

    Border BuildFinishTile(string name, Func<KeyFinish, int> read, Func<KeyFinish, int, KeyFinish> write, int index, bool requires3D)
    {
        var slider = new Slider { Margin = new Thickness(6, 0, 6, 0) };
        SoftKeySettingsDesign.ConfigureSlider(slider, name, read(pending.Options.Finish), 0, 100, KeyFinish.Step);
        slider.Height = 28;
        var down = SoftKeySettingsDesign.CreateStepButton("−", "Minska " + name.ToLowerInvariant(), () => slider.Value -= KeyFinish.Step);
        var up = SoftKeySettingsDesign.CreateStepButton("+", "Öka " + name.ToLowerInvariant(), () => slider.Value += KeyFinish.Step);
        down.Width = down.Height = up.Width = up.Height = 28;
        down.FontSize = up.FontSize = 14;
        var requiresPill = new Border
        {
            CornerRadius = new CornerRadius(5), Padding = new Thickness(5, 0.5, 5, 0.5),
            Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
            Background = SoftKeyKeyDesign.ModifierFace, Visibility = Visibility.Collapsed,
            Child = new TextBlock { Text = "Kräver 3D", FontSize = 9.5, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.SecondaryText }
        };
        var labelRow = new StackPanel
        {
            Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock { Text = name, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.PrimaryText, VerticalAlignment = VerticalAlignment.Center },
                requiresPill
            }
        };
        var percent = new TextBlock
        {
            FontSize = 11.5, FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.ActionText, VerticalAlignment = VerticalAlignment.Center
        };
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 2), LastChildFill = false };
        DockPanel.SetDock(labelRow, Dock.Left);
        DockPanel.SetDock(percent, Dock.Right);
        header.Children.Add(labelRow);
        header.Children.Add(percent);
        var rail = new DockPanel();
        DockPanel.SetDock(down, Dock.Left);
        DockPanel.SetDock(up, Dock.Right);
        rail.Children.Add(down);
        rail.Children.Add(up);
        rail.Children.Add(slider);

        var tile = new Border
        {
            Background = SoftKeyPopupDesign.DialogSurface,
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(9, 6, 9, 6),
            Margin = new Thickness(index % 2 == 0 ? 0 : 4, index < 2 ? 0 : 4, index % 2 == 0 ? 4 : 0, index < 2 ? 4 : 0),
            Child = new StackPanel { Children = { header, rail } }
        };

        slider.ValueChanged += (_, _) => ChangeFinish(write(pending.Options.Finish, (int)slider.Value));
        refreshControls.Add(options =>
        {
            int v = read(options.Finish);
            bool inactive = requires3D && options.EffectiveDepth3D == 0;
            tile.Opacity = inactive ? 0.48 : 1.0;
            requiresPill.Visibility = inactive ? Visibility.Visible : Visibility.Collapsed;
            slider.Value = v;
            slider.IsEnabled = !inactive;
            percent.Text = $"{v} %";
            down.IsEnabled = !inactive && v > 0;
            up.IsEnabled = !inactive && v < 100;
            down.Opacity = down.IsEnabled ? 1 : 0.45;
            up.Opacity = up.IsEnabled ? 1 : 0.45;
        });

        return tile;
    }

    Border BuildSurfaceCard(UIElement depthSection)
    {
        profilesModeButton.Content = new TextBlock { Text = "Profiler", VerticalAlignment = VerticalAlignment.Center };
        detailsModeButton.Margin = new Thickness(2, 0, 0, 0);
        detailsModeButton.Content = new StackPanel
        {
            Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center,
            Children = { new TextBlock { Text = "Detaljer", VerticalAlignment = VerticalAlignment.Center }, customDetailsDot }
        };
        finishToggle.Margin = new Thickness(2, 0, 0, 0);
        finishToggle.Content = new StackPanel
        {
            Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center,
            Children = { new TextBlock { Text = "Finjustera", VerticalAlignment = VerticalAlignment.Center }, customFinishDot }
        };
        AutomationProperties.SetName(profilesModeButton, "Profiler");
        AutomationProperties.SetName(detailsModeButton, "Detaljer");
        AutomationProperties.SetName(finishToggle, "Finjustera tangentprofil");

        var segmentTrack = new Border
        {
            Background = SoftKeyKeyDesign.ModifierFace,
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(2),
            Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { profilesModeButton, detailsModeButton, finishToggle } }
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

        // View 0: Profiler
        var row = new UniformGrid { Rows = 1, Columns = 4 };
        foreach (var profile in Enum.GetValues<KeyProfile>()) row.Children.Add(ProfileChoice(profile));
        profilesView = new StackPanel
        {
            Children = { row, SoftKeyPopupDesign.Separator(new Thickness(0, 10, 0, 9)), depthSection }
        };

        // View 1: Detaljer
        var switchRow = new UniformGrid { Rows = 1, Columns = 2 };
        switchRow.Children.Add(BuildSwitchCard("Accentfärgad Esc", o => o.EffectiveAccentEsc,
            (o, on) => o with { Details = o.Details with { AccentEsc = on } }, left: true));
        switchRow.Children.Add(BuildSwitchCard("Kännstreck på F/J", o => o.EffectiveHomingMarks,
            (o, on) => o with { Details = o.Details with { HomingMarks = on } }, left: false));

        var typeRow = new UniformGrid { Rows = 1, Columns = 2 };
        typeRow.Children.Add(BuildChoiceCard("Teckenvikt", "Normal", "Tydlig",
            o => o.Details.BoldLegends, (o, on) => o with { Details = o.Details with { BoldLegends = on } }, left: true));
        typeRow.Children.Add(BuildChoiceCard("Teckenplacering", "Centrerad", "Uppe vänster",
            o => o.Details.TopLeftLegends, (o, on) => o with { Details = o.Details with { TopLeftLegends = on } }, left: false));

        var surfaceRow = new UniformGrid { Rows = 1, Columns = 2 };
        surfaceRow.Children.Add(BuildChoiceCard("Ytkaraktär", "Slät", "Matt PBT",
            o => o.EffectiveMatteTexture, (o, on) => o with { Details = o.Details with { MatteTexture = on } }, left: true));
        surfaceRow.Children.Add(BuildChoiceCard("Ljusriktning", "Uppifrån", "Vänster",
            o => o.Details.LeftLight, (o, on) => o with { Details = o.Details with { LeftLight = on } }, left: false));

        detailsStatusText = new TextBlock
        {
            FontSize = 11.5, Foreground = SoftKeyPopupDesign.SecondaryText, VerticalAlignment = VerticalAlignment.Center
        };
        resetDetails.Width = 124;
        resetDetails.Height = 28;
        resetDetails.Margin = new Thickness(0);
        resetDetails.Click += (_, _) => ChangeDetails(o => o with { Details = default });
        var detailsFooter = new DockPanel { LastChildFill = false };
        DockPanel.SetDock(detailsStatusText, Dock.Left);
        DockPanel.SetDock(resetDetails, Dock.Right);
        detailsFooter.Children.Add(detailsStatusText);
        detailsFooter.Children.Add(resetDetails);
        var detailsFooterBar = new Border
        {
            Margin = new Thickness(0, 7, 0, 0),
            Padding = new Thickness(0, 7, 0, 0),
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = detailsFooter
        };
        detailsView.Children.Clear();
        detailsView.Children.Add(switchRow);
        detailsView.Children.Add(typeRow);
        detailsView.Children.Add(surfaceRow);
        detailsView.Children.Add(detailsFooterBar);

        // View 2: Finjustera
        var grid = new UniformGrid { Rows = 2, Columns = 2 };
        grid.Children.Add(BuildFinishTile("Glans", f => f.Values.Gloss, (f, n) => f with { Gloss = n }, 0, requires3D: true));
        grid.Children.Add(BuildFinishTile("Skuggstyrka", f => f.Values.Shadow, (f, n) => f with { Shadow = n }, 1, requires3D: true));
        grid.Children.Add(BuildFinishTile("Hörnradie", f => f.Values.Rounding, (f, n) => f with { Rounding = n }, 2, requires3D: false));
        grid.Children.Add(BuildFinishTile("Skålning", f => f.Values.Dish, (f, n) => f with { Dish = n }, 3, requires3D: true));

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
        resetBar = new Border
        {
            Margin = new Thickness(0, 7, 0, 0),
            Padding = new Thickness(0, 7, 0, 0),
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = resetRow
        };

        var flatNoticeText = new TextBlock
        {
            Text = "3D-effekt är 0 % — bara Hörnradie syns i platt läge.",
            FontSize = 11.2, Foreground = SoftKeyPopupDesign.ActionText,
            VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap
        };
        restoreDepthButton.Width = 124;
        restoreDepthButton.Height = 28;
        restoreDepthButton.Margin = new Thickness(8, 0, 0, 0);
        restoreDepthButton.Click += (_, _) => Change(pending with { Options = (pending.Options with { Depth3D = ThemeOptions.DefaultDepth3D }).Validated() });
        var flatRow = new DockPanel();
        DockPanel.SetDock(restoreDepthButton, Dock.Right);
        flatRow.Children.Add(restoreDepthButton);
        flatRow.Children.Add(flatNoticeText);
        flatNoticeBar = new Border
        {
            Margin = new Thickness(0, 7, 0, 0),
            Padding = new Thickness(9, 4, 6, 4),
            Background = SoftKeyPopupDesign.ActionSurface,
            BorderBrush = SoftKeyPopupDesign.ActionBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Visibility = Visibility.Hidden,
            Child = flatRow
        };

        fineTuning.Children.Clear();
        fineTuning.Children.Add(grid);
        fineTuning.Children.Add(new Grid { Children = { resetBar, flatNoticeBar } });

        profilesModeButton.Click += (_, _) => SetSurfaceMode(0);
        detailsModeButton.Click += (_, _) => SetSurfaceMode(1);
        finishToggle.Click += (_, _) => SetSurfaceMode(2);
        foreach (var (btn, modeIndex) in new[] { (profilesModeButton, 0), (detailsModeButton, 1), (finishToggle, 2) })
        {
            btn.MouseEnter += (_, _) => PaintSegment(btn, surfaceMode == modeIndex, true);
            btn.MouseLeave += (_, _) => PaintSegment(btn, surfaceMode == modeIndex, true);
            btn.IsKeyboardFocusWithinChanged += (_, _) => PaintSegment(btn, surfaceMode == modeIndex, true);
        }

        var views = new Grid { Children = { profilesView, detailsView, fineTuning } };
        SetSurfaceMode(0, animate: false);

        var card = SoftKeySettingsDesign.Card(new StackPanel { Children = { header, views } });
        card.Margin = new Thickness(0, 8, 0, 0);
        return card;
    }
}
