using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

static partial class StartupChecks
{
    static void ThemeChecks(string output)
    {
        var dir = Directory.CreateTempSubdirectory("SoftKey-theme-");
        var storage = new JsonFileStorage(dir.FullName);
        File.WriteAllText(Path.Combine(dir.FullName, "settings.json"), "{\"AlwaysOnTop\":false,\"DwellMs\":800}");
        var guard = Native.AdditionalInputGuard;
        Native.AdditionalInputGuard = () => false;
        var keyboard = new KeyboardWindow(storage);
        var cfg = Field<Settings>(keyboard, "cfg");
        void Capture(FrameworkElement element, string name)
        {
            if (output != null) Render(element, Path.Combine(output, name + ".png"));
        }
        static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        ThemeWindow Open()
        {
            Click(Field<Button[]>(keyboard, "menuHeaders").Single(b => Equals(b.Content, "Visa")));
            Click(Descendants<Button>(Field<Border>(keyboard, "menuPanel")).Single(b => Equals(b.Content, "Tema…")));
            Pump();
            return Field<ThemeWindow>(keyboard, "themeWindow");
        }
        List<int> Switch(ThemeWindow dialog, bool dark, string button)
        {
            var values = new List<int>();
            Field<RadioButton>(dialog, dark ? "dark" : "light").IsChecked = true;
            Pump(200);
            if (button == "apply" && dark) Capture(dialog, "tema");
            var bar = Field<ProgressBar>(dialog, "progress");
            bar.ValueChanged += (_, e) => values.Add((int)e.NewValue);
            Click(Field<Button>(dialog, button));
            Check(dialog.Saving && bar.IsVisible && bar.Value == 0, "progress is visible before a change");
            dialog.Close();
            Check(dialog.IsVisible && !Field<Button>(dialog, "ok").IsEnabled, "closing and double submission are blocked during a switch");
            bool captured = false;
            for (int i = 0; dialog.Saving && i < 250; i++)
            {
                Pump(20);
                if (dark && !captured && bar.Value == 67)
                {
                    if (output != null) Pump(145);
                    Capture(dialog, "temabyte");
                    captured = true;
                }
            }
            Check(!dialog.Saving, "the theme change has finished");
            return values;
        }
        try
        {
            ShowOffscreen(keyboard);
            Field<DispatcherTimer>(keyboard, "dwellTimer").Stop();
            var size = keyboard.RenderSize;
            var surface = (SolidColorBrush)SoftKeyKeyDesign.WindowSurface;
            var letter = Field<Dictionary<KeyDef, Button>>(keyboard, "btn").Single(pair => pair.Key.Label == "a").Value;
            var sample = (SolidColorBrush)SoftKeyTheme.Sample(SoftKeyKeyDesign.LetterFace, true);
            Check(sample.Color == SoftKeyTheme.Rgb(0x272D36) && ((SolidColorBrush)letter.Background).Color == SoftKeyTheme.Rgb(0xFFFEFB),
                "the sample can draw a dark letter while the real key remains light");
            Check(!cfg.DarkTheme && !SoftKeyTheme.Dark && surface.Color == SoftKeyTheme.Rgb(0xF4F3EF),
                "profiles predating themes keep their light colors");
            var dialog = Open();
            Field<RadioButton>(dialog, "dark").IsChecked = true;
            Pump();
            Check(!SoftKeyTheme.Dark && !cfg.DarkTheme && Field<Button>(dialog, "apply").IsEnabled,
                "preview changes only the sample");
            Click(Field<Button>(dialog, "cancel"));
            Pump();
            Check(!dialog.IsVisible && !storage.Load("settings.json", new Settings()).DarkTheme, "cancel preserves the theme");
            dialog = Open();
            var stages = Switch(dialog, true, "apply");
            Check(stages.SequenceEqual(new[] { 33, 67, 100 }) && dialog.IsVisible && !Field<Button>(dialog, "apply").IsEnabled,
                "Apply reaches 100 percent and keeps the dialog open");
            var persisted = storage.Load("settings.json", new Settings());
            Check(cfg.DarkTheme && persisted.DarkTheme && persisted.DwellMs == 800 && surface.Color == SoftKeyTheme.Rgb(0x191D23),
                "the live window and saved profile use the new palette and retain dwell time");
            Capture(dialog, "morkt-tema");
            var restored = new Settings();
            KeyboardBackupSection.From(persisted).ApplyTo(restored);
            Check(restored.DarkTheme, "keyboard backups retain the theme");
            Click(Field<Button>(dialog, "cancel"));
            Pump();
            Check(keyboard.RenderSize == size && cfg.DarkTheme, "closing after Apply preserves both the theme and keyboard size");
            Check(((SolidColorBrush)letter.Background).Color == sample.Color &&
                ((SolidColorBrush)letter.Foreground).Color == SoftKeyTheme.Rgb(0xF4F7FA),
                "the existing letter key matches the preview after Apply");
            Capture(keyboard, "tangentbord");
            keyboard.EnablePreviewClose();
            keyboard.Close();
            Pump();
            SoftKeyTheme.Apply(false);
            keyboard = new KeyboardWindow(storage);
            cfg = Field<Settings>(keyboard, "cfg");
            ShowOffscreen(keyboard);
            Field<DispatcherTimer>(keyboard, "dwellTimer").Stop();
            Check(SoftKeyTheme.Dark && cfg.DarkTheme && surface.Color == SoftKeyTheme.Rgb(0x191D23),
                "a fresh keyboard restores the dark theme from disk");
            Call(keyboard, "OpenKeyboardSettings");
            Pump();
            var options = Field<KeyboardSettingsWindow>(keyboard, "keyboardSettingsWin");
            Check(options.IsVisible && ((SolidColorBrush)options.Foreground).Color == SoftKeyTheme.Rgb(0xF4F7FA),
                "new settings dialogs use the selected palette");
            Capture(options, "installningar");
            options.Close();
            Pump();
            var failed = Open();
            using (File.Open(Path.Combine(dir.FullName, "settings.json"), FileMode.Open, FileAccess.Read, FileShare.None))
                stages = Switch(failed, false, "ok");
            Check(!stages.Contains(100) && failed.IsVisible && Field<TextBlock>(failed, "error").IsVisible &&
                SoftKeyTheme.Dark && surface.Color == SoftKeyTheme.Rgb(0x191D23) && cfg.DarkTheme &&
                storage.Load("settings.json", new Settings()).DarkTheme,
                "a failed write restores the previous palette and never reports success");
            failed.Close();
            dialog = Open();
            Check(Field<RadioButton>(dialog, "dark").IsChecked == true, "the dialog opens on the applied theme");
            Switch(dialog, false, "ok");
            Pump();
            Check(!dialog.IsVisible && !cfg.DarkTheme && !SoftKeyTheme.Dark && surface.Color == SoftKeyTheme.Rgb(0xF4F3EF)
                && !storage.Load("settings.json", new Settings()).DarkTheme, "OK saves light again and closes");
            Capture(keyboard, "ljust");
        }
        finally
        {
            keyboard.EnablePreviewClose();
            keyboard.Close();
            Native.AdditionalInputGuard = guard;
            SoftKeyTheme.Apply(false);
            dir.Delete(true);
        }
    }
}
