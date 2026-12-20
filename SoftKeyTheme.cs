using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Effects;

// One UI dispatcher per SoftKey process. The sign-in and rescue processes
// never read the desktop preference. No subscriptions to individual windows.
static class SoftKeyTheme
{
    internal static bool Dark { get; private set; }
    internal static event Action Changed;
    static readonly Dictionary<(Color, Color), Tone> tones = new();
    static readonly List<OpacityTone> opacityTones = new();

    // Binding the color also keeps copies made by WPF templates in sync.
    sealed class Tone(Color light, Color dark) : INotifyPropertyChanged
    {
        internal Color For(bool useDark) => useDark ? dark : light;
        public Color Current => For(Dark);
        internal readonly SolidColorBrush Brush = new();
        public event PropertyChangedEventHandler PropertyChanged;
        internal void Refresh() => PropertyChanged?.Invoke(this, new(nameof(Current)));
    }

    sealed class OpacityTone(double light, double dark) : INotifyPropertyChanged
    {
        public double Current => Dark ? dark : light;
        public event PropertyChangedEventHandler PropertyChanged;
        internal void Refresh() => PropertyChanged?.Invoke(this, new(nameof(Current)));
    }

    internal static Color Rgb(int rgb) => Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    internal static SolidColorBrush Paint(int light, int dark) => Paint(Rgb(light), Rgb(dark));

    internal static SolidColorBrush Paint(Color light, Color dark)
    {
        if (tones.TryGetValue((light, dark), out var tone)) return tone.Brush;
        tone = new Tone(light, dark);
        BindingOperations.SetBinding(tone.Brush, SolidColorBrush.ColorProperty,
            new Binding(nameof(Tone.Current)) { Source = tone, Mode = BindingMode.OneWay });
        tones.Add((light, dark), tone);
        return tone.Brush;
    }

    internal static DropShadowEffect Shadow(double lightOpacity, double darkOpacity, double blur = 12, double depth = 2)
    {
        var shadowColor = Paint(0x202B35, 0x000000);
        var colorTone = (Tone)BindingOperations.GetBinding(shadowColor, SolidColorBrush.ColorProperty).Source;
        var opacityTone = new OpacityTone(lightOpacity, darkOpacity);
        opacityTones.Add(opacityTone);
        var effect = new DropShadowEffect { BlurRadius = blur, ShadowDepth = depth, Direction = 270 };
        BindingOperations.SetBinding(effect, DropShadowEffect.ColorProperty,
            new Binding(nameof(Tone.Current)) { Source = colorTone, Mode = BindingMode.OneWay });
        BindingOperations.SetBinding(effect, DropShadowEffect.OpacityProperty,
            new Binding(nameof(OpacityTone.Current)) { Source = opacityTone, Mode = BindingMode.OneWay });
        return effect;
    }

    // The sample can be frozen independently without changing the live palette.
    internal static Brush Sample(Brush brush, bool dark) =>
        BindingOperations.GetBinding(brush, SolidColorBrush.ColorProperty)?.Source is Tone tone
            ? new SolidColorBrush(tone.For(dark)) : brush.CloneCurrentValue();

    internal static void Apply(bool dark)
    {
        if (dark == Dark) return;
        Dark = dark;
        foreach (var tone in new List<Tone>(tones.Values)) tone.Refresh();
        foreach (var opacity in new List<OpacityTone>(opacityTones)) opacity.Refresh();
        Changed?.Invoke();
    }

    internal static Settings LoadDesktopPreference()
    {
        try
        {
            if (SoftKeyStorage.Default.ReadCurrent<Settings>("settings.json", out var settings) == JsonFileStorage.ReadResult.Valid)
            {
                Apply(settings.DarkTheme);
                return settings;
            }
        }
        catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex))
        {
            System.Diagnostics.Trace.TraceWarning("Theme preference unavailable ({0}).", ex.GetType().Name);
        }
        return null;
    }
}
