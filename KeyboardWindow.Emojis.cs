using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

partial class KeyboardWindow
{
    Button emojiKey;
    ColumnDefinition emojiKeyColumn;
    EmojiSettingsWindow emojiSettingsWin;
    EmojiPickerWindow emojiPickerWin;
    IntPtr emojiExternalForeground;
    double emojiKeyIconDipSize = 28;
    double emojiKeyIconDpi = 1.0;
    string emojiKeyDisplayedSymbol;
    bool emojiKeyDisplayedColor;
    bool emojiKeyDisplayedDark;
    bool emojiKeyDisplayedDarkSurface;

    bool IsDesktopEmojiKeyActive => !secureMode && cfg.EmojiKeyEnabled;

    Button BuildEmojiKeyButton()
    {
        if (secureMode) return null;
        emojiKey = Btn(EmojiCatalog.NormalizeSymbol(cfg.EmojiKeySymbol), KeyText, ToggleEmojiPicker);
        emojiKey.Padding = new Thickness(0);
        emojiKey.ToolTip = "Emojis";
        AutomationProperties.SetName(emojiKey, "Emojis");
        UpdateEmojiKeyIcon(force: true);
        RefreshEmojiKeyVisual();
        return emojiKey;
    }

    void UpdateEmojiKeyIcon(double? dipSize = null, bool force = false)
    {
        if (emojiKey == null) return;
        double targetDip = dipSize ?? emojiKeyIconDipSize;
        double dpi = IsLoaded ? VisualTreeHelper.GetDpi(this).DpiScaleX : 1.0;
        string symbol = EmojiCatalog.NormalizeSymbol(cfg.EmojiKeySymbol);
        bool color = cfg.EmojiColorEnabled;
        bool darkSurface = !ThemePalette.HasLightLetterKeys(SoftKeyTheme.Current);
        if (!force && Math.Abs(targetDip - emojiKeyIconDipSize) < 0.5 && Math.Abs(dpi - emojiKeyIconDpi) < 0.01
            && string.Equals(symbol, emojiKeyDisplayedSymbol, StringComparison.Ordinal)
            && color == emojiKeyDisplayedColor && emojiKeyDisplayedDark == SoftKeyTheme.Dark
            && emojiKeyDisplayedDarkSurface == darkSurface)
            return;

        emojiKeyIconDipSize = targetDip;
        emojiKeyIconDpi = dpi;
        emojiKeyDisplayedSymbol = symbol;
        emojiKeyDisplayedColor = color;
        emojiKeyDisplayedDark = SoftKeyTheme.Dark;
        emojiKeyDisplayedDarkSurface = darkSurface;
        emojiKey.Content = EmojiRenderer.CreateVisual(symbol, targetDip, dpi, color, darkSurface);
    }

    void ApplyEmojiKeyVisuals(bool resizeWindow)
    {
        if (secureMode || emojiKey == null) return;
        bool active = IsDesktopEmojiKeyActive;
        bool wasVisible = emojiKey.Visibility == Visibility.Visible;
        double deltaDip = 0;
        if (resizeWindow && active != wasVisible && IsLoaded && keyboardKeyGrid?.ActualWidth > 0)
        {
            double currentMainWidth = keyboardKeyGrid.ColumnDefinitions[0].ActualWidth;
            double currentUnits = KeyboardLayout.UnitsPerRow(wasVisible);
            if (currentMainWidth > 0 && currentUnits > 0)
                deltaDip = (active ? 1 : -1) * currentMainWidth * KeyboardLayout.EmojiKeyUnits / currentUnits;
        }

        cfg.EmojiKeySymbol = EmojiCatalog.NormalizeSymbol(cfg.EmojiKeySymbol);
        UpdateEmojiKeyIcon(force: true);
        emojiKey.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
        if (emojiKeyColumn != null)
            emojiKeyColumn.Width = new GridLength(active ? KeyboardLayout.EmojiKeyUnits : 0, GridUnitType.Star);
        if (keyAreaColumn != null)
            keyAreaColumn.Width = new GridLength(KeyboardLayout.KeyAreaWeightFor(active), GridUnitType.Star);
        if (keyboardKeyGrid?.ColumnDefinitions.Count >= 1)
            keyboardKeyGrid.ColumnDefinitions[0].Width = new GridLength(KeyboardLayout.MainColumnWeight(active), GridUnitType.Star);

        UpdateKeyboardMinimumSize();
        if (resizeWindow && Math.Abs(deltaDip) >= 1 && PresentationSource.FromVisual(this) is HwndSource source)
        {
            var handle = source.Handle;
            if (Native.GetWindowRect(handle, out var current))
            {
                double scaleX = source.CompositionTarget.TransformToDevice.M11;
                int deltaPx = (int)Math.Round(deltaDip * scaleX);
                int newWidthPx = Math.Max((int)Math.Ceiling(MinWidth * scaleX), (current.Right - current.Left) + deltaPx);
                int newLeft = current.Left - (newWidthPx - (current.Right - current.Left)) / 2;
                if (WindowPositioning.TryWorkArea(current, out var workArea))
                {
                    newWidthPx = Math.Min(newWidthPx, Math.Max(1, workArea.Right - workArea.Left));
                    newLeft = Math.Clamp(newLeft, workArea.Left, Math.Max(workArea.Left, workArea.Right - newWidthPx));
                }
                Native.ResizeWithoutActivation(handle, newLeft, current.Top, newWidthPx, current.Bottom - current.Top);
            }
        }

        if (!active) CloseEmojiPicker(restoreFocus: false);
        ApplyKeyboardSpacing();
        if (keyboardKeyGrid?.ActualHeight > 0 && keyboardKeyGrid.ActualWidth > 0) ScaleText(keyboardKeyGrid);
        RefreshEmojiKeyVisual();
    }

