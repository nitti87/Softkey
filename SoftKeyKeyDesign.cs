using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

static class SoftKeyKeyDesign
{
    public const double LegendTextScale = 1.14;
    public static readonly CornerRadius Radius = new(6);
    public static readonly DependencyProperty IndicatorBrushProperty = DependencyProperty.RegisterAttached(
        "IndicatorBrush", typeof(Brush), typeof(SoftKeyKeyDesign), new PropertyMetadata(null));
    public static readonly Brush WindowSurface = SoftKeyTheme.Paint(0xF4F3EF, 0x191D23);
    public static readonly Brush LetterKey = SoftKeyTheme.Paint(0xFDFDFE, 0x252A33, ThemeInk.Letter);
    public static readonly Brush FunctionKey = SoftKeyTheme.Paint(0xDDE0E6, 0x1C2028, ThemeInk.Function);
    public static readonly Brush ModifierKey = SoftKeyTheme.Paint(0xDDE0E6, 0x1C2028, ThemeInk.Modifier);
    public static readonly Brush KeyOutline = SoftKeyTheme.Paint(0xB5BBC4, 0x3F4856, ThemeInk.KeyEdge);
    public static readonly Brush ChassisSurface = SoftKeyTheme.Paint(0xEAECEF, 0x161920, ThemeInk.Chassis);
    public static readonly Brush KeyWellSurface = SoftKeyTheme.Paint(0xC4C9D2, 0x090B0E, ThemeInk.KeyWell);
    public static readonly Brush KeyWellBorder = SoftKeyTheme.Paint(0xAEB5C0, 0x202630, ThemeInk.KeyWellEdge);
    public static readonly Brush KeySkirt = SoftKeyTheme.Paint(0xB6BCC6, 0x0E1116, ThemeInk.KeySkirt);
    public static readonly Brush KeyModSkirt = SoftKeyTheme.Paint(0xA4ABB6, 0x0A0C10, ThemeInk.KeyModSkirt);
    public static readonly Brush EscFace = SoftKeyTheme.Paint(0xC54B3A, 0xB84434, ThemeInk.EscFace);
    public static readonly Brush EscHover = SoftKeyTheme.Paint(0xB03E2E, 0xCA5241);
    public static readonly Brush EscPressed = SoftKeyTheme.Paint(0x933224, 0x993527);
    public static readonly Brush EscSkirt = SoftKeyTheme.Paint(0x822C20, 0x5C1C14, ThemeInk.EscSkirt);
    public static readonly Brush EscBorder = SoftKeyTheme.Paint(0x9E382A, 0xDF7B6D, ThemeInk.EscEdge);
    public static readonly Brush HomingMark = SoftKeyTheme.Paint(0x8F97A3, 0x6A7587, ThemeInk.HomingMark);
    public static readonly Brush KeyPressedCavity = SoftKeyTheme.Paint(Color.FromArgb(0x22, 0x16, 0x1E, 0x26), Color.FromArgb(0x48, 0x00, 0x00, 0x00), ThemeInk.KeyPressedCavity);
    public static readonly Brush TraySurface = SoftKeyTheme.Paint(0xDFDED8, 0x101318);
    public static readonly Brush LetterFace = SoftKeyTheme.Paint(0xFFFEFB, 0x272D36);
    public static readonly Brush FunctionFace = SoftKeyTheme.Paint(0xEFEDE9, 0x1E232B);
    public static readonly Brush ModifierFace = SoftKeyTheme.Paint(0xEBEAE5, 0x212730);
    public static readonly Brush AccentFace = SoftKeyTheme.Paint(0xE0EDF7, 0x213E58, ThemeInk.SecondarySurface);
    public static readonly Brush EnterFace = SoftKeyTheme.Paint(0x204D70, 0x23659A, ThemeInk.Accent);
    // Primary dialog actions share the accent, but key feedback is independent.
    public static readonly Brush DesktopEnterHover = SoftKeyTheme.Paint(0x173F60, 0x2777B3, ThemeInk.EnterHover);
    public static readonly Brush DesktopEnterPressed = SoftKeyTheme.Paint(0x12334E, 0x16456C, ThemeInk.EnterPress);
    public static readonly Brush EnterHover = SoftKeyTheme.Paint(0x173F60, 0x2777B3, ThemeInk.Accent);
    public static readonly Brush EnterPressed = SoftKeyTheme.Paint(0x12334E, 0x16456C, ThemeInk.Accent);
    public static readonly Brush EnterBorder = SoftKeyTheme.Paint(0x224665, 0x5094C7, ThemeInk.Accent);
    public static readonly Brush EnterHoverBorder = SoftKeyTheme.Paint(0x8EC2E7, 0xAFDCFF, ThemeInk.Accent);
    public static readonly Brush EnterPressedBorder = SoftKeyTheme.Paint(0x6799BE, 0x6CB6F0, ThemeInk.Accent);
    public static readonly Brush Outline = SoftKeyTheme.Paint(0xB0B3B2, 0x404957);
    public static readonly Brush Shadow = SoftKeyTheme.Paint(0x9C9E9B, 0x080B0F);
    public static readonly Brush PrimaryText = SoftKeyTheme.Paint(0x202B35, 0xF4F7FA);
    public static readonly Brush SecondaryText = SoftKeyTheme.Paint(0x344652, 0xC6D0DD);
    public static readonly Brush SlateAccent = SoftKeyTheme.Paint(0x285879, 0x4385BD, ThemeInk.Accent);
    public static readonly Brush SlateOutline = SoftKeyTheme.Paint(0x5B87A7, 0x6BAFE5, ThemeInk.Secondary);
    public static readonly Brush SlateAccentText = SoftKeyTheme.Paint(0x194965, 0x96D3FF, ThemeInk.Accent);
    public static readonly Brush KeyHover = SoftKeyTheme.Paint(0xE5EFF6, 0x38414F, ThemeInk.Hover);
    public static readonly Brush KeyFlash = SoftKeyTheme.Paint(0xC3D6E6, 0x225D8E, ThemeInk.Press);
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
    public static readonly Brush HoverBorder = SoftKeyTheme.Paint(0x5D85A8, 0x8394AB, ThemeInk.HoverEdge);
    public static readonly Brush HoverShadow = SoftKeyTheme.Paint(0x7C9BB5, 0x0A0E13, ThemeInk.Accent);
    public static readonly Brush EnterShadow = SoftKeyTheme.Paint(0x19344C, 0x0D2539, ThemeInk.Accent);
    public static readonly Brush PressedShadow = SoftKeyTheme.Paint(0x6E94B4, 0x06111B, ThemeInk.Accent);
    public static readonly Brush DockCapsuleSurface = SoftKeyTheme.Paint(0xE4E3DE, 0x1A1F26);
    public static readonly Brush DockCapsuleBorder = SoftKeyTheme.Paint(0xD4D3CE, 0x363F4B);
    public static readonly Brush StatusReadyDot = SoftKeyTheme.Paint(0x275A3F, 0x51D5A5);
    public static readonly Brush CapsInactiveIndicator = SoftKeyTheme.Paint(0x989B9A, 0x758190);
    public static readonly Brush EmptySuggestionFace = SoftKeyTheme.Paint(0xE0E9EF, 0x1F252E);
    public static readonly Brush EmptySuggestionBorder = SoftKeyTheme.Paint(0xE0E9EF, 0x2E3744);
    public static readonly Brush EmptySuggestionLabel = SoftKeyTheme.Paint(0x194965, 0xB6C2D1, ThemeInk.Accent);
    public static readonly Brush TopSuggestionFace = SoftKeyTheme.Paint(0xFFFFFF, 0x25394B, ThemeInk.Accent);

