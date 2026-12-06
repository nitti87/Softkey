using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;

static class DragKeySymbols
{
    public const double Width = 28, Height = 28;
    const double ArtworkSpan = 23;
    static readonly Color ClickAccent = Color.FromRgb(0xE8, 0xB1, 0x2B);
    static readonly Color DragAccent = Color.FromRgb(0xC9, 0x3F, 0x32);
    static readonly DrawingImage[] Active = Enum.GetValues<DragKeySymbol>().Select(symbol => Draw(symbol, false)).ToArray();
    static readonly DrawingImage[] Paused = Enum.GetValues<DragKeySymbol>().Select(symbol => Draw(symbol, true)).ToArray();
    static readonly DrawingImage[] Compact = Enum.GetValues<DragKeySymbol>().Select(symbol => Draw(symbol, false, compact: true)).ToArray();
    static readonly DrawingImage[] CompactPaused = Enum.GetValues<DragKeySymbol>().Select(symbol => Draw(symbol, true, compact: true)).ToArray();

    public static DrawingImage Image(DragKeySymbol symbol, bool paused = false, bool compact = false)
        => (compact ? paused ? CompactPaused : Compact : paused ? Paused : Active)[(int)symbol];

    static string PointerPath(double x, double y, double s = 1.0) => string.Create(CultureInfo.InvariantCulture,
        $"M {x:0.##},{y:0.##} L {x:0.##},{y + 13.6 * s:0.##} L {x + 3.5 * s:0.##},{y + 10.3 * s:0.##} L {x + 6.1 * s:0.##},{y + 15.4 * s:0.##} L {x + 8.3 * s:0.##},{y + 14.3 * s:0.##} L {x + 5.7 * s:0.##},{y + 9.2 * s:0.##} L {x + 10.4 * s:0.##},{y + 9.2 * s:0.##} Z");

    static Geometry MouseBody(double left, double top, double width, double height, double topRadius, double bottomRadius)
    {
        double right = left + width, bottom = top + height;
        return Geometry.Parse(string.Create(CultureInfo.InvariantCulture,
            $"M {left + topRadius:0.##},{top:0.##} " +
            $"H {right - topRadius:0.##} " +
            $"Q {right:0.##},{top:0.##} {right:0.##},{top + topRadius:0.##} " +
            $"V {bottom - bottomRadius:0.##} " +
            $"C {right:0.##},{bottom - bottomRadius * 0.35:0.##} {right - bottomRadius * 0.45:0.##},{bottom:0.##} {left + width / 2:0.##},{bottom:0.##} " +
            $"C {left + bottomRadius * 0.45:0.##},{bottom:0.##} {left:0.##},{bottom - bottomRadius * 0.35:0.##} {left:0.##},{bottom - bottomRadius:0.##} " +
            $"V {top + topRadius:0.##} " +
            $"Q {left:0.##},{top:0.##} {left + topRadius:0.##},{top:0.##} Z"));
    }

