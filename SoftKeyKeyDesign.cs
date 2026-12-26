using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

internal readonly record struct Key3DMetrics(
    int BasePx,
    int EdgeTopMargin,
    double PressTravelY,
    double LatchTravelY,
    double SheenOpacity)
{
    internal static Key3DMetrics FromPercent(int percent)
    {
        int p = Math.Clamp(percent, ThemeOptions.MinDepth3D, ThemeOptions.MaxDepth3D);
        if (p <= 0) return new(0, 0, 0.0, 0.0, 0.0);
        int basePx = p switch
        {
            <= 20 => 1,
            <= 40 => 2,
            <= 50 => 3,
            <= 70 => 4,
            <= 90 => 5,
            _ => 6
        };
        int edgeTop = basePx == 1 ? 1 : 2;
        double pressY = p switch
        {
            <= 10 => 0.8,
            <= 20 => 1.0,
            <= 30 => 1.5,
            <= 40 => 1.8,
            <= 50 => 2.3,
            <= 60 => 3.0,
            <= 70 => 3.3,
            <= 80 => 4.0,
            <= 90 => 4.3,
            _ => 5.0
        };
        double latchY = Math.Round(pressY * 0.5, 1);
        double sheen = Math.Min(1.0, p / 60.0);
        return new(basePx, edgeTop, pressY, latchY, sheen);
    }

    internal static Key3DMetrics For(ThemeOptions options)
    {
        var m = FromPercent(options.EffectiveDepth3D);
        if (m.BasePx == 0 || options.Finish.Profile != KeyProfile.Nordic) return m;
        int height = Math.Max(1, m.BasePx / 2);
        return m with { BasePx = height, EdgeTopMargin = 1, PressTravelY = height * 0.8, LatchTravelY = height * 0.4 };
    }

    internal static Key3DMetrics Current => For(SoftKeyTheme.Current.Options);
}

