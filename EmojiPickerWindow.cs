using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Documents;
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
    readonly Button finishSearchButton;
    readonly TextBlock searchDisplayText;
    readonly TextBlock searchTail = new() { FontSize = 16, VerticalAlignment = VerticalAlignment.Center };
    readonly StackPanel searchRow;
    readonly TranslateTransform textOffset = new();
    readonly TextBlock searchPlaceholderText;
    readonly Border searchCaret;
    readonly DispatcherTimer caretTimer = new() { Interval = TimeSpan.FromMilliseconds(530) };
    readonly Dictionary<EmojiCategory, (Button Button, ContentControl IconHost, Border Indicator)> categoryTabs = new();
    readonly TextBlock categoryTitle = new() { FontSize = 17, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.PrimaryText };
    readonly TextBlock rangeText = new() { VerticalAlignment = VerticalAlignment.Center, FontSize = 14, Foreground = SoftKeyPopupDesign.SecondaryText };
    readonly EmojiArrowGrid emojiGrid;
    readonly EmojiArrowGrid favoriteGrid;
    readonly Button addFavoriteButton;
    const int Columns = 6;
    const double TileHeight = 50, TileGap = 6;
    readonly Border previewChip;
    readonly ContentControl previewChipIconHost = new() { IsHitTestVisible = false };
    readonly TextBlock previewNameText;

    EmojiCategory activeCategory = EmojiCategory.All;
    EmojiEntry currentHoveredEntry;
    IReadOnlyList<string> recentEmojis;
    double renderedDpiScale = 1.0;
    internal EmojiSearchEditor Editor { get; } = new();
    string searchQuery => Editor.Text;
    readonly Button pinButton;
    readonly Func<string[], bool> saveFavorites;
    string[] favorites;
    enum FavoriteAction { None, Add, Remove }
    FavoriteAction favoriteAction;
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

    public EmojiPickerWindow(IReadOnlyList<string> recentEmojis, bool topmost, bool colorEnabled, Action<string> insertEmoji,
        string[] favorites = null, Func<string[], bool> saveFavorites = null)
    {
        this.recentEmojis = recentEmojis;
        this.colorEnabled = colorEnabled;
        this.insertEmoji = insertEmoji;
        this.favorites = EmojiCatalog.NormalizeFavorites(favorites) ?? Array.Empty<string>();
        this.saveFavorites = saveFavorites;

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
            Width = 19,
            Height = 19,
            Margin = new Thickness(10, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };

        clearSearchButton = CreateClearSearchButton();
        DockPanel.SetDock(clearSearchButton, Dock.Right);

        searchDisplayText = new TextBlock
        {
            FontSize = 16,
            Foreground = SoftKeyPopupDesign.PrimaryText,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.NoWrap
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
            FontSize = 16,
            Foreground = SoftKeyPopupDesign.SecondaryText,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };

        searchRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            RenderTransform = textOffset,
            Children = { searchDisplayText, searchCaret, searchTail }
        };
        var searchContent = new Grid
        {
            VerticalAlignment = VerticalAlignment.Center, ClipToBounds = true,
            Children = { searchPlaceholderText, searchRow }
        };
        searchContent.SizeChanged += (_, _) => PositionSearchCaret();
        searchRow.SizeChanged += (_, _) => PositionSearchCaret();
        DockPanel.SetDock(searchIcon, Dock.Left);
        searchButton = new Button
        {
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(4, 5, 6, 5),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
            Focusable = false,
            Template = SoftKeyButtonDesign.ButtonTemplate(6, HorizontalAlignment.Stretch),
            Content = new DockPanel { Children = { searchIcon, searchContent } },
            ToolTip = "Sök med SoftKey-tangentbordet utan att lämna ditt skrivfält"
        };
        AutomationProperties.SetName(searchButton, "Sök bland alla emojis");
        searchButton.Click += (_, _) => SetSearchMode(true);

        finishSearchButton = EmojiArrowGrid.CreatePill("Klar", "M2,8 L7,13 L18,2", primary: true);
        finishSearchButton.Width = 82;
        finishSearchButton.Margin = new Thickness(0, 0, 3, 0);
        finishSearchButton.Click += (_, _) => SetSearchMode(false);
        AutomationProperties.SetHelpText(finishSearchButton, "Lämna sökningen och skriv i ditt program igen.");
        DockPanel.SetDock(finishSearchButton, Dock.Right);
        var fieldDock = new DockPanel { Children = { finishSearchButton, clearSearchButton, searchButton } };
        searchField = new Border
        {
            Height = 44,
            Background = SoftKeyPopupDesign.CardSurface,
            BorderBrush = SoftKeyPopupDesign.ControlOutline,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            Child = fieldDock
        };

        var headerIcon = SoftKeyPopupDesign.TitleIcon(KeyboardWindow.EmojiMenuIcon);
        headerIcon.Width = 19;
        headerIcon.Height = 19;
        var headerLabel = new TextBlock
        {
            Text = Title,
            FontSize = 15,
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
            Height = 40,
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

        var star = (System.Windows.Shapes.Path)CategoryIcon(EmojiCategory.Favorites);
        star.Width = star.Height = 18;
        star.Fill = star.Stroke = FrozenBrush(0xFF, 0xD5, 0x95, 0x16);
        star.Margin = new Thickness(1, 0, 7, 0);
        addFavoriteButton = new Button
        {
            Content = "+  Lägg till", FontSize = 15, FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.PrimaryText, Background = Brushes.Transparent,
            Focusable = false, Width = 96, Height = 38, BorderThickness = new Thickness(0),
            Template = SoftKeyButtonDesign.ButtonTemplate(8)
        };
        AutomationProperties.SetName(addFavoriteButton, "Lägg till");
        AutomationProperties.SetHelpText(addFavoriteButton, "Välj en emoji att lägga till i favoriter.");
        addFavoriteButton.MouseEnter += (_, _) => SoftKeyHoverTransition.Apply(addFavoriteButton,
            Control.BackgroundProperty, SoftKeyPopupDesign.CardSurface);
        addFavoriteButton.MouseLeave += (_, _) => SoftKeyHoverTransition.Apply(addFavoriteButton,
            Control.BackgroundProperty, Brushes.Transparent);
        addFavoriteButton.Click += (_, _) => StartFavoriteAction(FavoriteAction.Add);
        DockPanel.SetDock(addFavoriteButton, Dock.Right);
        var favoriteHeader = new DockPanel
        {
            Height = 39, Children =
            {
                addFavoriteButton, star,
                new TextBlock { Text = "Favoriter", FontSize = 17, FontWeight = FontWeights.SemiBold,
                    VerticalAlignment = VerticalAlignment.Center }
            }
        };
        favoriteGrid = new EmojiArrowGrid(Columns, 1, TileHeight, TileGap, 9, true, PickEmoji,
            colorEnabled, wide: true, showPager: false);
        favoriteGrid.HoveredEntryChanged += UpdateHoverPreview;

        var categoryGrid = new UniformGrid { Columns = EmojiCatalog.Categories.Length };
        foreach (var category in EmojiCatalog.Categories)
        {
            var tab = CreateCategoryButton(category);
            categoryTabs[category.Category] = tab;
            categoryGrid.Children.Add(tab.Button);
        }
        var categoryTray = new Border
        {
            Background = Brushes.Transparent,
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(0, 1, 0, 1),
            Padding = new Thickness(0, 2, 0, 2),
            Margin = new Thickness(0, 8, 0, 0),
            SnapsToDevicePixels = true,
            UseLayoutRounding = true,
            Child = categoryGrid
        };

        var metaRow = new DockPanel { LastChildFill = false, Height = 36, Margin = new Thickness(1, 0, 1, 0) };
        categoryTitle.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(categoryTitle, Dock.Left);
        DockPanel.SetDock(rangeText, Dock.Right);
        metaRow.Children.Add(categoryTitle);
        metaRow.Children.Add(rangeText);

        emojiGrid = new EmojiArrowGrid(Columns, 2, TileHeight, TileGap, 9, true, PickEmoji, colorEnabled, wide: true);
        emojiGrid.RangeChanged += () => rangeText.Text = emojiGrid.RangeText;
        emojiGrid.HoveredEntryChanged += UpdateHoverPreview;

        previewChip = new Border
        {
            Width = 36,
            Height = 36,
            CornerRadius = new CornerRadius(6),
            Background = Brushes.Transparent,
            Margin = new Thickness(0, 0, 10, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
            SnapsToDevicePixels = true,
            Child = previewChipIconHost
        };
        previewNameText = new TextBlock
        {
            FontSize = 15,
            Foreground = SoftKeyPopupDesign.SecondaryText,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Text = "Peka på en emoji för namn"
        };
        var previewDock = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(previewChip, Dock.Left);
        previewDock.Children.Add(previewChip);
        previewDock.Children.Add(previewNameText);

        pinButton = SoftKeyButtonDesign.Action("Fäst");
        pinButton.Width = 92;
        pinButton.Height = 40;
        pinButton.Margin = new Thickness(12, 0, 0, 0);
        pinButton.Focusable = false;
        pinButton.Click += (_, _) =>
        {
            if (favoriteAction != FavoriteAction.None) StartFavoriteAction(FavoriteAction.None);
            else StartFavoriteAction(activeCategory == EmojiCategory.Favorites ? FavoriteAction.Remove : FavoriteAction.Add);
        };
        RefreshPinButton();
        DockPanel.SetDock(pinButton, Dock.Right);
        var footerBar = new Border
        {
            Background = SoftKeyPopupDesign.TitleBarSurface,
            BorderBrush = FooterBorderBrush,
            BorderThickness = new Thickness(0, 1, 0, 0),
            CornerRadius = new CornerRadius(0, 0, 10, 10),
            Padding = new Thickness(12, 5, 12, 5),
            SnapsToDevicePixels = true,
            Child = new DockPanel
            {
                Children = { pinButton, previewDock }
            }
        };

        var mainBody = new StackPanel
        {
            Width = emojiGrid.Width, Margin = new Thickness(14, 10, 14, 8),
            Children = { searchField, favoriteHeader, favoriteGrid, categoryTray, metaRow, emojiGrid, emojiGrid.PagerControl }
        };
        var shell = new StackPanel { Width = emojiGrid.Width + 28, Children = { dragHeader, mainBody, footerBar } };
        Content = SoftKeyPopupDesign.SurfaceFrame(shell, SoftKeyPopupDesign.DialogSurface);

        caretTimer.Tick += (_, _) =>
        {
            caretVisible = !caretVisible;
            searchCaret.Opacity = caretVisible ? 1 : 0;
        };
        Loaded += (_, _) =>
        {
            FitWorkArea();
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
        RefreshFavorites();
        SyncSearchFieldUi();
        RefreshList(resetPosition: true);
    }

    double CurrentDpiScale() => IsLoaded ? VisualTreeHelper.GetDpi(this).DpiScaleX : 1.0;

    void FitWorkArea()
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (!Native.GetWindowRect(handle, out var bounds) || !WindowPositioning.TryWorkArea(bounds, out var work)) return;
        var frame = (FrameworkElement)Content;
        var scale = Math.Min(1, Math.Min((work.Right - work.Left) / (ActualWidth * CurrentDpiScale()),
            (work.Bottom - work.Top) / (ActualHeight * CurrentDpiScale())));
        if (scale > 0 && scale < 1) frame.LayoutTransform = new ScaleTransform(scale, scale);
    }

    void ShowSearchText()
    {
        searchDisplayText.Inlines.Clear();
        searchTail.Inlines.Clear();
        searchDisplayText.Inlines.Add(new Run(searchQuery[..Editor.Start]));
        if (Editor.Start != Editor.End)
        {
            var selection = new Run(searchQuery[Editor.Start..Editor.End])
                { Background = SoftKeyPopupDesign.ActionPressed, Foreground = SoftKeyPopupDesign.PrimaryText };
            (Editor.Caret == Editor.Start ? searchTail : searchDisplayText).Inlines.Add(selection);
        }
        searchTail.Inlines.Add(new Run(searchQuery[Editor.End..]));
        searchDisplayText.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        PositionSearchCaret();
    }

    void PositionSearchCaret()
    {
        if (searchRow.Parent is not Grid viewport || viewport.ActualWidth <= 0) return;
        double x = searchDisplayText.DesiredSize.Width;
        textOffset.X = Math.Min(0, viewport.ActualWidth - x - 5);
    }

    static FrameworkElement CategoryIcon(EmojiCategory category)
    {
        string shape = category switch
        {
            EmojiCategory.All => "M3 3H10V10H3Z M14 3H21V10H14Z M3 14H10V21H3Z M14 14H21V21H14Z",
            EmojiCategory.Favorites => "M12 2L15.1 8.6 22 9.6 17 14.5 18.2 21.5 12 18.2 5.8 21.5 7 14.5 2 9.6 8.9 8.6Z",
            EmojiCategory.Recent => "M12 2A10 10 0 1 1 11.99 2Z M12 6V12H17",
            EmojiCategory.Smileys => "M12 2A10 10 0 1 1 11.99 2Z M8.7 9V9.7 M15.3 9V9.7 M8 14Q12 19 16 14",
            EmojiCategory.Hands => "M6 13V6A1.8 1.8 0 0 1 9.6 6V11 M9.6 6V3.9A1.8 1.8 0 0 1 13.2 3.9V11 M13.2 6A1.8 1.8 0 0 1 16.8 6V12 M16.8 8A1.8 1.8 0 0 1 20.4 8V14C20.4 23 10 24 6 19L2.4 14A1.8 1.8 0 0 1 5 11.6L8 14.6",
            EmojiCategory.Hearts => "M12 21L3.8 13C-2 6.8 6.2 -1 12 6.1C17.8 -1 26 6.8 20.2 13Z",
            EmojiCategory.Nature => "M5 18C-2 3 15 6 20 2C23 15 16 23 5 18Z M2 22L15 10",
            EmojiCategory.Food => "M3 8H17V14Q17 19 12 19H8Q3 19 3 14Z M17 9H19A3 3 0 0 1 19 15H17 M2 22H19 M7 5C9 4 5 3 7 1 M13 5C15 4 11 3 13 1",
            _ => "M2 9L4 7 12 9 18 3Q22 1 21 5L15 12 17 20 15 22 11 15 6 19 6 22 4 22 3 19 1 18 1 16 5 16 9 12Z"
        };
        var icon = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse(shape), Width = 22, Height = 22, Stretch = Stretch.Uniform,
            StrokeThickness = 1.8, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round, IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center
        };
        icon.SetBinding(System.Windows.Shapes.Shape.StrokeProperty, new Binding(nameof(Foreground))
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Button), 1)
        });
        return icon;
    }

    void RefreshFavorites()
    {
        favoriteGrid.SetItems(favorites.Take(Columns).Select(EmojiCatalog.FindOrFallback).ToArray(),
            "Välj Lägg till och sedan en emoji.");
    }

    void StartFavoriteAction(FavoriteAction action)
    {
        SetSearchMode(false);
        favoriteAction = action;
        if (action == FavoriteAction.Add && activeCategory == EmojiCategory.Favorites)
            SelectCategory(EmojiCategory.All);
        RefreshPinButton();
        UpdateHoverPreview(null);
    }

    void RefreshPinButton()
    {
        bool choosing = favoriteAction != FavoriteAction.None;
        bool inFavorites = activeCategory == EmojiCategory.Favorites;
        var label = choosing ? "Avbryt" : inFavorites ? "Lossa" : "Fäst";
        addFavoriteButton.Visibility = choosing ? Visibility.Hidden : Visibility.Visible;
        pinButton.IsEnabled = choosing || !inFavorites || favorites.Length > 0;
        pinButton.Opacity = pinButton.IsEnabled ? 1 : 0.45;
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        if (!choosing) row.Children.Add(CategoryIcon(EmojiCategory.Favorites));
        row.Children.Add(new TextBlock { Text = label, FontSize = 15, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(choosing ? 0 : 8, 0, 0, 0) });
        pinButton.Content = row;
        AutomationProperties.SetName(pinButton, label);
    }

    void PickEmoji(EmojiEntry entry)
    {
        SetSearchMode(false);
        if (favoriteAction == FavoriteAction.None)
        {
            insertEmoji?.Invoke(entry.Symbol);
            return;
        }

        bool remove = favoriteAction == FavoriteAction.Remove;
        bool alreadyPinned = favorites.Contains(entry.Symbol);
        UpdateHoverPreview(null);
        if (remove && !alreadyPinned)
        {
            previewNameText.Text = "Välj en av dina favoriter att lossa";
            return;
        }
        // Keep all favorites in the star tab. The most recently pinned six
        // are always visible, even when adding from search or another category.
        var others = favorites.Where(s => s != entry.Symbol);
        var updated = (remove ? others : others.Prepend(entry.Symbol)).ToArray();
        if (saveFavorites != null && !saveFavorites(updated))
        {
            previewNameText.Text = "Favoriterna kunde inte sparas";
            return;
        }
        favorites = updated;
        favoriteAction = FavoriteAction.None;
        RefreshFavorites();
        RefreshPinButton();
        if (activeCategory == EmojiCategory.Favorites) RefreshList(false);
        previewNameText.Text = remove ? "Borttagen från favoriter" :
            alreadyPinned ? "Flyttad först i favoriter" : "Tillagd i favoriter";
    }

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
        if (!active) Editor.Leave();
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
        if (key.Label is "PgU" or "PgD")
        {
            emojiGrid.StepPage(key.Label == "PgU" ? -1 : 1);
            return true;
        }
        var previous = searchQuery;
        Editor.Press(key, keyText);
        ResetCaretBlink();
        SyncSearchFieldUi();
        if (previous != searchQuery) RefreshList(resetPosition: true);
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
        if (entry == null || favoriteAction != FavoriteAction.None)
        {
            previewChip.Visibility = Visibility.Collapsed;
            previewChipIconHost.Content = null;
            previewNameText.Text = favoriteAction switch
            {
                FavoriteAction.Add => "Välj en emoji att fästa",
                FavoriteAction.Remove => "Välj en favorit att lossa",
                _ => "Peka på en emoji för namn"
            };
            previewNameText.FontWeight = FontWeights.Normal;
            previewNameText.Foreground = SoftKeyPopupDesign.SecondaryText;
            return;
        }

        previewChipIconHost.Content = EmojiRenderer.CreateVisual(entry.Symbol, 32, CurrentDpiScale(), colorEnabled);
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
        ShowSearchText();
        searchPlaceholderText.Text = "Sök bland alla emojis…";
        searchPlaceholderText.Margin = new Thickness(IsSearchModeActive ? 5 : 0, 0, 0, 0);
        searchPlaceholderText.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        clearSearchButton.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        finishSearchButton.Visibility = IsSearchModeActive ? Visibility.Visible : Visibility.Collapsed;
        searchCaret.Visibility = IsSearchModeActive ? Visibility.Visible : Visibility.Collapsed;
        searchCaret.Opacity = caretVisible ? 1 : 0;
        searchField.BorderBrush = IsSearchModeActive ? SoftKeyPopupDesign.Accent : SoftKeyPopupDesign.ControlOutline;
        searchField.BorderThickness = new Thickness(IsSearchModeActive ? 1.5 : 1);
    }

    void RefreshCategoryIcons()
    {
        renderedDpiScale = CurrentDpiScale();
        foreach (var info in EmojiCatalog.Categories)
        {
            if (categoryTabs.TryGetValue(info.Category, out var tab))
                tab.IconHost.Content = CategoryIcon(info.Category);
        }
    }

    void RefreshCategories()
    {
        foreach (var (category, tab) in categoryTabs)
        {
            bool active = category == activeCategory;
            SoftKeyHoverTransition.Apply(tab.Button, Control.BackgroundProperty, active ? SoftKeyPopupDesign.FieldSelected : Brushes.Transparent, animate: false);
            tab.Button.Foreground = active ? SoftKeyPopupDesign.ActionText : SoftKeyPopupDesign.PrimaryText;
            AutomationProperties.SetItemStatus(tab.Button, active ? "Vald" : "");
            tab.Indicator.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    void RefreshList(bool resetPosition)
    {
        var filtered = EmojiCatalog.Filter(activeCategory, searchQuery, recentEmojis, favorites);
        string empty = !string.IsNullOrWhiteSpace(searchQuery)
            ? $"Inga emojis matchar ”{searchQuery.Trim()}”."
            : activeCategory == EmojiCategory.Favorites ? "Välj Lägg till och sedan en emoji för att spara din första favorit."
            : activeCategory == EmojiCategory.Recent
                ? "Inga nyligen använda emojis ännu. Klicka på en emoji för att spara den här."
                : "Inga emojis i den här kategorin.";

        emojiGrid.SetItems(filtered, empty, resetPosition: resetPosition);

        if (!string.IsNullOrWhiteSpace(searchQuery))
            categoryTitle.Text = "Sökresultat";
        else
        {
            var info = Array.Find(EmojiCatalog.Categories, c => c.Category == activeCategory);
            categoryTitle.Text = info?.Title ?? "Emojis";
        }
    }

    Button CreateClearSearchButton()
    {
        var button = new Button
        {
            Width = 38,
            Height = 38,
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
            Editor.Clear();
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
            Width = 42,
            Height = 40,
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
            Width = 24,
            Height = 3,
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
            Height = 38, Width = 38, Children = { iconHost, indicator }
        };
        var button = new Button
        {
            Height = 40,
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
        button.Click += (_, _) => SelectCategory(info.Category);
        return (button, iconHost, indicator);
    }

    void SelectCategory(EmojiCategory category)
    {
        activeCategory = category;
        RefreshPinButton();
        Editor.Clear();
        SetSearchMode(false);
        SyncSearchFieldUi();
        RefreshCategories();
        RefreshList(resetPosition: true);
    }
}
