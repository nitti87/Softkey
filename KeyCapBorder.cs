using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

// Paint within the existing key, below its legend. The layer travels with the cap,
// never with the button's hit area. All sizes and palettes share frozen brushes.
sealed class KeyCapBorder : Border
{
    ThemeOptions options;
    bool wall;
    bool emphasizedOutline;
    readonly double baseline = 7;

    public KeyCapBorder() { }

    internal KeyCapBorder(ThemeOptions options, bool wall, double baseline)
    {
        this.baseline = baseline;
        SetFinish(options, wall);
    }

    internal void SetFinish(ThemeOptions value, bool isWall)
    {
        if (options == value && wall == isWall && CornerRadius.TopLeft == Radius(value, baseline)) return;
        options = value;
        wall = isWall;
        CornerRadius = new CornerRadius(Radius(value, baseline));
        InvalidateVisual();
    }

    internal void SetEmphasizedOutline(bool value)
    {
        if (emphasizedOutline == value) return;
        emphasizedOutline = value;
        InvalidateVisual();
    }

    internal static double Radius(ThemeOptions value, double baseline) =>
        baseline * (0.25 + value.Finish.Values.Rounding / 80.0);

    // Render all gloss uniformly through Paint() so Standard has no jump at 20%.
    internal static double Sheen(ThemeOptions value) => 0;

