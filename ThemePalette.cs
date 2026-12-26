using System;
using System.Windows.Media;
using Microsoft.Win32;

readonly record struct ThemeChoice(bool Dark, ThemeOptions Options = default)
{
    internal static ThemeChoice From(Settings settings) => new(settings.DarkTheme, settings.Appearance.Validated());

    internal static ThemeChoice From(SignInThemeSettings theme) =>
        new(theme.Dark, new ThemeOptions(false, theme.Accent, theme.Contrast, theme.Feedback, theme.Style, theme.Depth3D, theme.Finish, theme.Details).Validated());

    internal SignInThemeSettings ToSignIn()
    {
        var resolved = Resolve();
        var options = resolved.Options.Validated();
        return new(resolved.Dark, options.Accent, options.Contrast, options.Feedback, options.FollowWindows, options.Style, options.Depth3D, options.Finish, options.Details);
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
        bool dark = SignInThemeSettings.ReadWindowsAppsDark() ?? Dark;
        ThemeAccent accent = SignInThemeSettings.ReadWindowsAccent() ?? Options.Accent;
        return new(dark, Options with { Accent = accent });
    }
}

enum ThemeInk
{
    Neutral, Accent, Secondary, SecondarySurface, IconAccent,
    Letter, Function, Modifier, KeyEdge, ModKeyEdge,
    LetterText, ModText, PinDigit,
    Hover, HoverEdge, HoverSkirt, Press, PressEdge, EnterHover, EnterHoverEdge, EnterHoverSkirt, EnterPress,
    LetterHover, LetterHoverEdge, LetterPress, LetterPressEdge,
    LetterHoverText, LetterPressText, LetterHoverSkirt, LetterPressSkirt, LetterAltGr,
    LetterCornerStandard, LetterCornerHighContrast, LetterCornerAltGrStandard,
    LetterCornerAltGrHighContrast, LetterCornerMonoStandard,
    Chassis, KeyWell, KeyWellEdge, KeySkirt, KeyModSkirt, KeyBaseRim,
    SuggestionFace, SuggestionBorder,
    EscFace, EscSkirt, EscEdge, HomingMark, KeyPressedCavity, EnterFace, EnterSkirt
}

// Only explicitly marked brushes change. Warnings, status dots and drag indicators
// retain their meanings even when a different accent is selected.
static class ThemePalette
{
    internal static string Name(ThemeAccent accent) => accent switch
    {
        ThemeAccent.Lavender => "Lavendel", ThemeAccent.Petrol => "Petrol",
        ThemeAccent.Copper => "Koppar", ThemeAccent.Burgundy => "Vinröd", _ => "Skifferblå"
    };

    internal static string StyleName(KeyboardStyle style) => style switch
    {
        KeyboardStyle.Classic => "Klassisk",
        KeyboardStyle.Retro => "Retro",
        _ => "Obsidian"
    };

