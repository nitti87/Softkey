using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security;
using System.Security.Principal;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;

sealed class EdgeLaunchGesture
{
    internal const int HoldMilliseconds = 2000;
    const int MaxSampleGapMilliseconds = 350;
    long? entered;
    long lastSample;
    bool triggered;

    public double? Observe(bool inTarget, long now)
    {
        if (!inTarget) { entered = null; triggered = false; }
        if (entered.HasValue && now - lastSample > MaxSampleGapMilliseconds) entered = null;
        lastSample = now;
        if (triggered || !inTarget) return null;
        entered ??= now;
        double progress = Math.Clamp((now - entered.Value) / (double)HoldMilliseconds, 0, 1);
        triggered = progress == 1;
        return progress;
    }
}

static class EdgeLaunch
{
    internal const string Argument = "--corner-launcher";
    const string RunPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    const string RunValue = "SoftKeyCornerLauncher";
    const string SettingsFile = "edge-launch.json";
    static string MutexName(string sid) => @"Local\SoftKey.CornerLauncher." + sid;
    static string PauseName(string sid) => @"Local\SoftKey.CornerPause." + sid;
    static string Command(string root) => $"\"{Path.Combine(root, "SoftKey.Startup.exe")}\" {Argument}";

    static EdgeLaunchSettings ReadSettings() =>
        SoftKeyStorage.Default.Load(SettingsFile, EdgeLaunchSettings.Default).Normalize();

    internal readonly record struct EdgeLaunchHealth(bool Enabled, bool Running, EdgeLaunchSettings Settings);

    internal static EdgeLaunchConfiguration ReadConfiguration() =>
        new(IsEnabled(AppContext.BaseDirectory), ReadSettings());

    internal static EdgeLaunchConfiguration ReadForBackup()
    {
        var storage = SoftKeyStorage.Default;
        var result = storage.ReadCurrent(SettingsFile, out EdgeLaunchSettings settings);
        if (result != JsonFileStorage.ReadResult.Valid)
        {
            var backup = storage.ReadCurrent(SettingsFile + ".bak", out settings);
            if (backup != JsonFileStorage.ReadResult.Valid)
            {
                if (result != JsonFileStorage.ReadResult.Missing || backup != JsonFileStorage.ReadResult.Missing)
                    throw new InvalidOperationException("Inställningarna för Kantstart kunde inte läsas.");
                settings = EdgeLaunchSettings.Default;
            }
        }
        return new(ReadEnabled(AppContext.BaseDirectory), settings.Normalize());
    }

    internal static EdgeLaunchHealth CheckHealth()
    {
        var root = AppContext.BaseDirectory;
        var settings = ReadSettings();
        if (!IsEnabled(root)) return new(false, false, settings);
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            using var probe = new SingleInstance(MutexName(identity.User.Value), waitMilliseconds: 0);
            return new(true, !probe.IsOwner, settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException or Win32Exception)
        {
            return new(true, false, settings);
        }
    }

    internal static bool ApplyConfiguration(EdgeLaunchConfiguration desired)
    {
        var previous = ReadConfiguration();
        var settings = desired.Settings.Normalize();
        bool changedSettings = settings != previous.Settings;
        if (changedSettings && !SoftKeyStorage.Default.Save(SettingsFile, settings)) return false;
        if (desired.Enabled == previous.Enabled || SetEnabled(desired.Enabled)) return true;
        if (changedSettings) SoftKeyStorage.Default.Save(SettingsFile, previous.Settings);
        return false;
    }

    static bool IsEnabled(string root)
    {
        try { return ReadEnabled(root); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException) { return false; }
    }

