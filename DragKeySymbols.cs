using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;

static class DragKeySymbols
{
    public const double NormalCanvasSize = 22, CompactCanvasSize = 20;
    public const double Width = NormalCanvasSize, Height = NormalCanvasSize;
    internal static readonly Brush AutoClickInk = SoftKeyTheme.Paint(0x285879, 0x72B8EE, ThemeInk.IconAccent);
    // Click and hold are action cues. Only AutoClick follows the user's accent.
    internal static readonly Brush ClickInk = SoftKeyTheme.Paint(0xE49700, 0xFFD04F);
    internal static readonly Brush DragInk = SoftKeyTheme.Paint(0xAD1E47, 0xDE4969);
    static readonly Brush WarningInk = SoftKeyTheme.Paint(0x74333F, 0xDF6D62);
    static readonly DrawingImage[] Active = Enum.GetValues<DragKeySymbol>().Select(symbol => Draw(symbol, false)).ToArray();
    static readonly DrawingImage[] Paused = Enum.GetValues<DragKeySymbol>().Select(symbol => Draw(symbol, true)).ToArray();
    static readonly DrawingImage[] Compact = Enum.GetValues<DragKeySymbol>().Select(symbol => Draw(symbol, false, compact: true)).ToArray();
    static readonly DrawingImage[] CompactPaused = Enum.GetValues<DragKeySymbol>().Select(symbol => Draw(symbol, true, compact: true)).ToArray();

    static readonly DrawingImage PauseRing = Draw(DragKeySymbol.AutoClickPaused, false, ringOnly: true);
    static readonly DrawingImage CompactPauseRing = Draw(DragKeySymbol.AutoClickPaused, false, compact: true, ringOnly: true);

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

    // The sign-in controls have less room than DragKey. Keep a full gap between
    // the keys there instead of shrinking the desktop artwork to fractional pixels.
    internal static DrawingImage KeyboardImage(double size, Brush ink)
    {
        bool small = size < CompactCanvasSize;
        bool compact = size == CompactCanvasSize;
        double pitch = small ? 3 : compact ? 4.5 : 4.75;
        double width = small ? 2 : compact ? 3.25 : 3.5;
        double height = small ? 2 : compact ? 2.8 : 3;
        double rowStep = small ? 3 : 4;
        double spaceWidth = size - (small ? 5 : 8);
        double spaceHeight = small ? 2 : 2.35;
        double c = size / 2;
        var artwork = new DrawingGroup();
        using (var drawing = artwork.Open())
        {
            for (int row = 0; row < 2; row++)
            {
                int count = 4 - row;
                double left = c - ((count - 1) * pitch + width) / 2;
                double top = c - (1 - row) * rowStep - height / 2;
                for (int col = 0; col < count; col++)
                    SnapRect(drawing, ink, null, new Rect(left + col * pitch, top, width, height), small ? 0.4 : 0.68);
            }
            SnapRect(drawing, ink, null, new Rect(c - spaceWidth / 2, c + rowStep - spaceHeight / 2,
                spaceWidth, spaceHeight), small ? 0.5 : 0.8);
        }
        return FreezeImage(artwork, size);
    }

    internal static void DrawPause(DrawingContext drawing, Rect local, Rect pixels, bool compact)
    {
        drawing.DrawImage(compact ? CompactPauseRing : PauseRing, local);
        DrawPauseBars(drawing, local, pixels, SoftKeyKeyDesign.PrimaryText);
    }

    static void DrawPauseBars(DrawingContext drawing, Rect local, Rect pixels, Brush ink)
    {
        if (pixels.Width <= 0 || pixels.Height <= 0) return;
        // Round one width in device pixels. Rounding four independent edges can
        // otherwise make one bar a pixel wider when the dock changes scale.
        double width = Math.Max(1, Math.Round(pixels.Width * 0.105, MidpointRounding.AwayFromZero));
        double height = Math.Max(1, Math.Round(pixels.Height * 0.36, MidpointRounding.AwayFromZero));
        double gap = Math.Max(2, Math.Round(pixels.Width * 0.11));
        double left = Math.Round(pixels.X + (pixels.Width - gap) / 2 - width);
        double top = Math.Round(pixels.Y + (pixels.Height - height) / 2);
        double sx = local.Width / pixels.Width, sy = local.Height / pixels.Height;
        var bar = new Rect(local.X + (left - pixels.X) * sx, local.Y + (top - pixels.Y) * sy, width * sx, height * sy);
        SnapRect(drawing, ink, null, bar, bar.Width * 0.35);
        bar.Offset((width + gap) * sx, 0);
        SnapRect(drawing, ink, null, bar, bar.Width * 0.35);
    }

