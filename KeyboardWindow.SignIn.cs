using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

partial class KeyboardWindow
{
    const double SignInMoveGripHeight = 20;
    const double SignInFullHeaderHeight = 38, SignInCompactHeaderHeight = 32, SignInHeaderDividerHeight = 1;
    const double SignInActionHeight = 28, SignInCompactSpacing = 3, SignInCompactStatusHeight = 16;
    const double SignInParkedWidth = 176, SignInParkedHeight = 50;
    const int SignInCompactRows = 4;
    static readonly Geometry SignInFoldGlyph = FrozenGeometry("M 3.5,4.2 L 8,8.7 L 12.5,4.2 M 2.5,12.2 H 13.5");
    static readonly Geometry SignInBackspaceGlyph = FrozenGeometry(
        "M 6.2,4.5 H 14.5 Q 15.5,4.5 15.5,5.5 V 11.5 Q 15.5,12.5 14.5,12.5 H 6.2 L 2.5,8.5 Z M 8.6,6.8 L 12.0,10.2 M 12.0,6.8 L 8.6,10.2");
    static readonly Geometry SignInEnterGlyph = FrozenGeometry(
        "M 13.5,3.5 V 8.2 Q 13.5,9.5 12.2,9.5 H 3.5 M 3.5,9.5 L 6.3,6.7 M 3.5,9.5 L 6.3,12.3");
    static readonly Brush SignInSegmentTrackBrush = FrozenBrush(0xDF, 0xDC, 0xD4);
    Border signInMoveGrip, signInHeaderBand, signInLettersSegment, signInSymbolsSegment;
    TextBlock signInLettersText, signInSymbolsText;
    UIElement signInStatus;
    Grid signInHeader, signInRoot, signInNavigation;
    Border signInParkedBar;
    Grid[] signInKeyRows;
    Button signInPage, signInBackspace, signInEnter, signInHide, signInShow, signInParkedAutoclick;
    bool adaptiveSignIn, signInCompact, signInSymbols, signInParked, signInFitQueued;
    KeyboardAreaSize? originalSignInKeyArea;
    KeyboardAreaSize? appliedSignInKeyboardArea;

    double DockedSignInAutoClickHeight => cfg.DragKeyPlacement == DragKeyPlacement.Top ? ToolbarSize.TopHeight * SignInToolbarScale : 0;
    double SignInHeaderHeight => Math.Max(signInCompact ? SignInCompactHeaderHeight : SignInFullHeaderHeight, DockedSignInAutoClickHeight);
    double SignInHeaderTotalHeight => SignInHeaderHeight + SignInHeaderDividerHeight;

    internal void EnableAdaptiveSignInLayout() => adaptiveSignIn = secureMode;

