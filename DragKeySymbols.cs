using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;

static class DragKeySymbols
{
    public const double Width = 28, Height = 28;
    const double ArtworkSpan = 23;
    static readonly Color ClickAccent = Color.FromRgb(0xEA, 0xB2, 0x26);
    static readonly Color ClickHighlight = Color.FromArgb(0x73, 0xF6, 0xCD, 0x5D);
    static readonly Color DragAccent = Color.FromRgb(0xC9, 0x3E, 0x31);
    static readonly Color DragHighlight = Color.FromArgb(0x73, 0xDA, 0x60, 0x54);
    static readonly Color DragGripTint = Color.FromRgb(0xDA, 0x60, 0x54);
    static readonly DrawingImage[] Active = Enum.GetValues<DragKeySymbol>().Select(symbol => Draw(symbol, false)).ToArray();
    static readonly DrawingImage[] Paused = Enum.GetValues<DragKeySymbol>().Select(symbol => Draw(symbol, true)).ToArray();
    static readonly DrawingImage[] Compact = Enum.GetValues<DragKeySymbol>().Select(symbol => Draw(symbol, false, compact: true)).ToArray();
    static readonly DrawingImage[] CompactPaused = Enum.GetValues<DragKeySymbol>().Select(symbol => Draw(symbol, true, compact: true)).ToArray();

    public static DrawingImage Image(DragKeySymbol symbol, bool paused = false, bool compact = false)
        => (compact ? paused ? CompactPaused : Compact : paused ? Paused : Active)[(int)symbol];

    static string PointerPath(double x, double y, double s = 1.0) => string.Create(CultureInfo.InvariantCulture,
        $"M {x:0.##},{y:0.##} L {x:0.##},{y + 13.6 * s:0.##} L {x + 3.5 * s:0.##},{y + 10.3 * s:0.##} L {x + 6.1 * s:0.##},{y + 15.4 * s:0.##} L {x + 8.3 * s:0.##},{y + 14.3 * s:0.##} L {x + 5.7 * s:0.##},{y + 9.2 * s:0.##} L {x + 10.4 * s:0.##},{y + 9.2 * s:0.##} Z");

    static Geometry ErgonomicMouseBody(double left, double top, double w, double h, double domeTop, double bottomR)
    {
        double right = left + w, midX = left + w / 2, bottom = top + h, sideInset = 0.45 * 0.3;
        return Geometry.Parse(string.Create(CultureInfo.InvariantCulture,
            $"M {midX:0.##},{top:0.##} " +
            $"C {left + w * 0.82:0.##},{top:0.##} {right:0.##},{top + domeTop * 0.42:0.##} {right:0.##},{top + domeTop:0.##} " +
            $"L {right - sideInset:0.##},{bottom - bottomR:0.##} " +
            $"C {right - sideInset:0.##},{bottom - bottomR * 0.34:0.##} {right - bottomR * 0.48:0.##},{bottom:0.##} {midX:0.##},{bottom:0.##} " +
            $"C {left + bottomR * 0.48:0.##},{bottom:0.##} {left + sideInset:0.##},{bottom - bottomR * 0.34:0.##} {left + sideInset:0.##},{bottom - bottomR:0.##} " +
            $"L {left:0.##},{top + domeTop:0.##} " +
            $"C {left:0.##},{top + domeTop * 0.42:0.##} {left + w * 0.18:0.##},{top:0.##} {midX:0.##},{top:0.##} Z"));
    }

