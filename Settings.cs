using System;
using System.IO;

enum ThemeAccent { Slate, Lavender, Petrol, Copper, Burgundy }
enum KeyContrast { Standard, Soft, Strong }
enum KeyFeedback { Standard, Subtle, Clear }
enum KeyboardStyle { Obsidian = 0, Retro = 1, Classic = 2 }
enum KeyProfile { Standard, Mechanical, Porcelain, Nordic }

// Missing fields inherit the selected surface. The all-zero record is the original keyboard.
readonly record struct KeyFinish(KeyProfile Profile, int? Gloss = null, int? Shadow = null,
    int? Rounding = null, int? Dish = null)
{
    internal const int Step = 20;
    internal bool Custom => Gloss.HasValue || Shadow.HasValue || Rounding.HasValue || Dish.HasValue;
    internal (int Gloss, int Shadow, int Rounding, int Dish) Values
    {
        get
        {
            var (g, s, r, d) = Profile switch
            {
                KeyProfile.Mechanical => (20, 80, 40, 80),
                KeyProfile.Porcelain => (80, 60, 100, 20),
                KeyProfile.Nordic => (0, 20, 20, 0),
                _ => (20, 0, 60, 0)
            };
            return (Gloss ?? g, Shadow ?? s, Rounding ?? r, Dish ?? d);
        }
    }

    internal KeyFinish Validated()
    {
        if (!Enum.IsDefined(Profile)) return default;
        static int? Snap(int? x, int preset)
        {
            if (!x.HasValue) return null;
            int value = (Math.Clamp(x.Value, 0, 100) + Step / 2) / Step * Step;
            return value == preset ? null : value;
        }
        var defaults = new KeyFinish(Profile).Values;
        return new(Profile, Snap(Gloss, defaults.Gloss), Snap(Shadow, defaults.Shadow),
            Snap(Rounding, defaults.Rounding), Snap(Dish, defaults.Dish));
    }
}

// Null fields inherit the active style or profile default.
readonly record struct KeyDetails(
    bool? AccentEsc = null,
    bool? HomingMarks = null,
    bool BoldLegends = false,
    bool TopLeftLegends = false,
    bool? MatteTexture = null,
    bool LeftLight = false)
{
    internal bool EffectiveAccentEsc(KeyboardStyle style) => AccentEsc ?? (style != KeyboardStyle.Classic);
    internal bool EffectiveHomingMarks(KeyboardStyle style) => HomingMarks ?? (style != KeyboardStyle.Classic);
    internal bool EffectiveMatteTexture(KeyProfile profile) => MatteTexture ?? (profile is KeyProfile.Mechanical or KeyProfile.Nordic);

    internal bool HasCustom(KeyboardStyle style, KeyProfile profile) =>
        EffectiveAccentEsc(style) != (style != KeyboardStyle.Classic)
        || EffectiveHomingMarks(style) != (style != KeyboardStyle.Classic)
        || BoldLegends
        || TopLeftLegends
        || EffectiveMatteTexture(profile) != (profile is KeyProfile.Mechanical or KeyProfile.Nordic)
        || LeftLight;

    internal KeyDetails Validated(KeyboardStyle style, KeyProfile profile) => new(
        AccentEsc == (style != KeyboardStyle.Classic) ? null : AccentEsc,
        HomingMarks == (style != KeyboardStyle.Classic) ? null : HomingMarks,
        BoldLegends,
        TopLeftLegends,
        MatteTexture == (profile is KeyProfile.Mechanical or KeyProfile.Nordic) ? null : MatteTexture,
        LeftLight);
}

// Zero values preserve the appearance of profiles saved before these options existed.
readonly record struct ThemeOptions(bool FollowWindows, ThemeAccent Accent, KeyContrast Contrast, KeyFeedback Feedback,
    KeyboardStyle Style = KeyboardStyle.Obsidian, int? Depth3D = null, KeyFinish Finish = default, KeyDetails Details = default)
{
    public const int MinDepth3D = 0, DefaultDepth3D = 60, MaxDepth3D = 100, Depth3DStep = 10;

    internal int EffectiveDepth3D => Depth3D ?? DefaultDepth3D;
    internal bool EffectiveAccentEsc => Details.EffectiveAccentEsc(Style);
    internal bool EffectiveHomingMarks => Details.EffectiveHomingMarks(Style);
    internal bool EffectiveMatteTexture => Details.EffectiveMatteTexture(Finish.Profile);

    internal static int? NormalizeDepth3D(int? value)
    {
        if (!value.HasValue) return null;
        int clamped = Math.Clamp(value.Value, MinDepth3D, MaxDepth3D);
        int snapped = (int)Math.Round(clamped / (double)Depth3DStep, MidpointRounding.AwayFromZero) * Depth3DStep;
        return snapped == DefaultDepth3D ? null : snapped;
    }

    internal ThemeOptions Validated()
    {
        var style = Enum.IsDefined(Style) ? Style : KeyboardStyle.Obsidian;
        var finish = Finish.Validated();
        return new(FollowWindows,
            Enum.IsDefined(Accent) ? Accent : ThemeAccent.Slate,
            Enum.IsDefined(Contrast) ? Contrast : KeyContrast.Standard,
            Enum.IsDefined(Feedback) ? Feedback : KeyFeedback.Standard,
            style,
            NormalizeDepth3D(Depth3D), finish, Details.Validated(style, finish.Profile));
    }
}

