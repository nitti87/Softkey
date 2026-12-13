using System.Windows;
using System.Windows.Controls;

// A noninteractive outline of the existing toolbar design, not a second set of buttons.
sealed class DragKeyDockPreview : Border
{
    readonly DragKeyButtonGrid symbols = new();
    readonly Border panelSurface;
    readonly Border rightDrag = PreviewButton(DragKeySymbol.RightDrag), middleDrag = PreviewButton(DragKeySymbol.MiddleDrag);
    readonly Border windowHeader = PreviewButton(DragKeySymbol.WindowHeader);
    readonly Border moveKeyboardEdge = PreviewButton(DragKeySymbol.KeyboardToTop);
    readonly bool autoClickOnly;
    DragKeySize size = DragKeySize.Normal;
    bool isSmall;
    int buttonGap = Settings.DefaultDragKeyButtonGap;
    int groupGap = Settings.DefaultDragKeyGroupGap;
    bool keyboardMovesToTop = true;
    bool headerHidden;

    public DragKeyDockPreview(bool autoClickOnly = false)
    {
        this.autoClickOnly = autoClickOnly;
        IsHitTestVisible = false;
        Visibility = Visibility.Collapsed;
        var body = new Grid { Opacity = 0.6 };
        symbols.Children.Add(PreviewButton(DragKeySymbol.AutoClick, autoClickOnly));
        if (autoClickOnly) size = DragKeySize.SignInNormal;
        else
        {
            var keyboardToggle = PreviewButton(DragKeySymbol.Keyboard);
            symbols.WindowControlsStart = keyboardToggle;
            foreach (var icon in new[] { PreviewButton(DragKeySymbol.RightClick), PreviewButton(DragKeySymbol.DoubleClick),
                PreviewButton(DragKeySymbol.LeftDrag), rightDrag, middleDrag, keyboardToggle, windowHeader,
                moveKeyboardEdge, PreviewButton(DragKeySymbol.Undock), PreviewButton(DragKeySymbol.Power) })
                symbols.Children.Add(icon);
        }
        SetDragOptions(false, false);
        body.Children.Add(symbols);
        panelSurface = new Border
        {
            CornerRadius = DragKeyWindow.PanelCornerRadius,
            BorderBrush = SoftKeyKeyDesign.SlateAccent, BorderThickness = new Thickness(1),
            Background = SoftKeyKeyDesign.WindowSurface, Child = body
        };
        if (!autoClickOnly)
        {
            panelSurface.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0xDC, 0xEA, 0xF5));
            panelSurface.BorderBrush = System.Windows.Media.Brushes.Transparent;
            body.Opacity = 0.54;
            panelSurface.Child = null;
            panelSurface.Child = new Grid
            {
                Children =
                {
                    body,
                    new System.Windows.Shapes.Rectangle
                    {
                        RadiusX = 7, RadiusY = 7, Stroke = SoftKeyKeyDesign.SlateAccent,
                        StrokeThickness = 2, StrokeDashArray = new System.Windows.Media.DoubleCollection { 3, 2 },
                        Margin = new Thickness(-1), IsHitTestVisible = false
                    }
                }
            };
        }
        Child = panelSurface;
    }

    internal static Border PreviewButton(DragKeySymbol symbol, bool signIn = false) => new()
    {
        CornerRadius = DragKeyButton.FaceCornerRadius,
        Background = DragKeyButton.FaceFor(symbol, signIn),
        BorderBrush = SoftKeyKeyDesign.Outline,
        BorderThickness = new Thickness(1), Child = DragKeyButton.CreateSymbol(symbol, signIn: signIn, preview: true)
    };

    public void SetDragOptions(bool right, bool middle)
    {
        rightDrag.Visibility = right ? Visibility.Visible : Visibility.Collapsed;
        middleDrag.Visibility = middle ? Visibility.Visible : Visibility.Collapsed;
    }

    public void SetSmallSize(bool small)
    {
        if (autoClickOnly) return;
        isSmall = small;
        size = DragKeySize.FromSetting(isSmall, buttonGap, groupGap);
        foreach (Border symbol in symbols.Children)
            DragKeyButton.SetIconSize((Viewbox)symbol.Child, small);
    }

    public void SetSpacing(int newButtonGap, int newGroupGap)
    {
        if (autoClickOnly) return;
        buttonGap = System.Math.Clamp(newButtonGap, Settings.MinDragKeyButtonGap, Settings.MaxDragKeyButtonGap);
        groupGap = System.Math.Clamp(newGroupGap, Settings.MinDragKeyGroupGap, Settings.MaxDragKeyGroupGap);
        symbols.GroupGap = groupGap;
        size = DragKeySize.FromSetting(isSmall, buttonGap, groupGap);
    }

    public void SetKeyboardMoveDestination(bool toTop)
    {
        if (keyboardMovesToTop == toTop) return;
        keyboardMovesToTop = toTop;
        UpdateSymbol(moveKeyboardEdge, toTop ? DragKeySymbol.KeyboardToTop : DragKeySymbol.KeyboardToBottom);
    }

    public void SetHeaderHidden(bool hidden)
    {
        if (headerHidden == hidden) return;
        headerHidden = hidden;
        UpdateSymbol(windowHeader, hidden ? DragKeySymbol.WindowHeaderHidden : DragKeySymbol.WindowHeader);
    }

    void UpdateSymbol(Border button, DragKeySymbol symbol)
    {
        var artwork = DragKeyButton.CreateSymbol(symbol);
        if (isSmall) DragKeyButton.SetIconSize(artwork, small: true);
        button.Child = artwork;
    }

    public void SetPlacement(DragKeyPlacement placement)
    {
        bool vertical = !autoClickOnly && placement is (DragKeyPlacement.Left or DragKeyPlacement.Right);
        symbols.Margin = size.PanelMargin;
        symbols.Columns = vertical ? DragKeyDocking.SideColumns : 0;
        symbols.Rows = vertical ? 0 : 1;
        foreach (Border symbol in symbols.Children)
            size.FitCell(symbol, vertical);
        panelSurface.Width = vertical ? size.SideWidth : size.HorizontalWidth;
        panelSurface.Height = vertical
            ? size.SideHeight(rightDrag.Visibility == Visibility.Visible, middleDrag.Visibility == Visibility.Visible)
            : size.TopHeight;
    }

    public void SetDockScale(double scale)
    {
        if (panelSurface.LayoutTransform.Value.M11 == scale) return;
        panelSurface.LayoutTransform = scale == 1 ? System.Windows.Media.Transform.Identity : new System.Windows.Media.ScaleTransform(scale, scale);
        foreach (Border symbol in symbols.Children)
            ((Viewbox)symbol.Child).Child.InvalidateVisual();
    }
}