    static bool ReadEnabled(string root)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunPath);
        return string.Equals(key?.GetValue(RunValue) as string, Command(root), StringComparison.OrdinalIgnoreCase);
    }

    static bool SetEnabled(bool enable)
    {
        try
        {
            var root = AppContext.BaseDirectory;
            using var key = Registry.CurrentUser.CreateSubKey(RunPath);
            if (!enable) { key.DeleteValue(RunValue, false); return true; }
            var installation = new StartupInstallation(root, root);
            installation.Validate(false, true);
            key.SetValue(RunValue, Command(root), RegistryValueKind.String);
            if (EnsureRunning()) return true;
            key.DeleteValue(RunValue, false);
            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException or InvalidOperationException) { return false; }
    }

    internal static bool EnsureRunning() => EnsureRunning(CancellationToken.None);

    internal static bool EnsureRunning(CancellationToken cancel)
    {
        var root = AppContext.BaseDirectory;
        if (!IsEnabled(root) || cancel.IsCancellationRequested) return false;
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            string sid = identity.User.Value;
            string mutexName = MutexName(sid);
            bool IsLauncherRunning()
            {
                using var probe = new SingleInstance(mutexName, waitMilliseconds: 0);
                return !probe.IsOwner;
            }

            Process started = null;
            try
            {
                return EnsureRunningCore(IsLauncherRunning, () =>
                {
                    var installation = new StartupInstallation(root, root);
                    installation.Validate(false, true);
                    started = Process.Start(new ProcessStartInfo(installation.HelperExecutable)
                        { Arguments = Argument, UseShellExecute = true, WorkingDirectory = root, WindowStyle = ProcessWindowStyle.Hidden });
                    return started != null;
                }, cancel, hasExited: () =>
                {
                    try { return started?.HasExited == true; }
                    catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or NotSupportedException) { return false; }
                });
            }
            finally
            {
                started?.Dispose();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException
            or InvalidOperationException or Win32Exception) { return false; }
    }

    internal static bool EnsureRunningCore(
        Func<bool> isRunning,
        Func<bool> startProcess,
        CancellationToken cancel = default,
        int maxWaitMs = 3000,
        int pollMs = 50,
        Action<int> sleep = null,
        Func<bool> hasExited = null)
    {
        if (isRunning()) return true;
        if (cancel.IsCancellationRequested || !startProcess()) return false;
        var pause = sleep ?? Thread.Sleep;
        var wait = Stopwatch.StartNew();
        long simulatedElapsed = 0;
        while (!cancel.IsCancellationRequested)
        {
            if (isRunning()) return true;
            if (hasExited?.Invoke() == true) return isRunning();
            long elapsed = Math.Max(wait.ElapsedMilliseconds, simulatedElapsed);
            long remaining = maxWaitMs - elapsed;
            if (remaining <= 0) break;
            int step = (int)Math.Min(Math.Max(1, pollMs), remaining);
            pause(step);
            simulatedElapsed += step;
        }
        return isRunning();
    }

    // Hold this signal until file replacement has finished. The signed worker exits cooperatively.
    internal static EventWaitHandle PauseForUpdate(string sid)
    {
        var signal = new EventWaitHandle(false, EventResetMode.ManualReset, PauseName(sid));
        try
        {
            signal.Set();
            using var check = new SingleInstance(MutexName(sid), waitMilliseconds: 5000);
            if (!check.IsOwner) throw new IOException("SoftKeys kantstart kunde inte pausas.");
            return signal;
        }
        catch { signal.Dispose(); throw; }
    }

    const string FlyoutKeyboardGlyph = "M 3.5,5.5 H 16.5 Q 18,5.5 18,7 V 13 Q 18,14.5 16.5,14.5 H 3.5 Q 2,14.5 2,13 V 7 Q 2,5.5 3.5,5.5 Z M 4.8,8.2 H 6.2 M 7.8,8.2 H 9.2 M 10.8,8.2 H 12.2 M 13.8,8.2 H 15.2 M 4.8,10.3 H 6.2 M 7.8,10.3 H 9.2 M 10.8,10.3 H 12.2 M 13.8,10.3 H 15.2 M 6.2,12.4 H 13.8";

    internal sealed class FlyoutVisuals
    {
        public Border OuterFrame;
        public Border InnerCard;
        public Border IconTile;
        public System.Windows.Shapes.Path IconGlyph;
        public StackPanel HeaderPanel;
        public TextBlock Title;
        public TextBlock Subtitle;
        public ProgressBar Progress;
    }

    internal static Border CreateFlyoutCard(out ProgressBar progress) =>
        CreateFlyoutCard(out progress, out _);

    internal static Border CreateFlyoutCard(out ProgressBar progress, out FlyoutVisuals visuals)
    {
        var icon = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse(FlyoutKeyboardGlyph),
            Stroke = SoftKeyPopupDesign.Accent,
            StrokeThickness = 1.5,
            Width = 20, Height = 20, Stretch = Stretch.Uniform,
            StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        var iconTile = new Border
        {
            Width = 34, Height = 34, CornerRadius = new CornerRadius(8),
            Background = SoftKeyPopupDesign.ActionSurface,
            Margin = new Thickness(0, 0, 10, 0),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
            Child = icon
        };

        var title = new TextBlock
        {
            Text = "Starta SoftKey",
            FontSize = 13.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.PrimaryText,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        var subtitle = new TextBlock
        {
            Text = "Håll kvar pekaren ett ögonblick…",
            FontSize = 11.5,
            Foreground = SoftKeyPopupDesign.SecondaryText,
            Margin = new Thickness(0, 1.5, 0, 0),
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        var textStack = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children = { title, subtitle }
        };

        var header = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { iconTile, textStack }
        };

        progress = new ProgressBar
        {
            Minimum = 0, Maximum = 1, Height = 6,
            Foreground = SoftKeyPopupDesign.Accent,
            Background = SoftKeyPopupDesign.ActionSurface,
            Template = SoftKeyPopupDesign.ProgressTemplate,
            BorderThickness = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Bottom
        };

        var bodyGrid = new Grid();
        bodyGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        bodyGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(header, 0);
        Grid.SetRow(progress, 1);
        bodyGrid.Children.Add(header);
        bodyGrid.Children.Add(progress);

        var innerCard = new Border
        {
            Background = SoftKeyPopupDesign.CardSurface,
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(10, 8, 10, 8),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Child = bodyGrid
        };

        // Ingen yttre skuggmarginal så att startbrickan får exakt samma mått som den valda aktiveringsytan.
        var outerFrame = new Border
        {
            Background = SoftKeyPopupDesign.DialogSurface,
            BorderBrush = SoftKeyPopupDesign.ActionBorder,
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(3.5),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            SnapsToDevicePixels = true,
            Child = innerCard
        };

        visuals = new FlyoutVisuals
        {
            OuterFrame = outerFrame,
            InnerCard = innerCard,
            IconTile = iconTile,
            IconGlyph = icon,
            HeaderPanel = header,
            Title = title,
            Subtitle = subtitle,
            Progress = progress
        };
        AdaptFlyoutToBounds(visuals, 260, 84);
        return outerFrame;
    }

    internal static void AdaptFlyoutToBounds(FlyoutVisuals v, double widthDip, double heightDip)
    {
        bool tiny = widthDip < 64 || heightDip < 44;
        bool compact = widthDip < 165 || heightDip < 68;
        bool wide = widthDip >= 230 && heightDip >= 76;

        v.OuterFrame.Padding = tiny ? new Thickness(1.5) : new Thickness(3);
        v.OuterFrame.CornerRadius = new CornerRadius(tiny ? 5 : 8);
        v.InnerCard.CornerRadius = new CornerRadius(tiny ? 3.5 : 6.5);
        v.InnerCard.Padding = tiny ? new Thickness(3, 2, 3, 3)
            : compact ? new Thickness(6, 5, 6, 6)
            : new Thickness(11, 8, 12, 9);

        v.Progress.Height = heightDip < 28 ? Math.Max(3, heightDip * 0.22) : tiny ? 4 : 6;
        v.Progress.Margin = new Thickness(0, tiny ? 2 : compact ? 4 : 7, 0, 0);

        if (heightDip < 24 || widthDip < 24)
        {
            v.HeaderPanel.Visibility = Visibility.Collapsed;
            return;
        }

        v.HeaderPanel.Visibility = Visibility.Visible;
        if (tiny)
        {
            v.HeaderPanel.Orientation = Orientation.Vertical;
            double tile = Math.Clamp(Math.Min(widthDip - 10, heightDip - 12), 14, 26);
            v.IconTile.Width = v.IconTile.Height = tile;
            v.IconTile.CornerRadius = new CornerRadius(Math.Max(4, tile * 0.24));
            v.IconTile.Margin = new Thickness(0);
            v.IconGlyph.Width = v.IconGlyph.Height = Math.Max(10, tile * 0.6);
            v.Title.Parent?.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed);
        }
        else if (compact)
        {
            bool vertical = widthDip < 135 && heightDip >= 72;
            v.HeaderPanel.Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal;
            v.IconTile.Width = v.IconTile.Height = 28;
            v.IconTile.CornerRadius = new CornerRadius(6.5);
            v.IconTile.Margin = vertical ? new Thickness(0, 0, 0, 4) : new Thickness(0, 0, 8, 0);
            v.IconGlyph.Width = v.IconGlyph.Height = 16;
            if (v.Title.Parent is UIElement textContainer)
                textContainer.Visibility = widthDip >= 88 || vertical ? Visibility.Visible : Visibility.Collapsed;
            v.Title.Text = widthDip < 125 ? "SoftKey" : "Starta SoftKey";
            v.Title.FontSize = 12;
            v.Title.HorizontalAlignment = vertical ? HorizontalAlignment.Center : HorizontalAlignment.Left;
            v.Subtitle.Visibility = Visibility.Collapsed;
        }
        else
        {
            v.HeaderPanel.Orientation = Orientation.Horizontal;
            v.IconTile.Width = v.IconTile.Height = 34;
            v.IconTile.CornerRadius = new CornerRadius(8);
            v.IconTile.Margin = new Thickness(0, 0, 10, 0);
            v.IconGlyph.Width = v.IconGlyph.Height = 20;
            if (v.Title.Parent is UIElement textContainer) textContainer.Visibility = Visibility.Visible;
            v.Title.Text = "Starta SoftKey";
            v.Title.FontSize = 13.5;
            v.Title.HorizontalAlignment = HorizontalAlignment.Left;
            v.Subtitle.Visibility = wide ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    internal static bool PositionFlyoutToZone(Window panel, FlyoutVisuals visuals, Native.RECT zone)
    {
        int zoneWidth = Math.Max(1, zone.Right - zone.Left);
        int zoneHeight = Math.Max(1, zone.Bottom - zone.Top);
        var handle = new WindowInteropHelper(panel).EnsureHandle();
        var dpi = VisualTreeHelper.GetDpi(panel);
        double widthDip = zoneWidth / dpi.DpiScaleX;
        double heightDip = zoneHeight / dpi.DpiScaleY;
        AdaptFlyoutToBounds(visuals, widthDip, heightDip);
        panel.Width = widthDip;
        panel.Height = heightDip;
        panel.UpdateLayout();
        return Native.ResizeWithoutActivation(handle, zone.Left, zone.Top, zoneWidth, zoneHeight);
    }

    internal static void UpdateFlyoutProgress(ProgressBar progress, double value, bool restart = false)
    {
        if (!SystemParameters.ClientAreaAnimation)
        {
            if (progress.HasAnimatedProperties) progress.BeginAnimation(RangeBase.ValueProperty, null);
            progress.Value = value;
            return;
        }
        if (restart || !progress.HasAnimatedProperties)
        {
            progress.BeginAnimation(RangeBase.ValueProperty, new DoubleAnimation(value, 1,
                TimeSpan.FromMilliseconds((1 - value) * EdgeLaunchGesture.HoldMilliseconds)));
        }
    }

    internal static int Run()
    {
        var root = AppContext.BaseDirectory;
        string installLock = Path.Combine(root, ".install.lock");
        if (!IsEnabled(root) || DesktopContext.IsSecure) return 0;
        using var identity = WindowsIdentity.GetCurrent();
        string sid = identity.User.Value;
        using var paused = new EventWaitHandle(false, EventResetMode.ManualReset, PauseName(sid));
        using var instance = new SingleInstance(MutexName(sid), waitMilliseconds: 1000);
        if (!instance.IsOwner || paused.WaitOne(0) || File.Exists(installLock)) return 0;
        var installation = new StartupInstallation(root, root);
        installation.Validate(false, true);

        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var gesture = new EdgeLaunchGesture();
        EdgeLaunchSettings settings = null;
        Native.RECT lastArea = default;
        Native.RECT? positionedZone = null;
        long lastInstallCheck = long.MinValue / 2;
        var activeInterval = TimeSpan.FromMilliseconds(100);
        var idleInterval = TimeSpan.FromMilliseconds(500);
        var panel = new Window
        {
            Title = "Starta SoftKey", Topmost = true, ShowActivated = false, ShowInTaskbar = false,
            Content = CreateFlyoutCard(out var progress, out var visuals)
        };
        SoftKeyPopupDesign.ConfigureWindow(panel);
        panel.SizeToContent = SizeToContent.Manual;
        panel.WindowStartupLocation = WindowStartupLocation.Manual;
        panel.SourceInitialized += (_, _) => Native.NoActivate(new WindowInteropHelper(panel).Handle);
        var timer = new DispatcherTimer { Interval = activeInterval };
        void HideFlyout()
        {
            if (!panel.IsVisible) return;
            panel.Hide();
            progress.BeginAnimation(RangeBase.ValueProperty, null);
            progress.Value = 0;
        }
        SoftKeyResilience.Attach(app, "edge-launch", () =>
        {
            gesture.Observe(false, Environment.TickCount64);
            HideFlyout();
        });
        timer.Tick += (_, _) =>
        {
            if (paused.WaitOne(0)) { app.Shutdown(); return; }
            long now = Environment.TickCount64;
            if (now - lastInstallCheck >= 2000)
            {
                lastInstallCheck = now;
                if (File.Exists(installLock) || !IsEnabled(root)) { app.Shutdown(); return; }
            }
            bool softKeyRunning = DesktopStartupReady.IsSet(sid);
            bool unlocked = !softKeyRunning && StartupLauncher.IsUnlockedDesktop();
            var desiredInterval = softKeyRunning || !unlocked ? idleInterval : activeInterval;
            if (timer.Interval != desiredInterval) timer.Interval = desiredInterval;
            if (softKeyRunning || !unlocked || Native.LeftMouseButtonDown ||
                !Native.GetCursorPos(out var point) ||
                !WindowPositioning.TryPrimaryWorkArea(out var area))
            {
                settings = null;
                gesture.Observe(false, now);
                HideFlyout();
                return;
            }
            settings ??= ReadSettings();
            if (!lastArea.Equals(area))
            {
                lastArea = area;
                gesture.Observe(false, now);
                HideFlyout();
            }
            var zone = settings.Target(area);
            if (positionedZone is not { } previousZone || !previousZone.Equals(zone))
            {
                HideFlyout();
                if (!PositionFlyoutToZone(panel, visuals, zone))
                {
                    gesture.Observe(false, now);
                    return;
                }
                positionedZone = zone;
            }
            double? value = gesture.Observe(EdgeLaunchSettings.Contains(zone, point), Environment.TickCount64);
            if (value is null) { HideFlyout(); return; }
            if (value == 1)
            {
                HideFlyout();
                if (File.Exists(installLock) || !IsEnabled(root)) { app.Shutdown(); return; }
                try { StartupLauncher.LaunchFromCorner(installation, sid); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or Win32Exception)
                { LogonDiagnostics.Record("corner-launch-failed"); }
                return;
            }
            bool shownNow = !panel.IsVisible;
            UpdateFlyoutProgress(progress, value.Value, restart: shownNow || value == 0);
            if (shownNow) panel.Show();
        };
        timer.Start();
        try { return app.Run(); }
        finally { timer.Stop(); }
    }
}
