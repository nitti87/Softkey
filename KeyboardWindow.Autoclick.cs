using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;

// Autoklick (dwell-klick) och Jitter Box.
// The same timer also watches the resume button while AutoClick is off.
partial class KeyboardWindow
{
    const uint EventSystemForeground = 0x0003;
    const uint EventSystemMinimizeEnd = 0x0017;
    const uint EventObjectShow = 0x8002;
    const uint WinEventOutOfContext = 0x0000;
    const uint WinEventSkipOwnProcess = 0x0002;

    readonly DwellTracker dwellTracker = new();
    bool calibrationInputCaptured;
    bool inputRecoveryPending;
    bool secureDesktopInactive;
    const string InputRecoveryStatus = "SoftKey återställer inmatningen…";
    IntPtr foregroundEventHook, minimizeEndEventHook, windowShowEventHook;
    WinEventProc topmostEventProc;
    bool topmostReassertQueued;
    (int X, int Y)? idleNoTargetPoint;
    bool idleNoTargetAutoClick;

    void InvalidateIdleDwellPoint() => idleNoTargetPoint = null;

    bool IsKeyboardActivitySuspended => desktopSessionSuspended || (secureMode && secureDesktopInactive);

    delegate void WinEventProc(IntPtr hook, uint eventType, IntPtr window, int objectId,
        int childId, uint eventThread, uint eventTime);