static class SoftKeyKeyDesign
{
    public const double LegendTextScale = 1.14;
    public const double PressTravelY = 3.0;
    public const double PressScale = 1.0;
    public const double LatchTravelY = 1.5;
    public const double LatchScale = 1.0;
    public const double ReleaseBounceAmplitude = 0.0;
    public const int ReleaseDurationMs = 110;
    public static readonly CornerRadius Radius = new(6);
    public static readonly DependencyProperty IndicatorBrushProperty = DependencyProperty.RegisterAttached(
        "IndicatorBrush", typeof(Brush), typeof(SoftKeyKeyDesign), new PropertyMetadata(null));
    public static readonly Brush WindowSurface = SoftKeyTheme.Paint(0xF4F3EF, 0x191D23);
    public static readonly Brush LetterKey = SoftKeyTheme.Paint(0xFFFFFF, 0xF4F3EF, ThemeInk.Letter);
    public static readonly Brush PinDigitKey = SoftKeyTheme.Paint(0xFFFFFF, 0x252A33, ThemeInk.PinDigit);
    public static readonly Brush FunctionKey = SoftKeyTheme.Paint(0xE0E5EE, 0x2D333E, ThemeInk.Function);
    public static readonly Brush ModifierKey = SoftKeyTheme.Paint(0xE0E5EE, 0x2D333E, ThemeInk.Modifier);
    public static readonly Brush KeyOutline = SoftKeyTheme.Paint(0xD9DEE6, 0xD3D2CD, ThemeInk.KeyEdge);
    public static readonly Brush ModKeyOutline = SoftKeyTheme.Paint(0xC9D0DC, 0x464F5E, ThemeInk.ModKeyEdge);
    public static readonly Brush LetterKeyText = SoftKeyTheme.Paint(0x1D232A, 0xF4F7FA, ThemeInk.LetterText);
    public static readonly Brush ModKeyText = SoftKeyTheme.Paint(0x2B3540, 0xEAF0F6, ThemeInk.ModText);
    public static readonly Brush ChassisSurface = SoftKeyTheme.Paint(0xECEFF3, 0x232830, ThemeInk.Chassis);
    public static readonly Brush KeyWellSurface = SoftKeyTheme.Paint(0xCFD5DF, 0x0D1015, ThemeInk.KeyWell);
    public static readonly Brush KeyWellBorder = SoftKeyTheme.Paint(0xBCC3CF, 0x333A46, ThemeInk.KeyWellEdge);
    public static readonly Brush KeySkirt = SoftKeyTheme.Paint(0xC7CDD8, 0xB3B2AC, ThemeInk.KeySkirt);
    public static readonly Brush KeyModSkirt = SoftKeyTheme.Paint(0xB5BDCC, 0x181F2A, ThemeInk.KeyModSkirt);
    public static readonly Brush KeyBaseRim = SoftKeyTheme.Paint(0x9AA4B4, 0x344052, ThemeInk.KeyBaseRim);
    public static readonly Brush KeySkirtBottomShadow = SoftKeyTheme.Paint(Color.FromArgb(0x38, 0x18, 0x16, 0x14), Color.FromArgb(0x78, 0x00, 0x00, 0x00));
    public static readonly Brush KeySkirtBevelLight = FrozenVerticalGradient(
        (0.0, Color.FromArgb(0x28, 255, 255, 255)),
        (0.32, Color.FromArgb(0x00, 255, 255, 255)),
        (0.72, Color.FromArgb(0x0A, 0, 0, 0)),
        (1.0, Color.FromArgb(0x26, 0, 0, 0)));
    public static readonly Brush KeySkirtBevelDark = FrozenVerticalGradient(
        (0.0, Color.FromArgb(0x14, 255, 255, 255)),
        (0.35, Color.FromArgb(0x00, 0, 0, 0)),
        (0.75, Color.FromArgb(0x14, 0, 0, 0)),
        (1.0, Color.FromArgb(0x3A, 0, 0, 0)));
    public static readonly Brush KeyFaceDishLight = FrozenVerticalGradient(
        (0.0, Color.FromArgb(14, 255, 255, 255)),
        (1.0, Color.FromArgb(0, 255, 255, 255)));
    public static readonly Brush KeyFaceDishDark = FrozenVerticalGradient(
        (0.0, Color.FromArgb(20, 255, 255, 255)),
        (1.0, Color.FromArgb(0, 255, 255, 255)));
    public static readonly Brush EscFace = SoftKeyTheme.Paint(0xC24837, 0xC44A39, ThemeInk.EscFace);
    public static readonly Brush EscHover = SoftKeyTheme.Paint(0xA63425, 0xA83526);
    public static readonly Brush EscHoverBorder = SoftKeyTheme.Paint(0xFFE0D9, 0xFFE0D9);
    public static readonly Brush EscHoverSkirt = SoftKeyTheme.Paint(0x631D14, 0x5C1B12);
    public static readonly Brush EscPressed = SoftKeyTheme.Paint(0x903123, 0x9E3729);
    public static readonly Brush EscSkirt = SoftKeyTheme.Paint(0x8F3022, 0x7A271B, ThemeInk.EscSkirt);
    public static readonly Brush EscBorder = SoftKeyTheme.Paint(0xD46858, 0xE37A6B, ThemeInk.EscEdge);
    public static readonly Brush HomingMark = SoftKeyTheme.Paint(0x9099A8, 0x6A7078, ThemeInk.HomingMark);
    public static readonly Brush KeyPressedCavity = SoftKeyTheme.Paint(Color.FromArgb(0x14, 0x16, 0x1E, 0x26), Color.FromArgb(0x32, 0x00, 0x00, 0x00), ThemeInk.KeyPressedCavity);
    public static readonly Brush TraySurface = SoftKeyTheme.Paint(0xDFDED8, 0x101318);
    public static readonly Brush LetterFace = SoftKeyTheme.Paint(0xFFFEFB, 0x272D36);
    public static readonly Brush FunctionFace = SoftKeyTheme.Paint(0xEFEDE9, 0x1E232B);
    public static readonly Brush ModifierFace = SoftKeyTheme.Paint(0xEBEAE5, 0x212730);
    public static readonly Brush AccentFace = SoftKeyTheme.Paint(0xE0EDF7, 0x213E58, ThemeInk.SecondarySurface);
    public static readonly Brush EnterFace = SoftKeyTheme.Paint(0x204D70, 0x23659A, ThemeInk.EnterFace);
    // Primary dialog actions share the accent, but key feedback is independent.
    public static readonly Brush DesktopEnterHover = SoftKeyTheme.Paint(0x102F47, 0x144168, ThemeInk.EnterHover);
    public static readonly Brush DesktopEnterPressed = SoftKeyTheme.Paint(0x0A2236, 0x0C2B47, ThemeInk.EnterPress);
    public static readonly Brush EnterHover = SoftKeyTheme.Paint(0x173F60, 0x2777B3, ThemeInk.Accent);
    public static readonly Brush EnterPressed = SoftKeyTheme.Paint(0x12334E, 0x16456C, ThemeInk.Accent);
    public static readonly Brush EnterBorder = SoftKeyTheme.Paint(0x224665, 0x5094C7, ThemeInk.Accent);
    public static readonly Brush EnterHoverBorder = SoftKeyTheme.Paint(0xBDE2FF, 0xBDE2FF, ThemeInk.EnterHoverEdge);
    public static readonly Brush EnterHoverShadow = SoftKeyTheme.Paint(0x091D2E, 0x092036, ThemeInk.EnterHoverSkirt);
    public static readonly Brush EnterPressedBorder = SoftKeyTheme.Paint(0x6799BE, 0x6CB6F0, ThemeInk.Accent);
    public static readonly Brush Outline = SoftKeyTheme.Paint(0xB0B3B2, 0x404957);
    public static readonly Brush Shadow = SoftKeyTheme.Paint(0x9C9E9B, 0x080B0F);
    public static readonly Brush PrimaryText = SoftKeyTheme.Paint(0x202B35, 0xF4F7FA);
    public static readonly Brush SecondaryText = SoftKeyTheme.Paint(0x344652, 0xC6D0DD);
    public static readonly Brush SlateAccent = SoftKeyTheme.Paint(0x285879, 0x4385BD, ThemeInk.Accent);
    public static readonly Brush SlateOutline = SoftKeyTheme.Paint(0x5B87A7, 0x6BAFE5, ThemeInk.Secondary);
    public static readonly Brush SlateAccentText = SoftKeyTheme.Paint(0x194965, 0x96D3FF, ThemeInk.Accent);
    public static readonly Brush KeyHover = SoftKeyTheme.Paint(0xCEDFF0, 0x31465C, ThemeInk.Hover);
    public static readonly Brush KeyFlash = SoftKeyTheme.Paint(0xC3D6E6, 0x225D8E, ThemeInk.Press);
    public static readonly Brush LetterKeyHover = SoftKeyTheme.Paint(0xCEDFF0, 0x31465C, ThemeInk.LetterHover);
    public static readonly Brush LetterKeyFlash = SoftKeyTheme.Paint(0xC3D6E6, 0x225D8E, ThemeInk.LetterPress);
    public static readonly Brush LetterKeyHoverBorder = SoftKeyTheme.Paint(0x2E5F85, 0x93C6EE, ThemeInk.LetterHoverEdge);
    public static readonly Brush LetterKeyPressedBorder = SoftKeyTheme.Paint(0x285879, 0x6CB6F0, ThemeInk.LetterPressEdge);
    public static readonly Brush LetterKeyHoverText = SoftKeyTheme.Paint(0x194965, 0xFFFFFF, ThemeInk.LetterHoverText);
    public static readonly Brush LetterKeyPressedText = SoftKeyTheme.Paint(0x194965, 0xFFFFFF, ThemeInk.LetterPressText);
    public static readonly Brush LetterKeyHoverShadow = SoftKeyTheme.Paint(0xA8BAC8, 0x141F2B, ThemeInk.LetterHoverSkirt);
    public static readonly Brush LetterKeyPressedShadow = SoftKeyTheme.Paint(0x6E94B4, 0x06111B, ThemeInk.LetterPressSkirt);
    public static readonly Brush LetterAltGrValue = SoftKeyTheme.Paint(0x2A587E, 0x8ACBFF, ThemeInk.LetterAltGr);
    public static readonly Brush KeyHeld = SoftKeyTheme.Paint(0xD6E3EE, 0x1F3B56, ThemeInk.Accent);
    public static readonly Brush KeyHoverText = SoftKeyTheme.Paint(0x194965, 0xFFFFFF, ThemeInk.Accent);
    public static readonly Brush KeyPressedText = SoftKeyTheme.Paint(0x194965, 0xFFFFFF, ThemeInk.Accent);
    public static readonly Brush KeyPressedBorder = SoftKeyTheme.Paint(0x285879, 0x6CB6F0, ThemeInk.PressEdge);
    public static readonly Brush KeyHeldBorder = SoftKeyTheme.Paint(0x285879, 0x5C9ED4, ThemeInk.Accent);
    public static readonly Brush KeyLockedFace = SoftKeyTheme.Paint(0x285879, 0x2A72AD, ThemeInk.Accent);
    public static readonly Brush KeyLockedBorder = SoftKeyTheme.Paint(0x224665, 0x9FD5FF, ThemeInk.Accent);
    public static readonly Brush KeyActiveIndicator = SoftKeyTheme.Paint(0x285879, 0x96D3FF, ThemeInk.Accent);
    public static readonly Brush HeldIndicator = FrozenBrush(0xF1, 0xC9, 0x8C);
    public static readonly Brush HeaderHover = SoftKeyTheme.Paint(0xDEEBF4, 0x2F4256, ThemeInk.Accent);
    public static readonly Brush MutedDivider = SoftKeyTheme.Paint(0xD9D7D0, 0x39424D);
    public static readonly Brush HoverBorder = SoftKeyTheme.Paint(0x2E5F85, 0x93C6EE, ThemeInk.HoverEdge);
    public static readonly Brush HoverShadow = SoftKeyTheme.Paint(0xA8BAC8, 0x141F2B, ThemeInk.HoverSkirt);
    public static readonly Brush EnterShadow = SoftKeyTheme.Paint(0x19344C, 0x0D2539, ThemeInk.EnterSkirt);
    public static readonly Brush PressedShadow = SoftKeyTheme.Paint(0x6E94B4, 0x06111B, ThemeInk.Accent);
    public static readonly Brush DockCapsuleSurface = SoftKeyTheme.Paint(0xE4E3DE, 0x1A1F26);
    public static readonly Brush DockCapsuleBorder = SoftKeyTheme.Paint(0xD4D3CE, 0x363F4B);
    public static readonly Brush StatusReadyDot = SoftKeyTheme.Paint(0x275A3F, 0x51D5A5);
    public static readonly Brush CapsInactiveIndicator = SoftKeyTheme.Paint(0x989B9A, 0x758190);
    public static readonly Brush EmptySuggestionFace = SoftKeyTheme.Paint(0xE4E9F1, 0x161A22, ThemeInk.SuggestionFace);
    public static readonly Brush EmptySuggestionBorder = SoftKeyTheme.Paint(0xCFD6E2, 0x2C3340, ThemeInk.SuggestionBorder);
    public static readonly Brush EmptySuggestionLabel = SoftKeyTheme.Paint(0x194965, 0xB6C2D1, ThemeInk.Accent);
    public static readonly Brush TopSuggestionFace = SoftKeyTheme.Paint(0xFFFFFF, 0x25394B, ThemeInk.Accent);

