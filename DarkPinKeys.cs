using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

// Visuals only. The original PIN buttons own input, key fitting and click feedback.
static class DarkPinKeys
{
    static SolidColorBrush Solid(int rgb) => Frozen(new SolidColorBrush(SoftKeyTheme.Rgb(rgb)));
    static T Frozen<T>(T value) where T : Freezable { value.Freeze(); return value; }
    static Brush Accent(int rgb) => SoftKeyTheme.Paint(rgb, rgb, ThemeInk.Accent);
    static Brush Rim(int top, int side, int bottom) => Frozen(new LinearGradientBrush
    {
        StartPoint = new Point(.5, 0), EndPoint = new Point(.5, 1),
        GradientStops = {
            new GradientStop(SoftKeyTheme.Rgb(top), 0),
            new GradientStop(SoftKeyTheme.Rgb(side), .3),
            new GradientStop(SoftKeyTheme.Rgb(bottom), 1)
        }
    });

    internal static readonly Brush Tray = Solid(0x12171E), TrayBorder = Solid(0x2A323C);
    static readonly Brush DigitRim = Rim(0x96A4B5, 0x657487, 0x475362);
    static readonly Brush StandardRim = Rim(0x798798, 0x546173, 0x3D4856);
    static readonly Brush MutedRim = Rim(0x606C7B, 0x46505E, 0x343E4A);
    static readonly Brush BackRim = Rim(0x808B99, 0x515E6E, 0x384451);
    static readonly Brush DigitEdge = Solid(0x1C2632), BackEdge = Solid(0x161D26);
    static readonly Brush EnterEdge = Accent(0x134467), EnterRim = Accent(0x428CB6);
    static readonly Brush SoftHover = Accent(0x263E53), Hover = Accent(0x244D6D), ClearHover = Accent(0x305879);
    static readonly Brush SoftPress = Accent(0x204969), Press = Accent(0x124061), ClearPress = Accent(0x0F3550);

    internal static (Brush Face, Brush Outline, Brush Edge) KeyBrushes(Brush normal, bool enter, bool backspace,
        bool hovered, bool pressed)
    {
        var options = SoftKeyTheme.Current.Options;
        if (enter)
        {
            var face = pressed ? SoftKeyKeyDesign.DesktopEnterPressed :
                hovered ? SoftKeyKeyDesign.DesktopEnterHover : SoftKeyKeyDesign.EnterFace;
            return (face, hovered || pressed ? SoftKeyKeyDesign.EnterHoverBorder : EnterRim, EnterEdge);
        }
        if (pressed || hovered)
        {
            var face = options.Feedback switch
            {
                KeyFeedback.Subtle => pressed ? SoftPress : SoftHover,
                KeyFeedback.Clear => pressed ? ClearPress : ClearHover,
                _ => pressed ? Press : Hover
            };
            return (face, SoftKeyKeyDesign.SlateOutline, EnterEdge);
        }
        var rim = backspace ? BackRim : options.Contrast switch
        {
            KeyContrast.Strong => DigitRim,
            KeyContrast.Soft => MutedRim,
            _ => StandardRim
        };
        return (normal, rim, backspace ? BackEdge : DigitEdge);
    }

    internal static ControlTemplate Configure(ControlTemplate template)
    {
        var shadow = Frozen(new DropShadowEffect
        {
            BlurRadius = 4, ShadowDepth = 1.6, Direction = 270, Color = Colors.Black, Opacity = .65
        });
        var matte = Frozen(new LinearGradientBrush(Color.FromArgb(20, 255, 255, 255),
            Color.FromArgb(0, 255, 255, 255), 90));
        var surface = new Trigger { Property = SoftKeyKeyDesign.KeyDarkSurfaceProperty, Value = true };
        void Set(string part, DependencyProperty property, object value) =>
            surface.Setters.Add(new Setter(property, value, part));
        foreach (var part in new[] { "KeyEdge", "KeyFace" })
            Set(part, Border.CornerRadiusProperty, new CornerRadius(8));
        Set("KeyEdge", Border.BorderThicknessProperty, new Thickness(1, 0, 1, 1));
        Set("KeyEdge", Border.BorderBrushProperty, Solid(0x344052));
        Set("KeySheen", Border.CornerRadiusProperty, new CornerRadius(7));
        Set("KeySheen", Border.BackgroundProperty, matte);
        Set("KeySheen", Border.BorderBrushProperty, Frozen(new SolidColorBrush(Color.FromArgb(23, 255, 255, 255))));
        Set("KeyLegend", FrameworkElement.MarginProperty, new Thickness(0, -1.5, 0, -1.5));
        template.Triggers.Add(surface);

        // Move only the face and the highlight. The sum of both margins stays
        // constant so the legend and the button's hit area never resize.
        var pressed = new Trigger { Property = SoftKeyKeyDesign.KeyPressedProperty, Value = true };
        pressed.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 3), "KeyIndicator"));
        var raised = new Trigger { Property = SoftKeyKeyDesign.KeyPressedProperty, Value = false };
        raised.Setters.Add(new Setter(UIElement.EffectProperty, shadow, "KeyEdge"));
        foreach (bool down in new[] { false, true })
        {
            var state = down ? pressed : raised;
            var animation = new Storyboard { FillBehavior = FillBehavior.Stop };
            void Move(string part, int inset)
            {
                var up = new Thickness(inset, inset, inset, inset + 4);
                var depressed = new Thickness(inset, inset + 3, inset, inset + 1);
                state.Setters.Add(new Setter(FrameworkElement.MarginProperty, down ? depressed : up, part));
                var slide = new ThicknessAnimation(down ? up : depressed, down ? depressed : up,
                    TimeSpan.FromMilliseconds(down ? 55 : 85)) { EasingFunction = SoftKeyHoverTransition.Easing() };
                Storyboard.SetTargetName(slide, part);
                Storyboard.SetTargetProperty(slide, new PropertyPath(FrameworkElement.MarginProperty));
                animation.Children.Add(slide);
            }
            Move("KeyFace", 0);
            Move("KeySheen", 1);
            if (SystemParameters.ClientAreaAnimation)
                (down ? pressed.EnterActions : pressed.ExitActions).Add(new BeginStoryboard { Storyboard = animation });
        }
        template.Triggers.Add(raised);
        template.Triggers.Add(pressed);
        return template;
    }
}
