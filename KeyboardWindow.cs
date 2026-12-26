using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

partial class KeyboardWindow : Window
{
    const double StatusRowHeight = 23;
    const double StatusFontSize = 12;
    static readonly Brush StatusForeground = SoftKeyKeyDesign.PrimaryText;
    static readonly Brush WindowSurface = SoftKeyKeyDesign.WindowSurface;
    static readonly Brush KeyFace = SoftKeyKeyDesign.LetterKey;
    static readonly Brush KeyShadow = SoftKeyKeyDesign.Shadow;
    static readonly Brush EnterKeyHover = SoftKeyKeyDesign.EnterHover;
    static readonly Brush EnterKeyPressed = SoftKeyKeyDesign.EnterPressed;
    static readonly Brush KeyText = SoftKeyKeyDesign.PrimaryText;
    static readonly Brush KeyBorder = SoftKeyKeyDesign.KeyOutline;
    static readonly Brush KeyHover = SoftKeyKeyDesign.KeyHover;
    static readonly Brush KeyFlash = SoftKeyKeyDesign.KeyFlash;
    static readonly Brush KeyHeld = SoftKeyKeyDesign.KeyHeld;
    static readonly Brush KeyLocked = SoftKeyKeyDesign.KeyLockedFace;
    static readonly Brush KeyActiveBorder = SoftKeyKeyDesign.KeyPressedBorder;
    static readonly Brush AltGrValueColor = SoftKeyKeyDesign.LetterAltGrValue;
    static readonly ControlTemplate KeyTemplate = KeyButtonTemplate(raised: true, tactile3D: true);

    readonly Settings cfg;
    readonly JsonFileStorage storage;
    readonly object storageWriteLock = new();
    readonly bool secureMode;
    readonly bool safeDesktop;

    internal static KeyboardWindow CreateSafeDesktop() =>
        new(null, false, new Settings { AutoClick = true, AlwaysOnTop = true, SpecificSuggestionsEnabled = false }, false, true);

    internal bool CanReportStartup => secureMode || (!desktopSessionSuspended && !desktopSessionClosing &&
        Opacity > 0 && keyboardKeyGrid is { IsVisible: true, ActualWidth: > 0, ActualHeight: > 0 } &&
        KeyboardStartupDisplay.VisibleOnMonitor(this, keyboardKeyGrid) &&
        btn.Values.Any(key => key.IsVisible && key.IsEnabled && key.IsHitTestVisible && key.ActualWidth > 0 && key.ActualHeight > 0) &&
        (!cfg.AutoClick || dwellTimer.IsEnabled));
    Func<bool> inputDesktopActive = () => DesktopContext.IsCurrentInputDesktop;
    readonly HashSet<KeyDef> held = new();            // modifiertangenter som är nedtryckta just nu
    readonly HashSet<KeyDef> lockedModifiers = new(); // modifierare som förblir aktiva efter nästa tangent
    readonly Dictionary<KeyDef, Button> btn = new();  // tangent -> dess knapp
    readonly Dictionary<KeyDef, (Brush Background, Brush Foreground)> keyBaseStyle = new();
    readonly HashSet<KeyDef> flashingKeys = new();
    readonly Button[] sugg = new Button[8];           // knapparna för ordförslag
    readonly List<Button> allButtons = new();         // alla knappar (för textstorleken)
    readonly DispatcherTimer keyFeedbackTimer = new() { Interval = TimeSpan.FromMilliseconds(180) };
    readonly DispatcherTimer topmostTimer = new(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(250) };
    readonly DispatcherTimer dwellTimer = new(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(16) };
    TextBlock statusText;
    System.Windows.Shapes.Ellipse statusDot;
    Border updateConnectionStatus;
    Viewbox updateConnectionIconBox;
    TextBlock dragKeyStatus;
    TextBlock modifierStatus;
    Canvas suggestionViewport;
    Image emptySuggestionsIcon;
    MouseSettingsWindow mouseWin;                     // Musinställning (null = stängd)
    TabbedWordListWindow wordListWin;
    bool mainWindowActionsLocked;
    bool capsLockOn;
    bool lastSystemCapsLock;
    IntPtr displayedKeyboardLayout;
    int displayedKeyboardLayer = -1;
    string displayedKeyboardAccent;
    SecondaryKeyLegendsSettings? displayedSecondaryLegends;
    bool closeConfirmed;                              // true när vi inte ska fråga (t.ex. Windows stängs av)
    CloseConfirmationWindow closeConfirmation;

    public KeyboardWindow() : this(SoftKeyStorage.Default, false, null, KeyboardLayoutSettings.IsInstalled) { }

    readonly bool settingsReadOnly, wordsReadOnly;
    string ProfileWarning => safeDesktop ? "Felsäkert läge · Inga ändringar sparas" : (settingsReadOnly, wordsReadOnly) switch
    {
        (true, true) => "Inställningar och ordlista skrivskyddade. Starta om SoftKey.",
        (true, false) => "Inställningar skrivskyddade. Starta om SoftKey.",
        (false, true) => "Ordlistan skrivskyddad. Starta om SoftKey.",
        _ => null
    };

    public KeyboardWindow(JsonFileStorage storage) : this(storage, false, null) { }

    internal void EnablePreviewClose() => closeConfirmed = true;
    internal void SetInputGuard(Func<bool> guard) => inputDesktopActive = guard;
    internal void CloseForDesktopTransition() { closeConfirmed = true; Close(); }
    internal Settings CurrentSettingsSnapshot() => cfg.Clone();

    public KeyboardWindow(JsonFileStorage storage, bool secureMode, Settings startupSettings, bool useInstalledLayout = false)
        : this(storage, secureMode, startupSettings, useInstalledLayout, false) { }

    KeyboardWindow(JsonFileStorage storage, bool secureMode, Settings startupSettings, bool useInstalledLayout, bool safeDesktop)
    {
        this.storage = storage;
        this.secureMode = secureMode;
        this.safeDesktop = safeDesktop;
        settingsReadOnly = wordsReadOnly = safeDesktop;
        this.useInstalledLayout = useInstalledLayout;
        if (!secureMode && !safeDesktop)
        {
            readDesktopWordField = desktopWordFieldReader.Read;
            beginDesktopWordFieldRead = target => desktopWordFieldReader.BeginRead(target);
            beginDisplayedWordFieldRead = target => displayedWordFieldReader.BeginRead(target,
                includePassword: cfg.SpecificSuggestionsEnabled, includeEmailPrefix: cfg.SpecificSuggestionsEnabled);
            savedTextStore = new SavedTextStore(storage);
            _ = Task.Run(savedTextStore.EnsureRecoveryCopy);
        }
        capsLockOn = lastSystemCapsLock = Native.CapsLockOn;
        cfg = secureMode || safeDesktop ? startupSettings ?? new Settings()
            : storage.ApplyStaged<Settings>(ProfileBackup.PendingSettings, "settings.json")
                ?? storage.LoadForEditing("settings.json", new Settings(), out settingsReadOnly);
        cfg.Normalize();
        if (!safeDesktop) SoftKeyTheme.Apply(ThemeChoice.From(cfg));
        if (!secureMode && !safeDesktop && useInstalledLayout && cfg.Appearance.FollowWindows)
            SignInThemeSettings.SyncLiveStateIfFollowing(SoftKeyTheme.Dark, SoftKeyTheme.Current.Options.Accent);
        if (secureMode) cfg.AlwaysOnTop = true;
        if (useInstalledLayout && !cfg.HasPersonalKeyboardLayout) KeyboardLayoutSettings.ReadInstalled()?.ApplyTo(cfg);
        words = secureMode || safeDesktop ? new Dictionary<string, int>() : LoadWordList(out wordsReadOnly);

        Title = secureMode ? "SoftKey – Inloggning" : safeDesktop ? "SoftKey – Felsäkert läge" : "SoftKey";
        Focusable = false;
        Topmost = cfg.AlwaysOnTop;
        ResizeMode = ResizeMode.CanResize;   // går att dra i kanterna
        WindowStyle = WindowStyle.None;
        if (secureMode) ShowInTaskbar = false;
        else ShowActivated = false;
        UpdateKeyboardMinimumSize();
        var workArea = SystemParameters.WorkArea;
        Width = Math.Clamp(cfg.WindowWidth + DockWidth(cfg.DragKeyPlacement), MinWidth, Math.Max(MinWidth, workArea.Width));
        double initialHeight = cfg.WindowHeight + DockHeight(cfg.DragKeyPlacement)
            - (secureMode ? StatusRowHeight - SignInFullBottomSpacing : 0);
        Height = Math.Clamp(initialHeight, MinHeight, Math.Max(MinHeight, workArea.Height));
        RestoreDragKeyResizeReference();
        Background = secureMode ? SoftKeyKeyDesign.ChassisSurface : WindowSurface;
        Foreground = SoftKeyPopupDesign.PrimaryText;
        FontFamily = new FontFamily("Segoe UI");
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale);
        Content = Build();
        ApplyWordSuggestionPlacement(resizeWindow: false);
        ApplyEmojiKeyVisuals(resizeWindow: false);
        ApplyKeyboardSpacing();
        RefreshKeyboardLabels();
        InitializePositionTracking();
        keyFeedbackTimer.Tick += (_, _) =>
        {
            keyFeedbackTimer.Stop();
            ClearPinKeyFlash();
            foreach (var key in new List<KeyDef>(flashingKeys))
            {
                flashingKeys.Remove(key);
                UpdateKeyVisual(key);
            }
        };

        Loaded += (_, _) =>
        {
            RestoreKeyboardPosition();
            OpenDragKey();
            if (adaptiveSignIn) ArrangeAdaptiveSignIn(starting: true);
            else if (secureMode) ApplySignInKeyboardArea(cfg.KeyboardArea);
            else if (cfg.HideKeyboardTitleBar && !TrySetDesktopHeader(true, cfg.MenuAboveDragKey)) ReportInputResult(false);
            positionTrackingReady = true;
            RememberDesktopKeyboardArea();
        };

        SizeChanged += (_, _) =>
        {
            InvalidateIdleDwellPoint();
            RememberKeyboardSize();
            RefreshKeyboardMoveDestination();
            PositionEmojiPicker();
        };

        // Fångar även tillståndsbyten som Windows gör utan ett systemkommando.
        StateChanged += (_, _) =>
        {
            if (WindowState == WindowState.Maximized
                || ((mainWindowActionsLocked || (secureMode && !closeConfirmed)) && WindowState == WindowState.Minimized))
                WindowState = WindowState.Normal;
            UpdateDragKeyPresentation();
        };

        // Windows stängs av eller användaren loggar ut: fråga inte (annars blockerar vi avstängningen).
        if (Application.Current != null) Application.Current.SessionEnding += OnSessionEnding;

