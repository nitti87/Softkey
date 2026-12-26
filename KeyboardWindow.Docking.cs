using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;

partial class KeyboardWindow
{
    const double MinMenuRowHeight = 30;
    Border dragKeyDockHost;
    FrameworkElement keyboardSurface;
    Grid dragKeyLayout, desktopHeaderBand;
    DragKeyDockPreview dragKeyDockPreview;
    DragKeyPlacement dragKeyPreviewPlacement;
    double dragKeyPreviewPosition;
    bool manualDragKeyMove;
    bool changingDragKeyDock;
    readonly record struct DockFrame(Native.RECT Bounds, double KeyHeight, Point LayoutOrigin, Size LayoutSize);
    DockFrame? bottomPreview;
    (DragKeyPlacement Placement, Native.RECT Original, Native.RECT Docked)? bottomReturn;
    bool hasFloatingDragKeyPosition;
    (Size Body, double ToolbarWidth, int FontPercent, bool HorizontalSuggestions, bool Emoji)? separateTopRow;

    bool IsDragKeyDocked => dragKeyDockHost?.Child != null;
    DragKeySize ToolbarSize => secureMode ? DragKeySize.SignInNormal : DragKeySize.FromSetting(cfg.SmallDragKeyIcons, cfg.DragKeyButtonGap, cfg.DragKeyGroupGap);
    double SignInToolbarScale => DragKeySize.SignInScale(secureMode && cfg.SmallDragKeyIcons);
    double ToolbarDockScale => dragKeyScale * SignInToolbarScale;
    // Keep the stored keyboard frame independent of the toolbar's display size.
    double DockWidth(DragKeyPlacement placement)
        => placement is DragKeyPlacement.Left or DragKeyPlacement.Right ? DragKeySize.Normal.SideWidth * SignInToolbarScale + DragKeyDocking.Gap : 0;
    double DockHeight(DragKeyPlacement placement)
        => placement is DragKeyPlacement.Top or DragKeyPlacement.Bottom ? DragKeySize.Normal.TopHeight * SignInToolbarScale + DragKeyDocking.Gap : 0;
    double SideDockHeight => secureMode ? ToolbarSize.TopHeight : ToolbarSize.SideHeight(cfg.RightDragEnabled, cfg.MiddleDragEnabled);

    UIElement BuildDesktopHeader(UIElement menu)
    {
        menuLayer.HorizontalAlignment = HorizontalAlignment.Left;
        menuLayer.VerticalAlignment = VerticalAlignment.Center;
        desktopHeaderBand = new Grid { Background = SoftKeyKeyDesign.ChassisSurface, Children = { menu } };
        ApplyDesktopMenuLayout(titleVisible: true);
        menuLayer.SizeChanged += (_, e) => { if (e.WidthChanged) UpdateDragKeyHostLocations(); };
        desktopHeaderBand.SizeChanged += (_, e) => { if (e.WidthChanged) UpdateDragKeyHostLocations(); };
        return desktopHeaderBand;
    }

    UIElement BuildDragKeyLayout(FrameworkElement keyboard)
    {
        keyboardSurface = keyboard;
        var layout = dragKeyLayout = new Grid();
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        resizePreview.Child = keyboard;
        Grid.SetRow(resizePreview, 1);
        Grid.SetColumn(resizePreview, 1);
        layout.Children.Add(resizePreview);
        dragKeyDockHost = new Border { Visibility = Visibility.Collapsed };
        layout.Children.Add(dragKeyDockHost);
        dragKeyDockPreview = new DragKeyDockPreview(secureMode);
        layout.Children.Add(dragKeyDockPreview);
        layout.SizeChanged += (_, _) => UpdateDragKeyHostLocations();
        return layout;
    }

    void UpdateDragKeyHostLocations()
    {
        if (IsDragKeyDocked) PlaceDragKeyHost(dragKeyDockHost, cfg.DragKeyPlacement, SavedDockPosition(cfg.DragKeyPlacement));
        if (dragKeyDockPreview?.IsVisible == true) PlaceDragKeyHost(dragKeyDockPreview, dragKeyPreviewPlacement, dragKeyPreviewPosition);
    }

