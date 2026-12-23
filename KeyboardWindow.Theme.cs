using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

partial class KeyboardWindow
{
    ThemeWindow themeWindow;
    internal static readonly System.Windows.Media.Geometry ThemeIcon = FrozenGeometry(
        "M8,1.4 A6.6,6.6 0 1 0 8,14.6 Q10.6,14.6 9.5,12.3 Q8.7,10.4 11.1,10.4 H12.1 Q15,10.4 14.5,7 A6.6,6.6 0 0 0 8,1.4 Z " +
        "M4,8 H4.3 M5.3,5.1 H5.6 M8.3,4.2 H8.6 M11.4,6 H11.7");

    void OpenTheme()
    {
        if (secureMode || safeDesktop || desktopSessionSuspended || mainWindowActionsLocked
            || !CancelMouseAction() || !ReleaseHeldModifiers()) return;
        IntPtr previous = Native.ForegroundWindow;
        if (useInstalledLayout && cfg.Appearance.FollowWindows)
        {
            var resolved = ThemeChoice.From(cfg).Resolve();
            SignInThemeSettings.SyncLiveStateIfFollowing(resolved.Dark, resolved.Options.Accent);
        }
        themeWindow = new ThemeWindow(cfg, SaveThemeAsync,
            useInstalledLayout ? SignInThemeSettings.ReadInstalled : null,
            useInstalledLayout ? SignInThemeSettings.ReadLiveDark : null,
            useInstalledLayout ? SignInThemeSettings.ReadLiveAccent : null) { Owner = this };
        themeWindow.Closed += (_, _) =>
        {
            themeWindow = null;
            SetMainWindowActionsAvailable(true);
            SuppressCurrentDwell();
            if (!desktopSessionSuspended && !desktopSessionClosing)
                Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => Native.RestoreForegroundWindow(previous)));
        };
        SetMainWindowActionsAvailable(false);
        try { themeWindow.Show(); }
        catch
        {
            themeWindow = null;
            SetMainWindowActionsAvailable(true);
            throw;
        }
    }

    // DWM expects COLORREF (BGR). Keep the original frame for light mode and safe desktop.
    internal int FrameBorderColor => SoftKeyTheme.Dark && !safeDesktop
        ? 0x00887262 : 0x00A4B0B5;

    void OnThemeChanged()
    {
        if (safeDesktop || Dispatcher.HasShutdownStarted) return;
        Native.ApplyRoundedWindowFrame(new System.Windows.Interop.WindowInteropHelper(this).Handle, FrameBorderColor);
        if (secureMode)
        {
            if (IsLoaded)
            {
                foreach (var key in btn.Keys) UpdateKeyVisual(key);
                RefreshSignInThemeVisuals();
            }
            return;
        }
        UpdateEmojiKeyIcon(force: true);
        RefreshDesktopFrameTheme();
        if (!IsLoaded) return;
        foreach (var key in btn.Keys) UpdateKeyVisual(key);
        if (phoneNumberKey != null) RefreshButtonVisual(phoneNumberKey, phoneNumberKey.IsMouseOver, phoneNumberKey.IsPressed);
        RefreshEmojiKeyVisual();
    }

    bool windowsThemeRefreshQueued;
    void QueueWindowsThemeRefresh()
    {
        if (windowsThemeRefreshQueued || Dispatcher.HasShutdownStarted ||
            (!cfg.Appearance.FollowWindows && themeWindow == null)) return;
        windowsThemeRefreshQueued = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
        {
            windowsThemeRefreshQueued = false;
            if (!IsLoaded || themeWindow?.Saving == true) return;
            if (cfg.Appearance.FollowWindows)
            {
                SoftKeyTheme.Apply(ThemeChoice.From(cfg));
                if (useInstalledLayout)
                    SignInThemeSettings.SyncLiveStateIfFollowing(SoftKeyTheme.Dark, SoftKeyTheme.Current.Options.Accent);
            }
            themeWindow?.RefreshWindowsPreview();
        }));
    }

    async Task<bool> SaveThemeAsync(ThemeChoice choice)
    {
        if (desktopSessionSuspended || desktopSessionClosing || settingsReadOnly) return false;
        if (choice != ThemeChoice.From(cfg))
        {
            // Repairing a missing sign-in snapshot must not rewrite the desktop profile.
            CaptureWindowPositions();
            var snapshot = cfg.Clone();
            choice.CopyTo(snapshot);
            if (!WriteSettings(snapshot, System.Threading.Interlocked.Increment(ref settingsSaveVersion))) return false;
            choice.CopyTo(cfg);
        }
        if (useInstalledLayout)
        {
            try { await StartupClient.ApplyThemeAsync(choice.ToSignIn()); }
            catch (InvalidOperationException ex)
            {
                throw new InvalidOperationException($"Sparat för skrivbordet. {ex.Message}", ex);
            }
            catch (Exception ex) when (ex is OperationCanceledException or System.IO.IOException
                or UnauthorizedAccessException or System.ComponentModel.Win32Exception or System.Text.Json.JsonException)
            {
                throw new InvalidOperationException("Sparat för skrivbordet. Temat vid Windows-inloggning kunde inte uppdateras.", ex);
            }
        }
        return true;
    }
}
