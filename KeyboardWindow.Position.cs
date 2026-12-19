using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

partial class KeyboardWindow
{
    readonly DispatcherTimer positionSaveTimer = new(DispatcherPriority.Background)
        { Interval = TimeSpan.FromMilliseconds(400) };
    bool positionTrackingReady, nativeWindowMove;
    long settingsSaveVersion;
    Task pendingPositionSave = Task.CompletedTask;

    bool displayRefreshQueued;
    void QueueDesktopDisplayRefresh()
    {
        if (displayRefreshQueued || !positionTrackingReady || Dispatcher.HasShutdownStarted) return;
        displayRefreshQueued = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
        {
            displayRefreshQueued = false;
            if (!IsVisible || desktopSessionSuspended || WindowState != WindowState.Normal) return;
            if (!nativeWindowMove && !mouseActions.IsWindowDragging) ApplyKeyboardEdges();
            UpdateDragKeyHostLocations();
            if (keyboardKeyGrid?.ActualHeight > 0) ScaleText(keyboardKeyGrid);
            InvalidateIdleDwellPoint();
        }));
    }

    void InitializePositionTracking()
    {
        LocationChanged += (_, _) =>
        {
            InvalidateIdleDwellPoint();
            RememberWindowPosition(this);
            RefreshKeyboardMoveDestination();
            PositionEmojiPicker();
        };
        positionSaveTimer.Tick += (_, _) =>
        {
            // Save after the move, never flush files while the pointer is moving a window.
            if (mouseActions.IsWindowDragging || manualDragKeyMove || nativeWindowMove) return;
            positionSaveTimer.Stop();
            CaptureWindowPositions();
            pendingPositionSave = WriteSettingsInBackground();
        };
    }

    void SavePositionInBackground()
    {
        CaptureWindowPositions();
        pendingPositionSave = WriteSettingsInBackground(reportFailure: true);
    }

    async Task WriteSettingsInBackground(bool reportFailure = false)
    {
        if (secureMode || storage == null || settingsReadOnly) return;
        var snapshot = cfg.Clone();
        long version = Interlocked.Increment(ref settingsSaveVersion);
        bool saved = await Task.Run(() => WriteSettings(snapshot, version)).ConfigureAwait(false);
        if (!reportFailure || saved || Dispatcher.HasShutdownStarted || version != Volatile.Read(ref settingsSaveVersion)) return;
        // A native move-loop exit can arrive without a dispatcher synchronization context.
        _ = Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
        {
            if (IsLoaded && !desktopSessionSuspended && version == Volatile.Read(ref settingsSaveVersion))
                ShowStatusMessage("Kunde inte spara inställningarna");
        }));
    }

    bool WriteCurrentSettings() => WriteSettings(cfg, Interlocked.Increment(ref settingsSaveVersion));

    bool WriteSettings(Settings snapshot, long version)
    {
        if (settingsReadOnly) return false;
        lock (storageWriteLock)
        {
            // A delayed position snapshot must not overwrite a newer save, such as an undock.
            return version == Volatile.Read(ref settingsSaveVersion) && storage.Save("settings.json", snapshot);
        }
    }

    void RestoreKeyboardPosition()
    {
        if (!WindowPositioning.Restore(new WindowInteropHelper(this).Handle, cfg.KeyboardPosition))
        {
            var area = SystemParameters.WorkArea;
            Left = area.Left + (area.Width - ActualWidth) / 2;
            Top = area.Bottom - ActualHeight;
        }
        ApplyKeyboardEdges();
    }

    void RememberWindowPosition(Window window)
    {
        if (window == this && bottomPreview != null) return;
        if (desktopSessionSuspended || !positionTrackingReady || changingKeyboardHeader
            || window?.IsVisible != true || window.WindowState != WindowState.Normal) return;
        if (window == dragKeyWin && (cfg.DragKeyPlacement != DragKeyPlacement.Floating || !hasFloatingDragKeyPosition)) return;
        var position = WindowPositioning.Capture(new WindowInteropHelper(window).Handle);
        if (position == null) return;
        if (window == this && KeyboardHeaderHidden
            && Native.GetWindowRect(new WindowInteropHelper(this).Handle, out var compact))
        {
            double scale = PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M22;
            int change = (int)Math.Round(hiddenHeaderHeight * scale);
            position = new WindowPosition(position.X, AdjustKeyboardHeight(compact, change).Top);
        }
        var previous = window == this ? cfg.KeyboardPosition : cfg.DragKeyPosition;
        if (position == previous) return;
        if (window == this) cfg.KeyboardPosition = position;
        else cfg.DragKeyPosition = position;
        positionSaveTimer.Stop();
        positionSaveTimer.Start();
    }

    void CaptureWindowPositions()
    {
        RememberWindowPosition(this);
        RememberWindowPosition(dragKeyWin);
        positionSaveTimer.Stop();
    }
}
