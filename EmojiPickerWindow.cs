using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

sealed class EmojiPickerWindow : Window
{
    static readonly Brush CategoryPillHover = FrozenBrush(0xB8, 0xFD, 0xFC, 0xFA);
    static readonly Brush FooterBorderBrush = FrozenBrush(0xFF, 0xD7, 0xD3, 0xCA);
    static readonly Brush DragGripBrush = FrozenBrush(0xFF, 0xC0, 0xBB, 0xB0);
    static readonly Brush DragGripHoverBrush = FrozenBrush(0xFF, 0x9A, 0x95, 0x8C);

    readonly Action<string> insertEmoji;
    readonly bool colorEnabled;
    readonly Border dragHeader;
    readonly Border dragGripPill;
    readonly Button closeButton;
    readonly Border searchField;
    readonly Button searchButton;
    readonly Button clearSearchButton;
    readonly TextBlock searchDisplayText;
    readonly TextBlock searchPlaceholderText;
    readonly Border searchCaret;
    readonly DispatcherTimer caretTimer = new() { Interval = TimeSpan.FromMilliseconds(530) };
    readonly Dictionary<EmojiCategory, (Button Button, ContentControl IconHost, Border Indicator)> categoryTabs = new();
    readonly TextBlock categoryTitle = new() { FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.SecondaryText };
    readonly TextBlock rangeText = new() { FontSize = 11.5, Foreground = SoftKeyPopupDesign.SecondaryText };
    readonly EmojiArrowGrid emojiGrid;
    readonly Border previewChip;
    readonly ContentControl previewChipIconHost = new() { IsHitTestVisible = false };
    readonly TextBlock previewNameText;

    EmojiCategory activeCategory = EmojiCategory.All;
    EmojiEntry currentHoveredEntry;
    IReadOnlyList<string> recentEmojis;
    double renderedDpiScale = 1.0;
    string searchQuery = "";
    bool caretVisible = true;
    bool isMouseDragging;
    Native.POINT mouseDragStartCursor;
    Native.RECT mouseDragStartBounds;
    Native.POINT mouseDragLastPosition;

    public bool HasManualPosition { get; private set; }
    public bool IsSearchModeActive { get; private set; }
    public string SearchQuery => searchQuery;
    public event Action SearchModeChanged;
    public event Action ManualMoveStarted;
    public void MarkManuallyMoved() => HasManualPosition = true;

    static Brush FrozenBrush(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }

    public EmojiPickerWindow(IReadOnlyList<string> recentEmojis, bool topmost, bool colorEnabled, Action<string> insertEmoji)
    {
        this.recentEmojis = recentEmojis;
        this.colorEnabled = colorEnabled;
        this.insertEmoji = insertEmoji;

        Title = "Emojis";
        ShowActivated = false;
        ShowInTaskbar = false;
        Topmost = topmost;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        UseLayoutRounding = true;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        Foreground = SoftKeyPopupDesign.PrimaryText;
        FontFamily = new FontFamily("Segoe UI");
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale);

        var searchIcon = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M 11,11 L 15,15 M 12,7 A 5,5 0 1 1 2,7 A 5,5 0 1 1 12,7"),
            Stroke = SoftKeyPopupDesign.ActionText,
            StrokeThickness = 1.5,
            Stretch = Stretch.Uniform,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            Width = 15,
            Height = 15,
            Margin = new Thickness(10, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };

        clearSearchButton = CreateClearSearchButton();
        DockPanel.SetDock(clearSearchButton, Dock.Right);

        searchDisplayText = new TextBlock
        {
            FontSize = 13,
            Foreground = SoftKeyPopupDesign.PrimaryText,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        searchCaret = new Border
        {
            Width = 1.6,
            Height = 16,
            CornerRadius = new CornerRadius(0.8),
            Background = SoftKeyPopupDesign.Accent,
            Margin = new Thickness(1, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false
        };
        searchPlaceholderText = new TextBlock
        {
            FontSize = 13,
            Foreground = SoftKeyPopupDesign.ActionText,
            Opacity = 0.72,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };

        var searchRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { searchDisplayText, searchCaret }
        };
        var searchContent = new Grid
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children = { searchPlaceholderText, searchRow }
        };
        searchButton = new Button
        {
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(2, 6, 4, 6),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
            Focusable = false,
            Template = SoftKeyButtonDesign.ButtonTemplate(6, HorizontalAlignment.Stretch),
            Content = searchContent,
            ToolTip = "Sök med SoftKey-tangentbordet utan att lämna ditt skrivfält"
        };
        AutomationProperties.SetName(searchButton, "Sök bland alla emojis");
        searchButton.Click += (_, _) => SetSearchMode(true);