    UIElement BuildSignInMoveGrip()
    {
        signInMoveGrip = new Border
        {
            MinHeight = SignInMoveGripHeight, Background = Brushes.Transparent, Cursor = Cursors.SizeAll,
            VerticalAlignment = VerticalAlignment.Stretch,
            Child = new Border
            {
                Width = 40, Height = 4, CornerRadius = new CornerRadius(2),
                Background = TitleBarDragGripBrush,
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
        header.Children.Add(signInMoveGrip);

        signInPage = BuildSignInPageToggle();
        var backspace = btn.Keys.Single(key => key.Label == "BkSp");
        var enter = btn.Keys.Single(key => key.Label == "Enter");
        signInBackspace = BuildSignInCompactAction(SignInBackspaceGlyph, "Backsteg", primary: false, () => Press(backspace), 38);
        signInEnter = BuildSignInCompactAction(SignInEnterGlyph, "Enter", primary: true, () => Press(enter), 64, "Enter");
        signInHide = BuildSignInFoldButton();
        Grid.SetColumn(signInPage, 2);
        Grid.SetColumn(signInBackspace, 3);
        Grid.SetColumn(signInEnter, 4);
        Grid.SetColumn(signInHide, 5);
        signInPage.Visibility = signInBackspace.Visibility = signInEnter.Visibility = signInHide.Visibility = Visibility.Collapsed;
        header.Children.Add(signInPage);
        header.Children.Add(signInBackspace);
        header.Children.Add(signInEnter);
        header.Children.Add(signInHide);

        signInHeaderBand = new Border
        {
            Height = SignInHeaderTotalHeight,
            Background = SoftKeyPopupDesign.TitleBarSurface,
            BorderBrush = SoftKeyKeyDesign.MutedDivider,
            BorderThickness = new Thickness(0, 0, 0, SignInHeaderDividerHeight),
            Padding = new Thickness(8, 0, 8, 0),
            SnapsToDevicePixels = true,
            Child = header
        };
        return signInHeaderBand;
    }

    Button BuildSignInPageToggle()
    {
        var segments = new Grid();
        segments.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        segments.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        (signInLettersSegment, signInLettersText) = CreatePageSegment("ABC");
        (signInSymbolsSegment, signInSymbolsText) = CreatePageSegment("123 · F1–F12");
        Grid.SetColumn(signInSymbolsSegment, 1);
        segments.Children.Add(signInLettersSegment);
        segments.Children.Add(signInSymbolsSegment);

        var button = new Button
        {
            Height = SignInActionHeight, Margin = new Thickness(6, 0, 0, 0), Padding = new Thickness(2),
            Background = SignInSegmentTrackBrush, BorderBrush = SoftKeyKeyDesign.MutedDivider,
            BorderThickness = new Thickness(1), Focusable = false,
            VerticalAlignment = VerticalAlignment.Center,
            Template = CreateSignInPillTemplate(new CornerRadius(7), SoftKeyKeyDesign.SlateOutline),
            Content = segments
        };
        button.Click += (_, _) => ToggleSignInSymbols();
        return button;

        static (Border Card, TextBlock Label) CreatePageSegment(string text)
        {
            var label = new TextBlock
            {
                Text = text, FontSize = 11, FontWeight = FontWeights.SemiBold,
                Foreground = SoftKeyKeyDesign.PrimaryText, VerticalAlignment = VerticalAlignment.Center
            };
            TextOptions.SetTextFormattingMode(label, TextFormattingMode.Display);
            var card = new Border
            {
                CornerRadius = new CornerRadius(5), Padding = new Thickness(7, 0, 7, 0),
                BorderThickness = new Thickness(1), BorderBrush = Brushes.Transparent,
                VerticalAlignment = VerticalAlignment.Stretch, Child = label
            };
            return (card, label);
        }
    }

    Button BuildSignInCompactAction(Geometry glyph, string label, bool primary, Action action, double minWidth, string caption = null)
    {
        var button = new Button
        {
            MinWidth = minWidth, Height = SignInActionHeight,
            Margin = new Thickness(primary ? 4 : 6, 0, 0, 0),
            Padding = new Thickness(caption == null ? 8 : 9, 0, caption == null ? 8 : 10, 0),
            Focusable = false, VerticalAlignment = VerticalAlignment.Center,
            Background = primary ? SoftKeyKeyDesign.EnterFace : SoftKeyKeyDesign.LetterFace,
            BorderBrush = primary ? SoftKeyKeyDesign.EnterBorder : SoftKeyKeyDesign.Outline,
            BorderThickness = new Thickness(1),
            Foreground = primary ? Brushes.White : SoftKeyKeyDesign.PrimaryText,
            Template = CreateSignInPillTemplate(new CornerRadius(7), primary ? SoftKeyKeyDesign.EnterHover : SoftKeyKeyDesign.SlateOutline),
            ToolTip = label
        };
        AutomationProperties.SetName(button, label);
        var path = SignInGlyph(glyph, button.Foreground, 14);
        if (caption == null)
        {
            button.Content = path;
        }
        else
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, IsHitTestVisible = false };
            row.Children.Add(path);
            var text = new TextBlock
            {
                Text = caption, FontSize = 11.5, FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(5, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center
            };
            TextOptions.SetTextFormattingMode(text, TextFormattingMode.Display);
            row.Children.Add(text);
            button.Content = row;
        }
        button.Click += (_, _) => action();
        return button;
    }

    Button BuildSignInFoldButton()
    {
        var button = new Button
        {
            MinWidth = 48, Height = SignInActionHeight, Margin = new Thickness(6, 0, 0, 0),
            Padding = new Thickness(0), Focusable = false, VerticalAlignment = VerticalAlignment.Center,
            Background = Brushes.Transparent, BorderBrush = Brushes.Transparent, BorderThickness = new Thickness(1),
            Foreground = SoftKeyPopupDesign.PrimaryText,
            Template = CreateSignInPillTemplate(new CornerRadius(7), SoftKeyKeyDesign.SlateOutline, SoftKeyKeyDesign.AccentFace),
            ToolTip = "Fäll ihop tangentbordet"
        };
        AutomationProperties.SetName(button, "Fäll ihop tangentbordet");
        AutomationProperties.SetHelpText(button, "Frilägger inloggningsfältet.");
        button.Content = SignInGlyph(SignInFoldGlyph, button.Foreground);
        button.Click += (_, _) => ToggleSignInParked();
        return button;
    }

    UIElement WrapSignInLayout(Grid root, Grid keys, Grid navigation)
    {
        signInRoot = root;
        signInNavigation = navigation;
        signInKeyRows = keys.Children.OfType<Grid>().Where(child => child != navigation).ToArray();
        var outer = new Grid();
        root.Margin = new Thickness(0);
        if (dragKeyLayout != null) dragKeyLayout.Margin = new Thickness(KeyboardInset, 0, KeyboardInset, 0);
        outer.Children.Add(root);
        var actions = new Grid();
        actions.ColumnDefinitions.Add(Col(1));
        actions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        actions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        signInShow = new Button
        {
            MinWidth = 86, Height = 36, Focusable = false,
            Background = SoftKeyKeyDesign.EnterFace, BorderBrush = SoftKeyKeyDesign.EnterBorder,
            BorderThickness = new Thickness(1), Foreground = Brushes.White,
            Padding = new Thickness(10, 0, 12, 0),
            Template = CreateSignInPillTemplate(new CornerRadius(9), SoftKeyKeyDesign.EnterHover)
        };
        AutomationProperties.SetName(signInShow, "Visa tangentbordet");
        var showContent = new StackPanel { Orientation = Orientation.Horizontal, IsHitTestVisible = false };
        showContent.Children.Add(SignInGlyph(KeyboardOutlineGlyph, signInShow.Foreground));
        showContent.Children.Add(new TextBlock
        {
            Text = "Visa", FontWeight = FontWeights.SemiBold, FontSize = 12.5,
            Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center
        });
        signInShow.Content = showContent;
        signInShow.Click += (_, _) => ToggleSignInParked();

        var divider = new Border
        {
            Width = 1, Height = 22, Background = SoftKeyKeyDesign.MutedDivider,
            Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };
        Grid.SetColumn(divider, 1);

        signInParkedAutoclick = new Button
        {
            MinWidth = 54, Height = 36, Focusable = false, BorderThickness = new Thickness(1),
            Padding = new Thickness(4),
            Template = CreateSignInPillTemplate(new CornerRadius(9), SoftKeyKeyDesign.SlateAccent, includeIndicator: true)
        };
        AutomationProperties.SetName(signInParkedAutoclick, "Autoklick");
        signInParkedAutoclick.Click += (_, _) => ToggleAutoClick();
        Grid.SetColumn(signInParkedAutoclick, 2);

        actions.Children.Add(signInShow);
        actions.Children.Add(divider);
        actions.Children.Add(signInParkedAutoclick);
        signInParkedBar = new Border
        {
            Visibility = Visibility.Collapsed, Background = WindowSurface, BorderBrush = SoftKeyKeyDesign.Outline,
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12),
            Margin = new Thickness(0), Padding = new Thickness(6), Child = actions
        };
        outer.Children.Add(signInParkedBar);
        RefreshParkedSignInAutoclick();
        return outer;
    }