    internal static DrawingImage Draw(DragKeySymbol symbol, bool paused, bool compact = false, bool ringOnly = false, ThemeChoice? preview = null)
    {
        double canvasSize = compact ? CompactCanvasSize : NormalCanvasSize;
        double c = canvasSize / 2;

        Brush Paint(Brush source)
        {
            if (paused)
            {
                // Disabled symbols stay neutral, even when the accent changes.
                var color = ((SolidColorBrush)SoftKeyTheme.Sample(source, false)).Color;
                double luma = 0.21 * color.R + 0.72 * color.G + 0.07 * color.B;
                var muted = Color.FromArgb(color.A, (byte)(0.52 * luma + 0.48 * 212),
                    (byte)(0.52 * luma + 0.48 * 208), (byte)(0.52 * luma + 0.48 * 200));
                source = SoftKeyTheme.Paint(muted, SoftKeyTheme.Rgb(luma < 160 ? 0x7A8798 : 0x1F252E));
            }
            return preview is ThemeChoice choice ? SoftKeyTheme.Sample(source, choice) : source;
        }

        var ink = Paint(SoftKeyTheme.Paint(0x27323B, 0xDCE4EE));
        if (symbol == DragKeySymbol.Keyboard) return KeyboardImage(canvasSize, ink);

        var accent = Paint(AutoClickInk);
        var cardSurface = Paint(SoftKeyTheme.Paint(0xFDFCFA, 0x1D232B));
        var palmTint = Paint(SoftKeyTheme.Paint(0xFFFEFB, 0x222933));
        var hiddenHeaderTint = Paint(SoftKeyTheme.Paint(0xE2DED5, 0x455060));
        var clickBrush = Paint(ClickInk);
        var dragBrush = Paint(DragInk);
        Pen Line(Brush color, double width) => new(color, width)
        {
            StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round
        };
        var outline = Line(ink, compact ? 1.5 : 1.65);
        var innerStroke = Line(ink, compact ? 1.25 : 1.4);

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
                    double startRad = 104 * Math.PI / 180.0;
                    double endRad = 12 * Math.PI / 180.0;
                    Path(string.Create(CultureInfo.InvariantCulture,
                        $"M {cx + r * Math.Cos(startRad):0.##},{cy + r * Math.Sin(startRad):0.##} A {r:0.##},{r:0.##} 0 1 1 {cx + r * Math.Cos(endRad):0.##},{cy + r * Math.Sin(endRad):0.##}"),
                        stroke: Line(accent, compact ? 1.95 : 2.15));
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
                    if (!ringOnly)
                    {
                        var canvas = new Rect(0, 0, canvasSize, canvasSize);
                        DrawPauseBars(drawing, canvas, canvas, ink);
                    }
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
                    drawing.DrawGeometry(null, outline, mouse);
                    break;
                }

                case DragKeySymbol.DoubleClick:
                {
                    double bw = compact ? 8.8 : 9.8, bh = compact ? 12.4 : 13.8;
                    double bx = compact ? 2.4 : 2.6, by = compact ? 2.4 : 2.6;
                    double bDome = compact ? 3.4 : 3.8, bBotR = compact ? 4.2 : 4.6;
                    double fx = compact ? 8.8 : 9.6, fy = compact ? 5.2 : 5.6;
                    double fSplitY = fy + bh * 0.46;
                    var backMouse = MouseBody(bx, by, bw, bh, bDome, bBotR);
                    var frontMouse = MouseBody(fx, fy, bw, bh, bDome, bBotR);
                    var sw2Out = Line(ink, compact ? 1.4 : 1.55);
                    var sw2In = Line(ink, compact ? 0.95 : 1.05);

                    drawing.PushClip(CutoutAround(frontMouse, compact ? 1.25 : 1.35, canvasSize));
                    double bSplitY = by + bh * 0.46;
                    drawing.DrawGeometry(cardSurface, null, backMouse);
                    drawing.PushClip(backMouse);
                    drawing.DrawRectangle(clickBrush, null, new Rect(bx, by, bw / 2, bSplitY - by));
                    drawing.DrawLine(sw2In, new Point(bx, bSplitY), new Point(bx + bw, bSplitY));
                    drawing.DrawLine(sw2In, new Point(bx + bw / 2, by), new Point(bx + bw / 2, bSplitY));
                    drawing.Pop();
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
                    double capW = compact ? 3.2 : 3.6, capH = compact ? 5.2 : 6.1;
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

                    drawing.DrawRoundedRectangle(dragBrush, null,
                        new Rect(capX, capY, capW, capH), capW / 2, capW / 2);
                    break;
                }

