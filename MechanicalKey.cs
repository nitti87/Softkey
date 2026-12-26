using System;
using System.Windows;
using System.Windows.Media;

// The base stays in the well. Only the smaller upper face travels on press.
// Dimensions are relative to height so Enter and Space keep normal-width side walls.
static class MechanicalKey
{
    internal static bool Active(ThemeOptions options) =>
        options.Finish.Profile == KeyProfile.Mechanical && options.EffectiveDepth3D > 0;

    static double Amount(ThemeOptions options) => options.EffectiveDepth3D / 70.0;

    internal static double Depth(ThemeOptions options, double height, double fallback)
    {
        if (!Active(options)) return fallback;
        // Leave room for secondary legends on small keyboards.
        return Math.Max(fallback, Math.Min(height * .22 * Amount(options), height * .27));
    }

    static double Side(double width, double height, ThemeOptions options) =>
        Math.Min(width * .125, height * .095 * Math.Min(1.15, Amount(options)));

    internal static double Inset(ThemeOptions options, double width, double height) =>
        Active(options) ? Side(width, height, options) : 0;

    static Brush Gradient(bool horizontal, params (double At, uint Argb)[] stops)
    {
        var b = new LinearGradientBrush { StartPoint = new Point(), EndPoint = horizontal ? new Point(1, 0) : new Point(0, 1) };
        foreach (var (at, c) in stops)
            b.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(c >> 24), (byte)(c >> 16), (byte)(c >> 8), (byte)c), at));
        b.Freeze();
        return b;
    }

    static readonly Brush Front = Gradient(false,
        (0, 0x45FFFFFF), (.58, 0x0FFFFFFF), (.74, 0x2BFFFFFF), (.82, 0x15FFFFFF),
        (.94, 0x16000000), (1, 0x6B000000));
    static readonly Brush Falloff = Gradient(true, (0, 0x34000000), (.14, 0x0CFFFFFF),
        (.42, 0x1BFFFFFF), (.78, 0x02000000), (1, 0x55000000));
    static readonly Brush Bounce = Gradient(false, (.68, 0x00FFFFFF), (.82, 0x10FFFFFF),
        (.92, 0x12FFFFFF), (1, 0x00FFFFFF));
    static readonly Brush Left = Gradient(true, (0, 0x38000000), (.32, 0x32FFFFFF), (1, 0x85FFFFFF));
    static readonly Brush Right = Gradient(true, (0, 0x45FFFFFF), (.7, 0x08000000), (1, 0x54000000));
    static readonly Brush Slope = Gradient(false, (0, 0xABFFFFFF), (.28, 0x46FFFFFF), (.75, 0x0CFFFFFF), (1, 0x52000000));
    static readonly Brush Lip = Gradient(false, (0, 0xDEFFFFFF), (.055, 0x50FFFFFF), (.16, 0x00FFFFFF), (1, 0x00FFFFFF));
    static readonly Brush Reflection = MakeReflection();
    static readonly Brush ReflectionLeft = MakeReflectionLeft();
    static readonly Brush LeftLightBias = Gradient(true, (0, 0x26FFFFFF), (.35, 0x00FFFFFF), (.75, 0x00000000), (1, 0x38000000));

    static Brush MakeReflection()
    {
        var spot = new RadialGradientBrush(Color.FromArgb(105, 255, 255, 255), Color.FromArgb(0, 255, 255, 255))
        {
            Center = new Point(.22, .08), GradientOrigin = new Point(.22, .08), RadiusX = .72, RadiusY = .85
        };
        spot.Freeze();
        return spot;
    }

    static Brush MakeReflectionLeft()
    {
        var spot = new RadialGradientBrush(Color.FromArgb(145, 255, 255, 255), Color.FromArgb(0, 255, 255, 255))
        {
            Center = new Point(.14, .08), GradientOrigin = new Point(.14, .08), RadiusX = .72, RadiusY = .85
        };
        spot.Freeze();
        return spot;
    }
    static readonly Brush Dish = Gradient(false, (0, 0x18000000), (.40, 0x0A000000), (.80, 0x00FFFFFF), (1, 0x26FFFFFF));
    static readonly Brush Diffuse = Gradient(false, (0, 0x12FFFFFF), (.42, 0x15FFFFFF), (.92, 0x1BFFFFFF), (1, 0x25FFFFFF));
    static readonly Brush Rim = Gradient(false, (0, 0xE0FFFFFF), (.35, 0x80FFFFFF), (.88, 0x12FFFFFF), (1, 0x59000000));
    static readonly Brush Contact = Gradient(false, (0, 0x00000000), (.94, 0x00000000), (1, 0x99000000));

    static StreamGeometry Shell(double w, double h, double cut, double corner)
    {
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            // Round both ends of each chamfer while keeping a short sloped section.
            double r = Math.Min(cut * .55, corner);
            ctx.BeginFigure(new Point(cut + r, 0), true, true);
            ctx.LineTo(new Point(w - cut - r, 0), true, false);
            ctx.QuadraticBezierTo(new Point(w - cut, 0), new Point(w - cut + r * .6, r * .6), true, false);
            ctx.LineTo(new Point(w - r * .6, cut - r * .6), true, false);
            ctx.QuadraticBezierTo(new Point(w, cut), new Point(w, cut + r), true, false);
            ctx.LineTo(new Point(w, h - corner), true, false);
            ctx.QuadraticBezierTo(new Point(w, h), new Point(w - corner, h), true, false);
            ctx.LineTo(new Point(corner, h), true, false);
            ctx.QuadraticBezierTo(new Point(0, h), new Point(0, h - corner), true, false);
            ctx.LineTo(new Point(0, cut + r), true, false);
            ctx.QuadraticBezierTo(new Point(0, cut), new Point(r * .6, cut - r * .6), true, false);
            ctx.LineTo(new Point(cut - r * .6, r * .6), true, false);
            ctx.QuadraticBezierTo(new Point(cut, 0), new Point(cut + r, 0), true, false);
        }
        geometry.Freeze();
        return geometry;
    }

    static StreamGeometry Flank(double x, double inside, double cut, double top, double bottom, double h)
    {
        var shape = new StreamGeometry();
        using (var ctx = shape.Open())
        {
            ctx.BeginFigure(new Point(x, cut), true, true);
            ctx.LineTo(new Point(inside, top), true, false);
            ctx.LineTo(new Point(inside, bottom - cut), true, false);
            ctx.QuadraticBezierTo(new Point(inside, bottom), new Point(x, h), true, false);
        }
        shape.Freeze();
        return shape;
    }

    internal static void Draw(DrawingContext dc, Rect rect, ThemeOptions options, bool wall, Brush fill, Brush outline, bool emphasizedOutline = false)
    {
        if (rect.Width < 2 || rect.Height < 2 || fill == null) return;
        var (gloss, shadow, rounding, dish) = options.Finish.Values;
        double w = rect.Width, h = rect.Height;
        double strength = Math.Min(1, Amount(options));
        // Keep the light source and bevel identical across colours. Scale the
        // reflections continuously so a hover colour cannot switch materials.
        var color = fill is SolidColorBrush solid ? solid.Color : Colors.Gray;
        double luma = .2126 * color.R + .7152 * color.G + .0722 * color.B;
        double light = Math.Clamp((luma - 32) / 160, 0, 1);
        double lift = Math.Clamp((95 - luma) / 45, 0, 1);
        double round = .035 + .00175 * rounding;
        dc.PushTransform(new TranslateTransform(rect.X, rect.Y));
        if (wall)
        {
            double side = Side(w, h, options);
            double cut = Math.Min(side, h * .09);
            double corner = Math.Min(w * .15, h * round * .74);
            var shape = Shell(w, h, cut, corner);
            dc.DrawGeometry(fill, null, shape);
            dc.PushOpacity(strength * shadow / 100);
            dc.PushOpacity(.35 + .65 * light);
            dc.DrawGeometry(Front, null, shape);
            dc.DrawGeometry(Falloff, null, shape);
            dc.Pop();
            // Reflected light separates the lower wall from the keyboard well.
            if (lift > 0)
            {
                dc.PushOpacity(lift);
                dc.DrawGeometry(Bounce, null, shape);
                dc.Pop();
            }
            double bottom = h - Depth(options, h, 0) - h * round * .40;
            var left = Flank(0, side * 1.45, cut, 0, bottom, h);
            var right = Flank(w, w - side * 1.45, cut, 0, bottom, h);
            dc.PushClip(shape);
            dc.PushOpacity(.58 + .42 * light);
            dc.DrawGeometry(Left, null, left);
            dc.DrawGeometry(Right, null, right);
            dc.DrawGeometry(Slope, null, left);
            dc.DrawGeometry(Slope, null, right);
            dc.Pop();
            dc.Pop();
            dc.DrawGeometry(Contact, null, shape);
            dc.Pop();
            dc.PushOpacity(strength * (.34 + .32 * light + gloss / 300.0));
            dc.DrawGeometry(Lip, null, shape);
            dc.Pop();
            if (options.Details.LeftLight)
            {
                dc.PushOpacity(strength);
                dc.DrawGeometry(LeftLightBias, null, shape);
                dc.Pop();
            }
        }
        else
        {
            double fullHeight = h / (1 - Math.Min(.27, .22 * Amount(options)));
            double inset = Side(w, fullHeight, options);
            double top = fullHeight * .038 * strength;
            double radius = Math.Min(w * .22, fullHeight * round * 1.12);
            var cap = new Rect(inset, top, w - 2 * inset, h - top);
            dc.DrawRoundedRectangle(fill, null, cap, radius, radius);
            if (options.EffectiveMatteTexture)
            {
                dc.PushOpacity(0.15);
                dc.DrawRoundedRectangle(KeyCapBorder.MatteGrain, null, cap, radius, radius);
                dc.Pop();
            }
            // Lift graphite faces off the dark front wall without washing out
            // the accent colours or changing the ivory reference key.
            if (lift > 0)
            {
                dc.PushOpacity(strength * lift);
                dc.DrawRoundedRectangle(Diffuse, null, cap, radius, radius);
                dc.Pop();
            }
            dc.PushOpacity(strength * dish / 100 * (.45 + .55 * light));
            dc.DrawRoundedRectangle(Dish, null, cap, radius, radius);
            dc.Pop();
            dc.PushOpacity(strength * gloss / 100);
            dc.DrawRoundedRectangle(Lip, null, cap, radius, radius);
            dc.DrawRoundedRectangle(options.Details.LeftLight ? ReflectionLeft : Reflection, null, cap, radius, radius);
            dc.Pop();
            if (options.Details.LeftLight)
            {
                dc.PushOpacity(strength);
                dc.DrawRoundedRectangle(LeftLightBias, null, cap, radius, radius);
                dc.Pop();
            }
            double stroke = Math.Clamp(fullHeight * .023, .65, 2.4);
            dc.PushOpacity(strength * (.48 + gloss / 200.0));
            dc.DrawRoundedRectangle(null, new Pen(Rim, stroke), cap, radius, radius);
            dc.Pop();
            if (outline != null && (emphasizedOutline || options.Contrast == KeyContrast.Strong))
            {
                double penWidth = emphasizedOutline ? 1.5 : 1.0;
                var strokeRect = new Rect(cap.X + penWidth * 0.5, cap.Y + penWidth * 0.5,
                    Math.Max(0, cap.Width - penWidth), Math.Max(0, cap.Height - penWidth));
                double strokeRadius = Math.Max(0, radius - penWidth * 0.5);
                dc.DrawRoundedRectangle(null, new Pen(outline, penWidth), strokeRect, strokeRadius, strokeRadius);
            }
        }
        dc.Pop();
    }
}