    public static readonly DependencyProperty EdgeBrushProperty = DependencyProperty.RegisterAttached(
        "EdgeBrush", typeof(Brush), typeof(SoftKeyKeyDesign), new PropertyMetadata(null));
    public static readonly DependencyProperty KeyDarkSurfaceProperty = DependencyProperty.RegisterAttached(
        "KeyDarkSurface", typeof(bool), typeof(SoftKeyKeyDesign), new PropertyMetadata(false));
    public static readonly DependencyProperty KeyHoveredProperty = DependencyProperty.RegisterAttached(
        "KeyHovered", typeof(bool), typeof(SoftKeyKeyDesign), new PropertyMetadata(false, OnKeyOutlineStateChanged));
    public static readonly DependencyProperty KeyPressedProperty = DependencyProperty.RegisterAttached(
        "KeyPressed", typeof(bool), typeof(SoftKeyKeyDesign), new PropertyMetadata(false, OnKeyTravelStateChanged));
    public static readonly DependencyProperty KeyLatchedProperty = DependencyProperty.RegisterAttached(
        "KeyLatched", typeof(bool), typeof(SoftKeyKeyDesign), new PropertyMetadata(false, OnKeyTravelStateChanged));
    public static readonly DependencyProperty HomingKeyProperty = DependencyProperty.RegisterAttached(
        "HomingKey", typeof(bool), typeof(SoftKeyKeyDesign), new PropertyMetadata(false));

    internal static void RefreshTactile3D(Button button)
    {
        if (button?.Template != null
            && button.Template.FindName("KeySurface", button) is KeyboardKeySurface surface
            && surface.Tactile3D)
        {
            // Press, latch and hover have their own property callbacks. Changing
            // a legend must not restart travel on an otherwise unchanged key.
            if (surface.ApplyDepth3D(button)) surface.Update3DTravel(button);
        }
    }