        Closing += (_, e) =>
        {
            // A sign-in keyboard must remain available until Windows changes desktops.
            if (secureMode && !closeConfirmed) { e.Cancel = true; return; }
            if (!CancelMouseAction() && !closeConfirmed)
            {
                e.Cancel = true;
                return;
            }
            if (!closeConfirmed && mainWindowActionsLocked)
            {
                e.Cancel = true;
                return;
            }
            if (!closeConfirmed && !ConfirmClose(this))
            {
                e.Cancel = true;
                return;
            }
            if (!ReleaseHeldModifiers() && !closeConfirmed)
            {
                e.Cancel = true;
                return;
            }
            StopTopmostEnforcement();
            dwellTimer.Stop();
            wordSaveTimer.Stop();
            CaptureWindowPositions();
            if (!secureMode && !safeDesktop)
            {
                WriteCurrentSettings();
                WriteWordList(words, System.Threading.Interlocked.Increment(ref wordSaveVersion));
                wordsDirty = false;
            }
        };

        if (!safeDesktop)
        {
            SoftKeyTheme.Changed += OnThemeChanged;
            Closed += (_, _) => SoftKeyTheme.Changed -= OnThemeChanged;
        }
        topmostTimer.Tick += (_, _) => KeepSoftKeyOnTop();
        dwellTimer.Tick += Dwell;   // Dwell finns i KeyboardWindow.Autoclick.cs
        ApplyAutoclickSettings();
    }

    void OnSessionEnding(object sender, SessionEndingCancelEventArgs e)
    {
        CancelMouseAction();
        closeConfirmed = true;
    }

    bool SaveSettings()
    {
        CaptureWindowPositions();
        if (secureMode || safeDesktop) return false; // Read-only sessions never save a personal profile.
        bool saved = WriteCurrentSettings();
        ShowStatusMessage(saved ? null : "Kunde inte spara inställningarna");
        return saved;
    }

    void UpdateKeyboardMinimumSize()
    {
        if (secureMode)
        {
            if (signInParked) { MinWidth = MinHeight = 0; return; }
            if (signInPinMode)
            {
                MinWidth = SignInPinMinWidth;
                MinHeight = SignInPinMinHeight;
                return;
            }
            MinWidth = MinimumWindowWidth() + DockWidth(cfg.DragKeyPlacement) * WindowResizeGeometry.MaxPanelScale;
            MinHeight = MinimumWindowHeight() + CompactBottomInset;
            return;
        }
        // Reserve room for docking and for the key faces when the gaps grow.
        MinWidth = MinimumWindowWidth() + DragKeySize.Normal.SideWidth * WindowResizeGeometry.MaxPanelScale + DragKeyDocking.Gap;
        double sideHeight = DragKeySize.Normal.SideHeight(true, true);
        MinHeight = Math.Max(MinimumWindowHeight() + DragKeySize.Normal.TopHeight * WindowResizeGeometry.MaxPanelScale + DragKeyDocking.Gap,
            sideHeight * WindowResizeGeometry.MaxPanelScale + StatusRowHeight + 8 + 35
                + DesktopTitleBarTotalHeight + CompactBottomInset) - hiddenHeaderHeight;
    }

    double MinimumWindowWidth()
    {
        const double minKeyFontSize = 9;
        bool emojiActive = IsDesktopEmojiKeyActive;
        bool sideSuggestions = !secureMode && !IsHorizontalSuggestionPlacement;
        int gap = KeyboardLayout.ScaledGap(cfg.HorizontalKeyGap, cfg.KeyFontSizePercent);
        double keyUnitWidth = minKeyFontSize / 0.38 + Math.Max(0, gap - Settings.DefaultKeyGap);
        double weight = KeyboardLayout.KeyAreaWeightFor(emojiActive) + (sideSuggestions ? KeyboardLayout.SuggestionColumnWeight : 0);
        double clientWidth = keyUnitWidth * KeyboardLayout.UnitsPerRow(emojiActive) * weight / KeyboardLayout.MainColumnWeight(emojiActive) + 16;
        return secureMode ? clientWidth : (clientWidth + 2 * SystemParameters.ResizeFrameVerticalBorderWidth) * 1.10;
    }

    double MinimumWindowHeight()
    {
        const double minKeyFontSize = 9;
        int gap = KeyboardLayout.ScaledGap(cfg.VerticalKeyGap, cfg.KeyFontSizePercent);
        double keyRowHeight = minKeyFontSize / 0.40 + Math.Max(0, gap - Settings.DefaultKeyGap);
        if (signInCompact)
            return SignInHeaderTotalHeight + SignInCompactSpacing + SignInCompactBottomSpacing + SignInCompactRows * keyRowHeight;
        double headerHeight = secureMode ? SignInHeaderTotalHeight
            : MinMenuRowHeight;
        double headerGap = secureMode ? SignInHeaderGap : 8;
        double suggestionBarHeight = !secureMode && IsHorizontalSuggestionPlacement ? HorizontalSuggestionBarHeight : 0;
        double bottomHeight = secureMode ? SignInFullBottomSpacing : StatusRowHeight;
        double clientHeight = headerHeight + headerGap + suggestionBarHeight + KeyboardLayout.Rows.Length * keyRowHeight + bottomHeight;
        return secureMode ? clientHeight : (clientHeight + DesktopTitleBarTotalHeight + CompactBottomInset) * 1.10;
    }

    bool ReleaseHeldModifiers() => ReleaseHeldModifiersCore(true);
    bool ReleaseHeldModifiersCore(bool reportFailure)
    {
        foreach (var key in held.ToArray())
        {
            if (!modifierInput(key, true)) continue;
            held.Remove(key);
            lockedModifiers.Remove(key);
            UpdateKeyVisual(key);
        }
        RefreshKeyboardLabels();
        if (held.Count > 0 && reportFailure) ShowStatusMessage("Windows kunde inte släppa alla tangenter. Försök igen.");
        return held.Count == 0;
    }

    void FlashKey(KeyDef key)
    {
        if (!FlashPinKey(key))
        {
            flashingKeys.Add(key);
            UpdateKeyVisual(key);
        }
        keyFeedbackTimer.Stop();
        keyFeedbackTimer.Start();
    }

    void UpdateKeyVisual(KeyDef key, bool? hovered = null, bool? pressed = null)
    {
        if (!btn.TryGetValue(key, out var button)) return;
        bool isHovered = hovered ?? button.IsMouseOver;
        bool isPressed = pressed ?? button.IsPressed;
        bool isEnter = key.Label == "Enter";
        bool isEscKey = key.Label == "Esc";
        var themeOptions = SoftKeyTheme.Current.Options;
        bool isEsc = isEscKey && themeOptions.EffectiveAccentEsc;
        bool isHeld = DisplayModifier(key);
        bool isLocked = isHeld && (EmojiSearch?.IsLocked(key) ?? lockedModifiers.Contains(key));
        bool isSelected = isHeld || mouseWin?.IsChordModifierSelected(key) == true;
        bool isFlashing = flashingKeys.Contains(key);
        bool capsActive = key.Label == "Cap" && DisplayCaps;
        bool isVisuallyPressed = isFlashing || (isHovered && isPressed);
        bool isDepressed = capsActive || isVisuallyPressed;
        bool isLatched = isLocked || isSelected || capsActive;
        bool isAlphaOrSpace = !key.Mod && (KeyboardLayout.IsPrintable(key) || key.Label == "Space");
        bool isLightAlpha = isAlphaOrSpace && ThemePalette.HasLightLetterKeys(SoftKeyTheme.Current);
        bool isDark = isEnter || isEsc || isLocked || (!isLightAlpha && SoftKeyTheme.Dark);
        var style = keyBaseStyle[key];
        Brush background = isEscKey ? (isEsc ? SoftKeyKeyDesign.EscFace : SoftKeyKeyDesign.FunctionKey) : style.Background;
        Brush foreground = isEscKey ? (isEsc ? Brushes.White : SoftKeyKeyDesign.ModKeyText)
            : DisplayModifier("AltGr") && !key.Mod && KeyboardLayout.IsPrintable(key)
                ? AltGrValueColor : style.Foreground;
        Brush border = isEnter ? SoftKeyKeyDesign.EnterBorder : isEsc ? SoftKeyKeyDesign.EscBorder
            : isAlphaOrSpace ? KeyBorder : SoftKeyKeyDesign.ModKeyOutline;
        Brush indicator = null;
        if (isLocked) indicator = SoftKeyKeyDesign.HeldIndicator;
        else if (isSelected || isDepressed)
            indicator = isEnter || isEsc ? Brushes.White
                : isLightAlpha ? SoftKeyKeyDesign.LetterKeyPressedText : SoftKeyKeyDesign.KeyActiveIndicator;
        else if (key.Label == "Cap")
            indicator = SoftKeyKeyDesign.CapsInactiveIndicator;

        if (isLocked)
        {
            background = KeyLocked;
            foreground = Brushes.White;
            border = SoftKeyKeyDesign.KeyLockedBorder;
        }
        else if (isSelected)
        {
            background = KeyHeld;
            foreground = SoftKeyKeyDesign.SlateAccentText;
            border = SoftKeyKeyDesign.KeyHeldBorder;
        }
        else if (isDepressed)
        {
            background = isEnter ? SoftKeyKeyDesign.DesktopEnterPressed : isEsc ? SoftKeyKeyDesign.EscPressed
                : isAlphaOrSpace ? SoftKeyKeyDesign.LetterKeyFlash : KeyFlash;
            foreground = isEnter || isEsc ? Brushes.White
                : isAlphaOrSpace ? SoftKeyKeyDesign.LetterKeyPressedText : SoftKeyKeyDesign.KeyPressedText;
            border = isEnter ? SoftKeyKeyDesign.EnterPressedBorder : isEsc ? SoftKeyKeyDesign.EscBorder
                : isAlphaOrSpace ? SoftKeyKeyDesign.LetterKeyPressedBorder : SoftKeyKeyDesign.KeyPressedBorder;
        }
        else if (isHovered)
        {
            background = isEnter ? SoftKeyKeyDesign.DesktopEnterHover : isEsc ? SoftKeyKeyDesign.EscHover
                : isAlphaOrSpace ? SoftKeyKeyDesign.LetterKeyHover : KeyHover;
            foreground = isEnter || isEsc ? Brushes.White
                : DisplayModifier("AltGr") && !key.Mod && KeyboardLayout.IsPrintable(key)
                    ? AltGrValueColor
                    : isAlphaOrSpace ? SoftKeyKeyDesign.LetterKeyHoverText : SoftKeyKeyDesign.KeyHoverText;
            border = isEnter ? SoftKeyKeyDesign.EnterHoverBorder
                : isEsc ? SoftKeyKeyDesign.EscHoverBorder
                : isAlphaOrSpace ? SoftKeyKeyDesign.LetterKeyHoverBorder
                : SoftKeyKeyDesign.HoverBorder;
        }
        Brush restingSkirt = isAlphaOrSpace ? SoftKeyKeyDesign.KeySkirt : SoftKeyKeyDesign.KeyModSkirt;
        Brush edge = isEnter ? (isHovered && !isDepressed ? SoftKeyKeyDesign.EnterHoverShadow : SoftKeyKeyDesign.EnterShadow)
            : isEsc ? (isHovered && !isDepressed ? SoftKeyKeyDesign.EscHoverSkirt : SoftKeyKeyDesign.EscSkirt)
            : isLocked ? SoftKeyKeyDesign.EnterShadow
            : isDepressed ? (isAlphaOrSpace ? SoftKeyKeyDesign.LetterKeyPressedShadow : SoftKeyKeyDesign.PressedShadow)
            : isSelected ? SoftKeyKeyDesign.HoverShadow
            : isHovered ? (isAlphaOrSpace ? SoftKeyKeyDesign.LetterKeyHoverShadow : SoftKeyKeyDesign.HoverShadow)
            : restingSkirt;
        button.Background = background;
        button.Foreground = foreground;
        button.BorderBrush = border;
        button.BorderThickness = new Thickness(1);
        button.SetValue(SoftKeyKeyDesign.IndicatorBrushProperty, indicator);
        button.SetValue(SoftKeyKeyDesign.EdgeBrushProperty, edge);
        button.SetValue(SoftKeyKeyDesign.KeyPressedProperty, isVisuallyPressed && !isLocked && !isSelected);
        button.SetValue(SoftKeyKeyDesign.KeyLatchedProperty, isLatched);
        button.SetValue(SoftKeyKeyDesign.KeyHoveredProperty, isHovered && !isDepressed && !isLocked && !isSelected);
        button.SetValue(SoftKeyKeyDesign.KeyDarkSurfaceProperty, isDark);
        if (key.Label is "f" or "j") button.SetValue(SoftKeyKeyDesign.HomingKeyProperty, themeOptions.EffectiveHomingMarks);
        bool boldLegends = themeOptions.Details.BoldLegends;
        bool isPrimaryLegend = (isAlphaOrSpace && button.Content is string { Length: 1 }) || key.Label is "Enter" or "Space";
        button.FontWeight = isPrimaryLegend ? (boldLegends ? FontWeights.ExtraBold : FontWeights.Bold)
            : (boldLegends ? FontWeights.Bold : FontWeights.Normal);
        bool hasCornerTopLeft = button.GetValue(SoftKeyKeyDesign.TopLeftLegendProperty) is string { Length: > 0 };
        bool alignTopLeft = themeOptions.Details.TopLeftLegends && isAlphaOrSpace
            && button.Content is string { Length: 1 } && !hasCornerTopLeft;
        button.HorizontalContentAlignment = alignTopLeft ? HorizontalAlignment.Left : HorizontalAlignment.Center;
        button.VerticalContentAlignment = alignTopLeft ? VerticalAlignment.Top : VerticalAlignment.Center;
        SoftKeyKeyDesign.RefreshTactile3D(button);
    }

    void SyncCapsLock()
    {
        bool systemCaps = Native.CapsLockOn;
        if (systemCaps == lastSystemCapsLock) return;
        lastSystemCapsLock = systemCaps;
        capsLockOn = systemCaps;
    }

    IntPtr ReadTypingLayout() => secureMode ? Native.SignInInputLayout() : Native.DesktopInputLayout();

    void RefreshKeyboardLabels() => ApplyKeyboardLabels(ReadTypingLayout());

    void ApplyKeyboardLabels(IntPtr observedLayout)
    {
        RefreshModifierStatus();
        if (secureMode) RefreshSignInGripVisual();
        bool shift = DisplayModifier("Sft");
        bool altGr = DisplayModifier("AltGr");
        bool caps = DisplayCaps;
        int layer = (shift ? 1 : 0) | (altGr ? 2 : 0) | (caps ? 4 : 0);
        // A missing target must not replace a previously observed layout.
        IntPtr keyboardLayout = observedLayout;
        if (keyboardLayout == IntPtr.Zero)
            keyboardLayout = displayedKeyboardLayout != IntPtr.Zero ? displayedKeyboardLayout : Native.CurrentKeyboardLayout;
        if (keyboardLayout == IntPtr.Zero) return;
        bool layoutChanged = displayedKeyboardLayout != keyboardLayout;
        string accent = Native.PendingKeyboardAccent(keyboardLayout);
        var secondary = SecondaryKeyLegendsSettings.From(cfg);
        if (!layoutChanged && displayedKeyboardLayer == layer && displayedKeyboardAccent == accent
            && displayedSecondaryLegends == secondary) return;
        bool altGrChanged = displayedKeyboardLayer < 0 || ((displayedKeyboardLayer ^ layer) & 2) != 0;
        displayedKeyboardLayer = layer;
        displayedKeyboardLayout = keyboardLayout;
        displayedKeyboardAccent = accent;
        displayedSecondaryLegends = secondary;

        Brush tlBrush = secondary.HighContrast ? SoftKeyKeyDesign.LetterCornerLegendHighContrast : SoftKeyKeyDesign.LetterCornerLegendStandard;
        Brush brBrush = secondary.SlateAltGrColor
            ? (secondary.HighContrast ? SoftKeyKeyDesign.LetterCornerLegendAltGrHighContrast : SoftKeyKeyDesign.LetterCornerLegendAltGrStandard)
            : (secondary.HighContrast ? SoftKeyKeyDesign.LetterCornerLegendHighContrast : SoftKeyKeyDesign.LetterCornerLegendMonoStandard);

        bool cornerPresenceChanged = false;
        foreach (var key in btn.Keys)
        {
            if (key.Label == "Cap") { UpdateKeyVisual(key); continue; }
            if (key.Mod || !KeyboardLayout.IsPrintable(key)) continue;
            string value = Native.TranslateKey(keyboardLayout, key.Scan, key.Ext, shift, altGr, caps);
            var button = btn[key];
            string ordinaryValue = altGr ? Native.TranslateKey(keyboardLayout, key.Scan, key.Ext, shift, false, caps) : null;
            string legend = altGr
                ? (!string.IsNullOrEmpty(value) && value != ordinaryValue ? value : "")
                : (string.IsNullOrEmpty(value) ? key.Label : value);
            string previous = button.Content as string;
            if (previous != legend) button.Content = legend;
            int previousMode = (int)button.GetValue(SoftKeyKeyDesign.CornerLegendLayoutModeProperty);
            string previousTopLeft = (string)button.GetValue(SoftKeyKeyDesign.TopLeftLegendProperty);
            string previousBottomRight = (string)button.GetValue(SoftKeyKeyDesign.BottomRightLegendProperty);
            ApplyCornerLegends(button, keyboardLayout, key, value, ordinaryValue, shift, altGr, secondary, tlBrush, brBrush);
            string topLeft = (string)button.GetValue(SoftKeyKeyDesign.TopLeftLegendProperty);
            if ((int)button.GetValue(SoftKeyKeyDesign.CornerLegendLayoutModeProperty) != previousMode
                || CornerSizeTriggerChanged(previousTopLeft, topLeft)
                || CornerSizeTriggerChanged(previousBottomRight, (string)button.GetValue(SoftKeyKeyDesign.BottomRightLegendProperty)))
                cornerPresenceChanged = true;
            // Shift and Caps often change only the letter. AltGr also changes
            // the ink; label length and corner presence affect face alignment.
            if (altGrChanged || layoutChanged || previous?.Length != legend.Length
                || string.IsNullOrEmpty(previousTopLeft) != string.IsNullOrEmpty(topLeft))
                UpdateKeyVisual(key);
        }
        if (cornerPresenceChanged && keyboardKeyGrid?.ActualHeight > 0 && keyboardKeyGrid.ActualWidth > 0)
            ScaleText(keyboardKeyGrid);
        if (layoutChanged && IsPrintableDwellControl(dwellTracker.ActiveControl)) dwellTracker.Reset();
    }

    static bool CornerSizeTriggerChanged(string before, string after) =>
        !string.Equals(before, after, StringComparison.Ordinal)
        && (SoftKeyKeyDesign.HasBoostedCornerSize(before) || SoftKeyKeyDesign.HasBoostedCornerSize(after));

    static void ApplyCornerLegends(Button button, IntPtr keyboardLayout, KeyDef key, string activeValue,
        string ordinaryValue, bool shift, bool altGr, SecondaryKeyLegendsSettings secondary, Brush tlBrush, Brush brBrush)
    {
        int layoutMode = ResolveCornerLegendLayout(
            shift, altGr, secondary, activeValue, ordinaryValue,
            (s, ag) => Native.TranslateKey(keyboardLayout, key.Scan, key.Ext, s, ag, false),
            out string topLeft, out string bottomRight);
        button.SetValue(SoftKeyKeyDesign.TopLeftLegendProperty, topLeft);
        button.SetValue(SoftKeyKeyDesign.BottomRightLegendProperty, bottomRight);
        button.SetValue(SoftKeyKeyDesign.TopLeftLegendBrushProperty, tlBrush);
        button.SetValue(SoftKeyKeyDesign.BottomRightLegendBrushProperty, brBrush);
        button.SetValue(SoftKeyKeyDesign.CornerLegendFontWeightProperty,
            secondary.HighContrast ? FontWeights.SemiBold : FontWeights.Normal);
        int offsetLevel = (topLeft != null || bottomRight != null) ? (secondary.HighContrast ? 2 : 1) : 0;
        button.SetValue(SoftKeyKeyDesign.CornerLegendOffsetLevelProperty, offsetLevel);
        button.SetValue(SoftKeyKeyDesign.CornerLegendLayoutModeProperty, layoutMode);
    }

    internal static int ResolveCornerLegendLayout(bool shift, bool altGr, SecondaryKeyLegendsSettings secondary,
        string activeValue, string ordinaryValue, Func<bool, bool, string> translate, out string topLeft, out string bottomRight)
    {
        topLeft = null;
        bottomRight = null;
        bool keepIsoAnchor = false;
        if (secondary.Enabled)
        {
            if (altGr)
            {
                if (!string.IsNullOrEmpty(activeValue) && !string.Equals(activeValue, ordinaryValue, StringComparison.Ordinal)
                    && !string.IsNullOrEmpty(ordinaryValue))
                {
                    topLeft = ordinaryValue;
                    if (secondary.ShowAltGr)
                    {
                        string baseValue = translate(false, false);
                        string shiftValue = translate(true, false);
                        keepIsoAnchor = !string.IsNullOrEmpty(shiftValue)
                            && !string.Equals(shiftValue, baseValue, StringComparison.Ordinal)
                            && !IsSimpleLetterCasePair(baseValue, shiftValue);
                    }
                }
            }
            else
            {
                string baseValue = translate(false, false);
                string shiftValue = translate(true, false);
                if (shift)
                {
                    if (!string.IsNullOrEmpty(baseValue) && !string.Equals(baseValue, activeValue, StringComparison.Ordinal)
                        && !IsSimpleLetterCasePair(baseValue, activeValue))
                        topLeft = baseValue;
                }
                else
                {
                    if (!string.IsNullOrEmpty(shiftValue) && !string.Equals(shiftValue, baseValue, StringComparison.Ordinal)
                        && !IsSimpleLetterCasePair(baseValue, shiftValue))
                        topLeft = shiftValue;
                }
                if (secondary.ShowAltGr)
                {
                    string altGrValue = translate(false, true);
                    if (!string.IsNullOrEmpty(altGrValue)
                        && !string.Equals(altGrValue, baseValue, StringComparison.Ordinal)
                        && !string.Equals(altGrValue, shiftValue, StringComparison.Ordinal))
                        bottomRight = altGrValue;
                }
            }
        }
        return topLeft != null && (bottomRight != null || keepIsoAnchor) ? (secondary.HighContrast ? 5 : 4)
            : topLeft != null ? (secondary.HighContrast ? 2 : 1)
            : bottomRight != null ? 3
            : 0;
    }

    static bool IsSimpleLetterCasePair(string lower, string upper) =>
        lower is { Length: 1 } && upper is { Length: 1 }
        && char.IsLetter(lower[0]) && char.IsLetter(upper[0])
        && (char.ToUpper(lower[0], CultureInfo.CurrentCulture) == upper[0] || char.ToUpperInvariant(lower[0]) == upper[0]);

    internal void ApplySecondaryKeyLegendsVisuals()
    {
        displayedSecondaryLegends = null;
        RefreshKeyboardLabels();
        if (keyboardKeyGrid?.ActualHeight > 0 && keyboardKeyGrid.ActualWidth > 0) ScaleText(keyboardKeyGrid);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var handle = new WindowInteropHelper(this).Handle;
        Native.NoActivate(handle);
        HwndSource.FromHwnd(handle).AddHook(FilterMainWindowCommands);
        if (cfg.AlwaysOnTop) StartTopmostEnforcement();
        InitializeMenuDismissHook();
        if (!secureMode && !safeDesktop) StartDesktopTypingTracking();
        if (secureMode && !closeConfirmed) Native.SetWindowButtonsEnabled(handle, false);
        if (WindowStyle == WindowStyle.None) Native.RecalculateWindowFrame(handle);
        Native.ApplyRoundedWindowFrame(handle, FrameBorderColor);
        if (secureMode && RemovedCompactBottomPadding > 0)
        {
            UpdateKeyboardMinimumSize();
            // A saved key area will size the frame after layout. Keep the original key height in the fallback frame.
            if (cfg.KeyboardArea is not { IsValid: true })
            {
                dragKeyReferenceSize.Height = Math.Max(MinHeight, Height - RemovedCompactBottomPadding);
                Height = dragKeyReferenceSize.Height;
            }
        }
    }

    IntPtr FilterMainWindowCommands(IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message is 0x001A or 0x031A or 0x0320 && !secureMode && !safeDesktop)
            QueueWindowsThemeRefresh();
        if (message is 0x007E or 0x001A or 0x02E0) // Display, work area or DPI changed.
        {
            if (secureMode) QueueAdaptiveSignInLayout();
            else QueueDesktopDisplayRefresh();
        }
        if (WindowStyle == WindowStyle.None && WindowState != WindowState.Minimized)
        {
            if (message == Native.WmNcActivate)
            {
                handled = true;
                return Native.ActivateWithoutRepaintingFrame(window, wParam);
            }
            if (message == Native.WmNcPaint)
            {
                // Windows can otherwise paint its old caption over the titleless client area.
                handled = true;
                return IntPtr.Zero;
            }
        }
        if (message == Native.WmNcCalcSize && WindowStyle == WindowStyle.None && lParam != IntPtr.Zero
            && UpdateTitlelessFrame(window))
        {
            // Leave the entire window rectangle to WPF. A default frame repaint can no longer shift just part of it.
            handled = true;
            return wParam == IntPtr.Zero ? IntPtr.Zero : new IntPtr(0x0300); // WVR_REDRAW
        }
        if (message == Native.WmNcHitTest && WindowStyle == WindowStyle.None && WindowState == WindowState.Normal
            && ResizeMode is (ResizeMode.CanResize or ResizeMode.CanResizeWithGrip))
        {
            var pointer = Native.ScreenPointFromMessage(lParam);
            int hit = secureMode
                ? Native.HitTestResizeBorder(window, pointer, compactFrame)
                : HitTestDesktopTitleBar(window, pointer);
            if (hit != 0)
            {
                handled = true;
                return new IntPtr(hit);
            }
        }
        if (!secureMode && WindowStyle == WindowStyle.None && WindowState == WindowState.Normal)
        {
            if (message == Native.WmNcMouseMove)
            {
                if (!trackingNonClientLeave) trackingNonClientLeave = Native.TrackNonClientMouseLeave(window);
                SetDesktopFrameHover(unchecked((int)wParam.ToInt64()));
            }
            else if (message == Native.WmNcMouseLeave)
            {
                trackingNonClientLeave = false;
                SetDesktopFrameHover(0);
            }
            else if (message == Native.WmMouseMove && desktopHoverHitTest != 0)
            {
                SetDesktopFrameHover(0);
            }
        }
        if (!secureMode && message == Native.WmNcLButtonDblClk && wParam == new IntPtr(Native.HtCaption))
        {
            handled = true;
            return IntPtr.Zero;
        }
        if (!secureMode && mainWindowActionsLocked && message == Native.WmNcRButtonUp && wParam == new IntPtr(Native.HtCaption))
        {
            handled = true;
            return IntPtr.Zero;
        }
        if (message is 0x0216 or 0x0214 or 0x0046 && FilterKeyboardEdges(window, message, lParam))
        {
            handled = true;
            return new IntPtr(1);
        }
        if (message == 0x0231) // WM_ENTERSIZEMOVE
        {
            nativeWindowMove = true;
            resizePreview.Begin();
        }
        if (message == 0x0232)
        {
            nativeWindowMove = false; // WM_EXITSIZEMOVE
            SetDesktopFrameHover(0);
            CompleteKeyboardTextResize();
            if (positionTrackingReady) SavePositionInBackground();
        }
        if (SingleInstance.RestoreMessage != 0 && (uint)message == SingleInstance.RestoreMessage)
        {
            if (desktopSessionSuspended) { handled = true; return IntPtr.Zero; }
            if (keyboardHidden) ToggleKeyboardVisibility();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            if (!IsKeyboardLayoutSaving) Native.RaiseWithoutActivation(window);
            KeepSoftKeyOnTop();
            handled = true;
            return IntPtr.Zero;
        }
        if (message == 0x0047) QueueDragKeyOrder(); // WM_WINDOWPOSCHANGED: move, resize, restore or raise
        if (message == Native.WmMouseActivate)
        {
            handled = true;
            return new IntPtr(Native.MaNoActivate);
        }
        if ((mainWindowActionsLocked || (secureMode && !closeConfirmed)) && message == Native.WmSysCommand
            && (wParam.ToInt64() & 0xFFF0) is Native.ScMinimize or Native.ScMaximize or Native.ScClose)
            handled = true;
        return IntPtr.Zero;
    }

    protected override void OnClosed(EventArgs e)
    {
        positionTrackingReady = false;
        positionSaveTimer.Stop();
        wordSaveTimer.Stop();
        CancelMouseAction();
        StopWindowDragTracking();
        dragKeyWin?.CloseWithApplication();
        dragKeyWin = null;
        CloseEmojiPicker(restoreFocus: false);
        keyFeedbackTimer.Stop();
        if (Application.Current != null) Application.Current.SessionEnding -= OnSessionEnding;
        CloseMenu();
        StopTopmostEnforcement();
        DisposeMenuDismissHook();
        if (!secureMode) StopDesktopTypingTracking();
        StopDesktopSessionTracking();
        base.OnClosed(e);
    }

    // ---------- Gränssnitt ----------
    static Button KeySurface(string text, Brush foreground)
    {
        var button = new Button
        {
            Content = text, Foreground = foreground, Background = KeyFace, BorderBrush = KeyBorder,
            BorderThickness = new Thickness(1), Padding = new Thickness(0.5, 0, 0.5, 0), FontWeight = FontWeights.SemiBold, FontSize = 15,
            Focusable = false, HorizontalContentAlignment = HorizontalAlignment.Center, Template = KeyTemplate
        };
        button.SetValue(SoftKeyKeyDesign.EdgeBrushProperty, KeyShadow);
        return button;
    }

    Button Btn(string text, Brush fg, Action click)
    {
        var b = KeySurface(text, fg);
        TrackKeyPointer(b, (hovered, pressed) => RefreshButtonVisual(b, hovered, pressed));
        b.Click += (_, _) => click();
        allButtons.Add(b);
        return b;
    }

    static void TrackKeyPointer(Button button, Action<bool, bool> refresh)
    {
        button.MouseEnter += (_, _) => refresh(true, button.IsPressed);
        button.MouseLeave += (_, _) => refresh(false, false);
        button.PreviewMouseLeftButtonDown += (_, _) => refresh(true, true);
        button.PreviewMouseLeftButtonUp += (_, _) => refresh(button.IsMouseOver, false);
        button.LostMouseCapture += (_, _) => refresh(button.IsMouseOver, false);
    }

    void RefreshButtonVisual(Button button, bool hovered, bool pressed = false)
    {
        if (button == emojiKey) { RefreshEmojiKeyVisual(hovered, pressed); return; }
        if (button.Tag is KeyDef key) { UpdateKeyVisual(key, hovered, pressed); return; }
        if (button.Template == KeyTemplate)
        {
            bool isDepressed = hovered && pressed;
            button.Background = hovered ? (pressed ? KeyFlash : KeyHover) : SoftKeyKeyDesign.FunctionKey;
            button.Foreground = isDepressed ? SoftKeyKeyDesign.KeyPressedText
                : hovered ? SoftKeyKeyDesign.KeyHoverText
                : button == phoneNumberKey ? SoftKeyKeyDesign.SlateAccentText : SoftKeyKeyDesign.ModKeyText;
            button.BorderBrush = isDepressed ? KeyActiveBorder : hovered ? SoftKeyKeyDesign.HoverBorder : SoftKeyKeyDesign.ModKeyOutline;
            button.SetValue(SoftKeyKeyDesign.EdgeBrushProperty, isDepressed ? SoftKeyKeyDesign.PressedShadow : hovered ? SoftKeyKeyDesign.HoverShadow : SoftKeyKeyDesign.KeyModSkirt);
            button.SetValue(SoftKeyKeyDesign.IndicatorBrushProperty, isDepressed ? SoftKeyKeyDesign.KeyActiveIndicator : null);
            button.SetValue(SoftKeyKeyDesign.KeyPressedProperty, isDepressed);
            button.SetValue(SoftKeyKeyDesign.KeyHoveredProperty, hovered && !isDepressed);
            button.SetValue(SoftKeyKeyDesign.KeyDarkSurfaceProperty, SoftKeyTheme.Dark);
            SoftKeyKeyDesign.RefreshTactile3D(button);
            return;
        }
        string text = button.Content as string ?? (button.Content as TextBlock)?.Text;
        bool active = button.IsEnabled && !string.IsNullOrWhiteSpace(text);
        if (!active)
        {
            button.Background = Brushes.Transparent;
            button.BorderBrush = Brushes.Transparent;
            button.BorderThickness = new Thickness(0);
            button.SetValue(SuggestionAccentVisibleProperty, false);
            return;
        }
        bool isTop = ReferenceEquals(button, sugg[0]);
        button.Background = hovered ? (pressed ? SoftKeyPopupDesign.ActionHover : SoftKeyPopupDesign.CardHoverSurface)
            : (isTop ? SoftKeyPopupDesign.FieldSelected : Brushes.Transparent);
        button.BorderBrush = SuggestionDividerBrush;
        button.Foreground = (isTop || hovered) ? SoftKeyKeyDesign.SlateAccentText : SoftKeyPopupDesign.PrimaryText;
        button.SetValue(SuggestionAccentVisibleProperty, isTop || hovered);
        if (button.Content is TextBlock label) label.FontWeight = isTop ? FontWeights.SemiBold : FontWeights.Normal;
    }

    // En kolumn/rad som delar på utrymmet i proportion till "weight" (stjärnstorlek).
    static ColumnDefinition Col(double weight) => new() { Width = new GridLength(weight, GridUnitType.Star) };
    static RowDefinition Row1() => new() { Height = new GridLength(1, GridUnitType.Star) };

    // Textstorleken följer tangenternas storlek.
    void ScaleText(Grid g)
    {
        double rowH = g.RowDefinitions.Take(KeyboardLayout.Rows.Length).Where(r => r.Height.Value > 0).Average(r => r.ActualHeight);
        double unitW = g.ColumnDefinitions[0].ActualWidth / KeyboardLayout.UnitsPerRow(IsDesktopEmojiKeyActive);
        if (rowH <= 0 || unitW <= 0) return; // A parked sign-in view can briefly arrange the keys at zero size.
        double fs = Math.Min(rowH * 0.40, unitW * 0.38);
        double keyFontSize = KeyboardLayout.LegendFontSize(rowH, unitW);
        foreach (var b in allButtons)
        {
            if (b.Template == KeyTemplate) SetKeyLegendSize(b, keyFontSize, cfg.KeyFontSizePercent, cfg.SecondaryKeyLegendsHighContrast, rowH);
            else b.FontSize = !secureMode && b.Content is TextBlock ? Math.Max(13, fs) : fs;
        }
        if (emojiKey != null)
        {
            double slotMin = Math.Min(rowH, unitW);
            double maxIconDip = Math.Max(22, slotMin * 0.82);
            double iconDip = Math.Clamp(slotMin * 0.72 * cfg.KeyFontSizePercent / Settings.DefaultKeyFontSizePercent, 22, maxIconDip);
            UpdateEmojiKeyIcon(iconDip);
        }
        if (suggestionCandidates.Length > 0) RefreshSuggestionButtons();
        if (statusText != null)
        {
            statusText.FontSize = StatusFontSize;
            if (dragKeyStatus != null) dragKeyStatus.FontSize = statusText.FontSize;
            if (updateConnectionIconBox != null)
                updateConnectionIconBox.Width = updateConnectionIconBox.Height = Math.Clamp(statusText.FontSize + 1.5, 11, 13.5);
        }
        if (!secureMode) ScaleMenuText(ScaledLegendSize(keyFontSize, cfg.KeyFontSizePercent), unitW);
    }

    static double ScaledLegendSize(double baseSize, int percent, double textScale = SoftKeyKeyDesign.LegendTextScale)
        => baseSize * textScale * percent / Settings.DefaultKeyFontSizePercent;

    internal static void SetKeyLegendSize(Button button, double baseSize, int percent, bool highContrastCorners = false,
        double maxKeyHeight = double.PositiveInfinity)
    {
        int layoutMode = (int)button.GetValue(SoftKeyKeyDesign.CornerLegendLayoutModeProperty);
        double textScale = button.Content is not string ? 1
            : layoutMode is 4 or 5 ? (highContrastCorners ? 0.94 : 1.00)
            : layoutMode is 1 or 2 ? (highContrastCorners ? 1.00 : 1.06)
            : SoftKeyKeyDesign.LegendTextScale;
        button.FontSize = ScaledLegendSize(baseSize, percent, textScale);
        double cornerRatio = highContrastCorners ? 0.76 : 0.70;
        double rawCorner = baseSize * cornerRatio * percent / Settings.DefaultKeyFontSizePercent;
        double heightCap = double.IsFinite(maxKeyHeight)
            ? Math.Max(10.0, maxKeyHeight * (highContrastCorners ? 0.35 : 0.32))
            : double.PositiveInfinity;
        double cornerSize = Math.Clamp(Math.Min(rawCorner, heightCap),
            highContrastCorners ? 11.0 : 10.0, highContrastCorners ? 12.0 : 11.0);
        double pixelsPerDip = VisualTreeHelper.GetDpi(button).PixelsPerDip;
        double snappedCorner = SoftKeyKeyDesign.SnapLegendPixels(cornerSize, pixelsPerDip);
        button.SetValue(SoftKeyKeyDesign.CornerLegendFontSizeProperty, snappedCorner);
        string topLeft = (string)button.GetValue(SoftKeyKeyDesign.TopLeftLegendProperty);
        string bottomRight = (string)button.GetValue(SoftKeyKeyDesign.BottomRightLegendProperty);
        button.SetValue(SoftKeyKeyDesign.TopLeftLegendFontSizeProperty,
            SoftKeyKeyDesign.ResolveCornerLegendFontSize(topLeft, cornerSize, percent, highContrastCorners, maxKeyHeight, pixelsPerDip));
        button.SetValue(SoftKeyKeyDesign.BottomRightLegendFontSizeProperty,
            SoftKeyKeyDesign.ResolveCornerLegendFontSize(bottomRight, cornerSize, percent, highContrastCorners, maxKeyHeight, pixelsPerDip));
        if (button.Content is Viewbox icon)
        {
            if (button.Tag is KeyDef { Label: "BkSp" })
            {
                icon.Height = baseSize * 1.18;
                icon.Width = icon.Height * (22.0 / 16.0);
            }
            else
            {
                double iconScale = button.Tag is KeyDef { Label: "Win" or "Menu" } ? 1.10 : 1.42;
                icon.Width = icon.Height = baseSize * iconScale;
            }
        }
    }

    UIElement StatusRow()
    {
        var row = new Grid();
        int nextColumn = 0;
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        statusDot = new System.Windows.Shapes.Ellipse
        {
            Width = 7, Height = 7, Fill = SoftKeyKeyDesign.StatusReadyDot,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0), IsHitTestVisible = false
        };
        Grid.SetColumn(statusDot, nextColumn++);
        row.Children.Add(statusDot);
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        statusText = new TextBlock
        {
            Text = ProfileWarning ?? "Redo",
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = StatusFontSize,
            FontWeight = FontWeights.SemiBold,
            Foreground = StatusForeground,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        };
        TextOptions.SetTextFormattingMode(statusText, TextFormattingMode.Display);
        Grid.SetColumn(statusText, nextColumn++);
        row.Children.Add(statusText);
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        dragKeyStatus = new TextBlock
        {
            Foreground = SoftKeyKeyDesign.SlateAccentText, FontSize = StatusFontSize, FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 185,
            Margin = new Thickness(0, 0, 8, 0), Visibility = Visibility.Collapsed, IsHitTestVisible = false
        };
        AutomationProperties.SetLiveSetting(dragKeyStatus, AutomationLiveSetting.Polite);
        Grid.SetColumn(dragKeyStatus, nextColumn++);
        row.Children.Add(dragKeyStatus);
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        modifierStatus = new TextBlock
        {
            Foreground = SoftKeyKeyDesign.SlateAccent, FontSize = StatusFontSize,
            FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(modifierStatus, nextColumn++);
        row.Children.Add(modifierStatus);
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        updateConnectionStatus = CreateDiscreetOfflineIcon(out updateConnectionIconBox);
        Grid.SetColumn(updateConnectionStatus, nextColumn);
        row.Children.Add(updateConnectionStatus);
        return new Border
        {
            Background = SoftKeyKeyDesign.ChassisSurface,
            BorderBrush = SoftKeyKeyDesign.MutedDivider,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(8, 0, 6, 0),
            UseLayoutRounding = true,
            Child = row
        };
    }

    static Border CreateDiscreetOfflineIcon(out Viewbox iconBox)
    {
        var subtleStroke = SoftKeyTheme.Paint(0x7A756B, 0xB1BDCA);

        var canvas = new Canvas { Width = 14, Height = 14 };
        canvas.Children.Add(new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M 2.4,6.7 A 6.5,6.5 0 0 1 11.6,6.7 M 4.6,8.8 A 3.4,3.4 0 0 1 9.4,8.8"),
            Stroke = subtleStroke,
            StrokeThickness = 1.35,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        });
        var dot = new System.Windows.Shapes.Ellipse
        {
            Width = 1.9, Height = 1.9, Fill = subtleStroke
        };
        Canvas.SetLeft(dot, 6.05);
        Canvas.SetTop(dot, 10.35);
        canvas.Children.Add(dot);

        // Tunn halo i statusradens egen färg så att snedstrecket avtecknar sig rent även vid låg kontrast.
        canvas.Children.Add(new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M 2.3,2.3 L 11.7,11.7"),
            Stroke = WindowSurface,
            StrokeThickness = 2.8,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        });
        canvas.Children.Add(new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M 2.3,2.3 L 11.7,11.7"),
            Stroke = subtleStroke,
            StrokeThickness = 1.35,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        });

        iconBox = new Viewbox
        {
            Width = 13, Height = 13, Stretch = Stretch.Uniform,
            Child = canvas
        };

        var container = new Border
        {
            Background = Brushes.Transparent,
            Padding = new Thickness(2, 1, 2, 1),
            Margin = new Thickness(6, 0, 1, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Opacity = 0.72,
            Visibility = Visibility.Collapsed,
            ToolTip = SoftKeyUpdates.OfflineMessage,
            Child = iconBox
        };
        AutomationProperties.SetName(container, SoftKeyUpdates.OfflineMessage);
        AutomationProperties.SetLiveSetting(container, AutomationLiveSetting.Polite);
        return container;
    }

    void OpenMouseSettings()
    {
        if (secureMode || desktopSessionSuspended) return;
        if (mouseWin != null)
        {
            Native.KeepOnTop(new WindowInteropHelper(mouseWin).Handle);
            return;
        }
        IntPtr previousForeground = Native.ForegroundWindow;
        if (!CancelMouseAction() || !ReleaseHeldModifiers()) return;
        mouseWin = new MouseSettingsWindow(cfg, () =>
        {
            if (!SaveSettings()) return false;
            ApplyAutoclickSettings();
            return true;
        }, useInstalledLayout ? SaveSignInAutoclickTimingAsync : null) { Owner = this };
        mouseWin.KeyAvailabilityChanged += RefreshDialogKeys;
        mouseWin.Closed += (_, _) =>
        {
            mouseWin = null;
            SetMainWindowActionsAvailable(true);
            UpdateDwellTimer();
            if (!desktopSessionSuspended)
                Dispatcher.BeginInvoke(DispatcherPriority.Background,
                    new Action(() => Native.RestoreForegroundWindow(previousForeground)));
        };
        SetMainWindowActionsAvailable(false);
        try { mouseWin.Show(); UpdateDwellTimer(); }
        catch
        {
            mouseWin = null;
            SetMainWindowActionsAvailable(true);
            throw;
        }
    }

    void SetMainWindowActionsAvailable(bool available)
    {
        mainWindowActionsLocked = !available;
        InvalidateIdleDwellPoint();
        if (!available)
        {
            CancelMouseAction();
            CloseEmojiPicker(restoreFocus: false);
            if (!secureMode) PauseFocusedSuggestions();
        }
        if (!secureMode)
        {
            RefreshDialogKeys();
            if (available)
            {
                RefreshWordFeedback();
                ScheduleDesktopTypingCheck();
            }
        }
        RefreshDragKey();
        SetMenuAvailable(available);
        SetDesktopTitleBarButtonsAvailable(available);
        Native.SetWindowButtonsEnabled(new WindowInteropHelper(this).Handle, available);
    }

    void RefreshDialogKeys()
    {
        bool editingWords = wordListWin?.CanType == true || phoneNumberWindow?.CanType == true
            || passwordPicker?.CanType == true || profileBackupWindow?.CanType == true
            || emojiSettingsWin?.CanType == true;
        foreach (var (key, button) in btn)
        {
            bool enabled = !mainWindowActionsLocked || mouseWin?.CanUseKey(key) == true
                || (EnteringWindowsHello && IsPasswordPromptKey(key))
                || (editingWords && (KeyboardLayout.IsPrintable(key) || key.Label is "Space" or "BkSp" or "Del"
                    or "Hme" or "End" or "←" or "→" or "↑" or "↓" or "Sft" or "Ctl" or "Alt" or "AltGr"
                    or "Cap" or "Enter" or "Esc" or "PrtScr"));
            button.IsEnabled = enabled;
            button.Opacity = enabled ? 1 : 0.45;
            UpdateKeyVisual(key);
        }
        if (emojiKey != null)
        {
            emojiKey.IsEnabled = !mainWindowActionsLocked;
            emojiKey.Opacity = emojiKey.IsEnabled ? 1 : 0.45;
        }
        if (secureMode)
        {
            SyncCapsLock();
            RefreshKeyboardLabels();
            RefreshSignInGripVisual();
        }
    }

    void RefreshModifierStatus()
    {
        if (modifierStatus == null) return;
        var active = new List<string>(6);
        bool Active(string label) => DisplayModifier(label)
            || (mouseWin != null && btn.Keys.Any(k => k.Label == label && mouseWin.IsChordModifierSelected(k)));
        if (Active("Sft")) active.Add("Shift");
        if (Active("Alt")) active.Add("Alt");
        if (Active("Ctl")) active.Add("Ctrl");
        if (Active("Win")) active.Add("Win");
        if (DisplayCaps) active.Add("Caps Lock");
        if (Active("AltGr")) active.Add("AltGr");
        modifierStatus.Text = string.Join("  ·  ", active);
    }

    Window UtilityDialog => (Window)recoveryWindow ?? (Window)driftStatusWindow ?? (Window)updateWindow ?? (Window)startupWin ?? (Window)wordListWin ?? (Window)mouseWin
        ?? (Window)themeWindow ?? (Window)keyboardSettingsWin ?? (Window)dragKeySettingsWin ?? (Window)emojiSettingsWin ?? (Window)emojiPickerWin
        ?? (Window)passwordPicker ?? (Window)phoneNumberWindow ?? profileBackupWindow;

    bool ConfirmClose(Window owner)
    {
        if (closeConfirmation != null) return false;
        IntPtr previousForeground = Native.ForegroundWindow;
        var dialog = new CloseConfirmationWindow { Owner = owner, Topmost = cfg.AlwaysOnTop };
        closeConfirmation = dialog;
        bool lockActions = !mainWindowActionsLocked;
        bool confirmed;
        try
        {
            if (lockActions) SetMainWindowActionsAvailable(false);
            confirmed = dialog.ShowDialog() == true;
        }
        finally
        {
            closeConfirmation = null;
            if (lockActions && !desktopSessionClosing && !Dispatcher.HasShutdownStarted)
                SetMainWindowActionsAvailable(true);
        }
        if (!confirmed && !desktopSessionSuspended)
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => Native.RestoreForegroundWindow(previousForeground)));
        return confirmed;
    }

    void ToggleAlwaysOnTop()
    {
        if (secureMode) return;
        cfg.AlwaysOnTop = !cfg.AlwaysOnTop;
        Topmost = cfg.AlwaysOnTop;
        Native.SetTopmost(new WindowInteropHelper(this).Handle, cfg.AlwaysOnTop);
        if (dragKeyWin != null)
        {
            dragKeyWin.Topmost = cfg.AlwaysOnTop;
            Native.SetTopmost(new WindowInteropHelper(dragKeyWin).Handle, cfg.AlwaysOnTop);
        }
        if (mouseWin != null)
        {
            mouseWin.Topmost = cfg.AlwaysOnTop;
            Native.SetTopmost(new WindowInteropHelper(mouseWin).Handle, cfg.AlwaysOnTop);
        }
        if (emojiPickerWin != null)
        {
            emojiPickerWin.Topmost = cfg.AlwaysOnTop;
            Native.SetTopmost(new WindowInteropHelper(emojiPickerWin).Handle, cfg.AlwaysOnTop);
        }
        if (cfg.AlwaysOnTop) StartTopmostEnforcement();
        else StopTopmostEnforcement();
        KeepDragKeyAboveKeyboard();
        SaveSettings();
    }

    Button KeyBtn(KeyDef k)
    {
        var b = Btn(k.Label, k.Fg ?? KeyText, () => Press(k));
        if (k.Label == "Win")
        {
            string keyName = k.Scan == 0x5B ? "Vänster Windows" : "Höger Windows";
            b.ToolTip = keyName;
            System.Windows.Automation.AutomationProperties.SetName(b, keyName);
        }
        else if (k.Label == "Menu")
        {
            b.ToolTip = "Snabbmeny";
            System.Windows.Automation.AutomationProperties.SetName(b, "Snabbmeny");
        }
        ApplyKeyFace(b, k);
        if (!secureMode && k.Label == "a") menuReferenceKey = b;
        b.Tag = k;
        btn[k] = b;
        keyBaseStyle[k] = (b.Background, b.Foreground);
        if (k.Label == "Cap") UpdateKeyVisual(k);
        return b;
    }

    internal static Button CreatePreviewKey(KeyDef key)
    {
        var button = KeySurface(key.Label, key.Fg ?? KeyText);
        button.SetValue(SoftKeyKeyDesign.EdgeBrushProperty, KeyShadow);
        ApplyKeyFace(button, key);
        button.Tag = key;
        return button;
    }

    static void ApplyKeyFace(Button button, KeyDef k)
    {
        if (k.Label == "Win") button.Content = WindowsLogo();
        else if (k.Label == "Menu") button.Content = MenuKeyIcon();
        else if (k.Label == "BkSp")
        {
            button.Content = BackspaceKeyIcon();
            button.ToolTip = "Backsteg";
            AutomationProperties.SetName(button, "Backsteg");
        }
        else if (k.Label == "Tab")
        {
            button.Content = "Tab";
            button.ToolTip = "Tab";
            AutomationProperties.SetName(button, "Tab");
        }
        else if (k.Label == "Enter")
        {
            button.Content = "Enter";
            button.ToolTip = "Enter";
            AutomationProperties.SetName(button, "Enter");
        }
        else if (k.Label is "←" or "→" or "↑" or "↓") ApplyArrowKeyIcon(button, k.Label);
        else if (k.Label == "Cap")
        {
            button.Content = "Caps";
            button.ToolTip = "Caps Lock";
            AutomationProperties.SetName(button, "Caps Lock");
        }
        else if (k.Label == "Sft")
        {
            button.Content = "Shift";
            button.ToolTip = "Shift";
            AutomationProperties.SetName(button, "Shift");
        }
        else if (k.Label == "Ctl")
        {
            button.Content = "Ctrl";
            button.ToolTip = "Ctrl";
            AutomationProperties.SetName(button, "Ctrl");
        }
        else if (k.Label == "Hme")
        {
            button.Content = "Home";
            button.ToolTip = "Home";
            AutomationProperties.SetName(button, "Home");
        }
        else if (k.Label == "PgU")
        {
            button.Content = "PgUp";
            button.ToolTip = "Page Up";
            AutomationProperties.SetName(button, "Page Up");
        }
        else if (k.Label == "PgD")
        {
            button.Content = "PgDn";
            button.ToolTip = "Page Down";
            AutomationProperties.SetName(button, "Page Down");
        }
        else if (k.Label == "Pse")
        {
            button.Content = k.W >= 1.3 ? "Pause" : "Pse";
            button.ToolTip = "Pause";
            AutomationProperties.SetName(button, "Pause");
        }
        else if (k.Label == "AltGr") button.Padding = new Thickness(2.5, 0, 2.5, 0);
        bool printableOrSpace = !k.Mod && (KeyboardLayout.IsPrintable(k) || k.Label == "Space");
        button.Background = k.Mod || k.Label == "Cap" ? SoftKeyKeyDesign.ModifierKey
            : printableOrSpace ? KeyFace : SoftKeyKeyDesign.FunctionKey;
        button.BorderBrush = printableOrSpace ? KeyBorder : SoftKeyKeyDesign.ModKeyOutline;
        button.SetValue(SoftKeyKeyDesign.EdgeBrushProperty, printableOrSpace ? SoftKeyKeyDesign.KeySkirt : SoftKeyKeyDesign.KeyModSkirt);
        var themeOptions = SoftKeyTheme.Current.Options;
        bool accentEsc = themeOptions.EffectiveAccentEsc;
        bool homingMarks = themeOptions.EffectiveHomingMarks;
        if (k.Label is "f" or "j") button.SetValue(SoftKeyKeyDesign.HomingKeyProperty, homingMarks);
        if (printableOrSpace && k.Fg == null)
            button.Foreground = SoftKeyKeyDesign.LetterKeyText;
        else if (!printableOrSpace && k.Label != "Enter" && (k.Label != "Esc" || !accentEsc) && k.Fg == null)
            button.Foreground = SoftKeyKeyDesign.ModKeyText;
        if (!printableOrSpace && k.Label != "Enter" && (k.Label != "Esc" || !accentEsc))
            button.SetValue(SoftKeyKeyDesign.KeyDarkSurfaceProperty, SoftKeyTheme.Dark);
        bool boldLegends = themeOptions.Details.BoldLegends;
        bool isPrimaryLegend = (printableOrSpace && button.Content is string { Length: 1 }) || k.Label is "Enter" or "Space";
        if (isPrimaryLegend)
            button.FontWeight = boldLegends ? FontWeights.ExtraBold : FontWeights.Bold;
        else if (boldLegends)
            button.FontWeight = FontWeights.Bold;
        bool hasCornerTopLeft = button.GetValue(SoftKeyKeyDesign.TopLeftLegendProperty) is string { Length: > 0 };
        bool alignTopLeft = themeOptions.Details.TopLeftLegends && printableOrSpace
            && button.Content is string { Length: 1 } && !hasCornerTopLeft;
        button.HorizontalContentAlignment = alignTopLeft ? HorizontalAlignment.Left : HorizontalAlignment.Center;
        button.VerticalContentAlignment = alignTopLeft ? VerticalAlignment.Top : VerticalAlignment.Center;
        if (k.Label == "Enter")
        {
            button.Background = SoftKeyKeyDesign.EnterFace;
            button.Foreground = Brushes.White;
            button.BorderBrush = SoftKeyKeyDesign.EnterBorder;
            button.SetValue(SoftKeyKeyDesign.EdgeBrushProperty, SoftKeyKeyDesign.EnterShadow);
            button.SetValue(SoftKeyKeyDesign.KeyDarkSurfaceProperty, true);
        }
        else if (k.Label == "Esc" && accentEsc)
        {
            button.Background = SoftKeyKeyDesign.EscFace;
            button.Foreground = Brushes.White;
            button.BorderBrush = SoftKeyKeyDesign.EscBorder;
            button.SetValue(SoftKeyKeyDesign.EdgeBrushProperty, SoftKeyKeyDesign.EscSkirt);
            button.SetValue(SoftKeyKeyDesign.KeyDarkSurfaceProperty, true);
        }
    }

    static void ApplyArrowKeyIcon(Button button, string label)
    {
        (double rotation, string name) = label switch
        {
            "←" => (-90, "Vänsterpil"),
            "→" => (90, "Högerpil"),
            "↓" => (180, "Nedåtpil"),
            _ => (0, "Uppåtpil")
        };
        var arrow = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M 3.5,10 L 10,3.5 16.5,10 M 10,3.5 L 10,17"),
            StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
            RenderTransform = new RotateTransform(rotation, 10, 10)
        };
        arrow.SetBinding(System.Windows.Shapes.Shape.StrokeProperty, new System.Windows.Data.Binding("Foreground")
        {
            RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(Button), 1)
        });
        var canvas = new Canvas { Width = 20, Height = 20, Children = { arrow } };
        button.Content = new Viewbox { Width = 20, Height = 20, Child = canvas, IsHitTestVisible = false };
        button.ToolTip = name;
        System.Windows.Automation.AutomationProperties.SetName(button, name);
    }

    static readonly Geometry WindowsFlagGlyph = FrozenGeometry(
        "M 1.2,3.4 L 7.3,2.5 V 7.4 H 1.2 Z M 1.2,8.6 H 7.3 V 13.5 L 1.2,12.6 Z " +
        "M 8.6,2.3 L 15,1.3 V 7.4 H 8.6 Z M 8.6,8.6 H 15 V 14.7 L 8.6,13.7 Z");

    static Viewbox WindowsLogo()
    {
        var icon = new System.Windows.Shapes.Path
        {
            Data = WindowsFlagGlyph,
            Stretch = Stretch.Uniform,
            Width = 15,
            Height = 15,
            IsHitTestVisible = false
        };
        icon.SetBinding(System.Windows.Shapes.Shape.FillProperty, new System.Windows.Data.Binding("Foreground")
        {
            RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(Button), 1)
        });
        return new Viewbox
        {
            Width = 15,
            Height = 15,
            Stretch = Stretch.Uniform,
            Child = icon,
            IsHitTestVisible = false
        };
    }

    static readonly Geometry MenuKeyGlyph = FrozenGeometry(
        "M 4.8,2.2 H 11.2 Q 13.8,2.2 13.8,4.8 V 11.2 Q 13.8,13.8 11.2,13.8 H 4.8 Q 2.2,13.8 2.2,11.2 V 4.8 Q 2.2,2.2 4.8,2.2 Z " +
        "M 5.2,5.6 H 10.8 M 5.2,8.1 H 10.8 M 5.2,10.6 H 8.8");

    static Viewbox MenuKeyIcon()
    {
        var icon = new System.Windows.Shapes.Path
        {
            Data = MenuKeyGlyph,
            Stretch = Stretch.Uniform,
            StrokeThickness = 1.45, StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
            Width = 15, Height = 15, IsHitTestVisible = false
        };
        icon.SetBinding(System.Windows.Shapes.Shape.StrokeProperty, new System.Windows.Data.Binding("Foreground")
        {
            RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(Button), 1)
        });
        return new Viewbox { Width = 15, Height = 15, Stretch = Stretch.Uniform, Child = icon, IsHitTestVisible = false };
    }

    static Viewbox BackspaceKeyIcon()
    {
        var icon = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M 7.5,2.5 H 19 Q 20.5,2.5 20.5,4 V 12 Q 20.5,13.5 19,13.5 H 7.5 Q 6.7,13.5 6.1,12.9 L 2.2,8.6 Q 1.7,8 2.2,7.4 L 6.1,3.1 Q 6.7,2.5 7.5,2.5 Z M 10.5,5.5 L 15.5,10.5 M 15.5,5.5 L 10.5,10.5"),
            StrokeThickness = 1.55, StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
            Width = 22, Height = 16, IsHitTestVisible = false
        };
        icon.SetBinding(System.Windows.Shapes.Shape.StrokeProperty, new System.Windows.Data.Binding("Foreground")
        {
            RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(Button), 1)
        });
        return new Viewbox { Width = 22, Height = 16, Stretch = Stretch.Uniform, Child = icon, IsHitTestVisible = false };
    }

    static ControlTemplate KeyButtonTemplate(HorizontalAlignment contentAlignment = HorizontalAlignment.Center,
        double cornerRadius = 2, bool raised = false, bool tactile3D = false)
    {
        var template = new ControlTemplate(typeof(Button));
        System.Windows.Data.Binding TemplateBinding(string path) => new(path)
        {
            RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)
        };
        var border = new FrameworkElementFactory(tactile3D ? typeof(KeyCapBorder) : typeof(Border), "KeyFace");
        border.SetValue(Border.CornerRadiusProperty, tactile3D ? new CornerRadius(7) : raised ? SoftKeyKeyDesign.Radius : new CornerRadius(cornerRadius));
        border.SetValue(Border.SnapsToDevicePixelsProperty, true);
        border.SetBinding(Border.BackgroundProperty, TemplateBinding("Background"));
        border.SetBinding(Border.BorderBrushProperty, TemplateBinding("BorderBrush"));
        border.SetBinding(Border.BorderThicknessProperty, TemplateBinding("BorderThickness"));

        var content = new FrameworkElementFactory(typeof(ContentPresenter), "KeyLegendContent");
        content.SetBinding(ContentPresenter.ContentProperty, TemplateBinding("Content"));
        content.SetBinding(ContentPresenter.ContentTemplateProperty, TemplateBinding("ContentTemplate"));
        if (raised)
        {
            var fittedContent = new FrameworkElementFactory(typeof(KeyboardKeyLegend), "KeyLegend");
            fittedContent.SetBinding(KeyboardKeyLegend.RequestedFontSizeProperty, TemplateBinding("FontSize"));
            fittedContent.SetValue(Viewbox.StretchDirectionProperty, StretchDirection.DownOnly);
            fittedContent.SetBinding(VerticalAlignmentProperty, TemplateBinding("VerticalContentAlignment"));
            fittedContent.SetBinding(HorizontalAlignmentProperty, TemplateBinding("HorizontalContentAlignment"));
            fittedContent.SetBinding(MarginProperty, TemplateBinding("Padding"));
            content.SetValue(TextOptions.TextFormattingModeProperty, TextFormattingMode.Display);
            content.SetValue(TextOptions.TextRenderingModeProperty, TextRenderingMode.Grayscale);
            fittedContent.AppendChild(content);
            border.AppendChild(fittedContent);
            var surface = new FrameworkElementFactory(typeof(KeyboardKeySurface), "KeySurface");
            surface.SetValue(KeyboardKeySurface.InsetProperty, new TemplateBindingExtension(KeyboardKeySurface.InsetProperty));
            if (tactile3D) surface.SetValue(KeyboardKeySurface.Tactile3DProperty, true);
            var raisedSurface = tactile3D
                ? SoftKeyKeyDesign.RaisedTactile(border, surface)
                : SoftKeyKeyDesign.Raised(border, surface, edgeBrush: KeyShadow, dynamicEdge: true);
            var sheen = new FrameworkElementFactory(typeof(Border), "KeySheen");
            sheen.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            sheen.SetValue(FrameworkElement.MarginProperty, tactile3D ? new Thickness(1, 1, 1, 5) : new Thickness(1, 1, 1, 2));
            sheen.SetValue(Border.BorderThicknessProperty, new Thickness(0, 1, 0, 0));
            sheen.SetValue(Border.BackgroundProperty, tactile3D ? SoftKeyKeyDesign.KeyFaceDishLight : Brushes.Transparent);
            sheen.SetValue(Border.BorderBrushProperty, SoftKeyKeyDesign.KeySheenLightTopBorder);
            sheen.SetValue(IsHitTestVisibleProperty, false);
            sheen.SetValue(Border.SnapsToDevicePixelsProperty, true);
            raisedSurface.AppendChild(sheen);
            var legendsOverlay = new FrameworkElementFactory(typeof(Grid), "SecondaryLegendsOverlay");
            legendsOverlay.SetValue(FrameworkElement.MarginProperty, tactile3D ? new Thickness(1, 1, 1, 5) : new Thickness(1, 1, 1, 2));
            legendsOverlay.SetValue(UIElement.ClipToBoundsProperty, true);
            legendsOverlay.SetValue(IsHitTestVisibleProperty, false);
            legendsOverlay.SetValue(SnapsToDevicePixelsProperty, true);
            var topLeftLegend = new FrameworkElementFactory(typeof(TextBlock), "TopLeftLegend");
            topLeftLegend.SetValue(TextBlock.TextProperty, new TemplateBindingExtension(SoftKeyKeyDesign.TopLeftLegendProperty));
            topLeftLegend.SetValue(TextBlock.ForegroundProperty, new TemplateBindingExtension(SoftKeyKeyDesign.TopLeftLegendBrushProperty));
            topLeftLegend.SetValue(TextBlock.FontSizeProperty, new TemplateBindingExtension(SoftKeyKeyDesign.TopLeftLegendFontSizeProperty));
            topLeftLegend.SetValue(TextBlock.FontWeightProperty, new TemplateBindingExtension(SoftKeyKeyDesign.CornerLegendFontWeightProperty));
            topLeftLegend.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Left);
            topLeftLegend.SetValue(VerticalAlignmentProperty, VerticalAlignment.Top);
            topLeftLegend.SetValue(MarginProperty, new Thickness(3.5, 0.0, 0, 0));
            topLeftLegend.SetValue(TextOptions.TextFormattingModeProperty, TextFormattingMode.Display);
            topLeftLegend.SetValue(TextOptions.TextRenderingModeProperty, TextRenderingMode.Grayscale);
            legendsOverlay.AppendChild(topLeftLegend);
            var bottomRightLegend = new FrameworkElementFactory(typeof(TextBlock), "BottomRightLegend");
            bottomRightLegend.SetValue(TextBlock.TextProperty, new TemplateBindingExtension(SoftKeyKeyDesign.BottomRightLegendProperty));
            bottomRightLegend.SetValue(TextBlock.ForegroundProperty, new TemplateBindingExtension(SoftKeyKeyDesign.BottomRightLegendBrushProperty));
            bottomRightLegend.SetValue(TextBlock.FontSizeProperty, new TemplateBindingExtension(SoftKeyKeyDesign.BottomRightLegendFontSizeProperty));
            bottomRightLegend.SetValue(TextBlock.FontWeightProperty, new TemplateBindingExtension(SoftKeyKeyDesign.CornerLegendFontWeightProperty));
            bottomRightLegend.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Right);
            bottomRightLegend.SetValue(VerticalAlignmentProperty, VerticalAlignment.Bottom);
            bottomRightLegend.SetValue(MarginProperty, new Thickness(0, 0, 3.0, 1.0));
            bottomRightLegend.SetValue(TextOptions.TextFormattingModeProperty, TextFormattingMode.Display);
            bottomRightLegend.SetValue(TextOptions.TextRenderingModeProperty, TextRenderingMode.Grayscale);
            legendsOverlay.AppendChild(bottomRightLegend);
            raisedSurface.AppendChild(legendsOverlay);
            var indicator = new FrameworkElementFactory(typeof(Border), "KeyIndicator");
            indicator.SetValue(WidthProperty, 12.0);
            indicator.SetValue(Border.CornerRadiusProperty, new CornerRadius(0.75));
            indicator.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(SoftKeyKeyDesign.IndicatorBrushProperty));
            indicator.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            if (!tactile3D)
            {
                indicator.SetValue(HeightProperty, 2.0);
                indicator.SetValue(VerticalAlignmentProperty, VerticalAlignment.Bottom);
                indicator.SetValue(MarginProperty, new Thickness(0, 0, 0, 2.5));
            }
            indicator.SetValue(IsHitTestVisibleProperty, false);
            raisedSurface.AppendChild(indicator);
            if (tactile3D)
            {
                var homing = new FrameworkElementFactory(typeof(Border), "HomingBar");
                homing.SetValue(WidthProperty, 10.0);
                homing.SetValue(Border.CornerRadiusProperty, new CornerRadius(0.75));
                homing.SetValue(Border.BackgroundProperty, SoftKeyKeyDesign.HomingMark);
                homing.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
                homing.SetValue(VisibilityProperty, Visibility.Collapsed);
                homing.SetValue(IsHitTestVisibleProperty, false);
                raisedSurface.AppendChild(homing);
                // F/J share the indicator strip. Their resting mark must not cover the click feedback.
                var showHoming = new MultiTrigger();
                showHoming.Conditions.Add(new(SoftKeyKeyDesign.HomingKeyProperty, true));
                showHoming.Conditions.Add(new(SoftKeyKeyDesign.IndicatorBrushProperty, null));
                showHoming.Setters.Add(new Setter(VisibilityProperty, Visibility.Visible, "HomingBar"));
                template.Triggers.Add(showHoming);
            }
            var noTopLeft = new Trigger { Property = SoftKeyKeyDesign.TopLeftLegendProperty, Value = null };
            noTopLeft.Setters.Add(new Setter(VisibilityProperty, Visibility.Collapsed, "TopLeftLegend"));
            template.Triggers.Add(noTopLeft);
            var noBottomRight = new Trigger { Property = SoftKeyKeyDesign.BottomRightLegendProperty, Value = null };
            noBottomRight.Setters.Add(new Setter(VisibilityProperty, Visibility.Collapsed, "BottomRightLegend"));
            template.Triggers.Add(noBottomRight);
            foreach (string diag in new[] { "<", ">", "/", "\\" })
            {
                var smoothDiag = new Trigger { Property = ContentProperty, Value = diag };
                smoothDiag.Setters.Add(new Setter(TextOptions.TextFormattingModeProperty, TextFormattingMode.Ideal, "KeyLegendContent"));
                template.Triggers.Add(smoothDiag);
            }
            foreach (int mode in new[] { 1, 2 })
            {
                var shiftOnlyTrigger = new Trigger { Property = SoftKeyKeyDesign.CornerLegendLayoutModeProperty, Value = mode };
                shiftOnlyTrigger.Setters.Add(new Setter(HorizontalAlignmentProperty, HorizontalAlignment.Center, "KeyLegend"));
                shiftOnlyTrigger.Setters.Add(new Setter(VerticalAlignmentProperty, VerticalAlignment.Bottom, "KeyLegend"));
                shiftOnlyTrigger.Setters.Add(new Setter(MarginProperty, SoftKeyKeyDesign.ShiftOnlyPrimaryLegendMargin, "KeyLegend"));
                template.Triggers.Add(shiftOnlyTrigger);
            }
            var altGrOnlyTrigger = new Trigger { Property = SoftKeyKeyDesign.CornerLegendLayoutModeProperty, Value = 3 };
            altGrOnlyTrigger.Setters.Add(new Setter(RenderTransformProperty, SoftKeyKeyDesign.AltGrOnlyPrimaryShift, "KeyLegend"));
            template.Triggers.Add(altGrOnlyTrigger);
            foreach (int mode in new[] { 4, 5 })
            {
                var bothCornersTrigger = new Trigger { Property = SoftKeyKeyDesign.CornerLegendLayoutModeProperty, Value = mode };
                bothCornersTrigger.Setters.Add(new Setter(HorizontalAlignmentProperty, HorizontalAlignment.Left, "KeyLegend"));
                bothCornersTrigger.Setters.Add(new Setter(VerticalAlignmentProperty, VerticalAlignment.Bottom, "KeyLegend"));
                bothCornersTrigger.Setters.Add(new Setter(MarginProperty, SoftKeyKeyDesign.IsoPrimaryLegendMargin, "KeyLegend"));
                template.Triggers.Add(bothCornersTrigger);
            }
            foreach (string symbol in new[] { "@", "~" })
            {
                foreach (bool top in new[] { true, false })
                {
                    var target = top ? "TopLeftLegend" : "BottomRightLegend";
                    var readable = new Trigger { Property = top ? SoftKeyKeyDesign.TopLeftLegendProperty
                        : SoftKeyKeyDesign.BottomRightLegendProperty, Value = symbol };
                    readable.Setters.Add(new Setter(TextBlock.FontWeightProperty,
                        symbol == "@" ? FontWeights.SemiBold : FontWeights.Bold, target));
                    if (symbol == "~")
                        readable.Setters.Add(new Setter(TextBlock.FontFamilyProperty, SoftKeyKeyDesign.TildeFont, target));
                    readable.Setters.Add(new Setter(MarginProperty, top
                        ? new Thickness(1, -1, 0, 0) : new Thickness(0, 0, 1, 1), target));
                    if (!top)
                    {
                        readable.Setters.Add(new Setter(MarginProperty, new Thickness(1.5, 0, 0, 0), "TopLeftLegend"));
                        readable.Setters.Add(new Setter(MarginProperty, new Thickness(3, 0, 2, 1), "KeyLegend"));
                    }
                    template.Triggers.Add(readable);
                }
            }
            var atAbove = new MultiTrigger();
            atAbove.Conditions.Add(new(SoftKeyKeyDesign.TopLeftLegendProperty, "@"));
            atAbove.Conditions.Add(new(SoftKeyKeyDesign.BottomRightLegendProperty, null));
            atAbove.Setters.Add(new Setter(MarginProperty, new Thickness(6, 0, 1, 1), "KeyLegend"));
            template.Triggers.Add(atAbove);
            var tilde = new Trigger { Property = ContentProperty, Value = "~" };
            tilde.Setters.Add(new Setter(FontFamilyProperty, SoftKeyKeyDesign.TildeFont));
            template.Triggers.Add(tilde);
            var indicatorInactive = new Trigger { Property = SoftKeyKeyDesign.IndicatorBrushProperty, Value = null };
            indicatorInactive.Setters.Add(new Setter(VisibilityProperty, Visibility.Collapsed, "KeyIndicator"));
            template.Triggers.Add(indicatorInactive);
            var defaultEdge = new Trigger { Property = SoftKeyKeyDesign.EdgeBrushProperty, Value = null };
            defaultEdge.Setters.Add(new Setter(Border.BackgroundProperty, SoftKeyKeyDesign.Shadow, "KeyEdge"));
            template.Triggers.Add(defaultEdge);
            var defaultTopLeftBrush = new Trigger { Property = SoftKeyKeyDesign.TopLeftLegendBrushProperty, Value = null };
            defaultTopLeftBrush.Setters.Add(new Setter(TextBlock.ForegroundProperty, SoftKeyKeyDesign.LetterCornerLegendStandard, "TopLeftLegend"));
            template.Triggers.Add(defaultTopLeftBrush);
            var defaultBottomRightBrush = new Trigger { Property = SoftKeyKeyDesign.BottomRightLegendBrushProperty, Value = null };
            defaultBottomRightBrush.Setters.Add(new Setter(TextBlock.ForegroundProperty, SoftKeyKeyDesign.LetterCornerLegendAltGrStandard, "BottomRightLegend"));
            template.Triggers.Add(defaultBottomRightBrush);
            if (!tactile3D)
            {
                var hoveredTrigger = new Trigger { Property = SoftKeyKeyDesign.KeyHoveredProperty, Value = true };
                hoveredTrigger.Setters.Add(new Setter(Border.BorderBrushProperty, SoftKeyKeyDesign.KeySheenHoverTopBorder, "KeySheen"));
                template.Triggers.Add(hoveredTrigger);
            }
            var darkSurfaceTrigger = new Trigger { Property = SoftKeyKeyDesign.KeyDarkSurfaceProperty, Value = true };
            darkSurfaceTrigger.Setters.Add(new Setter(Border.BorderBrushProperty, SoftKeyKeyDesign.KeySheenDarkTopBorder, "KeySheen"));
            if (tactile3D)
                darkSurfaceTrigger.Setters.Add(new Setter(Border.BackgroundProperty, SoftKeyKeyDesign.KeyFaceDishDark, "KeySheen"));
            template.Triggers.Add(darkSurfaceTrigger);
            var pressedTrigger = new Trigger { Property = SoftKeyKeyDesign.KeyPressedProperty, Value = true };
            if (tactile3D)
            {
                pressedTrigger.Setters.Add(new Setter(Border.BackgroundProperty, SoftKeyKeyDesign.KeyPressedCavity, "KeySheen"));
                pressedTrigger.Setters.Add(new Setter(Border.BorderBrushProperty, Brushes.Transparent, "KeySheen"));
            }
            else
            {
                pressedTrigger.Setters.Add(new Setter(MarginProperty, new Thickness(0, 1, 0, 0), "KeyFace"));
                pressedTrigger.Setters.Add(new Setter(MarginProperty, new Thickness(1, 2, 1, 1), "KeySheen"));
                pressedTrigger.Setters.Add(new Setter(MarginProperty, new Thickness(1, 2, 1, 1), "SecondaryLegendsOverlay"));
                pressedTrigger.Setters.Add(new Setter(MarginProperty, new Thickness(0, 0, 0, 1.5), "KeyIndicator"));
            }
            pressedTrigger.Setters.Add(new Setter(TextBlock.ForegroundProperty, SoftKeyKeyDesign.LetterKeyPressedText, "TopLeftLegend"));
            pressedTrigger.Setters.Add(new Setter(TextBlock.ForegroundProperty, SoftKeyKeyDesign.LetterKeyPressedText, "BottomRightLegend"));
            template.Triggers.Add(pressedTrigger);
            template.VisualTree = raisedSurface;
        }
        else
        {
            content.SetValue(HorizontalAlignmentProperty, contentAlignment);
            content.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            content.SetBinding(MarginProperty, TemplateBinding("Padding"));
            content.SetValue(TextOptions.TextFormattingModeProperty, TextFormattingMode.Display);
            content.SetValue(TextOptions.TextRenderingModeProperty, TextRenderingMode.Grayscale);
            border.AppendChild(content);
            template.VisualTree = border;
        }
        return template;
    }
}
