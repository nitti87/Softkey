using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

sealed class EmojiArrowGrid : Grid
{
    static readonly Brush TileBorderIdle = FrozenBrush(0xDF, 0xDC, 0xD4);
    static readonly Brush StageSurface = FrozenBrush(0xF7, 0xF5, 0xF0);

    readonly int columns;
    readonly int visibleRows;
    readonly double cellSize;
    readonly bool flashOnClick;
    readonly bool wide;
    readonly Action<EmojiEntry> onPick;

    readonly Grid grid;
    readonly TranslateTransform gridSlide = new();
    readonly Button[] cells;
    readonly DispatcherTimer[] flashTimers;
    readonly TextBlock emptyLabel;
    readonly Button prevButton;
    readonly Button nextButton;
    readonly TextBlock pageLabel;

    IReadOnlyList<EmojiEntry> items = Array.Empty<EmojiEntry>();
    string selectedSymbol;
    bool colorEnabled;
    double renderedDpiScale = 1.0;
    int currentPage;
    int totalPages = 1;

    public event Action RangeChanged;
    public event Action<EmojiEntry> HoveredEntryChanged;
    public int TotalCount => items.Count;
    public string RangeText { get; private set; } = "";
    public Border PagerControl { get; }

    static Brush FrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    public EmojiArrowGrid(
        int columns,
        int visibleRows,
        double cellSize,
        double cellGap,
        double tileCornerRadius,
        bool flashOnClick,
        Action<EmojiEntry> onPick,
        bool colorEnabled = true, bool wide = false, bool showPager = true)
    {
        this.columns = columns;
        this.visibleRows = visibleRows;
        this.cellSize = cellSize;
        this.flashOnClick = flashOnClick;
        this.onPick = onPick;
        this.colorEnabled = colorEnabled;
        this.wide = wide;

        double viewportHeight = visibleRows * cellSize + (visibleRows - 1) * cellGap;
        double cellWidth = wide ? cellSize + 10 : cellSize;
        double viewportWidth = columns * cellWidth + (columns - 1) * cellGap;
        if (wide) Width = viewportWidth;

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
            FontSize = wide ? 14 : 12,
            Foreground = SoftKeyPopupDesign.SecondaryText,
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12),
            Visibility = Visibility.Collapsed
        };

        var viewport = new Grid
        {
            MinWidth = viewportWidth,
            Height = viewportHeight,
            ClipToBounds = true,
            UseLayoutRounding = true,
            Children = { grid, emptyLabel }
        };

        var stage = new Border
        {
            Background = wide ? Brushes.Transparent : StageSurface,
            BorderBrush = TileBorderIdle,
            BorderThickness = new Thickness(wide ? 0 : 1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(wide ? 0 : 8),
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
        };
        if (!showPager) return;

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
            pager.ColumnDefinitions.Add(new ColumnDefinition());
            pager.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(118) });
            pager.ColumnDefinitions.Add(new ColumnDefinition());
            pageLabel.FontSize = 15;
            pageLabel.FontWeight = FontWeights.Normal;
            pageLabel.Foreground = SoftKeyPopupDesign.PrimaryText;
            SetColumn(pageLabel, 1);
            SetColumn(nextButton, 2);
            pager.Children.Add(prevButton);
            pager.Children.Add(pageLabel);
            pager.Children.Add(nextButton);
            PagerControl = new Border
            {
                Child = pager, Margin = new Thickness(0, 10, 0, 0),
                Padding = new Thickness(3), CornerRadius = new CornerRadius(25),
                Background = SoftKeyPopupDesign.TitleBarSurface,
                BorderBrush = FrozenBrush(0xD6, 0xD1, 0xCA), BorderThickness = new Thickness(1)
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

    public void SetItems(IReadOnlyList<EmojiEntry> newItems, string emptyMessage, string selected = null, bool resetPosition = true)
    {
        items = newItems ?? Array.Empty<EmojiEntry>();
        selectedSymbol = selected;
        emptyLabel.Text = emptyMessage ?? "";
        totalPages = Math.Max(1, (items.Count + PageSize - 1) / PageSize);

        if (resetPosition)
            currentPage = FindSelectedPageOrZero();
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
        bool hasItems = items.Count > 0;
        emptyLabel.Visibility = hasItems ? Visibility.Collapsed : Visibility.Visible;

        renderedDpiScale = CurrentDpiScale();
        double iconDip = Math.Round(cellSize * (wide ? 0.76 : 0.60));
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
                button.Content = EmojiRenderer.CreateVisual(entry.Symbol, iconDip, renderedDpiScale, colorEnabled);
                button.ToolTip = entry.Name;
                AutomationProperties.SetName(button, entry.Name);
                button.Visibility = Visibility.Visible;
                UpdateTileVisual(i, button.IsMouseOver);
                if (button.IsMouseOver) hoveredEntry = entry;
            }
            else
            {
                button.Tag = null;
                button.Content = null;
                button.ToolTip = null;
                button.Visibility = Visibility.Hidden;
            }
        }

        if (slideDirection != 0 && IsLoaded && SystemParameters.ClientAreaAnimation)
        {
            double offset = slideDirection > 0 ? 14 : -14;
            var anim = new DoubleAnimation(offset, 0, TimeSpan.FromMilliseconds(160))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            gridSlide.BeginAnimation(TranslateTransform.XProperty, anim);
        }
        else
        {
            gridSlide.BeginAnimation(TranslateTransform.XProperty, null);
            gridSlide.X = 0;
        }

        if (PagerControl != null)
        {
            SetPagerState(prevButton, currentPage > 0);
            SetPagerState(nextButton, currentPage < totalPages - 1);
            if (wide)
            {
                pageLabel.Inlines.Clear();
                pageLabel.Inlines.Add(new Run("Sida "));
                pageLabel.Inlines.Add(new Run((currentPage + 1).ToString()) { FontWeight = FontWeights.Bold });
                pageLabel.Inlines.Add(new Run($" av {totalPages}"));
                AutomationProperties.SetName(pageLabel, $"Sida {currentPage + 1} av {totalPages}");
            }
            else pageLabel.Text = $"{currentPage + 1} / {totalPages}";
        }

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

        HoveredEntryChanged?.Invoke(hoveredEntry);
        RangeChanged?.Invoke();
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

        if (selected)
        {
            button.Background = SoftKeyPopupDesign.FieldSelected;
            button.BorderBrush = SoftKeyPopupDesign.Accent;
            button.BorderThickness = new Thickness(1.5);
        }
        else
        {
            button.BorderThickness = new Thickness(hovered ? 1.5 : 1);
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

    static readonly Brush Graphite = FrozenBrush(0x35, 0x39, 0x3D);
    static readonly Brush GraphiteHover = FrozenBrush(0x49, 0x50, 0x55);
    static readonly Brush GraphitePressed = FrozenBrush(0x20, 0x24, 0x27);

    internal static Button CreatePill(string label, string geometry, bool iconRight = false, bool primary = false)
    {
        var icon = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse(geometry), Width = primary ? 18 : 12, Height = 14,
            Stretch = Stretch.Uniform, StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(iconRight ? 8 : 0, 0, iconRight ? 0 : 8, 0)
        };
        var offset = new TranslateTransform();
        var row = new StackPanel { Orientation = Orientation.Horizontal, IsHitTestVisible = false, RenderTransform = offset };
        if (!iconRight) row.Children.Add(icon);
        row.Children.Add(new TextBlock { Text = label, FontSize = 15, FontWeight = FontWeights.SemiBold });
        if (iconRight) row.Children.Add(icon);
        var button = new Button
        {
            Content = row, Focusable = false, Padding = new Thickness(0), Height = primary ? 36 : 42,
            Foreground = primary ? Brushes.White : SoftKeyPopupDesign.PrimaryText,
            Background = primary ? Graphite : SoftKeyPopupDesign.CardSurface,
            BorderThickness = new Thickness(0),
            Template = SoftKeyButtonDesign.ButtonTemplate(22)
        };
        icon.SetBinding(System.Windows.Shapes.Shape.StrokeProperty, new Binding(nameof(Button.Foreground)) { Source = button });
        AutomationProperties.SetName(button, label);
        void Paint(bool hover, bool pressed = false, bool animate = true)
        {
            bool dark = primary || hover || pressed;
            Brush surface = pressed ? GraphitePressed : primary && hover ? GraphiteHover
                : dark ? Graphite : SoftKeyPopupDesign.CardSurface;
            SoftKeyHoverTransition.Apply(button, Control.BackgroundProperty, surface, animate);
            SoftKeyHoverTransition.Apply(button, Control.ForegroundProperty, dark ? Brushes.White : SoftKeyPopupDesign.PrimaryText, animate);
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