enum DwellMotionFilter { Standard = 0, Gentle = 1, Off = 2, Custom = 3 }
enum WordSuggestionPlacement { Left = 0, Right = 1, Top = 2, Bottom = 3 }

readonly record struct DwellMotionTuning(int RecentDistancePx, int RecentPeriodMs, int DirectionalDistancePx, int DirectionalGapMs)
{
    public const int MinDistancePx = 2, MaxDistancePx = 40;
    public const int MinPeriodMs = 80, MaxPeriodMs = 500;
    public static readonly DwellMotionTuning Standard = new(6, 200, 4, 180);
    public static readonly DwellMotionTuning Gentle = new(10, 200, 6, 180);

    internal bool IsValid => RecentDistancePx is >= MinDistancePx and <= MaxDistancePx
        && DirectionalDistancePx is >= MinDistancePx and <= MaxDistancePx
        && RecentPeriodMs is >= MinPeriodMs and <= MaxPeriodMs
        && DirectionalGapMs is >= MinPeriodMs and <= MaxPeriodMs;
}

readonly record struct DragKeyResizeReference(double Width, double Height)
{
    internal bool IsValid => double.IsFinite(Width) && Width > 0 && double.IsFinite(Height) && Height > 0;
}

// Inställningar som sparas mellan starterna (settings.json i %AppData%\SoftKey).
// Ny inställning = lägg till en rad här.
class Settings
{
    public const int MinDwellMs = 200, DefaultDwellMs = 800, MaxDwellMs = 5000;
    public const int MinJitterPx = 2, DefaultJitterPx = 25, MaxJitterPx = 100;
    public const int MinKeyGap = 3, DefaultKeyGap = 4, MaxKeyGap = 12;
    public const int MinKeyFontSizePercent = 75, DefaultKeyFontSizePercent = 100, MaxKeyFontSizePercent = 125;
    public const int MinDragKeyButtonGap = 0, DefaultDragKeyButtonGap = 4, MaxDragKeyButtonGap = 10;
    public const int MinDragKeyGroupGap = 0, DefaultDragKeyGroupGap = 6, MaxDragKeyGroupGap = 20;
    public const string DefaultEmojiKeySymbol = EmojiCatalog.DefaultButtonEmoji;