    public static readonly DependencyProperty EdgeBrushProperty = DependencyProperty.RegisterAttached(
        "EdgeBrush", typeof(Brush), typeof(SoftKeyKeyDesign), new PropertyMetadata(null));
    public static readonly DependencyProperty KeyDarkSurfaceProperty = DependencyProperty.RegisterAttached(
        "KeyDarkSurface", typeof(bool), typeof(SoftKeyKeyDesign), new PropertyMetadata(false));
    public static readonly DependencyProperty KeyHoveredProperty = DependencyProperty.RegisterAttached(
        "KeyHovered", typeof(bool), typeof(SoftKeyKeyDesign), new PropertyMetadata(false));
    public static readonly DependencyProperty KeyPressedProperty = DependencyProperty.RegisterAttached(
        "KeyPressed", typeof(bool), typeof(SoftKeyKeyDesign), new PropertyMetadata(false, OnKeyTravelStateChanged));
    public static readonly DependencyProperty KeyLatchedProperty = DependencyProperty.RegisterAttached(
        "KeyLatched", typeof(bool), typeof(SoftKeyKeyDesign), new PropertyMetadata(false, OnKeyTravelStateChanged));
    public static readonly DependencyProperty HomingKeyProperty = DependencyProperty.RegisterAttached(
        "HomingKey", typeof(bool), typeof(SoftKeyKeyDesign), new PropertyMetadata(false));

