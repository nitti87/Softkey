using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;

static class DragKeySymbols
{
    public const double Width = 28, Height = 28;
    const double ArtworkSpan = 23;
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
        var accentSoft = Paint(Color.FromRgb(0xD6, 0xE3, 0xEE));
        var accentMid = Paint(Color.FromRgb(0x5B, 0x84, 0xA6));
        var keyInk = Paint(Color.FromRgb(0x3D, 0x3A, 0x35));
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
                {
                    var pointer = Geometry.Parse(PointerPath(10.2, 9.2, 0.96));
                    drawing.PushClip(CutoutAround(pointer, compact ? 1.25 : 1.1));
                    drawing.DrawEllipse(cardSurface, Line(accent, compact ? 2.05 : 1.75), new Point(10.2, 9.2), 5.6, 5.6);
                    drawing.DrawEllipse(accent, null, new Point(10.2, 9.2), 1.6, 1.6);
                    drawing.Pop();
                    drawing.DrawGeometry(cardSurface, Line(ink, compact ? 1.85 : 1.6), pointer);
                    break;
                }

                case DragKeySymbol.AutoClickPaused:
                    drawing.DrawEllipse(accentSoft, Line(ink, compact ? 2.0 : 1.7), new Point(14, 14), 9.8, 9.8);
                    Path("M 11.3,9.8 V 18.2 M 16.7,9.8 V 18.2", stroke: Line(accent, compact ? 3.0 : 2.6));
                    break;

                case DragKeySymbol.RightClick:
                {
                    const string body = "M 6.8,11.2 C 6.8,6.0 9.5,3.2 14,3.2 C 18.5,3.2 21.2,6.0 21.2,11.2 V 16.8 "
                        + "C 21.2,22.0 18.5,24.8 14,24.8 C 9.5,24.8 6.8,22.0 6.8,16.8 Z";
                    Path(body, cardSurface);
                    Path("M 14,3.2 C 18.5,3.2 21.2,6.0 21.2,11.2 V 12.6 H 14 Z", accent);
                    Path("M 6.8,12.6 H 21.2 M 14,3.2 V 12.6", stroke: Line(ink, compact ? 1.85 : 1.5));
                    Path(body, stroke: outline);
                    break;
                }

                case DragKeySymbol.DoubleClick:
                {
                    var back = Geometry.Parse(PointerPath(12.6, 4.2, 0.94));
                    var front = Geometry.Parse(PointerPath(7.2, 8.2, 0.96));
                    drawing.PushClip(CutoutAround(front, compact ? 1.5 : 1.35));
                    drawing.DrawGeometry(accentSoft, Line(accent, compact ? 1.85 : 1.6), back);
                    drawing.Pop();
                    drawing.DrawGeometry(cardSurface, Line(ink, compact ? 1.85 : 1.65), front);
                    break;
                }

                case DragKeySymbol.LeftDrag:
                {
                    const string hand =
                        "M 8.2,13.6 V 9.5 C 8.2,8.4 9.0,7.6 10.0,7.6 C 11.0,7.6 11.8,8.4 11.8,9.5 "
                        + "V 8.2 C 11.8,7.1 12.6,6.3 13.6,6.3 C 14.6,6.3 15.4,7.1 15.4,8.2 "
                        + "V 8.6 C 15.4,7.5 16.2,6.7 17.2,6.7 C 18.2,6.7 19.0,7.5 19.0,8.6 "
                        + "V 9.8 C 19.0,8.8 19.8,8.0 20.7,8.0 C 21.6,8.0 22.4,8.8 22.4,9.9 "
                        + "V 16.2 C 22.4,20.5 19.3,23.6 14.8,23.6 C 11.0,23.6 8.4,21.5 7.1,18.2 "
                        + "L 5.7,14.8 C 5.3,13.7 5.8,12.5 6.9,12.2 C 7.6,12.0 8.0,12.5 8.2,13.6 Z";
                    Path(hand, cardSurface);
                    Path("M 7.6,17.2 Q 14.8,19.2 22.1,16.6 C 21.8,20.6 18.9,23.4 14.8,23.4 C 11.2,23.4 8.7,21.4 7.6,17.2 Z", accentSoft);
                    Path(hand, stroke: Line(ink, compact ? 1.85 : 1.6));
                    Path("M 11.8,9.2 V 12.8 M 15.4,8.8 V 12.8 M 19.0,9.6 V 13.0", stroke: Line(ink, compact ? 1.5 : 1.35));
                    break;
                }

