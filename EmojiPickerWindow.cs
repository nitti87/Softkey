using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

sealed class EmojiPickerWindow : Window
{
    readonly Action<string> insertEmoji;
    readonly bool colorEnabled;
    readonly TextBox searchBox = new()
    {
        FontSize = 13,
        BorderThickness = new Thickness(0),
        Background = Brushes.Transparent,
        Padding = new Thickness(2, 6, 4, 6),
        VerticalContentAlignment = VerticalAlignment.Center,
        MaxLength = 64
    };
    readonly Border searchField;
    readonly Dictionary<EmojiCategory, Button> categoryButtons = new();
    readonly TextBlock categoryTitle = new() { FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.SecondaryText };
    readonly TextBlock rangeText = new() { FontSize = 11.5, Foreground = SoftKeyPopupDesign.SecondaryText };
    readonly EmojiArrowGrid emojiGrid;

    EmojiCategory activeCategory = EmojiCategory.All;
    IReadOnlyList<string> recentEmojis;
    double renderedDpiScale = 1.0;

    public bool IsSearchFocused => IsVisible && searchBox.IsKeyboardFocusWithin;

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

        searchField = SavedSuggestionPickerDesign.SearchField(searchBox, "Sök bland alla emojis…");
        searchField.Margin = new Thickness(0);

        var closeButton = CreateCloseButton();
        DockPanel.SetDock(closeButton, Dock.Right);
        var topRow = new DockPanel
        {
            Margin = new Thickness(0, 0, 0, 8),
            Children = { closeButton, searchField }
        };

        var categoryBar = new UniformGrid
        {
            Columns = EmojiCatalog.Categories.Length,
            Margin = new Thickness(0, 0, 0, 7)
        };
        foreach (var category in EmojiCatalog.Categories)
        {
            var button = CreateCategoryButton(category);
            categoryButtons[category.Category] = button;
            categoryBar.Children.Add(button);
        }

        var metaRow = new DockPanel { LastChildFill = false, Margin = new Thickness(2, 0, 2, 6) };
        DockPanel.SetDock(categoryTitle, Dock.Left);
        DockPanel.SetDock(rangeText, Dock.Right);
        metaRow.Children.Add(categoryTitle);
        metaRow.Children.Add(rangeText);

        emojiGrid = new EmojiArrowGrid(
            columns: 6,
            visibleRows: 4,
            cellSize: 44,
            cellGap: 6,
            arrowRailWidth: 44,
            showPageBadge: true,
            flashOnClick: true,
            fadeBaseBrush: SoftKeyPopupDesign.DialogSurface,
            onPick: entry => this.insertEmoji?.Invoke(entry.Symbol),
            colorEnabled: colorEnabled);
        emojiGrid.RangeChanged += () => rangeText.Text = emojiGrid.RangeText;

        var body = new StackPanel
        {
            Margin = new Thickness(11),
            Children = { topRow, categoryBar, metaRow, emojiGrid }
        };
        Content = SoftKeyPopupDesign.SurfaceFrame(body, SoftKeyPopupDesign.DialogSurface);