    void RefreshEmojiKeyVisual(bool hovered = false, bool pressed = false)
    {
        if (emojiKey == null) return;
        bool open = emojiPickerWin?.IsVisible == true;
        bool isDepressed = hovered && pressed;
        bool isLightSurface = ThemePalette.HasLightLetterKeys(SoftKeyTheme.Current);

        Brush background = open ? KeyHeld
            : isDepressed ? SoftKeyKeyDesign.LetterKeyFlash
            : hovered ? SoftKeyKeyDesign.LetterKeyHover
            : KeyFace;
        Brush border = open ? SoftKeyKeyDesign.KeyHeldBorder
            : isDepressed ? SoftKeyKeyDesign.LetterKeyPressedBorder
            : hovered ? SoftKeyKeyDesign.LetterKeyHoverBorder
            : KeyBorder;
        Brush edge = open ? SoftKeyKeyDesign.HoverShadow
            : isDepressed ? SoftKeyKeyDesign.LetterKeyPressedShadow
            : hovered ? SoftKeyKeyDesign.LetterKeyHoverShadow
            : SoftKeyKeyDesign.KeySkirt;

        emojiKey.Background = background;
        emojiKey.Foreground = open ? SoftKeyKeyDesign.SlateAccentText
            : isDepressed ? SoftKeyKeyDesign.LetterKeyPressedText
            : hovered ? SoftKeyKeyDesign.LetterKeyHoverText
            : SoftKeyKeyDesign.LetterKeyText;
        emojiKey.BorderBrush = border;
        emojiKey.BorderThickness = new Thickness(1);
        emojiKey.SetValue(SoftKeyKeyDesign.EdgeBrushProperty, edge);
        emojiKey.SetValue(SoftKeyKeyDesign.IndicatorBrushProperty, open || isDepressed
            ? (isLightSurface ? SoftKeyKeyDesign.LetterKeyPressedText : SoftKeyKeyDesign.KeyActiveIndicator)
            : null);
        emojiKey.SetValue(SoftKeyKeyDesign.KeyPressedProperty, isDepressed && !open);
        emojiKey.SetValue(SoftKeyKeyDesign.KeyHoveredProperty, hovered && !isDepressed && !open);
        emojiKey.SetValue(SoftKeyKeyDesign.KeyDarkSurfaceProperty, !isLightSurface);
        SoftKeyKeyDesign.RefreshTactile3D(emojiKey);
    }