    static void OnKeyOutlineStateChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is Button { Template: { } template } button
            && template.FindName("KeySurface", button) is KeyboardKeySurface surface
            && surface.Tactile3D)
        {
            surface.UpdateOutlineState(button);
        }
    }

    static void OnKeyTravelStateChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is Button { Template: { } template } button
            && template.FindName("KeySurface", button) is KeyboardKeySurface surface
            && surface.Tactile3D)
        {
            surface.Update3DTravel(button);
            surface.UpdateOutlineState(button);
        }
    }

    public static readonly Brush KeySheenLightTopBorder = FrozenBrush(0xE8, 0xFF, 0xFF, 0xFF);
    public static readonly Brush KeySheenHoverTopBorder = FrozenBrush(0xF0, 0xFF, 0xFF, 0xFF);
    public static readonly Brush KeySheenDarkTopBorder = FrozenBrush(0x18, 0xFF, 0xFF, 0xFF);

    public static readonly Brush CornerLegendStandard = SoftKeyTheme.Paint(0x475768, 0xC8D4E1);
    public static readonly Brush CornerLegendHighContrast = SoftKeyTheme.Paint(0x2F2C27, 0xFFFFFF);
    public static readonly Brush CornerLegendAltGrStandard = SoftKeyTheme.Paint(0x215B86, 0x79C2FF, ThemeInk.Accent);
    public static readonly Brush CornerLegendAltGrHighContrast = SoftKeyTheme.Paint(0x153652, 0xC2E6FF, ThemeInk.Accent);
    public static readonly Brush CornerLegendMonoStandard = SoftKeyTheme.Paint(0x5A554C, 0xC8D1DC);
    public static readonly Brush LetterCornerLegendStandard = SoftKeyTheme.Paint(0x475768, 0xC8D4E1, ThemeInk.LetterCornerStandard);
    public static readonly Brush LetterCornerLegendHighContrast = SoftKeyTheme.Paint(0x2F2C27, 0xFFFFFF, ThemeInk.LetterCornerHighContrast);
    public static readonly Brush LetterCornerLegendAltGrStandard = SoftKeyTheme.Paint(0x215B86, 0x79C2FF, ThemeInk.LetterCornerAltGrStandard);
    public static readonly Brush LetterCornerLegendAltGrHighContrast = SoftKeyTheme.Paint(0x153652, 0xC2E6FF, ThemeInk.LetterCornerAltGrHighContrast);
    public static readonly Brush LetterCornerLegendMonoStandard = SoftKeyTheme.Paint(0x5A554C, 0xC8D1DC, ThemeInk.LetterCornerMonoStandard);
    public const double AtCornerSize = 13, TildeCornerSize = 14;
    // Verdana has a taller wave that remains distinct from a dash at small sizes.
    public static readonly FontFamily TildeFont = new("Verdana, Segoe UI");
    public static readonly Thickness IsoPrimaryLegendMargin = new(5.5, 0, 2.0, 1.0);
    public static readonly Thickness ShiftOnlyPrimaryLegendMargin = new(1.0, 0, 1.0, 1.0);
    public static readonly TranslateTransform AltGrOnlyPrimaryShift = FrozenShift(-1.5, -1.0);

    public static readonly DependencyProperty TopLeftLegendProperty = DependencyProperty.RegisterAttached(
        "TopLeftLegend", typeof(string), typeof(SoftKeyKeyDesign), new PropertyMetadata(null));
    public static readonly DependencyProperty BottomRightLegendProperty = DependencyProperty.RegisterAttached(
        "BottomRightLegend", typeof(string), typeof(SoftKeyKeyDesign), new PropertyMetadata(null));
    public static readonly DependencyProperty TopLeftLegendBrushProperty = DependencyProperty.RegisterAttached(
        "TopLeftLegendBrush", typeof(Brush), typeof(SoftKeyKeyDesign), new PropertyMetadata(null));
    public static readonly DependencyProperty BottomRightLegendBrushProperty = DependencyProperty.RegisterAttached(
        "BottomRightLegendBrush", typeof(Brush), typeof(SoftKeyKeyDesign), new PropertyMetadata(null));
    public static readonly DependencyProperty CornerLegendFontSizeProperty = DependencyProperty.RegisterAttached(
        "CornerLegendFontSize", typeof(double), typeof(SoftKeyKeyDesign), new PropertyMetadata(8.5));
    public static readonly DependencyProperty TopLeftLegendFontSizeProperty = DependencyProperty.RegisterAttached(
        "TopLeftLegendFontSize", typeof(double), typeof(SoftKeyKeyDesign), new PropertyMetadata(8.5));
    public static readonly DependencyProperty BottomRightLegendFontSizeProperty = DependencyProperty.RegisterAttached(
        "BottomRightLegendFontSize", typeof(double), typeof(SoftKeyKeyDesign), new PropertyMetadata(8.5));
    public static readonly DependencyProperty CornerLegendFontWeightProperty = DependencyProperty.RegisterAttached(
        "CornerLegendFontWeight", typeof(FontWeight), typeof(SoftKeyKeyDesign), new PropertyMetadata(FontWeights.Normal));
    public static readonly DependencyProperty CornerLegendOffsetLevelProperty = DependencyProperty.RegisterAttached(
        "CornerLegendOffsetLevel", typeof(int), typeof(SoftKeyKeyDesign), new PropertyMetadata(0));
    public static readonly DependencyProperty CornerLegendLayoutModeProperty = DependencyProperty.RegisterAttached(
        "CornerLegendLayoutMode", typeof(int), typeof(SoftKeyKeyDesign), new PropertyMetadata(0));

    public static bool HasBoostedCornerSize(string legend) => legend is "@" or "~";

    public static double SnapLegendPixels(double size, double pixelsPerDip, bool roundUp = false)
    {
        double px = size * pixelsPerDip;
        if (px < 1) return size;
        return (roundUp ? Math.Ceiling(px - 1e-6) : Math.Round(px, MidpointRounding.AwayFromZero)) / pixelsPerDip;
    }

    public static double ResolveCornerLegendFontSize(string legend, double baseCornerSize, int percent,
        bool highContrast, double maxKeyHeight, double pixelsPerDip)
    {
        if (!HasBoostedCornerSize(legend)) return SnapLegendPixels(baseCornerSize, pixelsPerDip);
        double scale = percent / (double)Settings.DefaultKeyFontSizePercent;
        double boost = (legend == "@" ? AtCornerSize - 11.0 : TildeCornerSize - 11.0) * scale;
        double symbolHeightCap = double.IsFinite(maxKeyHeight)
            ? Math.Max(10.5, maxKeyHeight * (highContrast ? 0.44 : 0.41))
            : double.PositiveInfinity;
        double minSize = legend == "@" ? 11.0 : 11.5;
        double maxSize = (legend == "@" ? AtCornerSize : TildeCornerSize) + (highContrast ? 1.5 : 1.0);
        double resolved = Math.Clamp(Math.Min(baseCornerSize + boost, symbolHeightCap), minSize, maxSize);
        return SnapLegendPixels(resolved, pixelsPerDip, roundUp: true);
    }

    static TranslateTransform FrozenShift(double x, double y)
    {
        var transform = new TranslateTransform(x, y);
        transform.Freeze();
        return transform;
    }

    internal static Brush FrozenBrush(byte r, byte g, byte b) => FrozenBrush(0xFF, r, g, b);

    static Brush FrozenBrush(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }

    static Brush FrozenVerticalGradient(params (double Offset, Color Color)[] stops)
    {
        var brush = new LinearGradientBrush { StartPoint = new Point(0.5, 0), EndPoint = new Point(0.5, 1) };
        foreach (var (offset, color) in stops) brush.GradientStops.Add(new GradientStop(color, offset));
        brush.Freeze();
        return brush;
    }

    public static FrameworkElementFactory Raised(FrameworkElementFactory cap, FrameworkElementFactory surface = null,
        CornerRadius? shadowRadius = null, Brush edgeBrush = null, bool dynamicEdge = false)
    {
        surface ??= new FrameworkElementFactory(typeof(Grid));
        surface.SetValue(Panel.BackgroundProperty, Brushes.Transparent);
        var edge = new FrameworkElementFactory(typeof(Border), "KeyEdge");
        if (dynamicEdge) edge.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(EdgeBrushProperty));
        else edge.SetValue(Border.BackgroundProperty, edgeBrush ?? Shadow);
        edge.SetValue(Border.CornerRadiusProperty, shadowRadius ?? Radius);
        edge.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 1, 0, 0));
        edge.SetValue(UIElement.IsHitTestVisibleProperty, false);
        surface.AppendChild(edge);
        cap.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 1));
        surface.AppendChild(cap);
        return surface;
    }

    // Solid full-width 3D keycap: base sits underneath with a crisp side/bottom rim while
    // the full-width top face plunges cleanly downward without shifting the hitbox.
    public static FrameworkElementFactory RaisedTactile(FrameworkElementFactory cap, FrameworkElementFactory surface)
    {
        surface.SetValue(Panel.BackgroundProperty, Brushes.Transparent);
        var skirt = new FrameworkElementFactory(typeof(KeyCapBorder), "KeyEdge");
        skirt.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(EdgeBrushProperty));
        skirt.SetValue(Border.BorderBrushProperty, KeyBaseRim);
        skirt.SetValue(Border.BorderThicknessProperty, new Thickness(1, 0, 1, 1));
        skirt.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
        skirt.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 2, 0, 0));
        skirt.SetValue(UIElement.IsHitTestVisibleProperty, false);
        surface.AppendChild(skirt);
        cap.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 4));
        cap.SetValue(UIElement.RenderTransformOriginProperty, new Point(0.5, 0.5));
        surface.AppendChild(cap);
        return surface;
    }
}