    void ApplyDesktopMenuLayout(bool titleVisible)
    {
        desktopHeaderBand.Visibility = titleVisible || !cfg.MenuAboveDragKey ? Visibility.Visible : Visibility.Collapsed;
        UpdateDragKeyHostLocations();
    }

    double DesktopHeaderRowsHeight => desktopHeaderBand.ActualHeight + dragKeyLayout.RowDefinitions[0].ActualHeight;

    bool IsDesktopHeaderAt(Point screen)
        => IsPointInside(menuLayer, screen) || (IsDragKeyDocked && cfg.DragKeyPlacement == DragKeyPlacement.Top
            && dragKeyWin?.ContainsSurface(screen) == true);

    void PlaceDragKeyHost(FrameworkElement host, DragKeyPlacement placement, double position)
    {
        bool top = placement == DragKeyPlacement.Top;
        bool bottom = placement == DragKeyPlacement.Bottom;
        bool horizontal = top || bottom;
        if (secureMode && top && host == dragKeyDockHost)
        {
            PlaceSignInHeaderDock(host);
            return;
        }
        double offset = DragKeyDocking.Offset(placement, position, dragKeyLayout.RenderSize, ToolbarDockScale, ToolbarSize, SideDockHeight);
        double topLeft = DragKeyDocking.TopInset + offset;
        bool inHeader = false;
        if (top && !cfg.MenuAboveDragKey && desktopHeaderBand?.ActualWidth > 0)
        {
            double left = dragKeyLayout.TranslatePoint(default, desktopHeaderBand).X + topLeft;
            double menuEnd = menuLayer.ActualWidth + 12;
            double toolbarWidth = ToolbarSize.HorizontalWidth * ToolbarDockScale;
            double lastLeft = desktopHeaderBand.ActualWidth - DragKeyDocking.TopInset - toolbarWidth;
            // Moving the toolbar below the menu shortens the keys and can shrink
            // the menu. Don't move it straight back for the same frame and settings.
            var layout = (desktopBodyRoot.RenderSize, toolbarWidth, cfg.KeyFontSizePercent, IsHorizontalSuggestionPlacement, IsDesktopEmojiKeyActive);
            if (separateTopRow != layout) separateTopRow = null;
            if (host == dragKeyDockHost && host.Parent == desktopHeaderBand && lastLeft < menuEnd)
                separateTopRow = layout;
            inHeader = separateTopRow == null && lastLeft >= menuEnd;
            if (inHeader) topLeft = Math.Clamp(left, menuEnd, lastLeft);
        }
        var parent = inHeader ? desktopHeaderBand : dragKeyLayout;
        if (host.Parent is Grid current && current != parent)
        {
            current.Children.Remove(host);
            parent.Children.Add(host);
        }

        Grid.SetColumn(host, horizontal || placement == DragKeyPlacement.Left ? 0 : 2);
        Grid.SetRow(host, top ? 0 : bottom ? 2 : 1);
        Grid.SetColumnSpan(host, horizontal && !inHeader ? 3 : 1);
        host.Margin = top ? new Thickness(topLeft, 2, DragKeyDocking.TopInset, 2)
            : bottom ? new Thickness(topLeft, 4, DragKeyDocking.TopInset, 2)
            : placement == DragKeyPlacement.Left ? new Thickness(0, offset, 4, 0) : new Thickness(4, offset, 0, 0);
        host.HorizontalAlignment = HorizontalAlignment.Left;
        host.VerticalAlignment = inHeader ? VerticalAlignment.Center : bottom ? VerticalAlignment.Bottom : VerticalAlignment.Top;
    }

    void UpdateDragKeyDockPreview(Point screen)
    {
        Rect bounds;
        if (mouseActions.IsWindowDragging && draggedWindow == dragKeyWin)
        {
            int x = windowDragBounds.Left + (int)screen.X - windowDragPointer.X;
            int y = windowDragBounds.Top + (int)screen.Y - windowDragPointer.Y;
            var bounded = DragKeyScreenBounds.ConstrainToWorkArea(new Native.RECT { Left = x, Top = y,
                Right = x + windowDragBounds.Right - windowDragBounds.Left, Bottom = y + windowDragBounds.Bottom - windowDragBounds.Top });
            bounds = new Rect(bounded.Left, bounded.Top, bounded.Right - bounded.Left, bounded.Bottom - bounded.Top);
        }
        else if (dragKeyWin?.IsVisible == true && Native.GetWindowRect(new WindowInteropHelper(dragKeyWin).Handle, out var rect))
            bounds = new Rect(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top);
        else { ClearDragKeyDockPreview(); return; }
        PreviewDragKeyBounds(bounds);
    }