    public bool AutoClick { get; set; } = true;
    public int DwellMs { get; set; } = DefaultDwellMs;  // tid pekaren ska vara stilla innan klick
    public int JitterPx { get; set; } = DefaultJitterPx; // Jitter Box: rekommenderat SofType-värde (25 px)
    public bool Repeat { get; set; } = false;    // klicka om och om igen var DwellMs
    public DwellMotionFilter MotionFilter { get; set; } = DwellMotionFilter.Off;
    public DwellMotionTuning? CustomMotion { get; set; }
    public int ClickMode { get; set; } = 0;      // används inte just nu (reserverad för DragKey)
    public bool AlwaysOnTop { get; set; } = true;
    public bool DarkTheme { get; set; }
    public ThemeOptions Appearance { get; set; }
    public bool RightDragEnabled { get; set; }
    public bool MiddleDragEnabled { get; set; }
    public bool SmallDragKeyIcons { get; set; } // Compact toolbar; keep the saved field name for existing profiles.
    public int DragKeyButtonGap { get; set; } = DefaultDragKeyButtonGap;
    public int DragKeyGroupGap { get; set; } = DefaultDragKeyGroupGap;
    public bool SpecificSuggestionsEnabled { get; set; } = true;
    public int HorizontalKeyGap { get; set; } = DefaultKeyGap;
    public int VerticalKeyGap { get; set; } = DefaultKeyGap;
    public int KeyFontSizePercent { get; set; } = DefaultKeyFontSizePercent;
    public bool HasPersonalKeyboardLayout { get; set; }
    public bool ShareKeyboardLayoutAtSignIn { get; set; }
    public bool SecondaryKeyLegendsEnabled { get; set; } = true;
    public bool SecondaryAltGrLegendsEnabled { get; set; } = true;
    public bool SecondaryAltGrSlateColor { get; set; } = true;
    public bool SecondaryKeyLegendsHighContrast { get; set; } = false;
    public bool ShareSecondaryKeyLegendsAtSignIn { get; set; } = true;
    public bool HideKeyboardTitleBar { get; set; }
    public bool MenuAboveDragKey { get; set; }
    public WordSuggestionPlacement WordSuggestionPlacement { get; set; } = WordSuggestionPlacement.Left;
    public bool EmojiKeyEnabled { get; set; }
    public bool EmojiColorEnabled { get; set; } = true;
    public string EmojiKeySymbol { get; set; } = DefaultEmojiKeySymbol;
    public string[] RecentEmojis { get; set; }
    public string[] FavoriteEmojis { get; set; }
    public KeyboardAreaSize? KeyboardArea { get; set; }
    public WindowPosition KeyboardPosition { get; set; }
    public WindowPosition DragKeyPosition { get; set; } // Position of the floating toolbar, independent of docking.
    public DragKeyPlacement DragKeyPlacement { get; set; } = DragKeyPlacement.Top;
    public double DragKeyTopPosition { get; set; }
    public double DragKeyLeftPosition { get; set; }
    public double DragKeyRightPosition { get; set; }
    public double DragKeyBottomPosition { get; set; } = 0.5;
    public double WindowWidth { get; set; } = 860;
    public double WindowHeight { get; set; } = 330;
    public DragKeyResizeReference? DragKeyResizeReference { get; set; }

    public void Normalize()
    {
        Appearance = Appearance.Validated();
        DwellMs = Math.Clamp(DwellMs, MinDwellMs, MaxDwellMs);
        JitterPx = Math.Clamp(JitterPx, MinJitterPx, MaxJitterPx);
        if (CustomMotion is { IsValid: false }) CustomMotion = null;
        if (!Enum.IsDefined(MotionFilter) || (MotionFilter == DwellMotionFilter.Custom && !CustomMotion.HasValue))
            MotionFilter = DwellMotionFilter.Off;
        HorizontalKeyGap = Math.Clamp(HorizontalKeyGap, MinKeyGap, MaxKeyGap);
        VerticalKeyGap = Math.Clamp(VerticalKeyGap, MinKeyGap, MaxKeyGap);
        KeyFontSizePercent = Math.Clamp(KeyFontSizePercent, MinKeyFontSizePercent, MaxKeyFontSizePercent);
        DragKeyButtonGap = Math.Clamp(DragKeyButtonGap, MinDragKeyButtonGap, MaxDragKeyButtonGap);
        DragKeyGroupGap = Math.Clamp(DragKeyGroupGap, MinDragKeyGroupGap, MaxDragKeyGroupGap);
        if (KeyboardArea is { IsValid: false }) KeyboardArea = null;
        if (!Enum.IsDefined(DragKeyPlacement)) DragKeyPlacement = DragKeyPlacement.Top;
        if (!Enum.IsDefined(WordSuggestionPlacement)) WordSuggestionPlacement = WordSuggestionPlacement.Left;
        DragKeyTopPosition = NormalizeDockPosition(DragKeyTopPosition);
        DragKeyLeftPosition = NormalizeDockPosition(DragKeyLeftPosition);
        DragKeyRightPosition = NormalizeDockPosition(DragKeyRightPosition);
        DragKeyBottomPosition = NormalizeDockPosition(DragKeyBottomPosition);
        if (!double.IsFinite(WindowWidth) || WindowWidth <= 0) WindowWidth = 860;
        if (!double.IsFinite(WindowHeight) || WindowHeight <= 0) WindowHeight = 330;
        if (DragKeyResizeReference is { IsValid: false }) DragKeyResizeReference = null;
        EmojiKeySymbol = EmojiCatalog.NormalizeSymbol(EmojiKeySymbol);
        RecentEmojis = EmojiCatalog.NormalizeRecent(RecentEmojis);
        FavoriteEmojis = EmojiCatalog.NormalizeFavorites(FavoriteEmojis);
    }

    static double NormalizeDockPosition(double value) => double.IsFinite(value) ? Math.Clamp(value, 0, 1) : 0;

    internal Settings Clone() => (Settings)MemberwiseClone();
}
static class SoftKeyStorage
{
    public static readonly JsonFileStorage Default = new(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SoftKey"));
}
