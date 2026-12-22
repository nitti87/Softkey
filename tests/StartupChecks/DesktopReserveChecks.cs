using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

static partial class StartupChecks
{
    static void DesktopReserveChecks(string output)
    {
        EmergencyDialogChecks(output);
        Check(DesktopCrashRecovery.OnExit(0, true) == DesktopCrashRecovery.ExitAction.Close
            && DesktopCrashRecovery.OnExit(1, true) == DesktopCrashRecovery.ExitAction.Emergency
            && DesktopCrashRecovery.OnExit(1, false) == DesktopCrashRecovery.ExitAction.Recover,
            "a safe keyboard closes normally or goes directly to Starthjälp on failure without restarting");
        Check(DesktopCrashRecovery.TryWatchMode(DesktopCrashRecovery.WatchMode(2, true), out int attemptNumber, out bool safe)
            && safe && attemptNumber == 0, "safe mode survives the guard and watcher command line without a restart budget");
        Check(DesktopCrashRecovery.TryWatchMode(DesktopCrashRecovery.WatchMode(2, false), out attemptNumber, out safe)
            && !safe && attemptNumber == 2 && !DesktopCrashRecovery.TryWatchMode("safe 1", out _, out _)
            && !DesktopCrashRecovery.TryWatchMode("3", out _, out _), "only bounded desktop attempts and the exact safe mode are accepted");
        int runs = 0;
        var pauses = new List<int>();
        Check(DesktopCrashRecovery.SuperviseWatcher(() => runs < 2, () => false,
            () => { if (++runs == 1) throw new IOException(); }, pauses.Add)
            && runs == 2 && pauses.SequenceEqual(new[] { 1000 }), "lost watcher is replaced once while the original keyboard lives");
        runs = 0;
        Check(!DesktopCrashRecovery.SuperviseWatcher(() => true, () => false, () => runs++, _ => { })
            && runs == 3, "watcher restarts are bounded");
        runs = 0;
        Check(DesktopCrashRecovery.SuperviseWatcher(() => true, () => true, () => runs++, _ => { })
            && runs == 0, "the backup watcher does not interfere with an installation");

        var flyout = new EdgeLaunchFlyout { Opacity = 0 };
        try
        {
            Check(WindowPositioning.TryPrimaryWorkArea(out var area)
                && flyout.Position(area, new EdgeLaunchSettings(EdgeLaunchPosition.Right, 4)), "position the isolated rescue indicator");
            int calls = 0, rescue = 0, sounds = 0;
            var attempt = new EdgeLaunchAttempt(flyout, 0, true, () => sounds++,
                (_, _) => { Interlocked.Increment(ref calls); return false; },
                token => !token.IsCancellationRequested && Interlocked.Increment(ref rescue) == 1);
            for (int i = 0; i < 3; i++)
            {
                int now = 600 + i * 1000;
                attempt.IsPending(now);
                Check(SpinWait.SpinUntil(() => Volatile.Read(ref calls) == i + 1, 2000), "initial and bounded edge attempts " + i);
                Pump(35);
                attempt.IsPending(now + 100);
            }
            Check(SpinWait.SpinUntil(() => Volatile.Read(ref rescue) == 1, 2000)
                && attempt.IsPending(3500) && Field<TextBlock>(flyout, "label").Text == "Felsäkert läge"
                && calls == 3 && sounds == 1 && !attempt.Exhausted, "only one rescue and chime after the initial launch and two failures");
            Check(attempt.IsPending(33000) && !attempt.IsPending(36000) && attempt.Exhausted && rescue == 1,
                "a rescue that never becomes ready hands off to Starthjälp once");
            attempt.Dispose();
            using var failed = new EdgeLaunchAttempt(flyout, 0, false, () => sounds++,
                (_, _) => { Interlocked.Increment(ref calls); return false; },
                _ => { Interlocked.Increment(ref rescue); return false; });
            for (int i = 0; i < 3; i++)
            {
                int now = 600 + i * 1000;
                failed.IsPending(now);
                Check(SpinWait.SpinUntil(() => Volatile.Read(ref calls) == i + 4, 2000) && !failed.Exhausted,
                    "no emergency dialog before edge rescue " + i);
                Pump(35);
                failed.IsPending(now + 100);
            }
            Check(SpinWait.SpinUntil(() => Volatile.Read(ref rescue) == 2, 2000), "failed edge rescue was attempted");
            Pump(35);
            Check(failed.IsPending(3000) && !failed.IsPending(6000) && failed.Exhausted && sounds == 1,
                "failed edge rescue hands off after its notice without a second sound");
        }
        finally { flyout.Close(); }

        var directory = Directory.CreateTempSubdirectory("SoftKey-reserve-check-");
        try
        {
            string root = directory.FullName;
            string PathOf(string name) => Path.Combine(root, name);
            void Install(int build)
            {
                foreach (string name in DesktopReserveStore.Files) File.WriteAllText(PathOf(name), build + "-" + name);
                File.WriteAllText(PathOf(SoftKeyUpdateRecovery.VersionFile), build.ToString());
            }
            void Reject(Action action, string message)
            {
                try { action(); }
                catch (InvalidDataException) { Check(true, message); return; }
                throw new Exception(message);
            }
            int verified = 0;
            var store = new DesktopReserveStore(root,
                dir => { if (!Directory.Exists(dir)) throw new DirectoryNotFoundException(); },
                file =>
                {
                    if (File.ReadAllText(file) == "unsigned") throw new InvalidDataException();
                    verified++;
                });
            Check(DesktopReserveStore.Files.Length == 8 && !DesktopReserveStore.Files.Any(SoftKeyUpdateRecovery.IsSignInFile),
                "only desktop and helper files are eligible");
            File.WriteAllText(PathOf("settings.json"), "untouched");
            Install(11);
            Check(SoftKeyDriftStatus.ReserveItem(store) is { Warning: true, State: "Saknas" },
                "status flags an installation made by an older updater without a reserve");
            store.Publish(_ => { });
            var first = store.Read();
            Check(verified == 8 && first.Previous == null && SoftKeyDriftStatus.ReserveItem(store).Good,
                "first generation checks all four executable signatures before and after the probe");
            Install(12);
            Check(SoftKeyDriftStatus.ReserveItem(store) is { Warning: true, State: "Äldre version" },
                "the previous build alone is not reported as a matching repair copy");
            Reject(() => store.Publish(path => File.WriteAllText(Path.Combine(path, "SoftKey.dll"), "damage")),
                "a modified payload after the probe is not promoted");
            Reject(() => store.Publish(_ => throw new InvalidDataException()), "failed startup probe prevents promotion");
            Check(store.Read().Current.Id == first.Current.Id, "failed probe keeps the previously usable generation");
            File.WriteAllText(PathOf("SoftKey.dll"), "unsigned");
            Reject(() => store.Publish(_ => { }), "an untrusted candidate cannot replace a known reserve");
            Install(12);
            store.Publish(_ => { });
            store.Publish(_ => { });
            var second = store.Read();
            Check(SoftKeyDriftStatus.ReserveItem(store).Good, "the current and previous signed copies are both verified");
            string previous = store.Verified(second.Previous);
            Check(File.ReadAllText(Path.Combine(previous, "SoftKey.dll")) == "11-SoftKey.dll"
                && File.Exists(Path.Combine(previous, "SoftKey.runtimeconfig.json")), "a repeated install preserves the distinct previous desktop payload");
            string current = store.Verified(second.Current);
            var attempts = new List<string>();
            bool Run(string path) { attempts.Add(path); return path != root; }
            int repaired = 0;
            Check(DesktopReserve.TryCandidates(store, second, root, () => true, Run, _ => repaired++)
                && attempts.SequenceEqual(new[] { root, previous }) && repaired == 0,
                "a failed safe startup uses the previous copy without downgrading the installation");
            attempts.Clear();
            Check(!DesktopReserve.TryCandidates(store, second, root, () => false, Run, _ => repaired++)
                && attempts.Count == 0, "a locked or busy desktop blocks every fallback");
            File.WriteAllText(PathOf("SoftKey.dll"), "damage");
            File.Delete(PathOf("SoftKey.deps.json"));
            Check(DesktopReserve.TryCandidates(store, second, root, () => true, Run, _ => repaired++)
                && attempts.SequenceEqual(new[] { current }) && repaired == 1,
                "a damaged installation boots the current copy before requesting repair");
            Check(store.Repair() == 2 && store.Repair() == 0 && File.ReadAllText(PathOf("SoftKey.dll")) == "12-SoftKey.dll"
                && File.ReadAllText(PathOf("settings.json")) == "untouched", "repair replaces only damaged or missing program files and is idempotent");
            File.WriteAllText(PathOf(SoftKeyUpdateRecovery.VersionFile), "13");
            Reject(() => store.Repair(), "a stale repair source cannot roll back a new build");
            Install(12);
            File.WriteAllText(PathOf("SoftKey.exe"), "original damage");
            File.WriteAllText(Path.Combine(current, "SoftKey.Startup.runtimeconfig.json"), "damage");
            Check(SoftKeyDriftStatus.ReserveItem(store).Warning, "a damaged reserve triggers a visible warning");
            attempts.Clear();
            Check(DesktopReserve.TryCandidates(store, second, root, () => true, Run, _ => repaired++)
                && attempts.SequenceEqual(new[] { previous }) && repaired == 1,
                "if both primary and current copy fail checks only the intact previous release starts");
            Reject(() => store.Repair(), "a damaged repair source is rejected in its entirety");
            Check(File.ReadAllText(PathOf("SoftKey.exe")) == "original damage" && store.Verified(second.Previous) == previous,
                "failed repair leaves the live installation and previous generation untouched");
            Reject(() => store.Verified(second.Current with { Id = ".." }), "reserve path cannot escape its protected parent");
            Install(13);
            store.Publish(_ => { });
            Check(store.Read().Previous.Id == first.Current.Id, "a damaged current copy never evicts the last intact reserve");
            File.WriteAllText(PathOf("DesktopReserve/generations.json"), "{");
            Check(SoftKeyDriftStatus.ReserveItem(store).Warning, "a malformed catalog cannot report success");
            store.Publish(_ => { });
            Check(SoftKeyDriftStatus.ReserveItem(store).Good && Directory.Exists(previous),
                "a fresh verified copy replaces a malformed catalog without removing unknown directories");
        }
        finally { directory.Delete(recursive: true); }

        var guard = Native.AdditionalInputGuard;
        Native.AdditionalInputGuard = () => false; // no input injection from the test window
        var keyboard = KeyboardWindow.CreateSafeDesktop();
        keyboard.EnablePreviewClose();
        try
        {
            keyboard.Opacity = 0;
            keyboard.ShowInTaskbar = false;
            keyboard.SourceInitialized += (_, _) => Native.MakePassiveOverlay(new WindowInteropHelper(keyboard).Handle);
            int signals = 0;
            var display = new KeyboardStartupDisplay(keyboard, () => signals++);
            display.Observe(true);
            Check(signals == 0, "a responsive dispatcher alone cannot announce a usable keyboard");
            keyboard.Show();
            Pump(120);
            var timer = Field<DispatcherTimer>(keyboard, "dwellTimer");
            var deck = Field<Grid>(keyboard, "keyboardKeyGrid");
            var cfg = keyboard.CurrentSettingsSnapshot();
            Check(cfg.AutoClick && cfg.DwellMs == 800 && cfg.JitterPx == 25 && !cfg.Repeat
                && cfg.MotionFilter == DwellMotionFilter.Off && timer.IsEnabled && Field<DragKeyWindow>(keyboard, "dragKeyWin") != null,
                "safe desktop retains DragKey and standard HeadMouse defaults");
            Check(Field<JsonFileStorage>(keyboard, "storage") == null && Field<SavedTextStore>(keyboard, "savedTextStore") == null
                && Field<DispatcherTimer>(keyboard, "desktopTypingTimer") == null && Field<bool>(keyboard, "settingsReadOnly")
                && Field<bool>(keyboard, "wordsReadOnly"), "safe desktop cannot read or save the personal profile");
            timer.Stop();
            display.Observe(true);
            Check(signals == 0, "an invisible keyboard is not ready");
            keyboard.Opacity = 1;
            display.Observe(true);
            Check(signals == 0, "an inactive Autoclick timer cannot pass readiness");
            timer.Start();
            deck.Visibility = Visibility.Hidden;
            display.Observe(true);
            Check(signals == 0, "a rendered window without visible keys does not pass readiness");
            deck.Visibility = Visibility.Visible;
            keyboard.UpdateLayout();
            display.Observe(false);
            Check(signals == 0, "an inactive desktop cannot report readiness");
            display.Observe(true);
            display.Observe(true);
            keyboard.Opacity = 0;
            Check(signals == 1, "rendered, enabled keys with Autoclick report ready precisely once");
            if (output != null) Render((FrameworkElement)keyboard.Content, Path.Combine(output, "safe-desktop.png"));
        }
        finally { keyboard.Close(); Native.AdditionalInputGuard = guard; }
    }