    void PreviewDragKeyBounds(Rect screenBounds)
    {
        bool moving = manualDragKeyMove || (mouseActions.IsWindowDragging && draggedWindow == dragKeyWin);
        var match = moving && !IsDragKeyDocked && !mainWindowActionsLocked
            ? DockMatchFor(screenBounds) : new DragKeyDockMatch(DragKeyPlacement.Floating, 0);
        var placement = match.Placement;
        if (placement == dragKeyPreviewPlacement && Math.Abs(match.Position - dragKeyPreviewPosition) < 0.000001) return;
        bool changedEdge = dragKeyPreviewPlacement != placement;
        if (changedEdge && bottomPreview != null) ClearDragKeyDockPreview();
        if (changedEdge && placement == DragKeyPlacement.Bottom)
        {
            // A previous preview on another edge must not affect the measured key height.
            dragKeyDockPreview.Visibility = Visibility.Collapsed;
            bottomPreview = MeasureDockFrame();
        }
        dragKeyPreviewPlacement = placement;
        if (changedEdge) RefreshDragKeyStatus();
        dragKeyPreviewPosition = match.Position;
        if (placement == DragKeyPlacement.Floating)
        {
            dragKeyDockPreview.Visibility = Visibility.Collapsed;
            return;
        }
        PlaceDragKeyHost(dragKeyDockPreview, placement, match.Position);
        dragKeyDockPreview.SetPlacement(placement);
        dragKeyDockPreview.SetDockScale(ToolbarDockScale);
        dragKeyDockPreview.Visibility = Visibility.Visible;
        if (changedEdge && bottomPreview is { } before) FitDockHeight(before);
    }

    void ClearDragKeyDockPreview()
    {
        dragKeyPreviewPlacement = DragKeyPlacement.Floating;
        RefreshDragKeyStatus();
        dragKeyPreviewPosition = 0;
        if (dragKeyDockPreview != null) dragKeyDockPreview.Visibility = Visibility.Collapsed;
        if (bottomPreview is { } before)
        {
            RestoreDockFrame(before.Bounds);
            bottomPreview = null;
        }
    }

    DockFrame? MeasureDockFrame()
    {
        if (secureMode || !IsVisible || WindowState != WindowState.Normal) return null;
        UpdateLayout();
        if (!Native.GetWindowRect(new WindowInteropHelper(this).Handle, out var bounds)) return null;
        return new DockFrame(bounds, keyboardKeyGrid.ActualHeight, dragKeyLayout.PointToScreen(default), dragKeyLayout.RenderSize);
    }

