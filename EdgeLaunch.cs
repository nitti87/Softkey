using System;
using System.Diagnostics;
using System.IO;
using System.Security;
using System.Security.Principal;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;

sealed class EdgeLaunchGesture
{
    const int HoldMilliseconds = 2000;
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

    internal static EdgeLaunchConfiguration ReadConfiguration() =>
        new(IsEnabled(AppContext.BaseDirectory), ReadSettings());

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
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunPath);
            return string.Equals(key?.GetValue(RunValue) as string, Command(root), StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException) { return false; }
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

    internal static bool EnsureRunning()
    {
        var root = AppContext.BaseDirectory;
        if (!IsEnabled(root)) return false;
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            using var check = new SingleInstance(MutexName(identity.User.Value));
            if (!check.IsOwner) return true;
            var installation = new StartupInstallation(root, root);
            installation.Validate(false, true);
            using var process = Process.Start(new ProcessStartInfo(installation.HelperExecutable)
                { Arguments = Argument, UseShellExecute = true, WorkingDirectory = root, WindowStyle = ProcessWindowStyle.Hidden });
            return process != null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException
            or InvalidOperationException or System.ComponentModel.Win32Exception) { return false; }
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
        var title = new TextBlock
        {
            Text = "Starta SoftKey", FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.PrimaryText
        };
        var progress = new ProgressBar { Minimum = 0, Maximum = 1, Height = 5,
            Foreground = SoftKeyPopupDesign.Accent, Background = SoftKeyPopupDesign.ActionSurface,
            Template = SoftKeyPopupDesign.ProgressTemplate, Margin = new Thickness(0, 7, 0, 0) };
        var panel = new Window
        {
            Title = "Starta SoftKey", Topmost = true, ShowActivated = false, ShowInTaskbar = false,
            Content = SoftKeySettingsDesign.Card(new StackPanel { Children = { title, progress } })
        };
        SoftKeyPopupDesign.ConfigureWindow(panel);
        panel.WindowStartupLocation = WindowStartupLocation.Manual;
        panel.SourceInitialized += (_, _) => Native.NoActivate(new WindowInteropHelper(panel).Handle);
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        timer.Tick += (_, _) =>
        {
            if (paused.WaitOne(0) || File.Exists(installLock) || !IsEnabled(root)) { app.Shutdown(); return; }
            long now = Environment.TickCount64;
            if (DesktopStartupReady.IsSet(sid) || !StartupLauncher.IsUnlockedDesktop() || Native.LeftMouseButtonDown ||
                !Native.GetCursorPos(out var point) ||
                !WindowPositioning.TryPrimaryWorkArea(out var area))
            {
                settings = null;
                gesture.Observe(false, now);
                if (panel.IsVisible) panel.Hide();
                return;
            }
            settings ??= ReadSettings();
            if (!lastArea.Equals(area))
            {
                lastArea = area;
                gesture.Observe(false, now);
                if (panel.IsVisible) panel.Hide();
            }
            double? value = gesture.Observe(EdgeLaunchSettings.Contains(settings.Target(area), point), now);
            if (value is null) { if (panel.IsVisible) panel.Hide(); return; }
            progress.Value = value.Value;
            if (value == 1)
            {
                panel.Hide();
                try { StartupLauncher.LaunchFromCorner(installation, sid); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
                { LogonDiagnostics.Record("corner-launch-failed"); }
                return;
            }
            if (panel.IsVisible) return;
            panel.Show();
            var handle = new WindowInteropHelper(panel).Handle;
            if (Native.GetWindowRect(handle, out var bounds))
            {
                var position = settings.Align(area, Math.Min(area.Right - area.Left, bounds.Right - bounds.Left),
                    Math.Min(area.Bottom - area.Top, bounds.Bottom - bounds.Top));
                Native.MoveWithoutActivation(handle, position.Left, position.Top);
            }
        };
        timer.Start();
        try { return app.Run(); }
        finally { timer.Stop(); }
    }
}