                case DragKeySymbol.RightDrag:
                case DragKeySymbol.MiddleDrag:
                {
                    var ghost = Geometry.Parse("M 4.2,12.0 C 4.2,7.5 6.5,5.0 10.4,5.0 C 14.3,5.0 16.6,7.5 16.6,12.0 V 16.8 "
                        + "C 16.6,21.3 14.3,23.8 10.4,23.8 C 6.5,23.8 4.2,21.3 4.2,16.8 Z");
                    var active = Geometry.Parse("M 10.2,10.8 C 10.2,6.1 12.6,3.5 16.7,3.5 C 20.8,3.5 23.2,6.1 23.2,10.8 V 15.8 "
                        + "C 23.2,20.5 20.8,23.1 16.7,23.1 C 12.6,23.1 10.2,20.5 10.2,15.8 Z");
                    drawing.PushClip(CutoutAround(active, compact ? 1.45 : 1.3));
                    drawing.DrawGeometry(accentSoft, Line(accentMid, compact ? 1.55 : 1.35), ghost);
                    drawing.Pop();
                    drawing.DrawGeometry(cardSurface, null, active);
                    if (symbol == DragKeySymbol.RightDrag)
                    {
                        Path("M 16.7,3.5 C 20.8,3.5 23.2,6.1 23.2,10.8 V 12.1 H 16.7 Z", accent);
                        Path("M 10.2,12.1 H 23.2 M 16.7,3.5 V 12.1", stroke: Line(ink, compact ? 1.75 : 1.45));
                    }
                    else
                    {
                        Path("M 10.2,12.1 H 23.2 M 16.7,3.5 V 12.1", stroke: Line(ink, compact ? 1.65 : 1.4));
                        drawing.DrawRoundedRectangle(accent, Line(ink, compact ? 1.35 : 1.15),
                            compact ? new Rect(14.5, 5.0, 4.4, 5.8) : new Rect(14.8, 5.2, 3.8, 5.4), 1.9, 1.9);
                    }
                    drawing.DrawGeometry(null, Line(ink, compact ? 1.85 : 1.6), active);
                    break;
                }

                case DragKeySymbol.Keyboard:
                    drawing.DrawRoundedRectangle(cardSurface, outline, new Rect(2.8, 6.4, 22.4, 15.2), 3.2, 3.2);
                    int columns = compact ? 3 : 4;
                    for (int row = 0; row < 2; row++)
                    for (int column = 0; column < columns; column++)
                        drawing.DrawRoundedRectangle(keyInk, null,
                            new Rect(compact ? 6.2 + column * 6.0 : 5.6 + column * 4.55,
                                9.2 + row * 3.5, compact ? 3.8 : 3.1, compact ? 2.4 : 2.2), 0.7, 0.7);
                    drawing.DrawRoundedRectangle(accent, null, new Rect(8.4, 16.6, 11.2, 2.4), 0.9, 0.9);
                    break;

                case DragKeySymbol.WindowHeader:
                    drawing.DrawRoundedRectangle(accent, Line(ink, compact ? 1.8 : 1.55), new Rect(3.8, 4.8, 20.4, 5.8), 2.4, 2.4);
                    drawing.DrawEllipse(cardSurface, null, new Point(21.0, 7.7), 1.05, 1.05);
                    drawing.DrawRoundedRectangle(cardSurface, outline, new Rect(3.8, 12.6, 20.4, 10.4), 2.6, 2.6);
                    break;

                case DragKeySymbol.KeyboardToTop:
                case DragKeySymbol.KeyboardToBottom:
                {
                    drawing.DrawRoundedRectangle(cardSurface, outline, new Rect(2.8, 4.0, 22.4, 16.2), 2.8, 2.8);
                    Path("M 14.0,20.4 V 23.8 M 9.8,24.0 H 18.2", stroke: Line(ink, compact ? 1.9 : 1.65));
                    double barY = symbol == DragKeySymbol.KeyboardToTop ? 6.1 : 13.5;
                    drawing.DrawRoundedRectangle(accent, null, new Rect(5.1, barY, 17.8, 4.6), 1.4, 1.4);
                    int keys = compact ? 2 : 3;
                    for (int col = 0; col < keys; col++)
                        drawing.DrawRoundedRectangle(cardSurface, null,
                            new Rect(compact ? 8.2 + col * 6.8 : 7.4 + col * 4.9, barY + 1.65,
                                compact ? 4.8 : 3.4, compact ? 1.35 : 1.25), 0.45, 0.45);
                    break;
                }

                case DragKeySymbol.Undock:
                {
                    var miniPanel = new RectangleGeometry(new Rect(11.4, 4.8, 13.4, 6.4), 2.1, 2.1);
                    drawing.PushClip(CutoutAround(miniPanel, compact ? 1.7 : 1.5));
                    drawing.DrawRoundedRectangle(cardSurface, Line(ink, compact ? 1.8 : 1.55), new Rect(3.4, 9.2, 16.8, 14.0), 2.8, 2.8);
                    drawing.Pop();
                    drawing.DrawGeometry(accent, Line(ink, compact ? 1.75 : 1.5), miniPanel);
                    drawing.DrawEllipse(cardSurface, null, new Point(14.4, 8.0), 0.95, 0.95);
                    drawing.DrawEllipse(accentSoft, null, new Point(18.1, 8.0), 0.95, 0.95);
                    drawing.DrawEllipse(accentSoft, null, new Point(21.8, 8.0), 0.95, 0.95);
                    break;
                }

                case DragKeySymbol.Power:
                    Path("M 8.9,8.0 C 6.2,9.7 4.8,12.4 4.8,15.4 C 4.8,20.5 8.9,24.6 14.0,24.6 "
                        + "C 19.1,24.6 23.2,20.5 23.2,15.4 C 23.2,12.4 21.8,9.7 19.1,8.0", stroke: Line(ink, compact ? 2.2 : 1.95));
                    Path("M 14.0,4.0 V 14.2", stroke: Line(accent, compact ? 2.45 : 2.2));
                    break;
            }
        }
        if (compact)
        {
            artwork.GuidelineSet = symbol switch
            {
                DragKeySymbol.RightClick => new GuidelineSet(new[] { 13.0, 15.0 }, new[] { 11.6, 13.6 }),
                DragKeySymbol.WindowHeader => new GuidelineSet(Array.Empty<double>(), new[] { 10.6, 12.6 }),
                _ => null
            };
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
