using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

sealed class EmojiArrowGrid : Grid
{
    static readonly Brush TileBorderIdle = FrozenBrush(0xDF, 0xDC, 0xD4);
    static readonly Brush RailSurface = SoftKeyPopupDesign.TitleBarSurface;
    static readonly Brush RailTrack = FrozenBrush(0xD5, 0xD0, 0xC6);
    static readonly Brush RailThumb = SoftKeyPopupDesign.Accent;

    readonly int columns;
    readonly int visibleRows;
    readonly double cellSize;
    readonly double cellGap;
    readonly bool showPageBadge;
    readonly bool flashOnClick;
    readonly Action<EmojiEntry> onPick;

    readonly UniformGrid grid;
    readonly TranslateTransform gridSlide = new();
    readonly Button[] cells;
    readonly DispatcherTimer[] flashTimers;
    readonly Border topFade;
    readonly Border bottomFade;
    readonly TextBlock emptyLabel;
    readonly Button upButton;
    readonly Button downButton;
    readonly Canvas railCanvas;
    readonly Border railThumb;
    readonly TextBlock pageBadge;

    IReadOnlyList<EmojiEntry> items = Array.Empty<EmojiEntry>();
    string selectedSymbol;
    bool colorEnabled;
    double renderedDpiScale = 1.0;
    int topRow;
    int totalRows;

