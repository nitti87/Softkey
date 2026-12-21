using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Runtime.InteropServices;

// The toolbar only displays state and raises actions. KeyboardWindow owns all click behaviour.
sealed class DragKeyWindow : Window
{
    public const string DisplayName = "Dragkey";
    public static readonly CornerRadius PanelCornerRadius = new(8);
    public const string LeftDragLabel = "Vänsterdrag", RightDragLabel = "Högerdrag", MiddleDragLabel = "Mittenknappsdrag";
    const string UndockLabel = "Avdocka " + DisplayName;
    const string PowerLabel = "Stäng SoftKey";
    const string KeyboardToTopLabel = "Flytta tangentbordet till överkanten";
    const string KeyboardToBottomLabel = "Flytta tangentbordet till nederkanten";
    readonly DragKeyButton autoClick;
    readonly DragKeyButton rightClick = new("Högerklick", DragKeySymbol.RightClick),
        doubleClick = new("Dubbelklick", DragKeySymbol.DoubleClick),
        drag = new(LeftDragLabel, DragKeySymbol.LeftDrag),
        rightDrag = new(RightDragLabel, DragKeySymbol.RightDrag) { Visibility = Visibility.Collapsed },
        middleDrag = new(MiddleDragLabel, DragKeySymbol.MiddleDrag) { Visibility = Visibility.Collapsed },
        keyboardToggle = new("Dölj tangentbordet", DragKeySymbol.Keyboard),
        headerToggle = new("Dölj titelrad", DragKeySymbol.WindowHeader),
        moveKeyboardEdge = new(KeyboardToTopLabel, DragKeySymbol.KeyboardToTop) { ToolTip = KeyboardToTopLabel },
        undock = new(UndockLabel, DragKeySymbol.Undock) { Visibility = Visibility.Collapsed },
        power = new(PowerLabel, DragKeySymbol.Power) { ToolTip = PowerLabel };
    readonly System.Windows.Shapes.Ellipse stateDot = new()
    {
        Width = 5, Height = 5, Margin = new Thickness(0, 0, 5, 0),
        VerticalAlignment = VerticalAlignment.Center
    };
    readonly TextBlock hiddenKeyboardStatus = new()
    {
        FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyKeyDesign.SlateAccentText,
        Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
        TextTrimming = TextTrimming.CharacterEllipsis, Visibility = Visibility.Collapsed
    };
    bool allowClose;
    readonly bool autoClickOnly;
    bool compactSignIn;
    double dockScale = 1;
    readonly Border title;
    readonly Border titleHoverOverlay;
    readonly DragKeyButtonGrid buttons;
    readonly UniformGrid grip;
    readonly System.Windows.Shapes.Ellipse[] gripDots = new System.Windows.Shapes.Ellipse[6];
    readonly Grid body;
    bool moveAreaHovered;
    DragKeyShadowWindow shadow;
    bool syncingShadow;
    DragKeySize size = DragKeySize.Normal;
    bool isSmall;
    int buttonGap = Settings.DefaultDragKeyButtonGap;
    int groupGap = Settings.DefaultDragKeyGroupGap;
    bool isDocked;
    bool dockedVertically;
    bool keyboardMovesToTop = true;
    string KeyboardMoveLabel => keyboardMovesToTop ? KeyboardToTopLabel : KeyboardToBottomLabel;
    Point? backgroundPress;
    public FrameworkElement Surface { get; }
    public string StatusText { get; private set; }
    public Action<Point> MoveTitle { get; set; }
    public Action<Rect> MovingBounds { get; set; }
    public Action<Point> FloatFromBackground { get; set; }

