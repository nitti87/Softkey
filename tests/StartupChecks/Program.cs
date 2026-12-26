using System.Reflection;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Xml.Linq;
using Microsoft.Win32;

static partial class StartupChecks
{
    static int checks;
    const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
    static void Check(bool value, string message) { if (!value) throw new Exception(message); checks++; Console.WriteLine("PASS " + message); }
    static T Field<T>(object value, string name) => (T)value.GetType().GetField(name, Fields).GetValue(value);
    static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        if (root is T match) yield return match;
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        foreach (var item in Descendants<T>(child)) yield return item;
    }
    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            if (args.Length == 3 && args[0] == "--recovery-test-child")
            {
                using var release = EventWaitHandle.OpenExisting(args[1]);
                return release.WaitOne(10_000) ? int.Parse(args[2]) : 99;
            }
            if (args.Length == 2 && args[0] == "--sign-in-start-view")
            {
                string output = Path.GetFullPath(args[1]);
                Directory.CreateDirectory(output);
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
                Configuration();
                SignInStartViewConfiguration();
                SignInStartViewDialog(output);
                ConfiguredSignInStartView();
                app.Shutdown();
                Console.WriteLine($"All {checks} sign-in start view checks passed.");
                return 0;
            }
            if (args.Length == 1 && args[0] == "--system-shortcuts")
            {
                SystemShortcutLogic();
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
                SystemShortcutInterface();
                app.Shutdown();
                Console.WriteLine($"All {checks} system shortcut checks passed.");
                return 0;
            }
            if (args.Length == 2 && args[0] == "--desktop-reserve")
            {
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
                DesktopReserveChecks(Directory.CreateDirectory(args[1]).FullName);
                app.Shutdown();
                Console.WriteLine($"All {checks} desktop reserve checks passed.");
                return 0;
            }
            if (args.Length == 2 && args[0] == "--edge-launch")
            {
                string output = Directory.CreateDirectory(args[1]).FullName;
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
                StartupSettingsChecks(output);
                EdgeLaunchFirstFrame();
                StartupSplashAndEdgeLaunchChecks(output);
                app.Shutdown();
                Console.WriteLine($"All {checks} edge launch checks passed.");
                return 0;
            }
            if (args.Length == 1 && args[0] == "--desktop-recovery")
            {
                DesktopContextName();
                SystemShortcutLogic();
                DesktopRecovery();
                InterruptedUpdateRecovery();
                SignInReserveRecovery();
                BrokerUpdatePause();
                CornerLaunchGesture();
                EdgeLaunchGeometry();
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                EdgeLaunchFirstFrame();
                DesktopRecoveryDialog();
                DesktopReserveChecks(null);
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
                RecoveryPointChecks(Environment.GetEnvironmentVariable("SOFTKEY_RECOVERY_PREVIEW_DIR"));
                DesktopHeightAfterRestart();
                int resumed = 0;
                using (var guard = new SignInMonitorRecovery(Dispatcher.CurrentDispatcher, () => resumed++))
                {
                    guard.Check(Environment.TickCount64);
                    Pump();
                    Check(resumed == 0, "a healthy sign-in monitor is left alone");
                    guard.Check(Environment.TickCount64 + 6000);
                    guard.Check(Environment.TickCount64 + 6000);
                    Pump();
                    Check(resumed == 1, "a stalled sign-in monitor receives one recovery on the dispatcher");
                    guard.Check(Environment.TickCount64 + 6000);
                }
                Pump();
                Check(resumed == 1, "a closed sign-in window cannot be restarted by a queued recovery");
                UndockPositionSaveOrder();
                AdaptiveSignInLayout();
                SignInStartViewConfiguration();
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
                SignInStartViewDialog();
                ConfiguredSignInStartView();
                SystemShortcutInterface();
                app.Shutdown();
                Console.WriteLine($"All {checks} desktop recovery checks passed.");
                return 0;
            }
            if (args.Length == 2 && args[0] == "--dock-duration" && int.TryParse(args[1], out int seconds) && seconds is >= 1 and <= 86400)
            {
                DockDuration(seconds);
                return 0;
            }
            if (args.Length is 1 or 2 && args[0] == "--theme")
            {
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
                try { ThemeChecks(args.Length == 2 ? Directory.CreateDirectory(args[1]).FullName : null); }
                finally { app.Shutdown(); }
                Console.WriteLine($"All {checks} theme checks passed.");
                return 0;
            }
            if (args.Length is 1 or 2 && args[0] == "--dragkey")
            {
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
                var scratch = args.Length == 1 ? Directory.CreateTempSubdirectory("SoftKey-dragkey-ui-") : null;
                var output = scratch ?? Directory.CreateDirectory(args[1]);
                try { BottomDockProportions(); DragKeySettings(output.FullName); DragKeyRefreshChecks(); }
                finally { app.Shutdown(); scratch?.Delete(true); }
                Console.WriteLine($"All {checks} DragKey checks passed.");
                return 0;
            }
            if (args.Length == 1 && args[0] == "--autoclick")
            {
                DwellClickState();
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                DwellPause();
                HeadMouseCalibration();
                KeyIndicators();
                KeyIndicatorClearance();
                DwellKeyboardLayoutChange();
                app.Shutdown();
                Console.WriteLine($"All {checks} Autoclick checks passed.");
                return 0;
            }
            if (args.Length == 1 && args[0] == "--emoji")
            {
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
                EmojiFeatureChecks();
                app.Shutdown();
                Console.WriteLine($"All {checks} emoji checks passed.");
                return 0;
            }
            if (args.Length == 1 && args[0] == "--word-list")
            {
                ProfileBackupRoundTrip();
                SavedTextReplicaRecovery();
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                WordListRowActions();
                ResponsiveWordFeedback();
                WordListScrollChecks();
                SuggestionHeight();
                WordSuggestionPlacementChecks();
                SecondaryKeyLegendsChecks();
                EmojiFeatureChecks();
                app.Shutdown();
                Console.WriteLine($"All {checks} word-list checks passed.");
                return 0;
            }
            if (args.Length == 1 && args[0] == "--update-ui")
            {
                string output = Path.GetFullPath("obj/UpdateUiChecks");
                Directory.CreateDirectory(output);
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
                UpdateUiChecks(output);
                DriftStatus(output);
                app.Shutdown();
                Console.WriteLine($"All {checks} update UI checks passed.");
                return 0;
            }
            if (args.Length == 2 && args[0] is "--keyboard-spacing" or "--keyboard-resize")
            {
                string output = Path.GetFullPath(args[1]);
                Directory.CreateDirectory(output);
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
                if (args[0] == "--keyboard-spacing")
                {
                    KeyboardSpacing(output);
                    SignInShell(output);
                }
                SignInKeyboardMatch(output);
                Console.WriteLine($"All {checks} keyboard and sign-in checks passed.");
                return 0;
            }
            if (args.Length == 2 && args[0] == "--desktop")
            {
                Interface(Path.GetFullPath(args[1]), desktopOnly: true);
                Console.WriteLine($"All {checks} desktop checks passed.");
                return 0;
            }
            if (args.Length == 1 && args[0] == "--desktop-input-target")
            {
                DesktopInputTarget();
                return 0;
            }
            if (args.Length == 2 && args[0] == "--desktop-lock-exit" && args[1] is "event" or "poll")
            {
                DesktopLockExit(args[1] == "event");
                return 0;
            }
            if (args.Length == 1 && args[0] == "--installed-secure-return")
            {
                using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
                using var caller = System.Diagnostics.Process.GetCurrentProcess();
                bool VisibleDesktopKeyboard()
                {
                    var processes = System.Diagnostics.Process.GetProcessesByName("SoftKey");
                    try { return processes.Any(p => p.SessionId == caller.SessionId && p.MainWindowTitle == "SoftKey"); }
                    finally { foreach (var process in processes) process.Dispose(); }
                }
                bool originallyVisible = VisibleDesktopKeyboard();
                Check(StartupLauncher.RestoreAfterSecureDesktop(identity.User.Value), "secure return accepts the signed installed desktop app for the interactive user");
                Check(SpinWait.SpinUntil(VisibleDesktopKeyboard, TimeSpan.FromSeconds(5)), "a desktop keyboard is visible after the installed secure-return launch");
                Console.WriteLine($"Desktop keyboard was already visible: {originallyVisible}");
                return 0;
            }
            if (args.Length == 2 && args[0] == "--installed-startup")
            {
                using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
                using var installedStore = new WindowsStartupStore(identity.User.Value);
                var installed = StartupInstallation.Current(installedStore, Path.GetFullPath(args[1]));
                var installedTasks = new WindowsStartupTasks(identity.User.Value);
                var actual = new StartupConfiguration(installedStore, installed, installedTasks, new WindowsStartupTasks(identity.User.Value, true));
                Check(actual.Read().StartsOnDesktop && !actual.NeedsUpgrade, "the real Windows task is readable and valid for the signed-in user");
                string installedXml = installedTasks.Read();
                Check(StartupTask.ReadDesktop(installedXml, StartupInstallation.Current(installedStore, StartupTask.InstallationRoot(installedXml)), identity.User.Value) != null,
                    "the broker and normal launcher agree on the installed Windows task");
                Check(StartupLauncher.Handoff(identity.User.Value), "the unlocked user can request the signed installed desktop launcher through the broker handoff");
                return 0;
            }
            DwellClickState();
            DesktopRecovery();
            BrokerUpdatePause();
            Configuration();
            KeyboardAccentLabels();
            SecureKeyboardDesktopReturn();
            WordFieldReadRecovery();
            ResponsiveWordFeedback();
            SessionState();
            SecureAttentionLogic();
            SystemShortcutLogic();
            Interface(Path.GetFullPath(args.Length > 0 ? args[0] : "obj/UIAccessTest"));
            Console.WriteLine($"All {checks} startup checks passed.");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
    [DllImport("user32.dll")]
    static extern int GetKeyboardLayoutList(int count, [Out] IntPtr[] layouts);

    static void DwellKeyboardLayoutChange()
    {
        var keyboard = new KeyboardWindow(null, true, new Settings { AutoClick = false });
        keyboard.EnablePreviewClose();
        try
        {
            IntPtr localLayout = Native.CurrentKeyboardLayout;
            var layouts = new IntPtr[GetKeyboardLayoutList(0, null)];
            int count = GetKeyboardLayoutList(layouts.Length, layouts);
            IntPtr alternateLayout = layouts.Take(count).FirstOrDefault(layout => layout != IntPtr.Zero && layout != localLayout);
            IntPtr initialLayout = alternateLayout == IntPtr.Zero ? localLayout : alternateLayout;
            Call(keyboard, "ApplyKeyboardLabels", initialLayout);
            var buttons = Field<Dictionary<KeyDef, Button>>(keyboard, "btn");
            var letter = buttons.Single(pair => pair.Key.Scan == 0x1A).Value;
            var backspace = buttons.Single(pair => pair.Key.Label == "BkSp").Value;
            var tracker = Field<DwellTracker>(keyboard, "dwellTracker");
            bool Tick(Button button, int now) => tracker.Update(10, 10, DwellTarget.SoftKeyRepeat, now, 800, 25, false,
                ((DependencyObject)button, button.DataContext));
            IntPtr DisplayedLayout() => Field<IntPtr>(keyboard, "displayedKeyboardLayout");
            bool Confirm(IntPtr layout) => (bool)Call(keyboard, "ConfirmDwellKeyboardLayout", layout);
            void SetPreviousLayout()
            {
                if (alternateLayout != IntPtr.Zero) Call(keyboard, "ApplyKeyboardLabels", alternateLayout);
                else typeof(KeyboardWindow).GetField("displayedKeyboardLayout", Fields)
                    .SetValue(keyboard, new IntPtr(localLayout.ToInt64() ^ 0x10000));
            }

            bool Focus(int field, int version) => (bool)Call(keyboard, "ConfirmDwellFocus", ((IntPtr)1, (IntPtr)field), version);
            Focus(1, 0);
            Tick(letter, 0);
            Check(Focus(1, 0) && Tick(letter, 800) && !Focus(2, 0) && tracker.Progress(800, 800) == 0,
                "changing fields just before a dwell click cancels the pending key");
            Tick(letter, 0);
            Check(!Focus(2, 1) && tracker.Progress(800, 800) == 0, "a focus event within a shared window restarts dwell");
            var legend = letter.Content;
            Tick(letter, 0);
            Call(keyboard, "ApplyKeyboardLabels", IntPtr.Zero);
            Check(DisplayedLayout() == initialLayout && Equals(legend, letter.Content) && tracker.Progress(400, 800) == 0.5,
                "a transient missing layout preserves the last legend and pending dwell");
            Check(!Confirm(IntPtr.Zero) && DisplayedLayout() == initialLayout && tracker.Progress(800, 800) == 0,
                "a printable dwell cannot dispatch while Windows has no readable target layout");

            SetPreviousLayout();
            Tick(letter, 1000);
            Call(keyboard, "ApplyKeyboardLabels", localLayout);
            Check(DisplayedLayout() == localLayout && !Tick(letter, 1799) && !Tick(letter, 1800) && Tick(letter, 2599),
                "a background layout switch restarts a printable dwell for the full delay");

            tracker.Reset();
            SetPreviousLayout();
            Tick(letter, 3000);
            Check(Tick(letter, 3800) && !Confirm(localLayout) && DisplayedLayout() == localLayout
                && tracker.Progress(3800, 800) == 0,
                "a layout switch immediately before dispatch prevents the pending click");
            Check(!Tick(letter, 3800) && Tick(letter, 4600) && Confirm(localLayout),
                "a fresh dwell can dispatch once the updated layout is stable");

            tracker.Reset();
            SetPreviousLayout();
            Tick(backspace, 5000);
            Call(keyboard, "ApplyKeyboardLabels", localLayout);
            Check(Tick(backspace, 5800), "a layout switch does not restart dwell on a layout-independent key");
        }
        finally { keyboard.CloseForDesktopTransition(); }
    }

    static void AdaptiveSignInLayout(string output = null)
    {
        var settings = new Settings { AutoClick = false, KeyboardArea = new KeyboardAreaSize(566, 244),
            DragKeyPlacement = DragKeyPlacement.Top, SmallDragKeyIcons = true };
        var keyboard = new KeyboardWindow(null, true, settings);
        keyboard.EnablePreviewClose();
        keyboard.EnableAdaptiveSignInLayout();
        keyboard.SetInputGuard(() => true);
        keyboard.ShowActivated = false;
        keyboard.Opacity = 0;
        var typed = new List<string>();
        typeof(KeyboardWindow).GetField("keyInput", Fields).SetValue(keyboard,
            (Func<KeyDef, bool>)(key => { typed.Add(key.Label); return true; }));
        try
        {
            keyboard.Show();
            Pump();
            // The test supplies synthetic displays. Avoid the host display's
            // native drag clamp when checking those calculated coordinates.
            typeof(KeyboardWindow).GetField("positionTrackingReady", Fields).SetValue(keyboard, false);
            var handle = new WindowInteropHelper(keyboard).Handle;
            var dpi = VisualTreeHelper.GetDpi(keyboard);
            Native.RECT Area(double w, double h) => new() { Right = (int)(w * dpi.DpiScaleX), Bottom = (int)(h * dpi.DpiScaleY) };
            bool LeavesMiddleClear(Native.RECT area)
            {
                if (!Native.GetWindowRect(handle, out var actual)) return false;
                var screen = new Rect(area.Left, area.Top, area.Right - area.Left, area.Bottom - area.Top);
                var bounds = new Rect(actual.Left, actual.Top, actual.Right - actual.Left, actual.Bottom - actual.Top);
                var overlap = Rect.Intersect(bounds, SignInPlacement.ReservedArea(screen));
                return screen.Contains(bounds) && (overlap.IsEmpty || overlap.Width == 0 || overlap.Height == 0);
            }
            void Click(string name) => Field<Button>(keyboard, name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            void RenderAdaptive(string fileName)
            {
                if (output == null) return;
                keyboard.Opacity = 1;
                Pump();
                Render(keyboard, Path.Combine(output, fileName));
                keyboard.Opacity = 0;
            }

            var large = Area(1350, 900);
            keyboard.ArrangeAdaptiveSignIn(workArea: large);
            Check(!Field<bool>(keyboard, "signInCompact") && LeavesMiddleClear(large),
                "the full sign-in keyboard fits outside the reserved area on a large display");
            var header = Field<Grid>(keyboard, "signInHeader");
            var dock = Field<Border>(keyboard, "dragKeyDockHost");
            var fold = Field<Button>(keyboard, "signInHide");
            var rightCapsule = Field<Border>(keyboard, "signInRightCapsule");
            var pinButton = Field<Button>(keyboard, "signInPinButton");
            var moveEdgeButton = Field<Button>(keyboard, "signInMoveEdge");
            var signInRoot = Field<Grid>(keyboard, "signInRoot");
            var moveGripBar = Field<Border>(keyboard, "signInMoveGripBar");
            double barCenter = moveGripBar.TranslatePoint(new Point(moveGripBar.ActualWidth / 2, 0), header).X;
            Check(dock.Parent == header && fold.IsVisible && fold.ActualWidth >= 48
                && fold.Content is System.Windows.Shapes.Path && !fold.Focusable
                && AutomationProperties.GetName(fold) == "Fäll ihop tangentbordet"
                && rightCapsule.IsVisible && pinButton.IsVisible && moveEdgeButton.IsVisible
                && Math.Abs(barCenter - header.ActualWidth / 2) <= 2,
                "the full header pairs the compact Autoclick dock with a centered grip and the unified PIN, edge-jump and fold capsule");
            Check(Field<TextBlock>(keyboard, "statusText") == null && signInRoot.RowDefinitions[3].Height.Value == 2,
                "the full sign-in view omits the bottom status bar and keeps only a compact bottom spacer");
            Call(keyboard, "ToggleAutoClick");
            RenderAdaptive("signin-adaptive-full.png");

            Native.GetWindowRect(handle, out var beforePin);
            Click("signInPinButton");
            var pinPanel = Field<Border>(keyboard, "signInPinPanel");
            Native.GetWindowRect(handle, out var pinRect);
            var grip = Field<Border>(keyboard, "signInMoveGrip");
            double pinGripCenter = moveGripBar.TranslatePoint(new Point(moveGripBar.ActualWidth / 2, 0), grip).X;
            int beforeW = beforePin.Right - beforePin.Left, pinW = pinRect.Right - pinRect.Left, pinH = pinRect.Bottom - pinRect.Top;
            Check(Field<bool>(keyboard, "signInPinMode") && pinPanel.IsVisible
                && !Field<Grid>(keyboard, "dragKeyLayout").IsVisible
                && AutomationProperties.GetName(pinButton) == "Vanligt tangentbord",
                "the PIN button activates the PIN keypad view");
            var abcIcon = Field<Image>(keyboard, "signInPinKeyboardGlyph");
            Check(abcIcon.IsVisible && abcIcon.ActualWidth == 14 && !abcIcon.IsHitTestVisible,
                "the PIN view shows the keyboard glyph inside the ABC target");
            CheckKeyboardIconPixels((DrawingImage)abcIcon.Source, 14);
            Check(pinW < beforeW - 150 && LeavesMiddleClear(large),
                $"the PIN window contracts outside the reserved area ({beforeW} -> {pinW}x{pinH} at {pinRect.Left},{pinRect.Top})");
            Check(Math.Abs(pinPanel.ActualWidth - (pinW / dpi.DpiScaleX - pinPanel.Margin.Left - pinPanel.Margin.Right)) <= 1,
                $"the PIN tray fills the compact window ({pinPanel.ActualWidth:0.##} vs {pinW / dpi.DpiScaleX:0.##})");
            Check(Math.Abs(pinGripCenter - grip.ActualWidth / 2) <= 2,
                $"the compact PIN header keeps the grip bar centered ({pinGripCenter:0.##} vs {grip.ActualWidth / 2:0.##}, grip={grip.ActualWidth:0.##}, bar={moveGripBar.ActualWidth:0.##})");
            var pinDigits = Field<Button[]>(keyboard, "signInPinDigitButtons");
            var one = pinDigits.Single(b => Equals(b.Content, "1"));
            var zero = pinDigits.Single(b => Equals(b.Content, "0"));
            var backspace = Descendants<Button>(pinPanel).Single(b => AutomationProperties.GetName(b) == "Backsteg");
            var enter = Descendants<Button>(pinPanel).Single(b => AutomationProperties.GetName(b) == "Enter");
            CheckPinHover(one, SoftKeyKeyDesign.KeyHover);
            CheckPinHover(backspace, SoftKeyKeyDesign.KeyHover);
            CheckPinHover(enter, SoftKeyKeyDesign.EnterHover);
            one.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(one.Background == SoftKeyKeyDesign.KeyFlash
                && one.GetValue(SoftKeyKeyDesign.IndicatorBrushProperty) == SoftKeyKeyDesign.SlateAccent,
                "clicking a PIN digit immediately uses the pressed color and indicator");
            zero.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(one.GetValue(SoftKeyKeyDesign.IndicatorBrushProperty) == null
                && zero.GetValue(SoftKeyKeyDesign.IndicatorBrushProperty) != null,
                "the PIN keypad only shows feedback on the most recent click");
            backspace.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(backspace.Background == SoftKeyKeyDesign.KeyFlash, "PIN Backspace receives the same click feedback");
            enter.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(enter.Background == SoftKeyKeyDesign.EnterPressed
                && enter.GetValue(SoftKeyKeyDesign.IndicatorBrushProperty) == Brushes.White,
                "PIN Enter uses a distinct pressed fill and a legible white indicator");
            Pump(240);
            Check(enter.GetValue(SoftKeyKeyDesign.IndicatorBrushProperty) == null,
                "PIN click feedback clears after the shared press interval");
            Check(typed.SequenceEqual(new[] { "1", "0", "BkSp", "Enter" }),
                "the PIN keypad sends digits, Backspace and Enter through the shared key handler");
            RenderAdaptive("signin-adaptive-pin.png");
            typed.Clear();
            Click("signInPinButton");
            Native.GetWindowRect(handle, out var afterPin);
            Check(!Field<bool>(keyboard, "signInPinMode") && !pinPanel.IsVisible
                && !abcIcon.IsVisible
                && Field<Grid>(keyboard, "dragKeyLayout").IsVisible
                && Math.Abs(afterPin.Left - beforePin.Left) <= 2 && Math.Abs(afterPin.Top - beforePin.Top) <= 2
                && Math.Abs(afterPin.Right - beforePin.Right) <= 2 && Math.Abs(afterPin.Bottom - beforePin.Bottom) <= 2,
                $"toggling the PIN button again restores the shared keyboard bounds ({beforePin.Left},{beforePin.Top},{beforePin.Right},{beforePin.Bottom} -> {afterPin.Left},{afterPin.Top},{afterPin.Right},{afterPin.Bottom})");

            Native.GetWindowRect(handle, out var beforeEdgeMove);
            WindowPositioning.TryWorkArea(beforeEdgeMove, out var realEdgeArea);
            keyboard.ArrangeAdaptiveSignIn(workArea: realEdgeArea);
            Click("signInMoveEdge");
            Native.GetWindowRect(handle, out var afterTopMove);
            Check(afterTopMove.Top == realEdgeArea.Top
                && AutomationProperties.GetName(moveEdgeButton) == "Flytta tangentbordet till nederkanten",
                "the sign-in edge button moves the keyboard cleanly to the top edge");
            Click("signInMoveEdge");
            Native.GetWindowRect(handle, out var afterBottomMove);
            Check(afterBottomMove.Bottom == realEdgeArea.Bottom
                && AutomationProperties.GetName(moveEdgeButton) == "Flytta tangentbordet till överkanten",
                "clicking the sign-in edge button again returns the keyboard to the bottom edge");
            Click("signInPinButton");
            Click("signInHide");
            Check(Field<bool>(keyboard, "signInParked"), "the compact PIN view can park cleanly");
            Click("signInShow");
            Check(!Field<bool>(keyboard, "signInParked") && Field<bool>(keyboard, "signInPinMode") && pinPanel.IsVisible,
                "reopening from the parked capsule returns directly to the compact PIN view");
            Click("signInPinButton");
            Check(!Field<bool>(keyboard, "signInPinMode") && !pinPanel.IsVisible,
                "switching back to ABC from a reopened PIN view restores the full keyboard");
            Call(keyboard, "ToggleAutoClick");

            var small = Area(854, 480);
            keyboard.ArrangeAdaptiveSignIn(workArea: small);
            Check(Field<bool>(keyboard, "signInCompact") && !Field<bool>(keyboard, "signInParked") && LeavesMiddleClear(small)
                && signInRoot.RowDefinitions[3].Height.Value == 0,
                "the compact keyboard keeps the middle free at a logical 854 by 480 without a status bar");
            var compactEnter = Field<Button>(keyboard, "signInEnter");
            Check(!compactEnter.IsVisible, "the compact letters page omits the duplicate header Enter button");
            RenderAdaptive("signin-adaptive-compact.png");

            static void CheckPinHover(Button button, Brush hover)
            {
                button.UpdateLayout();
                Pump(50);
                var previousBounds = button.RenderSize;
                button.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, Environment.TickCount)
                    { RoutedEvent = UIElement.MouseEnterEvent });
                // Wait for the actual WPF animation clock even when earlier render tests have queued frames.
                for (int attempt = 0; attempt < 40 && ((SolidColorBrush)button.Background).Color != ((SolidColorBrush)hover).Color; attempt++)
                    Pump(25);
                Check(((SolidColorBrush)button.Background).Color == ((SolidColorBrush)hover).Color
                    && button.RenderSize == previousBounds, $"PIN {AutomationProperties.GetName(button)} hover changes color without moving the target");
                button.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, Environment.TickCount)
                    { RoutedEvent = UIElement.MouseLeaveEvent });
            }
            var rows = Field<Grid[]>(keyboard, "signInKeyRows");
            var keys = Field<Dictionary<KeyDef, Button>>(keyboard, "btn");
            var reachable = keys.Where(pair => pair.Value.IsVisible).Select(pair => pair.Key).ToHashSet();
            Check(rows[2].IsVisible && !rows[1].IsVisible && dock.Parent == header
                && fold.IsVisible && fold.TranslatePoint(default, header).X >= dock.ActualWidth,
                "the compact letter view keeps the Autoclick control in the same row as the page switch");
            Click("signInBackspace"); Click("signInPage");
            Check(compactEnter.IsVisible, "the compact number and function page reveals the header Enter button");
            RenderAdaptive("signin-adaptive-compact-symbols.png");
            Click("signInEnter");
            Check(rows[1].IsVisible && !rows[2].IsVisible && typed.SequenceEqual(new[] { "BkSp", "Enter" }),
                "the number and function page keeps the existing key handlers and the fixed editing buttons");
            Check(keys.All(pair => pair.Value.IsVisible || reachable.Contains(pair.Key)),
                "the two compact pages preserve access to all sign-in keys");

            var notebook = Area(683, 400);
            keyboard.ArrangeAdaptiveSignIn(workArea: notebook);
            Check(Field<bool>(keyboard, "signInCompact") && !Field<bool>(keyboard, "signInParked") && LeavesMiddleClear(notebook),
                "the compact view can stay open at a logical 683 by 400 with a small dock");

            var tiny = Area(512, 300);
            keyboard.ArrangeAdaptiveSignIn(workArea: tiny);
            var show = Field<Button>(keyboard, "signInShow");
            var autoClick = Field<Button>(keyboard, "signInParkedAutoclick");
            var parkedGrip = Field<Border>(keyboard, "signInParkedGrip");
            var parkedGripCenter = parkedGrip.PointToScreen(new Point(parkedGrip.ActualWidth / 2, parkedGrip.ActualHeight / 2));
            Check(Field<bool>(keyboard, "signInParked") && LeavesMiddleClear(tiny)
                && parkedGrip.IsVisible && (bool)Call(keyboard, "IsSignInMoveAreaAt", parkedGripCenter)
                && show.IsVisible && show.ActualWidth >= 48 && autoClick.ActualWidth >= 48
                && autoClick.TranslatePoint(default, show).X >= show.ActualWidth
                && show.Content is StackPanel showContent && showContent.Children.OfType<TextBlock>().Single().Text == "Visa"
                && AutomationProperties.GetName(show) == "Visa tangentbordet" && !show.Focusable,
                "a smaller screen starts with separate, movable reopen and Autoclick controls");
            var showIcon = Descendants<Image>(show).Single();
            Check(showIcon.IsVisible && showIcon.ActualWidth == 16 && !showIcon.IsHitTestVisible,
                "the parked sign-in view shows the keyboard glyph inside the reopen target");
            CheckKeyboardIconPixels((DrawingImage)showIcon.Source, 16);
            void CheckParkedAutoclick(bool active)
            {
                var icon = active ? DragKeySymbol.AutoClick : DragKeySymbol.AutoClickPaused;
                Check(autoClick.Content is Viewbox { Child: Image artwork } viewbox
                    && artwork.Source == DragKeySymbols.Image(icon)
                    && viewbox.Width == DragKeyButton.SignInIconSize && viewbox.Height == DragKeyButton.SignInIconSize
                    && (autoClick.GetValue(SoftKeyKeyDesign.IndicatorBrushProperty) == SoftKeyKeyDesign.SlateAccent) == active
                    && AutomationProperties.GetItemStatus(autoClick) == (active ? "På" : "Av"),
                    "the parked Autoclick icon, dot, and accessible status reflect the current setting");
            }
            CheckParkedAutoclick(false);
            RenderAdaptive("signin-adaptive-parked-off.png");
            Click("signInParkedAutoclick");
            CheckParkedAutoclick(true);
            RenderAdaptive("signin-adaptive-parked-on.png");
            Click("signInParkedAutoclick");
            CheckParkedAutoclick(false);
            keyboard.ArrangeAdaptiveSignIn(reopen: true, workArea: tiny);
            Check(!Field<bool>(keyboard, "signInParked") && Field<Button>(keyboard, "signInHide").IsVisible,
                "the parked keyboard can reopen for typing even when no non-overlapping placement fits");
            Click("signInHide");
            Check(Field<bool>(keyboard, "signInParked") && Field<Button>(keyboard, "signInParkedAutoclick").IsVisible,
                "the field can be uncovered again with Autoclick still available");
            Click("signInShow");
            Check(!Field<bool>(keyboard, "signInParked") && fold.IsVisible, "the Visa button reopens the keyboard");
            keyboard.ArrangeAdaptiveSignIn(park: true, workArea: large);
            Native.GetWindowRect(handle, out var parkedLarge);
            Check(LeavesMiddleClear(large) && large.Bottom - parkedLarge.Bottom >= (int)Math.Round(50 * dpi.DpiScaleY),
                "the parked sign-in bar leaves safe clearance above Windows corner buttons");
        }
        finally { keyboard.CloseForDesktopTransition(); }
    }

    [DllImport("user32.dll")]
    static extern uint GetGuiResources(IntPtr process, uint flags);

    static void DockDuration(int seconds)
    {
        var folder = Directory.CreateTempSubdirectory("SoftKey-dock-duration-");
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var storage = new JsonFileStorage(folder.FullName);
        if (!storage.Save("settings.json", new Settings { AutoClick = false, AlwaysOnTop = false,
            DragKeyPlacement = DragKeyPlacement.Floating })) throw new IOException();
        Native.AdditionalInputGuard = () => false;
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        var keyboard = new KeyboardWindow(storage) { Opacity = 0, ShowActivated = false, IsHitTestVisible = false };
        keyboard.EnablePreviewClose();
        try
        {
            keyboard.Show();
            var toolbar = Field<DragKeyWindow>(keyboard, "dragKeyWin");
            toolbar.Opacity = 0;
            toolbar.IsHitTestVisible = false;
            Field<DispatcherTimer>(keyboard, "dwellTimer").Stop();
            Field<DispatcherTimer>(keyboard, "desktopTypingTimer").Stop();
            Pump();
            var handle = new WindowInteropHelper(toolbar).Handle;
            var origin = WindowPositioning.Capture(handle) ?? throw new Exception("Missing toolbar");
            var timer = System.Diagnostics.Stopwatch.StartNew();
            var sides = new[] { DragKeyPlacement.Top, DragKeyPlacement.Left, DragKeyPlacement.Right, DragKeyPlacement.Bottom };
            int cycles = 0;
            long nextReport = 60000;
            void Report()
            {
                process.Refresh();
                Console.WriteLine($"cycles={cycles} seconds={timer.Elapsed.TotalSeconds:F1} managed={GC.GetTotalMemory(true)} private={process.PrivateMemorySize64} handles={process.HandleCount} GDI={GetGuiResources(process.Handle, 0)} USER={GetGuiResources(process.Handle, 1)}");
            }
            Report();
            while (timer.Elapsed.TotalSeconds < seconds)
            {
                Call(keyboard, "SetDragKeyPlacementAt", sides[cycles % sides.Length], 0.5, null);
                Pump(20);
                if (toolbar.IsVisible) throw new Exception("Toolbar did not dock");
                Call(keyboard, "FloatDragKeyFromBackground", default(Point));
                Pump(20);
                if (!toolbar.IsVisible || WindowPositioning.Capture(handle) != origin) throw new Exception("Toolbar return drift");
                cycles++;
                if (timer.ElapsedMilliseconds >= nextReport) { Report(); nextReport += 60000; }
            }
            Report();
            Check(cycles > 0, "every completed dock cycle restored the original position");
        }
        finally
        {
            keyboard.CloseForDesktopTransition();
            app.Shutdown();
            folder.Delete(true);
        }
    }

    static void UndockPositionSaveOrder()
    {
        var folder = Directory.CreateTempSubdirectory("SoftKey-undock-");
        var storage = new JsonFileStorage(folder.FullName);
        storage.Save("settings.json", new Settings { AutoClick = false, AlwaysOnTop = false,
            DragKeyPlacement = DragKeyPlacement.Top });
        var keyboard = new KeyboardWindow(storage);
        keyboard.EnablePreviewClose();
        try
        {
            ShowOffscreen(keyboard);
            var keyboardHandle = new WindowInteropHelper(keyboard).Handle;
            Check(WindowPositioning.TryPrimaryWorkArea(out var area)
                && Native.MoveWithoutActivation(keyboardHandle, area.Left + 20, area.Top + 35),
                "the undock test places the keyboard over the toolbar's return area");
            var keyboardPosition = WindowPositioning.Capture(keyboardHandle);
            var position = new WindowPosition(keyboardPosition.X + 20, keyboardPosition.Y + 40);
            Field<Settings>(keyboard, "cfg").DragKeyPosition = position;
            var toolbar = Field<DragKeyWindow>(keyboard, "dragKeyWin");
            WindowPosition firstVisiblePosition = null;
            bool aboveKeyboardWhenShown = false;
            toolbar.IsVisibleChanged += (_, e) =>
            {
                if (e.NewValue is not true) return;
                var toolbarHandle = new WindowInteropHelper(toolbar).Handle;
                firstVisiblePosition ??= WindowPositioning.Capture(toolbarHandle);
                aboveKeyboardWhenShown = Native.IsWindowAbove(toolbarHandle, keyboardHandle);
            };
            var saveTimer = Field<DispatcherTimer>(keyboard, "positionSaveTimer");
            using var storageBusy = new ManualResetEventSlim();
            using var releaseStorage = new ManualResetEventSlim();
            using var storageReleased = new ManualResetEventSlim();
            var writer = Task.Run(() =>
            {
                lock (Field<object>(keyboard, "storageWriteLock"))
                {
                    storageBusy.Set();
                    releaseStorage.Wait(TimeSpan.FromSeconds(5));
                    storageReleased.Set();
                }
            });
            try
            {
                Check(storageBusy.Wait(TimeSpan.FromSeconds(2)), "a background save holds the storage lock");
                saveTimer.Start();
                Pump(500);
                Check(!saveTimer.IsEnabled, "the position save is queued while DragKey is docked");
                Call(keyboard, "FloatDragKeyFromBackground", new Point(40, 40));
                Check(!storageReleased.IsSet && toolbar.IsVisible
                    && storage.Load("settings.json", new Settings()).DragKeyPlacement == DragKeyPlacement.Top,
                    "undocking completes on the UI thread while settings storage is still busy");
                Check(firstVisiblePosition == position && aboveKeyboardWhenShown
                    && WindowPositioning.Capture(keyboardHandle) == keyboardPosition,
                    "DragKey first appears at its saved overlapping position above the stationary keyboard");
            }
            finally
            {
                releaseStorage.Set();
                writer.GetAwaiter().GetResult();
            }
            for (int attempt = 0; attempt < 40 && storage.Load("settings.json", new Settings()).DragKeyPlacement != DragKeyPlacement.Floating; attempt++)
                Pump(50);
            var saved = storage.Load("settings.json", new Settings());
            var actual = WindowPositioning.Capture(new WindowInteropHelper(toolbar).Handle);
            Check(saved.DragKeyPlacement == DragKeyPlacement.Floating && saved.DragKeyPosition == actual && actual == position,
                "the delayed save cannot restore the old docked state over the floating position");
        }
        finally
        {
            keyboard.CloseForDesktopTransition();
            folder.Delete(recursive: true);
        }
    }

    static void DesktopHeightAfterRestart()
    {
        string folder = Path.Combine(Path.GetTempPath(), "SoftKey-height-" + Guid.NewGuid().ToString("N"));
        var storage = new JsonFileStorage(folder);
        try
        {
            foreach (var (hiddenTitle, menuAbove, fontPercent, heightChange) in new[]
                { (false, false, 100, 160), (true, false, 100, 160), (true, true, 100, 160),
                  (true, true, 125, 35), (true, true, 75, 160) })
            {
                storage.Save("settings.json", new Settings { AutoClick = false, AlwaysOnTop = false,
                    HasPersonalKeyboardLayout = true, KeyFontSizePercent = fontPercent, SmallDragKeyIcons = true,
                    DragKeyPlacement = DragKeyPlacement.Top, HideKeyboardTitleBar = hiddenTitle, MenuAboveDragKey = menuAbove });
                KeyboardWindow Open()
                {
                    var window = new KeyboardWindow(storage, false, null, useInstalledLayout: true);
                    window.EnablePreviewClose();
                    ShowOffscreen(window);
                    return window;
                }

                double frame, keys;
                var previous = Open();
                try
                {
                    previous.Width += 180;
                    previous.Height += heightChange;
                    Pump();
                    frame = previous.ActualHeight;
                    keys = Field<Grid>(previous, "keyboardKeyGrid").ActualHeight;
                    Check((bool)Call(previous, "SaveSettings"), "the updater saves the resized keyboard before exit");
                }
                finally { previous.CloseForDesktopTransition(); }

                var restored = Open();
                try
                {
                    double restoredKeys = Field<Grid>(restored, "keyboardKeyGrid").ActualHeight;
                    Check(Math.Abs(restored.ActualHeight - frame) <= 1,
                        $"the resized frame survives update restart (compact {hiddenTitle}, menu above {menuAbove}, font {fontPercent}%, {frame} to {restored.ActualHeight})");
                    Check(Math.Abs(restoredKeys - keys) <= 1,
                        $"the key area keeps its height after update restart with a top dock (compact {hiddenTitle}, menu above {menuAbove}, {keys} to {restoredKeys})");
                }
                finally { restored.CloseForDesktopTransition(); }
            }
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    static void DesktopContextName()
    {
        var expected = new StringBuilder(256);
        Check(ReadDesktopName(GetThreadDesktop(GetCurrentThreadId()), 2, expected, expected.Capacity * sizeof(char), out _)
            && expected.Length > 0, "Windows reports the current thread's desktop name");
        Check(DesktopContext.CurrentName == expected.ToString(),
            "the optimized desktop lookup preserves the full name that the lock-screen broker checks");
    }

    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint thread);
    [DllImport("user32.dll", EntryPoint = "GetUserObjectInformationW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool ReadDesktopName(IntPtr desktop, int index, StringBuilder value, int bytes, out int needed);

    static void InterruptedUpdateRecovery()
    {
        var directory = Directory.CreateTempSubdirectory("SoftKey-interrupted-update-");
        try
        {
            string main = directory.CreateSubdirectory("Desktop").FullName;
            string logon = directory.CreateSubdirectory("SignIn").FullName;
            string stage = Directory.CreateDirectory(Path.Combine(main, SoftKeyUpdateRecovery.StagePrefix + Guid.NewGuid().ToString("N"))).FullName;
            string original = "previous";
            string next = "updated";
            var files = SoftKeyUpdateArchive.ExpectedFiles.Select(name => (Name: name, SignIn: false))
                .Concat(SoftKeyUpdateArchive.ExpectedFiles.Where(name => name.StartsWith("SoftKey.Logon.") || name.StartsWith("SoftKey.Locked."))
                    .Select(name => (Name: name, SignIn: true))).ToArray();
            string Destination((string Name, bool SignIn) file) => Path.Combine(file.SignIn ? logon : main, file.Name);
            foreach (var file in files) File.WriteAllText(Destination(file), original);
            string version = Path.Combine(main, SoftKeyUpdateRecovery.VersionFile);
            File.WriteAllText(version, "41");

            var journal = SoftKeyUpdateRecovery.Prepare(main, logon, stage, separateSignIn: true, files);
            Check(!SoftKeyUpdateRecovery.IsPending(main), "a failed preparation leaves the current installation selected");
            SoftKeyUpdateRecovery.Begin(main, journal);
            File.Move(Path.Combine(main, SoftKeyUpdateRecovery.PendingFile), Path.Combine(main, SoftKeyUpdateRecovery.LegacyPendingFile));
            File.WriteAllText(Destination(files[0]), next);
            File.Delete(Destination(files[^1]));
            File.WriteAllText(version, "42");
            string backup = Path.Combine(stage, "1.backup");
            File.WriteAllText(backup, "damaged");
            bool rejected = false;
            try { SoftKeyUpdateRecovery.Restore(main, logon, SoftKeyUpdateRecovery.Read(main)); }
            catch (InvalidDataException) { rejected = true; }
            Check(rejected && SoftKeyUpdateRecovery.IsPending(main) && File.ReadAllText(Destination(files[0])) == next,
                "a damaged recovery snapshot is rejected before changes and leaves recovery pending");

            File.WriteAllText(backup, original);
            SoftKeyUpdateRecovery.Restore(main, logon, SoftKeyUpdateRecovery.Read(main));
            Check(files.All(file => File.ReadAllText(Destination(file)) == original) && File.ReadAllText(version) == "41"
                && !SoftKeyUpdateRecovery.IsPending(main) && File.Exists(backup),
                "reopening the journal restores both installations and the version stamp, including a missing file");

            SoftKeyUpdateRecovery.Begin(main, journal);
            foreach (var file in files) File.WriteAllText(Destination(file), next);
            bool startupRejected = false;
            try
            {
                SoftKeyUpdateRecovery.Commit(main, stage, 42, 41,
                    confirmStartup: () => throw new TimeoutException("Simulated lock-screen startup failure."));
            }
            catch (TimeoutException) { startupRejected = true; }
            Check(startupRejected && SoftKeyUpdateRecovery.IsPending(main) && File.ReadAllText(version) == "41"
                && !File.Exists(Path.Combine(stage, "previous-build")),
                "an unconfirmed lock-screen startup leaves the previous build and rollback journal intact");

            SoftKeyUpdateRecovery.Restore(main, logon, SoftKeyUpdateRecovery.Read(main));
            Check(files.All(file => File.ReadAllText(Destination(file)) == original),
                "the installation can roll back after lock-screen startup fails");

            SoftKeyUpdateRecovery.Begin(main, journal);
            foreach (var file in files) File.WriteAllText(Destination(file), next);
            string oldRunner = Directory.CreateDirectory(Path.Combine(main, ".update-runner-" + Guid.NewGuid().ToString("N"))).FullName;
            string currentRunner = Directory.CreateDirectory(Path.Combine(main, ".update-runner-" + Guid.NewGuid().ToString("N"))).FullName;
            string customRunner = Directory.CreateDirectory(Path.Combine(main, ".update-runner-custom")).FullName;
            SoftKeyUpdateInstaller.CleanupOldRunners(main, currentRunner);
            Check(Directory.Exists(oldRunner) && Directory.Exists(currentRunner),
                "runner cleanup waits while an update recovery journal is still pending");

            bool confirmedWhilePending = false;
            SoftKeyUpdateRecovery.Commit(main, stage, 42, 41,
                confirmStartup: () => confirmedWhilePending = SoftKeyUpdateRecovery.IsPending(main));
            Check(!SoftKeyUpdateRecovery.IsPending(main) && File.ReadAllText(version) == "42"
                && confirmedWhilePending && File.ReadAllText(Path.Combine(stage, "previous-build")) == "41",
                "committing publishes the new version and retains its complete previous backup");

            SoftKeyUpdateInstaller.CleanupOldRunners(main, currentRunner);
            Check(!Directory.Exists(oldRunner) && Directory.Exists(currentRunner) && Directory.Exists(customRunner),
                "cleanup removes previous update runners immediately once committed while keeping the active runner and unfamiliar folders");

            var task = System.Xml.Linq.XDocument.Parse(SoftKeyUpdateRecovery.CreateTaskXml(stage)).Root;
            var ns = task.Name.Namespace;
            Check(task.Element(ns + "Triggers").Element(ns + "BootTrigger") != null
                && task.Element(ns + "Principals").Element(ns + "Principal").Element(ns + "UserId").Value == "S-1-5-18"
                && task.Element(ns + "Actions").Element(ns + "Exec").Element(ns + "Arguments").Value == SoftKeyUpdateInstaller.RecoveryArgument,
                "the recovery task starts the dedicated signed runner at boot without waiting for a user session");
        }
        finally { directory.Delete(recursive: true); }
    }

    static void SignInReserveRecovery()
    {
        var root = Directory.CreateTempSubdirectory("SoftKey-sign-in-reserve-");
        try
        {
            foreach (bool separate in new[] { false, true })
            {
                var test = root.CreateSubdirectory(separate ? "separate" : "integrated");
                string main = test.CreateSubdirectory("desktop").FullName;
                string logon = separate ? test.CreateSubdirectory("logon").FullName : main;
                string stage = Directory.CreateDirectory(Path.Combine(main, SoftKeyUpdateRecovery.StagePrefix + Guid.NewGuid().ToString("N"))).FullName;
                var mainFiles = SoftKeyUpdateArchive.ExpectedFiles.Select(name => (Name: name, SignIn: false));
                var signInFiles = SoftKeyUpdateArchive.ExpectedFiles.Where(SoftKeyUpdateRecovery.IsSignInFile).ToArray();
                var files = separate ? mainFiles.Concat(signInFiles.Select(name => (Name: name, SignIn: true))) : mainFiles;
                foreach (var file in files) File.WriteAllText(Path.Combine(file.SignIn ? logon : main, file.Name), file.Name);
                File.WriteAllText(Path.Combine(logon, SoftKeyUpdateRecovery.SignInSettingsFile), """{"DwellMs":950}""");
                var journal = SoftKeyUpdateRecovery.Prepare(main, logon, stage, separate, files, guardSignIn: true);
                string reserve = SoftKeyUpdateRecovery.SignInReserve(main, journal);
                string original = Path.Combine(logon, "SoftKey.Logon.exe");
                string registered = original;
                void Switch(string from, string to)
                {
                    if (registered != from && registered != to) throw new InvalidOperationException("Unexpected registration.");
                    registered = to;
                }
                void Protect(bool active) => SoftKeyUpdateRecovery.SetSignInReserve(main, logon, journal, active, Switch, _ => { });

                SoftKeyUpdateRecovery.Begin(main, journal);
                Check(SoftKeyUpdateInstaller.CanUseRegisteredSignIn(main, logon, registered),
                    "the original sign-in files can still load before replacement starts");
                Protect(true);
                File.WriteAllText(original, "mixed update");
                Check(signInFiles.All(name => File.ReadAllText(Path.Combine(reserve, name)) == name)
                    && File.ReadAllText(Path.Combine(reserve, SoftKeyUpdateRecovery.SignInSettingsFile)).Contains("950")
                    && SoftKeyUpdateInstaller.CanUseRegisteredSignIn(main, reserve, registered)
                    && !SoftKeyUpdateInstaller.CanUseRegisteredSignIn(main, logon, registered),
                    "an interrupted update leaves all previous sign-in files and dwell settings on the registered path");
                SoftKeyUpdateRecovery.Restore(main, logon, SoftKeyUpdateRecovery.Read(main), active =>
                {
                    if (!active && File.ReadAllText(original) != "SoftKey.Logon.exe") throw new InvalidOperationException("Mixed files selected.");
                    Protect(active);
                });
                Check(registered == original && !SoftKeyUpdateRecovery.IsPending(main),
                    "the original registration is restored only after the previous payload is complete");

                SoftKeyUpdateRecovery.Begin(main, journal);
                Protect(true);
                SoftKeyUpdateRecovery.Commit(main, stage, 2, 1, finishSignIn: () => Protect(false));
                Check(registered == original && !SoftKeyUpdateRecovery.IsPending(main),
                    "a verified update selects the complete installation and clears the recovery journal");
            }
        }
        finally { root.Delete(recursive: true); }
    }

    static void BrokerUpdatePause()
    {
        using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
        string sid = identity.User.Value;
        string id = Guid.NewGuid().ToString("N");
        string mutexName = @"Local\SoftKey.Test.Logon.Idle." + id;
        string pauseName = @"Local\SoftKey.Test.Logon.Pause." + id;

        Check(!LockedDesktopBroker.IsUpdatePausedCore(pauseName), "broker update pause starts inactive");
        var idlePause = LockedDesktopBroker.PauseForUpdateCore(sid, mutexName, pauseName, out bool idleRunning, waitMilliseconds: 500);
        try
        {
            Check(!idleRunning && LockedDesktopBroker.IsUpdatePausedCore(pauseName),
                "broker update pause activates cleanly when no broker is running");
        }
        finally { LockedDesktopBroker.ReleaseUpdatePause(ref idlePause); }
        Check(!LockedDesktopBroker.IsUpdatePausedCore(pauseName), "releasing broker update pause clears the signal");

        using var holderStarted = new ManualResetEventSlim();
        using var holderReleased = new ManualResetEventSlim();
        var holderTask = System.Threading.Tasks.Task.Run(() =>
        {
            using (var holder = SingleInstance.UserAndAdmins(mutexName, sid))
            {
                if (!holder.IsOwner) throw new InvalidOperationException("Expected ownership of test broker mutex.");
                holderStarted.Set();
                SpinWait.SpinUntil(() => LockedDesktopBroker.IsUpdatePausedCore(pauseName), TimeSpan.FromSeconds(5));
            }
            holderReleased.Set();
        });
        Check(holderStarted.Wait(TimeSpan.FromSeconds(5)), "simulated broker acquired its instance mutex");
        var activePause = LockedDesktopBroker.PauseForUpdateCore(sid, mutexName, pauseName, out bool activeRunning, waitMilliseconds: 5000);
        try
        {
            Check(activeRunning && LockedDesktopBroker.IsUpdatePausedCore(pauseName) && holderReleased.Wait(TimeSpan.FromSeconds(2)),
                "broker update pause signals an active Default-desktop broker and waits for exit");
        }
        finally { LockedDesktopBroker.ReleaseUpdatePause(ref activePause); }
        holderTask.GetAwaiter().GetResult();
        Check(!LockedDesktopBroker.IsUpdatePausedCore(pauseName), "releasing active broker update pause clears the signal");

        using var stuckStarted = new ManualResetEventSlim();
        using var releaseStuck = new ManualResetEventSlim();
        var stuckTask = System.Threading.Tasks.Task.Run(() =>
        {
            using var holder = SingleInstance.UserAndAdmins(mutexName, sid);
            stuckStarted.Set();
            releaseStuck.Wait(TimeSpan.FromSeconds(5));
        });
        Check(stuckStarted.Wait(TimeSpan.FromSeconds(5)), "unresponsive broker test holder started");
        bool timedOut = false;
        try
        {
            using var unused = LockedDesktopBroker.PauseForUpdateCore(sid, mutexName, pauseName, out _, waitMilliseconds: 150);
        }
        catch (IOException)
        {
            timedOut = true;
        }
        finally
        {
            releaseStuck.Set();
            stuckTask.GetAwaiter().GetResult();
        }
        Check(timedOut && !LockedDesktopBroker.IsUpdatePausedCore(pauseName),
            "broker update pause fails cleanly and resets the pause signal if the broker does not exit");
    }

    static void SavedTextReplicaRecovery()
    {
        var root = Directory.CreateTempSubdirectory("SoftKey-saved-text-recovery-");
        try
        {
            var store = new SavedTextStore(new JsonFileStorage(root.FullName));
            Guid deleted = Guid.NewGuid(), kept = Guid.NewGuid();
            Check(store.Save(deleted, "Deleted test entry", SavedTextKind.Email, Encoding.UTF8.GetBytes("delete@example.com"))
                && store.Save(kept, "Kept test entry", SavedTextKind.Phone, Encoding.UTF8.GetBytes("0123456789"))
                && store.Remove(deleted), "saved text commits update both copies, including deletions");
            string primary = Path.Combine(root.FullName, "saved-text.json");
            string reserve = Path.Combine(root.FullName, "saved-text-recovery.json");
            Check(!File.ReadAllText(reserve).Contains("Kept test entry"), "the reserve also encrypts saved text labels");
            File.WriteAllText(primary, "{broken");
            var reopened = new SavedTextStore(new JsonFileStorage(root.FullName));
            var entries = reopened.Read();
            Check(entries.Length == 1 && entries[0].Id == kept
                && Encoding.UTF8.GetString(SavedTextStore.Open(entries[0])) == "0123456789",
                "a damaged saved-text file recovers the latest encrypted entries without resurrecting deletions");
            Check(reopened.Remove(kept) && reopened.Read().Length == 0,
                "after recovery an edit can repair the damaged primary");
            File.WriteAllText(primary, "{broken");
            File.WriteAllText(reserve, "{also-broken");
            Check(!reopened.Save(kept, "Test", SavedTextKind.Email, Encoding.UTF8.GetBytes("test@example.com"))
                && File.ReadAllText(primary) == "{broken", "if both copies are damaged, a new entry cannot overwrite the user's data");
        }
        finally { root.Delete(recursive: true); }
    }

    static void DesktopRecovery()
    {
        const uint abnormalExit = 0xc0000005;
        Check(DesktopCrashRecovery.NextAttempt(0, 0, 120_000) == null
            && DesktopCrashRecovery.NextAttempt(0, 1, 100) == null,
            "normal shutdown, including after a recovery, cannot request a restart");
        Check(DesktopCrashRecovery.NextAttempt(abnormalExit, 0, 0) == 1
            && DesktopCrashRecovery.NextAttempt(abnormalExit, 1, 1000) == 2
            && DesktopCrashRecovery.NextAttempt(abnormalExit, 2, 1000) == null,
            "two rapid recovery attempts are followed by a stop");
        Check(DesktopCrashRecovery.NextAttempt(abnormalExit, 2, 60_000) == 1,
            "a full minute of operation makes the recovery attempts available again");
        Check(DesktopCrashRecovery.TryReadAttempt("2", out int attempt) && attempt == 2
            && !DesktopCrashRecovery.TryReadAttempt("3", out _) && !DesktopCrashRecovery.TryReadAttempt("-1", out _),
            "launch arguments cannot extend the allowed number of recovery attempts");
        long elapsed = 0;
        int launches = 0;
        var states = new List<DesktopRecoveryState>();
        Check(DesktopCrashRecovery.RecoverWhenReady(() => elapsed >= 120_000, () => ++launches == 2, states.Add,
                delay => elapsed += delay)
            && launches == 2 && states.SequenceEqual(new[] { DesktopRecoveryState.WaitingForDesktop,
                DesktopRecoveryState.Restarting, DesktopRecoveryState.Restarted }),
            "a long lock does not consume any launch attempts and transient launch failures are retried after unlock");
        launches = 0;
        states.Clear();
        Check(!DesktopCrashRecovery.RecoverWhenReady(() => true, () => { launches++; return false; }, states.Add, _ => { })
            && launches == 3 && states.Last() == DesktopRecoveryState.Exhausted,
            "persistent launch failure has a bounded retry count and is reported in Driftstatus");

        var startupHang = new DesktopHangMonitor();
        startupHang.Observe(0, false, false);
        for (int now = 1_000; now < 46_000; now += 1000) startupHang.Observe(now, false, true);
        Check(startupHang.Observe(46_000, false, true) && startupHang.ResponsiveLifetime() == 0,
            "a live process that never shows the keyboard offers recovery without resetting its retry limit");
        Check(!startupHang.Observe(47_000, true, true) && !startupHang.Observe(48_000, true, true)
            && startupHang.ResponsiveLifetime() == 1000,
            "a late startup heartbeat dismisses recovery and begins the responsive lifetime");
        Check(!startupHang.Observe(98_000, false, true), "sleep does not consume the recovery timeout");

        var hang = new DesktopHangMonitor();
        Check(!hang.Observe(61_000, true, true), "a heartbeat establishes that the desktop has started");
        for (int now = 62_000; now <= 90_000; now += 1000) hang.Observe(now, false, true);
        Check(hang.Observe(91_000, false, true) && !hang.Observe(91_100, true, true),
            "thirty seconds of missed heartbeats opens the recovery path, and a response ends it");
        Check(!hang.Observe(122_000, false, true), "a large polling gap such as sleep does not count as a hang");
        for (int now = 123_000; now <= 151_000; now += 1000) hang.Observe(now, false, true);
        Check(!hang.Observe(152_000, false, false) && !hang.Observe(153_000, false, true),
            "the lock screen resets the hang interval before returning to the desktop");
        Check(hang.ResponsiveLifetime() < 60_000, "a long hang or lock never makes an unstable run eligible for more restarts");
        for (int now = 154_000; now <= 214_000; now += 1000) hang.Observe(now, true, true);
        Check(hang.ResponsiveLifetime() == 60_000 && DesktopCrashRecovery.NextAttempt(abnormalExit, 2, hang.ResponsiveLifetime()) == 1,
            "only a continuous minute of heartbeats replenishes the restart budget");

        using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
        string executable = Environment.ProcessPath;
        foreach (uint exitCode in new uint[] { 0, abnormalExit })
        {
            string name = @"Local\SoftKey.RecoveryCheck." + Guid.NewGuid().ToString("N");
            using var release = new EventWaitHandle(false, EventResetMode.ManualReset, name);
            var start = new System.Diagnostics.ProcessStartInfo(executable) { UseShellExecute = false, CreateNoWindow = true };
            if (Path.GetFileNameWithoutExtension(executable) == "dotnet") start.ArgumentList.Add(Assembly.GetExecutingAssembly().Location);
            start.ArgumentList.Add("--recovery-test-child");
            start.ArgumentList.Add(name);
            start.ArgumentList.Add(unchecked((int)exitCode).ToString(System.Globalization.CultureInfo.InvariantCulture));
            using var child = System.Diagnostics.Process.Start(start);
            long created = child.StartTime.ToFileTimeUtc();
            if (exitCode == 0)
            {
                using var wrongCreation = DesktopCrashRecovery.OpenObservedProcess(child.Id, created - 1, child.SessionId, identity.User.Value, executable);
                using var wrongImage = DesktopCrashRecovery.OpenObservedProcess(child.Id, created, child.SessionId, identity.User.Value, executable + ".other");
                using var wrongSession = DesktopCrashRecovery.OpenObservedProcess(child.Id, created, child.SessionId + 1, identity.User.Value, executable);
                Check(wrongCreation == null && wrongImage == null && wrongSession == null,
                    "a different process lifetime, executable or session cannot be watched as SoftKey");
            }
            using var watched = DesktopCrashRecovery.OpenObservedProcess(child.Id, created, child.SessionId, identity.User.Value, executable);
            Check(watched != null, "the recovery helper can wait on the exact process with read-only access");
            release.Set();
            Check(DesktopCrashRecovery.WaitForExit(watched) == exitCode,
                exitCode == 0 ? "a real clean process exit reports zero" : "a real abnormal process exit preserves the Windows failure code");
        }
    }

    static void RecoveryPointChecks(string output = null)
    {
        const string boot = "Microsoft-Windows-Kernel-General";
        const string power = "Microsoft-Windows-Kernel-Power";
        Check(WindowsRestartCheck.Classify([(power, 41), (boot, 12)]) == WindowsStart.Interrupted
            && WindowsRestartCheck.Classify([("EventLog", 6008), (boot, 12)]) == WindowsStart.Interrupted,
            "both Windows unexpected shutdown signals enter recovery for this boot");
        Check(WindowsRestartCheck.Classify([("Other", 41), (boot, 12), (power, 41)]) == WindowsStart.Normal
            && WindowsRestartCheck.Classify([(power, 41)]) == WindowsStart.Unknown,
            "an older crash, unrelated event or missing boot record cannot cause a false alarm");
        long start = WindowsRestartCheck.EstimatedBoot();
        var previousRun = new WindowsRestartCheck.Run(start - TimeSpan.TicksPerHour, false);
        Check(WindowsRestartCheck.WithPreviousRun(WindowsStart.Unknown, previousRun, start) == WindowsStart.UnfinishedSession
            && WindowsRestartCheck.WithPreviousRun(WindowsStart.Normal, previousRun, start) == WindowsStart.Normal
            && WindowsRestartCheck.WithPreviousRun(WindowsStart.Unknown, previousRun with { Closed = true }, start) == WindowsStart.Unknown
            && WindowsRestartCheck.WithPreviousRun(WindowsStart.Unknown, previousRun with { EstimatedBoot = start }, start) == WindowsStart.Unknown,
            "with no event log, only an unfinished run from a previous boot prompts a cautious check");
        Console.WriteLine("Windows boot signal: " + WindowsRestartCheck.Read().State);
        Check(StartupLauncher.NeedsReserve(true, true, false, false)
            && !StartupLauncher.NeedsReserve(false, true, false, false)
            && !StartupLauncher.NeedsReserve(true, false, false, false)
            && !StartupLauncher.NeedsReserve(true, true, true, false)
            && !StartupLauncher.NeedsReserve(true, true, false, true),
            "the startup reserve is only offered on an unlocked desktop when enabled, missing and not updating");
        var root = Directory.CreateTempSubdirectory("SoftKey-recovery-points-");
        var previous = Native.AdditionalInputGuard;
        Native.AdditionalInputGuard = () => false;
        KeyboardWindow kb = null;
        try
        {
            string folder = Path.Combine(root.FullName, "points");
            var store = new JsonFileStorage(root.FullName);
            var points = new RecoveryPoints(folder);
            var settings = new Settings { AutoClick = false, AlwaysOnTop = false, DwellMs = 900 };
            ProfileBackup Sample(int n) => ProfileBackup.Create(ProfileBackupParts.DefaultExport, settings,
                new StartupChoices(false, true), new EdgeLaunchConfiguration(false, EdgeLaunchSettings.Default),
                new Dictionary<string, int> { ["hemligtprovord"] = n });
            for (int i = 1; i <= 7; i++) points.Save(Sample(i));
            var index = points.Inspect();
            Check(index.Points.Length == 5 && Directory.GetFiles(folder).Length == 5 && !points.Save(Sample(7))
                && points.Open(index.Points.Last()).Words["hemligtprovord"] == 3,
                "five distinct verified points rotate oldest first and unchanged content is skipped");
            var latest = index.Points.First();
            string path = Path.Combine(folder, latest.Id);
            byte[] data = File.ReadAllBytes(path);
            Check(!Encoding.UTF8.GetString(data).Contains("hemligtprovord") && points.Open(latest).EncryptedSavedTexts == null,
                "local points are encrypted on disk and exclude the saved-text vault");
            bool blocked = false;
            try { points.Open(latest with { Id = "../" + latest.Id }); }
            catch (InvalidDataException) { blocked = true; }
            Check(blocked, "a recovery selection cannot point outside the managed directory");
            data[^1] ^= 1;
            File.WriteAllBytes(path, data);
            Check(points.Inspect() is { Unreadable: 1, Points.Length: 4 }
                && points.Open(points.Inspect().Points.First()).Words["hemligtprovord"] == 6,
                "a damaged newest point leaves earlier encrypted copies available");
            points.Save(Sample(8));
            Check(points.Inspect() is { Points.Length: 5, Unreadable: 0 }, "rotation counts only usable points");
            settings.DwellMs = 1150;
            store.Save("settings.json", settings);
            store.Save("words.json", new Dictionary<string, int> { ["senare"] = 1 });
            void WaitUntil(Func<bool> done)
            {
                for (int i = 0; i < 250 && !done(); i++) Pump(20);
                if (!done()) throw new TimeoutException("Recovery test did not complete");
            }
            kb = new KeyboardWindow(store);
            kb.EnablePreviewClose();
            ShowOffscreen(kb);
            RecoveryStatusReport Report() => (RecoveryStatusReport)Call(kb, "BuildRecoveryStatus");
            void SetSignIn(SoftKeyDriftStatus.Item item) =>
                typeof(KeyboardWindow).GetField("latestDriftSnapshot", Fields).SetValue(kb,
                    new SoftKeyDriftStatus.Snapshot(0, null, null, item));
            Check(Report().Headline != "Allt startade som det ska" && Report().BadgeText != "Normal start",
                "unknown boot state does not claim that Windows started normally");
            typeof(KeyboardWindow).GetField("windowsStart", Fields).SetValue(kb, WindowsStart.Normal);
            SetSignIn(new("Ej verifierad", "Saknar jämförelse"));
            Check(!Report().SignInOk && !Report().SignInWarning,
                "unverified sign-in files have a neutral chip");
            SetSignIn(new("Ur synk", "Filerna skiljer sig", Warning: true));
            Check(Report() is { HasWarning: true, SignInWarning: true, SignInOk: false, BadgeText: "Kontrollera" }
                && Report().Notice == "Filerna skiljer sig" && Report().Headline != "Allt startade som det ska",
                "a sign-in failure is reflected in the overall recovery status");
            SetSignIn(new("I synk", "Verifierad", Good: true));
            Check(Report() is { HasWarning: false, SignInOk: true, BadgeText: "Normal start" },
                "verified sign-in files and a normal boot retain their positive status");
            SetSignIn(null);
            kb.EnableRecovery(points, () => (WindowsStart.Interrupted, 7654));
            WaitUntil(() => Field<Task>(kb, "pendingRecovery").IsCompleted);
            Check(Field<bool>(kb, "recoveryPending") && Field<TextBlock>(kb, "statusText").Text.Contains("Oväntad")
                && points.Open(points.Inspect().Points.First()).Words.ContainsKey("hemligtprovord"),
                "an unexpected restart warns without rotating or silently replacing data");
            Call(kb, "OpenRecovery");
            var dialog = Field<RecoveryWindow>(kb, "recoveryWindow");
            Button[] Choices() => Descendants<Button>(dialog)
                .Where(b => (AutomationProperties.GetName(b) ?? "").Contains("Granska", StringComparison.Ordinal))
                .ToArray();
            WaitUntil(() => Choices().Length == 5);
            Check(Choices().Select(b => Descendants<TextBlock>(b).First(t => t.Text.Contains('·')).Text).Distinct().Count() == 5,
                "recovery points created in quick succession have distinct time labels");
            var fallback = Descendants<Button>(dialog).Single(b => AutomationProperties.GetName(b) == "Reservalternativ för Windows");
            Check(fallback.IsVisible && fallback.ActualHeight >= 48 && AutomationProperties.GetItemStatus(fallback) == "Hopfälld"
                && Descendants<TextBlock>(dialog).Any(t => t.IsVisible && t.Text.Contains("är pausade"))
                && Descendants<TextBlock>(dialog).Any(t => t.IsVisible && t.Text == "Ej kontrollerad"),
                "recovery explains paused rotation, shows sign-in status and keeps fallback actions grouped");
            if (output != null)
            {
                Directory.CreateDirectory(output);
                Render(dialog, Path.Combine(output, "recovery-points.png"));
            }
            fallback.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump();
            Check(Choices().All(b => b.ActualHeight >= 48)
                && Descendants<Button>(dialog).Any(b => b.IsVisible && Equals(b.Content, "Prova skärmtangentbordet"))
                && Descendants<Button>(dialog).Any(b => b.IsVisible && Equals(b.Content, "Öppna Hjälpmedelscenter")),
                "the recovery panel offers five large preview cards and both Windows fallback actions");
            if (output != null) Render(dialog, Path.Combine(output, "recovery-fallback.png"));
            fallback.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump();
            Check(!Descendants<Button>(dialog).Any(b => b.IsVisible && Equals(b.Content, "Öppna Hjälpmedelscenter")),
                "the Windows alternatives collapse without opening a recovery point");
            var chosen = Choices().Last();
            var timeLabel = Descendants<TextBlock>(chosen).First(t => t.Text.Contains('·')).Text;
            chosen.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            WaitUntil(() => Field<ProfileBackupWindow>(kb, "profileBackupWindow") != null);
            var review = Field<ProfileBackupWindow>(kb, "profileBackupWindow");
            Check(Field<TextBlock>(review, "selectedFileText").Text.EndsWith(timeLabel, StringComparison.Ordinal),
                "recovery preview keeps the chosen time and any same-second sequence number");
            Check(!review.SelectedRestoreParts.HasFlag(ProfileBackupParts.StartupAndEdge)
                && review.SelectedRestoreParts.HasFlag(ProfileBackupParts.Words) && kb.CurrentSettingsSnapshot().DwellMs == 1150,
                "selection opens a preview and leaves Windows startup opt-in");
            if (output != null) { Pump(300); Render(review, Path.Combine(output, "recovery-preview.png")); }
            kb.BackupStepVisualDelayMs = 0;
            var restored = review.RestoreSelectedAsync();
            WaitUntil(() => restored.IsCompleted);
            var words = store.Load("words.json", new Dictionary<string, int>());
            Check(restored.GetAwaiter().GetResult() && words.ContainsKey("senare") && words.ContainsKey("hemligtprovord")
                && kb.CurrentSettingsSnapshot().DwellMs == 900, "confirmed restore merges words and restores the selected timing");
            review.Close();
            kb.Close();
            WaitUntil(() => points.State.Load("recovery-reviewed.json", 0L) == 7654);
            kb = new KeyboardWindow(store);
            kb.EnablePreviewClose();
            ShowOffscreen(kb);
            kb.EnableRecovery(points, () => (WindowsStart.Interrupted, 7654));
            WaitUntil(() => Field<Task>(kb, "pendingRecovery").IsCompleted);
            Check(!Field<bool>(kb, "recoveryPending") && points.Open(points.Inspect().Points.First()).Words.ContainsKey("senare"),
                "a reviewed boot resumes automatic backup without repeating the warning");
            Check(Report() is { HasWarning: false, BadgeText: "Granskad" } && Report().Subtitle.Contains("oväntat"),
                "reviewed restart keeps its history without a stale warning");
            if (output != null)
            {
                Call(kb, "OpenRecovery");
                var cleanDialog = Field<RecoveryWindow>(kb, "recoveryWindow");
                WaitUntil(() => Descendants<Button>(cleanDialog).Any(b =>
                    (AutomationProperties.GetName(b) ?? "").Contains("Granska", StringComparison.Ordinal)));
                Render(cleanDialog, Path.Combine(output, "recovery-points-normal.png"));
                cleanDialog.Close();
            }
            const string checkpointFile = "profile-restore-status.json";
            var beforePause = points.Inspect().Points;
            Field<Settings>(kb, "cfg").DwellMs = 1210;
            void SavePoint()
            {
                var save = (Task)Call(kb, "SaveRecoveryPointAsync");
                WaitUntil(() => save.IsCompleted);
                save.GetAwaiter().GetResult();
            }
            var pending = new ProfileRestoreCheckpoint(new string('F', 64), ProfileBackupParts.Words,
                ProfileBackupParts.None, ProfileBackupParts.Words, []);
            store.Save(checkpointFile, pending, keepBackup: false);
            SavePoint();
            Check(Report().RotationPaused && Report().Notice.Contains("Säkerhetskopia")
                && points.Inspect().Points.SequenceEqual(beforePause),
                "unfinished restore pauses automatic rotation and explains where to resume");
            store.Save(checkpointFile, pending with { Completed = pending.Selected, Active = ProfileBackupParts.None },
                keepBackup: false);
            using (File.Open(Path.Combine(root.FullName, checkpointFile), FileMode.Open, FileAccess.Read, FileShare.None))
            {
                SavePoint();
                Check(Field<bool>(kb, "pointSaveFailed") && points.Inspect().Points.SequenceEqual(beforePause),
                    "a temporarily unreadable checkpoint cannot rotate previously verified points");
            }
            SavePoint();
            Check(!Report().RotationPaused && !Field<bool>(kb, "pointSaveFailed")
                && points.Open(points.Inspect().Points.First()).Autoclick.DwellMs == 1210,
                "rotation resumes when the completed checkpoint can be read again");

            kb.EnableDriftStatusChecks(_ => new SoftKeyDriftStatus.Snapshot(0, null, null,
                new("Ur synk", "Filerna skiljer sig", Warning: true)));
            Call(kb, "OpenRecovery");
            var live = Field<RecoveryWindow>(kb, "recoveryWindow");
            WaitUntil(() => live.Reviewed);
            var refresh = kb.RefreshDriftStatusAsync();
            WaitUntil(() => refresh.IsCompleted);
            Check(Descendants<TextBlock>(live).Any(t => t.IsVisible && t.Text == "Ur synk"),
                "a late sign-in check updates the open recovery dialog");
            live.Close();
            kb.Close();
            Check(!Field<DispatcherTimer>(kb, "recoveryTimer").IsEnabled, "closing the keyboard stops the backup schedule");
            Check(points.State.Load<WindowsRestartCheck.Run>("run.json", null) is { Closed: true },
                "a normal exit marks the local session as complete");
            kb = null;
            var secure = new KeyboardWindow(null, true, settings);
            secure.EnableRecovery(points, () => throw new Exception("secure desktop must not inspect user data"));
            Check(Field<DispatcherTimer>(secure, "recoveryTimer") == null, "secure mode never opens local recovery storage");
            secure.EnablePreviewClose();
            secure.Close();
        }
        finally
        {
            if (kb?.IsLoaded == true) kb.Close();
            Native.AdditionalInputGuard = previous;
            root.Delete(true);
        }
    }

    static void DesktopRecoveryDialog()
    {
        int restartRequests = 0;
        bool unresponsive = true, canRestart = false;
        var dialog = NewDialog();
        var answer = Show(dialog, button =>
        {
            Check(restartRequests == 0 && button.ActualHeight >= 42 && Field<ProgressBar>(dialog, "dwellBar").Value == 0,
                "the reserve dialog provides a large restart target, dwell progress bar and waits for confirmation");
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(restartRequests == 1 && dialog.IsVisible, "a rejected restart leaves the reserve dialog available");
            canRestart = true;
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        });
        Check(answer == true && restartRequests == 2, "only confirmation asks the watcher to restart");

        var responding = NewDialog();
        answer = Show(responding, button =>
        {
            unresponsive = false;
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        });
        Check(answer != true && restartRequests == 2, "the reserve dialog will not restart a keyboard that responds again");

        Check(DesktopCrashRecovery.NextAttempt(1, 2, 1000) == null
            && DesktopCrashRecovery.NextAttempt(1, 2, 1000, userRequested: true) == 2
            && DesktopCrashRecovery.NextAttempt(0, 2, 1000, userRequested: true) == null,
            "only an explicit restart can reuse the last attempt and it never replenishes the automatic retry budget");
        unresponsive = true;
        int fallbackRequests = 0;
        var fallbackDialog = new DesktopRecoveryWindow(() => unresponsive, () => { restartRequests++; return true; },
            800, 25, () => ++fallbackRequests == 2)
        {
            WindowStartupLocation = WindowStartupLocation.Manual, Left = -10_000, Top = -10_000, ShowActivated = false
        };
        answer = Show(fallbackDialog, _ =>
        {
            var fallback = Descendants<Button>(fallbackDialog).Single(b => Equals(b.Content, "Windows skärmtangentbord"));
            Check(fallback.IsVisible && fallback.ActualHeight >= 42, "the exhausted watcher offers a large independent keyboard target");
            fallback.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(fallbackDialog.IsVisible && !fallbackDialog.OpenedWindowsKeyboard, "a failed fallback launch leaves both manual choices available");
            var point = new Native.POINT { X = 100, Y = 40 };
            for (int time = 0; time <= 1600; time += 100) fallbackDialog.ObserveDwell(fallback, point, time, 800, 25);
            Check(fallbackRequests == 1, "an initially resting pointer cannot open the fallback");
            fallbackDialog.ObserveDwell(null, new Native.POINT { X = 70, Y = 40 }, 1700, 800, 25);
            fallbackDialog.ObserveDwell(fallback, point, 1750, 800, 25);
            fallbackDialog.ObserveDwell(fallback, point, 1850, 800, 25);
            var bar = Field<ProgressBar>(fallbackDialog, "dwellBar");
            Check(bar.Value > 0 && (!SystemParameters.ClientAreaAnimation || bar.HasAnimatedProperties),
                "the confirmation bar follows the Windows animation preference");
            fallbackDialog.ObserveDwell(null, new Native.POINT { X = 70, Y = 40 }, 1900, 800, 25);
            Check(bar.Value == 0 && !bar.HasAnimatedProperties && fallbackRequests == 1,
                "leaving the target immediately clears the animation without confirming");
            for (int time = 2000; time < 3500; time += 100) fallbackDialog.ObserveDwell(fallback, point, time, 800, 25);
            Check(fallbackRequests == 1 && Field<ProgressBar>(fallbackDialog, "dwellBar").Value > 0,
                "re-entering the fallback requires the complete confirmation dwell");
            fallbackDialog.ObserveDwell(fallback, point, 3500, 800, 25);
        });
        Check(answer != true && fallbackDialog.OpenedWindowsKeyboard && restartRequests == 2,
            "opening the reserve keyboard closes the prompt without terminating SoftKey");

        var reserve = new DesktopRecoveryWindow(() => true, _ => throw new Exception("unexpected retry"),
            () => true, () => throw new Exception("unexpected reboot"), 800, 25)
        {
            WindowStartupLocation = WindowStartupLocation.Manual, Left = -10_000, Top = -10_000, ShowActivated = false
        };
        Show(reserve, retry =>
        {
            var fallback = Descendants<Button>(reserve).Single(b => AutomationProperties.GetName(b) == "Öppna Windows skärmtangentbord");
            Check(retry.IsVisible && fallback.IsVisible, "failed autostart offers the Windows keyboard independently of the main process");
            var output = Environment.GetEnvironmentVariable("SOFTKEY_RECOVERY_PREVIEW_DIR");
            if (output != null)
            {
                Directory.CreateDirectory(output);
                Render(reserve, Path.Combine(output, "startup-reserve.png"));
            }
            reserve.ObserveDwell(null, new Native.POINT { X = 10, Y = 40 }, 0, 800, 25);
            for (int time = 100; time <= 1600; time += 100)
                reserve.ObserveDwell(fallback, new Native.POINT { X = 100, Y = 40 }, time, 800, 25);
        });
        Check(reserve.OpenedWindowsKeyboard, "the failed startup fallback can be used without a mouse click");

        DesktopRecoveryWindow NewDialog() => new(() => unresponsive, () => { restartRequests++; return canRestart; }, 800, 10)
        {
            WindowStartupLocation = WindowStartupLocation.Manual, Left = -10_000, Top = -10_000, ShowActivated = false
        };

        static bool? Show(DesktopRecoveryWindow window, Action<Button> interact)
        {
            Exception error = null;
            window.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            {
                try { interact(Descendants<Button>(window).Single(button => Equals(button.Content, "OK")
                    || AutomationProperties.GetName(button) == "Försök starta SoftKey igen")); }
                catch (Exception ex) { error = ex; }
                finally { if (window.IsVisible) window.Close(); }
            }));
            bool? result = window.ShowDialog();
            if (error != null) throw error;
            return result;
        }
    }

    static void PointerSamplingGap()
    {
        var tracker = new DwellTracker();
        bool Sample(double now, bool repeat = false)
        {
            tracker.ResetIfPointerSamplesPaused(now);
            return tracker.Update(120, 200, DwellTarget.External, now, 800, 25, repeat, "test target");
        }

        Check(!Sample(0) && !Sample(16) && !Sample(2016),
            "a pause in pointer samples cannot finish an in-progress dwell");
        Check(Enumerable.Range(1, 49).All(tick => !Sample(2016 + tick * 16)) && Sample(2816),
            "a fresh dwell needs the full configured 800 ms after the pause");

        tracker = new DwellTracker();
        for (int now = 0; now < 800; now += 16) Sample(now, repeat: true);
        Check(Sample(800, repeat: true), "continuous pointer samples can start a repeated dwell");
        tracker.Complete(800, allowRepeat: true);
        Check(!Sample(2816, repeat: true), "a repeated dwell cannot click immediately after a pause");

        tracker = new DwellTracker();
        for (int now = 0; now < 800; now += 16) Sample(now);
        Check(Sample(800) && tracker.ResetIfPointerSamplesPaused(2800)
            && !tracker.Update(120, 200, DwellTarget.External, 2800, 800, 25, false, "test target"),
            "a pause during the final target check cancels a ready dwell");
    }

    static void DragKeyRefreshChecks()
    {
        var toolbar = new DragKeyWindow(() => { }, () => { }, () => { }, () => { });
        try
        {
            var toggle = Field<Button>(toolbar, "keyboardToggle");
            toolbar.Refresh(true, MouseAction.Left, false, true);
            string help = AutomationProperties.GetHelpText(toggle);
            for (int i = 0; i < 100; i++) toolbar.Refresh(true, MouseAction.Left, false, true);
            Check(help.Length > 0 && ReferenceEquals(help, AutomationProperties.GetHelpText(toggle)),
                "unchanged DragKey refreshes reuse the existing accessibility description");
            toolbar.SetDockLayout(true, false);
            toolbar.Refresh(true, MouseAction.Left, false, true);
            Check(Field<Button>(toolbar, "undock").IsEnabled, "docking alone refreshes the undock action");
            toolbar.Refresh(true, MouseAction.Left, false, true, keyboardHidden: true);
            Check(AutomationProperties.GetName(toggle) == "Visa tangentbordet" && !Field<Button>(toolbar, "headerToggle").IsEnabled,
                "hiding the keyboard still updates labels and button availability");
            toolbar.Refresh(true, MouseAction.Right, false, true);
            Check(toolbar.StatusText == "Högerklick valt", "a new mouse action still refreshes the status");
            CheckDragKeyCaps(toolbar);
        }
        finally { toolbar.CloseWithApplication(); }
    }

    static void CheckDragKeyCaps(DragKeyWindow toolbar)
    {
        var saved = SoftKeyTheme.Current;
        var bar = toolbar.Surface;
        var button = Field<DragKeyButton>(toolbar, "autoClick");
        var pressed = typeof(Button).GetProperty(nameof(Button.IsPressed));
        toolbar.SetDragOptions(true, true);
        toolbar.Refresh(true, MouseAction.Left, false, true);
        void Layout()
        {
            bar.Measure(new Size(bar.Width, bar.Height));
            bar.Arrange(new Rect(0, 0, bar.Width, bar.Height));
            bar.UpdateLayout();
        }
        try
        {
            foreach (bool small in new[] { false, true })
            {
                toolbar.SetSmallSize(small);
                Layout();
                var target = button.RenderSize;
                var face = (KeyCapBorder)button.Template.FindName("Frame", button);
                var wall = (KeyCapBorder)button.Template.FindName("KeyEdge", button);
                var mark = (Border)button.Template.FindName("ActiveMark", button);
                var icon = (DragKeyIconImage)((Viewbox)button.Content).Child;
                Rect Artwork()
                {
                    var image = DragKeySymbols.Image(DragKeySymbol.AutoClick, compact: small);
                    return icon.TransformToAncestor(button).TransformBounds(((DrawingGroup)image.Drawing).Children[1].Bounds);
                }
                foreach (bool dark in new[] { false, true })
                foreach (var profile in Enum.GetValues<KeyProfile>())
                for (int depth = 0; depth <= ThemeOptions.MaxDepth3D; depth += ThemeOptions.Depth3DStep)
                {
                    var options = new ThemeOptions(false, ThemeAccent.Copper, default, default,
                        Depth3D: depth, Finish: new KeyFinish(profile));
                    SoftKeyTheme.Apply(new ThemeChoice(dark, options));
                    Layout();
                    var metrics = Key3DMetrics.For(options);
                    var rest = Artwork();
                    var markAt = mark.TranslatePoint(default, button);
                    double h = face.ActualHeight;
                    double actual = depth == 0 ? 0 : wall.ActualHeight + wall.Margin.Top - h;
                    // The shared layout reserves 20 DIP for the cap before
                    // adding any mechanical slope beyond the standard base.
                    double expected = Math.Max(metrics.BasePx, Math.Min(wall.ActualHeight - 20,
                        MechanicalKey.Depth(options, wall.ActualHeight, metrics.BasePx)));
                    bool fits = depth == 0 ? wall.Visibility == Visibility.Collapsed
                        : wall.Visibility == Visibility.Visible && Math.Abs(actual - expected) <= 1;
                    // This detached panel uses the actual button template without sending input or running animations.
                    pressed.SetValue(button, true);
                    Layout();
                    var down = Artwork();
                    bool travels = Math.Abs(down.Top - rest.Top - metrics.PressTravelY) < .1
                        && face.Background == SoftKeyKeyDesign.KeyFlash && down.Bottom <= markAt.Y
                        && mark.TranslatePoint(default, button) == markAt && button.RenderSize == target;
                    pressed.SetValue(button, false);
                    Layout();
                    Check(fits && travels && Artwork() == rest && face.Background == SoftKeyKeyDesign.FunctionKey,
                        $"DragKey cap follows {profile} {depth}%, dark={dark}, small={small}, stable target and clear mark " +
                        $"(depth {actual:F1}, travel {down.Top - rest.Top:F1}, gap {markAt.Y - down.Bottom:F2})");
                }
            }
        }
        finally { SoftKeyTheme.Apply(saved); }
    }

    static void DwellClickState()
    {
        static bool SingleClickAt(Func<int, int> offset, int expected)
        {
            var tracker = new DwellTracker();
            tracker.SetMotionFilter(DwellMotionFilter.Off);
            var clicks = new List<int>();
            for (int ms = 0; ms <= 3200; ms += 16)
            {
                int x = 200 + offset(ms);
                tracker.ObserveMovement(x, 100, 25, ms);
                if (!tracker.Update(x, 100, DwellTarget.External, ms, 750, 25, false, "same target")) continue;
                clicks.Add(ms);
                tracker.Complete(ms, false);
            }
            return clicks.SequenceEqual(new[] { expected });
        }
        Check(SingleClickAt(_ => 0, 752), "750 ms dwell fires once at the first 16 ms sample after the threshold");
        Check(SingleClickAt(ms => (int)Math.Round(4 * Math.Sin(2 * Math.PI * ms / 256)), 752),
            "small cyclic motion preserves click time and does not repeat");
        Check(SingleClickAt(ms => (int)Math.Round(20 * Math.Min(ms, 752) / 752d), 752),
            "gradual motion inside the 25 pixel tolerance preserves the first dwell");
        Check(SingleClickAt(ms => ms < 752 ? 0 : 26, 1504),
            "crossing the 25 pixel boundary restarts a full dwell without repeating");
        PointerSamplingGap();
        DwellMovementState();
        var tracker = new DwellTracker();
        bool Tick(int x, double now, DwellTarget target, string control = null, bool repeat = false)
            => tracker.Update(x, 20, target, now, 800, 10, repeat, control);

        Check(!Tick(20, 0, DwellTarget.External, "original") && Tick(20, 800, DwellTarget.External, "original"),
            "a still pointer can complete the initial dwell");
        tracker.Complete(800, allowRepeat: false);
        Check(!Tick(20, 900, DwellTarget.External, "replaced") && !Tick(20, 1700, DwellTarget.External, "replaced"),
            "an external control replaced under a stationary pointer cannot click again with repeat disabled");
        Check(!Tick(21, 1750, DwellTarget.External, "replaced") && !Tick(21, 2550, DwellTarget.External, "replaced"),
            "one pixel of movement after a click cannot rearm a replacement control");
        Check(!Tick(20, 2560, DwellTarget.None) && !Tick(20, 2600, DwellTarget.SoftKeyControl, "dialog")
            && !Tick(20, 3400, DwellTarget.SoftKeyControl, "dialog"),
            "a disappearing target and a popup cannot rearm a stationary click");
        Check(!Tick(23, 3500, DwellTarget.SoftKeyControl, "adjacent")
            && !Tick(24, 4400, DwellTarget.SoftKeyControl, "adjacent")
            && !Tick(24, 4520, DwellTarget.SoftKeyControl, "adjacent")
            && ConfirmPointerSamples(24, 4560, 5160, 10)
            && !Tick(24, 5199, DwellTarget.SoftKeyControl, "adjacent") && Tick(24, 5200, DwellTarget.SoftKeyControl, "adjacent"),
            "a stable four-pixel movement rearms a nearby control within the usual dwell time");
        tracker.Complete(5200, allowRepeat: false);
        Check(tracker.ObserveMovement(24, 31, 10, 5240) && tracker.ObserveMovement(24, 31, 10, 5360)
            && !Tick(24, 5400, DwellTarget.SoftKeyControl, "adjacent") && Tick(24, 6200, DwellTarget.SoftKeyControl, "adjacent"),
            "a confirmed vertical departure beyond the jitter box rearms the same control after moving away and back");

        tracker = new DwellTracker();
        bool KeyAt(int x, double now) => tracker.Update(x, 20, DwellTarget.SoftKeyRepeat, now, 750, 25, false, "same key");
        Check(!KeyAt(20, 0) && KeyAt(20, 750), "the first click still uses the selected time and tolerance");
        tracker.Complete(750, allowRepeat: false);
        Check(!KeyAt(24, 790) && !KeyAt(25, 830) && !KeyAt(21, 870) && !KeyAt(21, 1620),
            "a brief pointer excursion and return cannot click the same key again with a broad dwell tolerance");
        bool driftBlocked = true;
        int[] restingSway = [24, 33, 45, 31];
        for (int time = 1660; time < 3240; time += 40)
            driftBlocked &= !KeyAt(restingSway[(time - 1660) / 40 % restingSway.Length], time);
        Check(driftBlocked, "sustained head sway across the full jitter tolerance stays blocked over the same key");
        Check(!KeyAt(46, 3240) && !KeyAt(46, 3990) && !KeyAt(46, 4110) && KeyAt(46, 4740),
            "a deliberate departure beyond the jitter tolerance starts a full dwell and a sampling gap restarts it");
        tracker.Complete(4740, allowRepeat: false);
        Check(!KeyAt(72, 4780) && tracker.ObserveMovement(71, 20, 25, 4820)
            && !KeyAt(72, 4860) && !KeyAt(72, 4980) && !KeyAt(72, 5530) && KeyAt(72, 5610),
            "returning inside the jitter box cancels an unconfirmed same-key departure");

        tracker = new DwellTracker();
        var windowHandle = new IntPtr(1);
        var popupWindow = new IntPtr(2);
        bool ExternalAt(int x, double now, IntPtr window)
            => tracker.Update(x, 20, DwellTarget.External, now, 750, 25, false, window);
        Check(!ExternalAt(20, 0, windowHandle) && ExternalAt(20, 750, windowHandle), "an external window clicks cleanly after one dwell");
        tracker.Complete(750, allowRepeat: false);
        Check(!ExternalAt(35, 790, windowHandle) && !ExternalAt(35, 910, windowHandle)
            && ConfirmPointerSamples(35, 950, 1510, 25) && !ExternalAt(35, 1540, windowHandle)
            && !ExternalAt(35, 1660, popupWindow) && !ExternalAt(35, 2410, popupWindow),
            "resting inside the jitter box after an external click blocks duplicate clicks even if a popup window appears");
        Check(!tracker.Update(25, 20, DwellTarget.SoftKeyControl, 2450, 750, 25, false, "softkey button")
            && ConfirmPointerSamples(25, 2490, 3170, 25)
            && tracker.Update(25, 20, DwellTarget.SoftKeyControl, 3200, 750, 25, false, "softkey button"),
            "moving onto a SoftKey control still rearms after a four-pixel step without leaving the wider external box");
        tracker.Complete(3200, allowRepeat: false);
        Check(!ExternalAt(30, 3240, windowHandle) && !ExternalAt(30, 3360, windowHandle)
            && ConfirmPointerSamples(30, 3400, 3960, 25) && !ExternalAt(30, 3990, windowHandle),
            "closing a SoftKey dialog cannot click the external window behind it while the pointer stays in the jitter box");

        tracker = new DwellTracker();
        Tick(20, 0, DwellTarget.SoftKeyRepeat, "key", repeat: true);
        Check(Tick(21, 800, DwellTarget.SoftKeyRepeat, "key", repeat: true), "the repeatable key fires after the initial dwell");
        tracker.Complete(800, allowRepeat: true);
        Check(!Tick(21, 1500, DwellTarget.SoftKeyRepeat, "key", repeat: true)
            && Tick(21, 1600, DwellTarget.SoftKeyRepeat, "key", repeat: true),
            "enabled repeat still clicks on the selected interval for repeatable keys");
        tracker.Complete(1600, allowRepeat: true);
        Check(!Tick(22, 1700, DwellTarget.SoftKeyControl, "popup", repeat: true)
            && !Tick(22, 2500, DwellTarget.SoftKeyControl, "popup", repeat: true),
            "an enabled repeat cannot transfer to a popup appearing within the rearm distance");
        tracker.Reset();
        Check(!Tick(21, 2600, DwellTarget.SoftKeyControl, "popup", repeat: true)
            && !Tick(21, 3300, DwellTarget.SoftKeyControl, "popup", repeat: true),
            "a target change remains blocked across a reset even with repeat enabled");
        tracker.Suppress(21, 20);
        Check(!Tick(21, 4100, DwellTarget.External, "new") && !Tick(21, 4900, DwellTarget.External, "new")
            && !Tick(31, 5000, DwellTarget.External, "new") && !Tick(31, 5800, DwellTarget.External, "new")
            && !Tick(32, 5840, DwellTarget.External, "new") && !Tick(32, 5960, DwellTarget.External, "new")
            && Tick(32, 6640, DwellTarget.External, "new"),
            "explicit suppression holds across target changes until the pointer leaves the full jitter box");

        tracker = new DwellTracker();
        Tick(20, 0, DwellTarget.External, "new");
        int visit = tracker.VisitVersion;
        Check(tracker.ObserveMovement(31, 20, 10, 400) && tracker.VisitVersion != visit
            && !Tick(20, 800, DwellTarget.External, "new") && Tick(20, 1600, DwellTarget.External, "new"),
            "movement while a target query is pending invalidates the old visit before the cursor returns");

        bool ConfirmPointerSamples(int x, int from, int through, int tolerance)
        {
            for (int now = from; now <= through; now += 40)
                if (!tracker.ObserveMovement(x, 20, tolerance, now)) return false;
            return true;
        }
    }

    static void DwellMovementState()
    {
        var softypeBox = new DwellTracker();
        Check(softypeBox.MotionFilter == DwellMotionFilter.Off && new Settings().MotionFilter == DwellMotionFilter.Off,
            "the SofType jitter box runs unobstructed with the motion filter off by default");
        bool BoxAt(int x, double time) => softypeBox.Update(x, 50, DwellTarget.External, time, 800, 25, false, new IntPtr(1));
        Check(!BoxAt(80, 0) && !BoxAt(98, 80) && !BoxAt(120, 300)
            && !BoxAt(100, 800) && !BoxAt(100, 879) && BoxAt(100, 880),
            "braking into a target re-centers the SofType box where the head settles without pre-charging travel time");

        softypeBox = new DwellTracker();
        bool sweepingClicked = false;
        for (int now = 0; now <= 2000; now += 100)
            sweepingClicked |= softypeBox.Update(now / 100 * 15, 50, DwellTarget.External, now, 800, 25, false, new IntPtr(1));
        Check(!sweepingClicked, "steady gliding across an external window keeps re-centering the box without false clicks");

        var tracker = new DwellTracker();
        tracker.SetMotionFilter(DwellMotionFilter.Standard);
        bool Sample(int x, int y, double time) => tracker.Update(x, y, DwellTarget.External, time, 750, 100, false, "wide target");

        bool clicked = false;
        for (int now = 0; now <= 800; now += 40) clicked |= Sample(now / 10, 0, now);
        Check(!clicked, "a large aiming tolerance cannot trigger a click during continuous travel across one control");
        Check(!Sample(80, 0, 1549) && Sample(80, 0, 1550), "an uninterrupted dwell starts as the pointer comes to rest");

        tracker = new DwellTracker();
        tracker.SetMotionFilter(DwellMotionFilter.Standard);
        clicked = false;
        for (int now = 0; now <= 2400; now += 40) clicked |= Sample(0, now / 120, now);
        Check(!clicked, "slow directional motion does not count as a dwell even when individual changes are only one pixel");

        tracker = new DwellTracker();
        tracker.SetMotionFilter(DwellMotionFilter.Standard);
        clicked = false;
        int[] sweep = [0, 4, 8, 4];
        for (int now = 0; now <= 1600; now += 40) clicked |= Sample(sweep[now / 40 % sweep.Length], 0, now);
        Check(!clicked, "steering back and forth across a wide target keeps restarting the dwell");

        tracker = new DwellTracker();
        tracker.SetMotionFilter(DwellMotionFilter.Standard);
        Check(!Sample(0, 0, 0) && !Sample(0, 0, 710) && !Sample(15, 0, 750)
            && !Sample(15, 0, 1499) && Sample(15, 0, 1500),
            "new movement just before the click discards the elapsed dwell even inside the aiming tolerance");

        tracker.Complete(1500, allowRepeat: false);
        clicked = false;
        for (int now = 1540; now <= 2300; now += 40)
            clicked |= tracker.Update(15 + (now - 1500) / 10, 0, DwellTarget.External, now, 750, 100, false, "next wide target");
        Check(!clicked, "moving over the next control after a click cannot complete another dwell");

        tracker = new DwellTracker();
        tracker.SetMotionFilter(DwellMotionFilter.Standard);
        int[] tremor = [0, 2, -1, 1, -2];
        for (int now = 0; now < 750; now += 40) Sample(tremor[now / 40 % tremor.Length], 0, now);
        Check(Sample(1, 0, 750), "small reversible pointer movement still allows a click without extending the selected time");

        tracker = new DwellTracker();
        tracker.SetMotionFilter(DwellMotionFilter.Gentle);
        clicked = false;
        for (int now = 0; now <= 1600; now += 40) clicked |= Sample(sweep[now / 40 % sweep.Length], 0, now);
        Check(clicked, "the gentle filter tolerates wider reversible movement");
        tracker = new DwellTracker();
        tracker.SetMotionFilter(DwellMotionFilter.Gentle);
        clicked = false;
        for (int now = 0; now <= 2400; now += 40) clicked |= Sample(0, now / 120, now);
        Check(!clicked, "the gentle filter still restarts the dwell during uninterrupted steering");

        tracker.SetMotionFilter(DwellMotionFilter.Off);
        Check(!Sample(0, 0, 2600) && Sample(15, 0, 3350),
            "switching off the motion filter starts a fresh dwell and allows movement within the aiming tolerance");
        Check(!Sample(125, 0, 3400) && !Sample(125, 0, 4149) && Sample(125, 0, 4150),
            "the aiming tolerance still restarts the dwell with the filter off");

        bool CustomClick(DwellMotionTuning tuning, Func<int, int> position, int stepMs)
        {
            tracker = new DwellTracker();
            tracker.SetMotionFilter(DwellMotionFilter.Custom, tuning);
            for (int now = 0; now <= 900; now += stepMs)
                if (Sample(position(now), 0, now)) return true;
            return false;
        }
        var custom = new DwellMotionTuning(4, 180, 4, 180);
        int[] reversible = [0, 3, 6, 3];
        int Sweep(int time) => reversible[time / 50 % reversible.Length];
        Check(!CustomClick(custom, Sweep, 50) && CustomClick(custom with { RecentDistancePx = 7 }, Sweep, 50)
            && CustomClick(custom with { RecentPeriodMs = 80 }, Sweep, 50),
            "the custom quick movement distance and sampling period independently control a dwell");
        int Drift(int time) => time / 120;
        Check(!CustomClick(custom, Drift, 120) && CustomClick(custom with { DirectionalDistancePx = 10 }, Drift, 120)
            && CustomClick(custom with { DirectionalGapMs = 80 }, Drift, 120),
            "the custom distance and gap independently control cancellation during directional drift");
    }

    static void ResponsiveWordFeedback()
    {
        string folder = Path.Combine(Path.GetTempPath(), "SoftKey-word-feedback-" + Guid.NewGuid().ToString("N"));
        var storage = new JsonFileStorage(folder);
        var previousContext = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        var keyboard = new KeyboardWindow(storage);
        try
        {
            var target = (Active: new IntPtr(11), Focus: new IntPtr(12));
            var text = new DesktopWordField(target.Active, target.Focus, "plain");
            var password = text with { Kind = DesktopInputKind.Password, ElementId = "password" };
            var sent = new List<string>();
            var keys = Field<Dictionary<KeyDef, Button>>(keyboard, "btn");
            var status = Field<TextBlock>(keyboard, "statusText");
            void Set(string name, object value) => keyboard.GetType().GetField(name, Fields).SetValue(keyboard, value);
            void Press(string label) => Call(keyboard, "Press", keys.Keys.First(key => key.Label == label));
            Set("keyInput", (Func<KeyDef, bool>)(key => { sent.Add(key.Label); return true; }));
            Set("readDesktopTypingTarget", (Func<(IntPtr, IntPtr)>)(() => target));
            Set("readDesktopWordField", (Func<DesktopWordField>)(() => text));
            Call(keyboard, "SetFocusedSuggestionField", text, null);

            var read = new TaskCompletionSource<(DesktopWordField, string)>();
            int requests = 0;
            Set("beginDesktopWordFieldRead", (Func<(IntPtr, IntPtr), Task<(DesktopWordField, string)>>)(_ =>
            {
                requests++;
                return read.Task;
            }));
            Press("h");
            Press("e");
            Check(sent.SequenceEqual(new[] { "h", "e" }) && requests == 1 && status.Text == "Redo",
                "typing sends each key while a field read is pending and shares the check for consecutive keys");
            read.SetResult((text, null));
            Pump();
            Check(string.Equals(status.Text, "he", StringComparison.OrdinalIgnoreCase),
                "verified feedback displays letters in the order they were sent");
            Press("Enter");
            Check(Field<Dictionary<string, int>>(keyboard, "words").ContainsKey("he") && status.Text == "Redo",
                "Enter submits and learns a verified word using the original preflight");

            read = new();
            Press("p");
            read.SetResult((password, null));
            Pump();
            Check(sent[^1] == "p" && status.Text == "Redo" && Field<string>(keyboard, "currentWord") == "",
                "switching to a password field in the same window still sends input and discards ordinary word feedback");

            read = new();
            Press("r");
            target = (target.Active, new IntPtr(13));
            read.SetResult((text, null));
            Pump();
            Check(sent[^1] == "r" && status.Text == "Redo",
                "a completed read from a former native focus cannot restore word feedback");

            target = (text.Active, text.Focus);
            read = new();
            Press("t");
            Pump(100);
            read.SetResult((text, null));
            Pump();
            Check(sent[^1] == "t" && status.Text == "Redo",
                "a provider timeout cannot hold up input or restore a late word");
            var stalled = new TaskCompletionSource<(DesktopWordField, string)>();
            var check = DesktopWordFieldReader.AwaitField(stalled.Task, 150);
            bool responsive = false;
            keyboard.Dispatcher.BeginInvoke(new Action(() => responsive = !check.IsCompleted));
            Pump(25);
            Check(responsive, "a delayed insertion field check leaves the dispatcher available");
            Pump(200);
            stalled.SetResult((text, null));
            Check(check.IsCompletedSuccessfully && check.Result == null, "late insertion field results cannot authorize input");
            Check(DesktopWordFieldReader.AwaitField(Task.FromResult((password, (string)null)), 150).Result == password,
                "a timely check preserves the password field identity");
            Set("wordField", text);
            Set("currentWord", "dummytest");
            read = new();
            Call(keyboard, "SaveWord", "dummytest");
            read.SetResult((password, null));
            Pump();
            Check(!Field<Dictionary<string, int>>(keyboard, "words").ContainsKey("dummytest")
                && Field<string>(keyboard, "currentWord") == "", "changing to a password field within one window blocks saving the word");
            Set("wordField", text);
            Set("currentWord", "dummytest");
            read = new();
            Call(keyboard, "SaveWord", "dummytest");
            Set("currentWord", "changed");
            read.SetResult((text, null));
            Pump();
            Check(!Field<Dictionary<string, int>>(keyboard, "words").ContainsKey("dummytest")
                && Field<string>(keyboard, "currentWord") == "changed", "a newer word survives a stale save result");
            read = new();
            Call(keyboard, "SaveWord", "changed");
            read.SetResult((text, null));
            Pump();
            Check(Field<Dictionary<string, int>>(keyboard, "words").ContainsKey("changed"),
                "an unchanged word and field still permit saving");
        }
        finally
        {
            keyboard.EnablePreviewClose();
            keyboard.Close();
            SynchronizationContext.SetSynchronizationContext(previousContext);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    sealed class Store : IStartupStore
    {
        public readonly Dictionary<(StartupHive, string), Dictionary<string, StartupValue>> Keys = new();
        public StartupValue Read(StartupHive hive, string path, string name) => Keys.TryGetValue((hive, path), out var key) ? key.GetValueOrDefault(name) : null;
        public Dictionary<string, StartupValue> ReadKey(StartupHive hive, string path) => Keys.TryGetValue((hive, path), out var key) ? new(key) : null;
        public void Write(StartupHive hive, string path, string name, StartupValue value)
        {
            if (!Keys.TryGetValue((hive, path), out var key)) Keys[(hive, path)] = key = new();
            key[name] = value;
        }
        public void DeleteValue(StartupHive hive, string path, string name) { if (Keys.TryGetValue((hive, path), out var key)) key.Remove(name); }
        public void DeleteKey(StartupHive hive, string path) => Keys.Remove((hive, path));
        public void SyncLiveTheme(bool dark, ThemeAccent accent)
        {
            Write(StartupHive.Machine, SignInThemeSettings.LiveRegistryPath, SignInThemeSettings.LiveDarkValue, new(dark ? 1 : 0, RegistryValueKind.DWord));
            Write(StartupHive.Machine, SignInThemeSettings.LiveRegistryPath, SignInThemeSettings.LiveAccentValue, new((int)accent, RegistryValueKind.DWord));
        }
    }
    sealed class Installation : StartupInstallation
    {
        public bool FailValidation;
        public int SettingsCalls;
        public Installation() : base(@"C:\Program Files\SoftKey", @"C:\Program Files\SoftKey-Logon-Test") { }
        public override void Validate(bool login, bool automatic) { if (FailValidation) throw new IOException("simulated validation failure"); }
        public override Action EnsureSettings(StartupRequest request, IStartupStore store) { SettingsCalls++; return () => SettingsCalls--; }
        public override SofTypeStartupRecovery ReadSofTypeRecovery() => new(1, false, null);
        public override Action EnsureSofTypeRecovery(IStartupStore store) => () => { };
    }
    sealed class Tasks : IStartupTasks
    {
        public string UserSid => "S-1-5-21-100-200-300-1001";
        public string Xml;
        public Action BeforeWrite;
        public Action BeforeRun;
        public int Runs;
        public string Read() => Xml;
        public void Write(string xml) { BeforeWrite?.Invoke(); Xml = xml; }
        public void Delete() => Xml = null;
        public void Run() { BeforeRun?.Invoke(); Runs++; }
    }
    static void SignInStartViewConfiguration()
    {
        var store = new Store();
        var tasks = new Tasks();
        var broker = new Tasks();
        var config = new StartupConfiguration(store, new Installation(), tasks, broker);
        StartupChoices Apply(StartupRequest request) => config.Apply(request, _ => { });
        Check(config.Read().StartView == null && SignInStartViewSettings.Decode("1") == null
            && SignInStartViewSettings.Decode(2) == null, "older or invalid start view values use the alphabetic default");
        var theme = new SignInThemeSettings(true, ThemeAccent.Copper, KeyContrast.Soft, KeyFeedback.Subtle);
        SignInThemeSettings? ReadTheme() => SignInThemeSettings.Decode(store.Read(StartupHive.Machine,
            SignInThemeSettings.RegistryPath, SignInThemeSettings.RegistryValue)?.Value);
        var pin = Apply(JsonSerializer.Deserialize<StartupRequest>(JsonSerializer.Serialize(
            new StartupRequest { Login = true, StartView = SignInStartView.Pin, Theme = theme })));
        Check(ReadTheme() == theme, "enabling sign-in writes the resolved theme with the PIN view");
        bool lostTheme = false;
        try
        {
            config.Apply(new StartupRequest { Login = true, Theme = SignInThemeSettings.Default }, progress =>
            {
                if (progress.Percent == 90)
                    store.DeleteValue(StartupHive.Machine, SignInThemeSettings.RegistryPath, SignInThemeSettings.RegistryValue);
            });
        }
        catch (InvalidOperationException) { lostTheme = true; }
        Check(lostTheme && ReadTheme() == theme, "lost sign-in theme is detected and rolled back before reporting success");
        Check(pin.Login && pin.StartView == SignInStartView.Pin
            && store.Read(StartupHive.Machine, SignInStartViewSettings.RegistryPath,
                SignInStartViewSettings.RegistryValue) == new StartupValue((int)SignInStartView.Pin, RegistryValueKind.DWord),
            "enabling sign-in stores the chosen PIN view in the startup transaction");
        var savedBackup = JsonSerializer.Deserialize<StartupChoices>(JsonSerializer.Serialize(pin));
        var oldBackup = JsonSerializer.Deserialize<StartupChoices>("""{"Login":true,"Automatic":false}""");
        Check(savedBackup == pin && oldBackup.Matches(pin) && oldBackup.StartView == null
            && Apply(new StartupRequest { Login = true }).StartView == SignInStartView.Pin,
            "the view round-trips and older backup or startup requests preserve a saved PIN view");
        Check(Apply(new StartupRequest { Login = false }).StartView == SignInStartView.Pin
            && Apply(new StartupRequest { Login = true }).StartView == SignInStartView.Pin,
            "disabling and re-enabling sign-in retains the last preferred view");

        broker.BeforeRun = () => throw new IOException("simulated failure after saving the start view");
        bool failed = false;
        try { Apply(new StartupRequest { Login = true, StartView = SignInStartView.Alphabetic, Theme = SignInThemeSettings.Default }); }
        catch (IOException) { failed = true; }
        Check(failed && config.Read() == pin && ReadTheme() == theme, "a failed apply restores the previous start view and theme");
        broker.BeforeRun = null;
        Check(Apply(new StartupRequest { Login = true, StartView = SignInStartView.Alphabetic }).StartView == SignInStartView.Alphabetic,
            "an explicit alphabetic selection replaces the PIN preference");
        bool rejected = false;
        try { Apply(new StartupRequest { Login = false, StartView = (SignInStartView)99 }); }
        catch (InvalidOperationException) { rejected = true; }
        Check(rejected && config.Read() == new StartupChoices(true, false, false, SignInStartView.Alphabetic),
            "an invalid view is rejected before changing the current startup settings");
        var followTheme = new SignInThemeSettings(true, ThemeAccent.Petrol, KeyContrast.Strong, KeyFeedback.Clear, FollowWindows: true);
        Apply(new StartupRequest { Login = true, Theme = followTheme });
        Check(ReadTheme() == followTheme
            && store.Read(StartupHive.Machine, SignInThemeSettings.LiveRegistryPath, SignInThemeSettings.LiveDarkValue)
                == new StartupValue(1, RegistryValueKind.DWord)
            && store.Read(StartupHive.Machine, SignInThemeSettings.LiveRegistryPath, SignInThemeSettings.LiveAccentValue)
                == new StartupValue((int)ThemeAccent.Petrol, RegistryValueKind.DWord),
            "enabling Follow Windows writes FollowWindows, LiveTheme\\Dark and LiveTheme\\Accent");
        broker.BeforeRun = () => throw new IOException("simulated failure after updating LiveTheme");
        bool liveRollbackFailed = false;
        try { Apply(new StartupRequest { Login = true, Theme = followTheme with { Dark = false, Accent = ThemeAccent.Copper } }); }
        catch (IOException) { liveRollbackFailed = true; }
        finally { broker.BeforeRun = null; }
        Check(liveRollbackFailed && ReadTheme() == followTheme
            && store.Read(StartupHive.Machine, SignInThemeSettings.LiveRegistryPath, SignInThemeSettings.LiveDarkValue)
                == new StartupValue(1, RegistryValueKind.DWord)
            && store.Read(StartupHive.Machine, SignInThemeSettings.LiveRegistryPath, SignInThemeSettings.LiveAccentValue)
                == new StartupValue((int)ThemeAccent.Petrol, RegistryValueKind.DWord),
            "a failed Follow Windows update rolls back Theme, LiveTheme\\Dark and LiveTheme\\Accent");
    }

    static void Configuration()
    {
        var store = new Store(); var installation = new Installation(); var tasks = new Tasks(); var brokerTasks = new Tasks(); var config = new StartupConfiguration(store, installation, tasks, brokerTasks);
        var messages = new List<StartupProgress>();
        Check(config.Read() == new StartupChoices(false, false), "missing Windows entries show all startup options disabled");
        foreach (var hive in new[] { StartupHive.Machine, StartupHive.User })
            store.Write(hive, StartupConfiguration.Accessibility, "Configuration", new("osk,OtherAT", RegistryValueKind.String));
        store.Write(StartupHive.Logon, StartupConfiguration.Accessibility, "Configuration", new("Narrator", RegistryValueKind.String));
        store.Write(StartupHive.User, StartupConfiguration.RunPath, "OtherApp", new("other.exe", RegistryValueKind.String));
        store.Write(StartupHive.Machine, StartupConfiguration.SofTypePath, "StartExe", new("softype.exe", RegistryValueKind.String));
        var layout = new KeyboardLayoutSettings(3, 7, 115);
        var area = new KeyboardAreaSize(575, 185);
        var request = JsonSerializer.Deserialize<StartupRequest>(JsonSerializer.Serialize(new StartupRequest { KeyboardLayout = layout, KeyboardArea = area }));
        request.KeyboardLayout.Value.WriteInstalled(store, request.KeyboardArea);
        var sharedValue = store.Read(StartupHive.Machine, @"SOFTWARE\SoftKey", "KeyboardLayout");
        Check(KeyboardAreaSize.Decode(store.Read(StartupHive.Machine, KeyboardAreaSize.RegistryPath, KeyboardAreaSize.RegistryValue)?.Value) == area
            && KeyboardAreaSize.Decode(new byte[] { 0, 0, 185, 0 }) == null,
            "the signed helper stores the measured key area as two bounded dimensions");
        Check(sharedValue?.Kind == RegistryValueKind.Binary && KeyboardLayoutSettings.Decode(sharedValue.Value) == layout
            && KeyboardLayoutSettings.Decode(new byte[] { 0, 7 }) == new KeyboardLayoutSettings(3, 7, 100)
            && KeyboardLayoutSettings.Decode(new byte[] { 0, 13 }) == null
            && KeyboardLayoutSettings.Decode(new byte[] { 3, 7, 126 }) == null && config.Read() == new StartupChoices(false, false),
            "the helper stores spacing and legend size atomically, and reads legacy spacing at 100 percent");
        var timing = new AutoclickTimingSettings(750, 35, DwellMotionFilter.Gentle);
        request = JsonSerializer.Deserialize<StartupRequest>(JsonSerializer.Serialize(new StartupRequest { AutoclickTiming = timing }));
        request.AutoclickTiming.Value.WriteInstalled(store);
        var timingValue = store.Read(StartupHive.Machine, @"SOFTWARE\SoftKey", "AutoclickTiming");
        var signInTiming = new Settings();
        AutoclickTimingSettings.Decode(timingValue?.Value)?.ApplyTo(signInTiming);
        Check(timingValue?.Kind == RegistryValueKind.Binary && AutoclickTimingSettings.From(signInTiming) == timing
            && AutoclickTimingSettings.Decode(new byte[] { 238, 2, 35 }) == new AutoclickTimingSettings(750, 35)
            && AutoclickTimingSettings.Decode(new byte[] { 0, 0, 35 }) == null
            && AutoclickTimingSettings.Decode(new byte[] { 238, 2, 101 }) == null
            && AutoclickTimingSettings.Decode(new byte[] { 238, 2, 35, 255 }) == null
            && store.Read(StartupHive.Machine, @"SOFTWARE\SoftKey", "KeyboardLayout") == sharedValue
            && config.Read() == new StartupChoices(false, false),
            "the signed helper request carries only validated timing values and leaves layout and startup choices intact");
        var customizedTiming = new AutoclickTimingSettings(750, 35, DwellMotionFilter.Custom, new(9, 310, 7, 270));
        request = JsonSerializer.Deserialize<StartupRequest>(JsonSerializer.Serialize(new StartupRequest { AutoclickTiming = customizedTiming }));
        request.AutoclickTiming.Value.WriteInstalled(store);
        var customBytes = (byte[])store.Read(StartupHive.Machine, @"SOFTWARE\SoftKey", "AutoclickTiming").Value;
        AutoclickTimingSettings.Decode(customBytes)?.ApplyTo(signInTiming);
        Check(AutoclickTimingSettings.From(signInTiming) == customizedTiming
            && AutoclickTimingSettings.Decode(customBytes[..4]) == null
            && AutoclickTimingSettings.Decode(new byte[] { 238, 2, 35, 3, 9, 0, 0, 7, 14, 1 }) == null,
            "the signed helper round trips valid custom settings and rejects missing or invalid values");
        timing.WriteInstalled(store);
        timingValue = store.Read(StartupHive.Machine, @"SOFTWARE\SoftKey", "AutoclickTiming");
        foreach (bool small in new[] { true, false })
        {
            request = JsonSerializer.Deserialize<StartupRequest>(JsonSerializer.Serialize(new StartupRequest { SmallDragKeyIcons = small }));
            SignInDragKeySettings.WriteSmallSize(store, request.SmallDragKeyIcons.Value);
            var sizeChoice = store.Read(StartupHive.Machine, SignInDragKeySettings.RegistryPath, SignInDragKeySettings.RegistryValue);
            Check(sizeChoice?.Kind == RegistryValueKind.DWord && Equals(sizeChoice.Value, small ? 1 : 0)
                && store.Read(StartupHive.Machine, @"SOFTWARE\SoftKey", "AutoclickTiming") == timingValue
                && config.Read() == new StartupChoices(false, false),
                $"the shared DragKey size ({small}) leaves Autoclick timing and startup choices intact");
        }
        var legacySpacing = new Settings { HorizontalKeyGap = 9, VerticalKeyGap = 2 };
        legacySpacing.Normalize();
        Check(legacySpacing.HorizontalKeyGap == 9 && legacySpacing.VerticalKeyGap == 3
            && !new KeyboardLayoutSettings(9, 2).IsValid, "older spacing is clamped per axis and new writes below the minimum are invalid");
        foreach (var desired in new[] { new StartupChoices(true, false), new StartupChoices(true, true), new StartupChoices(true, true, true),
            new StartupChoices(true, false, true), new StartupChoices(false, false, true), new StartupChoices(false, true, true),
            new StartupChoices(false, true), new StartupChoices(false, false) })
        {
            var actual = config.Apply(new StartupRequest { Login = desired.Login, Automatic = desired.Automatic, AfterUnlock = desired.AfterUnlock }, messages.Add);
            Check(actual == desired && config.Read() == desired && !config.NeedsUpgrade, "all startup options can independently reach " + desired);
            Check((string)store.Read(StartupHive.Logon, StartupConfiguration.Accessibility, "Configuration").Value
                == (desired.Login ? "Narrator,SoftKey_Logon_v1" : "Narrator"),
                "the Windows welcome screen preserves other accessibility tools when changing SoftKey startup");
            Check(desired.StartsOnDesktop ? StartupTask.ReadDesktop(tasks.Xml, installation, tasks.UserSid) == (desired.Automatic, desired.AfterUnlock) : tasks.Xml == null,
                "the desktop task has exactly the selected triggers and is removed when both desktop options are off");
            foreach (var hive in new[] { StartupHive.Machine, StartupHive.User })
                Check(((string)store.Read(hive, StartupConfiguration.Accessibility, "Configuration").Value).StartsWith("osk,OtherAT"), "other accessibility startup entries are preserved");
            Check((string)store.Read(StartupHive.User, StartupConfiguration.RunPath, "OtherApp").Value == "other.exe", "other automatic-start programs are preserved");
            Check(desired.Login ? StartupTask.MatchesBroker(brokerTasks.Xml, installation, brokerTasks.UserSid) && brokerTasks.Runs > 0 : brokerTasks.Xml == null,
                "the login option owns an independent widgets broker task, even when desktop automatic startup is off");
            if (desired.Login) Check((string)store.Read(StartupHive.Machine, StartupConfiguration.SofTypePath, "SecureDesktopAccommodation").Value == StartupConfiguration.AtName,
                "SoftKey supplies secure-desktop dwell when its login option is enabled");
            else Check(store.Read(StartupHive.Machine, StartupConfiguration.SofTypePath, "SecureDesktopAccommodation") == null,
                "disabling login restores SofType's previous secure-desktop choice");
        }
        Check(messages.Any(p => p.Percent == 30) && messages.Any(p => p.Percent == 90), "configuration reports installation and verification progress");
        Check(store.ReadKey(StartupHive.Machine, StartupConfiguration.AtPath) == null, "disabling login removes only SoftKey's assistive registration");

        // Inject a failure after login has changed, while another accessibility program adds itself.
        bool injected = false;
        tasks.BeforeWrite = () =>
        {
            if (injected) return;
            injected = true;
            tasks.BeforeWrite = null;
            var existing = store.Read(StartupHive.Machine, StartupConfiguration.Accessibility, "Configuration");
            store.Write(StartupHive.Machine, StartupConfiguration.Accessibility, "Configuration", new(existing.Value + ",AddedElsewhere", RegistryValueKind.String));
            throw new IOException("simulated scheduled-task failure");
        };
        bool failed = false;
        try { config.Apply(new StartupRequest { Login = true, Automatic = true }, messages.Add); } catch (IOException) { failed = true; }
        Check(failed && config.Read() == new StartupChoices(false, false), "a failed automatic-start write rolls login back to its prior state");
        Check(store.ReadKey(StartupHive.Machine, StartupConfiguration.AtPath) == null, "failed enable leaves no new assistive executable registered");
        Check(((string)store.Read(StartupHive.Machine, StartupConfiguration.Accessibility, "Configuration").Value).Contains("AddedElsewhere"), "rollback preserves concurrent additions by other assistive software");
        int prepared = installation.SettingsCalls;
        installation.FailValidation = true;
        try { config.Apply(new StartupRequest { Login = true }, messages.Add); } catch (IOException) { }
        Check(config.Read() == new StartupChoices(false, false) && installation.SettingsCalls == prepared, "validation failure changes no Windows startup entries or configuration files");
        installation.FailValidation = false;
        store.Write(StartupHive.Machine, StartupConfiguration.Accessibility, "Configuration", new(42, RegistryValueKind.DWord));
        failed = false;
        try { config.Apply(new StartupRequest { Login = true }, messages.Add); } catch (InvalidOperationException) { failed = true; }
        Check(failed && store.ReadKey(StartupHive.Machine, StartupConfiguration.AtPath) == null, "invalid Windows configuration types abort before mutation");
        store.Write(StartupHive.Machine, StartupConfiguration.Accessibility, "Configuration", new("OtherAT,SoftKey_Logon_v1", RegistryValueKind.String));
        config.Apply(new StartupRequest { Login = false, Automatic = false }, messages.Add);
        Check(!StartupConfiguration.Contains(store.Read(StartupHive.Machine, StartupConfiguration.Accessibility, "Configuration")), "disabling cleans up a partially enabled login configuration");
        config.Apply(new StartupRequest { Login = true }, messages.Add);
        store.Write(StartupHive.Machine, StartupConfiguration.AtPath, "LastSecureStartUtc", new("preserved-status", RegistryValueKind.String));
        tasks.BeforeWrite = () =>
        {
            tasks.BeforeWrite = null; throw new IOException("simulated second-stage failure");
        };
        try { config.Apply(new StartupRequest { Login = false, Automatic = true }, messages.Add); } catch (IOException) { }
        Check(config.Read() == new StartupChoices(true, false)
            && (string)store.Read(StartupHive.Machine, StartupConfiguration.AtPath, "LastSecureStartUtc").Value == "preserved-status",
            "a failed disable restores the entire previous login registration and its status values");
        store.Write(StartupHive.Machine, StartupConfiguration.SofTypePath, "SecureDesktopAccommodation", new(StartupConfiguration.AtName, RegistryValueKind.String));
        config.Apply(new StartupRequest { Login = false }, messages.Add);
        var alreadyUnlocked = new StartupHandoff();
        Check(!alreadyUnlocked.ShouldAttempt(false, true, 10000) && !alreadyUnlocked.ShouldAttempt(true, true, 20000)
            && !alreadyUnlocked.ShouldAttempt(false, true, 30000), "starting the persistent broker on an unlocked desktop does not launch or later reopen the desktop app");
        Check(store.Read(StartupHive.Machine, StartupConfiguration.SofTypePath, "SecureDesktopAccommodation") == null,
            "disabling restores SofType when it previously delegated its secure keyboard to SoftKey");
        var wire = new StartupRequest { Login = true, Automatic = false, AfterUnlock = true, DwellMs = 950, JitterPx = 13 };
        var decoded = JsonSerializer.Deserialize<StartupRequest>(JsonSerializer.Serialize(wire));
        Check(decoded.Choices == wire.Choices && decoded.DwellMs == 950 && decoded.JitterPx == 13,
            "the installer request preserves all startup choices and only numeric keyboard preferences");
        var reply = new StartupProgress(100, "Klart", true, true, new(true, false, true));
        Check(JsonSerializer.Deserialize<StartupProgress>(JsonSerializer.Serialize(reply)) == reply,
            "the verified installation result survives the pipe protocol round trip");

        string xml = StartupTask.CreateDesktop(installation, tasks.UserSid, automatic: true, afterUnlock: true);
        Check(StartupTask.ReadDesktop(xml, installation, tasks.UserSid) == (true, true) && xml.Contains("<Delay>PT0S</Delay>") && xml.Contains("<Priority>1</Priority>"),
            "the logon task requests zero delay and Windows High CPU priority");
        var task = XDocument.Parse(xml);
        XNamespace taskNs = task.Root.Name.Namespace;
        var unlockTrigger = task.Root.Element(taskNs + "Triggers").Element(taskNs + "SessionStateChangeTrigger");
        Check(unlockTrigger?.Element(taskNs + "StateChange")?.Value == "SessionUnlock"
            && unlockTrigger.Element(taskNs + "UserId")?.Value == tasks.UserSid
            && unlockTrigger.Element(taskNs + "Delay")?.Value == "PT0S", "desktop startup is also triggered on unlock for the same user without delay");
        Check(StartupTask.ReadDesktop(xml.Replace("SessionUnlock", "SessionLock"), installation, tasks.UserSid) == null
            && StartupTask.ReadDesktop(xml.Replace("<SessionStateChangeTrigger><Enabled>true", "<SessionStateChangeTrigger><Enabled>0"), installation, tasks.UserSid) == null
            && StartupTask.ReadDesktop(xml.Replace("<UserId>" + tasks.UserSid + "</UserId><Delay>PT0S</Delay><StateChange>",
                "<UserId>S-1-5-21-999-200-300-1001</UserId><Delay>PT0S</Delay><StateChange>"), installation, tasks.UserSid) == null,
            "an unlock trigger must be enabled and scoped to the current user, and startup on lock is rejected");
        tasks.Xml = xml;
        Check(config.Read() == new StartupChoices(false, true, true) && !config.NeedsUpgrade,
            "an installed task with both triggers keeps both choices enabled in the new dialog");
        config.Apply(new StartupRequest { Automatic = true }, messages.Add);
        Check(StartupTask.ReadDesktop(tasks.Xml, installation, tasks.UserSid) == (true, false) && !config.NeedsUpgrade,
            "turning off unlock keeps sign-in startup enabled");
        Check(xml.Contains("InteractiveToken") && xml.Contains("LeastPrivilege") && !xml.Contains("Password"),
            "automatic startup uses the interactive user without a password or administrator run level");
        using (var currentIdentity = System.Security.Principal.WindowsIdentity.GetCurrent())
        {
            string realSid = currentIdentity.User.Value;
            string normalized = StartupTask.CreateDesktop(installation, realSid, automatic: true, afterUnlock: true).Replace("<RunLevel>LeastPrivilege</RunLevel>", "")
                .Replace("<UserId>" + realSid + "</UserId>", "<UserId>" + System.Security.SecurityElement.Escape(currentIdentity.Name) + "</UserId>");
            Check(StartupTask.ReadDesktop(normalized, installation, realSid) == (true, true), "Windows-normalized account names and the omitted default run level remain valid");
        }
        Check(StartupTask.ReadDesktop(xml.Replace("PT0S", "PT30S"), installation, tasks.UserSid) == null
            && StartupTask.ReadDesktop(xml.Replace("LeastPrivilege", "HighestAvailable"), installation, tasks.UserSid) == null
            && StartupTask.ReadDesktop(xml.Replace("<Priority>1", "<Priority>0"), installation, tasks.UserSid) == null
            && StartupTask.ReadDesktop(xml.Replace("--launch", "--anything"), installation, tasks.UserSid) == null,
            "task validation rejects delay, elevation, realtime priority and unexpected arguments");
        Check(StartupTask.ReadDesktop(xml.Replace("</Actions>", "<Exec><Command>other.exe</Command></Exec></Actions>"), installation, tasks.UserSid) == null
            && StartupTask.ReadDesktop(xml, installation, "S-1-5-21-999-200-300-1001") == null, "task validation rejects extra actions and another user");
        Check(StartupTask.InstallationRoot(xml) == installation.Root && StartupTask.InstallationRoot("bad xml") == null,
            "the broker locates only the named startup helper and tolerates malformed task XML");
        var brokerInstallation = new StartupInstallation(StartupTask.InstallationRoot(xml), installation.LogonDirectory);
        Check(StartupTask.ReadDesktop(xml.Replace("</WorkingDirectory>", "\\</WorkingDirectory>"), brokerInstallation, tasks.UserSid) == (true, true),
            "broker and launcher recognize the same installation with or without a trailing directory separator");

        store.Write(StartupHive.User, StartupConfiguration.RunPath, "SoftKey", new(installation.RunCommand, RegistryValueKind.String));
        Check(config.Read().Automatic && config.NeedsUpgrade, "an existing Run-based automatic-start choice is recognized for migration");
        config.Apply(new StartupRequest { Automatic = true }, messages.Add);
        Check(StartupTask.ReadDesktop(tasks.Xml, installation, tasks.UserSid) == (true, false)
            && store.Read(StartupHive.User, StartupConfiguration.RunPath, "SoftKey") == null && !config.NeedsUpgrade,
            "migration installs and verifies the fast task before removing the old Run command");
        tasks.Delete();
        store.Write(StartupHive.User, StartupConfiguration.RunPath, "SoftKey", new(installation.RunCommand, RegistryValueKind.String));
        bool failRemoval = true;
        try
        {
            config.Apply(new StartupRequest { Automatic = true }, p => { if (p.Percent == 90 && failRemoval) { failRemoval = false; throw new IOException("verification delivery failed"); } });
        }
        catch (IOException) { }
        Check(tasks.Xml == null && config.Read().Automatic && config.NeedsUpgrade,
            "a migration failure restores the old Run entry and removes the newly created task");
        string previousTask = xml.Replace("<Enabled>true</Enabled>", "<Enabled>false</Enabled>");
        tasks.Xml = previousTask;
        tasks.BeforeWrite = () => { tasks.BeforeWrite = null; throw new IOException("registration failed"); };
        try { config.Apply(new StartupRequest { Automatic = true }, messages.Add); } catch (IOException) { }
        Check(tasks.Xml == previousTask && config.NeedsUpgrade, "a failed task replacement preserves the previous task XML");
        config.Apply(new StartupRequest { Automatic = false }, messages.Add);
        Check(tasks.Xml == null && !config.Read().Automatic, "disabling automatic startup removes both the task and its legacy Run entry");

        var handoff = new StartupHandoff();
        Check(!handoff.ShouldAttempt(true, true, 10000) && !handoff.ShouldAttempt(null, true, 10000)
            && !handoff.ShouldAttempt(false, false, 10000), "desktop handoff waits for a known unlocked, active desktop");
        Check(handoff.ShouldAttempt(false, true, 10000) && !handoff.ShouldAttempt(false, true, 10100)
            && handoff.ShouldAttempt(false, true, 15000), "failed handoff can retry without a rapid launch loop");
        handoff.Complete();
        Check(!handoff.ShouldAttempt(false, true, 30000) && !handoff.ShouldAttempt(true, true, 40000)
            && !handoff.ShouldAttempt(false, true, 50000), "a completed handoff does not reopen a keyboard after later locks in the same broker session");
        string brokerXml = StartupTask.CreateBroker(installation, brokerTasks.UserSid);
        Check(StartupTask.MatchesBroker(brokerXml, installation, brokerTasks.UserSid)
            && brokerXml.Contains("--login-broker") && brokerXml.Contains("<Delay>PT0S</Delay>") && brokerXml.Contains("<ExecutionTimeLimit>PT0S</ExecutionTimeLimit>")
            && !brokerXml.Contains("SessionStateChangeTrigger"),
            "the widgets broker starts independently with no logon delay and no execution time limit");
        Check(StartupTask.ReadDesktop(brokerXml, installation, brokerTasks.UserSid) == null
            && !StartupTask.MatchesBroker(brokerXml.Replace("PT0S</ExecutionTimeLimit>", "PT12M</ExecutionTimeLimit>"), installation, brokerTasks.UserSid),
            "the broker task cannot be mistaken for desktop startup or given the launcher's time limit");
        brokerTasks.BeforeRun = () => { brokerTasks.BeforeRun = null; throw new IOException("simulated broker launch failure"); };
        bool brokerFailed = false;
        try { config.Apply(new StartupRequest { Login = true }, messages.Add); } catch (IOException) { brokerFailed = true; }
        Check(brokerFailed && config.Read() == new StartupChoices(false, false) && brokerTasks.Xml == null
            && store.ReadKey(StartupHive.Machine, StartupConfiguration.AtPath) == null, "a failed immediate broker start rolls back its task and new login registration");
        config.Apply(new StartupRequest { Login = true }, messages.Add);
        brokerTasks.Delete();
        Check(config.Read().Login && config.NeedsUpgrade, "an older login registration remains enabled while its missing widgets-start task is detected for migration");
        config.Apply(new StartupRequest { Login = true }, messages.Add);
        Check(!config.NeedsUpgrade && StartupTask.MatchesBroker(brokerTasks.Xml, installation, brokerTasks.UserSid), "migration repairs the early widgets task without disabling login");
        config.Apply(new StartupRequest { Login = false }, messages.Add);
    }
    sealed class Service : ISoftKeyStartupService
    {
        public StartupChoices State = new(true, false);
        public TaskCompletionSource<StartupChoices> Pending;
        public IProgress<StartupProgress> Progress;
        public StartupChoices Requested;
        public int Calls;
        public StartupChoices Read() => State;
        public Task<StartupChoices> ApplyAsync(StartupChoices choices, IProgress<StartupProgress> progress)
        {
            Calls++; Requested = choices; Progress = progress; Pending = new(TaskCreationOptions.RunContinuationsAsynchronously); return Pending.Task;
        }
    }
    static void Pump(int ms = 50)
    {
        var frame = new DispatcherFrame(); var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; }; timer.Start(); Dispatcher.PushFrame(frame);
    }
    static void FinishTabTransition() => Pump((int)SoftKeyHoverTransition.Duration.TotalMilliseconds + 75);

    static void Render(FrameworkElement element, string path)
    {
        element.UpdateLayout();
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(element.ActualWidth), (int)Math.Ceiling(element.ActualHeight), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(element); var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path); encoder.Save(stream);
    }

    static void SignInStartViewDialog(string output = null)
    {
        var service = new Service { State = new(false, false) };
        var window = new StartupSettingsWindow(service);
        try
        {
            ShowOffscreen(window);
            var login = Field<SoftKeyCheckBox>(window, "login");
            var automatic = Field<SoftKeyCheckBox>(window, "automatic");
            var card = Field<Border>(window, "startViewOptions");
            var alphabetic = Field<RadioButton>(window, "alphabeticStart");
            var pin = Field<RadioButton>(window, "pinStart");
            var apply = Field<Button>(window, "apply");
            automatic.IsChecked = true;
            Check(!card.IsVisible && !card.IsEnabled,
                "desktop autostart by itself does not reveal the sign-in view setting");
            automatic.IsChecked = false;
            if (output != null) Render(window, Path.Combine(output, "startup-view-off.png"));
            login.IsChecked = true;
            Pump();
            Check(card.IsVisible && card.IsEnabled && alphabetic.IsChecked == true && pin.IsChecked == false
                && alphabetic.ActualHeight >= 68 && pin.ActualHeight >= 68
                && AutomationProperties.GetName(pin) == "PIN-kodsvy",
                "enabling sign-in reveals two large, named options with alphabetic selected by default");
            Check(Descendants<Viewbox>(alphabetic).Single() is { ActualHeight: >= 50, IsHitTestVisible: false }
                && Descendants<TextBlock>(pin).Count(label => int.TryParse(label.Text, out _)) == 9
                && alphabetic.Template.FindName("Mark", alphabetic) is System.Windows.Shapes.Path { IsVisible: true }
                && pin.Template.FindName("Mark", pin) is System.Windows.Shapes.Path { IsVisible: false },
                "start-view miniatures are part of the radio target with a check on the selected layout only");
            var keyboardPreview = Descendants<Viewbox>(alphabetic).Single();
            var letters = Descendants<TextBlock>(keyboardPreview).Where(t => !string.IsNullOrWhiteSpace(t.Text)).ToArray();
            Check(letters.Length == 29 && letters.All(t => t.FontSize >= 13 && t.FontWeight == FontWeights.Bold)
                && keyboardPreview.Child.Effect == null && Descendants<System.Windows.Shapes.Path>(keyboardPreview).Any(),
                "all Swedish letter keys have bold legends and Shift is drawn separately without a bitmap shadow");
            pin.IsChecked = true;
            Check(alphabetic.IsChecked == false && apply.IsEnabled, "the two view choices are mutually exclusive");
            var sideBySide = pin.TranslatePoint(default, alphabetic);
            Check(sideBySide.X >= alphabetic.ActualWidth + 6 && Math.Abs(sideBySide.Y) <= 1,
                "at normal width the choices are aligned side by side with separate click targets");
            if (output != null) Render(window, Path.Combine(output, "startup-view-pin.png"));
            card.Width = 320;
            Pump();
            var stacked = pin.TranslatePoint(default, alphabetic);
            Check(stacked.Y >= alphabetic.ActualHeight + 6 && Math.Abs(stacked.X) <= 1
                && Math.Abs(pin.ActualWidth - alphabetic.ActualWidth) <= 1,
                "the choices stack at narrow widths without shrinking the click targets");
            card.ClearValue(FrameworkElement.WidthProperty);
            Pump();
            var save = window.ApplyAsync(closeWhenFinished: false);
            Check(service.Requested == new StartupChoices(true, false, false, SignInStartView.Pin) && !card.IsEnabled,
                "Apply sends the view with the sign-in choice and disables duplicate edits");
            service.Pending.SetResult(service.State = service.Requested);
            Pump();
            save.GetAwaiter().GetResult();
            Check(window.IsVisible && card.IsEnabled && pin.IsChecked == true && !apply.IsEnabled,
                "Apply keeps the saved selection visible and clears the pending draft");
            alphabetic.IsChecked = true;
            Check(apply.IsEnabled, "changing only the view is a pending change");
            login.IsChecked = false;
            save = window.ApplyAsync(closeWhenFinished: false);
            Check(service.Requested == new StartupChoices(false, false, false, SignInStartView.Pin),
                "disabling sign-in discards a pending view change and preserves the saved choice");
            service.Pending.SetResult(service.State = service.Requested);
            Pump();
            save.GetAwaiter().GetResult();
            login.IsChecked = true;
            Check(pin.IsChecked == true && card.IsEnabled, "enabling sign-in again restores the saved radio choice");
        }
        finally { window.Close(); }
    }

    static void ConfiguredSignInStartView()
    {
        var keyboard = new KeyboardWindow(null, true, new Settings { AutoClick = false });
        keyboard.EnablePreviewClose();
        keyboard.EnableAdaptiveSignInLayout(SignInStartView.Pin);
        keyboard.SetInputGuard(() => true);
        keyboard.ShowActivated = false;
        keyboard.Opacity = 0;
        try
        {
            Check(Field<bool>(keyboard, "signInPinMode"), "the configured PIN view is selected before the first layout");
            keyboard.Show();
            Pump();
            typeof(KeyboardWindow).GetField("positionTrackingReady", Fields).SetValue(keyboard, false);
            var pinPanel = Field<Border>(keyboard, "signInPinPanel");
            var dpi = VisualTreeHelper.GetDpi(keyboard);
            Native.RECT Area(int width, int height) => new()
            {
                Right = (int)Math.Round(width * dpi.DpiScaleX), Bottom = (int)Math.Round(height * dpi.DpiScaleY)
            };
            var large = Area(1350, 900);
            keyboard.ArrangeAdaptiveSignIn(reopen: true, workArea: large, starting: true);
            Check(pinPanel.IsVisible && Native.GetWindowRect(new WindowInteropHelper(keyboard).Handle, out var bounds)
                && bounds.Top >= SignInPlacement.ReservedArea(new Rect(0, 0, large.Right, large.Bottom)).Bottom,
                "PIN startup shows the keypad below the sign-in field area when it fits");
            var small = Area(512, 300);
            keyboard.ArrangeAdaptiveSignIn(workArea: small, starting: true);
            Check(!pinPanel.IsVisible && Field<bool>(keyboard, "signInParked") && Field<bool>(keyboard, "signInPinMode"),
                "PIN startup preserves the preference in the parked strip on small screens");
            keyboard.ArrangeAdaptiveSignIn(reopen: true, workArea: large);
            Check(pinPanel.IsVisible, "the parked startup opens the configured PIN keypad");
            Field<Button>(keyboard, "signInPinButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(!pinPanel.IsVisible && !Field<bool>(keyboard, "signInPinMode") && !Field<bool>(keyboard, "signInParked"),
                "reopening the preferred PIN view still allows switching to ABC");
        }
        finally { keyboard.CloseForDesktopTransition(); }
    }

    static void Interface(string output, bool desktopOnly = false)
    {
        Directory.CreateDirectory(output);
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        StartupSettingsChecks(output);
        OtherDialogs(output);
        WordListRowActions(output);
        RecoveryPointChecks(output);
        SuggestionHeight(output);
        DialogPlacement();
        DwellPause();
        DesktopHeightAfterRestart();
        KeyboardVisibility(output);
        KeyboardSpacing(output);
        DragKeyPower(output);
        DragKeySettings(output);
        SpecificSuggestionSetting(output);
        PhoneNumberDialog(output);
        UpdateUiChecks(output);
        StartupSplashAndEdgeLaunchChecks(output);
        if (desktopOnly) DesktopInput(output);
        if (!desktopOnly)
        {
            SessionWindows();
            AdaptiveSignInLayout(output);
            SignInToolbar(output);
            SignInShell(output);
            SignInKeyboardMatch(output);
            SecureAttentionInterface(output);
            SystemShortcutInterface();
        }
        app.Shutdown();
    }

    static void StartupSettingsChecks(string output)
    {
        var service = new Service();
        var window = new StartupSettingsWindow(service) { WindowStartupLocation = WindowStartupLocation.Manual, Left = -10000, Top = -10000 };
        window.Show(); Pump();
        var login = Field<SoftKeyCheckBox>(window, "login"); var automatic = Field<SoftKeyCheckBox>(window, "automatic");
        var afterUnlock = Field<SoftKeyCheckBox>(window, "afterUnlock");
        var cornerLaunch = Field<SoftKeyCheckBox>(window, "cornerLaunch");
        var startupApply = Field<Button>(window, "apply");
        Check(login.IsChecked == true && automatic.IsChecked == false && afterUnlock.IsChecked == false && cornerLaunch.IsChecked == false
            && Field<TextBlock>(window, "activeCountText").Text == "1 av 4 aktiva",
            "checkboxes initially display the actual Windows state supplied by the service");
        var startOptions = new[] { login, automatic, afterUnlock, cornerLaunch };
        Check(startOptions.All(option => option.ActualHeight >= 70
                && Math.Abs(option.ActualWidth - login.ActualWidth) < 1
                && !string.IsNullOrWhiteSpace(AutomationProperties.GetHelpText(option))
                && option.Content is DockPanel { Children: { Count: 2 } } card
                && card.Children[0] is Border
                {
                    IsHitTestVisible: false, CornerRadius.TopLeft: 8, Child: System.Windows.Shapes.Path
                })
            && automatic.TranslatePoint(default, login).Y - login.ActualHeight >= 8
            && afterUnlock.TranslatePoint(default, automatic).Y - automatic.ActualHeight >= 8
            && cornerLaunch.TranslatePoint(default, afterUnlock).Y - afterUnlock.ActualHeight >= 24,
            "Startup uses separated cards with a single line symbol and accessible descriptions, including HeadMouse corner launch");
        Check(window.FontFamily.Source == "Segoe UI" && window.AllowsTransparency, "Startup uses the application's shared dialog styling");
        window.ApplyAsync(false).GetAwaiter().GetResult();
        Check(!startupApply.IsEnabled && service.Calls == 0, "Startup Apply begins disabled and cannot submit unchanged choices");
        Render(window, Path.Combine(output, "startup-dialog.png"));
        afterUnlock.IsChecked = true;
        Check(startupApply.IsEnabled, "changing a Startup option enables Apply");
        afterUnlock.IsChecked = false;
        Check(!startupApply.IsEnabled, "reverting a Startup option disables Apply");
        afterUnlock.IsChecked = true;
        var apply = window.ApplyAsync(false); Pump();
        Check(service.Requested == new StartupChoices(true, false, true), "checking unlock sends its own choice without checking automatic sign-in startup");
        Check(window.IsApplying && window.IsVisible && !Field<Button>(window, "ok").IsEnabled && !login.IsEnabled && !afterUnlock.IsEnabled,
            "Apply keeps the dialog visible and disables duplicate changes during installation");
        window.Close(); Check(window.IsVisible, "the window cannot close while installation is in progress");
        service.Progress.Report(new(65, "Ändrar automatisk start…")); Pump();
        Check(Field<ProgressBar>(window, "progress").Visibility == Visibility.Visible && Field<ProgressBar>(window, "progress").Value == 65,
            "installation progress is shown inside the dialog");
        Render(window, Path.Combine(output, "startup-progress.png"));
        service.State = new(true, false, true); service.Pending.SetResult(service.State);
        while (!apply.IsCompleted) Pump(); apply.GetAwaiter().GetResult();
        Check(window.IsVisible && !window.IsApplying && !startupApply.IsEnabled && afterUnlock.IsEnabled && afterUnlock.IsChecked == true,
            "Verkställ leaves the completed dialog open and shows the verified unlock choice");
        afterUnlock.IsChecked = false;
        var failed = window.ApplyAsync(true); Pump();
        service.Pending.SetException(new IOException("Windows kunde inte slutföra ändringen. Försök igen."));
        while (!failed.IsCompleted) Pump(); failed.GetAwaiter().GetResult();
        Check(window.IsVisible && !window.IsApplying && startupApply.IsEnabled && Field<TextBlock>(window, "status").Foreground == SoftKeyPopupDesign.ErrorText,
            "a failed OK operation leaves the dialog open with a visible error");
        Render(window, Path.Combine(output, "startup-error.png"));
        bool closed = false; window.Closed += (_, _) => closed = true;
        var ok = window.ApplyAsync(true); Pump();
        Check(!closed, "OK does not close before Windows has completed the change");
        service.State = new(true, false); service.Pending.SetResult(service.State);
        while (!ok.IsCompleted) Pump(); ok.GetAwaiter().GetResult();
        Check(closed, "OK closes after successful application and verification");
        var cancelled = new Service(); var cancelWindow = new StartupSettingsWindow(cancelled);
        cancelWindow.ApplyAsync(true).GetAwaiter().GetResult();
        Check(cancelled.Calls == 0, "OK without an edited Startup setting makes no startup changes");

        var cornerSaved = new EdgeLaunchConfiguration(false, EdgeLaunchSettings.Default);
        bool allowCornerSave = true;
        var cornerService = new Service { State = new(true, true, true) };
        int previews = 0;
        var cornerWindow = new StartupSettingsWindow(
            cornerService,
            () => cornerSaved,
            desired => { if (!allowCornerSave) return false; cornerSaved = desired; return true; },
            previewEdgeSound: () => previews++)
        { WindowStartupLocation = WindowStartupLocation.Manual, Left = -10000, Top = -10000 };
        cornerWindow.Show(); Pump();
        var cornerToggle = Field<SoftKeyCheckBox>(cornerWindow, "cornerLaunch");
        var cornerApply = Field<Button>(cornerWindow, "apply");
        var cornerTabs = Field<TabControl>(cornerWindow, "tabs");
        var cornerPage = Field<EdgeLaunchSettingsPage>(cornerWindow, "edgeSettings");
        var edgeTabItem = (TabItem)cornerTabs.Items[1];
        Check(cornerTabs.IsVisible && cornerTabs.SelectedIndex == 0 && !edgeTabItem.IsEnabled
            && Descendants<SoftKeyCheckBox>(cornerPage).Count() == 2
            && Descendants<TextBlock>(cornerWindow).Any(t => t.Text == "Reservstart med mus")
            && !Descendants<TextBlock>(cornerWindow).Any(t => t.Text.Contains("HeadMouse", StringComparison.Ordinal)),
            "Kantstart has no duplicate toggle, Startup uses Reservstart med mus, and stays disabled until activated on Startval");
        cornerToggle.IsChecked = true;
        Check(cornerTabs.IsVisible && cornerTabs.SelectedIndex == 0 && edgeTabItem.IsEnabled && cornerApply.IsEnabled
            && Field<TextBlock>(cornerWindow, "activeCountText").Text == "4 av 4 aktiva",
            "toggling corner launch on Startval enables the Kantstart tab and updates the 4-option count badge");
        double startWidth = cornerWindow.ActualWidth;
        Render(cornerWindow, Path.Combine(output, "startup-corner-active.png"));
        cornerTabs.SelectedIndex = 1;
        Pump(200);
        var size = Field<Slider>(cornerPage, "areaSize");
        var choices = Field<Dictionary<EdgeLaunchPosition, RadioButton>>(cornerPage, "positions");
        var sound = Field<SoftKeyCheckBox>(cornerPage, "sound");
        var listen = Field<Button>(cornerPage, "listen");
        Check(!cornerPage.Settings.PlayStartupSound && sound.IsChecked == false && listen.IsEnabled
            && AutomationProperties.GetName(listen) == "Provlyssna"
            && listen.TranslatePoint(default, sound).Y >= 0
            && listen.TranslatePoint(default, sound).X + listen.ActualWidth <= sound.ActualWidth - 60
            && listen.TranslatePoint(default, sound).Y + listen.ActualHeight <= sound.ActualHeight
            && listen.ActualHeight >= 36 && listen.ActualWidth >= 140
            && !Descendants<Button>(cornerPage).Any(b => b.Content is string s && s.EndsWith(" %")),
            "sound defaults off with independent preview beside the switch and no duplicate size presets");
        listen.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(previews == 1 && !sound.IsChecked.Value && !cornerSaved.Enabled
            && Field<EdgeLaunchFlyout>(cornerPage, "preview") == null,
            "preview plays once while disabled without starting a countdown or saving");
        var simulatorCanvas = Field<Canvas>(cornerPage, "simulator");
        Check(choices.Values.All(chip => chip.ActualHeight is >= 32 and <= 40)
            && !Descendants<TextBlock>(simulatorCanvas).Any()
            && !Descendants<TextBlock>(cornerPage).Any(t => t.Text.Contains("HeadMouse", StringComparison.Ordinal)),
            "the eight position buttons retain their height, the monitor screen contains no text, and the HeadMouse note under size is removed");
        var time = Field<Slider>(cornerPage, "holdTime");
        var sizeRail = (DockPanel)size.Parent;
        var timeRail = (DockPanel)time.Parent;
        bool HasRoom(Slider slider)
        {
            var rail = (DockPanel)slider.Parent;
            var buttons = rail.Children.OfType<Button>().ToArray();
            double left = slider.TranslatePoint(default, rail).X;
            return buttons.Length == 2 && buttons.All(b => Math.Abs(b.ActualWidth - 36) <= 1 && Math.Abs(b.ActualHeight - 36) <= 1)
                && Math.Abs(left - 50) <= 1 && Math.Abs(rail.ActualWidth - left - slider.ActualWidth - 50) <= 1;
        }
        var offset = timeRail.TranslatePoint(default, sizeRail);
        Check(Math.Abs(cornerWindow.ActualWidth - startWidth) <= 1 && Math.Abs(cornerTabs.ActualWidth - 528) <= 1,
            "Startup keeps the same 560-unit panel and 16-unit insets across both tabs");
        Check(HasRoom(size) && HasRoom(time) && size.ActualWidth >= 135 && time.ActualWidth >= 135
            && Math.Abs(offset.X) <= 1 && offset.Y >= sizeRail.ActualHeight + 16,
            "edge sliders align in separate rows with 36-unit buttons and 14-unit margins");
        var diagram = Field<EdgePlacementDiagram>(cornerPage, "diagram");
        var hitZones = Field<Dictionary<EdgeLaunchPosition, Border>>(cornerPage, "screenHitZones");
        Check(choices.Count == 8 && hitZones.Count == 8 && diagram.IsHitTestVisible == false
            && diagram.Screen.Right < diagram.Lens.X - diagram.Radius
            && diagram.Lens.X + diagram.Radius <= diagram.ActualWidth,
            "the separate magnifier stays beside the monitor and never intercepts placement clicks");
        var stable = choices.Values.Select(button => button.TranslatePoint(default, cornerPage)).ToArray();
        foreach (var placement in choices.Keys)
        {
            choices[placement].IsChecked = true;
            foreach (int percent in new[] { 1, 6, 20 })
            {
                size.Value = percent;
                var screen = diagram.Screen;
                var zone = diagram.Zone;
                var hit = hitZones[placement];
                Check(Rect.Inflate(diagram.Frame, -3.5, -3.5).Contains(zone),
                    $"the marker clears the bezel in both views at {placement}, {percent}%");
                Check(zone.Width > 0 && zone.Height > 0 && zone.Left >= screen.Left - 0.01
                    && zone.Top >= screen.Top - 0.01 && zone.Right <= screen.Right + 0.01
                    && zone.Bottom <= screen.Bottom + 0.01
                    && new Rect(Canvas.GetLeft(hit), Canvas.GetTop(hit), hit.Width, hit.Height).Contains(
                        zone.Left + zone.Width / 2 - screen.Left, zone.Top + zone.Height / 2 - screen.Top),
                    $"activation zone stays in the corresponding screen region at {placement}, {percent}%");
            }
        }
        choices[EdgeLaunchPosition.TopRight].IsChecked = true;
        size.Value = 6;
        Pump(200);
        Check(choices.Values.Select(button => button.TranslatePoint(default, cornerPage)).SequenceEqual(stable),
            "changing the magnified position and size leaves all click targets in place");
        cornerPage.Width = 320;
        Pump();
        offset = timeRail.TranslatePoint(default, sizeRail);
        Check(HasRoom(size) && HasRoom(time) && Math.Abs(offset.X) <= 1 && offset.Y >= sizeRail.ActualHeight + 10,
            "narrow Startup layouts stack the edge sliders without shrinking their buttons");
        Check(listen.ActualWidth <= cornerPage.ActualWidth && listen.TranslatePoint(default, sound).Y >= sound.ActualHeight + 10,
            "the sound targets stay separated on a narrow page");
        Render(cornerWindow, Path.Combine(output, "startup-edge-narrow.png"));
        cornerPage.ClearValue(FrameworkElement.WidthProperty);
        Pump();
        Render(cornerWindow, Path.Combine(output, "startup-edge-topright.png"));
        size.Value = 1;
        Render(cornerWindow, Path.Combine(output, "startup-edge-minimum.png"));
        size.Value = 6;
        choices[EdgeLaunchPosition.Bottom].IsChecked = true;
        size.Value = 12;
        Pump(200);
        var shown = Field<TextBlock>(cornerPage, "previewSize");
        Check(cornerPage.IsVisible && AutomationProperties.GetName(simulatorCanvas).StartsWith("Nederkant", StringComparison.Ordinal)
            && shown.Text.Contains(" × ") && size.Value == 12
            && cornerPage.Settings == new EdgeLaunchSettings(EdgeLaunchPosition.Bottom, 12),
            "placement chips and the activation area slider update the corner-launch preview while the draft is open");
        var tolerance = Field<SoftKeyCheckBox>(cornerPage, "tolerance");
        var play = Field<Button>(cornerPage, "play");
        Check(time.Minimum == 1000 && time.Maximum == 4000 && time.TickFrequency == 250
            && time.Value == 2000 && tolerance.IsChecked == true,
            "Kantstart keeps the two second default and offers quarter-second steps and movement tolerance");
        time.Value = 1250;
        tolerance.IsChecked = false;
        sound.IsChecked = true;
        Check(AutomationProperties.GetName(play) == "Visa nedräkning", "the countdown has a distinct preview action");
        play.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var demo = Field<EdgeLaunchFlyout>(cornerPage, "preview");
        Check(demo is { IsVisible: true } && demo.Owner == cornerWindow && cornerWindow.IsVisible
            && Field<TextBlock>(demo, "remaining").Text == "1,25 s" && !cornerSaved.Enabled && cornerService.Calls == 0,
            "Play uses the unsaved duration on the real screen without applying settings or starting the keyboard");
        play.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(!demo.IsVisible && Field<EdgeLaunchFlyout>(cornerPage, "preview") == null,
            "Stop closes only the test display");
        play.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Pump(1450);
        Check(Field<EdgeLaunchFlyout>(cornerPage, "preview") == null && cornerWindow.IsVisible
            && cornerService.Calls == 0 && !cornerSaved.Enabled && previews == 1, "the countdown stays silent with sound enabled");
        Render(cornerWindow, Path.Combine(output, "startup-edge-preview.png"));
        cornerWindow.ApplyAsync(false).GetAwaiter().GetResult();
        var desiredEdge = new EdgeLaunchSettings(EdgeLaunchPosition.Bottom, 12) { HoldMilliseconds = 1250, MovementTolerance = false, PlayStartupSound = true };
        Check(cornerSaved == new EdgeLaunchConfiguration(true, desiredEdge)
            && cornerService.Calls == 0 && !cornerApply.IsEnabled,
            "saving only edge settings applies the exact preview directly without invoking the elevated StartupClient");
        play.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        sound.IsChecked = false;
        Check(cornerApply.IsEnabled && cornerSaved.Settings.PlayStartupSound, "sound alone enables Apply without modifying the saved choice");
        sound.IsChecked = true;
        listen.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(previews == 2 && !cornerApply.IsEnabled && cornerPage.Settings == desiredEdge,
            "preview while enabled leaves the saved settings and Apply state untouched");
        play.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        time.Value = 4000;
        Check(cornerApply.IsEnabled && cornerSaved.Settings == desiredEdge && Field<EdgeLaunchFlyout>(cornerPage, "preview") == null,
            "editing the delay stops playback and keeps saved settings intact");
        time.Value = 1250;
        tolerance.IsChecked = true;
        Check(cornerApply.IsEnabled, "tolerance alone enables Apply");
        tolerance.IsChecked = false;
        Check(!cornerApply.IsEnabled, "the saved delay and tolerance load without pending changes");
        play.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        cornerTabs.SelectedIndex = 0;
        Check(Field<EdgeLaunchFlyout>(cornerPage, "preview") == null && !cornerApply.IsEnabled,
            "leaving Kantstart closes the preview without creating a pending edit");
        cornerTabs.SelectedIndex = 1;
        size.Value = 14;
        Check(cornerApply.IsEnabled && cornerSaved.Settings.SizePercent == 12,
            "editing only the size keeps the live activation area unchanged until Apply");
        size.Value = 12;
        Check(!cornerApply.IsEnabled, "reverting the activation area clears the pending change");
        allowCornerSave = false;
        cornerToggle.IsChecked = false;
        Check(cornerTabs.SelectedIndex == 0 && !edgeTabItem.IsEnabled
            && Field<TextBlock>(cornerWindow, "activeCountText").Text == "3 av 4 aktiva",
            "turning off edge launch on Startval returns to Startval and disables the Kantstart tab");
        cornerWindow.ApplyAsync(true).GetAwaiter().GetResult();
        Check(cornerWindow.IsVisible && cornerApply.IsEnabled
            && Field<TextBlock>(cornerWindow, "status").Foreground == SoftKeyPopupDesign.ErrorText,
            "a failed corner launch change keeps Startup open with a visible error");
        cornerWindow.Close();

        var flyout = new EdgeLaunchFlyout();
        try
        {
            var work = new Native.RECT { Left = -10000, Top = -10000, Right = -8080, Bottom = -8920 };
            var settings = new EdgeLaunchSettings(EdgeLaunchPosition.Right, 12);
            Check(flyout.Position(work, settings), "position a countdown next to a vertical edge");
            flyout.UpdateCountdown(1200);
            flyout.Show();
            Pump();
            Check(Field<TextBlock>(flyout, "remaining").Text == "0,8 s" && Field<TextBlock>(flyout, "label").Text == "Starta SoftKey",
                "a numeric countdown stays visible next to the progress bar");
            Render(flyout, Path.Combine(output, "edge-launch-flyout.png"));
            flyout.ShowStarting();
            Pump(EdgeLaunchFlyout.TransitionMs + 110);
            Render(flyout, Path.Combine(output, "edge-launch-starting.png"));
            flyout.ShowRetry(1, false);
            Render(Field<EdgeStartupCard>(flyout, "surface"), Path.Combine(output, "edge-launch-retry.png"));
            var compact = new SoftKeyStartupSplashWindow(91, fromEdge: true);
            try
            {
                ShowOffscreen(compact);
                compact.SetProgress(45, "Steg 2", "");
                compact.SetStepState(1, StartupStepState.Running);
                var edgeCard = Field<EdgeStartupCard>(compact, "edgeCard");
                Check(edgeCard.Progress.Value == .45 && Descendants<TextBlock>(compact).Any(t => t.Text == "Steg 2 av 4"),
                    "the centered edge card displays real startup progress");
                Render(compact, Path.Combine(output, "edge-launch-loading.png"));
                compact.ShowLagBackup("Kantstart", 2);
                Pump();
                Check(Field<Button>(compact, "openNowButton").IsVisible && edgeCard.Heading.Text == "Reservplanen är aktiv",
                    "the compact card retains the automatic slow-step backup and dwell button");
                Render(compact, Path.Combine(output, "edge-launch-lag.png"));
                compact.HideLagBackup();
                using var stop = new CancellationTokenSource();
                var retry = compact.PrepareKeyboardFallbackAsync(stop.Token);
                Check(edgeCard.Heading.Text == "SoftKey försöker igen…" && !retry.IsCompleted,
                    "an initialization failure shows an automatic restart before rebuilding the keyboard");
                stop.Cancel();
                Pump();
                Check(retry.IsCompletedSuccessfully, "session cancellation interrupts the fallback delay");
                compact.SetProgress(100, "", "", ready: true);
                Check(edgeCard.Progress.Value == 1 && edgeCard.Heading.Text == "SoftKey är redo",
                    "the compact splash finishes at 100 percent");
            }
            finally { compact.AllowCloseAndClose(); }
            flyout.ResetStatus();
            flyout.Hide();
            Check(flyout.Position(work, new EdgeLaunchSettings(EdgeLaunchPosition.TopRight, 1)),
                "the smallest corner supports the same countdown");
            flyout.UpdateCountdown(1200, paused: true);
            flyout.Show();
            Pump();
            var card = Field<Viewbox>(flyout, "card");
            Check(card.ActualWidth >= 223 && card.ActualHeight >= 61 && Field<TextBlock>(flyout, "label").Text == "Pausad",
                "a small corner never shrinks the paused countdown on a normal display");
            Render(flyout, Path.Combine(output, "edge-launch-flyout-small.png"));
        }
        finally { flyout.Close(); }
        CornerLaunchGesture();
        EdgeLaunchGeometry();
        ProfileBackupRoundTrip();
    }

    static void SpecificSuggestionSetting(string output)
    {
        string folder = Path.Combine(Path.GetTempPath(), "SoftKey-specific-toggle-" + Guid.NewGuid().ToString("N"));
        var storage = new JsonFileStorage(folder);
        storage.Save("settings.json", new { DwellMs = 5000 }); // Older settings have no specific-suggestions property.
        storage.Save("words.json", new Dictionary<string, int> { ["hej"] = 1 });
        var saved = new SavedTextStore(storage);
        Check(saved.Save(Guid.NewGuid(), "Privat e-post", SavedTextKind.Email, Encoding.Unicode.GetBytes("prov@example.invalid")),
            "the isolated test has an encrypted saved email");
        string suggestionsFile = Path.Combine(folder, "saved-text.json");
        byte[] before = File.ReadAllBytes(suggestionsFile);
        var keyboard = new KeyboardWindow(storage);
        keyboard.Loaded += (_, _) =>
        {
            Field<DispatcherTimer>(keyboard, "desktopTypingTimer").Stop();
            Field<DispatcherTimer>(keyboard, "dwellTimer").Stop();
        };
        bool allowSave = false;
        var dialog = new TabbedWordListWindow(() => new[] { "hej" }, _ => null, _ => null, (_, _) => null,
            saved, hasTarget: false, passwordTarget: false, _ => Task.FromResult<string>(null),
            Field<Settings>(keyboard, "cfg").SpecificSuggestionsEnabled,
            enabled => allowSave && (bool)Call(keyboard, "SaveSpecificSuggestionsEnabled", enabled));
        try
        {
            ShowOffscreen(keyboard);
            var email = new DesktopWordField((IntPtr)1, (IntPtr)2, "email", DesktopInputKind.Email);
            var password = new DesktopWordField((IntPtr)1, (IntPtr)3, "password", DesktopInputKind.Password);
            var buttons = Field<Button[]>(keyboard, "sugg");
            var choosePassword = Field<Button>(keyboard, "passwordSuggestionAction");
            var phoneKey = Field<Button>(keyboard, "phoneNumberKey");
            var pageDown = Field<Dictionary<KeyDef, Button>>(keyboard, "btn")[KeyboardLayout.NavigationKeys[^1]];
            Check(phoneKey.Template == pageDown.Template && phoneKey.Margin == pageDown.Margin
                && phoneKey.Padding == pageDown.Padding && phoneKey.Background == pageDown.Background,
                "the phone key shares Page Down's raised template, spacing and surface");
            Call(keyboard, "SetFocusedSuggestionField", email, "p");
            Check(Equals(buttons[0].DataContext, "prov@example.invalid"), "an existing profile keeps specific suggestions enabled by default");
            ShowOffscreen(dialog);
            var tabs = Field<TabControl>(dialog, "tabs");
            var ordinaryTab = (TabItem)tabs.Items[0];
            var specificTab = (TabItem)tabs.Items[1];
            Border SelectionMark(TabItem tab) => (Border)tab.Template.FindName("SelectionMark", tab);
            Check(Math.Abs(ordinaryTab.ActualWidth - specificTab.ActualWidth) <= 1
                && SelectionMark(ordinaryTab) is { IsVisible: true } && SelectionMark(specificTab) is { IsVisible: false },
                "the word-list tabs have equal targets and mark only the selected tab");
            Render(dialog, Path.Combine(output, "tabbed-word-list.png"));
            var page = Field<SavedSuggestionsPage>(dialog, "specific");
            var toggle = Field<SoftKeyCheckBox>(page, "enableSuggestions");
            var reveal = Field<Border>(page, "listReveal");
            Check(!toggle.IsVisible, "the ordinary word-list tab has no specific-suggestions controls");
            double ordinaryHeight = dialog.ActualHeight, tabWidth = dialog.ActualWidth;
            var tabHeights = new List<double>();
            void RecordTabHeight(object sender, SizeChangedEventArgs args) => tabHeights.Add(args.NewSize.Height);
            dialog.SizeChanged += RecordTabHeight;
            tabs.SelectedIndex = 1;
            FinishTabTransition();
            double specificHeight = dialog.ActualHeight;
            bool HasIntermediateHeight() => tabHeights.Any(height => height > specificHeight + 1 && height < ordinaryHeight - 1);
            Check(specificHeight < ordinaryHeight && dialog.ActualWidth == tabWidth
                && HasIntermediateHeight() == SystemParameters.ClientAreaAnimation,
                "switching to specific suggestions animates the height according to Windows settings and keeps the tab width");
            Check(SelectionMark(ordinaryTab) is { IsVisible: false } && SelectionMark(specificTab) is { IsVisible: true },
                "the word-list selection marker moves with the active tab");
            var position = toggle.PointToScreen(new Point(0, 0));
            Check(toggle.IsVisible && toggle.IsChecked == true && reveal.IsVisible
                && System.Windows.Automation.AutomationProperties.GetName(toggle) == "Aktivera specifika ordförslag", "the specific tab shows the labeled checkbox above the list");
            toggle.IsChecked = false;
            Check(toggle.IsChecked == true && reveal.IsVisible, "a failed save restores the checkbox and leaves the saved suggestions available");

            allowSave = true;
            toggle.IsChecked = false;
            Pump(240);
            Check(toggle.IsChecked == false && reveal.Visibility == Visibility.Collapsed && toggle.PointToScreen(new Point(0, 0)) == position,
                "unchecking collapses the list and keeps the checkbox at the same screen position");
            Render(dialog, Path.Combine(output, "specific-setting-disabled.png"));
            Call(keyboard, "SetFocusedSuggestionField", email, "p");
            Check(buttons.All(button => button.Visibility == Visibility.Collapsed), "disabled specific suggestions do not offer saved emails");
            Call(keyboard, "SetFocusedSuggestionField", password, null);
            Check(choosePassword.Visibility == Visibility.Collapsed, "disabled specific suggestions hide the password picker action");
            var ordinary = new DesktopWordField((IntPtr)1, (IntPtr)4, "ordinary");
            Call(keyboard, "SetFocusedSuggestionField", ordinary, null);
            typeof(KeyboardWindow).GetField("wordTarget", Fields).SetValue(keyboard, (ordinary.Active, ordinary.Focus));
            Call(keyboard, "Track", KeyboardLayout.Rows.SelectMany(row => row).First(key => key.Label == "h"), true, "h");
            Check(Equals(buttons[0].DataContext, "hej"), "ordinary word suggestions are still available when specific suggestions are off");
            Check(!storage.Load("settings.json", new Settings()).SpecificSuggestionsEnabled
                && before.SequenceEqual(File.ReadAllBytes(suggestionsFile)), "the disabled preference is saved without changing the encrypted entries");

            toggle.IsChecked = true;
            toggle.IsChecked = false;
            toggle.IsChecked = true;
            Pump(240);
            Call(keyboard, "SetFocusedSuggestionField", email, "p");
            Check(reveal.IsVisible && reveal.IsEnabled && reveal.ActualHeight > 0 && Equals(buttons[0].DataContext, "prov@example.invalid")
                && storage.Load("settings.json", new Settings()).SpecificSuggestionsEnabled, "re-enabling after rapid toggles restores the list, suggestions and saved preference");
            Render(dialog, Path.Combine(output, "specific-setting-enabled.png"));

            var handle = new WindowInteropHelper(dialog).Handle;
            Native.GetWindowRect(handle, out var compactBounds);
            Check(WindowPositioning.TryWorkArea(compactBounds, out var workArea)
                && Native.MoveWithoutActivation(handle, compactBounds.Left, workArea.Bottom - (compactBounds.Bottom - compactBounds.Top)),
                "the compact word-list tab can be moved to the bottom of its work area");
            tabHeights.Clear();
            tabs.SelectedIndex = 0;
            FinishTabTransition();
            Check(dialog.ActualHeight == ordinaryHeight && HasIntermediateHeight() == SystemParameters.ClientAreaAnimation
                && Native.GetWindowRect(handle, out var expandedBounds) && expandedBounds.Bottom <= workArea.Bottom,
                "returning to ordinary words animates back to the original height and stays on screen");
            tabs.SelectedIndex = 1;
            Pump(35);
            tabs.SelectedIndex = 0;
            FinishTabTransition();
            Check(!toggle.IsVisible && dialog.WordsPage.IsVisible && dialog.ActualHeight == ordinaryHeight,
                "a quick reversal settles at the height of the selected word-list tab");
            dialog.SizeChanged -= RecordTabHeight;

            Call(keyboard, "SetFocusedSuggestionField", ordinary, null);
            keyboard.UpdateLayout();
            Check(phoneKey.IsVisible && Math.Abs(phoneKey.ActualHeight - pageDown.ActualHeight) <= 1
                && Math.Abs(phoneKey.ActualWidth - pageDown.ActualWidth) <= 1,
                "the rendered phone key is the same size as Page Down within layout rounding");
            var card = (System.Windows.Shapes.Path)((Viewbox)phoneKey.Content).Child;
            Check(card.Fill == null && card.Stroke == SoftKeyKeyDesign.SlateAccentText
                && card.StrokeLineJoin == PenLineJoin.Round && !card.IsHitTestVisible
                && AutomationProperties.GetName(phoneKey) == PhoneNumberWindow.ChooseLabel,
                "the saved-number key uses a slate contact card and keeps its accessible action label");
            Check(CardFits(), "the phone contact card is centered on the normal-sized key");
            Render(keyboard, Path.Combine(output, "phone-key-shadow.png"));

            keyboard.Width = keyboard.MinWidth;
            keyboard.Height = keyboard.MinHeight;
            Pump();
            keyboard.UpdateLayout();
            Check(phoneKey.IsVisible && CardFits(), "the phone contact card fits at the keyboard's minimum size");
            Render(keyboard, Path.Combine(output, "phone-key-small.png"));

            bool CardFits()
            {
                var outline = card.RenderedGeometry.GetRenderBounds(new Pen(card.Stroke, card.StrokeThickness));
                var ink = card.TransformToAncestor(phoneKey).TransformBounds(outline);
                var key = new Rect(phoneKey.RenderSize);
                key.Inflate(-2, -2);
                return ink.Width >= 8 && key.Contains(ink)
                    && Math.Abs(ink.Left + ink.Width / 2 - phoneKey.ActualWidth / 2) <= 1.5
                    && Math.Abs(ink.Top + ink.Height / 2 - phoneKey.ActualHeight / 2) <= 1.5;
            }
        }
        finally
        {
            dialog.Close();
            keyboard.EnablePreviewClose();
            keyboard.Close();
            Directory.Delete(folder, true);
        }
    }

    static void PhoneNumberDialog(string output)
    {
        IEnumerable<T> VisualDescendants<T>(DependencyObject root) where T : DependencyObject
        {
            if (root is T match) yield return match;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
                foreach (var child in VisualDescendants<T>(VisualTreeHelper.GetChild(root, i))) yield return child;
        }

        var mobile = new SavedPhoneNumber(new(Guid.NewGuid(), "Privat mobil", SavedTextKind.Phone, new byte[] { 1 }), "+46 70-123 45 67");
        var office = new SavedPhoneNumber(new(Guid.NewGuid(), "Jobb", SavedTextKind.Phone, new byte[] { 1 }), "08-555 10 10");
        var extra = new[]
        {
            mobile, office,
            new SavedPhoneNumber(new(Guid.NewGuid(), "Mamma", SavedTextKind.Phone, new byte[] { 1 }), "070-987 65 43"),
            new SavedPhoneNumber(new(Guid.NewGuid(), "Vårdcentralen", SavedTextKind.Phone, new byte[] { 1 }), "08-123 45 00"),
            new SavedPhoneNumber(new(Guid.NewGuid(), "Hemtjänst jour", SavedTextKind.Phone, new byte[] { 1 }), "070-555 12 34")
        };
        SavedPhoneNumber selected = null;
        var dialog = new PhoneNumberWindow(extra, number => { selected = number; return Task.FromResult<string>(null); });
        try
        {
            ShowOffscreen(dialog);
            var search = Field<TextBox>(dialog, "search");
            var rows = Field<StackPanel>(dialog, "rows");
            var chrome = Field<SavedSuggestionPickerChrome>(dialog, "chrome");
            var rangeText = Field<TextBlock>(chrome, "rangeText");
            var scrollUp = Field<Button>(chrome, "scrollUp");
            var scrollDown = Field<Button>(chrome, "scrollDown");
            var badgeText = Field<TextBlock>(chrome, "countText");
            Check(badgeText.Text == "5 st" && Field<StackPanel>(chrome, "pager").IsVisible
                && rangeText.Text == "Visar 1\u20134 av 5" && !scrollUp.IsEnabled && scrollDown.IsEnabled,
                "telephone picker shows total badge and HeadMouse pagination controls when more than four entries exist");
            Render(dialog, Path.Combine(output, "phone-number-dialog.png"));
            scrollDown.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump(40);
            Check(scrollUp.IsEnabled && rangeText.Text.EndsWith("av 5", StringComparison.Ordinal),
                "the HeadMouse down button scrolls the telephone list and enables scrolling back up");

            search.Text = "MOBIL";
            dialog.UpdateLayout();
            var clearButton = VisualDescendants<Button>(dialog).Single(b => AutomationProperties.GetName(b) == "Rensa sökning");
            Check(rows.Children.OfType<Button>().Count() == 1 && clearButton.IsVisible
                && clearButton.Template == SoftKeyButtonDesign.CrossTemplate && clearButton.ActualWidth == 40
                && !Field<StackPanel>(chrome, "pager").IsVisible,
                "telephone suggestions are searchable by name regardless of case, reveal the clear button and hide pagination when all matches fit");
            clearButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(search.Text.Length == 0 && rows.Children.OfType<Button>().Count() == 5 && !clearButton.IsVisible,
                "clicking the search clear button resets the query and restores the full list");
            search.Text = "(08) 5551010";
            Check(System.Windows.Automation.AutomationProperties.GetName(rows.Children.OfType<Button>().Single()) == "Jobb, 08-555 10 10",
                "search compares telephone digits independent of spaces and punctuation");
            search.Text = "9999";
            Check(!rows.Children.OfType<Button>().Any() && Field<TextBlock>(dialog, "status").IsVisible,
                "a nonmatching search shows a clear empty state");
            search.Text = "701234567";
            rows.Children.OfType<Button>().Single().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(selected == mobile && !dialog.IsVisible, "choosing a phone result returns the exact original number and closes the dialog");
        }
        finally { if (dialog.IsVisible) dialog.Close(); }

        Guid? selectedPassword = null;
        var passwordDialog = new PasswordSuggestionWindow(id => { selectedPassword = id; return Task.FromResult<string>(null); });
        try
        {
            ShowOffscreen(passwordDialog);
            Check(!passwordDialog.IsUnlocked && !passwordDialog.CanType
                && Field<Border>(passwordDialog, "loadingCard").IsVisible
                && !Field<StackPanel>(passwordDialog, "unlockedPanel").IsVisible,
                "password picker shows a dedicated Windows Hello loading card before unlock");
            Render(passwordDialog, Path.Combine(output, "password-dialog-loading.png"));

            var entries = new (Guid Id, string Name)[]
            {
                (Guid.NewGuid(), "BankID / Handelsbanken"),
                (Guid.NewGuid(), "Google-konto"),
                (Guid.NewGuid(), "Microsoft-konto"),
                (Guid.NewGuid(), "Vårdguiden 1177"),
                (Guid.NewGuid(), "PostNord"),
                (Guid.NewGuid(), "Skatteverket")
            };
            passwordDialog.ShowEntries(entries);
            Pump(40);
            var pwSearch = Field<TextBox>(passwordDialog, "search");
            var pwRows = Field<StackPanel>(passwordDialog, "rows");
            var pwChrome = Field<SavedSuggestionPickerChrome>(passwordDialog, "chrome");
            Check(passwordDialog.IsUnlocked && passwordDialog.CanType
                && Field<TextBlock>(pwChrome, "countText").Text == "6 st"
                && Field<StackPanel>(pwChrome, "pager").IsVisible
                && Field<TextBlock>(pwChrome, "rangeText").Text == "Visar 1\u20134 av 6"
                && pwRows.Children.OfType<Button>().Select(AutomationProperties.GetName).First() == "BankID / Handelsbanken"
                && VisualDescendants<Button>(passwordDialog).Any(b => b.Content as string == "Stäng"),
                "unlocked password picker shows count badge, HeadMouse pagination, accessible entry names and neutral Stäng footer button");
            Render(passwordDialog, Path.Combine(output, "password-dialog-unlocked.png"));

            pwSearch.Text = "google";
            var filtered = pwRows.Children.OfType<Button>().ToArray();
            Check(filtered.Length == 1 && AutomationProperties.GetName(filtered[0]) == "Google-konto",
                "password picker filters saved password names case-insensitively");
            filtered[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(selectedPassword == entries[1].Id && !passwordDialog.IsVisible,
                "choosing a filtered password entry returns its id and closes the dialog");
        }
        finally { if (passwordDialog.IsVisible) passwordDialog.Close(); }
    }

    static void SecureAttentionLogic()
    {
        var user = new SecureAttentionContext(true, false, false, true, false, true, 3);
        var calls = new List<bool>();
        Check(SecureAttention.Request(user, false, calls.Add) == SecureAttentionResult.Requested && calls.SequenceEqual(new[] { true }),
            "desktop Ctrl+Alt+Delete requests SendSAS in the current user's context");
        calls.Clear();
        Check(SecureAttention.Request(user with { Locked = true }, true, calls.Add) == SecureAttentionResult.Requested && calls.Single(),
            "the restricted locked-desktop keyboard requests SAS as its signed-in user");
        calls.Clear();
        Check(SecureAttention.Request(user with { System = true, SecureDesktop = true, Locked = null }, true, calls.Add) == SecureAttentionResult.Requested && !calls.Single(),
            "the protected SYSTEM sign-in keyboard requests SAS with AsUser false");
        foreach (var scenario in new[] {
            (user with { ActiveDesktop = false }, false, SecureAttentionResult.InactiveDesktop),
            (user with { UIAccess = false }, false, SecureAttentionResult.MissingUIAccess),
            (user with { UacEnabled = false }, false, SecureAttentionResult.UacDisabled),
            (user with { Policy = 0 }, false, SecureAttentionResult.PolicyBlocked),
            (user with { Policy = 1 }, false, SecureAttentionResult.PolicyBlocked),
            (user with { Policy = 99 }, false, SecureAttentionResult.PolicyBlocked),
            (user with { Policy = null }, false, SecureAttentionResult.PolicyBlocked),
            (user with { Locked = null }, false, SecureAttentionResult.WrongSession),
            (user with { Locked = true }, false, SecureAttentionResult.WrongSession),
            (user, true, SecureAttentionResult.WrongSession),
            (user with { System = true }, true, SecureAttentionResult.WrongSession),
            (user with { SecureDesktop = true }, true, SecureAttentionResult.WrongSession) })
        {
            calls.Clear();
            Check(SecureAttention.Request(scenario.Item1, scenario.Item2, calls.Add) == scenario.Item3 && calls.Count == 0,
                "SAS prerequisites reject " + scenario.Item3 + " without calling Windows");
        }
        Check(SecureAttention.CheckSupport(user with { Policy = 2 }) == SecureAttentionResult.Ready
            && SecureAttention.CheckSupport(user with { Policy = null, SecureDesktop = true }) == SecureAttentionResult.Ready,
            "policy checks permit Ease of Access and the Windows secure-desktop default");
        var control = KeyboardLayout.Rows.SelectMany(r => r).First(k => k.Label == "Ctl");
        var alt = KeyboardLayout.Rows.SelectMany(r => r).First(k => k.Label == "Alt");
        var altGr = KeyboardLayout.Rows.SelectMany(r => r).First(k => k.Label == "AltGr");
        var delete = KeyboardLayout.NavigationKeys.Single(k => k.Label == "Del");
        Check(SecureAttention.IsChord(delete, new[] { control, alt })
            && !SecureAttention.IsChord(delete, new[] { control }) && !SecureAttention.IsChord(delete, new[] { control, altGr }),
            "the special chord requires Ctrl plus Alt and does not confuse AltGr or ordinary Ctrl+Delete");
    }

    static void SystemShortcutLogic()
    {
        var keys = KeyboardLayout.Rows.SelectMany(r => r).ToArray();
        var leftWin = keys.First(k => k.Label == "Win" && k.Scan == 0x5B);
        var rightWin = keys.First(k => k.Label == "Win" && k.Scan == 0x5C);
        var leftControl = keys.First(k => k.Label == "Ctl" && !k.Ext);
        var rightControl = keys.First(k => k.Label == "Ctl" && k.Ext);
        var leftShift = keys.First(k => k.Label == "Sft" && k.Scan == 0x2A);
        var rightShift = keys.First(k => k.Label == "Sft" && k.Scan == 0x36);
        var alt = keys.First(k => k.Label == "Alt");
        var altGr = keys.First(k => k.Label == "AltGr");
        var lKey = keys.First(k => k.Scan == 0x26);
        var eKey = keys.First(k => k.Scan == 0x12);
        var dKey = keys.First(k => k.Scan == 0x20);
        var escKey = keys.First(k => k.Scan == 0x01);

        Check(SystemShortcuts.Match(lKey, new[] { leftWin }) == SystemShortcut.LockWorkstation
            && SystemShortcuts.Match(lKey, new[] { rightWin }) == SystemShortcut.LockWorkstation,
            "Win+L matches both left and right Windows keys");
        Check(SystemShortcuts.Match(escKey, new[] { leftControl, leftShift }) == SystemShortcut.TaskManager
            && SystemShortcuts.Match(escKey, new[] { rightControl, rightShift }) == SystemShortcut.TaskManager,
            "Ctrl+Shift+Esc matches both left and right Control and Shift keys");
        Check(SystemShortcuts.Match(lKey, new[] { leftControl, leftWin }) == SystemShortcut.None
            && SystemShortcuts.Match(lKey, new[] { alt, leftWin }) == SystemShortcut.None
            && SystemShortcuts.Match(lKey, new[] { leftShift, leftWin }) == SystemShortcut.None
            && SystemShortcuts.Match(lKey, new[] { altGr, leftWin }) == SystemShortcut.None
            && SystemShortcuts.Match(escKey, new[] { alt, leftControl, leftShift }) == SystemShortcut.None
            && SystemShortcuts.Match(escKey, new[] { leftWin, leftControl, leftShift }) == SystemShortcut.None,
            "extra modifiers do not trigger Win+L or Ctrl+Shift+Esc system shortcuts");
        Check(SystemShortcuts.Match(lKey, Array.Empty<KeyDef>()) == SystemShortcut.None
            && SystemShortcuts.Match(escKey, Array.Empty<KeyDef>()) == SystemShortcut.None
            && SystemShortcuts.Match(escKey, new[] { leftControl }) == SystemShortcut.None
            && SystemShortcuts.Match(eKey, new[] { leftWin }) == SystemShortcut.None
            && SystemShortcuts.Match(dKey, new[] { leftWin }) == SystemShortcut.None,
            "ordinary keys and standard Win/Ctrl shortcuts flow through ordinary input");
    }

    static void SystemShortcutInterface()
    {
        string folder = Path.Combine(Path.GetTempPath(), "SoftKey-sys-shortcut-check-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var storage = new JsonFileStorage(folder);
        storage.Save("settings.json", new Settings { AutoClick = false, AlwaysOnTop = false, DragKeyPlacement = DragKeyPlacement.Top });
        var previousGuard = Native.AdditionalInputGuard;
        Native.AdditionalInputGuard = () => false;
        var keys = KeyboardLayout.Rows.SelectMany(r => r).ToArray();
        var leftWin = keys.First(k => k.Label == "Win" && k.Scan == 0x5B);
        var rightWin = keys.First(k => k.Label == "Win" && k.Scan == 0x5C);
        var leftControl = keys.First(k => k.Label == "Ctl" && !k.Ext);
        var leftShift = keys.First(k => k.Label == "Sft" && k.Scan == 0x2A);
        var lKey = keys.First(k => k.Scan == 0x26);
        var eKey = keys.First(k => k.Scan == 0x12);
        var escKey = keys.First(k => k.Scan == 0x01);
        try
        {
            var window = new KeyboardWindow(storage, false,
                new Settings { AutoClick = false, AlwaysOnTop = false, DragKeyPlacement = DragKeyPlacement.Top });
            int lockCalls = 0, taskMgrCalls = 0, ordinaryKeys = 0;
            bool lockResult = true, taskMgrResult = true, releaseAllowed = true;
            var held = Field<HashSet<KeyDef>>(window, "held");
            var locked = Field<HashSet<KeyDef>>(window, "lockedModifiers");
            window.GetType().GetField("lockWorkstation", Fields).SetValue(window, (Func<bool>)(() =>
            {
                Check(held.Count == 0 && locked.Count == 0, "Win+L releases held and locked modifiers before locking the workstation");
                lockCalls++;
                return lockResult;
            }));
            window.GetType().GetField("openTaskManager", Fields).SetValue(window, (Func<bool>)(() =>
            {
                Check(held.Count == 0 && locked.Count == 0, "Ctrl+Shift+Esc releases modifiers before opening Task Manager");
                taskMgrCalls++;
                return taskMgrResult;
            }));
            window.GetType().GetField("modifierInput", Fields).SetValue(window, (Func<KeyDef, bool, bool>)((_, up) => !up || releaseAllowed));
            window.GetType().GetField("keyInput", Fields).SetValue(window, (Func<KeyDef, bool>)(_ => { ordinaryKeys++; return true; }));
            window.SetInputGuard(() => true);
            try
            {
                ShowOffscreen(window);
                var status = Field<TextBlock>(window, "statusText");

                // One-shot Win + L
                Call(window, "Press", leftWin);
                Call(window, "Press", lKey);
                Check(lockCalls == 1 && ordinaryKeys == 0 && held.Count == 0 && status.Text == "Redo",
                    "one-shot Win+L locks the workstation without sending l or disturbing the status row");

                // Locked Win (pressed twice) + L, using right Win key
                Call(window, "Press", rightWin);
                Call(window, "Press", rightWin);
                Check(locked.Contains(rightWin), "pressing Win twice locks the Win modifier");
                Call(window, "Press", lKey);
                Check(lockCalls == 2 && ordinaryKeys == 0 && held.Count == 0 && locked.Count == 0 && status.Text == "Redo",
                    "locked right Win+L unlocks Win and locks the workstation");

                // Ctrl + Shift + Esc
                Call(window, "Press", leftControl);
                Call(window, "Press", leftShift);
                Call(window, "Press", escKey);
                Check(taskMgrCalls == 1 && ordinaryKeys == 0 && held.Count == 0 && status.Text == "Redo",
                    "Ctrl+Shift+Esc launches Task Manager and clears its modifiers");

                // Other Win shortcuts keep flowing through ordinary SendInput
                Call(window, "Press", leftWin);
                Call(window, "Press", eKey);
                Check(ordinaryKeys == 1 && lockCalls == 2 && taskMgrCalls == 1 && held.Count == 0,
                    "ordinary Win+E passes through SendInput while Win+L and Ctrl+Shift+Esc use dedicated handlers");

                // Failure status messages
                lockResult = false;
                Call(window, "Press", leftWin);
                Call(window, "Press", lKey);
                Check(lockCalls == 3 && status.Text == "Windows kunde inte låsa skärmen.",
                    "a failed workstation lock surfaces a clear Swedish status message");

                taskMgrResult = false;
                Call(window, "Press", leftControl);
                Call(window, "Press", leftShift);
                Call(window, "Press", escKey);
                Check(taskMgrCalls == 2 && status.Text == "Windows kunde inte öppna Aktivitetshanteraren.",
                    "a failed Task Manager launch surfaces a clear Swedish status message");
                lockResult = true; taskMgrResult = true;

                // Modifier release rejection blocks execution
                Call(window, "Press", leftWin);
                releaseAllowed = false;
                Call(window, "Press", lKey);
                Check(lockCalls == 3 && held.Count == 1,
                    "Win+L does not invoke workstation lock if releasing held modifiers fails");
                releaseAllowed = true;
                Call(window, "ReleaseHeldModifiers");

                // Inactive desktop blocks execution
                window.SetInputGuard(() => false);
                Call(window, "Press", leftWin);
                Call(window, "Press", lKey);
                Check(lockCalls == 3, "Win+L is suppressed when the desktop is no longer the active input desktop");
                window.SetInputGuard(() => true);
                Call(window, "ReleaseHeldModifiers");
            }
            finally { window.GetType().GetField("closeConfirmed", Fields).SetValue(window, true); window.Close(); }

            // Sign-in / restricted mode must ignore desktop system shortcuts
            var signInWindow = new KeyboardWindow(null, true,
                new Settings { AutoClick = false, AlwaysOnTop = false, DragKeyPlacement = DragKeyPlacement.Top });
            int restrictedLockCalls = 0, restrictedTaskMgrCalls = 0;
            signInWindow.GetType().GetField("lockWorkstation", Fields).SetValue(signInWindow, (Func<bool>)(() => { restrictedLockCalls++; return true; }));
            signInWindow.GetType().GetField("openTaskManager", Fields).SetValue(signInWindow, (Func<bool>)(() => { restrictedTaskMgrCalls++; return true; }));
            signInWindow.GetType().GetField("modifierInput", Fields).SetValue(signInWindow, (Func<KeyDef, bool, bool>)((_, _) => true));
            signInWindow.GetType().GetField("keyInput", Fields).SetValue(signInWindow, (Func<KeyDef, bool>)(_ => true));
            signInWindow.SetInputGuard(() => true);
            try
            {
                ShowOffscreen(signInWindow);
                Call(signInWindow, "Press", leftWin);
                Call(signInWindow, "Press", lKey);
                Call(signInWindow, "Press", leftControl);
                Call(signInWindow, "Press", leftShift);
                Call(signInWindow, "Press", escKey);
                Check(restrictedLockCalls == 0 && restrictedTaskMgrCalls == 0,
                    "Win+L and Ctrl+Shift+Esc are ignored in sign-in mode");
            }
            finally { signInWindow.GetType().GetField("closeConfirmed", Fields).SetValue(signInWindow, true); signInWindow.Close(); }
        }
        finally { Native.AdditionalInputGuard = previousGuard; Directory.Delete(folder, true); }
    }

    static void SecureAttentionInterface(string output)
    {
        string folder = Path.Combine(Path.GetTempPath(), "SoftKey-sas-check-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var storage = new JsonFileStorage(folder);
        storage.Save("settings.json", new Settings { AutoClick = false, AlwaysOnTop = false, DragKeyPlacement = DragKeyPlacement.Top });
        var previousGuard = Native.AdditionalInputGuard;
        Native.AdditionalInputGuard = () => false;
        try
        {
            foreach (bool restricted in new[] { false, true })
            {
                var window = new KeyboardWindow(restricted ? null : storage, restricted,
                    new Settings { AutoClick = false, AlwaysOnTop = false, DragKeyPlacement = DragKeyPlacement.Top });
                int requests = 0, ordinaryKeys = 0;
                bool releaseAllowed = true;
                var held = Field<HashSet<KeyDef>>(window, "held");
                window.GetType().GetField("secureAttentionInput", Fields).SetValue(window, (Func<bool, SecureAttentionResult>)(mode =>
                {
                    Check(mode == restricted && held.Count == 0, "SAS releases owned modifiers before using the correct keyboard context");
                    requests++; return SecureAttentionResult.Requested;
                }));
                window.GetType().GetField("modifierInput", Fields).SetValue(window, (Func<KeyDef, bool, bool>)((_, up) => !up || releaseAllowed));
                window.GetType().GetField("keyInput", Fields).SetValue(window, (Func<KeyDef, bool>)(_ => { ordinaryKeys++; return true; }));
                window.SetInputGuard(() => false);
                try
                {
                    ShowOffscreen(window);
                    Render(window, Path.Combine(output, restricted ? "sas-logon-keyboard.png" : "sas-desktop-keyboard.png"));
                    Check(restricted || (HasDesktopTitleBar(window) && window.WindowStyle == WindowStyle.None
                        && Field<StackPanel>(window, "menuLayer").IsVisible && Field<Button[]>(window, "menuHeaders").All(b => b.IsVisible)),
                        "simplifying sign-in preserves the desktop title bar and all desktop menus");
                    Check(Field<StackPanel>(window, "menuLayer").Children.OfType<Button>().All(b => !Equals(b.Content, "Ctrl + Alt + Del")),
                        "Ctrl+Alt+Delete uses the existing keyboard keys without an extra button in " + (restricted ? "sign-in mode" : "desktop mode"));
                    window.SetInputGuard(() => true);
                    var control = KeyboardLayout.Rows.SelectMany(r => r).First(k => k.Label == "Ctl");
                    var alt = KeyboardLayout.Rows.SelectMany(r => r).First(k => k.Label == "Alt");
                    var delete = KeyboardLayout.NavigationKeys.Single(k => k.Label == "Del");
                    bool StatusRowClear() => restricted
                        ? Field<TextBlock>(window, "statusText") == null
                        : Field<TextBlock>(window, "statusText").Text == "Redo";
                    Call(window, "Press", control); Call(window, "Press", alt);
                    Check(held.Count == 2 && StatusRowClear(),
                        "Ctrl and Alt stay active on their keys without being echoed in the status row");
                    Call(window, "Press", delete);
                    Check(requests == 1 && ordinaryKeys == 0 && held.Count == 0 && StatusRowClear(),
                        "Ctrl+Alt+Delete uses SAS, clears its modifiers and leaves the status row free of key names");
                    Call(window, "Press", delete);
                    Check(ordinaryKeys == 1 && requests == 1, "ordinary Delete remains an ordinary key");
                    window.GetType().GetField("mainWindowActionsLocked", Fields).SetValue(window, true);
                    Call(window, "Press", control); Call(window, "Press", alt); Call(window, "Press", delete);
                    Check(requests == 2 && ordinaryKeys == 1, "Ctrl+Alt+Delete remains available while mouse or word-list settings lock ordinary window actions");
                    window.GetType().GetField("mainWindowActionsLocked", Fields).SetValue(window, false);
                    Call(window, "Press", control); Call(window, "Press", alt); releaseAllowed = false;
                    Call(window, "Press", delete);
                    Check(requests == 2 && ordinaryKeys == 1 && held.Count == 2, "SAS waits when owned modifier release is rejected");
                    releaseAllowed = true; Call(window, "ReleaseHeldModifiers");
                    window.SetInputGuard(() => false);
                    Call(window, "RequestSecureAttention");
                    Check(requests == 2, "an inactive desktop cannot issue a secure attention request");
                    Check(restricted ? Field<JsonFileStorage>(window, "storage") == null : true, "SAS never opens personal storage in sign-in mode");
                }
                finally { window.GetType().GetField("closeConfirmed", Fields).SetValue(window, true); window.Close(); }
            }
        }
        finally { Native.AdditionalInputGuard = previousGuard; Directory.Delete(folder, true); }
    }

    static void SignInShell(string output)
    {
        var previousGuard = Native.AdditionalInputGuard;
        Native.AdditionalInputGuard = () => false;
        var settings = new Settings { AutoClick = true, DwellMs = 5000, AlwaysOnTop = true, DragKeyPlacement = DragKeyPlacement.Top };
        settings.SmallDragKeyIcons = true;
        KeyboardLayoutSettings.Decode(new byte[] { 0, 7, 125 }).Value.ApplyTo(settings);
        var window = new KeyboardWindow(null, true, settings);
        int ready = 0;
        var display = new KeyboardStartupDisplay(window, () => ready++);
        display.Observe(true);
        bool active = true;
        window.SetInputGuard(() => active);
        int injected = 0;
        window.GetType().GetField("mouseActions", Fields).SetValue(window,
            new MouseActionState(_ => { injected++; return true; }, _ => { injected++; return true; },
                _ => { injected++; return true; }, _ => { injected++; return true; }));
        try
        {
            ShowOffscreen(window);
            display.Observe(false);
            Check(ready == 0, "the secure keyboard is not reported ready before it is displayed on the active desktop");
            display.Observe(true);
            display.Observe(true);
            Check(ready == 1, "the secure keyboard confirms its first active render exactly once");
            Check(window.WindowStyle == WindowStyle.None && !window.ShowInTaskbar
                && Field<UIElement>(window, "desktopTitleBar") == null,
                "sign-in has no title bar or taskbar controls");
            CheckTitlelessFrame(window, "sign-in");
            Check(Field<StackPanel>(window, "menuLayer").Visibility == Visibility.Collapsed,
                "the complete sign-in menu is hidden");
            Call(window, "OpenMouseSettings");
            Check(Field<MouseSettingsWindow>(window, "mouseWin") == null, "sign-in cannot open the retired mouse settings dialog");
            Call(window, "OpenKeyboardSettings");
            Check(Field<KeyboardSettingsWindow>(window, "keyboardSettingsWin") == null,
                "sign-in cannot open the personal keyboard settings");
            Call(window, "OpenDragKeySettings");
            var secureToolbar = Field<DragKeyWindow>(window, "dragKeyWin");
            double PreferenceScale() => secureToolbar.Surface.LayoutTransform.Value.M11 / Field<double>(window, "dragKeyScale");
            Check(Field<DragKeySettingsWindow>(window, "dragKeySettingsWin") == null
                && Math.Abs(PreferenceScale() - 0.8) < 0.001,
                $"sign-in applies the compact size ({PreferenceScale():0.000}) and blocks desktop DragKey settings");
            var signInAutoClick = Field<DragKeyButton>(secureToolbar, "autoClick");
            var symbol = (Viewbox)signInAutoClick.Content;
            Size Bounds(FrameworkElement element) => element.TransformToAncestor(window).TransformBounds(new Rect(element.RenderSize)).Size;
            var compactPanel = Bounds(secureToolbar.Surface);
            var compactButton = Bounds(signInAutoClick);
            var compactIcon = Bounds(symbol);
            var previousArea = (KeyboardAreaSize?)Call(window, "CurrentKeyboardArea");
            Call(window, "ApplySignInDragKeySize", false, null);
            Pump();
            static bool Scaled(Size compact, Size normal) => Math.Abs(compact.Width - 0.8 * normal.Width) <= 1
                && Math.Abs(compact.Height - 0.8 * normal.Height) <= 1;
            Check(Math.Abs(PreferenceScale() - 1) < 0.001 && Scaled(compactPanel, Bounds(secureToolbar.Surface))
                && Scaled(compactButton, Bounds(signInAutoClick)) && Scaled(compactIcon, Bounds(symbol)),
                "the sign-in panel, AutoClick hit area, and artwork are all 80 percent of normal on both axes");
            Call(window, "ApplySignInDragKeySize", true, null);
            Pump();
            var currentArea = (KeyboardAreaSize?)Call(window, "CurrentKeyboardArea");
            Check(currentArea is { } fitted && previousArea is { } original && Math.Abs(fitted.Width - original.Width) <= 1
                && Math.Abs(fitted.Height - original.Height) <= 1,
                $"switching the sign-in toolbar size preserves the dimensions of the main keys ({previousArea} to {currentArea})");
            var autoPoint = signInAutoClick.PointToScreen(new Point(signInAutoClick.ActualWidth / 2, signInAutoClick.ActualHeight / 2));
            var autoTarget = secureToolbar.TargetAt(autoPoint);
            Call(window, "PerformDwell", autoTarget);
            Check(autoTarget == DwellTarget.AutoClick && !settings.AutoClick && secureToolbar.TargetAt(autoPoint) == DwellTarget.AutoClick,
                "the compact AutoClick remains a dwell target while paused");
            Call(window, "PerformDwell", autoTarget);
            Check(settings.AutoClick, "the compact AutoClick can resume dwell input");
            var menus = window.GetType().GetMethod("OpenMenu", Fields, null, new[] { typeof(int), typeof(Rect) }, null);
            menus.Invoke(window, new object[] { 3, new Rect() });
            Check(!Field<System.Windows.Controls.Primitives.Popup>(window, "menuPopup").IsOpen,
                "the former mouse menu cannot reopen through an internal action");
            var grip = Field<Border>(window, "signInMoveGrip");
            Point center = grip.PointToScreen(new Point(grip.ActualWidth / 2, grip.ActualHeight / 2));
            Check(grip.IsVisible && (bool)Call(window, "IsSignInMoveAreaAt", center), "the quiet sign-in grip exposes a usable move area");
            Check(Field<Dictionary<KeyDef, Button>>(window, "btn").Keys.ToHashSet().SetEquals(
                KeyboardLayout.Rows.SelectMany(row => row).Concat(KeyboardLayout.NavigationKeys)),
                "the simplified shell retains the shared keyboard layout, including Ctrl, Alt and Delete");
            var keys = Field<Dictionary<KeyDef, Button>>(window, "btn");
            Check(keys.Values.All(key => key.Margin == new Thickness(2, 4, 2, 5)),
                "the sign-in keyboard clamps the legacy spacing and scales both axes with the legend");
            var keyGrid = Field<Grid>(window, "keyboardKeyGrid");
            double baseSize = KeyboardLayout.LegendFontSize(keyGrid.RowDefinitions.Average(row => row.ActualHeight),
                keyGrid.ColumnDefinitions[0].ActualWidth / KeyboardLayout.KeyUnitsPerRow);
            // The main legend leaves space for Shift and AltGr when those corners are populated.
            static double ExpectedScale(Button key)
            {
                if (key.Content is not string) return 1;
                bool shift = key.GetValue(SoftKeyKeyDesign.TopLeftLegendProperty) is string { Length: > 0 };
                bool altGr = key.GetValue(SoftKeyKeyDesign.BottomRightLegendProperty) is string { Length: > 0 };
                if (shift && altGr) return 1.00;
                return shift ? 1.06 : SoftKeyKeyDesign.LegendTextScale;
            }
            Check(!settings.SecondaryKeyLegendsHighContrast && keys.Values.All(key =>
                Math.Abs(key.FontSize - baseSize * 1.25 * ExpectedScale(key)) < 0.01),
                "at 125 percent sign-in scales every key according to its visible secondary legends");
            var letter = keys.Single(pair => pair.Key.Label == "a").Value;
            Check(letter.FontWeight == FontWeights.Bold && letter.Padding.Top == 0 && letter.Padding.Bottom == 0
                && TextElement.GetFontSize(FindKeyContent(letter)) > baseSize * 1.25,
                "sign-in displays larger bold letters with less internal padding");
            var letterBody = (Border)letter.Template.FindName("KeyEdge", letter);
            var originalLayout = KeyboardLayoutSettings.From(settings);
            Call(window, "ChangeKeyboardLayout", originalLayout with { FontSizePercent = 75 });
            Pump();
            Check(letterBody.ActualHeight < letter.ActualHeight && letterBody.ActualWidth == letter.ActualWidth
                && letter.InputHitTest(new Point(0.25, 0.25)) != null,
                "the sign-in keyboard reserves the inset on the available axis and keeps the full click target");
            Call(window, "ChangeKeyboardLayout", originalLayout);
            Pump();
            Native.POINT KeyPoint(string label, bool rightEdge)
            {
                var key = keys.Single(pair => pair.Key.Label == label).Value;
                var p = key.PointToScreen(new Point(rightEdge ? key.ActualWidth - 2 : 2, key.ActualHeight / 2));
                return new Native.POINT { X = (int)p.X, Y = (int)p.Y };
            }
            var a = KeyPoint("a", true);
            var s = KeyPoint("s", false);
            var aControl = DesktopDwellTargets.FindLocal(a, null);
            var sControl = DesktopDwellTargets.FindLocal(s, null);
            var tracker = new DwellTracker();
            tracker.Update(a.X, a.Y, DwellTarget.SoftKeyRepeat, 0, 800, 100, false, aControl);
            Check(Math.Abs(a.X - s.X) <= 100 && !Equals(aControl, sControl)
                && !tracker.Update(s.X, s.Y, DwellTarget.SoftKeyRepeat, 800, 800, 100, false, sControl)
                && tracker.Update(s.X, s.Y, DwellTarget.SoftKeyRepeat, 1600, 800, 100, false, sControl),
                "a new sign-in key needs a full dwell even when the pointer stays within the movement tolerance");
            Render(window, Path.Combine(output, "signin-simple-keyboard.png"));
            IntPtr handle = new WindowInteropHelper(window).Handle, foreground = Native.ForegroundWindow;
            Native.GetWindowRect(handle, out var before);
            var point = new Native.POINT { X = (int)center.X, Y = (int)center.Y };
            Check((bool)Call(window, "BeginSignInWindowDrag", point), "HeadMouse can begin a sign-in move without a Drag button");
            Check((bool)Call(window, "UpdateWindowDrag", new Native.POINT { X = point.X + 30, Y = point.Y - 40 }), "sign-in reuses the existing bounded window movement");
            Native.GetWindowRect(handle, out var after);
            Check(after.Left != before.Left || after.Top != before.Top, "the sign-in keyboard actually moves");
            Check((bool)Call(window, "FinishWindowDrag") && !Field<MouseActionState>(window, "mouseActions").IsDragging
                && injected == 0 && Native.ForegroundWindow == foreground, "the move ends without injecting a click or taking typing focus");
            Call(window, "BeginSignInWindowDrag", point); active = false;
            Check(!(bool)Call(window, "UpdateWindowDrag", point) && !Field<MouseActionState>(window, "mouseActions").IsDragging,
                "an inactive input desktop cancels sign-in movement");
            Check(!(bool)Call(window, "BeginSignInWindowDrag", point), "an inactive input desktop cannot start a sign-in move");
            active = true; Call(window, "ToggleAutoClick");
            Check(!(bool)Call(window, "BeginSignInWindowDrag", point), "paused autoclick also pauses dwell movement");
            Check(Field<JsonFileStorage>(window, "storage") == null, "sign-in movement never opens personal storage");
            CheckSmallKeyboard(window, "sign-in", output);

            Call(window, "ToggleAutoClick");
            var signInDwellTimer = Field<DispatcherTimer>(window, "dwellTimer");
            var signInTopmostTimer = Field<DispatcherTimer>(window, "topmostTimer");
            Check(signInDwellTimer.IsEnabled && signInTopmostTimer.IsEnabled
                && Field<IntPtr>(window, "foregroundEventHook") != IntPtr.Zero
                && Field<IntPtr>(window, "minimizeEndEventHook") != IntPtr.Zero
                && Field<IntPtr>(window, "windowShowEventHook") != IntPtr.Zero,
                "active topmost enforcement hooks foreground, minimize-end and window-show events");
            window.GetType().GetMethod("OnTopmostWindowEvent", Fields)
                .Invoke(window, new object[] { IntPtr.Zero, 0x0017u, handle, 0, 0, 0u, 0u });
            Check(Field<bool>(window, "topmostReassertQueued"),
                "restoring a minimized window queues an immediate Input-priority topmost reassertion");
            Pump();
            Check(!Field<bool>(window, "topmostReassertQueued"),
                "queued topmost reassertion completes cleanly on the dispatcher");
            window.SetSecureDesktopActive(false);
            Check(!signInDwellTimer.IsEnabled && !signInTopmostTimer.IsEnabled
                && Field<IntPtr>(window, "foregroundEventHook") == IntPtr.Zero
                && Field<IntPtr>(window, "minimizeEndEventHook") == IntPtr.Zero
                && Field<IntPtr>(window, "windowShowEventHook") == IntPtr.Zero,
                "an inactive sign-in or locked desktop pauses the 60 Hz dwell timer, topmost timer and WinEvent hooks");
            window.SetSecureDesktopActive(true);
            Check(signInDwellTimer.IsEnabled && signInTopmostTimer.IsEnabled
                && Field<IntPtr>(window, "minimizeEndEventHook") != IntPtr.Zero,
                "reactivating the sign-in or locked desktop immediately restores dwell and topmost enforcement");
        }
        finally { window.EnablePreviewClose(); window.Close(); Native.AdditionalInputGuard = previousGuard; }
    }

    static void SignInKeyboardMatch(string output)
    {
        string folder = Path.Combine(Path.GetTempPath(), "SoftKey-matched-keyboard-" + Guid.NewGuid().ToString("N"));
        var storage = new JsonFileStorage(folder);
        var settings = new Settings { AutoClick = false, AlwaysOnTop = false, WindowWidth = 720, WindowHeight = 270,
            HorizontalKeyGap = 3, VerticalKeyGap = 3, KeyFontSizePercent = 90, HasPersonalKeyboardLayout = true };
        storage.Save("settings.json", settings);
        var desktop = new KeyboardWindow(storage, false, null, useInstalledLayout: true);
        KeyboardWindow signIn = null;
        try
        {
            ShowOffscreen(desktop);
            var desktopArea = (KeyboardAreaSize?)Call(desktop, "CurrentKeyboardArea");
            var personalSettings = Field<Settings>(desktop, "cfg");
            Check(desktopArea != null && personalSettings.KeyboardArea == desktopArea,
                "the desktop measures the laid-out key area independently of its window frame");
            Call(desktop, "SaveSettings");
            Check(storage.Load("settings.json", new Settings()).KeyboardArea == desktopArea,
                "the measured dimensions survive the desktop settings round trip");

            var signInSettings = new Settings { AutoClick = false, KeyboardArea = desktopArea,
                DragKeyPlacement = DragKeyPlacement.Top, SmallDragKeyIcons = true };
            KeyboardLayoutSettings.From(personalSettings).ApplyTo(signInSettings);
            signIn = new KeyboardWindow(null, true, signInSettings);
            ShowOffscreen(signIn);
            static bool Near(double left, double right) => Math.Abs(left - right) <= 1.1;
            var signInArea = (KeyboardAreaSize?)Call(signIn, "CurrentKeyboardArea");
            Check(signInArea is { } fitted && Near(fitted.Width, desktopArea.Value.Width) && Near(fitted.Height, desktopArea.Value.Height),
                $"the compact sign-in frame fits the desktop key area ({desktopArea}, {signInArea})");
            var desktopKeys = Field<Dictionary<KeyDef, Button>>(desktop, "btn");
            var signInKeys = Field<Dictionary<KeyDef, Button>>(signIn, "btn");
            bool UsesSharedProportions(KeyDef key) => key.Label is not ("BkSp" or "Pse")
                && !KeyboardLayout.DesktopRows[0].Contains(key);
            Check(desktopKeys.Where(pair => UsesSharedProportions(pair.Key))
                .All(pair => Near(pair.Value.ActualWidth, signInKeys[pair.Key].ActualWidth)
                && Near(pair.Value.ActualHeight, signInKeys[pair.Key].ActualHeight)
                && (pair.Value.Content is not string || Near(TextElement.GetFontSize(FindKeyContent(pair.Value)),
                    TextElement.GetFontSize(FindKeyContent(signInKeys[pair.Key]))))),
                "both views match the proportions and visible legends outside the desktop Backspace and function-row change");
            Button Key(Dictionary<KeyDef, Button> keys, string label) => keys.Single(pair => pair.Key.Label == label).Value;
            Check(Key(desktopKeys, "BkSp").ActualWidth > Key(signInKeys, "BkSp").ActualWidth
                && VisualTreeHelper.GetParent(Key(signInKeys, "BkSp")) == VisualTreeHelper.GetParent(Key(signInKeys, "Pse")),
                "Windows sign-in keeps its existing Backspace and Pause arrangement");
            Check(Field<Border>(signIn, "signInMoveGrip").IsVisible && Field<Button>(signIn, "phoneNumberKey") == null
                && Field<DragKeyButton>(Field<DragKeyWindow>(signIn, "dragKeyWin"), "autoClick").IsVisible,
                "the matched sign-in layout keeps only the move grip and Autoclick above the keys");
            Render(desktop, Path.Combine(output, "matched-desktop-keyboard.png"));
            Render(signIn, Path.Combine(output, "matched-signin-keyboard.png"));

            signIn.Width += 48;
            Pump();
            var manualSize = (KeyboardAreaSize?)Call(signIn, "CurrentKeyboardArea");
            Call(signIn, "ApplySignInKeyboardArea", desktopArea);
            Check((KeyboardAreaSize?)Call(signIn, "CurrentKeyboardArea") == manualSize && manualSize != signInArea,
                "returning to the same protected setting preserves a manual sign-in resize");
            CheckInteractiveResizeText(desktop, "desktop");
            CheckInteractiveResizeText(signIn, "sign-in");
        }
        finally
        {
            if (signIn != null) { signIn.EnablePreviewClose(); signIn.Close(); }
            typeof(KeyboardWindow).GetField("closeConfirmed", Fields).SetValue(desktop, true);
            desktop.Close();
            Directory.Delete(folder, true);
        }
    }

    static void CheckInteractiveResizeText(KeyboardWindow keyboard, string mode)
    {
        var settings = Field<Settings>(keyboard, "cfg");
        var grid = Field<Grid>(keyboard, "keyboardKeyGrid");
        var key = Field<Dictionary<KeyDef, Button>>(keyboard, "btn").Single(pair => pair.Key.Label == "a").Value;
        double ExpectedSize() => KeyboardLayout.LegendFontSize(grid.RowDefinitions.Average(row => row.ActualHeight),
            grid.ColumnDefinitions[0].ActualWidth / KeyboardLayout.KeyUnitsPerRow)
            * SoftKeyKeyDesign.LegendTextScale * settings.KeyFontSizePercent / Settings.DefaultKeyFontSizePercent;

        keyboard.Width = keyboard.MinWidth + 180;
        keyboard.Height = keyboard.MinHeight + 90;
        keyboard.UpdateLayout();
        var handle = new WindowInteropHelper(keyboard).Handle;
        double startSize = key.FontSize;
        var host = (FrameworkElement)grid.Parent;
        bool PreviewFits() => grid.RenderTransform is ScaleTransform
            && Math.Abs(grid.RenderSize.Width * grid.RenderTransform.Value.M11 - host.ActualWidth) < 1
            && Math.Abs(grid.RenderSize.Height * grid.RenderTransform.Value.M22 - host.ActualHeight) < 1;
        var startArea = grid.RenderSize;

        Call(keyboard, "FilterMainWindowCommands", handle, 0x0231, IntPtr.Zero, IntPtr.Zero, false);
        keyboard.Width = keyboard.MinWidth;
        keyboard.Height = keyboard.MinHeight;
        keyboard.UpdateLayout();
        Check(key.FontSize == startSize && grid.RenderSize == startArea && PreviewFits()
            && grid.RenderTransform.Value.M11 < 1 && grid.RenderTransform.Value.M22 < 1
            && ClippedKeyLegends(keyboard).Count == 0,
            $"{mode}: native resize scales the live deck without reflowing its labels");
        Call(keyboard, "FilterMainWindowCommands", handle, 0x0232, IntPtr.Zero, IntPtr.Zero, false);
        keyboard.UpdateLayout();
        Check(grid.RenderTransform.Value.IsIdentity && grid.RenderSize == host.RenderSize
            && Math.Abs(key.FontSize - ExpectedSize()) < 0.01 && key.FontSize < startSize,
            $"{mode}: completing native resize applies the standard size at the final dimensions");

        settings.AutoClick = true;
        keyboard.SetInputGuard(() => true);
        Field<MouseActionState>(keyboard, "mouseActions").Select(MouseAction.Drag);
        Check(Native.GetWindowRect(handle, out var bounds), $"{mode}: dwell resize starts with real window bounds");
        var start = new Native.POINT { X = bounds.Right - 1, Y = bounds.Bottom - 1 };
        startSize = key.FontSize;
        startArea = grid.RenderSize;
        Check((bool)Call(keyboard, "BeginWindowResize", WindowResizeEdges.Right | WindowResizeEdges.Bottom, start),
            $"{mode}: dwell resize starts");
        var end = new Native.POINT { X = start.X + 180, Y = start.Y + 90 };
        Check((bool)Call(keyboard, "UpdateWindowDrag", end), $"{mode}: dwell resize changes window dimensions");
        keyboard.UpdateLayout();
        Check(key.FontSize == startSize && grid.RenderSize == startArea && PreviewFits()
            && grid.RenderTransform.Value.M11 > 1 && grid.RenderTransform.Value.M22 > 1,
            $"{mode}: dwell resize scales the live deck without reflowing its labels");
        Check((bool)Call(keyboard, mode == "desktop" ? "FinishWindowDrag" : "CancelMouseAction"),
            $"{mode}: dwell resize releases its gesture");
        keyboard.UpdateLayout();
        Check(grid.RenderTransform.Value.IsIdentity && grid.RenderSize == host.RenderSize
            && Math.Abs(key.FontSize - ExpectedSize()) < 0.01 && key.FontSize > startSize,
            $"{mode}: ending dwell resize applies the standard size at the final dimensions");
    }

    static void KeyboardAccentLabels()
    {
        Check(Native.RemovePendingAccent("¨q", "¨", false) == "q"
            && Native.RemovePendingAccent("¨¨", "¨", false) == "¨",
            "pending dots are removed from the next key's legend, including an accent key itself");
        Check(Native.RemovePendingAccent("ä", "¨", false) == "a"
            && Native.RemovePendingAccent("Ë", "¨", false) == "E"
            && Native.RemovePendingAccent("u\u0308", "¨", false) == "u",
            "composed labels recover their ordinary lower- or uppercase letters");
        Check(Native.RemovePendingAccent("ä", "¨", true) == "ä"
            && Native.RemovePendingAccent("å", "¨", false) == "å"
            && Native.RemovePendingAccent("é", "´", true) == "é",
            "letters that already belong to a key keep their accents");
        Check(Native.RemovePendingAccent("ê", "^", false) == "e"
            && Native.RemovePendingAccent("ñ", "~", false) == "n"
            && Native.RemovePendingAccent("é", "'", false) == "e"
            && Native.RemovePendingAccent("ö", "\"", false) == "o"
            && Native.RemovePendingAccent("´@", "´", false) == "@",
            "the same correction handles common dead accents and symbols");
    }

    static void SecureKeyboardDesktopReturn()
    {
        long? visit = 1100;
        var restore = new SecureDesktopReturn(() => visit);
        Check(!restore.ShouldAttempt(false, false, 1000) && !restore.ShouldAttempt(false, true, 1250),
            "starting the broker off the user desktop does not arm recovery even with a secure keyboard report");
        Check(!restore.ShouldAttempt(false, true, 1500), "ordinary Task Manager use does not arm SoftKey recovery");
        Check(!restore.ShouldAttempt(false, false, 1750) && !restore.ShouldAttempt(false, true, 1850),
            "an unrelated desktop switch cannot reuse an earlier secure keyboard report");
        restore.ShouldAttempt(false, false, 1900);
        visit = 1950;
        Check(restore.ShouldAttempt(false, true, 2000),
            "returning via Cancel or Task Manager starts recovery from the secure keyboard report independent of foreground focus");
        restore.Attempted(2000);
        Check(!restore.ShouldAttempt(false, true, 2500) && restore.ShouldAttempt(false, true, 3000),
            "a busy launcher can be retried without repeatedly starting SoftKey");
        restore.Complete();
        Check(!restore.ShouldAttempt(false, true, 3250), "a successful secure keyboard return is handled only once");

        restore.ShouldAttempt(false, false, 3500);
        visit = 3600;
        restore.ShouldAttempt(true, false, 3750);
        Check(!restore.ShouldAttempt(false, false, 4000) && !restore.ShouldAttempt(false, true, 4250),
            "returning from a real lock leaves startup to the unlock setting");
        restore.ShouldAttempt(false, false, 4500);
        visit = 4600;
        restore.ShouldAttempt(null, false, 4750);
        Check(!restore.ShouldAttempt(false, true, 5000), "unknown lock status cancels secure keyboard recovery");
        restore.ShouldAttempt(false, false, 5250);
        visit = 5400;
        Check(restore.ShouldAttempt(false, true, 5500) && !restore.ShouldAttempt(false, true, 12500),
            "the same broker handles a later secure keyboard visit and expires the request after its retry window");

        restore.ShouldAttempt(false, false, 12750);
        visit = 12600; // The secure keyboard can report before the broker's first inactive poll.
        Check(restore.ShouldAttempt(false, true, 13000), "a report during the transition can precede the broker's first inactive poll");

        var restartedBroker = new SecureDesktopReturn(() => 15500);
        restartedBroker.ShouldAttempt(false, true, 15000);
        restartedBroker.ShouldAttempt(false, false, 15250);
        Check(!restartedBroker.ShouldAttempt(false, true, 15750), "a signal already present when the broker starts cannot be mistaken for a new visit");

        var fastReturn = new SecureDesktopReturn(() => visit);
        fastReturn.ShouldAttempt(false, true, 16000);
        visit = 16100;
        Check(fastReturn.ShouldAttempt(false, true, 16250),
            "a protected report survives a quick switch away and back between broker checks");
        fastReturn.Complete();
        Check(!fastReturn.ShouldAttempt(false, true, 16500), "the same rapid return cannot start SoftKey twice");
    }

    static void WordFieldReadRecovery()
    {
        var reader = new DesktopWordFieldReader();
        using var allowFirstRead = new ManualResetEventSlim(false);
        var input = new DesktopWordField((IntPtr)1, (IntPtr)2, "email", DesktopInputKind.Email);
        var waiting = reader.BeginProviderRead(1, () => { allowFirstRead.Wait(); return default; });
        try
        {
            Check(reader.BeginProviderRead(1, () => default) == null, "a stalled provider gets no duplicate reads");
            var other = reader.BeginProviderRead(2, () => (input, "a"));
            Check(other != null && other.WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult() == (input, "a"),
                "the next app can supply a fresh field and prefix while another provider is stalled");
        }
        finally { allowFirstRead.Set(); waiting.GetAwaiter().GetResult(); }
        Check(reader.BeginProviderRead(1, () => (input, "b")).WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult() == (input, "b"),
            "a previously stalled provider can be queried again when it responds");
    }

    static void SessionState()
    {
        var state = new DesktopSessionState();
        Check(state.ShouldSuspend(null, true) && state.ShouldSuspend(false, false), "desktop visibility fails closed for an unknown session or inactive desktop");
        Check(!state.ShouldSuspend(false, true), "the desktop keyboard is allowed only on a known unlocked active desktop");
        state.Notify(4);
        Check(state.ShouldSuspend(false, true), "a remote disconnect suspends the desktop keyboard");
        state.Notify(3);
        Check(!state.ShouldSuspend(false, true), "a reconnected unlocked active desktop can resume");
        Check(!LockSession.ShouldStopLockedKeyboard(null, true) && !LockSession.ShouldStopLockedKeyboard(true, null)
            && LockSession.ShouldStopLockedKeyboard(false, true) && LockSession.ShouldStopLockedKeyboard(null, false),
            "the locked keyboard waits through uncertainty and exits on confirmed unlock or removal");
        string marker = "test-" + Guid.NewGuid().ToString("N");
        Check(!DesktopStartupReady.IsSet(marker), "a missing readiness signal is never reported as successful");
        using (var ready = DesktopStartupReady.Create(marker))
        {
            Check(ready != null && !DesktopStartupReady.IsSet(marker), "creating the desktop instance does not confirm that it is visible");
            ready.Set();
            Check(DesktopStartupReady.IsSet(marker), "the start helper can read the desktop app's explicit ready signal");
        }
        Check(!DesktopStartupReady.IsSet(marker), "the ready signal disappears when the desktop app exits");
    }

    static void DesktopLockExit(bool viaNotification)
    {
        string folder = Path.Combine(Path.GetTempPath(), "SoftKey-lock-exit-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var storage = new JsonFileStorage(folder);
        storage.Save("settings.json", new Settings { AutoClick = true, Repeat = true, DwellMs = 5000, DragKeyPlacement = DragKeyPlacement.Floating });
        var app = new Application();
        Native.AdditionalInputGuard = () => false; // The test must not inject real input.
        bool? locked = false;
        var keyboard = new KeyboardWindow(storage) { WindowStartupLocation = WindowStartupLocation.Manual, Left = -10000, Top = -10000 };
        keyboard.EnableDesktopSessionTracking(() => locked, () => true);
        bool keyboardClosed = false, toolbarClosed = false, dialogClosed = false, timedOut = false;
        keyboard.Closed += (_, _) => keyboardClosed = true;
        var timeout = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        timeout.Tick += (_, _) => { timeout.Stop(); timedOut = true; keyboard.EnablePreviewClose(); app.Shutdown(); };
        keyboard.Loaded += (_, _) =>
        {
            var toolbar = Field<DragKeyWindow>(keyboard, "dragKeyWin");
            toolbar.Closed += (_, _) => toolbarClosed = true;
            var dialog = new Window { Owner = keyboard, ShowActivated = false, Width = 120, Height = 90,
                WindowStartupLocation = WindowStartupLocation.Manual, Left = -10000, Top = -10000 };
            dialog.Closing += (_, e) => e.Cancel = true; // A busy settings dialog may reject normal closing.
            dialog.Closed += (_, _) => dialogClosed = true;
            dialog.Loaded += (_, _) => dialog.Dispatcher.BeginInvoke(DispatcherPriority.Normal, (Action)(() =>
            {
                if (viaNotification) Call(keyboard, "NotifyDesktopSession", DesktopSessionMonitor.SessionLock);
                else { locked = true; Call(keyboard, "PollDesktopSession"); }
                Check(Field<bool>(keyboard, "desktopSessionClosing") && !Field<DispatcherTimer>(keyboard, "dwellTimer").IsEnabled,
                    "the lock immediately disables desktop input and initiates shutdown");
                locked = false;
                Call(keyboard, "NotifyDesktopSession", 8);
                Check(!Native.WindowIsVisible(new WindowInteropHelper(keyboard).Handle), "a quick unlock cannot restore a closing keyboard");
            }));
            dialog.ShowDialog();
        };
        try
        {
            timeout.Start();
            int exitCode = app.Run(keyboard);
            Check(!timedOut && exitCode == 0 && keyboardClosed && toolbarClosed && dialogClosed,
                "lock shuts down the application, floating DragKey and modal dialog without confirmation");
            var saved = storage.Load<Settings>("settings.json", null);
            Check(saved is { AutoClick: true, Repeat: true }, "shutdown preserves the user's autoclick settings");
        }
        finally { timeout.Stop(); Directory.Delete(folder, true); }
    }

    static void SessionWindows()
    {
        string folder = Path.Combine(Path.GetTempPath(), "SoftKey-session-check-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var storage = new JsonFileStorage(folder);
        var cfg = new Settings { AutoClick = true, Repeat = true, DwellMs = 5000, AlwaysOnTop = true, DragKeyPlacement = DragKeyPlacement.Floating };
        storage.Save("settings.json", cfg);
        bool? locked = false; bool active = true;
        var previousGuard = Native.AdditionalInputGuard;
        bool previousDesktopRequirement = Native.RequireActiveDesktop;
        Native.AdditionalInputGuard = () => false; // No simulated transition may inject real input.
        var keyboard = new KeyboardWindow(storage);
        int ready = 0;
        keyboard.EnableDesktopSessionTracking(() => locked, () => active, () => ready++);
        keyboard.Loaded += (_, _) => Check(ready == 0, "loading alone does not confirm desktop startup");
        var dialog = new Window { Width = 120, Height = 90, ShowActivated = false };
        IntPtr Handle(Window w) => new WindowInteropHelper(w).Handle;
        bool Visible(Window w) => Native.WindowIsVisible(Handle(w));
        void Poll() => Call(keyboard, "PollDesktopSession");
        void Notify(int reason) => Call(keyboard, "NotifyDesktopSession", reason);
        try
        {
            ShowOffscreen(keyboard); dialog.Owner = keyboard; ShowOffscreen(dialog);
            Poll();
            Check(ready == 1, "the desktop confirms startup after rendering an active and visible keyboard");
            var toolbar = Field<DragKeyWindow>(keyboard, "dragKeyWin");
            var actualSettings = Field<Settings>(keyboard, "cfg");
            Native.GetWindowRect(Handle(keyboard), out var before);
            Check(Visible(keyboard) && Visible(toolbar) && Visible(dialog), "the desktop keyboard, floating DragKey and owned dialog begin visible");
            Notify(4); // Deliberately leave the queried desktop active.
            Check(!Visible(keyboard) && !Visible(toolbar) && !Visible(dialog), "a disconnect event hides all three desktop surfaces before the queried desktop changes");
            Check(keyboard.Visibility == Visibility.Visible && dialog.Visibility == Visibility.Visible,
                "native hiding preserves the WPF visibility state needed by modal dialogs");
            Check(actualSettings.AutoClick && actualSettings.Repeat && actualSettings.AlwaysOnTop
                && !Field<DispatcherTimer>(keyboard, "dwellTimer").IsEnabled && !Field<DispatcherTimer>(keyboard, "topmostTimer").IsEnabled,
                "disconnecting pauses dwell and topmost enforcement without changing the user's autoclick preferences");
            int keys = 0, clicks = 0;
            keyboard.GetType().GetField("keyInput", Fields).SetValue(keyboard, (Func<KeyDef, bool>)(_ => { keys++; return true; }));
            keyboard.GetType().GetField("mouseActions", Fields).SetValue(keyboard,
                new MouseActionState(_ => { clicks++; return true; }, _ => { clicks++; return true; },
                    _ => { clicks++; return true; }, _ => { clicks++; return true; }));
            Call(keyboard, "Press", KeyboardLayout.Rows.SelectMany(row => row).First(k => k.Label == "a"));
            Call(keyboard, "PerformDwell", DwellTarget.External); Call(keyboard, "ToggleAutoClick");
            Check(keys == 0 && clicks == 0 && actualSettings.AutoClick, "the suspended desktop cannot type, dwell-click or change autoclick");
            var messageArguments = new object[] { Handle(keyboard), (int)SingleInstance.RestoreMessage, IntPtr.Zero, IntPtr.Zero, false };
            keyboard.GetType().GetMethod("FilterMainWindowCommands", Fields).Invoke(keyboard, messageArguments);
            Check(!Visible(keyboard), "a duplicate-start restore request cannot reveal the suspended desktop keyboard");
            locked = null; Poll();
            Notify(3); Check(!Visible(keyboard), "reconnection waits for a known unlocked session");
            locked = false; active = false; Poll(); Check(!Visible(keyboard), "reconnection waits for the user's desktop to become active");
            active = true; Poll();
            Check(Visible(keyboard) && Visible(toolbar) && Visible(dialog), "reconnection restores the same desktop keyboard, floating toolbar and dialog");
            Native.GetWindowRect(Handle(keyboard), out var after);
            Check(before.Left == after.Left && before.Top == after.Top && before.Right == after.Right && before.Bottom == after.Bottom,
                "disconnect/reconnect preserves the desktop keyboard's exact window rectangle");
            Check(actualSettings.AutoClick && actualSettings.Repeat && Field<DispatcherTimer>(keyboard, "dwellTimer").IsEnabled,
                "reconnection resumes the original autoclick choices");

            keyboard.WindowState = WindowState.Minimized; Pump();
            Notify(4); Notify(3);
            Check(keyboard.WindowState == WindowState.Minimized && Visible(toolbar), "a minimized keyboard stays minimized while its floating resume toolbar returns after reconnection");
            keyboard.WindowState = WindowState.Normal; Pump();
            Notify(4); dialog.Close(); Notify(3);
            Check(!keyboard.OwnedWindows.Cast<Window>().Contains(dialog), "a dialog closed during suspension is not reopened on reconnection");

            var modal = new CloseConfirmationWindow { Owner = keyboard, ShowActivated = false };
            int stage = 0;
            Exception modalError = null;
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) };
            timer.Tick += (_, _) =>
            {
                try
                {
                    if (stage++ == 0)
                    {
                        Notify(4);
                        Check(!Visible(modal), "the confirmation dialog is hidden while its modal loop remains open");
                    }
                    else
                    {
                        Notify(3);
                        Check(Visible(modal), "the same modal confirmation is restored after reconnection");
                        timer.Stop(); modal.DialogResult = false;
                    }
                }
                catch (Exception ex) { modalError = ex; timer.Stop(); modal.Close(); }
            };
            timer.Start(); modal.ShowDialog(); timer.Stop();
            if (modalError != null) throw modalError;
            Check(stage == 2, "native suspension never prematurely ends ShowDialog");
        }
        finally
        {
            keyboard.GetType().GetField("closeConfirmed", Fields).SetValue(keyboard, true);
            dialog.Close(); keyboard.Close();
            Native.AdditionalInputGuard = previousGuard; Native.RequireActiveDesktop = previousDesktopRequirement;
            Directory.Delete(folder, true);
        }
    }

    static object Call(object target, string method, params object[] args)
        => target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, args);

    static void KeyIndicators()
    {
        var keyboard = new KeyboardWindow(null, true, new Settings { AutoClick = false });
        keyboard.EnablePreviewClose();
        keyboard.SetInputGuard(() => true);
        typeof(KeyboardWindow).GetField("keyInput", Fields).SetValue(keyboard, (Func<KeyDef, bool>)(_ => true));
        typeof(KeyboardWindow).GetField("modifierInput", Fields).SetValue(keyboard, (Func<KeyDef, bool, bool>)((_, _) => true));
        var keys = Field<Dictionary<KeyDef, Button>>(keyboard, "btn");
        var dots = keys.ToDictionary(pair => pair.Key, pair =>
        {
            pair.Value.ApplyTemplate();
            return (Border)pair.Value.Template.FindName("KeyIndicator", pair.Value);
        });
        try
        {
            var caps = keys.Keys.Single(key => key.Label == "Cap");
            var enter = keys.Keys.Single(key => key.Label == "Enter");
            var shift = keys.Keys.First(key => key.Label == "Sft");
            var ordinaryKeys = keys.Keys.Where(key => key != caps).ToArray();
            foreach (var key in ordinaryKeys) Call(keyboard, "UpdateKeyVisual", key, true, false);
            Check(ordinaryKeys.All(key => dots[key].Visibility == Visibility.Collapsed), "hover alone does not display a key indicator");
            foreach (var key in ordinaryKeys) Call(keyboard, "UpdateKeyVisual", key, true, true);
            Check(ordinaryKeys.All(key => dots[key].Visibility == Visibility.Visible && !dots[key].IsHitTestVisible),
                "the shared Caps Lock dot appears on every pressed key without intercepting input");
            Check(dots[enter].Background == Brushes.White && dots[shift].Background == SoftKeyKeyDesign.KeyActiveIndicator,
                "a press dot is legible on both light key faces and the dark Enter key");
            foreach (var key in ordinaryKeys) Call(keyboard, "UpdateKeyVisual", key, false, false);

            Call(keyboard, "Press", shift);
            Check(dots[shift].Visibility == Visibility.Visible && dots[shift].Background == SoftKeyKeyDesign.KeyActiveIndicator,
                "a one-shot modifier keeps its slate indicator until the next key");
            Call(keyboard, "Press", enter);
            Check(dots[shift].Visibility == Visibility.Collapsed && dots[enter].Visibility == Visibility.Visible,
                "keyboard activation flashes the pressed key and clears the consumed modifier");
            Call(keyboard, "Press", shift);
            Call(keyboard, "Press", shift);
            Pump(250);
            Check(dots[enter].Visibility == Visibility.Collapsed && dots[shift].Visibility == Visibility.Visible
                && dots[shift].Background == SoftKeyKeyDesign.HeldIndicator, "the amber hold dot remains after the press feedback expires");
            Call(keyboard, "Press", shift);
            Check(dots[shift].Visibility == Visibility.Collapsed, "releasing a locked modifier immediately removes its indicator");

            var capsButton = keys[caps];
            typeof(KeyboardWindow).GetField("capsLockOn", Fields).SetValue(keyboard, false);
            Call(keyboard, "UpdateKeyVisual", caps, false, false);
            var capsFaceOff = capsButton.Background;
            Call(keyboard, "Press", caps);
            Pump(250);
            bool ShowsActiveCaps() => capsButton.Background == SoftKeyKeyDesign.KeyFlash
                && capsButton.GetValue(SoftKeyKeyDesign.EdgeBrushProperty) == SoftKeyKeyDesign.PressedShadow
                && dots[caps].Background == SoftKeyKeyDesign.KeyActiveIndicator;
            Call(keyboard, "UpdateKeyVisual", caps, true, false);
            Check(ShowsActiveCaps(), "active Caps Lock keeps the pressed appearance on hover after the click flash ends");
            Call(keyboard, "UpdateKeyVisual", caps, false, false);
            Check(ShowsActiveCaps(), "active Caps Lock keeps the pressed appearance when the pointer leaves");
            Call(keyboard, "Press", caps);
            Pump(250);
            Call(keyboard, "UpdateKeyVisual", caps, false, false);
            Check(capsButton.Background == capsFaceOff && dots[caps].Background == SoftKeyKeyDesign.CapsInactiveIndicator,
                "switching Caps Lock off restores the normal key face and dim indicator");
        }
        finally { keyboard.Close(); }
    }

    static void KeyIndicatorClearance()
    {
        var saved = SoftKeyTheme.Current;
        try
        {
            foreach (var profile in Enum.GetValues<KeyProfile>())
            foreach (bool dark in new[] { false, true })
            foreach (int depth in new[] { 0, 70, 100 })
            {
                var options = new ThemeOptions(false, ThemeAccent.Copper, KeyContrast.Standard,
                    KeyFeedback.Subtle, Depth3D: depth, Finish: new KeyFinish(profile));
                SoftKeyTheme.Apply(new ThemeChoice(dark, options));
                foreach (var label in new[] { "g", "y", "j", "f", "2", "m", "Enter", "PgD", "↓" })
                {
                    var def = KeyboardLayout.Rows.SelectMany(row => row).Concat(KeyboardLayout.NavigationKeys)
                        .First(k => k.Label == label);
                    var key = KeyboardWindow.CreatePreviewKey(def);
                    key.UseLayoutRounding = true;
                    if (label is "2" or "m")
                    {
                        if (label == "2") key.SetValue(SoftKeyKeyDesign.TopLeftLegendProperty, "\"");
                        key.SetValue(SoftKeyKeyDesign.BottomRightLegendProperty, label == "2" ? "@" : "µ");
                        key.SetValue(SoftKeyKeyDesign.CornerLegendLayoutModeProperty, label == "2" ? 4 : 3);
                    }
                    var size = label switch
                    {
                        "PgD" => new Size(48, 18),
                        "Enter" => new Size(102, 30),
                        _ => new Size(27, 29)
                    };
                    KeyboardWindow.SetKeyLegendSize(key, 13, 125, maxKeyHeight: size.Height);
                    void Layout()
                    {
                        key.Measure(size);
                        key.Arrange(new Rect(size));
                        key.UpdateLayout();
                    }
                    FrameworkElement Part(string name) => (FrameworkElement)key.Template.FindName(name, key);
                    Rect Box(string name)
                    {
                        var element = Part(name);
                        return element.TransformToAncestor(key).TransformBounds(new Rect(element.RenderSize));
                    }
                    Layout();
                    var resting = Box("KeyLegendContent");
                    key.SetValue(SoftKeyKeyDesign.IndicatorBrushProperty, Brushes.White);
                    key.SetValue(SoftKeyKeyDesign.KeyPressedProperty, true);
                    Layout();
                    var bar = Box("KeyIndicator");
                    var main = Box("KeyLegendContent");
                    bool clear = main.Bottom <= bar.Top + .01 && bar.Bottom <= size.Height + .01
                        && bar.Height > 0 && main.Size == resting.Size && Part("HomingBar").Visibility != Visibility.Visible;
                    foreach (string corner in new[] { "TopLeftLegend", "BottomRightLegend" })
                        if (Part(corner).Visibility == Visibility.Visible) clear &= Box(corner).Bottom <= bar.Top + .01;
                    if (!clear) throw new Exception($"{profile} {depth}% dark={dark} {label}: text={main}, indicator={bar}");
                }
                Check(true, $"click strips stay below key legends at {depth}% in {profile}, dark={dark}");
            }
        }
        finally { SoftKeyTheme.Apply(saved); }
    }

    static void DwellPause()
    {
        string folder = Path.Combine(Path.GetTempPath(), "SoftKey-dwell-pause-check-" + Guid.NewGuid().ToString("N"));
        var storage = new JsonFileStorage(folder);
        storage.Save("settings.json", new Settings { AutoClick = true, AlwaysOnTop = false, MotionFilter = DwellMotionFilter.Gentle });
        var keyboard = new KeyboardWindow(storage);
        keyboard.EnablePreviewClose();
        try
        {
            int clicks = 0;
            bool releaseAllowed = false;
            var mouse = new MouseActionState(_ => { clicks++; return true; }, down => down || releaseAllowed, _ => false, _ => false);
            typeof(KeyboardWindow).GetField("mouseActions", Fields).SetValue(keyboard, mouse);
            Check(mouse.Select(MouseAction.Drag) && mouse.Perform(), "the pause test starts with a held drag button");
            Call(keyboard, "ToggleAutoClick");
            Call(keyboard, "PerformDwell", DwellTarget.External);
            Call(keyboard, "ToggleAutoClick");
            var settings = Field<Settings>(keyboard, "cfg");
            Check(Field<DwellTracker>(keyboard, "dwellTracker").MotionFilter == DwellMotionFilter.Gentle,
                "the main Autoclick tracker loads the saved motion filter");
            Check(!settings.AutoClick && !storage.Load("settings.json", new Settings()).AutoClick
                && mouse.HeldDragButton.HasValue && clicks == 0 && Field<DispatcherTimer>(keyboard, "dwellTimer").IsEnabled,
                "pausing prevents dwell clicks and persists even when Windows has not yet released the drag");
            releaseAllowed = true;
            Call(keyboard, "Dwell", null, EventArgs.Empty);
            Check(!settings.AutoClick && !mouse.HeldDragButton.HasValue && clicks == 0,
                "the paused timer releases the remaining drag without resuming autoclick");
            Call(keyboard, "PerformDwell", DwellTarget.AutoClick);
            Check(settings.AutoClick, "the autoclick button remains a dwell target for deliberate resume");
            settings.Repeat = true;
            bool CanRepeat(DwellTarget target) => (bool)Call(keyboard, "CanRepeatDwell", target);
            Check(CanRepeat(DwellTarget.External) && CanRepeat(DwellTarget.SoftKeyRepeat)
                && !CanRepeat(DwellTarget.SoftKeyControl) && !CanRepeat(DwellTarget.AutoClick) && !CanRepeat(DwellTarget.DragDrop),
                "repeat applies to regular keys and external left click without repeating dialogs, pause or drop");
            Check(mouse.Select(MouseAction.Right) && !CanRepeat(DwellTarget.External),
                "a selected external right click is one shot even with repeat enabled");
        }
        finally
        {
            keyboard.Close();
            Directory.Delete(folder, true);
        }
    }

    static void KeyboardVisibility(string output)
    {
        string folder = Path.Combine(Path.GetTempPath(), "SoftKey-visibility-check-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var storage = new JsonFileStorage(folder);
        var previousGuard = Native.AdditionalInputGuard;
        bool previousDesktopRequirement = Native.RequireActiveDesktop;
        Native.AdditionalInputGuard = () => false;
        try
        {
            foreach (var placement in Enum.GetValues<DragKeyPlacement>())
            {
                bool topDock = placement == DragKeyPlacement.Top;
                storage.Save("settings.json", new Settings { AutoClick = true, DwellMs = 5000, Repeat = true, AlwaysOnTop = true,
                    DragKeyPlacement = placement, DragKeyPosition = new WindowPosition(120, 100), DragKeyTopPosition = 1,
                    SmallDragKeyIcons = topDock, WindowWidth = topDock ? 682 : 860, WindowHeight = topDock ? 261 : 330 });
                bool? locked = false;
                var keyboard = new KeyboardWindow(storage);
                keyboard.EnableDesktopSessionTracking(() => locked, () => true);
                try
                {
                    ShowOffscreen(keyboard);
                    var toolbar = Field<DragKeyWindow>(keyboard, "dragKeyWin");
                    var toolbarGrid = Field<System.Windows.Controls.Primitives.UniformGrid>(toolbar, "buttons");
                    if (placement == DragKeyPlacement.Top)
                    {
                        var band = Field<Grid>(keyboard, "desktopHeaderBand");
                        var host = Field<Border>(keyboard, "dragKeyDockHost");
                        var menu = Field<StackPanel>(keyboard, "menuLayer");
                        var menuBounds = menu.TransformToAncestor(band).TransformBounds(new Rect(menu.RenderSize));
                        var toolbarBounds = host.TransformToAncestor(band).TransformBounds(new Rect(host.RenderSize));
                        Check(host.Parent == band && toolbarBounds.Left > menuBounds.Right
                            && Math.Abs(toolbarBounds.Top + toolbarBounds.Height / 2 - menuBounds.Top - menuBounds.Height / 2) <= 1,
                            "a right-aligned top dock shares the menu band without covering the menu");
                        var target = band.PointToScreen(new Point(toolbarBounds.Right - 30, toolbarBounds.Top + 2));
                        var match = (DragKeyDockMatch)Call(keyboard, "DockMatchFor", new Rect(target, new Size(25, 20)));
                        Check(match.Placement == DragKeyPlacement.Top, "the shared band accepts a top dock at the visible toolbar position");
                        Render(keyboard, Path.Combine(output, "dragkey-menu-band.png"));
                        Call(keyboard, "SetDragKeyPlacementAt", DragKeyPlacement.Top, 0.0, null); Pump();
                        Check(host.Parent == band && host.TranslatePoint(default, band).X >= menu.ActualWidth + 12,
                            "the beside setting keeps a left-positioned top dock clear of the menu in the same row");
                        Call(keyboard, "SetDragKeyPlacementAt", DragKeyPlacement.Top, 1.0, null); Pump();
                        Check(host.Parent == band, "moving the top dock back to the right restores the shared band");
                    }
                    else if (placement == DragKeyPlacement.Bottom)
                    {
                        var layout = Field<Grid>(keyboard, "dragKeyLayout");
                        var host = Field<Border>(keyboard, "dragKeyDockHost");
                        var keysGrid = Field<Grid>(keyboard, "keyboardKeyGrid");
                        var status = Field<TextBlock>(keyboard, "statusText");
                        var dockTop = host.TranslatePoint(default, keyboard).Y;
                        var dockBottom = host.TranslatePoint(new Point(0, host.ActualHeight), keyboard).Y;
                        var keysBottom = keysGrid.TranslatePoint(new Point(0, keysGrid.ActualHeight), keyboard).Y;
                        var statusTop = status.TranslatePoint(default, keyboard).Y;
                        Check(host.Parent == layout && Grid.GetRow(host) == 2
                            && dockTop >= keysBottom - 1 && dockBottom <= statusTop + 1,
                            "bottom docking places DragKey between the key deck and the status row");
                        var target = layout.PointToScreen(new Point(layout.ActualWidth / 2, layout.ActualHeight - 10));
                        var match = (DragKeyDockMatch)Call(keyboard, "DockMatchFor", new Rect(target, new Size(25, 20)));
                        Check(match.Placement == DragKeyPlacement.Bottom, "drag match recognizes the bottom dock edge");
                    }
                    bool sideDock = placement is DragKeyPlacement.Left or DragKeyPlacement.Right;
                    Check(sideDock ? toolbarGrid.Columns == 2 && toolbarGrid.Rows == 0
                            : toolbarGrid.Columns == 0 && toolbarGrid.Rows == 1,
                        placement + ": only side docking uses two columns");
                    var toggle = Field<DragKeyButton>(toolbar, "keyboardToggle");
                    var headerToggle = Field<DragKeyButton>(toolbar, "headerToggle");
                    var moveKeyboard = Field<DragKeyButton>(toolbar, "moveKeyboardEdge");
                    var power = Field<DragKeyButton>(toolbar, "power");
                    Check(power.IsVisible && power.IsEnabled && toolbar.IsPowerAt(power.PointToScreen(new Point(power.ActualWidth / 2, power.ActualHeight / 2))),
                        placement + ": the power button is visible and usable in this DragKey placement");
                    var settings = Field<Settings>(keyboard, "cfg");
                    var savedToolbar = settings.DragKeyPosition;
                    var savedKeyboard = settings.KeyboardPosition;
                    Native.GetWindowRect(new WindowInteropHelper(keyboard).Handle, out var before);
                    // Detect even brief activation, while sampling the foreground around each
                    // gesture rather than across unrelated renders and menu tests.
                    bool tookFocus = false;
                    keyboard.Activated += (_, _) => tookFocus = true;
                    toolbar.Activated += (_, _) => tookFocus = true;
                    Call(keyboard, "ToggleAutoClick");
                    var controls = Field<System.Windows.Controls.Primitives.UniformGrid>(toolbar, "buttons").Children.OfType<DragKeyButton>().ToArray();
                    var autoClick = Field<DragKeyButton>(toolbar, "autoClick");
                    Check(!settings.AutoClick && controls.Where(b => b != autoClick).All(b => !b.IsEnabled) && autoClick.IsEnabled,
                        placement + ": paused autoclick disables every other toolbar button, including undock and keyboard visibility");
                    if (placement == DragKeyPlacement.Floating)
                        Check(((Image)((Viewbox)toggle.Content).Child).Source == DragKeySymbols.Image(DragKeySymbol.Keyboard, paused: true),
                            "a paused desktop toolbar uses gray artwork for unavailable actions");
                    Check(toolbar.TargetAt(autoClick.PointToScreen(new Point(autoClick.ActualWidth / 2, autoClick.ActualHeight / 2))) == DwellTarget.AutoClick
                        && toolbar.TargetAt(toggle.PointToScreen(new Point(toggle.ActualWidth / 2, toggle.ActualHeight / 2))) == DwellTarget.None,
                        placement + ": only the AutoClick resume control remains a dwell target while paused");
                    Check(((Image)((Viewbox)autoClick.Content).Child).Source == DragKeySymbols.Image(DragKeySymbol.AutoClickPaused)
                        && Field<TextBlock>(keyboard, "dragKeyStatus").Text == "Autoklick pausat",
                        placement + ": the pause glyph and keyboard status describe the paused state");
                    Call(keyboard, "PerformDwell", DwellTarget.ToggleKeyboard);
                    Call(keyboard, "PerformDwell", DwellTarget.ToggleKeyboardHeader);
                    Call(keyboard, "PerformDwell", DwellTarget.UndockDragKey);
                    Check(keyboard.IsVisible && HasDesktopTitleBar(keyboard) && settings.DragKeyPlacement == placement,
                        placement + ": a stale dwell action cannot hide the keyboard or its header or undock while autoclick is paused");
                    Call(keyboard, "PerformDwell", DwellTarget.AutoClick);
                    Check(settings.AutoClick && controls.Where(b => b.Visibility == Visibility.Visible).All(b => b.IsEnabled),
                        placement + ": AutoClick resumes the available toolbar buttons");
                    CheckKeyboardHeader(keyboard, toolbar, headerToggle, placement, output);
                    Check(!tookFocus, placement + ": neither toolbar nor keyboard activates during title bar changes");
                    IntPtr foreground = Native.ForegroundWindow;
                    toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
                    Check(!keyboard.IsVisible && !Native.WindowIsVisible(new WindowInteropHelper(keyboard).Handle)
                        && keyboard.WindowState == WindowState.Normal && toolbar.IsVisible,
                        placement + ": hide removes the keyboard without minimizing and leaves DragKey accessible");
                    Check(!headerToggle.IsEnabled, placement + ": the header button waits for the keyboard to become visible");
                    Check(settings.DragKeyPlacement == placement && settings.DragKeyPosition == savedToolbar
                        && settings.KeyboardPosition == savedKeyboard && settings.AutoClick && settings.Repeat,
                        placement + ": hiding preserves docking, window positions and autoclick preferences");
                    Check(System.Windows.Automation.AutomationProperties.GetName(toggle) == "Visa tangentbordet"
                        && toolbar.TargetAt(toggle.PointToScreen(new Point(toggle.ActualWidth / 2, toggle.ActualHeight / 2))) == DwellTarget.ToggleKeyboard,
                        placement + ": the visible resume icon exposes its action to dwell and accessibility");
                    if (placement == DragKeyPlacement.Top) Render(toolbar, Path.Combine(output, "dragkey-keyboard-hidden.png"));
                    Call(keyboard, "NotifyDesktopSession", 4);
                    Check(!Native.WindowIsVisible(new WindowInteropHelper(toolbar).Handle), placement + ": disconnecting also hides the independent resume toolbar");
                    Call(keyboard, "NotifyDesktopSession", 3); Pump();
                    Check(!keyboard.IsVisible && toolbar.IsVisible && Native.WindowIsVisible(new WindowInteropHelper(toolbar).Handle),
                        placement + ": reconnecting respects the user's hidden keyboard choice");
                    Call(keyboard, "ToggleAutoClick");
                    Check(!toggle.IsEnabled && toolbar.TargetAt(toggle.PointToScreen(new Point(toggle.ActualWidth / 2, toggle.ActualHeight / 2))) == DwellTarget.None,
                        placement + ": the highlighted show-keyboard button is disabled too when autoclick is paused");
                    Call(keyboard, "PerformDwell", DwellTarget.ToggleKeyboard);
                    Check(!keyboard.IsVisible, placement + ": a paused dwell cannot show the hidden keyboard");
                    Check(Field<TextBlock>(toolbar, "hiddenKeyboardStatus") is { IsVisible: true, Text: "Autoklick pausat" },
                        placement + ": DragKey shows the paused status when the keyboard is hidden");
                    if (placement == DragKeyPlacement.Top) Render(toolbar, Path.Combine(output, "dragkey-autoclick-paused.png"));
                    Call(keyboard, "PerformDwell", DwellTarget.AutoClick);
                    Call(keyboard, "PerformDwell", DwellTarget.ToggleKeyboard); Pump();
                    Native.GetWindowRect(new WindowInteropHelper(keyboard).Handle, out var after);
                    Check(keyboard.IsVisible && keyboard.WindowState == WindowState.Normal
                        && (Field<Border>(keyboard, "dragKeyDockHost").Child != null) == (placement != DragKeyPlacement.Floating)
                        && before.Left == after.Left && before.Top == after.Top && before.Right == after.Right && before.Bottom == after.Bottom,
                        placement + ": resume restores the same keyboard frame and its original docking");
                    var resumedForeground = Native.ForegroundWindow;
                    Check(!tookFocus && resumedForeground == foreground,
                        $"{placement}: hide, unlock and resume preserve the typing foreground (activated={tookFocus}, changed={resumedForeground != foreground})");
                    if (placement == DragKeyPlacement.Top) Render(keyboard, Path.Combine(output, "dragkey-keyboard-top.png"));
                    if (placement == DragKeyPlacement.Bottom) Render(keyboard, Path.Combine(output, "dragkey-keyboard-bottom.png"));
                    if (placement == DragKeyPlacement.Left) Render(keyboard, Path.Combine(output, "dragkey-keyboard-left.png"));
                    keyboard.GetType().GetField("mainWindowActionsLocked", Fields).SetValue(keyboard, true);
                    Call(keyboard, "ToggleKeyboardVisibility");
                    Check(keyboard.IsVisible, placement + ": an open dialog prevents hiding its keyboard owner");
                    keyboard.GetType().GetField("mainWindowActionsLocked", Fields).SetValue(keyboard, false);
                    Call(keyboard, "ToggleKeyboardVisibility");
                    var messageArguments = new object[] { new WindowInteropHelper(keyboard).Handle, (int)SingleInstance.RestoreMessage, IntPtr.Zero, IntPtr.Zero, false };
                    keyboard.GetType().GetMethod("FilterMainWindowCommands", Fields).Invoke(keyboard, messageArguments);
                    Check(keyboard.IsVisible && !Field<bool>(keyboard, "keyboardHidden"), placement + ": reopening SoftKey explicitly restores a hidden keyboard");
                    keyboard.WindowState = WindowState.Minimized; Pump();
                    Call(keyboard, "ToggleKeyboardVisibility"); Pump();
                    Check(keyboard.IsVisible && keyboard.WindowState == WindowState.Normal,
                        placement + ": one press also restores a previously minimized keyboard");
                    var handle = new WindowInteropHelper(keyboard).Handle;
                    Native.GetWindowRect(handle, out var atRest);
                    Check(WindowPositioning.TryWorkArea(atRest, out var area)
                        && toolbar.TargetAt(moveKeyboard.PointToScreen(new Point(moveKeyboard.ActualWidth / 2,
                            moveKeyboard.ActualHeight / 2))) == DwellTarget.MoveKeyboardEdge,
                        placement + ": the quick-move button is a dedicated dwell target");
                    var expected = VerticalWindowSnap.JumpToEdge(atRest, area);
                    void CheckMoveArtwork(Native.RECT destination)
                    {
                        bool toTop = destination.Top == area.Top;
                        var symbol = toTop ? DragKeySymbol.KeyboardToTop : DragKeySymbol.KeyboardToBottom;
                        string label = toTop ? "Flytta tangentbordet till överkanten" : "Flytta tangentbordet till nederkanten";
                        var dockIcon = Field<Border>(Field<DragKeyDockPreview>(keyboard, "dragKeyDockPreview"), "moveKeyboardEdge");
                        Check(((Image)((Viewbox)moveKeyboard.Content).Child).Source == DragKeySymbols.Image(symbol)
                            && ((Image)((Viewbox)dockIcon.Child).Child).Source == DragKeySymbols.Image(symbol)
                            && Equals(moveKeyboard.ToolTip, label)
                            && System.Windows.Automation.AutomationProperties.GetName(moveKeyboard) == label,
                            placement + ": the button and docking preview show the next destination");
                    }
                    CheckMoveArtwork(expected);
                    foreground = Native.ForegroundWindow;
                    moveKeyboard.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
                    Native.GetWindowRect(handle, out var moved);
                    Check(moved.Equals(expected) && Native.ForegroundWindow == foreground,
                        placement + ": one click moves to the screen edge without stealing typing focus");
                    CheckMoveArtwork(VerticalWindowSnap.JumpToEdge(moved, area));
                    Call(keyboard, "PerformDwell", DwellTarget.MoveKeyboardEdge); Pump();
                    Native.GetWindowRect(handle, out var movedAgain);
                    Check(movedAgain.Equals(VerticalWindowSnap.JumpToEdge(moved, area)) && movedAgain.Top != moved.Top,
                        placement + ": a second activation moves to the opposite edge");
                    if (movedAgain.Top != area.Top)
                    {
                        moveKeyboard.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
                    }
                    Native.GetWindowRect(handle, out var snapped);
                    Check(snapped.Top == area.Top && HasDesktopTitleBar(keyboard),
                        placement + ": quick move reaches the upper edge with the header visible");
                    headerToggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
                    Native.GetWindowRect(handle, out var compact);
                    Check(!HasDesktopTitleBar(keyboard) && keyboard.WindowStyle == WindowStyle.None
                        && compact.Top == area.Top && compact.Bottom < snapped.Bottom
                        && settings.KeyboardPosition?.Y == area.Top,
                        placement + ": hiding the header keeps the keyboard and its saved position at the upper edge");
                    foreground = Native.ForegroundWindow;
                    Call(keyboard, "PerformDwell", DwellTarget.ToggleKeyboardHeader); Pump();
                    Native.GetWindowRect(handle, out var restored);
                    Check(restored.Equals(snapped), placement + ": showing the header restores the upper-edge frame");
                    Check(Native.ForegroundWindow == foreground, placement + ": showing the header preserves typing focus");
                    if (placement == DragKeyPlacement.Right) CheckSmallKeyboard(keyboard, "desktop", output);
                }
                finally { keyboard.GetType().GetField("closeConfirmed", Fields).SetValue(keyboard, true); keyboard.Close(); }
            }
        }
        finally
        {
            Native.AdditionalInputGuard = previousGuard; Native.RequireActiveDesktop = previousDesktopRequirement;
            Directory.Delete(folder, true);
        }
    }

    static void KeyboardSpacing(string output)
    {
        string folder = Path.Combine(Path.GetTempPath(), "SoftKey-gap-check-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        // Older settings files had no spacing fields.
        File.WriteAllText(Path.Combine(folder, "settings.json"), "{\"DwellMs\":5000,\"DragKeyPlacement\":3,\"DragKeyTopPosition\":1}");
        var storage = new JsonFileStorage(folder);
        var previousGuard = Native.AdditionalInputGuard;
        Native.AdditionalInputGuard = () => false;
        var keyboard = new KeyboardWindow(storage);
        keyboard.EnablePreviewClose();
        try
        {
            ShowOffscreen(keyboard);
            var settings = Field<Settings>(keyboard, "cfg");
            var keys = Field<Dictionary<KeyDef, Button>>(keyboard, "btn");
            Button Key(string label) => keys.Single(pair => pair.Key.Label == label).Value;
            var a = Key("a");
            var backspace = Key("BkSp");
            var pause = Key("Pse");
            Check(backspace.ActualWidth > a.ActualWidth * 2
                && VisualTreeHelper.GetParent(backspace) == VisualTreeHelper.GetParent(Key("0"))
                && VisualTreeHelper.GetParent(pause) == VisualTreeHelper.GetParent(Key("F12"))
                && ((KeyDef)pause.Tag).Vk == 0x13 && ((KeyDef)backspace.Tag).Scan == 0x0E,
                "desktop Backspace is wider at the end of the number row and Pause keeps its input code in the function row");
            double originalSize = a.FontSize;
            var normalTemplate = a.Template;
            Check(settings.HorizontalKeyGap == 4 && settings.VerticalKeyGap == 4 && a.Margin == new Thickness(2),
                "older settings keep the previous spacing");

            KeyboardSettingsWindow Open()
            {
                var menu = Field<Button[]>(keyboard, "menuHeaders").Single(button => Equals(button.Content, "Tangentbord"));
                menu.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var submenu = Field<Border>(keyboard, "menuPanel");
                Descendants<Button>(submenu).Single(button => Equals(button.Content, "Inställningar…"))
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Pump();
                return Field<KeyboardSettingsWindow>(keyboard, "keyboardSettingsWin");
            }
            Button ActionButton(Window window, string label) => Descendants<Button>(window).Single(button => Equals(button.Content, label));
            void Select(Window window, string label) => ActionButton(window, label)
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            SoftKeyCheckBox Option(Window window, string label) => Descendants<SoftKeyCheckBox>(window)
                .Single(option => AutomationProperties.GetName(option) == label);
            RadioButton PlacementOption(Window window, string label) => Descendants<RadioButton>(window)
                .Single(option => AutomationProperties.GetName(option) == label);
            TabControl Tabs(Window window) => Descendants<TabControl>(window).Single();
            void OpenOtherSettings(Window window)
            {
                Tabs(window).SelectedIndex = 3;
                FinishTabTransition();
            }
            const string besideLabel = "Bredvid DragKey";
            const string aboveLabel = "Ovanför DragKey";
            const string signInLabel = "Använd även vid Windows-inloggning";
            void WaitForUi(Func<bool> ready)
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                while (!ready() && watch.Elapsed < TimeSpan.FromSeconds(2)) Pump();
            }

            var dialog = Open();
            Check(dialog is { IsVisible: true } && dialog.Owner == keyboard && !a.IsEnabled,
                "the settings menu opens an owned dialog without leaving typing active behind it");
            var h = Field<Slider>(dialog, "horizontal");
            var v = Field<Slider>(dialog, "vertical");
            var sample = Field<List<Button>>(dialog, "sampleKeys");
            var f = Field<Slider>(dialog, "fontSize");
            Button PreviewKey(string label) => sample.Single(key => (key.Tag is KeyDef def && def.Label == label) || Equals(key.Content, label));
            double HorizontalGap(Button left, Button right) => right.TranslatePoint(default, left).X - left.ActualWidth;
            double VerticalGap(Button upper, Button lower) => lower.TranslatePoint(default, upper).Y - upper.ActualHeight;
            void CheckGroups(Func<string, Button> find, string view)
            {
                Check(HorizontalGap(find("F4"), find("F5")) > HorizontalGap(find("F3"), find("F4"))
                    && HorizontalGap(find("F8"), find("F9")) > HorizontalGap(find("F7"), find("F8")),
                    view + " separates the function keys into three groups of four");
                Check(VerticalGap(find("Del"), find("Hme")) > VerticalGap(find("Ins"), find("Del"))
                    && VerticalGap(find("End"), find("PgU")) > VerticalGap(find("Hme"), find("End")),
                    view + " separates the navigation keys into three pairs");
            }
            CheckGroups(Key, "the desktop");
            CheckGroups(PreviewKey, "the layout preview");
            Check(new[] { "a", "å", "ä", "ö", "5" }.All(label => Key(label).FontWeight == FontWeights.Bold
                && PreviewKey(label).FontWeight == FontWeights.Bold && Key(label).Padding == new Thickness(0.5, 0, 0.5, 0)),
                "the desktop and preview use bold letters and digits with compact padding");
            var tabs = Tabs(dialog);
            var keyboardTab = (TabItem)tabs.Items[0];
            var suggestionsTab = (TabItem)tabs.Items[1];
            var secondaryTab = (TabItem)tabs.Items[2];
            var otherTab = (TabItem)tabs.Items[3];
            var compactOption = PlacementOption(dialog, besideLabel);
            Check(tabs.SelectedIndex == 0 && Equals(keyboardTab.Header, "Tangentbord")
                && Equals(suggestionsTab.Header, "Ordförslag")
                && Equals(secondaryTab.Header, "Sekundära tecken")
                && Equals(otherTab.Header, "Menyplacering") && h.IsVisible && !compactOption.IsVisible,
                "the keyboard tab opens first and leaves both menu options on the other tab");
            Border SelectionMark(TabItem tab) => (Border)tab.Template.FindName("SelectionMark", tab);
            Check(Math.Abs(keyboardTab.ActualWidth - otherTab.ActualWidth) <= 1
                && Math.Abs(keyboardTab.ActualWidth - suggestionsTab.ActualWidth) <= 1
                && Math.Abs(keyboardTab.ActualWidth - secondaryTab.ActualWidth) <= 1
                && SelectionMark(keyboardTab).IsVisible && !SelectionMark(suggestionsTab).IsVisible
                && !SelectionMark(secondaryTab).IsVisible && !SelectionMark(otherTab).IsVisible,
                "the tab strip has equal targets and marks only the selected tab");
            var applyButton = ActionButton(dialog, "Verkställ");
            Check(!applyButton.IsEnabled && applyButton.Opacity < 1, "Apply begins disabled and is visibly subdued");
            h.Value = 5;
            Check(applyButton.IsEnabled && applyButton.Opacity == 1, "changing a slider enables Apply");
            h.Value = 4;
            Check(!applyButton.IsEnabled, "restoring the last applied slider value disables Apply again");
            // Exercise the real hit test on an uncovered part of the desktop.
            foreach (var location in new[] { new Point(30, 65), new Point(480, 40), new Point(80, 320), new Point(620, 250) })
            {
                dialog.Left = location.X;
                dialog.Top = location.Y;
                Pump();
                var sampleCenter = otherTab.PointToScreen(new Point(otherTab.ActualWidth / 2, otherTab.ActualHeight / 2));
                if (Native.IsWindowAt(new Native.POINT { X = (int)sampleCenter.X, Y = (int)sampleCenter.Y }, new WindowInteropHelper(dialog).Handle)) break;
            }
            var tabCenter = otherTab.PointToScreen(new Point(otherTab.ActualWidth / 2, otherTab.ActualHeight / 2));
            Check((DwellTarget)Call(keyboard, "GetDwellTarget", new Native.POINT { X = (int)tabCenter.X, Y = (int)tabCenter.Y })
                == DwellTarget.SoftKeyControl, "the menu placement tab can be targeted by Autoclick");
            double previewBase = sample[0].FontSize;
            var roomy = sample.Single(key => Equals(key.Content, "a"));
            var tight = sample.Single(key => Equals(key.Content, "s"));
            var upper = sample.Single(key => Equals(key.Content, "q"));
            Border Face(Button key) => (Border)key.Template.FindName("KeyFace", key);
            Border Body(Button key) => (Border)key.Template.FindName("KeyEdge", key);
            var roomyFace = Face(roomy);
            var tightFace = Face(tight);
            var roomyBody = Body(roomy);
            var tightBody = Body(tight);
            Vector VisibleGaps() => new(
                tightBody.TranslatePoint(new Point(), roomyBody).X - roomyBody.ActualWidth,
                roomyFace.TranslatePoint(new Point(), Body(upper)).Y - Body(upper).ActualHeight - Body(upper).Margin.Bottom);
            h.Value = v.Value = 12;
            f.Value = 75;
            Pump();
            var compactStart = roomyBody.TranslatePoint(new Point(), roomy);
            Check(compactStart.X > 0 && compactStart.Y > 0
                && Math.Abs(compactStart.X - (roomy.ActualWidth - roomyBody.ActualWidth) / 2) < 1,
                "a roomy face stays centered inside its full button");
            var smallGaps = VisibleGaps();
            Check(Math.Abs(smallGaps.X - 9) < 1 && Math.Abs(smallGaps.Y - 9) < 1
                && Descendants<TextBlock>(dialog).Count(label => label.Text == "12 → 9 px") == 2,
                $"the visible gaps include the inset and follow the smaller text on both axes ({smallGaps})");
            tight.Content = "A label that must scale down";
            Pump();
            Check(tightBody.ActualWidth == tight.ActualWidth && tightBody.TranslatePoint(new Point(), tight).X == 0,
                "a key that needs its full slot to fit the legend keeps the original face");
            var longLegend = (ContentPresenter)((KeyboardKeyLegend)tightFace.Child).Child;
            var longBounds = longLegend.TransformToAncestor(tight).TransformBounds(new Rect(longLegend.RenderSize));
            Check(TextElement.GetFontSize(longLegend) < tight.FontSize
                && Math.Abs(longBounds.Width - longLegend.ActualWidth) < 0.2,
                "narrow legends use a smaller native font with no second scaling transform");
            tight.Content = "s";
            Pump();
            Check(tightBody.ActualWidth < tight.ActualWidth, "the face is recalculated if the current legend changes");
            f.Value = 125;
            Pump();
            Check(Math.Abs(sample[0].FontSize - previewBase * 1.25) < 0.01 && a.FontSize == originalSize,
                "the font slider changes the preview immediately before applying");
            var largeGaps = VisibleGaps();
            Check(Math.Abs(largeGaps.X - 12) < 1 && Math.Abs(largeGaps.Y - 12) < 1
                && roomyBody.ActualWidth == roomy.ActualWidth,
                "at 125 percent the visible gaps respect the upper limit and the face uses the full button");
            foreach (var (label, angle, name) in new[]
            {
                ("←", -90, "Vänsterpil"), ("→", 90, "Högerpil"), ("↑", 0, "Uppåtpil"), ("↓", 180, "Nedåtpil")
            })
            {
                var arrow = Key(label);
                var graphic = (Viewbox)arrow.Content;
                var path = (System.Windows.Shapes.Path)((Canvas)graphic.Child).Children[0];
                var previewArrow = sample.Single(key => System.Windows.Automation.AutomationProperties.GetName(key) == name);
                Check(System.Windows.Automation.AutomationProperties.GetName(arrow) == name
                    && path.RenderTransform is RotateTransform turn && turn.Angle == angle
                    && path.Stroke == arrow.Foreground && path.StrokeThickness == 2
                    && previewArrow.Content is Viewbox,
                    $"the keyboard and preview use a distinct directional icon for {name}");
            }
            Check(sample.Count == KeyboardLayout.Rows.Sum(row => row.Length) + KeyboardLayout.NavigationKeys.Length
                && sample.Single(key => Equals(key.Content, "Space")).ActualWidth > sample.Single(key => Equals(key.Content, "a")).ActualWidth * 3
                && sample.All(key => !key.IsEnabled), "the miniature represents the full layout and preserves key proportions without accepting input");
            var track = (System.Windows.Controls.Primitives.Track)h.Template.FindName("PART_Track", h);
            h.Value = 0;
            v.Value = 7;
            Pump();
            var decrement = Descendants<Button>(dialog).Single(button => Equals(button.ToolTip, "Minska horisontellt mellanrum"));
            Check(track.Value == 3 && v.Minimum == 3 && !decrement.IsEnabled
                && sample.All(key => key.Margin == new Thickness(2, 4, 2, 5)) && a.Margin == new Thickness(2),
                "horizontal and vertical changes update the simulator separately before applying");
            var increment = Descendants<Button>(dialog).Single(button => Equals(button.ToolTip, "Öka horisontellt mellanrum"));
            var center = increment.PointToScreen(new Point(increment.ActualWidth / 2, increment.ActualHeight / 2));
            var point = new Native.POINT { X = (int)center.X, Y = (int)center.Y };
            var target = (DwellTarget)Call(keyboard, "GetDwellTarget", point);
            Check(target == DwellTarget.SoftKeyControl, $"slider steps can be targeted by Autoclick ({target})");
            increment.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(h.Value == 4 && v.Value == 7 && sample[0].Margin == new Thickness(2, 4, 3, 5),
                "the step button moves its slider by one pixel");
            var dialogHandle = new WindowInteropHelper(dialog).Handle;
            Native.GetWindowRect(dialogHandle, out var initialDialogBounds);
            var fixedTargets = tabs.Items.Cast<TabItem>().Cast<FrameworkElement>()
                .Concat(new[] { ActionButton(dialog, "Avbryt"), applyButton, ActionButton(dialog, "OK") }).ToArray();
            Point[] Locations() => fixedTargets.Select(t => t.PointToScreen(default)).ToArray();
            var origins = Locations();
            int resizes = 0;
            void RecordTabSize(object sender, SizeChangedEventArgs change) => resizes++;
            dialog.SizeChanged += RecordTabSize;
            foreach (int index in new[] { 1, 2, 3 })
            {
                tabs.SelectedIndex = index;
                FinishTabTransition();
                Check(resizes == 0 && Locations().SequenceEqual(origins),
                    $"tab {index} keeps all seven HeadMouse targets in place");
                Render(dialog, Path.Combine(output, $"keyboard-settings-tab-{index}.png"));
            }
            var pendingMenuPlacement = PlacementOption(dialog, aboveLabel);
            Check(pendingMenuPlacement.IsVisible && !h.IsVisible
                && compactOption.ActualHeight >= 90 && pendingMenuPlacement.ActualHeight >= 90
                && Math.Abs(compactOption.ActualWidth - pendingMenuPlacement.ActualWidth) < 1
                && pendingMenuPlacement.TranslatePoint(default, compactOption).Y - compactOption.ActualHeight >= 8,
                "the menu options use separated full-width rows");
            Check(!SelectionMark(keyboardTab).IsVisible && SelectionMark(otherTab).IsVisible && applyButton.IsEnabled,
                "the selection marker follows the active tab and pending changes stay actionable across tabs");
            var preview = Descendants<KeyboardMenuPreview>(dialog).Single();
            var menuStrip = Field<Border>(preview, "menu");
            var toolStrip = Field<Border>(preview, "toolbar");
            var menuDeck = Field<Border>(preview, "deck");
            var artwork = (DrawingGroup)((DrawingBrush)menuDeck.Background).Drawing;
            var caps = artwork.Children.Skip(1).Cast<GeometryDrawing>().ToArray();
            var keyRows = caps.GroupBy(cap => cap.Geometry.Bounds.Top).OrderBy(row => row.Key).ToArray();
            Check(menuDeck.Child == null && caps.All(cap => cap.Geometry is RectangleGeometry)
                && caps.Count(cap => cap.Brush == SoftKeyKeyDesign.EnterFace) == 1
                && keyRows[3].Any(cap => cap.Brush == SoftKeyKeyDesign.EnterFace),
                "menu placement shows blank keycaps with a single blue Enter on the fourth row");
            Check(keyRows.Length == 6 && caps.Select(cap => cap.Geometry.Bounds.Height).Distinct().Count() == 1
                && keyRows.Select(row => row.Max(cap => cap.Geometry.Bounds.Right)).Distinct().Count() == 1
                && keyRows.Select(row => row.Count()).SequenceEqual(KeyboardLayout.DesktopRows.Select(row => row.Length + 1)),
                "all six rows have equal key heights and an aligned navigation key including the bottom row");
            var optionOrigin = pendingMenuPlacement.PointToScreen(default);
            Check(!preview.IsHitTestVisible && Canvas.GetTop(menuStrip) == Canvas.GetTop(toolStrip)
                && menuStrip.ActualWidth + toolStrip.ActualWidth < preview.ActualWidth,
                "menu preview starts beside the dock without overlapping or accepting clicks");
            pendingMenuPlacement.IsChecked = true;
            Check(menuStrip.HasAnimatedProperties == SystemParameters.ClientAreaAnimation,
                "only the preview animates and follows the Windows animation preference");
            Pump(55);
            compactOption.IsChecked = true;
            Pump(35);
            pendingMenuPlacement.IsChecked = true;
            WaitForUi(() => Canvas.GetTop(menuStrip) + menuStrip.ActualHeight <= Canvas.GetTop(toolStrip)
                && menuStrip.ActualWidth == preview.ActualWidth);
            Check(Canvas.GetTop(menuStrip) + menuStrip.ActualHeight <= Canvas.GetTop(toolStrip)
                && Canvas.GetTop(toolStrip) + toolStrip.Height <= Canvas.GetTop(menuDeck)
                && Canvas.GetTop(menuDeck) + menuDeck.Height <= preview.Height
                && menuStrip.ActualWidth == preview.ActualWidth && !settings.MenuAboveDragKey
                && pendingMenuPlacement.PointToScreen(default) == optionOrigin && Locations().SequenceEqual(origins),
                "rapid reversals finish above the dock without saving or moving controls");
            Render(dialog, Path.Combine(output, "keyboard-other-settings.png"));
            Check(WindowPositioning.TryWorkArea(initialDialogBounds, out var dialogWorkArea)
                && Native.MoveWithoutActivation(dialogHandle,
                    dialogWorkArea.Right - (initialDialogBounds.Right - initialDialogBounds.Left),
                    dialogWorkArea.Bottom - (initialDialogBounds.Bottom - initialDialogBounds.Top)),
                "the dialog can be moved to the lower right edge of its monitor");
            Pump();
            origins = Locations();
            tabs.SelectedIndex = 0;
            FinishTabTransition();
            Check(resizes == 0 && Locations().SequenceEqual(origins)
                && Native.GetWindowRect(dialogHandle, out var restoredBounds)
                && restoredBounds.Right <= dialogWorkArea.Right && restoredBounds.Bottom <= dialogWorkArea.Bottom,
                "a tab change at the monitor edge leaves the footer stationary and visible");
            Native.MoveWithoutActivation(dialogHandle, initialDialogBounds.Left, initialDialogBounds.Top);
            tabs.SelectedIndex = 1;
            Pump(35);
            tabs.SelectedIndex = 0;
            FinishTabTransition();
            dialog.SizeChanged -= RecordTabSize;
            Check(resizes == 0, "rapid tab changes never resize the keyboard settings window");
            Check(h.IsVisible && h.Value == 4 && v.Value == 7 && pendingMenuPlacement.IsChecked == true
                && !pendingMenuPlacement.IsVisible, "both tabs keep their pending changes while switching");
            Select(dialog, "Avbryt");
            Check(!dialog.IsVisible && settings.HorizontalKeyGap == 4 && settings.VerticalKeyGap == 4 && settings.KeyFontSizePercent == 100
                && a.FontSize == originalSize && a.IsEnabled && !settings.MenuAboveDragKey
                && HasDesktopTitleBar(keyboard),
                "cancelling keeps the live keyboard and preferences unchanged");

            dialog = Open();
            h = Field<Slider>(dialog, "horizontal");
            v = Field<Slider>(dialog, "vertical");
            f = Field<Slider>(dialog, "fontSize");
            h.Value = v.Value = 3;
            f.Value = 120;
            Pump();
            sample = Field<List<Button>>(dialog, "sampleKeys");
            Check(sample.All(key => key.Margin == new Thickness(2) && key.Template == normalTemplate
                && key.Template.FindName("KeyFace", key) is Border face && face.CornerRadius.Equals(new CornerRadius(7))
                && key.Template.FindName("KeyEdge", key) is Border edge && edge.CornerRadius.Equals(new CornerRadius(7))),
                "the simulator scales the selected minimum gaps at 120 percent and shows the shared rounded faces");
            var installedLayout = KeyboardLayoutSettings.ReadInstalled();
            Select(dialog, "Verkställ");
            WaitForUi(() => h.IsEnabled);
            var saved = storage.Load("settings.json", new Settings());
            var right = a.TranslatePoint(new Point(a.ActualWidth, 0), keyboard);
            var next = Key("s").TranslatePoint(new Point(), keyboard);
            var keyAbove = Key("q");
            var rowEdge = keyAbove.TranslatePoint(new Point(0, keyAbove.ActualHeight), keyboard);
            var nextRow = a.TranslatePoint(new Point(), keyboard);
            Check(dialog.IsVisible && saved.HasPersonalKeyboardLayout && KeyboardLayoutSettings.ReadInstalled() == installedLayout
                && saved.HorizontalKeyGap == 3 && saved.VerticalKeyGap == 3 && saved.KeyFontSizePercent == 120
                && saved.DwellMs == 5000 && Math.Abs(a.FontSize - originalSize * 1.2) < 0.01
                && Math.Abs(next.X - right.X - 4) < 1 && Math.Abs(nextRow.Y - rowEdge.Y - 4) < 1,
                "applying saves the desktop layout without changing sign-in settings or closing the dialog");
            Check(!ActionButton(dialog, "Verkställ").IsEnabled, "a successful save disables Apply until another change");
            Check(Field<Button[]>(keyboard, "menuHeaders").All(header => MatchesMenuTypography(header, a)),
                "Apply immediately scales all menu headers from the 120 percent letter keys");
            Select(dialog, "OK");
            WaitForUi(() => !dialog.IsVisible);
            Check(!dialog.IsVisible, "OK closes the settings dialog after a successful save");
            var installedDesktop = new KeyboardWindow(storage, false, null, useInstalledLayout: true);
            installedDesktop.EnablePreviewClose();
            Check(KeyboardLayoutSettings.From(Field<Settings>(installedDesktop, "cfg")) == new KeyboardLayoutSettings(3, 3, 120),
                "the installed desktop restores the personal layout after reopening");
            installedDesktop.Close();
            Check(a.InputHitTest(new Point(0.25, 0.25)) != null && Key("Enter").Background != Key("F1").Background
                && Key("F1").Background != a.Background && a.FontSize == Key("Enter").FontSize
                && keys.Where(pair => pair.Key.Label == "Sft").All(pair => pair.Value.Background == Key("Cap").Background),
                "rounded keys keep their corner targets, consistent legend size and distinct color groups");
            dialog = Open();
            Check(Field<Slider>(dialog, "horizontal").Value == 3 && Field<Slider>(dialog, "vertical").Value == 3
                && Field<Slider>(dialog, "fontSize").Value == 120, "reopening the dialog shows all three applied settings");
            Render(keyboard, Path.Combine(output, "keyboard-minimum-spacing.png"));

            OpenOtherSettings(dialog);
            var above = PlacementOption(dialog, aboveLabel);
            var beside = PlacementOption(dialog, besideLabel);
            var menu = Field<StackPanel>(keyboard, "menuLayer");
            var band = Field<Grid>(keyboard, "desktopHeaderBand");
            var dock = Field<Border>(keyboard, "dragKeyDockHost");
            var keyboardArea = Field<Grid>(keyboard, "keyboardKeyGrid");
            double beforeKeyHeight = keyboardArea.ActualHeight;
            var menuApply = ActionButton(dialog, "Verkställ");
            Check(beside.IsChecked == true && above.IsChecked == false && dock.Parent == band && !menuApply.IsEnabled,
                "older profiles show the menu beside a top-docked DragKey by default");
            above.IsChecked = true;
            Check(menuApply.IsEnabled, "changing only the menu placement enables Apply");
            beside.IsChecked = true;
            Check(!menuApply.IsEnabled, "restoring the menu placement disables Apply again");
            above.IsChecked = true;
            Select(dialog, "Verkställ");
            WaitForUi(() => above.IsEnabled);
            Check(above.IsEnabled && beside.IsChecked == false && HasDesktopTitleBar(keyboard)
                && menu.IsVisible && dock.Parent == Field<Grid>(keyboard, "dragKeyLayout")
                && dock.TranslatePoint(default, band).Y >= band.ActualHeight
                && Math.Abs(keyboardArea.ActualHeight - beforeKeyHeight) <= 1
                && storage.Load("settings.json", new Settings()).MenuAboveDragKey
                && KeyboardLayoutSettings.ReadInstalled() == installedLayout,
                "applying Above puts the menu on its own row without changing key height or sign-in settings");
            Render(keyboard, Path.Combine(output, "menu-above-dragkey.png"));
            dialog.Close();
            var handle = new WindowInteropHelper(keyboard).Handle;
            Native.GetWindowRect(handle, out var fullFrame);
            var headerToggle = Field<DragKeyButton>(Field<DragKeyWindow>(keyboard, "dragKeyWin"), "headerToggle");
            headerToggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump();
            Native.GetWindowRect(handle, out var compactFrame);
            Check(!HasDesktopTitleBar(keyboard) && keyboard.WindowStyle == WindowStyle.None && !menu.IsVisible && band.ActualHeight == 0
                && dock.IsVisible && compactFrame.Bottom - compactFrame.Top < fullFrame.Bottom - fullFrame.Top
                && Math.Abs(keyboardArea.ActualHeight - beforeKeyHeight) <= 1
                && AutomationProperties.GetName(headerToggle) == "Visa titelrad",
                "hiding the title also removes the Above menu row and preserves the dock and key height");
            CheckTitlelessFrame(keyboard, "titleless desktop with a hidden menu");
            Render(keyboard, Path.Combine(output, "menu-above-dragkey-hidden.png"));
            var restored = new KeyboardWindow(storage);
            restored.EnablePreviewClose();
            try
            {
                ShowOffscreen(restored);
                Check(!HasDesktopTitleBar(restored) && restored.WindowStyle == WindowStyle.None && !Field<StackPanel>(restored, "menuLayer").IsVisible
                    && Field<Settings>(restored, "cfg").MenuAboveDragKey,
                    "restarting restores both the Above placement and the hidden title bar");
            }
            finally { restored.Close(); }
            headerToggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump();
            Check(menu.IsVisible && HasDesktopTitleBar(keyboard)
                && Native.GetWindowRect(handle, out var restoredFrame) && restoredFrame.Equals(fullFrame),
                "restoring the title also brings back the Above menu at its original frame");
            dialog = Open();
            OpenOtherSettings(dialog);
            Check(PlacementOption(dialog, aboveLabel).IsChecked == true, "the menu placement remains selected after toggling the title bar");
            PlacementOption(dialog, besideLabel).IsChecked = true;
            Select(dialog, "OK");
            WaitForUi(() => !dialog.IsVisible);
            headerToggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump();
            Check(!HasDesktopTitleBar(keyboard) && keyboard.WindowStyle == WindowStyle.None && menu.IsVisible && dock.Parent == band
                && !storage.Load("settings.json", new Settings()).MenuAboveDragKey,
                "Beside keeps the menu visible alongside the toolbar in compact mode");
            dialog = Open();
            OpenOtherSettings(dialog);
            above = PlacementOption(dialog, aboveLabel);
            above.IsChecked = true;
            Select(dialog, "Verkställ");
            WaitForUi(() => above.IsEnabled);
            Check(!HasDesktopTitleBar(keyboard) && keyboard.WindowStyle == WindowStyle.None && !menu.IsVisible && dock.Parent != band,
                "changing to Above with the title already hidden also hides the menu immediately");
            beside = PlacementOption(dialog, besideLabel);
            beside.IsChecked = true;
            Select(dialog, "OK");
            WaitForUi(() => !dialog.IsVisible);
            Check(!HasDesktopTitleBar(keyboard) && keyboard.WindowStyle == WindowStyle.None && menu.IsVisible && dock.Parent == band,
                "switching back to Beside shows the menu without changing title-bar visibility");
            headerToggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump();

            var appliedLayout = KeyboardLayoutSettings.From(settings);
            Call(keyboard, "ChangeKeyboardLayout", new KeyboardLayoutSettings(4, 4, Settings.MaxKeyFontSizePercent));
            double oldWidth = keyboard.Width, oldHeight = keyboard.Height;
            keyboard.Height = keyboard.MinHeight;
            int menuChanges = 0;
            void CountMenuChanges(object sender, SizeChangedEventArgs e) => menuChanges++;
            menu.SizeChanged += CountMenuChanges;
            foreach (double width in new[] { 780, 755, 742, 725, keyboard.MinWidth, oldWidth })
            {
                menuChanges = 0;
                keyboard.Width = width;
                Pump();
                Check(menuChanges < 10 && (dock.Parent != band || dock.TranslatePoint(default, band).X >= menu.ActualWidth + 11)
                    && Field<Button[]>(keyboard, "menuHeaders").All(header => MatchesMenuTypography(header, a)),
                    $"the 125 percent menu settles without overlapping the top dock at width {width:F0} " +
                    $"(changes {menuChanges}, same row {dock.Parent == band}, gap {dock.TranslatePoint(default, band).X - menu.ActualWidth}, " +
                    $"menu {Field<Button[]>(keyboard, "menuHeaders")[0].FontSize}, letter {TextElement.GetFontSize(FindKeyContent(a))}, requested {a.FontSize})");
            }
            menu.SizeChanged -= CountMenuChanges;
            keyboard.Height = oldHeight;
            Call(keyboard, "ChangeKeyboardLayout", appliedLayout);
            Pump();
            Check(dock.Parent == band, "the toolbar returns beside the menu when there is room again");

            var sharingSettings = JsonSerializer.Deserialize<Settings>("{\"ShareKeyboardLayoutAtSignIn\":true}");
            var remembered = new KeyboardSettingsWindow(sharingSettings, true, (_, _, _) => Task.FromResult(true));
            Check(Option(remembered, signInLabel).IsChecked == true,
                "the installed keyboard settings dialog restores the saved sign-in choice");
            remembered.Close();

            var pending = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var requests = new List<(KeyboardLayoutSettings Layout, bool SignIn)>();
            var sharedSettings = new Settings();
            var sharedDialog = new KeyboardSettingsWindow(sharedSettings, true, (layout, signIn, _) =>
            {
                requests.Add((layout, signIn));
                layout.ApplyTo(sharedSettings);
                sharedSettings.ShareKeyboardLayoutAtSignIn = signIn;
                return pending.Task;
            }) { Owner = keyboard };
            var otherDialog = new Window { Owner = keyboard, Topmost = keyboard.Topmost, ShowActivated = false,
                ShowInTaskbar = false, Width = 240, Height = 160 };
            var settingsDialogField = typeof(KeyboardWindow).GetField("keyboardSettingsWin", Fields);
            settingsDialogField.SetValue(keyboard, sharedDialog);
            try
            {
                ShowOffscreen(sharedDialog);
                ShowOffscreen(otherDialog);
                Render(sharedDialog, Path.Combine(output, "keyboard-spacing.png"));
                var sharedTabs = Tabs(sharedDialog);
                var sharedFrame = (StackPanel)((Border)((StackPanel)sharedTabs.Parent).Parent).Parent;
                var fullWidth = sharedFrame.Width;
                sharedFrame.Width = 350;
                FinishTabTransition();
                var narrowSize = sharedDialog.RenderSize;
                var narrowOk = ActionButton(sharedDialog, "OK").PointToScreen(default);
                Check(sharedTabs.Items.Cast<TabItem>().Select(item => item.TranslatePoint(default, sharedTabs).Y).Distinct().Count() == 2,
                    "narrow keyboard settings use two rows of full-size tab targets");
                foreach (int i in new[] { 0, 1, 2, 3 })
                {
                    sharedTabs.SelectedIndex = i;
                    FinishTabTransition();
                    var visiblePage = Descendants<ScrollViewer>(sharedDialog).Single(view => view.IsVisible);
                    Check(sharedDialog.RenderSize == narrowSize && ActionButton(sharedDialog, "OK").PointToScreen(default) == narrowOk
                        && visiblePage.ScrollableWidth == 0, $"narrow tab {i} keeps OK in place without horizontal scrolling");
                    Render(sharedDialog, Path.Combine(output, $"keyboard-narrow-{i}.png"));
                }
                sharedTabs.SelectedIndex = 0;
                sharedFrame.Width = fullWidth;
                FinishTabTransition();
                Check(sharedTabs.Items.Cast<TabItem>().Select(item => item.TranslatePoint(default, sharedTabs).Y).Distinct().Count() == 1,
                    "widening restores the single keyboard tab row");
                var signIn = Option(sharedDialog, signInLabel);
                var sharedApply = ActionButton(sharedDialog, "Verkställ");
                Select(sharedDialog, "Verkställ");
                Check(signIn.IsChecked == false && !sharedApply.IsEnabled && requests.Count == 0,
                    "a clean Apply does not request a save");
                signIn.IsChecked = true;
                Check(sharedApply.IsEnabled, "changing only the sign-in checkbox enables Apply");
                signIn.IsChecked = false;
                Check(!sharedApply.IsEnabled, "undoing the sign-in checkbox change disables Apply");
                h = Field<Slider>(sharedDialog, "horizontal");
                v = Field<Slider>(sharedDialog, "vertical");
                f = Field<Slider>(sharedDialog, "fontSize");
                h.Value = v.Value = 3;
                f.Value = 75;
                Pump();
                Check(Field<List<Button>>(sharedDialog, "sampleKeys").All(key => key.Margin == new Thickness(1, 1, 2, 2)),
                    "a small font cannot take the gaps below three pixels");
                h.Value = v.Value = 8;
                Pump();
                Render(sharedDialog, Path.Combine(output, "keyboard-spacing-small-text.png"));
                h.Value = v.Value = 3;
                f.Value = 125;
                Pump();
                Render(sharedDialog, Path.Combine(output, "keyboard-spacing-minimum.png"));
                Select(sharedDialog, "Verkställ");
                WaitForUi(() => requests.Count == 1);
                KeyboardSettingsProgressWindow ActiveCover() => keyboard.OwnedWindows.OfType<KeyboardSettingsProgressWindow>().Single();
                var progress = ActiveCover();
                var keyboardContent = (UIElement)keyboard.Content;
                bool AboveCover(Window dialog) => Native.IsWindowAbove(new WindowInteropHelper(dialog).Handle,
                    new WindowInteropHelper(progress).Handle);
                bool CoversKeyboard()
                {
                    var keyboardHandle = new WindowInteropHelper(keyboard).Handle;
                    var progressHandle = new WindowInteropHelper(progress).Handle;
                    return Native.GetWindowRect(keyboardHandle, out var bounds)
                        && Native.GetWindowRect(progressHandle, out var cover)
                        && bounds.Left == cover.Left && bounds.Top == cover.Top
                        && bounds.Right == cover.Right && bounds.Bottom == cover.Bottom
                        && Native.IsWindowAbove(progressHandle, keyboardHandle);
                }
                Check(requests.Single() == (new KeyboardLayoutSettings(3, 3, 125), false)
                    && progress.IsVisible && !progress.ShowActivated && progress.Owner == keyboard
                    && !h.IsEnabled && !v.IsEnabled && !f.IsEnabled && !signIn.IsEnabled && !sharedApply.IsEnabled,
                    "a desktop save shows progress owned by the keyboard and prevents repeat input");
                var bar = Descendants<ProgressBar>(progress).Single();
                Check(bar.IsIndeterminate && !progress.AllowsTransparency && CoversKeyboard() && keyboardContent.Opacity == 0
                    && AboveCover(sharedDialog) && AboveCover(otherDialog),
                    "the opaque progress bar covers the topmost keyboard without covering either dialog");
                var segment = (Border)bar.Template.FindName("PART_GlowRect", bar);
                var start = segment.Margin.Left;
                keyboard.Width += 48;
                WaitForUi(CoversKeyboard);
                Call(keyboard, "StartTopmostEnforcement");
                Call(keyboard, "KeepSoftKeyOnTop");
                Pump(180);
                Check(CoversKeyboard() && keyboardContent.Opacity == 0 && segment.Margin.Left != start
                    && AboveCover(sharedDialog) && AboveCover(otherDialog),
                    "resizing and resetting SoftKey's topmost order leave the animated cover below both dialogs");
                Render(progress, Path.Combine(output, "keyboard-save-progress.png"));
                pending.SetResult(true);
                WaitForUi(() => !progress.IsVisible && signIn.IsEnabled);
                Check(sharedDialog.IsVisible && !progress.IsVisible && signIn.IsEnabled && !sharedApply.IsEnabled && keyboardContent.Opacity == 1,
                    "the desktop keyboard becomes visible again when the save completes");

                pending = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                signIn.IsChecked = true;
                settings.AlwaysOnTop = otherDialog.Topmost = sharedDialog.Topmost = keyboard.Topmost = false;
                Select(sharedDialog, "OK");
                WaitForUi(() => requests.Count == 2);
                progress = ActiveCover();
                Check(requests.Count == 2 && requests[1] == (new KeyboardLayoutSettings(3, 3, 125), true)
                    && progress.IsVisible && !signIn.IsEnabled,
                    "the checked choice requests sign-in settings and shows progress until Windows responds");
                Check(!progress.Topmost && CoversKeyboard() && AboveCover(sharedDialog) && AboveCover(otherDialog),
                    "the cover also sits below both dialogs when Always on top is disabled");
                Render(progress, Path.Combine(output, "keyboard-signin-save-progress.png"));
                pending.SetException(new InvalidOperationException("Ändringen avbröts i Windows."));
                WaitForUi(() => !progress.IsVisible && signIn.IsEnabled);
                Check(sharedDialog.IsVisible && !progress.IsVisible && keyboardContent.Opacity == 1 && signIn.IsEnabled && signIn.IsChecked == true
                    && sharedApply.IsEnabled && sharedSettings.ShareKeyboardLayoutAtSignIn
                    && h.IsEnabled && v.IsEnabled && f.IsEnabled && h.Value == 3 && v.Value == 3 && f.Value == 125
                    && Field<TextBlock>(sharedDialog, "error").Text == "Ändringen avbröts i Windows.",
                    "declining approval keeps the preview available for a retry");
                pending = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                Select(sharedDialog, "OK");
                WaitForUi(() => requests.Count == 3);
                progress = ActiveCover();
                pending.SetResult(true);
                WaitForUi(() => !sharedDialog.IsVisible);
                Check(requests.Count == 3 && !sharedDialog.IsVisible && !progress.IsVisible,
                    "a successful sign-in save closes progress and then closes the dialog from OK");
            }
            finally
            {
                settingsDialogField.SetValue(keyboard, null);
                otherDialog.Close();
                sharedDialog.Close();
            }
        }
        finally
        {
            keyboard.Close();
            Native.AdditionalInputGuard = previousGuard;
            Directory.Delete(folder, true);
        }
    }

    static bool MatchesMenuTypography(Control item, Button letter)
    {
        double dpi = VisualTreeHelper.GetDpi(letter).PixelsPerDip;
        double letterPixels = TextElement.GetFontSize(FindKeyContent(letter)) * dpi;
        return item.FontWeight == FontWeights.SemiBold
            && Math.Abs(item.FontSize * dpi - Math.Round(letterPixels * 1.08, MidpointRounding.AwayFromZero)) < 0.001;
    }

    static ContentPresenter FindKeyContent(DependencyObject visual)
    {
        if (visual is ContentPresenter content) return content;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(visual); i++)
            if (FindKeyContent(VisualTreeHelper.GetChild(visual, i)) is { } child) return child;
        return null;
    }

    static List<string> ClippedKeyLegends(KeyboardWindow keyboard)
    {
        var keys = Field<Dictionary<KeyDef, Button>>(keyboard, "btn").Values;
        var clipped = new List<string>();
        foreach (var key in keys)
        {
            if (key.Content is not string { Length: > 0 } legend) continue;
            var typeface = new Typeface(key.FontFamily, key.FontStyle, key.FontWeight, key.FontStretch);
            var dpi = VisualTreeHelper.GetDpi(key);
            var content = FindKeyContent(key);
            double actualSize = TextElement.GetFontSize(content);
            var text = new FormattedText(legend, System.Globalization.CultureInfo.CurrentUICulture,
                key.FlowDirection, typeface, actualSize, key.Foreground, null, TextFormattingMode.Display, dpi.PixelsPerDip);
            var bounds = content.TransformToAncestor(key).TransformBounds(new Rect(content.RenderSize));
            if (actualSize > key.FontSize + 0.51 / dpi.PixelsPerDip || text.Width > content.ActualWidth + 1 / dpi.DpiScaleX
                || bounds.Left < 0 || bounds.Right > key.ActualWidth || bounds.Bottom > key.ActualHeight)
                clipped.Add(legend);
        }
        return clipped;
    }

    static double Luminance(Brush brush)
    {
        var color = ((SolidColorBrush)brush).Color;
        static double Linear(byte value)
        {
            double s = value / 255.0;
            return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);
    }
    static double Contrast(double a, double b) => (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);

    static void CheckSmallKeyboard(KeyboardWindow keyboard, string mode, string output)
    {
        keyboard.Width = keyboard.MinWidth;
        keyboard.Height = keyboard.MinHeight;
        Pump();
        var clipped = ClippedKeyLegends(keyboard);
        Check(clipped.Count == 0, $"{mode}: legends fit at the smallest keyboard size ({string.Join(", ", clipped)})");
        var keys = Field<Dictionary<KeyDef, Button>>(keyboard, "btn").Values;

        var deck = Field<Grid>(keyboard, "keyboardKeyGrid");
        var tray = deck.Children.OfType<Border>().Single(border => border.Background is SolidColorBrush { Color.A: 255 });
        var surround = Luminance(tray.Background);
        Check(keys.All(key =>
            {
                bool isEsc = key.Tag is KeyDef { Label: "Esc" };
                bool isPrimaryOrAlpha = isEsc || key.Tag is KeyDef { Label: "Enter" or "Space" }
                    || (key.Tag is KeyDef def && !def.Mod && KeyboardLayout.IsPrintable(def));
                double separation = Math.Max(Contrast(surround, Luminance(key.Background)), Contrast(surround, Luminance(key.BorderBrush)));
                double minSeparation = isPrimaryOrAlpha ? 1.45 : 1.15;
                double minLegend = isEsc ? 4.5 : 7.0;
                return separation >= minSeparation && Contrast(Luminance(key.Background), Luminance(key.Foreground)) >= minLegend;
            }),
            mode + ": key surfaces and legends remain distinct at minimum size");
        Render(keyboard, Path.Combine(output, "keyboard-minimum-" + mode + ".png"));
    }

    static void DragKeyPower(string output)
    {
        string folder = Path.Combine(Path.GetTempPath(), "SoftKey-drag-power-" + Guid.NewGuid().ToString("N"));
        var storage = new JsonFileStorage(folder);
        storage.Save("settings.json", new Settings { AutoClick = true, DwellMs = 5000, DragKeyPlacement = DragKeyPlacement.Floating });
        var previousGuard = Native.AdditionalInputGuard;
        Native.AdditionalInputGuard = () => false;
        var keyboard = new KeyboardWindow(storage);
        bool closed = false;
        keyboard.Closed += (_, _) => closed = true;
        try
        {
            ShowOffscreen(keyboard);
            var toolbar = Field<DragKeyWindow>(keyboard, "dragKeyWin");
            var power = Field<DragKeyButton>(toolbar, "power");
            Point PowerPoint() => power.PointToScreen(new Point(power.ActualWidth / 2, power.ActualHeight / 2));
            foreach (var selected in Enum.GetValues<MouseAction>())
            {
                toolbar.Refresh(true, selected, dragging: true, actionsAvailable: false);
                Check(power.IsEnabled && toolbar.TargetAt(PowerPoint()) == DwellTarget.CloseSoftKey && !toolbar.IsMoveAreaAt(PowerPoint()),
                    selected + ": power stays a dedicated dwell action regardless of the mouse mode or an open dialog");
            }
            toolbar.Refresh(false, MouseAction.Left, false, true);
            Check(!power.IsEnabled && !toolbar.IsPowerAt(PowerPoint()) && ((Image)((Viewbox)power.Content).Child).Source == DragKeySymbols.Image(DragKeySymbol.Power, paused: true),
                "the power button uses paused artwork and has no dwell action with Autoclick off");
            Call(keyboard, "RefreshDragKey");
            Render(toolbar, Path.Combine(output, "dragkey-power.png"));

            Window Answer(Action request, bool confirmed, bool fromDwellTick = false)
            {
                Window owner = null;
                var timer = fromDwellTick ? Field<DispatcherTimer>(keyboard, "dwellTimer")
                    : new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
                var watchdog = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
                bool requested = !fromDwellTick, answered = false, timedOut = false;
                int modalTicks = 0;
                DwellTarget answerTarget = DwellTarget.None;
                void AnswerTick(object sender, EventArgs args)
                {
                    if (!requested) { requested = true; request(); return; }
                    if (Field<CloseConfirmationWindow>(keyboard, "closeConfirmation") is not { IsVisible: true } dialog) return;
                    if (fromDwellTick && ++modalTicks < 2) return;
                    owner = dialog.Owner;
                    var button = Descendants<Button>(dialog).Single(b => Equals(b.Content, confirmed ? "OK" : "Avbryt"));
                    if (fromDwellTick)
                    {
                        Point p = button.PointToScreen(new Point(button.ActualWidth / 2, button.ActualHeight / 2));
                        answerTarget = (DwellTarget)Call(keyboard, "GetDwellTarget", new Native.POINT { X = (int)p.X, Y = (int)p.Y });
                    }
                    answered = true;
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
                watchdog.Tick += (_, _) =>
                {
                    watchdog.Stop();
                    timedOut = true;
                    if (Field<CloseConfirmationWindow>(keyboard, "closeConfirmation") is { IsVisible: true } dialog)
                        dialog.DialogResult = false;
                };
                timer.Tick += AnswerTick;
                if (!fromDwellTick) timer.Start();
                watchdog.Start();
                try
                {
                    if (fromDwellTick) while (!answered && !timedOut) Pump(50);
                    else request();
                }
                finally
                {
                    timer.Tick -= AnswerTick;
                    if (!fromDwellTick) timer.Stop();
                    watchdog.Stop();
                }
                if (fromDwellTick) Check(!timedOut && modalTicks >= 2 && answerTarget == DwellTarget.SoftKeyControl,
                    "the real Autoclick timer keeps ticking in the confirmation and can reach its " + (confirmed ? "Close" : "Cancel") + " button");
                return owner;
            }

            Call(keyboard, "ToggleKeyboardVisibility"); Pump();
            var gestures = new MouseActionState(_ => true, _ => true, _ => true, _ => true);
            typeof(KeyboardWindow).GetField("mouseActions", Fields).SetValue(keyboard, gestures);
            gestures.Select(MouseAction.Drag);
            gestures.BeginWindowDrag();
            var pos = PowerPoint();
            Check((DwellTarget)Call(keyboard, "GetDwellTarget", new Native.POINT { X = (int)pos.X, Y = (int)pos.Y }) == DwellTarget.CloseSoftKey,
                "power takes precedence over the drop action while moving a window");
            Action dwellPower = () => Call(keyboard, "PerformDwell", DwellTarget.CloseSoftKey);
            var dismissed = Answer(dwellPower, confirmed: false, fromDwellTick: true);
            Check(dismissed == toolbar && !gestures.IsDragging && !closed && !keyboard.IsVisible && toolbar.IsVisible,
                "dwell cancels a drag and confirms from the reachable toolbar while the keyboard is hidden");

            Call(keyboard, "ToggleKeyboardVisibility"); Pump();
            Call(keyboard, "OpenDragKeySettings");
            var settings = Field<DragKeySettingsWindow>(keyboard, "dragKeySettingsWin");
            Check(settings is { IsVisible: true } && power.IsEnabled, "the power button stays enabled while DragKey settings are open");
            Action clickPower = () => power.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(Answer(clickPower, confirmed: false) == settings && settings.IsVisible
                && Field<bool>(keyboard, "mainWindowActionsLocked"), "cancelling the power action returns to the open settings dialog");
            Check(Answer(dwellPower, confirmed: true, fromDwellTick: true) != null && closed && !toolbar.IsVisible && !settings.IsVisible,
                "confirming the power action closes SoftKey, DragKey and its open settings");
        }
        finally
        {
            if (!closed) { keyboard.EnablePreviewClose(); keyboard.Close(); }
            Native.AdditionalInputGuard = previousGuard;
            Directory.Delete(folder, true);
        }
    }

    static bool HasDesktopTitleBar(Window window)
        => Field<UIElement>(window, "desktopTitleBar") is { Visibility: Visibility.Visible, IsVisible: true };

    static void CheckKeyboardHeader(KeyboardWindow keyboard, DragKeyWindow toolbar, DragKeyButton toggle,
        DragKeyPlacement placement, string output)
    {
        var handle = new WindowInteropHelper(keyboard).Handle;
        var settings = Field<Settings>(keyboard, "cfg");
        var menu = Field<StackPanel>(keyboard, "menuLayer");
        var keys = Field<FrameworkElement>(keyboard, "keyboardSurface");
        var dock = Field<Border>(keyboard, "dragKeyDockHost");
        Native.GetWindowRect(handle, out var before);
        bool atTopEdge = WindowPositioning.TryWorkArea(before, out var area) && before.Top == area.Top;
        double minimum = keyboard.MinHeight, keyHeight = keys.ActualHeight, savedHeight = settings.WindowHeight;
        var savedPosition = settings.KeyboardPosition;

        var titleBar = Field<StackPanel>(keyboard, "desktopTitleBar");
        var titleSurface = Field<Grid>(keyboard, "desktopTitleBarSurface");
        var minimizeButton = Field<Button>(keyboard, "desktopMinimizeButton");
        var closeButton = Field<Button>(keyboard, "desktopCloseButton");
        Check(HasDesktopTitleBar(keyboard)
            && Math.Abs(titleBar.ActualHeight - 37) <= 0.5
            && titleSurface.Background == SoftKeyPopupDesign.TitleBarSurface
            && Descendants<Button>(titleBar).Count() == 2
            && Math.Abs(minimizeButton.ActualWidth - 40) <= 0.5 && Math.Abs(minimizeButton.ActualHeight - 26) <= 0.5
            && Math.Abs(closeButton.ActualWidth - 46) <= 0.5 && Math.Abs(closeButton.ActualHeight - 36) <= 0.5
            && AutomationProperties.GetName(minimizeButton) == "Minimera"
            && AutomationProperties.GetName(closeButton) == "Stäng",
            placement + ": custom Varm Sten title bar renders with Minimize and Close buttons and no Maximize button");
        Point titleDragPoint = titleSurface.PointToScreen(new Point(titleSurface.ActualWidth / 2, titleSurface.ActualHeight / 2));
        Point minCenter = minimizeButton.PointToScreen(new Point(minimizeButton.ActualWidth / 2, minimizeButton.ActualHeight / 2));
        Point closeCenter = closeButton.PointToScreen(new Point(closeButton.ActualWidth / 2, closeButton.ActualHeight / 2));
        Check(Native.HitTestAt(new Native.POINT { X = (int)titleDragPoint.X, Y = (int)titleDragPoint.Y }, handle) == Native.HtCaption
            && Native.HitTestAt(new Native.POINT { X = (int)minCenter.X, Y = (int)minCenter.Y }, handle) == Native.HtClient
            && Native.HitTestAt(new Native.POINT { X = (int)closeCenter.X, Y = (int)closeCenter.Y }, handle) == Native.HtClient
            && WindowResizeGeometry.FromHitTest(Native.HitTestAt(new Native.POINT { X = (before.Left + before.Right) / 2, Y = before.Top + 1 }, handle)) == WindowResizeEdges.Top,
            placement + ": custom title bar exposes HTCAPTION drag area, HTCLIENT buttons, and top resize edge");
        Call(keyboard, "SetMainWindowActionsAvailable", false);
        Check(!minimizeButton.IsEnabled && !closeButton.IsEnabled,
            placement + ": locking main window actions disables custom title bar caption buttons");
        Call(keyboard, "SetMainWindowActionsAvailable", true);
        Check(minimizeButton.IsEnabled && closeButton.IsEnabled,
            placement + ": unlocking main window actions restores custom title bar caption buttons");
        if (placement == DragKeyPlacement.Top)
        {
            Render(keyboard, Path.Combine(output, "desktop-custom-titlebar.png"));
            minimizeButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            Check(keyboard.WindowState == WindowState.Minimized,
                "custom Minimize caption button minimizes the desktop keyboard window");
            keyboard.WindowState = WindowState.Normal; Pump();
            Native.GetWindowRect(handle, out before);

            var statusRow = (Border)((Grid)Field<TextBlock>(keyboard, "statusText").Parent).Parent;
            Point emptyStatusPoint = statusRow.PointToScreen(new Point(statusRow.ActualWidth * 0.75, statusRow.ActualHeight / 2));
            Native.POINT emptyNativePoint = new() { X = (int)emptyStatusPoint.X, Y = (int)emptyStatusPoint.Y };
            Call(keyboard, "SelectMouseAction", MouseAction.Drag);
            Check((DwellTarget)Call(keyboard, "GetDwellTarget", emptyNativePoint) != DwellTarget.MoveKeyboard
                && System.Windows.Input.Mouse.OverrideCursor == null && keyboard.Cursor == null,
                "visible title bar keeps empty surfaces non-draggable even with AutoClick + Left Drag selected");
            Call(keyboard, "CancelMouseAction");
        }

        Point button = toggle.PointToScreen(new Point(toggle.ActualWidth / 2, toggle.ActualHeight / 2));
        Check(toolbar.TargetAt(button) == DwellTarget.ToggleKeyboardHeader && !toolbar.IsMoveAreaAt(button),
            placement + ": the header button supports dwell and is separate from the toolbar drag area");
        void CheckHeaderArtwork(DragKeySymbol symbol)
        {
            var preview = Field<DragKeyDockPreview>(keyboard, "dragKeyDockPreview");
            var previewButton = Field<Border>(preview, "windowHeader");
            var expected = DragKeySymbols.Image(symbol);
            Check(((Image)((Viewbox)toggle.Content).Child).Source == expected
                && ((Image)((Viewbox)previewButton.Child).Child).Source == expected,
                placement + ": the button and docking preview show " + symbol);
        }
        CheckHeaderArtwork(DragKeySymbol.WindowHeader);
        var mouseMenu = Field<Button[]>(keyboard, "menuHeaders").Single(header => Equals(header.Content, "Mus"));
        mouseMenu.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var popup = Field<System.Windows.Controls.Primitives.Popup>(keyboard, "menuPopup");
        Check(popup.IsOpen, placement + ": the desktop menu is available before collapsing the header");
        toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
        Native.GetWindowRect(handle, out var compact);
        Check(!HasDesktopTitleBar(keyboard) && keyboard.WindowStyle == WindowStyle.None && menu.IsVisible && !popup.IsOpen
            && keyboard.IsVisible && keys.IsVisible && compact.Bottom - compact.Top < before.Bottom - before.Top
            && (atTopEdge ? compact.Top == before.Top : compact.Bottom == before.Bottom)
            && compact.Left == before.Left && compact.Right == before.Right,
            placement + ": the click removes the title bar, keeps the menu, and preserves the window anchor");
        CheckTitlelessFrame(keyboard, placement + " compact desktop");
        Check(Math.Abs(keys.ActualHeight - keyHeight) <= 1 && keyboard.MinHeight < minimum
            && Math.Abs(settings.WindowHeight - savedHeight) <= 1 && settings.KeyboardPosition == savedPosition
            && (dock.Child != null) == (placement != DragKeyPlacement.Floating),
            placement + ": compact mode preserves key size, saved full dimensions, and docking");
        Check(System.Windows.Automation.AutomationProperties.GetName(toggle) == "Visa titelrad",
            placement + ": accessibility exposes the action to show the title bar");
        CheckHeaderArtwork(DragKeySymbol.WindowHeaderHidden);
        mouseMenu.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(popup.IsOpen && popup.PlacementTarget == menu && Native.GetWindowRect(handle, out var menuOpenBounds)
            && menuOpenBounds.Equals(compact), placement + ": the menu opens without shifting the titleless window");
        Call(keyboard, "CloseMenu");
        if (placement == DragKeyPlacement.Top)
        {
            var band = Field<Grid>(keyboard, "desktopHeaderBand");
            Check(dock.Parent == band, "the titleless keyboard keeps the top dock in the menu band");
            Render(keyboard, Path.Combine(output, "dragkey-compact-keyboard.png"));
            var topSurface = toolbar.Surface.PointToScreen(new Point(toolbar.Surface.ActualWidth / 2, 1));
            Check(Native.HitTestAt(new Native.POINT { X = (int)topSurface.X, Y = (int)topSurface.Y }, handle) == Native.HtClient,
                "the compact toolbar receives pointer input up to its top edge");
            var originalSmall = settings.SmallDragKeyIcons;
            try
            {
                foreach (bool small in new[] { true, false })
                {
                    settings.SmallDragKeyIcons = small;
                    Call(keyboard, "ApplyDragKeyButtons");
                    keyboard.Width = keyboard.MinWidth;
                    Pump();
                    // At minimum width the normal toolbar may require a separate row below the menu.
                    double menuEnd = menu.TranslatePoint(new Point(menu.ActualWidth, 0), band).X;
                    var origin = dock.TranslatePoint(default, band);
                    bool fits = menuEnd + 12 + dock.ActualWidth + DragKeyDocking.TopInset <= band.ActualWidth;
                    Check(dock.IsVisible && origin.X >= 0 && origin.X + dock.ActualWidth <= band.ActualWidth + 0.5
                        && (fits ? dock.Parent == band && origin.X - menuEnd >= 12
                            : dock.Parent == Field<Grid>(keyboard, "dragKeyLayout") && origin.Y >= band.ActualHeight
                                && origin.Y + dock.ActualHeight <= keys.TranslatePoint(default, band).Y + 0.5),
                        $"the {(small ? "small" : "normal")} top dock fits {(fits ? "beside" : "below")} the menu at minimum width");
                }
            }
            finally
            {
                settings.SmallDragKeyIcons = originalSmall;
                Call(keyboard, "ApplyDragKeyButtons");
                Native.ResizeWithoutActivation(handle, compact.Left, compact.Top, compact.Right - compact.Left, compact.Bottom - compact.Top);
                Pump();
            }
            Call(keyboard, "ToggleWordMenu", new Point(0, 20));
            Check(popup.IsOpen && popup.PlacementTarget == Field<Border>(keyboard, "wordMenuAnchor"),
                "the word menu stays anchored to the keyboard in compact mode");
            Call(keyboard, "CloseMenu");

            var statusRowCompact = (Border)((Grid)Field<TextBlock>(keyboard, "statusText").Parent).Parent;
            var emptyTray = Field<Canvas>(keyboard, "suggestionViewport");
            var buttonsMap = Field<Dictionary<KeyDef, Button>>(keyboard, "btn");
            var keyButton = buttonsMap.First(entry => entry.Key.Label == "a").Value;
            Native.POINT Pt(Point p) => new() { X = (int)p.X, Y = (int)p.Y };
            Native.POINT emptyStatus = Pt(statusRowCompact.PointToScreen(new Point(statusRowCompact.ActualWidth * 0.75, statusRowCompact.ActualHeight / 2)));
            Native.POINT emptyTrayPt = Pt(emptyTray.PointToScreen(new Point(emptyTray.ActualWidth / 2, emptyTray.ActualHeight * 0.2)));
            Native.POINT keyPoint = Pt(keyButton.PointToScreen(new Point(keyButton.ActualWidth / 2, keyButton.ActualHeight / 2)));
            Native.POINT menuPoint = Pt(mouseMenu.PointToScreen(new Point(mouseMenu.ActualWidth / 2, mouseMenu.ActualHeight / 2)));
            var actions = Field<MouseActionState>(keyboard, "mouseActions");

            Check((DwellTarget)Call(keyboard, "GetDwellTarget", emptyStatus) != DwellTarget.MoveKeyboard,
                "compact keyboard does not move on empty surface without Left Drag");
            bool hadRightDrag = settings.RightDragEnabled;
            try
            {
                actions.Select(MouseAction.RightDrag);
                Check((DwellTarget)Call(keyboard, "GetDwellTarget", emptyStatus) != DwellTarget.MoveKeyboard,
                    "compact keyboard empty-surface move rejects Right Drag");
                Call(keyboard, "CancelMouseAction");

                Call(keyboard, "SelectMouseAction", MouseAction.Drag);
                Check((DwellTarget)Call(keyboard, "GetDwellTarget", emptyStatus) == DwellTarget.MoveKeyboard
                    && (DwellTarget)Call(keyboard, "GetDwellTarget", emptyTrayPt) == DwellTarget.MoveKeyboard
                    && (DwellTarget)Call(keyboard, "GetDwellTarget", keyPoint) != DwellTarget.MoveKeyboard
                    && (DwellTarget)Call(keyboard, "GetDwellTarget", menuPoint) != DwellTarget.MoveKeyboard
                    && System.Windows.Input.Mouse.OverrideCursor == null && keyboard.Cursor == null,
                    "titleless keyboard targets MoveKeyboard on empty surfaces with AutoClick + Left Drag without changing hover cursor");

                settings.AutoClick = false;
                Check((DwellTarget)Call(keyboard, "GetDwellTarget", emptyStatus) == DwellTarget.None,
                    "empty-surface move does not activate when AutoClick is off");
                settings.AutoClick = true;

                bool dragStarted = (bool)Call(keyboard, "BeginWindowDrag", keyboard, emptyStatus);
                Check(dragStarted && actions.IsWindowDragging
                    && System.Windows.Input.Mouse.OverrideCursor == System.Windows.Input.Cursors.SizeAll,
                    "starting the empty-surface drag switches the cursor to SizeAll only once drag begins");
                Call(keyboard, "UpdateWindowDrag", new Native.POINT { X = emptyStatus.X + 20, Y = emptyStatus.Y + 10 });
                Native.GetWindowRect(handle, out var draggedBounds);
                Check(!draggedBounds.Equals(compact), "dragging from an empty surface repositions the titleless keyboard");
                Call(keyboard, "FinishWindowDrag");
                Check(!actions.IsWindowDragging && System.Windows.Input.Mouse.OverrideCursor == null,
                    "finishing the empty-surface drag clears drag state and restores normal pointer");
            }
            finally
            {
                settings.RightDragEnabled = hadRightDrag;
                settings.AutoClick = true;
                if (actions.IsDragging || actions.Selected != MouseAction.Left) Call(keyboard, "CancelMouseAction");
                Native.ResizeWithoutActivation(handle, compact.Left, compact.Top, compact.Right - compact.Left, compact.Bottom - compact.Top);
                Pump();
            }
        }
        var foreground = Native.ForegroundWindow;
        Call(keyboard, "PerformDwell", DwellTarget.ToggleKeyboardHeader); Pump();
        Native.GetWindowRect(handle, out var after);
        Check(HasDesktopTitleBar(keyboard) && menu.IsVisible && after.Equals(before)
            && Math.Abs(keyboard.MinHeight - minimum) < 0.01,
            placement + ": a dwell restores the exact frame, menu and title bar");
        Check(Native.ForegroundWindow == foreground, placement + ": a dwell preserves the typing foreground");
        CheckHeaderArtwork(DragKeySymbol.WindowHeader);
        if (placement != DragKeyPlacement.Right) return;

        keyboard.Height = keyboard.MinHeight; Pump();
        double fullHeight = keyboard.ActualHeight;
        toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
        double compactHeight = keyboard.ActualHeight;
        Check(compactHeight < fullHeight, "a keyboard at its minimum height still becomes shorter in compact mode");
        keyboard.Height = compactHeight + 24; Pump();
        Call(keyboard, "SaveSettings");
        var storage = Field<JsonFileStorage>(keyboard, "storage");
        var saved = storage.Load("settings.json", new Settings());
        Check(Math.Abs(saved.WindowHeight - (fullHeight + 24)) <= 1,
            "resizing in compact mode saves the corresponding full keyboard height");
        toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
        Check(Math.Abs(keyboard.ActualHeight - saved.WindowHeight) <= 1,
            "restoring the header keeps the height added while compact");
        Native.ResizeWithoutActivation(handle, before.Left, before.Top, before.Right - before.Left, before.Bottom - before.Top);
        Pump();
    }

    static void ShowOffscreen(Window window)
    {
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = window.Top = -10000;
        window.Loaded += (_, _) => { window.Left = window.Top = -10000; };
        window.Show(); Pump();
    }

    static void CheckTitlelessFrame(Window window, string mode)
    {
        var handle = new WindowInteropHelper(window).Handle;
        double clientTop = window.PointToScreen(default).Y;
        Check(Native.GetWindowRect(handle, out var bounds) && Native.GetClientRect(handle, out var client)
            && client.Right - client.Left == bounds.Right - bounds.Left
            && client.Bottom - client.Top == bounds.Bottom - bounds.Top && Math.Abs(clientTop - bounds.Top) < 1,
            $"{mode}: SoftKey draws the whole titleless window (client {clientTop:0.##}, window {bounds.Top})");
        var edge = new Native.POINT { X = (bounds.Left + bounds.Right) / 2, Y = bounds.Top + 1 };
        int hit = Native.HitTestAt(edge, handle);
        Check(WindowResizeGeometry.FromHitTest(hit) == WindowResizeEdges.Top,
            $"{mode}: the top edge still supports resizing ({hit})");
        double scale = VisualTreeHelper.GetDpi(window).DpiScaleY;
        if (Field<TextBlock>(window, "statusText") is { } statusLabel)
        {
            var statusGrid = (Grid)statusLabel.Parent;
            var status = (Border)statusGrid.Parent;
            double gap = (bounds.Bottom - status.PointToScreen(new Point(0, status.ActualHeight)).Y) / scale;
            Check(gap >= 0 && gap <= 3.5, $"{mode}: the status row ends within 3.5 DIP of the bottom edge ({gap:0.##})");
        }
        else
        {
            var keyGrid = Field<Grid>(window, "keyboardKeyGrid");
            double gap = (bounds.Bottom - keyGrid.PointToScreen(new Point(0, keyGrid.ActualHeight)).Y) / scale;
            Check(gap >= 0 && gap <= 6.5, $"{mode}: the sign-in key deck ends cleanly near the bottom edge without a status bar ({gap:0.##})");
        }
        edge.Y = bounds.Bottom - 1;
        hit = Native.HitTestAt(edge, handle);
        Check(WindowResizeGeometry.FromHitTest(hit) == WindowResizeEdges.Bottom,
            $"{mode}: the compact bottom edge still supports resizing ({hit})");
        var origin = window.PointToScreen(default);
        foreach (var (message, value) in new[] { (Native.WmNcActivate, 1), (Native.WmNcActivate, 0), (Native.WmNcPaint, 1) })
        {
            object[] args = [handle, message, new IntPtr(value), IntPtr.Zero, false];
            Call(window, "FilterMainWindowCommands", args);
            Check((bool)args[4] && Native.GetWindowRect(handle, out var after) && after.Equals(bounds)
                && window.PointToScreen(default) == origin, $"{mode}: frame message {message:X} ({value}) keeps the titleless bounds and client origin");
        }
    }

    static void BottomDockProportions()
    {
        var folder = Directory.CreateTempSubdirectory("SoftKey-bottom-dock-");
        var storage = new JsonFileStorage(folder.FullName);
        var previousGuard = Native.AdditionalInputGuard;
        Native.AdditionalInputGuard = () => false;
        KeyboardWindow keyboard = null;
        try
        {
            foreach (bool small in new[] { false, true })
            {
                storage.Save("settings.json", new Settings
                {
                    AutoClick = false, AlwaysOnTop = false, DragKeyPlacement = DragKeyPlacement.Floating,
                    SmallDragKeyIcons = small, WindowWidth = 860, WindowHeight = 330,
                    HideKeyboardTitleBar = small
                });
                KeyboardWindow Open()
                {
                    var window = new KeyboardWindow(storage) { ShowInTaskbar = false };
                    window.EnablePreviewClose();
                    window.Show();
                    Pump();
                    return window;
                }
                keyboard = Open();
                Native.RECT Frame()
                {
                    if (!Native.GetWindowRect(new WindowInteropHelper(keyboard).Handle, out var bounds))
                        throw new Exception("Cannot read keyboard frame");
                    return bounds;
                }
                var layout = Field<Grid>(keyboard, "dragKeyLayout");
                var cfg = Field<Settings>(keyboard, "cfg");
                var letter = Field<Dictionary<KeyDef, Button>>(keyboard, "btn").First(p => p.Key.Label == "a").Value;
                var keys = Field<Grid>(keyboard, "keyboardKeyGrid");
                var original = Frame();
                var originalSize = keys.RenderSize;
                var originalLetter = letter.RenderSize;
                var originalFont = letter.FontSize;
                var savedHeight = cfg.WindowHeight;
                if (!WindowPositioning.TryWorkArea(original, out var area)) throw new Exception("Missing work area");
                bool enoughSpace = area.Bottom - area.Top >= original.Bottom - original.Top + 60 * VisualTreeHelper.GetDpi(keyboard).DpiScaleY;
                bool Preserved() => Math.Abs(keys.ActualWidth - originalSize.Width) <= 1
                    && Math.Abs(keys.ActualHeight - originalSize.Height) <= 1
                    && Math.Abs(letter.ActualHeight - originalLetter.Height) <= 1
                    && Math.Abs(letter.FontSize - originalFont) < 0.2;
                var target = layout.PointToScreen(new Point(layout.ActualWidth / 2, layout.ActualHeight - 8));
                void Preview()
                {
                    Call(keyboard, "PreviewDragKeyBounds", new Rect(target, new Size(45, 28)));
                    Pump();
                }
                keyboard.GetType().GetField("manualDragKeyMove", Fields).SetValue(keyboard, true);
                Preview();
                var expanded = Frame();
                Check(Field<DragKeyPlacement>(keyboard, "dragKeyPreviewPlacement") == DragKeyPlacement.Bottom
                    && Math.Abs(expanded.Bottom - original.Bottom) <= 1 && expanded.Top >= area.Top
                    && cfg.WindowHeight == savedHeight && (!enoughSpace || (expanded.Top < original.Top && Preserved())),
                    $"bottom preview grows upward without shrinking keys or saving the frame (small {small}, deck {originalSize} to {keys.RenderSize}, A {originalLetter} to {letter.RenderSize})");
                Preview();
                Check(Frame().Equals(expanded), "a stationary bottom drag does not repeatedly grow the preview");
                Call(keyboard, "ClearDragKeyDockPreview");
                Pump();
                Check(Frame().Equals(original) && Preserved(), "canceling the bottom preview restores the exact frame and key size");
                Preview();
                keyboard.GetType().GetField("manualDragKeyMove", Fields).SetValue(keyboard, false);
                Call(keyboard, "SetDragKeyPlacementAt", DragKeyPlacement.Bottom, 0.5, null);
                Pump();
                Check(Frame().Equals(expanded) && (!enoughSpace || Preserved()),
                    $"committing the bottom preview keeps its frame and deck ({keys.RenderSize})");
                Call(keyboard, "SetDragKeyPlacement", DragKeyPlacement.Floating);
                Pump();
                Check(Frame().Equals(original) && Preserved(), "undocking restores the original floating layout");
                Call(keyboard, "ApplyDragKeyPlacementFromSettings", DragKeyPlacement.Top);
                Pump();
                var topSize = keys.RenderSize;
                Call(keyboard, "ApplyDragKeyPlacementFromSettings", DragKeyPlacement.Bottom);
                Pump();
                Check(!enoughSpace || Math.Abs(keys.ActualHeight - topSize.Height) <= 1,
                    $"moving from the menu band to the bottom preserves the deck ({topSize} to {keys.RenderSize})");
                cfg.SmallDragKeyIcons = !small;
                Call(keyboard, "ApplyDragKeyPlacementFromSettings", DragKeyPlacement.Bottom);
                Pump();
                Check(!enoughSpace || Math.Abs(keys.ActualHeight - topSize.Height) <= 1,
                    "switching the bottom toolbar size accounts for its new row height");
                var docked = Frame();
                var dockedSize = keys.RenderSize;
                keyboard.CloseForDesktopTransition();
                keyboard = Open();
                var restored = Field<Grid>(keyboard, "keyboardKeyGrid");
                Check(Math.Abs(restored.ActualHeight - dockedSize.Height) <= 1 && Frame().Equals(docked),
                    $"a bottom dock survives restart without growth (small {small}, deck {dockedSize} to {restored.RenderSize})");
                Call(keyboard, "ApplyDragKeyPlacementFromSettings", DragKeyPlacement.Floating);
                Pump();
                Check(!enoughSpace || Math.Abs(restored.ActualHeight - dockedSize.Height) <= 1,
                    "undocking after restart preserves the restored key height");

                var handle = new WindowInteropHelper(keyboard).Handle;
                Native.MoveWithoutActivation(handle, original.Left, area.Top);
                Pump();
                var atTop = Frame();
                layout = Field<Grid>(keyboard, "dragKeyLayout");
                target = layout.PointToScreen(new Point(layout.ActualWidth / 2, layout.ActualHeight - 8));
                keyboard.GetType().GetField("manualDragKeyMove", Fields).SetValue(keyboard, true);
                Preview();
                target = layout.PointToScreen(new Point(layout.ActualWidth / 2, layout.ActualHeight - 8));
                Preview();
                Check(Frame().Top == area.Top && Frame().Bottom <= area.Bottom
                    && Field<DragKeyPlacement>(keyboard, "dragKeyPreviewPlacement") == DragKeyPlacement.Bottom
                    && (!enoughSpace || Frame().Bottom > atTop.Bottom),
                    "at the upper edge the preview grows downward and also accepts the new bottom row");
                keyboard.GetType().GetField("manualDragKeyMove", Fields).SetValue(keyboard, false);
                Call(keyboard, "ClearDragKeyDockPreview");
                Pump();
                Check(Frame().Equals(atTop), "cancel at the upper edge restores the keyboard without drift");

                Native.ResizeWithoutActivation(handle, original.Left, area.Top, original.Right - original.Left, area.Bottom - area.Top);
                Pump();
                var full = Frame();
                Call(keyboard, "ApplyDragKeyPlacementFromSettings", DragKeyPlacement.Bottom);
                Pump();
                Check(Frame().Top >= area.Top && Frame().Bottom <= area.Bottom, "the bottom toolbar respects the work area when no extra height is available");
                Call(keyboard, "ApplyDragKeyPlacementFromSettings", DragKeyPlacement.Floating);
                Pump();
                Check(Frame().Equals(full), "a constrained dock never subtracts height that was not added");
                keyboard.CloseForDesktopTransition();
                keyboard = null;
            }
        }
        finally
        {
            keyboard?.CloseForDesktopTransition();
            Native.AdditionalInputGuard = previousGuard;
            folder.Delete(true);
        }
    }

    static void DragKeySettings(string output)
    {
        string folder = Path.Combine(Path.GetTempPath(), "SoftKey-drag-options-" + Guid.NewGuid().ToString("N"));
        var storage = new JsonFileStorage(folder);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "settings.json"),
            "{\"DwellMs\":5000,\"AlwaysOnTop\":false,\"DragKeyPlacement\":1,\"LeftDragEnabled\":false,\"MiddleDragEnabled\":true}");
        var previousGuard = Native.AdditionalInputGuard;
        Native.AdditionalInputGuard = () => false;
        var keyboard = new KeyboardWindow(storage);
        var events = new List<string>();
        bool acceptRelease = true;
        var mouse = new MouseActionState(mode => { events.Add(mode == 2 ? "right click" : "click"); return true; },
            down => { events.Add(down ? "left down" : "left up"); return true; },
            down => { events.Add(down ? "middle down" : "middle up"); return down || acceptRelease; },
            down => { events.Add(down ? "right down" : "right up"); return down || acceptRelease; });
        keyboard.GetType().GetField("mouseActions", Fields).SetValue(keyboard, mouse);

        DragKeySettingsWindow Open()
        {
            var header = Field<Button[]>(keyboard, "menuHeaders").Single(button => Equals(button.Content, "Mus"));
            header.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var panel = Field<Border>(keyboard, "menuPanel");
            Descendants<Button>(panel).Single(button => (string)button.Content == "Dragkey…")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump();
            return Field<DragKeySettingsWindow>(keyboard, "dragKeySettingsWin");
        }
        static Button Command(Window dialog, string label) => Descendants<Button>(dialog).Single(button => Equals(button.Content, label));
        try
        {
            ShowOffscreen(keyboard);
            Field<DispatcherTimer>(keyboard, "dwellTimer").Stop();
            var toolbar = Field<DragKeyWindow>(keyboard, "dragKeyWin");
            var leftIcon = Field<DragKeyButton>(toolbar, "drag");
            var rightIcon = Field<DragKeyButton>(toolbar, "rightDrag");
            var middleIcon = Field<DragKeyButton>(toolbar, "middleDrag");
            Check(leftIcon.IsVisible && !rightIcon.IsVisible && middleIcon.IsVisible,
                "old middle-only settings are kept and left drag is restored as a permanent button");
            Check(DragKeyIconsFit(toolbar), "normal DragKey artwork has equal visual size, centered with clearance");
            CheckKeyboardIconSeparation();
            CheckPauseBars();
            var dialog = Open();
            SoftKeyCheckBox Choice(string name) => Descendants<SoftKeyCheckBox>(dialog).Single(box =>
                System.Windows.Automation.AutomationProperties.GetName(box) == name);
            RadioButton SizeChoice(string name) => Descendants<RadioButton>(dialog).Single(button =>
                button.GroupName == "DragKeySize" && System.Windows.Automation.AutomationProperties.GetName(button) == name);
            RadioButton PlacementChoice(string name) => Descendants<RadioButton>(dialog).Single(button =>
                button.GroupName == "DragKeyPlacement" && System.Windows.Automation.AutomationProperties.GetName(button) == name);
            var initialButtonSize = leftIcon.RenderSize;
            static bool UsesIconSize(Viewbox icon, bool small) => icon.Child is DragKeyIconImage artwork
                && artwork.PreferCompactArtwork == small
                && icon.Width == (small ? DragKeyButton.SmallDesktopIconSize : DragKeyButton.DesktopIconSize)
                && icon.Height == icon.Width;
            var dkTabs = Field<TabControl>(dialog, "tabs");
            Check(dkTabs.SelectedIndex == 0
                && dkTabs.Items.Cast<TabItem>().Select(t => t.Header).SequenceEqual(new object[] { "Placering", "Panel & knappar", "Mellanrum" })
                && Descendants<RadioButton>(dialog).Count(button => button.GroupName == "DragKeySize") == 2
                && Descendants<RadioButton>(dialog).Count(button => button.GroupName == "DragKeyPlacement") == 5
                && PlacementChoice("Vänster").IsChecked == true
                && UsesIconSize((Viewbox)leftIcon.Content, false), "older profiles start on the Placering tab with all 5 placement choices and left placement");
            var sizeApply = Command(dialog, "Verkställ");
            sizeApply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(!sizeApply.IsEnabled && dialog.IsVisible, "DragKey Apply begins disabled and does not close or save the clean dialog");
            var diagram = Field<DragKeyPlacementPreview>(dialog, "placementPreview");
            var bottomChoice = PlacementChoice("Nedanför");
            var bottomOrigin = bottomChoice.PointToScreen(default);
            var bottomInDialog = bottomChoice.TranslatePoint(default, dialog);
            var applyOrigin = sizeApply.PointToScreen(default);
            var initialDialogSize = dialog.RenderSize;
            bottomChoice.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseEnterEvent });
            Check(diagram.Hovered == DragKeyPlacement.Bottom && !diagram.IsHitTestVisible
                && !sizeApply.IsEnabled && PlacementChoice("Vänster").IsChecked == true,
                "hover draws a non-interactive silhouette without selecting or applying");
            Render(dialog, Path.Combine(output, "dragkey-settings-hover.png"));
            static int CountImages(Drawing drawing) => drawing switch
            {
                ImageDrawing => 1,
                DrawingGroup group => group.Children.Sum(CountImages),
                _ => 0
            };
            Check(CountImages(VisualTreeHelper.GetDrawing(diagram)) == 11,
                "the side preview draws the keyboard and all ten enabled icons in both columns");
            bottomChoice.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseLeaveEvent });
            Check(diagram.Hovered == null, "leaving the placement target removes the silhouette");
            PlacementChoice("Nedanför").IsChecked = true;
            Check(sizeApply.IsEnabled && Field<TextBlock>(dialog, "previewBadgeText").Text.StartsWith("Nedanför"),
                "selecting Nedanför updates the live preview and enables Apply");
            Pump(185);
            Render(dialog, Path.Combine(output, "dragkey-settings-turn.png"));
            Check(bottomChoice.PointToScreen(default) == bottomOrigin && dialog.RenderSize == initialDialogSize
                && storage.Load("settings.json", new Settings()).DragKeyPlacement == DragKeyPlacement.Left,
                "the animated preview keeps placement targets stationary and leaves the saved placement alone");
            PlacementChoice("Höger").IsChecked = true;
            Pump(40);
            PlacementChoice("Vänster").IsChecked = true;
            Pump(800);
            Check(Math.Abs(Math.IEEERemainder(diagram.Position - 3, 4)) < .001 && diagram.Hovered == null,
                "rapid placement changes settle at the last selected side");
            Check(!sizeApply.IsEnabled, "undoing a DragKey placement change disables Apply");
            dkTabs.SelectedIndex = 1;
            FinishTabTransition();
            Check(SizeChoice("Normal").IsChecked == true, "the Panel & knappar tab starts with Normal selected for older profiles");
            Check(dialog.RenderSize == initialDialogSize && sizeApply.PointToScreen(default) == applyOrigin,
                "Panel & knappar keeps the frame and Apply at the same screen coordinates");
            Choice(DragKeyWindow.MiddleDragLabel).IsChecked = false;
            Choice(DragKeyWindow.RightDragLabel).IsChecked = true;
            FinishTabTransition();
            Render(dialog, Path.Combine(output, "dragkey-settings-panel-normal.png"));
            Choice(DragKeyWindow.RightDragLabel).IsChecked = false;
            Choice(DragKeyWindow.MiddleDragLabel).IsChecked = true;
            SizeChoice("Liten").IsChecked = true;
            Check(sizeApply.IsEnabled, "changing DragKey size enables Apply");
            SizeChoice("Normal").IsChecked = true;
            Check(!sizeApply.IsEnabled, "undoing a DragKey size change disables Apply");
            var small = SizeChoice("Liten");
            dialog.Topmost = true;
            Pump();
            var point = small.PointToScreen(new Point(small.ActualWidth / 2, small.ActualHeight / 2));
            var dwellPoint = new Native.POINT { X = (int)point.X, Y = (int)point.Y };
            var target = (DwellTarget)Call(keyboard, "GetDwellTarget", dwellPoint);
            Check(target == DwellTarget.SoftKeyControl && DesktopDwellTargets.FindLocal(dwellPoint, null)
                is ValueTuple<DependencyObject, object> local && local.Item1 == small,
                $"the whole size choice is a dwell target ({target})");
            Call(small, "OnClick");
            var previewStage = Field<Border>(dialog, "previewStage");
            var previewIcons = Descendants<Button>(previewStage).Select(key => (Viewbox)key.Content).ToArray();
            Check(SizeChoice("Normal").IsChecked == false
                && previewIcons.Length >= 8
                && previewIcons.All(icon => UsesIconSize(icon, true)),
                "the two radio choices are exclusive and the small preview uses the compact glyphs at 20 DIP");
            dkTabs.SelectedIndex = 2;
            FinishTabTransition();
            Check(Descendants<TextBlock>(Field<Border>(dialog, "spacingStage")).First().Text == "2 px",
                "Small shows the effective compact gap below the toolbar");
            dkTabs.SelectedIndex = 0;
            var frame = (StackPanel)((Border)((StackPanel)dkTabs.Parent).Parent).Parent;
            double originalWidth = frame.Width;
            frame.Width = 350;
            FinishTabTransition();
            Check(Descendants<RadioButton>(dialog).Count(b => b.GroupName == "DragKeyPlacement" && b.IsVisible
                    && b.ActualHeight >= 34 && b.ActualWidth >= 80) == 5 && PlacementChoice("Vänster").IsChecked == true,
                "narrow placement view retains five full size targets and the current selection");
            Render(dialog, Path.Combine(output, "dragkey-settings-narrow.png"));
            dkTabs.SelectedIndex = 2;
            FinishTabTransition();
            Render(dialog, Path.Combine(output, "dragkey-settings-spacing-narrow.png"));
            Check(Descendants<Button>(dialog).Count(b => b.IsVisible && b.Content is string text
                && text.StartsWith("Standard\n") && b.ActualHeight >= 42) == 2,
                "both narrow spacing presets keep their names and values on separate lines");
            dkTabs.SelectedIndex = 0;
            frame.Width = originalWidth;
            FinishTabTransition();
            // A taller narrow layout can move the entire window up to stay in the work area.
            void CheckRestoredPlacement()
            {
                var restored = bottomChoice.TranslatePoint(default, dialog);
                Check(dialog.RenderSize == initialDialogSize && bottomChoice.IsVisible && restored == bottomInDialog
                    && PlacementChoice("Vänster").IsChecked == true,
                    $"widening restores the placement target within the dialog (expected {bottomInDialog}, got {restored}, size {dialog.RenderSize})");
            }
            CheckRestoredPlacement();

            var hwnd = new WindowInteropHelper(dialog).Handle;
            Check(Native.GetWindowRect(hwnd, out var bounds), "DragKey dialog bounds are available");
            Check(WindowPositioning.TryWorkArea(bounds, out var area)
                && Native.MoveWithoutActivation(hwnd, bounds.Left, area.Bottom - (bounds.Bottom - bounds.Top)),
                "DragKey dialog can be moved to the bottom of the work area");
            Pump();
            frame.Width = 350;
            FinishTabTransition();
            Check(Native.GetWindowRect(hwnd, out var narrowBounds)
                && narrowBounds.Top >= area.Top && narrowBounds.Bottom <= area.Bottom,
                "the taller narrow DragKey dialog stays inside the work area");
            frame.Width = originalWidth;
            FinishTabTransition();
            CheckRestoredPlacement();
            Command(dialog, "Avbryt").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            Check(!storage.Load("settings.json", new Settings()).SmallDragKeyIcons && UsesIconSize((Viewbox)leftIcon.Content, false),
                "cancelling the size choice keeps the stored and live sizes");
            dialog = Open();
            dkTabs = Field<TabControl>(dialog, "tabs");
            dkTabs.SelectedIndex = 1;
            FinishTabTransition();
            Check(dialog.IsVisible && Descendants<SoftKeyCheckBox>(dialog).Count() == 2
                && Choice(DragKeyWindow.RightDragLabel).IsChecked == false && Choice(DragKeyWindow.MiddleDragLabel).IsChecked == true,
                "Mus → Dragkey offers independent right and middle drag options");
            var keys = Field<Dictionary<KeyDef, Button>>(keyboard, "btn");
            Check(keys.Values.All(button => !button.IsEnabled) && Field<Button[]>(keyboard, "sugg").All(button => !button.IsEnabled),
                "Dragkey settings disable typing and word suggestions");
            Choice(DragKeyWindow.MiddleDragLabel).IsChecked = false;
            Check(Command(dialog, "Verkställ").IsEnabled, "both optional drag buttons can be disabled");
            Command(dialog, "Verkställ").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            Check(dialog.IsVisible && !Command(dialog, "Verkställ").IsEnabled && leftIcon.IsVisible && !rightIcon.IsVisible && !middleIcon.IsVisible,
                "DragKey Apply keeps the dialog open and saves both optional buttons off");
            dkTabs.SelectedIndex = 0;
            FinishTabTransition();
            PlacementChoice("Nedanför").IsChecked = true;
            Pump(600);
            Render(dialog, Path.Combine(output, "dragkey-settings.png"));
            Command(dialog, "Verkställ").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            Check(storage.Load("settings.json", new Settings()).DragKeyPlacement == DragKeyPlacement.Bottom && !toolbar.IsVisible,
                "DragKey Apply docks the toolbar to Bottom and persists the placement");
            PlacementChoice("Fristående").IsChecked = true;
            Pump(450);
            Render(dialog, Path.Combine(output, "dragkey-settings-floating.png"));
            Command(dialog, "Verkställ").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            Check(storage.Load("settings.json", new Settings()).DragKeyPlacement == DragKeyPlacement.Floating && toolbar.IsVisible,
                "DragKey Apply moves the toolbar to Floating and persists the placement");
            PlacementChoice("Ovanför").IsChecked = true;
            dkTabs.SelectedIndex = 2;
            FinishTabTransition();
            Render(dialog, Path.Combine(output, "dragkey-settings-spacing.png"));
            Check(dialog.RenderSize == initialDialogSize && Command(dialog, "Verkställ").PointToScreen(default) == applyOrigin,
                "Mellanrum keeps the same frame and footer");
            Command(dialog, "Luftigt · 8 px").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Command(dialog, "Brett · 14 px").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var measures = Descendants<TextBlock>(Field<Border>(dialog, "spacingStage")).Select(t => t.Text).ToArray();
            Check(measures.SequenceEqual(new[] { "8 px", "+14 px" }), "both measurement labels follow the spacing presets");
            Check(Command(dialog, "Verkställ").IsEnabled
                && Field<TextBlock>(dialog, "previewBadgeText").Text.Contains("8 px / +14 px"),
                "changing DragKey spacing presets updates the live preview and enables Apply");
            Command(dialog, "Verkställ").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            var spacingSaved = storage.Load("settings.json", new Settings());
            Check(spacingSaved.DragKeyButtonGap == 8 && spacingSaved.DragKeyGroupGap == 14
                && Field<DragKeyButtonGrid>(toolbar, "buttons").GroupGap == 14,
                "DragKey Apply saves button and group spacing and updates the live toolbar grid");
            Command(dialog, "Standard · 4 px").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Command(dialog, "Standard · 6 px").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            dkTabs.SelectedIndex = 0;
            FinishTabTransition();
            PlacementChoice("Vänster").IsChecked = true;
            Command(dialog, "Verkställ").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            Check(storage.Load("settings.json", new Settings()).DragKeyPlacement == DragKeyPlacement.Left && !toolbar.IsVisible,
                "DragKey Apply docks the toolbar back to Left and persists the placement");
            dkTabs.SelectedIndex = 1;
            FinishTabTransition();
            Choice(DragKeyWindow.RightDragLabel).IsChecked = Choice(DragKeyWindow.MiddleDragLabel).IsChecked = true;
            SizeChoice("Liten").IsChecked = true;
            FinishTabTransition();
            Check(dialog.RenderSize == initialDialogSize, "compact preview does not move the dialog footer");
            Render(dialog, Path.Combine(output, "dragkey-settings-panel.png"));
            Command(dialog, "OK").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            var settings = storage.Load("settings.json", new Settings());
            Check(!dialog.IsVisible && settings.RightDragEnabled && settings.MiddleDragEnabled
                && leftIcon.IsVisible && rightIcon.IsVisible && middleIcon.IsVisible,
                "DragKey OK saves and shows all three drag buttons, then closes the dialog");
            var power = Field<DragKeyButton>(toolbar, "power");
            var liveGrid = Field<System.Windows.Controls.Primitives.UniformGrid>(toolbar, "buttons");
            var compact = DragKeySize.Small;
            Check(settings.SmallDragKeyIcons && leftIcon.ActualWidth < initialButtonSize.Width && leftIcon.ActualHeight < initialButtonSize.Height
                && toolbar.Surface.Width == compact.SideWidth && toolbar.Surface.Height == compact.SideHeight(true, true)
                && liveGrid.Margin == new Thickness(4, 3, 4, 4)
                && liveGrid.Children.OfType<DragKeyButton>().All(button => UsesIconSize((Viewbox)button.Content, true)),
                "applying Small reduces the side-docked panel and its buttons while using larger compact artwork");
            var cells = liveGrid.Children.OfType<Button>().Where(button => button.IsVisible)
                .Select(button => (Border)button.Template.FindName("Frame", button))
                .Select(face => face.TranslatePoint(default, toolbar.Surface)).ToArray();
            Check(cells.Length == 11 && cells.Select(cell => cell.X).Distinct().Count() == 2 && cells.Select(cell => cell.Y).Distinct().Count() == 6,
                "all eleven buttons are laid out in two columns on the side");
            Check(power.TranslatePoint(new Point(0, power.ActualHeight), toolbar.Surface).Y <= toolbar.Surface.ActualHeight,
                "all three drag buttons and the final power button fit in the vertical dock");
            Check(DragKeyIconsFit(toolbar), "the larger artwork stays centered and clear of the compact side-dock button edges");
            var auto = Field<DragKeyButton>(toolbar, "autoClick");
            var autoFace = (Border)auto.Template.FindName("Frame", auto);
            var pointInCellInset = new Point(0.5, auto.ActualHeight / 2);
            Check(!new Rect(autoFace.RenderSize).Contains(auto.TranslatePoint(pointInCellInset, autoFace))
                && toolbar.TargetAt(auto.PointToScreen(pointInCellInset)) == DwellTarget.AutoClick
                && !toolbar.IsMoveAreaAt(auto.PointToScreen(pointInCellInset)) && auto.InputHitTest(pointInCellInset) != null,
                "the space beside the AutoClick face is part of its button for dwell and mouse input");
            Check(auto.Background == SoftKeyKeyDesign.FunctionKey && auto.Foreground == SoftKeyKeyDesign.SlateAccentText
                && ((DragKeyIconImage)((Viewbox)auto.Content).Child).Artwork == DragKeySymbols.Image(DragKeySymbol.AutoClick, compact: true)
                && auto.Template.FindName("ActiveMark", auto) is Border { Height: 2 } activeMark
                && activeMark.Background == SoftKeyKeyDesign.KeyActiveIndicator
                && power.Background == SoftKeyKeyDesign.FunctionKey
                && leftIcon.Background == SoftKeyKeyDesign.FunctionKey
                && liveGrid.Children.OfType<DragKeyButton>().Where(button => button.IsVisible).All(button =>
                    button.Template.FindName("Frame", button) is KeyCapBorder face
                    && face.CornerRadius.TopLeft == KeyCapBorder.Radius(SoftKeyTheme.Current.Options, 7)
                    && button.Template.FindName("KeyEdge", button) is KeyCapBorder wall && wall.Background == SoftKeyKeyDesign.KeyModSkirt),
                "the compact toolbar shares the function key finish and keeps its AutoClick artwork and active mark");
            var preview = Field<DragKeyDockPreview>(keyboard, "dragKeyDockPreview");
            preview.SetPlacement(DragKeyPlacement.Right);
            var previewGrid = Field<System.Windows.Controls.Primitives.UniformGrid>(preview, "symbols");
            var previewSurface = Field<Border>(preview, "panelSurface");
            Check(previewGrid.Columns == 2 && previewSurface.Height == toolbar.Surface.Height
                && previewSurface.Width == toolbar.Surface.Width && previewGrid.Margin == liveGrid.Margin,
                "the side-dock preview uses the same compact spacing and dimensions as the live toolbar");
            Check(!preview.IsHitTestVisible && Descendants<System.Windows.Shapes.Rectangle>(preview)
                .Any(r => r.StrokeThickness == 2 && r.StrokeDashArray.Count == 2), "the dashed outline does not intercept dwell or pointer input");
            var clickButton = Field<DragKeyButton>(toolbar, "rightClick");
            Brush Mark(DragKeyButton button) => ((Border)button.Template.FindName("ActiveMark", button)).Background;
            toolbar.Refresh(true, MouseAction.Right, false, true);
            Check(Mark(clickButton) == clickButton.BorderBrush && Mark(leftIcon) == null
                && ((SolidColorBrush)clickButton.Background).Color == Color.FromRgb(0xFF, 0xF0, 0xCA)
                && ((SolidColorBrush)Mark(clickButton)).Color == Color.FromRgb(0x99, 0x5F, 0x00),
                "an armed right click has a light amber face and a separate visible mark");
            var doubleButton = Field<DragKeyButton>(toolbar, "doubleClick");
            var clickFace = clickButton.Background;
            toolbar.Refresh(true, MouseAction.Double, false, true);
            Check(doubleButton.Background == clickFace && Mark(doubleButton) == doubleButton.BorderBrush
                && Mark(clickButton) == null, "double click shares the amber palette and moves the active mark");
            toolbar.Refresh(true, MouseAction.Drag, false, true);
            Check(Mark(leftIcon) == leftIcon.BorderBrush && Mark(doubleButton) == null
                && ((SolidColorBrush)leftIcon.Background).Color == Color.FromRgb(0xFA, 0xE0, 0xE7)
                && ((SolidColorBrush)Mark(leftIcon)).Color == Color.FromRgb(0xAD, 0x1E, 0x47),
                "the drag mark replaces the click mark and uses the wine color family");
            toolbar.Refresh(true, MouseAction.Drag, true, true);
            Check(Mark(leftIcon) == leftIcon.BorderBrush && leftIcon.IsEnabled && !clickButton.IsEnabled
                && ((SolidColorBrush)leftIcon.Background).Color == Color.FromRgb(0xF6, 0xC8, 0xD5),
                "a held drag keeps its mark and has a stronger wine-colored face");
            toolbar.Refresh(false, MouseAction.Drag, false, true);
            Check(Mark(auto) == null && Mark(leftIcon) == null, "pause clears armed marks");
            Call(keyboard, "RefreshDragKey");
            bool nextDestination = !Field<bool>(toolbar, "keyboardMovesToTop");
            toolbar.SetKeyboardMoveDestination(nextDestination);
            preview.SetKeyboardMoveDestination(nextDestination);
            Check(UsesIconSize((Viewbox)Field<DragKeyButton>(toolbar, "moveKeyboardEdge").Content, true)
                && previewGrid.Children.OfType<Border>().All(icon => icon.CornerRadius == DragKeyButton.FaceCornerRadius
                    && UsesIconSize((Viewbox)icon.Child, true)),
                "the dock preview uses rounded faces and retains the selected icon size");
            Render(keyboard, Path.Combine(output, "dragkey-all-buttons.png"));
            Call(keyboard, "SetDragKeyPlacement", DragKeyPlacement.Right);
            Pump();
            Render(keyboard, Path.Combine(output, "dragkey-all-buttons-right.png"));
            Call(keyboard, "SetDragKeyPlacement", DragKeyPlacement.Top);
            Pump();
            Check(liveGrid.Rows == 1 && toolbar.Surface.Width == compact.HorizontalWidth && toolbar.Surface.Height == compact.TopHeight,
                "the compact top dock keeps a single row in a smaller panel");
            static double Gap(FrameworkElement before, FrameworkElement after, FrameworkElement parent)
                => after.TranslatePoint(default, parent).X - before.TranslatePoint(new Point(before.ActualWidth, 0), parent).X;
            var keyboardToggle = Field<DragKeyButton>(toolbar, "keyboardToggle");
            double normalGap = Gap(rightIcon, middleIcon, liveGrid);
            Check(Gap(middleIcon, keyboardToggle, liveGrid) > normalGap + 3 && DragKeyIconsFit(toolbar),
                "the compact top dock separates mouse and window controls while keeping the icons within their full targets");
            toolbar.SetDragOptions(false, false);
            Pump();
            Check(Gap(leftIcon, keyboardToggle, liveGrid) > normalGap + 3,
                "the group gap follows the last available drag control when optional buttons are hidden");
            toolbar.SetDragOptions(true, true);
            Pump();
            Render(keyboard, Path.Combine(output, "dragkey-all-buttons-top.png"));
            Call(keyboard, "SetDragKeyPlacement", DragKeyPlacement.Floating);
            Pump();
            Check(toolbar.IsVisible && toolbar.ActualWidth == compact.HorizontalWidth && toolbar.ActualHeight == compact.FloatingHeight,
                "the floating toolbar occupies less space and includes a compact title row");
            Check(DragKeyIconsFit(toolbar), "compact floating DragKey artwork has equal visual size, centered with clearance");
            Field<DispatcherTimer>(keyboard, "dwellTimer").Stop();
            Render(toolbar, Path.Combine(output, "dragkey-floating.png"));
            CheckDragKeyHover(toolbar, Field<DragKeyButton>(toolbar, "moveKeyboardEdge"), output);
            Call(keyboard, "SetDragKeyPlacement", DragKeyPlacement.Left);
            Pump();

            var rightCenter = rightIcon.PointToScreen(new Point(rightIcon.ActualWidth / 2, rightIcon.ActualHeight / 2));
            Check(toolbar.TargetAt(rightCenter) == DwellTarget.RightDrag, "the right drag icon has a distinct dwell target");
            Call(keyboard, "PerformDwell", DwellTarget.RightDrag);
            Call(keyboard, "PerformDwell", DwellTarget.External);
            acceptRelease = false;
            Call(keyboard, "PerformDwell", DwellTarget.DragDrop);
            Check(mouse.HeldDragButton == MouseAction.RightDrag && !leftIcon.IsEnabled && rightIcon.IsEnabled,
                "a rejected right release keeps the right drag button available for retry");
            acceptRelease = true;
            rightIcon.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(events.SequenceEqual(new[] { "right down", "right up", "right up" }) && !mouse.IsDragging,
                "right drag holds and releases only the right mouse button, including a retried release");
            events.Clear();
            Call(keyboard, "PerformDwell", DwellTarget.RightClick);
            var dragStatus = Field<TextBlock>(keyboard, "dragKeyStatus");
            Check(dragStatus.Visibility == Visibility.Visible && dragStatus.Text == "Högerklick valt",
                "a selected click mode appears in the keyboard status row");
            Call(keyboard, "PerformDwell", DwellTarget.External);
            Check(events.SequenceEqual(new[] { "right click" }) && !mouse.IsDragging,
                "ordinary right click still uses its single-click action");
            Check(dragStatus.Visibility == Visibility.Collapsed, "the click mode disappears after the single click");
            events.Clear();

            leftIcon.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Call(keyboard, "PerformDwell", DwellTarget.External);
            Check(dragStatus.Text == "Drag pågår · vila för att släppa", "the status row shows how to release an active drag");
            Call(keyboard, "PerformDwell", DwellTarget.DragDrop);
            Check(events.SequenceEqual(new[] { "left down", "left up" }), "left drag uses only the left mouse button");
            events.Clear();
            Call(keyboard, "PerformDwell", DwellTarget.MiddleDrag);
            Call(keyboard, "PerformDwell", DwellTarget.External);
            acceptRelease = false;
            Call(keyboard, "PerformDwell", DwellTarget.DragDrop);
            Check(mouse.HeldDragButton == MouseAction.MiddleDrag && !leftIcon.IsEnabled && middleIcon.IsEnabled,
                "a rejected middle release keeps the right release action available for retry");
            acceptRelease = true;
            Call(keyboard, "PerformDwell", DwellTarget.DragDrop);
            Check(events.SequenceEqual(new[] { "middle down", "middle up", "middle up" }) && !mouse.IsDragging,
                "middle drag uses only the middle mouse button, including a retried release");

            dialog = Open();
            Check(SizeChoice("Liten").IsChecked == true, "the settings dialog reopens with Small selected");
            SizeChoice("Normal").IsChecked = true;
            Choice(DragKeyWindow.RightDragLabel).IsChecked = false;
            Command(dialog, "Avbryt").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            Check(leftIcon.IsVisible && rightIcon.IsVisible && middleIcon.IsVisible && UsesIconSize((Viewbox)leftIcon.Content, true),
                "cancel leaves the saved button selection and size in place");
            dialog = Open();
            SizeChoice("Normal").IsChecked = true;
            Choice(DragKeyWindow.RightDragLabel).IsChecked = false;
            Command(dialog, "Verkställ").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            Command(dialog, "OK").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            Call(keyboard, "PerformDwell", DwellTarget.RightDrag);
            settings = storage.Load("settings.json", new Settings());
            Check(!settings.RightDragEnabled && settings.MiddleDragEnabled && leftIcon.IsVisible && !rightIcon.IsVisible && middleIcon.IsVisible
                && mouse.Selected == MouseAction.Left && !settings.SmallDragKeyIcons && UsesIconSize((Viewbox)leftIcon.Content, false)
                && leftIcon.RenderSize == initialButtonSize && toolbar.Surface.Width == DragKeySize.Normal.SideWidth
                && liveGrid.Margin == new Thickness(3, 1, 3, 3),
                "disabling right drag hides and disarms only that button, and Normal restores the original toolbar size");

            int forwarded = 0;
            keyboard.GetType().GetField("keyInput", Fields).SetValue(keyboard, (Func<KeyDef, bool>)(_ => { forwarded++; return true; }));
            Call(keyboard, "OpenMouseSettings");
            var mouseSettings = Field<MouseSettingsWindow>(keyboard, "mouseWin");
            Pump();
            var dwell = Field<TextBox>(mouseSettings, "dwell");
            var digit = keys.Keys.First(key => key.Label == "5");
            var backspace = keys.Keys.First(key => key.Label == "BkSp");
            Check(keys[digit].IsEnabled && !keys[keys.Keys.First(key => key.Label == "a")].IsEnabled,
                "autoclick settings keep useful keys available and gray out letters");
            Call(keyboard, "Press", digit);
            Check(dwell.Text == "5" && forwarded == 0, "digits from the keyboard go directly into the selected dwell field");
            Call(mouseSettings, "Select", new object[] { null });
            Call(keyboard, "Press", backspace);
            Check(dwell.Text == "5" && forwarded == 0 && !keys[backspace].IsEnabled,
                "with no selected field backspace cannot reach the previous application");
            mouseSettings.Close();
            Check(keys.Values.All(button => button.IsEnabled), "closing autoclick restores the writing keys");

            var keyboardMenu = Field<Button[]>(keyboard, "menuHeaders").Single(button => Equals(button.Content, "Tangentbord"));
            var popup = Field<System.Windows.Controls.Primitives.Popup>(keyboard, "menuPopup");
            var menuPanel = Field<Border>(keyboard, "menuPanel");
            string MenuLabel(Button button) => button.Content?.ToString();
            Button MenuItem(string label) => Descendants<Button>(menuPanel).Single(button => MenuLabel(button) == label);
            keyboardMenu.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(Descendants<Button>(menuPanel).Select(MenuLabel).SequenceEqual(new[] { "Inställningar…", "Ordlista…", "Emojis…" }),
                "the keyboard menu offers settings, the combined word list and emojis");
            MenuItem("Ordlista…").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var wordBook = WaitForWordList(keyboard);
            var tabs = Field<TabControl>(wordBook, "tabs");
            Check(wordBook.IsVisible && wordBook.Owner == keyboard && !popup.IsOpen && !wordBook.IsSpecific
                && tabs.Items.Cast<TabItem>().Select(tab => tab.Header).SequenceEqual(new object[] { "Vanliga ord", "Specifika förslag" }),
                "Ordlista opens on the ordinary tab with a second tab for specific suggestions");
            tabs.SelectedIndex = 1;
            Check(wordBook.IsSpecific && !keys[digit].IsEnabled, "the specific list does not route typing to an empty form");
            tabs.SelectedIndex = 0;
            Check(wordBook.CanType && keys[digit].IsEnabled, "switching back restores the ordinary word list's writing keys");
            wordBook.Close();
        }
        finally
        {
            keyboard.EnablePreviewClose();
            keyboard.Close();
            Native.AdditionalInputGuard = previousGuard;
            Directory.Delete(folder, true);
        }
    }

    static TabbedWordListWindow WaitForWordList(KeyboardWindow keyboard)
    {
        for (int i = 0; i < 100 && Field<bool>(keyboard, "openingWordList"); i++) Pump(10);
        return Field<TabbedWordListWindow>(keyboard, "wordListWin")
            ?? throw new Exception("The word list did not open after checking the insertion target.");
    }

    static void CheckDragKeyHover(DragKeyWindow toolbar, DragKeyButton button, string output)
    {
        var state = (DependencyPropertyKey)typeof(UIElement).GetField("IsMouseOverPropertyKey", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        var frame = (Border)button.Template.FindName("Frame", button);
        var restingFace = frame.Background;
        var restingBorder = frame.BorderBrush;
        var restingSize = button.RenderSize;
        try
        {
            button.SetValue(state, true);
            toolbar.UpdateLayout();
            Check(frame.BorderBrush == SoftKeyKeyDesign.HoverBorder && frame.Background == SoftKeyKeyDesign.KeyHover && button.RenderSize == restingSize,
                "DragKey hover visibly changes the face and border without resizing the click target");
            Render(toolbar, Path.Combine(output, "dragkey-hover.png"));
            button.IsEnabled = false;
            Check(frame.Background == restingFace && frame.BorderBrush == restingBorder, "disabled DragKey actions do not look actionable on hover");
        }
        finally
        {
            button.SetValue(state, false);
            button.IsEnabled = true;
        }
        Check(frame.Background == restingFace && frame.BorderBrush == restingBorder, "leaving the DragKey button restores its normal appearance");
    }

    static void CheckPauseBars()
    {
        foreach (double size in new[] { 18d, 20, 22, 26 * DragKeySize.SignInScale(true), 26 })
        foreach (int dpi in new[] { 96, 120, 144, 168, 192 })
        foreach (double offset in new[] { 0d, 0.25, 0.5, 0.75 })
        {
            double span = size * dpi / 96;
            var pixels = new Rect(offset, offset, span, span);
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                dc.PushTransform(new TranslateTransform(offset, offset));
                dc.PushTransform(new ScaleTransform(span / 22, span / 22));
                DragKeySymbols.DrawPause(dc, new Rect(0, 0, 22, 22), pixels, span < DragKeyIconImage.CompactPixelLimit);
                dc.Pop();
                dc.Pop();
            }
            int side = (int)Math.Ceiling(pixels.Right);
            var bitmap = new RenderTargetBitmap(side, side, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            // Read the middle scanline inside the ring, ignoring its outer stroke.
            int x = (int)Math.Round(offset + span / 4), y = (int)(offset + span / 2);
            int count = (int)Math.Round(offset + span * 0.75) - x;
            var row = new byte[count * 4];
            bitmap.CopyPixels(new Int32Rect(x, y, count, 1), row, row.Length, 0);
            var widths = new List<int>();
            int run = 0;
            for (int i = 0; i < count; i++)
            {
                if (row[4 * i + 3] > 128 && row[4 * i + 2] < 145) run++;
                else if (run > 0) { widths.Add(run); run = 0; }
            }
            if (run > 0) widths.Add(run);
            if (widths.Count != 2 || widths[0] != widths[1] || widths[0] < 2)
                throw new Exception($"Pause bars at {dpi} DPI, size={size}, offset={offset}: {string.Join(",", widths)}");
        }
        Check(true, "pause bars have identical pixel widths on desktop, docked and sign-in controls at 100–200%");
    }

    static void CheckKeyboardIconSeparation()
    {
        foreach (bool compact in new[] { false, true })
        foreach (bool paused in new[] { false, true })
        foreach (bool previewOtherTheme in new[] { false, true })
        {
            var icon = previewOtherTheme
                ? DragKeySymbols.Draw(DragKeySymbol.Keyboard, paused, compact, preview: new ThemeChoice(!SoftKeyTheme.Dark))
                : DragKeySymbols.Image(DragKeySymbol.Keyboard, paused, compact);
            if (previewOtherTheme && !icon.IsFrozen) throw new Exception("The DragKey keyboard preview must be frozen");
            CheckKeyboardIconPixels(icon, icon.Width, inset: true);
            if (compact) CheckKeyboardIconPixels(icon, icon.Width * WindowResizeGeometry.MinPanelScale, inset: true);
        }
        Check(true, "inset DragKey keyboard keys stay separate at 100–200% in normal, compact and docked sizes");
    }

    static void CheckKeyboardIconPixels(DrawingImage icon, double size, bool inset = false)
    {
        foreach (int dpi in new[] { 96, 120, 144, 168, 192 })
        {
            // Docking shifts the icon origin. Cover each pixel phase at quarter-step scales.
            for (int offset = 0; offset < 4; offset++)
            {
                var visual = new DrawingVisual();
                using (var dc = visual.RenderOpen())
                    dc.DrawImage(icon, new Rect(offset, offset, size, size));
                int side = (int)Math.Ceiling((size + offset) * dpi / 96);
                var bitmap = new RenderTargetBitmap(side, side, dpi, dpi, PixelFormats.Pbgra32);
                bitmap.Render(visual);
                var pixels = new byte[side * side * 4];
                bitmap.CopyPixels(pixels, side * 4, 0);

                // The sign-in glyph has a transparent canvas. In DragKey, read the dark keycaps
                // inside the light shell and undo premultiplied alpha for disabled icons.
                double origin = offset * dpi / 96d, span = size * dpi / 96d;
                var bands = new List<int>();
                for (int y = 0; y < side; y++)
                {
                    int runs = 0;
                    bool previous = false;
                    for (int x = 0; x < side; x++)
                    {
                        int i = (side * y + x) * 4;
                        int alpha = pixels[i + 3];
                        bool ink = inset
                            ? Math.Abs(x + 0.5 - origin - span / 2) <= span * 0.38
                                && Math.Abs(y + 0.5 - origin - span * 0.475) <= span * 0.195
                                && alpha > 64 && pixels[i + 2] * 255 < 145 * alpha
                            : alpha > 128;
                        if (ink && !previous) runs++;
                        previous = ink;
                    }
                    // Anti-aliased corners of adjacent inset keys can begin a pixel apart.
                    // Count each continuous row at its widest, requiring clear gaps between rows.
                    if (inset && runs > 0 && bands.Count != 0 && bands[^1] > 0)
                        bands[^1] = Math.Max(bands[^1], runs);
                    else if (bands.Count == 0 || bands[^1] != runs) bands.Add(runs);
                }
                if (!bands.SequenceEqual(new[] { 0, 4, 0, 3, 0, 1, 0 }))
                    throw new Exception($"Keyboard glyph at {dpi} DPI, size={size}, offset={offset}: {string.Join(",", bands)}");
            }
        }
    }

    static bool DragKeyIconsFit(DragKeyWindow toolbar)
    {
        var grid = Field<System.Windows.Controls.Primitives.UniformGrid>(toolbar, "buttons");
        double? firstSpan = null;
        foreach (var button in grid.Children.OfType<DragKeyButton>().Where(button => button.IsVisible))
        {
            var face = (Border)button.Template.FindName("Frame", button);
            var icon = (DragKeyIconImage)((Viewbox)button.Content).Child;
            var drawing = (DrawingGroup)icon.Artwork.Drawing;
            var artworkGroup = (DrawingGroup)drawing.Children[1];
            if (icon.Artwork == DragKeySymbols.Image(DragKeySymbol.AutoClick, compact: icon.UsesCompactArtwork)
                || icon.Artwork == DragKeySymbols.Image(DragKeySymbol.WindowHeaderHidden, compact: icon.UsesCompactArtwork))
            {
                if (!artworkGroup.Children.OfType<DrawingGroup>().Any(child => child.ClipGeometry != null))
                    return false;
            }
            var ink = icon.TransformToAncestor(face).TransformBounds(artworkGroup.Bounds);
            var safeArea = new Rect(face.RenderSize);
            // The moving cap excludes the front wall. Check its shorter vertical
            // clearance independently while retaining the original artwork size.
            safeArea.Inflate(icon.PreferCompactArtwork ? -2.5 : -3, -1);
            double span = Math.Max(ink.Width, ink.Height);
            double minSpan = icon.PreferCompactArtwork ? 15.8 : 17.5;
            double maxSpan = icon.PreferCompactArtwork ? 17.4 : 19.2;
            firstSpan ??= span;
            if (!safeArea.Contains(ink) || span < minSpan || span > maxSpan || Math.Abs(span - firstSpan.Value) > 0.9
                || Math.Abs(ink.Left + ink.Width / 2 - face.ActualWidth / 2) > 0.8
                || Math.Abs(ink.Top + ink.Height / 2 - face.ActualHeight / 2) > 0.8) return false;
        }
        return true;
    }

    static void DialogPlacement()
    {
        var screen = SystemParameters.WorkArea;
        var owner = new Window
        {
            WindowStartupLocation = WindowStartupLocation.Manual, WindowStyle = WindowStyle.None,
            ShowActivated = false, ShowInTaskbar = false, Width = 320, Height = 140,
            Left = screen.Left + 12, Top = screen.Bottom - 160
        };
        owner.Show();
        try
        {
            Check(Native.GetWindowRect(new WindowInteropHelper(owner).Handle, out var ownerBounds), "the dialog owner has native screen bounds");
            Check(WindowPositioning.TryWorkArea(ownerBounds, out var area), "the dialog owner supplies its monitor work area");
            var settings = new Settings { AlwaysOnTop = false };
            var list = new WordListWindow(() => Array.Empty<string>(), _ => null, _ => null, (_, _) => null);
            foreach (var dialog in new Window[]
            {
                new StartupSettingsWindow(new Service()), new MouseSettingsWindow(settings, () => true),
                new DragKeySettingsWindow(settings, (_, _, _) => Task.FromResult(true)), new CloseConfirmationWindow(),
                new SoftKeyNoticeWindow("SoftKey", "Kontroll av placering."),
                new PasswordSuggestionWindow(_ => Task.FromResult<string>(null)),
                new PhoneNumberWindow([], _ => Task.FromResult<string>(null)),
                new SoftKeyUpdateWindow(new SoftKeyUpdates.Preview(42, new string('a', 40), "2026-11-27T12:00:00Z",
                    "• Tydligare tangenttext.", new SoftKeyUpdates.Asset(42, "SoftKey-update-42.zip", "uploaded", 1784688, "sha256:" + new string('a', 64))),
                    () => Task.FromResult<SoftKeyUpdates.Preview>(null), (_, _) => Task.CompletedTask),
                list
            })
            {
                try
                {
                    dialog.Owner = owner;
                    dialog.Show(); Pump();
                    CheckDialogFrame(dialog);
                    if (dialog is StartupSettingsWindow startup)
                    {
                        foreach (var field in new[] { "login", "automatic", "afterUnlock" })
                        {
                            var option = Field<SoftKeyCheckBox>(startup, field);
                            var preview = (FrameworkElement)((DockPanel)option.Content).Children[0];
                            var center = preview.TranslatePoint(new Point(preview.ActualWidth / 2, preview.ActualHeight / 2), option);
                            Check(option.InputHitTest(center) != null,
                                "the preview belongs to the clickable area of the Startup option");
                        }
                    }
                    if (dialog == list)
                    {
                        var confirmation = new RemoveWordConfirmationWindow("ord") { Owner = list };
                        try { confirmation.Show(); Pump(); CheckDialogFrame(confirmation); }
                        finally { confirmation.Close(); }
                    }
                }
                finally { dialog.Close(); }
            }

            var ownerHandle = new WindowInteropHelper(owner).Handle;
            var suggestionStore = new SavedTextStore(new JsonFileStorage(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))));
            (Size Ordinary, Size Specific) WordListSizesAt(int y)
            {
                Native.MoveWithoutActivation(ownerHandle, ownerBounds.Left, y);
                var book = new TabbedWordListWindow(() => new[] { "arbete", "hemma" }, _ => null, _ => null, (_, _) => null,
                    suggestionStore, false, false, _ => Task.FromResult<string>(null), true, _ => true) { Owner = owner };
                try
                {
                    book.Show(); Pump();
                    CheckDialogFrame(book);
                    var ordinary = new Size(book.ActualWidth, book.ActualHeight);
                    Field<TabControl>(book, "tabs").SelectedIndex = 1;
                    FinishTabTransition();
                    return (ordinary, new Size(book.ActualWidth, book.ActualHeight));
                }
                finally { book.Close(); }
            }
            var bottomSizes = WordListSizesAt(area.Bottom - (ownerBounds.Bottom - ownerBounds.Top));
            var topSizes = WordListSizesAt(area.Top);
            Check(bottomSizes == topSizes, "both word-list tabs have the same opening size for a keyboard at the top or bottom");

            void CheckDialogFrame(Window dialog)
            {
                Check(Native.GetWindowRect(new WindowInteropHelper(dialog).Handle, out var bounds)
                    && Math.Abs(bounds.Left + bounds.Right - area.Left - area.Right) <= 2
                    && Math.Abs(bounds.Top + bounds.Bottom - area.Top - area.Bottom) <= 2,
                    dialog.Title + " opens at the center of SoftKey's monitor work area");
                Check(dialog.AllowsTransparency && dialog.Content is Border { Child: StackPanel frame } border
                    && border.CornerRadius.TopLeft > 0 && border.Effect is System.Windows.Media.Effects.DropShadowEffect
                    && frame.Children[0] is DockPanel titleBar
                    && titleBar.Children.OfType<TextBlock>().Single().FontSize == SoftKeyPopupDesign.TitleFontSize,
                    dialog.Title + " has the shared rounded frame, shadow and title size");
                Check(dialog.Content is Border { Child: StackPanel themedFrame }
                    && themedFrame.Children[0] is DockPanel title && title.Background == SoftKeyKeyDesign.FunctionFace
                    && themedFrame.Children[1] is Border body && body.Background == SoftKeyKeyDesign.WindowSurface,
                    dialog.Title + " uses the warm stone surfaces from the keyboard");
            }
        }
        finally { owner.Close(); }
    }

    const string PasswordFixture = "Testlösen123!";

    sealed class GroupTextEditor : RichTextBox
    {
        protected override AutomationPeer OnCreateAutomationPeer() => new GroupTextEditorPeer(this);
    }

    sealed class GroupTextEditorPeer(RichTextBox owner) : RichTextBoxAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;
    }

    static void DesktopInputTarget()
    {
        var app = new Application();
        var field = new TextBox { Height = 28 };
        var password = new PasswordBox { Height = 28 };
        var email = new TextBox { Height = 28 };
        var richText = new Run("Före:  efter");
        var rich = new GroupTextEditor { Height = 42, Document = new FlowDocument(new Paragraph(richText)) };
        System.Windows.Automation.AutomationProperties.SetName(email, "Email or phone");
        var left = new Button { Content = "Vänster", Width = 92, Height = 28 };
        var right = new Button { Content = "Höger", Width = 92, Height = 28 };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        buttons.Children.Add(left);
        buttons.Children.Add(right);
        var content = new StackPanel();
        content.Children.Add(buttons);
        content.Children.Add(field);
        content.Children.Add(password);
        content.Children.Add(email);
        content.Children.Add(rich);
        var window = new Window
        {
            Title = "SoftKey test", Content = content, Width = 240, Height = 226, Topmost = true,
            WindowStartupLocation = WindowStartupLocation.CenterScreen
        };
        window.ContentRendered += (_, _) =>
        {
            var edge = right.PointToScreen(new Point(0, 14));
            var ordinary = field.PointToScreen(new Point(30, 14));
            var secret = password.PointToScreen(new Point(30, 14));
            var mail = email.PointToScreen(new Point(30, 14));
            var editor = rich.PointToScreen(new Point(30, 14));
            Console.WriteLine(JsonSerializer.Serialize(new[] { (int)edge.X, (int)edge.Y, (int)ordinary.X, (int)ordinary.Y,
                (int)secret.X, (int)secret.Y, (int)mail.X, (int)mail.Y, (int)editor.X, (int)editor.Y }));
            _ = Task.Run(() =>
            {
                while (Console.ReadLine() is { } command && command != "close")
                    Console.WriteLine(window.Dispatcher.Invoke(() =>
                    {
                        switch (command)
                        {
                            case "focus-password": window.Activate(); password.Focus(); return "ready";
                            case "focus-ordinary": window.Activate(); field.Focus(); return "ready";
                            case "focus-rich":
                                window.Activate();
                                rich.Focus();
                                rich.CaretPosition = richText.ContentStart.GetPositionAtOffset("Före: ".Length);
                                return "ready";
                            case "readonly-rich": rich.IsReadOnly = true; return "ready";
                            case "writable-rich": rich.IsReadOnly = false; return "ready";
                            case "rich-content": return JsonSerializer.Serialize(
                                new TextRange(rich.Document.ContentStart, rich.Document.ContentEnd).Text.TrimEnd('\r', '\n'));
                            case "readonly-ordinary": field.IsReadOnly = true; return "ready";
                            case "writable-ordinary": field.IsReadOnly = false; return "ready";
                            case "phone-filled": return field.Text == "+46 70-123 45 67" ? "yes" : "no";
                            case "ordinary-content": return JsonSerializer.Serialize(field.Text);
                            case "clear-ordinary": field.Clear(); return "ready";
                            case "seed-password": password.Password = "påbörjat"; return "ready";
                            case "password-unmodified": return password.Password == "påbörjat" && field.Text == "" ? "yes" : "no";
                            case "password-filled": return password.Password == PasswordFixture && field.Text == "" ? "yes" : "no";
                            default: return "unknown";
                        }
                    }));
                window.Dispatcher.Invoke(window.Close);
            });
        };
        app.Run(window);
    }

    static void DesktopInput(string output)
    {
        var start = new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!)
        {
            UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, CreateNoWindow = true
        };
        if (Path.GetFileNameWithoutExtension(Environment.ProcessPath) == "dotnet")
            start.ArgumentList.Add(Assembly.GetExecutingAssembly().Location);
        start.ArgumentList.Add("--desktop-input-target");
        using var targetProcess = System.Diagnostics.Process.Start(start)!;
        string folder = Path.Combine(Path.GetTempPath(), "SoftKey-input-check-" + Guid.NewGuid().ToString("N"));
        var storage = new JsonFileStorage(folder);
        string ReadTarget() => targetProcess.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
        try
        {
            int[] edge = JsonSerializer.Deserialize<int[]>(ReadTarget());
            var left = new Native.POINT { X = edge[0] - 1, Y = edge[1] };
            var right = new Native.POINT { X = edge[0] + 1, Y = edge[1] };
            var targetWindow = Native.RootWindowAt(left);
            Check(targetWindow != IntPtr.Zero && targetWindow == Native.RootWindowAt(right),
                "adjacent elements in the same external window share one synchronous root window without UIA lag");
            var tracker = new DwellTracker();
            bool Update(int x, double time)
                => tracker.Update(x, edge[1], DwellTarget.External, time, 800, 10, false, targetWindow);
            Check(!Update(left.X, 0) && !Update(right.X, 400) && !Update(right.X, 799) && Update(right.X, 800),
                "a two-pixel micro-shift across an external element border completes the dwell smoothly without restarting");

            var keyboard = new KeyboardWindow(storage);
            var dwellTimer = Field<DispatcherTimer>(keyboard, "dwellTimer");
            Check(dwellTimer.Interval == TimeSpan.FromMilliseconds(16), "dwell sampling runs at 60 Hz for smooth SofType timing");
            dwellTimer.Stop();
            var keys = Field<Dictionary<KeyDef, Button>>(keyboard, "btn");
            keyboard.GetType().GetField("keyInput", Fields).SetValue(keyboard, (Func<KeyDef, bool>)(_ => true));
            try
            {
                void Type(string labels)
                {
                    foreach (char label in labels)
                        Call(keyboard, "Press", keys.Keys.First(key => key.Label == label.ToString()));
                }
                DesktopWordField FieldAt(int x, int y, bool includePassword = false) => Task.Run(() => DesktopWordFieldReader.ReadElement(
                    () => System.Windows.Automation.AutomationElement.FromPoint(new Point(x, y)),
                    targetWindow, targetWindow, (uint)targetProcess.Id, includePassword))
                    .WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
                DesktopWordField field = null;
                for (int probe = 0; probe < 10 && field == null; probe++)
                {
                    if (probe > 0) Thread.Sleep(50);
                    field = FieldAt(edge[2], edge[3]);
                }
                Check(field != null, "the ordinary external field is available for word feedback");
                keyboard.GetType().GetField("readDesktopWordField", Fields).SetValue(keyboard, (Func<DesktopWordField>)(() => field));
                Type("provord");
                var status = Field<TextBlock>(keyboard, "statusText");
                Check(status.Parent is Grid statusRow && statusRow.Children.OfType<Button>().Count() == 0
                    && string.Equals(status.Text, "provord", StringComparison.OrdinalIgnoreCase),
                    "the status row displays the current word without a button");
                keyboard.GetType().GetField("modifierInput", Fields).SetValue(keyboard, (Func<KeyDef, bool, bool>)((_, _) => true));
                foreach (string label in new[] { "Cap", "Sft", "Alt", "Ctl", "Win", "AltGr" })
                    Call(keyboard, "Press", keys.Keys.First(key => key.Label == label));
                var modifier = Field<TextBlock>(keyboard, "modifierStatus");
                Check(modifier.Text.Contains("Caps Lock") == Field<bool>(keyboard, "capsLockOn"),
                    "the status row reflects Caps Lock");
                Check(new[] { "Shift", "Alt", "Ctrl", "Win", "AltGr" }.All(label => modifier.Text.Split("  ·  ").Contains(label)),
                    "the status row shows all selected desktop modifiers");
                Call(keyboard, "ReleaseHeldModifiers");
                var foreground = Native.ForegroundWindow;
                var wordMenu = (StackPanel)Call(keyboard, "BuildMenuPanel", 4);
                var previousReader = Field<Func<(IntPtr, IntPtr), Task<(DesktopWordField, string)>>>(keyboard, "beginDesktopWordFieldRead");
                var previousTarget = Field<Func<(IntPtr, IntPtr)>>(keyboard, "readDesktopTypingTarget");
                keyboard.GetType().GetField("beginDesktopWordFieldRead", Fields).SetValue(keyboard,
                    (Func<(IntPtr, IntPtr), Task<(DesktopWordField, string)>>)(_ => Task.FromResult((field, (string)null))));
                keyboard.GetType().GetField("readDesktopTypingTarget", Fields).SetValue(keyboard,
                    (Func<(IntPtr, IntPtr)>)(() => (field.Active, field.Focus)));
                ((Button)wordMenu.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                keyboard.GetType().GetField("beginDesktopWordFieldRead", Fields).SetValue(keyboard, previousReader);
                keyboard.GetType().GetField("readDesktopTypingTarget", Fields).SetValue(keyboard, previousTarget);
                Check(storage.Load("words.json", new Dictionary<string, int>()).ContainsKey("provord")
                    && Native.ForegroundWindow == foreground, "the existing word menu saves the current word without taking focus");

                field = FieldAt(edge[4], edge[5]);
                Check(field == null, "the password field in that same window is excluded");
                Check(FieldAt(edge[4], edge[5], includePassword: true)?.IsPassword == true,
                    "saved password suggestions can identify that password field without reading its contents");
                Type("hemligtprov");
                Call(keyboard, "Press", keys.Keys.First(key => key.Label == "Enter"));
                Check(status.Text == "Redo"
                    && !Field<Dictionary<string, int>>(keyboard, "words").ContainsKey("hemligtprov"),
                    "password input never becomes a visible or learned word");

                var saved = new SavedTextStore(storage);
                Check(DesktopInputType.FromAttributes("id:contact;tag:input;text-input-type:email;") == DesktopInputKind.Email
                    && DesktopInputType.FromAttributes(@"description:prefilled\;text-input-type:email;") == null
                    && DesktopInputType.FromAttributes("text-input-type:tel;") == DesktopInputKind.Phone,
                    "HTML input metadata identifies email and telephone fields without mistaking escaped label text for a type");
                Check(DesktopInputType.FromLabel("Email or phone") == DesktopInputKind.Email
                    && DesktopInputType.FromLabel("E-postadress eller telefonnummer") == DesktopInputKind.Email
                    && DesktopInputType.FromLabel("Telefonnummer") == DesktopInputKind.Phone,
                    "a mixed sign-in label prefers email without changing phone-only fields");
                saved.Save(Guid.NewGuid(), "Privat e-post", SavedTextKind.Email, Encoding.Unicode.GetBytes("Privat@example.invalid"));
                saved.Save(Guid.NewGuid(), "Jobb", SavedTextKind.Email, Encoding.Unicode.GetBytes("Jobb@example.invalid"));
                for (int i = 0; i < 8; i++)
                    saved.Save(Guid.NewGuid(), "A" + i, SavedTextKind.Email, Encoding.Unicode.GetBytes($"annan{i}@example.invalid"));
                string longAddress = "Bertil.Med.En.Lang.Adress.For.Att.Prova.Radbrytningen@example.invalid";
                saved.Save(Guid.NewGuid(), "Sist", SavedTextKind.Email, Encoding.Unicode.GetBytes(longAddress));
                saved.Save(Guid.NewGuid(), "Mobil", SavedTextKind.Phone, Encoding.Unicode.GetBytes("+46 70-123 45 67"));
                saved.Save(Guid.NewGuid(), "Hemligt", SavedTextKind.Password, Encoding.Unicode.GetBytes("testsecret"));
                field = FieldAt(edge[6], edge[7]);
                Check(field?.Kind == DesktopInputKind.Email, "an external combined email or phone field is recognized as an email target");
                keyboard.Loaded += (_, _) =>
                {
                    Field<DispatcherTimer>(keyboard, "desktopTypingTimer").Stop();
                    dwellTimer.Stop();
                };
                ShowOffscreen(keyboard);
                var suggestions = Field<Button[]>(keyboard, "sugg");
                string[] VisibleSuggestions() => suggestions.Where(button => button.Visibility == Visibility.Visible)
                    .Select(button => (string)button.DataContext).ToArray();
                string ReadTypedPrefix(string typed) => Task.Run(() =>
                {
                    var element = System.Windows.Automation.AutomationElement.FromPoint(new Point(edge[6], edge[7]));
                    var pattern = (System.Windows.Automation.ValuePattern)element.GetCurrentPattern(System.Windows.Automation.ValuePattern.Pattern);
                    pattern.SetValue(typed);
                    return DesktopWordFieldReader.ReadEmailPrefix(field, element);
                }).WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
                Call(keyboard, "SetFocusedSuggestionField", field, ReadTypedPrefix(""));
                Check(VisibleSuggestions().Length == 0, "an empty email field shows no saved addresses");
                Call(keyboard, "SetFocusedSuggestionField", field, ReadTypedPrefix("b"));
                Check(VisibleSuggestions().SequenceEqual(new[] { longAddress }),
                    "one lowercase letter finds the matching address beyond the first eight saved addresses");
                Call(keyboard, "SetFocusedSuggestionField", field, ReadTypedPrefix("BJ"));
                Check(VisibleSuggestions().Length == 0, "nonmatching letters hide the previous email suggestion");
                Call(keyboard, "SetFocusedSuggestionField", field, ReadTypedPrefix("Ber"));
                Check(VisibleSuggestions().SequenceEqual(new[] { longAddress }), "editing the email prefix updates the suggestions");
                Call(keyboard, "SetFocusedSuggestionField", field, ReadTypedPrefix(""));
                Check(VisibleSuggestions().Length == 0, "clearing the prefix hides the email suggestions");
                Call(keyboard, "SetFocusedSuggestionField", field, ReadTypedPrefix("J"));
                Type("provord");
                Check(status.Text == "Redo"
                    && VisibleSuggestions().SequenceEqual(new[] { "Jobb@example.invalid" }),
                    "typing in an email field leaves ordinary word feedback and learning off");
                Call(keyboard, "SetFocusedSuggestionField", FieldAt(edge[4], edge[5], includePassword: true), null);
                Check(VisibleSuggestions().Length == 0, "moving to a password field hides email suggestions");
                var replaced = Task.Run(() =>
                {
                    var element = System.Windows.Automation.AutomationElement.FromPoint(new Point(edge[6], edge[7]));
                    var pattern = (System.Windows.Automation.ValuePattern)element.GetCurrentPattern(System.Windows.Automation.ValuePattern.Pattern);
                    return !DesktopWordFieldReader.SetEmailValue(element, "Jobb@example.invalid", () => false)
                        && pattern.Current.Value == "J"
                        && DesktopWordFieldReader.SetEmailValue(element, "Jobb@example.invalid", () => true)
                        && pattern.Current.Value == "Jobb@example.invalid";
                }).WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
                Check(replaced, "a validated email suggestion replaces the field with just that address");

                keyboard.Width = keyboard.MinWidth;
                keyboard.Height = keyboard.MinHeight;
                Pump();
                Call(keyboard, "SetFocusedSuggestionField", field, "B");
                Render(keyboard, Path.Combine(output, "desktop-wrapped-suggestion.png"));
                TextBlock FindText(DependencyObject element)
                {
                    if (element is TextBlock text) return text;
                    for (int i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
                        if (FindText(VisualTreeHelper.GetChild(element, i)) is TextBlock child) return child;
                    return null;
                }
                var labelText = FindText(suggestions[0]);
                Check(labelText != null && labelText.Text == longAddress && labelText.TextTrimming == TextTrimming.None
                    && labelText.TextAlignment == TextAlignment.Center && labelText.ActualHeight > labelText.FontSize * 2
                    && suggestions[0].ActualHeight >= labelText.ActualHeight,
                    "a long address wraps at the narrowest desktop width and the click target grows around the centered text");
                Call(keyboard, "ClearFocusedSuggestions");

                const string chosenAddress = "Jobb@example.invalid";
                const string longerAddress = "Jobb@example.invalid.se";
                saved.Save(Guid.NewGuid(), "Z andra jobb", SavedTextKind.Email, Encoding.Unicode.GetBytes(longerAddress));
                ReadTypedPrefix("J");
                Task.Run(() => System.Windows.Automation.AutomationElement.FromPoint(new Point(edge[6], edge[7])).SetFocus())
                    .WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
                var reader = new DesktopWordFieldReader();
                (DesktopWordField Field, string EmailPrefix) ReadFocusedEmail()
                {
                    var read = reader.BeginRead(Native.InputTarget(), includeEmailPrefix: true);
                    return read?.WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult() ?? default;
                }
                var focused = ReadFocusedEmail();
                Check(focused.Field?.Kind == DesktopInputKind.Email && focused.Field.ElementId == field.ElementId
                    && focused.EmailPrefix == "J", "the external test email field has the writing focus");
                Call(keyboard, "SetFocusedSuggestionField", focused.Field, focused.EmailPrefix);
                var emptyIcon = Field<Image>(keyboard, "emptySuggestionsIcon");
                Check(VisibleSuggestions().SequenceEqual(new[] { chosenAddress, longerAddress })
                    && emptyIcon.Visibility == Visibility.Collapsed, "both matching addresses start out visible");
                suggestions[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                for (int i = 0; i < 30 && Field<CancellationTokenSource>(keyboard, "emailInsertion") != null; i++) Pump(50);
                var completed = ReadFocusedEmail();
                Check(completed == (focused.Field, chosenAddress) && VisibleSuggestions().Length == 0
                    && emptyIcon.Visibility == Visibility.Visible, "choosing an email fills the field and restores the empty icon");
                Call(keyboard, "SetFocusedSuggestionField", null, null);
                Call(keyboard, "SetFocusedSuggestionField", completed.Field, completed.EmailPrefix);
                Check(VisibleSuggestions().Length == 0 && emptyIcon.Visibility == Visibility.Visible,
                    "refreshing the same completed field keeps the icon and hides both addresses");
                Call(keyboard, "SetFocusedSuggestionField", completed.Field, ReadTypedPrefix("Jo"));
                Check(VisibleSuggestions().SequenceEqual(new[] { chosenAddress, longerAddress })
                    && emptyIcon.Visibility == Visibility.Collapsed, "editing the completed address brings matching suggestions back");
                Call(keyboard, "ClearFocusedSuggestions");

                string TargetCommand(string command)
                {
                    targetProcess.StandardInput.WriteLine(command);
                    return ReadTarget();
                }
                var phoneKey = Field<Button>(keyboard, "phoneNumberKey");
                Check(phoneKey.Visibility == Visibility.Hidden && Grid.GetRow(phoneKey) == Grid.GetRow(keys[KeyboardLayout.NavigationKeys[^1]]) + 2,
                    "the desktop phone key sits after Page Down and a separator and starts hidden with no focus sample");
                var ordinaryElement = Task.Run(() => System.Windows.Automation.AutomationElement.FromPoint(new Point(edge[2], edge[3])))
                    .WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
                var ordinaryId = string.Join(".", ordinaryElement.GetRuntimeId());
                DesktopWordField FocusOrdinary()
                {
                    for (int attempt = 0; attempt < 6; attempt++)
                    {
                        TargetCommand("focus-ordinary");
                        Task.Run(ordinaryElement.SetFocus).WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
                        Pump(75);
                        var active = reader.ReadInsertionField();
                        if (active?.Kind == DesktopInputKind.Text && active.ElementId == ordinaryId) return active;
                    }
                    return null;
                }
                TargetCommand("readonly-ordinary");
                var readonlyField = FocusOrdinary();
                Call(keyboard, "SetFocusedSuggestionField", readonlyField, null);
                Check(readonlyField is { CanInsertText: false } && phoneKey.Visibility == Visibility.Hidden,
                    "the phone key stays hidden in a read-only field");
                TargetCommand("writable-ordinary");
                TargetCommand("clear-ordinary");
                var phoneTarget = FocusOrdinary();
                Check(phoneTarget is { CanInsertText: true }, "the ordinary text field is available for the phone key");
                Call(keyboard, "SetFocusedSuggestionField", phoneTarget, null);
                Check(phoneKey.IsVisible, "a writable field of ordinary text shows the phone key");
                phoneKey.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Pump();
                var phoneDialog = Field<PhoneNumberWindow>(keyboard, "phoneNumberWindow");
                Check(phoneDialog?.IsVisible == true && keys.Keys.Where(k => k.Label == "a").All(k => keys[k].IsEnabled),
                    "the phone key opens the number list and leaves the on-screen search keys available");
                var phoneRows = Field<StackPanel>(phoneDialog, "rows");
                var matches = phoneRows.Children.OfType<Button>().ToArray();
                Check(matches.Length == 1 && System.Windows.Automation.AutomationProperties.GetName(matches[0]) == "Mobil, +46 70-123 45 67",
                    "only the saved phone numbers are offered by the keyboard dialog");
                matches[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                for (int i = 0; i < 20 && phoneDialog.IsVisible; i++) Pump(50);
                Pump(175);
                string phoneFeedback = phoneDialog.IsVisible ? Field<TextBlock>(phoneDialog, "status").Text : "dialog closed";
                string phoneValue = TargetCommand("ordinary-content");
                Check(!phoneDialog.IsVisible && TargetCommand("phone-filled") == "yes",
                    "the selected number is inserted in the original ordinary text field (" + phoneFeedback + ", value: " + phoneValue + ")");
                TargetCommand("clear-ordinary");

                TargetCommand("readonly-rich");
                Call(keyboard, "SetFocusedSuggestionField", FieldAt(edge[8], edge[9]), null);
                Check(phoneKey.Visibility == Visibility.Hidden, "a read-only rich text group does not offer the phone key");
                TargetCommand("writable-rich");
                TargetCommand("focus-rich");
                Pump(100);
                var richTarget = reader.ReadInsertionField();
                Check(richTarget is { Kind: DesktopInputKind.Text, CanInsertText: true }
                    && richTarget.ElementId == FieldAt(edge[8], edge[9])?.ElementId,
                    "a focused rich text group is recognized like a browser contenteditable host");
                Call(keyboard, "SetFocusedSuggestionField", richTarget, null);
                Check(phoneKey.IsVisible, "the phone key is available from the rich text group");
                phoneKey.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Pump();
                phoneDialog = Field<PhoneNumberWindow>(keyboard, "phoneNumberWindow");
                Check(phoneDialog is { IsVisible: true }, "the phone picker opens for the rich text group");
                Field<StackPanel>(phoneDialog, "rows").Children.OfType<Button>().Single()
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                for (int i = 0; i < 20 && phoneDialog.IsVisible; i++) Pump(50);
                Pump(175);
                Check(!phoneDialog.IsVisible
                    && JsonSerializer.Deserialize<string>(TargetCommand("rich-content")) == "Före: +46 70-123 45 67 efter",
                    "the number is inserted at the rich text caret while preserving the surrounding text");

                var accentTarget = FocusOrdinary();
                var accentLayout = Native.DesktopInputLayout();
                if (accentTarget != null && Native.PendingKeyboardAccent(accentLayout) == null
                    && Native.TranslateKey(accentLayout, 0x1B, false, false, false, false) == "¨"
                    && Native.TranslateKey(accentLayout, 0x1E, false, false, false, false) == "a")
                {
                    // Only the temporary fixture can receive these two sample keystrokes.
                    var previousGuard = Native.AdditionalInputGuard;
                    Native.AdditionalInputGuard = () => DesktopContext.IsCurrentInputDesktop
                        && Native.InputTarget() == (accentTarget.Active, accentTarget.Focus);
                    bool sentAccent = false;
                    try
                    {
                        Check(sentAccent = Native.PressKey(0x1B, false), "the Swedish accent key reaches the ordinary test field");
                        Pump(100);
                        Check(Native.PendingKeyboardAccent(accentLayout) == "¨", "Windows reports the pending diaeresis without consuming it");
                        var translationCache = (System.Collections.IDictionary)typeof(Native)
                            .GetField("CharacterCache", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
                        translationCache.Clear();
                        typeof(KeyboardWindow).GetField("displayedKeyboardLayer", Fields).SetValue(keyboard, -1);
                        Call(keyboard, "RefreshKeyboardLabels");
                        string Legend(string label) => (string)keys.Single(pair => pair.Key.Label == label).Value.Content;
                        Check(string.Equals(Legend("q"), "q", StringComparison.OrdinalIgnoreCase)
                            && string.Equals(Legend("a"), "a", StringComparison.OrdinalIgnoreCase)
                            && string.Equals(Legend("ä"), "ä", StringComparison.OrdinalIgnoreCase)
                            && translationCache.Count == 0,
                            "a fresh keyboard draws the correct Swedish labels without caching a pending accent");
                        Check(Native.PendingKeyboardAccent(accentLayout) == "¨" && Native.PressKey(0x1E, false),
                            "refreshing the labels leaves the pending accent available to real typing");
                        Pump(100);
                        Check(string.Equals(JsonSerializer.Deserialize<string>(TargetCommand("ordinary-content")), "ä", StringComparison.OrdinalIgnoreCase)
                            && Native.PendingKeyboardAccent(accentLayout) == null,
                            "real typing composes the accent into ä in the test field");
                        Call(keyboard, "RefreshKeyboardLabels");
                        Check(translationCache.Count > 0, "clean Swedish legends are cached after the accent is consumed");
                    }
                    finally
                    {
                        if (sentAccent && Native.PendingKeyboardAccent(accentLayout) == "¨") Native.PressKey(0x39, false);
                        Native.AdditionalInputGuard = previousGuard;
                        TargetCommand("clear-ordinary");
                    }
                }
                else Console.WriteLine("The native Swedish accent check requires a focused field and a keyboard with the test accent key.");

                var passwordElement = Task.Run(() =>
                    System.Windows.Automation.AutomationElement.FromPoint(new Point(edge[4], edge[5])))
                    .WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
                var passwordId = string.Join(".", passwordElement.GetRuntimeId());
                DesktopWordField FocusPasswordField()
                {
                    for (int attempt = 0; attempt < 6; attempt++)
                    {
                        TargetCommand("focus-password");
                        Task.Run(passwordElement.SetFocus).WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
                        Pump(75);
                        var active = reader.ReadInsertionField();
                        if (active is { IsPassword: true } && active.ElementId == passwordId) return active;
                    }
                    return null;
                }
                saved.Save(Guid.NewGuid(), "Gmail", SavedTextKind.Password, Encoding.Unicode.GetBytes(PasswordFixture));
                saved.Save(Guid.NewGuid(), "Outlook", SavedTextKind.Password, Encoding.Unicode.GetBytes("Andra testvärdet"));
                TargetCommand("seed-password");
                var protectedField = FocusPasswordField();
                var passwordAction = Field<Button>(keyboard, "passwordSuggestionAction");
                Check(protectedField?.IsPassword == true, "the external password field is recognized from actual focus");
                Call(keyboard, "SetFocusedSuggestionField", protectedField, null);
                Check(passwordAction.Visibility == Visibility.Visible && emptyIcon.Visibility == Visibility.Collapsed
                    && VisibleSuggestions().Length == 0, "the password field shows a dedicated choice instead of ordinary suggestions");
                Render(keyboard, Path.Combine(output, "desktop-password-action.png"));

                PasswordSuggestionWindow OpenPicker()
                {
                    passwordAction.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Pump();
                    return Field<PasswordSuggestionWindow>(keyboard, "passwordPicker");
                }
                IEnumerable<T> PickerElements<T>(DependencyObject item) where T : DependencyObject
                {
                    if (item is T match) yield return match;
                    for (int i = 0; i < VisualTreeHelper.GetChildrenCount(item); i++)
                        foreach (var descendant in PickerElements<T>(VisualTreeHelper.GetChild(item, i))) yield return descendant;
                }
                Button Gmail(PasswordSuggestionWindow picker) => PickerElements<Button>(picker).Single(button =>
                    System.Windows.Automation.AutomationProperties.GetName(button) == "Gmail");
                var pendingHello = new TaskCompletionSource<WindowsHelloResult>();
                Task<WindowsHelloResult> nextVerification = pendingHello.Task;
                IntPtr verificationOwner = IntPtr.Zero;
                keyboard.GetType().GetField("verifyPassword", Fields).SetValue(keyboard,
                    (Func<IntPtr, System.Threading.CancellationToken, Task<WindowsHelloResult>>)((owner, _) =>
                    {
                        verificationOwner = owner;
                        return nextVerification;
                    }));
                var dwell = Field<DwellTracker>(keyboard, "dwellTracker");
                int visitBeforeHello = dwell.VisitVersion;
                var picker = OpenPicker();
                Check(picker is { IsVisible: true, IsUnlocked: false }
                    && verificationOwner == new WindowInteropHelper(picker).Handle
                    && PickerElements<TextBlock>(picker).All(text => text.Text is not ("Gmail" or "Hemligt" or "Outlook")),
                    "Windows Hello is requested before any credential names appear");
                Check(new[] { "0", "1", "BkSp", "Enter", "Sft" }.All(label =>
                    keys.Any(pair => pair.Key.Label == label && pair.Value.IsEnabled)),
                    "SoftKey keeps PIN typing keys usable throughout Windows Hello verification");
                Check(dwell.VisitVersion != visitBeforeHello, "opening verification invalidates a previously queued dwell click");
                Native.KeepOnTop(protectedField.Active);
                var pinPoint = new Native.POINT { X = edge[4], Y = edge[5] };
                var dwellTarget = (DwellTarget)Call(keyboard, "GetDwellTarget", pinPoint);
                Check(Native.IsWindowAt(pinPoint, protectedField.Active) && dwellTarget == DwellTarget.External,
                    "a password field in a separate window remains a dwell target during verification");
                int dwellClicks = 0;
                var mouseField = keyboard.GetType().GetField("mouseActions", Fields);
                var originalMouse = Field<MouseActionState>(keyboard, "mouseActions");
                try
                {
                    mouseField.SetValue(keyboard, new MouseActionState(_ => { dwellClicks++; return true; }, _ => false, _ => false, _ => false));
                    Call(keyboard, "PerformDwell", dwellTarget);
                    Check(dwellClicks == 1, "a completed dwell still issues a mouse click while verification is pending");
                }
                finally { mouseField.SetValue(keyboard, originalMouse); }
                int unintendedPresses = 0;
                var inputField = keyboard.GetType().GetField("keyInput", Fields);
                inputField.SetValue(keyboard, (Func<KeyDef, bool>)(_ => { unintendedPresses++; return true; }));
                Call(keyboard, "Press", keys.Keys.First(key => key.Label == "1"));
                Check(unintendedPresses == 0, "a PIN key sends no input to an ordinary window during verification");
                inputField.SetValue(keyboard, (Func<KeyDef, bool>)(_ => true));
                pendingHello.SetResult(WindowsHelloResult.Cancelled);
                Pump(100);
                Check(!picker.IsVisible && TargetCommand("password-unmodified") == "yes",
                    "cancelling Windows Hello closes the picker without filling a password");
                Check(!WindowsHelloResult.Unavailable.AllowsPasswordUse() && !WindowsHelloResult.Cancelled.AllowsPasswordUse(),
                    "an unavailable or cancelled prompt cannot authorize password access");

                protectedField = FocusPasswordField();
                Call(keyboard, "SetFocusedSuggestionField", protectedField, null);
                nextVerification = Task.FromResult(WindowsHelloResult.Verified);
                picker = OpenPicker();
                Check(picker is { IsVisible: true } && picker.Owner == keyboard && Field<bool>(keyboard, "mainWindowActionsLocked")
                    && PickerElements<Button>(picker).Where(button => button.Content is DockPanel)
                        .Select(System.Windows.Automation.AutomationProperties.GetName)
                        .SequenceEqual(new[] { "Gmail", "Hemligt", "Outlook" })
                    && PickerElements<TextBlock>(picker).All(text => !text.Text.Contains(PasswordFixture)),
                    "verification unlocks the picker with only the saved password names");
                Render(picker, Path.Combine(output, "desktop-password-picker.png"));
                Check(picker.ActualWidth <= 500 && picker.ActualHeight <= 460
                    && Gmail(picker).ActualWidth >= picker.ActualWidth - 55 && Gmail(picker).ActualHeight >= 52,
                    "the password cards keep a full-width dwell target for each name");

                var differentField = FocusOrdinary();
                Check(differentField != null && differentField.Active == protectedField.Active
                    && differentField.ElementId != protectedField.ElementId, "the external focus moved inside the same window");
                Gmail(picker).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Pump(200);
                Check(picker.IsVisible && TargetCommand("password-unmodified") == "yes"
                    && PickerElements<TextBlock>(picker).Any(text => text.Text == "Välj lösenordsfältet och öppna listan igen."),
                    "a picker never fills a different field in the same window");
                picker.Close();
                Pump();

                protectedField = FocusPasswordField();
                Check(protectedField?.IsPassword == true, "the password field can be focused again after closing the picker");
                Call(keyboard, "SetFocusedSuggestionField", protectedField, null);
                nextVerification = Task.FromResult(WindowsHelloResult.NotConfigured);
                picker = OpenPicker();
                Check(picker is { IsVisible: true, IsUnlocked: false }, "unconfigured Windows Hello keeps passwords locked");
                picker.Close();
                Pump();
                protectedField = FocusPasswordField();
                Call(keyboard, "SetFocusedSuggestionField", protectedField, null);
                nextVerification = Task.FromResult(WindowsHelloResult.Verified);
                picker = OpenPicker();
                Check(picker is { IsVisible: true, IsUnlocked: true }, "verified Windows Hello unlocks the picker");
                Gmail(picker).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                for (int i = 0; i < 30 && picker.IsVisible; i++) Pump(50);
                string fillFeedback = picker.IsVisible
                    ? PickerElements<TextBlock>(picker).FirstOrDefault(text => text.IsVisible && text.Text is
                        "Välj lösenordsfältet och öppna listan igen." or "Windows kunde inte fylla i lösenordet." or
                        "Släpp de aktiva tangenterna och försök igen.")?.Text
                    : null;
                Check(!picker.IsVisible, "choosing a saved password closes the picker" + (fillFeedback == null ? "" : " (" + fillFeedback + ")"));
                Pump(150);
                Check(TargetCommand("password-filled") == "yes", "the selected password replaces the previous characters");
                Call(keyboard, "SetFocusedSuggestionField", protectedField, null);
                Check(passwordAction.Visibility == Visibility.Collapsed && emptyIcon.Visibility == Visibility.Visible,
                    "the empty icon returns after a saved password is filled");
                Call(keyboard, "ClearFocusedSuggestions");

                var legacy = new SavedTextEntry(Guid.NewGuid(), "Gammal text", SavedTextKind.Text, new byte[] { 1, 2, 3 });
                storage.Save("saved-text.json", new[] { legacy }, keepBackup: false);
                var secret = Encoding.Unicode.GetBytes("Testlösen123!");
                SavedTextEntry chosen = null;
                string[] ordinaryWords = ["arbete", "familj", "frihet", "hemma", "musik", "tack", "välkommen"];
                var original = new WordListWindow(() => ordinaryWords, _ => null, _ => null, (_, _) => null);
                ShowOffscreen(original);
                Size originalSize = original.WordsPage.RenderSize;
                original.Close();

                var dialog = new TabbedWordListWindow(() => ordinaryWords, _ => null, _ => null, (_, _) => null,
                    saved, hasTarget: true, passwordTarget: true,
                    item => { chosen = item; return Task.FromResult<string>(null); }, specificSuggestionsEnabled: true, _ => true);
                try
                {
                    ShowOffscreen(dialog);
                    var tabs = Field<TabControl>(dialog, "tabs");
                    Check(dialog.WordsPage.RenderSize == originalSize, "the ordinary word-list body keeps its original dimensions");
                    Render(dialog, Path.Combine(output, "ordinary-words-tab.png"));
                    ((System.Windows.Automation.Provider.ISelectionItemProvider)
                        new System.Windows.Automation.Peers.TabItemAutomationPeer(tabs.Items[1],
                            new System.Windows.Automation.Peers.TabControlAutomationPeer(tabs))
                            .GetPattern(System.Windows.Automation.Peers.PatternInterface.SelectionItem)).Select();
                    FinishTabTransition();
                    var editor = Field<SavedSuggestionsPage>(dialog, "specific");
                    var entries = Field<ListBox>(editor, "entries");
                    Check(dialog.IsSpecific && entries.Items.Count == 0 && !editor.IsEditing,
                        "the specific tab opens as a list and excludes previously saved free text");
                    var kinds = Field<Dictionary<SavedTextKind, RadioButton>>(editor, "kinds");

                    void NewSuggestion(SavedTextKind kind, string name, string value)
                    {
                        Call(editor, "OpenEditor", new object[] { null });
                        ((System.Windows.Automation.Provider.ISelectionItemProvider)
                            new System.Windows.Automation.Peers.RadioButtonAutomationPeer(kinds[kind])
                                .GetPattern(System.Windows.Automation.Peers.PatternInterface.SelectionItem)).Select();
                        Field<TextBox>(editor, "name").Text = name;
                        if (kind == SavedTextKind.Password) Field<PasswordBox>(editor, "secret").Password = value;
                        else Field<TextBox>(editor, "text").Text = value;
                    }

                    NewSuggestion(SavedTextKind.Email, "Privat e-post", "prov@example.invalid");
                    Call(editor, "SaveEntry");
                    Check(saved.Read().Single().Kind == SavedTextKind.Email && !editor.IsEditing,
                        "saving an email returns to the list");

                    NewSuggestion(SavedTextKind.Password, "Mitt konto", "Testlösen123!");
                    var password = Field<PasswordBox>(editor, "secret");
                    Check(password.IsVisible && !Field<TextBox>(editor, "text").IsVisible,
                        "a saved password is entered in the masked field");
                    Call(editor, "SaveEntry");
                    Check(password.SecurePassword.Length == 0, "saving clears the password field");

                    NewSuggestion(SavedTextKind.Phone, "", "inte ett nummer");
                    Call(editor, "SaveEntry");
                    Check(editor.IsEditing && saved.Read().Length == 2, "a non-number is rejected");
                    Field<TextBox>(editor, "text").Text = "+46 70-123 45 67";
                    Render(dialog, Path.Combine(output, "specific-phone-editor.png"));
                    Call(editor, "SaveEntry");
                    Check(saved.Read().Length == 3 && !editor.IsEditing
                        && saved.Read().Single(item => item.Kind == SavedTextKind.Phone).Name == "+46 70-123 45 67"
                        && storage.Load("saved-text.json", Array.Empty<SavedTextEntry>()).Any(item => item.Id == legacy.Id),
                        "a formatted phone number can be saved without a name while legacy entries are preserved");

                    entries.UpdateLayout();
                    var phoneRow = (ListBoxItem)entries.ItemContainerGenerator.ContainerFromIndex(2);
                    ((System.Windows.Automation.Provider.ISelectionItemProvider)
                        new System.Windows.Automation.Peers.ListBoxItemAutomationPeer(entries.Items[2],
                            new System.Windows.Automation.Peers.ListBoxAutomationPeer(entries))
                            .GetPattern(System.Windows.Automation.Peers.PatternInterface.SelectionItem)).Select();
                    entries.UpdateLayout();
                    Check(phoneRow.ActualHeight >= 47 && phoneRow.IsSelected && !editor.IsEditing,
                        "the full-size phone row is selectable without opening the editor");
                    Render(dialog, Path.Combine(output, "specific-suggestions-tab.png"));
                    var fillPhone = Descendants<Button>(phoneRow).Single(button =>
                        System.Windows.Automation.AutomationProperties.GetName(button) == "Fyll i +46 70-123 45 67");
                    fillPhone.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Pump();
                    Check(chosen?.Kind == SavedTextKind.Phone && !dialog.IsVisible
                        && Encoding.Unicode.GetString(SavedTextStore.Open(chosen)) == "+46 70-123 45 67",
                        "using a phone suggestion returns the original number and closes the dialog");
                }
                finally { if (dialog.IsVisible) dialog.Close(); }
                var entry = saved.Read().Single(item => item.Kind == SavedTextKind.Password);
                Check(SavedTextStore.Open(entry).SequenceEqual(secret) && !entry.Encrypted.SequenceEqual(secret),
                    "only the chosen password is decrypted on demand and stored as encrypted data");
                Check(saved.Remove(entry.Id) && saved.Read().All(item => item.Id != entry.Id)
                    && !File.Exists(Path.Combine(folder, "saved-text.json.bak")),
                    "removed saved passwords are absent from the list and its storage backups");
            }
            finally { keyboard.EnablePreviewClose(); keyboard.Close(); }
        }
        finally
        {
            if (!targetProcess.HasExited)
            {
                targetProcess.StandardInput.WriteLine("close");
                targetProcess.WaitForExit(5000);
            }
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    static void SignInToolbar(string output)
    {
        var logonToolbar = new DragKeyWindow(() => { }, () => { }, () => { }, () => { }, true);
        try
        {
            logonToolbar.SetDockLayout(true, false);
            logonToolbar.Refresh(true, MouseAction.Left, false, true);
            logonToolbar.Width = 44; logonToolbar.Height = 38;
            ShowOffscreen(logonToolbar); Render(logonToolbar, Path.Combine(output, "logon-autoclick-only.png"));
            Check(Field<System.Windows.Controls.Primitives.UniformGrid>(logonToolbar, "buttons").Children.Count == 1,
                "the rendered sign-in toolbar has exactly one autoclick control");
            var autoClick = Field<DragKeyButton>(logonToolbar, "autoClick");
            var artwork = (Viewbox)autoClick.Content;
            Check(artwork.Child is Image icon && icon.Source == DragKeySymbols.Image(DragKeySymbol.AutoClick)
                && artwork.Width == DragKeyButton.SignInIconSize && artwork.Height == DragKeyButton.SignInIconSize
                && autoClick.Padding == new Thickness(0),
                "the sign-in panel shares the desktop AutoClick drawing at its enlarged icon size");
            var signInIcon = (DragKeyIconImage)artwork.Child;
            Check(signInIcon.UsesCompactArtwork == (DragKeyButton.SignInIconSize * VisualTreeHelper.GetDpi(signInIcon).DpiScaleX < DragKeyIconImage.CompactPixelLimit),
                "sign-in chooses the AutoClick drawing for the actual screen pixel size");
        }
        finally { logonToolbar.CloseWithApplication(); }
    }

    static void CornerLaunchGesture()
    {
        var old = JsonSerializer.Deserialize<EdgeLaunchSettings>("""{"Position":3,"SizePercent":9}""");
        Check(old == new EdgeLaunchSettings(EdgeLaunchPosition.Left, 9) && old.HoldMilliseconds == 2000 && old.MovementTolerance && !old.PlayStartupSound,
            "old edge settings retain placement and size with safe defaults for missing fields");
        var wav = EdgeLaunchSound.CreateChime();
        Check(wav.AsSpan(0, 4).SequenceEqual("RIFF"u8) && wav.AsSpan(8, 4).SequenceEqual("WAVE"u8)
            && BitConverter.ToInt32(wav, 24) == 24000 && BitConverter.ToInt32(wav, 40) == wav.Length - 44
            && wav.Length == 24044 && wav.Skip(44).Any(b => b != 0),
            "preview and startup use the same half-second PCM chime");
        Check((old with { HoldMilliseconds = -1 }).Normalize().HoldMilliseconds == 1000
            && (old with { HoldMilliseconds = int.MaxValue }).Normalize().HoldMilliseconds == 4000
            && (old with { HoldMilliseconds = 1340 }).Normalize().HoldMilliseconds == 1250,
            "stored durations are bounded and aligned to the slider");
        var zone = new Native.RECT { Left = 100, Top = 100, Right = 130, Bottom = 200 };
        var gesture = new EdgeLaunchGesture(old);
        int? Sample(int x, long t) => gesture.Observe(zone, new Native.POINT { X = x, Y = 120 }, t);
        Check(Sample(110, 0) == null && Sample(110, 2500) == null && Sample(110, 2600) == null,
            "a pointer left over the target when SoftKey closes cannot immediately reopen it");
        Check(Sample(0, 2700) == null && Sample(110, 2800) == 0, "leaving then entering arms the countdown");
        Check(Sample(115, 2900) == 100 && Sample(99, 3000) == 100 && gesture.Paused
            && Sample(98, 3200) == 100 && Sample(111, 3299) == 100 && !gesture.Paused && Sample(109, 3399) == 200,
            "a brief slip pauses and resumes the hold without counting time outside");
        Check(Sample(99, 3400) == 200 && Sample(99, 3700) == null && Sample(105, 3800) == 0,
            "300 milliseconds outside cancels the hold");
        Check(Sample(99, 3900) == 0 && Sample(80, 3910) == null && Sample(105, 3950) == 0,
            "leaving the nine pixel margin cancels immediately");
        Check(Sample(110, 5400) == 0, "missing samples restart the countdown");
        for (int time = 5500; time < 7400; time += 100) Sample(111, time);
        Check(Sample(110, 7400) == 2000 && Sample(110, 7500) == null && Sample(110, 9600) == null,
            "a complete hold triggers once until the pointer leaves");
        gesture = new EdgeLaunchGesture(old with { HoldMilliseconds = 1250, MovementTolerance = false });
        Sample(80, 0);
        Check(Sample(110, 50) == 0 && Sample(99, 200) == null && Sample(100, 300) == 0,
            "disabling tolerance restores immediate cancellation");
        for (int time = 400; time < 1500; time += 100) Sample(110, time);
        Check(Sample(110, 1549) == 1249 && Sample(110, 1550) == 1250, "the configured quarter-second duration controls launch");
    }

    static void EdgeLaunchFirstFrame()
    {
        var flyout = new EdgeLaunchFlyout { Opacity = 0 };
        var progress = Field<ProgressBar>(flyout, "progress");
        Check(WindowPositioning.TryPrimaryWorkArea(out var area), "the edge launch test can read the primary work area");
        var settings = new EdgeLaunchSettings(EdgeLaunchPosition.TopRight, 6);
        var zone = settings.Target(area);
        try
        {
            var foreground = Native.ForegroundWindow;
            Check(flyout.Position(area, settings), "the edge flyout can position its hidden window");
            var handle = new WindowInteropHelper(flyout).Handle;
            Native.GetWindowRect(handle, out var initial);
            Check(!Native.WindowIsVisible(handle) && initial.Right == area.Right && initial.Top == area.Top,
                "the edge flyout is already at its target before it becomes visible");
            flyout.UpdateCountdown(0);
            flyout.Show();
            Check(AtZone(), "the edge flyout opens at the target");
            Check(Native.ForegroundWindow == foreground, $"the edge flyout opens without moving focus ({foreground} to {Native.ForegroundWindow}, flyout {handle})");
            Pump(80);
            if (SystemParameters.ClientAreaAnimation)
            {
                double first = progress.Value;
                Pump(80);
                Check(first > 0 && progress.Value > first && progress.Value < 1,
                    "the edge progress advances between pointer samples");
            }
            else
            {
                flyout.UpdateCountdown(200);
                Check(!progress.HasAnimatedProperties && Math.Abs(progress.Value - 0.1) < 0.001,
                    "the edge progress honors the Windows reduced-animation setting");
            }
            flyout.UpdateCountdown(500, true);
            Pump(110);
            Check(!progress.HasAnimatedProperties && progress.Value == 0.25 && Field<TextBlock>(flyout, "remaining").Text == "1,5 s",
                "pausing stops the animation as well as the numeric countdown");
            flyout.UpdateCountdown(500);
            Pump(120);
            Check(!SystemParameters.ClientAreaAnimation || progress.Value > 0.25, "resuming restarts only the remaining animation");
            flyout.Hide();
            flyout.Show();
            Pump();
            Check(AtZone(), "the same edge window reopens at the same bounds");

            var label = Field<TextBlock>(flyout, "label");
            var remaining = Field<TextBlock>(flyout, "remaining");
            int sounds = 0, launches = 0;
            bool sta = false;
            using (var attempt = new EdgeLaunchAttempt(flyout, 100, true, () => sounds++, (_, _) =>
            {
                sta = Thread.CurrentThread.GetApartmentState() == ApartmentState.STA;
                Interlocked.Increment(ref launches);
                return true;
            }))
            {
                Check(sounds == 1 && launches == 0 && label.Text == "SoftKey startar…" && !remaining.IsVisible,
                    "zero triggers the chime and replaces the timer before starting SoftKey");
                Pump(EdgeLaunchFlyout.TransitionMs + 150);
                var moved = Field<Viewbox>(flyout, "card");
                Point center = moved.PointToScreen(new Point(moved.ActualWidth / 2, moved.ActualHeight / 2));
                Check(Math.Abs(center.X - (area.Left + area.Right) / 2.0) < 2
                    && Math.Abs(center.Y - (area.Top + area.Bottom) / 2.0) < 2 && moved.ActualWidth > 224,
                    "the flyout expands to the center of the primary work area");
                Check(attempt.IsPending(800) && SpinWait.SpinUntil(() => Volatile.Read(ref launches) == 1, 2000) && sta
                    && attempt.IsPending(5000) && sounds == 1
                    && Native.ForegroundWindow == foreground && progress.Value == 1
                    && progress.HasAnimatedProperties == SystemParameters.ClientAreaAnimation,
                    "the passive launch animation does not replay the chime or take focus");
                string id = "test-" + Guid.NewGuid().ToString("N");
                var splash = new SoftKeyStartupSplashWindow(91, fromEdge: true) { Opacity = 0 };
                try
                {
                    using var shown = splash.SignalEdgeLaunchWhenRendered(id);
                    Check(shown != null && !DesktopStartupReady.IsSplashShown(id),
                        "creating the splash alone does not dismiss the edge indicator");
                    splash.Show();
                    for (int i = 0; i < 30 && !DesktopStartupReady.IsSplashShown(id); i++) Pump();
                    var actual = Field<EdgeStartupCard>(splash, "edgeCard");
                    Point handoff = actual.PointToScreen(new Point(actual.ActualWidth / 2, actual.ActualHeight / 2));
                    Check((center - handoff).Length < 2.5 && Math.Abs(actual.ActualWidth - moved.ActualWidth) < 2,
                        $"the rendered splash and the moving card match at handoff ({center}, {handoff}, widths {moved.ActualWidth}/{actual.ActualWidth})");
                    Check(DesktopStartupReady.IsSplashShown(id) && !DesktopStartupReady.IsSet(id) && sounds == 1,
                        "the rendered splash signals handoff without claiming keyboard readiness or replaying the chime");
                }
                finally { splash.AllowCloseAndClose(); }
                Check(!DesktopStartupReady.IsSplashShown(id), "the edge handoff signal is scoped to the app lifetime");
            }
            Check(!flyout.IsVisible && !progress.HasAnimatedProperties && remaining.Visibility == Visibility.Visible,
                "handoff hides the card and stops its animation");
            flyout.UpdateCountdown(0);
            flyout.Show();
            int calls = 0;
            using (var failed = new EdgeLaunchAttempt(flyout, 0, false, () => sounds++, (n, _) =>
            {
                Interlocked.Increment(ref calls);
                if (n == 0) throw new InvalidOperationException();
                return false;
            }))
            {
                for (int n = 0; n <= 2; n++)
                {
                    int time = 600 + 1000 * n;
                    failed.IsPending(time);
                    Check(SpinWait.SpinUntil(() => Volatile.Read(ref calls) == n + 1, 2000), "ordered edge attempt " + n);
                    string expected = n < 2 ? "Försök " + (n + 1) + " av 2" : "Kunde inte starta SoftKey";
                    for (int i = 0; i < 40; i++)
                    {
                        Pump(10);
                        failed.IsPending(time + 100);
                        if (Descendants<TextBlock>(flyout).Any(t => t.Text == expected)) break;
                    }
                    Check(Descendants<TextBlock>(flyout).Any(t => t.Text == expected), "edge backup state " + expected);
                }
                Check(sounds == 1 && calls == 3 && !failed.IsPending(5500),
                    "startup failures stop after two retries, without extra sound");
            }
            flyout.UpdateCountdown(0);
            flyout.Show();
            calls = 0;
            using (var delayed = new EdgeLaunchAttempt(flyout, 0, true, () => sounds++, (n, _) =>
                Interlocked.Increment(ref calls) == n + 1))
            {
                delayed.IsPending(600);
                Check(SpinWait.SpinUntil(() => Volatile.Read(ref calls) == 1, 2000), "the first request was sent");
                Pump();
                Check(delayed.IsPending(15600) && label.Text == "SoftKey försöker igen…" && calls == 1,
                    "no startup confirmation triggers the reserve path");
                delayed.IsPending(16400);
                Check(SpinWait.SpinUntil(() => Volatile.Read(ref calls) == 2, 2000)
                    && delayed.IsPending(17000) && sounds == 2, "one automatic retry after timeout without replaying sound");
            }
            using (var stopped = new EdgeLaunchAttempt(flyout, 0, false, () => sounds++, (_, _) =>
                Interlocked.Increment(ref calls) > 0)) { }
            Pump();
            Check(calls == 2, "disposing before launch cancels the queued attempt");
            using (var blocked = new EdgeLaunchAttempt(flyout, 0, false, () => sounds++, (_, token) =>
            {
                Interlocked.Increment(ref calls);
                return SpinWait.SpinUntil(() => token.IsCancellationRequested, 3000);
            }))
            {
                blocked.IsPending(600);
                Check(SpinWait.SpinUntil(() => Volatile.Read(ref calls) == 3, 2000) && blocked.IsPending(15600)
                    && label.Text == "Starten dröjer" && !blocked.IsPending(18400) && blocked.Exhausted && calls == 3,
                    "an outstanding system call cannot spawn concurrent startup attempts");
            }
            flyout.UpdateCountdown(0);
            Check(label.Text == "Starta SoftKey" && remaining.Text == "2,0 s"
                && progress.Foreground == SoftKeyPopupDesign.Accent && sounds == 2,
                "the next countdown restores the normal label, time and color");

            bool AtZone()
            {
                var marker = Field<Border>(flyout, "marker");
                var start = marker.PointToScreen(new Point());
                var end = marker.PointToScreen(new Point(marker.ActualWidth, marker.ActualHeight));
                return Native.GetWindowRect(handle, out var bounds) && bounds.Equals(initial)
                    && Math.Abs(start.X - zone.Left) <= 1 && Math.Abs(start.Y - zone.Top) <= 1
                    && Math.Abs(end.X - zone.Right) <= 1 && Math.Abs(end.Y - zone.Bottom) <= 1;
            }
        }
        finally { flyout.Close(); }
    }

    static void EdgeLaunchGeometry()
    {
        var area = new Native.RECT { Left = -1200, Top = 20, Right = 0, Bottom = 820 };
        (EdgeLaunchPosition Position, int Left, int Top, int Width, int Height)[] expected =
        [
            (EdgeLaunchPosition.TopLeft, -1200, 20, 80, 80), (EdgeLaunchPosition.Top, -760, 20, 320, 80),
            (EdgeLaunchPosition.TopRight, -80, 20, 80, 80), (EdgeLaunchPosition.Left, -1200, 260, 80, 320),
            (EdgeLaunchPosition.Right, -80, 260, 80, 320), (EdgeLaunchPosition.BottomLeft, -1200, 740, 80, 80),
            (EdgeLaunchPosition.Bottom, -760, 740, 320, 80), (EdgeLaunchPosition.BottomRight, -80, 740, 80, 80)
        ];
        foreach (var (position, x, y, width, height) in expected)
        {
            var selection = new EdgeLaunchSettings(position, 10);
            var zone = selection.Target(area);
            Check(zone.Left == x && zone.Top == y && zone.Right == x + width && zone.Bottom == y + height,
                "the preview and worker geometry anchor and size " + position + " within the actual work area");
        }
        foreach (var position in Enum.GetValues<EdgeLaunchPosition>())
        {
            bool fits = true;
            foreach (var (w, h) in new[] { (1920, 1080), (1024, 600), (375, 640), (280, 180) })
            foreach (int percent in new[] { 1, 6, 12, 20 })
            {
                var bounds = new Rect(0, 0, w, h);
                var target = new EdgeLaunchSettings(position, percent).Target(new Native.RECT { Right = w, Bottom = h });
                var marker = new Rect(target.Left, target.Top, target.Right - target.Left, target.Bottom - target.Top);
                var card = EdgeLaunchFlyout.CardBounds(bounds, marker, position);
                fits &= bounds.Contains(card) && !card.IntersectsWith(marker) && card.Width >= 200 && card.Height >= 62;
            }
            Check(fits, $"the {position} countdown fits beside the target at all tested sizes");
        }
        var small = new EdgeLaunchSettings(EdgeLaunchPosition.TopRight, 1);
        var large = small with { SizePercent = 20 };
        var point = new Native.POINT { X = -150, Y = 50 };
        Check(!EdgeLaunchSettings.Contains(small.Target(area), point) && EdgeLaunchSettings.Contains(large.Target(area), point)
            && !EdgeLaunchSettings.Contains(large.Target(area), new Native.POINT { X = 0, Y = 50 }),
            "increasing the activation area admits more starting and holding points, without crossing the work area");
        Check(new EdgeLaunchSettings((EdgeLaunchPosition)99, 40).Normalize() == new EdgeLaunchSettings(EdgeLaunchPosition.TopRight, 20),
            "legacy defaults and malformed saved values use known positions and bounded sizes");
    }

    static void ProfileBackupRoundTrip()
    {
        var directory = Directory.CreateTempSubdirectory("SoftKey-profile-backup-");
        try
        {
            var storage = new JsonFileStorage(directory.FullName);
            var current = new Settings { DwellMs = 810, JitterPx = 25, ShareKeyboardLayoutAtSignIn = true };
            Check(storage.Save("settings.json", current), "the profile test starts with an existing configuration");
            var path = Path.Combine(directory.FullName, "test" + ProfileBackup.Extension);
            var resizeReference = new DragKeyResizeReference(860, 372);
            new ProfileBackup(1, new Settings { DwellMs = 920, JitterPx = 28, DragKeyResizeReference = resizeReference },
                new Dictionary<string, int> { ["fönster"] = 5, ["huvud"] = 4 }).Write(path);
            var restored = ProfileBackup.Read(path);
            var originalBytes = File.ReadAllBytes(path);
            var largeWords = Enumerable.Range(0, 80_000).ToDictionary(i => new string('a', 225) + i, _ => 1);
            try
            {
                new ProfileBackup(1, current, largeWords).Write(path);
                throw new Exception("Oversized export unexpectedly succeeded");
            }
            catch (InvalidDataException ex)
            {
                Check(ex.Message.Contains("16 MiB") && File.ReadAllBytes(path).SequenceEqual(originalBytes)
                    && !Directory.EnumerateFiles(directory.FullName, "*.tmp").Any(),
                    "an oversized export preserves the previous readable backup and cleans up its temporary file");
            }
            var words = restored.MergeWords(new Dictionary<string, int> { ["fönster"] = 12, ["bord"] = 2 });
            Check(words.Count == 3 && words["fönster"] == 12 && words["huvud"] == 4 && words["bord"] == 2,
                "import merges words without losing current words or usage counts");
            Check(restored.StageSettings(storage, current) && storage.Load("settings.json", new Settings()).DwellMs == 810,
                "import stages settings without applying them to the running keyboard");
            var applied = storage.ApplyStaged<Settings>(ProfileBackup.PendingSettings, "settings.json");
            Check(applied is { DwellMs: 920, JitterPx: 28, ShareKeyboardLayoutAtSignIn: true }
                && applied.DragKeyResizeReference == resizeReference
                && !applied.EmojiKeyEnabled && applied.EmojiColorEnabled && applied.EmojiKeySymbol == EmojiCatalog.DefaultButtonEmoji
                && storage.ApplyStaged<Settings>(ProfileBackup.PendingSettings, "settings.json") == null
                && storage.Load("settings.json.bak", new Settings()).DwellMs == 810,
                "first startup applies the staged configuration once and retains the preceding profile");

            var emojiBackupPath = Path.Combine(directory.FullName, "emoji-backup" + ProfileBackup.Extension);
            var emojiSettings = new Settings
            {
                EmojiKeyEnabled = true,
                EmojiColorEnabled = false,
                EmojiKeySymbol = "🎉",
                RecentEmojis = new[] { "🎉", "☕" },
                FavoriteEmojis = new[] { "❤️", "👍" },
                WordSuggestionPlacement = WordSuggestionPlacement.Top
            };
            ProfileBackup.Create(ProfileBackupParts.KeyboardAndDragKey, emojiSettings, new StartupChoices(false, false, false),
                new EdgeLaunchConfiguration(false, EdgeLaunchSettings.Default), new Dictionary<string, int>(), null).Write(emojiBackupPath);
            var readEmojiBackup = ProfileBackup.Read(emojiBackupPath);
            var appliedEmojiTarget = new Settings();
            readEmojiBackup.Keyboard.ApplyTo(appliedEmojiTarget);
            Check(appliedEmojiTarget.EmojiKeyEnabled && !appliedEmojiTarget.EmojiColorEnabled
                && appliedEmojiTarget.EmojiKeySymbol == "🎉"
                && appliedEmojiTarget.RecentEmojis.SequenceEqual(new[] { "🎉", "☕" })
                && appliedEmojiTarget.FavoriteEmojis.SequenceEqual(new[] { "❤️", "👍" })
                && appliedEmojiTarget.WordSuggestionPlacement == WordSuggestionPlacement.Top,
                "profile backup round-trips emoji enablement, color mode, button emoji, recent emojis, favorites and word suggestion placement");
            File.WriteAllText(path, """{"Schema":99,"Settings":{},"Words":{"fönster":1}}""");
            bool rejected = false;
            try { ProfileBackup.Read(path); } catch (InvalidDataException) { rejected = true; }
            Check(rejected && storage.Load("settings.json", new Settings()).DwellMs == 920,
                "unsupported backup versions are rejected without modifying the profile");

            var selectivePath = Path.Combine(directory.FullName, "selective" + ProfileBackup.Extension);
            var secretId = Guid.NewGuid();
            var secretBytes = Encoding.Unicode.GetBytes("mitt-lösenord-123");
            bool shortPasswordRejected = false;
            try { EncryptedSavedTextsPayload.Encrypt(new[] { new PlainSavedTextItem(secretId, "Konto", SavedTextKind.Password, secretBytes) }, "kort123"); }
            catch (ArgumentException) { shortPasswordRejected = true; }
            Check(shortPasswordRejected, "backup secret encryption rejects passwords shorter than 8 characters");
            ProfileBackup.Create(
                ProfileBackupParts.Autoclick | ProfileBackupParts.StartupAndEdge | ProfileBackupParts.SavedTexts,
                new Settings { DwellMs = 750, JitterPx = 22 },
                new StartupChoices(true, true, false),
                new EdgeLaunchConfiguration(true, new EdgeLaunchSettings(EdgeLaunchPosition.Left, 9) { HoldMilliseconds = 3250, MovementTolerance = false, PlayStartupSound = true }),
                new Dictionary<string, int> { ["ej-vald"] = 1 },
                new[] { new PlainSavedTextItem(secretId, "E-postkonto", SavedTextKind.Password, secretBytes) },
                "stark-kod").Write(selectivePath);
            ProfileBackup.Create(
                ProfileBackupParts.Autoclick | ProfileBackupParts.StartupAndEdge | ProfileBackupParts.SavedTexts,
                new Settings { DwellMs = 750, JitterPx = 22 },
                new StartupChoices(true, true, false),
                new EdgeLaunchConfiguration(true, new EdgeLaunchSettings(EdgeLaunchPosition.Left, 9) { HoldMilliseconds = 3250, MovementTolerance = false, PlayStartupSound = true }),
                new Dictionary<string, int> { ["ej-vald"] = 1 },
                new[] { new PlainSavedTextItem(secretId, "E-postkonto", SavedTextKind.Password, secretBytes) },
                "stark-kod").Write(selectivePath);
            Check(!File.Exists(selectivePath + ".bak"), "overwriting a profile backup file leaves no .bak file behind");
            var selectiveRead = ProfileBackup.Read(selectivePath);
            using (var incorrectPassword = new System.Security.SecureString())
            {
                foreach (char c in "fel-lösenord") incorrectPassword.AppendChar(c);
                var previous = File.ReadAllBytes(selectivePath);
                try
                {
                    selectiveRead.Write(selectivePath, incorrectPassword);
                    throw new Exception("Unverifiable encrypted export unexpectedly succeeded");
                }
                catch (InvalidDataException ex)
                {
                    Check(ex.Message.Contains("krypterade") && File.ReadAllBytes(selectivePath).SequenceEqual(previous),
                        "the staged encrypted payload must decrypt before the previous backup is replaced");
                }
            }
            Check(selectiveRead.AvailableParts == (ProfileBackupParts.Autoclick | ProfileBackupParts.StartupAndEdge | ProfileBackupParts.SavedTexts)
                && selectiveRead.Words == null && selectiveRead.Keyboard == null
                && selectiveRead.Startup.EdgeLaunch == new EdgeLaunchConfiguration(true, new EdgeLaunchSettings(EdgeLaunchPosition.Left, 9) { HoldMilliseconds = 3250, MovementTolerance = false, PlayStartupSound = true }),
                "selective v2 backup stores only the checked categories including Startup and Kantstart");
            bool wrongPasswordRejected = false;
            try { selectiveRead.EncryptedSavedTexts.Decrypt("fel-kod"); }
            catch (System.Security.Cryptography.CryptographicException) { wrongPasswordRejected = true; }
            bool tamperedMetadataRejected = false;
            try { (selectiveRead.EncryptedSavedTexts with { Count = 2 }).Decrypt("stark-kod"); }
            catch (System.Security.Cryptography.CryptographicException) { tamperedMetadataRejected = true; }
            var unlocked = selectiveRead.EncryptedSavedTexts.Decrypt("stark-kod");
            Check(wrongPasswordRejected && tamperedMetadataRejected && unlocked.Length == 1 && unlocked[0].Id == secretId
                && unlocked[0].Value.SequenceEqual(secretBytes),
                "AES-GCM encrypted saved texts reject wrong passwords and tampered metadata while round-tripping exact secret bytes");

            var savedTexts = new SavedTextStore(storage);
            var existingId = Guid.NewGuid();
            Check(savedTexts.Save(existingId, "Befintlig", SavedTextKind.Password, secretBytes)
                && savedTexts.Save(secretId, "Tidigare namn", SavedTextKind.Password, secretBytes),
                "the restore test starts with both an unrelated entry and an entry to replace");
            string savedPath = Path.Combine(directory.FullName, "saved-text.json");
            byte[] originalFile = File.ReadAllBytes(savedPath);
            var batch = Enumerable.Range(0, 249)
                .Select(i => new PlainSavedTextItem(Guid.NewGuid(), $"Testkonto {i}", SavedTextKind.Password, secretBytes))
                .Append(unlocked[0]).ToArray();
            var payload = EncryptedSavedTextsPayload.Encrypt(batch, "stark-kod");
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var prepared = SavedTextStore.PrepareRestore(payload, "stark-kod");
            double preparationMs = watch.Elapsed.TotalMilliseconds;
            Check(originalFile.SequenceEqual(File.ReadAllBytes(savedPath)),
                "preparing all 250 entries leaves the live file byte-for-byte intact");
            using (var heldFile = File.OpenRead(savedPath))
                Check(!savedTexts.Restore(prepared), "a locked destination rejects the entire restored batch");
            Check(originalFile.SequenceEqual(File.ReadAllBytes(savedPath))
                && !Directory.EnumerateFiles(directory.FullName, "saved-text.json.*.tmp").Any(),
                "a failed replacement keeps the old file and cleans up the temporary file");
            watch.Restart();
            bool restoredBatch = savedTexts.Restore(prepared);
            watch.Stop();
            var entries = savedTexts.Read();
            Check(restoredBatch && entries.Length == 251
                && entries.Any(entry => entry.Id == existingId && entry.Name == "Befintlig")
                && entries.Single(entry => entry.Id == secretId).Name == unlocked[0].Name
                && entries.All(entry => SavedTextStore.Open(entry).SequenceEqual(secretBytes)),
                $"one replacement restores 250 entries and retains unrelated entries ({preparationMs:F0} ms preparation, {watch.Elapsed.TotalMilliseconds:F0} ms write)");
        }
        finally { directory.Delete(true); }
    }

    // Exercise SoftKey's hook without moving the pointer or sending Windows input.
    static void SimulateMouseDown(KeyboardWindow keyboard, Native.POINT point)
    {
        var hookDataType = typeof(KeyboardWindow).GetNestedType("MouseHookData", BindingFlags.NonPublic);
        IntPtr click = Marshal.AllocHGlobal(Marshal.SizeOf(hookDataType));
        try
        {
            var data = Activator.CreateInstance(hookDataType);
            hookDataType.GetField("Point").SetValue(data, point);
            Marshal.StructureToPtr(data, click, false);
            Call(keyboard, "OutsideClickHook", 0, (IntPtr)0x0201, click);
            Pump();
        }
        finally { Marshal.FreeHGlobal(click); }
    }

    static void SuggestionHeight(string output = null)
    {
        var profile = Directory.CreateTempSubdirectory("SoftKey-suggestion-height-");
        var storage = new JsonFileStorage(profile.FullName);
        storage.Save("settings.json", new Settings { AutoClick = false, AlwaysOnTop = false });
        var ranked = Enumerable.Range(0, 8).Select(i => "prov" + new string((char)('a' + i), 47)).ToArray();
        storage.Save("words.json", ranked.Select((word, i) => (word, score: 8 - i)).ToDictionary(x => x.word, x => x.score));
        var keyboard = new KeyboardWindow(storage);
        keyboard.EnablePreviewClose();
        // A foreground event can arrive during ShowOffscreen. Keep real desktop focus
        // out of this synthetic field test, including the first timer tick.
        var field = new DesktopWordField((IntPtr)1, (IntPtr)2, "text");
        var inputTarget = (field.Active, field.Focus);
        bool unavailableRead = false;
        typeof(KeyboardWindow).GetField("readDesktopTypingTarget", Fields)
            .SetValue(keyboard, (Func<(IntPtr, IntPtr)>)(() => inputTarget));
        typeof(KeyboardWindow).GetField("beginDisplayedWordFieldRead", Fields)
            .SetValue(keyboard, (Func<(IntPtr, IntPtr), Task<(DesktopWordField, string)>>)(_ =>
            {
                unavailableRead = true;
                return null;
            }));
        try
        {
            keyboard.Width = keyboard.MinWidth;
            keyboard.Height = keyboard.MinHeight;
            ShowOffscreen(keyboard);
            var suggestionCard = Field<Border>(keyboard, "suggestionCard");
            var suggestionHeader = Field<Border>(keyboard, "suggestionHeader");
            var suggestionHeaderPrefix = Field<TextBlock>(keyboard, "suggestionHeaderPrefix");
            Check(suggestionCard.Background == SoftKeyKeyDesign.EmptySuggestionFace
                && suggestionCard.BorderBrush == SoftKeyKeyDesign.EmptySuggestionBorder && suggestionHeader.Visibility == Visibility.Collapsed
                && Field<TextBlock>(keyboard, "emptySuggestionsLabel").Foreground == SoftKeyKeyDesign.EmptySuggestionLabel,
                "idle suggestions use a continuous blue-grey surface with a dark label and no header");
            Check(Field<IntPtr>(keyboard, "outsideClickHook") == IntPtr.Zero,
                "the low-level mouse hook stays detached while idle without open menus, drags or active words");
            var typingTimer = Field<DispatcherTimer>(keyboard, "desktopTypingTimer");
            typingTimer.Stop();
            typeof(KeyboardWindow).GetField("currentWord", Fields).SetValue(keyboard, "prov");
            typeof(KeyboardWindow).GetField("wordTarget", Fields).SetValue(keyboard, ((IntPtr)1, (IntPtr)2));
            Call(keyboard, "RefreshWordFeedback");
            Check(Field<IntPtr>(keyboard, "outsideClickHook") != IntPtr.Zero,
                "an active word suggestion attaches the outside-click mouse hook on demand");
            keyboard.UpdateLayout();

            var viewport = Field<Canvas>(keyboard, "suggestionViewport");
            var buttons = Field<Button[]>(keyboard, "sugg");
            Button[] Visible() => buttons.Where(button => button.IsVisible).ToArray();
            bool Fits() => Visible().All(button => button.TransformToAncestor(viewport).TransformBounds(new Rect(button.RenderSize))
                is var bounds && bounds.Top >= 0 && bounds.Bottom <= viewport.ActualHeight + 0.000001);
            var compact = Visible();
            Check(compact.Length > 0 && compact.Length < ranked.Length && Fits()
                && compact.Select(button => button.DataContext).SequenceEqual(ranked.Take(compact.Length))
                && buttons.Where(button => !button.IsVisible).All(button => !button.IsEnabled && button.DataContext == null)
                && !Descendants<ScrollViewer>(viewport).Any(),
                "the compact keyboard shows only whole ranked suggestions and has no scrollbar");
            Check(new ButtonAutomationPeer(compact[0]).GetName() == ranked[0], "the visible suggestion retains its accessibility name");
            var secondSlot = (Canvas.GetTop(compact[1]), compact[1].ActualHeight);
            var label = (TextBlock)compact[0].Content;
            Check(label.TextTrimming == TextTrimming.CharacterEllipsis && Equals(compact[0].ToolTip, ranked[0])
                && label.ActualHeight <= compact[0].ActualHeight
                && suggestionCard.Background == SoftKeyPopupDesign.CardSurface
                && suggestionHeader.Visibility == Visibility.Visible
                && suggestionHeaderPrefix.Text == "\u201Dprov\u2026\u201D"
                && (bool)compact[0].GetValue(KeyboardWindow.SuggestionAccentVisibleProperty)
                && !(bool)compact[1].GetValue(KeyboardWindow.SuggestionAccentVisibleProperty)
                && label.TextAlignment == TextAlignment.Left
                && label.Inlines.Count == 2
                && compact[1].BorderThickness.Bottom == 1,
                "long words display inside unified Alternativ A card with prefix highlighting, top slate accent bar, hairline dividers and full hover tooltip");
            if (output != null) Render(keyboard, Path.Combine(output, "desktop-word-suggestion-slots.png"));
            var shortened = ranked.ToArray();
            shortened[0] = "prova";
            typeof(KeyboardWindow).GetField("suggestionCandidates", Fields).SetValue(keyboard, shortened);
            Call(keyboard, "RefreshSuggestionButtons");
            keyboard.UpdateLayout();
            Check(Visible().SequenceEqual(compact) && (Canvas.GetTop(compact[1]), compact[1].ActualHeight) == secondSlot
                && Equals(compact[0].DataContext, shortened[0]),
                "changing the first suggestion from long to short keeps the following click targets in the same positions");
            Call(keyboard, "RefreshWordFeedback");

            keyboard.Height += 340;
            Pump();
            Check(Visible().Length > compact.Length && Fits(), "increasing the keyboard height reveals more suggestions for the same prefix");
            keyboard.Height = keyboard.MinHeight;
            Pump();
            Check(Visible().SequenceEqual(compact) && Fits(), "shrinking the keyboard hides suggestions that no longer fit");

            var handle = new WindowInteropHelper(keyboard).Handle;
            Check(Native.GetWindowRect(handle, out var bounds)
                && WindowPositioning.TryWorkArea(bounds, out var area)
                && Native.MoveWithoutActivation(handle, area.Left + 20, area.Top + 20),
                "the test keyboard can expose its actual hit targets");
            Native.KeepOnTop(handle);
            Pump();
            var keys = Field<Dictionary<KeyDef, Button>>(keyboard, "btn");
            var a = keys.Single(pair => pair.Key.Label == "a").Value;
            var s = keys.Single(pair => pair.Key.Label == "s").Value;
            var aEdge = a.PointToScreen(new Point(a.ActualWidth, a.ActualHeight / 2));
            var sEdge = s.PointToScreen(new Point(0, s.ActualHeight / 2));
            var gap = new Native.POINT { X = (int)Math.Round((aEdge.X + sEdge.X) / 2), Y = (int)aEdge.Y };
            var tracker = Field<DwellTracker>(keyboard, "dwellTracker");
            var cfg = Field<Settings>(keyboard, "cfg");
            cfg.AutoClick = true;
            Check(Equals(DesktopDwellTargets.FindLocal(gap, null), (handle, Native.HtClient)),
                "the point between two letter keys is an empty part of the keyboard");
            Call(keyboard, "TrackDwell", gap, DwellTarget.SoftKeyRepeat, 100.0);
            Check(tracker.Progress(500, cfg.DwellMs) == 0,
                "the gap does not start an Autoclick dwell");
            cfg.AutoClick = false;

            typeof(KeyboardWindow).GetField("focusedSuggestionField", Fields).SetValue(keyboard, field);
            typeof(KeyboardWindow).GetField("wordField", Fields).SetValue(keyboard, field);
            Call(keyboard, "RefreshWordFeedback");
            unavailableRead = false;
            Call(keyboard, "PollDesktopTyping", null, EventArgs.Empty);
            Check(unavailableRead && Field<TextBlock>(keyboard, "statusText").Text == "prov" && Visible().SequenceEqual(compact),
                "an unavailable focus sample leaves the word and suggestions visible");

            var status = Field<TextBlock>(keyboard, "statusText");
            var phoneKey = Field<Button>(keyboard, "phoneNumberKey");
            bool FocusReadBusy() => Field<bool>(keyboard, "checkingDisplayedWord");
            bool PumpUntil(Func<bool> ready)
            {
                for (int attempt = 0; attempt < 40 && !ready(); attempt++) Pump(50);
                return ready();
            }
            Check(phoneKey.IsVisible, "a verified writable text field offers the phone shortcut");

            var printKey = keys.Single(pair => pair.Key.Label == "PrtScr").Value;
            bool printScreenSent = false;
            typeof(KeyboardWindow).GetField("keyInput", Fields).SetValue(keyboard,
                (Func<KeyDef, bool>)(key => printScreenSent = key.Label == "PrtScr"));
            printKey.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(printScreenSent && status.Text == "prov" && Visible().SequenceEqual(compact),
                "Print Screen sends the key without clearing the current word and suggestions");

            var clippingWindow = new IntPtr(3);
            typeof(KeyboardWindow).GetField("isScreenClippingWindow", Fields)
                .SetValue(keyboard, (Func<IntPtr, bool>)(window => window == clippingWindow));
            inputTarget = (clippingWindow, clippingWindow);
            Call(keyboard, "PollDesktopTyping", null, EventArgs.Empty);
            Check(status.Text == "prov" && Visible().SequenceEqual(compact) && !phoneKey.IsVisible,
                "the Windows screen clipping overlay preserves word suggestions and hides field-specific actions");
            inputTarget = default;
            Call(keyboard, "PollDesktopTyping", null, EventArgs.Empty);
            Check(status.Text == "prov" && Visible().SequenceEqual(compact),
                "a gap in foreground focus while returning from the overlay preserves the word");
            inputTarget = (field.Active, field.Focus);
            Call(keyboard, "SetFocusedSuggestionField", field, null);

            Call(keyboard, "OpenKeyboardSettings");
            var settingsWindow = Field<KeyboardSettingsWindow>(keyboard, "keyboardSettingsWin");
            Check(settingsWindow is { IsVisible: true } && status.Text == "prov"
                && Visible().SequenceEqual(compact) && compact.All(button => !button.IsEnabled),
                "opening SoftKey settings preserves visible word suggestions while preventing insertion");
            settingsWindow.Close();
            Call(keyboard, "SetFocusedSuggestionField", field, null);
            Check(status.Text == "prov" && Visible().SequenceEqual(compact) && compact.All(button => button.IsEnabled),
                "returning from SoftKey settings makes the same word suggestions usable again");
            typingTimer.Stop();

            var focusRead = new TaskCompletionSource<(DesktopWordField, string)>();
            bool focusReadStarted = false;
            typeof(KeyboardWindow).GetField("beginDisplayedWordFieldRead", Fields)
                .SetValue(keyboard, (Func<(IntPtr, IntPtr), Task<(DesktopWordField, string)>>)(_ =>
                {
                    focusReadStarted = true;
                    return focusRead.Task;
                }));
            typeof(KeyboardWindow).GetField("typingTimerCompletedOneShot", Fields).SetValue(keyboard, true);
            var margin = status.PointToScreen(new Point(status.ActualWidth - 2, status.ActualHeight / 2));
            SimulateMouseDown(keyboard, gap);
            SimulateMouseDown(keyboard, new Native.POINT { X = (int)margin.X, Y = (int)margin.Y });
            var toolbar = Field<DragKeyWindow>(keyboard, "dragKeyWin").Surface;
            var toolbarPoint = toolbar.PointToScreen(new Point(toolbar.ActualWidth / 2, toolbar.ActualHeight / 2));
            SimulateMouseDown(keyboard, new Native.POINT { X = (int)toolbarPoint.X, Y = (int)toolbarPoint.Y });
            Check(status.Text == "prov" && Visible().SequenceEqual(compact),
                "clicking between letters, on the blank status area or on DragKey preserves the word and suggestions");
            SimulateMouseDown(keyboard, new Native.POINT { X = -32000, Y = -32000 });
            Check(status.Text == "Redo" && Visible().Length == 0
                && Field<IntPtr>(keyboard, "outsideClickHook") == IntPtr.Zero,
                "the outside-click handler clears the word, suggestions and mouse hook after an external click");
            Check(PumpUntil(() => focusReadStarted && !FocusReadBusy()) && !phoneKey.IsVisible,
                "the phone shortcut stays hidden until the asynchronous focus sample verifies the text field");
            focusRead.SetResult((field, null));
            Check(PumpUntil(() => phoneKey.IsVisible) && status.Text == "Redo" && Visible().Length == 0,
                "clicking in the same external field restores the phone shortcut after a slow sample without restoring the cleared word");
            phoneKey.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var picker = Field<PhoneNumberWindow>(keyboard, "phoneNumberWindow");
            Check(picker is { IsVisible: true }, "the recovered phone shortcut opens the number picker");
            picker.Close();
            Check(PumpUntil(() => phoneKey.IsVisible), "closing the picker restores the shortcut in the same writable field");

            var staleRead = new TaskCompletionSource<(DesktopWordField, string)>();
            var freshRead = new TaskCompletionSource<(DesktopWordField, string)>();
            var readOnlyField = field with { ElementId = "readonly", CanInsertText = false };
            bool staleReadStarted = false, retryWhileStale = false;
            int freshReads = 0;
            typeof(KeyboardWindow).GetField("beginDisplayedWordFieldRead", Fields)
                .SetValue(keyboard, (Func<(IntPtr, IntPtr), Task<(DesktopWordField, string)>>)(_ =>
                {
                    if (!staleReadStarted)
                    {
                        staleReadStarted = true;
                        return staleRead.Task;
                    }
                    // The real reader rejects another request to the same busy provider.
                    if (!staleRead.Task.IsCompleted)
                    {
                        retryWhileStale = true;
                        return null;
                    }
                    freshReads++;
                    return freshRead.Task;
                }));
            Call(keyboard, "ClearFocusedSuggestions");
            bool showedStaleShortcut = false;
            phoneKey.IsVisibleChanged += (_, e) => showedStaleShortcut |= e.NewValue is true;
            Call(keyboard, "PollDesktopTyping", null, EventArgs.Empty);
            Check(PumpUntil(() => staleReadStarted && !FocusReadBusy()),
                "a slow writable-field sample releases the focus poll while the provider remains busy");
            Call(keyboard, "OnDesktopTypingWinEvent", IntPtr.Zero, 0x8005u, IntPtr.Zero, 0, 0, 0u, 0u);
            Check(PumpUntil(() => retryWhileStale), "the focus change tries a new read while the previous provider call is pending");
            staleRead.SetResult((field, null));
            Check(PumpUntil(() => freshReads > 0) && !showedStaleShortcut,
                "the late writable sample cannot reveal the phone shortcut and triggers a new read");
            freshRead.SetResult((readOnlyField, null));
            Check(PumpUntil(() => Field<DesktopWordField>(keyboard, "focusedSuggestionField") == readOnlyField)
                && !phoneKey.IsVisible && !showedStaleShortcut,
                "a late writable-field sample is replaced after focus moves to a read-only field sharing the same native window");

            if (Field<IntPtr>(keyboard, "typingForegroundHook") != IntPtr.Zero
                && Field<IntPtr>(keyboard, "typingFocusHook") != IntPtr.Zero)
            {
                typeof(KeyboardWindow).GetField("typingTimerCompletedOneShot", Fields).SetValue(keyboard, true);
                // The replacement field can be visible while a coalesced notification is still queued.
                Check(PumpUntil(() => !typingTimer.IsEnabled && !FocusReadBusy()),
                    "pending focus notifications drain after the replacement read");
                int settledReads = freshReads;
                Pump(100);
                Check(!typingTimer.IsEnabled && !FocusReadBusy() && freshReads == settledReads,
                    "event-driven focus tracking stays idle between focus changes");
                Call(keyboard, "OnDesktopTypingWinEvent", IntPtr.Zero, 0x8005u, IntPtr.Zero, 0, 0, 0u, 0u);
                Check(typingTimer.IsEnabled, "an EVENT_OBJECT_FOCUS notification schedules a coalesced field check");
                Check(PumpUntil(() => !typingTimer.IsEnabled), "the coalesced focus check stops again once completed");
            }
        }
        finally
        {
            keyboard.Close();
            profile.Delete(true);
        }
    }

    static void ProfileWriteProtection()
    {
        var oldGuard = Native.AdditionalInputGuard;
        Native.AdditionalInputGuard = () => false;
        var profile = Directory.CreateTempSubdirectory("SoftKey-profile-lock-");
        try
        {
            foreach (string scenario in new[] { "primary", "with-backup", "only-backup", "settings" })
            {
                string folder = profile.CreateSubdirectory(scenario).FullName;
                var store = new JsonFileStorage(folder);
                bool settings = scenario == "settings";
                string name = settings ? "settings.json" : "words.json";
                string path = Path.Combine(folder, name);
                var current = new Settings { AutoClick = false, AlwaysOnTop = false, DwellMs = 1150 };
                if (settings) store.Save(name, new Settings { AutoClick = false, DwellMs = 800 });
                if (scenario == "with-backup") store.Save(name, new Dictionary<string, int> { ["förra"] = 1 });
                store.Save("settings.json", current);
                store.Save("words.json", new Dictionary<string, int> { ["senaste"] = 7 });
                if (scenario == "only-backup") File.Move(path, path + ".bak");
                string locked = scenario == "only-backup" ? path + ".bak" : path;
                var before = File.ReadAllBytes(locked);
                KeyboardWindow keyboard;
                using (File.Open(locked, FileMode.Open, FileAccess.Read, FileShare.None))
                    keyboard = new KeyboardWindow(store);
                keyboard.EnablePreviewClose();
                try
                {
                    ShowOffscreen(keyboard);
                    Check(Field<TextBlock>(keyboard, "statusText").Text.Contains("skrivskyddad"),
                        $"{scenario}: a temporary startup lock is visible after the file becomes readable");
                    Call(keyboard, "LearnWord", "nyinlärning");
                    Check(((bool)Call(keyboard, "SaveSettings")) == !settings
                        && (Call(keyboard, "AddWord", "nyttord") == null) == settings,
                        $"{scenario}: only the affected file denies edits");
                    var parts = settings ? ProfileBackupParts.Autoclick : ProfileBackupParts.Words;
                    Check(Call(keyboard, "UnavailableProfileParts", parts) != null
                        && Call(keyboard, "UnavailableProfileParts", ProfileBackupParts.SavedTexts) == null,
                        $"{scenario}: backup operations distinguish unavailable and independent profile sections");
                }
                finally { keyboard.Close(); }
                Check(before.SequenceEqual(File.ReadAllBytes(locked)) && (scenario != "only-backup" || !File.Exists(path)),
                    $"{scenario}: closing after unlock leaves the latest generation intact");
                var restarted = new KeyboardWindow(store);
                restarted.EnablePreviewClose();
                try
                {
                    ShowOffscreen(restarted);
                    Check(restarted.CurrentSettingsSnapshot().DwellMs == 1150
                        && Field<Dictionary<string, int>>(restarted, "words").GetValueOrDefault("senaste") == 7
                        && Call(restarted, "AddWord", "omstart") == null && (bool)Call(restarted, "SaveSettings"),
                        $"{scenario}: restart restores the newest data and normal editing");
                }
                finally { restarted.Close(); }
                Check(store.Load("settings.json", new Settings()).DwellMs == 1150
                    && store.Load("words.json", new Dictionary<string, int>()).GetValueOrDefault("senaste") == 7,
                    $"{scenario}: the second close cannot lose the original data");
            }
        }
        finally
        {
            Native.AdditionalInputGuard = oldGuard;
            profile.Delete(true);
        }
    }

    static void WordListRowActions(string output = null)
    {
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        ProfileWriteProtection();
        var profile = Directory.CreateTempSubdirectory("SoftKey-word-list-actions-");
        var storage = new JsonFileStorage(profile.FullName);
        storage.Save("settings.json", new Settings { AutoClick = false, AlwaysOnTop = false });
        storage.Save("words.json", new Dictionary<string, int> { ["arbete"] = 1, ["frihet"] = 1, ["hemma"] = 1 });
        var keyboard = new KeyboardWindow(storage);
        keyboard.EnablePreviewClose();
        try
        {
            ShowOffscreen(keyboard);
            Field<DispatcherTimer>(keyboard, "desktopTypingTimer").Stop();
            var saveTimer = Field<DispatcherTimer>(keyboard, "wordSaveTimer");
            var normalInterval = saveTimer.Interval;
            saveTimer.Interval = TimeSpan.FromMilliseconds(300);
            int learned = 0;
            for (int i = 0; i < 40 && learned == 0; i++)
            {
                Call(keyboard, "LearnWord", "ordprov");
                Pump(50);
                learned = storage.Load("words.json", new Dictionary<string, int>()).GetValueOrDefault("ordprov");
            }
            saveTimer.Interval = normalInterval;
            Check(learned > 0, "continuous typing persists learned words before a pause or shutdown");
            Task stale;
            lock (Field<object>(keyboard, "wordWriteLock"))
            {
                Call(keyboard, "LearnWord", "ordprov");
                stale = (Task)Call(keyboard, "FlushLearnedWordsAsync");
                Check(Call(keyboard, "RemoveWord", "ordprov") == null, "remove a word while its background save is queued");
            }
            while (!stale.IsCompleted) Pump(10);
            stale.GetAwaiter().GetResult();
            Check(!storage.Load<Dictionary<string, int>>("words.json", null).ContainsKey("ordprov")
                && !Field<Dictionary<string, int>>(keyboard, "words").ContainsKey("ordprov"),
                "a delayed word save cannot resurrect a removed word");
            var menu = Field<Button[]>(keyboard, "menuHeaders").Single(button => Equals(button.Content, "Tangentbord"));
            menu.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Descendants<Button>(Field<Border>(keyboard, "menuPanel")).Single(button => Equals(button.Content, "Ordlista…"))
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var editor = WaitForWordList(keyboard);
            Check(editor is { IsVisible: true, IsSpecific: false }, "the real keyboard menu opens the ordinary word list");
            var list = (ListBox)typeof(WordListWindow).GetField("wordList", Fields).GetValue(editor);
            WordListItem Word(string text) => list.Items.Cast<WordListItem>().Single(item => item.Word == text);

            var hover = (DependencyPropertyKey)typeof(UIElement).GetField("IsMouseOverPropertyKey",
                BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            StackPanel RowActions(ListBoxItem row)
            {
                var presenter = (ContentPresenter)row.Template.FindName("RowContent", row);
                return (StackPanel)list.ItemTemplate.FindName("NormalActions", presenter);
            }
            Button HoverAction(string word, string name)
            {
                var item = Word(word);
                list.ScrollIntoView(item);
                editor.UpdateLayout();
                var row = (ListBoxItem)list.ItemContainerGenerator.ContainerFromItem(item);
                row.SetValue(hover, true);
                try
                {
                    editor.UpdateLayout();
                    var actions = RowActions(row);
                    Check(actions.IsVisible, "hover reveals actions on the unselected word " + word);
                    return actions.Children.OfType<Button>().Single(button => AutomationProperties.GetName(button) == name);
                }
                finally { row.ClearValue(hover); }
            }

            list.SelectedItem = Word("arbete");
            editor.UpdateLayout();
            var selectedRow = (ListBoxItem)list.ItemContainerGenerator.ContainerFromItem(list.SelectedItem);
            var selectedActions = RowActions(selectedRow).Children.OfType<Button>().Where(button => button.IsVisible).ToArray();
            Check(selectedActions.Length == 2 && selectedActions.All(button => button.ActualWidth >= 34 && button.ActualHeight >= 32)
                && Descendants<System.Windows.Shapes.Path>(selectedActions[1]).Any(p => p.Stroke == SoftKeyPopupDesign.ErrorText),
                "selected words have separate edit and delete targets and a terracotta trash icon");
            if (output != null) { Pump(180); Render(editor, Path.Combine(output, "word-list-selected.png")); }
            HoverAction("frihet", "Redigera frihet").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(Word("frihet").IsEditing && !Word("arbete").IsEditing,
                "edit targets the row containing the clicked icon even with a different row selected");
            Word("frihet").Draft = "friheten";
            typeof(WordListWindow).GetMethod("SaveEditing", Fields).Invoke(editor, null);
            Check(Word("friheten") != null && Word("arbete") != null, "saving changes only the clicked word");

            list.SelectedItem = Word("arbete");
            var remove = HoverAction("hemma", "Ta bort hemma");
            string prompt = null;
            bool blurred = false;
            var frame = (Border)editor.Content;
            var previousEffect = frame.Child.Effect;
            void DeleteWord(string action)
            {
                Dispatcher.CurrentDispatcher.BeginInvoke(new Action(() =>
                {
                    var confirmation = editor.RemovalConfirmation;
                    if (confirmation == null) return;
                    blurred = editor.Opacity == 1 && frame.Opacity == 1 && frame.Child.Opacity == 1 && !frame.IsEnabled
                        && frame.Child.Effect is System.Windows.Media.Effects.BlurEffect { Radius: > 0 };
                    prompt = Descendants<TextBlock>(confirmation.Content as DependencyObject)
                        .First(text => text.Text.StartsWith("Ta bort ”", StringComparison.Ordinal)).Text;
                    Descendants<Button>(confirmation).Single(button => Equals(button.Content, action))
                        .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }), DispatcherPriority.ApplicationIdle);
                remove.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            DeleteWord("Avbryt");
            Check(blurred && frame.IsEnabled && frame.Child.Effect == previousEffect && Word("hemma") != null,
                "the word list stays opaque while blurred and restores after cancelling");
            DeleteWord("OK");
            Check(prompt == "Ta bort ”hemma”?" && list.Items.Cast<WordListItem>().All(word => word.Word != "hemma")
                && storage.Load("words.json", new Dictionary<string, int>()).ContainsKey("arbete")
                && blurred && frame.IsEnabled && frame.Child.Effect == previousEffect,
                "OK deletes the chosen word and restores the word list");
            Descendants<Button>(editor).Single(button => button.IsVisible && Equals(button.Content, "OK"))
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(!editor.IsVisible, "the word-list OK button closes the dialog");
            var mockStartup = new Service { State = new(false, true, false) };
            var mockEdge = new EdgeLaunchConfiguration(false, EdgeLaunchSettings.Default);
            keyboard.BackupStartupServiceOverride = mockStartup;
            keyboard.BackupReadEdgeLaunchOverride = () => mockEdge;
            keyboard.BackupApplyEdgeLaunchOverride = desired => { mockEdge = desired; return true; };
            keyboard.BackupStepVisualDelayMs = 45;

            var seededSecrets = new SavedTextStore(storage);
            var emailId = Guid.NewGuid();
            seededSecrets.Save(emailId, "Arbetsmejl", SavedTextKind.Email, Encoding.Unicode.GetBytes("namn@example.invalid"));

            var archive = Field<Button[]>(keyboard, "menuHeaders")[0];
            archive.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var menuPanel = Field<Border>(keyboard, "menuPanel");
            Check(!Descendants<SoftKeyCheckBox>(menuPanel).Any(box => Equals(box.Content, "Starta från skärmens hörn")),
                "corner launch is no longer placed in the Archive menu");
            Descendants<Button>(menuPanel).Single(button => Equals(button.Content, "Säkerhetskopia…"))
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var backup = Field<ProfileBackupWindow>(keyboard, "profileBackupWindow");
            Check(backup is { IsVisible: true, AllowsTransparency: true } && backup.Owner == keyboard
                && backup.SelectedExportParts == ProfileBackupParts.DefaultExport
                && Field<TextBlock>(backup, "savedWordsText").Text == "2 ord"
                && Descendants<Button>(backup).Single(button => Equals(button.Content, "Spara kopia…")).IsVisible,
                "the Archive menu opens the 2-tab backup dialog with the 4 standard categories pre-checked");

            var exportIcons = Descendants<CheckBox>(Field<TabControl>(backup, "tabs").SelectedIndex == 0 ? backup : backup)
                .Where(c => c.IsVisible)
                .Select(c => Descendants<System.Windows.Shapes.Path>(c).First().Data.ToString())
                .ToArray();

            if (output != null)
            {
                backup.WindowStartupLocation = WindowStartupLocation.Manual;
                backup.Left = -10000;
                backup.Top = -10000;
                Pump();
                Render(backup, Path.Combine(output, "profile-backup-dialog.png"));
            }

            string fourPartPath = Path.Combine(profile.FullName, "four-parts" + ProfileBackup.Extension);
            bool FinishExport(Task<bool> task)
            {
                while (!task.IsCompleted) Pump(10);
                return task.GetAwaiter().GetResult();
            }
            using var copyPassword = new System.Security.SecureString();
            foreach (char c in "kopia-2026") copyPassword.AppendChar(c);
            Check(!FinishExport(backup.ExportToPath(fourPartPath)) && !File.Exists(fourPartPath),
                "default exports also require a password");
            backup.SetExportPasswords("kopia-2026", "kopia-2026");
            FinishExport(backup.ExportToPath(fourPartPath));
            Check(File.Exists(fourPartPath)
                && ProfileBackup.Read(fourPartPath).IsLocked && !File.ReadAllText(fourPartPath).Contains("DwellMs")
                && ProfileBackup.Read(fourPartPath).Unlock(copyPassword).AvailableParts == ProfileBackupParts.DefaultExport
                && Field<TextBlock>(backup, "status").Text == "Säkerhetskopian har sparats.",
                "the backup dialog exports the 4 default categories including Startup and Kantstart");

            var altered = ProfileBackup.Read(fourPartPath);
            altered.ProtectedProfile.Data[0] ^= 1;
            try { altered.Unlock(copyPassword); throw new Exception("tampered profile decrypted"); }
            catch (System.Security.Cryptography.CryptographicException) { Check(true, "modified profile is rejected before use"); }
            var goodCopy = File.ReadAllBytes(fourPartPath);
            keyboard.BackupReadEdgeLaunchOverride = () => throw new IOException();
            Check(!FinishExport(backup.ExportToPath(fourPartPath, ProfileBackupParts.StartupAndEdge, "kopia-2026"))
                && Field<TextBlock>(backup, "errorText").Text.Contains("Startup")
                && File.ReadAllBytes(fourPartPath).SequenceEqual(goodCopy),
                "unreadable start settings leave the previous backup intact");
            keyboard.BackupReadEdgeLaunchOverride = () => mockEdge;
            var goodEntries = seededSecrets.Read();
            storage.Save("saved-text.json", new[] { new SavedTextEntry(Guid.NewGuid(), "Test", SavedTextKind.Phone, [1]) });
            Check(!FinishExport(backup.ExportToPath(fourPartPath, ProfileBackupParts.SavedTexts, "test-ord-123"))
                && Field<TextBlock>(backup, "errorText").Text.Contains("Telefonnummer")
                && Field<TextBlock>(backup, "errorText").IsVisible && !Field<TextBlock>(backup, "status").IsVisible
                && File.ReadAllBytes(fourPartPath).SequenceEqual(goodCopy),
                "an unreadable phone entry aborts the export before replacing a good backup");
            storage.Save("saved-text.json", goodEntries);

            backup.SetExportChecked(ProfileBackupParts.SavedTexts, true);
            Pump();
            var exportPanel = Field<Border>(backup, "exportPasswordPanel");
            var exportCard = Field<Border>(backup, "exportSecretsCard");
            Check(backup.CanType && exportPanel.IsVisible && exportCard.BorderBrush == SoftKeyPopupDesign.ActionBorder,
                "checking encrypted saved texts expands the unified card and enables password typing");

            var exportTexts = Descendants<TextBlock>(exportPanel).ToList();
            TextBlock ChipLabel(string chipField) =>
                (TextBlock)Field<object>(backup, chipField).GetType().GetField("Label").GetValue(Field<object>(backup, chipField));
            var lengthChipLabel = ChipLabel("exportLengthChip");
            var matchChipLabel = ChipLabel("exportMatchChip");
            backup.SetExportPasswords("kort", "");
            Check(((SolidColorBrush)lengthChipLabel.Foreground).Color != Color.FromRgb(0x27, 0x5A, 0x3F)
                && matchChipLabel.Text == "Bekräftelse saknas",
                "short passwords keep the length chip idle and empty confirmation is not reported as matching");
            backup.SetExportPasswords("kopia-2026", "fel-2026");
            Check(((SolidColorBrush)lengthChipLabel.Foreground).Color == Color.FromRgb(0x27, 0x5A, 0x3F)
                && matchChipLabel.Text == "Lösenorden matchar inte"
                && matchChipLabel.Foreground == SoftKeyPopupDesign.ErrorText,
                "mismatching confirmation marks the match chip as mismatched");

            seededSecrets.Save(Guid.NewGuid(), "Bankinloggning", SavedTextKind.Password, Encoding.Unicode.GetBytes("hemlig-kod-99"));
            backup.SetExportPasswords("kopia-2026", "kopia-2026");
            Check(((SolidColorBrush)lengthChipLabel.Foreground).Color == Color.FromRgb(0x27, 0x5A, 0x3F)
                && ((SolidColorBrush)matchChipLabel.Foreground).Color == Color.FromRgb(0x27, 0x5A, 0x3F)
                && matchChipLabel.Text == "Lösenorden matchar",
                "matching valid passwords mark both live validation chips as satisfied");
            if (output != null)
            {
                Pump();
                Render(backup, Path.Combine(output, "profile-backup-password-expanded.png"));
            }

            var exportReveal = Field<Button>(backup, "exportRevealButton");
            var exportPlainBoxes = Descendants<TextBox>(exportPanel).ToList();
            exportReveal.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump();
            Check(exportPlainBoxes.Count == 2 && exportPlainBoxes.All(box => box.IsVisible && box.Text == "kopia-2026")
                && backup.CanType && AutomationProperties.GetName(exportReveal) == "Dölj lösenord",
                "clicking Visa reveals both export password fields while keeping keyboard typing enabled");
            if (output != null)
                Render(backup, Path.Combine(output, "profile-backup-password-revealed.png"));
            exportReveal.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump();
            Check(exportPlainBoxes.All(box => !box.IsVisible && box.Text.Length == 0 && !box.CanUndo) && AutomationProperties.GetName(exportReveal) == "Visa lösenord",
                "Dölj clears revealed backup passwords and leaves no undo history");
            string guardedExportPath = Path.Combine(profile.FullName, "guarded" + ProfileBackup.Extension);
            Check(!FinishExport(backup.ExportToPath(guardedExportPath)) && !File.Exists(guardedExportPath),
                "direct export of saved passwords without Windows Hello authorization is rejected");
            IntPtr exportHelloOwner = IntPtr.Zero;
            WindowsHelloResult nextExportHello = WindowsHelloResult.Cancelled;
            keyboard.GetType().GetField("verifyPassword", Fields).SetValue(keyboard,
                (Func<IntPtr, CancellationToken, Task<WindowsHelloResult>>)((owner, _) =>
                {
                    exportHelloOwner = owner;
                    return Task.FromResult(nextExportHello);
                }));
            var cancelledExportTask = backup.ExportToPathAsync(guardedExportPath);
            while (!cancelledExportTask.IsCompleted) Pump(15);
            Check(!cancelledExportTask.GetAwaiter().GetResult()
                && exportHelloOwner == new WindowInteropHelper(backup).Handle
                && !File.Exists(guardedExportPath),
                "cancelling Windows Hello aborts exporting saved passwords");
            nextExportHello = WindowsHelloResult.NotConfigured;
            Check(!FinishExport(backup.ExportToPathAsync(guardedExportPath)) && !File.Exists(guardedExportPath),
                "missing Windows Hello cannot authorize password export");
            nextExportHello = WindowsHelloResult.Verified;
            var verifiedExportTask = backup.ExportToPathAsync(guardedExportPath);
            while (!verifiedExportTask.IsCompleted) Pump(15);
            Check(verifiedExportTask.GetAwaiter().GetResult()
                && File.Exists(guardedExportPath)
                && ProfileBackup.Read(guardedExportPath).Unlock(copyPassword).EncryptedSavedTexts.Decrypt("kopia-2026")
                    .Any(item => item.Name == "Bankinloggning" && item.Kind == SavedTextKind.Password),
                "Windows Hello verification authorizes exporting saved passwords and clears dialog fields afterwards");
            string fullExportPath = Path.Combine(profile.FullName, "full" + ProfileBackup.Extension);
            ProfileBackup.Create(
                ProfileBackupParts.All,
                new Settings
                {
                    AutoClick = true,
                    DwellMs = 940,
                    JitterPx = 29,
                    MotionFilter = DwellMotionFilter.Custom,
                    CustomMotion = new DwellMotionTuning(8, 210, 5, 190),
                    HorizontalKeyGap = 7,
                    VerticalKeyGap = 6,
                    KeyFontSizePercent = 112,
                    RightDragEnabled = true,
                    MiddleDragEnabled = true,
                    AlwaysOnTop = false
                },
                new StartupChoices(true, true, true),
                new EdgeLaunchConfiguration(true, new EdgeLaunchSettings(EdgeLaunchPosition.Bottom, 14) { PlayStartupSound = true }),
                new Dictionary<string, int> { ["friheten"] = 8, ["skärm"] = 3, ["stöd"] = 2 },
                new[] { new PlainSavedTextItem(Guid.NewGuid(), "Hemtelefon", SavedTextKind.Phone, Encoding.Unicode.GetBytes("+46701234567")) },
                "kopia-2026").Write(fullExportPath);

            string invalidPath = Path.Combine(profile.FullName, "invalid" + ProfileBackup.Extension);
            File.WriteAllText(invalidPath, "{ invalid json");
            backup.LoadFromPath(invalidPath);
            Check(Field<Border>(backup, "errorCard").Visibility == Visibility.Visible
                && !Descendants<Button>(backup).Single(button => Equals(button.Content, "Återställ valda")).IsEnabled,
                "an invalid backup file shows an inline error and keeps restore disabled");

            backup.LoadFromPath(fourPartPath);
            Pump(180);
            Check(Field<Border>(backup, "restorePasswordPanel").IsVisible && backup.CanType
                && backup.SelectedRestoreParts == ProfileBackupParts.DefaultExport,
                "an encrypted profile without saved texts still has an accessible password field");
            backup.SetRestorePassword("wrong-password");
            Check(!FinishExport(backup.RestoreSelectedAsync()), "an incorrect password prevents even a settings-only restore");
            var restoreIcons = Descendants<CheckBox>(backup)
                .Where(c => c.IsVisible)
                .Select(c => Descendants<System.Windows.Shapes.Path>(c).First().Data.ToString())
                .ToArray();
            Check(exportIcons.Length == 5 && exportIcons.SequenceEqual(restoreIcons),
                "Spara kopia and Återställ kopia use the exact same 5 category icons");
            if (output != null) Render(backup, Path.Combine(output, "profile-backup-preview.png"));

            backup.LoadFromPath(fullExportPath);
            Pump(120);
            Check(Field<Border>(backup, "errorCard").Visibility == Visibility.Collapsed
                && Field<TextBlock>(backup, "selectedFileText").Text == Path.GetFileName(fullExportPath)
                && Field<TextBlock>(backup, "selectedWordsText").Text == "3 ord"
                && Field<Border>(backup, "restorePasswordPanel").IsVisible
                && Field<Border>(backup, "restoreSecretsCard").BorderBrush == SoftKeyPopupDesign.ActionBorder
                && backup.SelectedRestoreParts == ProfileBackupParts.All,
                "loading a full backup selects all 5 available parts and expands the unified unlock card in Återställ kopia");
            if (output != null) Render(backup, Path.Combine(output, "profile-backup-restore-expanded.png"));

            var payload = ProfileBackup.Read(fullExportPath).EncryptedSavedTexts;
            Check(!(payload with { SaltBase64 = "%%%" }).IsValidShape
                && !(payload with { NonceBase64 = "AQ==" }).IsValidShape
                && !(payload with { TagBase64 = "!!!!" }).IsValidShape
                && !(payload with { CiphertextBase64 = "" }).IsValidShape,
                "invalid encoded fields and wrong lengths are rejected before restoring saved entries");

            backup.SetRestorePassword("fel-lösenord");
            int dwellBeforeFailedRestore = Field<Settings>(keyboard, "cfg").DwellMs;
            var wrongPassTask = backup.RestoreSelectedAsync();
            while (!wrongPassTask.IsCompleted) Pump(15);
            bool wrongPassResult = wrongPassTask.GetAwaiter().GetResult();
            Check(!wrongPassResult && Field<Border>(backup, "errorCard").Visibility == Visibility.Visible
                && Field<Settings>(keyboard, "cfg").DwellMs == dwellBeforeFailedRestore,
                "an incorrect backup password aborts before mutating any live keyboard settings");

            backup.SetRestorePassword("kopia-2026");
            var restoreTask = backup.RestoreSelectedAsync();
            Check(backup.SelectedRestoreParts == ProfileBackupParts.All,
                "temporarily disabling controls during restore keeps the selected parts visible");
            Pump(25);
            if (mockStartup.Pending != null && !mockStartup.Pending.Task.IsCompleted)
                mockStartup.Pending.SetResult(mockStartup.Requested);
            Check(backup.IsRestoring && backup.ActiveCover is { IsVisible: true } activeCover
                && ((UIElement)keyboard.Content).Opacity == 0,
                "live restore displays the detailed progress loading screen over the keyboard while hiding intermediate frames");
            if (output != null && backup.ActiveCover != null)
                Render(backup.ActiveCover, Path.Combine(output, "profile-restore-progress.png"));

            while (!restoreTask.IsCompleted)
            {
                if (mockStartup.Pending != null && !mockStartup.Pending.Task.IsCompleted)
                    mockStartup.Pending.SetResult(mockStartup.Requested);
                Pump(25);
            }
            Check(restoreTask.GetAwaiter().GetResult()
                && backup.ActiveCover == null
                && ((UIElement)keyboard.Content).Opacity == 1,
                "completing live restore dismisses the keyboard loading cover and reveals the updated keyboard");

            var liveCfg = Field<Settings>(keyboard, "cfg");
            Check(liveCfg.AutoClick && liveCfg.DwellMs == 940 && liveCfg.JitterPx == 29
                && liveCfg.MotionFilter == DwellMotionFilter.Custom
                && liveCfg.HorizontalKeyGap == 7 && liveCfg.VerticalKeyGap == 6 && liveCfg.KeyFontSizePercent == 112
                && liveCfg.RightDragEnabled && liveCfg.MiddleDragEnabled
                && mockEdge == new EdgeLaunchConfiguration(true, new EdgeLaunchSettings(EdgeLaunchPosition.Bottom, 14) { PlayStartupSound = true })
                && mockStartup.Requested == new StartupChoices(true, true, true)
                && storage.Load("words.json", new Dictionary<string, int>()).Count == 4
                && new SavedTextStore(storage).Read().Any(entry => entry.Name == "Hemtelefon"
                    && Encoding.Unicode.GetString(SavedTextStore.Open(entry)) == "+46701234567"),
                "restoring selected backup categories immediately updates live Autoclick, Keyboard, DragKey, Startup, Kantstart, Words and SavedTexts without restart");

            var requests = new List<StartupRequest>();
            bool allowTiming = false, allowLayout = false;
            keyboard.BackupApplySignInOverride = request =>
            {
                requests.Add(request);
                if (request.AutoclickTiming.HasValue && !allowTiming)
                    throw new OperationCanceledException();
                if (request.KeyboardLayout.HasValue && !allowLayout)
                    throw new InvalidOperationException("Windows could not verify the layout.");
                return Task.CompletedTask;
            };
            const ProfileBackupParts signInParts = ProfileBackupParts.Autoclick | ProfileBackupParts.KeyboardAndDragKey | ProfileBackupParts.Words;
            string partialPath = Path.Combine(profile.FullName, "sign-in" + ProfileBackup.Extension);
            ProfileBackup.Create(signInParts, new Settings { DwellMs = 960, ShareKeyboardLayoutAtSignIn = true },
                null, null, new Dictionary<string, int> { ["provord"] = 1 }).Write(partialPath);
            backup.LoadFromPath(partialPath);
            var partialRestore = backup.RestoreSelectedAsync();
            while (!partialRestore.IsCompleted) Pump(20);
            var resultCard = Field<Border>(backup, "signInResultCard");
            var retry = Field<Button>(backup, "retrySignIn");
            string[] Statuses() => Descendants<TextBlock>(Field<StackPanel>(backup, "signInResults"))
                .Select(text => text.Text).Where(text => text is "Bekräftad" or "Ej bekräftad").ToArray();
            Check(!partialRestore.GetAwaiter().GetResult() && requests.Count == 3
                && requests[0].AutoclickTiming?.DwellMs == 960 && requests[1].SmallDragKeyIcons == false
                && requests[2].KeyboardLayout.HasValue && resultCard.IsVisible && retry.IsVisible
                && Statuses().SequenceEqual(new[] { "Ej bekräftad", "Bekräftad", "Ej bekräftad" })
                && Field<TextBlock>(backup, "status").IsVisible
                && Field<TextBlock>(backup, "status").Text.StartsWith("Skrivbordet är återställt")
                && storage.Load("settings.json", new Settings()).DwellMs == 960
                && storage.Load("words.json", new Dictionary<string, int>()).ContainsKey("provord"),
                "partial restore reports each unconfirmed sign-in setting while keeping the restored desktop and words");
            if (output != null) Render(backup, Path.Combine(output, "profile-restore-sign-in-partial.png"));

            allowTiming = true;
            retry.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            while (backup.IsRestoring) Pump(20);
            Check(requests.Count == 5 && ReferenceEquals(requests[0], requests[3]) && ReferenceEquals(requests[2], requests[4])
                && Statuses().SequenceEqual(new[] { "Bekräftad", "Bekräftad", "Ej bekräftad" })
                && retry.IsVisible, "retry only requests unconfirmed Windows settings and keeps the remaining failure visible");

            allowLayout = true;
            var finished = backup.RetrySignInAsync();
            while (!finished.IsCompleted) Pump(20);
            Check(finished.GetAwaiter().GetResult() && requests.Count == 6 && ReferenceEquals(requests[2], requests[5])
                && Statuses().SequenceEqual(new[] { "Bekräftad", "Bekräftad", "Bekräftad" }) && !retry.IsVisible,
                "success after retry confirms all settings without resending the ones that were already saved");
            backup.LoadFromPath(fourPartPath);
            Check(!resultCard.IsVisible && !backup.RetrySignInAsync().GetAwaiter().GetResult(),
                "another backup file clears the previous Windows result and retry action");

            var recoveryParts = ProfileBackupParts.Autoclick | ProfileBackupParts.StartupAndEdge | ProfileBackupParts.Words;
            var previousEdge = mockEdge;
            string cancelledPath = Path.Combine(profile.FullName, "cancelled" + ProfileBackup.Extension);
            ProfileBackup.Create(ProfileBackupParts.StartupAndEdge, new Settings(), new StartupChoices(true, false),
                new EdgeLaunchConfiguration(false, EdgeLaunchSettings.Default), null).Write(cancelledPath);
            backup.LoadFromPath(cancelledPath);
            mockStartup.Pending = null;
            var cancelled = backup.RestoreSelectedAsync();
            for (int i = 0; i < 250 && mockStartup.Pending == null && !cancelled.IsCompleted; i++) Pump(20);
            Check(mockStartup.Pending != null, "restoring changed Windows start choices requests confirmation");
            mockStartup.Pending.SetCanceled();
            Check(!FinishExport(cancelled) && !backup.IsRestoring && backup.ActiveCover == null && mockEdge == previousEdge
                && Field<Border>(backup, "errorCard").IsVisible && ((UIElement)keyboard.Content).Opacity == 1,
                "cancelled Windows confirmation preserves edge launch, shows the error and releases the keyboard");
            string interruptedPath = Path.Combine(profile.FullName, "interrupted" + ProfileBackup.Extension);
            ProfileBackup.Create(recoveryParts, new Settings { DwellMs = 975 }, mockStartup.State, mockEdge,
                new Dictionary<string, int> { ["avbrottsprov"] = 1 }).Write(interruptedPath);
            keyboard.BackupApplyEdgeLaunchOverride = _ => false;
            backup.LoadFromPath(interruptedPath);
            var failed = backup.RestoreSelectedAsync();
            while (!failed.IsCompleted) Pump(20);
            Check(!failed.GetAwaiter().GetResult() && storage.Load("settings.json", new Settings()).DwellMs == 975
                && !storage.Load("words.json", new Dictionary<string, int>()).ContainsKey("avbrottsprov"),
                "an interruption records completed autoclick separately from the active and remaining profile steps");
            backup.Close();
            Call(keyboard, "OpenProfileBackup");
            backup = Field<ProfileBackupWindow>(keyboard, "profileBackupWindow");
            Check(Field<Border>(backup, "interruptedRestoreCard") is { IsVisible: true } recoveryCard
                && Descendants<TextBlock>(recoveryCard).Any(text => text.Text.Contains("Sparat på skrivbordet – Autoklick")
                    && text.Text.Contains("Saknar bekräftelse – Startup och Kantstart") && text.Text.Contains("Återstår – Ordlista")),
                "reopening the backup dialog shows which settings were saved and which still need work");
            keyboard.BackupApplyEdgeLaunchOverride = _ => true;
            Field<Settings>(keyboard, "cfg").DwellMs = 1100;
            backup.LoadFromPath(interruptedPath);
            var resumed = backup.RestoreSelectedAsync();
            while (!resumed.IsCompleted) Pump(20);
            Check(resumed.GetAwaiter().GetResult()
                && Field<Settings>(keyboard, "cfg").DwellMs == 1100
                && storage.Load("words.json", new Dictionary<string, int>()).ContainsKey("avbrottsprov")
                && !Field<Border>(backup, "interruptedRestoreCard").IsVisible,
                "reselecting the same backup continues the remaining work without repeating a completed desktop step");
            backup.Close();
        }
        finally
        {
            Field<TabbedWordListWindow>(keyboard, "wordListWin")?.Close();
            keyboard.Close();
            if (string.Equals(profile.Parent?.FullName, Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath())),
                StringComparison.OrdinalIgnoreCase))
                profile.Delete(recursive: true);
        }
    }

    static void OtherDialogs(string output)
    {
        var normalToolbar = new DragKeyWindow(() => { }, () => { }, () => { }, () => { });
        normalToolbar.SetDockLayout(true, false);
        Check(Field<System.Windows.Controls.Primitives.UniformGrid>(normalToolbar, "buttons").Children.Cast<UIElement>()
                .Count(button => button.Visibility == Visibility.Visible) == 9,
            "the desktop toolbar includes power and quick move alongside the existing controls");
        normalToolbar.CloseWithApplication();
        // All samples and callbacks are isolated; these dialogs never open the user's word files.
        var cfg = new Settings { AutoClick = false, Repeat = true, DwellMs = 800, JitterPx = 20, AlwaysOnTop = false };
        int changes = 0;
        bool writable = false;
        var mouse = new MouseSettingsWindow(cfg, () => { changes++; return writable; });
        try
        {
            ShowOffscreen(mouse); Render(mouse, Path.Combine(output, "dialog-autoclick.png"));
            var mouseApply = Field<Button>(mouse, "apply");
            mouseApply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(!mouseApply.IsEnabled && changes == 0 && mouse.IsVisible, "Autoclick Apply starts disabled and ignores clean requests");
            var repeat = Field<SoftKeyCheckBox>(mouse, "repeat");
            var switchThumb = (System.Windows.Shapes.Ellipse)repeat.Template.FindName("Mark", repeat);
            var switchTrack = (Border)repeat.Template.FindName("Box", repeat);
            var onSize = switchThumb.RenderSize;
            var accentColor = ((SolidColorBrush)SoftKeyPopupDesign.Accent).Color;
            Check(switchThumb.Fill == Brushes.White && switchThumb.HorizontalAlignment == HorizontalAlignment.Right
                && switchTrack.Background is SolidColorBrush onTrack && onTrack.Color == accentColor && onSize.Width > 0,
                "active switches show a white thumb on the right of a slate track");
            repeat.IsChecked = false;
            mouse.UpdateLayout();
            Check(switchThumb.HorizontalAlignment == HorizontalAlignment.Left && switchThumb.RenderSize == onSize
                && switchTrack.Background is SolidColorBrush offTrack && offTrack.Color != accentColor && switchThumb.Fill == Brushes.White,
                "switches change position and track color without shrinking the thumb");
            Check(mouseApply.IsEnabled, "changing only Autoclick repeat enables Apply");
            repeat.IsChecked = true;
            Check(!mouseApply.IsEnabled, "undoing an Autoclick option disables Apply");
            var handle = new WindowInteropHelper(mouse).Handle;
            Native.GetWindowRect(handle, out var before);
            Check(WindowPositioning.TryWorkArea(before, out var area), "the autoclick preview has a visible work area");
            mouse.Topmost = true;
            Native.MoveWithoutActivation(handle, area.Left + 15, area.Top + 15); Pump();
            var preview = Field<Border>(mouse, "preview");
            Check(preview.Background == SoftKeyPopupDesign.PracticeSurface, "the live test area uses the shared practice surface");
            var delayFrame = Field<Border>(mouse, "dwellPill");
            var toleranceFrame = Field<Border>(mouse, "jitterPill");
            var delaySize = delayFrame.RenderSize;
            var toleranceSize = toleranceFrame.RenderSize;
            Call(mouse, "Select", Field<TextBox>(mouse, "jitter"));
            mouse.UpdateLayout();
            Check(delayFrame.Background == Brushes.Transparent && toleranceFrame.Background == SoftKeyPopupDesign.FieldSelected
                && delayFrame.RenderSize == delaySize && toleranceFrame.RenderSize == toleranceSize,
                "selecting a numeric field moves the accent without moving the dwell targets");
            Call(mouse, "Select", Field<TextBox>(mouse, "dwell"));
            var point = preview.PointToScreen(new Point(preview.ActualWidth / 2, preview.ActualHeight / 2));
            var sample = new Native.POINT { X = (int)point.X, Y = (int)point.Y };
            var arc = Field<System.Windows.Shapes.Path>(mouse, "previewArc");
            var checkmark = Field<System.Windows.Shapes.Path>(mouse, "previewCheck");
            Check(mouse.UpdateDwellPreview(sample, 0) && mouse.UpdateDwellPreview(sample, 400)
                && Field<double>(mouse, "previewProgress") == 0.5 && !arc.Data.IsEmpty() && !checkmark.IsVisible,
                "the preview runs while live autoclick is paused");
            Render(mouse, Path.Combine(output, "dialog-autoclick-countdown.png"));
            var moved = new Native.POINT { X = sample.X + 21, Y = sample.Y };
            Check(mouse.UpdateDwellPreview(moved, 800) && arc.Data.IsEmpty(),
                "movement outside the trial tolerance restarts its waiting time");
            Check(mouse.UpdateDwellPreview(moved, 1600) && arc.Data is EllipseGeometry && checkmark.IsVisible && changes == 0 && !cfg.AutoClick,
                "the completed ring shows a checkmark without saving or enabling autoclick");
            Render(mouse, Path.Combine(output, "dialog-autoclick-complete.png"));
            Check(!mouse.UpdateDwellPreview(new Native.POINT { X = area.Left, Y = area.Top }, 1700) && arc.Data.IsEmpty() && !checkmark.IsVisible,
                "leaving the preview clears the trial");
            Check(Descendants<TabControl>(mouse).Count() == 0 && Descendants<RadioButton>(mouse).Count() == 0,
                "autoclick presents one unified two-column studio view without tabs or radio presets");
            var enableMotion = Field<SoftKeyCheckBox>(mouse, "enableMotionFilter");
            var advanced = Field<StackPanel>(mouse, "advancedMotion");
            var recent = Field<TextBox>(mouse, "recentDistance");
            var periodField = Field<TextBox>(mouse, "recentPeriod");
            var directionalField = Field<TextBox>(mouse, "directionalDistance");
            var gapField = Field<TextBox>(mouse, "directionalGap");
            var dwell = Field<TextBox>(mouse, "dwell");
            var dwellSlider = Field<Slider>(mouse, "dwellSlider");
            var quickPreset = Descendants<Button>(mouse).Single(button => Equals(button.Content, "Snabb · 600"));
            var defaultPreset = Descendants<Button>(mouse).Single(button => Equals(button.Content, "Standard · 800"));
            quickPreset.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(dwell.Text == "600" && dwellSlider.Value == 600 && mouseApply.IsEnabled,
                "clicking a timing preset updates the editable pill, slider and Apply state");
            defaultPreset.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(dwell.Text == "800" && dwellSlider.Value == 800 && !mouseApply.IsEnabled,
                "restoring the saved timing preset disables Apply again");
            Check(enableMotion.IsVisible && enableMotion.IsChecked == false && !advanced.IsVisible,
                "Rörelsefilter starts off by default so the SofType jitter box runs unobstructed");
            enableMotion.IsChecked = true;
            Check(mouseApply.IsEnabled && advanced.IsVisible
                && recent.Text == "6" && periodField.Text == "200" && directionalField.Text == "4" && gapField.Text == "180",
                "enabling Rörelsefilter reveals the custom fine-tuning fields in place");
            recent.Text = "10";
            directionalField.Text = "6";
            Check(mouseApply.IsEnabled && cfg.MotionFilter == DwellMotionFilter.Off,
                "editing the motion filter values keeps Apply enabled while the live profile keeps its saved filter");
            point = preview.PointToScreen(new Point(preview.ActualWidth / 2, preview.ActualHeight / 2));
            sample = new Native.POINT { X = (int)point.X, Y = (int)point.Y };
            var insideTolerance = new Native.POINT { X = sample.X + 8, Y = sample.Y };
            Check(mouse.UpdateDwellPreview(sample, 1800) && mouse.UpdateDwellPreview(insideTolerance, 2600) && checkmark.IsVisible,
                "the pinned preview accepts a small shift when the custom threshold is raised");
            Field<Button>(mouse, "resetMotion").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(mouseApply.IsEnabled && recent.Text == "6" && directionalField.Text == "4"
                && mouse.UpdateDwellPreview(sample, 2700) && mouse.UpdateDwellPreview(insideTolerance, 3500) && arc.Data.IsEmpty(),
                "resetting restores the baseline values and restarts the preview on the same shift");
            enableMotion.IsChecked = false;
            Check(!mouseApply.IsEnabled && !advanced.IsVisible, "turning Rörelsefilter back off returns to the saved state");

            dwell.Text = "0800";
            Check(!mouseApply.IsEnabled, "equivalent numeric formatting is not a new Autoclick value");
            Call(mouse, "Select", dwell); dwell.Clear();
            foreach (string label in new[] { "1", "2" }) mouse.TryType(KeyboardLayout.Rows.SelectMany(row => row).First(k => k.Label == label));
            Check(dwell.Text == "12", "the redesigned autoclick dialog accepts SoftKey numeric input");
            Field<TextBox>(mouse, "jitter").Text = "999";
            Check(!(bool)Call(mouse, "Apply") && changes == 0 && mouse.IsVisible
                && Field<TextBlock>(mouse, "dwellError").IsVisible && Field<TextBlock>(mouse, "jitterError").IsVisible,
                "invalid numbers leave both field errors in the open autoclick dialog");
            dwell.Text = "650";
            Field<TextBox>(mouse, "jitter").Text = "15";
            enableMotion.IsChecked = true;
            recent.Text = "1";
            Check(!(bool)Call(mouse, "Apply") && changes == 0 && Field<TextBlock>(mouse, "motionError").IsVisible,
                "a custom motion value outside its allowed interval is reported without saving");
            recent.Text = "9";
            periodField.Text = "310";
            directionalField.Text = "7";
            gapField.Text = "270";
            var tuning = new DwellMotionTuning(9, 310, 7, 270);
            Render(mouse, Path.Combine(output, "dialog-autoclick-advanced.png"));
            Check(!(bool)Call(mouse, "Apply") && changes == 1 && cfg.DwellMs == 800 && cfg.JitterPx == 20
                && cfg.MotionFilter == DwellMotionFilter.Off && recent.Text == "9" && Field<TextBlock>(mouse, "saveError").IsVisible,
                "a failed save leaves the previous dwell settings active and the new values available for retry");
            writable = true;
            point = preview.PointToScreen(new Point(preview.ActualWidth / 2, preview.ActualHeight / 2));
            sample = new Native.POINT { X = (int)point.X, Y = (int)point.Y };
            insideTolerance = new Native.POINT { X = sample.X + 8, Y = sample.Y };
            Check(mouse.UpdateDwellPreview(sample, 4000) && mouse.UpdateDwellPreview(insideTolerance, 4650) && checkmark.IsVisible,
                "the pinned preview uses the custom motion settings directly");
            Check((bool)Call(mouse, "Apply") && changes == 2 && cfg.DwellMs == 650 && cfg.JitterPx == 15
                && cfg.MotionFilter == DwellMotionFilter.Custom && cfg.CustomMotion == tuning && !mouseApply.IsEnabled,
                "retrying a valid autoclick change saves the new timing, tolerance and custom motion values");
            enableMotion.IsChecked = false;
            Check(!advanced.IsVisible && (bool)Call(mouse, "Apply") && cfg.MotionFilter == DwellMotionFilter.Off && cfg.CustomMotion == tuning,
                "turning off the motion filter folds the fields and keeps the last saved custom values");
            enableMotion.IsChecked = true;
            Check(advanced.IsVisible && recent.Text == "9" && (bool)Call(mouse, "Apply")
                && cfg.MotionFilter == DwellMotionFilter.Custom && !mouseApply.IsEnabled,
                "turning the motion filter back on restores the saved custom values");
        }
        finally { mouse.Close(); }

        var requestedTiming = new List<AutoclickTimingSettings>();
        var pendingTiming = new TaskCompletionSource();
        var sharedMouse = new MouseSettingsWindow(cfg, () => true, timing =>
        {
            requestedTiming.Add(timing);
            return pendingTiming.Task;
        });
        try
        {
            ShowOffscreen(sharedMouse);
            const string signInHelp = "Den här inställningen sparas också för Windows-inloggningen.";
            var delayInput = Field<TextBox>(sharedMouse, "dwell");
            var toleranceInput = Field<TextBox>(sharedMouse, "jitter");
            var sharedMotionToggle = Field<SoftKeyCheckBox>(sharedMouse, "enableMotionFilter");
            var syncLabel = Descendants<TextBlock>(sharedMouse).SingleOrDefault(block =>
                block.Text == "Tid och tolerans synkas med Windows-inloggningen");
            Check(syncLabel is { IsVisible: true }
                && !Descendants<Border>(sharedMouse).Any(border => border.ToolTip is ToolTip)
                && AutomationProperties.GetHelpText(delayInput).Contains(signInHelp)
                && AutomationProperties.GetHelpText(toleranceInput).Contains(signInHelp)
                && AutomationProperties.GetHelpText(sharedMotionToggle).Contains(signInHelp),
                "the studio console shows a serene Windows sign-in sync note in the footer and keeps accessible help text");
            Render(sharedMouse, Path.Combine(output, "dialog-autoclick-signin-help.png"));
            Field<TextBox>(sharedMouse, "dwell").Text = "750";
            Field<TextBox>(sharedMouse, "jitter").Text = "35";
            sharedMotionToggle.IsChecked = false;
            var expectedTiming = new AutoclickTimingSettings(750, 35, DwellMotionFilter.Off);
            var applyTiming = Field<Button>(sharedMouse, "apply");
            applyTiming.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(requestedTiming.Single() == expectedTiming && !applyTiming.IsEnabled && !sharedMotionToggle.IsEnabled,
                "applying autoclick forwards the filter and timing together and waits for Windows confirmation");
            pendingTiming.SetException(new InvalidOperationException("Ändringen avbröts i Windows."));
            Pump();
            Check(sharedMouse.IsVisible && applyTiming.IsEnabled && Field<TextBlock>(sharedMouse, "saveError").IsVisible,
                "declining confirmation leaves the autoclick dialog available for retry");
            pendingTiming = new TaskCompletionSource();
            applyTiming.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            pendingTiming.SetResult();
            Pump();
            Check(sharedMouse.IsVisible && !applyTiming.IsEnabled
                && requestedTiming.SequenceEqual(new[] { expectedTiming, expectedTiming }),
                "retrying Apply saves the timing and keeps the autoclick dialog open");
            var okTiming = Field<Button>(sharedMouse, "ok");
            Field<TextBox>(sharedMouse, "dwell").Text = "900";
            pendingTiming = new TaskCompletionSource();
            okTiming.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(sharedMouse.IsVisible && !okTiming.IsEnabled && requestedTiming[^1].DwellMs == 900,
                "Autoclick OK saves the change and waits for Windows confirmation");
            pendingTiming.SetResult();
            Pump();
            Check(!sharedMouse.IsVisible, "Autoclick OK closes after a successful save");
        }
        finally { if (sharedMouse.IsVisible) sharedMouse.Close(); }

        var words = new HashSet<string> { "arbete", "familj", "frihet", "hemma", "musik", "tack", "välkommen" };
        var list = new WordListWindow(() => words,
            word => { words.Add(word.Trim().ToLower()); return null; },
            word => { words.Remove(word); return null; },
            (original, replacement) => { words.Remove(original); words.Add(replacement.Trim().ToLower()); return null; });
        try
        {
            ShowOffscreen(list); Render(list, Path.Combine(output, "dialog-word-list.png"));
            var searchButton = Field<Button>(list, "searchButton");
            Check(searchButton.ActualWidth >= 40 && searchButton.ActualHeight >= 40, "word-list search has a 40-DIP target");
            Field<TextBox>(list, "wordInput").Text = "nyttord";
            Field<Button>(list, "add").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(words.Contains("nyttord") && Field<TextBox>(list, "wordInput").Text == "", "adding a word still works after the word-list layout change");
            Call(list, "SetSearchOpen", true); Field<TextBox>(list, "searchInput").Text = "fri"; Call(list, "UpdateSearch"); Pump(200);
            var rows = Field<ListBox>(list, "wordList");
            Check(rows.Items.Count == 1 && ((WordListItem)rows.Items[0]).Word == "frihet", "search still filters the redesigned word list");
            Render(list, Path.Combine(output, "dialog-word-search.png"));
            rows.SelectedIndex = 0; Call(list, "BeginEditing");
            Field<WordListItem>(list, "editingItem").Draft = "friheten";
            Render(list, Path.Combine(output, "dialog-word-edit.png"));
            Call(list, "SaveEditing");
            Check(words.Contains("friheten") && !words.Contains("frihet"), "inline word editing still uses the existing rename callback");
        }
        finally { list.Close(); }

        foreach (var sample in new (Window Window, string File)[]
        {
            (new CloseConfirmationWindow(), "dialog-close.png"),
            (new RemoveWordConfirmationWindow("friheten"), "dialog-remove-word.png"),
            (new RemoveWordConfirmationWindow(new string('å', 300)), "dialog-remove-long-word.png"),
            (new SoftKeyNoticeWindow("SoftKey", "SoftKey kunde inte kontrollera om programmet redan körs. Stäng en eventuell befintlig instans och försök igen."), "dialog-notice.png")
        })
        {
            try { ShowOffscreen(sample.Window); Render(sample.Window, Path.Combine(output, sample.File)); }
            finally { sample.Window.Close(); }
        }
    }

    sealed class ReleaseFeed : HttpMessageHandler
    {
        public int Requests { get; private set; }
        public bool RequestsArePublicAndRevalidated { get; private set; } = true;
        public string Json { get; set; }
        public string ETag { get; set; }
        public bool RateLimitApi { get; set; }
        public string FallbackJson { get; set; }
        public Func<CancellationToken, Task<HttpResponseMessage>> HoldResponse { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            if (HoldResponse != null) return HoldResponse(cancellationToken);
            if (request.RequestUri.Host == "github.com"
                && request.RequestUri.AbsolutePath.EndsWith("/releases/download/softkey-feed/latest-preview.json"))
            {
                RequestsArePublicAndRevalidated &= request.Method == HttpMethod.Get
                    && request.Headers.Authorization == null && request.Headers.CacheControl?.NoCache == true;
                var redirect = new HttpResponseMessage(HttpStatusCode.Found);
                redirect.Headers.Location = new Uri("https://objects.githubusercontent.com/softkey-feed/latest-preview.json");
                return Task.FromResult(redirect);
            }
            if (request.RequestUri.Host == "objects.githubusercontent.com")
            {
                return Task.FromResult(FallbackJson == null
                    ? new HttpResponseMessage(HttpStatusCode.NotFound)
                    : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(FallbackJson) });
            }
            RequestsArePublicAndRevalidated &= request.Method == HttpMethod.Get
                && request.RequestUri.Host == "api.github.com" && request.RequestUri.AbsolutePath.EndsWith("/releases")
                && request.Headers.Authorization == null && request.Headers.CacheControl?.NoCache == true;
            if (RateLimitApi) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden));
            if (Json == null) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
            if (ETag != null && request.Headers.IfNoneMatch.Any(tag => tag.Tag == ETag))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotModified));
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Json) };
            if (ETag != null) response.Headers.ETag = new System.Net.Http.Headers.EntityTagHeaderValue(ETag);
            return Task.FromResult(response);
        }
    }

    static void HeadMouseCalibration()
    {
        var previews = Path.GetFullPath("obj/HeadMouseCalibrationChecks");
        Directory.CreateDirectory(previews);
        var mouseCfg = new Settings();
        var mouseDialog = new MouseSettingsWindow(mouseCfg, () => true, _ => Task.CompletedTask);
        ShowOffscreen(mouseDialog);
        try
        {
            Pump(30);
            var calButton = Field<Button>(mouseDialog, "calibrate");
            var previewBox = Field<Border>(mouseDialog, "preview");
            var dwellBox = Field<TextBox>(mouseDialog, "dwell");
            var cancelBtn = Field<Button>(mouseDialog, "cancel");
            var applyBtn = Field<Button>(mouseDialog, "apply");
            var okBtn = Field<Button>(mouseDialog, "ok");
            Check(previewBox.TranslatePoint(default, mouseDialog).X > dwellBox.TranslatePoint(new Point(dwellBox.ActualWidth, 0), mouseDialog).X,
                "MouseSettingsWindow places the live test stage in the right studio column beside timing controls");
            Check(calButton.TranslatePoint(default, mouseDialog).Y >= previewBox.TranslatePoint(new Point(0, previewBox.ActualHeight), mouseDialog).Y - 1,
                "Kalibrera HeadMouse sits directly below the live test stage");
            var cancelY = cancelBtn.TranslatePoint(default, mouseDialog).Y;
            var applyY = applyBtn.TranslatePoint(default, mouseDialog).Y;
            var okY = okBtn.TranslatePoint(default, mouseDialog).Y;
            Check(Math.Abs(cancelY - applyY) <= 1 && Math.Abs(applyY - okY) <= 1
                && cancelBtn.TranslatePoint(default, mouseDialog).X < applyBtn.TranslatePoint(default, mouseDialog).X
                && applyBtn.TranslatePoint(default, mouseDialog).X < okBtn.TranslatePoint(default, mouseDialog).X,
                "MouseSettingsWindow places Avbryt, Verkställ and OK on a single calm footer row");
            Render(mouseDialog, Path.Combine(previews, "dialog-autoclick-updated.png"));

            Field<SoftKeyCheckBox>(mouseDialog, "enableMotionFilter").IsChecked = true;
            Pump(30);
            Check(Field<StackPanel>(mouseDialog, "advancedMotion").IsVisible,
                "Enabling Rörelsefilter expands fine-tuning controls cleanly below Rörelsetolerans");
            Render(mouseDialog, Path.Combine(previews, "dialog-autoclick-filter-on.png"));
        }
        finally { if (mouseDialog.IsVisible) mouseDialog.Close(); }

        var current = new AutoclickTimingSettings(800, 25);
        AutoclickTimingSettings? chosen = null;
        var dialog = new HeadMouseCalibrationWindow(current, timing => chosen = timing);
        ShowOffscreen(dialog);
        var next = Field<Button>(dialog, "next");
        var restart = Field<Button>(dialog, "restart");
        var target = Field<Grid>(dialog, "target");
        var lane = Field<Grid>(dialog, "lane");
        var now = 1000.0;
        try
        {
            Check(!next.IsEnabled, "calibration waits until the exercise is complete");
            Rest(missFirst: true, captureRestPreview: true);
            var baselineRest = typeof(HeadMouseCalibrationWindow).GetField("scores", Fields).GetValue(dialog);
            var baselineStates = string.Join(",", ((Array)typeof(HeadMouseCalibrationWindow).GetField("attemptStates", Fields).GetValue(dialog)).Cast<object>());
            Check(baselineRest.ToString().Contains("Intentional = 4", StringComparison.Ordinal),
                $"baseline rest records 4 of 5 intentional clicks after one missed attempt: {baselineRest} states=[{baselineStates}]");
            next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pass(capturePassPreview: true);
            next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(Equals(next.Content, "Prova förslaget") && !chosen.HasValue,
                "a missed click offers a retest before editing the timing");
            next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(Field<AutoclickTimingSettings>(dialog, "running") == current with { JitterPx = 30 },
                "the retest changes just the movement tolerance");
            Rest(missFirst: false, captureRestPreview: false);
            restart.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var resetScores = typeof(HeadMouseCalibrationWindow).GetField("scores", Fields).GetValue(dialog);
            Check(!next.IsEnabled && (int)typeof(HeadMouseCalibrationWindow).GetField("completed", Fields).GetValue(dialog) == 0
                && resetScores.ToString().Contains("Intentional = 0", StringComparison.Ordinal),
                "Gör om restarts the active calibration exercise and resets its score cleanly");
            Rest(missFirst: false, captureRestPreview: false);
            var retestRest = typeof(HeadMouseCalibrationWindow).GetField("scores", Fields).GetValue(dialog);
            Check(retestRest.ToString().Contains("Intentional = 5", StringComparison.Ordinal),
                "retest rest records 5 of 5 intentional clicks without accumulating restarted attempts: " + retestRest);
            next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pass(capturePassPreview: false);
            next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(Equals(next.Content, "Använd värdena") && !chosen.HasValue,
                "a better measured result stays a suggestion until explicitly chosen");
            Render(dialog, Path.Combine(previews, "headmouse-results.png"));
            next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(chosen == current with { JitterPx = 30 }, "choosing a result returns only the tested values");
        }
        finally { if (dialog.IsVisible) dialog.Close(); }

        void Rest(bool missFirst, bool captureRestPreview)
        {
            int[] observedColumns = new int[5];
            double[] observedSizes = new double[5];
            for (int attempt = 0; attempt < 5; attempt++)
            {
                dialog.UpdateLayout();
                observedColumns[attempt] = Grid.GetColumn(target);
                observedSizes[attempt] = target.Width;
                var center = At(target, 0.5);
                Call(dialog, "ObserveRest", center, now, true);
                if (attempt == 2 && captureRestPreview)
                {
                    Call(dialog, "ObserveRest", center, now + 580, true);
                    Render(dialog, Path.Combine(previews, "headmouse-rest.png"));
                }
                if (missFirst && attempt == 0) Call(dialog, "ObserveRest", center, now + 2500, false);
                else Call(dialog, "ObserveRest", center, now + 801, true);
                Call(dialog, "ObserveRest", center, now + 2600, false);
                now += 3000;
            }
            Check(observedColumns.Distinct().Count() == 3 && observedSizes[4] < observedSizes[0],
                "rest targets alternate columns and include smaller precision targets");
            Check(next.IsEnabled && Field<TextBlock>(dialog, "feedback").Text.Contains("Välj Nästa", StringComparison.Ordinal),
                "five separate rests are counted and show a clear completion prompt");
        }

        void Pass(bool capturePassPreview)
        {
            dialog.UpdateLayout();
            for (int attempt = 0; attempt < 5; attempt++)
            {
                bool reverse = (attempt % 2) == 1;
                double startX = reverse ? 0.88 : 0.12;
                double midX = reverse ? 0.55 : 0.45;
                double endX = reverse ? 0.18 : 0.82;
                Call(dialog, "ObservePass", At(lane, startX), now, true);
                Call(dialog, "ObservePass", At(lane, midX), now + 120, true);
                if (attempt == 2 && capturePassPreview)
                {
                    Pump(20);
                    Render(dialog, Path.Combine(previews, "headmouse-pass.png"));
                }
                Call(dialog, "ObservePass", At(lane, endX), now + 220, true);
                now += 300;
            }
            Check(next.IsEnabled && Field<TextBlock>(dialog, "feedback").Text.Contains("Välj Nästa", StringComparison.Ordinal),
                "five completed alternating-direction passes unlock the results and confirm completion");
        }

        static Native.POINT At(FrameworkElement element, double part)
        {
            var point = element.PointToScreen(new Point(element.ActualWidth * part, element.ActualHeight / 2));
            return new Native.POINT { X = (int)point.X, Y = (int)point.Y };
        }
    }

    static void ShowUpdateTestKeyboard(KeyboardWindow keyboard)
    {
        var dwell = Field<DispatcherTimer>(keyboard, "dwellTimer");
        dwell.Stop();
        // KeyboardWindow.Loaded opens DragKey, which reapplies settings and starts
        // the timer again. Stop it in the same event, before the next input tick.
        keyboard.Loaded += (_, _) => dwell.Stop();
        ShowOffscreen(keyboard);
        Check(keyboard.IsLoaded && Field<DragKeyWindow>(keyboard, "dragKeyWin") != null && !dwell.IsEnabled,
            "the update UI test keyboard cannot autoclick after DragKey loads");
    }

    static void DriftStatus(string output)
    {
        var started = new UpdateActivity(78, DateTimeOffset.UtcNow, UpdateStage.Installation, UpdateOutcome.Running);
        var restored = started with { TimeUtc = started.TimeUtc.AddMinutes(1), Outcome = UpdateOutcome.Failed, Rollback = UpdateRollback.Restored };
        Check(SoftKeyDriftStatus.ResolveUpdate(77, started, restored, false) == restored,
            "driftstatus prefers the newer installer result and preserves the verified rollback");
        Check(SoftKeyDriftStatus.ResolveUpdate(77, started, null, true) is
            { Outcome: UpdateOutcome.Interrupted, Rollback: UpdateRollback.Pending },
            "driftstatus distinguishes an interrupted update with recovery pending");
        Check(SoftKeyDriftStatus.ResolveUpdate(78, started, null, false).Outcome == UpdateOutcome.Succeeded,
            "driftstatus recognizes a completed installation after the client exits");
        var failedDownload = started with { TimeUtc = restored.TimeUtc.AddMinutes(1), Stage = UpdateStage.Download, Outcome = UpdateOutcome.Failed };
        Check(SoftKeyDriftStatus.ResolveUpdate(77, failedDownload, restored, false) == failedDownload,
            "a stale installer report does not override a newer download failure");
        var observedLock = new SoftKeyDriftStatus.UnlockActivity("session", 500, started.TimeUtc, started.TimeUtc.AddHours(-1));
        Check(SoftKeyDriftStatus.UnlockItem(true, observedLock).State == "Ej bekräftad"
            && SoftKeyDriftStatus.UnlockItem(true, observedLock with { FailedTimeUtc = restored.TimeUtc }).State == "Startfel"
            && SoftKeyDriftStatus.UnlockItem(true, observedLock with { ConfirmedTimeUtc = restored.TimeUtc }).State == "Fungerar",
            "a new lock replaces stale success with pending, failed or newly confirmed startup");

        string logonId = SoftKeyDriftStatus.CurrentLogonId();
        Check(!string.IsNullOrWhiteSpace(logonId) && logonId == SoftKeyDriftStatus.CurrentLogonId(),
            "driftstatus resolves a stable Windows logon session identifier from the process token");
        string unlockProbeFolder = Path.Combine(Path.GetTempPath(), "SoftKey-unlock-probe-" + Guid.NewGuid().ToString("N"));
        try
        {
            var unlockStorage = new JsonFileStorage(unlockProbeFolder);
            SoftKeyDriftStatus.RecordLock(unlockStorage);
            var lockedActivity = unlockStorage.Load<SoftKeyDriftStatus.UnlockActivity>("desktop-unlock-status.json", null);
            Check(lockedActivity != null && lockedActivity.LogonId == logonId
                && SoftKeyDriftStatus.UnlockItem(true, lockedActivity).State == "Ej bekräftad",
                "locking the desktop records the current logon session unlock probe");
            SoftKeyDriftStatus.RecordUnlockResult(unlockStorage, ready: true);
            var confirmedActivity = unlockStorage.Load<SoftKeyDriftStatus.UnlockActivity>("desktop-unlock-status.json", null);
            var confirmedUnlock = SoftKeyDriftStatus.UnlockItem(true, confirmedActivity);
            Check(confirmedUnlock.State == "Fungerar" && confirmedUnlock.Good,
                "unlocking in the same logon session confirms Start efter upplåsning");
        }
        finally
        {
            if (Directory.Exists(unlockProbeFolder)) Directory.Delete(unlockProbeFolder, true);
        }
        var defaultSettings = new Settings();
        var autoclickOk = SoftKeyDriftStatus.AutoclickItem(defaultSettings, uiAccess: true, installedPath: true);
        Check(autoclickOk.State == "Aktivt" && autoclickOk.Good && !autoclickOk.Warning
            && autoclickOk.Detail.Contains("800 ms · 25 px · Filter av", StringComparison.Ordinal),
            "driftstatus reports active UIAccess and current HeadMouse timing");
        var autoclickOff = SoftKeyDriftStatus.AutoclickItem(new Settings { AutoClick = false }, uiAccess: true, installedPath: true);
        Check(autoclickOff.State == "Autoklick av" && !autoclickOff.Warning,
            "driftstatus notes disabled AutoClick without raising a false error");
        Check(SoftKeyDriftStatus.AutoclickItem(defaultSettings, uiAccess: false, installedPath: true).Warning
            && !SoftKeyDriftStatus.AutoclickItem(defaultSettings, uiAccess: false, installedPath: false).Warning,
            "missing UIAccess warns only on an installed SoftKey path");

        var expiry = DateTimeOffset.UtcNow.AddYears(2);
        var startDate = expiry.AddYears(-3);
        Check(SoftKeyDriftStatus.CertificateWarning(startDate, expiry, expiry.AddDays(-181)) == null
            && SoftKeyDriftStatus.CertificateWarning(startDate, expiry, expiry.AddDays(-180)) is { Warning: true, State: "Förnya" }
            && SoftKeyDriftStatus.CertificateWarning(startDate, expiry, expiry) is { Warning: true, State: "Utgånget" }
            && SoftKeyDriftStatus.CertificateWarning(startDate, expiry, startDate.AddSeconds(-1)) is { Warning: true },
            "certificate warnings cover renewal, expiry and incorrect clock without changing trust");
        var liveSnapshot = SoftKeyDriftStatus.Read(defaultSettings);
        Check(liveSnapshot.AutoclickAndPrivilege != null && liveSnapshot.CheckedAtUtc.HasValue,
            "live driftstatus read includes privilege info and check timestamp");

        string cacheProbe = Path.Combine(Path.GetTempPath(), "SoftKey-cache-probe-" + Guid.NewGuid().ToString("N") + ".dll");
        try
        {
            File.WriteAllBytes(cacheProbe, [1, 2, 3, 4]);
            byte[] firstHash = SoftKeyDriftStatus.CachedFileHash(cacheProbe);
            byte[] cachedHash = SoftKeyDriftStatus.CachedFileHash(cacheProbe);
            File.WriteAllBytes(cacheProbe, [1, 2, 3, 4, 5]);
            byte[] updatedHash = SoftKeyDriftStatus.CachedFileHash(cacheProbe);
            Check(firstHash.SequenceEqual(cachedHash) && !firstHash.SequenceEqual(updatedHash),
                "driftstatus caches unchanged file hashes and invalidates when content changes");
            Check(!SoftKeyDriftStatus.VerifyBinarySignature(cacheProbe),
                "driftstatus rejects unsigned binary copies cleanly without throwing");
        }
        finally { if (File.Exists(cacheProbe)) File.Delete(cacheProbe); }

        var edgeActive = SoftKeyDriftStatus.EdgeLaunchItem(true, true, new EdgeLaunchSettings(EdgeLaunchPosition.TopRight, 6));
        var edgeOff = SoftKeyDriftStatus.EdgeLaunchItem(false, false, EdgeLaunchSettings.Default);
        var edgeDead = SoftKeyDriftStatus.EdgeLaunchItem(true, false, EdgeLaunchSettings.Default);
        Check(edgeActive.State == "Aktiv" && edgeActive.Good && !edgeActive.Warning
            && edgeActive.Detail.Contains("övre högra hörnet (6 %)", StringComparison.Ordinal)
            && edgeOff.State == "Av" && !edgeOff.Warning
            && edgeDead.State == "Vilande" && edgeDead.Warning,
            "driftstatus summarizes corner-launcher readiness and warns when the enabled helper is down");

        var succeeded = new UpdateActivity(142, DateTimeOffset.UtcNow, UpdateStage.Installation, UpdateOutcome.Succeeded);
        var healthySnapshot = new SoftKeyDriftStatus.Snapshot(142, succeeded,
            new("Fungerar", "Senast bekräftad idag 09:12", Good: true),
            new("I synk", "Samma programfiler som SoftKey", Good: true),
            autoclickOk, DateTimeOffset.UtcNow, edgeActive);
        var warningSnapshot = new SoftKeyDriftStatus.Snapshot(77, restored,
            new("Fungerar", "Senast bekräftad 00:48", Good: true),
            new("Ur synk", "Programfilerna skiljer sig från skrivbordsinstallationen.", Warning: true),
            autoclickOk, DateTimeOffset.UtcNow, edgeDead);
        Check(!SoftKeyDriftStatus.HasWarning(healthySnapshot) && SoftKeyDriftStatus.WarningCount(healthySnapshot) == 0
            && SoftKeyDriftStatus.HasWarning(warningSnapshot) && SoftKeyDriftStatus.WarningCount(warningSnapshot) == 3,
            "driftstatus warning aggregation counts all failing areas");
        string reportText = SoftKeyDriftStatus.FormatReport(warningSnapshot);
        var missingCopy = healthySnapshot with { ReserveCopy = new("Saknas", "Ingen reservkopia", Warning: true) };
        Check(SoftKeyDriftStatus.WarningCount(missingCopy) == 1
            && SoftKeyDriftStatus.FormatReport(missingCopy).Contains("Reservkopia av SoftKey: Saknas"),
            "the archive warning and report include a missing desktop reserve");
        Check(reportText.Contains("SoftKey Driftstatus", StringComparison.Ordinal)
            && reportText.Contains("Bygge: 77", StringComparison.Ordinal)
            && reportText.Contains("Föregående version återställd.", StringComparison.Ordinal)
            && reportText.Contains("Autoklick & behörighet:", StringComparison.Ordinal)
            && reportText.Contains("Reservstart med mus:", StringComparison.Ordinal),
            "driftstatus formats a concise readable diagnostic report");

        string copiedText = null;
        bool openedUpdate = false;
        bool openedStartup = false;
        var dialog = new SoftKeyDriftStatusWindow(
            initialSnapshot: healthySnapshot,
            refreshAsync: () => Task.FromResult(healthySnapshot),
            openUpdate: () => openedUpdate = true,
            openStartup: () => openedStartup = true,
            copyToClipboard: text => copiedText = text);
        ShowOffscreen(dialog);
        try
        {
            Pump(40);
            var initialButtons = Descendants<Button>(dialog.Content as DependencyObject).ToList();
            Check(!initialButtons.Any(b => Equals(b.Content, "Uppdatera status") || Equals(b.Content, "Uppdatera")),
                "driftstatus removes the manual refresh button in favor of automatic monitoring");
            Check(!initialButtons.Any(b => Equals(b.Content, "Öppna Startup…")),
                "healthy driftstatus omits repair shortcut buttons");
            var healthyTexts = Descendants<TextBlock>(dialog.Content as DependencyObject).Select(t => t.Text).ToList();
            Check(healthyTexts.Contains("Allt fungerar som det ska") && healthyTexts.Contains("Bygge 142"),
                "healthy driftstatus renders the overview hero card and build badge");
            Render(dialog, Path.Combine(output, "driftstatus-overview-ok.png"));

            var copyBtn = Field<Button>(dialog, "copyButton");
            copyBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump(20);
            Check(copiedText == SoftKeyDriftStatus.FormatReport(healthySnapshot) && Equals(copyBtn.Content, "✓ Kopierad"),
                "copy button copies the driftstatus summary and confirms visually");

            var updateBtnBefore = Descendants<Button>(dialog.Content as DependencyObject)
                .Single(button => AutomationProperties.GetName(button).StartsWith("Uppdatering,", StringComparison.Ordinal));
            var earlierCheck = healthySnapshot.CheckedAtUtc.Value.AddMinutes(-2);
            dialog.ApplySnapshot(healthySnapshot with { CheckedAtUtc = earlierCheck });
            Pump(10);
            var updateBtnAfter = Descendants<Button>(dialog.Content as DependencyObject)
                .Single(button => AutomationProperties.GetName(button).StartsWith("Uppdatering,", StringComparison.Ordinal));
            Check(ReferenceEquals(updateBtnBefore, updateBtnAfter)
                && Field<TextBlock>(dialog, "heroSubtitle").Text.Contains(SoftKeyDriftStatus.CheckedTimeLabel(earlierCheck), StringComparison.Ordinal),
                "unchanged driftstatus refreshes update timestamp in-place without rebuilding cards under HeadMouse");

            dialog.ApplySnapshot(warningSnapshot);
            Pump(20);
            var warningTexts = Descendants<TextBlock>(dialog.Content as DependencyObject).Select(t => t.Text).ToList();
            Check(warningTexts.Contains("3 punkter behöver kontrolleras")
                && warningTexts.Contains("Reservstart med mus")
                && Descendants<Button>(dialog.Content as DependencyObject).Any(b => Equals(b.Content, "Öppna Startup…")),
                "in-place snapshot updates surface warnings and contextual Startup action");
            Render(dialog, Path.Combine(output, "driftstatus-overview.png"));

            Descendants<Button>(dialog.Content as DependencyObject)
                .Single(button => AutomationProperties.GetName(button).StartsWith("Uppdatering,", StringComparison.Ordinal))
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump(20);
            var detailTexts = Descendants<TextBlock>(dialog.Content as DependencyObject).Select(text => text.Text).ToList();
            var openUpdateBtn = Descendants<Button>(dialog.Content as DependencyObject).Single(b => Equals(b.Content, "Öppna Uppdatering…"));
            Check(detailTexts.Contains("Föregående version återställd."), "driftstatus details display the actual recovery result");
            Render(dialog, Path.Combine(output, "driftstatus-details.png"));
            openUpdateBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(openedUpdate && !openedStartup && !dialog.IsVisible,
                "warning detail quick action closes driftstatus and opens Uppdatering");
        }
        finally { if (dialog.IsVisible) dialog.Close(); }

        string kbFolder = Path.Combine(Path.GetTempPath(), "SoftKey-drift-kb-" + Guid.NewGuid().ToString("N"));
        try
        {
            var keyboard = new KeyboardWindow(new JsonFileStorage(kbFolder));
            try
            {
                ShowUpdateTestKeyboard(keyboard);
                var current = warningSnapshot;
                keyboard.EnableDriftStatusChecks(_ => current);
                Check(Field<Func<Settings, SoftKeyDriftStatus.Snapshot>>(keyboard, "readDriftStatus") != null,
                    "custom drift checks stay isolated from the installed edge launcher");
                var refreshTask = keyboard.RefreshDriftStatusAsync();
                for (int i = 0; i < 100 && !refreshTask.IsCompleted; i++) Pump(15);
                var indicator = Field<Border>(keyboard, "updateIndicator");
                Check(indicator.Visibility == Visibility.Visible && indicator.Background == SoftKeyPopupDesign.ErrorText,
                    "drift warning lights up Arkiv indicator in warning color");

                typeof(KeyboardWindow).GetField("availableUpdate", Fields).SetValue(keyboard,
                    new SoftKeyUpdates.Preview(143, "0123456789abcdef0123456789abcdef01234567", "2026-12-06T12:00:00Z", "",
                        new SoftKeyUpdates.Asset(1, "SoftKey-143.zip", "uploaded", 1024, "sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef")));
                Call(keyboard, "RefreshUpdateIndicator");
                Check(indicator.Background == SoftKeyPopupDesign.ErrorText,
                    "drift warning dot takes priority over update dot on Arkiv");

                var arkivItems = (StackPanel)Call(keyboard, "BuildMenuPanel", 0);
                var driftMenuItem = Field<Button>(keyboard, "driftMenuAction");
                var driftBadge = Field<Border>(keyboard, "driftMenuBadge");
                Check(arkivItems.Children.Contains(driftMenuItem) && driftBadge.Visibility == Visibility.Visible,
                    "Arkiv menu shows the warning badge on Driftstatus");
                Call(keyboard, "CloseMenu");

                current = healthySnapshot;
                refreshTask = keyboard.RefreshDriftStatusAsync();
                for (int i = 0; i < 100 && !refreshTask.IsCompleted; i++) Pump(15);
                Check(indicator.Visibility == Visibility.Visible && indicator.Background == SoftKeyKeyDesign.SlateAccent,
                    "clearing drift warning restores the slate update dot on Arkiv");

                Call(keyboard, "OpenDriftStatus");
                Pump(30);
                var openDriftWin = Field<SoftKeyDriftStatusWindow>(keyboard, "driftStatusWindow");
                Check(openDriftWin != null && openDriftWin.IsVisible, "OpenDriftStatus opens the Driftstatus dialog");
                openDriftWin.Left = openDriftWin.Top = -10000;
                Pump(10);
                var isPointInside = typeof(KeyboardWindow).GetMethod("IsPointInside", BindingFlags.Static | BindingFlags.NonPublic);
                var center = openDriftWin.PointToScreen(new Point(openDriftWin.ActualWidth / 2, openDriftWin.ActualHeight / 2));
                Check((bool)isPointInside.Invoke(null, new object[] { openDriftWin, center }),
                    "driftstatus window bounds are reachable for Autoklick hit testing");
                openDriftWin.Close();
            }
            finally { keyboard.EnablePreviewClose(); keyboard.Close(); }
        }
        finally { if (Directory.Exists(kbFolder)) Directory.Delete(kbFolder, true); }
    }

    static void UpdateUiChecks(string output)
    {
        string folder = Path.Combine(Path.GetTempPath(), "SoftKey-update-ui-" + Guid.NewGuid().ToString("N"));
        var previousGuard = Native.AdditionalInputGuard;
        Native.AdditionalInputGuard = () => false;
        try
        {
            var storage = new JsonFileStorage(folder);
            var keyboard = new KeyboardWindow(storage);
            try
            {
                ShowUpdateTestKeyboard(keyboard);
                var indicator = Field<Border>(keyboard, "updateIndicator");
                var headers = Field<Button[]>(keyboard, "menuHeaders");
                var menu = Field<StackPanel>(keyboard, "menuLayer");
                Check(indicator.Visibility == Visibility.Collapsed,
                    "Arkiv update indicator is collapsed when no update is available");
                double arkivWidthWithoutUpdate = headers[0].ActualWidth;
                double gapWithoutUpdate = headers[1].TranslatePoint(default, menu).X - (headers[0].TranslatePoint(default, menu).X + headers[0].ActualWidth);
                double standardGap = headers[2].TranslatePoint(default, menu).X - (headers[1].TranslatePoint(default, menu).X + headers[1].ActualWidth);
                Check(Math.Abs(gapWithoutUpdate - standardGap) <= 0.5,
                    "no extra menu gap appears between Arkiv and Tangentbord without an update");
                Render(menu, Path.Combine(output, "update-menu-none.png"));

                var feed = new ReleaseFeed();
                using var client = new HttpClient(feed);
                bool internetAvailable = true;
                var suspended = typeof(KeyboardWindow).GetField("desktopSessionSuspended", Fields);
                suspended.SetValue(keyboard, true);
                keyboard.EnableUpdateChecks(cancel => SoftKeyUpdates.CheckAsync(client, 41, cancel), () => internetAvailable);
                var timer = Field<DispatcherTimer>(keyboard, "updateTimer");
                var connectivityTimer = Field<DispatcherTimer>(keyboard, "connectivityTimer");
                var offlineStatus = Field<Border>(keyboard, "updateConnectionStatus");
                Check(!timer.IsEnabled && feed.Requests == 0, "a suspended launch defers the initial update check");
                suspended.SetValue(keyboard, false);
                Call(keyboard, "ResumeUpdateChecks");
                Check(timer.IsEnabled && timer.Interval == TimeSpan.FromSeconds(2),
                    "resuming schedules the initial background check");
                internetAvailable = false;
                ObserveConnectivityChange();
                Check(feed.Requests == 0 && !timer.IsEnabled && connectivityTimer.IsEnabled
                    && offlineStatus.IsVisible && Equals(offlineStatus.ToolTip, "Ingen internetanslutning")
                    && AutomationProperties.GetName(offlineStatus) == "Ingen internetanslutning"
                    && !Descendants<TextBlock>(offlineStatus).Any()
                    && Descendants<System.Windows.Shapes.Path>(offlineStatus).Count() >= 2
                    && offlineStatus.Opacity is > 0.5 and < 0.85
                    && Field<SoftKeyUpdateWindow>(keyboard, "updateWindow") == null,
                    "losing internet shows the discreet offline icon in the bottom-right corner without status text");
                Render(keyboard, Path.Combine(output, "update-keyboard-offline.png"));
                keyboard.CheckUpdateOnMenuOpen();
                Pump();
                Check(feed.Requests == 0 && !timer.IsEnabled,
                    "opening Arkiv while offline skips the release feed");
                Call(keyboard, "OpenUpdateSettings");
                Pump();
                var offlineDialog = Field<SoftKeyUpdateWindow>(keyboard, "updateWindow");
                Field<Button>(offlineDialog, "check").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Pump();
                Check(feed.Requests == 0 && !timer.IsEnabled && !Field<Button>(offlineDialog, "check").IsEnabled
                    && Field<TextBlock>(offlineDialog, "title").Text == "Ingen internetanslutning"
                    && Field<ProgressBar>(offlineDialog, "searchProgress").Visibility == Visibility.Collapsed,
                    "opening the dialog and clicking Check while offline show status without querying the feed");
                Render(offlineDialog, Path.Combine(output, "dialog-update-offline.png"));

                internetAvailable = true;
                ObserveConnectivityChange();
                Check(!offlineStatus.IsVisible && timer.IsEnabled && Field<Button>(offlineDialog, "check").IsEnabled,
                    "reconnecting clears offline status immediately from the keyboard and the open dialog");
                RunScheduledCheck();
                Check(feed.Requests == 1 && timer.IsEnabled && timer.Interval == TimeSpan.FromMinutes(2),
                    "restoring internet automatically restarts background checks even if GitHub is unavailable");
                feed.Json = JsonForBuild(41);
                RunScheduledCheck();
                Check(feed.Requests == 2 && timer.Interval == TimeSpan.FromMinutes(2) && indicator.Visibility == Visibility.Collapsed
                    && Field<TextBlock>(offlineDialog, "title").Text == "SoftKey är uppdaterat",
                    "an up-to-date keyboard keeps polling the public feed without showing an update");
                offlineDialog.Close();

                feed.Json = JsonForBuild(42);
                RunScheduledCheck();
                Check(feed.Requests == 3 && feed.RequestsArePublicAndRevalidated
                    && Field<SoftKeyUpdateWindow>(keyboard, "updateWindow") == null
                    && Field<int>(keyboard, "openMenu") == -1 && indicator.IsVisible,
                    "a release published after startup appears with no menu interaction or package request");
                var markerBounds = indicator.TransformToAncestor(headers[0]).TransformBounds(new Rect(indicator.RenderSize));
                Check(indicator.Background == SoftKeyKeyDesign.SlateAccent && markerBounds.Width is >= 4 and <= 6
                    && new Rect(headers[0].RenderSize).Contains(markerBounds)
                    && Math.Abs(headers[0].ActualWidth - arkivWidthWithoutUpdate) <= 0.5,
                    "Arkiv displays the full slate marker inside the button without shifting the menu bar");
                Render(menu, Path.Combine(output, "update-menu-available.png"));

                feed.Json = JsonForBuild(41);
                RunScheduledCheck();
                var arkivItems = (StackPanel)Call(keyboard, "BuildMenuPanel", 0);
                typeof(KeyboardWindow).GetField("openMenu", Fields).SetValue(keyboard, 0);
                var updateMenuItem = (Button)arkivItems.Children[0];
                var badge = ((DockPanel)updateMenuItem.Content).Children.OfType<Border>().Single();
                Check(badge.Visibility == Visibility.Collapsed, "Arkiv initially has no update badge");
                feed.Json = JsonForBuild(43);
                RunScheduledCheck();
                Check(badge.Background == SoftKeyPopupDesign.Accent && badge.Child is TextBlock badgeLabel
                    && badgeLabel.Foreground == Brushes.White, "the update badge uses white text on a slate background");
                Check(indicator.IsVisible && badge.Visibility == Visibility.Visible && badge.Child is TextBlock { Text: "Ny" }
                    && timer.IsEnabled && timer.Interval == TimeSpan.FromMinutes(2),
                    "the existing Arkiv row gains the Ny badge and background polling continues");
                Call(keyboard, "CloseMenu");

                // The keyboard constrains its position to the work area, even in ShowOffscreen.
                // A stationary pointer must not switch headers while the test resizes them.
                menu.IsHitTestVisible = false;
                var openPopup = Field<System.Windows.Controls.Primitives.Popup>(keyboard, "menuPopup");
                var openPanel = Field<Border>(keyboard, "menuPanel");
                var baselineHeaders = headers.Select(h => (X: h.TranslatePoint(default, menu).X, Width: h.ActualWidth)).ToArray();
                double baselineMenuWidth = menu.ActualWidth;
                var renderedMenuNames = new[] { "menu-arkiv.png", "menu-tangentbord.png", "menu-visa.png", "menu-mus.png" };

                void WaitForMenuLayout(bool visible)
                {
                    // Font changes queue another measurement at Loaded priority. The popup
                    // has its own presentation source and can finish layout a frame later.
                    var elapsed = System.Diagnostics.Stopwatch.StartNew();
                    do
                    {
                        Pump(10);
                        if (Field<bool>(keyboard, "menuSizeQueued") || !menu.IsMeasureValid || !menu.IsArrangeValid)
                            continue;
                        if (!visible)
                        {
                            if (!openPopup.IsOpen && !openPanel.IsVisible && !openPanel.IsLoaded) return;
                        }
                        else if (openPopup.IsOpen && openPanel.IsLoaded && openPanel.IsVisible && openPanel.IsMeasureValid
                            && openPanel.IsArrangeValid && PresentationSource.FromVisual(openPanel) != null) return;
                    } while (elapsed.ElapsedMilliseconds < 2000);
                    throw new Exception($"Menu layout timed out: expected visible={visible}, active={Field<int>(keyboard, "openMenu")}, " +
                        $"open={openPopup.IsOpen}, loaded={openPanel.IsLoaded}, visible={openPanel.IsVisible}, " +
                        $"queued={Field<bool>(keyboard, "menuSizeQueued")}, menu={menu.RenderSize}, panel={openPanel.RenderSize}");
                }

                void CheckOpenMenu(int index)
                {
                    // This test drives the actual WPF handlers directly. Don't let
                    // unrelated desktop clicks dismiss the popup during layout.
                    Call(keyboard, "DisposeMenuDismissHook");
                    WaitForMenuLayout(visible: true);
                    var header = headers[index];
                    string name = renderedMenuNames[index];
                    Check(!Field<DispatcherTimer>(keyboard, "dwellTimer").IsEnabled && !Native.CanSendInput()
                        && Field<IntPtr>(keyboard, "outsideClickHook") == IntPtr.Zero,
                        $"{name}: layout checks are isolated from real mouse input");
                    int active = Field<int>(keyboard, "openMenu");
                    Check(active == index && openPopup.IsOpen && openPanel.IsVisible,
                        $"{name}: expected menu {index}, active={active}, open={openPopup.IsOpen}, visible={openPanel.IsVisible}");
                    Check(header.FontWeight == FontWeights.SemiBold, $"{name}: expected SemiBold, got {header.FontWeight}");
                    Check(header.Background == SoftKeyKeyDesign.KeyHeld, $"{name}: expected background {SoftKeyKeyDesign.KeyHeld}, got {header.Background}");
                    Check(header.BorderBrush == SoftKeyKeyDesign.SlateOutline, $"{name}: expected border {SoftKeyKeyDesign.SlateOutline}, got {header.BorderBrush}");
                    Check(header.Foreground == SoftKeyKeyDesign.SlateAccentText, $"{name}: expected text {SoftKeyKeyDesign.SlateAccentText}, got {header.Foreground}");
                }

                for (int menuIndex = 0; menuIndex < renderedMenuNames.Length; menuIndex++)
                {
                    headers[menuIndex].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    CheckOpenMenu(menuIndex);
                    Check(Math.Abs(menu.ActualWidth - baselineMenuWidth) <= 0.1
                        && Enumerable.Range(0, headers.Length).All(j =>
                            Math.Abs(headers[j].TranslatePoint(default, menu).X - baselineHeaders[j].X) <= 0.1
                            && Math.Abs(headers[j].ActualWidth - baselineHeaders[j].Width) <= 0.1),
                        renderedMenuNames[menuIndex] + ": opening a top menu does not shift menu header widths or positions");
                    foreach (var actionButton in Descendants<Button>(openPanel))
                        Check(actionButton.GetValue(KeyboardWindow.MenuIconDataProperty) is Geometry,
                            renderedMenuNames[menuIndex] + ": menu item '" + actionButton.Content + "' has a vector icon");
                    if (menuIndex == 0)
                        Check((bool)Descendants<Button>(openPanel).Last().GetValue(KeyboardWindow.MenuDestructiveProperty),
                            "Arkiv marks Avsluta as destructive");
                    if (menuIndex == 2)
                    {
                        var alwaysOnTopItem = Descendants<SoftKeyCheckBox>(openPanel).Single();
                        Check(alwaysOnTopItem.GetValue(SoftKeyCheckBox.MenuIconProperty) is Geometry,
                            "Visa -> Alltid överst carries its vector icon and toggle switch");
                    }
                    var letter = Field<Dictionary<KeyDef, Button>>(keyboard, "btn").Single(pair => pair.Key.Label == "a").Value;
                    var rows = Descendants<Control>(openPanel).Where(c => c is Button or SoftKeyCheckBox).ToArray();
                    bool MatchesLetter(Control row) => row.ActualHeight >= 39 && MatchesMenuTypography(row, letter)
                        && row.Template.FindName("IconSlot", row) is Viewbox icon
                        && Math.Abs(icon.Height - row.FontSize * 1.15) < 0.001 && Math.Abs(icon.ActualHeight - icon.Height) <= 1;
                    Check(rows.Length > 0 && rows.All(MatchesLetter) && headers.All(h => MatchesMenuTypography(h, letter)),
                        renderedMenuNames[menuIndex] + ": menu labels and icons follow the letter keys while preserving large targets");
                    // The panel has outer margins. Capture the popup root to include every edge.
                    Render((FrameworkElement)PresentationSource.FromVisual(openPanel).RootVisual,
                        Path.Combine(output, renderedMenuNames[menuIndex]));
                    if (menuIndex == 1)
                    {
                        var layout = KeyboardLayoutSettings.From(Field<Settings>(keyboard, "cfg"));
                        double original = letter.FontSize;
                        foreach (int percent in new[] { Settings.MinKeyFontSizePercent, 85, Settings.MaxKeyFontSizePercent })
                        {
                            Call(keyboard, "ChangeKeyboardLayout", layout with { FontSizePercent = percent });
                            WaitForMenuLayout(visible: true);
                            Check((percent < 100 ? letter.FontSize < original : letter.FontSize > original)
                                && headers.All(h => MatchesMenuTypography(h, letter) && h.ActualHeight >= h.FontSize)
                                && Field<TextBlock>(keyboard, "archiveLabel").FontSize == headers[0].FontSize
                                && Field<TextBlock>(keyboard, "archiveLabel").Margin == headers[1].Padding
                                && headers.Skip(1).All(h => h.Padding.Left is >= 9 and <= 12 && h.Padding.Left == h.Padding.Right)
                                && rows.All(MatchesLetter) && openPopup.IsOpen,
                                $"at {percent} percent the open submenu and headers resize with the alphabetic keys");
                            Render((FrameworkElement)PresentationSource.FromVisual(openPanel).RootVisual,
                                Path.Combine(output, $"menu-tangentbord-{percent}.png"));
                        }
                        Call(keyboard, "ChangeKeyboardLayout", layout);
                        WaitForMenuLayout(visible: true);
                        Check(Math.Abs(letter.FontSize - original) < 0.001 && rows.All(MatchesLetter),
                            "restoring the original font size completes before opening Visa");
                    }
                    Call(keyboard, "CloseMenu");
                    WaitForMenuLayout(visible: false);
                }

                headers[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                CheckOpenMenu(0);
                headers[2].RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = UIElement.MouseEnterEvent });
                CheckOpenMenu(2);
                Check(headers[0].Background == SoftKeyKeyDesign.ChassisSurface
                    && Enumerable.Range(0, headers.Length).All(j =>
                        Math.Abs(headers[j].TranslatePoint(default, menu).X - baselineHeaders[j].X) <= 0.1
                        && Math.Abs(headers[j].ActualWidth - baselineHeaders[j].Width) <= 0.1),
                    "switching directly from one open menu to another updates the popup cleanly with zero header shift");
                var inside = openPanel.PointToScreen(new Point(openPanel.ActualWidth / 2, openPanel.ActualHeight / 2));
                SimulateMouseDown(keyboard, new Native.POINT { X = (int)inside.X, Y = (int)inside.Y });
                Check(Field<int>(keyboard, "openMenu") == 2 && openPopup.IsOpen && openPanel.IsVisible,
                    "a mouse press inside Visa does not trigger outside-click dismissal");
                SimulateMouseDown(keyboard, new Native.POINT { X = -32000, Y = -32000 });
                WaitForMenuLayout(visible: false);
                Check(Field<int>(keyboard, "openMenu") == -1 && !openPopup.IsOpen && !openPanel.IsVisible,
                    "an outside click dismisses Visa after switching from Arkiv");
                menu.ClearValue(UIElement.IsHitTestVisibleProperty);

                feed.Json = JsonForBuild(41);
                RunScheduledCheck();
                Check(!indicator.IsVisible && timer.Interval == TimeSpan.FromMinutes(2),
                    "update state clears before testing wake-from-sleep checks");
                feed.Json = null;
                bool handled = false;
                keyboard.GetType().GetMethod("ObserveUpdatePowerMessage", Fields)
                    .Invoke(keyboard, new object[] { IntPtr.Zero, 0x0218, new IntPtr(0x0012), IntPtr.Zero, handled });
                Check(timer.IsEnabled && timer.Interval == TimeSpan.FromSeconds(2),
                    "waking from sleep or Modern Standby immediately schedules a 2-second update check");
                RunScheduledCheck();
                Check(timer.IsEnabled && timer.Interval == TimeSpan.FromSeconds(10),
                    "a network error right after waking retries in 10 seconds while Wi-Fi reconnects");
                feed.Json = JsonForBuild(44);
                feed.ETag = "\"release-44\"";
                RunScheduledCheck();
                Check(indicator.IsVisible && timer.Interval == TimeSpan.FromMinutes(2),
                    "the post-wake retry surfaces the newly published release and returns to 2-minute polling");
                int beforeConditional = feed.Requests;
                RunScheduledCheck();
                Check(feed.Requests == beforeConditional + 1 && indicator.IsVisible && Field<SoftKeyUpdates.Preview>(keyboard, "availableUpdate")?.BuildNumber == 44,
                    "conditional ETag polling preserves the detected update on HTTP 304 without burning public rate limit");
                feed.RateLimitApi = true;
                feed.FallbackJson = JsonForBuild(45);
                RunScheduledCheck();
                Check(feed.RequestsArePublicAndRevalidated && indicator.IsVisible
                    && Field<SoftKeyUpdates.Preview>(keyboard, "availableUpdate")?.BuildNumber == 45,
                    "HTTP 403 rate limiting on GitHub API falls back seamlessly to the non-API release feed");

                Call(keyboard, "OpenUpdateSettings");
                var cachedDialog = Field<SoftKeyUpdateWindow>(keyboard, "updateWindow");
                CancellationToken requestToken = default;
                feed.HoldResponse = async cancel =>
                {
                    requestToken = cancel;
                    await Task.Delay(Timeout.InfiniteTimeSpan, cancel);
                    return new HttpResponseMessage(HttpStatusCode.OK);
                };
                RunScheduledCheck();
                Check(requestToken.CanBeCanceled && !requestToken.IsCancellationRequested,
                    "an update check is in progress while the dialog shows a known release");
                internetAvailable = false;
                ObserveConnectivityChange();
                Check(requestToken.IsCancellationRequested && offlineStatus.IsVisible && !timer.IsEnabled
                    && Field<TextBlock>(cachedDialog, "title").Text == "Ingen internetanslutning"
                    && !Field<Button>(cachedDialog, "install").IsEnabled,
                    "losing internet cancels an in-flight check and marks an already-open dialog offline");
                feed.HoldResponse = null;
                internetAvailable = true;
                ObserveConnectivityChange();
                RunScheduledCheck();
                Check(!offlineStatus.IsVisible && Field<TextBlock>(cachedDialog, "title").Text == "SoftKey 45 är redo",
                    "the open dialog shows the available release again after reconnecting");
                cachedDialog.Close();

                int downloadAttempts = 0;
                CancellationToken downloadToken = default;
                bool throwSocketDrop = false;
                Func<SoftKeyUpdates.Preview, IProgress<SoftKeyUpdates.Progress>, CancellationToken, Task<string>> simulatedDownload =
                    async (_, progress, cancel) =>
                    {
                        downloadAttempts++;
                        downloadToken = cancel;
                        if (throwSocketDrop)
                        {
                            internetAvailable = false;
                            throw new HttpRequestException("socket aborted when Wi-Fi disconnected");
                        }
                        progress?.Report(new SoftKeyUpdates.Progress(28, "Hämtar uppdateringen", "SoftKey-update-45.zip"));
                        await Task.Delay(Timeout.InfiniteTimeSpan, cancel);
                        return "SoftKey-update-45.zip";
                    };
                typeof(KeyboardWindow).GetField("downloadUpdate", Fields).SetValue(keyboard, simulatedDownload);
                Call(keyboard, "OpenUpdateSettings");
                var downloadDialog = Field<SoftKeyUpdateWindow>(keyboard, "updateWindow");
                try
                {
                    var installButton = Field<Button>(downloadDialog, "install");
                    var closeButton = Field<Button>(downloadDialog, "close");
                    var summaryPanel = Field<StackPanel>(downloadDialog, "summary");
                    var downloadProgress = Field<SoftKeyUpdateProgressView>(downloadDialog, "progress");
                    var feedbackCard = Field<Border>(downloadDialog, "feedbackCard");
                    Check(installButton.IsEnabled, "available release enables the install button when installation is permitted");

                    internetAvailable = false;
                    installButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Pump();
                    Check(downloadAttempts == 0 && offlineStatus.IsVisible && !timer.IsEnabled
                        && Field<TextBlock>(downloadDialog, "title").Text == "Ingen internetanslutning"
                        && summaryPanel.Visibility == Visibility.Visible
                        && downloadProgress.Content.Visibility == Visibility.Collapsed
                        && feedbackCard.Visibility == Visibility.Collapsed
                        && closeButton.IsEnabled && !installButton.IsEnabled,
                        "clicking Install right as internet drops skips package download and switches cleanly to offline status");

                    internetAvailable = true;
                    ObserveConnectivityChange();
                    Check(!offlineStatus.IsVisible && Field<TextBlock>(downloadDialog, "title").Text == "SoftKey 45 är redo"
                        && installButton.IsEnabled,
                        "reconnecting restores the ready-to-install state without re-downloading");

                    installButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Pump();
                    Check(downloadAttempts == 1 && downloadToken.CanBeCanceled && !downloadToken.IsCancellationRequested
                        && downloadProgress.Content.Visibility == Visibility.Visible
                        && summaryPanel.Visibility == Visibility.Collapsed && !closeButton.IsEnabled,
                        "starting package download shows download progress and locks dialog close while streaming");

                    internetAvailable = false;
                    ObserveConnectivityChange();
                    Pump();
                    Check(downloadToken.IsCancellationRequested && offlineStatus.IsVisible
                        && Field<TextBlock>(downloadDialog, "title").Text == "Ingen internetanslutning"
                        && summaryPanel.Visibility == Visibility.Visible
                        && downloadProgress.Content.Visibility == Visibility.Collapsed
                        && feedbackCard.Visibility == Visibility.Collapsed
                        && closeButton.IsEnabled && !installButton.IsEnabled,
                        "losing internet mid-download immediately cancels the package stream and shows offline status without an error card");

                    internetAvailable = true;
                    ObserveConnectivityChange();
                    Check(installButton.IsEnabled && Field<TextBlock>(downloadDialog, "title").Text == "SoftKey 45 är redo",
                        "reconnecting after an interrupted download re-enables Install immediately");

                    throwSocketDrop = true;
                    installButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Pump();
                    Check(downloadAttempts == 2 && offlineStatus.IsVisible && !timer.IsEnabled
                        && Field<TextBlock>(downloadDialog, "title").Text == "Ingen internetanslutning"
                        && summaryPanel.Visibility == Visibility.Visible
                        && downloadProgress.Content.Visibility == Visibility.Collapsed
                        && feedbackCard.Visibility == Visibility.Collapsed
                        && closeButton.IsEnabled && !installButton.IsEnabled,
                        "a socket failure right when Wi-Fi drops transitions immediately to offline status before the timer ticks");
                }
                finally
                {
                    downloadDialog.Close();
                }

                void ObserveConnectivityChange()
                {
                    connectivityTimer.Interval = TimeSpan.FromMilliseconds(1);
                    Pump();
                    connectivityTimer.Interval = TimeSpan.FromSeconds(2);
                }

                void RunScheduledCheck()
                {
                    timer.Interval = TimeSpan.FromMilliseconds(1);
                    Pump();
                }

                static string JsonForBuild(int build) => $$"""
                    [{"draft":false,"prerelease":true,"tag_name":"softkey-preview-{{build}}",
                      "target_commitish":"{{new string('a', 40)}}","published_at":"2026-11-27T12:00:00Z",
                      "assets":[{"id":{{build}},"name":"SoftKey-update-{{build}}.zip","state":"uploaded",
                                 "size":1784688,"digest":"sha256:{{new string('a', 64)}}"}]}]
                    """;
            }
            finally { keyboard.EnablePreviewClose(); keyboard.Close(); }

            var parsedNotes = SoftKeyReleaseNotes.Parse(
                "Tryggare uppdatering och tydligare statusrad.\n" +
                "• [Nyhet] Inbyggd uppdatering i ren C# – Hämtar och verifierar direkt utan externa skript.\n" +
                "• Tydligare versionsbeskrivning\n  Visar kategorier, verifieringsstatus och vad som bevaras.\n" +
                "• Fix: Windows-tangenten på statusraden – Visar nu Win när tangenten är nedtryckt.");
            Check(parsedNotes.Summary == "Tryggare uppdatering och tydligare statusrad."
                && parsedNotes.Entries.Count == 3
                && parsedNotes.Entries[0].Category == SoftKeyReleaseNotes.Category.Nyhet
                && parsedNotes.Entries[0].Title == "Inbyggd uppdatering i ren C#"
                && parsedNotes.Entries[0].Detail == "Hämtar och verifierar direkt utan externa skript."
                && parsedNotes.Entries[1].Category == SoftKeyReleaseNotes.Category.Förbättring
                && parsedNotes.Entries[1].Detail == "Visar kategorier, verifieringsstatus och vad som bevaras."
                && parsedNotes.Entries[2].Category == SoftKeyReleaseNotes.Category.Fix,
                "release notes parser extracts lead summary, categories, titles and detail lines");

            var pendingFetch = new TaskCompletionSource<SoftKeyUpdates.Preview>();
            var searching = new SoftKeyUpdateWindow(null, () => pendingFetch.Task, (_, _) => Task.CompletedTask);
            try
            {
                ShowOffscreen(searching);
                Check(!searching.ShowInTaskbar && !searching.ShowActivated,
                    "update dialog opens without stealing taskbar space or focus");
                var searchBar = Field<ProgressBar>(searching, "searchProgress");
                Check(searchBar.Visibility == Visibility.Visible
                    && Field<TextBlock>(searching, "title").Text.Contains("Söker"),
                    "update dialog shows progress feedback while checking for updates");
                Check(searchBar.Template.FindName("PART_GlowRect", searchBar) is Border
                    { Visibility: Visibility.Visible } glow && glow.Background == SoftKeyKeyDesign.SlateAccent
                    && searchBar.Template.FindName("Fill", searchBar) is Border { Visibility: Visibility.Collapsed },
                    "the shared progress template shows a slate segment during an indeterminate check");
                Render(searching, Path.Combine(output, "dialog-update-searching.png"));

                pendingFetch.SetResult(null);
                Pump();
                Check(Field<ProgressBar>(searching, "searchProgress").Visibility == Visibility.Collapsed
                    && Field<Border>(searching, "description").Visibility == Visibility.Collapsed
                    && Field<Border>(searching, "reassuranceBanner").Visibility == Visibility.Collapsed
                    && Field<Button>(searching, "check").Visibility == Visibility.Visible
                    && Field<Button>(searching, "install").Visibility == Visibility.Collapsed,
                    "up-to-date state hides release notes and shows the check button");
                Render(searching, Path.Combine(output, "dialog-update-uptodate.png"));

                int transientAttempts = 0;
                var transientFetch = new SoftKeyUpdateWindow(null, () =>
                {
                    transientAttempts++;
                    return transientAttempts < 3
                        ? Task.FromException<SoftKeyUpdates.Preview>(new IOException("temporary wifi hiccup"))
                        : Task.FromResult<SoftKeyUpdates.Preview>(null);
                }, (_, _) => Task.CompletedTask, TimeSpan.FromMilliseconds(5));
                try
                {
                    ShowOffscreen(transientFetch);
                    Pump(80);
                    Check(transientAttempts == 3
                        && Field<Border>(transientFetch, "feedbackCard").Visibility == Visibility.Collapsed
                        && Field<Button>(transientFetch, "check").IsEnabled,
                        "transient network errors retry silently and succeed without flashing an error card");
                }
                finally { transientFetch.Close(); }

                var failedFetch = new SoftKeyUpdateWindow(null, () => Task.FromException<SoftKeyUpdates.Preview>(new IOException("offline")),
                    (_, _) => Task.CompletedTask, TimeSpan.FromMilliseconds(5));
                try
                {
                    ShowOffscreen(failedFetch);
                    Pump(80);
                    Check(Field<Border>(failedFetch, "feedbackCard").Visibility == Visibility.Visible
                        && Field<Button>(failedFetch, "check").IsEnabled,
                        "persistent update check failure shows feedback card after silent retries");
                }
                finally { failedFetch.Close(); }
            }
            finally { searching.Close(); }

            var previewUpdate = new SoftKeyUpdates.Preview(9, new string('b', 40), "2026-11-27T14:00:00Z",
                "Tryggare inbyggd uppdatering, tydligare dialog och buggfix för statusraden.\n" +
                "• [Nyhet] Inbyggd uppdatering i ren C# – Hämtar och verifierar uppdateringar direkt utan externa skript.\n" +
                "• [Förbättring] Tydligare versionsbeskrivning – Visar kategorier, verifieringsstatus och vad som bevaras.\n" +
                "• [Fix] Windows-tangenten på statusraden – Visar nu när Windows-tangenten är nedtryckt, precis som Ctrl.",
                new SoftKeyUpdates.Asset(9, "SoftKey-update-9.zip", "uploaded", 1_153_434, "sha256:" + new string('b', 64)));
            var availableDialog = new SoftKeyUpdateWindow(previewUpdate, () => Task.FromResult(previewUpdate), (_, _) => Task.CompletedTask);
            try
            {
                ShowOffscreen(availableDialog);
                Check(Field<Border>(availableDialog, "description").Visibility == Visibility.Visible
                    && Field<Border>(availableDialog, "versionBadge").Visibility == Visibility.Visible
                    && Field<Border>(availableDialog, "reassuranceBanner").Visibility == Visibility.Visible
                    && Field<Border>(availableDialog, "changeCountBadge").Visibility == Visibility.Visible
                    && Field<TextBlock>(availableDialog, "changeCountText").Text == "3 ändringar"
                    && Field<Button>(availableDialog, "install").Visibility == Visibility.Visible
                    && Field<Button>(availableDialog, "check").Visibility == Visibility.Collapsed,
                    "available update state shows structured release notes, verification metadata and reassurance banner");
                Render(availableDialog, Path.Combine(output, "dialog-update-available.png"));

                var banner = Field<Border>(availableDialog, "reassuranceBanner");
                var message = Descendants<TextBlock>(banner).ToArray();
                Check(banner.Background == SoftKeyKeyDesign.ModifierFace && banner.BorderBrush == SoftKeyPopupDesign.CardBorder
                    && banner.BorderThickness.Left > 0 && message.Length == 2
                    && message[0].Foreground == SoftKeyPopupDesign.PrimaryText && message[0].FontSize >= 13
                    && message[1].Foreground == SoftKeyPopupDesign.SecondaryText && message[1].FontSize >= 12,
                    "the reassurance banner has an outlined slate surface and two readable levels of text");

                var frame = (StackPanel)((Border)availableDialog.Content).Child;
                var sections = (StackPanel)((Border)frame.Children[1]).Child;
                double normalWidth = sections.Width;
                double normalTextHeight = message[0].ActualHeight;
                sections.Width = 320;
                availableDialog.UpdateLayout();
                Check(message[0].ActualHeight > normalTextHeight && message.All(text =>
                {
                    var bounds = text.TransformToAncestor(banner).TransformBounds(new Rect(text.RenderSize));
                    return new Rect(banner.RenderSize).Contains(bounds);
                }), "the reassurance text wraps inside the banner in a narrow dialog");
                Render(availableDialog, Path.Combine(output, "dialog-update-narrow.png"));
                sections.Width = normalWidth;
                availableDialog.UpdateLayout();

                var progressView = Field<SoftKeyUpdateProgressView>(availableDialog, "progress");
                Field<StackPanel>(availableDialog, "summary").Visibility = Visibility.Collapsed;
                progressView.Content.Visibility = Visibility.Visible;
                progressView.Show(new SoftKeyUpdates.Progress(58, "Hämtar uppdateringen", "SoftKey-update-9.zip  ·  640 KB av 1,1 MB"));
                Pump();
                var downloadBar = Field<ProgressBar>(progressView, "bar");
                Check(downloadBar.Template.FindName("Fill", downloadBar) is Border { Visibility: Visibility.Visible } fill
                    && fill.Background == SoftKeyKeyDesign.SlateAccent && downloadBar.ActualWidth > 0
                    && Math.Abs(fill.ActualWidth - downloadBar.ActualWidth * 0.58) <= 2,
                    "the shared progress template fills the reported share of the download track");
                Render(availableDialog, Path.Combine(output, "dialog-update-progress.png"));
            }
            finally { availableDialog.Close(); }

            string xaml = SoftKeyUpdateProgressView.InstallationContent(488);
            var parsed = (DependencyObject)System.Windows.Markup.XamlReader.Parse(xaml);
            Check(LogicalTreeHelper.FindLogicalNode(parsed, "UpdateStatus") is TextBlock
                && LogicalTreeHelper.FindLogicalNode(parsed, "UpdateDetail") is TextBlock
                && LogicalTreeHelper.FindLogicalNode(parsed, "UpdateBar") is ProgressBar,
                "installation progress XAML preserves UpdateStatus, UpdateDetail and UpdateBar");
        }
        finally
        {
            Native.AdditionalInputGuard = previousGuard;
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }

    static void StartupSplashAndEdgeLaunchChecks(string output)
    {
        // 1. EdgeLaunch.EnsureRunningCore race fix checks
        int alreadyRunningStarts = 0;
        Check(EdgeLaunch.EnsureRunningCore(() => true, () => { alreadyRunningStarts++; return true; },
            CancellationToken.None, maxWaitMs: 200, pollMs: 20, sleep: _ => { }) && alreadyRunningStarts == 0,
            "EnsureRunningCore returns immediately without launching when corner launcher is already active");

        int pollCount = 0;
        int delayedStarts = 0;
        bool becameActive = EdgeLaunch.EnsureRunningCore(
            isRunning: () => ++pollCount >= 4,
            startProcess: () => { delayedStarts++; return true; },
            CancellationToken.None, maxWaitMs: 500, pollMs: 20, sleep: _ => { });
        Check(becameActive && delayedStarts == 1 && pollCount == 4,
            "EnsureRunningCore waits until the launched corner process acquires its mutex");

        int failedWaitSleeps = 0;
        bool timedOutLaunch = EdgeLaunch.EnsureRunningCore(
            isRunning: () => false,
            startProcess: () => true,
            CancellationToken.None, maxWaitMs: 60, pollMs: 20, sleep: _ => failedWaitSleeps++);
        Check(!timedOutLaunch && failedWaitSleeps > 0,
            "EnsureRunningCore returns false cleanly after maxWaitMs when process never takes its mutex");

        using (var cts = new CancellationTokenSource())
        {
            int cancelSleeps = 0;
            bool cancelledResult = EdgeLaunch.EnsureRunningCore(
                isRunning: () => false,
                startProcess: () => true,
                cts.Token, maxWaitMs: 1000, pollMs: 20, sleep: _ => { cancelSleeps++; cts.Cancel(); });
            Check(!cancelledResult && cancelSleeps == 1,
                "EnsureRunningCore stops polling immediately when cancelled");
        }

        // 2. KeyboardWindow initial drift snapshot checks
        string folder = Path.Combine(Path.GetTempPath(), "SoftKey-splash-checks-" + Guid.NewGuid().ToString("N"));
        try
        {
            var storage = new JsonFileStorage(folder);
            var cleanSnapshot = new SoftKeyDriftStatus.Snapshot(
                91,
                new UpdateActivity(91, DateTimeOffset.UtcNow, UpdateStage.Installation, UpdateOutcome.Succeeded),
                new SoftKeyDriftStatus.Item("Fungerar", "Senast bekräftad nyss", Good: true),
                new SoftKeyDriftStatus.Item("I synk", "Samma programfiler som SoftKey.", Good: true),
                new SoftKeyDriftStatus.Item("Aktivt", "UIAccess aktivt", Good: true),
                DateTimeOffset.UtcNow,
                new SoftKeyDriftStatus.Item("Aktiv", "Redo", Good: true));

            var cleanKeyboard = new KeyboardWindow(storage);
            var defaultKeyboard = new KeyboardWindow(storage);
            defaultKeyboard.EnablePreviewClose();
            defaultKeyboard.EnableDriftStatusChecks(initialSnapshot: cleanSnapshot);
            Check(Field<Func<Settings, SoftKeyDriftStatus.Snapshot>>(defaultKeyboard, "readDriftStatus") == null,
                "default drift checks retain the installed edge-launch recovery path");
            defaultKeyboard.Close();
            Field<DispatcherTimer>(cleanKeyboard, "dwellTimer").Stop();
            cleanKeyboard.EnablePreviewClose();
            try
            {
                ShowOffscreen(cleanKeyboard);
                cleanKeyboard.EnableDriftStatusChecks(_ => cleanSnapshot, initialSnapshot: cleanSnapshot);
                Pump();
                var indicator = Field<Border>(cleanKeyboard, "updateIndicator");
                Check(ReferenceEquals(Field<SoftKeyDriftStatus.Snapshot>(cleanKeyboard, "latestDriftSnapshot"), cleanSnapshot)
                    && indicator.Visibility == Visibility.Collapsed,
                    "clean initial drift snapshot keeps Arkiv indicator collapsed");
            }
            finally { cleanKeyboard.Close(); }

            var warnSnapshot = cleanSnapshot with
            {
                EdgeLaunch = new SoftKeyDriftStatus.Item("Vilande", "Svarar inte", Warning: true)
            };
            var warnKeyboard = new KeyboardWindow(storage);
            Field<DispatcherTimer>(warnKeyboard, "dwellTimer").Stop();
            warnKeyboard.EnablePreviewClose();
            try
            {
                ShowOffscreen(warnKeyboard);
                warnKeyboard.EnableDriftStatusChecks(_ => warnSnapshot, initialSnapshot: warnSnapshot);
                Pump();
                var indicator = Field<Border>(warnKeyboard, "updateIndicator");
                Check(indicator.Visibility == Visibility.Visible && indicator.Background == SoftKeyPopupDesign.ErrorText,
                    "warning initial drift snapshot shows red error dot on Arkiv");
            }
            finally { warnKeyboard.Close(); }

            // 3. SoftKeyStartupSplashWindow visual states & close guard
            var splash = new SoftKeyStartupSplashWindow(91);
            try
            {
                ShowOffscreen(splash);
                splash.Close();
                Pump();
                Check(splash.IsVisible, "splash blocks accidental Close until AllowCloseAndClose is called");

                splash.SetStepState(0, StartupStepState.Done);
                splash.SetStepState(1, StartupStepState.Done);
                splash.SetStepState(2, StartupStepState.Running);
                splash.SetStepState(3, StartupStepState.Waiting);
                splash.SetProgress(65, "Startar reservstart med mus…", "Steg 3 av 4 · Bekräftar bakgrundstjänsten");
                Pump();
                Render(splash, Path.Combine(output, "startup-splash-loading.png"));

                splash.SetStepState(2, StartupStepState.Slow);
                splash.SetProgress(65, "Reservstart tar längre tid…", "Backup-plan aktiv · Övriga delar är startklara", lag: true);
                splash.ShowLagBackup("Reservstart med mus", 3);
                Pump();
                Check(Field<Border>(splash, "lagCallout").Visibility == Visibility.Visible
                    && Field<DockPanel>(splash, "lagFooterRow").Visibility == Visibility.Visible
                    && Field<Button>(splash, "openNowButton").IsVisible,
                    "lag state shows backup-plan callout and dwellable Öppna SoftKey nu button");
                Render(splash, Path.Combine(output, "startup-splash-lag.png"));

                splash.HideLagBackup();
                for (int i = 0; i < 4; i++) splash.SetStepState(i, StartupStepState.Done);
                splash.SetProgress(100, "SoftKey är redo", "Alla 4 kontroller slutförda · Tangentbordet öppnas",
                    "Allt verifierat · Öppnar tangentbordet…", ready: true);
                Pump();
                Check(Field<Border>(splash, "lagCallout").Visibility == Visibility.Collapsed
                    && Math.Abs(Field<ProgressBar>(splash, "progressBar").Value - 100) <= 0.1,
                    "ready state hides lag callout and fills progress bar to 100 %");
                Render(splash, Path.Combine(output, "startup-splash-ready.png"));
            }
            finally { splash.AllowCloseAndClose(); }

            T WaitDispatcherTask<T>(Task<T> task)
            {
                var deadline = DateTime.UtcNow.AddSeconds(5);
                while (!task.IsCompleted && DateTime.UtcNow < deadline)
                {
                    Pump();
                    Thread.Sleep(15);
                }
                Check(task.IsCompleted, "startup runner task finishes within test deadline");
                return task.GetAwaiter().GetResult();
            }

            // 4. SoftKeyStartupRunner normal run
            var normalSplash = new SoftKeyStartupSplashWindow(91);
            try
            {
                ShowOffscreen(normalSplash);
                var normalRunner = new SoftKeyStartupRunner(
                    TimeSpan.FromMilliseconds(400), TimeSpan.FromMilliseconds(200),
                    TimeSpan.FromMilliseconds(900), TimeSpan.Zero);
                bool preloaded = false;
                KeyboardWindow builtWindow = null;
                var normalResult = WaitDispatcherTask(normalRunner.RunAsync(
                    normalSplash,
                    preloadSettings: () => preloaded = true,
                    createKeyboardWindow: () =>
                    {
                        builtWindow = new KeyboardWindow(storage);
                        Field<DispatcherTimer>(builtWindow, "dwellTimer").Stop();
                        builtWindow.EnablePreviewClose();
                        return builtWindow;
                    },
                    ensureEdgeLaunch: _ => true,
                    readDriftStatus: (_, _) => cleanSnapshot));
                try
                {
                    Check(preloaded && normalResult.Window == builtWindow
                        && ReferenceEquals(normalResult.InitialDrift, cleanSnapshot)
                        && !normalResult.UsedBackupPlan,
                        "normal startup runner executes all 4 steps and returns initial drift snapshot without backup plan");
                }
                finally { builtWindow?.Close(); }
            }
            finally { normalSplash.AllowCloseAndClose(); }

            // 5. SoftKeyStartupRunner lag + automatic fallback timeout
            foreach (bool edgeMode in new[] { false, true })
            {
                var lagSplash = new SoftKeyStartupSplashWindow(91, fromEdge: edgeMode);
                try
                {
                    ShowOffscreen(lagSplash);
                    var lagRunner = new SoftKeyStartupRunner(
                        TimeSpan.FromMilliseconds(350), TimeSpan.FromMilliseconds(40),
                        TimeSpan.FromMilliseconds(5000), TimeSpan.Zero);
                    KeyboardWindow builtWindow = null;
                    bool sawLagUi = false;
                    FrameworkElement lagControl = edgeMode ? Field<Button>(lagSplash, "openNowButton") : Field<Border>(lagSplash, "lagCallout");
                    lagControl.IsVisibleChanged += (_, _) => { if (lagControl.IsVisible) sawLagUi = true; };
                    var lagResult = WaitDispatcherTask(lagRunner.RunAsync(
                        lagSplash,
                        preloadSettings: () => { },
                        createKeyboardWindow: () =>
                        {
                            builtWindow = new KeyboardWindow(storage);
                            Field<DispatcherTimer>(builtWindow, "dwellTimer").Stop();
                            builtWindow.EnablePreviewClose();
                            return builtWindow;
                        },
                        ensureEdgeLaunch: ct =>
                        {
                            ct.WaitHandle.WaitOne(800);
                            return false;
                        },
                        readDriftStatus: (_, _) => cleanSnapshot));
                    try
                    {
                        Check(lagResult.UsedBackupPlan && lagResult.Window == builtWindow && sawLagUi,
                            $"slow EdgeLaunch triggers lag backup UI (sawLag={sawLagUi}), times out cleanly (backup={lagResult.UsedBackupPlan}), and still opens SoftKey");
                    }
                    finally { builtWindow?.Close(); }
                }
                finally { lagSplash.AllowCloseAndClose(); }
            }

            // 6. SoftKeyStartupRunner instant "Öppna SoftKey nu" early exit
            var earlySplash = new SoftKeyStartupSplashWindow(91);
            try
            {
                ShowOffscreen(earlySplash);
                var earlyRunner = new SoftKeyStartupRunner(
                    TimeSpan.FromMilliseconds(2000), TimeSpan.FromMilliseconds(30),
                    TimeSpan.FromMilliseconds(4000), TimeSpan.Zero);
                KeyboardWindow builtWindow = null;
                bool skippedDrift = true;
                var earlyResult = WaitDispatcherTask(earlyRunner.RunAsync(
                    earlySplash,
                    preloadSettings: () => { },
                    createKeyboardWindow: () =>
                    {
                        builtWindow = new KeyboardWindow(storage);
                        Field<DispatcherTimer>(builtWindow, "dwellTimer").Stop();
                        builtWindow.EnablePreviewClose();
                        return builtWindow;
                    },
                    ensureEdgeLaunch: ct =>
                    {
                        earlySplash.Dispatcher.BeginInvoke(new Action(() => earlySplash.TriggerOpenNow()));
                        ct.WaitHandle.WaitOne(1500);
                        return false;
                    },
                    readDriftStatus: (_, _) => { skippedDrift = false; return cleanSnapshot; }));
                try
                {
                    Check(earlyResult.UsedBackupPlan && earlyResult.InitialDrift == null && skippedDrift && earlyResult.Window == builtWindow,
                        "clicking Öppna SoftKey nu exits slow startup step immediately and opens SoftKey");
                }
                finally { builtWindow?.Close(); }
            }
            finally { earlySplash.AllowCloseAndClose(); }
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }

    static void EmojiPagePreparation()
    {
        var grid = new EmojiArrowGrid(2, 1, 53, 7, 8, false, _ => { }, wide: true);
        var window = new Window { Content = grid, Width = 380, Height = 220, ShowActivated = false, ShowInTaskbar = false };
        var entries = EmojiCatalog.All.TakeLast(5).ToArray();
        CancellationToken Preparation() => Field<CancellationTokenSource>(grid, "pagePreparation").Token;
        try
        {
            ShowOffscreen(window);
            grid.SetItems(entries, "");
            var old = Preparation();
            grid.SetColorEnabled(false);
            Check(old.IsCancellationRequested, "changing emoji color cancels the previous page preparation");
            var cache = (System.Collections.Concurrent.ConcurrentDictionary<(string Symbol, int Size, bool Color, bool Dark), BitmapSource>)
                typeof(EmojiRenderer).GetField("Cache", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            int px = Math.Clamp((int)Math.Round(35 * VisualTreeHelper.GetDpi(grid).DpiScaleX * 2), 32, 256);
            bool Prepared() => entries.Skip(2).Take(2).All(entry =>
                cache.TryGetValue((entry.Symbol, px, false, SoftKeyTheme.Dark), out var bitmap) && bitmap.IsFrozen);
            var timer = System.Diagnostics.Stopwatch.StartNew();
            while (!Prepared() && timer.ElapsedMilliseconds < 5000) Pump(20);
            var cells = Field<Button[]>(grid, "cells");
            Check(Prepared() && Equals(cells[0].Tag, entries[0]), "next emoji page is ready without replacing a visible tile");
            grid.StepPage(1);
            grid.StepPage(1);
            Check(Equals(cells[0].Tag, entries[4]) && cells[1].Visibility == Visibility.Hidden && cells[1].Tag == null,
                "rapid paging handles a final page with only one emoji");
            var stale = Preparation();
            grid.SetItems(entries.Take(1).ToArray(), "");
            Check(stale.IsCancellationRequested && Field<CancellationTokenSource>(grid, "pagePreparation") == null,
                "filtering down to one page cancels queued emoji work");
            grid.SetItems(entries, "");
            var pending = Preparation();
            window.Hide();
            Check(pending.IsCancellationRequested, "hiding the picker stops speculative rendering");
        }
        finally { window.Close(); }
    }

    static void EmojiFeatureChecks()
    {
        EmojiPagePreparation();
        var profile = Directory.CreateTempSubdirectory("SoftKey-emoji-checks-");
        var storage = new JsonFileStorage(profile.FullName);
        storage.Save("settings.json", new Settings { AutoClick = false, AlwaysOnTop = false });
        var desktop = new KeyboardWindow(storage);
        desktop.EnablePreviewClose();
        var signIn = new KeyboardWindow(null, true, new Settings { AutoClick = false, EmojiKeyEnabled = true });
        signIn.EnablePreviewClose();
        try
        {
            ShowOffscreen(desktop);
            Field<DispatcherTimer>(desktop, "dwellTimer").Stop();
            desktop.UpdateLayout();

            Check(Field<Button>(signIn, "emojiKey") == null,
                "sign-in keyboard never adds the desktop emoji key even if enabled in settings");
            var desktopBackspace = Field<Dictionary<KeyDef, Button>>(desktop, "btn").Single(pair => pair.Key.Label == "BkSp").Value;
            var desktopWinKey = Field<Dictionary<KeyDef, Button>>(desktop, "btn").First(pair => pair.Key.Label == "Win").Value;
            var signInBackspace = Field<Dictionary<KeyDef, Button>>(signIn, "btn").Single(pair => pair.Key.Label == "BkSp").Value;
            var menuLayer = Field<StackPanel>(desktop, "menuLayer");
            var menuPanel = Field<Border>(desktop, "menuPanel");
            var titleBarSurface = Field<Grid>(desktop, "desktopTitleBarSurface");
            Check(TextOptions.GetTextRenderingMode(desktop) == TextRenderingMode.Grayscale
                && TextOptions.GetTextFormattingMode(desktop) == TextFormattingMode.Display
                && TextOptions.GetTextFormattingMode(menuLayer) == TextFormattingMode.Display
                && TextOptions.GetTextRenderingMode(menuLayer) == TextRenderingMode.Grayscale
                && TextOptions.GetTextFormattingMode(menuPanel) == TextFormattingMode.Display
                && TextOptions.GetTextRenderingMode(menuPanel) == TextRenderingMode.Grayscale
                && TextOptions.GetTextFormattingMode(titleBarSurface) == TextFormattingMode.Display
                && TextOptions.GetTextRenderingMode(titleBarSurface) == TextRenderingMode.Grayscale
                && desktopBackspace.Content is Viewbox && signInBackspace.Content is Viewbox
                && desktopWinKey.Content is Viewbox { Child: System.Windows.Shapes.Path },
                "desktop, menus, title bar, and sign-in use crisp grayscale Display text rendering without ClearType fringes and crisp vector Backspace and Windows icons");

            var emojiKey = Field<Button>(desktop, "emojiKey");
            var deck = Field<Grid>(desktop, "keyboardKeyGrid");
            double gapWidthBefore = deck.ColumnDefinitions[1].ActualWidth;
            double windowWidthBefore = desktop.ActualWidth;
            Check(emojiKey != null && emojiKey.Visibility == Visibility.Collapsed,
                "desktop keyboard starts with emoji key collapsed when disabled");

            typeof(KeyboardWindow).GetMethod("OpenMenu", Fields, null, new[] { typeof(int) }, null)
                .Invoke(desktop, new object[] { 1 });
            var menuLabels = Descendants<Button>(menuPanel).Select(b => b.Content as string).ToArray();
            Check(menuLabels.Contains("Emojis…"), "Tangentbord menu includes Emojis… entry");
            Call(desktop, "CloseMenu");

            var colorBitmap = EmojiRenderer.Render("😊", 32, 1.0, color: true);
            var monoBitmap = EmojiRenderer.Render("😊", 32, 1.0, color: false);
            Check(colorBitmap != null && monoBitmap != null
                && colorBitmap.PixelWidth == 64 && monoBitmap.PixelWidth == 64
                && Math.Abs(colorBitmap.Width - 32) < 0.5 && Math.Abs(monoBitmap.Width - 32) < 0.5,
                "Direct2D EmojiRenderer renders crisp 2x supersampled (64x64 px / 32 DIP) bitmaps for both color and monochrome modes");
            int stride = colorBitmap.PixelWidth * 4;
            var colorPixels = new byte[stride * colorBitmap.PixelHeight];
            var monoPixels = new byte[stride * monoBitmap.PixelHeight];
            colorBitmap.CopyPixels(colorPixels, stride, 0);
            monoBitmap.CopyPixels(monoPixels, stride, 0);
            int coloredCount = 0;
            int monoVisible = 0;
            int monoChromaSpreadMax = 0;
            for (int i = 0; i < colorPixels.Length; i += 4)
            {
                if (colorPixels[i + 3] > 32 && colorPixels[i + 2] > colorPixels[i] + 40) coloredCount++;
                if (monoPixels[i + 3] > 32)
                {
                    monoVisible++;
                    byte b = monoPixels[i], g = monoPixels[i + 1], r = monoPixels[i + 2];
                    int spread = Math.Max(Math.Abs(r - g), Math.Max(Math.Abs(g - b), Math.Abs(r - b)));
                    if (spread > monoChromaSpreadMax) monoChromaSpreadMax = spread;
                }
            }
            Check(coloredCount > 20 && monoVisible > 20 && monoChromaSpreadMax <= 12,
                $"color emoji has warm color pixels ({coloredCount}) while monochrome emoji is free of ClearType fringes (max spread {monoChromaSpreadMax})");

            var saveTask = (Task<bool>)typeof(KeyboardWindow).GetMethod("SaveEmojiSettingsAsync", Fields)
                .Invoke(desktop, new object[] { true, "🎉", false });
            Check(saveTask.GetAwaiter().GetResult(), "SaveEmojiSettingsAsync persists emoji enablement, button symbol and color preference");
            Pump();
            desktop.UpdateLayout();

            double gapWidthAfter = deck.ColumnDefinitions[1].ActualWidth;
            Check(emojiKey.Visibility == Visibility.Visible
                && emojiKey.Content is Image emojiImage
                && emojiImage.Width >= 22
                && Field<string>(desktop, "emojiKeyDisplayedSymbol") == "🎉"
                && !Field<bool>(desktop, "emojiKeyDisplayedColor")
                && desktop.ActualWidth > windowWidthBefore + 10
                && Math.Abs(gapWidthAfter - gapWidthBefore) <= 1.5,
                $"enabling emojis widens the keyboard ({windowWidthBefore:0.#} -> {desktop.ActualWidth:0.#}) with large crisp rendered icon ({(emojiKey.Content as Image)?.Width:0.#} DIP) while preserving the Enter-End gap ({gapWidthBefore:0.#} vs {gapWidthAfter:0.#})");

            Call(desktop, "OpenEmojiSettings");
            var liveSettingsWin = Field<EmojiSettingsWindow>(desktop, "emojiSettingsWin");
            try
            {
                liveSettingsWin.Left = liveSettingsWin.Top = -10000;
                Pump();
                var liveKeyMap = Field<Dictionary<KeyDef, Button>>(desktop, "btn");
                Button LiveLetterA() => liveKeyMap.First(p => string.Equals(p.Value.Content as string, "a", StringComparison.OrdinalIgnoreCase)).Value;
                var liveToggle = Field<SoftKeyCheckBox>(liveSettingsWin, "enableToggle");
                Check(liveSettingsWin.IsVisible && liveSettingsWin.CanType && LiveLetterA().IsEnabled,
                    "opening EmojiSettingsWindow enables SoftKey typing keys so users can type directly into its search field");
                liveToggle.IsChecked = false;
                Pump();
                Check(!liveSettingsWin.CanType && !LiveLetterA().IsEnabled,
                    "turning off emojis in EmojiSettingsWindow disables typing into the disabled picker search card");
                liveToggle.IsChecked = true;
                Pump();
                Check(liveSettingsWin.CanType && LiveLetterA().IsEnabled,
                    "turning emojis back on re-enables SoftKey typing keys immediately");
            }
            finally
            {
                if (liveSettingsWin?.IsVisible == true) liveSettingsWin.Close();
                Pump();
            }

            var settingsWin = new EmojiSettingsWindow(desktop.CurrentSettingsSnapshot(), (_, _, _) => Task.FromResult(true));
            try
            {
                ShowOffscreen(settingsWin);
                Pump();
                var toggle = Field<SoftKeyCheckBox>(settingsWin, "enableToggle");
                var colorOption = Field<RadioButton>(settingsWin, "colorOption");
                var monoOption = Field<RadioButton>(settingsWin, "monoOption");
                var apply = Field<Button>(settingsWin, "applyButton");
                Check(toggle.IsChecked == true && colorOption.IsChecked == false && monoOption.IsChecked == true
                    && !apply.IsEnabled
                    && !Descendants<TextBlock>(settingsWin).Any(t => t.Text == "Förhandsvisning på tangentbordet")
                    && !Descendants<ScrollViewer>(Field<EmojiArrowGrid>(settingsWin, "emojiGrid")).Any(),
                    "EmojiSettingsWindow omits the preview card, exposes Med färg/Utan färg radio options, keeps Apply disabled until edited, and uses arrow-scroll without scrollbars");
                colorOption.IsChecked = true;
                Check(apply.IsEnabled, "switching emoji color mode enables Apply");
                settingsWin.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(settingsWin), 0, Key.Escape)
                {
                    RoutedEvent = UIElement.PreviewKeyDownEvent
                });
                Pump();
                Check(!settingsWin.IsVisible, "Escape closes EmojiSettingsWindow");
            }
            finally { if (settingsWin.IsVisible) settingsWin.Close(); }

            var inserted = new List<string>();
            bool saveAllowed = true;
            var pickerWin = new EmojiPickerWindow(new[] { "☕" }, false, true, inserted.Add, saveFavorites: _ => saveAllowed);
            try
            {
                ShowOffscreen(pickerWin);
                Pump();
                var closeButton = Descendants<Button>(pickerWin).First(b => AutomationProperties.GetName(b) == "Stäng");
                var searchButton = Descendants<Button>(pickerWin).First(b => AutomationProperties.GetName(b) == "Sök bland alla emojis");
                var prevPageButton = Descendants<Button>(pickerWin).First(b => AutomationProperties.GetName(b) == "Föregående sida");
                var nextPageButton = Descendants<Button>(pickerWin).First(b => AutomationProperties.GetName(b) == "Nästa sida");
                var pickerGrid = Field<EmojiArrowGrid>(pickerWin, "emojiGrid");
                var pageLabel = Field<TextBlock>(pickerGrid, "pageLabel");
                string PageText() => new TextRange(pageLabel.ContentStart, pageLabel.ContentEnd).Text;
                var previewNameText = Field<TextBlock>(pickerWin, "previewNameText");
                var pageOneFirst = Field<Button[]>(pickerGrid, "cells")[0];
                var pageOneFirstEntry = (EmojiEntry)pageOneFirst.Tag;

                var previewDir = Environment.GetEnvironmentVariable("SOFTKEY_WORDLIST_PREVIEW_DIR");
                if (!string.IsNullOrWhiteSpace(previewDir))
                {
                    Directory.CreateDirectory(previewDir);
                    Render(pickerWin, Path.Combine(previewDir, "emoji-picker-drag-header.png"));
                }
                var dragHeader = Field<Border>(pickerWin, "dragHeader");
                var gripScreen = dragHeader.PointToScreen(new Point(dragHeader.ActualWidth / 2, dragHeader.ActualHeight / 2));
                var closeScreen = closeButton.PointToScreen(new Point(closeButton.ActualWidth / 2, closeButton.ActualHeight / 2));

                Check(pickerWin.WindowStyle == WindowStyle.None
                    && !pickerWin.IsActive
                    && dragHeader.IsVisible
                    && dragHeader.Cursor == Cursors.SizeAll
                    && closeButton.Cursor == Cursors.Arrow
                    && pickerWin.IsMoveAreaAt(gripScreen)
                    && !pickerWin.IsMoveAreaAt(closeScreen)
                    && closeButton.BorderThickness == new Thickness(0)
                    && Equals(closeButton.Background, Brushes.Transparent)
                    && !Descendants<ScrollViewer>(pickerWin).Any(),
                    "the emoji picker has a draggable header, frameless close button and zero scrollbars");
                var frame = (Border)pickerWin.Content;
                double restFrameWidth = frame.ActualWidth;
                double restFrameHeight = frame.ActualHeight;
                var secondTile = Field<Button[]>(pickerGrid, "cells")[1];
                double gap = secondTile.TranslatePoint(default, pageOneFirst).X - pageOneFirst.ActualWidth;
                Check(Math.Abs(pageOneFirst.ActualWidth - 46) <= 1
                    && Math.Abs(pageOneFirst.ActualHeight - 44) <= 1 && Math.Abs(gap - 7) <= 1
                    && Math.Abs(restFrameWidth - 367) <= 2 && Math.Abs(restFrameHeight - 453) <= 4
                    && Field<Button[]>(pickerGrid, "cells").Length == 18 && pageOneFirst.Margin == new Thickness(0),
                    $"redesigned picker ({frame.RenderSize} excluding shadow) displays 18 tiles (3x6) of size {pageOneFirst.RenderSize} with gap {gap:0.#}");
                var pin = Field<Button>(pickerWin, "pinButton");
                var searchField = Field<Border>(pickerWin, "searchField");
                Check(Math.Abs(searchField.ActualWidth - pickerGrid.ActualWidth) <= 1
                    && Math.Abs(searchField.ActualHeight - 38) <= 1
                    && Math.Abs(pin.ActualHeight - 34) <= 1 && Math.Abs(pin.ActualWidth - 78) <= 1
                    && Math.Abs(pin.TranslatePoint(new Point(pin.ActualWidth, 0), pickerGrid).X - pickerGrid.ActualWidth) <= 1,
                    "the search field, tile grid and compact footer button share the same right edge");
                Check(Math.Abs(nextPageButton.ActualWidth - 110) <= 1 && Math.Abs(nextPageButton.ActualHeight - 34) <= 1
                    && Math.Abs(prevPageButton.ActualWidth - nextPageButton.ActualWidth) <= 1
                    && !prevPageButton.IsEnabled && nextPageButton.IsEnabled,
                    $"only the next page is enabled at the start, button size {nextPageButton.RenderSize}");
                var progressTrack = Field<Border>(pickerGrid, "pageProgressTrack");
                var progressFill = Field<Border>(pickerGrid, "pageProgressFill");
                double pageOneProgressWidth = progressFill.Width;
                Check(progressTrack.Visibility == Visibility.Visible && pageOneProgressWidth >= 3,
                    "multi-page emoji categories show the page progress bar");
                Check(PageText().StartsWith("Sida 1 av ", StringComparison.Ordinal),
                    $"the page counter starts on page 1 ({PageText()})");

                var previewSubtitleText = Field<TextBlock>(pickerWin, "previewSubtitleText");
                Rect TileBounds(FrameworkElement element) =>
                    element.TransformToAncestor(pickerWin).TransformBounds(new Rect(element.RenderSize));
                var firstIcon = (FrameworkElement)Field<ContentControl[]>(pickerGrid, "tileIconHosts")[0].Content;
                var initialIcon = TileBounds(firstIcon);
                pageOneFirst.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = UIElement.MouseEnterEvent });
                Pump();
                Check(initialIcon.Width > 0 && TileBounds(firstIcon) == initialIcon,
                    "hover keeps the emoji at its original position and size");
                Check(previewNameText.Text == pageOneFirstEntry.Name
                    && previewSubtitleText.Visibility == Visibility.Visible
                    && Math.Abs(frame.ActualHeight - restFrameHeight) <= 0.5,
                    $"hovering an emoji updates the footer preview to its Swedish name and category without shifting height ({previewNameText.Text})");

                var tileGrid = Field<Grid>(pickerGrid, "grid");
                var outgoing = Field<Image>(pickerGrid, "outgoingPage");
                var incomingOffset = (TranslateTransform)tileGrid.RenderTransform;
                var outgoingOffset = (TranslateTransform)outgoing.RenderTransform;
                var fixedControls = new FrameworkElement[] { searchField, nextPageButton, pin, dragHeader };
                var positions = fixedControls.Select(c => c.TranslatePoint(default, frame)).ToArray();
                bool AtRest() => outgoing.Source == null && tileGrid.IsHitTestVisible
                    && incomingOffset.X == 0 && tileGrid.Opacity == 1;
                void CheckSlide(int direction)
                {
                    var slide = Field<Storyboard>(pickerGrid, "pageSlide");
                    if (!SystemParameters.ClientAreaAnimation)
                    {
                        Check(slide == null && AtRest(), "disabled Windows animations switch pages immediately");
                        return;
                    }
                    slide.Pause(pickerGrid);
                    Pump();
                    slide.SeekAlignedToLastTick(pickerGrid, TimeSpan.FromMilliseconds(150), TimeSeekOrigin.BeginTime);
                    pickerWin.UpdateLayout();
                    if (!string.IsNullOrWhiteSpace(previewDir))
                        Render(pickerWin, Path.Combine(previewDir, $"emoji-slide-{direction}.png"));
                    Check(Math.Abs(incomingOffset.X * direction - 159) <= 1
                        && Math.Abs(outgoingOffset.X + incomingOffset.X) <= 1
                        && outgoing.Source != null && !outgoing.IsHitTestVisible && !tileGrid.IsHitTestVisible
                        && tileGrid.Opacity is > 0.75 and < 1 && outgoing.Opacity is > 0.75 and < 1
                        && positions.SequenceEqual(fixedControls.Select(c => c.TranslatePoint(default, frame))),
                        $"both emoji pages slide and fade in sync while controls stay still (direction {direction}, offsets {incomingOffset.X}/{outgoingOffset.X}, opacity {tileGrid.Opacity}/{outgoing.Opacity})");
                    if (direction < 0) slide.Resume(pickerGrid);
                }

                nextPageButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                CheckSlide(1);
                var pageTwoFirstEntry = (EmojiEntry)Field<Button[]>(pickerGrid, "cells")[0].Tag;
                Check(PageText().StartsWith("Sida 2 av ", StringComparison.Ordinal)
                    && prevPageButton.IsEnabled
                    && progressFill.Width > pageOneProgressWidth
                    && pageTwoFirstEntry.Symbol != pageOneFirstEntry.Symbol,
                    $"clicking Nästa sida advances the emoji grid and progress bar cleanly ({PageText()})");
                var previousPosition = outgoingOffset.X;
                prevPageButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(Math.Abs(incomingOffset.X - previousPosition) <= 1,
                    "reversing the slide brings the original page back from its current position");
                CheckSlide(-1);
                for (int attempt = 0; attempt < 50 && !AtRest(); attempt++) Pump(25);
                Check(PageText().StartsWith("Sida 1 av ", StringComparison.Ordinal) && AtRest(),
                    "the slide ends on page 1, releases the previous image and restores click targets");

                void Wheel(int delta) => pickerGrid.Children[0].RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, delta)
                    { RoutedEvent = UIElement.PreviewMouseWheelEvent });
                Wheel(-120);
                Wheel(-120);
                Wheel(120);
                Check(PageText().StartsWith("Sida 2 av ", StringComparison.Ordinal)
                    && (Field<Storyboard>(pickerGrid, "pageSlide") != null) == SystemParameters.ClientAreaAnimation,
                    "rapid wheel input reaches the requested page without queuing stale animations");

                void Category(string name) => Descendants<Button>(pickerWin).Single(b => AutomationProperties.GetName(b) == name)
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var tiles = Field<Button[]>(pickerGrid, "cells");
                Check(Descendants<EmojiArrowGrid>(pickerWin).Single() == pickerGrid
                    && !Descendants<Button>(pickerWin).Any(b => AutomationProperties.GetName(b) == "Lägg till")
                    && !Descendants<TextBlock>(pickerWin).Any(t => t.Text == "Favoriter"),
                    "the picker has one grid with no duplicate favorite heading, shortcut row or add button");
                Category("Favoriter");
                Pump();
                Check(AtRest() && pickerGrid.TotalCount == 0 && Field<TextBlock>(pickerGrid, "emptyLabel").Text.Contains("Fäst"),
                    "opening the star tab cancels the slide and explains how to pin the first emoji");
                Category("Fäst");
                Pump(200);
                var footerBar = Field<Border>(pickerWin, "footerBar");
                var stageBorder = Field<Border>(pickerGrid, "stage");
                Check(pickerGrid.TotalCount == EmojiCatalog.All.Length
                    && footerBar.Background == SoftKeyPopupDesign.FieldSelected
                    && ((SolidColorBrush)stageBorder.BorderBrush).Color == ((SolidColorBrush)SoftKeyPopupDesign.SecondaryAccent).Color
                    && previewNameText.Text.Contains("fästa")
                    && previewSubtitleText.Text.Contains("Klicka"),
                    "adding from empty Favorites opens the catalog and highlights pin mode on footer and stage");
                Category("Ansikten & känslor");
                Category("Nästa sida");
                var face = tiles.Single(t => t.Tag is EmojiEntry { Symbol: "😘" });
                face.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = UIElement.MouseEnterEvent });
                Pump();
                Check(previewNameText.Text == "Slängkyss" && previewSubtitleText.Text.Contains("fästa")
                    && Math.Abs(frame.ActualHeight - restFrameHeight) <= 0.5,
                    "hovering an emoji in pin mode still shows its Swedish name and pin hint without shifting height");
                face.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(previewNameText.Text == "Tillagd i favoriter" && inserted.Count == 0
                    && footerBar.Background == SoftKeyPopupDesign.TitleBarSurface,
                    "adding survives category and page changes without inserting the chosen emoji and clears pin mode highlight");
                Category("Favoriter");
                Pump(170);
                var badges = Field<System.Windows.Shapes.Path[]>(pickerGrid, "tileFavoriteBadges");
                if (!string.IsNullOrWhiteSpace(previewDir)) Render(pickerWin, Path.Combine(previewDir, "emoji-favorites.png"));
                Check(pageOneFirst.Tag is EmojiEntry { Symbol: "😘" } && badges[0].Visibility == Visibility.Visible && inserted.Count == 0,
                    "pinning a favorite shows a star badge and leaves the foreground document untouched");
                var favoriteIcon = (FrameworkElement)Field<ContentControl[]>(pickerGrid, "tileIconHosts")[0].Content;
                var favoritePosition = TileBounds(favoriteIcon);
                var badgePosition = TileBounds(badges[0]);
                foreach (var hoverEvent in new[] { UIElement.MouseEnterEvent, UIElement.MouseLeaveEvent })
                {
                    pageOneFirst.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = hoverEvent });
                    pickerWin.UpdateLayout();
                    Check(TileBounds(favoriteIcon) == favoritePosition && TileBounds(badges[0]) == badgePosition,
                        $"favorite and star stay put on {hoverEvent.Name}");
                }
                Category("Lossa");
                Pump(200);
                Check(footerBar.Background == SoftKeyPopupDesign.ErrorSurface
                    && ((SolidColorBrush)stageBorder.BorderBrush).Color == ((SolidColorBrush)SoftKeyPopupDesign.ErrorBorder).Color,
                    "unpin mode highlights the footer and stage border in error tone");
                pageOneFirst.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(pickerGrid.TotalCount == 0 && inserted.Count == 0
                    && AutomationProperties.GetName(Field<Button>(pickerWin, "pinButton")) == "Fäst",
                    "unpinning the last favorite restores Fäst and leaves the document untouched");
                Category("Senast använda");
                Check(pageOneFirst.Tag is EmojiEntry { Symbol: "☕" } && badges[0].Visibility == Visibility.Collapsed,
                    "recent emoji history stays independent of favorites and shows no favorite star when unpinned");
                Category("Fäst");
                saveAllowed = false;
                pageOneFirst.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(Field<string[]>(pickerWin, "favorites").Length == 0 && previewNameText.Text.Contains("kunde inte sparas") && inserted.Count == 0,
                    "a failed save leaves favorites unchanged and does not insert text");
                saveAllowed = true;
                pageOneFirst.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Category("Favoriter");
                Check(pickerGrid.TotalCount == 1 && inserted.Count == 0, "retrying a failed save pins the emoji safely");
                var sample = new[] { "❤️", "😂", "👍", "😘", "🙏", "🔥" };
                foreach (string symbol in sample.Reverse())
                {
                    Category("Alla emojis");
                    Category("Fäst");
                    pickerGrid.StepPage(Array.FindIndex(EmojiCatalog.All, e => e.Symbol == symbol) / tiles.Length);
                    tiles.Single(t => t.Tag is EmojiEntry e && e.Symbol == symbol).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
                Category("Favoriter");
                Check(pickerGrid.TotalCount == 7 && tiles.Take(6).Select(b => ((EmojiEntry)b.Tag).Symbol).SequenceEqual(sample)
                    && tiles[6].Tag is EmojiEntry { Symbol: "☕" }, "the star tab shows every favorite once, newest first");
                Category("Ansikten & känslor");
                Category("Nästa sida");
                Category("Sök bland alla emojis");
                Pump(200);
                face.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = UIElement.MouseEnterEvent });
                nextPageButton.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = UIElement.MouseEnterEvent });
                Pump(230);
                var done = Field<Button>(pickerWin, "finishSearchButton");
                Check(Math.Abs(done.ActualWidth - 68) <= 1 && Math.Abs(done.ActualHeight - 30) <= 1
                    && Math.Abs(frame.ActualWidth - restFrameWidth) <= 1 && Math.Abs(frame.ActualHeight - restFrameHeight) <= 1,
                    "opening search fits the smaller Klar button without shifting the picker");
                Check(done.IsVisible && done.Foreground is SolidColorBrush doneInk && doneInk.Color == Colors.White
                    && done.Background is SolidColorBrush doneFace && doneFace.Color.R < 100
                    && Descendants<System.Windows.Shapes.Path>(done).Single().Stroke == done.Foreground,
                    "Klar keeps white text and checkmark on graphite when search opens");
                Check(PageText() == "Sida 2 av 5" && AutomationProperties.GetName(pageLabel) == PageText()
                    && pickerGrid.RangeText == "19–36 av 75"
                    && nextPageButton.Foreground is SolidColorBrush fg && fg.Color == Colors.White,
                    "page two highlights Nästa and announces the same page number it displays");
                if (!string.IsNullOrWhiteSpace(previewDir)) Render(pickerWin, Path.Combine(previewDir, "emoji-picker.png"));
                nextPageButton.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = UIElement.MouseLeaveEvent });
                pickerGrid.StepPage(4);
                Check(!nextPageButton.IsEnabled && prevPageButton.IsEnabled && pickerGrid.RangeText == "73–75 av 75",
                    "the final partial page disables Nästa");
                Category("Hjärtan & symboler");
                Category("Fäst");
                tiles.Single(b => b.Tag is EmojiEntry { Symbol: "❤️" }).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Category("Favoriter");
                Check(pickerGrid.TotalCount == 7 && inserted.Count == 0, "repinning never duplicates or silently removes a favorite");
                Category("Lossa");
                Category("Avbryt");
                pageOneFirst.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(inserted.SequenceEqual(new[] { "❤️" }) && pickerGrid.TotalCount == 7, "a favorite inserts once after cancelling removal");
                inserted.Clear();
                Category("Alla emojis");

                searchButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Pump();
                Check(pickerWin.IsSearchModeActive && !pickerWin.IsActive,
                    "clicking the search field enables internal search mode without stealing Windows focus");

                typeof(KeyboardWindow).GetField("emojiPickerWin", Fields).SetValue(desktop, pickerWin);
                int externalKeySends = 0;
                var keyInputField = typeof(KeyboardWindow).GetField("keyInput", Fields);
                var originalKeyInput = keyInputField.GetValue(desktop);
                var modifierField = typeof(KeyboardWindow).GetField("modifierInput", Fields);
                var originalModifiers = modifierField.GetValue(desktop);
                int modifierSends = 0;
                modifierField.SetValue(desktop, (Func<KeyDef, bool, bool>)((_, _) => { modifierSends++; return true; }));
                keyInputField.SetValue(desktop, (Func<KeyDef, bool>)(_ => { externalKeySends++; return true; }));
                try
                {
                    var keyMap = Field<Dictionary<KeyDef, Button>>(desktop, "btn");
                    KeyDef FindLetter(string letter) => keyMap.First(p => string.Equals(p.Value.Content as string, letter, StringComparison.OrdinalIgnoreCase)).Key;
                    void PressEmojiKey(string label) => Call(desktop, "Press", keyMap.Keys.First(k => k.Label == label));
                    bool capsBefore = Field<bool>(desktop, "capsLockOn");
                    if (capsBefore) PressEmojiKey("Cap");
                    PressEmojiKey("Sft");
                    PressEmojiKey("a");
                    PressEmojiKey("b");
                    PressEmojiKey("Cap");
                    PressEmojiKey("c");
                    PressEmojiKey("Sft");
                    PressEmojiKey("d");
                    Check(pickerWin.SearchQuery == "AbCd" && modifierSends == 0 && externalKeySends == 0,
                        "one-shot Shift and Caps Lock combine locally without leaking keys to Windows");
                    PressEmojiKey("Hme");
                    PressEmojiKey("Del");
                    PressEmojiKey("x");
                    PressEmojiKey("End");
                    PressEmojiKey("BkSp");
                    Check(pickerWin.SearchQuery == "XbC" && pickerWin.Editor.Caret == 3,
                        "Home, Delete, insertion, End and Backspace edit at the caret");
                    PressEmojiKey("Sft");
                    PressEmojiKey("Hme");
                    Check(pickerWin.Editor.Start == 0 && pickerWin.Editor.End == 3 && pickerWin.Editor.Caret == 0,
                        "Shift Home selects back to the start");
                    if (!string.IsNullOrWhiteSpace(previewDir)) Render(pickerWin, Path.Combine(previewDir, "emoji-selection.png"));
                    PressEmojiKey("x");
                    PressEmojiKey("Hme");
                    PressEmojiKey("Sft");
                    PressEmojiKey("End");
                    PressEmojiKey("BkSp");
                    Check(pickerWin.SearchQuery.Length == 0, "Shift End selects to the end and Backspace removes the selection");
                    PressEmojiKey("Sft");
                    PressEmojiKey("Sft");
                    PressEmojiKey("b");
                    PressEmojiKey("a");
                    PressEmojiKey("Sft");
                    Check(pickerWin.SearchQuery == "ba" && !pickerWin.Editor.IsHeld("Sft"), "double Shift locks until the third press");
                    PressEmojiKey("Ctl");
                    PressEmojiKey("a");
                    PressEmojiKey("Del");
                    PressEmojiKey("Enter");
                    Check(!pickerWin.IsSearchModeActive && !pickerWin.Editor.CapsInverted && pickerWin.SearchQuery.Length == 0
                        && Field<bool>(desktop, "capsLockOn") == capsBefore && externalKeySends == 0 && modifierSends == 0,
                        "Ctrl+A clears the selection with Delete and Enter restores the previous keyboard mode");
                    Category("Ansikten & känslor");
                    searchButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    foreach (string ch in new[] { "k", "a", "f", "f", "e" })
                        Call(desktop, "Press", FindLetter(ch));
                    Pump();
                    var allTab = Descendants<Button>(pickerWin).Single(b => AutomationProperties.GetName(b) == "Alla emojis");
                    Check(pickerWin.SearchQuery.Equals("kaffe", StringComparison.OrdinalIgnoreCase) && externalKeySends == 0
                        && progressTrack.Visibility == Visibility.Collapsed
                        && AutomationProperties.GetItemStatus(allTab) == "Vald",
                        "typing on SoftKey while emoji search is active searches across all emojis from any category, hides the single-page progress bar, and highlights Alla emojis");
                    if (!string.IsNullOrWhiteSpace(previewDir)) Render(pickerWin, Path.Combine(previewDir, "emoji-search.png"));
                    Category("Fäst");
                    pageOneFirst.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Check(Field<string[]>(pickerWin, "favorites").First() == "☕" && inserted.Count == 0 && pickerWin.SearchQuery.Length == 5,
                        "repinning from search promotes an older favorite without losing the query");
                    Category("Sök bland alla emojis");
                    Category("Klar");
                    Check(!pickerWin.IsSearchModeActive && pickerWin.IsVisible && pickerWin.SearchQuery.Length == 5,
                        "Klar resumes regular typing without closing the picker or losing results");
                    searchButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

                    var visibleTiles = Field<Button[]>(pickerGrid, "cells").Where(b => b.Visibility == Visibility.Visible).ToArray();
                    Check(visibleTiles.Any(t => t.Tag is EmojiEntry { Symbol: "☕" }),
                        "emoji search filters the grid to matching emojis");
                    visibleTiles[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Pump();
                    Check(inserted.Count == 1 && !pickerWin.IsSearchModeActive && pickerWin.IsVisible,
                        "clicking an emoji inserts it, exits search mode so normal typing resumes, and keeps the emoji picker open");
                    PressEmojiKey("Sft");
                    PressEmojiKey("Hme");
                    PressEmojiKey("End");
                    PressEmojiKey("Cap");
                    PressEmojiKey("Cap");
                    Check(externalKeySends == 4 && modifierSends == 2 && pickerWin.IsVisible,
                        "the visible picker leaves normal Shift Home, End and Caps Lock routing available outside search");

                    var escKey = keyMap.Keys.First(k => k.Label == "Esc");
                    Call(desktop, "Press", escKey);
                    Pump();
                    Check(!pickerWin.IsVisible, "pressing SoftKey Esc closes EmojiPickerWindow");
                }
                finally
                {
                    keyInputField.SetValue(desktop, originalKeyInput);
                    modifierField.SetValue(desktop, originalModifiers);
                    typeof(KeyboardWindow).GetField("emojiPickerWin", Fields).SetValue(desktop, null);
                }
            }
            finally { if (pickerWin.IsVisible) pickerWin.Close(); }

            Call(desktop, "OpenEmojiPicker");
            try
            {
                Pump();
                var livePicker = Field<EmojiPickerWindow>(desktop, "emojiPickerWin");
                Field<Button>(livePicker, "pinButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var firstTile = Field<Button[]>(Field<EmojiArrowGrid>(livePicker, "emojiGrid"), "cells")[0];
                var favorite = ((EmojiEntry)firstTile.Tag).Symbol;
                firstTile.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(storage.Load("settings.json", new Settings()).FavoriteEmojis?.Single() == favorite,
                    "the live picker saves pinned symbols to the isolated profile");
                var liveHandle = new WindowInteropHelper(livePicker).Handle;
                Native.GetWindowRect(liveHandle, out var defaultBounds);
                WindowPositioning.TryWorkArea(defaultBounds, out var workArea);
                int movedX = Math.Abs(defaultBounds.Left - (workArea.Left + 80)) > 20 ? workArea.Left + 80 : workArea.Left + 180;
                int movedY = Math.Abs(defaultBounds.Top - (workArea.Top + 60)) > 20 ? workArea.Top + 60 : workArea.Top + 160;
                Check(!livePicker.HasManualPosition && livePicker.MoveToWorkAreaPosition(movedX, movedY),
                    "EmojiPickerWindow can be moved freely within the screen work area");
                Native.GetWindowRect(liveHandle, out var movedBounds);
                Call(desktop, "PositionEmojiPicker");
                Native.GetWindowRect(liveHandle, out var afterRepositionBounds);
                Check(livePicker.HasManualPosition
                    && !livePicker.IsActive
                    && movedBounds.Left != defaultBounds.Left
                    && afterRepositionBounds.Left == movedBounds.Left
                    && afterRepositionBounds.Top == movedBounds.Top,
                    "a manually moved EmojiPickerWindow stays where placed without stealing focus");

                Call(desktop, "CloseEmojiPicker", false);
                Pump();
                Call(desktop, "OpenEmojiPicker");
                Pump();
                var reopenedPicker = Field<EmojiPickerWindow>(desktop, "emojiPickerWin");
                Descendants<Button>(reopenedPicker).Single(b => AutomationProperties.GetName(b) == "Favoriter")
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(Descendants<EmojiArrowGrid>(reopenedPicker).Single().TotalCount == 1,
                    "the reopened picker retains pinned favorites");
                Native.GetWindowRect(new WindowInteropHelper(reopenedPicker).Handle, out var reopenedBounds);
                Check(!reopenedPicker.HasManualPosition
                    && reopenedBounds.Left == defaultBounds.Left
                    && reopenedBounds.Top == defaultBounds.Top,
                    "reopening EmojiPickerWindow restores its default position beside the keyboard");
                var reloaded = new KeyboardWindow(new JsonFileStorage(profile.FullName));
                try
                {
                    Field<DispatcherTimer>(reloaded, "dwellTimer").Stop();
                    Check(reloaded.CurrentSettingsSnapshot().FavoriteEmojis?.Single() == favorite,
                        "a fresh keyboard reads the pinned emoji from the saved profile");
                }
                finally { reloaded.CloseForDesktopTransition(); }
            }
            finally { Call(desktop, "CloseEmojiPicker", false); }
        }
        finally
        {
            desktop.Close();
            signIn.CloseForDesktopTransition();
            profile.Delete(true);
        }
    }

    static void WordSuggestionPlacementChecks()
    {
        var profile = Directory.CreateTempSubdirectory("SoftKey-suggestion-placement-");
        var storage = new JsonFileStorage(profile.FullName);
        storage.Save("settings.json", new Settings { AutoClick = false, AlwaysOnTop = false });
        storage.Save("words.json", new Dictionary<string, int>
        {
            ["bra"] = 50, ["bara"] = 40, ["barn"] = 30, ["bilden"] = 20, ["bättre"] = 10
        });
        var desktop = new KeyboardWindow(storage);
        desktop.EnablePreviewClose();
        try
        {
            ShowOffscreen(desktop);
            Field<DispatcherTimer>(desktop, "desktopTypingTimer").Stop();
            Field<DispatcherTimer>(desktop, "dwellTimer").Stop();

            typeof(KeyboardWindow).GetField("currentWord", Fields).SetValue(desktop, "b");
            typeof(KeyboardWindow).GetField("wordTarget", Fields).SetValue(desktop, ((IntPtr)1, (IntPtr)2));
            Call(desktop, "RefreshWordFeedback");
            desktop.UpdateLayout();

            var keyGrid = Field<Grid>(desktop, "keyboardKeyGrid");
            var suggestionArea = Field<Grid>(desktop, "suggestionArea");
            var viewport = Field<Canvas>(desktop, "suggestionViewport");
            var buttons = Field<Button[]>(desktop, "sugg");
            Point Rel(FrameworkElement element, double x = 0, double y = 0) => element.TranslatePoint(new Point(x, y), desktop);
            Button[] Visible() => buttons.Where(b => b.Visibility == Visibility.Visible).ToArray();

            var first = (TextBlock)buttons[0].Content;
            var prefix = first.Inlines.FirstInline;
            Call(desktop, "RefreshSuggestionButtons");
            Check(prefix is Run { Text: "b" } && first.Inlines.FirstInline == prefix,
                "an unchanged suggestion retains its formatted prefix on layout");
            typeof(KeyboardWindow).GetField("currentWord", Fields).SetValue(desktop, "br");
            Call(desktop, "RefreshWordFeedback");
            Check(first.Text == "bra" && first.Inlines.FirstInline is Run { Text: "br" }
                && Equals(buttons[0].DataContext, "bra"), "a longer prefix reformats the same word and keeps its target");
            typeof(KeyboardWindow).GetField("currentWord", Fields).SetValue(desktop, "b");
            Call(desktop, "RefreshWordFeedback");
            desktop.UpdateLayout();

            double sideMinWidth = desktop.MinWidth;
            Check(Rel(suggestionArea).X + suggestionArea.ActualWidth <= Rel(keyGrid).X + 2,
                "default Left placement puts word suggestions to the left of the keyboard deck");

            var saveMethod = typeof(KeyboardWindow).GetMethod("SaveKeyboardLayoutAsync", Fields);
            Task<bool> ApplySide(WordSuggestionPlacement side)
            {
                var task = (Task<bool>)saveMethod.Invoke(desktop,
                    new object[] { KeyboardLayoutSettings.From(desktop.CurrentSettingsSnapshot()), false, false, side });
                Pump();
                desktop.UpdateLayout();
                return task;
            }

            Check(ApplySide(WordSuggestionPlacement.Right).GetAwaiter().GetResult()
                && Rel(suggestionArea).X >= Rel(keyGrid, keyGrid.ActualWidth).X - 2
                && Visible().Length >= 3,
                "Right placement moves the vertical word suggestion card to the right of the keyboard deck");

            Check(ApplySide(WordSuggestionPlacement.Top).GetAwaiter().GetResult()
                && Rel(suggestionArea, 0, suggestionArea.ActualHeight).Y <= Rel(keyGrid).Y + 2
                && desktop.MinWidth < sideMinWidth - 40,
                "Top placement moves the word suggestion bar above the keyboard deck and narrows the minimum width");
            var topVisible = Visible();
            Check(topVisible.Length >= 3
                && Canvas.GetLeft(topVisible[1]) > Canvas.GetLeft(topVisible[0])
                && topVisible[0].BorderThickness.Right == 1
                && (bool)topVisible[0].GetValue(KeyboardWindow.SuggestionHorizontalProperty)
                && topVisible.All(b => Canvas.GetLeft(b) + b.ActualWidth <= viewport.ActualWidth + 0.5),
                "Top placement renders horizontal Alternativ A suggestion buttons with vertical dividers inside the viewport");

            Check(ApplySide(WordSuggestionPlacement.Bottom).GetAwaiter().GetResult()
                && Rel(suggestionArea).Y >= Rel(keyGrid, 0, keyGrid.ActualHeight).Y - 2,
                "Bottom placement moves the horizontal word suggestion bar below the keyboard deck");

            Call(desktop, "OpenKeyboardSettings");
            var settingsWin = Field<KeyboardSettingsWindow>(desktop, "keyboardSettingsWin");
            try
            {
                settingsWin.Left = settingsWin.Top = -10000;
                Pump();
                var tabs = Descendants<TabControl>(settingsWin).Single();
                tabs.SelectedIndex = 1;
                Pump();
                var badgeText = Field<TextBlock>(settingsWin, "suggestionBadgeText");
                var applyButton = Descendants<Button>(settingsWin).Single(b => Equals(b.Content, "Verkställ"));
                Check(Equals(((TabItem)tabs.Items[1]).Header, "Ordförslag")
                    && badgeText.Text == "Nedanför · Horisontell rad"
                    && !applyButton.IsEnabled,
                    "Ordförslag tab displays the current placement summary badge and keeps Apply disabled initially");

                var topRadio = Descendants<RadioButton>(settingsWin).Single(r => AutomationProperties.GetName(r) == "Ovanför");
                topRadio.IsChecked = true;
                Pump();
                Check(badgeText.Text == "Ovanför · Horisontell rad" && applyButton.IsEnabled,
                    "selecting Ovanför updates the miniature preview badge and enables Apply");

                applyButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Pump();
                for (int i = 0; i < 80 && (settingsWin.IsSaving || !tabs.IsEnabled); i++) Pump(25);
                desktop.UpdateLayout();
                Check(storage.Load("settings.json", new Settings()).WordSuggestionPlacement == WordSuggestionPlacement.Top
                    && Rel(suggestionArea, 0, suggestionArea.ActualHeight).Y <= Rel(keyGrid).Y + 2,
                    "applying Ordförslag placement in KeyboardSettingsWindow persists Top placement and updates the live keyboard");
            }
            finally { if (settingsWin?.IsVisible == true) settingsWin.Close(); }
        }
        finally
        {
            desktop.Close();
            profile.Delete(true);
        }
    }

    static void CheckSwedishSymbolLegends()
    {
        // Exercise Swedish legends independently of the test computer's input language.
        foreach (var (label, shift, altGr) in new[] { ("2", "\"", "@"), ("¨", "^", "~"), ("5", "%", "€"), ("3", "#", "£") })
        {
            var key = KeyboardWindow.CreatePreviewKey(KeyboardLayout.Rows.SelectMany(row => row).Single(k => k.Label == label));
            key.SetValue(SoftKeyKeyDesign.TopLeftLegendProperty, shift);
            key.SetValue(SoftKeyKeyDesign.BottomRightLegendProperty, altGr);
            key.SetValue(SoftKeyKeyDesign.CornerLegendLayoutModeProperty, 4);
            void Layout(double width, int percent = 100, double maxHeight = 36)
            {
                var size = new Size(width, Math.Min(32, maxHeight));
                KeyboardWindow.SetKeyLegendSize(key, KeyboardLayout.LegendFontSize(maxHeight, width + 4), percent, maxKeyHeight: maxHeight);
                key.Measure(size);
                key.Arrange(new Rect(size));
                key.UpdateLayout();
            }
            Layout(40);
            var corner = (TextBlock)key.Template.FindName("BottomRightLegend", key);
            var main = (FrameworkElement)key.Template.FindName("KeyLegend", key);
            Rect Bounds(FrameworkElement element) => element.TransformToAncestor(key).TransformBounds(new Rect(element.RenderSize));
            double wideTop = Bounds(corner).Top;
            bool boosted = SoftKeyKeyDesign.HasBoostedCornerSize(altGr);
            Check(corner.Text == altGr && (!boosted || (corner.FontSize >= 13 && corner.FontWeight.ToOpenTypeWeight() >= 600))
                && Bounds(corner).Left > Bounds(main).Right, $"{altGr} is legible beside the regular key label");
            if (boosted)
            {
                Layout(40, percent: 75);
                double smallCorner = corner.FontSize;
                Layout(40, percent: 100);
                double defaultCorner = corner.FontSize;
                Layout(40, percent: 125);
                double largeCorner = corner.FontSize;
                Layout(40, percent: 100, maxHeight: 24);
                double shortCorner = corner.FontSize;
                Check(smallCorner < defaultCorner && defaultCorner <= largeCorner && shortCorner < defaultCorner,
                    $"{altGr} scales with the font percentage and compact key height ({smallCorner} < {defaultCorner} <= {largeCorner}, short {shortCorner})");
                Layout(40);
            }
            Layout(22);
            Check(Bounds(corner).Top < wideTop && new Rect(key.RenderSize).Contains(Bounds(corner))
                && Equals(key.Content, label), $"{altGr} moves up inside a narrow key without replacing its label");
            key.Content = altGr;
            key.SetValue(SoftKeyKeyDesign.TopLeftLegendProperty, label);
            key.SetValue(SoftKeyKeyDesign.BottomRightLegendProperty, null);
            key.SetValue(SoftKeyKeyDesign.CornerLegendLayoutModeProperty, 1);
            Layout(22);
            Check(corner.Visibility == Visibility.Collapsed && Equals(FindKeyContent(key).Content, altGr)
                && (altGr != "~" || key.FontFamily == SoftKeyKeyDesign.TildeFont),
                $"AltGr shows {altGr} as the primary symbol and clears its corner");
        }

        foreach (double dpi in new[] { 1.0, 1.25, 1.5 })
        {
            double atSize = SoftKeyKeyDesign.ResolveCornerLegendFontSize("@", 11.0, 100, false, 36, dpi);
            double tildeSize = SoftKeyKeyDesign.ResolveCornerLegendFontSize("~", 11.0, 100, false, 36, dpi);
            Check(atSize >= 13 && tildeSize >= 14
                && Math.Abs(atSize * dpi - Math.Round(atSize * dpi)) < 1e-6
                && Math.Abs(tildeSize * dpi - Math.Round(tildeSize * dpi)) < 1e-6,
                $"boosted @ and ~ corner font sizes snap cleanly to integer physical pixels at {dpi * 100:0}% DPI");
        }

        // Corner-aware safeInset preserves space for Shift and AltGr corners while keeping the full click area.
        var cornerKey = KeyboardWindow.CreatePreviewKey(KeyboardLayout.Rows.SelectMany(row => row).Single(k => k.Label == "2"));
        cornerKey.SetValue(SoftKeyKeyDesign.TopLeftLegendProperty, "\"");
        cornerKey.SetValue(SoftKeyKeyDesign.BottomRightLegendProperty, "@");
        cornerKey.SetValue(SoftKeyKeyDesign.CornerLegendLayoutModeProperty, 4);
        var plainKey = KeyboardWindow.CreatePreviewKey(KeyboardLayout.Rows.SelectMany(row => row).Single(k => k.Label == "a"));
        foreach (var k in new[] { cornerKey, plainKey })
        {
            k.Width = k.Height = 34;
            k.SetValue(KeyboardKeySurface.InsetProperty, new Size(4, 4));
            KeyboardWindow.SetKeyLegendSize(k, 13.0, 100, maxKeyHeight: 36);
        }
        var insetHost = new Window
        {
            WindowStyle = WindowStyle.None, ShowInTaskbar = false, ShowActivated = false,
            SizeToContent = SizeToContent.WidthAndHeight,
            Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { cornerKey, plainKey } }
        };
        try
        {
            ShowOffscreen(insetHost);
            insetHost.UpdateLayout();
            var cornerFace = (Border)cornerKey.Template.FindName("KeyFace", cornerKey);
            var plainFace = (Border)plainKey.Template.FindName("KeyFace", plainKey);
            Check(cornerFace.ActualWidth > plainFace.ActualWidth && cornerKey.InputHitTest(new Point(0.25, 0.25)) != null,
                $"visual inset preserves extra face room for corner legends without shrinking the key hit target (corner {cornerFace.ActualWidth:0.##}, plain {plainFace.ActualWidth:0.##})");
        }
        finally { insetHost.Close(); }

        // Primary letters larger than 13 px also snap to whole physical pixels during rendering without mutating FontSize.
        var pixelLetter = KeyboardWindow.CreatePreviewKey(KeyboardLayout.Rows.SelectMany(row => row).Single(k => k.Label == "a"));
        pixelLetter.FontSize = 17.37;
        pixelLetter.Measure(new Size(44, 36));
        pixelLetter.Arrange(new Rect(0, 0, 44, 36));
        pixelLetter.UpdateLayout();
        double letterDpi = VisualTreeHelper.GetDpi(pixelLetter).PixelsPerDip;
        double renderedPixels = TextElement.GetFontSize(FindKeyContent(pixelLetter)) * letterDpi;
        Check(Math.Abs(renderedPixels - Math.Round(renderedPixels)) < 1e-6 && Math.Abs(pixelLetter.FontSize - 17.37) < 1e-6,
            "primary legends above 13 px snap to whole physical pixels while keeping Button.FontSize intact");

        // 3-symbol ISO keys keep their Left-Bottom anchor when AltGr shows the third character.
        string TranslateNumberTwo(bool shift, bool altGr) => (shift, altGr) switch
        {
            (false, false) => "2",
            (true, false) => "\"",
            (false, true) => "@",
            _ => ""
        };
        string TranslateLetterE(bool shift, bool altGr) => (shift, altGr) switch
        {
            (false, false) => "e",
            (true, false) => "E",
            (false, true) => "€",
            _ => ""
        };
        var withAltGr = new SecondaryKeyLegendsSettings(true, true, true, false);
        var withoutAltGr = new SecondaryKeyLegendsSettings(true, false, true, false);
        int twoNormal = KeyboardWindow.ResolveCornerLegendLayout(false, false, withAltGr, "2", null, TranslateNumberTwo, out _, out _);
        int twoShift = KeyboardWindow.ResolveCornerLegendLayout(true, false, withAltGr, "\"", null, TranslateNumberTwo, out _, out _);
        int twoAltGr = KeyboardWindow.ResolveCornerLegendLayout(false, true, withAltGr, "@", "2", TranslateNumberTwo, out string tlAltGr, out string brAltGr);
        int twoAltGrDisabled = KeyboardWindow.ResolveCornerLegendLayout(false, true, withoutAltGr, "@", "2", TranslateNumberTwo, out _, out _);
        int letterEAltGr = KeyboardWindow.ResolveCornerLegendLayout(false, true, withAltGr, "€", "e", TranslateLetterE, out string eTl, out _);
        Check(twoNormal == 4 && twoShift == 4 && twoAltGr == 4 && tlAltGr == "2" && brAltGr == null
            && twoAltGrDisabled == 1 && letterEAltGr == 1 && eTl == "e",
            "3-symbol keys preserve their ISO corner anchor during AltGr while 2-symbol keys stay centered");
    }

    static void SecondaryKeyLegendsChecks()
    {
        CheckSwedishSymbolLegends();
        foreach (bool enabled in new[] { false, true })
            foreach (bool altGr in new[] { false, true })
                foreach (bool slate in new[] { false, true })
                    foreach (bool hc in new[] { false, true })
                    {
                        var sample = new SecondaryKeyLegendsSettings(enabled, altGr, slate, hc);
                        Check(SecondaryKeyLegendsSettings.Decode(sample.Encode()) == sample,
                            $"SecondaryKeyLegendsSettings encodes and decodes ({enabled},{altGr},{slate},{hc})");
                    }
        Check(SecondaryKeyLegendsSettings.Decode(null) == null
            && SecondaryKeyLegendsSettings.Decode(1) == null
            && SecondaryKeyLegendsSettings.Decode(0x200) == null,
            "SecondaryKeyLegendsSettings rejects missing presence bit and unknown flags");

        var customSettings = new Settings
        {
            SecondaryKeyLegendsEnabled = true,
            SecondaryAltGrLegendsEnabled = false,
            SecondaryAltGrSlateColor = false,
            SecondaryKeyLegendsHighContrast = true,
            ShareSecondaryKeyLegendsAtSignIn = false
        };
        var backupRestored = new Settings();
        KeyboardBackupSection.From(customSettings).ApplyTo(backupRestored);
        Check(SecondaryKeyLegendsSettings.From(backupRestored) == SecondaryKeyLegendsSettings.From(customSettings)
            && !backupRestored.ShareSecondaryKeyLegendsAtSignIn,
            "KeyboardBackupSection preserves all secondary key legend preferences");

        var profile = Directory.CreateTempSubdirectory("SoftKey-secondary-legends-");
        var storage = new JsonFileStorage(profile.FullName);
        storage.Save("settings.json", new Settings { AutoClick = false, AlwaysOnTop = false });
        var desktop = new KeyboardWindow(storage);
        desktop.EnablePreviewClose();
        try
        {
            ShowOffscreen(desktop);
            Field<DispatcherTimer>(desktop, "desktopTypingTimer").Stop();
            Field<DispatcherTimer>(desktop, "dwellTimer").Stop();

            var keyButtons = Field<Dictionary<KeyDef, Button>>(desktop, "btn");
            Button KeyByScan(ushort scan) => keyButtons.Single(pair => !pair.Key.Mod && pair.Key.Scan == scan).Value;
            var digitOne = KeyByScan(0x02); // '1' (Shift-only '!')
            var digitTwo = KeyByScan(0x03); // '2'
            var lessThanKey = KeyByScan(0x56); // '<' on Swedish/ISO, may lack AltGr on en-US runners
            var letterE = KeyByScan(0x12);  // 'e' (AltGr-only '€' / 'é' on sv-SE / en-GB)
            var plainLetter = KeyByScan(0x21); // 'f' has no Shift/AltGr corners across sv-SE, en-US, and en-GB
            // Exercise the real modifier layers without sending any input to Windows.
            var modifiers = Field<HashSet<KeyDef>>(desktop, "held");
            var shiftKey = keyButtons.Keys.First(k => k.Label == "Sft");
            var altGrKey = keyButtons.Keys.First(k => k.Label == "AltGr");
            var layout = Field<IntPtr>(desktop, "displayedKeyboardLayout");
            var normalLetter = plainLetter.Content;
            var normalInk = plainLetter.Foreground;
            var normalSize = plainLetter.RenderSize;
            void RefreshLayer()
            {
                Call(desktop, "ApplyKeyboardLabels", layout);
                desktop.UpdateLayout();
            }
            modifiers.Add(shiftKey);
            RefreshLayer();
            string shifted = Native.TranslateKey(layout, 0x21, false, true, false, Field<bool>(desktop, "capsLockOn"));
            Check((string.IsNullOrEmpty(shifted) || Equals(plainLetter.Content, shifted))
                && plainLetter.Foreground == normalInk && plainLetter.RenderSize == normalSize,
                "Shift updates the letter while preserving the key's size and ink");
            modifiers.Remove(shiftKey);
            modifiers.Add(altGrKey);
            RefreshLayer();
            Check(plainLetter.Foreground == SoftKeyKeyDesign.LetterAltGrValue
                && digitTwo.Foreground == SoftKeyKeyDesign.LetterAltGrValue,
                "AltGr refreshes the ink of letters and symbols");
            modifiers.Remove(altGrKey);
            RefreshLayer();
            Check(Equals(plainLetter.Content, normalLetter) && plainLetter.Foreground == normalInk
                && plainLetter.RenderSize == normalSize, "releasing AltGr restores the original letter, ink and size");
            string twoTl = (string)digitTwo.GetValue(SoftKeyKeyDesign.TopLeftLegendProperty);
            bool synthesizedIsoLessThan = !Equals(lessThanKey.Content, "<")
                || (int)lessThanKey.GetValue(SoftKeyKeyDesign.CornerLegendLayoutModeProperty) != 4;
            bool synthesizedDigitOne = (int)digitOne.GetValue(SoftKeyKeyDesign.CornerLegendLayoutModeProperty) != 1;
            bool synthesizedAltGrE = (int)letterE.GetValue(SoftKeyKeyDesign.CornerLegendLayoutModeProperty) != 3;
            if (synthesizedIsoLessThan)
            {
                lessThanKey.Content = "<";
                lessThanKey.SetValue(SoftKeyKeyDesign.TopLeftLegendProperty, ">");
                lessThanKey.SetValue(SoftKeyKeyDesign.BottomRightLegendProperty, "|");
                lessThanKey.SetValue(SoftKeyKeyDesign.CornerLegendOffsetLevelProperty, 1);
                lessThanKey.SetValue(SoftKeyKeyDesign.CornerLegendLayoutModeProperty, 4);
            }
            if (synthesizedDigitOne)
            {
                digitOne.SetValue(SoftKeyKeyDesign.TopLeftLegendProperty, "!");
                digitOne.SetValue(SoftKeyKeyDesign.BottomRightLegendProperty, null);
                digitOne.SetValue(SoftKeyKeyDesign.CornerLegendOffsetLevelProperty, 1);
                digitOne.SetValue(SoftKeyKeyDesign.CornerLegendLayoutModeProperty, 1);
            }
            if (synthesizedAltGrE)
            {
                letterE.SetValue(SoftKeyKeyDesign.TopLeftLegendProperty, null);
                letterE.SetValue(SoftKeyKeyDesign.BottomRightLegendProperty, "€");
                letterE.SetValue(SoftKeyKeyDesign.CornerLegendOffsetLevelProperty, 1);
                letterE.SetValue(SoftKeyKeyDesign.CornerLegendLayoutModeProperty, 3);
            }
            if (synthesizedIsoLessThan || synthesizedDigitOne || synthesizedAltGrE)
            {
                Call(desktop, "ScaleText", Field<Grid>(desktop, "keyboardKeyGrid"));
                desktop.UpdateLayout();
            }
            var lessThanContent = (DependencyObject)lessThanKey.Template.FindName("KeyLegendContent", lessThanKey);
            var lessThanLegend = (FrameworkElement)lessThanKey.Template.FindName("KeyLegend", lessThanKey);
            var digitOneLegend = (FrameworkElement)digitOne.Template.FindName("KeyLegend", digitOne);
            var letterELegend = (FrameworkElement)letterE.Template.FindName("KeyLegend", letterE);
            var plainLetterLegend = (FrameworkElement)plainLetter.Template.FindName("KeyLegend", plainLetter);
            var lessThanTopLeft = (TextBlock)lessThanKey.Template.FindName("TopLeftLegend", lessThanKey);
            var lessThanBottomRight = (TextBlock)lessThanKey.Template.FindName("BottomRightLegend", lessThanKey);
            var lessThanFace = (Border)lessThanKey.Template.FindName("KeyFace", lessThanKey);
            Point lessThanBrPos = lessThanBottomRight.TranslatePoint(new Point(lessThanBottomRight.ActualWidth, lessThanBottomRight.ActualHeight), lessThanFace);
            Point lessThanTlPos = lessThanTopLeft.TranslatePoint(new Point(0, 0), lessThanFace);
            Check(!string.IsNullOrEmpty(twoTl) && (int)digitTwo.GetValue(SoftKeyKeyDesign.CornerLegendOffsetLevelProperty) == 1
                && (int)lessThanKey.GetValue(SoftKeyKeyDesign.CornerLegendLayoutModeProperty) == 4
                && TextOptions.GetTextFormattingMode(lessThanContent) == TextFormattingMode.Ideal
                && TextOptions.GetTextRenderingMode(lessThanContent) == TextRenderingMode.Grayscale
                && TextOptions.GetTextFormattingMode(lessThanTopLeft) == TextFormattingMode.Display
                && TextOptions.GetTextRenderingMode(lessThanTopLeft) == TextRenderingMode.Grayscale
                && TextOptions.GetTextFormattingMode(lessThanBottomRight) == TextFormattingMode.Display
                && TextOptions.GetTextRenderingMode(lessThanBottomRight) == TextRenderingMode.Grayscale
                && lessThanTopLeft.FontWeight == FontWeights.Normal
                && lessThanLegend.HorizontalAlignment == HorizontalAlignment.Left
                && lessThanLegend.VerticalAlignment == VerticalAlignment.Bottom
                && digitOneLegend.HorizontalAlignment == HorizontalAlignment.Center
                && digitOneLegend.VerticalAlignment == VerticalAlignment.Bottom
                && digitOne.FontSize > lessThanKey.FontSize
                && letterELegend.HorizontalAlignment == HorizontalAlignment.Center
                && letterELegend.VerticalAlignment == VerticalAlignment.Center
                && letterELegend.RenderTransform == SoftKeyKeyDesign.AltGrOnlyPrimaryShift
                && Math.Abs(letterE.FontSize - plainLetter.FontSize) < 0.01
                && plainLetterLegend.HorizontalAlignment == HorizontalAlignment.Center
                && plainLetterLegend.VerticalAlignment == VerticalAlignment.Center
                && plainLetterLegend.RenderTransform != SoftKeyKeyDesign.AltGrOnlyPrimaryShift
                && lessThanTlPos.X >= 3 && lessThanTlPos.Y >= 1
                && lessThanBrPos.X <= lessThanFace.ActualWidth - 3 && lessThanBrPos.Y <= lessThanFace.ActualHeight - 1.5
                && (string)plainLetter.GetValue(SoftKeyKeyDesign.TopLeftLegendProperty) == null
                && (int)plainLetter.GetValue(SoftKeyKeyDesign.CornerLegendOffsetLevelProperty) == 0,
                "secondary legends adapt cleanly across plain, Shift-only, AltGr-only, and two-corner keys");
            if (synthesizedIsoLessThan || synthesizedDigitOne || synthesizedAltGrE)
            {
                desktop.ApplySecondaryKeyLegendsVisuals();
                desktop.UpdateLayout();
            }

            Call(desktop, "OpenKeyboardSettings");
            var settingsWin = Field<KeyboardSettingsWindow>(desktop, "keyboardSettingsWin");
            try
            {
                settingsWin.Left = settingsWin.Top = -10000;
                Pump();
                var tabs = Descendants<TabControl>(settingsWin).Single();
                tabs.SelectedIndex = 2;
                Pump();
                Check(Equals(((TabItem)tabs.Items[2]).Header, "Sekundära tecken"),
                    "tab index 2 is Sekundära tecken");

                SoftKeyCheckBox Toggle(string name) => Descendants<SoftKeyCheckBox>(settingsWin)
                    .Single(box => AutomationProperties.GetName(box) == name);
                RadioButton StyleCard(string name) => Descendants<RadioButton>(settingsWin)
                    .Single(card => AutomationProperties.GetName(card) == name);
                var mainToggle = Toggle("Visa sekundära tecken på tangenterna");
                var altGrToggle = Toggle("Visa även AltGr-tecken (@ £ $ { [)");
                var standardCard = StyleCard("Standard");
                var subtleCard = StyleCard("Diskret");
                var contrastCard = StyleCard("Tydlig");
                var badgeText = Field<TextBlock>(settingsWin, "secondaryBadgeText");
                var applyButton = Descendants<Button>(settingsWin).Single(b => Equals(b.Content, "Verkställ"));

                Check(mainToggle.IsChecked == true && altGrToggle.IsChecked == true
                    && standardCard.IsChecked == true && subtleCard.IsChecked == false && contrastCard.IsChecked == false
                    && standardCard.ActualHeight <= 64 && subtleCard.ActualHeight <= 64 && contrastCard.ActualHeight <= 64
                    && badgeText.Text == "Aktiv" && !applyButton.IsEnabled,
                    "Sekundära tecken tab opens with defaults active, compact style cards and Apply disabled");

                subtleCard.IsChecked = true;
                Pump();
                applyButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Pump();
                for (int i = 0; i < 80 && (settingsWin.IsSaving || !tabs.IsEnabled); i++) Pump(25);
                var savedSubtle = storage.Load("settings.json", new Settings());
                Check(!savedSubtle.SecondaryAltGrSlateColor && !savedSubtle.SecondaryKeyLegendsHighContrast
                    && digitTwo.GetValue(SoftKeyKeyDesign.BottomRightLegendBrushProperty) == SoftKeyKeyDesign.LetterCornerLegendMonoStandard,
                    "selecting Diskret applies monochrome stone color for AltGr corners");

                contrastCard.IsChecked = true;
                altGrToggle.IsChecked = false;
                Pump();
                Check(applyButton.IsEnabled
                    && Descendants<TextBlock>(standardCard).All(tb => tb.Text != "@" || tb.Visibility == Visibility.Collapsed),
                    "choosing Tydlig and turning off AltGr updates style cards and enables Apply");

                applyButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Pump();
                for (int i = 0; i < 80 && (settingsWin.IsSaving || !tabs.IsEnabled); i++) Pump(25);
                var saved = storage.Load("settings.json", new Settings());
                var digitTwoTopLeft = (TextBlock)digitTwo.Template.FindName("TopLeftLegend", digitTwo);
                Check(!saved.SecondaryAltGrLegendsEnabled && saved.SecondaryKeyLegendsHighContrast
                    && (string)digitTwo.GetValue(SoftKeyKeyDesign.BottomRightLegendProperty) == null
                    && (int)digitTwo.GetValue(SoftKeyKeyDesign.CornerLegendOffsetLevelProperty) == 2
                    && digitTwoTopLeft.FontWeight == FontWeights.SemiBold,
                    "applying Tydlig and disabled AltGr persists settings and updates live keycaps");

                mainToggle.IsChecked = false;
                Pump();
                Check(badgeText.Text == "Avstängd" && !altGrToggle.IsEnabled && !contrastCard.IsEnabled && applyButton.IsEnabled,
                    "turning off secondary key legends updates the preview badge and disables style cards and AltGr toggle");

                applyButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Pump();
                for (int i = 0; i < 80 && (settingsWin.IsSaving || !tabs.IsEnabled); i++) Pump(25);
                Check(!storage.Load("settings.json", new Settings()).SecondaryKeyLegendsEnabled
                    && (string)digitTwo.GetValue(SoftKeyKeyDesign.TopLeftLegendProperty) == null
                    && (int)digitTwo.GetValue(SoftKeyKeyDesign.CornerLegendOffsetLevelProperty) == 0,
                    "turning off secondary key legends clears all corner legends on the live keyboard");
            }
            finally { if (settingsWin?.IsVisible == true) settingsWin.Close(); }
        }
        finally
        {
            desktop.Close();
            profile.Delete(true);
        }
    }

    static void WordListScrollChecks()
    {
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        var previewDir = Environment.GetEnvironmentVariable("SOFTKEY_WORDLIST_PREVIEW_DIR");
        if (!string.IsNullOrWhiteSpace(previewDir)) Directory.CreateDirectory(previewDir);

        static IEnumerable<T> Visuals<T>(DependencyObject root) where T : DependencyObject
        {
            if (root == null) yield break;
            if (root is T match) yield return match;
            int count = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < count; i++)
                foreach (var child in Visuals<T>(VisualTreeHelper.GetChild(root, i)))
                    yield return child;
        }

        var ordinaryWords = Enumerable.Range(1, 30).Select(i => $"ord{i:00}-exempel").ToArray();
        var wordWin = new WordListWindow(() => ordinaryWords, _ => null, _ => null, (_, _) => null);
        try
        {
            ShowOffscreen(wordWin);
            Pump();
            var list = Field<ListBox>(wordWin, "wordList");
            var pager = Field<SoftKeyListPager>(wordWin, "listPager");
            var viewer = SoftKeyScrollDesign.FindScrollViewer(list);
            var vBar = Visuals<System.Windows.Controls.Primitives.ScrollBar>(list)
                .Single(bar => bar.Orientation == Orientation.Vertical);
            var upBtn = Field<Button>(pager, "scrollUp");
            var downBtn = Field<Button>(pager, "scrollDown");
            var range = Field<TextBlock>(pager, "rangeText");
            var topFade = Field<Border>(pager, "topFade");

            Check(vBar.Style == SoftKeyScrollDesign.ScrollBarStyle,
                "WordListWindow applies the custom Warm Stone & Slate ScrollBar style");
            Check(pager.Control.Visibility == Visibility.Visible && range.Text.StartsWith("Visar 1\u2013", StringComparison.Ordinal)
                && range.Text.EndsWith(" av 30", StringComparison.Ordinal),
                "WordListWindow shows the footer pager with initial visible range");
            Check(!upBtn.IsEnabled && upBtn.Opacity < 0.5 && downBtn.IsEnabled && Math.Abs(downBtn.Opacity - 1.0) < 0.01,
                "WordListWindow starts with Bläddra upp disabled and Bläddra ner enabled");
            if (!string.IsNullOrWhiteSpace(previewDir))
                Render(wordWin, Path.Combine(previewDir, "vanliga-ord-top.png"));

            downBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (SystemParameters.ClientAreaAnimation)
                Check(pager.IsAnimating, "clicking Bläddra ner starts a smooth animated scroll");
            Pump(320);
            Check(viewer.VerticalOffset > 0.5 && !pager.IsAnimating && upBtn.IsEnabled && Math.Abs(upBtn.Opacity - 1.0) < 0.01
                && !range.Text.StartsWith("Visar 1\u2013", StringComparison.Ordinal)
                && topFade.Visibility == Visibility.Visible,
                "clicking Bläddra ner smoothly scrolls the word list, updates range text, and reveals the top edge fade");
            double offsetAfterClick = viewer.VerticalOffset;
            viewer.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, -120)
            {
                RoutedEvent = UIElement.PreviewMouseWheelEvent
            });
            Pump(260);
            Check(viewer.VerticalOffset > offsetAfterClick + 0.5 && !pager.IsAnimating,
                "mouse wheel scrolls the word list smoothly");
            if (!string.IsNullOrWhiteSpace(previewDir))
                Render(wordWin, Path.Combine(previewDir, "vanliga-ord-scrolled.png"));

            Call(wordWin, "SetSearchOpen", true);
            Field<TextBox>(wordWin, "searchInput").Text = "ord01";
            Call(wordWin, "UpdateSearch");
            Pump(200);
            Check(pager.Control.Visibility == Visibility.Collapsed && topFade.Visibility == Visibility.Collapsed,
                "filtering down to one matching word hides both the footer pager and edge fade");

            Call(wordWin, "SetSearchOpen", false);
            Pump(200);
            Check(pager.Control.Visibility == Visibility.Visible,
                "clearing search restores the footer pager");

            var feedbackToast = Field<Border>(wordWin, "feedbackToast");
            Call(wordWin, "ShowFeedback", "Ordet har tagits bort.", false);
            Pump(200);
            Check(pager.Control.Visibility == Visibility.Visible && feedbackToast.Visibility == Visibility.Visible,
                "WordListWindow keeps the footer scroll buttons visible while displaying the floating delete toast");
            if (!string.IsNullOrWhiteSpace(previewDir))
                Render(wordWin, Path.Combine(previewDir, "vanliga-ord-delete-toast.png"));
            Call(wordWin, "ShowFeedback", null, false);
            Pump(200);
            Check(pager.Control.Visibility == Visibility.Visible && feedbackToast.Visibility == Visibility.Collapsed,
                "clearing word-list feedback fades out the toast while preserving the footer pager");
        }
        finally { wordWin.Close(); }

        var folder = Directory.CreateTempSubdirectory("SoftKey-wordlist-scroll-");
        try
        {
            var store = new SavedTextStore(new JsonFileStorage(folder.FullName));
            for (int i = 1; i <= 8; i++)
                store.Save(Guid.NewGuid(), $"Konto {i}", SavedTextKind.Email, Encoding.Unicode.GetBytes($"user{i}@example.invalid"));

            var tabbed = new TabbedWordListWindow(() => ordinaryWords, _ => null, _ => null, (_, _) => null,
                store, hasTarget: false, passwordTarget: false, _ => Task.FromResult<string>(null),
                specificSuggestionsEnabled: true, _ => true);
            try
            {
                ShowOffscreen(tabbed);
                Pump();
                var tabs = Field<TabControl>(tabbed, "tabs");
                tabs.SelectedIndex = 1;
                FinishTabTransition();
                Pump();

                var page = Field<SavedSuggestionsPage>(tabbed, "specific");
                var entries = Field<ListBox>(page, "entries");
                var entriesPager = Field<SoftKeyListPager>(page, "entriesPager");
                var entriesViewer = SoftKeyScrollDesign.FindScrollViewer(entries);
                var entriesBar = Visuals<System.Windows.Controls.Primitives.ScrollBar>(entries)
                    .Single(bar => bar.Orientation == Orientation.Vertical);
                var upBtn = Field<Button>(entriesPager, "scrollUp");
                var downBtn = Field<Button>(entriesPager, "scrollDown");
                var range = Field<TextBlock>(entriesPager, "rangeText");

                Check(entriesBar.Style == SoftKeyScrollDesign.ScrollBarStyle,
                    "Specifika förslag uses the custom SoftKey ScrollBar style");
                Check(entriesPager.Control.Visibility == Visibility.Visible && range.Text.StartsWith("Visar 1\u2013", StringComparison.Ordinal)
                    && range.Text.EndsWith(" av 8", StringComparison.Ordinal),
                    "Specifika förslag displays the footer pager for overflowing entries");
                if (!string.IsNullOrWhiteSpace(previewDir))
                    Render(tabbed, Path.Combine(previewDir, "specifika-forslag-top.png"));

                downBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Pump(320);
                Check(entriesViewer.VerticalOffset > 0.5 && !entriesPager.IsAnimating && upBtn.IsEnabled,
                    "clicking Bläddra ner smoothly advances the Specifika förslag list");
                if (!string.IsNullOrWhiteSpace(previewDir))
                    Render(tabbed, Path.Combine(previewDir, "specifika-forslag-scrolled.png"));

                Field<SoftKeyCheckBox>(page, "enableSuggestions").IsChecked = false;
                Pump(220);
                Check(entriesPager.Control.Visibility == Visibility.Collapsed,
                    "disabling specific suggestions collapses the Specifika förslag pager");
            }
            finally { tabbed.Close(); }
        }
        finally { folder.Delete(true); }
    }
}
