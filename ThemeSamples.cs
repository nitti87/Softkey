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
// the desktop or sending input. The three pages share one fixed aspect ratio.
sealed class ThemeSamples : Viewbox
{
    readonly DispatcherTimer timer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(780) };
    readonly Border[] states = new Border[3];
    readonly TextBlock[] stateLabels = new TextBlock[3];
    readonly Border[] stateBars = new Border[3];
    ThemeChoice choice;
    int phase;
    bool animate;

    internal ThemeSamples()
    {
        IsHitTestVisible = false;
        AutomationProperties.SetName(this, "Förhandsvisning av SoftKey");
        timer.Tick += (_, _) =>
        {
            if (!SystemParameters.ClientAreaAnimation) { Stop(); Present(0); return; }
            Present((phase + 1) % 4);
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
        choice = value;
        var stage = new Border
        {
            Width = 480, Height = 208, CornerRadius = new CornerRadius(9),
            Background = Ink(SoftKeyKeyDesign.TraySurface),
            BorderBrush = page == 0 ? Brushes.Transparent : Ink(SoftKeyKeyDesign.Outline),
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
            stage.Child = BuildContrastCluster(settings);
            return;
        }
        stage.Child = BuildFeedbackProgression();
        Present(0);
        animate = SystemParameters.ClientAreaAnimation;
        if (animate && IsVisible) timer.Start();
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
        for (int i = 0; i < numbers.Length; i++)
        {
            var (main, altGr) = numbers[i];
            var key = ClusterKey(main, showAltGr ? altGr : null, Ink(SoftKeyKeyDesign.LetterKey),
                Ink(SoftKeyKeyDesign.KeyOutline), Ink(SoftKeyKeyDesign.PrimaryText), 24);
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
            ("Shift", Ink(SoftKeyKeyDesign.ModifierKey), Ink(SoftKeyKeyDesign.KeyOutline), Ink(SoftKeyKeyDesign.SecondaryText), 19.0),
            ("A", Ink(SoftKeyKeyDesign.LetterKey), Ink(SoftKeyKeyDesign.KeyOutline), Ink(SoftKeyKeyDesign.PrimaryText), 24.0),
            ("S", Ink(SoftKeyKeyDesign.LetterKey), Ink(SoftKeyKeyDesign.KeyOutline), Ink(SoftKeyKeyDesign.PrimaryText), 24.0),
            ("D", Ink(SoftKeyKeyDesign.LetterKey), Ink(SoftKeyKeyDesign.KeyOutline), Ink(SoftKeyKeyDesign.PrimaryText), 24.0),
            ("Enter", Ink(SoftKeyKeyDesign.EnterFace), Ink(SoftKeyKeyDesign.EnterBorder), Brushes.White, 20.0)
        };
        for (int i = 0; i < bottomDefs.Length; i++)
        {
            var (label, face, edge, text, size) = bottomDefs[i];
            var key = ClusterKey(label, null, face, edge, text, size);
            key.Margin = new Thickness(i == 0 ? 0 : 4, 0, i == bottomDefs.Length - 1 ? 0 : 4, 0);
            Grid.SetColumn(key, i);
            bottomRow.Children.Add(key);
        }
        Grid.SetRow(bottomRow, 2);
        cluster.Children.Add(bottomRow);
        return cluster;
    }

    Border ClusterKey(string label, string altGr, Brush face, Brush edge, Brush text, double fontSize)
    {
        var inner = new Grid
        {
            Children =
            {
                new Border
                {
                    Height = 1, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(5, 0, 5, 0),
                    Background = Ink(SoftKeyKeyDesign.KeySheenLightTopBorder), IsHitTestVisible = false
                },
                new TextBlock
                {
                    Text = label, FontSize = fontSize, FontWeight = FontWeights.SemiBold, Foreground = text,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                }
            }
        };
        if (altGr != null)
        {
            inner.Children.Add(new TextBlock
            {
                Text = altGr, FontSize = 13, FontWeight = FontWeights.SemiBold,
                Foreground = Ink(SoftKeyKeyDesign.CornerLegendAltGrStandard),
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 7, 4)
            });
        }

        return new Border
        {
            CornerRadius = new CornerRadius(8), Background = Ink(SoftKeyKeyDesign.Shadow),
            Padding = new Thickness(0, 0, 0, 3),
            Child = new Border
            {
                CornerRadius = new CornerRadius(8), Background = face,
                BorderBrush = edge, BorderThickness = new Thickness(1.4),
                Child = inner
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

        var captions = new[] { "Vila", "Hovring", "Klick" };
        for (int i = 0; i < 3; i++)
        {
            var bar = stateBars[i] = new Border
            {
                Width = 34, Height = 3.5, CornerRadius = new CornerRadius(2),
                Visibility = Visibility.Hidden, VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, 9), Background = Ink(SoftKeyKeyDesign.KeyActiveIndicator)
            };
            var label = stateLabels[i] = new TextBlock
            {
                Text = "A", FontSize = 30, FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                Foreground = Ink(SoftKeyKeyDesign.PrimaryText)
            };
            var inner = new Grid
            {
                Children =
                {
                    new Border
                    {
                        Height = 1, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(6, 0, 6, 0),
                        Background = Ink(SoftKeyKeyDesign.KeySheenLightTopBorder), IsHitTestVisible = false
                    },
                    label, bar
                }
            };

            var cap = states[i] = new Border
            {
                Width = 104, Height = 86, CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1.6), Background = Ink(SoftKeyKeyDesign.LetterKey),
                BorderBrush = Ink(SoftKeyKeyDesign.KeyOutline),
                RenderTransform = new TranslateTransform(),
                Child = inner
            };

            var capHost = new Grid { HorizontalAlignment = HorizontalAlignment.Center, Children = { cap } };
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
        for (int i = 1; i < states.Length; i++)
        {
            bool pressed = i == 2 && phase == 0;
            bool hovered = (i == 1 && phase != 1) || (i == 2 && phase == 3);
            var key = states[i];
            var fill = pressed ? SoftKeyKeyDesign.KeyFlash : hovered ? SoftKeyKeyDesign.KeyHover : SoftKeyKeyDesign.LetterKey;
            var edge = pressed ? SoftKeyKeyDesign.KeyPressedBorder : hovered ? SoftKeyKeyDesign.HoverBorder : SoftKeyKeyDesign.KeyOutline;
            SoftKeyHoverTransition.Apply(key, Border.BackgroundProperty, Ink(fill));
            SoftKeyHoverTransition.Apply(key, Border.BorderBrushProperty, Ink(edge));
            stateLabels[i].Foreground = Ink(pressed ? SoftKeyKeyDesign.KeyPressedText :
                hovered ? SoftKeyKeyDesign.KeyHoverText : SoftKeyKeyDesign.PrimaryText);
            stateBars[i].Visibility = pressed ? Visibility.Visible : Visibility.Hidden;
            var move = (TranslateTransform)key.RenderTransform;
            double offset = pressed ? 2.5 : 0;
            double from = move.Y;
            move.Y = offset;
            move.BeginAnimation(TranslateTransform.YProperty, SystemParameters.ClientAreaAnimation && from != offset
                ? new DoubleAnimation(from, offset, SoftKeyHoverTransition.Duration) { FillBehavior = FillBehavior.Stop } : null);
        }
    }
}
