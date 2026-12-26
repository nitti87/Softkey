using System;
using System.Threading.Tasks;
using System.Windows.Threading;

partial class KeyboardWindow
{
    KeyboardSettingsWindow keyboardSettingsWin;
    readonly bool useInstalledLayout;
    bool IsKeyboardLayoutSaving => keyboardSettingsWin?.IsSaving == true || themeWindow?.Saving == true;

    void OpenKeyboardSettings()
    {
        if (secureMode || desktopSessionSuspended || mainWindowActionsLocked || !CancelMouseAction() || !ReleaseHeldModifiers()) return;
        IntPtr previousForeground = Native.ForegroundWindow;
        keyboardSettingsWin = new KeyboardSettingsWindow(cfg, useInstalledLayout, SaveKeyboardSettingsAsync) { Owner = this };
        keyboardSettingsWin.Closed += (_, _) =>
        {
            keyboardSettingsWin = null;
            SetMainWindowActionsAvailable(true);
            SuppressCurrentDwell();
            if (!desktopSessionSuspended)
                Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => Native.RestoreForegroundWindow(previousForeground)));
        };
        SetMainWindowActionsAvailable(false);
        try { keyboardSettingsWin.Show(); }
        catch
        {
            keyboardSettingsWin = null;
            SetMainWindowActionsAvailable(true);
            throw;
        }
    }

    Task<bool> SaveKeyboardLayoutAsync(KeyboardLayoutSettings layout, bool applyToSignIn, bool menuAbove,
        WordSuggestionPlacement suggestionPlacement) =>
        SaveKeyboardSettingsAsync(layout, applyToSignIn, menuAbove, suggestionPlacement,
            SecondaryKeyLegendsSettings.From(cfg), useInstalledLayout && cfg.ShareSecondaryKeyLegendsAtSignIn);

    async Task<bool> SaveKeyboardSettingsAsync(KeyboardLayoutSettings layout, bool applyToSignIn, bool menuAbove,
        WordSuggestionPlacement suggestionPlacement, SecondaryKeyLegendsSettings secondaryLegends,
        bool shareSecondaryAtSignIn)
    {
        if (secureMode || desktopSessionSuspended || !layout.IsValid || !Enum.IsDefined(suggestionPlacement)) return false;
        if ((applyToSignIn || shareSecondaryAtSignIn) && !useInstalledLayout) return false;
        var previousSecondary = SecondaryKeyLegendsSettings.From(cfg);
        bool wasSharingSecondary = cfg.ShareSecondaryKeyLegendsAtSignIn;
        if (!SaveDesktopKeyboardLayout(layout, applyToSignIn, menuAbove, suggestionPlacement,
                secondaryLegends, shareSecondaryAtSignIn))
            return false;
        KeyboardLayoutSettings? signInLayout = applyToSignIn ? layout : null;
        KeyboardAreaSize? signInArea = applyToSignIn ? CurrentKeyboardArea() : null;
        SecondaryKeyLegendsSettings? signInSecondary = shareSecondaryAtSignIn
            && (secondaryLegends != previousSecondary || !wasSharingSecondary || SecondaryKeyLegendsSettings.ReadInstalled() != secondaryLegends)
            ? secondaryLegends : null;
        if (signInLayout != null || signInSecondary != null)
        {
            UpdateLayout();
            try { await StartupClient.ApplyKeyboardPreferencesAsync(signInLayout, signInArea, signInSecondary, ThemeChoice.From(cfg).ToSignIn()); }
            catch (InvalidOperationException ex)
            {
                throw new InvalidOperationException($"Inställningarna sparades för skrivbordet. {ex.Message}", ex);
            }
            catch (Exception ex) when (ex is OperationCanceledException or System.IO.IOException
                or UnauthorizedAccessException or System.ComponentModel.Win32Exception or System.Text.Json.JsonException)
            {
                throw new InvalidOperationException("Inställningarna sparades för skrivbordet. Windows-inloggningen kunde inte bekräftas. Försök igen.", ex);
            }
        }
        return true;
    }

    bool SaveDesktopKeyboardLayout(KeyboardLayoutSettings layout, bool shareLayout, bool menuAbove,
        WordSuggestionPlacement suggestionPlacement, SecondaryKeyLegendsSettings secondaryLegends,
        bool shareSecondaryAtSignIn)
    {
        var previous = KeyboardLayoutSettings.From(cfg);
        bool wasPersonal = cfg.HasPersonalKeyboardLayout;
        bool wasSharing = cfg.ShareKeyboardLayoutAtSignIn;
        bool wasAbove = cfg.MenuAboveDragKey;
        var previousSuggestions = cfg.WordSuggestionPlacement;
        var previousSecondary = SecondaryKeyLegendsSettings.From(cfg);
        bool wasSharingSecondary = cfg.ShareSecondaryKeyLegendsAtSignIn;
        bool effectiveShareSecondary = useInstalledLayout ? shareSecondaryAtSignIn : wasSharingSecondary;
        bool titleHidden = KeyboardHeaderHidden;
        if (!TrySetDesktopHeader(titleHidden, menuAbove))
            throw new InvalidOperationException("Kunde inte ändra menyplaceringen. Försök igen.");
        if (wasPersonal && previous == layout && wasSharing == shareLayout && wasAbove == menuAbove
            && previousSuggestions == suggestionPlacement && previousSecondary == secondaryLegends
            && wasSharingSecondary == effectiveShareSecondary)
            return true;

        layout.ApplyTo(cfg);
        cfg.HasPersonalKeyboardLayout = true;
        cfg.ShareKeyboardLayoutAtSignIn = shareLayout;
        cfg.WordSuggestionPlacement = suggestionPlacement;
        secondaryLegends.ApplyTo(cfg);
        cfg.ShareSecondaryKeyLegendsAtSignIn = effectiveShareSecondary;
        if (previousSuggestions != suggestionPlacement)
        {
            ApplyWordSuggestionPlacement(resizeWindow: true);
            UpdateLayout();
            RememberKeyboardSize();
        }
        bool saved = false;
        try { saved = SaveSettings(); }
        finally
        {
            previous.ApplyTo(cfg);
            cfg.HasPersonalKeyboardLayout = saved || wasPersonal;
            if (!saved)
            {
                cfg.ShareKeyboardLayoutAtSignIn = wasSharing;
                cfg.WordSuggestionPlacement = previousSuggestions;
                previousSecondary.ApplyTo(cfg);
                cfg.ShareSecondaryKeyLegendsAtSignIn = wasSharingSecondary;
                if (previousSuggestions != suggestionPlacement)
                {
                    ApplyWordSuggestionPlacement(resizeWindow: true);
                    UpdateLayout();
                    RememberKeyboardSize();
                }
                TrySetDesktopHeader(titleHidden, wasAbove);
            }
        }
        if (saved)
        {
            ChangeKeyboardLayout(layout);
            if (previousSecondary != secondaryLegends)
                ApplySecondaryKeyLegendsVisuals();
        }
        return saved;
    }

    internal void RefreshSignInSettings()
    {
        var layout = KeyboardLayoutSettings.ReadInstalled() ?? KeyboardLayoutSettings.Default;
        bool layoutChanged = layout != KeyboardLayoutSettings.From(cfg);
        ChangeKeyboardLayout(layout);
        var secondary = SecondaryKeyLegendsSettings.ReadInstalled() ?? SecondaryKeyLegendsSettings.Default;
        if (secondary != SecondaryKeyLegendsSettings.From(cfg))
        {
            secondary.ApplyTo(cfg);
            ApplySecondaryKeyLegendsVisuals();
        }
        var area = KeyboardAreaSize.ReadInstalled();
        bool small = SignInDragKeySettings.ReadSmallSize();
        if (!adaptiveSignIn)
        {
            ApplySignInDragKeySize(small, area);
            ApplySignInKeyboardArea(area);
        }
        else if (layoutChanged || area != cfg.KeyboardArea || small != cfg.SmallDragKeyIcons)
        {
            cfg.KeyboardArea = area;
            cfg.SmallDragKeyIcons = small;
            ApplyDragKeyButtons();
            ArrangeAdaptiveSignIn();
        }
        if (AutoclickTimingSettings.ReadInstalled() is { } timing && timing != AutoclickTimingSettings.From(cfg))
        {
            timing.ApplyTo(cfg);
            dwellTracker.SetMotionFilter(cfg.MotionFilter, cfg.CustomMotion);
            SuppressCurrentDwell();
        }
        var theme = SignInThemeSettings.ReadEffectiveInstalled() ?? SignInThemeSettings.Default;
        var choice = ThemeChoice.From(theme);
        if (choice != ThemeChoice.From(cfg) || SoftKeyTheme.Current != choice)
        {
            theme.ApplyTo(cfg);
            SoftKeyTheme.Apply(choice);
        }
    }

    void ChangeKeyboardLayout(KeyboardLayoutSettings layout)
    {
        if (layout == KeyboardLayoutSettings.From(cfg)) return;
        layout.ApplyTo(cfg);
        UpdateKeyboardMinimumSize();
        ApplyKeyboardSpacing();
        if (keyboardKeyGrid.ActualHeight > 0 && keyboardKeyGrid.ActualWidth > 0) ScaleText(keyboardKeyGrid);
    }
}