    static Path SignInGlyph(Geometry geometry, Brush stroke, double size = 16) => new()
    {
        Data = geometry, Stroke = stroke, Width = size, Height = size, Stretch = Stretch.Uniform,
        StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
        StrokeLineJoin = PenLineJoin.Round, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false
    };

    static ControlTemplate CreateSignInPillTemplate(CornerRadius cornerRadius, Brush hoverBorder,
        Brush hoverBackground = null, bool includeIndicator = false)
    {
        var template = new ControlTemplate(typeof(Button));
        Binding TemplateBinding(string path) => new(path)
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
        };
        var border = new FrameworkElementFactory(typeof(Border), "PillFrame");
        border.SetValue(Border.CornerRadiusProperty, cornerRadius);
        border.SetValue(Border.SnapsToDevicePixelsProperty, true);
        border.SetBinding(Border.BackgroundProperty, TemplateBinding("Background"));
        border.SetBinding(Border.BorderBrushProperty, TemplateBinding("BorderBrush"));
        border.SetBinding(Border.BorderThicknessProperty, TemplateBinding("BorderThickness"));

        var grid = new FrameworkElementFactory(typeof(Grid));
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        content.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
        content.SetBinding(MarginProperty, TemplateBinding("Padding"));
        grid.AppendChild(content);

