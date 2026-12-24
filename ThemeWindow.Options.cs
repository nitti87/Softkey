using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

sealed partial class ThemeWindow
{
    enum ThemeThumbKind { Light, Dark, System }

    static readonly Brush OptionSelectedFill = SoftKeyTheme.Paint(0xE8F1F8, 0x1D2B38, ThemeInk.Accent);
    static readonly Brush SwatchIdleRing = SoftKeyTheme.Paint(Color.FromArgb(0x38, 0x20, 0x2B, 0x35), Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF));
    static readonly Brush RecommendedPillBg = SoftKeyTheme.Paint(0xECEBE6, 0x1A2029);

    static readonly ControlTemplate OptionTemplate = new(typeof(RadioButton))
    {
        VisualTree = new FrameworkElementFactory(typeof(ContentPresenter))
    };

    readonly List<(ThemeAccent Accent, Border Primary, Border Secondary)> swatches = new();
    readonly List<(ThemeAccent Accent, RadioButton Radio, Action<bool> Repaint)> accentChips = new();
    readonly List<Border> lightThumbEnters = new();
    readonly List<Border> darkThumbEnters = new();
    readonly List<(KeyboardStyle Style, RadioButton Radio, ContentControl ThumbHost, Action<bool> Repaint)> styleChips = new();
    readonly Slider depth3DSlider = new();
    TextBlock depth3DValueText;
    Button depth3DDown, depth3DUp;
    TextBlock accentSubtitle;
    bool syncingAccents;
    bool syncingStyles;

    static string Depth3DLabel(int percent) => percent switch
    {
        <= 0 => "Platt",
        <= 20 => "Mycket mjuk",
        <= 40 => "Mjuk",
        <= 70 => "Standard",
        <= 90 => "Tydlig",
        _ => "Kraftig"
    };

    static Path CheckGlyph(double size, Brush ink, double thickness = 2.0) => new()
    {
        Data = Geometry.Parse("M1,6 L4.6,9.6 L12.2,2"), Stroke = ink, StrokeThickness = thickness,
        Stretch = Stretch.Uniform, Width = size, Height = size,
        StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
    };

    static void AnimateOpacity(FrameworkElement element, double target, bool animate)
    {
        double from = element.Opacity;
        var duration = SoftKeyHoverTransition.Duration;
        if (!animate || !element.IsLoaded || duration == TimeSpan.Zero || Math.Abs(from - target) <= 0.01)
        {
            element.BeginAnimation(OpacityProperty, null);
            element.Opacity = target;
            return;
        }
        element.Opacity = target;
        element.BeginAnimation(OpacityProperty, new DoubleAnimation(from, target, duration)
        {
            EasingFunction = SoftKeyHoverTransition.Easing(), FillBehavior = FillBehavior.Stop
        });
    }

    static DockPanel SectionCardHeader(string title, string hint)
    {
        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 9), LastChildFill = false };
        var heading = new TextBlock
        {
            Text = title, FontSize = 13.5, FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.PrimaryText, VerticalAlignment = VerticalAlignment.Center
        };
        var subtitle = new TextBlock
        {
            Text = hint, FontSize = 11.5, Foreground = SoftKeyPopupDesign.SecondaryText,
            VerticalAlignment = VerticalAlignment.Center
        };
        DockPanel.SetDock(heading, Dock.Left);
        DockPanel.SetDock(subtitle, Dock.Right);
        row.Children.Add(heading);
        row.Children.Add(subtitle);
        return row;
    }

    void UpdateModeThumbnails(ThemeChoice resolved)
    {
        foreach (var (accent, primary, secondary) in swatches)
        {
            var choice = resolved with { Options = resolved.Options with { Accent = accent } };
            primary.Background = SoftKeyTheme.Sample(SoftKeyPopupDesign.PrimaryAccent, choice);
            secondary.Background = SoftKeyTheme.Sample(SoftKeyPopupDesign.SecondaryAccent, choice);
        }
        var lightAccent = SoftKeyTheme.Sample(SoftKeyKeyDesign.EnterFace,
            new ThemeChoice(false, new ThemeOptions(false, resolved.Options.Accent, default, default)));
        var darkAccent = SoftKeyTheme.Sample(SoftKeyKeyDesign.EnterFace,
            new ThemeChoice(true, new ThemeOptions(false, resolved.Options.Accent, default, default)));
        foreach (var border in lightThumbEnters) border.Background = lightAccent;
        foreach (var border in darkThumbEnters) border.Background = darkAccent;
        bool follow = resolved.Options.FollowWindows;
        if (accentSubtitle != null)
            accentSubtitle.Text = follow ? "Följer Windows-accentfärg" : "Primärfärg och sekundärfärg";
        syncingAccents = true;
        try
        {
            foreach (var (accent, radio, repaint) in accentChips)
            {
                radio.IsEnabled = !follow;
                radio.IsChecked = accent == resolved.Options.Accent;
                repaint(false);
            }
        }
        finally { syncingAccents = false; }
    }

    Border MiniKeyboardCanvas(bool darkTheme)
    {
        var bg = SoftKeyTheme.Rgb(darkTheme ? 0x191D23 : 0xF4F3EF);
        var barPill = SoftKeyTheme.Rgb(darkTheme ? 0x7A8A9E : 0x9EA6AC);
        var rightPill = SoftKeyTheme.Rgb(darkTheme ? 0x4B586A : 0xC2C2BC);
        var keyFill = SoftKeyTheme.Rgb(darkTheme ? 0x272D36 : 0xFFFEFB);
        var keyEdge = SoftKeyTheme.Rgb(darkTheme ? 0x404957 : 0xC7C8C5);

        var enter = new Border { CornerRadius = new CornerRadius(2), Margin = new Thickness(1, 0, 0, 0) };
        if (darkTheme) darkThumbEnters.Add(enter);
        else lightThumbEnters.Add(enter);

        var keys = new UniformGrid { Rows = 1, Columns = 5, Margin = new Thickness(0, 5, 0, 0) };
        for (int i = 0; i < 4; i++)
        {
            keys.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(2), Background = new SolidColorBrush(keyFill),
                BorderBrush = new SolidColorBrush(keyEdge), BorderThickness = new Thickness(1),
                Margin = new Thickness(i == 0 ? 0 : 1, 0, 1, 0)
            });
        }
        keys.Children.Add(enter);

        var topRow = new DockPanel { LastChildFill = false };
        var leftDot = new Border { Width = 28, Height = 4, CornerRadius = new CornerRadius(2), Background = new SolidColorBrush(barPill) };
        var rightDot = new Border { Width = 14, Height = 4, CornerRadius = new CornerRadius(2), Background = new SolidColorBrush(rightPill) };
        DockPanel.SetDock(leftDot, Dock.Left);
        DockPanel.SetDock(rightDot, Dock.Right);
        topRow.Children.Add(leftDot);
        topRow.Children.Add(rightDot);

        var layout = new DockPanel { Margin = new Thickness(7, 6, 7, 6) };
        DockPanel.SetDock(topRow, Dock.Top);
        layout.Children.Add(topRow);
        layout.Children.Add(keys);

        return new Border
        {
            Width = 146, Height = 46, Background = new SolidColorBrush(bg),
            Child = layout
        };
    }

    UIElement BuildModeThumbnail(ThemeThumbKind kind)
    {
        var borderColor = SoftKeyTheme.Rgb(kind switch
        {
            ThemeThumbKind.Light => 0xCFCFC9,
            ThemeThumbKind.Dark => 0x4B586A,
            _ => 0x58667A
        });

        UIElement content;
        if (kind == ThemeThumbKind.Light)
        {
            content = MiniKeyboardCanvas(darkTheme: false);
        }
        else if (kind == ThemeThumbKind.Dark)
        {
            content = MiniKeyboardCanvas(darkTheme: true);
        }
        else
        {
            var split = new Grid { Width = 146, Height = 46 };
            split.Children.Add(MiniKeyboardCanvas(darkTheme: true));
            var lightHalf = MiniKeyboardCanvas(darkTheme: false);
            lightHalf.Clip = Geometry.Parse("M 0,0 L 146,0 L 0,46 Z");
            split.Children.Add(lightHalf);

            var winGrid = new UniformGrid { Rows = 2, Columns = 2, Width = 8.5, Height = 8.5 };
            for (int i = 0; i < 4; i++)
                winGrid.Children.Add(new Rectangle { Fill = Brushes.White, Margin = new Thickness(0.55) });
            var winBadge = new Border
            {
                Width = 16, Height = 16, CornerRadius = new CornerRadius(4),
                Background = new SolidColorBrush(Color.FromArgb(0xB8, 0x0B, 0x0F, 0x15)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(0x45, 0xFF, 0xFF, 0xFF)),
                BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 4, 4),
                Child = winGrid
            };
            split.Children.Add(winBadge);
            content = split;
        }

        return new Border
        {
            Height = 46, CornerRadius = new CornerRadius(6),
            BorderBrush = new SolidColorBrush(borderColor), BorderThickness = new Thickness(1),
            ClipToBounds = true, IsHitTestVisible = false,
            Child = new Viewbox { Stretch = Stretch.UniformToFill, Child = content }
        };
    }

    RadioButton Mode(string title, ThemeThumbKind kind)
    {
        bool isDark = kind == ThemeThumbKind.Dark;
        bool follow = kind == ThemeThumbKind.System;
        bool selected = follow ? pending.Options.FollowWindows : !pending.Options.FollowWindows && pending.Dark == isDark;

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
        var check = CheckGlyph(11, SoftKeyPopupDesign.IconAccent, 2.2);
        check.Margin = new Thickness(5, 1, 0, 0);
        check.VerticalAlignment = VerticalAlignment.Center;

        var labelRow = new StackPanel
        {
            Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 7, 0, 0),
            Children =
            {
                new TextBlock { Text = title, FontSize = 12.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center },
                check
            }
        };

        var inner = new StackPanel
        {
            Margin = new Thickness(8),
            Children = { BuildModeThumbnail(kind), labelRow }
        };

        var face = new Border
        {
            CornerRadius = new CornerRadius(9), BorderThickness = new Thickness(1),
            Background = SoftKeyPopupDesign.DialogSurface, ClipToBounds = true,
            Child = new Grid { Children = { hoverOverlay, selectedOverlay, inner } }
        };

        var radio = new RadioButton
        {
            GroupName = "ThemeMode", Template = OptionTemplate, Content = face, IsChecked = selected,
            MinHeight = 90, Foreground = SoftKeyPopupDesign.PrimaryText,
            Margin = new Thickness(kind == ThemeThumbKind.Light ? 0 : 4, 0, kind == ThemeThumbKind.System ? 0 : 4, 0),
            HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch
        };
        AutomationProperties.SetName(radio, title);

        void Paint(bool animate)
        {
            bool on = radio.IsChecked == true;
            bool over = radio.IsMouseOver || radio.IsKeyboardFocusWithin;
            check.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            face.BorderBrush = on ? SoftKeyPopupDesign.ActionBorder
                : over ? SoftKeyPopupDesign.ControlOutline : SoftKeyPopupDesign.CardBorder;
            AnimateOpacity(selectedOverlay, on ? 1.0 : 0.0, animate);
            AnimateOpacity(hoverOverlay, !on && over ? 1.0 : 0.0, animate);
        }

        radio.Checked += (_, _) =>
        {
            Paint(animate: true);
            Change(new ThemeChoice(follow ? applied.Dark : isDark, pending.Options with { FollowWindows = follow }));
        };
        radio.Unchecked += (_, _) => Paint(animate: true);
        radio.MouseEnter += (_, _) => Paint(animate: true);
        radio.MouseLeave += (_, _) => Paint(animate: true);
        radio.IsKeyboardFocusWithinChanged += (_, _) => Paint(animate: true);
        Paint(animate: false);
        return radio;
    }

    RadioButton AccentChip(ThemeAccent accent)
    {
        var name = ThemePalette.Name(accent);
        bool selected = pending.Options.Accent == accent;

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

        var check = CheckGlyph(11, Brushes.White, 2.1);
        check.HorizontalAlignment = HorizontalAlignment.Left;
        check.VerticalAlignment = VerticalAlignment.Center;
        check.Margin = new Thickness(11, 0, 0, 0);
        check.IsHitTestVisible = false;

        var primaryFill = new Border();
        var secondaryFill = new Border { IsHitTestVisible = false };
        swatches.Add((accent, primaryFill, secondaryFill));

        var swatchCanvas = new Grid { Children = { primaryFill, secondaryFill, check } };
        swatchCanvas.SizeChanged += (_, e) =>
        {
            double w = e.NewSize.Width, h = e.NewSize.Height;
            if (w <= 0 || h <= 0) return;
            swatchCanvas.Clip = new RectangleGeometry(new Rect(0, 0, w, h), 5, 5);
            var clip = new StreamGeometry();
            using (var ctx = clip.Open())
            {
                ctx.BeginFigure(new Point(w * 0.80, 0), true, true);
                ctx.LineTo(new Point(w, 0), false, false);
                ctx.LineTo(new Point(w, h), false, false);
                ctx.LineTo(new Point(w * 0.38, h), false, false);
            }
            clip.Freeze();
            secondaryFill.Clip = clip;
        };

        var swatchFrame = new Border
        {
            Height = 28, CornerRadius = new CornerRadius(6),
            BorderThickness = new Thickness(1), BorderBrush = SwatchIdleRing,
            SnapsToDevicePixels = true, IsHitTestVisible = false,
            Child = swatchCanvas
        };

        var caption = new TextBlock
        {
            Text = name, FontSize = 11.5, FontWeight = FontWeights.SemiBold,
            TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 6, 0, 0),
            TextTrimming = TextTrimming.CharacterEllipsis
        };

        var inner = new StackPanel
        {
            Margin = new Thickness(7, 7, 7, 7),
            Children = { swatchFrame, caption }
        };

        var face = new Border
        {
            CornerRadius = new CornerRadius(9), BorderThickness = new Thickness(1),
            Background = SoftKeyPopupDesign.DialogSurface, ClipToBounds = true,
            Child = new Grid { Children = { hoverOverlay, selectedOverlay, inner } }
        };

        var radio = new RadioButton
        {
            GroupName = "ThemeAccent", Template = OptionTemplate, Content = face, IsChecked = selected,
            Tag = accent, ToolTip = name, MinHeight = 66,
            Margin = new Thickness(accent == ThemeAccent.Slate ? 0 : 3, 0, accent == ThemeAccent.Burgundy ? 0 : 3, 0),
            Foreground = SoftKeyPopupDesign.PrimaryText,
            HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch
        };
        AutomationProperties.SetName(radio, name);
        AutomationProperties.SetHelpText(radio, "Övre vänstra fältet visar primärfärgen för Enter och OK, nedre högra fältet visar sekundärfärgen för markeringar och detaljer.");

        void Paint(bool animate)
        {
            bool on = radio.IsChecked == true;
            bool enabled = radio.IsEnabled;
            bool over = enabled && (radio.IsMouseOver || radio.IsKeyboardFocusWithin);
            check.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            caption.Foreground = on ? SoftKeyPopupDesign.PrimaryText : SoftKeyPopupDesign.SecondaryText;
            face.Opacity = enabled || on ? 1.0 : 0.45;
            face.BorderBrush = on ? SoftKeyPopupDesign.ActionBorder
                : over ? SoftKeyPopupDesign.ControlOutline : SoftKeyPopupDesign.CardBorder;
            AnimateOpacity(selectedOverlay, on ? 1.0 : 0.0, animate);
            AnimateOpacity(hoverOverlay, !on && over ? 1.0 : 0.0, animate);
        }

        radio.Checked += (_, _) =>
        {
            Paint(animate: !syncingAccents);
            if (!syncingAccents) Change(pending with { Options = pending.Options with { Accent = accent } });
        };
        radio.Unchecked += (_, _) => Paint(animate: !syncingAccents);
        radio.MouseEnter += (_, _) => Paint(animate: true);
        radio.MouseLeave += (_, _) => Paint(animate: true);
        radio.IsKeyboardFocusWithinChanged += (_, _) => Paint(animate: true);
        accentChips.Add((accent, radio, Paint));
        Paint(animate: false);
        return radio;
    }

    StackPanel AppearancePage()
    {
        var modes = new UniformGrid { Rows = 1, Children = { light, dark, system } };
        var modeCard = SoftKeySettingsDesign.Card(new StackPanel
        {
            Children = { SectionCardHeader("Färgläge", "Välj tema för hela appen"), modes }
        });

        var colors = new UniformGrid { Rows = 1, Columns = 5 };
        foreach (var accent in Enum.GetValues<ThemeAccent>())
            colors.Children.Add(AccentChip(accent));

        var accentHeader = SectionCardHeader("Accentfärg", "Primärfärg och sekundärfärg");
        accentSubtitle = (TextBlock)accentHeader.Children[1];
        var accentCard = SoftKeySettingsDesign.Card(new StackPanel
        {
            Children = { accentHeader, colors }
        });
        accentCard.Margin = new Thickness(0, 10, 0, 0);

        return new StackPanel { Children = { modeCard, accentCard } };
    }

    Border BuildStyleThumbnail(KeyboardStyle style, ThemeChoice resolved)
    {
        var choice = resolved with { Options = resolved.Options with { Style = style } };
        bool classic = style == KeyboardStyle.Classic;
        var metrics = Key3DMetrics.FromPercent(resolved.Options.EffectiveDepth3D);
        int thumbBase = metrics.BasePx == 0 ? 0 : Math.Max(1, (int)Math.Round(metrics.BasePx * 0.65));
        double latchShift = thumbBase == 0 ? 0 : Math.Max(0.5, thumbBase * 0.45);
        Brush Sample(Brush brush) => SoftKeyTheme.Sample(brush, choice);
        UIElement MiniCap(string label, double width, Brush face, Brush skirt, Brush edge, Brush ink,
            bool latched = false, bool homing = false)
        {
            var inner = new Grid
            {
                Children =
                {
                    new TextBlock
                    {
                        Text = label, FontSize = 8.5, FontWeight = FontWeights.SemiBold, Foreground = ink,
                        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                        Margin = homing ? new Thickness(0, -1.5, 0, 1.5) : new Thickness(0)
                    }
                }
            };
            if (homing)
            {
                inner.Children.Add(new Border
                {
                    Width = 7, Height = 1.2, CornerRadius = new CornerRadius(0.6),
                    Background = Sample(SoftKeyKeyDesign.HomingMark),
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(0, 0, 0, 2.5)
                });
            }
            var baseWall = new Border
            {
                Background = skirt, BorderBrush = Sample(SoftKeyKeyDesign.KeyBaseRim),
                BorderThickness = thumbBase >= 2 ? new Thickness(1, 0, 1, 1) : new Thickness(0),
                CornerRadius = new CornerRadius(4),
                Margin = new Thickness(0, thumbBase >= 2 ? 1.5 : 0.5, 0, 0),
                Visibility = thumbBase > 0 ? Visibility.Visible : Visibility.Collapsed,
                IsHitTestVisible = false
            };
            var top = new Border
            {
                Background = face, BorderBrush = edge, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Margin = latched
                    ? new Thickness(0, latchShift, 0, Math.Max(0, thumbBase - latchShift))
                    : new Thickness(0, 0, 0, thumbBase),
                Child = inner
            };
            return new Grid
            {
                Width = width, Height = 24, Margin = new Thickness(1.5, 0, 1.5, 0),
                Children = { baseWall, top }
            };
        }

        var escCap = classic
            ? MiniCap("Esc", 26, Sample(SoftKeyKeyDesign.FunctionKey), Sample(SoftKeyKeyDesign.KeyModSkirt), Sample(SoftKeyKeyDesign.ModKeyOutline), Sample(SoftKeyKeyDesign.ModKeyText))
            : MiniCap("Esc", 26, Sample(SoftKeyKeyDesign.EscFace), Sample(SoftKeyKeyDesign.EscSkirt), Sample(SoftKeyKeyDesign.EscBorder), Brushes.White);

        var row1 = new StackPanel
        {
            Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center,
            Children =
            {
                escCap,
                MiniCap("1", 22, Sample(SoftKeyKeyDesign.LetterKey), Sample(SoftKeyKeyDesign.KeySkirt), Sample(SoftKeyKeyDesign.KeyOutline), Sample(SoftKeyKeyDesign.LetterKeyText)),
                MiniCap("2", 22, Sample(SoftKeyKeyDesign.LetterKey), Sample(SoftKeyKeyDesign.KeySkirt), Sample(SoftKeyKeyDesign.KeyOutline), Sample(SoftKeyKeyDesign.LetterKeyText)),
                MiniCap("3", 22, Sample(SoftKeyKeyDesign.LetterKey), Sample(SoftKeyKeyDesign.KeySkirt), Sample(SoftKeyKeyDesign.KeyOutline), Sample(SoftKeyKeyDesign.LetterKeyText))
            }
        };
        var row2 = new StackPanel
        {
            Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 3.5, 0, 0),
            Children =
            {
                MiniCap("Caps", 32, Sample(SoftKeyKeyDesign.ModifierKey), Sample(SoftKeyKeyDesign.KeyModSkirt), Sample(SoftKeyKeyDesign.ModKeyOutline), Sample(SoftKeyKeyDesign.ModKeyText), latched: true),
                MiniCap("F", 22, Sample(SoftKeyKeyDesign.LetterKey), Sample(SoftKeyKeyDesign.KeySkirt), Sample(SoftKeyKeyDesign.KeyOutline), Sample(SoftKeyKeyDesign.LetterKeyText), homing: !classic),
                MiniCap("Enter", 41, Sample(SoftKeyKeyDesign.EnterFace), Sample(SoftKeyKeyDesign.EnterShadow), Sample(SoftKeyKeyDesign.EnterBorder), Brushes.White)
            }
        };

        var well = new Border
        {
            Background = Sample(SoftKeyKeyDesign.KeyWellSurface),
            BorderBrush = Sample(SoftKeyKeyDesign.KeyWellBorder),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(6, 6, 6, 6),
            Child = new StackPanel { Children = { row1, row2 } }
        };

        return new Border
        {
            Background = Sample(SoftKeyKeyDesign.ChassisSurface),
            BorderBrush = Sample(SoftKeyKeyDesign.Outline),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(5),
            IsHitTestVisible = false,
            Child = well
        };
    }

    void UpdateStyleThumbnails(ThemeChoice resolved)
    {
        syncingStyles = true;
        try
        {
            foreach (var (style, radio, host, repaint) in styleChips)
            {
                host.Content = BuildStyleThumbnail(style, resolved);
                radio.IsChecked = resolved.Options.Style == style;
                repaint(false);
            }
            int depth = resolved.Options.EffectiveDepth3D;
            depth3DSlider.Value = depth;
            if (depth3DValueText != null)
                depth3DValueText.Text = $"{depth} % · {Depth3DLabel(depth)}";
            if (depth3DDown != null)
            {
                depth3DDown.IsEnabled = depth > ThemeOptions.MinDepth3D;
                depth3DDown.Opacity = depth3DDown.IsEnabled ? 1 : 0.45;
            }
            if (depth3DUp != null)
            {
                depth3DUp.IsEnabled = depth < ThemeOptions.MaxDepth3D;
                depth3DUp.Opacity = depth3DUp.IsEnabled ? 1 : 0.45;
            }
        }
        finally { syncingStyles = false; }
    }

    RadioButton StyleCard(KeyboardStyle style, string title, string detail)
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
        var check = CheckGlyph(10.5, SoftKeyPopupDesign.IconAccent, 2.2);
        check.Margin = new Thickness(5, 1, 0, 0);
        check.VerticalAlignment = VerticalAlignment.Center;

        var thumbHost = new ContentControl { IsHitTestVisible = false };
        var titleRow = new StackPanel
        {
            Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 8, 0, 0),
            Children =
            {
                new TextBlock { Text = title, FontSize = 12.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center },
                check
            }
        };
        var desc = new TextBlock
        {
            Text = detail, FontSize = 11, Foreground = SoftKeyPopupDesign.SecondaryText,
            TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center,
            Margin = new Thickness(1, 3, 1, 0)
        };
        var inner = new StackPanel
        {
            Margin = new Thickness(8),
            Children = { thumbHost, titleRow, desc }
        };
        var face = new Border
        {
            CornerRadius = new CornerRadius(9), BorderThickness = new Thickness(1),
            Background = SoftKeyPopupDesign.DialogSurface, ClipToBounds = true,
            Child = new Grid { Children = { hoverOverlay, selectedOverlay, inner } }
        };
        var radio = new RadioButton
        {
            GroupName = nameof(KeyboardStyle), Template = OptionTemplate, Content = face,
            Tag = style, IsChecked = pending.Options.Style == style, MinHeight = 136,
            Margin = new Thickness(style == KeyboardStyle.Classic ? 0 : 4, 0, style == KeyboardStyle.Retro ? 0 : 4, 0),
            Foreground = SoftKeyPopupDesign.PrimaryText,
            HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch
        };
        AutomationProperties.SetName(radio, title);
        AutomationProperties.SetHelpText(radio, detail);

        void Paint(bool animate)
        {
            bool on = radio.IsChecked == true;
            bool over = radio.IsMouseOver || radio.IsKeyboardFocusWithin;
            check.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            face.BorderBrush = on ? SoftKeyPopupDesign.ActionBorder
                : over ? SoftKeyPopupDesign.ControlOutline : SoftKeyPopupDesign.CardBorder;
            AnimateOpacity(selectedOverlay, on ? 1.0 : 0.0, animate);
            AnimateOpacity(hoverOverlay, !on && over ? 1.0 : 0.0, animate);
        }

        radio.Checked += (_, _) =>
        {
            Paint(animate: !syncingStyles);
            if (!syncingStyles) Change(pending with { Options = pending.Options with { Style = style } });
        };
        radio.Unchecked += (_, _) => Paint(animate: !syncingStyles);
        radio.MouseEnter += (_, _) => Paint(animate: true);
        radio.MouseLeave += (_, _) => Paint(animate: true);
        radio.IsKeyboardFocusWithinChanged += (_, _) => Paint(animate: true);
        styleChips.Add((style, radio, thumbHost, Paint));
        Paint(animate: false);
        return radio;
    }

    StackPanel StylePage()
    {
        var grid = new UniformGrid { Rows = 1, Columns = 3 };
        grid.Children.Add(StyleCard(KeyboardStyle.Classic, "Klassisk", "SoftKeys ursprungliga utseende utan röd Esc."));
        grid.Children.Add(StyleCard(KeyboardStyle.Obsidian, "Obsidian", "Tvåtonad kontrast med mörkt chassi."));
        grid.Children.Add(StyleCard(KeyboardStyle.Retro, "Retro", "Varm skandinavisk sten och terrakotta-Esc."));
        var styleCard = SoftKeySettingsDesign.Card(new StackPanel
        {
            Children = { SectionCardHeader("Tangentbordsstil", "Välj utseende på tangenterna"), grid }
        });

        int initialDepth = pending.Options.EffectiveDepth3D;
        depth3DValueText = new TextBlock
        {
            Text = $"{initialDepth} % · {Depth3DLabel(initialDepth)}",
            FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.ActionText
        };
        var valuePill = new Border
        {
            CornerRadius = new CornerRadius(10), Padding = new Thickness(9, 2, 9, 2),
            Background = SoftKeyPopupDesign.ActionSurface, BorderBrush = SoftKeyPopupDesign.ActionBorder,
            BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center,
            Child = depth3DValueText
        };
        var sliderHeader = new DockPanel { Margin = new Thickness(0, 0, 0, 8), LastChildFill = false };
        var sliderTitle = new TextBlock
        {
            Text = "3D-effekt på tangenterna", FontSize = 13.5, FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.PrimaryText, VerticalAlignment = VerticalAlignment.Center
        };
        DockPanel.SetDock(sliderTitle, Dock.Left);
        DockPanel.SetDock(valuePill, Dock.Right);
        sliderHeader.Children.Add(sliderTitle);
        sliderHeader.Children.Add(valuePill);

        SoftKeySettingsDesign.ConfigureSlider(depth3DSlider, "3D-effekt", initialDepth,
            ThemeOptions.MinDepth3D, ThemeOptions.MaxDepth3D, ThemeOptions.Depth3DStep);
        depth3DDown = SoftKeySettingsDesign.CreateStepButton("−", "Minska 3D-effekt", () =>
            depth3DSlider.Value = Math.Max(ThemeOptions.MinDepth3D, depth3DSlider.Value - ThemeOptions.Depth3DStep));
        depth3DUp = SoftKeySettingsDesign.CreateStepButton("+", "Öka 3D-effekt", () =>
            depth3DSlider.Value = Math.Min(ThemeOptions.MaxDepth3D, depth3DSlider.Value + ThemeOptions.Depth3DStep));
        depth3DSlider.Margin = new Thickness(8, 0, 8, 0);
        depth3DSlider.ValueChanged += (_, _) =>
        {
            if (syncingStyles) return;
            Change(pending with { Options = (pending.Options with { Depth3D = (int)depth3DSlider.Value }).Validated() });
        };

        var rail = new DockPanel();
        DockPanel.SetDock(depth3DDown, Dock.Left);
        DockPanel.SetDock(depth3DUp, Dock.Right);
        rail.Children.Add(depth3DDown);
        rail.Children.Add(depth3DUp);
        rail.Children.Add(depth3DSlider);

        var scaleLabels = new Grid { Margin = new Thickness(44, 2, 44, 0) };
        scaleLabels.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        scaleLabels.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        scaleLabels.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        TextBlock ScaleCaption(string text, HorizontalAlignment align) => new()
        {
            Text = text, FontSize = 10.5, Foreground = SoftKeyPopupDesign.SecondaryText, HorizontalAlignment = align
        };
        var leftLabel = ScaleCaption("Platt (0 %)", HorizontalAlignment.Left);
        var midLabel = ScaleCaption("Standard (60 %)", HorizontalAlignment.Center);
        var rightLabel = ScaleCaption("Kraftig (100 %)", HorizontalAlignment.Right);
        Grid.SetColumn(midLabel, 1);
        Grid.SetColumn(rightLabel, 2);
        scaleLabels.Children.Add(leftLabel);
        scaleLabels.Children.Add(midLabel);
        scaleLabels.Children.Add(rightLabel);

        var depthCard = SoftKeySettingsDesign.Card(new StackPanel
        {
            Children = { sliderHeader, rail, scaleLabels }
        });
        depthCard.Margin = new Thickness(0, 10, 0, 0);

        return new StackPanel { Children = { styleCard, depthCard } };
    }

    static RadioButton Level<T>(string title, string detail, T value, T selected, UIElement glyph, Action choose,
        bool recommended = false) where T : struct, Enum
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
        var accentStrip = new Border
        {
            Width = 3, HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 6, 0, 6), CornerRadius = new CornerRadius(0, 2, 2, 0),
            Background = SoftKeyPopupDesign.ActionText, Opacity = 0, IsHitTestVisible = false
        };

        var radioDot = new Ellipse
        {
            Width = 8, Height = 8, Fill = SoftKeyPopupDesign.ActionText,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        var radioRing = new Border
        {
            Width = 18, Height = 18, CornerRadius = new CornerRadius(9),
            BorderThickness = new Thickness(1.6), Background = SoftKeyPopupDesign.DialogSurface,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0),
            Child = radioDot
        };

        var titleRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        titleRow.Children.Add(new TextBlock
        {
            Text = title, FontSize = 13.5, FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.PrimaryText, VerticalAlignment = VerticalAlignment.Center
        });
        if (recommended)
        {
            titleRow.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(8), Padding = new Thickness(6, 1, 6, 1),
                Margin = new Thickness(7, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
                Background = RecommendedPillBg, BorderBrush = SoftKeyPopupDesign.CardBorder,
                BorderThickness = new Thickness(1),
                Child = new TextBlock
                {
                    Text = "Rek.", FontSize = 10, FontWeight = FontWeights.SemiBold,
                    Foreground = SoftKeyPopupDesign.SecondaryText
                }
            });
        }

        var textStack = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                titleRow,
                new TextBlock
                {
                    Text = detail, FontSize = 11.5, Foreground = SoftKeyPopupDesign.SecondaryText,
                    TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0)
                }
            }
        };

        var row = new DockPanel { Margin = new Thickness(13, 10, 14, 10) };
        DockPanel.SetDock(radioRing, Dock.Right);
        if (glyph is FrameworkElement glyphEl)
        {
            glyphEl.VerticalAlignment = VerticalAlignment.Center;
            glyphEl.Margin = new Thickness(0, 0, 13, 0);
            glyphEl.IsHitTestVisible = false;
            DockPanel.SetDock(glyphEl, Dock.Left);
            row.Children.Add(radioRing);
            row.Children.Add(glyphEl);
        }
        else
        {
            row.Children.Add(radioRing);
        }
        row.Children.Add(textStack);

        var face = new Border
        {
            CornerRadius = new CornerRadius(9), BorderThickness = new Thickness(1),
            Background = SoftKeyPopupDesign.CardSurface, BorderBrush = SoftKeyPopupDesign.CardBorder,
            ClipToBounds = true,
            Child = new Grid { Children = { hoverOverlay, selectedOverlay, accentStrip, row } }
        };

        var radio = new RadioButton
        {
            GroupName = typeof(T).Name, Template = OptionTemplate, Content = face,
            Tag = value, IsChecked = value.Equals(selected), MinHeight = 66,
            HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch
        };
        AutomationProperties.SetName(radio, title);
        AutomationProperties.SetHelpText(radio, detail);

        void Paint(bool animate)
        {
            bool on = radio.IsChecked == true;
            bool over = radio.IsMouseOver || radio.IsKeyboardFocusWithin;
            radioDot.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            radioRing.BorderBrush = on ? SoftKeyPopupDesign.ActionBorder : SoftKeyPopupDesign.ControlOutline;
            face.BorderBrush = on ? SoftKeyPopupDesign.ActionBorder
                : over ? SoftKeyPopupDesign.ActionBorder : SoftKeyPopupDesign.CardBorder;
            AnimateOpacity(selectedOverlay, on ? 1.0 : 0.0, animate);
            AnimateOpacity(accentStrip, on ? 1.0 : 0.0, animate);
            AnimateOpacity(hoverOverlay, !on && over ? 1.0 : 0.0, animate);
        }

        radio.Checked += (_, _) => { Paint(animate: true); choose(); };
        radio.Unchecked += (_, _) => Paint(animate: true);
        radio.MouseEnter += (_, _) => Paint(animate: true);
        radio.MouseLeave += (_, _) => Paint(animate: true);
        radio.IsKeyboardFocusWithinChanged += (_, _) => Paint(animate: true);
        Paint(animate: false);
        return radio;
    }

    static Border ContrastGlyph(KeyContrast level)
    {
        var edge = level == KeyContrast.Strong ? SoftKeyPopupDesign.PrimaryText
            : level == KeyContrast.Soft ? SoftKeyPopupDesign.CardBorder : SoftKeyPopupDesign.ControlOutline;
        double thickness = level == KeyContrast.Strong ? 1.7 : 1.0;
        double opacity = level == KeyContrast.Soft ? 0.72 : 1.0;

        Border MiniKey(Thickness margin) => new()
        {
            Width = 15, Height = 20, CornerRadius = new CornerRadius(3), Margin = margin,
            Background = SoftKeyKeyDesign.LetterFace, BorderBrush = edge,
            BorderThickness = new Thickness(thickness), Opacity = opacity
        };

        return new Border
        {
            Width = 46, Height = 36, CornerRadius = new CornerRadius(6),
            Background = SoftKeyKeyDesign.TraySurface, BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1),
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Children = { MiniKey(new Thickness(0, 0, 1.5, 0)), MiniKey(new Thickness(1.5, 0, 0, 0)) }
            }
        };
    }

    static Border FeedbackGlyph(KeyFeedback level)
    {
        Brush face = level == KeyFeedback.Subtle ? SoftKeyKeyDesign.FunctionFace
            : level == KeyFeedback.Clear ? SoftKeyKeyDesign.EnterFace : SoftKeyPopupDesign.ActionSurface;
        Brush edge = level == KeyFeedback.Subtle ? SoftKeyPopupDesign.ControlOutline : SoftKeyPopupDesign.ActionBorder;
        Brush ink = level == KeyFeedback.Clear ? Brushes.White : SoftKeyPopupDesign.PrimaryText;
        Brush bar = level == KeyFeedback.Subtle ? Brushes.Transparent
            : level == KeyFeedback.Clear ? Brushes.White : SoftKeyPopupDesign.ActionText;

        var keyContent = new Grid
        {
            Children =
            {
                new TextBlock
                {
                    Text = "A", FontSize = 11, FontWeight = FontWeights.Bold, Foreground = ink,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, -1, 0, 1)
                },
                new Border
                {
                    Width = 12, Height = 2, CornerRadius = new CornerRadius(1),
                    Background = bar, VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(0, 0, 0, 2)
                }
            }
        };

        return new Border
        {
            Width = 46, Height = 36, CornerRadius = new CornerRadius(6),
            Background = SoftKeyKeyDesign.TraySurface, BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1),
            Child = new Border
            {
                Width = 28, Height = 23, CornerRadius = new CornerRadius(4),
                Background = face, BorderBrush = edge, BorderThickness = new Thickness(1.2),
                Child = keyContent
            }
        };
    }

    StackPanel ContrastPage()
    {
        var page = new StackPanel
        {
            Children =
            {
                new TextBlock
                {
                    Text = "Tangenternas kontrast", FontSize = 13.5, FontWeight = FontWeights.SemiBold,
                    Foreground = SoftKeyPopupDesign.PrimaryText, Margin = new Thickness(2, 0, 0, 8)
                }
            }
        };
        var items = new[]
        {
            (KeyContrast.Soft, "Mjuk", "Dämpade kanter och lugnare kontrast mot ytan.", false),
            (KeyContrast.Standard, "Standard", "Balanserad tydlighet för vardagligt skrivande.", true),
            (KeyContrast.Strong, "Förstärkt", "Skarpare tangentramar och tydligare separation.", false)
        };
        for (int i = 0; i < items.Length; i++)
        {
            var (value, title, detail, recommended) = items[i];
            var option = Level(title, detail, value, pending.Options.Contrast, ContrastGlyph(value), () =>
                Change(pending with { Options = pending.Options with { Contrast = value } }), recommended);
            if (i > 0) option.Margin = new Thickness(0, 8, 0, 0);
            page.Children.Add(option);
        }
        return page;
    }

    StackPanel FeedbackPage()
    {
        var page = new StackPanel
        {
            Children =
            {
                new TextBlock
                {
                    Text = "Visuell återkoppling", FontSize = 13.5, FontWeight = FontWeights.SemiBold,
                    Foreground = SoftKeyPopupDesign.PrimaryText, Margin = new Thickness(2, 0, 0, 8)
                }
            }
        };
        var items = new[]
        {
            (KeyFeedback.Subtle, "Diskret", "Lugn färgskiftning vid hovring och mjukt klicksvar.", false),
            (KeyFeedback.Standard, "Standard", "Tydlig hovring och klar accentmarkering vid klick.", true),
            (KeyFeedback.Clear, "Tydlig", "Starkare färgskifte, ljus kant och tydligaste klicksvar.", false)
        };
        for (int i = 0; i < items.Length; i++)
        {
            var (value, title, detail, recommended) = items[i];
            var option = Level(title, detail, value, pending.Options.Feedback, FeedbackGlyph(value), () =>
                Change(pending with { Options = pending.Options with { Feedback = value } }), recommended);
            if (i > 0) option.Margin = new Thickness(0, 8, 0, 0);
            page.Children.Add(option);
        }
        return page;
    }
}