    public event Action RangeChanged;
    public int TotalCount => items.Count;
    public string RangeText { get; private set; } = "";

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
        double arrowRailWidth,
        bool showPageBadge,
        bool flashOnClick,
        Brush fadeBaseBrush,
        Action<EmojiEntry> onPick,
        bool colorEnabled = true)
    {
        this.columns = columns;
        this.visibleRows = visibleRows;
        this.cellSize = cellSize;
        this.cellGap = cellGap;
        this.showPageBadge = showPageBadge;
        this.flashOnClick = flashOnClick;
        this.onPick = onPick;
        this.colorEnabled = colorEnabled;

        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        double viewportHeight = visibleRows * cellSize + (visibleRows - 1) * cellGap;
        double viewportWidth = columns * cellSize + (columns - 1) * cellGap;

        grid = new UniformGrid
        {
            Columns = columns,
            Rows = visibleRows,
            Width = viewportWidth,
            Height = viewportHeight,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            RenderTransform = gridSlide
        };

        int slotCount = columns * visibleRows;
        cells = new Button[slotCount];
        flashTimers = new DispatcherTimer[slotCount];
        var tileTemplate = SoftKeyButtonDesign.ButtonTemplate(8);
        for (int i = 0; i < slotCount; i++)
        {
            int slotIndex = i;
            var tile = new Button
            {
                Width = cellSize,
                Height = cellSize,
                Margin = new Thickness(
                    i % columns == 0 ? 0 : cellGap / 2,
                    i / columns == 0 ? 0 : cellGap / 2,
                    i % columns == columns - 1 ? 0 : cellGap / 2,
                    i / columns == visibleRows - 1 ? 0 : cellGap / 2),
                Padding = new Thickness(0),
                FontFamily = EmojiCatalog.EmojiFontFamily,
                FontSize = Math.Round(cellSize * 0.48),
                Background = SoftKeyPopupDesign.CardSurface,
                Foreground = SoftKeyPopupDesign.PrimaryText,
                BorderBrush = TileBorderIdle,
                BorderThickness = new Thickness(1),
                Focusable = false,
                Template = tileTemplate,
                Visibility = Visibility.Hidden
            };
            tile.MouseEnter += (_, _) => UpdateTileVisual(slotIndex, hovered: true);
            tile.MouseLeave += (_, _) => UpdateTileVisual(slotIndex, hovered: false);
            tile.Click += (_, _) => HandleTileClick(slotIndex);
            cells[i] = tile;
            grid.Children.Add(tile);
        }

        Color fadeColor = fadeBaseBrush is SolidColorBrush solid ? solid.Color : Color.FromRgb(0xEC, 0xEA, 0xE4);
        Color opaque = Color.FromArgb(235, fadeColor.R, fadeColor.G, fadeColor.B);
        Color clear = Color.FromArgb(0, fadeColor.R, fadeColor.G, fadeColor.B);

        topFade = new Border
        {
            Height = 14,
            VerticalAlignment = VerticalAlignment.Top,
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed,
            Background = new LinearGradientBrush(opaque, clear, 90)
        };
        bottomFade = new Border
        {
            Height = 14,
            VerticalAlignment = VerticalAlignment.Bottom,
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed,
            Background = new LinearGradientBrush(clear, opaque, 90)
        };

        emptyLabel = new TextBlock
        {
            FontSize = 12,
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
            Height = viewportHeight,
            MinWidth = viewportWidth,
            ClipToBounds = true,
            Children = { grid, topFade, bottomFade, emptyLabel }
        };
        viewport.PreviewMouseWheel += OnPreviewMouseWheel;
        SetColumn(viewport, 0);
        Children.Add(viewport);

        upButton = CreateArrowButton("Bläddra upp", "M 3,9 L 7.5,4.5 L 12,9", arrowRailWidth - 10, showPageBadge ? 42 : 30, () => StepRows(-StepAmount));
        downButton = CreateArrowButton("Bläddra ner", "M 3,5 L 7.5,9.5 L 12,5", arrowRailWidth - 10, showPageBadge ? 42 : 30, () => StepRows(StepAmount));

        railThumb = new Border
        {
            Width = 4,
            Height = 20,
            CornerRadius = new CornerRadius(2),
            Background = RailThumb
        };
        var railTrack = new Border
        {
            Width = 4,
            CornerRadius = new CornerRadius(2),
            Background = RailTrack,
            HorizontalAlignment = HorizontalAlignment.Center,
            IsHitTestVisible = false
        };
        railCanvas = new Canvas
        {
            Width = 8,
            MinHeight = 20,
            HorizontalAlignment = HorizontalAlignment.Center,
            ClipToBounds = true
        };
        railCanvas.Children.Add(railTrack);
        railCanvas.Children.Add(railThumb);
        railCanvas.SizeChanged += (_, _) =>
        {
            railTrack.Height = Math.Max(0, railCanvas.ActualHeight);
            Canvas.SetLeft(railTrack, 2);
            Canvas.SetLeft(railThumb, 2);
            UpdateRailThumb(animate: false);
        };

        var middleStack = new Grid { Margin = new Thickness(0, 5, 0, 5) };
        middleStack.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        if (showPageBadge)
            middleStack.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        SetRow(railCanvas, 0);
        middleStack.Children.Add(railCanvas);

        if (showPageBadge)
        {
            pageBadge = new TextBlock
            {
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = SoftKeyPopupDesign.SecondaryText,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 5, 0, 0),
                Text = "1/1"
            };
            SetRow(pageBadge, 1);
            middleStack.Children.Add(pageBadge);
        }

        var railContent = new DockPanel();
        DockPanel.SetDock(upButton, Dock.Top);
        DockPanel.SetDock(downButton, Dock.Bottom);
        railContent.Children.Add(upButton);
        railContent.Children.Add(downButton);
        railContent.Children.Add(middleStack);

        var rail = new Border
        {
            Width = arrowRailWidth,
            Height = viewportHeight,
            Margin = new Thickness(8, 0, 0, 0),
            Padding = new Thickness(4),
            Background = RailSurface,
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Child = railContent
        };
        rail.PreviewMouseWheel += OnPreviewMouseWheel;
        SetColumn(rail, 1);
        Children.Add(rail);
        Loaded += (_, _) =>
        {
            double dpi = CurrentDpiScale();
            if (Math.Abs(dpi - renderedDpiScale) > 0.01) RenderVisibleSlice(slideDirection: 0);
        };
    }

    double CurrentDpiScale() => IsLoaded ? VisualTreeHelper.GetDpi(this).DpiScaleX : 1.0;

    public void SetColorEnabled(bool enabled)
    {
        if (colorEnabled == enabled) return;
        colorEnabled = enabled;
        RenderVisibleSlice(slideDirection: 0);
    }

    int StepAmount => Math.Max(1, visibleRows - 1);
    int MaxTopRow => Math.Max(0, totalRows - visibleRows);

    public void SetItems(IReadOnlyList<EmojiEntry> newItems, string emptyMessage, string selected = null, bool resetPosition = true)
    {
        items = newItems ?? Array.Empty<EmojiEntry>();
        selectedSymbol = selected;
        emptyLabel.Text = emptyMessage ?? "";
        totalRows = (items.Count + columns - 1) / columns;

        if (resetPosition)
            topRow = FindSelectedRowOrZero();
        topRow = Math.Clamp(topRow, 0, MaxTopRow);

        RenderVisibleSlice(slideDirection: 0);
    }

    public void SetSelectedSymbol(string selected)
    {
        selectedSymbol = selected;
        for (int i = 0; i < cells.Length; i++) UpdateTileVisual(i, cells[i].IsMouseOver);
    }

    int FindSelectedRowOrZero()
    {
        if (string.IsNullOrEmpty(selectedSymbol)) return 0;
        for (int i = 0; i < items.Count; i++)
        {
            if (string.Equals(items[i].Symbol, selectedSymbol, StringComparison.Ordinal))
            {
                int row = i / columns;
                return Math.Clamp(row, 0, MaxTopRow);
            }
        }
        return 0;
    }

    void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (MaxTopRow <= 0) return;
        StepRows(e.Delta > 0 ? -1 : 1);
        e.Handled = true;
    }

    void StepRows(int delta)
    {
        int next = Math.Clamp(topRow + delta, 0, MaxTopRow);
        if (next == topRow) return;
        int direction = Math.Sign(next - topRow);
        topRow = next;
        RenderVisibleSlice(direction);
    }

    void RenderVisibleSlice(int slideDirection)
    {
        bool hasItems = items.Count > 0;
        emptyLabel.Visibility = hasItems ? Visibility.Collapsed : Visibility.Visible;

        renderedDpiScale = CurrentDpiScale();
        double iconDip = Math.Round(cellSize * 0.62);
        int startIndex = topRow * columns;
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
            var anim = new DoubleAnimation(offset, 0, TimeSpan.FromMilliseconds(165))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            gridSlide.BeginAnimation(TranslateTransform.YProperty, anim);
        }
        else
        {
            gridSlide.BeginAnimation(TranslateTransform.YProperty, null);
            gridSlide.Y = 0;
        }

        bool canUp = topRow > 0;
        bool canDown = topRow < MaxTopRow;
        SetArrowState(upButton, canUp);
        SetArrowState(downButton, canDown);
        topFade.Visibility = canUp ? Visibility.Visible : Visibility.Collapsed;
        bottomFade.Visibility = canDown ? Visibility.Visible : Visibility.Collapsed;

        UpdateRailThumb(animate: IsLoaded && SystemParameters.ClientAreaAnimation);

        if (!hasItems)
        {
            RangeText = "0 st";
        }
        else
        {
            int first = startIndex + 1;
            int last = Math.Min(items.Count, startIndex + cells.Length);
            RangeText = $"Visar {first}\u2013{last} av {items.Count}";
        }

        if (pageBadge != null)
        {
            int totalPages = Math.Max(1, (totalRows + visibleRows - 1) / visibleRows);
            int currentPage = topRow >= MaxTopRow && totalPages > 1
                ? totalPages
                : Math.Min(totalPages, topRow / visibleRows + 1);
            pageBadge.Text = $"{currentPage}/{totalPages}";
        }

        RangeChanged?.Invoke();
    }

    void UpdateRailThumb(bool animate)
    {
        double trackHeight = railCanvas.ActualHeight;
        if (trackHeight <= 2) return;

        double thumbHeight = totalRows <= visibleRows
            ? trackHeight
            : Math.Clamp(trackHeight * visibleRows / totalRows, 18, trackHeight);
        double maxOffset = Math.Max(0, trackHeight - thumbHeight);
        double thumbTop = MaxTopRow <= 0 ? 0 : maxOffset * topRow / MaxTopRow;

        railThumb.Height = thumbHeight;
        if (animate)
        {
            double from = Canvas.GetTop(railThumb);
            if (double.IsNaN(from)) from = thumbTop;
            var anim = new DoubleAnimation(from, thumbTop, TimeSpan.FromMilliseconds(180))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            railThumb.BeginAnimation(Canvas.TopProperty, anim);
        }
        else
        {
            railThumb.BeginAnimation(Canvas.TopProperty, null);
            Canvas.SetTop(railThumb, thumbTop);
        }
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
            button.BorderThickness = new Thickness(1);
            SoftKeyHoverTransition.Apply(button, Control.BackgroundProperty,
                hovered ? SoftKeyPopupDesign.CardHoverSurface : SoftKeyPopupDesign.CardSurface, animate: IsLoaded);
            SoftKeyHoverTransition.Apply(button, Control.BorderBrushProperty,
                hovered ? SoftKeyPopupDesign.CardHoverBorder : TileBorderIdle, animate: IsLoaded);
        }
    }

    static Button CreateArrowButton(string label, string iconData, double width, double height, Action onClick)
    {
        var button = new Button
        {
            Width = width,
            Height = height,
            Padding = new Thickness(0),
            Background = SoftKeyPopupDesign.CardSurface,
            Foreground = SoftKeyPopupDesign.PrimaryText,
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1),
            Focusable = false,
            ToolTip = label,
            Template = SoftKeyButtonDesign.ButtonTemplate(7),
            Content = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(iconData),
                Width = 14,
                Height = 14,
                Stretch = Stretch.Uniform,
                Stroke = SoftKeyPopupDesign.PrimaryText,
                StrokeThickness = 1.85,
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
            SoftKeyHoverTransition.Apply(button, Control.BorderBrushProperty, SoftKeyPopupDesign.CardHoverBorder);
        };
        button.MouseLeave += (_, _) =>
        {
            SoftKeyHoverTransition.Apply(button, Control.BackgroundProperty, SoftKeyPopupDesign.CardSurface);
            SoftKeyHoverTransition.Apply(button, Control.BorderBrushProperty, SoftKeyPopupDesign.CardBorder);
        };
        button.Click += (_, _) => onClick();
        return button;
    }

    static void SetArrowState(Button button, bool enabled)
    {
        button.IsEnabled = enabled;
        button.Opacity = enabled ? 1.0 : 0.36;
    }
}