        if (includeIndicator)
        {
            var indicator = new FrameworkElementFactory(typeof(Ellipse), "PillIndicator");
            indicator.SetValue(WidthProperty, 4.5);
            indicator.SetValue(HeightProperty, 4.5);
            indicator.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Right);
            indicator.SetValue(VerticalAlignmentProperty, VerticalAlignment.Top);
            indicator.SetValue(MarginProperty, new Thickness(0, 4.5, 4.5, 0));
            indicator.SetValue(IsHitTestVisibleProperty, false);
            indicator.SetValue(Shape.FillProperty, new TemplateBindingExtension(SoftKeyKeyDesign.IndicatorBrushProperty));
            grid.AppendChild(indicator);
            var off = new Trigger { Property = SoftKeyKeyDesign.IndicatorBrushProperty, Value = null };
            off.Setters.Add(new Setter(VisibilityProperty, Visibility.Collapsed, "PillIndicator"));
            template.Triggers.Add(off);
        }

        border.AppendChild(grid);
        template.VisualTree = border;

        var hover = new Trigger { Property = IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Border.BorderBrushProperty, hoverBorder, "PillFrame"));
        if (hoverBackground != null) hover.Setters.Add(new Setter(Border.BackgroundProperty, hoverBackground, "PillFrame"));
        template.Triggers.Add(hover);
        return template;
    }

    void RefreshParkedSignInAutoclick()
    {
        if (signInParkedAutoclick == null) return;
        string status = cfg.AutoClick ? "På" : "Av";
        signInParkedAutoclick.Background = cfg.AutoClick ? SoftKeyKeyDesign.AccentFace : SoftKeyKeyDesign.LetterFace;
        signInParkedAutoclick.BorderBrush = cfg.AutoClick ? SoftKeyKeyDesign.SlateOutline : SoftKeyKeyDesign.Outline;
        signInParkedAutoclick.SetValue(SoftKeyKeyDesign.IndicatorBrushProperty, cfg.AutoClick ? SoftKeyKeyDesign.SlateAccent : null);
        if (AutomationProperties.GetItemStatus(signInParkedAutoclick) == status) return;
        var symbol = cfg.AutoClick ? DragKeySymbol.AutoClick : DragKeySymbol.AutoClickPaused;
        signInParkedAutoclick.Content = DragKeyButton.CreateSymbol(symbol, signIn: true);
        AutomationProperties.SetItemStatus(signInParkedAutoclick, status);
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
        ApplySegmentState(signInLettersSegment, signInLettersText, active: !signInSymbols);
        ApplySegmentState(signInSymbolsSegment, signInSymbolsText, active: signInSymbols);
        string activePage = signInSymbols ? "123 · F1–F12" : "ABC";
        string nextPage = signInSymbols ? "ABC" : "123 · F1–F12";
        AutomationProperties.SetName(signInPage, activePage);
        signInPage.ToolTip = $"Växla till {nextPage}";

        static void ApplySegmentState(Border segment, TextBlock label, bool active)
        {
            segment.Background = active ? SoftKeyKeyDesign.LetterFace : Brushes.Transparent;
            segment.BorderBrush = active ? SoftKeyKeyDesign.MutedDivider : Brushes.Transparent;
            label.Foreground = active ? SoftKeyKeyDesign.PrimaryText : SoftKeyKeyDesign.SecondaryText;
            label.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
        }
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

    void UpdateSignInHeaderHeight()
    {
        if (signInHeaderBand != null) signInHeaderBand.Height = SignInHeaderTotalHeight;
    }

    void SetAdaptiveSignInView(bool compact, bool parked)
    {
        signInCompact = compact;
        signInParked = parked;
        signInRoot.Visibility = parked ? Visibility.Collapsed : Visibility.Visible;
        signInParkedBar.Visibility = parked ? Visibility.Visible : Visibility.Collapsed;
        signInHide.Visibility = Visibility.Visible;
        signInPage.Visibility = signInBackspace.Visibility = signInEnter.Visibility = compact ? Visibility.Visible : Visibility.Collapsed;
        UpdateSignInHeaderHeight();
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
            double chromeWidth = dragKeyLayout.Margin.Left + dragKeyLayout.Margin.Right;
            double chromeHeight = signInHeaderBand.Height + headerSpacing.Height.Value
                + signInRoot.RowDefinitions[3].Height.Value + signInRoot.Margin.Bottom + dragKeyLayout.RowDefinitions[0].ActualHeight;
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
        UpdateSignInHeaderHeight();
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
