using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

// The screen and its magnified detail share the same work-area projection.
// Only the drawing moves. The transparent hit regions above it stay fixed.
sealed class EdgePlacementDiagram : FrameworkElement
{
    static readonly DependencyProperty FocusPointProperty = DependencyProperty.Register(
        "FocusPoint", typeof(Point), typeof(EdgePlacementDiagram),
        new FrameworkPropertyMetadata(new Point(), FrameworkPropertyMetadataOptions.AffectsRender));

    static readonly Pen Bezel = Stroke(SoftKeyPopupDesign.SecondaryText, 3.2);
    static readonly Pen MarkOutline = Stroke(SoftKeyPopupDesign.CardSurface, 0.9);
    static readonly Pen Guides = Stroke(SoftKeyKeyDesign.Shadow, 1.1);
    static readonly Pen Leader = Stroke(SoftKeyPopupDesign.Accent, 1.1);
    static readonly Brush Dots = DotPattern();

    internal Rect Screen { get; private set; }
    // WPF centers the stroke on its rectangle. Draw the bezel outside the
    // projected work area, with a clear gap even at the rounded corners.
    internal Rect Frame => Rect.Inflate(Screen, Bezel.Thickness / 2 + 2.5, Bezel.Thickness / 2 + 2.5);
    internal Rect Zone { get; private set; }
    internal Point Lens { get; private set; }
    internal double Radius { get; private set; }

    static Pen Stroke(Brush brush, double width)
    {
        var pen = new Pen(brush, width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        if (pen.CanFreeze) pen.Freeze();
        return pen;
    }

    static Brush DotPattern()
    {
        var brush = new DrawingBrush(new GeometryDrawing(SoftKeyKeyDesign.Outline, null,
            new EllipseGeometry(new Point(4, 4), 0.6, 0.6)))
        {
            Viewport = new Rect(0, 0, 8, 8), ViewportUnits = BrushMappingMode.Absolute,
            Viewbox = new Rect(0, 0, 8, 8), ViewboxUnits = BrushMappingMode.Absolute,
            TileMode = TileMode.Tile, Opacity = 0.55
        };
        if (brush.CanFreeze) brush.Freeze();
        return brush;
    }

    internal void Update(double width, Native.RECT area, Native.RECT zone, bool animate)
    {
        double w = Math.Max(1, area.Right - area.Left), h = Math.Max(1, area.Bottom - area.Top);
        double detailWidth = Math.Clamp(width * 0.31, 98, 126);
        Radius = Math.Min(44, detailWidth / 2 - 10);
        double scale = Math.Min(Math.Max(60, width - detailWidth - 24) / w, 104 / h);
        double left = Math.Min((width - w * scale) / 2 - 14, width - detailWidth - 12 - w * scale);
        Screen = new Rect(Math.Max(5, left), 59 - h * scale / 2, w * scale, h * scale);
        Lens = new Point(Math.Min(width - detailWidth / 2, Screen.Right + 90), 51);
        Zone = new Rect(Screen.Left + (zone.Left - area.Left) * scale, Screen.Top + (zone.Top - area.Top) * scale,
            (zone.Right - zone.Left) * scale, (zone.Bottom - zone.Top) * scale);

        Point from = (Point)GetValue(FocusPointProperty);
        Point to = new(Zone.X + Zone.Width / 2, Zone.Y + Zone.Height / 2);
        SetValue(FocusPointProperty, to);
        var duration = SoftKeyHoverTransition.Duration;
        BeginAnimation(FocusPointProperty, animate && IsVisible && duration > TimeSpan.Zero && from != to
            ? new PointAnimation(from, to, duration)
            {
                EasingFunction = SoftKeyHoverTransition.Easing(), FillBehavior = FillBehavior.Stop
            } : null);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (Screen.Width <= 0) return;
        var center = new Point(Screen.X + Screen.Width / 2, Screen.Y + Screen.Height / 2);
        dc.DrawRectangle(SoftKeyPopupDesign.SecondaryText, null, new Rect(center.X - 14, Frame.Bottom, 28, 10));
        dc.DrawRoundedRectangle(SoftKeyPopupDesign.SecondaryText, null, new Rect(center.X - 36, Screen.Bottom + 13, 72, 4), 2, 2);
        DrawScreen(dc, true);

        Point focus = (Point)GetValue(FocusPointProperty);
        // Follow the selected edge within a reserved column, clear of the screen and caption.
        Point lens = new(Lens.X + Math.Clamp((focus.X - center.X) * 0.1, -8, 8),
            Lens.Y + Math.Clamp((focus.Y - center.Y) * 0.1, -5, 5));
        dc.DrawLine(Leader, focus, lens);
        dc.DrawEllipse(SoftKeyPopupDesign.DialogSurface, null, lens, Radius, Radius);
        dc.PushClip(new EllipseGeometry(lens, Radius, Radius));
        // Zoom out progressively for long strips so their ends remain visible.
        double length = Math.Max(Zone.Width, Zone.Height);
        double zoom = 2.8 / (1 + 1.4 * length / Radius);
        double offsetX = Math.Clamp((focus.X - center.X) * zoom, -10, 10);
        double offsetY = Math.Clamp((focus.Y - center.Y) * zoom, -10, 10);
        dc.PushTransform(new MatrixTransform(zoom, 0, 0, zoom,
            lens.X + offsetX - focus.X * zoom, lens.Y + offsetY - focus.Y * zoom));
        DrawScreen(dc, false);
        dc.Pop();
        dc.Pop();
        dc.DrawEllipse(null, Leader, lens, Radius, Radius);
    }

    void DrawScreen(DrawingContext dc, bool full)
    {
        dc.DrawRoundedRectangle(SoftKeyPopupDesign.CardSurface, Bezel, Frame, 4, 4);
        dc.DrawRoundedRectangle(Dots, null, Screen, 4, 4);
        if (full)
        {
            double x = Screen.X + Screen.Width / 2, y = Screen.Y + Screen.Height / 2;
            dc.DrawLine(Guides, new(x - 5, y), new(x + 5, y));
            dc.DrawLine(Guides, new(x, y - 5), new(x, y + 5));
            foreach (double edge in new[] { Screen.Left, Screen.Right })
                dc.DrawLine(Guides, new(edge, y), new(edge + Math.Sign(x - edge) * 8, y));
            foreach (double edge in new[] { Screen.Top, Screen.Bottom })
                dc.DrawLine(Guides, new(x, edge), new(x, edge + Math.Sign(y - edge) * 8));
        }
        var mark = Zone;
        if (full)
        {
            // Keep the 1% setting legible even on a miniature monitor.
            mark.Width = Math.Max(3, mark.Width);
            mark.Height = Math.Max(3, mark.Height);
            mark.X = Math.Min(mark.X, Screen.Right - mark.Width);
            mark.Y = Math.Min(mark.Y, Screen.Bottom - mark.Height);
        }
        // The detail uses the true size. An outline would obscure the fill at 1%.
        dc.DrawRoundedRectangle(SoftKeyPopupDesign.Accent, full ? MarkOutline : null, mark, 0.8, 0.8);
    }
}
