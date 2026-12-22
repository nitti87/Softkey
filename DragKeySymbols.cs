using System;
using System.Globalization;
using System.Collections.Generic;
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
    static readonly Brush AccentShadow = SoftKeyTheme.Paint(0x1C3C55, 0x34678A, ThemeInk.Accent);

    // The WPF bindings retain these image instances. Only the drawing changes
    // when the contour needs a different thickness in the other theme.
    static readonly Dictionary<(DragKeySymbol Symbol, bool Paused, bool Compact, bool Ring), DrawingImage> Images = new();
    static bool darkArtwork = SoftKeyTheme.Dark;

    static DragKeySymbols()
    {
        SoftKeyTheme.Changed += () =>
        {
            if (darkArtwork == SoftKeyTheme.Dark) return;
            darkArtwork = SoftKeyTheme.Dark;
            foreach (var (key, image) in Images.ToArray())
                image.Drawing = Draw(key.Symbol, key.Paused, key.Compact, key.Ring).Drawing;
        };
    }

    public static DrawingImage Image(DragKeySymbol symbol, bool paused = false, bool compact = false)
        => Cached(symbol, paused, compact, false);

    static DrawingImage Cached(DragKeySymbol symbol, bool paused, bool compact, bool ring)
    {
        var key = (symbol, paused, compact, ring);
        if (!Images.TryGetValue(key, out var image))
            Images[key] = image = new DrawingImage(Draw(symbol, paused, compact, ring).Drawing);
        return image;
    }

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
        drawing.DrawImage(Cached(DragKeySymbol.AutoClickPaused, false, compact, true), local);
        DrawPauseBars(drawing, local, pixels, PorcelainInk);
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

    static readonly SolidColorBrush PorcelainInk = Solid(0x354359);

    static SolidColorBrush Solid(int rgb)
    {
        var brush = new SolidColorBrush(SoftKeyTheme.Rgb(rgb));
        brush.Freeze();
        return brush;
    }

    static Pen Line(Brush ink, double width) => new(ink, width)
    {
        StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round
    };

    internal static DrawingImage Draw(DragKeySymbol symbol, bool paused, bool compact = false,
        bool ringOnly = false, ThemeChoice? preview = null)
    {
        bool dark = preview?.Dark ?? SoftKeyTheme.Dark;
        double size = compact ? CompactCanvasSize : NormalCanvasSize;
        var edge = Solid(dark ? 0xD6DFEA : 0x516071);
        var baseColor = Solid(0x95A7BE);
        var white = Solid(0xFBFCFE);
        var porcelain = new LinearGradientBrush(white.Color, SoftKeyTheme.Rgb(0xDDE5ED), 90);
        var inactive = Solid(dark ? 0x667283 : 0x98A0AA);
        Brush ActionInk(Brush source) => paused ? inactive
            : preview is ThemeChoice choice ? SoftKeyTheme.Sample(source, choice) : source;
        var artwork = new DrawingGroup();
        double sourceSize = size;
        using (var dc = artwork.Open())
        {
            if (symbol is DragKeySymbol.RightClick or DragKeySymbol.DoubleClick or DragKeySymbol.LeftDrag
                or DragKeySymbol.MiddleDrag or DragKeySymbol.RightDrag)
                DrawMouse(dc, symbol, compact, size, white, porcelain, baseColor,
                    Line(edge, dark ? 0.6 : 1.04), ActionInk(ClickInk), ActionInk(DragInk));
            else
            {
                sourceSize = CompactCanvasSize;
                DrawControl(dc, symbol, dark, paused, ringOnly, white, porcelain, baseColor, edge, ActionInk(AutoClickInk), ActionInk(AccentShadow), inactive);
            }
        }
        // Keep the visual weight consistent in the 20 and 22 DIP button grids.
        var bounds = artwork.Bounds;
        double span = Math.Max(bounds.Width, bounds.Height);
        double target = Math.Clamp(span / sourceSize, 0.81, 0.85) * size;
        double scale = target / span;
        var center = size / 2;
        artwork.Transform = new MatrixTransform(scale, 0, 0, scale,
            center - (bounds.Left + bounds.Width / 2) * scale, center - (bounds.Top + bounds.Height / 2) * scale);
        if (paused) artwork.Opacity = dark ? 0.46 : 0.52;
        return FreezeImage(artwork, size);
    }

    static void DrawControl(DrawingContext dc, DragKeySymbol symbol, bool dark, bool paused, bool ringOnly,
        Brush white, Brush porcelain, Brush side, Brush edge, Brush accent, Brush accentSide, Brush inactive)
    {
        double stroke = dark ? 0.56 : 0.95;
        Brush ink = PorcelainInk;
        Brush red = paused ? inactive : Solid(dark ? 0xFF877D : 0xB43840);
        Brush redSide = paused ? side : Solid(dark ? 0xAC4148 : 0x79222C);

        void Tile(Rect rect, double radius, double depth, Brush fill = null, Brush lip = null)
        {
            dc.DrawRoundedRectangle(lip ?? side, null, rect, radius, radius);
            var face = new Rect(rect.X, rect.Y, rect.Width, rect.Height - depth);
            dc.DrawRoundedRectangle(fill ?? porcelain, null, face, radius, radius);
            if (fill == null) dc.DrawRoundedRectangle(null, Line(edge, stroke), rect, radius, radius);
        }

        void RaisedLine(string path, Brush face, Brush lip, double width, double depth)
        {
            var geometry = Geometry.Parse(path);
            dc.PushTransform(new TranslateTransform(0, depth));
            dc.DrawGeometry(null, Line(lip, width), geometry);
            dc.Pop();
            dc.DrawGeometry(null, Line(face, width), geometry);
        }

        switch (symbol)
        {
            case DragKeySymbol.AutoClick:
            {
                var cursor = PointerGeometry(10.3, 8.65, 0.85, -8);
                dc.PushClip(CutoutAround(cursor, 1.12, 20));
                RaisedLine("M7.94,14.03 A5.6,5.6 0 1 1 14.78,9.76", accent, accentSide, 2.02, 0.68);
                dc.Pop();
                dc.PushTransform(new TranslateTransform(0, 0.65));
                dc.DrawGeometry(side, Line(Solid(dark ? 0x58687C : 0x35445A), 0.9), cursor);
                dc.Pop();
                dc.DrawGeometry(porcelain, Line(edge, dark ? 0.49 : 0.9), cursor);
                break;
            }
            case DragKeySymbol.AutoClickPaused:
                dc.DrawEllipse(side, Line(edge, stroke), new Point(10, 10.5), 7.4, 7.45);
                dc.DrawEllipse(white, Line(accent, 1.65), new Point(10, 9.62), 7.29, 7.17);
                if (!ringOnly)
                    DrawPauseBars(dc, new Rect(0, 0, 20, 20), new Rect(0, 0, 20, 20), ink);
                break;
            case DragKeySymbol.Keyboard:
            {
                Tile(new Rect(1.05, 3.04, 17.9, 13.92), 2.77, 1.67);
                void Key(double x, double y, double w, double h)
                {
                    dc.DrawRoundedRectangle(Brushes.White, null, new Rect(x, y + 0.32, w, h), 0.37, 0.37);
                    SnapRect(dc, ink, null, new Rect(x, y, w, h), 0.37);
                }
                for (int row = 0; row < 2; row++)
                    for (int i = 0; i < 4 - row; i++)
                        Key(3.21 + row * 1.88 + 3.76 * i, 5.23 + row * 3.13, 2.30, 1.83);
                Key(5.36, 11.52, 9.28, 1.60);
                break;
            }
            case DragKeySymbol.WindowHeader:
            case DragKeySymbol.WindowHeaderHidden:
            {
                bool hidden = symbol == DragKeySymbol.WindowHeaderHidden;
                var slash = Geometry.Parse("M6.7,9.85 L13.35,3.08");
                if (hidden) dc.PushClip(CutoutAround(slash, 1.05, 20));
                Tile(new Rect(2.07, 3.23, 15.86, 13.75), 2.37, 1.87);
                if (hidden)
                {
                    dc.DrawGeometry(null, Line(ink, 1), Geometry.Parse("M3.3,8.05 H5.2 M8.7,8.05 H10.6 M13.7,8.05 H15.6"));
                    dc.Pop();
                    dc.DrawGeometry(null, Line(red, 1.88), slash);
                }
                else
                {
                    dc.DrawLine(Line(ink, 1.05), new Point(2.55, 8.05), new Point(17.45, 8.05));
                    dc.DrawEllipse(ink, null, new Point(15.15, 5.82), 0.95, 0.95);
                }
                break;
            }
            case DragKeySymbol.KeyboardToTop:
            case DragKeySymbol.KeyboardToBottom:
            {
                bool top = symbol == DragKeySymbol.KeyboardToTop;
                Tile(new Rect(2.12, top ? 1.49 : 14.48, 15.76, 4.03), 1.5, 1.08);
                // Rotate only the face. Both arrows are lit from above.
                var arrow = Geometry.Parse("M9.08,7.47 Q10,6.53 10.92,7.47 L15.33,11.77 " +
                    "C16.54,13.06 14.76,14.95 13.42,13.83 L11.54,12.02 V16.17 Q11.54,17.33 10.4,17.33 " +
                    "H9.6 Q8.46,17.33 8.46,16.17 V12.02 L6.58,13.83 C5.24,14.95 3.46,13.06 4.67,11.77 Z").Clone();
                if (!top) arrow.Transform = new RotateTransform(180, 10, 9.5);
                var shell = arrow;
                for (int i = 1; i <= 5; i++)
                {
                    var offset = arrow.Clone();
                    offset.Transform = new TransformGroup { Children = { arrow.Transform, new TranslateTransform(0, 1.07 * i / 5) } };
                    shell = Geometry.Combine(shell, offset, GeometryCombineMode.Union, null, 0.012, ToleranceType.Absolute);
                }
                dc.DrawGeometry(side, Line(edge, dark ? 0.43 : 0.98), shell);
                dc.DrawGeometry(porcelain, null, arrow);
                break;
            }
            case DragKeySymbol.Undock:
            {
                var front = new Rect(6.51, 9.09, 12.12, 8.05);
                double gap = dark ? 1.1 : 1.35;
                var cutout = new RectangleGeometry(Rect.Inflate(front, gap, gap), 2.02 + gap, 2.02 + gap);
                dc.PushClip(new CombinedGeometry(GeometryCombineMode.Exclude,
                    new RectangleGeometry(new Rect(0, 0, 20, 20)), cutout));
                Tile(new Rect(1.37, 2.78, 13.75, 10.8), 2.4, 1.63);
                dc.Pop();
                Tile(front, 2.02, 1.4, accent, accentSide);
                for (int i = 0; i < 3; i++)
                    dc.DrawEllipse(dark ? ink : white, null, new Point(9.43 + i * 3.14, 12.46), 0.92, 0.92);
                break;
            }
            case DragKeySymbol.Power:
                RaisedLine("M6.12,5.07 A6.32,6.32 0 1 0 13.88,5.07", red, redSide, 2.14, 0.91);
                RaisedLine("M10,2.1 V9.1", red, redSide, 2.36, 0.88);
                break;
        }
    }

    static void DrawMouse(DrawingContext dc, DragKeySymbol symbol, bool compact, double size,
        Brush white, Brush porcelain, Brush side, Pen outline, Brush click, Brush drag)
    {
        void Shell(Geometry body, double split, Brush mark, bool leftButton, Pen rim, Pen divider,
            bool wheel = false, bool behind = false)
        {
            var r = body.Bounds;
            double mid = r.Left + r.Width / 2;
            dc.DrawGeometry(white, null, body);
            dc.PushClip(body);
            if (!behind)
                dc.DrawRectangle(porcelain, null, new Rect(r.Left, split, r.Width, r.Bottom - split));
            if (!wheel)
                dc.DrawRectangle(mark, null, new Rect(leftButton ? r.Left : mid, r.Top, r.Width / 2, split - r.Top));

            double depth = r.Height * 0.13;
            var top = body.Clone();
            top.Transform = new TranslateTransform(0, -depth);
            dc.DrawGeometry(side, null, Geometry.Combine(body, top, GeometryCombineMode.Exclude, null));
            dc.DrawGeometry(null, Line(new SolidColorBrush(Color.FromArgb(95, 255, 255, 255)), 0.42), top);
            var highlight = new LinearGradientBrush(Color.FromArgb(58, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90);
            dc.DrawGeometry(null, Line(highlight, 1.9), body);
            var shade = new LinearGradientBrush(Color.FromArgb(32, 10, 19, 30), Color.FromArgb(0, 9, 13, 16), 90);
            dc.DrawRectangle(shade, null, new Rect(r.Left, split, r.Width, 1.42));
            dc.DrawLine(divider, new Point(r.Left + 0.3, split), new Point(r.Right - 0.3, split));
            double wheelTop = compact ? 3.8 : 4.1;
            dc.DrawLine(divider, new Point(mid, r.Top + 0.3), new Point(mid, wheel ? wheelTop : split));
            dc.Pop();
            dc.DrawGeometry(null, rim, body);
            if (wheel)
            {
                double width = compact ? 3.2 : 3.6;
                dc.DrawRoundedRectangle(mark, Line(PorcelainInk, 0.55),
                    new Rect(mid - width / 2, wheelTop, width, compact ? 5.2 : 6.1), width / 2, width / 2);
            }
        }

        if (symbol == DragKeySymbol.DoubleClick)
        {
            double w = compact ? 8.8 : 9.8, h = compact ? 12.4 : 13.8;
            double dome = compact ? 3.4 : 3.8, radius = compact ? 4.2 : 4.6;
            var back = MouseBody(compact ? 2.4 : 2.6, compact ? 2.4 : 2.6, w, h, dome, radius);
            var front = MouseBody(compact ? 8.8 : 9.6, compact ? 5.2 : 5.6, w, h, dome, radius);
            var rim = Line(outline.Brush, outline.Thickness * 0.93);
            var divider = Line(PorcelainInk, 0.78);
            dc.PushClip(CutoutAround(front, compact ? 1.25 : 1.35, size));
            Shell(back, back.Bounds.Top + h * 0.46, click, true, rim, divider, behind: true);
            dc.Pop();
            Shell(front, front.Bounds.Top + h * 0.46, click, true, rim, divider);
        }
        else
        {
            bool wheel = symbol == DragKeySymbol.MiddleDrag;
            double w = (compact ? 11.4 : 12.6) + (wheel ? 0.4 : 0), h = compact ? 15.2 : 16.8;
            double radius = (compact ? 5.4 : 6) + (wheel ? 0.1 : 0);
            var mouse = MouseBody((size - w) / 2, (size - h) / 2, w, h, compact ? 4.4 : 4.9, radius);
            Shell(mouse, compact ? 9.5 : 10.5, symbol == DragKeySymbol.RightClick ? click : drag,
                symbol == DragKeySymbol.LeftDrag, outline, Line(PorcelainInk, 0.91), wheel);
        }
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
