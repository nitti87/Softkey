using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

// Only the artwork moves. Placement radios are siblings, outside the animation and hit testing.
sealed class DragKeyPlacementPreview : FrameworkElement
{
    static readonly DependencyProperty PositionProperty = DependencyProperty.Register(
        "Position", typeof(double), typeof(DragKeyPlacementPreview),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));
    static readonly DependencyProperty LooseProperty = DependencyProperty.Register(
        "Loose", typeof(double), typeof(DragKeyPlacementPreview),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));
    static readonly Pen Outline = Stroke(SoftKeyPopupDesign.Border, 0.9);
    static readonly Pen GhostOutline = Stroke(SoftKeyPopupDesign.ActionBorder, 1, DashStyles.Dash);
    static readonly DrawingImage Keyboard = DrawKeyboard();
    static readonly Brush Shadow = SoftKeyTheme.Paint(0xBEBDB8, 0x111419);
    DragKeySymbol[] symbols = Array.Empty<DragKeySymbol>();
    bool small;
    double gap, split;
    DragKeyPlacement? selected;
    internal DragKeyPlacement? Hovered { get; private set; }
    internal double Position => (double)GetValue(PositionProperty);
    double Loose => (double)GetValue(LooseProperty);

    public DragKeyPlacementPreview()
    {
        IsHitTestVisible = false;
        ClipToBounds = true;
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible) return;
            Hover(null);
            BeginAnimation(PositionProperty, null);
            BeginAnimation(LooseProperty, null);
        };
    }

    static Pen Stroke(Brush brush, double width, DashStyle dash = null)
    {
        var pen = new Pen(brush, width) { DashStyle = dash ?? DashStyles.Solid };
        if (pen.CanFreeze) pen.Freeze();
        return pen;
    }

    // One unit is a quarter turn around the keyboard. Floating detaches from the bottom.
    static double Edge(DragKeyPlacement placement) => placement switch
    {
        DragKeyPlacement.Top => 0,
        DragKeyPlacement.Right => 1,
        DragKeyPlacement.Left => 3,
        _ => 2
    };

    internal void Hover(DragKeyPlacement? placement)
    {
        Hovered = placement == selected ? null : placement;
        InvalidateVisual();
    }

    public void Show(DragKeyPlacement placement, DragKeySymbol[] buttons, bool compact, int buttonGap, int groupGap)
    {
        symbols = buttons;
        small = compact;
        gap = DragKeySize.FromSetting(small, buttonGap, groupGap).HorizontalButtonMargin.Left * 2;
        split = groupGap;
        InvalidateVisual();
        if (placement == selected) return;

        double start = Position, finish = Edge(placement);
        finish += 4 * Math.Round((start - finish) / 4);
        double loose = placement == DragKeyPlacement.Floating ? 1 : 0;
        bool animate = selected.HasValue && IsVisible && SystemParameters.ClientAreaAnimation;
        double distance = Math.Abs(finish - start);
        var duration = TimeSpan.FromMilliseconds(380 + Math.Min(distance, 2) * 145);
        selected = placement;
        Hover(null);
        Move(PositionProperty, start, finish);
        Move(LooseProperty, Loose, loose);

        void Move(DependencyProperty property, double from, double to)
        {
            SetValue(property, to);
            BeginAnimation(property, animate && from != to ? new DoubleAnimation(from, to, duration)
            {
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
                FillBehavior = FillBehavior.Stop
            } : null);
        }
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if (symbols.Length == 0) return;
        double scale = Math.Min(ActualWidth / 500, ActualHeight / 312);
        if (scale <= 0) return;
        dc.PushTransform(new TranslateTransform(ActualWidth / 2, ActualHeight / 2));
        dc.PushTransform(new ScaleTransform(scale, scale));
        dc.DrawImage(Keyboard, new Rect(-100, -44, 200, 88));
        if (Hovered is { } hover)
            DrawPanel(dc, Edge(hover), hover == DragKeyPlacement.Floating ? 1 : 0, true);
        DrawPanel(dc, Position, Loose, false);
        dc.Pop();
        dc.Pop();
    }

    static double Ease(double value)
    {
        double x = Math.Clamp(value, 0, 1);
        return x * x * (3 - 2 * x);
    }

    void DrawPanel(DrawingContext dc, double position, double loose, bool ghost)
    {
        // Measure the bend from the nearest horizontal edge, including when a turn is interrupted.
        double angle = position * Math.PI / 2;
        int sx = Math.Sin(angle) < 0 ? -1 : 1, sy = Math.Cos(angle) < 0 ? 1 : -1;
        double t = Math.Abs(position - 2 * Math.Round(position / 2));
        double fold = Ease((t - .15) / .70);
        double rotation = -sx * sy * 90 * fold;
        double lift = Math.Sin(Math.PI * t);
        double x = sx * 129 * Ease(t * 1.35);
        double y = sy * (64 * (1 - Ease((t - .33) / .67)) + 4 * lift);
        // Detach only after clearing the corner, even on a direct side-to-floating change.
        double detached = loose * (1 - Ease(t * 4)) * (sy == 1 ? 1 : 0);
        x += 65 * detached;
        y += 29 * detached;

        double key = small ? 15 : 17;
        double pitch = key + gap * .6;
        int undock = Array.IndexOf(symbols, DragKeySymbol.Undock);
        int firstWindow = Array.IndexOf(symbols, DragKeySymbol.Keyboard);
        int rows = (symbols.Length + 1) / 2;
        double width = (symbols.Length - 1 - detached) * pitch + key + split * .6 + 7;
        double height = (rows - 1) * pitch + key + 7;
        double length = width + (height - width) * fold;
        double depth = key + 7 + pitch * fold;
        double zoom = Math.Min(1, Math.Min(250 / width, 48 / (key + 7 + pitch))) * (1 - .42 * Math.Sin(Math.PI * fold));
        dc.PushTransform(new TranslateTransform(x, y));
        dc.PushTransform(new RotateTransform(rotation));
        dc.PushTransform(new ScaleTransform(zoom, zoom));
        var bounds = new Rect(-length / 2, -depth / 2, length, depth);
        if (ghost) dc.PushOpacity(.62);
        if (!ghost && detached > 0)
        {
            dc.PushOpacity(detached * .45);
            dc.DrawRoundedRectangle(Shadow, null, new Rect(bounds.X, bounds.Y + 3, length, depth), 6, 6);
            dc.Pop();
        }
        dc.DrawRoundedRectangle(ghost ? SoftKeyPopupDesign.PracticeSurface : SoftKeyKeyDesign.TraySurface,
            ghost ? GhostOutline : Outline, bounds, 6, 6);

        // Keep the slots in order around either corner. On a counter-clockwise turn
        // reverse the artwork during the bend instead of crossing all the icons at once.
        bool reverse = rotation < 0;
        double swap = reverse ? Ease((fold - .35) / .3) : 0;
        for (int i = 0; i < symbols.Length; i++)
        {
            if (i == undock && detached >= 1) continue;
            int slot = reverse ? symbols.Length - 1 - i : i;
            double index = i > undock ? i - detached : i;
            double horizontal = 3.5 + key / 2 + index * pitch - width / 2 + (i >= firstWindow ? .6 * split : 0);
            double row = (slot / 2 - (rows - 1) / 2d) * pitch;
            double col = (slot % 2 - .5) * pitch;
            double direction = reverse ? -1 : 1;
            double along = horizontal * (1 - fold) + direction * row * fold;
            double across = -direction * col * fold;
            dc.PushTransform(new TranslateTransform(along, across));
            dc.PushTransform(new RotateTransform(-rotation));
            double side = key * (1 - .32 * Math.Sin(fold * Math.PI));
            var face = new Rect(-side / 2, -side / 2, side, side);
            if (i == undock) dc.PushOpacity(1 - detached);
            dc.DrawRoundedRectangle(ghost ? SoftKeyPopupDesign.ActionSurface : DragKeyButton.FaceFor(symbols[i]), Outline, face, 3, 3);
            face.Inflate(-1.5, -1.5);
            if (!ghost)
            {
                if (swap < 1)
                {
                    if (swap > 0) dc.PushOpacity(1 - swap);
                    dc.DrawImage(DragKeySymbols.Image(symbols[i], compact: small), face);
                    if (swap > 0) dc.Pop();
                }
                if (swap > 0)
                {
                    dc.PushOpacity(swap);
                    dc.DrawImage(DragKeySymbols.Image(symbols[slot], compact: small), face);
                    dc.Pop();
                }
            }
            if (i == undock) dc.Pop();
            dc.Pop();
            dc.Pop();
        }
        if (ghost) dc.Pop();
        dc.Pop();
        dc.Pop();
        dc.Pop();
    }

    static DrawingImage DrawKeyboard()
    {
        var drawing = new DrawingGroup();
        using (var dc = drawing.Open())
        {
            dc.DrawRoundedRectangle(SoftKeyKeyDesign.TraySurface, Outline, new Rect(0, 0, 184, 82), 6, 6);
            for (int row = 0; row < 5; row++)
            {
                double x = 4;
                int count = row == 4 ? 6 : 12 - row;
                double unit = 178d / (row == 4 ? 10 : 12);
                for (int i = 0; i < count; i++)
                {
                    double span = row == 4 ? (i == 2 ? 5 : 1) : (i == 0 || i == count - 1 ? 1 + row * .5 : 1);
                    var fill = row == 2 && i == count - 1 ? SoftKeyKeyDesign.EnterFace : SoftKeyKeyDesign.LetterFace;
                    dc.DrawRoundedRectangle(fill, Outline, new Rect(x, 4 + row * 15, unit * span - 2, 13), 2, 2);
                    x += unit * span;
                }
            }
        }
        var image = new DrawingImage(drawing);
        if (image.CanFreeze) image.Freeze();
        return image;
    }
}