        DockPanel.SetDock(searchIcon, Dock.Left);
        var fieldDock = new DockPanel { Children = { searchIcon, clearSearchButton, searchButton } };
        searchField = new Border
        {
            Height = 38,
            Margin = new Thickness(0, 0, 0, 8),
            Background = SoftKeyPopupDesign.CardSurface,
            BorderBrush = SoftKeyPopupDesign.ControlOutline,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            Child = fieldDock
        };

        var headerIcon = SoftKeyPopupDesign.TitleIcon(KeyboardWindow.EmojiMenuIcon);
        headerIcon.Width = 15;
        headerIcon.Height = 15;
        var headerLabel = new TextBlock
        {
            Text = Title,
            FontSize = SoftKeyPopupDesign.TitleFontSize,
            FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.PrimaryText,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(7, 0, 0, 0)
        };
        var headerLeft = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
            Children = { headerIcon, headerLabel }
        };

        dragGripPill = new Border
        {
            Width = 38,
            Height = 4,
            CornerRadius = new CornerRadius(2),
            Background = DragGripBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };

        closeButton = CreateCloseButton();
        closeButton.HorizontalAlignment = HorizontalAlignment.Right;
        closeButton.VerticalAlignment = VerticalAlignment.Center;

        var headerGrid = new Grid
        {
            Background = Brushes.Transparent,
            Children = { headerLeft, dragGripPill, closeButton }
        };
        dragHeader = new Border
        {
            Height = 36,
            Background = SoftKeyPopupDesign.TitleBarSurface,
            BorderBrush = SoftKeyKeyDesign.MutedDivider,
            BorderThickness = new Thickness(0, 0, 0, 1),
            CornerRadius = new CornerRadius(10, 10, 0, 0),
            Padding = new Thickness(12, 0, 4, 0),
            Cursor = Cursors.SizeAll,
            ToolTip = "Dra för att flytta",
            SnapsToDevicePixels = true,
            Child = headerGrid
        };
        dragHeader.MouseEnter += (_, _) => RefreshDragGripVisual();
        dragHeader.MouseLeave += (_, _) => RefreshDragGripVisual();
        dragHeader.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (IsDescendantButton(e.OriginalSource as DependencyObject)) return;
            var handle = new WindowInteropHelper(this).Handle;
            if (handle == IntPtr.Zero || !Native.GetCursorPos(out var cursor) || !Native.GetWindowRect(handle, out var bounds)) return;
            isMouseDragging = true;
            RefreshDragGripVisual();
            mouseDragStartCursor = cursor;
            mouseDragStartBounds = bounds;
            mouseDragLastPosition = new Native.POINT { X = bounds.Left, Y = bounds.Top };
            Mouse.Capture(dragHeader);
            ManualMoveStarted?.Invoke();
            e.Handled = true;
        };
        dragHeader.PreviewMouseMove += (_, e) =>
        {
            if (!isMouseDragging) return;
            if (e.LeftButton != MouseButtonState.Pressed)
            {
                EndMouseDrag();
                return;
            }
            if (Native.GetCursorPos(out var cursor))
            {
                int x = mouseDragStartBounds.Left + cursor.X - mouseDragStartCursor.X;
                int y = mouseDragStartBounds.Top + cursor.Y - mouseDragStartCursor.Y;
                MoveToWorkAreaPosition(x, y);
            }
            e.Handled = true;
        };
        dragHeader.PreviewMouseLeftButtonUp += (_, _) => EndMouseDrag();
        dragHeader.LostMouseCapture += (_, _) => EndMouseDrag();

        var categoryGrid = new UniformGrid { Columns = EmojiCatalog.Categories.Length };
        foreach (var category in EmojiCatalog.Categories)
        {
            var tab = CreateCategoryButton(category);
            categoryTabs[category.Category] = tab;
            categoryGrid.Children.Add(tab.Button);
        }
        var categoryTray = new Border
        {
            Background = SoftKeyKeyDesign.TraySurface,
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(3),
            Margin = new Thickness(0, 0, 0, 8),
            SnapsToDevicePixels = true,
            UseLayoutRounding = true,
            Child = categoryGrid
        };

        var metaRow = new DockPanel { LastChildFill = false, Margin = new Thickness(2, 0, 2, 6) };
        DockPanel.SetDock(categoryTitle, Dock.Left);
        DockPanel.SetDock(rangeText, Dock.Right);
        metaRow.Children.Add(categoryTitle);
        metaRow.Children.Add(rangeText);

        emojiGrid = new EmojiArrowGrid(
            columns: 6,
            visibleRows: 4,
            cellSize: 46,
            cellGap: 7,
            tileCornerRadius: 9,
            flashOnClick: true,
            onPick: entry =>
            {
                SetSearchMode(false);
                this.insertEmoji?.Invoke(entry.Symbol);
            },
            colorEnabled: colorEnabled);
        emojiGrid.RangeChanged += () => rangeText.Text = emojiGrid.RangeText;
        emojiGrid.HoveredEntryChanged += UpdateHoverPreview;

        previewChip = new Border
        {
            Width = 28,
            Height = 28,
            CornerRadius = new CornerRadius(6),
            Background = SoftKeyPopupDesign.CardSurface,
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
            SnapsToDevicePixels = true,
            Child = previewChipIconHost
        };
        previewNameText = new TextBlock
        {
            FontSize = 12,
            Foreground = SoftKeyPopupDesign.SecondaryText,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Text = "Peka på en emoji för namn"
        };
        var previewDock = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(previewChip, Dock.Left);
        previewDock.Children.Add(previewChip);
        previewDock.Children.Add(previewNameText);

        DockPanel.SetDock(emojiGrid.PagerControl, Dock.Right);
        emojiGrid.PagerControl.Margin = new Thickness(10, 0, 0, 0);
        emojiGrid.PagerControl.VerticalAlignment = VerticalAlignment.Center;
        var footerBar = new Border
        {
            Background = SoftKeyPopupDesign.TitleBarSurface,
            BorderBrush = FooterBorderBrush,
            BorderThickness = new Thickness(0, 1, 0, 0),
            CornerRadius = new CornerRadius(0, 0, 10, 10),
            Padding = new Thickness(12, 8, 12, 8),
            SnapsToDevicePixels = true,
            Child = new DockPanel
            {
                Children = { emojiGrid.PagerControl, previewDock }
            }
        };

        var mainBody = new StackPanel
        {
            Margin = new Thickness(12, 10, 12, 10),
            Children = { searchField, categoryTray, metaRow, emojiGrid }
        };
        var shell = new StackPanel { Children = { dragHeader, mainBody, footerBar } };
        Content = SoftKeyPopupDesign.SurfaceFrame(shell, SoftKeyPopupDesign.DialogSurface);

        caretTimer.Tick += (_, _) =>
        {
            caretVisible = !caretVisible;
            SyncSearchFieldUi();
        };
        Loaded += (_, _) =>
        {
            double dpi = CurrentDpiScale();
            if (Math.Abs(dpi - renderedDpiScale) > 0.01)
            {
                RefreshCategoryIcons();
                UpdateHoverPreview(currentHoveredEntry);
            }
        };
        Closed += (_, _) =>
        {
            EndMouseDrag();
            caretTimer.Stop();
            IsSearchModeActive = false;
        };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            e.Handled = true;
            Close();
        };

        RefreshCategoryIcons();
        RefreshCategories();
        SyncSearchFieldUi();
        RefreshList(resetPosition: true);
    }

    double CurrentDpiScale() => IsLoaded ? VisualTreeHelper.GetDpi(this).DpiScaleX : 1.0;

    public bool IsMoveAreaAt(Point screen)
        => IsVisible && ContainsElement(dragHeader, screen) && !ContainsElement(closeButton, screen);

    internal bool MoveToWorkAreaPosition(int left, int top)
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero || !Native.GetWindowRect(handle, out var bounds)) return false;
        var constrained = DragKeyScreenBounds.ConstrainToWorkArea(new Native.RECT
        {
            Left = left,
            Top = top,
            Right = left + (bounds.Right - bounds.Left),
            Bottom = top + (bounds.Bottom - bounds.Top)
        });
        HasManualPosition = true;
        if (constrained.Left != bounds.Left || constrained.Top != bounds.Top)
        {
            if (!Native.MoveWithoutActivation(handle, constrained.Left, constrained.Top)) return false;
            mouseDragLastPosition = new Native.POINT { X = constrained.Left, Y = constrained.Top };
        }
        return true;
    }

    void EndMouseDrag()
    {
        isMouseDragging = false;
        RefreshDragGripVisual();
        if (Mouse.Captured == dragHeader) Mouse.Capture(null);
    }

    void RefreshDragGripVisual()
    {
        dragGripPill.Background = isMouseDragging
            ? SoftKeyPopupDesign.Accent
            : dragHeader.IsMouseOver && !closeButton.IsMouseOver
                ? DragGripHoverBrush
                : DragGripBrush;
    }

    bool IsDescendantButton(DependencyObject source)
    {
        for (var current = source; current != null && current != dragHeader;)
        {
            if (current is ButtonBase) return true;
            current = current is Visual ? VisualTreeHelper.GetParent(current) : LogicalTreeHelper.GetParent(current);
        }
        return false;
    }

    static bool ContainsElement(FrameworkElement element, Point screen)
    {
        if (element is not { IsVisible: true, ActualWidth: > 0, ActualHeight: > 0 }
            || PresentationSource.FromVisual(element) == null)
            return false;
        var topLeft = element.PointToScreen(new Point(0, 0));
        var bottomRight = element.PointToScreen(new Point(element.ActualWidth, element.ActualHeight));
        return screen.X >= topLeft.X && screen.X <= bottomRight.X
            && screen.Y >= topLeft.Y && screen.Y <= bottomRight.Y;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var handle = new WindowInteropHelper(this).Handle;
        Native.NoActivate(handle);
        HwndSource.FromHwnd(handle)?.AddHook(FilterActivation);
    }

    static IntPtr FilterActivation(IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message != Native.WmMouseActivate) return IntPtr.Zero;
        handled = true;
        return new IntPtr(Native.MaNoActivate);
    }

    public void SetSearchMode(bool active)
    {
        if (IsSearchModeActive == active)
        {
            if (active)
            {
                caretVisible = true;
                SyncSearchFieldUi();
            }
            return;
        }

        IsSearchModeActive = active;
        caretVisible = active;
        if (active) caretTimer.Start();
        else caretTimer.Stop();
        SyncSearchFieldUi();
        SearchModeChanged?.Invoke();
    }

    public bool HandleVirtualKey(KeyDef key, string keyText)
    {
        if (!IsSearchModeActive) return false;
        if (key.Label == "Enter")
        {
            SetSearchMode(false);
            return true;
        }
        if (key.Label == "BkSp")
        {
            if (searchQuery.Length > 0)
            {
                int prevLen = searchQuery.Length;
                var info = new StringInfo(searchQuery);
                searchQuery = info.LengthInTextElements <= 1
                    ? ""
                    : info.SubstringByTextElements(0, info.LengthInTextElements - 1);
                if (searchQuery.Length != prevLen)
                {
                    ResetCaretBlink();
                    SyncSearchFieldUi();
                    RefreshList(resetPosition: true);
                }
            }
            return true;
        }
        if (key.Label == "Del")
        {
            if (searchQuery.Length > 0)
            {
                searchQuery = "";
                ResetCaretBlink();
                SyncSearchFieldUi();
                RefreshList(resetPosition: true);
            }
            return true;
        }
        if (key.Label == "Space")
        {
            if (searchQuery.Length > 0 && searchQuery.Length < 64 && !searchQuery.EndsWith(' '))
            {
                searchQuery += " ";
                ResetCaretBlink();
                SyncSearchFieldUi();
                RefreshList(resetPosition: true);
            }
            return true;
        }
        if (!string.IsNullOrEmpty(keyText) && !char.IsControl(keyText[0]) && searchQuery.Length + keyText.Length <= 64)
        {
            searchQuery += keyText;
            ResetCaretBlink();
            SyncSearchFieldUi();
            RefreshList(resetPosition: true);
        }
        return true;
    }

    public void UpdateRecent(IReadOnlyList<string> recent)
    {
        recentEmojis = recent;
        if (activeCategory == EmojiCategory.Recent && string.IsNullOrWhiteSpace(searchQuery))
            RefreshList(resetPosition: false);
    }

    void UpdateHoverPreview(EmojiEntry entry)
    {
        currentHoveredEntry = entry;
        if (entry == null)
        {
            previewChip.Visibility = Visibility.Collapsed;
            previewChipIconHost.Content = null;
            previewNameText.Text = "Peka på en emoji för namn";
            previewNameText.FontWeight = FontWeights.Normal;
            previewNameText.Foreground = SoftKeyPopupDesign.SecondaryText;
            return;
        }

        previewChipIconHost.Content = EmojiRenderer.CreateVisual(entry.Symbol, 18, CurrentDpiScale(), colorEnabled);
        previewChip.Visibility = Visibility.Visible;
        previewNameText.Text = entry.Name;
        previewNameText.FontWeight = FontWeights.SemiBold;
        previewNameText.Foreground = SoftKeyPopupDesign.PrimaryText;
    }

    void ResetCaretBlink()
    {
        if (!IsSearchModeActive) return;
        caretVisible = true;
        caretTimer.Stop();
        caretTimer.Start();
    }

    void SyncSearchFieldUi()
    {
        bool empty = searchQuery.Length == 0;
        searchDisplayText.Text = searchQuery;
        searchPlaceholderText.Text = IsSearchModeActive
            ? "Skriv på tangentbordet för att söka…"
            : "Sök bland alla emojis…";
        searchPlaceholderText.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        clearSearchButton.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        searchCaret.Visibility = IsSearchModeActive && caretVisible ? Visibility.Visible : Visibility.Collapsed;
        searchField.BorderBrush = IsSearchModeActive ? SoftKeyPopupDesign.Accent : SoftKeyPopupDesign.ControlOutline;
        searchField.BorderThickness = new Thickness(IsSearchModeActive ? 1.5 : 1);
    }

    void RefreshCategoryIcons()
    {
        renderedDpiScale = CurrentDpiScale();
        foreach (var info in EmojiCatalog.Categories)
        {
            if (categoryTabs.TryGetValue(info.Category, out var tab))
                tab.IconHost.Content = EmojiRenderer.CreateVisual(info.Icon, 18, renderedDpiScale, colorEnabled);
        }
    }

    void RefreshCategories()
    {
        foreach (var (category, tab) in categoryTabs)
        {
            bool active = category == activeCategory;
            tab.Button.Background = active ? SoftKeyPopupDesign.CardSurface : Brushes.Transparent;
            tab.Button.BorderBrush = active ? SoftKeyPopupDesign.CardBorder : Brushes.Transparent;
            tab.Indicator.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    void RefreshList(bool resetPosition)
    {
        var filtered = EmojiCatalog.Filter(activeCategory, searchQuery, recentEmojis);
        string empty = !string.IsNullOrWhiteSpace(searchQuery)
            ? $"Inga emojis matchar ”{searchQuery.Trim()}”."
            : activeCategory == EmojiCategory.Recent
                ? "Inga nyligen använda emojis ännu. Klicka på en emoji för att spara den här."
                : "Inga emojis i den här kategorin.";

        emojiGrid.SetItems(filtered, empty, resetPosition: resetPosition);

        if (!string.IsNullOrWhiteSpace(searchQuery))
            categoryTitle.Text = $"Sökresultat ({filtered.Length})";
        else
        {
            var info = Array.Find(EmojiCatalog.Categories, c => c.Category == activeCategory);
            categoryTitle.Text = $"{info?.Title ?? "Emojis"} ({filtered.Length})";
        }
    }

    Button CreateClearSearchButton()
    {
        var button = new Button
        {
            Width = 30,
            Height = 30,
            Margin = new Thickness(2, 0, 4, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Focusable = false,
            ToolTip = "Rensa sökning",
            Visibility = Visibility.Collapsed,
            Template = SoftKeyButtonDesign.ButtonTemplate(6),
            Content = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 3,3 L 11,11 M 11,3 L 3,11"),
                Width = 10,
                Height = 10,
                Stretch = Stretch.Uniform,
                Stroke = SoftKeyPopupDesign.SecondaryText,
                StrokeThickness = 1.5,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                IsHitTestVisible = false
            }
        };
        AutomationProperties.SetName(button, "Rensa sökning");
        button.MouseEnter += (_, _) => SoftKeyHoverTransition.Apply(button, Control.BackgroundProperty, SoftKeyPopupDesign.ActionSurface);
        button.MouseLeave += (_, _) => SoftKeyHoverTransition.Apply(button, Control.BackgroundProperty, Brushes.Transparent);
        button.Click += (_, _) =>
        {
            searchQuery = "";
            SetSearchMode(true);
            SyncSearchFieldUi();
            RefreshList(resetPosition: true);
        };
        return button;
    }

    Button CreateCloseButton()
    {
        var icon = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M 3,3 L 13,13 M 13,3 L 3,13"),
            Width = 12,
            Height = 12,
            Stretch = Stretch.Uniform,
            StrokeThickness = 1.75,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            IsHitTestVisible = false
        };
        icon.SetBinding(System.Windows.Shapes.Shape.StrokeProperty, new Binding(nameof(Foreground))
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Button), 1)
        });

        var button = new Button
        {
            Width = 34,
            Height = 30,
            Margin = new Thickness(0),
            Cursor = Cursors.Arrow,
            Background = Brushes.Transparent,
            Foreground = SoftKeyPopupDesign.SecondaryText,
            BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Content = icon,
            Focusable = false,
            ToolTip = "Stäng (Esc)",
            Template = SoftKeyButtonDesign.ButtonTemplate(8)
        };
        AutomationProperties.SetName(button, "Stäng");
        button.MouseEnter += (_, _) =>
        {
            RefreshDragGripVisual();
            SoftKeyHoverTransition.Apply(button, Control.BackgroundProperty, SoftKeyPopupDesign.ErrorText);
            SoftKeyHoverTransition.Apply(button, Control.ForegroundProperty, SoftKeyPopupDesign.OnAccentText);
        };
        button.MouseLeave += (_, _) =>
        {
            RefreshDragGripVisual();
            SoftKeyHoverTransition.Apply(button, Control.BackgroundProperty, Brushes.Transparent);
            SoftKeyHoverTransition.Apply(button, Control.ForegroundProperty, SoftKeyPopupDesign.SecondaryText);
        };
        button.Click += (_, _) => Close();
        return button;
    }

    (Button Button, ContentControl IconHost, Border Indicator) CreateCategoryButton(EmojiCategoryInfo info)
    {
        var iconHost = new ContentControl
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };
        var indicator = new Border
        {
            Width = 14,
            Height = 2.5,
            CornerRadius = new CornerRadius(1.25),
            Background = SoftKeyPopupDesign.Accent,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 0, 2),
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false
        };
        var content = new Grid
        {
            Children = { iconHost, indicator }
        };
        var button = new Button
        {
            Height = 34,
            Margin = new Thickness(1, 0, 1, 0),
            Padding = new Thickness(0),
            Background = Brushes.Transparent,
            BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(1),
            ToolTip = info.Title,
            Focusable = false,
            Template = SoftKeyButtonDesign.ButtonTemplate(7),
            Content = content
        };
        AutomationProperties.SetName(button, info.Title);
        button.MouseEnter += (_, _) =>
        {
            if (activeCategory == info.Category) return;
            SoftKeyHoverTransition.Apply(button, Control.BackgroundProperty, CategoryPillHover);
        };
        button.MouseLeave += (_, _) =>
        {
            if (activeCategory == info.Category) return;
            SoftKeyHoverTransition.Apply(button, Control.BackgroundProperty, Brushes.Transparent);
        };
        button.Click += (_, _) =>
        {
            activeCategory = info.Category;
            searchQuery = "";
            SetSearchMode(false);
            SyncSearchFieldUi();
            RefreshCategories();
            RefreshList(resetPosition: true);
        };
        return (button, iconHost, indicator);
    }
}