sealed class KeyboardKeyLegend : Viewbox
{
    const int MaxTextMeasurements = 4096;
    [ThreadStatic]
    static Dictionary<(string Text, CultureInfo Culture, FlowDirection Direction, Typeface Font, double Size, double Dpi), Size> textMeasurements;

    public static readonly DependencyProperty RequestedFontSizeProperty = DependencyProperty.Register(
        nameof(RequestedFontSize), typeof(double), typeof(KeyboardKeyLegend),
        new FrameworkPropertyMetadata(12.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public double RequestedFontSize => (double)GetValue(RequestedFontSizeProperty);
    public Size NaturalTextSize { get; private set; }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Child is ContentPresenter { Content: string { Length: > 0 } text, TemplatedParent: Button key } presenter)
        {
            var font = new Typeface(key.FontFamily, key.FontStyle, key.FontWeight, key.FontStretch);
            double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            var culture = CultureInfo.CurrentUICulture;
            var direction = key.FlowDirection;
            var cache = textMeasurements ??= new();
            Size MeasureText(double size)
            {
                var lookup = (text, culture, direction, font, size, pixelsPerDip);
                if (cache.TryGetValue(lookup, out Size measured)) return measured;
                // Foreground affects drawing, while these measurements depend only on the glyphs and their layout.
                var formatted = new FormattedText(text, culture, direction, font, size,
                    Brushes.Black, null, TextFormattingMode.Display, pixelsPerDip);
                measured = new Size(formatted.WidthIncludingTrailingWhitespace, formatted.Height);
                if (cache.Count >= MaxTextMeasurements) cache.Clear();
                cache.Add(lookup, measured);
                return measured;
            }

            double adjusted = SoftKeyKeyDesign.SnapLegendPixels(RequestedFontSize, pixelsPerDip);
            NaturalTextSize = MeasureText(adjusted);
            var metrics = NaturalTextSize;
            // Fit narrower labels in actual font pixels so WPF can hint the glyphs at that size.
            while ((metrics.Width > availableSize.Width || metrics.Height > availableSize.Height) && adjusted * pixelsPerDip > 1)
            {
                double widthRatio = metrics.Width > 0 ? availableSize.Width / metrics.Width : double.PositiveInfinity;
                double ratio = Math.Min(widthRatio, availableSize.Height / metrics.Height);
                double pixels = Math.Floor(Math.Min(adjusted * pixelsPerDip - 1, adjusted * pixelsPerDip * ratio));
                adjusted = Math.Max(1, pixels) / pixelsPerDip;
                metrics = MeasureText(adjusted);
            }
            TextElement.SetFontSize(presenter, adjusted);
        }
        return base.MeasureOverride(availableSize);
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        InvalidateMeasure();
    }
}