    static void EmergencyDialogChecks(string output)
    {
        Check(!StartupLauncher.EmergencyHandled(false, false, false)
            && StartupLauncher.EmergencyHandled(true, false, false)
            && StartupLauncher.EmergencyHandled(false, true, false)
            && StartupLauncher.EmergencyHandled(false, false, true),
            "an interrupted autostart can retry after lock, unlike success or deliberate dismissal");
        // Inspect only the launch configuration. No real Windows actions are attached to these windows.
        var command = StartupLauncher.RestartCommand();
        Check(command.FileName == Path.Combine(Environment.SystemDirectory, "shutdown.exe")
            && command.Arguments == "/r /t 0" && !command.UseShellExecute && command.CreateNoWindow,
            "restart request is local, with no force flag or implicit force timeout");
        int reboots = 0, keyboards = 0, retries = 0;
        bool needed = true;
        var pending = new TaskCompletionSource<bool>();
        CancellationToken token = default;
        DesktopRecoveryWindow Open()
        {
            var window = new DesktopRecoveryWindow(() => needed,
                ct => { token = ct; retries++; return pending.Task; },
                () => ++keyboards > 1, () => ++reboots > 1, 800, 25)
            {
                WindowStartupLocation = WindowStartupLocation.Manual, Left = -10000, Top = -10000, ShowActivated = false
            };
            window.Show();
            window.UpdateLayout();
            return window;
        }
        static Button Find(Window w, string text) => Descendants<Button>(w).Single(b =>
            AutomationProperties.GetName(b) is { Length: > 0 } name ? name == text : Equals(b.Content, text));
        static void Click(Button b) => b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        int now = 0;
        void Dwell(DesktopRecoveryWindow w, Button target, bool enter = true)
        {
            w.UpdateLayout();
            var center = target.TranslatePoint(new Point(target.ActualWidth / 2, target.ActualHeight / 2), w);
            if (enter) w.ObserveDwell(null, new Native.POINT { X = 5, Y = 5 }, now += 100, 800, 25);
            for (int i = 0; i <= 16; i++)
                w.ObserveDwell(target, new Native.POINT { X = (int)center.X, Y = (int)center.Y }, now += 100, 800, 25);
        }

        var dialog = Open();
        try
        {
            var restart = Find(dialog, "Starta om datorn");
            var confirm = Find(dialog, "Ja, starta om datorn");
            var again = Find(dialog, "Försök starta SoftKey igen");
            var osk = Find(dialog, "Öppna Windows skärmtangentbord");
            Check(new[] { again, osk, restart }.All(b => b.IsVisible && b.ActualHeight >= 48 && b.ActualWidth >= 300)
                && !confirm.IsVisible, "three large targets and a separate, hidden reboot confirmation");
            Check(new[] { again, osk, restart }.All(b => b.Content is StackPanel p && p.Children.Count == 2
                && p.ActualWidth + b.Padding.Left + b.Padding.Right + 2 <= b.ActualWidth
                && AutomationProperties.GetName(b) == ((TextBlock)p.Children[1]).Text),
                "all three action icons and accessible captions fit without clipping");
            double originalHeight = dialog.ActualHeight;
            var bar = Field<ProgressBar>(dialog, "dwellBar");
            double Top(FrameworkElement element) => element.TranslatePoint(new Point(), dialog).Y;
            Check(Top(bar) < Top(again) && Top(osk) - Top(again) >= again.ActualHeight + 12
                && Top(restart) - Top(osk) >= osk.ActualHeight + 28,
                "progress above the choices and extra separation before computer restart");
            if (output != null) Render(dialog, Path.Combine(output, "emergency.png"));
            Dwell(dialog, restart, false);
            Click(confirm);
            Check(reboots == 0 && !confirm.IsVisible, "initial pointer and out-of-order confirmation are ignored");
            double restartTop = restart.PointToScreen(new Point()).Y;
            Dwell(dialog, restart);
            dialog.UpdateLayout();
            if (output != null) Render(dialog, Path.Combine(output, "emergency-confirm.png"));
            var cancel = Find(dialog, "Avbryt");
            Check(cancel.IsDefault && !confirm.IsDefault && confirm.IsVisible && !restart.IsVisible
                && confirm.PointToScreen(new Point(0, confirm.ActualHeight)).Y < restartTop,
                "cancel is default and a double click cannot land on the confirmation");
            Check(dialog.ActualHeight < originalHeight - 80 && Top(bar) < Top(cancel)
                && Top(cancel) == Top(confirm) && cancel.ActualWidth == confirm.ActualWidth
                && confirm.TranslatePoint(new Point(), dialog).X - cancel.TranslatePoint(new Point(), dialog).X
                    >= cancel.ActualWidth + 16,
                "the compact restart view has equal side-by-side choices and its own visible dwell progress");
            Click(restart);
            Dwell(dialog, confirm, false);
            Check(reboots == 0 && confirm.IsVisible, "a resting pointer cannot carry over into reboot confirmation");
            dialog.ObserveDwell(null, new Native.POINT(), now += 100, 800, 25);
            dialog.ObserveDwell(confirm, new Native.POINT { X = 100, Y = 40 }, now += 100, 800, 25);
            now += 2000;
            Dwell(dialog, confirm, false);
            Check(reboots == 0 && confirm.IsVisible, "a pause in pointer samples cannot confirm a reboot");
            Dwell(dialog, cancel);
            Check(reboots == 0 && dialog.IsVisible && restart.IsVisible, "dwell on Cancel returns to the choices");
            Click(restart);
            Dwell(dialog, confirm);
            Check(reboots == 1 && restart.IsVisible && dialog.IsVisible,
                "a refused reboot requires a new two-step confirmation");
            Click(confirm);
            Click(osk);
            Check(reboots == 1 && keyboards == 1 && dialog.IsVisible, "a failed keyboard launch keeps choices open");
            Dwell(dialog, again);
            Click(again);
            Check(retries == 1 && !restart.IsEnabled && osk.IsEnabled && !again.IsEnabled,
                "a retry is serialized and keeps Windows keyboard available");
            pending.SetResult(false);
            Pump(60);
            Check(again.IsEnabled && restart.IsEnabled && dialog.IsVisible, "failed retry re-enables all choices");
            Click(restart);
            needed = false;
            Click(confirm);
            Check(reboots == 1 && !dialog.IsVisible, "late recovery or desktop lock invalidates confirmation");
        }
        finally { if (dialog.IsVisible) dialog.Close(); }
        needed = true;
        dialog = Open();
        var rebootChoice = Find(dialog, "Starta om datorn");
        var originalSize = rebootChoice.RenderSize;
        void Hover(RoutedEvent action, System.Windows.Media.Brush expected)
        {
            rebootChoice.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, Environment.TickCount) { RoutedEvent = action });
            bool Reached() => ((SolidColorBrush)rebootChoice.Background).Color == ((SolidColorBrush)expected).Color;
            for (int i = 0; i < 40 && !Reached(); i++) Pump(25);
            Check(Reached() && rebootChoice.RenderSize == originalSize, "restart hover preserves its size and palette on " + action.Name);
        }
        Hover(UIElement.MouseEnterEvent, SoftKeyKeyDesign.FrozenBrush(0xF5, 0xDC, 0xD4));
        Hover(UIElement.MouseLeaveEvent, SoftKeyPopupDesign.ErrorSurface);
        Click(rebootChoice);
        dialog.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(dialog), 0, Key.Escape)
            { RoutedEvent = UIElement.PreviewKeyDownEvent });
        Check(dialog.IsVisible && rebootChoice.IsVisible && reboots == 1, "Escape cancels confirmation without rebooting");
        Click(rebootChoice);
        Click(Descendants<Button>(dialog).Single(b => AutomationProperties.GetAutomationId(b) == "CloseWindow"));
        Check(dialog.IsVisible && rebootChoice.IsVisible && reboots == 1, "title close cancels the confirmation");
        Click(Descendants<Button>(dialog).Single(b => Equals(b.Content, "Stäng")));
        Check(!dialog.IsVisible && reboots == 1, "close exits the choices without a restart");
        pending = new TaskCompletionSource<bool>();
        dialog = Open();
        Click(Find(dialog, "Försök starta SoftKey igen"));
        Click(Find(dialog, "Öppna Windows skärmtangentbord"));
        Check(token.IsCancellationRequested && !dialog.IsVisible && dialog.OpenedWindowsKeyboard,
            "opening the Windows keyboard cancels the pending retry");
        pending.SetResult(false);
        pending = new TaskCompletionSource<bool>();
        dialog = Open();
        Click(Find(dialog, "Försök starta SoftKey igen"));
        pending.SetResult(true);
        Pump(60);
        Check(!dialog.IsVisible, "a successful manual retry dismisses the emergency window");
        dialog = Open();
        Click(Find(dialog, "Starta om datorn"));
        Click(Find(dialog, "Ja, starta om datorn"));
        Check(!dialog.IsVisible && reboots == 2, "one simulated reboot after explicit confirmation");
        dialog = Open();
        needed = false;
        Pump(240);
        Check(!dialog.IsVisible && reboots == 2, "a late ready signal dismisses the emergency window without an action");
    }
}
