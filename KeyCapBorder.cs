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

    internal static double Radius(ThemeOptions value, double baseline) =>
        baseline * (0.25 + value.Finish.Values.Rounding / 80.0);

    internal static double Sheen(ThemeOptions value) =>
        value.Finish.Profile == KeyProfile.Standard && value.Finish.Gloss == null
            ? Key3DMetrics.For(value).SheenOpacity : 0;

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
    static readonly Brush Glint = MakeGlint();

    static Brush MakeGlint()
    {
        var spot = new RadialGradientBrush(Color.FromArgb(225, 255, 255, 255), Color.FromArgb(0, 255, 255, 255));
        spot.Freeze();
        return spot;
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (MechanicalKey.Active(options))
        {
            MechanicalKey.Draw(dc, new Rect(RenderSize), options, wall, Background, BorderBrush);
            return;
        }
        base.OnRender(dc);
        Paint(dc, new Rect(RenderSize), CornerRadius.TopLeft, options, wall);
    }

    internal static void Paint(DrawingContext dc, Rect rect, double radius, ThemeOptions options, bool wall)
    {
        if (options.Finish == default || rect.Width < 4 || rect.Height < 4) return;
        var (gloss, shadow, _, dish) = options.Finish.Values;
        if (options.Finish.Profile == KeyProfile.Standard && options.Finish.Gloss == null) gloss = 0;
        double strength = Key3DMetrics.For(options).SheenOpacity;
        if (strength == 0) return;
        void Layer(Brush brush, double alpha)
        {
            if (alpha <= 0) return;
            dc.PushOpacity(strength * alpha);
            dc.DrawRoundedRectangle(brush, null, rect, radius, radius);
            dc.Pop();
        }

        if (wall)
        {
            Layer(LowerEdge, shadow / 100.0);
            Layer(Bevel, shadow / 135.0);
            return;
        }
        rect.Inflate(-0.65, -0.65);
        radius = Math.Max(0, radius - 0.65);
        bool ceramic = options.Finish.Profile == KeyProfile.Porcelain;
        Layer(Rolled, shadow / (ceramic ? 100.0 : 155.0));
        Layer(Bevel, shadow / (ceramic ? 160.0 : 100.0));
        Layer(Dish, dish / 100.0);
        Layer(Gloss, gloss / 100.0);
        if (gloss > 0 && rect.Width > 12 && rect.Height > 8)
        {
            double inset = Math.Min(radius, rect.Width * 0.3);
            double span = rect.Width - 2 * inset;
            dc.PushOpacity(strength * gloss / 100.0);
            dc.DrawEllipse(Glint, null, new Point(rect.Left + inset + span * 0.4, rect.Top + 1.6), span * 0.4, 1.5);
            dc.Pop();
        }
    }
}