    static DrawingImage Draw(DragKeySymbol symbol, bool paused, bool compact = false)
    {
        Brush Paint(Color color)
        {
            if (!paused) return new SolidColorBrush(color);
            double luma = 0.21 * color.R + 0.72 * color.G + 0.07 * color.B;
            return new SolidColorBrush(Color.FromRgb(
                (byte)(0.52 * luma + 0.48 * 212),
                (byte)(0.52 * luma + 0.48 * 208),
                (byte)(0.52 * luma + 0.48 * 200)));
        }

        var ink = Paint(Color.FromRgb(0x23, 0x21, 0x1E));
        var charcoal = Paint(Color.FromRgb(0x2E, 0x2B, 0x27));
        var accent = Paint(Color.FromRgb(0x2B, 0x57, 0x7C));
        var iceSlate = Paint(Color.FromRgb(0xD6, 0xE3, 0xEE));
        var cardSurface = Paint(Color.FromRgb(0xFD, 0xFC, 0xFA));
        var warmTint = Paint(Color.FromRgb(0xE6, 0xE2, 0xD8));
        var hiddenBand = Paint(Color.FromRgb(0xD5, 0xD0, 0xC8));
        var clickBrush = Paint(ClickAccent);
        var dragBrush = Paint(DragAccent);
        Pen Line(Brush color, double width) => new(color, width)
        {
            StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round
        };
        var outline = Line(ink, compact ? 1.9 : 1.65);
        var innerStroke = Line(ink, compact ? 1.75 : 1.5);

        // Clip a background layer around a foreground geometry with a real transparent gap.
        static Geometry CutoutAround(Geometry foreground, double gap)
        {
            var outer = new RectangleGeometry(new Rect(-8, -8, Width + 16, Height + 16));
            var mask = Geometry.Combine(foreground, foreground.GetWidenedPathGeometry(new Pen(Brushes.Black, gap * 2)
            {
                LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round
            }), GeometryCombineMode.Union, null);
            return Geometry.Combine(outer, mask, GeometryCombineMode.Exclude, null);
        }

        var artwork = new DrawingGroup();
        using (var drawing = artwork.Open())
        {
            void Path(string data, Brush fill = null, Pen stroke = null)
                => drawing.DrawGeometry(fill, stroke, Geometry.Parse(data));

            void CompactDetail(Brush brush, Rect bounds)
            {
                var edges = new GuidelineSet([bounds.Left, bounds.Right], [bounds.Top, bounds.Bottom]);
                drawing.PushGuidelineSet(edges);
                drawing.DrawRectangle(brush, null, bounds);
                drawing.Pop();
            }

            switch (symbol)
            {
                case DragKeySymbol.AutoClick:
                {
                    const double cx = 12.2, cy = 11.6, r = 7.4;
                    double startRad = 102 * Math.PI / 180.0;
                    double endRad = 18 * Math.PI / 180.0;
                    Path(string.Create(CultureInfo.InvariantCulture,
                        $"M {cx + r * Math.Cos(startRad):0.##},{cy + r * Math.Sin(startRad):0.##} A {r:0.##},{r:0.##} 0 1 1 {cx + r * Math.Cos(endRad):0.##},{cy + r * Math.Sin(endRad):0.##}"),
                        stroke: Line(accent, compact ? 2.65 : 2.35));
                    drawing.DrawEllipse(clickBrush, null, new Point(cx, cy), compact ? 2.6 : 2.25, compact ? 2.6 : 2.25);
                    var cursor = Geometry.Parse(PointerPath(12.6, 12.0, 0.96));
                    drawing.PushTransform(new RotateTransform(-10, 12.6, 12.0));
                    drawing.DrawGeometry(null, Line(cardSurface, compact ? 2.2 : 1.9), cursor);
                    drawing.DrawGeometry(ink, null, cursor);
                    drawing.Pop();
                    break;
                }

                case DragKeySymbol.AutoClickPaused:
                    drawing.DrawEllipse(cardSurface, Line(accent, compact ? 2.45 : 2.15), new Point(14, 14), 9.6, 9.6);
                    Path("M 11.2,9.4 V 18.6 M 16.8,9.4 V 18.6", stroke: Line(ink, compact ? 3.1 : 2.75));
                    break;

                case DragKeySymbol.RightClick:
                case DragKeySymbol.LeftDrag:
                case DragKeySymbol.RightDrag:
                {
                    const double left = 6.0, w = 16.0, top = 3.2, h = 21.6;
                    double splitY = top + h * 0.48;
                    var mouse = MouseBody(left, top, w, h, 2.5, 5.8);
                    bool isLeft = symbol == DragKeySymbol.LeftDrag;
                    var fillBrush = symbol == DragKeySymbol.RightClick ? clickBrush : dragBrush;
                    drawing.DrawGeometry(cardSurface, null, mouse);
                    drawing.PushClip(mouse);
                    drawing.DrawRectangle(fillBrush, null, new Rect(isLeft ? left : left + w / 2, top, w / 2, splitY - top));
                    drawing.Pop();
                    Path(string.Create(CultureInfo.InvariantCulture,
                        $"M {left:0.##},{splitY:0.##} H {left + w:0.##} M {left + w / 2:0.##},{top:0.##} V {splitY:0.##}"),
                        stroke: innerStroke);
                    drawing.DrawGeometry(null, outline, mouse);
                    break;
                }

                case DragKeySymbol.DoubleClick:
                {
                    if (compact)
                    {
                        var back = new Rect(2.5, 3.5, 13, 18);
                        var front = new Rect(12.5, 6.5, 13, 18);
                        var frontMouse = MouseBody(front.X, front.Y, front.Width, front.Height, 2.4, 5);
                        void DrawClickMouse(Rect bounds, Geometry mouse)
                        {
                            drawing.DrawGeometry(cardSurface, null, mouse);
                            drawing.PushClip(mouse);
                            CompactDetail(clickBrush, new Rect(bounds.X, bounds.Y, bounds.Width, 6.5));
                            drawing.Pop();
                            drawing.DrawGeometry(null, outline, mouse);
                        }

                        drawing.PushClip(CutoutAround(frontMouse, 2.4));
                        DrawClickMouse(back, MouseBody(back.X, back.Y, back.Width, back.Height, 2.4, 5));
                        drawing.Pop();
                        DrawClickMouse(front, frontMouse);
                        break;
                    }

                    const double top = 4.2, h = 19.8, w = 14.4, backX = 2.6, frontX = 10.6;
                    double splitY = top + h * 0.48;
                    foreach (double x in new[] { backX, frontX })
                    {
                        var mouse = MouseBody(x, top, w, h, 2.2, 5.0);
                        drawing.DrawGeometry(cardSurface, null, mouse);
                        drawing.PushClip(mouse);
                        drawing.DrawRectangle(clickBrush, null, new Rect(x, top, w / 2, splitY - top));
                        drawing.Pop();
                        Path(string.Create(CultureInfo.InvariantCulture,
                            $"M {x:0.##},{splitY:0.##} H {x + w:0.##} M {x + w / 2:0.##},{top:0.##} V {splitY:0.##}"),
                            stroke: innerStroke);
                        drawing.DrawGeometry(null, outline, mouse);
                    }
                    break;
                }

                case DragKeySymbol.MiddleDrag:
                {
                    const double left = 5.2, w = 17.6, top = 3.4, h = 21.4;
                    double splitY = top + h * 0.48, seg = w / 3.0;
                    var mouse = MouseBody(left, top, w, h, 2.5, 5.8);
                    drawing.DrawGeometry(cardSurface, null, mouse);
                    drawing.PushClip(mouse);
                    drawing.DrawRectangle(dragBrush, null, new Rect(left + seg, top, seg, splitY - top));
                    drawing.Pop();
                    Path(string.Create(CultureInfo.InvariantCulture,
                        $"M {left:0.##},{splitY:0.##} H {left + w:0.##} M {left + seg:0.##},{top:0.##} V {splitY:0.##} M {left + 2 * seg:0.##},{top:0.##} V {splitY:0.##}"),
                        stroke: innerStroke);
                    drawing.DrawGeometry(null, outline, mouse);
                    break;
                }

                case DragKeySymbol.Keyboard:
                {
                    if (compact)
                    {
                        drawing.DrawRoundedRectangle(charcoal, null, new Rect(2.6, 6, 22.8, 16), 2.7, 2.7);
                        for (int col = 0; col < 3; col++)
                        {
                            double x = 5.2 + col * 6.6;
                            CompactDetail(cardSurface, new Rect(x, 8.7, 4.4, 2.7));
                            CompactDetail(cardSurface, new Rect(x, 13.2, 4.4, 2.7));
                        }
                        CompactDetail(iceSlate, new Rect(7, 17.7, 14, 2.2));
                        break;
                    }

                    const double top = 6.2, h = 15.6, keyW = 3.7, keyH = 2.6, pitch = 4.9;
                    const int cols = 4;
                    double startX = 14 - ((cols - 1) * pitch + keyW) / 2;
                    drawing.DrawRoundedRectangle(charcoal, null, new Rect(2.6, top, 22.8, h), 2.8, 2.8);
                    for (int row = 0; row < 2; row++)
                        for (int col = 0; col < cols; col++)
                            drawing.DrawRoundedRectangle(cardSurface, null,
                                new Rect(startX + col * pitch, top + 2.7 + row * 3.8, keyW, keyH), 0.75, 0.75);
                    drawing.DrawRoundedRectangle(cardSurface, null, new Rect(startX, top + 10.6, 2.8, 2.6), 0.75, 0.75);
                    drawing.DrawRoundedRectangle(iceSlate, null, new Rect(9.2, top + 10.6, 9.6, 2.6), 0.75, 0.75);
                    drawing.DrawRoundedRectangle(cardSurface, null, new Rect(startX + (cols - 1) * pitch + (keyW - 2.8), top + 10.6, 2.8, 2.6), 0.75, 0.75);
                    break;
                }

                case DragKeySymbol.WindowHeader:
                case DragKeySymbol.WindowHeaderHidden:
                {
                    var frame = new RectangleGeometry(new Rect(3.4, 5.4, 21.2, 17.2), 2.6, 2.6);
                    bool hidden = symbol == DragKeySymbol.WindowHeaderHidden;
                    drawing.DrawGeometry(cardSurface, null, frame);
                    drawing.PushClip(frame);
                    drawing.DrawRectangle(hidden ? hiddenBand : accent, null, new Rect(3.4, 5.4, 21.2, 6.8));
                    drawing.DrawRectangle(warmTint, null, new Rect(5.8, 14.8, 16.4, 5.0));
                    drawing.Pop();
                    if (!hidden)
                    {
                        drawing.DrawEllipse(cardSurface, null, new Point(18.0, 8.8), 1.05, 1.05);
                        drawing.DrawEllipse(cardSurface, null, new Point(21.1, 8.8), 1.05, 1.05);
                    }
                    else
                    {
                        Path("M 10.4,11.4 L 17.6,6.0", stroke: Line(dragBrush, compact ? 2.5 : 2.2));
                    }
                    Path("M 3.6,12.2 H 24.4", stroke: Line(ink, compact ? 1.85 : 1.55));
                    drawing.DrawGeometry(null, outline, frame);
                    break;
                }

                case DragKeySymbol.KeyboardToTop:
                case DragKeySymbol.KeyboardToBottom:
                {
                    bool toTop = symbol == DragKeySymbol.KeyboardToTop;
                    var screen = new RectangleGeometry(new Rect(3.4, 5.2, 21.2, 17.6), 2.4, 2.4);
                    drawing.DrawGeometry(cardSurface, null, screen);
                    drawing.PushClip(screen);
                    drawing.DrawRectangle(iceSlate, null, new Rect(3.4, toTop ? 5.2 : 14.0, 21.2, 8.8));
                    drawing.Pop();
                    drawing.DrawGeometry(null, outline, screen);

                    double barY = toTop ? 7.2 : 15.8;
                    drawing.DrawRoundedRectangle(accent, Line(ink, compact ? 1.45 : 1.25), new Rect(5.6, barY, 16.8, 5.0), 1.35, 1.35);
                    for (int i = 0; i < 3; i++)
                        drawing.DrawRoundedRectangle(cardSurface, null, new Rect(7.6 + i * 4.8, barY + 1.55, 3.2, 1.9), 0.55, 0.55);
                    break;
                }

                case DragKeySymbol.Undock:
                {
                    if (compact)
                    {
                        var dockedWindow = new RectangleGeometry(new Rect(2.6, 4.5, 17, 14), 2.4, 2.4);
                        var toolbar = new RectangleGeometry(new Rect(10, 15, 15.3, 8.2), 2.1, 2.1);
                        drawing.PushClip(CutoutAround(toolbar, 2.6));
                        drawing.DrawGeometry(cardSurface, outline, dockedWindow);
                        Path("M 5.8,9 H 16.4", stroke: innerStroke);
                        drawing.Pop();
                        drawing.DrawGeometry(accent, outline, toolbar);
                        CompactDetail(cardSurface, new Rect(13.1, 18, 9.1, 2.2));
                        break;
                    }

                    var miniToolbar = new RectangleGeometry(new Rect(10.6, 15.4, 14.8, 7.6), 2.0, 2.0);
                    drawing.PushClip(CutoutAround(miniToolbar, 1.4));
                    var kb = new RectangleGeometry(new Rect(2.6, 4.8, 17.6, 13.8), 2.2, 2.2);
                    drawing.DrawGeometry(cardSurface, null, kb);
                    drawing.PushClip(kb);
                    drawing.DrawRectangle(warmTint, null, new Rect(5.0, 8.2, 12.8, 7.8));
                    drawing.Pop();
                    drawing.DrawGeometry(null, outline, kb);
                    drawing.Pop();

                    drawing.DrawGeometry(accent, Line(ink, 1.45), miniToolbar);
                    for (int i = 0; i < 3; i++)
                        drawing.DrawRoundedRectangle(cardSurface, null, new Rect(12.6 + i * 4.0, 17.6, 2.8, 3.2), 0.65, 0.65);
                    break;
                }

                case DragKeySymbol.Power:
                    Path("M 8.9,8.0 C 6.2,9.7 4.8,12.4 4.8,15.4 C 4.8,20.5 8.9,24.6 14.0,24.6 "
                        + "C 19.1,24.6 23.2,20.5 23.2,15.4 C 23.2,12.4 21.8,9.7 19.1,8.0",
                        stroke: Line(ink, compact ? 2.4 : 2.15));
                    Path("M 14.0,4.0 V 14.2", stroke: Line(dragBrush, compact ? 2.75 : 2.45));
                    break;
            }
        }
        // Fit the visible strokes, rather than the source canvas, to the same centered area.
        var bounds = artwork.Bounds;
        double scale = ArtworkSpan / Math.Max(bounds.Width, bounds.Height);
        artwork.Transform = new MatrixTransform(scale, 0, 0, scale,
            (Width - bounds.Width * scale) / 2 - bounds.Left * scale,
            (Height - bounds.Height * scale) / 2 - bounds.Top * scale);
        var canvas = new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, Width, Height)));
        var result = new DrawingImage(new DrawingGroup { Children = { canvas, artwork } });
        result.Freeze();
        return result;
    }
}

