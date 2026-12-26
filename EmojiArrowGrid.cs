using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

sealed class EmojiArrowGrid : Grid
{
    static readonly Brush TileBorderIdle = SoftKeyTheme.Paint(0xDFDCD4, 0x454E59);
    static readonly Brush StageSurface = SoftKeyTheme.Paint(0xECEAE3, 0x14181E);
    static readonly Brush ProgressTrack = SoftKeyTheme.Paint(0xDCD8CE, 0x303844);
    const double ProgressTrackWidth = 68;
    static readonly Geometry FavoriteStarGeometry = Geometry.Parse("M12 2L15.1 8.6 22 9.6 17 14.5 18.2 21.5 12 18.2 5.8 21.5 7 14.5 2 9.6 8.9 8.6Z");

    readonly int columns;
    readonly int visibleRows;
    readonly double cellSize;
    readonly bool flashOnClick;
    readonly bool wide;
    readonly Action<EmojiEntry> onPick;

    readonly Grid grid;
    readonly Grid viewport;
    readonly Border stage;
    readonly TranslateTransform gridSlide = new();
    readonly Image outgoingPage;
    readonly double pageStride;
    static readonly TimeSpan SlideDuration = TimeSpan.FromMilliseconds(300);
    Storyboard pageSlide;
    readonly Button[] cells;
    readonly ContentControl[] tileIconHosts;
    readonly System.Windows.Shapes.Path[] tileFavoriteBadges;
    readonly HashSet<string> favoriteSymbols = new(StringComparer.Ordinal);
    readonly DispatcherTimer[] flashTimers;
    readonly TextBlock emptyLabel;
    readonly Button prevButton;
    readonly Button nextButton;
    readonly TextBlock pageLabel;
    readonly Border pageProgressTrack;
    readonly Border pageProgressFill;

    IReadOnlyList<EmojiEntry> items = Array.Empty<EmojiEntry>();
    string selectedSymbol;
    bool colorEnabled;
    double renderedDpiScale = 1.0;
    int currentPage;
    int totalPages = 1;
    CancellationTokenSource pagePreparation;
    int pageDirection = 1;

    public event Action RangeChanged;
    public event Action<EmojiEntry> HoveredEntryChanged;
    public int TotalCount => items.Count;
    public string RangeText { get; private set; } = "";
    public Border PagerControl { get; }

