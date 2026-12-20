using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Media;

// One UI dispatcher per SoftKey process. The sign-in and rescue processes
// never read the desktop preference. No subscriptions to individual windows.
static class SoftKeyTheme
{
    internal static bool Dark { get; private set; }
    static readonly Dictionary<(Color, Color), Tone> tones = new();

    // Binding the color also keeps copies made by WPF templates in sync.
    sealed class Tone(Color light, Color dark) : INotifyPropertyChanged
    {
        internal Color For(bool useDark) => useDark ? dark : light;
        public Color Current => For(Dark);
        internal readonly SolidColorBrush Brush = new();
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

    // The sample can be frozen independently without changing the live palette.
    internal static Brush Sample(Brush brush, bool dark) =>
        BindingOperations.GetBinding(brush, SolidColorBrush.ColorProperty)?.Source is Tone tone
            ? new SolidColorBrush(tone.For(dark)) : brush.CloneCurrentValue();

    internal static void Apply(bool dark)
    {
        if (dark == Dark) return;
        Dark = dark;
        foreach (var tone in new List<Tone>(tones.Values)) tone.Refresh();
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