sealed class DragKeyIconImage(DragKeySymbol symbol) : System.Windows.Controls.Image
{
    internal const double CompactPixelLimit = 20.5;
    internal bool PreferCompactArtwork { get; set; }
    internal bool UsesCompactArtwork { get; private set; }
    internal DrawingImage Artwork => DragKeySymbols.Image(symbol,
        paused: ReferenceEquals(Source, DragKeySymbols.Image(symbol, paused: true)), compact: UsesCompactArtwork);

    protected override void OnRender(DrawingContext drawing)
    {
        if (Source == null) return;
        var local = new Rect(RenderSize);
        var physical = local;
        var source = PresentationSource.FromVisual(this);
        if (source?.RootVisual is Visual root && source.CompositionTarget != null)
        {
            physical = TransformToAncestor(root).TransformBounds(local);
            physical.Transform(source.CompositionTarget.TransformToDevice);
        }
        UsesCompactArtwork = PreferCompactArtwork || Math.Min(physical.Width, physical.Height) < CompactPixelLimit;
        var guides = new GuidelineSet(new[] { local.Left, local.Right }, new[] { local.Top, local.Bottom });
        drawing.PushGuidelineSet(guides);
        drawing.DrawImage(Artwork, local);
        drawing.Pop();
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        InvalidateVisual();
    }
}