    void OpenEmojiSettings()
    {
        if (secureMode || desktopSessionSuspended || mainWindowActionsLocked || !CancelMouseAction() || !ReleaseHeldModifiers()) return;
        if (emojiSettingsWin != null)
        {
            var handle = new WindowInteropHelper(emojiSettingsWin).Handle;
            if (cfg.AlwaysOnTop) Native.KeepOnTop(handle);
            else Native.RaiseWithoutActivation(handle);
            return;
        }
        CloseEmojiPicker(restoreFocus: false);
        IntPtr previousForeground = Native.ForegroundWindow;
        emojiSettingsWin = new EmojiSettingsWindow(cfg, SaveEmojiSettingsAsync) { Owner = this };
        emojiSettingsWin.InputAvailabilityChanged += RefreshDialogKeys;
        emojiSettingsWin.Closed += (_, _) =>
        {
            emojiSettingsWin.InputAvailabilityChanged -= RefreshDialogKeys;
            emojiSettingsWin = null;
            SetMainWindowActionsAvailable(true);
            SuppressCurrentDwell();
            if (!desktopSessionSuspended)
                Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => Native.RestoreForegroundWindow(previousForeground)));
        };
        SetMainWindowActionsAvailable(false);
        SuppressCurrentDwell();
        try
        {
            emojiSettingsWin.Show();
            RefreshDialogKeys();
        }
        catch
        {
            emojiSettingsWin.InputAvailabilityChanged -= RefreshDialogKeys;
            emojiSettingsWin = null;
            SetMainWindowActionsAvailable(true);
            throw;
        }
    }

    Task<bool> SaveEmojiSettingsAsync(bool enabled, string symbol, bool colorEnabled)
    {
        if (secureMode || desktopSessionSuspended) return Task.FromResult(false);
        bool prevEnabled = cfg.EmojiKeyEnabled;
        bool prevColor = cfg.EmojiColorEnabled;
        string prevSymbol = cfg.EmojiKeySymbol;
        string normalized = EmojiCatalog.NormalizeSymbol(symbol);
        if (prevEnabled == enabled && prevColor == colorEnabled && string.Equals(prevSymbol, normalized, StringComparison.Ordinal))
            return Task.FromResult(true);

        double prevWidth = cfg.WindowWidth;
        cfg.EmojiKeyEnabled = enabled;
        cfg.EmojiColorEnabled = colorEnabled;
        cfg.EmojiKeySymbol = normalized;
        ApplyEmojiKeyVisuals(resizeWindow: enabled != prevEnabled);
        UpdateLayout();
        RememberKeyboardSize();
        if (!SaveSettings())
        {
            cfg.EmojiKeyEnabled = prevEnabled;
            cfg.EmojiColorEnabled = prevColor;
            cfg.EmojiKeySymbol = prevSymbol;
            cfg.WindowWidth = prevWidth;
            ApplyEmojiKeyVisuals(resizeWindow: enabled != prevEnabled);
            return Task.FromResult(false);
        }

        return Task.FromResult(true);
    }

    void ToggleEmojiPicker()
    {
        if (!IsDesktopEmojiKeyActive || desktopSessionSuspended || mainWindowActionsLocked) return;
        if (emojiPickerWin?.IsVisible == true)
            CloseEmojiPicker();
        else
            OpenEmojiPicker();
    }

    void OpenEmojiPicker()
    {
        if (!IsDesktopEmojiKeyActive || desktopSessionSuspended || mainWindowActionsLocked) return;
        if (emojiPickerWin != null)
        {
            PositionEmojiPicker();
            KeepSoftKeyOnTop();
            return;
        }

        CaptureExternalEmojiTarget();
        bool SaveFavorites(string[] favorites)
        {
            if (secureMode || safeDesktop || desktopSessionSuspended || mainWindowActionsLocked) return false;
            var before = cfg.FavoriteEmojis;
            cfg.FavoriteEmojis = favorites;
            if (SaveSettings()) return true;
            cfg.FavoriteEmojis = before;
            return false;
        }
        var picker = new EmojiPickerWindow(cfg.RecentEmojis, cfg.AlwaysOnTop, cfg.EmojiColorEnabled,
            symbol => _ = InsertEmojiAsync(symbol), cfg.FavoriteEmojis, SaveFavorites)
        {
            Owner = this
        };
        emojiPickerWin = picker;
        void OnManualMoveStarted()
        {
            CancelMouseAction();
            CloseMenu();
            SuppressCurrentDwell();
        }
        picker.SearchModeChanged += EmojiSearchChanged;
        picker.ManualMoveStarted += OnManualMoveStarted;
        picker.SizeChanged += (_, _) => PositionEmojiPicker();
        picker.Closed += (_, _) =>
        {
            picker.SearchModeChanged -= EmojiSearchChanged;
            picker.ManualMoveStarted -= OnManualMoveStarted;
            emojiPickerWin = null;
            EmojiSearchChanged();
            RefreshEmojiKeyVisual();
            SuppressCurrentDwell();
        };
        try
        {
            picker.Show();
            PositionEmojiPicker();
            RefreshEmojiKeyVisual();
            KeepSoftKeyOnTop();
            SuppressCurrentDwell();
        }
        catch
        {
            emojiPickerWin = null;
            RefreshEmojiKeyVisual();
            throw;
        }
    }

    void CloseEmojiPicker(bool restoreFocus = true)
    {
        if (emojiPickerWin == null) return;
        var picker = emojiPickerWin;
        if (draggedWindow == picker) CancelMouseAction();
        emojiPickerWin = null;
        if (picker.IsVisible) picker.Close();
        RefreshEmojiKeyVisual();
        if (restoreFocus && !desktopSessionSuspended && emojiExternalForeground != IntPtr.Zero
            && Native.OwnsWindow(Native.ForegroundWindow))
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => Native.RestoreForegroundWindow(emojiExternalForeground)));
    }

    EmojiSearchEditor EmojiSearch => emojiPickerWin?.IsSearchModeActive == true ? emojiPickerWin.Editor : null;
    bool DisplayCaps => capsLockOn ^ (EmojiSearch?.CapsInverted == true);
    bool DisplayModifier(KeyDef key) => EmojiSearch?.IsHeld(key) ?? held.Contains(key);
    bool DisplayModifier(string label) => EmojiSearch?.IsHeld(label) ?? held.Any(k => k.Label == label);

    void RefreshEmojiModifiers()
    {
        foreach (var key in btn.Keys)
            if (key.Mod || key.Label == "Cap") UpdateKeyVisual(key);
        RefreshKeyboardLabels();
    }

    void EmojiSearchChanged()
    {
        RefreshOutsideClickHook();
        RefreshEmojiModifiers();
    }

    void PositionEmojiPicker()
    {
        if (emojiPickerWin == null || !emojiPickerWin.IsVisible || !IsVisible) return;
        var kbHandle = new WindowInteropHelper(this).Handle;
        var pickerHandle = new WindowInteropHelper(emojiPickerWin).Handle;
        if (kbHandle == IntPtr.Zero || pickerHandle == IntPtr.Zero) return;
        if (!Native.GetWindowRect(kbHandle, out var kbBounds) || !WindowPositioning.TryWorkArea(kbBounds, out var workArea)) return;

        emojiPickerWin.UpdateLayout();
        if (!Native.GetWindowRect(pickerHandle, out var pickerBounds)) return;
        if (emojiPickerWin.HasManualPosition)
        {
            var clamped = DragKeyScreenBounds.ConstrainToWorkArea(pickerBounds);
            if (clamped.Left != pickerBounds.Left || clamped.Top != pickerBounds.Top)
                Native.MoveWithoutActivation(pickerHandle, clamped.Left, clamped.Top);
            return;
        }
        int width = Math.Max(1, pickerBounds.Right - pickerBounds.Left);
        int height = Math.Max(1, pickerBounds.Bottom - pickerBounds.Top);
        int gapPx = PresentationSource.FromVisual(this) is HwndSource source
            ? (int)Math.Round(10 * source.CompositionTarget.TransformToDevice.M11)
            : 10;

        var target = EmojiPickerPlacement.PlaceBeside(kbBounds, workArea, width, height, gapPx);
        Native.MoveWithoutActivation(pickerHandle, target.Left, target.Top);
    }

    void CaptureExternalEmojiTarget()
    {
        IntPtr foreground = Native.ForegroundWindow;
        if (foreground != IntPtr.Zero && !Native.OwnsWindow(foreground))
            emojiExternalForeground = foreground;
    }

    async Task InsertEmojiAsync(string symbol)
    {
        if (!IsDesktopEmojiKeyActive || desktopSessionSuspended || string.IsNullOrEmpty(symbol)) return;
        if (!ReleaseHeldModifiers()) return;

        IntPtr foreground = Native.ForegroundWindow;
        if (foreground != IntPtr.Zero && !Native.OwnsWindow(foreground))
            emojiExternalForeground = foreground;
        else if (emojiExternalForeground != IntPtr.Zero && Native.OwnsWindow(foreground))
        {
            if (Native.RestoreForegroundWindow(emojiExternalForeground))
                await Dispatcher.Yield(DispatcherPriority.Background);
        }

        if (desktopSessionSuspended || !IsDesktopEmojiKeyActive) return;
        if (Native.OwnsWindow(Native.ForegroundWindow))
        {
            ShowStatusMessage("Välj ett skrivfält för att infoga emoji");
            return;
        }

        if (ReportInputResult(Native.SendText(symbol)))
        {
            ClearWordBuffer();
            cfg.RecentEmojis = EmojiCatalog.RecordRecent(cfg.RecentEmojis, symbol);
            emojiPickerWin?.UpdateRecent(cfg.RecentEmojis);
            positionSaveTimer.Stop();
            positionSaveTimer.Start();
        }
    }
}
