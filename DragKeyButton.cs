using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;

enum DragKeySymbol
{
    AutoClick, RightClick, DoubleClick, LeftDrag, MiddleDrag, Keyboard, WindowHeader, Undock,
    RightDrag, Power, KeyboardToTop, KeyboardToBottom, AutoClickPaused, WindowHeaderHidden
}

// Compact vector-only buttons; names and state remain available to assistive tools.
sealed class DragKeyButton : Button
{
    internal const double DesktopIconSize = 22, SmallDesktopIconSize = 20;
    internal const double SignInIconSize = 26;
    public static readonly CornerRadius FaceCornerRadius = new(5);
    static readonly CornerRadius SignInFaceCornerRadius = new(8);
    static readonly ControlTemplate ButtonTemplate = CreateTemplate(FaceCornerRadius);
    static readonly ControlTemplate SignInButtonTemplate = CreateTemplate(SignInFaceCornerRadius);
    static readonly DependencyProperty FaceInsetProperty = DependencyProperty.Register(
        nameof(FaceInset), typeof(Thickness), typeof(DragKeyButton), new PropertyMetadata(new Thickness()));
    readonly bool signIn;
    DragKeySymbol symbol;
    public Thickness FaceInset => (Thickness)GetValue(FaceInsetProperty);
    public Brush RestingFace { get; }
    public bool IsDragAction => symbol is DragKeySymbol.LeftDrag or DragKeySymbol.MiddleDrag or DragKeySymbol.RightDrag;
    public bool IsClickAction => symbol is DragKeySymbol.RightClick or DragKeySymbol.DoubleClick;

    public DragKeyButton(string label, DragKeySymbol symbol, bool signIn = false)
    {
        this.symbol = symbol;
        this.signIn = signIn;
        FitTarget(DragKeySize.Normal, vertical: false);
        Padding = new Thickness(0);
        BorderThickness = new Thickness(1);
        Focusable = false;
        Cursor = System.Windows.Input.Cursors.Arrow;
        UseLayoutRounding = SnapsToDevicePixels = true;
        Template = signIn ? SignInButtonTemplate : ButtonTemplate;
        RestingFace = FaceFor(symbol, signIn);

        var artwork = CreateSymbol(symbol, followsButtonState: true, signIn: signIn);
        Content = artwork;
        System.Windows.Automation.AutomationProperties.SetName(this, label);
    }

