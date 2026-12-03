using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;

static class DragKeySymbols
{
    public const double Width = 28, Height = 28;
    const double ArtworkSpan = 23;
    static readonly Color ClickAccent = Color.FromRgb(0xBF, 0x7C, 0x2C);
    static readonly Color DragAccent = Color.FromRgb(0x89, 0x3D, 0x54);
    static readonly DrawingImage[] Active = Enum.GetValues<DragKeySymbol>().Select(symbol => Draw(symbol, false)).ToArray();
    static readonly DrawingImage[] Paused = Enum.GetValues<DragKeySymbol>().Select(symbol => Draw(symbol, true)).ToArray();
    static readonly DrawingImage[] Compact = Enum.GetValues<DragKeySymbol>().Select(symbol => Draw(symbol, false, compact: true)).ToArray();
    static readonly DrawingImage[] CompactPaused = Enum.GetValues<DragKeySymbol>().Select(symbol => Draw(symbol, true, compact: true)).ToArray();

    public static DrawingImage Image(DragKeySymbol symbol, bool paused = false, bool compact = false)
        => (compact ? paused ? CompactPaused : Compact : paused ? Paused : Active)[(int)symbol];

    static string PointerPath(double x, double y, double s = 1.0) => string.Create(CultureInfo.InvariantCulture,
        $"M {x:0.##},{y:0.##} L {x:0.##},{y + 13.6 * s:0.##} L {x + 3.5 * s:0.##},{y + 10.3 * s:0.##} L {x + 6.1 * s:0.##},{y + 15.4 * s:0.##} L {x + 8.3 * s:0.##},{y + 14.3 * s:0.##} L {x + 5.7 * s:0.##},{y + 9.2 * s:0.##} L {x + 10.4 * s:0.##},{y + 9.2 * s:0.##} Z");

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
        var accent = Paint(Color.FromRgb(0x2B, 0x57, 0x7C));
        var cardSurface = Paint(Color.FromRgb(0xFD, 0xFC, 0xFA));
        Pen Line(Brush color, double width) => new(color, width)
        {
            StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round
        };
        var outline = Line(ink, compact ? 1.9 : 1.65);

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
                    drawing.DrawEllipse(cardSurface, Line(accent, compact ? 2.15 : 1.85), new Point(19.2, 7.0), 3.75, 3.75);
                    drawing.PushTransform(new RotateTransform(-14, 5.4, 8.1));
                    Path(PointerPath(5.4, 8.1), cardSurface, outline);
                    drawing.Pop();
                    break;

                case DragKeySymbol.AutoClickPaused:
                    drawing.DrawEllipse(cardSurface, outline, new Point(14, 14), 9.8, 9.8);
                    Path("M 11.3,9.8 V 18.2 M 16.7,9.8 V 18.2", stroke: Line(accent, compact ? 3.0 : 2.6));
                    break;

                case DragKeySymbol.RightClick:
                case DragKeySymbol.LeftDrag:
                case DragKeySymbol.RightDrag:
                case DragKeySymbol.MiddleDrag:
                {
                    var mouse = Geometry.Parse("M 6.8,11.2 C 6.8,6.0 9.5,3.2 14,3.2 C 18.5,3.2 21.2,6.0 21.2,11.2 V 16.8 "
                        + "C 21.2,22.0 18.5,24.8 14,24.8 C 9.5,24.8 6.8,22.0 6.8,16.8 Z");
                    var buttonAccent = Paint(symbol == DragKeySymbol.RightClick ? ClickAccent : DragAccent);
                    var divider = Line(ink, compact ? 1.85 : 1.5);
                    drawing.DrawGeometry(cardSurface, null, mouse);
                    if (symbol == DragKeySymbol.MiddleDrag)
                    {
                        Path("M 6.8,11.6 H 11.5 M 16.5,11.6 H 21.2 M 14,3.2 V 5.2", stroke: divider);
                        drawing.DrawRoundedRectangle(buttonAccent, null, new Rect(12.55, 5.9, 2.9, 7.4), 1.45, 1.45);
                    }
                    else
                    {
                        drawing.PushClip(mouse);
                        double buttonX = symbol == DragKeySymbol.LeftDrag ? 6.8 : 14;
                        drawing.DrawRectangle(buttonAccent, null, new Rect(buttonX, 3.2, 7.2, 8.4));
                        drawing.Pop();
                        Path("M 6.8,11.6 H 21.2 M 14,3.2 V 11.6", stroke: divider);
                    }
                    drawing.DrawGeometry(null, outline, mouse);
                    break;
                }

                case DragKeySymbol.DoubleClick:
                {
                    var back = Geometry.Parse(PointerPath(12.6, 4.2, 0.94));
                    var front = Geometry.Parse(PointerPath(7.2, 8.2, 0.96));
                    drawing.PushClip(CutoutAround(front, compact ? 1.5 : 1.35));
                    drawing.DrawGeometry(cardSurface, Line(Paint(ClickAccent), compact ? 1.95 : 1.7), back);
                    drawing.Pop();
                    drawing.DrawGeometry(cardSurface, outline, front);
                    break;
                }

