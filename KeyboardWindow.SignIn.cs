using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

partial class KeyboardWindow
{
    const double SignInMoveGripHeight = 20;
    const double SignInActionHeight = 32, SignInCompactSpacing = 3, SignInCompactStatusHeight = 16;
    const double SignInParkedWidth = 168, SignInParkedHeight = 48;
    const int SignInCompactRows = 4;
    static readonly Geometry SignInFoldGlyph = FrozenGeometry("M 3,4 L 8,9 L 13,4 M 2,12.5 H 14");
    Border signInMoveGrip;
    UIElement signInStatus;
    Grid signInHeader, signInRoot, signInNavigation;
    Border signInParkedBar;
    Grid[] signInKeyRows;
    Button signInPage, signInBackspace, signInEnter, signInHide, signInShow, signInParkedAutoclick;
    bool adaptiveSignIn, signInCompact, signInSymbols, signInParked, signInFitQueued;
    KeyboardAreaSize? originalSignInKeyArea;
    KeyboardAreaSize? appliedSignInKeyboardArea;

    double AdaptiveSignInHeaderHeight => Math.Max(SignInActionHeight, DockHeight(cfg.DragKeyPlacement));

    internal void EnableAdaptiveSignInLayout() => adaptiveSignIn = secureMode;

    UIElement BuildSignInMoveGrip()
    {
        signInMoveGrip = new Border
        {
            Height = SignInMoveGripHeight, Background = WindowSurface, Cursor = Cursors.SizeAll,
            Child = new Border
            {
                Width = 32, Height = 3, CornerRadius = new CornerRadius(1.5),
                Background = SoftKeyKeyDesign.Shadow,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            }
        };
        System.Windows.Automation.AutomationProperties.SetName(signInMoveGrip, "Flytta tangentbordet");
        System.Windows.Automation.AutomationProperties.SetHelpText(signInMoveGrip,
            "Vila här för att flytta tangentbordet. Flytta pekaren och vila igen för att släppa.");
        signInMoveGrip.MouseLeftButtonDown += (_, e) =>
        {
            if (!inputDesktopActive() || !CancelMouseAction()) return;
            e.Handled = true;
            try { DragMove(); }
            finally { SuppressCurrentDwell(); }
        };
        var header = signInHeader = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(Col(1));
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(signInMoveGrip, 1);
        signInMoveGrip.VerticalAlignment = VerticalAlignment.Center;
        header.Children.Add(signInMoveGrip);
        signInPage = SignInAction("123 · F1–F12", ToggleSignInSymbols);
        var backspace = btn.Keys.Single(key => key.Label == "BkSp");
        var enter = btn.Keys.Single(key => key.Label == "Enter");
        signInBackspace = SignInAction("Backsteg", () => Press(backspace));
        signInEnter = SignInAction("Enter", () => Press(enter));
        signInHide = SignInIconAction("Fäll ihop tangentbordet", ToggleSignInParked);
        signInHide.Content = SignInGlyph(SignInFoldGlyph, signInHide.Foreground);
        AutomationProperties.SetHelpText(signInHide, "Frilägger inloggningsfältet.");
        Grid.SetColumn(signInPage, 2);
        Grid.SetColumn(signInBackspace, 3);
        Grid.SetColumn(signInEnter, 4);
        Grid.SetColumn(signInHide, 5);
        signInPage.Visibility = signInBackspace.Visibility = signInEnter.Visibility = signInHide.Visibility = Visibility.Collapsed;
        header.Children.Add(signInPage);
        header.Children.Add(signInBackspace);
        header.Children.Add(signInEnter);
        header.Children.Add(signInHide);
        return header;
    }