    public DragKeyWindow(Action toggleAutoClick, Action toggleRightClick, Action toggleDoubleClick, Action toggleDrag,
        bool autoClickOnly = false, Action toggleKeyboard = null, Action toggleHeader = null, Action toggleMiddleDrag = null,
        Action toggleRightDrag = null, Action requestClose = null, Action moveKeyboard = null)
    {
        this.autoClickOnly = autoClickOnly;
        if (autoClickOnly) size = DragKeySize.SignInNormal;
        autoClick = new DragKeyButton("AutoClick", DragKeySymbol.AutoClick, signIn: autoClickOnly);
        Title = DisplayName;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        ResizeMode = ResizeMode.NoResize;
        Width = size.HorizontalWidth;
        Height = size.FloatingHeight;
        SizeToContent = SizeToContent.Manual;
        ShowInTaskbar = ShowActivated = Focusable = false;
        FontFamily = new FontFamily("Segoe UI");
        Foreground = SoftKeyKeyDesign.PrimaryText;
        Background = Brushes.Transparent;
        UseLayoutRounding = SnapsToDevicePixels = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

        var titleContent = new Grid();
        titleContent.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        titleContent.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var titleLabel = new DockPanel();
        titleLabel.Children.Add(stateDot);
        titleLabel.Children.Add(new TextBlock
        {
            Text = DisplayName, FontSize = 10, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center
        });
        titleLabel.Children.Add(hiddenKeyboardStatus);
        titleContent.Children.Add(titleLabel);
        grip = new UniformGrid { Columns = 2, Rows = 3, Width = 8, Height = 10, Margin = new Thickness(12, 0, 0, 0) };
        for (int i = 0; i < 6; i++)
        {
            var dot = new System.Windows.Shapes.Ellipse { Width = 2, Height = 2, Fill = GripDotBrush };
            gripDots[i] = dot;
            grip.Children.Add(dot);
        }
        Grid.SetColumn(grip, 1);
        titleContent.Children.Add(grip);
        titleContent.Margin = new Thickness(6, 2, 6, 2);
        titleHoverOverlay = new Border
        {
            CornerRadius = new CornerRadius(7, 7, 0, 0),
            Background = FloatingTitleHoverOverlayBrush,
            Opacity = 0,
            IsHitTestVisible = false
        };
        var titleTopSheen = new Border
        {
            Height = 1,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(6, 0, 6, 0),
            Background = FloatingTopSheenBrush,
            IsHitTestVisible = false
        };
        var titleHost = new Grid();
        titleHost.Children.Add(titleHoverOverlay);
        titleHost.Children.Add(titleTopSheen);
        titleHost.Children.Add(titleContent);
        title = new Border
        {
            Height = size.TitleHeight, CornerRadius = new CornerRadius(7, 7, 0, 0),
            Background = SoftKeyKeyDesign.FunctionFace,
            BorderBrush = FloatingTitleDividerBrush, BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(0), Cursor = Cursors.SizeAll, Child = titleHost
        };
        buttons = new DragKeyButtonGrid
        {
            Columns = autoClickOnly ? 1 : 0, Rows = 1, Margin = size.PanelMargin,
            WindowControlsStart = autoClickOnly ? null : keyboardToggle
        };
        buttons.Children.Add(autoClick);
        if (!autoClickOnly)
        {
            buttons.Children.Add(rightClick);
            buttons.Children.Add(doubleClick);
            buttons.Children.Add(drag);
            buttons.Children.Add(rightDrag);
            buttons.Children.Add(middleDrag);
            buttons.Children.Add(keyboardToggle);
            buttons.Children.Add(headerToggle);
            buttons.Children.Add(moveKeyboardEdge);
            buttons.Children.Add(undock);
            buttons.Children.Add(power);
        }
        body = new Grid();
        body.RowDefinitions.Add(new RowDefinition { Height = new GridLength(size.TitleHeight) });
        body.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        body.Children.Add(title);
        Grid.SetRow(buttons, 1);
        body.Children.Add(buttons);
        Surface = new Border
        {
            Cursor = Cursors.SizeAll, CornerRadius = PanelCornerRadius,
            Background = SoftKeyKeyDesign.WindowSurface,
            BorderBrush = FloatingBorderBrush, BorderThickness = new Thickness(1), Child = body
        };
        Content = Surface;
        Surface.MouseEnter += (_, e) => UpdateMoveAreaHover(e.OriginalSource as DependencyObject);
        Surface.MouseLeave += (_, _) => { if (!backgroundPress.HasValue) SetMoveAreaHovered(false); };
        Surface.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (!BeginBackgroundPress(e.OriginalSource as DependencyObject,
                Surface.PointToScreen(e.GetPosition(Surface)), e.ClickCount)) return;
            if (backgroundPress.HasValue) Mouse.Capture(Surface, CaptureMode.SubTree);
            e.Handled = true;
        };
        Surface.PreviewMouseMove += (_, e) =>
        {
            UpdateMoveAreaHover(e.OriginalSource as DependencyObject);
            if (backgroundPress.HasValue && ContinueBackgroundPress(Surface.PointToScreen(e.GetPosition(Surface)),
                e.LeftButton == MouseButtonState.Pressed)) e.Handled = true;
        };
        Surface.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (!backgroundPress.HasValue) return;
            ClearBackgroundPress();
            e.Handled = true;
        };
        Surface.LostMouseCapture += (_, _) => { backgroundPress = null; if (!Surface.IsMouseOver) SetMoveAreaHovered(false); };
        autoClick.Click += (_, _) => toggleAutoClick();
        rightClick.Click += (_, _) => toggleRightClick();
        doubleClick.Click += (_, _) => toggleDoubleClick();
        drag.Click += (_, _) => toggleDrag();
        rightDrag.Click += (_, _) => toggleRightDrag?.Invoke();
        middleDrag.Click += (_, _) => toggleMiddleDrag?.Invoke();
        keyboardToggle.Click += (_, _) => toggleKeyboard?.Invoke();
        headerToggle.Click += (_, _) => toggleHeader?.Invoke();
        moveKeyboardEdge.Click += (_, _) => moveKeyboard?.Invoke();
        power.Click += (_, _) => requestClose?.Invoke();
        undock.Click += (_, _) => FloatFromBackground?.Invoke(undock.PointToScreen(new Point(undock.ActualWidth / 2, undock.ActualHeight / 2)));
        SourceInitialized += (_, _) =>
        {
            var handle = new WindowInteropHelper(this).Handle;
            Native.NoActivate(handle);
            HwndSource.FromHwnd(handle).AddHook(FilterWindowMessages);
        };
        SoftKeyTheme.Changed += OnThemeChanged;
        Loaded += (_, _) => { ApplyScreenBounds(); SyncShadow(); };
        IsVisibleChanged += (_, _) => SyncShadow();
        Closed += (_, _) =>
        {
            SoftKeyTheme.Changed -= OnThemeChanged;
            shadow?.Close();
            shadow = null;
        };
        // Keep the resume button available until SoftKey itself exits.
        Closing += (_, e) => e.Cancel = !allowClose;
    }

    [StructLayout(LayoutKind.Sequential)] struct WindowPositionChange
    {
        public IntPtr Window, InsertAfter;
        public int X, Y, Width, Height;
        public uint Flags;
    }

    IntPtr FilterWindowMessages(IntPtr window, int message, IntPtr wParam, IntPtr data, ref bool handled)
    {
        if (!isDocked && data != IntPtr.Zero)
        {
            if (message == 0x0216) // WM_MOVING: constrain the actual mouse-drag outline and docking preview.
            {
                var bounds = DragKeyScreenBounds.ConstrainToWorkArea(Marshal.PtrToStructure<Native.RECT>(data));
                Marshal.StructureToPtr(bounds, data, false);
                MovingBounds?.Invoke(new Rect(bounds.Left, bounds.Top, bounds.Right - bounds.Left, bounds.Bottom - bounds.Top));
                SyncShadow(bounds);
                handled = true;
                return new IntPtr(1);
            }
            if (message == 0x0046 && Native.GetWindowRect(window, out var current)) // WM_WINDOWPOSCHANGING
            {
                var change = Marshal.PtrToStructure<WindowPositionChange>(data);
                const uint NoSize = 1, NoMove = 2;
                if ((change.Flags & (NoSize | NoMove)) != (NoSize | NoMove))
                {
                    int x = (change.Flags & NoMove) != 0 ? current.Left : change.X;
                    int y = (change.Flags & NoMove) != 0 ? current.Top : change.Y;
                    int width = (change.Flags & NoSize) != 0 ? current.Right - current.Left : change.Width;
                    int height = (change.Flags & NoSize) != 0 ? current.Bottom - current.Top : change.Height;
                    if (width > 0 && height > 0)
                    {
                        var bounds = DragKeyScreenBounds.ConstrainToWorkArea(new Native.RECT { Left = x, Top = y,
                            Right = (int)Math.Min(int.MaxValue, (long)x + width), Bottom = (int)Math.Min(int.MaxValue, (long)y + height) });
                        if (bounds.Left != x || bounds.Top != y)
                        {
                            change.X = bounds.Left; change.Y = bounds.Top; change.Flags &= ~NoMove;
                        }
                        if (bounds.Right - bounds.Left != width || bounds.Bottom - bounds.Top != height)
                        {
                            change.Width = bounds.Right - bounds.Left; change.Height = bounds.Bottom - bounds.Top; change.Flags &= ~NoSize;
                        }
                        Marshal.StructureToPtr(change, data, false);
                    }
                }
            }
        }
        if (message == 0x0047) SyncShadow(); // WM_WINDOWPOSCHANGED
        if (message is 0x007E or 0x001A or 0x02E0) // Display/work-area changes can make the previous position unreachable.
            Dispatcher.BeginInvoke(new Action(ApplyScreenBounds));
        if (message != Native.WmMouseActivate) return IntPtr.Zero;
        handled = true;
        return new IntPtr(Native.MaNoActivate);
    }

    void ApplyScreenBounds()
    {
        if (isDocked || !IsVisible) return;
        var window = new WindowInteropHelper(this).Handle;
        if (!Native.GetWindowRect(window, out var current)) return;
        var bounds = DragKeyScreenBounds.ConstrainToWorkArea(current);
        if (current.Left != bounds.Left || current.Top != bounds.Top || current.Right != bounds.Right || current.Bottom != bounds.Bottom)
            Native.ResizeWithoutActivation(window, bounds.Left, bounds.Top, bounds.Right - bounds.Left, bounds.Bottom - bounds.Top);
    }

    static readonly Brush FloatingBorderBrush = SoftKeyTheme.Paint(0xB0B3B2, 0x6A7B93);
    static readonly Brush FloatingHoverBorderBrush = SoftKeyTheme.Paint(0xB0B3B2, 0x72B2E4, ThemeInk.Accent);
    static readonly Brush FloatingTitleDividerBrush = SoftKeyTheme.Paint(Color.FromArgb(0, 0, 0, 0), SoftKeyTheme.Rgb(0x3F4A59));
    static readonly Brush FloatingTitleHoverDividerBrush = SoftKeyTheme.Paint(Color.FromArgb(0, 0, 0, 0), SoftKeyTheme.Rgb(0x4F6782), ThemeInk.Accent);
    static readonly Brush FloatingTitleHoverOverlayBrush = SoftKeyTheme.Paint(Color.FromArgb(0, 0, 0, 0), SoftKeyTheme.Rgb(0x27313E), ThemeInk.Accent);
    static readonly Brush FloatingTopSheenBrush = SoftKeyTheme.Paint(Color.FromArgb(0, 255, 255, 255), Color.FromArgb(0x18, 255, 255, 255));
    static readonly Brush GripDotBrush = SoftKeyTheme.Paint(0x9A958C, 0xBFCDE0);
    static readonly Brush GripDotHoverBrush = SoftKeyTheme.Paint(0x9A958C, 0x96D3FF, ThemeInk.Accent);
    static readonly Brush AccentFace = SoftKeyTheme.Paint(0xC5DDF0, 0x1F3B56, ThemeInk.Accent), AccentEdge = SoftKeyTheme.Paint(0x245982, 0x5C9ED4, ThemeInk.Accent);
    static readonly Brush ClickFace = SoftKeyTheme.Paint(0xD6E3EF, 0x223E58, ThemeInk.Accent), ClickEdge = SoftKeyTheme.Paint(0x385472, 0x72B8EE, ThemeInk.Accent);
    static readonly Brush DragFace = SoftKeyTheme.Paint(0xF3DFD2, 0x392C28), DragEdge = SoftKeyTheme.Paint(0x965030, 0xCE9370);
    static readonly Brush HeldDragFace = SoftKeyTheme.Paint(0xEBCCB3, 0x4E3830), PausedDot = SoftKeyTheme.Paint(0x948F86, 0x7A8798);
    static readonly Brush PausedFace = SoftKeyTheme.Paint(0xE4E1DA, 0x1B2028), PausedEdge = SoftKeyTheme.Paint(0xCCC8BE, 0x2E3540),
        PausedText = SoftKeyTheme.Paint(0x8C8880, 0x8D99A9);

    readonly record struct VisualState(bool Enabled, MouseAction Selected, bool Dragging, bool ActionsAvailable,
        string MovingWindow, bool Resizing, bool KeyboardHidden, bool HeaderHidden, bool Docked, bool MovesToTop);
    VisualState? renderedState;

    public void Refresh(bool enabled, MouseAction selected, bool dragging, bool actionsAvailable, string movingWindow = null,
        bool resizing = false, bool keyboardHidden = false, bool headerHidden = false)
    {
        var state = new VisualState(enabled, selected, dragging, actionsAvailable, movingWindow, resizing,
            keyboardHidden, headerHidden, isDocked, keyboardMovesToTop);
        if (renderedState == state) return;
        System.Windows.Automation.AutomationProperties.SetItemStatus(autoClick, enabled ? "På" : "Av");
        autoClick.ChangeSymbol(enabled ? DragKeySymbol.AutoClick : DragKeySymbol.AutoClickPaused);
        autoClick.Foreground = SoftKeyKeyDesign.SlateAccentText;
        autoClick.Background = enabled ? autoClick.RestingFace : SoftKeyKeyDesign.LetterFace;
        autoClick.BorderBrush = enabled ? (autoClickOnly ? SoftKeyKeyDesign.SlateOutline : AccentEdge) : PausedEdge;
        autoClick.SetValue(SoftKeyKeyDesign.IndicatorBrushProperty,
            enabled ? (autoClickOnly ? SoftKeyKeyDesign.SlateAccent : SoftKeyKeyDesign.KeyActiveIndicator) : null);
        bool rightArmed = selected == MouseAction.Right;
        bool doubleArmed = selected == MouseAction.Double;
        bool dragArmed = MouseActionState.IsDragAction(selected);
        SetAction(rightClick, "Högerklick", rightArmed, enabled && actionsAvailable && !dragging);
        SetAction(doubleClick, "Dubbelklick", doubleArmed, enabled && actionsAvailable && !dragging);
        RefreshDragButton(drag, LeftDragLabel, selected == MouseAction.Drag, dragging, enabled, actionsAvailable);
        RefreshDragButton(rightDrag, RightDragLabel, selected == MouseAction.RightDrag, dragging, enabled, actionsAvailable);
        RefreshDragButton(middleDrag, MiddleDragLabel, selected == MouseAction.MiddleDrag, dragging, enabled, actionsAvailable);
        SetAction(undock, UndockLabel, false, enabled && isDocked && actionsAvailable && !dragging);
        SetAction(power, PowerLabel, false, enabled && !autoClickOnly);
        string keyboardLabel = keyboardHidden ? "Visa tangentbordet" : "Dölj tangentbordet";
        SetAction(keyboardToggle, keyboardLabel, keyboardHidden, enabled && actionsAvailable && !dragging);
        System.Windows.Automation.AutomationProperties.SetName(keyboardToggle, keyboardLabel);
        System.Windows.Automation.AutomationProperties.SetItemStatus(keyboardToggle,
            !keyboardToggle.IsEnabled ? "Pausad" : keyboardHidden ? "Tangentbordet dolt" : "Tangentbordet synligt");
        System.Windows.Automation.AutomationProperties.SetHelpText(keyboardToggle, $"{keyboardLabel}. {DisplayName} finns kvar.");
        string headerLabel = headerHidden ? "Visa titelrad" : "Dölj titelrad";
        headerToggle.ChangeSymbol(headerHidden ? DragKeySymbol.WindowHeaderHidden : DragKeySymbol.WindowHeader);
        SetAction(headerToggle, headerLabel, headerHidden, enabled && actionsAvailable && !dragging && !keyboardHidden);
        SetAction(moveKeyboardEdge, KeyboardMoveLabel, false, enabled && actionsAvailable && !dragging && !keyboardHidden);
        headerToggle.ToolTip = headerLabel;
        System.Windows.Automation.AutomationProperties.SetName(headerToggle, headerLabel);
        System.Windows.Automation.AutomationProperties.SetItemStatus(headerToggle,
            !headerToggle.IsEnabled ? "Pausad" : headerHidden ? "Titelraden är dold" : "Titelraden visas");
        string description = resizing ? "Ändrar SoftKeys storlek. Vila med pekaren för att avsluta."
            : movingWindow != null ? "Flyttar " + movingWindow + ". Vila med pekaren för att släppa."
            : dragging ? "Flytta pekaren och vila för att släppa."
            : !enabled ? "Autoklick pausat. Vila på AutoClick för att fortsätta."
            : !actionsAvailable ? "Musval pausade medan en dialog är öppen."
            : dragArmed ? "Vila på ett objekt eller en namnlist för att flytta."
            : doubleArmed ? "Dubbelklick valt. Vila på målet för att klicka."
            : rightArmed ? "Högerklick valt. Vila på målet för att klicka."
            : "Vila med pekaren för att vänsterklicka.";
        System.Windows.Automation.AutomationProperties.SetHelpText(this, description);
        System.Windows.Automation.AutomationProperties.SetHelpText(Surface, description);
        StatusText = autoClickOnly ? null : !enabled ? "Autoklick pausat" : resizing ? "Ändrar storlek"
            : movingWindow != null ? "Flyttar · vila för att släppa" : dragging ? "Drag pågår · vila för att släppa"
            : !actionsAvailable ? null : selected switch
            {
                MouseAction.Right => "Högerklick valt",
                MouseAction.Double => "Dubbelklick valt",
                MouseAction.Drag => LeftDragLabel + " valt",
                MouseAction.RightDrag => RightDragLabel + " valt",
                MouseAction.MiddleDrag => MiddleDragLabel + " valt",
                _ => null
            };
        hiddenKeyboardStatus.Text = StatusText ?? "";
        hiddenKeyboardStatus.Visibility = StatusText != null ? Visibility.Visible : Visibility.Collapsed;
        stateDot.Fill = !enabled ? PausedDot : dragging || dragArmed ? DragEdge
            : selected != MouseAction.Left ? ClickEdge : SoftKeyKeyDesign.SlateAccent;
        System.Windows.Automation.AutomationProperties.SetName(autoClick, enabled ? "AutoClick på" : "AutoClick av");
        System.Windows.Automation.AutomationProperties.SetName(rightClick, rightArmed && rightClick.IsEnabled ? "Högerklick valt – välj mål" : "Högerklick");
        renderedState = state;
    }

    public void SetKeyboardMoveDestination(bool toTop)
    {
        if (keyboardMovesToTop == toTop) return;
        keyboardMovesToTop = toTop;
        moveKeyboardEdge.ChangeSymbol(toTop ? DragKeySymbol.KeyboardToTop : DragKeySymbol.KeyboardToBottom);
        moveKeyboardEdge.ToolTip = KeyboardMoveLabel;
        System.Windows.Automation.AutomationProperties.SetName(moveKeyboardEdge, KeyboardMoveLabel);
    }

    public DwellTarget TargetAt(Point screen)
        => IsPowerAt(screen) ? DwellTarget.CloseSoftKey
            : undock.IsEnabled && Contains(undock, screen) ? DwellTarget.UndockDragKey
            : keyboardToggle.IsEnabled && Contains(keyboardToggle, screen) ? DwellTarget.ToggleKeyboard
            : headerToggle.IsEnabled && Contains(headerToggle, screen) ? DwellTarget.ToggleKeyboardHeader
            : moveKeyboardEdge.IsEnabled && Contains(moveKeyboardEdge, screen) ? DwellTarget.MoveKeyboardEdge
            : Contains(autoClick, screen) ? DwellTarget.AutoClick
            : rightClick.IsEnabled && Contains(rightClick, screen) ? DwellTarget.RightClick
            : doubleClick.IsEnabled && Contains(doubleClick, screen) ? DwellTarget.DoubleClick
            : drag.IsEnabled && Contains(drag, screen) ? DwellTarget.Drag
            : rightDrag.IsEnabled && Contains(rightDrag, screen) ? DwellTarget.RightDrag
            : middleDrag.IsEnabled && Contains(middleDrag, screen) ? DwellTarget.MiddleDrag : DwellTarget.None;

    public bool IsTitleAt(Point screen) => Contains(title, screen);

    public bool IsPowerAt(Point screen) => power.IsEnabled && Contains(power, screen);

    public bool ContainsSurface(Point screen) => Contains(Surface, screen);

    public bool IsMoveAreaAt(Point screen) => ContainsSurface(screen)
        && !Contains(autoClick, screen) && !Contains(rightClick, screen)
        && !Contains(doubleClick, screen) && !Contains(drag, screen) && !Contains(rightDrag, screen)
        && !Contains(middleDrag, screen) && !Contains(keyboardToggle, screen)
        && !Contains(headerToggle, screen) && !Contains(moveKeyboardEdge, screen)
        && !Contains(undock, screen) && !Contains(power, screen);

    bool BeginBackgroundPress(DependencyObject source, Point screen, int clicks)
    {
        if (!IsBackgroundSource(source) || !IsMoveAreaAt(screen)) return false;
        ClearBackgroundPress();
        if (clicks == 2) FloatFromBackground?.Invoke(screen);
        else if (clicks == 1) backgroundPress = screen;
        return true;
    }

    bool ContinueBackgroundPress(Point screen, bool leftDown)
    {
        if (!backgroundPress.HasValue) return false;
        if (!leftDown) { ClearBackgroundPress(); return false; }
        Point start = backgroundPress.Value;
        // Mouse coordinates are physical pixels; use WPF's device-independent drag threshold.
        var scale = PresentationSource.FromVisual(Surface)?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
        Vector distance = scale.Transform(screen - start);
        if (System.Math.Abs(distance.X) < SystemParameters.MinimumHorizontalDragDistance
            && System.Math.Abs(distance.Y) < SystemParameters.MinimumVerticalDragDistance) return false;
        ClearBackgroundPress();
        if (MoveTitle != null) MoveTitle(screen);
        else DragMove();
        return true;
    }

    bool IsBackgroundSource(DependencyObject source)
    {
        for (var current = source; current != null;)
        {
            if (current is ButtonBase) return false;
            if (current == Surface) return true;
            current = current is Visual ? VisualTreeHelper.GetParent(current) : LogicalTreeHelper.GetParent(current);
        }
        return false;
    }

    void ClearBackgroundPress()
    {
        backgroundPress = null;
        if (Mouse.Captured == Surface) Mouse.Capture(null);
        if (!Surface.IsMouseOver) SetMoveAreaHovered(false);
    }

    void UpdateMoveAreaHover(DependencyObject source)
        => SetMoveAreaHovered(!isDocked && !autoClickOnly && SoftKeyTheme.Dark && IsBackgroundSource(source));

    internal void SetMoveAreaHovered(bool hovered)
    {
        bool active = hovered && !isDocked && !autoClickOnly && SoftKeyTheme.Dark;
        moveAreaHovered = active;
        if (!isDocked) ((Border)Surface).BorderBrush = active ? FloatingHoverBorderBrush : FloatingBorderBrush;
        title.BorderBrush = active ? FloatingTitleHoverDividerBrush : FloatingTitleDividerBrush;
        var dotFill = active ? GripDotHoverBrush : GripDotBrush;
        foreach (var dot in gripDots) if (dot != null) dot.Fill = dotFill;

        double target = active ? 1.0 : 0.0;
        double from = titleHoverOverlay.Opacity;
        var duration = SoftKeyHoverTransition.Duration;
        if (!IsLoaded || duration == TimeSpan.Zero || Math.Abs(from - target) <= 0.01)
        {
            titleHoverOverlay.BeginAnimation(OpacityProperty, null);
            titleHoverOverlay.Opacity = target;
            return;
        }
        titleHoverOverlay.Opacity = target;
        titleHoverOverlay.BeginAnimation(OpacityProperty, new DoubleAnimation(from, target, duration)
        {
            EasingFunction = SoftKeyHoverTransition.Easing(),
            FillBehavior = FillBehavior.Stop
        });
    }

    void OnThemeChanged()
    {
        if (Dispatcher.HasShutdownStarted) return;
        SetMoveAreaHovered(moveAreaHovered && SoftKeyTheme.Dark);
        SyncShadow();
    }

    const double ShadowMarginDip = 18;

    void SyncShadow(Native.RECT? overrideBounds = null)
    {
        if (syncingShadow || Dispatcher.HasShutdownStarted) return;
        bool wantShadow = !autoClickOnly && !isDocked && IsVisible && SoftKeyTheme.Dark && WindowState == WindowState.Normal;
        if (!wantShadow)
        {
            if (shadow is { IsVisible: true }) shadow.Hide();
            return;
        }
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero) return;
        Native.RECT bounds;
        if (overrideBounds.HasValue) bounds = overrideBounds.Value;
        else if (!Native.GetWindowRect(handle, out bounds)) return;
        syncingShadow = true;
        try
        {
            shadow ??= new DragKeyShadowWindow();
            var dpi = VisualTreeHelper.GetDpi(this);
            int expandX = (int)Math.Round(ShadowMarginDip * dpi.DpiScaleX);
            int expandY = (int)Math.Round(ShadowMarginDip * dpi.DpiScaleY);
            shadow.Topmost = Topmost;
            if (!shadow.IsVisible)
            {
                shadow.Width = Width + 2 * ShadowMarginDip;
                shadow.Height = Height + 2 * ShadowMarginDip;
                shadow.Left = Left - ShadowMarginDip;
                shadow.Top = Top - ShadowMarginDip;
                shadow.Show();
            }
            Native.PlaceBehindWithoutActivation(new WindowInteropHelper(shadow).Handle, handle, bounds, expandX, expandY);
        }
        finally { syncingShadow = false; }
    }

    sealed class DragKeyShadowWindow : Window
    {
        public DragKeyShadowWindow()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = ShowActivated = Focusable = IsHitTestVisible = false;
            Background = Brushes.Transparent;
            Content = new Border
            {
                Margin = new Thickness(ShadowMarginDip),
                CornerRadius = PanelCornerRadius,
                Background = SoftKeyKeyDesign.WindowSurface,
                Effect = new DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 22,
                    ShadowDepth = 5,
                    Direction = 270,
                    Opacity = 0.72
                }
            };
            SourceInitialized += (_, _) => Native.MakePassiveShadow(new WindowInteropHelper(this).Handle);
        }
    }

    public void SetDockLayout(bool docked, bool vertical)
    {
        isDocked = docked;
        if (docked) SetMoveAreaHovered(false);
        title.Visibility = docked ? Visibility.Collapsed : Visibility.Visible;
        title.Height = size.TitleHeight;
        body.RowDefinitions[0].Height = new GridLength(docked ? 0 : size.TitleHeight);
        undock.Visibility = docked && !autoClickOnly ? Visibility.Visible : Visibility.Collapsed;
        dockedVertically = vertical && !autoClickOnly;
        buttons.Columns = autoClickOnly ? 1 : dockedVertically ? DragKeyDocking.SideColumns : 0;
        buttons.Rows = dockedVertically ? 0 : 1;
        bool framelessSignInDock = autoClickOnly && docked;
        var frame = (Border)Surface;
        frame.Background = framelessSignInDock ? Brushes.Transparent
            : docked ? SoftKeyKeyDesign.DockCapsuleSurface : SoftKeyKeyDesign.WindowSurface;
        frame.BorderBrush = docked ? SoftKeyKeyDesign.DockCapsuleBorder
            : moveAreaHovered && SoftKeyTheme.Dark && !autoClickOnly ? FloatingHoverBorderBrush : FloatingBorderBrush;
        frame.BorderThickness = new Thickness(framelessSignInDock ? 0 : 1);
        buttons.Margin = framelessSignInDock ? new Thickness(2) : size.PanelMargin;
        FitButtons();
        grip.Margin = new Thickness(vertical ? 2 : 12, 0, 0, 0);
        Surface.Width = docked ? dockedVertically ? size.SideWidth : size.HorizontalWidth : double.NaN;
        Surface.Height = docked ? dockedVertically ? SidePanelHeight : size.TopHeight : double.NaN;
        UpdateSurfaceScale();
        SyncShadow();
    }

    public void SetDragOptions(bool right, bool middle)
    {
        if (autoClickOnly) return;
        rightDrag.Visibility = right ? Visibility.Visible : Visibility.Collapsed;
        middleDrag.Visibility = middle ? Visibility.Visible : Visibility.Collapsed;
        if (dockedVertically) Surface.Height = SidePanelHeight;
    }

    public void SetSmallSize(bool small)
    {
        if (autoClickOnly)
        {
            if (compactSignIn == small) return;
            compactSignIn = small;
            double scale = DragKeySize.SignInScale(small);
            Width = size.HorizontalWidth * scale;
            Height = size.FloatingHeight * scale;
            UpdateSurfaceScale();
            return;
        }
        isSmall = small;
        ApplySizeLayout(smallChanged: true);
    }

    public void SetSpacing(int newButtonGap, int newGroupGap)
    {
        if (autoClickOnly) return;
        newButtonGap = Math.Clamp(newButtonGap, Settings.MinDragKeyButtonGap, Settings.MaxDragKeyButtonGap);
        newGroupGap = Math.Clamp(newGroupGap, Settings.MinDragKeyGroupGap, Settings.MaxDragKeyGroupGap);
        if (buttonGap == newButtonGap && groupGap == newGroupGap) return;
        buttonGap = newButtonGap;
        groupGap = newGroupGap;
        buttons.GroupGap = groupGap;
        ApplySizeLayout(smallChanged: false);
    }

    void ApplySizeLayout(bool smallChanged)
    {
        var newSize = DragKeySize.FromSetting(isSmall, buttonGap, groupGap);
        if (size == newSize && !smallChanged) return;
        size = newSize;
        if (smallChanged)
        {
            foreach (DragKeyButton button in buttons.Children)
                DragKeyButton.SetIconSize((Viewbox)button.Content, isSmall);
        }
        Width = size.HorizontalWidth;
        Height = size.FloatingHeight;
        SetDockLayout(isDocked, dockedVertically);
    }

    double SidePanelHeight => size.SideHeight(rightDrag.Visibility == Visibility.Visible,
        middleDrag.Visibility == Visibility.Visible);

    void FitButtons()
    {
        foreach (DragKeyButton button in buttons.Children)
            button.FitTarget(size, dockedVertically);
    }

    static void RefreshDragButton(DragKeyButton button, string label, bool selected, bool dragging, bool enabled, bool actionsAvailable)
    {
        bool held = selected && dragging && enabled;
        SetAction(button, label, selected, enabled && (dragging ? held : actionsAvailable));
        button.ToolTip = label;
        if (!held) return;
        button.Background = HeldDragFace;
        System.Windows.Automation.AutomationProperties.SetName(button, $"{label} pågår – släpp");
        System.Windows.Automation.AutomationProperties.SetItemStatus(button, "Drag pågår");
    }

    public void SetDockScale(double scale)
    {
        dockScale = scale;
        UpdateSurfaceScale();
    }

    void UpdateSurfaceScale()
    {
        double effective = (isDocked ? dockScale : 1) * DragKeySize.SignInScale(compactSignIn);
        if (Surface.LayoutTransform.Value.M11 == effective) return;
        Surface.LayoutTransform = effective == 1 ? Transform.Identity : new ScaleTransform(effective, effective);
        foreach (DragKeyButton button in buttons.Children)
            ((Viewbox)button.Content).Child.InvalidateVisual();
    }

    static void SetAction(DragKeyButton button, string label, bool selected, bool enabled)
    {
        selected &= enabled;
        System.Windows.Automation.AutomationProperties.SetItemStatus(button,
            !enabled ? "Pausad" : selected ? "Valt - välj mål" : "Redo");
        var face = button.IsDragAction ? DragFace : button.IsClickAction ? ClickFace : AccentFace;
        var edge = button.IsDragAction ? DragEdge : button.IsClickAction ? ClickEdge : AccentEdge;
        button.Background = !enabled ? PausedFace : selected ? face : button.RestingFace;
        button.BorderBrush = !enabled ? PausedEdge : selected ? edge : SoftKeyKeyDesign.Outline;
        button.SetValue(SoftKeyKeyDesign.IndicatorBrushProperty, selected ? edge : null);
        button.Foreground = enabled ? SoftKeyKeyDesign.PrimaryText : PausedText;
        button.IsEnabled = enabled;
        System.Windows.Automation.AutomationProperties.SetName(button, selected ? label + " valt – välj mål" : label);
    }

    public void CloseWithApplication() { allowClose = true; Close(); }

    static bool Contains(FrameworkElement element, Point screen)
    {
        if (!element.IsVisible || PresentationSource.FromVisual(element) == null) return false;
        Point local = element.PointFromScreen(screen);
        return local.X >= 0 && local.Y >= 0 && local.X < element.ActualWidth && local.Y < element.ActualHeight;
    }

}
