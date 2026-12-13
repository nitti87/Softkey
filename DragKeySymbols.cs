using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;

static class DragKeySymbols
{
    public const double NormalCanvasSize = 22, CompactCanvasSize = 20;
    public const double Width = NormalCanvasSize, Height = NormalCanvasSize;
    static readonly Color ClickAccent = Color.FromRgb(0xE8, 0xA8, 0x17);
    static readonly Color DragAccent = Color.FromRgb(0xC9, 0x3E, 0x31);
    static readonly DrawingImage[] Active = Enum.GetValues<DragKeySymbol>().Select(symbol => Draw(symbol, false)).ToArray();
    static readonly DrawingImage[] Paused = Enum.GetValues<DragKeySymbol>().Select(symbol => Draw(symbol, true)).ToArray();
    static readonly DrawingImage[] Compact = Enum.GetValues<DragKeySymbol>().Select(symbol => Draw(symbol, false, compact: true)).ToArray();
    static readonly DrawingImage[] CompactPaused = Enum.GetValues<DragKeySymbol>().Select(symbol => Draw(symbol, true, compact: true)).ToArray();

    public static DrawingImage Image(DragKeySymbol symbol, bool paused = false, bool compact = false)
        => (compact ? paused ? CompactPaused : Compact : paused ? Paused : Active)[(int)symbol];

    static Geometry PointerGeometry(double x, double y, double s, double angle)
    {
        var path = Geometry.Parse(string.Create(CultureInfo.InvariantCulture,
            $"M {x:0.##},{y:0.##} L {x:0.##},{y + 9.2 * s:0.##} L {x + 2.4 * s:0.##},{y + 7.0 * s:0.##} " +
            $"L {x + 4.1 * s:0.##},{y + 10.4 * s:0.##} L {x + 5.6 * s:0.##},{y + 9.6 * s:0.##} " +
            $"L {x + 3.9 * s:0.##},{y + 6.2 * s:0.##} L {x + 7.0 * s:0.##},{y + 6.2 * s:0.##} Z"));
        if (angle == 0) return path;
        var rotated = path.Clone();
        rotated.Transform = new RotateTransform(angle, x, y);
        return rotated.GetFlattenedPathGeometry();
    }

    static Geometry MouseBody(double left, double top, double w, double h, double domeTop, double bottomR)
    {
        double right = left + w, midX = left + w / 2, bottom = top + h;
        return Geometry.Parse(string.Create(CultureInfo.InvariantCulture,
            $"M {midX:0.##},{top:0.##} " +
            $"C {left + w * 0.84:0.##},{top:0.##} {right:0.##},{top + domeTop * 0.42:0.##} {right:0.##},{top + domeTop:0.##} " +
            $"V {bottom - bottomR:0.##} " +
            $"C {right:0.##},{bottom - bottomR * 0.34:0.##} {right - bottomR * 0.48:0.##},{bottom:0.##} {midX:0.##},{bottom:0.##} " +
            $"C {left + bottomR * 0.48:0.##},{bottom:0.##} {left:0.##},{bottom - bottomR * 0.34:0.##} {left:0.##},{bottom - bottomR:0.##} " +
            $"V {top + domeTop:0.##} " +
            $"C {left:0.##},{top + domeTop * 0.42:0.##} {left + w * 0.16:0.##},{top:0.##} {midX:0.##},{top:0.##} Z"));
    }

    static Geometry CutoutAround(Geometry foreground, double gap, double canvasSize)
    {
        var outer = new RectangleGeometry(new Rect(-6, -6, canvasSize + 12, canvasSize + 12));
        var mask = Geometry.Combine(foreground, foreground.GetWidenedPathGeometry(new Pen(Brushes.Black, gap * 2)
        {
            LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round
        }), GeometryCombineMode.Union, null);
        return Geometry.Combine(outer, mask, GeometryCombineMode.Exclude, null);
    }

