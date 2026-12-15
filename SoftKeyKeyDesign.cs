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
    public static readonly Brush WindowSurface = FrozenBrush(0xF4, 0xF3, 0xEF);
    public static readonly Brush TraySurface = FrozenBrush(0xDF, 0xDE, 0xD8);
    public static readonly Brush LetterFace = FrozenBrush(0xFF, 0xFE, 0xFB);
    public static readonly Brush FunctionFace = FrozenBrush(0xEF, 0xED, 0xE9);
    public static readonly Brush ModifierFace = FrozenBrush(0xEB, 0xEA, 0xE5);
    public static readonly Brush AccentFace = FrozenBrush(0xE0, 0xED, 0xF7);
    public static readonly Brush EnterFace = FrozenBrush(0x20, 0x4D, 0x70);
    public static readonly Brush EnterHover = FrozenBrush(0x17, 0x3F, 0x60);
    public static readonly Brush EnterPressed = FrozenBrush(0x12, 0x33, 0x4E);
    public static readonly Brush EnterBorder = FrozenBrush(0x22, 0x46, 0x65);
    public static readonly Brush Outline = FrozenBrush(0xB0, 0xB3, 0xB2);
    public static readonly Brush Shadow = FrozenBrush(0x9C, 0x9E, 0x9B);
    public static readonly Brush PrimaryText = FrozenBrush(0x20, 0x2B, 0x35);
    public static readonly Brush SecondaryText = FrozenBrush(0x34, 0x46, 0x52);
    public static readonly Brush SlateAccent = FrozenBrush(0x28, 0x58, 0x79);
    public static readonly Brush SlateOutline = FrozenBrush(0x5B, 0x87, 0xA7);
    public static readonly Brush SlateAccentText = FrozenBrush(0x19, 0x49, 0x65);
    public static readonly Brush KeyHover = FrozenBrush(0xE5, 0xEF, 0xF6);
    public static readonly Brush KeyFlash = FrozenBrush(0xC3, 0xD6, 0xE6);
    public static readonly Brush KeyHeld = FrozenBrush(0xD6, 0xE3, 0xEE);
    public static readonly Brush HeldIndicator = FrozenBrush(0xF1, 0xC9, 0x8C);
    public static readonly Brush HeaderHover = FrozenBrush(0xDE, 0xEB, 0xF4);
    public static readonly Brush MutedDivider = FrozenBrush(0xD9, 0xD7, 0xD0);
    public static readonly Brush HoverBorder = FrozenBrush(0x5D, 0x85, 0xA8);
    public static readonly Brush HoverShadow = FrozenBrush(0x7C, 0x9B, 0xB5);
    public static readonly Brush EnterShadow = FrozenBrush(0x19, 0x34, 0x4C);
    public static readonly Brush PressedShadow = FrozenBrush(0x6E, 0x94, 0xB4);
    public static readonly Brush DockCapsuleSurface = FrozenBrush(0xE4, 0xE3, 0xDE);
    public static readonly Brush DockCapsuleBorder = FrozenBrush(0xD4, 0xD3, 0xCE);
    public static readonly Brush StatusReadyDot = FrozenBrush(0x27, 0x5A, 0x3F);
    public static readonly Brush CapsInactiveIndicator = FrozenBrush(0x98, 0x9B, 0x9A);
    public static readonly Brush EmptySuggestionFace = FrozenBrush(0xE0, 0xE9, 0xEF);
    public static readonly Brush TopSuggestionFace = Brushes.White;

    public static readonly DependencyProperty EdgeBrushProperty = DependencyProperty.RegisterAttached(
        "EdgeBrush", typeof(Brush), typeof(SoftKeyKeyDesign), new PropertyMetadata(Shadow));
    public static readonly DependencyProperty KeyDarkSurfaceProperty = DependencyProperty.RegisterAttached(
        "KeyDarkSurface", typeof(bool), typeof(SoftKeyKeyDesign), new PropertyMetadata(false));

    public static readonly Brush KeySheenLightTopBorder = FrozenBrush(0xD9, 0xFF, 0xFF, 0xFF);
    public static readonly Brush KeySheenDarkTopBorder = FrozenBrush(0x38, 0xFF, 0xFF, 0xFF);

    public static readonly Brush CornerLegendStandard = FrozenBrush(0x47, 0x57, 0x68);
    public static readonly Brush CornerLegendHighContrast = FrozenBrush(0x2F, 0x2C, 0x27);
    public static readonly Brush CornerLegendAltGrStandard = FrozenBrush(0x21, 0x5B, 0x86);
    public static readonly Brush CornerLegendAltGrHighContrast = FrozenBrush(0x15, 0x36, 0x52);
    public static readonly Brush CornerLegendMonoStandard = FrozenBrush(0x5A, 0x55, 0x4C);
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
        "TopLeftLegendBrush", typeof(Brush), typeof(SoftKeyKeyDesign), new PropertyMetadata(CornerLegendStandard));
    public static readonly DependencyProperty BottomRightLegendBrushProperty = DependencyProperty.RegisterAttached(
        "BottomRightLegendBrush", typeof(Brush), typeof(SoftKeyKeyDesign), new PropertyMetadata(CornerLegendAltGrStandard));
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

    public static double SnapCornerPixels(double size, double pixelsPerDip, bool roundUp = false)
    {
        if (pixelsPerDip <= 0) return size;
        double px = size * pixelsPerDip;
        return (roundUp ? Math.Ceiling(px - 1e-6) : Math.Round(px, MidpointRounding.AwayFromZero)) / pixelsPerDip;
    }

    public static double ResolveCornerLegendFontSize(string legend, double baseCornerSize, int percent,
        bool highContrast, double maxKeyHeight, double pixelsPerDip)
    {
        if (!HasBoostedCornerSize(legend)) return SnapCornerPixels(baseCornerSize, pixelsPerDip);
        double scale = percent / (double)Settings.DefaultKeyFontSizePercent;
        double boost = (legend == "@" ? AtCornerSize - 11.0 : TildeCornerSize - 11.0) * scale;
        double symbolHeightCap = double.IsFinite(maxKeyHeight)
            ? Math.Max(10.5, maxKeyHeight * (highContrast ? 0.44 : 0.41))
            : double.PositiveInfinity;
        double minSize = legend == "@" ? 11.0 : 11.5;
        double maxSize = (legend == "@" ? AtCornerSize : TildeCornerSize) + (highContrast ? 1.5 : 1.0);
        double resolved = Math.Clamp(Math.Min(baseCornerSize + boost, symbolHeightCap), minSize, maxSize);
        return SnapCornerPixels(resolved, pixelsPerDip, roundUp: true);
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

            double requested = RequestedFontSize;
            double requestedPixels = requested * pixelsPerDip;
            double adjusted = requestedPixels >= 1
                ? Math.Round(requestedPixels, MidpointRounding.AwayFromZero) / pixelsPerDip : requested;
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
