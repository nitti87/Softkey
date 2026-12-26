using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Threading;

static partial class StartupChecks
{
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int color, int size);

    static void CheckThemeFrame(KeyboardWindow keyboard, int expected)
    {
        Check(keyboard.FrameBorderColor == expected, "keyboard frame color follows the applied theme");
        var handle = new System.Windows.Interop.WindowInteropHelper(keyboard).Handle;
        if (DwmGetWindowAttribute(handle, 34, out int actual, sizeof(int)) == 0)
            Check(actual == expected, "Windows reports the requested keyboard frame color");
        else if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
            Check(Native.ApplyRoundedWindowFrame(handle, expected), "Windows accepts the keyboard border color");
    }

    static void CheckWindowClose(Window window, string output, string name)
    {
        var button = Descendants<Button>(window).Single(b =>
            System.Windows.Automation.AutomationProperties.GetAutomationId(b) == "CloseWindow");
        var face = (Border)button.Template.FindName("CrossFace", button);
        var glyph = (System.Windows.Shapes.Path)button.Template.FindName("CrossGlyph", button);
        string label = $"{name}, dark={SoftKeyTheme.Dark}";
        bool SizeIs(FrameworkElement el, double w, double h) =>
            Math.Abs(el.ActualWidth - w) <= 0.5 && Math.Abs(el.ActualHeight - h) <= 0.5;
        Check(button.IsVisible && SizeIs(button, 46, 36) && SizeIs(face, 40, 26) && SizeIs(glyph, 12, 12)
            && glyph.StrokeThickness == 1.5 && !glyph.IsHitTestVisible && button.InputHitTest(new Point(1, 1)) != null
            && System.Windows.Automation.AutomationProperties.GetName(button) == "Stäng",
            $"shared close glyph, visible face and transparent target in {label}");
        static Color Ink(Brush brush) => ((SolidColorBrush)brush).Color;
        button.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseEnterEvent });
        Pump(200);
        Check(Ink(face.Background) == Ink(SoftKeyButtonDesign.DestructiveFace)
            && Ink(glyph.Stroke) == Colors.White && SizeIs(face, 40, 26), $"red close hover in {label}");
        if (output != null) Render(window, Path.Combine(output, $"{name}-kryss-{(SoftKeyTheme.Dark ? "morkt" : "ljust")}.png"));
        button.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseLeaveEvent });
        Pump(200);
        Check(Ink(face.Background).A == 0 && Ink(glyph.Stroke) == Ink(SoftKeyPopupDesign.PrimaryText),
            $"close returns to rest in {label}");
    }

    static IEnumerable<Color> SymbolColors(Drawing drawing)
    {
        if (drawing is DrawingGroup group)
            return group.Children.SelectMany(SymbolColors);
        if (drawing is ImageDrawing { ImageSource: DrawingImage image })
            return SymbolColors(image.Drawing);
        if (drawing is GeometryDrawing geometry)
            return new[] { geometry.Brush, geometry.Pen?.Brush }.OfType<SolidColorBrush>().Select(b => b.Color);
        return [];
    }

    // Capture the cached desktop artwork at each switch, before applying the next accent.
    static void CaptureSymbolRow(StackPanel column, ThemeAccent accent)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(new TextBlock
        {
            Text = ThemePalette.Name(accent), Width = 92, FontSize = 15, FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center, Foreground = SoftKeyKeyDesign.PrimaryText.CloneCurrentValue()
        });
        foreach (var symbol in new[] { DragKeySymbol.AutoClick, DragKeySymbol.RightClick, DragKeySymbol.DoubleClick,
            DragKeySymbol.LeftDrag, DragKeySymbol.Keyboard, DragKeySymbol.Undock, DragKeySymbol.Power })
            row.Children.Add(new Border
            {
                Margin = new Thickness(3, 0, 3, 0), Padding = new Thickness(7), CornerRadius = DragKeyButton.FaceCornerRadius,
                BorderThickness = new Thickness(1), BorderBrush = SoftKeyKeyDesign.Outline.CloneCurrentValue(),
                Background = DragKeyButton.FaceFor(symbol).CloneCurrentValue(),
                Child = new Image { Source = DragKeySymbols.Image(symbol).CloneCurrentValue() }
            });
        column.Children.Add(new Border { Background = SoftKeyKeyDesign.WindowSurface.CloneCurrentValue(),
            Padding = new Thickness(18, 10, 15, 10), Child = row });
    }

    static void CheckSymbolAccents(string output)
    {
        var original = SoftKeyTheme.Current;
        var sheet = new StackPanel { Orientation = Orientation.Horizontal };
        try
        {
            foreach (bool dark in new[] { false, true })
            {
                SoftKeyTheme.Apply(dark);
                var drag = SymbolColors(DragKeySymbols.Image(DragKeySymbol.LeftDrag).Drawing).ToArray();
                var power = SymbolColors(DragKeySymbols.Image(DragKeySymbol.Power).Drawing).ToArray();
                var disabled = SymbolColors(DragKeySymbols.Image(DragKeySymbol.RightClick, true).Drawing).ToArray();
                var column = new StackPanel();
                sheet.Children.Add(column);
                var rings = new HashSet<Color>();
                var amber = SoftKeyTheme.Rgb(dark ? 0xFFD04F : 0xE49700);
                var wine = SoftKeyTheme.Rgb(dark ? 0xDE4969 : 0xAD1E47);
                foreach (var accent in Enum.GetValues<ThemeAccent>())
                {
                    var choice = new ThemeChoice(dark, new ThemeOptions(false, accent, default, default));
                    var sample = ThemePreview.Draw(choice, new Settings());
                    var before = SymbolColors(sample.Drawing).ToArray();
                    SoftKeyTheme.Apply(choice);
                    if (output != null) CaptureSymbolRow(column, accent);
                    Color ring = ((SolidColorBrush)DragKeySymbols.AutoClickInk).Color;
                    Check(((SolidColorBrush)DragKeySymbols.ClickInk).Color == amber
                        && ((SolidColorBrush)DragKeySymbols.DragInk).Color == wine
                        && sample.IsFrozen && before.Contains(ring) && before.Contains(amber) && before.Contains(wine)
                        && before.SequenceEqual(SymbolColors(sample.Drawing)) && rings.Add(ring),
                        $"pending artwork and applied legend match for {accent}, dark={dark}");
                    foreach (bool compact in new[] { false, true })
                    {
                        bool Shows(DragKeySymbol symbol, Color expected) =>
                            SymbolColors(DragKeySymbols.Image(symbol, compact: compact).Drawing).Contains(expected);
                        Check(Shows(DragKeySymbol.AutoClick, ring) && Shows(DragKeySymbol.AutoClickPaused, ring)
                            && Shows(DragKeySymbol.Undock, ring) && Shows(DragKeySymbol.RightClick, amber)
                            && Shows(DragKeySymbol.DoubleClick, amber) && Shows(DragKeySymbol.LeftDrag, wine)
                            && Shows(DragKeySymbol.RightDrag, wine) && Shows(DragKeySymbol.MiddleDrag, wine),
                            $"cached symbols follow {accent}, dark={dark}, compact={compact}");
                    }
                    Check(drag.SequenceEqual(SymbolColors(DragKeySymbols.Image(DragKeySymbol.LeftDrag).Drawing))
                        && power.SequenceEqual(SymbolColors(DragKeySymbols.Image(DragKeySymbol.Power).Drawing))
                        && disabled.SequenceEqual(SymbolColors(DragKeySymbols.Image(DragKeySymbol.RightClick, true).Drawing)),
                        $"drag, power and disabled symbols preserve their meanings for {accent}, dark={dark}");
                }
            }
        }
        finally { SoftKeyTheme.Apply(original); }
        if (output != null)
        {
            sheet.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            sheet.Arrange(new Rect(sheet.DesiredSize));
            Render(sheet, Path.Combine(output, "ikonfarger.png"));
        }
    }

    static void CheckInstallPalette(string output)
    {
        string[] fields = ["9", new string('a', 40), "8", "17", "123", "50", "60", "488"];
        string[] main = [SoftKeyUpdateInstaller.ApplyArgument, .. fields];
        string[] staged = [SoftKeyUpdateInstaller.StagedArgument, .. fields, "test-cache"];
        const string dark = SoftKeyUpdateInstaller.DarkArgument;
        Check(SoftKeyUpdateInstaller.TryParseRequest(main, false, out var light) && !light.Dark
            && SoftKeyUpdateInstaller.TryParseRequest([.. main, dark], false, out var first) && first.Dark,
            "the updater accepts both legacy and dark desktop requests");
        Check(!SoftKeyUpdateInstaller.TryParseRequest([.. main, "--other"], false, out _)
            && !SoftKeyUpdateInstaller.TryParseRequest([.. staged, dark, dark], true, out _),
            "unknown and repeated installer options are rejected");
        var copper = new SignInThemeSettings(true, ThemeAccent.Copper, KeyContrast.Soft, KeyFeedback.Subtle);
        string flag = SoftKeyUpdateInstaller.ThemeArgument(copper);
        Check(SoftKeyUpdateInstaller.TryParseRequest([.. main, flag], false, out var firstStage)
            && firstStage.Theme == copper && firstStage.Dark
            && SoftKeyUpdateInstaller.TryParseRequest([.. staged, SoftKeyUpdateInstaller.ThemeArgument(firstStage.Theme.Value)], true, out var secondStage)
            && secondStage.Theme == copper && secondStage.CacheDirectory == "test-cache",
            "both update stages retain the desktop theme without reading an administrator profile");
        var highBit = new SignInThemeSettings(true, ThemeAccent.Copper, KeyContrast.Standard, KeyFeedback.Subtle,
            Style: KeyboardStyle.Obsidian, Depth3D: 50,
            Finish: new KeyFinish(KeyProfile.Mechanical, Shadow: 100, Rounding: 60, Dish: 100));
        string highBitFlag = SoftKeyUpdateInstaller.ThemeArgument(highBit);
        string legacySignedFlag = "--theme=" + highBit.Encode().ToString(System.Globalization.CultureInfo.InvariantCulture);
        Check(highBit.Encode() < 0 && !highBitFlag.StartsWith("--theme=-", StringComparison.Ordinal)
            && SoftKeyUpdateInstaller.TryParseRequest([.. main, highBitFlag], false, out var hb1)
            && hb1.Theme == highBit
            && SoftKeyUpdateInstaller.TryParseRequest([.. staged, SoftKeyUpdateInstaller.ThemeArgument(hb1.Theme.Value)], true, out var hb2)
            && hb2.Theme == highBit
            && SoftKeyUpdateInstaller.TryParseRequest([.. main, legacySignedFlag], false, out var legacyHb)
            && legacyHb.Theme == highBit,
            "both update stages accept unsigned and legacy signed high-bit Finish values such as Dish=100");
        Check(new[] { "--theme=0", "--theme=4110", "--theme=8192", "--theme=-1", "--theme=04096", "--theme=4096x" }
            .All(bad => SoftKeyUpdateInstaller.TryParseRequest([.. staged, bad], true, out var fallback)
                && fallback.Theme == null && !fallback.Dark && fallback.CacheDirectory == "test-cache")
            && !SoftKeyUpdateInstaller.TryParseRequest([.. main, dark, flag], false, out _),
            "unrecognized theme payloads fall back to default appearance while conflicting flags are still rejected");
        foreach (bool darkMode in new[] { false, true })
        foreach (var style in Enum.GetValues<KeyboardStyle>())
        foreach (var profile in Enum.GetValues<KeyProfile>())
        foreach (int depth in new[] { 0, 60, 100 })
        foreach (var finish in new[]
        {
            new KeyFinish(profile),
            new KeyFinish(profile, 0, 0, 0, 0).Validated(),
            new KeyFinish(profile, 100, 100, 100, 100).Validated()
        })
        {
            var combo = new SignInThemeSettings(darkMode, ThemeAccent.Copper, KeyContrast.Strong, KeyFeedback.Clear,
                Style: style, Depth3D: depth == 60 ? null : depth, Finish: finish);
            string comboFlag = SoftKeyUpdateInstaller.ThemeArgument(combo);
            Check(SoftKeyUpdateInstaller.TryParseRequest([.. main, comboFlag], false, out var r1) && r1.Theme == combo
                && SoftKeyUpdateInstaller.TryParseRequest([.. staged, SoftKeyUpdateInstaller.ThemeArgument(r1.Theme.Value)], true, out var r2)
                && r2.Theme == combo,
                $"updater round-trips extreme theme {style}/{profile}/dark={darkMode}/depth={depth}/{finish}");
        }
        if (SoftKeyUpdateInstaller.TryParseRequest([.. staged, "--theme=invalid"], true, out var fallbackReq))
        {
            var (fallbackWindow, fallbackProgress) = SoftKeyUpdateInstaller.CreateProgressWindow(fallbackReq);
            try
            {
                ShowOffscreen(fallbackWindow);
                Pump();
                Check(!SoftKeyTheme.Dark && ((SolidColorBrush)fallbackProgress.Content.Background).Color == SoftKeyTheme.Rgb(0xFFFEFB),
                    "fallback progress window renders safely with the default light theme");
            }
            finally { fallbackWindow.Close(); }
        }
        foreach (string option in new[] { dark, flag, "" })
        {
            bool useDark = option.Length > 0;
            string[] arguments = useDark ? [.. staged, option] : staged;
            Check(SoftKeyUpdateInstaller.TryParseRequest(arguments, true, out var request)
                && request.Dark == useDark && request.CacheDirectory == "test-cache",
                "the staged request preserves the palette and cache argument");
            var (window, progress) = SoftKeyUpdateInstaller.CreateProgressWindow(request);
            try
            {
                ShowOffscreen(window);
                progress.Show(new SoftKeyUpdates.Progress(78, "Installerar uppdateringen", "SoftKey.dll"));
                Pump();
                Check(((SolidColorBrush)progress.Content.Background).Color == SoftKeyTheme.Rgb(useDark ? 0x272D36 : 0xFFFEFB)
                    && Field<ProgressBar>(progress, "bar").Value == 78 && SoftKeyTheme.Dark == useDark,
                    "the actual installer progress window uses the requested theme while reporting progress");
                if (option == flag)
                    Check(SoftKeyTheme.Current == ThemeChoice.From(copper), "installer window uses the full copper palette");
                if (output != null) Render(window, Path.Combine(output, option == flag ? "uppdatering-koppar.png"
                    : useDark ? "uppdatering.png" : "uppdatering-ljust.png"));
            }
            finally { window.Close(); }
        }
    }

    static void CheckPinDepth(KeyboardWindow keyboard, Button digit, Action<FrameworkElement, string> capture)
    {
        var tray = (Border)Field<Border>(keyboard, "signInPinPanel").Child;
        var keys = Descendants<Button>(tray).ToArray();
        var sourceKeys = Field<Dictionary<KeyDef, Button>>(keyboard, "btn").Keys;
        var original = SoftKeyTheme.Current;
        var targets = keys.Select(k => new Rect(k.TranslatePoint(default, keyboard), k.RenderSize)).ToArray();
        bool SameTargets() => targets.SequenceEqual(keys.Select(k => new Rect(k.TranslatePoint(default, keyboard), k.RenderSize)));
        Border Part(Button b, string name) => (Border)b.Template.FindName(name, b);
        Color Face(Button b) => ((SolidColorBrush)b.Background).Color;
        void Feedback(string label, bool hover, bool down) =>
            Call(keyboard, "UpdatePinKeyVisual", sourceKeys.Single(k => k.Label == label), hover, down);
        Check(keys.Length == 12 && keys.All(k => Part(k, "KeyFace").Margin.Bottom == 4
            && Part(k, "KeyEdge").Effect != null && Part(k, "KeyFace").CornerRadius.TopLeft == 8)
            && tray.Background == DarkPinKeys.Tray, "all dark PIN keys share the raised matte profile");
        foreach (var label in new[] { "1", "BkSp", "Enter" })
        {
            var button = keys.Single(k => System.Windows.Automation.AutomationProperties.GetName(k) ==
                (label == "BkSp" ? "Backsteg" : label));
            var face = Part(button, "KeyFace");
            var resting = Face(button);
            var size = face.RenderSize;
            Feedback(label, true, false);
            Pump(220);
            var hover = Face(button);
            Check(hover != resting && face.Margin.Top == 0 && SameTargets(), $"dark PIN {label} hover keeps its height");
            if (button == digit) capture(keyboard, "pin-dark-hover");
            Feedback(label, true, true);
            Pump(130);
            Check(Face(button) != hover && face.Margin == new Thickness(0, 3, 0, 1)
                && face.RenderSize == size && SameTargets() && Part(button, "KeyEdge").Effect == null,
                $"dark PIN {label} sinks without changing hit areas or legend space");
            if (button == digit) capture(keyboard, "pin-dark-pressed");
            Feedback(label, false, false);
            Pump(220);
            Check(Face(button) == resting && face.Margin.Bottom == 4 && SameTargets(),
                $"dark PIN {label} returns to its raised position");
        }
        var colors = new HashSet<Color>();
        foreach (var accent in Enum.GetValues<ThemeAccent>())
        {
            SoftKeyTheme.Apply(new ThemeChoice(true, original.Options with { Accent = accent }));
            Feedback("1", true, false);
            Pump(220);
            Check(colors.Add(Face(digit)) && digit.BorderBrush == SoftKeyKeyDesign.SlateOutline && SameTargets(),
                $"dark PIN hover follows {accent} without moving buttons");
            Feedback("1", false, false);
        }
        SoftKeyTheme.Apply(false);
        Pump(220);
        Check(Part(digit, "KeyFace").Margin.Bottom == 3 && tray.Background == SoftKeyKeyDesign.TraySurface
            && digit.BorderBrush == SoftKeyKeyDesign.KeyOutline && SameTargets(), "live light PIN view restores the original profile");
        SoftKeyTheme.Apply(original);
        Pump(220);
        Check(Part(digit, "KeyFace").Margin.Bottom == 4 && tray.Background == DarkPinKeys.Tray
            && SameTargets(), "live dark PIN view restores matte keys with the same targets");
    }

    static void CheckSignInSync(string output)
    {
        var settings = new Settings { AlwaysOnTop = false, DarkTheme = true,
            Appearance = new ThemeOptions(false, ThemeAccent.Copper, KeyContrast.Soft, KeyFeedback.Subtle) };
        var choice = ThemeChoice.From(settings);
        SoftKeyTheme.Apply(choice);
        SignInThemeSettings? installed = null;
        int writes = 0;
        Task<bool> Save(ThemeChoice value)
        {
            if (++writes == 1) throw new InvalidOperationException("Avbrutet i Windows.");
            installed = value.ToSignIn();
            return Task.FromResult(true);
        }
        ThemeWindow Open()
        {
            var window = new ThemeWindow(settings, Save, () => installed);
            ShowOffscreen(window);
            Pump(180);
            return window;
        }
        void Commit(ThemeWindow dialog)
        {
            Field<Button>(dialog, "apply").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            for (int i = 0; dialog.Saving && i < 250; i++) Pump(20);
        }
        var first = Open();
        Check(Field<Button>(first, "apply").IsEnabled && Field<TextBlock>(first, "syncHint").IsVisible,
            "a missing Windows snapshot enables Apply without toggling any setting");
        if (output != null) Render(first, Path.Combine(output, "synka-inloggning.png"));
        Commit(first);
        Check(first.IsVisible && Field<TextBlock>(first, "error").IsVisible && installed == null
            && SoftKeyTheme.Current == choice, "a declined sign-in write preserves the desktop theme");
        first.Close();
        var retry = Open();
        Check(Field<Button>(retry, "apply").IsEnabled, "closing the dialog does not forget a pending sign-in sync");
        Commit(retry);
        Check(writes == 2 && installed == choice.ToSignIn() && !Field<Button>(retry, "apply").IsEnabled
            && !Field<TextBlock>(retry, "syncHint").IsVisible, "successful repair verifies the snapshot and clears the notice");
        if (output != null) Render(retry, Path.Combine(output, "tema-koppar.png"));
        retry.Close();
        installed = choice.ToSignIn() with { Accent = ThemeAccent.Petrol };
        var stale = Open();
        Check(Field<Button>(stale, "apply").IsEnabled, "a stale accent is detected independently of dark mode");
        stale.Close();
        var followSettings = new Settings { AlwaysOnTop = false, DarkTheme = false,
            Appearance = new ThemeOptions(FollowWindows: true, ThemeAccent.Copper, KeyContrast.Strong, KeyFeedback.Clear) };
        var followChoice = ThemeChoice.From(followSettings).Resolve();
        SoftKeyTheme.Apply(followChoice);
        bool resolvedDark = followChoice.Dark;
        var resolvedAccent = followChoice.Options.Accent;
        var otherAccent = resolvedAccent == ThemeAccent.Petrol ? ThemeAccent.Lavender : ThemeAccent.Petrol;
        SignInThemeSettings? followInstalled = new SignInThemeSettings(!resolvedDark, otherAccent, KeyContrast.Strong, KeyFeedback.Clear, FollowWindows: true);
        bool? liveDark = resolvedDark;
        ThemeAccent? liveAccent = resolvedAccent;
        var syncedFollow = new ThemeWindow(followSettings, _ => Task.FromResult(true), () => followInstalled, () => liveDark, () => liveAccent);
        ShowOffscreen(syncedFollow);
        Pump(180);
        var followAccentRadios = Descendants<RadioButton>(syncedFollow).Where(r => r.GroupName == "ThemeAccent").ToArray();
        Check(!Field<Button>(syncedFollow, "apply").IsEnabled && !Field<TextBlock>(syncedFollow, "syncHint").IsVisible
            && followAccentRadios.Length == 5
            && followAccentRadios.All(r => !r.IsEnabled)
            && Equals(followAccentRadios.Single(r => r.IsChecked == true).Tag, resolvedAccent)
            && Field<TextBlock>(syncedFollow, "accentSubtitle").Text == "Följer Windows-accentfärg",
            "Follow Windows keeps Apply disabled when LiveTheme matches Windows mode and accent, disables manual chips and highlights the mapped Windows accent");
        if (output != null) Render(syncedFollow, Path.Combine(output, "tema-folj-windows.png"));
        Field<RadioButton>(syncedFollow, resolvedDark ? "light" : "dark").IsChecked = true;
        Pump(150);
        Check(followAccentRadios.All(r => r.IsEnabled)
            && Equals(followAccentRadios.Single(r => r.IsChecked == true).Tag, ThemeAccent.Copper)
            && Field<TextBlock>(syncedFollow, "accentSubtitle").Text == "Primärfärg och sekundärfärg",
            "leaving Follow Windows re-enables manual accent chips and restores the saved manual accent");
        syncedFollow.Close();
        liveDark = !resolvedDark;
        var driftedFollow = new ThemeWindow(followSettings, _ => Task.FromResult(true), () => followInstalled, () => liveDark, () => liveAccent);
        ShowOffscreen(driftedFollow);
        Pump(150);
        Check(Field<Button>(driftedFollow, "apply").IsEnabled && Field<TextBlock>(driftedFollow, "syncHint").IsVisible,
            "Follow Windows enables Apply when LiveTheme\\Dark differs from the current Windows mode");
        driftedFollow.Close();
        liveDark = resolvedDark;
        liveAccent = otherAccent;
        var driftedAccent = new ThemeWindow(followSettings, _ => Task.FromResult(true), () => followInstalled, () => liveDark, () => liveAccent);
        ShowOffscreen(driftedAccent);
        Pump(150);
        Check(Field<Button>(driftedAccent, "apply").IsEnabled && Field<TextBlock>(driftedAccent, "syncHint").IsVisible,
            "Follow Windows enables Apply when LiveTheme\\Accent differs from the current Windows accent");
        driftedAccent.Close();
        liveDark = null;
        liveAccent = null;
        var missingLiveFollow = new ThemeWindow(followSettings, _ => Task.FromResult(true), () => followInstalled, () => liveDark, () => liveAccent);
        ShowOffscreen(missingLiveFollow);
        Pump(150);
        Check(Field<Button>(missingLiveFollow, "apply").IsEnabled && Field<TextBlock>(missingLiveFollow, "syncHint").IsVisible,
            "Follow Windows enables Apply when LiveTheme values are missing");
        missingLiveFollow.Close();
        SoftKeyTheme.Apply(false);
    }

    static void CheckMechanicalPreview(string output)
    {
        var sample = new ThemeSamples();
        var options = new ThemeOptions(false, ThemeAccent.Copper, KeyContrast.Standard, KeyFeedback.Subtle,
            Depth3D: 70, Finish: new KeyFinish(KeyProfile.Mechanical));
        var cfg = new Settings();
        foreach (bool dark in new[] { false, true })
        {
            sample.Show(1, new ThemeChoice(dark, options), cfg);
            sample.Stop();
            sample.Measure(new Size(519, 130));
            sample.Arrange(new Rect(0, 0, 519, 130));
            Check(Descendants<TextBlock>(sample).Select(t => t.Text).Take(5).SequenceEqual(new[] { "Esc", "F", "2", "Caps", "Enter" })
                || Descendants<TextBlock>(sample).Select(t => t.Text).Take(6).SequenceEqual(new[] { "Esc", "F", "2", "@", "Caps", "Enter" }),
                $"mechanical preview shows the complete Swedish row, dark={dark}");
            if (output != null) Render(sample, Path.Combine(output, dark ? "mekanisk-mork.png" : "mekanisk-ljus.png"));
        }
        Check(MechanicalKey.Inset(options, 80, 96) == MechanicalKey.Inset(options, 174, 96)
            && Math.Abs(MechanicalKey.Depth(options, 96, 4) - 21) < 1
            && !MechanicalKey.Active(options with { Depth3D = 0 }), "reference bevel uses equal sides and a proportional front wall");
        CheckMechanicalLighting(options);
    }

    static void CheckMechanicalLighting(ThemeOptions options)
    {
        // Sample actual composited pixels at the compact Tab size, without legend ink.
        const int width = 49, height = 30;
        byte[] Draw(Brush wall, Brush face)
        {
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                MechanicalKey.Draw(dc, new Rect(0, 0, width, height), options, true, wall, null);
                double front = Math.Round(MechanicalKey.Depth(options, height, 0));
                MechanicalKey.Draw(dc, new Rect(0, 0, width, height - front), options, false, face, null);
            }
            var target = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            target.Render(visual);
            var pixels = new byte[width * height * 4];
            target.CopyPixels(pixels, width * 4, 0);
            return pixels;
        }

        foreach (bool dark in new[] { true, false })
        {
            var theme = new ThemeChoice(dark, options);
            Brush Ink(Brush brush) => SoftKeyTheme.Sample(brush, theme);
            foreach (var (label, wall, face) in new[]
            {
                ("Tab", SoftKeyKeyDesign.KeyModSkirt, SoftKeyKeyDesign.ModifierKey),
                ("Q", SoftKeyKeyDesign.KeySkirt, SoftKeyKeyDesign.LetterKey),
                ("Enter", SoftKeyKeyDesign.EnterShadow, SoftKeyKeyDesign.EnterFace),
                ("Esc", SoftKeyKeyDesign.EscSkirt, SoftKeyKeyDesign.EscFace)
            })
            {
                var pixels = Draw(Ink(wall), Ink(face));
                double Luma(int x, int y)
                {
                    int i = 4 * (y * width + x);
                    return .2126 * pixels[i+2] + .7152 * pixels[i+1] + .0722 * pixels[i];
                }
                Check(Luma(24, 20) > Luma(24, 25) + 10 && Luma(1, 12) > Luma(47, 12) + 5,
                    $"{label} has a distinct front and consistent side lighting, dark={dark}");
            }
        }
        // A one-step colour change used to toggle the entire shading model.
        var a = new SolidColorBrush(Color.FromRgb(164, 164, 164));
        var b = new SolidColorBrush(Color.FromRgb(165, 165, 165));
        Check(Draw(a, a).Zip(Draw(b, b), (x, y) => Math.Abs(x - y)).Max() <= 5,
            "small colour changes preserve the mechanical bevel and dish");
    }

    static void CheckMechanicalLayout()
    {
        var saved = SoftKeyTheme.Current;
        var folder = Directory.CreateTempSubdirectory("SoftKey-mechanical-");
        var storage = new JsonFileStorage(folder.FullName);
        var settings = new Settings
        {
            AlwaysOnTop = false, AutoClick = false, WindowWidth = 1, WindowHeight = 1,
            KeyFontSizePercent = Settings.MaxKeyFontSizePercent,
            HorizontalKeyGap = Settings.MaxKeyGap, VerticalKeyGap = Settings.MaxKeyGap,
            DragKeyPlacement = DragKeyPlacement.Top
        };
        File.WriteAllText(Path.Combine(folder.FullName, "settings.json"), System.Text.Json.JsonSerializer.Serialize(settings));
        var keyboard = new KeyboardWindow(storage);
        try
        {
            ShowOffscreen(keyboard);
            Field<DispatcherTimer>(keyboard, "dwellTimer").Stop();
            Pump(180);
            var keys = Field<Dictionary<KeyDef, Button>>(keyboard, "btn").Where(k => k.Value.IsVisible).ToArray();
            Button Key(string label) => keys.Single(k => k.Key.Label == label).Value;
            Rect Hit(Button b) => new Rect(b.TranslatePoint(default, keyboard), b.RenderSize);
            var options = new ThemeOptions(false, ThemeAccent.Copper, KeyContrast.Standard, KeyFeedback.Subtle,
                Finish: new KeyFinish(KeyProfile.Mechanical));
            void Apply(bool dark, int depth)
            {
                SoftKeyTheme.Apply(new ThemeChoice(dark, options with { Depth3D = depth }));
                keyboard.UpdateLayout();
            }
            // Supply the Swedish symbols even when the runner uses an English layout.
            var symbols = new[] { (Key("2"), "@"), (Key("5"), "€"), (Key("e"), "€"), (Key("m"), "µ") };
            foreach (var (key, alt) in symbols)
            {
                string shift = key == Key("2") ? "\"" : key == Key("5") ? "%" : null;
                key.SetValue(SoftKeyKeyDesign.TopLeftLegendProperty, shift);
                key.SetValue(SoftKeyKeyDesign.BottomRightLegendProperty, alt);
                key.SetValue(SoftKeyKeyDesign.CornerLegendLayoutModeProperty, shift == null ? 3 : 4);
                KeyboardWindow.SetKeyLegendSize(key, 13, 125, maxKeyHeight: key.ActualHeight);
            }
            foreach (bool dark in new[] { true, false })
            {
                Apply(dark, 70);
                var hits = keys.Select(k => Hit(k.Value)).ToArray();
                for (int depth = 0; depth <= 100; depth += 10)
                {
                    Apply(dark, depth);
                    Check(keys.Select(k => Hit(k.Value)).SequenceEqual(hits),
                        $"all compact key hit targets remain stable at {depth}%, dark={dark}");
                    foreach (var (key, alt) in symbols)
                    {
                        Rect Box(string name)
                        {
                            var part = (FrameworkElement)key.Template.FindName(name, key);
                            return part.TransformToAncestor(key).TransformBounds(new Rect(part.RenderSize));
                        }
                        var main = Box("KeyLegendContent");
                        var right = Box("BottomRightLegend");
                        bool clear = right.Width > 0 && main.Width > 0 && right.Left > main.Right
                            && new Rect(key.RenderSize).Contains(right);
                        if (key.GetValue(SoftKeyKeyDesign.TopLeftLegendProperty) is string)
                        {
                            var top = Box("TopLeftLegend");
                            // Exclude the blank leading shared by adjacent lines.
                            clear &= top.Height > 0 && top.Bottom <= main.Top + 2.1 && top.Right < right.Left;
                        }
                        Check(clear, $"separate {key.Content} and {alt} at {depth}%, dark={dark}");
                    }
                }
            }
            keyboard.Width = 1100;
            keyboard.Height = 472;
            Pump(150);
            var k = Key("k");
            var cap = (Border)k.Template.FindName("KeyFace", k);
            var skirt = (Border)k.Template.FindName("KeyEdge", k);
            var surface = (KeyboardKeySurface)k.Template.FindName("KeySurface", k);
            foreach (int depth in new[] { 60, 70, 80, 90, 70, 60 })
            {
                Apply(true, depth);
                double front = skirt.ActualHeight - cap.ActualHeight;
                surface.InvalidateArrange();
                keyboard.UpdateLayout();
                Check(front == skirt.ActualHeight - cap.ActualHeight
                    && Math.Abs(front - MechanicalKey.Depth(options with { Depth3D = depth }, skirt.ActualHeight, 0)) <= 1,
                    $"mechanical depth {depth}% takes effect immediately without resizing");
            }
        }
        finally
        {
            keyboard.EnablePreviewClose();
            keyboard.Close();
            SoftKeyTheme.Apply(saved);
            folder.Delete(true);
        }
    }

    static void ThemeChecks(string output)
    {
        CheckMechanicalPreview(output);
        CheckInstallPalette(output);
        CheckSignInSync(output);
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
        void CheckMenuAndDialogIcons()
        {
            static Color ColorOf(Brush brush) => ((SolidColorBrush)brush).Color;
            var applied = SoftKeyTheme.Current;
            Color accent = ColorOf(SoftKeyPopupDesign.IconAccent);
            void ForEachPalette(Action<ThemeChoice, Color> inspect)
            {
                try
                {
                    foreach (bool dark in new[] { false, true })
                    foreach (var color in Enum.GetValues<ThemeAccent>())
                    {
                        var choice = new ThemeChoice(dark, applied.Options with { Accent = color });
                        SoftKeyTheme.Apply(choice);
                        Pump();
                        inspect(choice, ColorOf(SoftKeyPopupDesign.IconAccent));
                    }
                }
                finally { SoftKeyTheme.Apply(applied); Pump(); }
            }
            var expectedCount = new[] { 5, 3, 2, 2 };
            var headers = Field<Button[]>(keyboard, "menuHeaders");
            var panel = Field<Border>(keyboard, "menuPanel");
            for (int i = 0; i < headers.Length; i++)
            {
                Click(headers[i]);
                Pump(170);
                var icons = Descendants<Control>(panel)
                    .Select(c => c.Template?.FindName("IconPath", c) as System.Windows.Shapes.Path)
                    .Where(p => p?.IsVisible == true).ToArray();
                bool Matches(System.Windows.Shapes.Path p) => ColorOf(p.Stroke) == accent;
                Check(icons.Length >= expectedCount[i] && icons.Count(Matches) == icons.Length - (i == 0 ? 1 : 0)
                    && (i != 0 || ColorOf(icons.Last().Stroke) == ColorOf(SoftKeyPopupDesign.ErrorText)),
                    $"menu {i} uses the icon accent and preserves warning colors ({icons.Count(Matches)} of {icons.Length} accented)");
                if (i == 0)
                {
                    // Render the complete popup including the margin around its shadow.
                    var popup = (FrameworkElement)PresentationSource.FromVisual(panel).RootVisual;
                    Capture(popup, "arkiv-petrol");
                    ForEachPalette((choice, color) =>
                    {
                        Check(icons.SkipLast(1).All(p => ColorOf(p.Stroke) == color)
                            && ColorOf(icons.Last().Stroke) == ColorOf(SoftKeyPopupDesign.ErrorText),
                            $"open menu keeps accent and exit colors for {choice.Options.Accent}, dark={choice.Dark}");
                        if (!choice.Dark && choice.Options.Accent == ThemeAccent.Lavender)
                            Capture(popup, "arkiv-lavendel");
                    });
                }
                Call(keyboard, "CloseMenu");
                Pump();
            }
            Call(keyboard, "OpenKeyboardSettings");
            Pump(200);
            var settings = Field<KeyboardSettingsWindow>(keyboard, "keyboardSettingsWin");
            Capture(settings, "tangentbordsinstallningar-petrol");
            var headings = Descendants<TextBlock>(settings).Where(t => t.IsVisible && t.Text is "↔" or "↕" or "Aa").ToArray();
            var title = Descendants<System.Windows.Shapes.Path>(settings).Single(p => p.Data == KeyboardWindow.KeyboardSettingsMenuIcon);
            ForEachPalette((choice, color) =>
            {
                Check(headings.Length == 3 && headings.All(t => ColorOf(t.Foreground) == color)
                    && ColorOf(title.Stroke) == color, $"dialog title and rows follow {choice.Options.Accent}, dark={choice.Dark}");
                if (!choice.Dark && choice.Options.Accent == ThemeAccent.Lavender)
                    Capture(settings, "tangentbordsinstallningar-lavendel");
            });
            settings.Close();
            Pump();
        }
        ThemeWindow Open()
        {
            Click(Field<Button[]>(keyboard, "menuHeaders").Single(b => Equals(b.Content, "Visa")));
            Click(Descendants<Button>(Field<Border>(keyboard, "menuPanel")).Single(b => Equals(b.Content, "Tema…")));
            Pump();
            return Field<ThemeWindow>(keyboard, "themeWindow");
        }
        void Switch(ThemeWindow dialog, bool dark, string button)
        {
            Field<RadioButton>(dialog, dark ? "dark" : "light").IsChecked = true;
            Pump(200);
            if (button == "apply" && dark) Capture(dialog, "tema");
            var choices = Field<Grid>(dialog, "choices");
            Click(Field<Button>(dialog, button));
            var cover = keyboard.OwnedWindows.OfType<KeyboardSettingsProgressWindow>().SingleOrDefault();
            var keyboardContent = (UIElement)keyboard.Content;
            Check(dialog.Saving && choices.IsVisible && cover != null && cover.IsVisible
                && cover.Title == "Sparar tema…" && cover.Owner == keyboard,
                "saving covers the keyboard with the theme progress window while keeping dialog choices visible");
            dialog.Close();
            Check(dialog.IsVisible && !Field<Button>(dialog, "ok").IsEnabled, "closing and double submission are blocked during a switch");
            bool captured = false;
            for (int i = 0; dialog.Saving && i < 250; i++)
            {
                if (dark && !captured && cover != null && cover.IsVisible)
                {
                    Capture(cover, "temabyte");
                    captured = true;
                }
                Pump(20);
            }
            Check(!dialog.Saving && !keyboard.OwnedWindows.OfType<KeyboardSettingsProgressWindow>().Any()
                && keyboardContent.Opacity == 1,
                "the theme change has finished and restored the keyboard");
        }
        try
        {
            CheckMechanicalLayout();
            ShowOffscreen(keyboard);
            Field<DispatcherTimer>(keyboard, "dwellTimer").Stop();
            var size = keyboard.RenderSize;
            var surface = (SolidColorBrush)SoftKeyKeyDesign.WindowSurface;
            var letter = Field<Dictionary<KeyDef, Button>>(keyboard, "btn").Single(pair => pair.Key.Label == "a").Value;
            var sample = (SolidColorBrush)SoftKeyTheme.Sample(SoftKeyKeyDesign.LetterKey, true);
            Check(sample.Color == SoftKeyTheme.Rgb(0xF4F3EF) && ((SolidColorBrush)letter.Background).Color == SoftKeyTheme.Rgb(0xFFFFFF),
                "the sample draws the Obsidian dark PBT letter while the real key remains light");
            Check(!cfg.DarkTheme && !SoftKeyTheme.Dark && surface.Color == SoftKeyTheme.Rgb(0xF4F3EF),
                "profiles predating themes keep their light colors");
            var dialog = Open();
            CheckWindowClose(dialog, output, "tema");
            Field<RadioButton>(dialog, "dark").IsChecked = true;
            Pump();
            Check(!SoftKeyTheme.Dark && !cfg.DarkTheme && Field<Button>(dialog, "apply").IsEnabled,
                "preview changes only the sample");
            Click(Field<Button>(dialog, "cancel"));
            Pump();
            Check(!dialog.IsVisible && !storage.Load("settings.json", new Settings()).DarkTheme, "cancel preserves the theme");
            dialog = Open();
            Switch(dialog, true, "apply");
            Check(dialog.IsVisible && !Field<Button>(dialog, "apply").IsEnabled,
                "Apply keeps the dialog open and disables Apply once synced");
            var persisted = storage.Load("settings.json", new Settings());
            Check(cfg.DarkTheme && persisted.DarkTheme && persisted.DwellMs == 800 && surface.Color == SoftKeyTheme.Rgb(0x191D23),
                "the live window and saved profile use the new palette and retain dwell time");
            Capture(dialog, "morkt-tema");
            CheckWindowClose(dialog, output, "tema");
            var restored = new Settings();
            KeyboardBackupSection.From(persisted).ApplyTo(restored);
            Check(restored.DarkTheme, "keyboard backups retain the theme");
            Click(Field<Button>(dialog, "cancel"));
            Pump();
            Check(keyboard.RenderSize == size && cfg.DarkTheme, "closing after Apply preserves both the theme and keyboard size");
            Check(((SolidColorBrush)letter.Background).Color == sample.Color &&
                ((SolidColorBrush)letter.Foreground).Color == SoftKeyTheme.Rgb(0x1D232A),
                "the existing letter key matches the preview after Apply");
            CheckThemeFrame(keyboard, 0x00887262);
            void CheckFrameHover(bool night)
            {
                CheckWindowClose(keyboard, output, "tangentbord");
                var grip = Field<Border>(keyboard, "desktopTitleBarDragPill");
                var overlay = Field<Border>(keyboard, "desktopTitleBarHoverOverlay");
                var titleSurface = Field<Grid>(keyboard, "desktopTitleBarSurface");
                string[] names = ["LeftEdge", "RightEdge", "TopEdge", "TopLeftCorner", "TopRightCorner",
                    "BottomEdge", "BottomLeftCorner", "BottomRightCorner"];
                var highlights = names.Select(name => Field<Border>(keyboard, "desktop" + name + "Highlight")).ToArray();
                bool Resting() => grip.Width == 44 && overlay.Opacity == 0 && highlights.All(h => h.Opacity == 0)
                    && titleSurface.Background == SoftKeyPopupDesign.TitleBarSurface;
                Check(Resting() && ((SolidColorBrush)SoftKeyPopupDesign.WindowBorder).Color ==
                    SoftKeyTheme.Rgb(night ? 0x627288 : 0xD9D7D0), $"frame and grip at rest, dark={night}");
                Capture(keyboard, night ? "tangentbord" : "ljust");
                Call(keyboard, "SetDesktopFrameHover", Native.HtCaption);
                Pump(200);
                Check(overlay.Opacity == 1 && ((SolidColorBrush)overlay.Background).Color.A > 0
                    && grip.Width == 56 && highlights[2].Opacity >= 0.8
                    && ((SolidColorBrush)grip.Background).Color == SoftKeyTheme.Rgb(night ? 0x96D3FF : 0x285879),
                    $"title hover highlights the surface, grip and top edge, dark={night}");
                Capture(keyboard, night ? "tangentbord-titel-hover" : "tangentbord-titel-ljust");
                SoftKeyTheme.Apply(!night);
                Pump();
                Check(grip.Width == 56 && overlay.Opacity == 1, $"switching away from dark={night} preserves hover");
                SoftKeyTheme.Apply(new ThemeChoice(night, new ThemeOptions(false, ThemeAccent.Copper, default, default)));
                Pump();
                Check(grip.Width == 56 && overlay.Opacity == 1
                    && ((SolidColorBrush)grip.Background).Color != SoftKeyTheme.Rgb(night ? 0x96D3FF : 0x285879),
                    $"switching to copper recolors the active title grip, dark={night}");
                Capture(keyboard, night ? "koppar-morkt" : "koppar-ljust");
                SoftKeyTheme.Apply(night);
                int[][] targets = [[0], [1], [2], [0,2,3], [1,2,4], [5], [0,5,6], [1,5,7]];
                for (int i = 0; i < targets.Length; i++)
                {
                    Call(keyboard, "SetDesktopFrameHover", 10 + i); // HTLEFT through HTBOTTOMRIGHT
                    Pump(200);
                    Check(overlay.Opacity == 0 && grip.Width == 44 && highlights.Select((h, j) =>
                        h.Opacity == (targets[i].Contains(j) ? 1 : 0)
                        && ((SolidColorBrush)(h.Background ?? h.BorderBrush)).Color.A > 0).All(ok => ok),
                        $"only the active edges and corner light up for {names[i]}, dark={night}");
                    if (i == 4) Capture(keyboard, night ? "tangentbord-kant-hover" : "tangentbord-kant-ljust");
                }
                Call(keyboard, "SetDesktopFrameHover", 0);
                Pump(200);
                Check(Resting(), $"clearing frame hover restores the resting frame, dark={night}");

                var enter = Field<Dictionary<KeyDef, Button>>(keyboard, "btn").Single(p => p.Key.Label == "Enter");
                (Brush Fill, Brush Edge) EnterStyle(bool hover, bool pressed)
                {
                    Call(keyboard, "UpdateKeyVisual", enter.Key, hover, pressed);
                    return (enter.Value.Background, enter.Value.BorderBrush);
                }
                var normal = EnterStyle(false, false);
                var hoveredEnter = EnterStyle(true, false);
                var pressedEnter = EnterStyle(true, true);
                Check(((SolidColorBrush)hoveredEnter.Fill).Color != ((SolidColorBrush)normal.Fill).Color
                    && ((SolidColorBrush)hoveredEnter.Edge).Color != ((SolidColorBrush)normal.Edge).Color
                    && ((SolidColorBrush)pressedEnter.Edge).Color != ((SolidColorBrush)normal.Edge).Color
                    && ((SolidColorBrush)pressedEnter.Edge).Color != ((SolidColorBrush)hoveredEnter.Edge).Color
                    && ((SolidColorBrush)EnterStyle(false, false).Edge).Color == ((SolidColorBrush)normal.Edge).Color,
                    $"Enter hover updates both face and border distinctly from rest and click, dark={night}");
                var destructive = SoftKeyButtonDesign.Destructive("Test");
                var original = ((SolidColorBrush)destructive.BorderBrush).Color;
                destructive.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseEnterEvent });
                var hover = ((SolidColorBrush)destructive.BorderBrush).Color;
                destructive.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseLeaveEvent });
                Check(hover != original && hover.R > hover.B && ((SolidColorBrush)destructive.BorderBrush).Color == original,
                    $"destructive actions keep a red hover outline and restore it on leave, dark={night}");
            }
            CheckFrameHover(true);
            var keys = Field<Dictionary<KeyDef, Button>>(keyboard, "btn");
            var keyA = keys.Single(p => p.Key.Label == "a");
            var keyS = keys.Single(p => p.Key.Label == "s");
            var keyD = keys.Single(p => p.Key.Label == "d");
            var keyEnter = keys.Single(p => p.Key.Label == "Enter");
            var heldShift = keys.First(p => p.Key.Label == "Sft");
            var lockedShift = keys.Last(p => p.Key.Label == "Sft");
            var symbol = keys.Single(p => p.Key.Label == "2");
            static double Ratio(Brush a, Brush b) => Contrast(Luminance(a), Luminance(b));
            foreach (var key in new[] { keyA, keyEnter, symbol, heldShift })
            {
                foreach (var state in new[] { (false, false), (true, false), (true, true) })
                {
                    Call(keyboard, "UpdateKeyVisual", key.Key, state.Item1, state.Item2);
                    var button = key.Value;
                    double text = Ratio(button.Foreground, button.Background);
                    double border = Ratio(button.BorderBrush, button.Background);
                    Check(text >= 4.5 && (!(state.Item1 || state.Item2) || border >= 3),
                        $"dark {key.Key.Label}, hover={state.Item1}, pressed={state.Item2}: text {text:F2}, outline {border:F2}");
                    if (key.Key == symbol.Key)
                    {
                        var corner = (TextBlock)button.Template.FindName("BottomRightLegend", button);
                        Check(Ratio(corner.Foreground, button.Background) >= 4.5, "AltGr corner ink remains readable");
                    }
                }
                Call(keyboard, "UpdateKeyVisual", key.Key, false, false);
            }
            var heldSet = Field<HashSet<KeyDef>>(keyboard, "held");
            var lockedSet = Field<HashSet<KeyDef>>(keyboard, "lockedModifiers");
            var keyTab = keys.Single(p => p.Key.Label == "Tab");
            Call(keyboard, "UpdateKeyVisual", keyTab.Key, true, false);
            Check(((SolidColorBrush)keyTab.Value.Background).Color == SoftKeyTheme.Rgb(0x31465C)
                && ((SolidColorBrush)keyTab.Value.Foreground).Color == SoftKeyTheme.Rgb(0xFFFFFF)
                && ((SolidColorBrush)keyTab.Value.BorderBrush).Color == SoftKeyTheme.Rgb(0x93C6EE)
                && keyTab.Value.GetValue(SoftKeyKeyDesign.EdgeBrushProperty) == SoftKeyKeyDesign.HoverShadow
                && (bool)keyTab.Value.GetValue(SoftKeyKeyDesign.KeyHoveredProperty),
                "dark mode modifier hover highlights face, border and skirt with white text");
            Call(keyboard, "UpdateKeyVisual", keyTab.Key, true, true);
            Check(((SolidColorBrush)keyTab.Value.Background).Color == SoftKeyTheme.Rgb(0x225D8E)
                && ((SolidColorBrush)keyTab.Value.Foreground).Color == SoftKeyTheme.Rgb(0xFFFFFF)
                && ((SolidColorBrush)keyTab.Value.BorderBrush).Color == SoftKeyTheme.Rgb(0x6CB6F0)
                && ((SolidColorBrush)keyTab.Value.GetValue(SoftKeyKeyDesign.IndicatorBrushProperty)).Color == SoftKeyTheme.Rgb(0x96D3FF)
                && (bool)keyTab.Value.GetValue(SoftKeyKeyDesign.KeyPressedProperty),
                "dark mode modifier click uses Alt C blue confirmation with light indicator and press shift");
            Call(keyboard, "UpdateKeyVisual", keyTab.Key, false, false);
            Call(keyboard, "UpdateKeyVisual", keyA.Key, true, false);
            Check(((SolidColorBrush)keyA.Value.Background).Color == SoftKeyTheme.Rgb(0xCEDFF0)
                && ((SolidColorBrush)keyA.Value.Foreground).Color == SoftKeyTheme.Rgb(0x194965)
                && ((SolidColorBrush)keyA.Value.BorderBrush).Color == SoftKeyTheme.Rgb(0x2E5F85)
                && keyA.Value.GetValue(SoftKeyKeyDesign.EdgeBrushProperty) == SoftKeyKeyDesign.LetterKeyHoverShadow
                && (bool)keyA.Value.GetValue(SoftKeyKeyDesign.KeyHoveredProperty),
                "Obsidian dark PBT letter hover highlights face, border and skirt");
            Call(keyboard, "UpdateKeyVisual", keyS.Key, true, true);
            Check(((SolidColorBrush)keyS.Value.Background).Color == SoftKeyTheme.Rgb(0xC3D6E6)
                && ((SolidColorBrush)keyS.Value.Foreground).Color == SoftKeyTheme.Rgb(0x194965)
                && ((SolidColorBrush)keyS.Value.BorderBrush).Color == SoftKeyTheme.Rgb(0x285879)
                && ((SolidColorBrush)keyS.Value.GetValue(SoftKeyKeyDesign.IndicatorBrushProperty)).Color == SoftKeyTheme.Rgb(0x194965)
                && (bool)keyS.Value.GetValue(SoftKeyKeyDesign.KeyPressedProperty),
                "Obsidian dark PBT letter click uses readable dark text/indicator and press shift");
            Call(keyboard, "UpdateKeyVisual", keyEnter.Key, true, false);
            Check(((SolidColorBrush)keyEnter.Value.Background).Color == SoftKeyTheme.Rgb(0x144168)
                && ((SolidColorBrush)keyEnter.Value.BorderBrush).Color == SoftKeyTheme.Rgb(0xBDE2FF),
                "dark mode Enter hover visibly darkens with bright accent border");
            Call(keyboard, "UpdateKeyVisual", keyEnter.Key, true, true);
            Check(((SolidColorBrush)keyEnter.Value.Background).Color == SoftKeyTheme.Rgb(0x0C2B47),
                "dark mode Enter pressed deepens clearly");
            Call(keyboard, "UpdateKeyVisual", keyEnter.Key, true, false);
            heldSet.Add(heldShift.Key);
            heldSet.Add(lockedShift.Key);
            lockedSet.Add(lockedShift.Key);
            Call(keyboard, "UpdateKeyVisual", heldShift.Key, false, false);
            Call(keyboard, "UpdateKeyVisual", lockedShift.Key, false, false);
            Call(keyboard, "UpdateKeyVisual", keyD.Key, false, false);
            Check(new[] { heldShift, lockedShift }.All(p =>
                Ratio(p.Value.Foreground, p.Value.Background) >= 4.5 &&
                Ratio(p.Value.BorderBrush, p.Value.Background) >= 3 &&
                Ratio((Brush)p.Value.GetValue(SoftKeyKeyDesign.IndicatorBrushProperty), p.Value.Background) >= 3),
                "held and locked modifiers retain distinct readable labels, borders and indicators");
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
            var tabs = Descendants<TabControl>(options).Single();
            foreach (int i in new[] { 1, 2, 3 })
            {
                tabs.SelectedIndex = i;
                Pump(350);
                Capture(options, "installningar-" + i);
            }
            var preview = Descendants<KeyboardMenuPreview>(options).Single();
            var above = Descendants<RadioButton>(options).Single(r => r.GroupName == "DesktopMenuPlacement" && r.IsChecked != true);
            var menu = Field<Border>(preview, "menu");
            var toolbar = Field<Border>(preview, "toolbar");
            var tray = Field<Border>(preview, "deck");
            var drawing = (DrawingGroup)((DrawingBrush)tray.Background).Drawing;
            var panel = (GeometryDrawing)drawing.Children[0];
            Check(drawing.Children.Skip(1).Cast<GeometryDrawing>().All(cap => Ratio(cap.Pen.Brush, panel.Brush) >= 3),
                "dark preview key outlines stand out against the keyboard tray");
            bool separated = true;
            foreach (var next in new[] { true, false, true })
            {
                Descendants<RadioButton>(options).Single(r => r.GroupName == above.GroupName && (r == above) == next).IsChecked = true;
                for (int i = 0; i < 16; i++)
                {
                    Pump(22);
                    if (menu.ActualWidth + toolbar.ActualWidth > preview.ActualWidth + 1
                        && Canvas.GetTop(menu) + menu.ActualHeight > Canvas.GetTop(toolbar) + 1)
                        separated = false;
                }
            }
            Check(separated && Canvas.GetTop(menu) < Canvas.GetTop(toolbar),
                "menu placement keeps both strips apart throughout the animation");
            Capture(options, "meny-ovanfor");
            options.Close();
            Pump();
            Call(keyboard, "OpenDragKeySettings");
            Pump();
            var dragSettings = Field<DragKeySettingsWindow>(keyboard, "dragKeySettingsWin");
            Capture(dragSettings, "dragkey-installningar-mork");
            var placement = Field<DragKeyPlacementPreview>(dragSettings, "placementPreview");
            placement.Hover(DragKeyPlacement.Right);
            Pump();
            Capture(dragSettings, "dragkey-hovring");
            Check(placement.Hovered == DragKeyPlacement.Right && !placement.IsHitTestVisible
                && !Descendants<Button>(dragSettings).Single(b => Equals(b.Content, "Verkställ")).IsEnabled,
                "dark placement hover previews the target without editing the saved choice");
            placement.Hover(null);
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
                var dkFrame = (Border)previewToolbar.Surface;
                var dkDots = Field<System.Windows.Shapes.Ellipse[]>(previewToolbar, "gripDots");
                var dkHoverOverlay = Field<Border>(previewToolbar, "titleHoverOverlay");
                var dkShadow = Field<Window>(previewToolbar, "shadow");
                Check(((SolidColorBrush)dkFrame.BorderBrush).Color == SoftKeyTheme.Rgb(0x6A7B93)
                    && ((SolidColorBrush)dkDots[0].Fill).Color == SoftKeyTheme.Rgb(0xBFCDE0)
                    && previewToolbar.ActualWidth == DragKeySize.Normal.HorizontalWidth
                    && previewToolbar.ActualHeight == DragKeySize.Normal.FloatingHeight
                    && dkShadow is { IsVisible: true },
                    "floating DragKey shows slate dark border, bright grip dots, unchanged size and passive shadow");
                Capture(previewToolbar, "dragkey-panel-tillstand-mork");
                Call(previewToolbar, "SetMoveAreaHovered", true);
                Pump(200);
                Check(((SolidColorBrush)dkFrame.BorderBrush).Color == SoftKeyTheme.Rgb(0x72B2E4)
                    && dkHoverOverlay.Opacity == 1
                    && ((SolidColorBrush)dkDots[0].Fill).Color == SoftKeyTheme.Rgb(0x96D3FF),
                    "floating DragKey hover highlights border, title strip and grip dots");
                Capture(previewToolbar, "dragkey-hover-mork");
                Call(previewToolbar, "SetMoveAreaHovered", false);
                Pump(200);
                Check(((SolidColorBrush)dkFrame.BorderBrush).Color == SoftKeyTheme.Rgb(0x6A7B93)
                    && dkHoverOverlay.Opacity == 0
                    && ((SolidColorBrush)dkDots[0].Fill).Color == SoftKeyTheme.Rgb(0xBFCDE0),
                    "leaving floating DragKey restores resting dark border and grip dots");
                previewToolbar.Refresh(true, MouseAction.Right, dragging: false, actionsAvailable: true);
                Pump();
                Capture(previewToolbar, "dragkey-klick-mork");
                previewToolbar.SetSmallSize(true);
                foreach (bool night in new[] { false, true })
                {
                    SoftKeyTheme.Apply(new ThemeChoice(night, new ThemeOptions(false, ThemeAccent.Copper, default, default)));
                    var doubleButton = Field<DragKeyButton>(previewToolbar, "doubleClick");
                    var dragButton = Field<DragKeyButton>(previewToolbar, "drag");
                    var dot = Field<System.Windows.Shapes.Ellipse>(previewToolbar, "stateDot");
                    previewToolbar.Refresh(true, MouseAction.Double, false, true);
                    Pump();
                    var clickEdge = doubleButton.BorderBrush;
                    Check(dot.Fill == clickEdge && clickEdge == doubleButton.GetValue(SoftKeyKeyDesign.IndicatorBrushProperty)
                        && ((SolidColorBrush)clickEdge).Color == SoftKeyTheme.Rgb(night ? 0xFFD04F : 0x995F00),
                        $"small DragKey uses amber for double-click selection and status, dark={night}");
                    Capture(previewToolbar, night ? "dubbelklick-morkt" : "dubbelklick-ljust");
                    previewToolbar.Refresh(true, MouseAction.Drag, false, true);
                    Pump();
                    Check(dot.Fill == dragButton.BorderBrush && dot.Fill != clickEdge
                        && ((SolidColorBrush)dot.Fill).Color == SoftKeyTheme.Rgb(night ? 0xF37993 : 0xAD1E47),
                        $"small DragKey uses wine for drag selection and status, dark={night}");
                    Capture(previewToolbar, night ? "drag-morkt" : "drag-ljust");
                }
                SoftKeyTheme.Apply(true);
                previewToolbar.SetSmallSize(false);
                previewToolbar.Refresh(false, MouseAction.Left, dragging: false, actionsAvailable: true);
                Pump();
                Capture(previewToolbar, "dragkey-pausad-mork");
                previewToolbar.Refresh(true, MouseAction.Left, dragging: false, actionsAvailable: true);
                SoftKeyTheme.Apply(false);
                Pump();
                var shadow = (System.Windows.Media.Effects.DropShadowEffect)((Border)dkShadow.Content).Effect;
                Check(dkShadow.IsVisible && !dkShadow.IsHitTestVisible && shadow.Opacity is > 0 and < 0.72,
                    "floating DragKey has a softer, passive shadow in light mode");
                var restingBorder = dkFrame.BorderBrush;
                var restingDot = dkDots[0].Fill;
                Call(previewToolbar, "UpdateMoveAreaHover", dkDots[0]);
                Pump(200);
                Check(dkHoverOverlay.Opacity == 1 && ((SolidColorBrush)dkHoverOverlay.Background).Color.A > 0
                    && dkFrame.BorderBrush != restingBorder && dkDots[0].Fill != restingDot,
                    "light DragKey responds to the actual grip area with a visible title, border and dots");
                Capture(previewToolbar, "dragkey-hover-ljust");
                SoftKeyTheme.Apply(true);
                Pump();
                Check(dkHoverOverlay.Opacity == 1 && shadow.Opacity == 0.72 && Field<Window>(previewToolbar, "shadow") == dkShadow,
                    "changing theme keeps DragKey hovered and reuses the same shadow window");
                SoftKeyTheme.Apply(false);
                Call(previewToolbar, "UpdateMoveAreaHover", Field<DragKeyButton>(previewToolbar, "autoClick"));
                Pump(200);
                Check(dkHoverOverlay.Opacity == 0 && dkFrame.BorderBrush == restingBorder && dkDots[0].Fill == restingDot,
                    "moving onto a DragKey button clears move-area feedback");
                previewToolbar.SetDockLayout(true, false);
                previewToolbar.SetMoveAreaHovered(true);
                Pump(200);
                Check(!dkShadow.IsVisible && dkHoverOverlay.Opacity == 0, "docked light DragKey has no floating feedback");
                SoftKeyTheme.Apply(true);
            }
            finally { previewToolbar.CloseWithApplication(); }
            var emojiPicker = new EmojiPickerWindow(new[] { "☕" }, false, true, _ => { });
            try
            {
                ShowOffscreen(emojiPicker);
                Pump();
                CheckWindowClose(emojiPicker, output, "emoji");
                var emojiPill = Field<Border>(emojiPicker, "dragGripPill");
                var emojiHoverOverlay = Field<Border>(emojiPicker, "dragHeaderHoverOverlay");
                var emojiTopEdge = Field<Border>(emojiPicker, "dragHeaderTopEdgeHighlight");
                Check(emojiPill.Width == 36 && emojiHoverOverlay.Opacity == 0 && emojiTopEdge.Opacity == 0,
                    "emoji picker resting dark title bar starts with compact pill and hidden hover overlays");
                Call(emojiPicker, "SetTitleBarHoverForPreview", true);
                Pump(200);
                Check(emojiHoverOverlay.Opacity == 1 && emojiTopEdge.Opacity >= 0.8
                    && emojiPill.Width == 48
                    && ((SolidColorBrush)emojiPill.Background).Color == SoftKeyTheme.Rgb(0x96D3FF),
                    "emoji picker title bar hover animates surface lift, top rim and widened illuminated drag pill");
                Capture(emojiPicker, "emoji-titel-hover");
                Call(emojiPicker, "SetTitleBarHoverForPreview", false);
                Pump(200);
                Check(emojiHoverOverlay.Opacity == 0 && emojiTopEdge.Opacity == 0 && emojiPill.Width == 36,
                    "leaving emoji picker title bar restores its resting dark appearance");
                SoftKeyTheme.Apply(false);
                Pump();
                CheckWindowClose(emojiPicker, output, "emoji");
                emojiPicker.SetTitleBarHoverForPreview(true);
                Pump(200);
                Check(emojiPill.Width == 48 && emojiHoverOverlay.Opacity == 1 && emojiTopEdge.Opacity >= 0.8
                    && ((SolidColorBrush)emojiHoverOverlay.Background).Color.A > 0
                    && ((SolidColorBrush)emojiTopEdge.Background).Color.A > 0
                    && emojiPill.Background == SoftKeyPopupDesign.GripHover,
                    "light emoji picker shows the same title, edge and grip feedback");
                Capture(emojiPicker, "emoji-titel-ljust");
                emojiPicker.SetTitleBarHoverForPreview(false);
                Pump(200);
                Check(emojiPill.Width == 36 && emojiHoverOverlay.Opacity == 0 && emojiTopEdge.Opacity == 0,
                    "light emoji picker rests after leaving the header");
                var done = Field<Button>(emojiPicker, "finishSearchButton");
                var next = EmojiArrowGrid.CreatePill("Nästa", "M1,1 L7,7 L1,13", iconRight: true);
                Check(done.Background == SoftKeyPopupDesign.PrimaryAccent
                    && ((SolidColorBrush)done.BorderBrush).Color.A > 0 && ((SolidColorBrush)next.BorderBrush).Color.A > 0,
                    "light emoji search and paging buttons keep visible borders");
                SoftKeyTheme.Apply(true);
            }
            finally { emojiPicker.Close(); }
            var failed = Open();
            using (File.Open(Path.Combine(dir.FullName, "settings.json"), FileMode.Open, FileAccess.Read, FileShare.None))
                Switch(failed, false, "ok");
            Check(failed.IsVisible && Field<TextBlock>(failed, "error").IsVisible &&
                SoftKeyTheme.Dark && surface.Color == SoftKeyTheme.Rgb(0x191D23) && cfg.DarkTheme &&
                storage.Load("settings.json", new Settings()).DarkTheme &&
                ((UIElement)keyboard.Content).Opacity == 1,
                "a failed write restores the previous palette and never reports success");
            failed.Close();
            var pendingThemeSave = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var asyncDialog = new ThemeWindow(cfg, _ => pendingThemeSave.Task) { Owner = keyboard };
            ShowOffscreen(asyncDialog);
            Pump(150);
            Field<RadioButton>(asyncDialog, "light").IsChecked = true;
            Pump();
            Click(Field<Button>(asyncDialog, "apply"));
            Pump(80);
            var themeCover = keyboard.OwnedWindows.OfType<KeyboardSettingsProgressWindow>().Single();
            var themeCoverBar = Descendants<ProgressBar>(themeCover).Single();
            Check(asyncDialog.Saving && themeCover.IsVisible && themeCover.Title == "Sparar tema…"
                && themeCoverBar.IsIndeterminate && ((UIElement)keyboard.Content).Opacity == 0
                && Field<Grid>(asyncDialog, "choices").IsVisible && !Field<Button>(asyncDialog, "ok").IsEnabled,
                "an in-flight theme save holds an indeterminate cover over the hidden keyboard while choices stay visible");
            asyncDialog.Close();
            Check(asyncDialog.IsVisible && themeCover.IsVisible, "closing is blocked while the theme cover is active");
            pendingThemeSave.SetResult(true);
            for (int i = 0; asyncDialog.Saving && i < 250; i++) Pump(20);
            Check(!asyncDialog.Saving && !keyboard.OwnedWindows.OfType<KeyboardSettingsProgressWindow>().Any()
                && ((UIElement)keyboard.Content).Opacity == 1 && !SoftKeyTheme.Dark,
                "completing a delayed theme save dismisses the cover and reveals the updated keyboard");
            asyncDialog.Close();
            SoftKeyTheme.Apply(true);
            dialog = Open();
            Check(Field<RadioButton>(dialog, "dark").IsChecked == true, "the dialog opens on the applied theme");
            Switch(dialog, false, "ok");
            Pump();
            Check(!dialog.IsVisible && !cfg.DarkTheme && !SoftKeyTheme.Dark && surface.Color == SoftKeyTheme.Rgb(0xF4F3EF)
                && !storage.Load("settings.json", new Settings()).DarkTheme, "OK saves light again and closes");
            CheckThemeFrame(keyboard, 0x00A4B0B5);
            CheckFrameHover(false);
            // Exercise pending changes in more than one tab before a single Apply.
            dialog = Open();
            Capture(dialog, "tema-ljust");
            var themeTabs = Field<TabControl>(dialog, "tabs");
            var sampleView = Field<ThemeSamples>(dialog, "sample");
            var pulse = Field<DispatcherTimer>(sampleView, "timer");
            var initialSize = dialog.RenderSize;
            void Pick(object tag) => Descendants<RadioButton>(dialog).Single(b => Equals(tag, b.Tag)).IsChecked = true;
            void Commit(string name)
            {
                Click(Field<Button>(dialog, name));
                for (int i = 0; dialog.Saving && i < 250; i++) Pump(20);
                var currentSample = Field<ThemeSamples>(dialog, "sample");
                var currentTimer = Field<DispatcherTimer>(currentSample, "timer");
                bool animate = currentSample.IsVisible && SystemParameters.ClientAreaAnimation
                    && Field<TabControl>(dialog, "tabs").SelectedIndex is 1 or 3;
                Check(!dialog.Saving && currentTimer.IsEnabled == animate,
                    "saving resumes animation only for a visible animated preview");
            }
            Field<RadioButton>(dialog, "dark").IsChecked = true;
            Pick(ThemeAccent.Petrol);
            Pump(200);
            var badge = Field<TextBlock>(dialog, "previewBadge");
            var accentLabels = Descendants<TextBlock>(dialog).Select(t => t.Text).ToHashSet();
            Check(new[] { "Skifferblå", "Lavendel", "Petrol", "Koppar", "Vinröd" }.All(accentLabels.Contains)
                && badge.Text.Contains("Petrol") && badge.Text.Contains("Mörkt"),
                "appearance tab displays all five named Swedish accent chips and updates the preview pill");
            Capture(dialog, "utseende");
            themeTabs.SelectedIndex = 1;
            Pick(KeyboardStyle.Classic);
            Pump(220);
            Check(dialog.RenderSize == initialSize && pulse.IsEnabled == SystemParameters.ClientAreaAnimation
                && badge.Text.Contains("Klassisk")
                && Descendants<RadioButton>(dialog).Where(r => r.GroupName == nameof(KeyboardStyle)).Count() == 3
                && Descendants<RadioButton>(dialog).Where(r => r.GroupName == nameof(KeyboardStyle))
                    .All(r => !string.IsNullOrWhiteSpace(System.Windows.Automation.AutomationProperties.GetHelpText(r))),
                "style tab has the same frame, animated 3D preview, all three styles with help text and updated pill");
            Capture(dialog, "stil-klassisk");
            var depthSlider = Field<Slider>(dialog, "depth3DSlider");
            Check(depthSlider.Minimum == 0 && depthSlider.Maximum == 100 && depthSlider.Value == 60,
                "3D depth slider spans 0-100 percent and defaults to 60 percent");
            depthSlider.Value = 100;
            Pump(150);
            Check(badge.Text.Contains("100 %"), "setting 3D slider to 100 updates the preview pill");
            depthSlider.Value = 0;
            Pump(150);
            Check(badge.Text.Contains("0 %"), "setting 3D slider to 0 updates the preview pill");
            depthSlider.Value = 60;
            Pump(150);
            Pick(KeyboardStyle.Retro);
            Pump(220);
            Check(badge.Text.Contains("Retro"), "switching to Retro updates the style preview pill");
            Capture(dialog, "stil-retro");
            Pick(KeyboardStyle.Obsidian);
            Pump(220);
            Check(badge.Text.Contains("Obsidian"), "switching back to Obsidian updates the style preview pill");
            Capture(dialog, "stil-obsidian");
            Pick(KeyProfile.Mechanical);
            var okOrigin = Field<Button>(dialog, "ok").PointToScreen(default);
            var stylesCard = Field<Border>(dialog, "styles");
            Click(Field<Button>(dialog, "finishToggle"));
            Pump(180);
            var tuning = Field<StackPanel>(dialog, "fineTuning");
            var controls = Descendants<Slider>(tuning).ToArray();
            Check(tuning.IsVisible && stylesCard.IsVisible && dialog.RenderSize == initialSize
                && Field<Button>(dialog, "ok").PointToScreen(default) == okOrigin
                && controls.Select(s => s.Value).SequenceEqual(new double[] { 20, 80, 40, 80 })
                && badge.Text.Contains("Mekanisk"), "mechanical preset switches to four matching controls while keeping styles visible and footer stationary");
            for (int i = 0; i < controls.Length; i++) controls[i].Value = 100;
            Pump(150);
            var tuned = Field<ThemeChoice>(dialog, "pending");
            Check(tuned.Options.Finish.Values == (100, 100, 100, 100) && badge.Text.Contains("Anpassad")
                && cfg.Appearance == default && !SoftKeyTheme.Dark, "tuning updates only the pending surface and preview");
            Capture(dialog, "profil-anpassad");
            Click(Field<Button>(dialog, "resetFinish"));
            Check(Field<ThemeChoice>(dialog, "pending").Options.Finish == new KeyFinish(KeyProfile.Mechanical)
                && depthSlider.Value == 60, "reset restores the selected preset without changing key depth");
            Pick(KeyProfile.Porcelain);
            Check(controls[0].Value == 80 && controls[2].Value == 100, "porcelain loads rounded gloss settings");
            Pick(KeyProfile.Nordic);
            Check(controls[0].Value == 0 && controls[3].Value == 0, "Nordic profile has a low flat surface");
            depthSlider.Value = 0;
            Pump(150);
            var flatNotice = Field<Border>(dialog, "flatNoticeBar");
            Check(flatNotice.IsVisible && !controls[0].IsEnabled && !controls[1].IsEnabled && controls[2].IsEnabled && !controls[3].IsEnabled,
                "flat 3D mode shows notice bar and disables Gloss, Shadow and Dish while keeping Rounding active");
            Capture(dialog, "profil-platt-3d");
            Click(Field<Button>(dialog, "restoreDepthButton"));
            Pump(150);
            Check(depthSlider.Value == 60 && !flatNotice.IsVisible && controls[0].IsEnabled,
                "restoring 3D depth to 60 percent hides the flat notice and re-enables surface sliders");
            Click(Field<Button>(dialog, "detailsModeButton"));
            Pump(180);
            var detailsPanel = Field<StackPanel>(dialog, "detailsView");
            Check(detailsPanel.IsVisible && !tuning.IsVisible && stylesCard.IsVisible
                && dialog.RenderSize == initialSize && Field<Button>(dialog, "ok").PointToScreen(default) == okOrigin,
                "Detaljer mode preserves fixed dialog height, visible styles card and stationary footer");
            Capture(dialog, "profil-detaljer");
            var escToggle = Descendants<CheckBox>(detailsPanel).Single(c => System.Windows.Automation.AutomationProperties.GetName(c) == "Accentfärgad Esc");
            escToggle.IsChecked = false;
            escToggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var boldBtn = Descendants<Button>(detailsPanel).Single(b => System.Windows.Automation.AutomationProperties.GetName(b) == "Teckenvikt: Tydlig");
            Click(boldBtn);
            Pump(150);
            Check(!Field<ThemeChoice>(dialog, "pending").Options.EffectiveAccentEsc
                && Field<ThemeChoice>(dialog, "pending").Options.Details.BoldLegends
                && Field<Button>(dialog, "resetDetails").IsEnabled,
                "toggling Detaljer options updates pending state and enables Reset details");
            var normalWeightBtn = Descendants<Button>(detailsPanel).Single(b => System.Windows.Automation.AutomationProperties.GetName(b) == "Teckenvikt: Normal");
            Click(normalWeightBtn);
            Pick(KeyboardStyle.Classic);
            Pump(120);
            Check(Field<ThemeChoice>(dialog, "pending").Options.Details.AccentEsc == null
                && Field<ThemeChoice>(dialog, "pending").Options.Details == default
                && !Field<Button>(dialog, "resetDetails").IsEnabled,
                "switching to a style matching an AccentEsc override normalizes Details back to default");
            Pick(KeyboardStyle.Obsidian);
            escToggle.IsChecked = false;
            escToggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump(80);
            Click(Field<Button>(dialog, "resetDetails"));
            Pump(120);
            Check(Field<ThemeChoice>(dialog, "pending").Options.Details == default
                && !Field<Button>(dialog, "resetDetails").IsEnabled,
                "resetting details restores defaults");
            Click(Field<Button>(dialog, "profilesModeButton"));
            Pump(150);
            Pick(KeyProfile.Standard);
            Check(!tuning.IsVisible && !detailsPanel.IsVisible && stylesCard.IsVisible && dialog.RenderSize == initialSize
                && Field<Button>(dialog, "ok").PointToScreen(default) == okOrigin
                && Field<ThemeChoice>(dialog, "pending").Options.Finish == default,
                "original key surface remains available without moving the footer");
            themeTabs.SelectedIndex = 2;
            Pick(KeyContrast.Strong);
            Pump(220);
            Check(dialog.RenderSize == initialSize && !pulse.IsEnabled
                && badge.Text == "Förstärkt kontrast"
                && Descendants<RadioButton>(dialog).Where(r => r.GroupName == nameof(KeyContrast))
                    .All(r => !string.IsNullOrWhiteSpace(System.Windows.Automation.AutomationProperties.GetHelpText(r))),
                "contrast has the same frame, a static preview, descriptive help text and updated pill");
            themeTabs.SelectedIndex = 3;
            Pick(KeyFeedback.Clear);
            Pump(230);
            Check(dialog.RenderSize == initialSize && pulse.IsEnabled == SystemParameters.ClientAreaAnimation
                && !SoftKeyTheme.Dark && cfg.Appearance == default
                && badge.Text == "Tydlig återkoppling"
                && Descendants<RadioButton>(dialog).Where(r => r.GroupName == nameof(KeyFeedback))
                    .All(r => !string.IsNullOrWhiteSpace(System.Windows.Automation.AutomationProperties.GetHelpText(r))),
                "only the visible feedback preview animates, descriptions are set and all choices are pending");
            if (pulse.IsEnabled)
            {
                Pump(900);
                Check(Field<int>(sampleView, "phase") != 0, "the preview advances without sending input");
            }
            themeTabs.SelectedIndex = 0;
            Check(!pulse.IsEnabled, "leaving the feedback tab stops its timer");
            Commit("apply");
            var expected = new ThemeOptions(false, ThemeAccent.Petrol, KeyContrast.Strong, KeyFeedback.Clear, KeyboardStyle.Obsidian);
            var custom = storage.Load("settings.json", new Settings());
            Check(dialog.IsVisible && custom.Appearance == expected && cfg.Appearance == expected &&
                SoftKeyTheme.Current == new ThemeChoice(true, expected), "all appearance fields are applied and persisted together");
            Pump(220);
            Capture(dialog, "tema-petrol");
            themeTabs.SelectedIndex = 2;
            Pump(220);
            Capture(dialog, "kontrast");
            themeTabs.SelectedIndex = 3;
            Pump(220);
            Capture(dialog, "aterkoppling");
            themeTabs.SelectedIndex = 1;
            Pick(KeyProfile.Mechanical);
            Click(Field<Button>(dialog, "finishToggle"));
            controls[0].Value = 40;
            Commit("apply");
            Pump(200);
            Capture(dialog, "profil-finjustering-mork");
            Check(dialog.IsVisible && Field<Button>(dialog, "finishToggle").IsEnabled
                && storage.Load("settings.json", new Settings()).Appearance.Finish == new KeyFinish(KeyProfile.Mechanical, Gloss: 40)
                && cfg.Appearance == SoftKeyTheme.Current.Options, "Apply persists the tuned finish and keeps controls active");
            Click(Field<Button>(dialog, "detailsModeButton"));
            Pump(180);
            Capture(dialog, "profil-detaljer-mork");
            Pick(KeyProfile.Standard);
            Commit("apply");
            themeTabs.SelectedIndex = 3;
            Pick(KeyFeedback.Subtle);
            Click(Field<Button>(dialog, "cancel"));
            Pump();
            Check(!pulse.IsEnabled && cfg.Appearance == expected && SoftKeyTheme.Current.Options == expected,
                "canceling an edit preserves applied settings and releases animation");
            var customKeys = Field<Dictionary<KeyDef, Button>>(keyboard, "btn");
            var customLetter = customKeys.Single(k => k.Key.Label == "a");
            var customF = customKeys.Single(k => k.Key.Label == "f");
            var customCaps = customKeys.Single(k => k.Key.Label == "Cap");
            var customEnter = customKeys.Single(k => k.Key.Label == "Enter");
            Check(((SolidColorBrush)customEnter.Value.Background).Color != SoftKeyTheme.Rgb(0x23659A)
                && ((SolidColorBrush)customLetter.Value.BorderBrush).Color == SoftKeyTheme.Rgb(0x858D98),
                "accent and contrast reach existing keys");
            var letterHitBefore = new Rect(customLetter.Value.TranslatePoint(default, keyboard), customLetter.Value.RenderSize);
            Call(keyboard, "UpdateKeyVisual", customLetter.Key, true, true);
            var letterFace = (Border)customLetter.Value.Template.FindName("KeyFace", customLetter.Value);
            var letterGroup = letterFace.RenderTransform as TransformGroup;
            var letterScale = letterGroup?.Children[0] as ScaleTransform;
            var letterShift = letterGroup?.Children[1] as TranslateTransform;
            Check(((SolidColorBrush)customLetter.Value.Background).Color ==
                ((SolidColorBrush)SoftKeyTheme.Sample(SoftKeyKeyDesign.LetterKeyFlash, new ThemeChoice(true, expected))).Color
                && letterScale != null && Math.Abs(letterScale.ScaleX - SoftKeyKeyDesign.PressScale) < 0.005
                && letterShift != null && Math.Abs(letterShift.Y - SoftKeyKeyDesign.PressTravelY) < 0.05
                && new Rect(customLetter.Value.TranslatePoint(default, keyboard), customLetter.Value.RenderSize) == letterHitBefore,
                "the real 3D key plunges smoothly on press while keeping its hitbox stationary");
            Check((bool)customF.Value.GetValue(SoftKeyKeyDesign.HomingKeyProperty)
                && ((Border)customF.Value.Template.FindName("HomingBar", customF.Value)).Visibility == Visibility.Visible
                && !(bool)customLetter.Value.GetValue(SoftKeyKeyDesign.HomingKeyProperty)
                && customCaps.Value.Template.FindName("LedDot", customCaps.Value) == null,
                "homing bars appear on F/J and no LED dot exists on lock keys");
            Capture(keyboard, "tangentbord-petrol");
            Call(keyboard, "UpdateKeyVisual", customLetter.Key, false, false);
            var prevTheme = SoftKeyTheme.Current;
            foreach (var profile in Enum.GetValues<KeyProfile>())
            foreach (bool night in new[] { true, false })
            {
                var opt = new ThemeOptions(false, ThemeAccent.Copper, KeyContrast.Standard, KeyFeedback.Subtle,
                    Depth3D: 70, Finish: new KeyFinish(profile));
                SoftKeyTheme.Apply(new ThemeChoice(night, opt));
                Pump(170);
                Check(letterFace.CornerRadius.TopLeft == KeyCapBorder.Radius(opt, 7)
                    && letterFace.Margin.Bottom == Key3DMetrics.For(opt).BasePx
                    && new Rect(customLetter.Value.TranslatePoint(default, keyboard), customLetter.Value.RenderSize) == letterHitBefore,
                    $"profile {profile} applies with stable targets, dark={night}");
                var pauseKey = customKeys.Single(k => k.Key.Label == "Pse").Value;
                var pauseFace = (Border)pauseKey.Template.FindName("KeyFace", pauseKey);
                Check(pauseFace.Padding.Left == (profile == KeyProfile.Mechanical ? 3 : 0)
                    && pauseFace.Padding.Right == pauseFace.Padding.Left,
                    $"long legends clear the bevel and restore their padding, {profile}, dark={night}");
                Capture(keyboard, $"profil-{profile}-{(night ? "mork" : "ljus")}");
            }
            foreach (var (style, darkMode, capName) in new[]
            {
                (KeyboardStyle.Classic, true, "tangentbord-klassisk-mork"),
                (KeyboardStyle.Classic, false, "tangentbord-klassisk-ljust"),
                (KeyboardStyle.Obsidian, true, "tangentbord-obsidian-mork"),
                (KeyboardStyle.Obsidian, false, "tangentbord-obsidian-ljust"),
                (KeyboardStyle.Retro, true, "tangentbord-retro-mork"),
                (KeyboardStyle.Retro, false, "tangentbord-retro-ljust")
            })
            {
                SoftKeyTheme.Apply(new ThemeChoice(darkMode, new ThemeOptions(false, ThemeAccent.Slate, KeyContrast.Standard, KeyFeedback.Standard, style)));
                Pump(200);
                Capture(keyboard, capName);
            }
            var customEsc = customKeys.Single(k => k.Key.Label == "Esc");
            SoftKeyTheme.Apply(new ThemeChoice(true, new ThemeOptions(false, ThemeAccent.Slate, KeyContrast.Standard, KeyFeedback.Standard, KeyboardStyle.Classic)));
            Pump(150);
            Check(((SolidColorBrush)customLetter.Value.Background).Color == SoftKeyTheme.Rgb(0x272D36)
                && ((SolidColorBrush)customEsc.Value.Background).Color == SoftKeyTheme.Rgb(0x1E232B)
                && !(bool)customF.Value.GetValue(SoftKeyKeyDesign.HomingKeyProperty)
                && ((Border)customF.Value.Template.FindName("HomingBar", customF.Value)).Visibility == Visibility.Collapsed,
                "Classic style restores the original dark palette, neutral Esc and removes homing bars");
            SoftKeyTheme.Apply(new ThemeChoice(true, new ThemeOptions(false, ThemeAccent.Slate, KeyContrast.Standard, KeyFeedback.Standard, KeyboardStyle.Obsidian, Depth3D: 0)));
            Pump(150);
            Call(keyboard, "UpdateKeyVisual", customLetter.Key, true, true);
            Pump(100);
            var flatFace = (Border)customLetter.Value.Template.FindName("KeyFace", customLetter.Value);
            var flatEdge = (Border)customLetter.Value.Template.FindName("KeyEdge", customLetter.Value);
            var flatShift = (TranslateTransform)((TransformGroup)flatFace.RenderTransform).Children[1];
            Check(flatFace.Margin.Bottom == 0 && flatEdge.Visibility == Visibility.Collapsed && Math.Abs(flatShift.Y) < 0.01,
                "0 percent 3D depth renders flat keys with no base wall or press plunge");
            Call(keyboard, "UpdateKeyVisual", customLetter.Key, false, false);
            Pump(100);
            Capture(keyboard, "tangentbord-obsidian-3d0");
            SoftKeyTheme.Apply(new ThemeChoice(true, new ThemeOptions(false, ThemeAccent.Slate, KeyContrast.Standard, KeyFeedback.Standard, KeyboardStyle.Obsidian, Depth3D: 100)));
            Pump(150);
            var deepHitBefore = new Rect(customLetter.Value.TranslatePoint(default, keyboard), customLetter.Value.RenderSize);
            Call(keyboard, "UpdateKeyVisual", customLetter.Key, true, true);
            Pump(100);
            var deepFace = (Border)customLetter.Value.Template.FindName("KeyFace", customLetter.Value);
            var deepShift = (TranslateTransform)((TransformGroup)deepFace.RenderTransform).Children[1];
            Check(deepFace.Margin.Bottom == 6 && Math.Abs(deepShift.Y - 5.0) < 0.05
                && new Rect(customLetter.Value.TranslatePoint(default, keyboard), customLetter.Value.RenderSize) == deepHitBefore,
                "100 percent 3D depth renders deep 6 px keys and plunges 5 px while keeping hitboxes stationary");
            Call(keyboard, "UpdateKeyVisual", customLetter.Key, false, false);
            Pump(100);
            Capture(keyboard, "tangentbord-obsidian-3d100");
            var detailsOpt = new ThemeOptions(false, ThemeAccent.Slate, KeyContrast.Standard, KeyFeedback.Standard,
                KeyboardStyle.Obsidian, Depth3D: 60,
                Details: new KeyDetails(AccentEsc: false, HomingMarks: false, BoldLegends: true, TopLeftLegends: true, MatteTexture: true, LeftLight: true));
            var detailHitBefore = new Rect(customLetter.Value.TranslatePoint(default, keyboard), customLetter.Value.RenderSize);
            SoftKeyTheme.Apply(new ThemeChoice(true, detailsOpt));
            Pump(150);
            var expectedNeutralEsc = ((SolidColorBrush)SoftKeyTheme.Sample(SoftKeyKeyDesign.FunctionKey, new ThemeChoice(true, detailsOpt))).Color;
            var customTwo = customKeys.Single(k => k.Key.Label == "2");
            Check(((SolidColorBrush)customEsc.Value.Background).Color == expectedNeutralEsc
                && ((Border)customF.Value.Template.FindName("HomingBar", customF.Value)).Visibility == Visibility.Collapsed
                && customLetter.Value.FontWeight == FontWeights.ExtraBold
                && customLetter.Value.HorizontalContentAlignment == HorizontalAlignment.Left
                && customLetter.Value.VerticalContentAlignment == VerticalAlignment.Top
                && customTwo.Value.HorizontalContentAlignment == HorizontalAlignment.Center
                && new Rect(customLetter.Value.TranslatePoint(default, keyboard), customLetter.Value.RenderSize) == detailHitBefore,
                "live keyboard applies AccentEsc, HomingMarks, BoldLegends and TopLeftLegends without shifting hitboxes");
            SoftKeyTheme.Apply(prevTheme);
            Pump(150);
            CheckMenuAndDialogIcons();
            var darkWordDir = Directory.CreateTempSubdirectory("SoftKey-dark-words-");
            var darkSavedTexts = new SavedTextStore(new JsonFileStorage(darkWordDir.FullName));
            var darkWordList = new TabbedWordListWindow(() => new[] { "arbete", "hemma" }, _ => null, _ => null, (_, _) => null,
                darkSavedTexts, false, false, _ => Task.FromResult<string>(null), true, _ => true);
            try
            {
                ShowOffscreen(darkWordList);
                Pump();
                var list = (ListBox)typeof(WordListWindow).GetField("wordList", Fields).GetValue(darkWordList);
                var titleText = (TextBlock)typeof(WordListWindow).GetField("listTitle", Fields).GetValue(darkWordList);
                var inputBox = (TextBox)typeof(WordListWindow).GetField("wordInput", Fields).GetValue(darkWordList);
                var item = (ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(0);
                item.ApplyTemplate();
                var rowPresenter = (ContentPresenter)item.Template.FindName("RowContent", item);
                rowPresenter.ApplyTemplate();
                var wordLabel = (TextBlock)list.ItemTemplate.FindName("WordLabel", rowPresenter);
                Check(Ratio(wordLabel.Foreground, SoftKeyPopupDesign.CardSurface) >= 4.5
                    && titleText.Foreground == SoftKeyPopupDesign.PrimaryText
                    && inputBox.Foreground == SoftKeyPopupDesign.PrimaryText,
                    "Ordlista renders readable text for words, headings and inputs in dark theme");
                Capture(darkWordList, "ordlista-mork");
                var wordTabs = Descendants<TabControl>(darkWordList).Single();
                wordTabs.SelectedIndex = 1;
                Pump();
                var specPage = Field<SavedSuggestionsPage>(darkWordList, "specific");
                Call(specPage, "OpenEditor", new object[] { null });
                Pump();
                var unselectedPill = Field<Dictionary<SavedTextKind, RadioButton>>(specPage, "kinds")[SavedTextKind.Password];
                Check(Ratio(unselectedPill.Foreground, SoftKeyKeyDesign.TraySurface) >= 4.5,
                    "Specifika förslag editor keeps unselected type pills readable in dark theme");
            }
            finally
            {
                darkWordList.Close();
                darkWordDir.Delete(true);
            }
            Call(keyboard, "OpenDragKeySettings");
            Pump();
            dragSettings = Field<DragKeySettingsWindow>(keyboard, "dragKeySettingsWin");
            Descendants<TabControl>(dragSettings).Single().SelectedIndex = 1;
            Pump(220);
            Capture(dragSettings, "dragkey-petrol");
            dragSettings.Close();
            Pump();
            Call(keyboard, "UpdateKeyVisual", customLetter.Key, false, false);
            var petrolEmoji = new EmojiPickerWindow(new[] { "☕" }, false, true, _ => { });
            try
            {
                ShowOffscreen(petrolEmoji);
                Pump();
                Call(petrolEmoji, "SetTitleBarHoverForPreview", true);
                Pump(200);
                var pillBrush = (SolidColorBrush)Field<Border>(petrolEmoji, "dragGripPill").Background;
                var edgeBrush = (SolidColorBrush)Field<Border>(petrolEmoji, "dragHeaderTopEdgeHighlight").Background;
                var overlayBrush = (SolidColorBrush)Field<Border>(petrolEmoji, "dragHeaderHoverOverlay").Background;
                Check(pillBrush.Color != SoftKeyTheme.Rgb(0x96D3FF)
                    && edgeBrush.Color != SoftKeyTheme.Rgb(0x72B2E4)
                    && overlayBrush.Color != SoftKeyTheme.Rgb(0x262F3B)
                    && pillBrush.Color == ((SolidColorBrush)SoftKeyTheme.Sample(
                        SoftKeyPopupDesign.GripHover, new ThemeChoice(true, expected))).Color,
                    "emoji picker title bar hover follows the active accent color");
                Capture(petrolEmoji, "emoji-titel-hover-petrol");
            }
            finally { petrolEmoji.Close(); }
            var encodedTheme = new SignInThemeSettings(true, ThemeAccent.Petrol, KeyContrast.Strong, KeyFeedback.Clear, Style: KeyboardStyle.Retro, Depth3D: 100);
            foreach (var profile in Enum.GetValues<KeyProfile>())
            {
                var finish = new KeyFinish(profile, 0, 40, 80, 100).Validated();
                var testChoice = tuned with { Options = tuned.Options with { Finish = finish, Depth3D = 70 } };
                var signIn = testChoice.ToSignIn();
                var profileSettings = new Settings();
                testChoice.CopyTo(profileSettings);
                var backupJson = System.Text.Json.JsonSerializer.Serialize(KeyboardBackupSection.From(profileSettings));
                var fromBackup = new Settings();
                System.Text.Json.JsonSerializer.Deserialize<KeyboardBackupSection>(backupJson).ApplyTo(fromBackup);
                Check(ThemeChoice.From(fromBackup) == testChoice && SignInThemeSettings.Decode(signIn.Encode()) == signIn
                    && ThemeChoice.From(signIn) == testChoice && !signIn.IsSyncedWith(signIn with { Finish = default }, null, null),
                    $"custom {profile} survives backup and sign-in including high DWORD bits");
            }
            Check(SignInThemeSettings.Decode(0x1000) == SignInThemeSettings.Default
                && SignInThemeSettings.Decode(0x1000 | (-1 << 18)) == null
                && new KeyFinish((KeyProfile)99).Validated() == default, "legacy snapshots and invalid surface data are handled safely");
            var customDetails = new KeyDetails(AccentEsc: false, HomingMarks: false, BoldLegends: true, TopLeftLegends: true, MatteTexture: true, LeftLight: true);
            Check(SignInThemeSettings.DecodeDetails(null) == default(KeyDetails)
                && SignInThemeSettings.DecodeDetails(SignInThemeSettings.EncodeDetails(customDetails)) == customDetails
                && SignInThemeSettings.DecodeDetails(3) == null
                && SignInThemeSettings.DecodeDetails(1 << 9) == null
                && !encodedTheme.IsSyncedWith(encodedTheme with { Details = new KeyDetails(BoldLegends: true) }, null, null),
                "KeyDetails companion DWORD round-trips cleanly, rejects invalid bits and participates in sync checks");
            var encodedClassic = new SignInThemeSettings(false, ThemeAccent.Slate, KeyContrast.Standard, KeyFeedback.Standard, Style: KeyboardStyle.Classic, Depth3D: 0);
            var encodedFollow = new SignInThemeSettings(false, ThemeAccent.Petrol, KeyContrast.Strong, KeyFeedback.Clear, FollowWindows: true, Style: KeyboardStyle.Retro, Depth3D: null);
            string[] followMain = ["9", new string('a', 40), "8", "17", "123", "50", "60", "488"];
            string followArg = SoftKeyUpdateInstaller.ThemeArgument(encodedFollow);
            Check(SignInThemeSettings.Decode(encodedTheme.Encode()) == encodedTheme
                && SignInThemeSettings.Decode(encodedClassic.Encode()) == encodedClassic
                && SignInThemeSettings.Decode(encodedFollow.Encode()) == encodedFollow
                && SoftKeyUpdateInstaller.TryParseRequest([SoftKeyUpdateInstaller.ApplyArgument, .. followMain, followArg], false, out var parsedFollow)
                && parsedFollow.Theme == encodedFollow
                && SignInThemeSettings.Decode(0) == null
                && SignInThemeSettings.Decode(0x1000 | 0x0600) == null
                && SignInThemeSettings.Decode(0x1000 | 0x0800) == null
                && SignInThemeSettings.Decode(0x1000 | 0x2000) == null
                && SignInThemeSettings.Decode(0x1000 | (12 << 14)) == null
                && SignInThemeSettings.Decode(0x1000 | (7 << 1)) == null,
                "SignInThemeSettings round-trips valid themes including FollowWindows, Classic/Retro styles and 3D depth, and rejects invalid bits");
            Check(encodedTheme.ResolveLive(userWindowsDark: false, liveDark: false, userWindowsAccent: ThemeAccent.Copper, liveAccent: ThemeAccent.Lavender) == encodedTheme
                && encodedFollow.ResolveLive(userWindowsDark: true, liveDark: false, userWindowsAccent: ThemeAccent.Lavender, liveAccent: ThemeAccent.Copper)
                    == (encodedFollow with { Dark = true, Accent = ThemeAccent.Lavender })
                && encodedFollow.ResolveLive(userWindowsDark: null, liveDark: true, userWindowsAccent: null, liveAccent: ThemeAccent.Copper)
                    == (encodedFollow with { Dark = true, Accent = ThemeAccent.Copper })
                && encodedFollow.ResolveLive(userWindowsDark: null, liveDark: null, userWindowsAccent: null, liveAccent: null) == encodedFollow
                && encodedFollow.IsSyncedWith(encodedFollow with { Dark = true, Accent = ThemeAccent.Copper }, true, ThemeAccent.Petrol) == false
                && (encodedFollow with { Dark = true, Accent = ThemeAccent.Lavender }).IsSyncedWith(encodedFollow, true, ThemeAccent.Lavender)
                && (encodedFollow with { Depth3D = 0 }).IsSyncedWith(encodedFollow with { Depth3D = 100 }, false, ThemeAccent.Petrol) == false
                && (encodedFollow with { Style = KeyboardStyle.Classic }).IsSyncedWith(encodedFollow with { Style = KeyboardStyle.Retro }, false, ThemeAccent.Petrol) == false
                && (encodedFollow with { Depth3D = 60 }).IsSyncedWith(encodedFollow with { Depth3D = null }, false, ThemeAccent.Petrol),
                "SignInThemeSettings ResolveLive and IsSyncedWith respect manual, lock-screen user and SYSTEM live contexts");
            Check(SignInThemeSettings.MapWindowsAccent(0x00, 0x78, 0xD4) == ThemeAccent.Slate
                && SignInThemeSettings.MapWindowsAccent(0x7A, 0x75, 0x74) == ThemeAccent.Slate
                && SignInThemeSettings.MapWindowsAccent(0x87, 0x64, 0xB8) == ThemeAccent.Lavender
                && SignInThemeSettings.MapWindowsAccent(0x00, 0xB7, 0xC3) == ThemeAccent.Petrol
                && SignInThemeSettings.MapWindowsAccent(0x10, 0x7C, 0x10) == ThemeAccent.Petrol
                && SignInThemeSettings.MapWindowsAccent(0xF7, 0x63, 0x0C) == ThemeAccent.Copper
                && SignInThemeSettings.MapWindowsAccent(0xFF, 0xB9, 0x00) == ThemeAccent.Copper
                && SignInThemeSettings.MapWindowsAccent(0xE8, 0x11, 0x23) == ThemeAccent.Burgundy
                && SignInThemeSettings.MapWindowsAccent(0xE3, 0x00, 0x8C) == ThemeAccent.Burgundy,
                "MapWindowsAccent maps representative Windows colors to the closest SoftKey palette");
            var signInSettings = new Settings { AutoClick = false, AlwaysOnTop = false };
            (encodedTheme with { Finish = new KeyFinish(KeyProfile.Porcelain) }).ApplyTo(signInSettings);
            var signInKeyboard = new KeyboardWindow(null, true, signInSettings);
            try
            {
                signInKeyboard.EnableAdaptiveSignInLayout();
                ShowOffscreen(signInKeyboard);
                Pump();
                var signInKeys = Field<Dictionary<KeyDef, Button>>(signInKeyboard, "btn");
                var signInEnter = signInKeys.Single(k => k.Key.Label == "Enter").Value;
                var signInA = signInKeys.Single(k => k.Key.Label == "a").Value;
                var signInF = signInKeys.Single(k => k.Key.Label == "f").Value;
                var signInEsc = signInKeys.Single(k => k.Key.Label == "Esc").Value;
                Check(SoftKeyTheme.Dark && SoftKeyTheme.Current.Options.Accent == ThemeAccent.Petrol
                    && signInKeyboard.Background == SoftKeyKeyDesign.ChassisSurface
                    && signInKeyboard.FrameBorderColor == 0x00887262
                    && ((SolidColorBrush)SoftKeyKeyDesign.WindowSurface).Color == SoftKeyTheme.Rgb(0x191D23)
                    && ((SolidColorBrush)signInEnter.Background).Color != SoftKeyTheme.Rgb(0x23659A)
                    && ((Border)signInA.Template.FindName("KeyFace", signInA)).Margin.Bottom == 6
                    && ((Border)signInA.Template.FindName("KeyFace", signInA)).CornerRadius.TopLeft == 10.5
                    && ((Border)signInF.Template.FindName("HomingBar", signInF)).Visibility == Visibility.Visible
                    && ((SolidColorBrush)signInEsc.Background).Color == ((SolidColorBrush)SoftKeyKeyDesign.EscFace).Color,
                    "sign-in keyboard applies the dark theme, frame color, accent, style and 3D depth on startup");
                Capture(signInKeyboard, "signin-dark-petrol");
                SoftKeyTheme.Apply(new ThemeChoice(true, new ThemeOptions(false, ThemeAccent.Slate, KeyContrast.Standard, KeyFeedback.Standard, KeyboardStyle.Classic, Depth3D: 0)));
                Pump(150);
                Check(((Border)signInA.Template.FindName("KeyFace", signInA)).Margin.Bottom == 0
                    && ((Border)signInA.Template.FindName("KeyEdge", signInA)).Visibility == Visibility.Collapsed
                    && ((SolidColorBrush)signInEsc.Background).Color == ((SolidColorBrush)SoftKeyKeyDesign.FunctionKey).Color
                    && ((Border)signInF.Template.FindName("HomingBar", signInF)).Visibility == Visibility.Collapsed,
                    "sign-in keyboard live-switches to Classic style and flat 0 percent 3D depth");
                SoftKeyTheme.Apply(ThemeChoice.From(encodedTheme));
                Pump(150);
                Field<Button>(signInKeyboard, "signInPinButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Pump();
                var pinOne = Field<Button[]>(signInKeyboard, "signInPinDigitButtons").Single(b => Equals(b.Content, "1"));
                Check(((SolidColorBrush)pinOne.Background).Color == SoftKeyTheme.Rgb(0x453E37),
                    "sign-in PIN keypad uses the configured Retro dark Strong contrast surface");
                Capture(signInKeyboard, "signin-pin-dark-petrol");
                CheckPinDepth(signInKeyboard, pinOne, Capture);
            }
            finally
            {
                signInKeyboard.EnablePreviewClose();
                signInKeyboard.Close();
                SoftKeyTheme.Apply(new ThemeChoice(true, expected));
            }
            var copy = new Settings();
            System.Text.Json.JsonSerializer.Deserialize<KeyboardBackupSection>(
                System.Text.Json.JsonSerializer.Serialize(KeyboardBackupSection.From(custom))).ApplyTo(copy);
            Check(copy.DarkTheme && copy.Appearance == expected, "serialized keyboard backup carries all appearance settings");
            dialog = Open();
            Pick(ThemeAccent.Copper);
            using (File.Open(Path.Combine(dir.FullName, "settings.json"), FileMode.Open, FileAccess.Read, FileShare.None))
                Commit("ok");
            Check(dialog.IsVisible && cfg.Appearance == expected && SoftKeyTheme.Current.Options == expected,
                "a failed accent-only save restores the complete applied palette");
            Field<RadioButton>(dialog, "system").IsChecked = true;
            Commit("ok");
            Check(!dialog.IsVisible && cfg.Appearance.FollowWindows && SoftKeyTheme.Current == ThemeChoice.From(cfg).Resolve(),
                "Follow Windows uses the application preference after OK");
            Call(keyboard, "QueueWindowsThemeRefresh");
            Pump();
            dialog = Open();
            Check(Field<RadioButton>(dialog, "system").IsChecked == true,
                "Follow Windows stays selected across a refresh and reopen");
            Click(Field<Button>(dialog, "cancel"));
            var invalid = new Settings { Appearance = new ThemeOptions(false, (ThemeAccent)300, (KeyContrast)45, (KeyFeedback)(-1)) };
            invalid.Normalize();
            Check(invalid.Appearance == default, "invalid saved options fall back to the original palette");
            CheckSymbolAccents(output);
            int combinations = 0;
            foreach (var profile in Enum.GetValues<KeyProfile>())
            foreach (var style in Enum.GetValues<KeyboardStyle>())
            foreach (bool night in new[] { false, true })
            foreach (var color in Enum.GetValues<ThemeAccent>())
            foreach (var contrast in Enum.GetValues<KeyContrast>())
            foreach (var feedback in Enum.GetValues<KeyFeedback>())
            {
                var choice = new ThemeChoice(night, new ThemeOptions(false, color, contrast, feedback, style,
                    Finish: new KeyFinish(profile)));
                Brush Ink(Brush brush) => SoftKeyTheme.Sample(brush, choice);
                if (Ratio(Ink(SoftKeyKeyDesign.KeyHoverText), Ink(SoftKeyKeyDesign.KeyHover)) < 4.5
                    || Ratio(Ink(SoftKeyKeyDesign.KeyPressedText), Ink(SoftKeyKeyDesign.KeyFlash)) < 4.5
                    || Ratio(Ink(SoftKeyKeyDesign.LetterKeyHoverText), Ink(SoftKeyKeyDesign.LetterKeyHover)) < 4.5
                    || Ratio(Ink(SoftKeyKeyDesign.LetterKeyPressedText), Ink(SoftKeyKeyDesign.LetterKeyFlash)) < 4.5
                    || Ratio(Ink(SoftKeyPopupDesign.GripHover), Ink(SoftKeyPopupDesign.TitleHover)) < 3
                    || Ratio(Ink(SoftKeyPopupDesign.EdgeHover), Ink(SoftKeyPopupDesign.TitleHover)) < 3
                    || Ratio(Ink(SoftKeyPopupDesign.PrimaryText), Ink(SoftKeyPopupDesign.TitleHover)) < 4.5
                    || Ratio(Brushes.White, Ink(SoftKeyPopupDesign.PrimaryAccent)) < 4.5
                    || Ratio(Ink(SoftKeyPopupDesign.SecondaryAccent), Ink(SoftKeyPopupDesign.CardSurface)) < 3
                    || Ratio(Ink(SoftKeyPopupDesign.ActionText), Ink(SoftKeyPopupDesign.ActionSurface)) < 4.5
                    || Ratio(Brushes.White, Ink(SoftKeyKeyDesign.EnterFace)) < 4.5
                    || Ratio(Brushes.White, Ink(SoftKeyKeyDesign.DesktopEnterHover)) < 4.5
                    || Ratio(Ink(SoftKeyKeyDesign.EnterHoverBorder), Ink(SoftKeyKeyDesign.DesktopEnterHover)) < 3
                    || Ratio(Brushes.White, Ink(SoftKeyKeyDesign.DesktopEnterPressed)) < 4.5
                    || Ratio(Brushes.White, Ink(SoftKeyKeyDesign.EscFace)) < 4.5
                    || Ratio(Brushes.White, Ink(SoftKeyKeyDesign.EscHover)) < 4.5
                    || Ratio(Ink(SoftKeyKeyDesign.EscHoverBorder), Ink(SoftKeyKeyDesign.EscHover)) < 3
                    || Ratio(Ink(SoftKeyKeyDesign.LetterKeyText), Ink(SoftKeyKeyDesign.LetterKey)) < 4.5
                    || Ratio(Ink(SoftKeyKeyDesign.ModKeyText), Ink(SoftKeyKeyDesign.FunctionKey)) < 4.5
                    || Ratio(Ink(SoftKeyKeyDesign.ModKeyText), Ink(SoftKeyKeyDesign.ModifierKey)) < 4.5
                    || Ratio(Ink(SoftKeyKeyDesign.HoverBorder), Ink(SoftKeyKeyDesign.KeyHover)) < 3
                    || Ratio(Ink(SoftKeyKeyDesign.KeyPressedBorder), Ink(SoftKeyKeyDesign.KeyFlash)) < 3
                    || Ratio(Ink(SoftKeyKeyDesign.LetterKeyHoverBorder), Ink(SoftKeyKeyDesign.LetterKeyHover)) < 3
                    || Ratio(Ink(SoftKeyKeyDesign.LetterKeyPressedBorder), Ink(SoftKeyKeyDesign.LetterKeyFlash)) < 3
                    || Ratio(Ink(SoftKeyKeyDesign.KeyActiveIndicator), Ink(SoftKeyKeyDesign.KeyFlash)) < 3
                    || Ratio(Ink(SoftKeyKeyDesign.LetterCornerLegendAltGrStandard), Ink(SoftKeyKeyDesign.LetterKeyHover)) < 4.5
                    || Ratio(Ink(SoftKeyKeyDesign.LetterCornerLegendAltGrStandard), Ink(SoftKeyKeyDesign.LetterKey)) < 4.5)
                    throw new Exception($"Low text contrast in {choice}");
                combinations++;
            }
            Check(combinations == 1080, "all four profiles, three styles, both palettes, five accents and all contrast/feedback combinations maintain readable key text");
            SoftKeyTheme.Apply(false);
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