    public static Viewbox CreateSymbol(DragKeySymbol symbol, bool followsButtonState = false, bool signIn = false, bool preview = false)
    {
        bool onAccent = symbol == DragKeySymbol.AutoClick && !signIn && (followsButtonState || preview);
        var artwork = new DragKeyIconImage(symbol, onAccent)
        {
            Width = DragKeySymbols.Width, Height = DragKeySymbols.Height, IsHitTestVisible = false
        };
        if (followsButtonState)
        {
            var style = new Style(typeof(Image));
            style.Setters.Add(new Setter(Image.SourceProperty, DragKeySymbols.Image(symbol, onAccent: onAccent)));
            var paused = new DataTrigger
            {
                Binding = new Binding(nameof(IsEnabled))
                {
                    RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(DragKeyButton), 1)
                },
                Value = false
            };
            paused.Setters.Add(new Setter(Image.SourceProperty, DragKeySymbols.Image(symbol, paused: true)));
            style.Triggers.Add(paused);
            artwork.Style = style;
        }
        else artwork.Source = DragKeySymbols.Image(symbol, onAccent: onAccent);
        double length = signIn ? SignInIconSize : DesktopIconSize;
        return new Viewbox
        {
            Width = length, Height = length, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Child = artwork, IsHitTestVisible = false
        };
    }

    public static void SetIconSize(Viewbox icon, bool small)
    {
        icon.Width = icon.Height = small ? SmallDesktopIconSize : DesktopIconSize;
        var artwork = (DragKeyIconImage)icon.Child;
        artwork.PreferCompactArtwork = small;
        artwork.Width = artwork.Height = small ? DragKeySymbols.CompactCanvasSize : DragKeySymbols.NormalCanvasSize;
        artwork.InvalidateVisual();
    }

    public void FitTarget(DragKeySize size, bool vertical)
    {
        size.FitCell(this, vertical);
        if (signIn || symbol is not (DragKeySymbol.AutoClick or DragKeySymbol.AutoClickPaused
            or DragKeySymbol.RightClick or DragKeySymbol.DoubleClick or DragKeySymbol.LeftDrag
            or DragKeySymbol.RightDrag or DragKeySymbol.MiddleDrag)) return;

        // Use the whole cell for input and keep the visible face at its original size.
        var inset = Margin;
        SetValue(FaceInsetProperty, inset);
        Height += inset.Top + inset.Bottom;
        Margin = new Thickness();
    }

    public void ChangeSymbol(DragKeySymbol symbol)
    {
        if (this.symbol == symbol) return;
        this.symbol = symbol;
        var artwork = CreateSymbol(symbol, followsButtonState: true, signIn: signIn);
        if (((Viewbox)Content).Child is DragKeyIconImage { PreferCompactArtwork: true })
            SetIconSize(artwork, small: true);
        Content = artwork;
    }

    public static Brush FaceFor(DragKeySymbol symbol, bool signIn = false) => symbol switch
    {
        DragKeySymbol.AutoClick when !signIn => SoftKeyKeyDesign.SlateAccent,
        DragKeySymbol.AutoClick or DragKeySymbol.AutoClickPaused => SoftKeyKeyDesign.AccentFace,
        DragKeySymbol.RightClick or DragKeySymbol.DoubleClick or DragKeySymbol.LeftDrag
            or DragKeySymbol.RightDrag or DragKeySymbol.MiddleDrag => SoftKeyKeyDesign.LetterFace,
        _ => SoftKeyKeyDesign.FunctionFace
    };

    static ControlTemplate CreateTemplate(CornerRadius cornerRadius)
    {
        var template = new ControlTemplate(typeof(DragKeyButton));
        var border = new FrameworkElementFactory(typeof(Border), "Frame");
        border.SetValue(Border.CornerRadiusProperty, cornerRadius);
        foreach (var pair in new[]
        {
            (Border.BackgroundProperty, "Background"), (Border.BorderBrushProperty, "BorderBrush"),
            (Border.BorderThicknessProperty, "BorderThickness")
        })
            border.SetBinding(pair.Item1, new System.Windows.Data.Binding(pair.Item2)
            {
                RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)
            });
        var face = new FrameworkElementFactory(typeof(Grid));
        var sheen = new FrameworkElementFactory(typeof(Border), "Sheen");
        sheen.SetValue(Border.CornerRadiusProperty, new CornerRadius(System.Math.Max(0, cornerRadius.TopLeft - 1)));
        sheen.SetValue(Border.BorderThicknessProperty, new Thickness(0, 1, 0, 0));
        sheen.SetValue(Border.BorderBrushProperty, SoftKeyKeyDesign.KeySheenLightTopBorder);
        sheen.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        sheen.SetValue(IsHitTestVisibleProperty, false);
        sheen.SetValue(Border.SnapsToDevicePixelsProperty, true);
        face.AppendChild(sheen);
        var highlight = new FrameworkElementFactory(typeof(Border), "PointerHighlight");
        highlight.SetValue(Border.CornerRadiusProperty, cornerRadius);
        highlight.SetValue(Border.BackgroundProperty, SoftKeyKeyDesign.SlateAccent);
        highlight.SetValue(IsHitTestVisibleProperty, false);
        highlight.SetValue(OpacityProperty, 0d);
        face.AppendChild(highlight);
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        content.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
        content.SetBinding(MarginProperty, new Binding(nameof(Padding)) { RelativeSource = RelativeSource.TemplatedParent });
        face.AppendChild(content);
        var indicator = new FrameworkElementFactory(typeof(System.Windows.Shapes.Ellipse));
        indicator.SetValue(WidthProperty, 4.5);
        indicator.SetValue(HeightProperty, 4.5);
        indicator.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Right);
        indicator.SetValue(VerticalAlignmentProperty, VerticalAlignment.Top);
        indicator.SetValue(MarginProperty, new Thickness(0, 3.5, 3.5, 0));
        indicator.SetValue(IsHitTestVisibleProperty, false);
        indicator.SetValue(System.Windows.Shapes.Shape.FillProperty, new TemplateBindingExtension(SoftKeyKeyDesign.IndicatorBrushProperty));
        face.AppendChild(indicator);
        if (cornerRadius == FaceCornerRadius)
        {
            var mark = new FrameworkElementFactory(typeof(Border), "ActiveMark");
            mark.SetValue(WidthProperty, 14d);
            mark.SetValue(HeightProperty, 2d);
            mark.SetValue(MarginProperty, new Thickness(0));
            mark.SetValue(VerticalAlignmentProperty, VerticalAlignment.Bottom);
            mark.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            mark.SetValue(Border.CornerRadiusProperty, new CornerRadius(1.0));
            mark.SetValue(IsHitTestVisibleProperty, false);
            mark.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(SoftKeyKeyDesign.IndicatorBrushProperty));
            face.AppendChild(mark);
            indicator.SetValue(VisibilityProperty, Visibility.Collapsed);
        }
        border.AppendChild(face);
        var faceWithShadow = SoftKeyKeyDesign.Raised(border, shadowRadius: cornerRadius);
        faceWithShadow.SetBinding(FrameworkElement.MarginProperty, new Binding(nameof(FaceInset))
        {
            RelativeSource = RelativeSource.TemplatedParent
        });
        var target = new FrameworkElementFactory(typeof(Border));
        target.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        target.AppendChild(faceWithShadow);
        template.VisualTree = target;
        var onAccent = new Trigger { Property = BackgroundProperty, Value = SoftKeyKeyDesign.SlateAccent };
        onAccent.Setters.Add(new Setter(Border.BackgroundProperty, Brushes.White, "PointerHighlight"));
        onAccent.Setters.Add(new Setter(Border.BorderBrushProperty, SoftKeyKeyDesign.KeySheenDarkTopBorder, "Sheen"));
        template.Triggers.Add(onAccent);
        template.Triggers.Add(PointerState(IsMouseOverProperty, 0.14));
        template.Triggers.Add(PointerState(ButtonBase.IsPressedProperty, 0.24));
        return template;

        static MultiTrigger PointerState(DependencyProperty property, double opacity)
        {
            var state = new MultiTrigger();
            state.Conditions.Add(new Condition(IsEnabledProperty, true));
            state.Conditions.Add(new Condition(property, true));
            state.Setters.Add(new Setter(Border.BorderBrushProperty, SoftKeyKeyDesign.SlateAccent, "Frame"));
            state.Setters.Add(new Setter(OpacityProperty, opacity, "PointerHighlight"));
            return state;
        }
    }
}