                case DragKeySymbol.Keyboard:
                {
                    drawing.DrawRoundedRectangle(cardSurface, outline, new Rect(2.8, 7.1, 22.4, 13.8), 2.6, 2.6);
                    int columns = compact ? 4 : 6;
                    double pitch = compact ? 4.6 : 3.0;
                    double keyWidth = compact ? 2.8 : 1.85;
                    double firstKeyX = 14 - ((columns - 1) * pitch + keyWidth) / 2;
                    for (int row = 0; row < 2; row++)
                        for (int column = 0; column < columns; column++)
                            drawing.DrawRoundedRectangle(ink, null, new Rect(firstKeyX + column * pitch,
                                9.7 + row * 3.2, keyWidth, 1.9), 0.4, 0.4);
                    drawing.DrawRoundedRectangle(accent, null, new Rect(8.1, 16.4, 11.8, 2.25), 0.65, 0.65);
                    break;
                }

                case DragKeySymbol.WindowHeader:
                case DragKeySymbol.WindowHeaderHidden:
                {
                    var frame = new RectangleGeometry(new Rect(3.6, 6.1, 20.8, 15.8), 2.4, 2.4);
                    bool hidden = symbol == DragKeySymbol.WindowHeaderHidden;
                    var titleBand = hidden ? Paint(Color.FromRgb(0xD5, 0xD0, 0xC8)) : accent;
                    drawing.DrawGeometry(cardSurface, null, frame);
                    drawing.PushClip(frame);
                    drawing.DrawRectangle(titleBand, null, new Rect(3.6, 6.1, 20.8, 5.1));
                    drawing.Pop();
                    Path("M 3.8,11.2 H 24.2", stroke: Line(ink, compact ? 1.75 : 1.45));
                    if (hidden) Path("M 12.4,11.0 L 15.8,7.0", stroke: Line(ink, compact ? 1.8 : 1.55));
                    drawing.DrawGeometry(null, outline, frame);
                    break;
                }

                case DragKeySymbol.KeyboardToTop:
                case DragKeySymbol.KeyboardToBottom:
                {
                    drawing.DrawRoundedRectangle(cardSurface, outline, new Rect(3.6, 6.1, 20.8, 15.8), 2.4, 2.4);
                    double barY = symbol == DragKeySymbol.KeyboardToTop ? 8.1 : 17.6;
                    drawing.DrawRoundedRectangle(accent, null, new Rect(5.7, barY, 16.6, 2.3), 0.65, 0.65);
                    break;
                }

                case DragKeySymbol.Undock:
                {
                    var miniPanel = new RectangleGeometry(new Rect(13.5, 17.0, 11.8, 5.2), 1.25, 1.25);
                    drawing.PushClip(CutoutAround(miniPanel, compact ? 1.65 : 1.4));
                    drawing.DrawRoundedRectangle(cardSurface, outline, new Rect(2.7, 5.0, 16.4, 14.5), 2.0, 2.0);
                    drawing.Pop();
                    Path("M 11.8,10.6 L 15.6,14.4 M 12.9,14.4 H 15.6 V 11.7", stroke: outline);
                    drawing.DrawGeometry(accent, outline, miniPanel);
                    break;
                }

                case DragKeySymbol.Power:
                    Path("M 8.9,8.0 C 6.2,9.7 4.8,12.4 4.8,15.4 C 4.8,20.5 8.9,24.6 14.0,24.6 "
                        + "C 19.1,24.6 23.2,20.5 23.2,15.4 C 23.2,12.4 21.8,9.7 19.1,8.0", stroke: Line(ink, compact ? 2.2 : 1.95));
                    Path("M 14.0,4.0 V 14.2", stroke: Line(accent, compact ? 2.45 : 2.2));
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
    internal bool UsesCompactArtwork { get; private set; }

    protected override void OnRender(DrawingContext drawing)
    {
        if (Source == null) return;
        var source = PresentationSource.FromVisual(this);
        if (source?.RootVisual is not Visual root || source.CompositionTarget == null)
        {
            base.OnRender(drawing);
            return;
        }

        var local = new Rect(RenderSize);
        var physical = TransformToAncestor(root).TransformBounds(local);
        physical.Transform(source.CompositionTarget.TransformToDevice);
        UsesCompactArtwork = Math.Min(physical.Width, physical.Height) < CompactPixelLimit;
        bool paused = ReferenceEquals(Source, DragKeySymbols.Image(symbol, paused: true));
        var image = DragKeySymbols.Image(symbol, paused, UsesCompactArtwork);
        var guides = new GuidelineSet(new[] { local.Left, local.Right }, new[] { local.Top, local.Bottom });
        drawing.PushGuidelineSet(guides);
        drawing.DrawImage(image, local);
        drawing.Pop();
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        InvalidateVisual();
    }
}