    static Brush Ramp(bool horizontal, params (double Offset, byte White, byte Alpha)[] stops)
    {
        var brush = new LinearGradientBrush { StartPoint = new Point(), EndPoint = horizontal ? new Point(1, 0) : new Point(0, 1) };
        foreach (var (position, tone, alpha) in stops)
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(alpha, tone, tone, tone), position));
        brush.Freeze();
        return brush;
    }

    static readonly Brush Gloss = Ramp(false, (0,255,158), (0.07,255,92), (0.22,255,8), (0.48,255,0), (1,255,0));
    static readonly Brush Dish = Ramp(false, (0,0,0), (0.14,0,26), (0.53,0,6), (0.84,255,16), (0.94,255,36), (1,255,0));
    static readonly Brush LowerEdge = Ramp(false, (0,0,0), (0.72,0,0), (0.92,0,76), (1,0,145));
    static readonly Brush Bevel = Ramp(true, (0,255,96), (0.055,255,0), (0.91,0,0), (1,0,70));
    static readonly Brush Rolled = Ramp(false, (0,255,48), (0.24,255,0), (0.72,0,0), (0.94,0,36), (1,0,76));
    static readonly Brush GlossLeft = MakeDiagonalRamp(new Point(0, 0), new Point(0.85, 0.7), (0,255,168), (0.18,255,70), (0.52,255,0), (1,0,28));
    static readonly Brush BevelLeft = Ramp(true, (0,255,135), (0.14,255,0), (0.78,0,0), (1,0,115));
    static readonly Brush DishLeft = MakeDiagonalRamp(new Point(0, 0.15), new Point(1, 0.65), (0,255,42), (0.26,0,24), (0.62,0,12), (1,0,62));
    static readonly Brush Glint = MakeGlint();
    internal static readonly Brush MatteGrain = MakeMatteGrain();

    static Brush MakeDiagonalRamp(Point start, Point end, params (double Offset, byte White, byte Alpha)[] stops)
    {
        var brush = new LinearGradientBrush { StartPoint = start, EndPoint = end };
        foreach (var (position, tone, alpha) in stops)
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(alpha, tone, tone, tone), position));
        brush.Freeze();
        return brush;
    }

    static Brush MakeGlint()
    {
        var spot = new RadialGradientBrush(Color.FromArgb(225, 255, 255, 255), Color.FromArgb(0, 255, 255, 255));
        spot.Freeze();
        return spot;
    }

    // Deterministic micro-grain pattern for Matte PBT keycaps.
    static Brush MakeMatteGrain()
    {
        var group = new DrawingGroup();
        using (var dc = group.Open())
        {
            var light = new SolidColorBrush(Color.FromArgb(46, 255, 255, 255));
            var dark = new SolidColorBrush(Color.FromArgb(42, 0, 0, 0));
            light.Freeze();
            dark.Freeze();
            (int X, int Y, bool Light)[] specks =
            [
                (1, 2, true), (5, 0, false), (9, 3, true), (3, 5, false), (7, 6, true),
                (11, 5, false), (2, 9, true), (6, 10, false), (10, 9, true), (0, 11, false)
            ];
            foreach (var (x, y, isLight) in specks)
                dc.DrawRectangle(isLight ? light : dark, null, new Rect(x, y, 1, 1));
        }
        var brush = new DrawingBrush(group)
        {
            TileMode = TileMode.Tile,
            Viewport = new Rect(0, 0, 12, 12),
            ViewportUnits = BrushMappingMode.Absolute,
            Stretch = Stretch.None
        };
        brush.Freeze();
        return brush;
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (MechanicalKey.Active(options))
        {
            MechanicalKey.Draw(dc, new Rect(RenderSize), options, wall, Background, BorderBrush, !wall && emphasizedOutline);
            return;
        }
        base.OnRender(dc);
        Paint(dc, new Rect(RenderSize), CornerRadius.TopLeft, options, wall);
        if (!wall && emphasizedOutline && BorderBrush != null)
        {
            var r = new Rect(RenderSize);
            if (r.Width > 3 && r.Height > 3)
            {
                r.Inflate(-0.75, -0.75);
                double radius = Math.Max(0, CornerRadius.TopLeft - 0.75);
                dc.DrawRoundedRectangle(null, new Pen(BorderBrush, 1.5), r, radius, radius);
            }
        }
    }

    internal static void Paint(DrawingContext dc, Rect rect, double radius, ThemeOptions options, bool wall)
    {
        if (rect.Width < 4 || rect.Height < 4) return;
        var (gloss, shadow, _, dish) = options.Finish.Values;
        double strength = Key3DMetrics.For(options).SheenOpacity;
        bool leftLight = options.Details.LeftLight;
        void Layer(Brush brush, double alpha)
        {
            if (alpha <= 0) return;
            dc.PushOpacity(alpha);
            dc.DrawRoundedRectangle(brush, null, rect, radius, radius);
            dc.Pop();
        }

        if (wall)
        {
            if (strength == 0) return;
            Layer(LowerEdge, strength * shadow / 100.0);
            Layer(leftLight ? BevelLeft : Bevel, strength * shadow / (leftLight ? 110.0 : 135.0));
            return;
        }
        rect.Inflate(-0.65, -0.65);
        radius = Math.Max(0, radius - 0.65);
        if (options.EffectiveMatteTexture)
            Layer(MatteGrain, 0.24);
        if (strength == 0) return;
        bool ceramic = options.Finish.Profile == KeyProfile.Porcelain;
        Layer(Rolled, strength * shadow / (ceramic ? 100.0 : 155.0));
        Layer(leftLight ? BevelLeft : Bevel, strength * shadow / (ceramic ? 160.0 : 100.0));
        Layer(leftLight ? DishLeft : Dish, strength * dish / 100.0);
        Layer(leftLight ? GlossLeft : Gloss, strength * gloss / 100.0);
        if (gloss > 0 && rect.Width > 12 && rect.Height > 8)
        {
            double inset = Math.Min(radius, rect.Width * 0.3);
            double span = rect.Width - 2 * inset;
            double glintX = rect.Left + inset + span * (leftLight ? 0.25 : 0.4);
            dc.PushOpacity(strength * gloss / 100.0);
            dc.DrawEllipse(Glint, null, new Point(glintX, rect.Top + 1.6), span * 0.4, 1.5);
            dc.Pop();
        }
    }
}