    UIElement WrapSignInLayout(Grid root, Grid keys, Grid navigation)
    {
        signInRoot = root;
        signInNavigation = navigation;
        signInKeyRows = keys.Children.OfType<Grid>().Where(child => child != navigation).ToArray();
        var outer = new Grid { Margin = root.Margin };
        root.Margin = new Thickness(0);
        outer.Children.Add(root);
        var actions = new Grid();
        actions.ColumnDefinitions.Add(Col(1));
        actions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        signInShow = SignInIconAction("Visa tangentbordet", ToggleSignInParked, primary: true);
        var showContent = new StackPanel { Orientation = Orientation.Horizontal, IsHitTestVisible = false };
        showContent.Children.Add(SignInGlyph(KeyboardOutlineGlyph, signInShow.Foreground));
        showContent.Children.Add(new TextBlock
        {
            Text = "Visa", FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(5, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center
        });
        signInShow.Content = showContent;
        signInParkedAutoclick = SignInIconAction("Autoklick", ToggleAutoClick);
        Grid.SetColumn(signInParkedAutoclick, 1);
        signInShow.Margin = new Thickness(0);
        actions.Children.Add(signInShow);
        actions.Children.Add(signInParkedAutoclick);
        signInParkedBar = new Border
        {
            Visibility = Visibility.Collapsed, Background = WindowSurface, BorderBrush = SoftKeyKeyDesign.Outline,
            BorderThickness = new Thickness(1), CornerRadius = SoftKeyKeyDesign.Radius,
            Margin = new Thickness(0, 3, 0, 3), Padding = new Thickness(4), Child = actions
        };
        outer.Children.Add(signInParkedBar);
        RefreshParkedSignInAutoclick();
        return outer;
    }

    static Button SignInIconAction(string name, Action action, bool primary = false)
    {
        var button = SignInAction(null, action, primary);
        button.MinWidth = 48;
        button.HorizontalContentAlignment = HorizontalAlignment.Center;
        button.Template = KeyTemplate;
        button.Margin = new Thickness(4, 0, 0, 0);
        AutomationProperties.SetName(button, name);
        return button;
    }

    static Path SignInGlyph(Geometry geometry, Brush stroke) => new()
    {
        Data = geometry, Stroke = stroke, Width = 16, Height = 16, Stretch = Stretch.Uniform,
        StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
        StrokeLineJoin = PenLineJoin.Round, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false
    };

    void RefreshParkedSignInAutoclick()
    {
        if (signInParkedAutoclick == null) return;
        string status = cfg.AutoClick ? "På" : "Av";
        if (AutomationProperties.GetItemStatus(signInParkedAutoclick) == status) return;
        var symbol = cfg.AutoClick ? DragKeySymbol.AutoClick : DragKeySymbol.AutoClickPaused;
        signInParkedAutoclick.Content = DragKeyButton.CreateSymbol(symbol, signIn: true);
        signInParkedAutoclick.SetValue(SoftKeyKeyDesign.IndicatorBrushProperty, cfg.AutoClick ? SoftKeyKeyDesign.SlateAccent : null);
        AutomationProperties.SetItemStatus(signInParkedAutoclick, status);
    }

    static Button SignInAction(string text, Action action, bool primary = false)
    {
        var button = SoftKeyButtonDesign.Action(text, primary, animateHover: false);
        button.Width = double.NaN;
        button.Height = SignInActionHeight;
        button.Margin = new Thickness(2, 0, 0, 0);
        button.Focusable = false;
        button.Click += (_, _) => action();
        return button;
    }

    void ToggleSignInSymbols()
    {
        if (!adaptiveSignIn || !signInCompact || signInParked || !inputDesktopActive()) return;
        signInSymbols = !signInSymbols;
        ApplySignInRows();
        SuppressCurrentDwell();
    }

    void ApplySignInRows()
    {
        for (int i = 0; i < signInKeyRows.Length; i++)
        {
            // Both compact pages keep Shift and the other modifiers. The fixed
            // header supplies Enter and Backspace while the key rows change.
            bool visible = !signInCompact || i >= 4 || (signInSymbols ? i < 2 : i is 2 or 3);
            signInKeyRows[i].Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            keyboardKeyGrid.RowDefinitions[i].Height = visible ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        }
        signInNavigation.RowDefinitions[^2].Height = new GridLength(signInCompact ? 0 : 7);
        signInNavigation.RowDefinitions[^1].Height = new GridLength(signInCompact ? 0 : 1, GridUnitType.Star);
        signInPage.Content = signInSymbols ? "ABC" : "123 · F1–F12";
    }

    bool IsSignInActionAt(Point screen) => adaptiveSignIn && (IsPointInside(signInPage, screen)
        || IsPointInside(signInHide, screen) || IsPointInside(signInShow, screen)
        || IsPointInside(signInBackspace, screen) || IsPointInside(signInEnter, screen));

    void PlaceSignInHeaderDock(FrameworkElement host)
    {
        if (host.Parent is Grid previous && previous != signInHeader)
        {
            previous.Children.Remove(host);
            signInHeader.Children.Add(host);
        }
        Grid.SetColumn(host, 0);
        Grid.SetRow(host, 0);
        Grid.SetColumnSpan(host, 1);
        host.Margin = new Thickness(0);
        host.HorizontalAlignment = HorizontalAlignment.Left;
        host.VerticalAlignment = VerticalAlignment.Center;
    }

    void SetAdaptiveSignInView(bool compact, bool parked)
    {
        signInCompact = compact;
        signInParked = parked;
        signInRoot.Visibility = parked ? Visibility.Collapsed : Visibility.Visible;
        signInParkedBar.Visibility = parked ? Visibility.Visible : Visibility.Collapsed;
        signInHide.Visibility = Visibility.Visible;
        signInPage.Visibility = signInBackspace.Visibility = signInEnter.Visibility = compact ? Visibility.Visible : Visibility.Collapsed;
        signInHeader.Height = AdaptiveSignInHeaderHeight;
        headerSpacing.Height = new GridLength(compact ? SignInCompactSpacing : SignInHeaderGap);
        signInRoot.RowDefinitions[3].Height = new GridLength(compact ? SignInCompactStatusHeight : StatusRowHeight);
        signInStatus.ClipToBounds = compact;
        ApplySignInRows();
        UpdateKeyboardMinimumSize();
        UpdateDragKeyHostLocations();
        UpdateLayout();
        RefreshDragKey();
    }

    void ToggleSignInParked()
    {
        if (!adaptiveSignIn || !inputDesktopActive() || !CancelMouseAction() || !ReleaseHeldModifiers()) return;
        ArrangeAdaptiveSignIn(reopen: signInParked, park: !signInParked);
        SuppressCurrentDwell();
    }

    void QueueAdaptiveSignInLayout()
    {
        if (!adaptiveSignIn || !positionTrackingReady || signInFitQueued) return;
        signInFitQueued = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
        {
            signInFitQueued = false;
            if (IsVisible) ArrangeAdaptiveSignIn();
        }));
    }

    internal void ArrangeAdaptiveSignIn(bool reopen = false, bool park = false, Native.RECT? workArea = null)
    {
        if (!adaptiveSignIn || !IsVisible) return;
        var handle = new WindowInteropHelper(this).Handle;
        if (!Native.GetWindowRect(handle, out var current)) return;
        Native.RECT area = workArea ?? default;
        if (!workArea.HasValue && !WindowPositioning.TryWorkArea(current, out area)) return;
        if (area.Right <= area.Left || area.Bottom <= area.Top) return;

        var screen = new Rect(area.Left, area.Top, area.Right - area.Left, area.Bottom - area.Top);
        var dpi = VisualTreeHelper.GetDpi(this);
        UpdateLayout();
        originalSignInKeyArea ??= CurrentKeyboardArea();
        var preferred = cfg.KeyboardArea ?? originalSignInKeyArea ?? new KeyboardAreaSize(566, 244);
        if (!park && (!signInParked || reopen))
        {
            SetAdaptiveSignInView(compact: false, parked: false);
            if (TryPlace(preferred.Height, reserveMiddle: true)) return;
            SetAdaptiveSignInView(compact: true, parked: false);
            double compactHeight = preferred.Height * SignInCompactRows / (double)KeyboardLayout.Rows.Length;
            if (TryPlace(compactHeight, reserveMiddle: true)) return;
            if (reopen)
            {
                // In the smallest modes, reopening must still let the user type
                // after selecting the Windows field with SoftKey parked.
                MinWidth = Math.Min(MinWidth, Math.Floor(screen.Width / dpi.DpiScaleX));
                MinHeight = Math.Min(MinHeight, Math.Floor(screen.Height / dpi.DpiScaleY));
                if (TryPlace(compactHeight, reserveMiddle: false)) return;
            }
        }

        SetAdaptiveSignInView(compact: true, parked: true);
        int width = (int)Math.Min(screen.Width, Math.Round(SignInParkedWidth * dpi.DpiScaleX));
        int height = (int)Math.Min(screen.Height, Math.Round(SignInParkedHeight * dpi.DpiScaleY));
        Resize(new Rect(screen.Right - width, screen.Bottom - height, width, height));

        bool TryPlace(double preferredHeight, bool reserveMiddle)
        {
            // Measure the fixed rows rather than subtracting the keys from a
            // frame that can still have the dimensions of the parked button.
            var margin = ((FrameworkElement)Content).Margin;
            double chromeWidth = margin.Left + margin.Right;
            double chromeHeight = margin.Top + margin.Bottom + signInHeader.Height + headerSpacing.Height.Value
                + signInRoot.RowDefinitions[3].Height.Value + dragKeyLayout.RowDefinitions[0].ActualHeight;
            var chrome = new Size(chromeWidth * dpi.DpiScaleX, chromeHeight * dpi.DpiScaleY);
            var keys = new Size(preferred.Width * dpi.DpiScaleX, preferredHeight * dpi.DpiScaleY);
            var minimum = new Size(Math.Ceiling(MinWidth * dpi.DpiScaleX), Math.Ceiling(MinHeight * dpi.DpiScaleY));
            var bounds = SignInPlacement.Fit(screen, keys, chrome, minimum, reserveMiddle);
            return !bounds.IsEmpty && Resize(bounds);
        }

        bool Resize(Rect bounds)
        {
            if (!Native.ResizeWithoutActivation(handle, (int)bounds.Left, (int)bounds.Top, (int)bounds.Width, (int)bounds.Height))
                return false;
            UpdateLayout();
            return true;
        }
    }

    void ApplySignInKeyboardArea(KeyboardAreaSize? size)
    {
        if (!secureMode || size is not { IsValid: true } target || appliedSignInKeyboardArea == target) return;
        if (FitSignInKeyboardArea(target)) appliedSignInKeyboardArea = target;
    }

    void ApplySignInDragKeySize(bool small, KeyboardAreaSize? savedArea)
    {
        if (!secureMode || cfg.SmallDragKeyIcons == small) return;
        var currentArea = CurrentKeyboardArea();
        cfg.SmallDragKeyIcons = small;
        if (adaptiveSignIn) signInHeader.Height = AdaptiveSignInHeaderHeight;
        UpdateKeyboardMinimumSize();
        ApplyDragKeyButtons();
        // Resizing DragKey should not undo a manual resize of the keys in this session.
        if ((savedArea == null || savedArea == appliedSignInKeyboardArea) && currentArea is { } area)
            FitSignInKeyboardArea(area);
        SuppressCurrentDwell();
    }

    bool FitSignInKeyboardArea(KeyboardAreaSize target)
    {
        UpdateLayout();
        if (keyboardKeyGrid.ActualWidth <= 0 || keyboardKeyGrid.ActualHeight <= 0) return false;
        var handle = new WindowInteropHelper(this).Handle;
        if (!Native.GetWindowRect(handle, out var current) || !WindowPositioning.TryWorkArea(current, out var area)) return false;

        var dpi = VisualTreeHelper.GetDpi(this);
        int oldWidth = current.Right - current.Left, oldHeight = current.Bottom - current.Top;
        int availableWidth = area.Right - area.Left, availableHeight = area.Bottom - area.Top;
        double frameWidth = Math.Max(0, oldWidth - keyboardKeyGrid.ActualWidth * dpi.DpiScaleX);
        double frameHeight = Math.Max(0, oldHeight - keyboardKeyGrid.ActualHeight * dpi.DpiScaleY);
        double keyWidth = target.Width * dpi.DpiScaleX, keyHeight = target.Height * dpi.DpiScaleY;
        double fit = Math.Clamp(Math.Min((availableWidth - frameWidth) / keyWidth, (availableHeight - frameHeight) / keyHeight), 0, 1);
        int width = Math.Min(availableWidth, Math.Max((int)Math.Ceiling(MinWidth * dpi.DpiScaleX), (int)Math.Round(frameWidth + keyWidth * fit)));
        int height = Math.Min(availableHeight, Math.Max((int)Math.Ceiling(MinHeight * dpi.DpiScaleY), (int)Math.Round(frameHeight + keyHeight * fit)));
        int left = Math.Clamp(current.Left + (oldWidth - width) / 2, area.Left, area.Right - width);
        int top = current.Top == area.Top ? area.Top : Math.Clamp(current.Bottom - height, area.Top, area.Bottom - height);

        // Keep AutoClick's current scale while fitting the key area around it.
        var previousReference = dragKeyReferenceSize;
        dragKeyReferenceSize = new Size(previousReference.Width * width / oldWidth, previousReference.Height * height / oldHeight);
        if (!Native.ResizeWithoutActivation(handle, left, top, width, height))
        {
            dragKeyReferenceSize = previousReference;
            return false;
        }
        UpdateLayout();
        return true;
    }

    bool IsSignInMoveAreaAt(Point screen)
    {
        if (!secureMode || signInMoveGrip?.IsVisible != true || PresentationSource.FromVisual(signInMoveGrip) == null) return false;
        Point local = signInMoveGrip.PointFromScreen(screen);
        return local.X >= 0 && local.Y >= 0 && local.X < signInMoveGrip.ActualWidth && local.Y < signInMoveGrip.ActualHeight;
    }

    bool BeginSignInWindowDrag(Native.POINT point)
    {
        if (!secureMode || !inputDesktopActive() || !cfg.AutoClick || mainWindowActionsLocked || !CancelMouseAction()) return false;
        // Reuse the existing own-window move. No Windows mouse button is held or injected.
        mouseActions.Select(MouseAction.Drag);
        if (BeginWindowDrag(this, point)) return true;
        CancelMouseAction();
        return false;
    }

    internal void SetSecureDesktopActive(bool active)
    {
        if (!secureMode) return;
        bool shouldSuspend = !active;
        if (secureDesktopInactive == shouldSuspend)
        {
            if (active) RefreshSignInSettings();
            return;
        }
        secureDesktopInactive = shouldSuspend;
        if (shouldSuspend)
        {
            CancelMouseActionCore(false);
            ReleaseHeldModifiersCore(false);
            StopWindowDragTracking();
            dwellTracker.Reset();
            dwellTimer.Stop();
            StopTopmostEnforcement();
            DisposeMenuDismissHook();
            return;
        }
        RefreshSignInSettings();
        capsLockOn = lastSystemCapsLock = Native.CapsLockOn;
        RefreshKeyboardLabels();
        dwellTracker.Reset();
        SuppressCurrentDwell();
        if (IsLoaded && cfg.AlwaysOnTop) StartTopmostEnforcement();
        UpdateDwellTimer();
        RefreshOutsideClickHook();
    }
}
