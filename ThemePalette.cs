using System;
using System.Windows.Media;
using Microsoft.Win32;

readonly record struct ThemeChoice(bool Dark, ThemeOptions Options = default)
{
    internal static ThemeChoice From(Settings settings) => new(settings.DarkTheme, settings.Appearance.Validated());

    internal static ThemeChoice From(SignInThemeSettings theme) =>
        new(theme.Dark, new ThemeOptions(false, theme.Accent, theme.Contrast, theme.Feedback).Validated());

    internal SignInThemeSettings ToSignIn()
    {
        var resolved = Resolve();
        var options = resolved.Options.Validated();
        return new(resolved.Dark, options.Accent, options.Contrast, options.Feedback);
    }

    internal void CopyTo(Settings settings)
    {
        settings.DarkTheme = Dark;
        settings.Appearance = Options;
    }

    // Only the effective palette follows Windows. The saved manual choice remains a fallback.
    internal ThemeChoice Resolve()
    {
        if (!Options.FollowWindows) return this;
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key?.GetValue("AppsUseLightTheme") is int light && light is 0 or 1)
                return this with { Dark = light == 0 };
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.IO.IOException or System.Security.SecurityException) { }
        return this;
    }
}

enum ThemeInk { Neutral, Accent, Secondary, SecondarySurface, IconAccent, IconDetail, Letter, Function, Modifier, KeyEdge, Hover, HoverEdge, Press, PressEdge, EnterHover, EnterPress }

// Only explicitly marked brushes change. Warnings, status dots and drag indicators
// retain their meanings even when a different accent is selected.
static class ThemePalette
{
    internal static string Name(ThemeAccent accent) => accent switch
    {
        ThemeAccent.Lavender => "Lavendel", ThemeAccent.Petrol => "Petrol",
        ThemeAccent.Copper => "Koppar", ThemeAccent.Burgundy => "Vinröd", _ => "Skifferblå"
    };

    // Each selection stores one stable id. Both desktop and sign-in derive the pair
    // from it, including profiles and backups written before paired accents.
    static (int Primary, int Secondary) PairFor(ThemeAccent accent, bool dark) => accent switch
    {
        ThemeAccent.Lavender => (0x8866BB, dark ? 0xCDB0FF : 0x8660AD),
        ThemeAccent.Petrol => (0x147A7D, dark ? 0x66D5CE : 0x268480),
        ThemeAccent.Copper => (0xB66338, dark ? 0xFFC38D : 0xB66C2B),
        ThemeAccent.Burgundy => (0x9E365B, dark ? 0xFFA8CA : 0xB75A80),
        _ => (0x285879, dark ? 0x6BAFE5 : 0x5B87A7)
    };

    internal static Color Resolve(ThemeInk ink, Color original, ThemeChoice theme)
    {
        bool dark = theme.Dark;
        var options = theme.Options;
        Color Pair(int light, int night) => SoftKeyTheme.Rgb(dark ? night : light);
        if (ink == ThemeInk.Neutral) return original;
        var pair = PairFor(options.Accent, dark);
        if (ink == ThemeInk.Secondary) return SoftKeyTheme.Rgb(pair.Secondary);
        // Thin strokes need more saturation than the text ramp gives on dark surfaces.
        // Keep the smaller mouse-button details distinct from the main ring.
        if (ink is ThemeInk.IconAccent or ThemeInk.IconDetail)
        {
            bool detail = ink == ThemeInk.IconDetail;
            return options.Accent switch
            {
                ThemeAccent.Lavender => detail ? Pair(0x79609A, 0xB696E1) : Pair(0x65458B, pair.Secondary),
                ThemeAccent.Petrol => detail ? Pair(0x256F71, 0x4AB3B1) : Pair(0x0C585A, pair.Secondary),
                ThemeAccent.Copper => detail ? Pair(0x76511F, 0xECAF65) : Pair(0x853E1B, pair.Secondary),
                ThemeAccent.Burgundy => detail ? Pair(0x9B4A6A, 0xE28AAE) : Pair(0x812846, pair.Secondary),
                _ => original
            };
        }
        if (ink is ThemeInk.Letter or ThemeInk.Function or ThemeInk.Modifier or ThemeInk.KeyEdge)
            return (options.Contrast, ink) switch
            {
                (KeyContrast.Soft, ThemeInk.KeyEdge) => Pair(0xC4C5C1, 0x343C48),
                (KeyContrast.Soft, ThemeInk.Letter) => Pair(0xF5F4F0, 0x222831),
                (KeyContrast.Soft, _) => Pair(0xEDECE8, 0x1C2129),
                (KeyContrast.Strong, ThemeInk.KeyEdge) => Pair(0x636D77, 0xA1B2C7),
                (KeyContrast.Strong, ThemeInk.Letter) => Pair(0xFFFFFF, 0x303A48),
                (KeyContrast.Strong, _) => Pair(0xE4E6E9, 0x202935),
                _ => original
            };
        bool strong = options.Contrast == KeyContrast.Strong;
        var color = (ink, options.Feedback) switch
        {
            (ThemeInk.EnterHover, KeyFeedback.Subtle) => Pair(0x1C4669, 0x256EA7),
            (ThemeInk.EnterHover, KeyFeedback.Clear) => Pair(0x113653, 0x277AB8),
            (ThemeInk.EnterPress, KeyFeedback.Subtle) => Pair(0x193E5E, 0x1C527F),
            (ThemeInk.EnterPress, KeyFeedback.Clear) => Pair(0x092238, 0x0B304F),
            (ThemeInk.Hover, KeyFeedback.Subtle) => Pair(0xF0F4F6, 0x303844),
            (ThemeInk.Hover, KeyFeedback.Clear) => Pair(0xCEE5F6, 0x394B5E),
            (ThemeInk.Press, KeyFeedback.Subtle) => Pair(0xD6E4ED, 0x324E67),
            (ThemeInk.Press, KeyFeedback.Clear) => Pair(0xA8CBE6, 0x226DA6),
            (ThemeInk.HoverEdge, KeyFeedback.Clear) => Pair(0x285879, 0xBCE6FF),
            (ThemeInk.PressEdge, KeyFeedback.Clear) => Pair(0x133C5C, 0xCAECFF),
            (ThemeInk.HoverEdge or ThemeInk.PressEdge, _) when strong => Pair(0x25445E, 0xC7E4FF),
            (ThemeInk.HoverEdge, KeyFeedback.Subtle) => Pair(0x798B9A, 0x788AA0),
            (ThemeInk.PressEdge, KeyFeedback.Subtle) => Pair(0x476780, 0x86A8C3),
            _ => original
        };
        if (options.Accent == ThemeAccent.Slate || (ink == ThemeInk.Hover && dark && options.Feedback != KeyFeedback.Clear))
            return color;
        return Recolor(color, ink == ThemeInk.SecondarySurface ? pair.Secondary : pair.Primary);
    }

    // Interpolate in linear light, on a ramp from black through the accent to white.
    // Keeping luminance constant preserves text contrast across all five palettes.
    static Color Recolor(Color source, int rgb)
    {
        Color target = SoftKeyTheme.Rgb(rgb);
        static float L(Color c) => .2126f * c.ScR + .7152f * c.ScG + .0722f * c.ScB;
        float y = L(source), middle = L(target);
        float scale = Math.Min(y / middle, (1 - y) / (1 - middle));
        float Channel(float channel) => Math.Clamp(y + scale * (channel - middle), 0, 1);
        return Color.FromScRgb(source.ScA, Channel(target.ScR), Channel(target.ScG), Channel(target.ScB));
    }
}
