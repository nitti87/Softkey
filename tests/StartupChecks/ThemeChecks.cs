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
            var keys = Field<Dictionary<KeyDef, Button>>(keyboard, "btn");
            var keyA = keys.Single(p => p.Key.Label == "a");
            var keyS = keys.Single(p => p.Key.Label == "s");
            var keyD = keys.Single(p => p.Key.Label == "d");
            var keyEnter = keys.Single(p => p.Key.Label == "Enter");
            var heldShift = keys.First(p => p.Key.Label == "Sft");
            var lockedShift = keys.Last(p => p.Key.Label == "Sft");
            var heldSet = Field<HashSet<KeyDef>>(keyboard, "held");
            var lockedSet = Field<HashSet<KeyDef>>(keyboard, "lockedModifiers");
            Call(keyboard, "UpdateKeyVisual", keyA.Key, true, false);
            Check(((SolidColorBrush)keyA.Value.Background).Color == SoftKeyTheme.Rgb(0x38414F)
                && ((SolidColorBrush)keyA.Value.Foreground).Color == SoftKeyTheme.Rgb(0xFFFFFF)
                && ((SolidColorBrush)keyA.Value.BorderBrush).Color == SoftKeyTheme.Rgb(0x6B788B)
                && (bool)keyA.Value.GetValue(SoftKeyKeyDesign.KeyHoveredProperty),
                "dark mode hover uses Alt C graphite lift with white text and crisp border");
            Call(keyboard, "UpdateKeyVisual", keyS.Key, true, true);
            Check(((SolidColorBrush)keyS.Value.Background).Color == SoftKeyTheme.Rgb(0x225D8E)
                && ((SolidColorBrush)keyS.Value.Foreground).Color == SoftKeyTheme.Rgb(0xFFFFFF)
                && ((SolidColorBrush)keyS.Value.BorderBrush).Color == SoftKeyTheme.Rgb(0x6CB6F0)
                && ((SolidColorBrush)keyS.Value.GetValue(SoftKeyKeyDesign.IndicatorBrushProperty)).Color == SoftKeyTheme.Rgb(0x96D3FF)
                && (bool)keyS.Value.GetValue(SoftKeyKeyDesign.KeyPressedProperty),
                "dark mode click uses Alt C blue confirmation with light indicator and press shift");
            Call(keyboard, "UpdateKeyVisual", keyEnter.Key, true, false);
            Check(((SolidColorBrush)keyEnter.Value.Background).Color == SoftKeyTheme.Rgb(0x3084C4),
                "dark mode Enter hover visibly lifts");
            Call(keyboard, "UpdateKeyVisual", keyEnter.Key, true, true);
            Check(((SolidColorBrush)keyEnter.Value.Background).Color == SoftKeyTheme.Rgb(0x16456C),
                "dark mode Enter pressed deepens clearly");
            Call(keyboard, "UpdateKeyVisual", keyEnter.Key, true, false);
            heldSet.Add(heldShift.Key);
            heldSet.Add(lockedShift.Key);
            lockedSet.Add(lockedShift.Key);
            Call(keyboard, "UpdateKeyVisual", heldShift.Key, false, false);
            Call(keyboard, "UpdateKeyVisual", lockedShift.Key, false, false);
            Call(keyboard, "UpdateKeyVisual", keyD.Key, false, false);
            Capture(keyboard, "tangentbord-hover-klick");
            heldSet.Remove(heldShift.Key);
            heldSet.Remove(lockedShift.Key);
            lockedSet.Remove(lockedShift.Key);
            Call(keyboard, "UpdateKeyVisual", heldShift.Key, false, false);
            Call(keyboard, "UpdateKeyVisual", lockedShift.Key, false, false);
            Call(keyboard, "UpdateKeyVisual", keyA.Key, false, false);
            Call(keyboard, "UpdateKeyVisual", keyS.Key, false, false);
            Call(keyboard, "UpdateKeyVisual", keyEnter.Key, false, false);
            var darkEmoji = EmojiRenderer.Render("😊", 24, 1.0, color: false);
            if (darkEmoji != null)
            {
                var px = new byte[darkEmoji.PixelWidth * darkEmoji.PixelHeight * 4];
                darkEmoji.CopyPixels(px, darkEmoji.PixelWidth * 4, 0);
                int maxRed = 0;
                for (int i = 0; i < px.Length; i += 4)
                    if (px[i + 3] > 200 && px[i + 2] > maxRed) maxRed = px[i + 2];
                Check(maxRed > 200, "monochrome emojis render with light ink in dark mode");
            }
            var edgeCard = new EdgeStartupCard();
            edgeCard.Problem(timedOut: false);
            var edgeTile = Field<Border>(edgeCard, "tile");
            Check(((SolidColorBrush)edgeTile.Background).Color == SoftKeyTheme.Rgb(0x413526),
                "EdgeStartupCard warning tile uses dark amber surface in dark mode");
            var toggle = SoftKeyCheckBox.SettingsRow("Test", "Detail");
            toggle.ApplyTemplate();
            var toggleTrack = (Border)toggle.Template.FindName("Box", toggle);
            Check(((SolidColorBrush)toggleTrack.Background).Color == SoftKeyTheme.Rgb(0x3D4654),
                "SoftKeyCheckBox off track uses dark slate surface in dark mode");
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
            Call(keyboard, "OpenDragKeySettings");
            Pump();
            var dragSettings = Field<DragKeySettingsWindow>(keyboard, "dragKeySettingsWin");
            Capture(dragSettings, "dragkey-installningar-mork");
            var dragTabs = Descendants<TabControl>(dragSettings).Single();
            dragTabs.SelectedIndex = 1;
            Pump(150);
            Capture(dragSettings, "dragkey-panel-mork");
            dragSettings.Close();
            Pump();
            Click(Field<Button[]>(keyboard, "menuHeaders")[0]);
            Pump();
            Capture(Field<Border>(keyboard, "menuPanel"), "arkiv-meny-mork");
            Call(keyboard, "CloseMenu");
            Pump();
            var previewToolbar = new DragKeyWindow(() => { }, () => { }, () => { }, () => { });
            try
            {
                previewToolbar.SetDragOptions(right: true, middle: true);
                previewToolbar.Refresh(true, MouseAction.Drag, dragging: false, actionsAvailable: true);
                ShowOffscreen(previewToolbar);
                Pump();
                Capture(previewToolbar, "dragkey-panel-tillstand-mork");
                previewToolbar.Refresh(true, MouseAction.Right, dragging: false, actionsAvailable: true);
                Pump();
                Capture(previewToolbar, "dragkey-klick-mork");
                previewToolbar.Refresh(false, MouseAction.Left, dragging: false, actionsAvailable: true);
                Pump();
                Capture(previewToolbar, "dragkey-pausad-mork");
            }
            finally { previewToolbar.CloseWithApplication(); }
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
            var lightEmoji = EmojiRenderer.Render("😊", 24, 1.0, color: false);
            if (lightEmoji != null)
            {
                var px = new byte[lightEmoji.PixelWidth * lightEmoji.PixelHeight * 4];
                lightEmoji.CopyPixels(px, lightEmoji.PixelWidth * 4, 0);
                int maxRed = 0;
                for (int i = 0; i < px.Length; i += 4)
                    if (px[i + 3] > 200 && px[i + 2] > maxRed) maxRed = px[i + 2];
                Check(maxRed < 80, "monochrome emojis render with dark ink in light mode");
            }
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