    internal static bool HasLightLetterKeys(ThemeChoice theme) =>
        !theme.Dark || theme.Options.Style == KeyboardStyle.Obsidian;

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
        if (ink == ThemeInk.IconAccent)
            return options.Accent switch
            {
                ThemeAccent.Lavender => Pair(0x65458B, pair.Secondary),
                ThemeAccent.Petrol => Pair(0x0C585A, pair.Secondary),
                ThemeAccent.Copper => Pair(0x853E1B, pair.Secondary),
                ThemeAccent.Burgundy => Pair(0x812846, pair.Secondary),
                _ => original
            };
        bool classic = options.Style == KeyboardStyle.Classic;
        bool retro = options.Style == KeyboardStyle.Retro;
        bool lightLetters = HasLightLetterKeys(theme);
        if (MechanicalKey.Active(options))
        {
            if (lightLetters && !retro && ink == ThemeInk.KeySkirt) return SoftKeyTheme.Rgb(0xCECBC8);
            if (ink == ThemeInk.KeyWell && !classic && !retro) return Pair(0x8B909B, 0x0D1015);
            if (ink == ThemeInk.LetterText && lightLetters && !retro) return SoftKeyTheme.Rgb(0x191819);
            if (lightLetters && !retro && ink == ThemeInk.Letter && options.Contrast == KeyContrast.Standard)
                return SoftKeyTheme.Rgb(0xFAF7F1);
            if (options.Accent == ThemeAccent.Copper)
            {
                if (ink == ThemeInk.EnterSkirt) return SoftKeyTheme.Rgb(0x622709);
                if (ink == ThemeInk.EnterFace && !classic && options.Contrast == KeyContrast.Standard)
                    return SoftKeyTheme.Rgb(0xAC592E);
            }
        }
        if (ink == ThemeInk.Chassis) return classic ? Pair(0xF4F3EF, 0x191D23) : retro ? Pair(0xEAE5DC, 0x25211D) : Pair(0xECEFF3, 0x232830);
        if (ink == ThemeInk.KeyWell) return classic ? Pair(0xDFDED8, 0x101318) : retro ? Pair(0xC2BAB0, 0x12100E) : Pair(0xCFD5DF, 0x0D1015);
        if (ink == ThemeInk.KeyWellEdge) return classic ? Pair(0xD9D7D0, 0x39424D) : retro ? Pair(0xAFA79B, 0x38322B) : Pair(0xBCC3CF, 0x333A46);
        if (ink == ThemeInk.KeySkirt) return classic ? Pair(0xB5B5AF, 0x12161D) : retro ? Pair(0xC7BFB2, 0x1C1815) : Pair(0xC7CDD8, 0xB3B2AC);
        if (ink == ThemeInk.KeyModSkirt) return classic ? Pair(0xA6A6A0, 0x0C0F14) : retro ? Pair(0xB5ACA0, 0x14110F) : Pair(0xB5BDCC, 0x181F2A);
        if (ink == ThemeInk.KeyBaseRim) return classic ? Pair(0x9C9E9B, 0x2B3340) : retro ? Pair(0x9B9182, 0x443D36) : Pair(0x9AA4B4, 0x344052);
        if (ink == ThemeInk.SuggestionFace) return classic ? Pair(0xE0E9EF, 0x1F252E) : retro ? Pair(0xE3DDD3, 0x1D1A17) : Pair(0xE4E9F1, 0x161A22);
        if (ink == ThemeInk.SuggestionBorder) return classic ? Pair(0xE0E9EF, 0x2E3744) : retro ? Pair(0xCFC8BC, 0x352F29) : Pair(0xCFD6E2, 0x2C3340);
        if (ink == ThemeInk.LetterText) return classic ? Pair(0x202B35, 0xF4F7FA) : lightLetters ? SoftKeyTheme.Rgb(0x1D232A) : SoftKeyTheme.Rgb(0xF4F7FA);
        if (ink == ThemeInk.ModText) return classic ? Pair(0x344652, 0xC6D0DD) : retro ? Pair(0x2E3338, 0xD6D0C7) : Pair(0x2B3540, 0xEAF0F6);
        if (ink == ThemeInk.EscFace) return retro ? Pair(0xC24837, 0xBF4736) : Pair(0xC24837, 0xC44A39);
        if (ink == ThemeInk.EscSkirt) return Pair(0x8F3022, 0x7A271B);
        if (ink == ThemeInk.EscEdge) return Pair(0xD46858, 0xE37A6B);
        if (ink == ThemeInk.HomingMark) return retro ? Pair(0x8E8678, 0x867B6E) : Pair(0x9099A8, 0x6A7078);
        if (ink == ThemeInk.KeyPressedCavity) return dark ? Color.FromArgb(0x32, 0x00, 0x00, 0x00) : Color.FromArgb(0x14, 0x16, 0x1E, 0x26);
        if (ink == ThemeInk.PinDigit)
        {
            if (dark)
            {
                if (classic)
                {
                    return options.Contrast switch
                    {
                        KeyContrast.Soft => SoftKeyTheme.Rgb(0x222831),
                        KeyContrast.Strong => SoftKeyTheme.Rgb(0x303A48),
                        _ => SoftKeyTheme.Rgb(0x272D36)
                    };
                }
                return (retro, options.Contrast) switch
                {
                    (true, KeyContrast.Soft) => SoftKeyTheme.Rgb(0x332E29),
                    (true, KeyContrast.Strong) => SoftKeyTheme.Rgb(0x453E37),
                    (true, _) => SoftKeyTheme.Rgb(0x3A342E),
                    (false, KeyContrast.Soft) => SoftKeyTheme.Rgb(0x222831),
                    (false, KeyContrast.Strong) => SoftKeyTheme.Rgb(0x303A48),
                    _ => SoftKeyTheme.Rgb(0x252A33)
                };
            }
            return Resolve(ThemeInk.Letter, original, theme);
        }
        if (ink is ThemeInk.Letter or ThemeInk.Function or ThemeInk.Modifier or ThemeInk.KeyEdge or ThemeInk.ModKeyEdge)
        {
            if (classic)
            {
                return (options.Contrast, ink) switch
                {
                    (KeyContrast.Soft, ThemeInk.KeyEdge or ThemeInk.ModKeyEdge) => Pair(0xCFCFC9, 0x343D4B),
                    (KeyContrast.Soft, ThemeInk.Letter) => Pair(0xF9F8F5, 0x222831),
                    (KeyContrast.Soft, ThemeInk.Function) => Pair(0xF2F1ED, 0x1B2027),
                    (KeyContrast.Soft, ThemeInk.Modifier) => Pair(0xEFEEE9, 0x1D222B),
                    (KeyContrast.Strong, ThemeInk.KeyEdge or ThemeInk.ModKeyEdge) => Pair(0x767E85, 0x7A8B9F),
                    (KeyContrast.Strong, ThemeInk.Letter) => Pair(0xFFFFFF, 0x303A48),
                    (KeyContrast.Strong, ThemeInk.Function) => Pair(0xE8E6E0, 0x252D38),
                    (KeyContrast.Strong, ThemeInk.Modifier) => Pair(0xE3E1DA, 0x28313D),
                    (KeyContrast.Standard, ThemeInk.KeyEdge or ThemeInk.ModKeyEdge) => Pair(0xB0B3B2, 0x404957),
                    (KeyContrast.Standard, ThemeInk.Letter) => Pair(0xFFFEFB, 0x272D36),
                    (KeyContrast.Standard, ThemeInk.Function) => Pair(0xEFEDE9, 0x1E232B),
                    _ => Pair(0xEBEAE5, 0x212730)
                };
            }
            if (retro)
            {
                return (options.Contrast, ink) switch
                {
                    (KeyContrast.Soft, ThemeInk.KeyEdge) => Pair(0xE1DCD0, 0x484139),
                    (KeyContrast.Soft, ThemeInk.ModKeyEdge) => Pair(0xD5CFC3, 0x423B34),
                    (KeyContrast.Soft, ThemeInk.Letter) => Pair(0xF3EFE6, 0x342F2A),
                    (KeyContrast.Soft, _) => Pair(0xE8E3D9, 0x27221E),
                    (KeyContrast.Strong, ThemeInk.KeyEdge) => Pair(0x8B8375, 0xA49888),
                    (KeyContrast.Strong, ThemeInk.ModKeyEdge) => Pair(0x7D7567, 0x998E7F),
                    (KeyContrast.Strong, ThemeInk.Letter) => Pair(0xFFFFFF, 0x474039),
                    (KeyContrast.Strong, _) => Pair(0xDBD4C6, 0x342E28),
                    (KeyContrast.Standard, ThemeInk.KeyEdge) => Pair(0xDBD5C9, 0x574E45),
                    (KeyContrast.Standard, ThemeInk.ModKeyEdge) => Pair(0xCCC5B8, 0x4B433B),
                    (KeyContrast.Standard, ThemeInk.Letter) => Pair(0xF8F5EE, 0x3C3630),
                    _ => Pair(0xE3DDD2, 0x2D2823)
                };
            }
            return (options.Contrast, ink) switch
            {
                (KeyContrast.Soft, ThemeInk.KeyEdge) => Pair(0xDFE3EA, 0xC9C8C3),
                (KeyContrast.Soft, ThemeInk.ModKeyEdge) => Pair(0xD2D8E2, 0x424C5B),
                (KeyContrast.Soft, ThemeInk.Letter) => Pair(0xF7F8FA, 0xEAE9E4),
                (KeyContrast.Soft, _) => Pair(0xE7EBF2, 0x262B35),
                (KeyContrast.Strong, ThemeInk.KeyEdge) => Pair(0x7D8794, 0x858D98),
                (KeyContrast.Strong, ThemeInk.ModKeyEdge) => Pair(0x6D7785, 0x8493A8),
                (KeyContrast.Strong, ThemeInk.Letter) => Pair(0xFFFFFF, 0xFFFFFF),
                (KeyContrast.Strong, _) => Pair(0xD7DDE8, 0x353D4B),
                (KeyContrast.Standard, ThemeInk.KeyEdge) => Pair(0xD9DEE6, 0xD3D2CD),
                (KeyContrast.Standard, ThemeInk.ModKeyEdge) => Pair(0xC9D0DC, 0x525D6E),
                (KeyContrast.Standard, ThemeInk.Letter) => Pair(0xFFFFFF, 0xF4F3EF),
                _ => Pair(0xE0E5EE, 0x2D333E)
            };
        }
        if (ink is ThemeInk.LetterCornerStandard or ThemeInk.LetterCornerHighContrast
            or ThemeInk.LetterCornerAltGrStandard or ThemeInk.LetterCornerAltGrHighContrast
            or ThemeInk.LetterCornerMonoStandard or ThemeInk.LetterAltGr)
        {
            if (lightLetters)
            {
                var lightPair = PairFor(options.Accent, false);
                return ink switch
                {
                    ThemeInk.LetterCornerStandard => SoftKeyTheme.Rgb(0x475768),
                    ThemeInk.LetterCornerHighContrast => SoftKeyTheme.Rgb(0x2F2C27),
                    ThemeInk.LetterCornerMonoStandard => SoftKeyTheme.Rgb(0x5A554C),
                    ThemeInk.LetterCornerAltGrStandard => options.Accent == ThemeAccent.Slate
                        ? SoftKeyTheme.Rgb(0x215B86) : Recolor(SoftKeyTheme.Rgb(0x215B86), lightPair.Primary),
                    ThemeInk.LetterCornerAltGrHighContrast => options.Accent == ThemeAccent.Slate
                        ? SoftKeyTheme.Rgb(0x153652) : Recolor(SoftKeyTheme.Rgb(0x153652), lightPair.Primary),
                    _ => options.Accent == ThemeAccent.Slate
                        ? SoftKeyTheme.Rgb(0x2A587E) : Recolor(SoftKeyTheme.Rgb(0x2A587E), lightPair.Primary)
                };
            }
            return ink switch
            {
                ThemeInk.LetterCornerStandard => SoftKeyTheme.Rgb(0xC8D4E1),
                ThemeInk.LetterCornerHighContrast => SoftKeyTheme.Rgb(0xFFFFFF),
                ThemeInk.LetterCornerMonoStandard => SoftKeyTheme.Rgb(0xC8D1DC),
                ThemeInk.LetterCornerAltGrStandard => options.Accent == ThemeAccent.Slate
                    ? SoftKeyTheme.Rgb(0x79C2FF) : Recolor(SoftKeyTheme.Rgb(0x79C2FF), pair.Primary),
                ThemeInk.LetterCornerAltGrHighContrast => options.Accent == ThemeAccent.Slate
                    ? SoftKeyTheme.Rgb(0xC2E6FF) : Recolor(SoftKeyTheme.Rgb(0xC2E6FF), pair.Primary),
                _ => options.Accent == ThemeAccent.Slate
                    ? SoftKeyTheme.Rgb(0x8ACBFF) : Recolor(SoftKeyTheme.Rgb(0x8ACBFF), pair.Primary)
            };
        }
        if (ink is ThemeInk.LetterHover or ThemeInk.LetterHoverEdge or ThemeInk.LetterPress
            or ThemeInk.LetterPressEdge or ThemeInk.LetterHoverText or ThemeInk.LetterPressText
            or ThemeInk.LetterHoverSkirt or ThemeInk.LetterPressSkirt)
        {
            if (lightLetters)
            {
                var lightTheme = new ThemeChoice(false, options);
                return ink switch
                {
                    ThemeInk.LetterHover => Resolve(ThemeInk.Hover, SoftKeyTheme.Rgb(0xCEDFF0), lightTheme),
                    ThemeInk.LetterHoverEdge => Resolve(ThemeInk.HoverEdge, SoftKeyTheme.Rgb(0x2E5F85), lightTheme),
                    ThemeInk.LetterPress => Resolve(ThemeInk.Press, SoftKeyTheme.Rgb(0xC3D6E6), lightTheme),
                    ThemeInk.LetterPressEdge => Resolve(ThemeInk.PressEdge, SoftKeyTheme.Rgb(0x285879), lightTheme),
                    ThemeInk.LetterHoverText or ThemeInk.LetterPressText => Resolve(ThemeInk.Accent, SoftKeyTheme.Rgb(0x194965), lightTheme),
                    ThemeInk.LetterHoverSkirt => Resolve(ThemeInk.Accent, SoftKeyTheme.Rgb(0xA8BAC8), lightTheme),
                    _ => Resolve(ThemeInk.Accent, SoftKeyTheme.Rgb(0x6E94B4), lightTheme)
                };
            }
            return ink switch
            {
                ThemeInk.LetterHover => Resolve(ThemeInk.Hover, SoftKeyTheme.Rgb(0x31465C), theme),
                ThemeInk.LetterHoverEdge => Resolve(ThemeInk.HoverEdge, SoftKeyTheme.Rgb(0x93C6EE), theme),
                ThemeInk.LetterPress => Resolve(ThemeInk.Press, SoftKeyTheme.Rgb(0x225D8E), theme),
                ThemeInk.LetterPressEdge => Resolve(ThemeInk.PressEdge, SoftKeyTheme.Rgb(0x6CB6F0), theme),
                ThemeInk.LetterHoverText or ThemeInk.LetterPressText => Colors.White,
                ThemeInk.LetterHoverSkirt => Resolve(ThemeInk.Accent, SoftKeyTheme.Rgb(0x141F2B), theme),
                _ => Resolve(ThemeInk.Accent, SoftKeyTheme.Rgb(0x06111B), theme)
            };
        }
        bool strong = options.Contrast == KeyContrast.Strong;
        var color = (ink, options.Feedback) switch
        {
            (ThemeInk.EnterHover, KeyFeedback.Subtle) => Pair(0x143854, 0x1A4E7A),
            (ThemeInk.EnterHover, KeyFeedback.Clear) => Pair(0x0B2438, 0x0E3456),
            (ThemeInk.EnterPress, KeyFeedback.Subtle) => Pair(0x0D2940, 0x103556),
            (ThemeInk.EnterPress, KeyFeedback.Clear) => Pair(0x071A2B, 0x082138),
            (ThemeInk.EnterHoverEdge, KeyFeedback.Subtle) => Pair(0xA8D8FF, 0xA8D8FF),
            (ThemeInk.EnterHoverEdge, KeyFeedback.Clear) => Pair(0xD4EDFF, 0xD4EDFF),
            (ThemeInk.EnterHoverSkirt, KeyFeedback.Subtle) => Pair(0x0D263B, 0x0E2B45),
            (ThemeInk.EnterHoverSkirt, KeyFeedback.Clear) => Pair(0x061626, 0x061626),
            (ThemeInk.Hover, KeyFeedback.Subtle) => Pair(0xDDEAF4, 0x2D3C4E),
            (ThemeInk.Hover, KeyFeedback.Clear) => Pair(0xBFD8EE, 0x284768),
            (ThemeInk.Press, KeyFeedback.Subtle) => Pair(0xD6E4ED, 0x324E67),
            (ThemeInk.Press, KeyFeedback.Clear) => Pair(0xA8CBE6, 0x226DA6),
            (ThemeInk.HoverEdge, KeyFeedback.Clear) => Pair(0x204E72, 0xB0DBFF),
            (ThemeInk.PressEdge, KeyFeedback.Clear) => Pair(0x133C5C, 0xCAECFF),
            (ThemeInk.HoverEdge or ThemeInk.PressEdge, _) when strong => Pair(0x1D4666, 0xC7E4FF),
            (ThemeInk.HoverEdge, KeyFeedback.Subtle) => Pair(0x3D6E94, 0x7EB4E0),
            (ThemeInk.HoverSkirt, _) => Pair(0xA8BAC8, 0x141F2B),
            (ThemeInk.PressEdge, KeyFeedback.Subtle) => Pair(0x476780, 0x86A8C3),
            _ => original
        };
        if (options.Accent == ThemeAccent.Slate)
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