    static void OnKeyTravelStateChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is Button { Template: { } template } button
            && template.FindName("KeySurface", button) is KeyboardKeySurface surface
            && surface.Tactile3D)
        {
            surface.Update3DTravel(button);
        }
    }

    public static readonly Brush KeySheenLightTopBorder = SoftKeyTheme.Paint(Color.FromArgb(0xD9, 255, 255, 255), Color.FromArgb(0x22, 255, 255, 255));
    public static readonly Brush KeySheenHoverTopBorder = SoftKeyTheme.Paint(Color.FromArgb(0xE0, 255, 255, 255), Color.FromArgb(0x42, 255, 255, 255));
    public static readonly Brush KeySheenDarkTopBorder = FrozenBrush(0x38, 0xFF, 0xFF, 0xFF);

    public static readonly Brush CornerLegendStandard = SoftKeyTheme.Paint(0x475768, 0xC8D4E1);
    public static readonly Brush CornerLegendHighContrast = SoftKeyTheme.Paint(0x2F2C27, 0xFFFFFF);
    public static readonly Brush CornerLegendAltGrStandard = SoftKeyTheme.Paint(0x215B86, 0x79C2FF, ThemeInk.Accent);
    public static readonly Brush CornerLegendAltGrHighContrast = SoftKeyTheme.Paint(0x153652, 0xC2E6FF, ThemeInk.Accent);
    public static readonly Brush CornerLegendMonoStandard = SoftKeyTheme.Paint(0x5A554C, 0xC8D1DC);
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

    // Two-piece sculpted PBT keycap: outer tapered skirt fills the hit target while the
    // inset concave top face plunges 3.6 px into the cavity without shifting the hitbox.
    public static FrameworkElementFactory RaisedTactile(FrameworkElementFactory cap, FrameworkElementFactory surface)
    {
        surface.SetValue(Panel.BackgroundProperty, Brushes.Transparent);
        var skirt = new FrameworkElementFactory(typeof(Border), "KeyEdge");
        skirt.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(EdgeBrushProperty));
        skirt.SetValue(Border.BorderBrushProperty, Shadow);
        skirt.SetValue(Border.BorderThicknessProperty, new Thickness(0, 0, 0, 1));
        skirt.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
        skirt.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 1, 0, 0));
        skirt.SetValue(UIElement.IsHitTestVisibleProperty, false);
        surface.AppendChild(skirt);
        cap.SetValue(FrameworkElement.MarginProperty, new Thickness(2, 0.5, 2, 4.5));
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

    internal void Update3DTravel(Button button)
    {
        if (!Tactile3D || button == null) return;
        bool isPressed = (bool)button.GetValue(SoftKeyKeyDesign.KeyPressedProperty);
        bool isLatched = !isPressed && (bool)button.GetValue(SoftKeyKeyDesign.KeyLatchedProperty);
        double targetY = isPressed ? 3.6 : isLatched ? 1.8 : 0.0;
        double targetScale = isPressed ? 0.972 : isLatched ? 0.986 : 1.0;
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
            var duration = TimeSpan.FromMilliseconds(plunging ? 55 : 180);
            System.Windows.Media.Animation.IEasingFunction easing = plunging
                ? new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut }
                : new System.Windows.Media.Animation.BackEase { Amplitude = 0.35, EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut };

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
        if (Tactile3D && TemplatedParent is Button button) Update3DTravel(button);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var desired = new Size();
        foreach (UIElement part in InternalChildren)
        {
            part.Measure(availableSize);
            desired.Width = Math.Max(desired.Width, part.DesiredSize.Width);
            desired.Height = Math.Max(desired.Height, part.DesiredSize.Height);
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
            double room = Math.Min(finalSize.Width - width, finalSize.Height - height);
            var dpi = VisualTreeHelper.GetDpi(this);
            double scale = Math.Min(dpi.DpiScaleX, dpi.DpiScaleY);
            double safeInset = Math.Max(0, room / 2 - 1 / scale);
            insetX = Math.Floor(Math.Min(requested.Width, safeInset) * scale) / scale;
            insetY = Math.Floor(Math.Min(requested.Height, safeInset) * scale) / scale;
        }
        var faceBounds = new Rect(insetX, insetY, finalSize.Width - 2 * insetX, finalSize.Height - 2 * insetY);
        foreach (UIElement part in InternalChildren)
        {
            var bounds = faceBounds;
            // A wide AltGr glyph can run into the main label on narrow keys. Lift it only
            // when their measured widths no longer fit side by side. Keep the hit area intact.
            if (part is Grid { Children: [TextBlock, TextBlock { Visibility: Visibility.Visible, Text.Length: > 0 } altGrLegend] } overlay
                && InternalChildren.Count > 1 && InternalChildren[1] is Border { Child: KeyboardKeyLegend primary }
                && primary.HorizontalAlignment == HorizontalAlignment.Left
                && primary.DesiredSize.Width + altGrLegend.DesiredSize.Width + overlay.Margin.Right > bounds.Width)
                bounds.Height = Math.Min(bounds.Height, overlay.DesiredSize.Height);
            part.Arrange(bounds);
        }
        return finalSize;
    }
}