    [DllImport("user32.dll", SetLastError = true)]
    static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr module,
        WinEventProc callback, uint processId, uint threadId, uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);

    void StartTopmostEnforcement()
    {
        if (IsKeyboardActivitySuspended || !cfg.AlwaysOnTop) return;
        if (!IsKeyboardLayoutSaving) Native.KeepOnTop(new WindowInteropHelper(this).Handle);

        topmostEventProc ??= OnTopmostWindowEvent;
        const uint hookFlags = WinEventOutOfContext | WinEventSkipOwnProcess;
        if (foregroundEventHook == IntPtr.Zero)
            foregroundEventHook = SetWinEventHook(EventSystemForeground, EventSystemForeground,
                IntPtr.Zero, topmostEventProc, 0, 0, hookFlags);
        if (minimizeEndEventHook == IntPtr.Zero)
            minimizeEndEventHook = SetWinEventHook(EventSystemMinimizeEnd, EventSystemMinimizeEnd,
                IntPtr.Zero, topmostEventProc, 0, 0, hookFlags);
        if (windowShowEventHook == IntPtr.Zero)
            windowShowEventHook = SetWinEventHook(EventObjectShow, EventObjectShow,
                IntPtr.Zero, topmostEventProc, 0, 0, hookFlags);

        bool allHooksActive = foregroundEventHook != IntPtr.Zero
            && minimizeEndEventHook != IntPtr.Zero
            && windowShowEventHook != IntPtr.Zero;
        topmostTimer.Interval = TimeSpan.FromMilliseconds(allHooksActive ? 1500 : 250);
        topmostTimer.Start();
    }

    void StopTopmostEnforcement()
    {
        topmostTimer.Stop();
        if (foregroundEventHook != IntPtr.Zero) UnhookWinEvent(foregroundEventHook);
        if (minimizeEndEventHook != IntPtr.Zero) UnhookWinEvent(minimizeEndEventHook);
        if (windowShowEventHook != IntPtr.Zero) UnhookWinEvent(windowShowEventHook);
        foregroundEventHook = minimizeEndEventHook = windowShowEventHook = IntPtr.Zero;
    }

    void OnTopmostWindowEvent(IntPtr hook, uint eventType, IntPtr window, int objectId,
        int childId, uint eventThread, uint eventTime)
    {
        try
        {
            if (IsKeyboardActivitySuspended || !cfg.AlwaysOnTop || window == IntPtr.Zero || Dispatcher.HasShutdownStarted) return;
            if (eventType == EventObjectShow && (objectId != 0 || childId != 0 || !Native.IsTopmost(window))) return;
            if (topmostReassertQueued) return;

            topmostReassertQueued = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                topmostReassertQueued = false;
                if (!IsKeyboardActivitySuspended && cfg.AlwaysOnTop && IsLoaded) KeepSoftKeyOnTop();
            }));
        }
        catch (Exception ex)
        {
            topmostReassertQueued = false;
            System.Diagnostics.Trace.WriteLine($"Window callback failed: {ex.GetType().Name}");
        }
    }

    void ApplyAutoclickSettings()
    {
        dwellTracker.SetMotionFilter(cfg.MotionFilter, cfg.CustomMotion);
        if (IsKeyboardActivitySuspended) { dwellTimer.Stop(); return; }
        dwellTracker.Reset();
        CancelMouseAction();
        mouseWin?.RefreshAutoClickState();
        UpdateDwellTimer();
        if (driftStatusTimer != null) _ = RefreshDriftStatusAsync();
    }

    static async Task SaveSignInAutoclickTimingAsync(AutoclickTimingSettings timing)
    {
        try { await StartupClient.ApplyAutoclickTimingAsync(timing); }
        catch (InvalidOperationException ex)
        {
            throw new InvalidOperationException($"Sparat för skrivbordet. {ex.Message}", ex);
        }
        catch (Exception ex) when (ex is OperationCanceledException or System.IO.IOException
            or UnauthorizedAccessException or System.ComponentModel.Win32Exception or System.Text.Json.JsonException)
        {
            throw new InvalidOperationException("Sparat för skrivbordet. Windows-inloggningen kunde inte uppdateras. Försök igen.", ex);
        }
    }

    void UpdateDwellTimer()
    {
        if (!IsKeyboardActivitySuspended && (inputRecoveryPending || cfg.AutoClick || mouseActions.HeldDragButton.HasValue
            || dragKeyWin?.IsVisible == true || IsDragKeyDocked || mouseWin?.IsVisible == true))
            dwellTimer.Start();
        else dwellTimer.Stop();
    }

    void Dwell(object s, EventArgs e)
    {
        if (!DwellDesktopActive())
        {
            mouseWin?.ResetDwellPreview();
            dwellTracker.Reset();
            return;
        }
        if (inputRecoveryPending)
        {
            ReleaseRecoveredInput();
            if (!inputRecoveryPending)
            {
                SuppressCurrentDwell();
                UpdateDwellTimer();
            }
            return;
        }
        if (secureMode)
        {
            SyncCapsLock();
            RefreshKeyboardLabels();
        }
        if (!cfg.AutoClick && mouseActions.HeldDragButton.HasValue && CancelMouseActionCore(false))
            UpdateDwellTimer();
        if (!TryReadDwellPointer(out var p))
        {
            if (mouseActions.IsWindowDragging) CancelMouseAction();
            mouseWin?.ResetDwellPreview();
            dwellTracker.Reset();
            return;
        }
        double now = DwellClock;
        if (dwellTracker.ResetIfPointerSamplesPaused(now)) mouseWin?.ResetDwellPreview();
        if (mouseWin?.Calibration is { IsVisible: true } calibration)
        {
            calibrationInputCaptured = true;
            calibration.UpdatePointer(p, now);
            dwellTracker.Reset();
            return;
        }
        if (calibrationInputCaptured)
        {
            calibrationInputCaptured = false;
            dwellTracker.Suppress(p.X, p.Y);
            return;
        }
        bool canStartDwell = dwellTracker.ObserveMovement(p.X, p.Y, cfg.JitterPx, now);
        if (mouseWin?.UpdateDwellPreview(p, now) == true)
        {
            dwellTracker.Reset();
            return;
        }
        if (!canStartDwell) return;
        if (!mouseActions.IsDragging && !mainWindowActionsLocked
            && idleNoTargetPoint == (p.X, p.Y) && idleNoTargetAutoClick == cfg.AutoClick)
            return;
        var target = GetDwellTarget(p);
        if (target == DwellTarget.None && (!cfg.AutoClick || Native.IsSoftKeyWindowAt(p)))
        {
            idleNoTargetPoint = (p.X, p.Y);
            idleNoTargetAutoClick = cfg.AutoClick;
            dwellTracker.Reset();
            return;
        }
        idleNoTargetPoint = null;
        TrackDwell(p, target, now);
    }

    bool DwellDesktopActive() => !IsKeyboardActivitySuspended && (!secureMode || inputDesktopActive());

    bool IsDwellTargetEnabled(DwellTarget target)
        => !inputRecoveryPending && target != DwellTarget.None && (cfg.AutoClick || target == DwellTarget.AutoClick);

    bool CanRepeatDwell(DwellTarget target)
        => cfg.Repeat && (target == DwellTarget.SoftKeyRepeat
            || (target == DwellTarget.External && mouseActions.Selected == MouseAction.Left));

    bool TryReadDwellPointer(out Native.POINT point)
    {
        var heldButton = mouseActions.HeldDragButton;
        return Native.GetCursorPos(out point)
            && (heldButton == MouseAction.Drag || !Native.LeftMouseButtonDown)
            && (heldButton == MouseAction.RightDrag || !Native.RightMouseButtonDown)
            && (heldButton == MouseAction.MiddleDrag || !Native.MiddleMouseButtonDown);
    }

    (IntPtr Active, IntPtr Focus) dwellTypingTarget;
    int dwellFocusVersion;

    bool ConfirmDwellFocus((IntPtr Active, IntPtr Focus) target, int version)
    {
        bool stable = dwellTypingTarget == target && dwellFocusVersion == version;
        dwellTypingTarget = target;
        dwellFocusVersion = version;
        if (!stable) dwellTracker.Reset();
        return stable;
    }

    void TrackDwell(Native.POINT point, DwellTarget target, double now)
    {
        if (!IsDwellTargetEnabled(target)) { dwellTracker.Reset(); return; }
        var window = target == DwellTarget.External ? Native.RootWindowAt(point) : Native.WindowFromPoint(point);
        if (window == IntPtr.Zero) { dwellTracker.Reset(); return; }
        bool localControl = target is DwellTarget.SoftKeyControl or DwellTarget.SoftKeyRepeat;
        var wordAnchor = CanSaveCurrentWord ? wordMenuAnchor : null;
        object control = localControl ? DesktopDwellTargets.FindLocal(point, wordAnchor)
            : target == DwellTarget.External ? window : null;
        if (control is ValueTuple<IntPtr, int> background && background.Item2 == Native.HtClient
            && background.Item1 == new WindowInteropHelper(this).Handle)
        {
            idleNoTargetPoint = (point.X, point.Y);
            idleNoTargetAutoClick = cfg.AutoClick;
            dwellTracker.Reset();
            return;
        }
        // A tab switch may retain both the key under the pointer and the keyboard layout.
        bool typingKey = !secureMode && control is ValueTuple<DependencyObject, object> { Item1: Button { Tag: KeyDef } };
        if (typingKey) ConfirmDwellFocus(readDesktopTypingTarget(), typingFocusEventVersion);
        bool repeat = CanRepeatDwell(target);
        if (!dwellTracker.Update(point.X, point.Y, target, now, cfg.DwellMs, cfg.JitterPx, repeat, control)) return;

        // Recheck the live pointer and target right before dispatching the click.
        if (!TryReadDwellPointer(out var current)
            || (target == DwellTarget.External ? Native.RootWindowAt(current) != window : !Native.IsWindowAt(current, window))
            || GetDwellTarget(current) != target
            || (target == DwellTarget.External && IsClickInsideSoftKey(window, new Point(current.X, current.Y)))
            || (localControl && !Equals(control, DesktopDwellTargets.FindLocal(current, wordAnchor))))
        {
            dwellTracker.Reset();
            return;
        }
        if (IsPrintableDwellControl(control) && !ConfirmDwellKeyboardLayout(ReadTypingLayout())) return;
        if (typingKey && !ConfirmDwellFocus(readDesktopTypingTarget(), typingFocusEventVersion)) return;
        double dispatchTime = DwellClock;
        if (dwellTracker.ResetIfPointerSamplesPaused(dispatchTime)) return;
        if (dwellTracker.Update(current.X, current.Y, target, dispatchTime, cfg.DwellMs, cfg.JitterPx, repeat, control))
            PerformDwell(target);
    }

    static bool IsPrintableDwellControl(object control)
        => control is ValueTuple<DependencyObject, object> { Item1: Button { Tag: KeyDef key } }
            && KeyboardLayout.IsPrintable(key);

    bool ConfirmDwellKeyboardLayout(IntPtr observedLayout)
    {
        if (observedLayout != IntPtr.Zero)
        {
            if (observedLayout == displayedKeyboardLayout) return true;
            ApplyKeyboardLabels(observedLayout);
            return false;
        }

        // Keep the legends but wait for a fresh dwell when the target can be read again.
        dwellTracker.Reset();
        return false;
    }

    void PerformDwell(DwellTarget target)
    {
        if (!DwellDesktopActive() || !IsDwellTargetEnabled(target)) { dwellTracker.Reset(); return; }
        dwellTracker.Complete(DwellClock, CanRepeatDwell(target));
        if (target == DwellTarget.AutoClick) ToggleAutoClick();
        else if (target == DwellTarget.RightClick) ToggleRightClick();
        else if (target == DwellTarget.DoubleClick) ToggleDoubleClick();
        else if (target == DwellTarget.Drag) ToggleDrag(MouseAction.Drag);
        else if (target == DwellTarget.RightDrag) ToggleDrag(MouseAction.RightDrag);
        else if (target == DwellTarget.MiddleDrag) ToggleDrag(MouseAction.MiddleDrag);
        else if (target == DwellTarget.ToggleKeyboard) ToggleKeyboardVisibility();
        else if (target == DwellTarget.ToggleKeyboardHeader) ToggleKeyboardHeader();
        else if (target == DwellTarget.MoveKeyboardEdge) MoveKeyboardToScreenEdge();
        else if (target == DwellTarget.CloseSoftKey)
        {
            // Open the modal prompt after the dwell timer has scheduled its next tick.
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(RequestCloseFromDragKey));
        }
        else if (WindowResizeGeometry.Edges(target) != WindowResizeEdges.None)
        {
            if (Native.GetCursorPos(out var point)) ReportInputResult(BeginWindowResize(WindowResizeGeometry.Edges(target), point));
        }
        else if (target == DwellTarget.UndockDragKey)
        {
            if (Native.GetCursorPos(out var point)) FloatDragKeyFromBackground(new Point(point.X, point.Y));
        }
        else if (target is DwellTarget.MoveKeyboard or DwellTarget.MoveDragKey or DwellTarget.MoveEmojiPicker)
        {
            if (Native.GetCursorPos(out var point))
                ReportInputResult(target == DwellTarget.MoveKeyboard
                    ? secureMode ? BeginSignInWindowDrag(point) : BeginWindowDrag(this, point)
                    : target == DwellTarget.MoveEmojiPicker
                        ? BeginWindowDrag(emojiPickerWin, point)
                        : BeginDragKeyMove(point));
        }
        else if (target is DwellTarget.External or DwellTarget.DragDrop)
        {
            bool changesMouseAction = target == DwellTarget.DragDrop || mouseActions.Selected != MouseAction.Left;
            ReportInputResult(mouseActions.IsWindowDragging ? FinishWindowDrag() : mouseActions.Perform());
            RefreshDragKey();
            if (changesMouseAction) SuppressCurrentDwell();
        }
        else ReportInputResult(Native.Click(0));
    }

    void KeepSoftKeyOnTop()
    {
        if (IsKeyboardActivitySuspended || !cfg.AlwaysOnTop || profileFilePickerOpen) return;
        bool keyboardVisible = IsVisible && WindowState != WindowState.Minimized;
        var keyboard = keyboardVisible ? new WindowInteropHelper(this).Handle : IntPtr.Zero;
        // During a save, keep the keyboard underneath its own cover and the dialogs.
        if (keyboardVisible && !IsKeyboardLayoutSaving && Native.NeedsTopmostRaise(keyboard))
            Native.KeepOnTop(keyboard);

        // Raise the keyboard first, then the mouse toolbar so SoftKey cannot cover DragKey.
        var belowMenu = keyboard;
        if (dragKeyWin?.IsVisible == true)
        {
            var dragKey = new WindowInteropHelper(dragKeyWin).Handle;
            if (Native.NeedsTopmostRaise(dragKey, keyboard)) Native.KeepOnTop(dragKey);
            belowMenu = dragKey;
        }
        if (!keyboardVisible || passwordVerification != null) return;

        Window dialog = UtilityDialog;
        if (dialog?.IsVisible == true)
        {
            var dialogHandle = new WindowInteropHelper(dialog).Handle;
            if (Native.NeedsTopmostRaise(dialogHandle, belowMenu)) Native.KeepOnTop(dialogHandle);
            belowMenu = dialogHandle;
        }

        if (wordListWin?.RemovalConfirmation?.IsVisible == true)
        {
            var confirmation = new WindowInteropHelper(wordListWin.RemovalConfirmation).Handle;
            if (Native.NeedsTopmostRaise(confirmation, belowMenu)) Native.KeepOnTop(confirmation);
            belowMenu = confirmation;
        }
        if (closeConfirmation?.IsVisible == true)
        {
            var confirmation = new WindowInteropHelper(closeConfirmation).Handle;
            if (Native.NeedsTopmostRaise(confirmation, belowMenu)) Native.KeepOnTop(confirmation);
            belowMenu = confirmation;
        }

        // Menyn har ett eget fönster. Låt den ligga still så länge den redan ligger rätt.
        if (menuPopup?.IsOpen == true && menuPanel != null
            && PresentationSource.FromVisual(menuPanel) is HwndSource menuSource
            && Native.NeedsTopmostRaise(menuSource.Handle, belowMenu))
            Native.KeepOnTop(menuSource.Handle);
    }

    internal void RecoverFromTransientError()
    {
        inputRecoveryPending = true;
        UpdateDwellTimer();
        // Keep each request registered until its continuation has finished.
        emailInsertion?.Cancel();
        passwordVerification?.Cancel();
        SuppressCurrentDwell();
        mouseWin?.ResetDwellPreview();
        ReleaseRecoveredInput();
        if (openMenu >= 0) CloseMenu();
        ClearFocusedSuggestions();
        ClearWordBuffer();
        checkingDisplayedWord = false;
        UpdateDwellTimer();
    }

    void ReleaseRecoveredInput()
    {
        bool mouseReleased = (!mouseActions.IsDragging && mouseActions.Selected == MouseAction.Left) || CancelMouseActionCore(false);
        bool keysReleased = held.Count == 0 || ReleaseHeldModifiersCore(false);
        inputRecoveryPending = !mouseReleased || !keysReleased;
        if (inputRecoveryPending && statusMessage != InputRecoveryStatus) ShowStatusMessage(InputRecoveryStatus);
        else if (!inputRecoveryPending && statusMessage == InputRecoveryStatus) ShowStatusMessage(null);
    }
}
