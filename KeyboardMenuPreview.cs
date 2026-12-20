using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;

// The simulated top dock never takes focus or changes the live keyboard.
sealed class KeyboardMenuPreview : Canvas
{
    const double DeckWidth = 492, DeckHeight = 138;
    static readonly DrawingBrush Keyboard = DrawKeyboard();
    static readonly Brush MenuColor = SoftKeyPopupDesign.Accent;
    static readonly Brush ToolbarColor = SoftKeyPopupDesign.ControlOutline;
    readonly Border menu, toolbar, deck;

    public KeyboardMenuPreview(Settings settings)
    {
        Width = DeckWidth;
        Height = 212;
        IsHitTestVisible = false;
        menu = new Border
        {
            Background = SoftKeyPopupDesign.FieldSelected, CornerRadius = new CornerRadius(6), Height = 32,
            Padding = new Thickness(10, 0, 10, 0),
            Child = new Viewbox
            {
                StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Left,
                Child = new TextBlock
                {
                    Text = "Arkiv    Tangentbord    Visa    Mus", FontSize = 13, FontWeight = FontWeights.SemiBold
                }
            }
        };
        var icons = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var symbol in new[] { DragKeySymbol.AutoClick, DragKeySymbol.RightClick, DragKeySymbol.DoubleClick,
            DragKeySymbol.LeftDrag, DragKeySymbol.RightDrag, DragKeySymbol.MiddleDrag, DragKeySymbol.Keyboard,
            DragKeySymbol.WindowHeader, DragKeySymbol.KeyboardToTop, DragKeySymbol.Undock, DragKeySymbol.Power })
        {
            if ((symbol == DragKeySymbol.RightDrag && !settings.RightDragEnabled)
                || (symbol == DragKeySymbol.MiddleDrag && !settings.MiddleDragEnabled)) continue;
            var icon = DragKeyButton.CreateSymbol(symbol);
            DragKeyButton.SetIconSize(icon, true);
            icons.Children.Add(new Border
            {
                Width = 25, Height = 25, CornerRadius = new CornerRadius(4), Margin = new Thickness(1),
                Background = SoftKeyPopupDesign.CardSurface, BorderBrush = SoftKeyKeyDesign.Outline,
                BorderThickness = new Thickness(1), Child = icon
            });
        }
        toolbar = new Border
        {
            Background = SoftKeyKeyDesign.TraySurface, CornerRadius = new CornerRadius(6),
            Width = 262, Height = 32, Padding = new Thickness(3),
            Child = new Viewbox { Child = icons, StretchDirection = StretchDirection.DownOnly }
        };
        SetRight(toolbar, 0);
        deck = new Border { Width = DeckWidth, Height = DeckHeight, Background = Keyboard };
        Children.Add(menu);
        Children.Add(toolbar);
        Children.Add(deck);
        ShowAbove(settings.MenuAboveDragKey);
    }

    // Keep the silhouette independent of the detailed preview and its spacing controls.
    static DrawingBrush DrawKeyboard()
    {
        const double inset = 5, gap = 4, navigationWidth = 40, gutter = 14;
        var rows = KeyboardLayout.DesktopRows;
        double rowPitch = (DeckHeight - 2 * inset + gap) / rows.Length;
        double navigationX = DeckWidth - inset - navigationWidth;
        double mainWidth = navigationX - gutter - inset;
        var outline = new Pen(SoftKeyKeyDesign.Shadow, 1);
        var drawing = new DrawingGroup();
        using (var dc = drawing.Open())
        {
            dc.DrawRoundedRectangle(SoftKeyKeyDesign.ModifierFace, null, new Rect(0, 0, DeckWidth, DeckHeight), 7, 7);
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                double unit = (mainWidth + gap) / row.Sum(key => key.W);
                double x = inset;
                double y = inset + i * rowPitch;
                foreach (var key in row)
                {
                    double next = x + unit * key.W;
                    DrawKey(Math.Round(x), Math.Round(next) - gap, key.Label == "Enter");
                    x = next;
                }
                // One navigation key per row, with no empty slot for the phone shortcut.
                DrawKey(navigationX, DeckWidth - inset, false);

                void DrawKey(double left, double right, bool enter)
                {
                    var rect = new Rect(left + .5, y + .5, right - left - 1, rowPitch - gap - 1);
                    dc.DrawRoundedRectangle(enter ? SoftKeyKeyDesign.EnterFace : SoftKeyKeyDesign.LetterFace,
                        enter ? null : outline, rect, 4, 4);
                }
            }
        }
        var brush = new DrawingBrush(drawing);
        if (brush.CanFreeze) brush.Freeze();
        return brush;
    }

    public void ShowAbove(bool above)
    {
        Move(menu, WidthProperty, above ? DeckWidth : DeckWidth - toolbar.Width - 6);
        Move(menu, TopProperty, above ? 0 : 18);
        Move(toolbar, TopProperty, above ? 36 : 18);
        Move(deck, TopProperty, above ? 73 : 55);

        void Move(FrameworkElement element, DependencyProperty property, double to)
        {
            // Read the current animated value so reversing direction never jumps.
            double from = (double)element.GetValue(property);
            element.SetValue(property, to);
            element.BeginAnimation(property, IsVisible && SystemParameters.ClientAreaAnimation && double.IsFinite(from) && from != to
                ? new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(280))
                {
                    FillBehavior = FillBehavior.Stop, EasingFunction = SoftKeyHoverTransition.Easing()
                }
                : null);
        }
    }

    public static RadioButton Option(bool above)
    {
        var title = above ? "Ovanför DragKey" : "Bredvid DragKey";
        var detail = above ? "Menyn döljs tillsammans med titelraden." : "Menyn syns även när titelraden är dold.";
        var keys = new UniformGrid { Rows = 4, Columns = 11 };
        for (int i = 0; i < keys.Rows * keys.Columns; i++)
            keys.Children.Add(new Border { Background = SoftKeyPopupDesign.CardBorder, CornerRadius = new CornerRadius(1.5),
                Margin = new Thickness(1) });
        var strips = new UniformGrid { Rows = above ? 2 : 1, Columns = above ? 1 : 2, Height = above ? 21 : 13 };
        foreach (var color in new[] { MenuColor, ToolbarColor })
            strips.Children.Add(new Border { Background = color, CornerRadius = new CornerRadius(2), Margin = new Thickness(1) });
        DockPanel.SetDock(strips, Dock.Top);
        var miniature = new Border
        {
            Background = SoftKeyPopupDesign.CardSurface, BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(4),
            Child = new DockPanel { Children = { strips, keys } }, Height = 68, Width = 148
        };
        var icon = new Viewbox { Child = miniature, Width = 148, Margin = new Thickness(0, 0, 14, 0), IsHitTestVisible = false };
        var option = SoftKeySettingsDesign.RadioOption("DesktopMenuPlacement", title, detail, icon);
        option.Template = SoftKeyCheckBox.HighlightedRadioRowTemplate;
        option.FontSize = 15;
        option.MinHeight = 100;
        option.Margin = new Thickness(0, 0, 0, 10);
        option.SizeChanged += (_, e) =>
        {
            if (e.WidthChanged) icon.Width = Math.Clamp(e.NewSize.Width * .32, 60, 148);
        };
        return option;
    }

    public static StackPanel Legend()
    {
        var legend = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 3, 0, 4) };
        foreach (var (label, color) in new[] { ("Meny", MenuColor), ("DragKey", ToolbarColor) })
        {
            legend.Children.Add(new Border { Background = color, Width = 30, Height = 11, CornerRadius = new CornerRadius(3) });
            legend.Children.Add(new TextBlock { Text = label, FontSize = 13, Margin = new Thickness(8, 0, 22, 0) });
        }
        return legend;
    }
}
