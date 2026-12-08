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
    readonly Action<string> insertEmoji;
    readonly bool colorEnabled;
    readonly Border searchField;
    readonly Button searchButton;
    readonly Button clearSearchButton;
    readonly TextBlock searchDisplayText;
    readonly TextBlock searchPlaceholderText;
    readonly Border searchCaret;
    readonly DispatcherTimer caretTimer = new() { Interval = TimeSpan.FromMilliseconds(530) };
    readonly Dictionary<EmojiCategory, Button> categoryButtons = new();
    readonly TextBlock categoryTitle = new() { FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.SecondaryText };
    readonly TextBlock rangeText = new() { FontSize = 11.5, Foreground = SoftKeyPopupDesign.SecondaryText };
    readonly EmojiArrowGrid emojiGrid;

    EmojiCategory activeCategory = EmojiCategory.All;
    IReadOnlyList<string> recentEmojis;
    double renderedDpiScale = 1.0;
    string searchQuery = "";
    bool caretVisible = true;

    public bool IsSearchModeActive { get; private set; }
    public string SearchQuery => searchQuery;
    public event Action SearchModeChanged;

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
            Background = SoftKeyPopupDesign.CardSurface,
            BorderBrush = SoftKeyPopupDesign.ControlOutline,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            Child = fieldDock
        };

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
            onPick: entry =>
            {
                SetSearchMode(false);
                this.insertEmoji?.Invoke(entry.Symbol);
            },
            colorEnabled: colorEnabled);
        emojiGrid.RangeChanged += () => rangeText.Text = emojiGrid.RangeText;

        var body = new StackPanel
        {
            Margin = new Thickness(11),
            Children = { topRow, categoryBar, metaRow, emojiGrid }
        };
        Content = SoftKeyPopupDesign.SurfaceFrame(body, SoftKeyPopupDesign.DialogSurface);

        caretTimer.Tick += (_, _) =>
        {
            caretVisible = !caretVisible;
            SyncSearchFieldUi();
        };
        Loaded += (_, _) =>
        {
            double dpi = CurrentDpiScale();
            if (Math.Abs(dpi - renderedDpiScale) > 0.01) RefreshCategoryIcons();
        };
        Closed += (_, _) =>
        {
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
            searchQuery = "";
            SetSearchMode(false);
            SyncSearchFieldUi();
            RefreshCategories();
            RefreshList(resetPosition: true);
        };
        return button;
    }
}