                case DragKeySymbol.WindowHeader:
                case DragKeySymbol.WindowHeaderHidden:
                {
                    // The outside of the shared frame lands on whole DIPs at both icon sizes.
                    var frameRect = new Rect(2.75, c - 6.25, canvasSize - 5.5, 12.5);
                    var framePen = Line(ink, 1.5);
                    const double radius = 2;
                    if (symbol == DragKeySymbol.WindowHeader)
                    {
                        SnapRect(drawing, cardSurface, framePen, frameRect, radius);
                        drawing.DrawEllipse(ink, null, new Point(canvasSize - 6, c - 3.75), 0.9, 0.9);
                        SnapRect(drawing, ink, null, new Rect(3, c - 2, canvasSize - 6, 1));
                    }
                    else
                    {
                        var frameGeo = new RectangleGeometry(frameRect, radius, radius);
                        double headerH = c - 1.5 - frameRect.Top;
                        string slashData = compact ? "M 6.5,9.8 L 13.5,3.4" : "M 7.2,10.8 L 14.8,3.6";
                        var slashGeo = Geometry.Parse(slashData);
                        drawing.PushClip(CutoutAround(slashGeo, compact ? 1.15 : 1.25, canvasSize));
                        drawing.DrawGeometry(cardSurface, null, frameGeo);
                        drawing.PushClip(frameGeo);
                        drawing.DrawRectangle(hiddenHeaderTint, null, new Rect(frameRect.Left, frameRect.Top, frameRect.Width, headerH));
                        drawing.Pop();
                        var dashed = new Pen(ink, compact ? 1.0 : 1.1)
                        {
                            DashStyle = new DashStyle(new[] { 2.0, 1.8 }, 0),
                            StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round
                        };
                        Path(string.Create(CultureInfo.InvariantCulture,
                            $"M {frameRect.Left + 1.5:0.##},{frameRect.Top + headerH:0.##} H {frameRect.Right - 1.5:0.##}"),
                            stroke: dashed);
                        SnapRect(drawing, null, framePen, frameRect, radius);
                        drawing.Pop();
                        drawing.DrawGeometry(null, Line(Paint(WarningInk), compact ? 1.65 : 1.85), slashGeo);
                    }
                    break;
                }

                case DragKeySymbol.KeyboardToTop:
                case DragKeySymbol.KeyboardToBottom:
                {
                    bool toTop = symbol == DragKeySymbol.KeyboardToTop;
                    string arrow = compact
                        ? (toTop ? "M10,17.6 V8.8 M5.9,13 L10,8.8 L14.1,13" : "M10,2.4 V11.2 M5.9,7 L10,11.2 L14.1,7")
                        : (toTop ? "M11,19.5 V9.8 M6.5,14.4 L11,9.8 L15.5,14.4" : "M11,2.5 V12.2 M6.5,7.6 L11,12.2 L15.5,7.6");
                    Path(arrow, stroke: outline);
                    double barY = toTop ? 2.5 : canvasSize - 5.5;
                    SnapRect(drawing, cardSurface, outline, new Rect(2.5, barY, canvasSize - 5, 3), 0.8);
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
                        stroke: Line(ink, compact ? 1.2 : 1.35));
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
                    var warning = Paint(WarningInk);
                    double r = compact ? 6.4 : 7.1, py = c + 0.7;
                    double startAngle = -128 * Math.PI / 180.0;
                    double endAngle = -52 * Math.PI / 180.0;
                    Path(string.Create(CultureInfo.InvariantCulture,
                        $"M {c + r * Math.Cos(startAngle):0.##},{py + r * Math.Sin(startAngle):0.##} " +
                        $"A {r:0.##},{r:0.##} 0 1 0 {c + r * Math.Cos(endAngle):0.##},{py + r * Math.Sin(endAngle):0.##}"),
                        stroke: Line(warning, compact ? 1.7 : 1.85));
                    Path(string.Create(CultureInfo.InvariantCulture,
                        $"M {c:0.##},{(compact ? 2.6 : 2.7):0.##} V {(compact ? 9.6 : 10.6):0.##}"),
                        stroke: Line(warning, compact ? 1.95 : 2.1));
                    break;
                }
            }
        }

        return FreezeImage(artwork, canvasSize);
    }

    static DrawingImage FreezeImage(DrawingGroup artwork, double canvasSize)
    {
        var canvas = new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, canvasSize, canvasSize)));
        var result = new DrawingImage(new DrawingGroup { Children = { canvas, artwork } });
        if (result.CanFreeze) result.Freeze();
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
        if (symbol == DragKeySymbol.AutoClickPaused && IsEnabled)
            DragKeySymbols.DrawPause(drawing, local, physical, UsesCompactArtwork);
        else
            drawing.DrawImage(Artwork, local);
        drawing.Pop();
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        InvalidateVisual();
    }
}
