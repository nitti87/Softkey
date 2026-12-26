using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

// Display-only samples. All brushes come from the pending palette, without changing
// the desktop or sending input. The four pages share one fixed aspect ratio.
sealed class ThemeSamples : Viewbox
{
    readonly DispatcherTimer timer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(780) };
    readonly Border[] states = new Border[3];
    readonly KeyCapBorder[] stateWalls = new KeyCapBorder[3];
    readonly TextBlock[] stateLabels = new TextBlock[3];
    readonly Border[] stateBars = new Border[3];
    readonly Border[] styleCaps = new Border[2];
    readonly TextBlock[] styleLabels = new TextBlock[2];
    readonly Border[] styleBars = new Border[2];
    readonly Border[] styleHomings = new Border[2];
    ThemeChoice choice;
    int activePage;
    int phase;
    bool animate;

    internal ThemeSamples()
    {
        IsHitTestVisible = false;
        AutomationProperties.SetName(this, "Förhandsvisning av SoftKey");
        timer.Tick += (_, _) =>
        {
            if (!SystemParameters.ClientAreaAnimation)
            {
                Stop();
                if (activePage == 1) PresentStyle(1);
                else if (activePage == 3) Present(0);
                return;
            }
            if (activePage == 1) PresentStyle((phase + 1) % 4);
            else if (activePage == 3) Present((phase + 1) % 4);
        };
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible && animate && SystemParameters.ClientAreaAnimation) timer.Start();
            else timer.Stop();
        };
    }

    internal void Stop()
    {
        animate = false;
        timer.Stop();
    }

    Brush Ink(Brush brush) => SoftKeyTheme.Sample(brush, choice);

    internal void Show(int page, ThemeChoice value, Settings settings)
    {
        Stop();
        activePage = page;
        choice = value;
        var stage = new Border
        {
            Width = 480, Height = page == 1 ? 120 : 208, CornerRadius = new CornerRadius(9),
            Background = Ink(page == 1 ? SoftKeyKeyDesign.ChassisSurface : SoftKeyKeyDesign.KeyWellSurface),
            BorderBrush = page == 0 ? Brushes.Transparent : Ink(SoftKeyKeyDesign.KeyWellBorder),
            BorderThickness = new Thickness(page == 0 ? 0 : 1)
        };
        Child = stage;
        if (page == 0)
        {
            stage.Child = new Image { Source = ThemePreview.Draw(choice, settings) };
            return;
        }
        if (page == 1)
        {
            stage.Child = BuildStyleShowcase(settings);
            timer.Interval = TimeSpan.FromMilliseconds(680);
            animate = SystemParameters.ClientAreaAnimation;
            if (animate)
            {
                PresentStyle(0);
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
                {
                    if (activePage == 1 && animate && SystemParameters.ClientAreaAnimation) PresentStyle(1);
                }));
                if (IsVisible) timer.Start();
            }
            else
            {
                PresentStyle(1);
            }
            return;
        }
        if (page == 2)
        {
            stage.Child = BuildContrastCluster(settings);
            return;
        }
        stage.Child = BuildFeedbackProgression();
        timer.Interval = TimeSpan.FromMilliseconds(780);
        Present(0);
        animate = SystemParameters.ClientAreaAnimation;
        if (animate && IsVisible) timer.Start();
    }

    UIElement BuildStyleShowcase(Settings settings)
    {
        var opts = choice.Options;
        bool accentEsc = opts.EffectiveAccentEsc;
        bool homingMarks = opts.EffectiveHomingMarks;
        bool boldLegends = opts.Details.BoldLegends;
        bool topLeftLegends = opts.Details.TopLeftLegends;
        bool lightLetters = ThemePalette.HasLightLetterKeys(choice);
        bool showAltGr = settings.SecondaryKeyLegendsEnabled && settings.SecondaryAltGrLegendsEnabled;
        int depthPercent = opts.EffectiveDepth3D;
        var depth = Key3DMetrics.For(opts);
        bool mechanical = opts.Finish.Profile == KeyProfile.Mechanical;
        double height = mechanical ? 68 : 66;
        double baseH = MechanicalKey.Depth(opts, height, depth.BasePx * 1.35);
        double topOffset = mechanical || depth.BasePx == 0 ? 0 : Math.Min(3, baseH);
        double latchShift = depth.LatchTravelY * 1.35;

        styleCaps[0] = styleCaps[1] = null;
        styleLabels[0] = styleLabels[1] = null;
        styleBars[0] = styleBars[1] = null;
        styleHomings[0] = styleHomings[1] = null;

        UIElement ShowcaseKey(string label, double width, Brush face, Brush skirt, Brush edge, Brush text,
            double fontSize = 18, bool homing = false, bool latched = false, bool darkCap = false,
            string altGr = null, int animatedIndex = -1, bool legendKey = false)
        {
            bool alignTopLeft = topLeftLegends && legendKey;
            var labelText = new TextBlock
            {
                Text = label,
                FontSize = alignTopLeft ? Math.Round(fontSize * 0.82) : fontSize,
                FontWeight = boldLegends ? FontWeights.ExtraBold : (legendKey || mechanical ? FontWeights.Bold : FontWeights.SemiBold),
                Foreground = text,
                HorizontalAlignment = alignTopLeft ? HorizontalAlignment.Left : HorizontalAlignment.Center,
                VerticalAlignment = alignTopLeft ? VerticalAlignment.Top : VerticalAlignment.Center,
                Margin = alignTopLeft
                    ? new Thickness(mechanical ? 9 : 7, mechanical ? 4 : 3, 0, 0)
                    : homing ? new Thickness(0, -4, 0, 4) : latched ? new Thickness(0, -3, 0, 3) : new Thickness(0)
            };
            var inner = new Grid
            {
                Children =
                {
                    new Border
                    {
                        CornerRadius = new CornerRadius(6),
                        Background = darkCap ? SoftKeyKeyDesign.KeyFaceDishDark : SoftKeyKeyDesign.KeyFaceDishLight,
                        Opacity = KeyCapBorder.Sheen(opts),
                        IsHitTestVisible = false
                    },
                    new Border
                    {
                        Height = 1, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(5, 0, 5, 0),
                        Background = darkCap ? SoftKeyKeyDesign.KeySheenDarkTopBorder : SoftKeyKeyDesign.KeySheenLightTopBorder,
                        Opacity = KeyCapBorder.Sheen(opts),
                        IsHitTestVisible = false
                    },
                    labelText
                }
            };
            if (altGr != null)
            {
                inner.Children.Add(new TextBlock
                {
                    Text = altGr, FontSize = 11.5, FontWeight = boldLegends ? FontWeights.Bold : FontWeights.SemiBold,
                    Foreground = Ink(SoftKeyKeyDesign.LetterCornerLegendAltGrStandard),
                    HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(0, 0, mechanical ? 8 : 6, mechanical ? 3 : 4)
                });
            }
            if (homing)
            {
                var homingBar = new Border
                {
                    Width = 16, Height = 2.2, CornerRadius = new CornerRadius(1.1),
                    Background = Ink(SoftKeyKeyDesign.HomingMark),
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(0, 0, 0, mechanical ? 5 : 6)
                };
                if (animatedIndex >= 0) styleHomings[animatedIndex] = homingBar;
                inner.Children.Add(homingBar);
            }
            Border activeBar = null;
            if (latched || animatedIndex >= 0)
            {
                activeBar = new Border
                {
                    Width = 22, Height = 2.4, CornerRadius = new CornerRadius(1.2),
                    Background = Ink(animatedIndex == 1 ? Brushes.White
                        : animatedIndex == 0 && lightLetters ? SoftKeyKeyDesign.LetterKeyPressedText
                        : SoftKeyKeyDesign.KeyActiveIndicator),
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(0, 0, 0, mechanical ? 4.5 : 5.5),
                    Visibility = latched ? Visibility.Visible : Visibility.Hidden
                };
                inner.Children.Add(activeBar);
            }
            var baseWall = new KeyCapBorder(opts, true, 8)
            {
                Background = skirt,
                BorderBrush = Ink(SoftKeyKeyDesign.KeyBaseRim),
                BorderThickness = baseH >= 2 ? new Thickness(1, 0, 1, 1) : new Thickness(0),
                Margin = new Thickness(0, topOffset, 0, 0),
                Visibility = baseH > 0 ? Visibility.Visible : Visibility.Collapsed,
                IsHitTestVisible = false
            };
            var top = new KeyCapBorder(opts, false, 8)
            {
                Background = face,
                BorderBrush = edge, BorderThickness = new Thickness(1),
                Margin = latched
                    ? new Thickness(0, latchShift, 0, Math.Max(0, baseH - latchShift))
                    : new Thickness(0, 0, 0, baseH),
                RenderTransform = new TranslateTransform(0, 0),
                Child = inner
            };
            if (animatedIndex >= 0)
            {
                styleCaps[animatedIndex] = top;
                styleLabels[animatedIndex] = labelText;
                styleBars[animatedIndex] = activeBar;
            }
            return new Grid
            {
                Width = width, Height = height, Margin = new Thickness(mechanical ? 2.5 : 4.5, 0, mechanical ? 2.5 : 4.5, 0),
                Children = { baseWall, top }
            };
        }

        var escKey = accentEsc
            ? ShowcaseKey("Esc", 64, Ink(SoftKeyKeyDesign.EscFace), Ink(SoftKeyKeyDesign.EscSkirt), Ink(SoftKeyKeyDesign.EscBorder), Brushes.White, 15, darkCap: true)
            : ShowcaseKey("Esc", 64, Ink(SoftKeyKeyDesign.FunctionKey), Ink(SoftKeyKeyDesign.KeyModSkirt), Ink(SoftKeyKeyDesign.ModKeyOutline), Ink(SoftKeyKeyDesign.ModKeyText), 15, darkCap: choice.Dark);

        string texText = opts.EffectiveMatteTexture ? "Matt PBT" : "Slät yta";
        string caption = $"{(accentEsc ? "Accent-Esc" : "Neutral Esc")}  ·  {(homingMarks ? "F (kännstreck)" : "F")}  ·  2{(showAltGr ? " @" : "")}  ·  {texText}  ·  3D {depthPercent} %";

        return new Border
        {
            Background = Ink(SoftKeyKeyDesign.KeyWellSurface),
            BorderBrush = Ink(SoftKeyKeyDesign.KeyWellBorder),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(11),
            Padding = new Thickness(8, 4, 8, 4),
            Margin = new Thickness(6),
            Child = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Children =
                {
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center,
                        Children =
                        {
                            escKey,
                            ShowcaseKey("F", 62, Ink(SoftKeyKeyDesign.LetterKey), Ink(SoftKeyKeyDesign.KeySkirt), Ink(SoftKeyKeyDesign.KeyOutline), Ink(SoftKeyKeyDesign.LetterKeyText), 20, homing: homingMarks, darkCap: !lightLetters, animatedIndex: 0, legendKey: true),
                            ShowcaseKey("2", 62, Ink(SoftKeyKeyDesign.LetterKey), Ink(SoftKeyKeyDesign.KeySkirt), Ink(SoftKeyKeyDesign.KeyOutline), Ink(SoftKeyKeyDesign.LetterKeyText), 20, darkCap: !lightLetters, altGr: showAltGr ? "@" : null, legendKey: true),
                            ShowcaseKey("Caps", 76, Ink(SoftKeyKeyDesign.KeyHeld), Ink(SoftKeyKeyDesign.KeyModSkirt), Ink(SoftKeyKeyDesign.KeyHeldBorder), Ink(SoftKeyKeyDesign.SlateAccentText), 14, latched: true, darkCap: choice.Dark),
                            ShowcaseKey("Enter", 108, Ink(SoftKeyKeyDesign.EnterFace), Ink(SoftKeyKeyDesign.EnterShadow), Ink(SoftKeyKeyDesign.EnterBorder), Brushes.White, 17, darkCap: true, animatedIndex: 1)
                        }
                    },
                    new TextBlock
                    {
                        Text = caption, FontSize = 11.2, FontWeight = FontWeights.SemiBold,
                        Foreground = Ink(SoftKeyKeyDesign.SecondaryText),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        Margin = new Thickness(0, 6, 0, 0)
                    }
                }
            }
        };
    }

    void PresentStyle(int next)
    {
        phase = next;
        var depth = Key3DMetrics.For(choice.Options);
        double travelY = depth.PressTravelY * 1.35;
        for (int i = 0; i < 2; i++)
        {
            var cap = styleCaps[i];
            if (cap == null) continue;
            bool pressed = (i == 0 && phase == 1) || (i == 1 && phase == 3);
            bool enter = i == 1;
            var fill = enter
                ? (pressed ? SoftKeyKeyDesign.DesktopEnterPressed : SoftKeyKeyDesign.EnterFace)
                : (pressed ? SoftKeyKeyDesign.LetterKeyFlash : SoftKeyKeyDesign.LetterKey);
            var edge = enter
                ? (pressed ? SoftKeyKeyDesign.EnterPressedBorder : SoftKeyKeyDesign.EnterBorder)
                : (pressed ? SoftKeyKeyDesign.LetterKeyPressedBorder : SoftKeyKeyDesign.KeyOutline);
            var ink = enter ? Brushes.White : Ink(pressed ? SoftKeyKeyDesign.LetterKeyPressedText : SoftKeyKeyDesign.LetterKeyText);
            SoftKeyHoverTransition.Apply(cap, Border.BackgroundProperty, Ink(fill));
            SoftKeyHoverTransition.Apply(cap, Border.BorderBrushProperty, Ink(edge));
            styleLabels[i].Foreground = ink;
            if (styleBars[i] != null) styleBars[i].Visibility = pressed ? Visibility.Visible : Visibility.Hidden;
            if (styleHomings[i] != null) styleHomings[i].Visibility = pressed ? Visibility.Collapsed : Visibility.Visible;

            var move = (TranslateTransform)cap.RenderTransform;
            double target = pressed ? travelY : 0;
            double from = move.Y;
            move.Y = target;
            if (SystemParameters.ClientAreaAnimation && Math.Abs(from - target) > 0.01)
            {
                var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                var dur = TimeSpan.FromMilliseconds(pressed ? 55 : SoftKeyKeyDesign.ReleaseDurationMs);
                move.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(from, target, dur) { EasingFunction = ease, FillBehavior = FillBehavior.Stop });
            }
            else
            {
                move.BeginAnimation(TranslateTransform.YProperty, null);
            }
        }
    }

    UIElement BuildContrastCluster(Settings settings)
    {
        bool showAltGr = settings.SecondaryKeyLegendsEnabled && settings.SecondaryAltGrLegendsEnabled;
        var cluster = new Grid { Margin = new Thickness(18, 22, 18, 22) };
        cluster.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        cluster.RowDefinitions.Add(new RowDefinition { Height = new GridLength(10) });
        cluster.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var topRow = new UniformGrid { Rows = 1, Columns = 5 };
        var numbers = new[] { ("1", null), ("2", "@"), ("3", "£"), ("4", "$"), ("5", "€") };
        bool lightLetters = ThemePalette.HasLightLetterKeys(choice);
        for (int i = 0; i < numbers.Length; i++)
        {
            var (main, altGr) = numbers[i];
            var key = ClusterKey(main, showAltGr ? altGr : null, Ink(SoftKeyKeyDesign.LetterKey),
                Ink(SoftKeyKeyDesign.KeySkirt), Ink(SoftKeyKeyDesign.KeyOutline), Ink(SoftKeyKeyDesign.LetterKeyText), 24, darkCap: !lightLetters);
            key.Margin = new Thickness(i == 0 ? 0 : 4, 0, i == numbers.Length - 1 ? 0 : 4, 0);
            topRow.Children.Add(key);
        }
        Grid.SetRow(topRow, 0);
        cluster.Children.Add(topRow);

        var bottomRow = new Grid();
        var widths = new[] { 1.32, 1.0, 1.0, 1.0, 1.68 };
        foreach (double w in widths)
            bottomRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w, GridUnitType.Star) });

        var bottomDefs = new[]
        {
            ("Shift", Ink(SoftKeyKeyDesign.ModifierKey), Ink(SoftKeyKeyDesign.KeyModSkirt), Ink(SoftKeyKeyDesign.ModKeyOutline), Ink(SoftKeyKeyDesign.ModKeyText), 19.0, choice.Dark),
            ("A", Ink(SoftKeyKeyDesign.LetterKey), Ink(SoftKeyKeyDesign.KeySkirt), Ink(SoftKeyKeyDesign.KeyOutline), Ink(SoftKeyKeyDesign.LetterKeyText), 24.0, !lightLetters),
            ("S", Ink(SoftKeyKeyDesign.LetterKey), Ink(SoftKeyKeyDesign.KeySkirt), Ink(SoftKeyKeyDesign.KeyOutline), Ink(SoftKeyKeyDesign.LetterKeyText), 24.0, !lightLetters),
            ("D", Ink(SoftKeyKeyDesign.LetterKey), Ink(SoftKeyKeyDesign.KeySkirt), Ink(SoftKeyKeyDesign.KeyOutline), Ink(SoftKeyKeyDesign.LetterKeyText), 24.0, !lightLetters),
            ("Enter", Ink(SoftKeyKeyDesign.EnterFace), Ink(SoftKeyKeyDesign.EnterShadow), Ink(SoftKeyKeyDesign.EnterBorder), Brushes.White, 20.0, true)
        };
        for (int i = 0; i < bottomDefs.Length; i++)
        {
            var (label, face, skirt, edge, text, size, darkCap) = bottomDefs[i];
            var key = ClusterKey(label, null, face, skirt, edge, text, size, darkCap);
            key.Margin = new Thickness(i == 0 ? 0 : 4, 0, i == bottomDefs.Length - 1 ? 0 : 4, 0);
            Grid.SetColumn(key, i);
            bottomRow.Children.Add(key);
        }
        Grid.SetRow(bottomRow, 2);
        cluster.Children.Add(bottomRow);
        return cluster;
    }

    Grid ClusterKey(string label, string altGr, Brush face, Brush skirt, Brush edge, Brush text, double fontSize, bool darkCap)
    {
        var depth = Key3DMetrics.For(choice.Options);
        double baseH = MechanicalKey.Depth(choice.Options, 76, depth.BasePx * 1.3);
        double topOffset = MechanicalKey.Active(choice.Options) || depth.BasePx == 0 ? 0 : Math.Min(3, baseH);
        var inner = new Grid
        {
            Children =
            {
                new Border
                {
                    CornerRadius = new CornerRadius(6),
                    Background = darkCap ? SoftKeyKeyDesign.KeyFaceDishDark : SoftKeyKeyDesign.KeyFaceDishLight,
                    Opacity = KeyCapBorder.Sheen(choice.Options),
                    IsHitTestVisible = false
                },
                new Border
                {
                    Height = 1, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(5, 0, 5, 0),
                    Background = darkCap ? SoftKeyKeyDesign.KeySheenDarkTopBorder : SoftKeyKeyDesign.KeySheenLightTopBorder,
                    Opacity = KeyCapBorder.Sheen(choice.Options),
                    IsHitTestVisible = false
                },
                new TextBlock
                {
                    Text = label,
                    FontSize = choice.Options.Details.TopLeftLegends && label.Length == 1 ? Math.Round(fontSize * 0.82) : fontSize,
                    FontWeight = choice.Options.Details.BoldLegends ? FontWeights.ExtraBold : FontWeights.SemiBold,
                    Foreground = text,
                    HorizontalAlignment = choice.Options.Details.TopLeftLegends && label.Length == 1 ? HorizontalAlignment.Left : HorizontalAlignment.Center,
                    VerticalAlignment = choice.Options.Details.TopLeftLegends && label.Length == 1 ? VerticalAlignment.Top : VerticalAlignment.Center,
                    Margin = choice.Options.Details.TopLeftLegends && label.Length == 1 ? new Thickness(9, 5, 0, 0) : new Thickness(0)
                }
            }
        };
        if (altGr != null)
        {
            inner.Children.Add(new TextBlock
            {
                Text = altGr, FontSize = 13, FontWeight = FontWeights.SemiBold,
                Foreground = Ink(SoftKeyKeyDesign.LetterCornerLegendAltGrStandard),
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 7, 4)
            });
        }

        return new Grid
        {
            Children =
            {
                new KeyCapBorder(choice.Options, true, 7)
                {
                    Background = skirt,
                    BorderBrush = Ink(SoftKeyKeyDesign.KeyBaseRim),
                    BorderThickness = baseH >= 2 ? new Thickness(1, 0, 1, 1) : new Thickness(0),
                    Margin = new Thickness(0, topOffset, 0, 0),
                    Visibility = baseH > 0 ? Visibility.Visible : Visibility.Collapsed,
                    IsHitTestVisible = false
                },
                new KeyCapBorder(choice.Options, false, 7)
                {
                    Background = face,
                    BorderBrush = edge, BorderThickness = new Thickness(1),
                    Margin = new Thickness(0, 0, 0, baseH),
                    Child = inner
                }
            }
        };
    }

    UIElement BuildFeedbackProgression()
    {
        var layout = new Grid { Margin = new Thickness(24, 16, 24, 14), VerticalAlignment = VerticalAlignment.Center };
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        bool lightLetters = ThemePalette.HasLightLetterKeys(choice);
        var depth = Key3DMetrics.For(choice.Options);
        double baseH = MechanicalKey.Depth(choice.Options, 86, depth.BasePx * 1.4);
        double topOffset = MechanicalKey.Active(choice.Options) || depth.BasePx == 0 ? 0 : Math.Min(4, baseH);
        var captions = new[] { "Vila", "Hovring", "Klick" };
        for (int i = 0; i < 3; i++)
        {
            var bar = stateBars[i] = new Border
            {
                Width = 34, Height = 3.5, CornerRadius = new CornerRadius(2),
                Visibility = Visibility.Hidden, VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, 9),
                Background = Ink(lightLetters ? SoftKeyKeyDesign.LetterKeyPressedText : SoftKeyKeyDesign.KeyActiveIndicator)
            };
            var label = stateLabels[i] = new TextBlock
            {
                Text = "A",
                FontSize = choice.Options.Details.TopLeftLegends ? 24 : 30,
                FontWeight = choice.Options.Details.BoldLegends ? FontWeights.ExtraBold : FontWeights.SemiBold,
                HorizontalAlignment = choice.Options.Details.TopLeftLegends ? HorizontalAlignment.Left : HorizontalAlignment.Center,
                VerticalAlignment = choice.Options.Details.TopLeftLegends ? VerticalAlignment.Top : VerticalAlignment.Center,
                Margin = choice.Options.Details.TopLeftLegends ? new Thickness(12, 8, 0, 0) : new Thickness(0),
                Foreground = Ink(SoftKeyKeyDesign.LetterKeyText)
            };
            var inner = new Grid
            {
                Children =
                {
                    new Border
                    {
                        CornerRadius = new CornerRadius(7),
                        Background = lightLetters ? SoftKeyKeyDesign.KeyFaceDishLight : SoftKeyKeyDesign.KeyFaceDishDark,
                        Opacity = KeyCapBorder.Sheen(choice.Options),
                        IsHitTestVisible = false
                    },
                    new Border
                    {
                        Height = 1, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(6, 0, 6, 0),
                        Background = lightLetters ? SoftKeyKeyDesign.KeySheenLightTopBorder : SoftKeyKeyDesign.KeySheenDarkTopBorder,
                        Opacity = KeyCapBorder.Sheen(choice.Options),
                        IsHitTestVisible = false
                    },
                    label, bar
                }
            };

            var baseWall = stateWalls[i] = new KeyCapBorder(choice.Options, true, 9)
            {
                Width = 104, Height = 86 - topOffset,
                Background = Ink(SoftKeyKeyDesign.KeySkirt),
                BorderBrush = Ink(SoftKeyKeyDesign.KeyBaseRim),
                BorderThickness = baseH >= 2 ? new Thickness(1, 0, 1, 1) : new Thickness(0),
                Margin = new Thickness(0, topOffset, 0, 0),
                Visibility = baseH > 0 ? Visibility.Visible : Visibility.Collapsed,
                IsHitTestVisible = false
            };
            var cap = states[i] = new KeyCapBorder(choice.Options, false, 9)
            {
                Width = 104, Height = 86 - baseH,
                BorderThickness = new Thickness(1), Background = Ink(SoftKeyKeyDesign.LetterKey),
                BorderBrush = Ink(SoftKeyKeyDesign.KeyOutline),
                Margin = new Thickness(0, 0, 0, baseH),
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new TransformGroup { Children = { new ScaleTransform(1, 1), new TranslateTransform(0, 0) } },
                Child = inner
            };

            var capHost = new Grid { HorizontalAlignment = HorizontalAlignment.Center, Height = 86, Children = { baseWall, cap } };
            if (i == 1)
            {
                capHost.Children.Add(new Path
                {
                    Data = Geometry.Parse("M 0,0 L 12,8.5 L 6.6,9.8 L 4.4,15.5 Z"),
                    Fill = Brushes.White,
                    Stroke = new SolidColorBrush(SoftKeyTheme.Rgb(0x191D23)),
                    StrokeThickness = 1.25,
                    StrokeLineJoin = PenLineJoin.Round,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(0, 0, -4, -5),
                    IsHitTestVisible = false
                });
            }

            var column = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                Children =
                {
                    capHost,
                    new TextBlock
                    {
                        Text = captions[i], FontSize = 14, FontWeight = FontWeights.SemiBold,
                        TextAlignment = TextAlignment.Center, Foreground = Ink(SoftKeyKeyDesign.SecondaryText),
                        Margin = new Thickness(0, 14, 0, 0)
                    }
                }
            };
            Grid.SetColumn(column, i * 2);
            layout.Children.Add(column);

            if (i < 2)
            {
                var arrow = new Path
                {
                    Data = Geometry.Parse("M 1,6 H 13 M 9,2 L 13,6 L 9,10"),
                    Stroke = Ink(SoftKeyKeyDesign.SecondaryText), Opacity = 0.55,
                    StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
                    Width = 14, Height = 12, Stretch = Stretch.Uniform,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 37, 0, 0)
                };
                Grid.SetColumn(arrow, i * 2 + 1);
                layout.Children.Add(arrow);
            }
        }
        return layout;
    }

    // Rest, hover, approach the last key, press. Keep the completed comparison
    // visible when Windows animations are off.
    void Present(int next)
    {
        phase = next;
        var depth = Key3DMetrics.For(choice.Options);
        double pressTravel = depth.PressTravelY * 1.4;
        for (int i = 1; i < states.Length; i++)
        {
            bool pressed = i == 2 && phase == 0;
            bool hovered = (i == 1 && phase != 1) || (i == 2 && phase == 3);
            var key = states[i];
            var fill = pressed ? SoftKeyKeyDesign.LetterKeyFlash : hovered ? SoftKeyKeyDesign.LetterKeyHover : SoftKeyKeyDesign.LetterKey;
            var edge = pressed ? SoftKeyKeyDesign.LetterKeyPressedBorder : hovered ? SoftKeyKeyDesign.LetterKeyHoverBorder : SoftKeyKeyDesign.KeyOutline;
            var skirt = pressed ? SoftKeyKeyDesign.LetterKeyPressedShadow : hovered ? SoftKeyKeyDesign.LetterKeyHoverShadow : SoftKeyKeyDesign.KeySkirt;
            SoftKeyHoverTransition.Apply(key, Border.BackgroundProperty, Ink(fill));
            SoftKeyHoverTransition.Apply(key, Border.BorderBrushProperty, Ink(edge));
            if (stateWalls[i] != null)
                SoftKeyHoverTransition.Apply(stateWalls[i], Border.BackgroundProperty, Ink(skirt));
            ((KeyCapBorder)key).SetEmphasizedOutline(hovered || pressed);
            stateLabels[i].Foreground = Ink(pressed ? SoftKeyKeyDesign.LetterKeyPressedText :
                hovered ? SoftKeyKeyDesign.LetterKeyHoverText : SoftKeyKeyDesign.LetterKeyText);
            stateBars[i].Visibility = pressed ? Visibility.Visible : Visibility.Hidden;
            var group = (TransformGroup)key.RenderTransform;
            var scale = (ScaleTransform)group.Children[0];
            var move = (TranslateTransform)group.Children[1];
            double offset = pressed ? pressTravel : 0;
            double targetScale = pressed ? SoftKeyKeyDesign.PressScale : 1.0;
            double from = move.Y;
            double fromScale = scale.ScaleX;
            move.Y = offset;
            scale.ScaleX = scale.ScaleY = targetScale;
            if (SystemParameters.ClientAreaAnimation && from != offset)
            {
                var ease = pressed || SoftKeyKeyDesign.ReleaseBounceAmplitude <= 0
                    ? (IEasingFunction)new CubicEase { EasingMode = EasingMode.EaseOut }
                    : new BackEase { Amplitude = SoftKeyKeyDesign.ReleaseBounceAmplitude, EasingMode = EasingMode.EaseOut };
                var dur = TimeSpan.FromMilliseconds(pressed ? 55 : SoftKeyKeyDesign.ReleaseDurationMs);
                move.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(from, offset, dur) { EasingFunction = ease, FillBehavior = FillBehavior.Stop });
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(fromScale, targetScale, dur) { EasingFunction = ease, FillBehavior = FillBehavior.Stop });
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(fromScale, targetScale, dur) { EasingFunction = ease, FillBehavior = FillBehavior.Stop });
            }
            else
            {
                move.BeginAnimation(TranslateTransform.YProperty, null);
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            }
        }
    }
}