    static DrawingImage Draw(DragKeySymbol symbol, bool paused, bool compact = false)
    {
        Brush Paint(Color color)
        {
            if (!paused) return new SolidColorBrush(color);
            double luma = 0.21 * color.R + 0.72 * color.G + 0.07 * color.B;
            return new SolidColorBrush(Color.FromArgb(
                color.A,
                (byte)(0.52 * luma + 0.48 * 212),
                (byte)(0.52 * luma + 0.48 * 208),
                (byte)(0.52 * luma + 0.48 * 200)));
        }

        var ink = Paint(Color.FromRgb(0x23, 0x21, 0x1E));
        var innerInk = Paint(Color.FromRgb(0x3A, 0x36, 0x31));
        var undockKeyInk = Paint(Color.FromArgb(0xD1, 0x3A, 0x36, 0x31));
        var accent = Paint(Color.FromRgb(0x2B, 0x57, 0x7C));
        var iceSlate = Paint(Color.FromRgb(0xD6, 0xE3, 0xEE));
        var autoRingTrack = Paint(Color.FromArgb(0x8C, 0xD6, 0xE3, 0xEE));
        var cardSurface = Paint(Color.FromRgb(0xFD, 0xFC, 0xFA));
        var powerGlow = Paint(Color.FromArgb(0x80, 0xFD, 0xFC, 0xFA));
        var palmTint = Paint(Color.FromRgb(0xF2, 0xEF, 0xE9));
        var warmTint = Paint(Color.FromRgb(0xE6, 0xE2, 0xD8));
        var clickBrush = Paint(ClickAccent);
        var clickSheen = Paint(ClickHighlight);
        var dragBrush = Paint(DragAccent);
        var dragSheen = Paint(DragHighlight);
        var dragGrip = Paint(DragGripTint);
        Pen Line(Brush color, double width) => new(color, compact ? width * 1.08 : width)
        {
            StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round
        };
        var outline = Line(ink, compact ? 1.85 : 1.65);
        var innerStroke = Line(innerInk, compact ? 1.35 : 1.25);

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

            switch (symbol)
            {
                case DragKeySymbol.AutoClick:
                {
                    const double cx = 12.2, cy = 11.4, r = 7.6;
                    drawing.DrawEllipse(null, Line(autoRingTrack, compact ? 2.4 : 2.1), new Point(cx, cy), r, r);
                    double startRad = 104 * Math.PI / 180.0;
                    double endRad = 14 * Math.PI / 180.0;
                    Path(string.Create(CultureInfo.InvariantCulture,
                        $"M {cx + r * Math.Cos(startRad):0.##},{cy + r * Math.Sin(startRad):0.##} A {r:0.##},{r:0.##} 0 1 1 {cx + r * Math.Cos(endRad):0.##},{cy + r * Math.Sin(endRad):0.##}"),
                        stroke: Line(accent, compact ? 2.65 : 2.35));
                    double dotR = compact ? 2.65 : 2.35;
                    drawing.DrawEllipse(clickBrush, Line(cardSurface, 0.6), new Point(cx, cy), dotR, dotR);
                    var cursor = Geometry.Parse(PointerPath(12.8, 11.8, 0.94));
                    drawing.PushTransform(new RotateTransform(-10, 12.8, 11.8));
                    drawing.DrawGeometry(null, Line(cardSurface, compact ? 2.5 : 2.2), cursor);
                    drawing.DrawGeometry(ink, null, cursor);
                    drawing.Pop();
                    break;
                }

                case DragKeySymbol.AutoClickPaused:
                {
                    var disc = new EllipseGeometry(new Point(14, 14), 9.4, 9.4);
                    drawing.DrawGeometry(cardSurface, null, disc);
                    drawing.PushClip(disc);
                    drawing.DrawRectangle(palmTint, null, new Rect(4, 16.5, 20, 8));
                    drawing.Pop();
                    drawing.DrawGeometry(null, Line(accent, compact ? 2.4 : 2.15), disc);
                    drawing.DrawRoundedRectangle(ink, null, new Rect(10.1, 9.4, 2.6, 9.2), 1.2, 1.2);
                    drawing.DrawRoundedRectangle(ink, null, new Rect(15.3, 9.4, 2.6, 9.2), 1.2, 1.2);
                    break;
                }

                case DragKeySymbol.RightClick:
                case DragKeySymbol.LeftDrag:
                case DragKeySymbol.RightDrag:
                {
                    const double left = 5.8, w = 16.4, top = 2.9, h = 22.2, dome = 6.4, botR = 8.0, splitY = 12.8;
                    var mouse = ErgonomicMouseBody(left, top, w, h, dome, botR);
                    bool isLeft = symbol == DragKeySymbol.LeftDrag;
                    bool isClick = symbol == DragKeySymbol.RightClick;
                    double btnX = isLeft ? left : left + w / 2;
                    var fillBrush = isClick ? clickBrush : dragBrush;
                    var sheenBrush = isClick ? clickSheen : dragSheen;

                    drawing.DrawGeometry(cardSurface, null, mouse);
                    drawing.PushClip(mouse);
                    drawing.DrawRectangle(palmTint, null, new Rect(left, splitY, w, top + h - splitY));
                    drawing.DrawRectangle(fillBrush, null, new Rect(btnX, top, w / 2, splitY - top));
                    drawing.DrawRectangle(sheenBrush, null, new Rect(btnX, top, w / 2, 2.4));
                    drawing.Pop();

                    Path(string.Create(CultureInfo.InvariantCulture,
                        $"M {left + 0.4:0.##},{splitY:0.##} Q 14,{splitY + 0.7:0.##} {left + w - 0.4:0.##},{splitY:0.##} M 14,{top + 0.5:0.##} V {splitY:0.##}"),
                        stroke: innerStroke);
                    double wheelW = compact ? 3.0 : 3.2, wheelH = compact ? 5.2 : 5.6;
                    drawing.DrawRoundedRectangle(cardSurface, Line(ink, compact ? 1.3 : 1.2),
                        new Rect(14 - wheelW / 2, 6.2, wheelW, wheelH), wheelW / 2, wheelW / 2);
                    drawing.DrawGeometry(null, outline, mouse);
                    break;
                }

                case DragKeySymbol.DoubleClick:
                {
                    const double bx = 2.6, by = 2.7, bw = 13.4, bh = 18.6, bDome = 5.2, bBotR = 6.4, bSplitY = 10.9;
                    const double fx = 11.8, fy = 6.4, fw = 13.8, fh = 19.0, fDome = 5.3, fBotR = 6.6, fSplitY = 14.8;
                    var backMouse = ErgonomicMouseBody(bx, by, bw, bh, bDome, bBotR);
                    var frontMouse = ErgonomicMouseBody(fx, fy, fw, fh, fDome, fBotR);
                    var sw2Out = Line(ink, compact ? 1.75 : 1.55);
                    var sw2In = Line(innerInk, compact ? 1.25 : 1.15);

                    drawing.PushClip(CutoutAround(frontMouse, compact ? 2.2 : 2.0));
                    drawing.DrawGeometry(palmTint, null, backMouse);
                    drawing.PushClip(backMouse);
                    drawing.DrawRectangle(clickBrush, null, new Rect(bx, by, bw / 2, bSplitY - by));
                    drawing.Pop();
                    Path(string.Create(CultureInfo.InvariantCulture,
                        $"M {bx + 0.4:0.##},{bSplitY:0.##} H {bx + bw - 0.4:0.##} M {bx + bw / 2:0.##},{by + 0.4:0.##} V {bSplitY:0.##}"),
                        stroke: sw2In);
                    drawing.DrawGeometry(null, sw2Out, backMouse);
                    drawing.Pop();

                    drawing.DrawGeometry(cardSurface, null, frontMouse);
                    drawing.PushClip(frontMouse);
                    drawing.DrawRectangle(palmTint, null, new Rect(fx, fSplitY, fw, fy + fh - fSplitY));
                    drawing.DrawRectangle(clickBrush, null, new Rect(fx, fy, fw / 2, fSplitY - fy));
                    drawing.Pop();
                    Path(string.Create(CultureInfo.InvariantCulture,
                        $"M {fx + 0.4:0.##},{fSplitY:0.##} Q {fx + fw / 2:0.##},{fSplitY + 0.5:0.##} {fx + fw - 0.4:0.##},{fSplitY:0.##} M {fx + fw / 2:0.##},{fy + 0.4:0.##} V {fSplitY:0.##}"),
                        stroke: sw2In);
                    drawing.DrawRoundedRectangle(cardSurface, Line(ink, compact ? 1.15 : 1.05),
                        new Rect(fx + fw / 2 - 1.3, fy + 2.9, 2.6, 4.4), 1.3, 1.3);
                    drawing.DrawGeometry(null, sw2Out, frontMouse);
                    break;
                }

                case DragKeySymbol.MiddleDrag:
                {
                    const double left = 5.4, w = 17.2, top = 2.9, h = 22.2, dome = 6.5, botR = 8.2, splitY = 12.8;
                    var mouse = ErgonomicMouseBody(left, top, w, h, dome, botR);
                    double capW = compact ? 5.8 : 5.6, capH = compact ? 9.4 : 9.2;
                    double capX = 14 - capW / 2;
                    const double capY = 5.3;

                    drawing.DrawGeometry(cardSurface, null, mouse);
                    drawing.PushClip(mouse);
                    drawing.DrawRectangle(palmTint, null, new Rect(left, splitY, w, top + h - splitY));
                    drawing.Pop();

                    Path(string.Create(CultureInfo.InvariantCulture,
                        $"M {left + 0.4:0.##},{splitY:0.##} Q 14,{splitY + 0.7:0.##} {left + w - 0.4:0.##},{splitY:0.##} M 14,{top + 0.5:0.##} V {capY:0.##}"),
                        stroke: innerStroke);
                    drawing.DrawGeometry(null, outline, mouse);

                    drawing.DrawRoundedRectangle(dragBrush, Line(ink, compact ? 1.75 : 1.55),
                        new Rect(capX, capY, capW, capH), capW / 2, capW / 2);
                    Path(string.Create(CultureInfo.InvariantCulture, $"M 12.7,{capY + 2.4:0.##} H 15.3"),
                        stroke: Line(dragGrip, 1.2));
                    break;
                }

                case DragKeySymbol.Keyboard:
                {
                    var frame = new RectangleGeometry(new Rect(2.5, 5.6, 23.0, 16.8), 3.0, 3.0);
                    drawing.DrawGeometry(cardSurface, null, frame);
                    drawing.PushClip(frame);
                    drawing.DrawRectangle(warmTint, null, new Rect(2.5, 19.6, 23.0, 3.2));
                    drawing.Pop();

                    int cols = compact ? 3 : 4;
                    double kw = compact ? 4.8 : 3.7, pitch = compact ? 6.4 : 4.8, sx = compact ? 5.2 : 4.9;
                    for (int row = 0; row < 2; row++)
                        for (int col = 0; col < cols; col++)
                            drawing.DrawRoundedRectangle(innerInk, null,
                                new Rect(sx + col * pitch, 8.5 + row * 4.1, kw, 2.7), 0.85, 0.85);
                    drawing.DrawRoundedRectangle(accent, null, new Rect(7.4, 16.8, 13.2, 2.6), 0.9, 0.9);
                    drawing.DrawGeometry(null, outline, frame);
                    break;
                }

                case DragKeySymbol.WindowHeader:
                case DragKeySymbol.WindowHeaderHidden:
                {
                    var frame = new RectangleGeometry(new Rect(2.5, 5.6, 23.0, 16.8), 3.0, 3.0);
                    bool hidden = symbol == DragKeySymbol.WindowHeaderHidden;
                    drawing.DrawGeometry(cardSurface, null, frame);
                    drawing.PushClip(frame);
                    drawing.DrawRectangle(hidden ? warmTint : accent, null, new Rect(2.5, 5.6, 23.0, 6.2));
                    drawing.DrawRectangle(palmTint, null, new Rect(2.5, 19.8, 23.0, 2.8));
                    drawing.DrawRoundedRectangle(warmTint, null, new Rect(5.4, 14.5, 4.4, 2.1), 0.7, 0.7);
                    drawing.DrawRoundedRectangle(warmTint, null, new Rect(11.2, 14.5, 4.4, 2.1), 0.7, 0.7);
                    drawing.DrawRoundedRectangle(warmTint, null, new Rect(17.0, 14.5, 5.4, 2.1), 0.7, 0.7);
                    drawing.DrawRoundedRectangle(warmTint, null, new Rect(7.4, 18.0, 13.2, 1.9), 0.7, 0.7);
                    drawing.Pop();

                    if (!hidden)
                    {
                        drawing.DrawEllipse(cardSurface, null, new Point(18.2, 8.7), 1.05, 1.05);
                        drawing.DrawEllipse(cardSurface, null, new Point(21.4, 8.7), 1.05, 1.05);
                        Path("M 2.9,11.8 H 25.1", stroke: innerStroke);
                        drawing.DrawGeometry(null, outline, frame);
                    }
                    else
                    {
                        var dashed = new Pen(innerInk, compact ? 1.35 : 1.25)
                        {
                            DashStyle = new DashStyle(new[] { 1.8, 1.5 }, 0),
                            StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round
                        };
                        Path("M 4.4,11.8 H 23.6", stroke: dashed);
                        drawing.DrawGeometry(null, outline, frame);
                        Path("M 9.2,12.6 L 18.8,4.8", stroke: Line(cardSurface, compact ? 4.4 : 4.0));
                        Path("M 9.2,12.6 L 18.8,4.8", stroke: Line(dragBrush, compact ? 2.6 : 2.35));
                    }
                    break;
                }

                case DragKeySymbol.KeyboardToTop:
                case DragKeySymbol.KeyboardToBottom:
                {
                    bool toTop = symbol == DragKeySymbol.KeyboardToTop;
                    var screen = new RectangleGeometry(new Rect(2.7, 4.6, 22.6, 18.8), 2.9, 2.9);
                    drawing.DrawGeometry(cardSurface, null, screen);
                    drawing.PushClip(screen);
                    drawing.DrawRectangle(iceSlate, null, new Rect(2.7, toTop ? 4.6 : 14.0, 22.6, 9.4));
                    drawing.Pop();
                    drawing.DrawGeometry(null, outline, screen);

                    Path(toTop
                        ? "M 14,19.4 V 13.7 M 11.2,16.2 L 14,13.4 L 16.8,16.2"
                        : "M 14,8.6 V 14.3 M 11.2,11.8 L 14,14.6 L 16.8,11.8",
                        stroke: Line(ink, compact ? 1.95 : 1.75));

                    double barY = toTop ? 6.6 : 16.4;
                    drawing.DrawRoundedRectangle(accent, Line(ink, compact ? 1.4 : 1.25), new Rect(5.2, barY, 17.6, 5.0), 1.6, 1.6);
                    for (int i = 0; i < 3; i++)
                        drawing.DrawRoundedRectangle(cardSurface, null, new Rect(7.5 + i * 4.9, barY + 1.55, 3.2, 1.9), 0.7, 0.7);
                    break;
                }

                case DragKeySymbol.Undock:
                {
                    var kb = new RectangleGeometry(new Rect(2.6, 4.5, 17.8, 14.2), 2.6, 2.6);
                    var toolbar = new RectangleGeometry(new Rect(9.8, 15.2, 15.6, 8.2), 2.3, 2.3);
                    drawing.PushClip(CutoutAround(toolbar, compact ? 2.2 : 1.9));
                    drawing.DrawGeometry(cardSurface, null, kb);
                    drawing.PushClip(kb);
                    drawing.DrawRectangle(palmTint, null, new Rect(2.6, 15.8, 17.8, 3.2));
                    drawing.Pop();
                    for (int row = 0; row < 2; row++)
                        for (int col = 0; col < 3; col++)
                            drawing.DrawRoundedRectangle(undockKeyInk, null,
                                new Rect(5.2 + col * 4.6, 7.4 + row * 3.4, 3.4, 2.1), 0.65, 0.65);
                    drawing.DrawGeometry(null, outline, kb);
                    drawing.Pop();

                    drawing.DrawGeometry(accent, Line(ink, compact ? 1.65 : 1.5), toolbar);
                    for (int i = 0; i < 3; i++)
                        drawing.DrawRoundedRectangle(cardSurface, null, new Rect(12.2 + i * 3.8, 18.1, 3.0, 2.4), 0.75, 0.75);
                    break;
                }

                case DragKeySymbol.Power:
                    drawing.DrawEllipse(powerGlow, null, new Point(14, 14.8), 8.6, 8.6);
                    Path("M 8.8,7.8 C 6.1,9.5 4.8,12.3 4.8,15.3 C 4.8,20.4 8.9,24.5 14.0,24.5 "
                        + "C 19.1,24.5 23.2,20.4 23.2,15.3 C 23.2,12.3 21.9,9.5 19.2,7.8",
                        stroke: Line(ink, compact ? 2.45 : 2.2));
                    Path("M 14.0,3.8 V 14.0", stroke: Line(dragBrush, compact ? 2.85 : 2.55));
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