    public EmojiArrowGrid(
        int columns,
        int visibleRows,
        double cellSize,
        double cellGap,
        double tileCornerRadius,
        bool flashOnClick,
        Action<EmojiEntry> onPick,
        bool colorEnabled = true, bool wide = false)
    {
        this.columns = columns;
        this.visibleRows = visibleRows;
        this.cellSize = cellSize;
        this.flashOnClick = flashOnClick;
        this.onPick = onPick;
        this.colorEnabled = colorEnabled;
        this.wide = wide;

        double viewportHeight = visibleRows * cellSize + (visibleRows - 1) * cellGap;
        double cellWidth = wide ? cellSize + 2 : cellSize;
        double viewportWidth = columns * cellWidth + (columns - 1) * cellGap;
        const double stageInset = 18;
        if (wide) Width = viewportWidth + stageInset;

        grid = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            RenderTransform = gridSlide,
            UseLayoutRounding = true
        };
        for (int c = 0; c < columns; c++)
        {
            if (c > 0) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(cellGap) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(cellWidth) });
        }
        for (int r = 0; r < visibleRows; r++)
        {
            if (r > 0) grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(cellGap) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(cellSize) });
        }

        int slotCount = columns * visibleRows;
        cells = new Button[slotCount];
        tileIconHosts = wide ? new ContentControl[slotCount] : null;
        tileFavoriteBadges = wide ? new System.Windows.Shapes.Path[slotCount] : null;
        flashTimers = new DispatcherTimer[slotCount];
        var tileTemplate = SoftKeyButtonDesign.ButtonTemplate(tileCornerRadius);
        for (int i = 0; i < slotCount; i++)
        {
            int slotIndex = i;
            var tile = new Button
            {
                Width = cellWidth,
                Height = cellSize,
                Margin = new Thickness(0),
                Padding = new Thickness(0),
                FontFamily = EmojiCatalog.EmojiFontFamily,
                FontSize = Math.Round(cellSize * 0.48),
                Background = SoftKeyPopupDesign.CardSurface,
                Foreground = SoftKeyPopupDesign.PrimaryText,
                BorderBrush = TileBorderIdle,
                BorderThickness = new Thickness(1),
                SnapsToDevicePixels = true,
                UseLayoutRounding = true,
                Focusable = false,
                Template = tileTemplate,
                Visibility = Visibility.Hidden
            };
            if (wide)
            {
                var iconHost = new ContentControl
                {
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    IsHitTestVisible = false
                };
                var badge = new System.Windows.Shapes.Path
                {
                    Data = FavoriteStarGeometry,
                    Width = 8,
                    Height = 8,
                    Stretch = Stretch.Uniform,
                    Fill = SoftKeyPopupDesign.IconAccent,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(0, 3, 3, 0),
                    Visibility = Visibility.Collapsed,
                    IsHitTestVisible = false
                };
                AutomationProperties.SetAutomationId(badge, "FavoriteBadge");
                tileIconHosts[i] = iconHost;
                tileFavoriteBadges[i] = badge;
                tile.Content = new Grid
                {
                    // The button template reserves one unit on each side for its border.
                    Width = cellWidth - 2,
                    Height = cellSize - 2,
                    IsHitTestVisible = false,
                    Children = { iconHost, badge }
                };
            }
            SetColumn(tile, (i % columns) * 2);
            SetRow(tile, (i / columns) * 2);
            tile.MouseEnter += (_, _) =>
            {
                UpdateTileVisual(slotIndex, hovered: true);
                if (tile.Tag is EmojiEntry hoveredEntry)
                    HoveredEntryChanged?.Invoke(hoveredEntry);
            };
            tile.MouseLeave += (_, _) => UpdateTileVisual(slotIndex, hovered: false);
            tile.Click += (_, _) => HandleTileClick(slotIndex);
            cells[i] = tile;
            grid.Children.Add(tile);
        }

        emptyLabel = new TextBlock
        {
            FontSize = wide ? 13 : 12,
            Foreground = SoftKeyPopupDesign.SecondaryText,
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12),
            Visibility = Visibility.Collapsed
        };

        viewport = new Grid
        {
            MinWidth = viewportWidth,
            Height = viewportHeight,
            ClipToBounds = true,
            UseLayoutRounding = true,
            Children = { grid, emptyLabel }
        };
        if (wide)
        {
            pageStride = viewportWidth + cellGap;
            outgoingPage = new Image
            {
                Width = viewportWidth, Height = viewportHeight, Stretch = Stretch.Fill,
                IsHitTestVisible = false, RenderTransform = new TranslateTransform()
            };
            viewport.Children.Insert(0, outgoingPage);
            Unloaded += (_, _) => EndPageSlide();
        }

        stage = new Border
        {
            Background = StageSurface,
            BorderBrush = TileBorderIdle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(8),
            SnapsToDevicePixels = true,
            UseLayoutRounding = true,
            Child = viewport
        };
        stage.PreviewMouseWheel += OnPreviewMouseWheel;
        stage.MouseLeave += (_, _) => HoveredEntryChanged?.Invoke(null);
        Children.Add(stage);

        Loaded += (_, _) =>
        {
            double dpi = CurrentDpiScale();
            if (Math.Abs(dpi - renderedDpiScale) > 0.01) RenderVisibleSlice(slideDirection: 0);
            else PrepareAdjacentPage();
        };
        Unloaded += (_, _) => CancelPagePreparation();
        IsVisibleChanged += (_, _) => PrepareAdjacentPage();

        prevButton = CreatePagerButton("Föregående sida", "M 9.5,3.5 L 5,8 L 9.5,12.5", () => StepPage(-1));
        nextButton = CreatePagerButton("Nästa sida", "M 5.5,3.5 L 10,8 L 5.5,12.5", () => StepPage(1));
        pageLabel = new TextBlock
        {
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.SecondaryText,
            VerticalAlignment = VerticalAlignment.Center,
            TextAlignment = TextAlignment.Center,
            MinWidth = 42,
            Margin = new Thickness(4, 0, 4, 0)
        };

        if (wide)
        {
            var pager = new Grid();
            pager.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            pager.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            pager.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            pageLabel.FontSize = 12.5;
            pageLabel.Margin = new Thickness(0);
            pageLabel.FontWeight = FontWeights.Normal;
            pageLabel.Foreground = SoftKeyPopupDesign.PrimaryText;
            Typography.SetNumeralAlignment(pageLabel, FontNumeralAlignment.Tabular);
            pageProgressFill = new Border
            {
                Height = 3,
                Width = 8,
                HorizontalAlignment = HorizontalAlignment.Left,
                CornerRadius = new CornerRadius(1.5),
                Background = SoftKeyPopupDesign.SecondaryAccent,
                IsHitTestVisible = false
            };
            pageProgressTrack = new Border
            {
                Width = ProgressTrackWidth,
                Height = 3,
                CornerRadius = new CornerRadius(1.5),
                Background = ProgressTrack,
                Margin = new Thickness(0, 4, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Center,
                IsHitTestVisible = false,
                Child = pageProgressFill
            };
            var centerStack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Children = { pageLabel, pageProgressTrack }
            };
            SetColumn(centerStack, 1);
            SetColumn(nextButton, 2);
            pager.Children.Add(prevButton);
            pager.Children.Add(centerStack);
            pager.Children.Add(nextButton);
            PagerControl = new Border
            {
                Child = pager,
                Margin = new Thickness(0, 10, 0, 0),
                Padding = new Thickness(0),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0)
            };
        }
        else PagerControl = new Border
        {
            Background = SoftKeyPopupDesign.CardSurface,
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(2),
            SnapsToDevicePixels = true,
            UseLayoutRounding = true,
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Children = { prevButton, pageLabel, nextButton }
            }
        };

    }

    int PageSize => columns * visibleRows;
    double CurrentDpiScale() => IsLoaded ? VisualTreeHelper.GetDpi(this).DpiScaleX : 1.0;

    public void SetColorEnabled(bool enabled)
    {
        if (colorEnabled == enabled) return;
        colorEnabled = enabled;
        RenderVisibleSlice(slideDirection: 0);
    }

    public void SetFavorites(IEnumerable<string> symbols)
    {
        favoriteSymbols.Clear();
        if (symbols != null)
        {
            foreach (string s in symbols)
                if (!string.IsNullOrWhiteSpace(s)) favoriteSymbols.Add(s);
        }
        if (!wide) return;
        for (int i = 0; i < cells.Length; i++)
        {
            tileFavoriteBadges[i].Visibility = cells[i].Tag is EmojiEntry entry && favoriteSymbols.Contains(entry.Symbol)
                ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    public void SetStageHighlight(Brush borderBrush)
    {
        SoftKeyHoverTransition.Apply(stage, Border.BorderBrushProperty, borderBrush ?? TileBorderIdle, animate: IsLoaded);
    }

    public void RefreshVisuals() => RenderVisibleSlice(slideDirection: 0);

    public void SetItems(IReadOnlyList<EmojiEntry> newItems, string emptyMessage, string selected = null, bool resetPosition = true)
    {
        items = newItems ?? Array.Empty<EmojiEntry>();
        selectedSymbol = selected;
        emptyLabel.Text = emptyMessage ?? "";
        totalPages = Math.Max(1, (items.Count + PageSize - 1) / PageSize);

        if (resetPosition)
        {
            currentPage = FindSelectedPageOrZero();
            pageDirection = 1;
        }
        currentPage = Math.Clamp(currentPage, 0, totalPages - 1);

        RenderVisibleSlice(slideDirection: 0);
    }

    public void SetSelectedSymbol(string selected)
    {
        selectedSymbol = selected;
        for (int i = 0; i < cells.Length; i++) UpdateTileVisual(i, cells[i].IsMouseOver);
    }

    int FindSelectedPageOrZero()
    {
        if (string.IsNullOrEmpty(selectedSymbol)) return 0;
        for (int i = 0; i < items.Count; i++)
        {
            if (string.Equals(items[i].Symbol, selectedSymbol, StringComparison.Ordinal))
                return Math.Clamp(i / PageSize, 0, totalPages - 1);
        }
        return 0;
    }

    void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (totalPages <= 1) return;
        StepPage(e.Delta > 0 ? -1 : 1);
        e.Handled = true;
    }

    public void StepPage(int delta)
    {
        int next = Math.Clamp(currentPage + delta, 0, totalPages - 1);
        if (next == currentPage) return;
        int direction = Math.Sign(next - currentPage);
        currentPage = next;
        RenderVisibleSlice(direction);
    }

    void RenderVisibleSlice(int slideDirection)
    {
        CancelPagePreparation();
        if (slideDirection != 0) pageDirection = slideDirection;
        bool animate = slideDirection != 0 && IsLoaded && SystemParameters.ClientAreaAnimation;
        if (wide)
        {
            // Reverse at the current position. Capturing a mixed frame here would
            // bring a second copy of the returning page in from the edge.
            var startAt = TimeSpan.Zero;
            if (animate && pageSlide != null && gridSlide.X * slideDirection < 0
                && pageSlide.GetCurrentTime(this) is TimeSpan elapsed)
            {
                startAt = SlideDuration - elapsed;
                pageSlide.SeekAlignedToLastTick(this, SlideDuration, TimeSeekOrigin.BeginTime);
            }
            var previous = animate && viewport.IsVisible ? CapturePage() : null;
            EndPageSlide();
            if (previous != null) BeginPageSlide(previous, slideDirection, startAt);
        }

        bool hasItems = items.Count > 0;
        emptyLabel.Visibility = hasItems ? Visibility.Collapsed : Visibility.Visible;

        renderedDpiScale = CurrentDpiScale();
        double iconDip = IconSize;
        int startIndex = currentPage * PageSize;
        EmojiEntry hoveredEntry = null;
        for (int i = 0; i < cells.Length; i++)
        {
            var button = cells[i];
            int itemIndex = startIndex + i;
            if (itemIndex < items.Count)
            {
                var entry = items[itemIndex];
                button.Tag = entry;
                var visual = EmojiRenderer.CreateVisual(entry.Symbol, iconDip, renderedDpiScale, colorEnabled);
                if (wide)
                {
                    tileIconHosts[i].Content = visual;
                    tileFavoriteBadges[i].Visibility = favoriteSymbols.Contains(entry.Symbol) ? Visibility.Visible : Visibility.Collapsed;
                }
                else
                {
                    button.Content = visual;
                }
                button.ToolTip = entry.Name;
                AutomationProperties.SetName(button, entry.Name);
                button.Visibility = Visibility.Visible;
                UpdateTileVisual(i, button.IsMouseOver);
                if (button.IsMouseOver) hoveredEntry = entry;
            }
            else
            {
                button.Tag = null;
                if (wide)
                {
                    tileIconHosts[i].Content = null;
                    tileFavoriteBadges[i].Visibility = Visibility.Collapsed;
                }
                else
                {
                    button.Content = null;
                }
                button.ToolTip = null;
                button.Visibility = Visibility.Hidden;
            }
        }

        if (!wide)
        {
            gridSlide.BeginAnimation(TranslateTransform.XProperty, animate
                ? new DoubleAnimation(slideDirection * 14, 0, TimeSpan.FromMilliseconds(160))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                } : null);
        }

        SetPagerState(prevButton, currentPage > 0);
        SetPagerState(nextButton, currentPage < totalPages - 1);
        if (wide)
        {
            pageLabel.Inlines.Clear();
            pageLabel.Inlines.Add(new Run("Sida "));
            pageLabel.Inlines.Add(new Run((currentPage + 1).ToString()) { FontWeight = FontWeights.Bold });
            pageLabel.Inlines.Add(new Run($" av {totalPages}"));
            AutomationProperties.SetName(pageLabel, $"Sida {currentPage + 1} av {totalPages}");
            pageProgressTrack.Visibility = totalPages > 1 ? Visibility.Visible : Visibility.Collapsed;
            pageProgressFill.Width = Math.Max(3, Math.Round(ProgressTrackWidth * (currentPage + 1) / totalPages, 1));
        }
        else pageLabel.Text = $"{currentPage + 1} / {totalPages}";

        if (!hasItems)
        {
            RangeText = "0 st";
        }
        else
        {
            int first = startIndex + 1;
            int last = Math.Min(items.Count, startIndex + PageSize);
            RangeText = (wide ? "" : "Visar ") + $"{first}\u2013{last} av {items.Count}";
        }

        HoveredEntryChanged?.Invoke(pageSlide == null ? hoveredEntry : null);
        RangeChanged?.Invoke();
        PrepareAdjacentPage();
    }

    double IconSize => Math.Round(cellSize * (wide ? 0.66 : 0.60));

    void CancelPagePreparation()
    {
        pagePreparation?.Cancel();
        pagePreparation?.Dispose();
        pagePreparation = null;
    }

    void PrepareAdjacentPage()
    {
        CancelPagePreparation();
        if (!IsLoaded || !IsVisible || totalPages < 2) return;
        int next = currentPage + pageDirection;
        if (next < 0 || next >= totalPages) next = currentPage - pageDirection;
        int start = next * PageSize;
        var symbols = new string[Math.Min(PageSize, items.Count - start)];
        for (int i = 0; i < symbols.Length; i++) symbols[i] = items[start + i].Symbol;
        pagePreparation = new CancellationTokenSource();
        _ = EmojiRenderer.PreparePageAsync(symbols, IconSize, renderedDpiScale, colorEnabled,
            SoftKeyTheme.Dark, pagePreparation.Token);
    }

    BitmapSource CapturePage()
    {
        var dpi = VisualTreeHelper.GetDpi(viewport);
        int width = (int)Math.Round(viewport.ActualWidth * dpi.DpiScaleX);
        int height = (int)Math.Round(viewport.ActualHeight * dpi.DpiScaleY);
        if (width <= 0 || height <= 0) return null;
        var bitmap = new RenderTargetBitmap(width, height, dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        bitmap.Render(viewport);
        bitmap.Freeze();
        return bitmap;
    }

    void BeginPageSlide(BitmapSource previous, int direction, TimeSpan startAt)
    {
        var slide = new Storyboard { Duration = SlideDuration };
        void Animate(UIElement target, PropertyPath property, double from, double to)
        {
            var animation = new DoubleAnimation(from, to, slide.Duration)
            {
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
            };
            Storyboard.SetTarget(animation, target);
            Storyboard.SetTargetProperty(animation, property);
            slide.Children.Add(animation);
        }

        // Only the tiles move. Keep the surrounding stage available for further wheel input.
        grid.IsHitTestVisible = false;
        outgoingPage.Source = previous;
        double distance = direction * pageStride;
        var offset = new PropertyPath("(0).(1)", RenderTransformProperty, TranslateTransform.XProperty);
        var opacity = new PropertyPath(OpacityProperty);
        Animate(outgoingPage, offset, 0, -distance);
        Animate(grid, offset, distance, 0);
        Animate(outgoingPage, opacity, 1, 0.76);
        Animate(grid, opacity, 0.76, 1);
        pageSlide = slide;
        slide.Completed += (_, _) =>
        {
            if (pageSlide == slide) EndPageSlide();
        };
        slide.Begin(this, isControllable: true);
        if (startAt > TimeSpan.Zero)
            slide.SeekAlignedToLastTick(this, startAt, TimeSeekOrigin.BeginTime);
    }

    void EndPageSlide()
    {
        if (pageSlide == null) return;
        pageSlide.Remove(this);
        pageSlide = null;
        outgoingPage.Source = null;
        grid.IsHitTestVisible = true;
    }

    void HandleTileClick(int slotIndex)
    {
        if (cells[slotIndex].Tag is not EmojiEntry entry) return;
        if (flashOnClick) FlashTile(slotIndex);
        onPick?.Invoke(entry);
    }

    void FlashTile(int slotIndex)
    {
        var button = cells[slotIndex];
        button.Background = SoftKeyPopupDesign.ActionHover;
        button.BorderBrush = SoftKeyPopupDesign.Accent;
        if (flashTimers[slotIndex] == null)
        {
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(140) };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                UpdateTileVisual(slotIndex, button.IsMouseOver);
            };
            flashTimers[slotIndex] = timer;
        }
        flashTimers[slotIndex].Stop();
        flashTimers[slotIndex].Start();
    }

    void UpdateTileVisual(int slotIndex, bool hovered)
    {
        var button = cells[slotIndex];
        if (button.Tag is not EmojiEntry entry) return;
        bool selected = !string.IsNullOrEmpty(selectedSymbol)
            && string.Equals(entry.Symbol, selectedSymbol, StringComparison.Ordinal);

        // Keep the content rectangle fixed, including at fractional display scales.
        // Only the brushes change on hover, selection and click feedback.
        if (selected)
        {
            button.Background = SoftKeyPopupDesign.FieldSelected;
            button.BorderBrush = SoftKeyPopupDesign.Accent;
        }
        else
        {
            SoftKeyHoverTransition.Apply(button, Control.BackgroundProperty,
                hovered ? (wide ? SoftKeyPopupDesign.FieldSelected : SoftKeyPopupDesign.CardHoverSurface) : SoftKeyPopupDesign.CardSurface, animate: IsLoaded);
            SoftKeyHoverTransition.Apply(button, Control.BorderBrushProperty,
                hovered ? SoftKeyPopupDesign.CardHoverBorder : TileBorderIdle, animate: IsLoaded);
        }
    }

    Button CreatePagerButton(string label, string iconData, Action onClick)
    {
        if (wide)
        {
            bool previous = label == "Föregående sida";
            var pill = CreatePill(previous ? "Föregående" : "Nästa", iconData, iconRight: !previous);
            AutomationProperties.SetName(pill, label);
            pill.Click += (_, _) => onClick();
            return pill;
        }
        var button = new Button
        {
            Width = 30,
            Height = 30,
            Padding = new Thickness(0),
            Background = Brushes.Transparent,
            Foreground = SoftKeyPopupDesign.PrimaryText,
            BorderThickness = new Thickness(0),
            Focusable = false,
            ToolTip = label,
            Template = SoftKeyButtonDesign.ButtonTemplate(6),
            Content = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(iconData),
                Width = 12,
                Height = 12,
                Stretch = Stretch.Uniform,
                Stroke = SoftKeyPopupDesign.PrimaryText,
                StrokeThickness = 1.75,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                IsHitTestVisible = false
            }
        };
        AutomationProperties.SetName(button, label);
        button.MouseEnter += (_, _) =>
        {
            if (!button.IsEnabled) return;
            SoftKeyHoverTransition.Apply(button, Control.BackgroundProperty, SoftKeyPopupDesign.CardHoverSurface);
        };
        button.MouseLeave += (_, _) =>
        {
            SoftKeyHoverTransition.Apply(button, Control.BackgroundProperty, Brushes.Transparent);
        };
        button.Click += (_, _) => onClick();
        return button;
    }

    static readonly Brush PillPrimary = SoftKeyPopupDesign.PrimaryAccent;
    static readonly Brush PillPrimaryHover = SoftKeyTheme.Paint(0x173F60, 0x2873AA, ThemeInk.Accent);
    static readonly Brush PillPrimaryPressed = SoftKeyTheme.Paint(0x12334E, 0x17476F, ThemeInk.Accent);
    static readonly Brush PillPrimaryBorder = SoftKeyKeyDesign.EnterBorder;
    static readonly Brush PillSecondaryHover = SoftKeyTheme.Paint(0x285879, 0x35495E, ThemeInk.Accent);
    static readonly Brush PillSecondaryPressed = SoftKeyTheme.Paint(0x173F60, 0x225D8E, ThemeInk.Accent);
    static readonly Brush PillSecondaryBorder = SoftKeyPopupDesign.CardBorder;
    static readonly Brush PillSecondaryHoverBorder = SoftKeyPopupDesign.SecondaryAccent;

    internal static Button CreatePill(string label, string geometry, bool iconRight = false, bool primary = false)
    {
        var icon = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse(geometry), Width = primary ? 15 : 10, Height = 12,
            Stretch = Stretch.Uniform, StrokeThickness = 1.75, StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(iconRight ? 6 : 0, 0, iconRight ? 0 : 6, 0)
        };
        var offset = new TranslateTransform();
        var row = new StackPanel { Orientation = Orientation.Horizontal, IsHitTestVisible = false, RenderTransform = offset };
        if (!iconRight) row.Children.Add(icon);
        row.Children.Add(new TextBlock { Text = label, FontSize = 13, FontWeight = FontWeights.SemiBold });
        if (iconRight) row.Children.Add(icon);
        var button = new Button
        {
            Content = row, Focusable = false, Padding = new Thickness(0), Height = primary ? 30 : 34,
            Foreground = primary ? Brushes.White : SoftKeyPopupDesign.PrimaryText,
            Background = primary ? PillPrimary : SoftKeyPopupDesign.CardSurface,
            BorderBrush = primary ? PillPrimaryBorder : PillSecondaryBorder,
            BorderThickness = new Thickness(1),
            Template = SoftKeyButtonDesign.ButtonTemplate(primary ? 6 : 8)
        };
        icon.SetBinding(System.Windows.Shapes.Shape.StrokeProperty, new Binding(nameof(Button.Foreground)) { Source = button });
        AutomationProperties.SetName(button, label);
        void Paint(bool hover, bool pressed = false, bool animate = true)
        {
            Brush surface = primary
                ? (pressed ? PillPrimaryPressed : hover ? PillPrimaryHover : PillPrimary)
                : (pressed ? PillSecondaryPressed : hover ? PillSecondaryHover : SoftKeyPopupDesign.CardSurface);
            Brush border = primary
                ? PillPrimaryBorder
                : (hover || pressed ? PillSecondaryHoverBorder : PillSecondaryBorder);
            Brush foreground = (primary || hover || pressed) ? Brushes.White : SoftKeyPopupDesign.PrimaryText;
            SoftKeyHoverTransition.Apply(button, Control.BackgroundProperty, surface, animate);
            SoftKeyHoverTransition.Apply(button, Control.BorderBrushProperty, border, animate);
            SoftKeyHoverTransition.Apply(button, Control.ForegroundProperty, foreground, animate);
            offset.BeginAnimation(TranslateTransform.YProperty, SystemParameters.ClientAreaAnimation && animate
                ? new DoubleAnimation(pressed ? 1 : 0, TimeSpan.FromMilliseconds(70)) : null);
        }
        button.MouseEnter += (_, _) => Paint(button.IsEnabled, button.IsPressed);
        button.MouseLeave += (_, _) => Paint(false);
        button.PreviewMouseLeftButtonDown += (_, _) => Paint(true, pressed: true);
        button.PreviewMouseLeftButtonUp += (_, _) => Paint(button.IsMouseOver);
        button.IsEnabledChanged += (_, _) => Paint(button.IsEnabled && button.IsMouseOver, animate: false);
        return button;
    }

    static void SetPagerState(Button button, bool enabled)
    {
        button.IsEnabled = enabled;
        button.Opacity = enabled ? 1.0 : 0.35;
    }
}