sealed class KeyboardKeySurface : Panel
{
    // Reserve the same strip at rest and during travel. The cap border already
    // supplies the bottom inset, and corner legends share the same lower edge.
    const double IndicatorSpace = 2, BottomInset = 1;
    public static readonly DependencyProperty InsetProperty = DependencyProperty.RegisterAttached(
        "Inset", typeof(Size), typeof(KeyboardKeySurface),
        new FrameworkPropertyMetadata(new Size(), FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty Tactile3DProperty = DependencyProperty.Register(
        nameof(Tactile3D), typeof(bool), typeof(KeyboardKeySurface), new PropertyMetadata(false));

    public bool Tactile3D
    {
        get => (bool)GetValue(Tactile3DProperty);
        set => SetValue(Tactile3DProperty, value);
    }

    ThemeOptions appliedOptions;
    bool appliedLongLabel, appliedTopLeft;

    internal bool ApplyDepth3D(Button button, bool rebuilding = false)
    {
        var options = SoftKeyTheme.Current.Options;
        bool longLabel = button.Content is string { Length: > 1 };
        bool topLeft = button.HorizontalContentAlignment == HorizontalAlignment.Left
            && button.VerticalContentAlignment == VerticalAlignment.Top;
        if (!rebuilding && appliedOptions == options && appliedLongLabel == longLabel
            && appliedTopLeft == topLeft) return false;
        appliedLongLabel = longLabel;
        appliedTopLeft = topLeft;
        // Adjacent slider positions can share a base margin but use different slopes.
        if (appliedOptions.Finish.Profile != options.Finish.Profile
            || appliedOptions.EffectiveDepth3D != options.EffectiveDepth3D
            || appliedOptions.Details != options.Details)
        {
            InvalidateMeasure();
        }
        appliedOptions = options;
        var m = Key3DMetrics.For(options);
        if (InternalChildren.Count > 0 && InternalChildren[0] is KeyCapBorder wall)
            wall.SetFinish(options, true);
        if (InternalChildren.Count > 1 && InternalChildren[1] is KeyCapBorder cap)
        {
            cap.SetFinish(options, false);
            UpdateOutlineState(button);
            // Reserve the slope inside long labels without changing the button's hit area.
            double pad = MechanicalKey.Active(options) && longLabel ? Math.Min(3, m.BasePx) : 0;
            // DragKey places its mark on the fixed base, outside the icon's face.
            cap.Padding = TemplatedParent is DragKeyButton ? default : topLeft
                ? new Thickness(Math.Max(pad, MechanicalKey.Active(options) ? 7 : 6), MechanicalKey.Active(options) ? 4 : 3, pad, IndicatorSpace - BottomInset)
                : new Thickness(pad, 0, pad, IndicatorSpace - BottomInset);
        }
        if (InternalChildren.Count > 0 && InternalChildren[0] is Border skirt)
        {
            skirt.Visibility = m.BasePx > 0 ? Visibility.Visible : Visibility.Collapsed;
            skirt.Margin = new Thickness(0, MechanicalKey.Active(options) ? 0 : m.EdgeTopMargin, 0, 0);
            skirt.BorderThickness = m.BasePx >= 2 ? new Thickness(1, 0, 1, 1) : new Thickness(0);
        }
        if (InternalChildren.Count > 1 && InternalChildren[1] is Border face)
            face.Margin = new Thickness(0, 0, 0, m.BasePx);
        if (InternalChildren.Count > 2 && InternalChildren[2] is Border sheen)
        {
            sheen.Margin = new Thickness(1, 1, 1, m.BasePx + 1);
            sheen.Opacity = KeyCapBorder.Sheen(options);
            sheen.CornerRadius = new CornerRadius(Math.Max(0, KeyCapBorder.Radius(options, 7) - 1));
        }
        if (InternalChildren.Count > 3 && InternalChildren[3] is Grid legendsOverlay)
            legendsOverlay.Margin = new Thickness(1, 1, 1, m.BasePx + BottomInset + IndicatorSpace);
        return true;
    }

    internal void UpdateOutlineState(Button button)
    {
        if (!Tactile3D || button == null) return;
        if (InternalChildren.Count > 1 && InternalChildren[1] is KeyCapBorder cap)
        {
            bool emphasized = (bool)button.GetValue(SoftKeyKeyDesign.KeyHoveredProperty)
                || (bool)button.GetValue(SoftKeyKeyDesign.KeyPressedProperty)
                || (bool)button.GetValue(SoftKeyKeyDesign.KeyLatchedProperty);
            cap.SetEmphasizedOutline(emphasized);
        }
    }

    internal void Update3DTravel(Button button)
    {
        if (!Tactile3D || button == null) return;
        var m = Key3DMetrics.Current;
        bool isPressed = (bool)button.GetValue(SoftKeyKeyDesign.KeyPressedProperty);
        bool isLatched = !isPressed && (bool)button.GetValue(SoftKeyKeyDesign.KeyLatchedProperty);
        double targetY = isPressed ? m.PressTravelY : isLatched ? m.LatchTravelY : 0.0;
        double targetScale = isPressed ? SoftKeyKeyDesign.PressScale : isLatched ? SoftKeyKeyDesign.LatchScale : 1.0;
        bool animate = IsLoaded && SystemParameters.ClientAreaAnimation;

        // Move only the top cap layers (index >= 1). Keep KeyEdge (index 0) and the Button hitbox stationary.
        for (int i = 1; i < InternalChildren.Count; i++)
        {
            if (InternalChildren[i] is not FrameworkElement layer) continue;
            if (layer.RenderTransform is not TransformGroup group
                || group.IsFrozen
                || group.Children.Count < 2
                || group.Children[0] is not ScaleTransform scale
                || group.Children[1] is not TranslateTransform translate)
            {
                scale = new ScaleTransform(1.0, 1.0);
                translate = new TranslateTransform(0.0, 0.0);
                group = new TransformGroup { Children = { scale, translate } };
                layer.RenderTransformOrigin = new Point(0.5, 0.5);
                layer.RenderTransform = group;
            }

            double fromY = translate.Y;
            double fromScale = scale.ScaleX;
            if (!animate || (Math.Abs(fromY - targetY) < 0.01 && Math.Abs(fromScale - targetScale) < 0.001))
            {
                translate.BeginAnimation(TranslateTransform.YProperty, null);
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                translate.Y = targetY;
                scale.ScaleX = scale.ScaleY = targetScale;
                continue;
            }

            bool plunging = targetY > fromY;
            var duration = TimeSpan.FromMilliseconds(plunging ? 55 : SoftKeyKeyDesign.ReleaseDurationMs);
            System.Windows.Media.Animation.IEasingFunction easing = plunging || SoftKeyKeyDesign.ReleaseBounceAmplitude <= 0
                ? new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut }
                : new System.Windows.Media.Animation.BackEase { Amplitude = SoftKeyKeyDesign.ReleaseBounceAmplitude, EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut };

            translate.Y = targetY;
            scale.ScaleX = scale.ScaleY = targetScale;
            translate.BeginAnimation(TranslateTransform.YProperty,
                new System.Windows.Media.Animation.DoubleAnimation(fromY, targetY, duration)
                { EasingFunction = easing, FillBehavior = System.Windows.Media.Animation.FillBehavior.Stop });
            scale.BeginAnimation(ScaleTransform.ScaleXProperty,
                new System.Windows.Media.Animation.DoubleAnimation(fromScale, targetScale, duration)
                { EasingFunction = easing, FillBehavior = System.Windows.Media.Animation.FillBehavior.Stop });
            scale.BeginAnimation(ScaleTransform.ScaleYProperty,
                new System.Windows.Media.Animation.DoubleAnimation(fromScale, targetScale, duration)
                { EasingFunction = easing, FillBehavior = System.Windows.Media.Animation.FillBehavior.Stop });
        }
    }

    protected override void OnVisualChildrenChanged(DependencyObject visualAdded, DependencyObject visualRemoved)
    {
        base.OnVisualChildrenChanged(visualAdded, visualRemoved);
        if (Tactile3D && TemplatedParent is Button button)
        {
            ApplyDepth3D(button, rebuilding: true);
            Update3DTravel(button);
        }
    }

    double ExtraDepth(double height)
    {
        if (!Tactile3D || !double.IsFinite(height) || !MechanicalKey.Active(appliedOptions)) return 0;
        int basePx = Key3DMetrics.For(appliedOptions).BasePx;
        return Math.Max(0, Math.Min(height - 20, MechanicalKey.Depth(appliedOptions, height, basePx)) - basePx);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var desired = new Size();
        var capSize = new Size(availableSize.Width, availableSize.Height - ExtraDepth(availableSize.Height));
        foreach (UIElement part in InternalChildren)
        {
            part.Measure(part == InternalChildren[0] ? availableSize : capSize);
            desired.Width = Math.Max(desired.Width, part.DesiredSize.Width);
            desired.Height = Math.Max(desired.Height, part.DesiredSize.Height);
        }
        // The keyboard grid allocates each key by weight. A changing skirt or legend
        // must never become a minimum row/column size and move adjacent hit targets.
        if (Tactile3D)
        {
            if (double.IsFinite(availableSize.Width)) desired.Width = 0;
            if (double.IsFinite(availableSize.Height)) desired.Height = 0;
        }
        return desired;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double insetX = 0, insetY = 0;
        var requested = (Size)GetValue(InsetProperty);
        Grid legendsOverlay = InternalChildren.Count > 3 ? InternalChildren[3] as Grid : null;
        TextBlock topLeft = legendsOverlay is { Children: [TextBlock tl, ..] } ? tl : null;
        TextBlock altGr = legendsOverlay is { Children: [_, TextBlock br] } ? br : null;
        if ((requested.Width > 0 || requested.Height > 0) && InternalChildren.Count > 1 && InternalChildren[1] is Border face
            && face.Child is KeyboardKeyLegend { Child: ContentPresenter { Content: string { Length: > 0 } } } legend)
        {
            // Preserve the legend's full-size fit and a pixel of clearance when shrinking the face.
            Thickness border = face.BorderThickness, padding = legend.Margin, shadow = face.Margin;
            double width = legend.NaturalTextSize.Width + border.Left + border.Right + padding.Left + padding.Right
                + face.Padding.Left + face.Padding.Right
                + shadow.Left + shadow.Right;
            double height = legend.NaturalTextSize.Height + border.Top + border.Bottom + padding.Top + padding.Bottom
                + shadow.Top + shadow.Bottom;
            if (topLeft is { Visibility: Visibility.Visible, Text.Length: > 0 })
                height += topLeft.DesiredSize.Height * 0.55;
            if (altGr is { Visibility: Visibility.Visible, Text.Length: > 0 } && legendsOverlay != null)
            {
                double altWidth = altGr.DesiredSize.Width + legendsOverlay.Margin.Right;
                if (legend.HorizontalAlignment == HorizontalAlignment.Left)
                    width += altWidth;
                else
                    width = Math.Max(width, legend.NaturalTextSize.Width + altWidth + border.Left + border.Right + shadow.Left + shadow.Right);
            }
            var dpi = VisualTreeHelper.GetDpi(this);
            double scale = Math.Min(dpi.DpiScaleX, dpi.DpiScaleY);
            // The indicator strip already supplies vertical clearance. Counting
            // both would shrink the user's chosen key gaps at small text sizes.
            double roomX = finalSize.Width - width - 2 / scale;
            double roomY = finalSize.Height - height - Math.Max(2 / scale, face.Padding.Top + face.Padding.Bottom);
            double safeInset = Math.Max(0, Math.Min(roomX, roomY) / 2);
            insetX = Math.Floor(Math.Min(requested.Width, safeInset) * scale) / scale;
            insetY = Math.Floor(Math.Min(requested.Height, safeInset) * scale) / scale;
        }
        var faceBounds = new Rect(insetX, insetY, finalSize.Width - 2 * insetX, finalSize.Height - 2 * insetY);
        var options = appliedOptions;
        bool mechanical = Tactile3D && options.Finish.Profile == KeyProfile.Mechanical;
        double extra = ExtraDepth(faceBounds.Height);
        for (int i = 0; i < InternalChildren.Count; i++)
        {
            var part = InternalChildren[i];
            var bounds = faceBounds;
            if (mechanical && i != 0) bounds.Height -= extra;
            if (Tactile3D && i is 4 or 5 && part.Visibility == Visibility.Visible)
                bounds = MarkBounds(bounds);
            // A wide AltGr glyph can run into the main label on narrow keys. Lift it only
            // when their measured widths no longer fit side by side. Keep the hit area intact.
            if (!mechanical && part is Grid { Children: [TextBlock, TextBlock { Visibility: Visibility.Visible, Text.Length: > 0 } altGrLegend] } overlay
                && InternalChildren.Count > 1 && InternalChildren[1] is Border { Child: KeyboardKeyLegend primary }
                && primary.HorizontalAlignment == HorizontalAlignment.Left
                && primary.DesiredSize.Width + altGrLegend.DesiredSize.Width + overlay.Margin.Right > bounds.Width)
                bounds.Height = Math.Min(bounds.Height, overlay.DesiredSize.Height);
            part.Arrange(bounds);
            if (Tactile3D && part == legendsOverlay && InternalChildren[1] is Border { Child: KeyboardKeyLegend main })
                FitMechanicalLegends(main, legendsOverlay, topLeft, altGr, mechanical, faceBounds);
        }
        return finalSize;
    }

    // Both layers travel with the face. Work in its local coordinates so the
    // animation cannot be counted twice. On very short keys use the remaining
    // pixels at the bottom instead of shrinking the text or painting over it.
    Rect MarkBounds(Rect bounds)
    {
        var face = (Border)InternalChildren[1];
        var legend = (KeyboardKeyLegend)face.Child;
        var text = legend.RenderTransform.TransformBounds(new Rect(legend.RenderSize));
        double textBottom = VisualTreeHelper.GetOffset(legend).Y + text.Bottom;
        double bottom = Math.Min(face.ActualHeight, bounds.Height - face.Margin.Bottom);
        double dpi = VisualTreeHelper.GetDpi(this).DpiScaleY;
        double line = Math.Round(1.5 * dpi) / dpi;
        double top = Math.Max(textBottom, bottom - BottomInset - line);
        return new Rect(bounds.X, bounds.Y + top, bounds.Width, Math.Clamp(bottom - top, 0, line));
    }

    // Use the available face, excluding the slopes. Shift and the main digit share
    // the left column on three-symbol keys. AltGr has its own column even on M.
    // The local transforms sit inside the moving cap, independent of press travel.
    bool fittedLegends;

    void FitMechanicalLegends(KeyboardKeyLegend main, Grid overlay, TextBlock shift,
        TextBlock alt, bool mechanical, Rect face)
    {
        bool hasShift = shift is { Visibility: Visibility.Visible, Text.Length: > 0 };
        bool hasAlt = alt is { Visibility: Visibility.Visible, Text.Length: > 0 };
        if (!mechanical || (!hasShift && !hasAlt))
        {
            // Restore the template triggers (including the normal AltGr offset).
            if (!fittedLegends) return;
            main.ClearValue(RenderTransformProperty);
            shift?.ClearValue(RenderTransformProperty);
            alt?.ClearValue(RenderTransformProperty);
            fittedLegends = false;
            return;
        }

        double width = overlay.RenderSize.Width, height = overlay.RenderSize.Height;
        if (width < 4 || height < 4) return;
        fittedLegends = true;
        double edge = Math.Min(width * .12, Math.Max(1, MechanicalKey.Inset(appliedOptions, face.Width, face.Height)));
        double usable = width - 2 * edge;
        double gap = Math.Min(2, usable * .07);
        double right = width - edge;
        if (hasAlt)
        {
            double column = Math.Min(alt.RenderSize.Width, usable * .50);
            Place(alt, new Rect(right - column, 0, column, height), 1, 1);
            right -= column + gap;
        }
        double left = edge, top = 0;
        if (hasShift)
        {
            if (hasAlt)
            {
                // Text line boxes include leading. Leave the leading at the
                // shared boundary so both glyphs stay legible on short keys.
                double row = Math.Min(shift.RenderSize.Height, height * .48);
                Place(shift, new Rect(left, 0, right - left, row), .5, 0);
                top = row - Math.Min(2, row * .22);
            }
            else
            {
                double column = Math.Min(shift.RenderSize.Width, usable * .45);
                Place(shift, new Rect(left, 0, column, height), 0, 0);
                left += column + gap;
                // Preserve centering for a lone Shift symbol whenever it fits.
                right = Math.Min(right, Math.Max(width - left, left + main.RenderSize.Width));
            }
        }
        // The overlay has a one-unit border, whereas the primary is relative to the face.
        var offset = VisualTreeHelper.GetOffset(overlay) - VisualTreeHelper.GetOffset((Visual)VisualTreeHelper.GetParent(main));
        Place(main, new Rect(left + offset.X, top + offset.Y, right - left, height - top), .5, hasShift ? 1 : .5);

        static void Place(FrameworkElement element, Rect slot, double alignX, double alignY)
        {
            var size = element.RenderSize;
            if (size.Width <= 0 || size.Height <= 0) return;
            double scale = Math.Min(1, Math.Min(slot.Width / size.Width, slot.Height / size.Height));
            var origin = VisualTreeHelper.GetOffset(element);
            double x = slot.X + (slot.Width - size.Width * scale) * alignX - origin.X;
            double y = slot.Y + (slot.Height - size.Height * scale) * alignY - origin.Y;
            if (element.RenderTransform is not MatrixTransform { IsFrozen: false } transform)
                element.RenderTransform = transform = new MatrixTransform();
            transform.Matrix = new Matrix(scale, 0, 0, scale, x, y);
        }
    }
}