    static void SnapRect(DrawingContext drawing, Brush fill, Pen stroke, Rect rect, double radius = 0)
    {
        double half = stroke?.Thickness / 2 ?? 0;
        var guides = new GuidelineSet(
            new[] { rect.Left - half, rect.Right + half },
            new[] { rect.Top - half, rect.Bottom + half });
        drawing.PushGuidelineSet(guides);
        if (radius > 0) drawing.DrawRoundedRectangle(fill, stroke, rect, radius, radius);
        else drawing.DrawRectangle(fill, stroke, rect);
        drawing.Pop();
    }

    static DrawingImage Draw(DragKeySymbol symbol, bool paused, bool compact = false)
    {
        double canvasSize = compact ? CompactCanvasSize : NormalCanvasSize;
        double c = canvasSize / 2;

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
        var innerInk = Paint(Color.FromRgb(0x3D, 0x3A, 0x35));
        var accent = Paint(Color.FromRgb(0x2B, 0x57, 0x7C));
        var iceSlate = Paint(Color.FromRgb(0xD6, 0xE3, 0xEE));
        var autoRingTrack = Paint(Color.FromArgb(0x45, 0x2B, 0x57, 0x7C));
        var cardSurface = Paint(Color.FromRgb(0xFD, 0xFC, 0xFA));
        var palmTint = Paint(Color.FromRgb(0xEF, 0xEC, 0xE5));
        var hiddenHeaderTint = Paint(Color.FromRgb(0xE2, 0xDE, 0xD5));
        var clickBrush = Paint(ClickAccent);
        var dragBrush = Paint(DragAccent);
        Pen Line(Brush color, double width) => new(color, width)
        {
            StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round
        };
        var outline = Line(ink, compact ? 1.25 : 1.35);
        var innerStroke = Line(innerInk, compact ? 1.0 : 1.1);

        var artwork = new DrawingGroup();
        using (var drawing = artwork.Open())
        {
            void Path(string data, Brush fill = null, Pen stroke = null)
                => drawing.DrawGeometry(fill, stroke, Geometry.Parse(data));

            switch (symbol)
            {
                case DragKeySymbol.AutoClick:
                {
                    double cx = compact ? 9.3 : 10.2, cy = compact ? 8.6 : 9.4;
                    double r = compact ? 5.6 : 6.2;
                    var cursor = PointerGeometry(compact ? 10.3 : 11.3, compact ? 9.1 : 10.0, compact ? 0.94 : 1.04, -8);

                    drawing.PushClip(CutoutAround(cursor, compact ? 1.05 : 1.15, canvasSize));
                    drawing.DrawEllipse(null, Line(autoRingTrack, compact ? 1.85 : 2.05), new Point(cx, cy), r, r);
                    double startRad = 104 * Math.PI / 180.0;
                    double endRad = 12 * Math.PI / 180.0;
                    Path(string.Create(CultureInfo.InvariantCulture,
                        $"M {cx + r * Math.Cos(startRad):0.##},{cy + r * Math.Sin(startRad):0.##} A {r:0.##},{r:0.##} 0 1 1 {cx + r * Math.Cos(endRad):0.##},{cy + r * Math.Sin(endRad):0.##}"),
                        stroke: Line(accent, compact ? 1.95 : 2.15));
                    double dotR = compact ? 1.85 : 2.05;
                    drawing.DrawEllipse(clickBrush, null, new Point(cx, cy), dotR, dotR);
                    drawing.Pop();

                    drawing.DrawGeometry(ink, null, cursor);
                    break;
                }

                case DragKeySymbol.AutoClickPaused:
                {
                    double r = compact ? 7.3 : 8.1;
                    var disc = new EllipseGeometry(new Point(c, c), r, r);
                    drawing.DrawGeometry(cardSurface, null, disc);
                    drawing.PushClip(disc);
                    drawing.DrawRectangle(palmTint, null, new Rect(c - r, c + 1.8, r * 2, r));
                    drawing.Pop();
                    drawing.DrawGeometry(null, Line(accent, compact ? 1.65 : 1.75), disc);
                    double barW = compact ? 2.1 : 2.3, barH = compact ? 7.2 : 8.0, gap = compact ? 2.2 : 2.4;
                    SnapRect(drawing, ink, null, new Rect(c - gap / 2 - barW, c - barH / 2, barW, barH), 0.9);
                    SnapRect(drawing, ink, null, new Rect(c + gap / 2, c - barH / 2, barW, barH), 0.9);
                    break;
                }

                case DragKeySymbol.RightClick:
                case DragKeySymbol.LeftDrag:
                case DragKeySymbol.RightDrag:
                {
                    double w = compact ? 11.4 : 12.6, h = compact ? 15.2 : 16.8;
                    double left = c - w / 2, top = c - h / 2;
                    double dome = compact ? 4.4 : 4.9, botR = compact ? 5.4 : 6.0;
                    double splitY = compact ? 9.5 : 10.5;
                    var mouse = MouseBody(left, top, w, h, dome, botR);
                    bool isLeft = symbol == DragKeySymbol.LeftDrag;
                    bool isClick = symbol == DragKeySymbol.RightClick;
                    double btnX = isLeft ? left : c;
                    var fillBrush = isClick ? clickBrush : dragBrush;

                    drawing.DrawGeometry(cardSurface, null, mouse);
                    drawing.PushClip(mouse);
                    drawing.DrawRectangle(palmTint, null, new Rect(left, splitY, w, top + h - splitY));
                    drawing.DrawRectangle(fillBrush, null, new Rect(btnX, top, w / 2, splitY - top));
                    drawing.Pop();

                    Path(string.Create(CultureInfo.InvariantCulture,
                        $"M {left + 0.4:0.##},{splitY:0.##} H {left + w - 0.4:0.##} M {c:0.##},{top + 0.4:0.##} V {splitY:0.##}"),
                        stroke: innerStroke);
                    double wheelW = compact ? 3.0 : 3.2, wheelH = compact ? 4.4 : 4.8;
                    double wheelY = compact ? 4.3 : 4.7;
                    drawing.DrawRoundedRectangle(cardSurface, Line(ink, compact ? 1.0 : 1.1),
                        new Rect(c - wheelW / 2, wheelY, wheelW, wheelH), wheelW / 2, wheelW / 2);
                    drawing.DrawGeometry(null, outline, mouse);
                    break;
                }

                case DragKeySymbol.DoubleClick:
                {
                    double bw = compact ? 8.8 : 9.8, bh = compact ? 12.4 : 13.8;
                    double bx = compact ? 2.4 : 2.6, by = compact ? 2.4 : 2.6;
                    double bDome = compact ? 3.4 : 3.8, bBotR = compact ? 4.2 : 4.6, bSplitY = by + bh * 0.46;
                    double fx = compact ? 8.8 : 9.6, fy = compact ? 5.2 : 5.6;
                    double fSplitY = fy + bh * 0.46;
                    var backMouse = MouseBody(bx, by, bw, bh, bDome, bBotR);
                    var frontMouse = MouseBody(fx, fy, bw, bh, bDome, bBotR);
                    var sw2Out = Line(ink, compact ? 1.2 : 1.3);
                    var sw2In = Line(innerInk, compact ? 0.95 : 1.05);

                    drawing.PushClip(CutoutAround(frontMouse, compact ? 1.25 : 1.35, canvasSize));
                    drawing.DrawGeometry(palmTint, null, backMouse);
                    drawing.PushClip(backMouse);
                    drawing.DrawRectangle(clickBrush, null, new Rect(bx, by, bw / 2, bSplitY - by));
                    drawing.Pop();
                    Path(string.Create(CultureInfo.InvariantCulture,
                        $"M {bx + 0.3:0.##},{bSplitY:0.##} H {bx + bw - 0.3:0.##} M {bx + bw / 2:0.##},{by + 0.3:0.##} V {bSplitY:0.##}"),
                        stroke: sw2In);
                    drawing.DrawGeometry(null, sw2Out, backMouse);
                    drawing.Pop();

                    drawing.DrawGeometry(cardSurface, null, frontMouse);
                    drawing.PushClip(frontMouse);
                    drawing.DrawRectangle(palmTint, null, new Rect(fx, fSplitY, bw, fy + bh - fSplitY));
                    drawing.DrawRectangle(clickBrush, null, new Rect(fx, fy, bw / 2, fSplitY - fy));
                    drawing.Pop();
                    Path(string.Create(CultureInfo.InvariantCulture,
                        $"M {fx + 0.3:0.##},{fSplitY:0.##} H {fx + bw - 0.3:0.##} M {fx + bw / 2:0.##},{fy + 0.3:0.##} V {fSplitY:0.##}"),
                        stroke: sw2In);
                    drawing.DrawGeometry(null, sw2Out, frontMouse);
                    break;
                }

                case DragKeySymbol.MiddleDrag:
                {
                    double w = compact ? 11.8 : 13.0, h = compact ? 15.2 : 16.8;
                    double left = c - w / 2, top = c - h / 2;
                    double dome = compact ? 4.4 : 4.9, botR = compact ? 5.5 : 6.1;
                    double splitY = compact ? 9.5 : 10.5;
                    double capW = compact ? 4.2 : 4.6, capH = compact ? 6.6 : 7.4;
                    double capX = c - capW / 2, capY = compact ? 3.8 : 4.1;
                    var mouse = MouseBody(left, top, w, h, dome, botR);

                    drawing.DrawGeometry(cardSurface, null, mouse);
                    drawing.PushClip(mouse);
                    drawing.DrawRectangle(palmTint, null, new Rect(left, splitY, w, top + h - splitY));
                    drawing.Pop();

                    Path(string.Create(CultureInfo.InvariantCulture,
                        $"M {left + 0.4:0.##},{splitY:0.##} H {left + w - 0.4:0.##} M {c:0.##},{top + 0.4:0.##} V {capY:0.##}"),
                        stroke: innerStroke);
                    drawing.DrawGeometry(null, outline, mouse);

                    drawing.DrawRoundedRectangle(dragBrush, Line(ink, compact ? 1.15 : 1.2),
                        new Rect(capX, capY, capW, capH), capW / 2, capW / 2);
                    break;
                }

                case DragKeySymbol.Keyboard:
                {
                    var frameRect = compact ? new Rect(2.4, 4.4, 15.2, 11.2) : new Rect(2.5, 4.5, 17.0, 13.0);
                    double radius = compact ? 2.0 : 2.3;
                    SnapRect(drawing, cardSurface, outline, frameRect, radius);

                    int cols = compact ? 3 : 4;
                    double kw = compact ? 3.0 : 2.8, kh = compact ? 1.8 : 2.0;
                    double pitch = compact ? 4.2 : 3.6, sx = compact ? 4.3 : 4.6, sy = compact ? 6.4 : 6.8;
                    double rowStep = compact ? 2.9 : 3.2;
                    for (int row = 0; row < 2; row++)
                        for (int col = 0; col < cols; col++)
                            SnapRect(drawing, innerInk, null, new Rect(sx + col * pitch, sy + row * rowStep, kw, kh), 0.5);
                    double sw = compact ? 8.4 : 10.0, spaceY = compact ? 12.2 : 13.4;
                    SnapRect(drawing, accent, null, new Rect(c - sw / 2, spaceY, sw, kh), 0.7);
                    break;
                }

                case DragKeySymbol.WindowHeader:
                case DragKeySymbol.WindowHeaderHidden:
                {
                    var frameRect = compact ? new Rect(2.4, 4.4, 15.2, 11.2) : new Rect(2.5, 4.5, 17.0, 13.0);
                    double radius = compact ? 2.0 : 2.3;
                    double headerH = compact ? 3.8 : 4.4;
                    var frameGeo = new RectangleGeometry(frameRect, radius, radius);
                    bool hidden = symbol == DragKeySymbol.WindowHeaderHidden;

                    if (!hidden)
                    {
                        drawing.DrawGeometry(cardSurface, null, frameGeo);
                        drawing.PushClip(frameGeo);
                        drawing.DrawRectangle(accent, null, new Rect(frameRect.Left, frameRect.Top, frameRect.Width, headerH));
                        drawing.Pop();
                        double dotY = frameRect.Top + headerH / 2, dotR = compact ? 0.75 : 0.85;
                        drawing.DrawEllipse(cardSurface, null, new Point(frameRect.Right - 4.4, dotY), dotR, dotR);
                        drawing.DrawEllipse(cardSurface, null, new Point(frameRect.Right - 2.3, dotY), dotR, dotR);
                        Path(string.Create(CultureInfo.InvariantCulture,
                            $"M {frameRect.Left + 0.4:0.##},{frameRect.Top + headerH:0.##} H {frameRect.Right - 0.4:0.##}"),
                            stroke: innerStroke);
                        SnapRect(drawing, null, outline, frameRect, radius);
                    }
                    else
                    {
                        string slashData = compact ? "M 6.5,9.8 L 13.5,3.4" : "M 7.2,10.8 L 14.8,3.6";
                        var slashGeo = Geometry.Parse(slashData);
                        drawing.PushClip(CutoutAround(slashGeo, compact ? 1.15 : 1.25, canvasSize));
                        drawing.DrawGeometry(cardSurface, null, frameGeo);
                        drawing.PushClip(frameGeo);
                        drawing.DrawRectangle(hiddenHeaderTint, null, new Rect(frameRect.Left, frameRect.Top, frameRect.Width, headerH));
                        drawing.Pop();
                        var dashed = new Pen(innerInk, compact ? 1.0 : 1.1)
                        {
                            DashStyle = new DashStyle(new[] { 2.0, 1.8 }, 0),
                            StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round
                        };
                        Path(string.Create(CultureInfo.InvariantCulture,
                            $"M {frameRect.Left + 1.5:0.##},{frameRect.Top + headerH:0.##} H {frameRect.Right - 1.5:0.##}"),
                            stroke: dashed);
                        SnapRect(drawing, null, outline, frameRect, radius);
                        drawing.Pop();
                        drawing.DrawGeometry(null, Line(dragBrush, compact ? 1.65 : 1.85), slashGeo);
                    }
                    break;
                }

                case DragKeySymbol.KeyboardToTop:
                case DragKeySymbol.KeyboardToBottom:
                {
                    bool toTop = symbol == DragKeySymbol.KeyboardToTop;
                    var screenRect = compact ? new Rect(2.4, 2.8, 15.2, 14.4) : new Rect(2.5, 2.9, 17.0, 16.2);
                    double radius = compact ? 2.0 : 2.3;
                    var screen = new RectangleGeometry(screenRect, radius, radius);
                    drawing.DrawGeometry(cardSurface, null, screen);
                    drawing.PushClip(screen);
                    drawing.DrawRectangle(iceSlate, null,
                        new Rect(screenRect.Left, toTop ? screenRect.Top : c + 0.5, screenRect.Width, screenRect.Height / 2));
                    drawing.Pop();
                    SnapRect(drawing, null, outline, screenRect, radius);

                    string arrow = compact
                        ? (toTop
                            ? "M 10,14.2 V 9.7 M 7.7,11.7 L 10,9.4 L 12.3,11.7"
                            : "M 10,5.8 V 10.3 M 7.7,8.3 L 10,10.6 L 12.3,8.3")
                        : (toTop
                            ? "M 11,15.6 V 10.6 M 8.5,12.8 L 11,10.3 L 13.5,12.8"
                            : "M 11,6.4 V 11.4 M 8.5,9.2 L 11,11.7 L 13.5,9.2");
                    Path(arrow, stroke: Line(ink, compact ? 1.35 : 1.5));

                    double barW = compact ? 12.2 : 13.6, barH = compact ? 3.6 : 3.8;
                    double barY = compact ? (toTop ? 4.3 : 12.1) : (toTop ? 4.6 : 13.6);
                    var barRect = new Rect(c - barW / 2, barY, barW, barH);
                    SnapRect(drawing, accent, Line(ink, compact ? 1.0 : 1.1), barRect, compact ? 1.1 : 1.25);
                    if (compact)
                    {
                        double stripY = Math.Round(barY + 1.3);
                        SnapRect(drawing, cardSurface, null, new Rect(c - 2.8, stripY, 5.6, 1.0), 0.5);
                    }
                    else
                    {
                        for (int i = 0; i < 3; i++)
                            SnapRect(drawing, cardSurface, null, new Rect(c - 4.8 + i * 3.6, barY + 1.2, 2.4, 1.4), 0.5);
                    }
                    break;
                }

                case DragKeySymbol.Undock:
                {
                    var kbRect = compact ? new Rect(2.4, 2.8, 12.0, 9.6) : new Rect(2.5, 2.9, 13.6, 11.0);
                    var barRect = compact ? new Rect(6.4, 11.2, 11.2, 5.8) : new Rect(7.3, 12.4, 12.2, 6.4);
                    var toolbar = new RectangleGeometry(barRect, compact ? 1.6 : 1.8, compact ? 1.6 : 1.8);

                    drawing.PushClip(CutoutAround(toolbar, compact ? 1.2 : 1.3, canvasSize));
                    SnapRect(drawing, cardSurface, outline, kbRect, compact ? 1.7 : 1.9);
                    Path(compact
                        ? "M 4.6,5.8 H 12.0 M 4.6,8.4 H 10.0"
                        : "M 5.0,6.2 H 13.4 M 5.0,9.1 H 11.2",
                        stroke: Line(innerInk, compact ? 1.2 : 1.35));
                    drawing.Pop();

                    SnapRect(drawing, accent, Line(ink, compact ? 1.15 : 1.2), barRect, compact ? 1.6 : 1.8);
                    double sqW = compact ? 1.8 : 2.0, sqH = compact ? 1.6 : 1.8;
                    double sqX = compact ? 8.4 : 9.4, sqPitch = compact ? 2.7 : 3.0;
                    double sqY = barRect.Top + (barRect.Height - sqH) / 2;
                    for (int i = 0; i < 3; i++)
                        SnapRect(drawing, cardSurface, null, new Rect(sqX + i * sqPitch, sqY, sqW, sqH), 0.45);
                    break;
                }

                case DragKeySymbol.Power:
                {
                    double r = compact ? 6.4 : 7.1, py = c + 0.7;
                    double startAngle = -128 * Math.PI / 180.0;
                    double endAngle = -52 * Math.PI / 180.0;
                    Path(string.Create(CultureInfo.InvariantCulture,
                        $"M {c + r * Math.Cos(startAngle):0.##},{py + r * Math.Sin(startAngle):0.##} " +
                        $"A {r:0.##},{r:0.##} 0 1 0 {c + r * Math.Cos(endAngle):0.##},{py + r * Math.Sin(endAngle):0.##}"),
                        stroke: Line(ink, compact ? 1.7 : 1.85));
                    Path(string.Create(CultureInfo.InvariantCulture,
                        $"M {c:0.##},{(compact ? 2.6 : 2.7):0.##} V {(compact ? 9.6 : 10.6):0.##}"),
                        stroke: Line(dragBrush, compact ? 1.95 : 2.1));
                    break;
                }
            }
        }

        var canvas = new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, canvasSize, canvasSize)));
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