        searchBox.TextChanged += (_, _) => RefreshList(resetPosition: true);
        Loaded += (_, _) =>
        {
            double dpi = CurrentDpiScale();
            if (Math.Abs(dpi - renderedDpiScale) > 0.01) RefreshCategoryIcons();
        };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            e.Handled = true;
            Close();
        };

        RefreshCategoryIcons();
        RefreshCategories();
        RefreshList(resetPosition: true);
    }

    double CurrentDpiScale() => IsLoaded ? VisualTreeHelper.GetDpi(this).DpiScaleX : 1.0;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var handle = new WindowInteropHelper(this).Handle;
        HwndSource.FromHwnd(handle)?.AddHook(FilterActivation);
    }

    IntPtr FilterActivation(IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message != Native.WmMouseActivate) return IntPtr.Zero;
        if (Native.GetCursorPos(out var point) && IsPointInside(searchField, new Point(point.X, point.Y)))
        {
            searchBox.Focus();
            return new IntPtr(1); // MA_ACTIVATE
        }
        handled = true;
        return new IntPtr(Native.MaNoActivate);
    }

    public bool FocusSearchInput()
    {
        if (!IsVisible) return false;
        return searchBox.IsKeyboardFocusWithin || (Activate() && searchBox.Focus());
    }

    public void UpdateRecent(IReadOnlyList<string> recent)
    {
        recentEmojis = recent;
        if (activeCategory == EmojiCategory.Recent && string.IsNullOrWhiteSpace(searchBox.Text))
            RefreshList(resetPosition: false);
    }

    void RefreshCategoryIcons()
    {
        renderedDpiScale = CurrentDpiScale();
        foreach (var info in EmojiCatalog.Categories)
        {
            if (categoryButtons.TryGetValue(info.Category, out var button))
                button.Content = EmojiRenderer.CreateVisual(info.Icon, 18, renderedDpiScale, colorEnabled);
        }
    }

    void RefreshCategories()
    {
        foreach (var (category, button) in categoryButtons)
        {
            bool active = category == activeCategory;
            button.Background = active ? SoftKeyPopupDesign.FieldSelected : SoftKeyPopupDesign.CardSurface;
            button.BorderBrush = active ? SoftKeyPopupDesign.Accent : SoftKeyPopupDesign.CardBorder;
            button.BorderThickness = new Thickness(active ? 1.5 : 1);
        }
    }

    void RefreshList(bool resetPosition)
    {
        string query = searchBox.Text;
        var filtered = EmojiCatalog.Filter(activeCategory, query, recentEmojis);
        string empty = !string.IsNullOrWhiteSpace(query)
            ? $"Inga emojis matchar ”{query.Trim()}”."
            : activeCategory == EmojiCategory.Recent
                ? "Inga nyligen använda emojis ännu. Klicka på en emoji för att spara den här."
                : "Inga emojis i den här kategorin.";

        emojiGrid.SetItems(filtered, empty, resetPosition: resetPosition);

        if (!string.IsNullOrWhiteSpace(query))
            categoryTitle.Text = $"Sökresultat ({filtered.Length})";
        else
        {
            var info = Array.Find(EmojiCatalog.Categories, c => c.Category == activeCategory);
            categoryTitle.Text = $"{info?.Title ?? "Emojis"} ({filtered.Length})";
        }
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
            Width = 38,
            Height = 38,
            Margin = new Thickness(6, 0, 0, 0),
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
            SoftKeyHoverTransition.Apply(button, Control.BackgroundProperty, SoftKeyPopupDesign.ErrorText);
            SoftKeyHoverTransition.Apply(button, Control.ForegroundProperty, SoftKeyPopupDesign.OnAccentText);
        };
        button.MouseLeave += (_, _) =>
        {
            SoftKeyHoverTransition.Apply(button, Control.BackgroundProperty, Brushes.Transparent);
            SoftKeyHoverTransition.Apply(button, Control.ForegroundProperty, SoftKeyPopupDesign.SecondaryText);
        };
        button.Click += (_, _) => Close();
        return button;
    }

    Button CreateCategoryButton(EmojiCategoryInfo info)
    {
        var button = new Button
        {
            Height = 32,
            Margin = new Thickness(1.5, 0, 1.5, 0),
            Padding = new Thickness(0),
            Background = SoftKeyPopupDesign.CardSurface,
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1),
            ToolTip = info.Title,
            Focusable = false,
            Template = SoftKeyButtonDesign.ButtonTemplate(8)
        };
        AutomationProperties.SetName(button, info.Title);
        button.MouseEnter += (_, _) =>
        {
            if (activeCategory == info.Category) return;
            SoftKeyHoverTransition.Apply(button, Control.BackgroundProperty, SoftKeyPopupDesign.CardHoverSurface);
            SoftKeyHoverTransition.Apply(button, Control.BorderBrushProperty, SoftKeyPopupDesign.CardHoverBorder);
        };
        button.MouseLeave += (_, _) =>
        {
            if (activeCategory == info.Category) return;
            SoftKeyHoverTransition.Apply(button, Control.BackgroundProperty, SoftKeyPopupDesign.CardSurface);
            SoftKeyHoverTransition.Apply(button, Control.BorderBrushProperty, SoftKeyPopupDesign.CardBorder);
        };
        button.Click += (_, _) =>
        {
            activeCategory = info.Category;
            RefreshCategories();
            RefreshList(resetPosition: true);
        };
        return button;
    }

    static bool IsPointInside(FrameworkElement element, Point screen)
    {
        if (element == null || !element.IsVisible || PresentationSource.FromVisual(element) == null) return false;
        Point p = element.PointFromScreen(screen);
        return p.X >= 0 && p.Y >= 0 && p.X <= element.ActualWidth && p.Y <= element.ActualHeight;
    }
}