    bool RestoreDockFrame(Native.RECT bounds)
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (WindowState != WindowState.Normal || !Native.ResizeWithoutActivation(handle, bounds.Left, bounds.Top,
                bounds.Right - bounds.Left, bounds.Bottom - bounds.Top)) return false;
        UpdateLayout();
        RefreshDragKeyScale();
        UpdateLayout();
        return true;
    }

    void FitDockHeight(DockFrame before)
    {
        // The menu can share the top row and its font follows the keys. Measure the
        // actual deck after reflow instead of assuming a fixed toolbar height.
        UpdateLayout();
        var handle = new WindowInteropHelper(this).Handle;
        var scale = PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M22;
        for (int pass = 0; pass < 4; pass++)
        {
            int change = (int)Math.Round((before.KeyHeight - keyboardKeyGrid.ActualHeight) * scale);
            if (change == 0 || !Native.GetWindowRect(handle, out var current)) break;
            change = Math.Max(change, (int)Math.Ceiling(MinHeight * scale) - (current.Bottom - current.Top));
            var target = AdjustKeyboardHeight(current, change);
            if (target.Equals(current) || !RestoreDockFrame(target)) break;
        }
    }

    void SetDragKeyPlacement(DragKeyPlacement placement)
        => SetDragKeyPlacementAt(placement, SavedDockPosition(placement));

    double SavedDockPosition(DragKeyPlacement placement) => placement switch
    {
        DragKeyPlacement.Top => cfg.DragKeyTopPosition,
        DragKeyPlacement.Bottom => cfg.DragKeyBottomPosition,
        DragKeyPlacement.Left => cfg.DragKeyLeftPosition,
        DragKeyPlacement.Right => cfg.DragKeyRightPosition,
        _ => 0
    };

    bool SetDragKeyPlacementAt(DragKeyPlacement placement, double position, WindowPosition floatingOrigin = null)
    {
        if (desktopSessionSuspended || !Enum.IsDefined(placement) || mainWindowActionsLocked || changingDragKeyDock) return false;
        var returnPosition = dragKeyMoveStartPosition;
        // Committing a bottom preview keeps its expanded frame through cancellation
        // of the drag gesture. Other cancellations restore the original frame.
        var preview = placement == DragKeyPlacement.Bottom ? bottomPreview : null;
        if (preview != null) bottomPreview = null;
        if (!CancelMouseAction())
        {
            if (preview != null) bottomPreview = preview;
            return false;
        }
        CloseMenu();
        var previous = cfg.DragKeyPlacement;
        CaptureWindowPositions();
        if (previous == DragKeyPlacement.Floating && placement != DragKeyPlacement.Floating && returnPosition != null)
            cfg.DragKeyPosition = returnPosition;
        position = double.IsFinite(position) ? Math.Clamp(position, 0, 1) : 0;
        if (previous == placement && SavedDockPosition(placement) == position) { UpdateDragKeyPresentation(); return true; }
        if (placement == DragKeyPlacement.Top) cfg.DragKeyTopPosition = position;
        else if (placement == DragKeyPlacement.Bottom) cfg.DragKeyBottomPosition = position;
        else if (placement == DragKeyPlacement.Left) cfg.DragKeyLeftPosition = position;
        else if (placement == DragKeyPlacement.Right) cfg.DragKeyRightPosition = position;
        ChangeDragKeyPlacement(placement, floatingOrigin, preview, fromSettings: false);
        SavePositionInBackground();
        SuppressCurrentDwell();
        return true;
    }

    void ApplyDragKeyPlacementFromSettings(DragKeyPlacement placement)
    {
        if (desktopSessionSuspended || !Enum.IsDefined(placement) || changingDragKeyDock) return;
        if (cfg.DragKeyPlacement == placement && placement != DragKeyPlacement.Bottom)
        {
            ApplyDragKeyButtons();
            return;
        }
        if (cfg.DragKeyPlacement != placement) CaptureWindowPositions();
        ChangeDragKeyPlacement(placement, null, null, fromSettings: true);
    }

    void ChangeDragKeyPlacement(DragKeyPlacement placement, WindowPosition floatingOrigin, DockFrame? preview, bool fromSettings)
    {
        var previous = cfg.DragKeyPlacement;
        var before = preview ?? (previous == DragKeyPlacement.Bottom || placement == DragKeyPlacement.Bottom
            ? MeasureDockFrame() : null);
        changingDragKeyDock = true;
        try
        {
            cfg.DragKeyPlacement = placement;
            if (secureMode) UpdateKeyboardMinimumSize();
            if (previous != DragKeyPlacement.Floating && placement == DragKeyPlacement.Floating)
                hasFloatingDragKeyPosition = false;
            if (!fromSettings || previous != placement) UpdateDragKeyPresentation(floatingOrigin);
            if (fromSettings) ApplyDragKeyButtons();
            if (before is { } frame)
            {
                // A work-area limit can leave only part of the requested space.
                // Restore the exact previous bounds unless the user has since moved or resized.
                if (bottomReturn is not { } saved || saved.Placement != placement || !saved.Docked.Equals(frame.Bounds)
                    || !RestoreDockFrame(saved.Original))
                    FitDockHeight(frame);
                if (placement != DragKeyPlacement.Bottom) bottomReturn = null;
                else if (Native.GetWindowRect(new WindowInteropHelper(this).Handle, out var docked))
                {
                    if (previous != DragKeyPlacement.Bottom) bottomReturn = (previous, frame.Bounds, docked);
                    else if (bottomReturn is { } prior && prior.Docked.Equals(frame.Bounds))
                        bottomReturn = (prior.Placement, prior.Original, docked);
                }
            }
            cfg.WindowWidth = Width - DockWidth(placement);
            cfg.WindowHeight = Height + hiddenHeaderHeight - DockHeight(placement);
        }
        finally { changingDragKeyDock = false; }
        if (before != null) RememberDesktopKeyboardArea();
    }

    void UpdateDragKeyPresentation(WindowPosition floatingOrigin = null)
    {
        if (desktopSessionSuspended || dragKeyWin == null || dragKeyDockHost == null) return;
        ClearDragKeyDockPreview();
        bool docked = !keyboardHidden && cfg.DragKeyPlacement != DragKeyPlacement.Floating && WindowState != WindowState.Minimized;
        // One shared visual tree: buttons are reparented, never duplicated or recreated.
        dragKeyDockHost.Child = null;
        dragKeyWin.Content = null;
        dragKeyDockHost.Visibility = Visibility.Collapsed;
        dragKeyWin.SetDockLayout(docked, docked && cfg.DragKeyPlacement is DragKeyPlacement.Left or DragKeyPlacement.Right);
        dragKeyWin.SetDockScale(dragKeyScale);
        if (docked)
        {
            if (dragKeyWin.IsVisible)
            {
                hasFloatingDragKeyPosition = true;
                dragKeyWin.Hide();
            }
            PlaceDragKeyHost(dragKeyDockHost, cfg.DragKeyPlacement, SavedDockPosition(cfg.DragKeyPlacement));
            dragKeyDockHost.Child = dragKeyWin.Surface;
            dragKeyDockHost.Visibility = Visibility.Visible;
        }
        else
        {
            dragKeyWin.Content = dragKeyWin.Surface;
            if (!hasFloatingDragKeyPosition)
            {
                // Move the hidden window first so the previous floating position cannot flash on screen.
                var toolbar = new WindowInteropHelper(dragKeyWin).EnsureHandle();
                if (!WindowPositioning.Restore(toolbar, floatingOrigin ?? cfg.DragKeyPosition))
                {
                    var area = SystemParameters.WorkArea;
                    dragKeyWin.Left = Math.Clamp(Left, area.Left, Math.Max(area.Left, area.Right - dragKeyWin.Width));
                    dragKeyWin.Top = Math.Max(area.Top, Top - dragKeyWin.Height - 8);
                }
                hasFloatingDragKeyPosition = true;
            }
            if (!dragKeyWin.IsVisible)
            {
                KeepDragKeyAboveKeyboard(beforeShowing: true);
                dragKeyWin.Show();
            }
            KeepDragKeyAboveKeyboard();
        }
        RefreshDragKey();
    }

    void FloatDragKey(Point screen)
    {
        if (!IsDragKeyDocked) return;
        Point local = dragKeyWin.Surface.PointFromScreen(screen);
        bool vertical = cfg.DragKeyPlacement is DragKeyPlacement.Left or DragKeyPlacement.Right;
        var size = ToolbarSize;
        double anchorY = vertical && local.Y >= size.TitleHeight ? size.TitleHeight / 2
            : Math.Clamp(local.Y, 1, size.FloatingHeight - 1);
        // Preserve the grab point when the gently scaled dock returns to its unscaled floating form.
        var toDevice = PresentationSource.FromVisual(dragKeyWin.Surface).CompositionTarget.TransformToDevice;
        Vector anchor = toDevice.Transform(new Vector(Math.Clamp(local.X, 1, size.HorizontalWidth - 1), anchorY) * SignInToolbarScale);
        var origin = new WindowPosition((int)(screen.X - anchor.X), (int)(screen.Y - anchor.Y));
        SetDragKeyPlacementAt(DragKeyPlacement.Floating, 0, origin);
    }

    bool BeginDragKeyMove(Native.POINT point)
    {
        if (!cfg.AutoClick || mainWindowActionsLocked || mouseActions.IsDragging
            || !mouseActions.IsDragSelected) return false;
        var action = mouseActions.Selected;
        var returnPosition = IsDragKeyDocked ? cfg.DragKeyPosition : null;
        FloatDragKey(new Point(point.X, point.Y));
        if (mouseActions.Selected != action) mouseActions.Select(action);
        bool started = BeginWindowDrag(dragKeyWin, point);
        if (started && returnPosition != null) dragKeyMoveStartPosition = returnPosition;
        return started;
    }

    void MoveDragKeyWithMouse(Point screen)
    {
        if (mainWindowActionsLocked || !CancelMouseAction()) return;
        CloseMenu();
        var returnPosition = IsDragKeyDocked ? cfg.DragKeyPosition
            : WindowPositioning.Capture(new WindowInteropHelper(dragKeyWin).Handle);
        FloatDragKey(screen);
        dragKeyMoveStartPosition = returnPosition;
        manualDragKeyMove = true;
        try
        {
            UpdateDragKeyDockPreview(screen);
            dragKeyWin.DragMove();
            TryDockDragKey();
        }
        finally { manualDragKeyMove = false; dragKeyMoveStartPosition = null; ClearDragKeyDockPreview(); }
        if (!IsDragKeyDocked) SavePositionInBackground();
        SuppressCurrentDwell();
    }

    void FloatDragKeyFromBackground(Point screen)
    {
        if (!IsDragKeyDocked || mainWindowActionsLocked || !CancelMouseAction()) return;
        CloseMenu();
        SetDragKeyPlacement(DragKeyPlacement.Floating);
        SuppressCurrentDwell();
    }

    bool FinishWindowDrag()
    {
        bool moveToolbar = mouseActions.IsWindowDragging && draggedWindow == dragKeyWin;
        bool movedEmoji = mouseActions.IsWindowDragging && draggedWindow == emojiPickerWin;
        bool movedWindow = mouseActions.IsWindowDragging;
        var placement = dragKeyPreviewPlacement;
        double position = dragKeyPreviewPosition;
        if (moveToolbar && placement != DragKeyPlacement.Floating && !mainWindowActionsLocked && !desktopSessionSuspended)
            return SetDragKeyPlacementAt(placement, position);
        bool released = CancelMouseAction();
        if (released && movedWindow && !movedEmoji) SavePositionInBackground();
        return released;
    }

    DragKeyDockMatch DockMatchFor(Rect screenBounds)
    {
        if (WindowState != WindowState.Normal || !IsVisible) return new(DragKeyPlacement.Floating, 0);
        // Keep the drop zones anchored while the preview moves the window upward.
        Vector shift = bottomPreview is { } frame ? dragKeyLayout.PointToScreen(default) - frame.LayoutOrigin : default;
        Point start = dragKeyLayout.PointFromScreen(screenBounds.TopLeft + shift);
        Point end = dragKeyLayout.PointFromScreen(screenBounds.BottomRight + shift);
        double headerHeight = desktopHeaderBand?.IsVisible == true
            ? desktopHeaderBand.ActualHeight + headerSpacing.ActualHeight : 0;
        var match = DragKeyDocking.Find(new Rect(start, end), bottomPreview?.LayoutSize ?? dragKeyLayout.RenderSize, dragKeyPreviewPlacement,
            ToolbarDockScale, ToolbarSize, SideDockHeight, headerHeight, allowBottom: !secureMode);
        // At the top of the screen the preview grows down. Accept a drop on the
        // newly visible row as well as on the original activation zone.
        if (bottomPreview != null && match.Placement == DragKeyPlacement.Floating)
        {
            var live = DragKeyDocking.Find(new Rect(dragKeyLayout.PointFromScreen(screenBounds.TopLeft),
                dragKeyLayout.PointFromScreen(screenBounds.BottomRight)), dragKeyLayout.RenderSize, dragKeyPreviewPlacement,
                ToolbarDockScale, ToolbarSize, SideDockHeight, headerHeight);
            if (live.Placement == DragKeyPlacement.Bottom) return live;
        }
        return match;
    }

    void TryDockDragKey()
    {
        if (IsDragKeyDocked || !Native.GetWindowRect(new WindowInteropHelper(dragKeyWin).Handle, out var bounds)) return;
        PreviewDragKeyBounds(new Rect(bounds.Left, bounds.Top, bounds.Right - bounds.Left, bounds.Bottom - bounds.Top));
        var placement = dragKeyPreviewPlacement;
        double position = dragKeyPreviewPosition;
        if (placement != DragKeyPlacement.Floating) SetDragKeyPlacementAt(placement, position);
    }
}
