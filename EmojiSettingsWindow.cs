using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

sealed class EmojiSettingsWindow : Window
{
    static readonly Brush EnabledBadgeSurface = FrozenBrush(0xE7, 0xF1, 0xEB);
    static readonly Brush EnabledBadgeText = FrozenBrush(0x27, 0x5A, 0x3F);

    readonly Func<bool, string, bool, Task<bool>> save;
    readonly SoftKeyCheckBox enableToggle;
    readonly ContentControl tileIconHost = new() { IsHitTestVisible = false };
    readonly ContentControl colorOptionIconHost = new() { IsHitTestVisible = false };
    readonly ContentControl monoOptionIconHost = new() { IsHitTestVisible = false };
    readonly RadioButton colorOption;
    readonly RadioButton monoOption;
    readonly StackPanel styleSection;
    readonly Border statusBadge;
    readonly TextBlock statusBadgeText;
    readonly Border chosenChip;
    readonly ContentControl chosenChipIconHost = new() { IsHitTestVisible = false, Margin = new Thickness(0, 0, 6, 0) };
    readonly TextBlock chosenChipText;
    readonly Border pickerCard;
    readonly TextBox searchBox = new()
    {
        FontSize = 13,
        BorderThickness = new Thickness(0),
        Background = Brushes.Transparent,
        Padding = new Thickness(2, 6, 4, 6),
        VerticalContentAlignment = VerticalAlignment.Center,
        MaxLength = 64
    };
    readonly EmojiArrowGrid emojiGrid;
    readonly TextBlock countText = new() { FontSize = 11.5, Foreground = SoftKeyPopupDesign.SecondaryText };
    readonly TextBlock errorText = new()
    {
        FontSize = 12,
        Foreground = SoftKeyPopupDesign.ErrorText,
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(2, 8, 2, 0),
        Visibility = Visibility.Collapsed
    };
    readonly Button cancelButton = SoftKeyButtonDesign.Action("Avbryt");
    readonly Button applyButton = SoftKeyButtonDesign.Apply();
    readonly Button okButton = SoftKeyButtonDesign.Action("OK", true);

    bool saving;
    bool closed;
    bool appliedEnabled;
    bool appliedColorEnabled;
    string appliedSymbol;
    string selectedSymbol;
    double renderedDpiScale = 1.0;

    public event Action InputAvailabilityChanged;
    public bool CanType => IsVisible && !saving && enableToggle.IsChecked == true;

    static Brush FrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    public EmojiSettingsWindow(Settings settings, Func<bool, string, bool, Task<bool>> save)
    {
        this.save = save;
        appliedEnabled = settings.EmojiKeyEnabled;
        appliedColorEnabled = settings.EmojiColorEnabled;
        appliedSymbol = selectedSymbol = EmojiCatalog.NormalizeSymbol(settings.EmojiKeySymbol);

        Title = "Emojis";
        ShowInTaskbar = false;
        Topmost = settings.AlwaysOnTop;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale);

        statusBadgeText = new TextBlock { FontSize = 11, FontWeight = FontWeights.SemiBold };
        statusBadge = new Border
        {
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(7, 2, 7, 2),
            Child = statusBadgeText
        };

        enableToggle = SoftKeySettingsDesign.CheckOption(
            "Visa emoji-knapp på tangentbordet",
            "Placerar knappen mellan Alt och mellanslag på skrivbordet och gör tangentbordet något bredare så att mellanrummet mellan Enter och End behålls.",
            SoftKeySettingsDesign.Icon(tileIconHost));
        enableToggle.IsChecked = appliedEnabled;
        enableToggle.Focusable = false;
        enableToggle.Margin = new Thickness(0, 0, 0, 12);

        colorOption = SoftKeySettingsDesign.RadioOption(
            "EmojiColorStyle",
            "Med färg",
            "Färgglada Windows-emojis på knapp och i ruta.",
            SoftKeySettingsDesign.Icon(colorOptionIconHost));
        monoOption = SoftKeySettingsDesign.RadioOption(
            "EmojiColorStyle",
            "Utan färg",
            "Stilrena, knivskarpa enfärgade symboler.",
            SoftKeySettingsDesign.Icon(monoOptionIconHost));
        colorOption.Focusable = monoOption.Focusable = false;
        colorOption.MinHeight = monoOption.MinHeight = 62;
        colorOption.Padding = monoOption.Padding = new Thickness(11, 8, 11, 8);
        colorOption.IsChecked = appliedColorEnabled;
        monoOption.IsChecked = !appliedColorEnabled;

        var styleGrid = new UniformGrid { Columns = 2, Children = { colorOption, monoOption } };
        void ArrangeStyleColumns(bool stack)
        {
            styleGrid.Columns = stack ? 1 : 2;
            colorOption.Margin = stack ? new Thickness(0, 0, 0, 8) : new Thickness(0, 0, 5, 0);
            monoOption.Margin = stack ? new Thickness(0) : new Thickness(5, 0, 0, 0);
        }
        ArrangeStyleColumns(false);
        styleGrid.SizeChanged += (_, e) =>
        {
            if (e.WidthChanged) ArrangeStyleColumns(e.NewSize.Width < 360);
        };

        var styleHeading = SoftKeySettingsDesign.Heading("Utseende på emojis");
        styleHeading.Margin = new Thickness(2, 0, 0, 7);
        styleSection = new StackPanel
        {
            Margin = new Thickness(0, 0, 0, 11),
            Children = { styleHeading, styleGrid }
        };

        chosenChipText = new TextBlock
        {
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.ActionText,
            VerticalAlignment = VerticalAlignment.Center
        };
        chosenChip = new Border
        {
            Background = SoftKeyPopupDesign.FieldSelected,
            BorderBrush = SoftKeyPopupDesign.ActionBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(9, 4, 9, 4),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children = { chosenChipIconHost, chosenChipText }
            }
        };
        DockPanel.SetDock(chosenChip, Dock.Right);

        var pickerHeader = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        pickerHeader.Children.Add(chosenChip);
        pickerHeader.Children.Add(new StackPanel
        {
            Margin = new Thickness(0, 0, 10, 0),
            Children =
            {
                new TextBlock { Text = "Emoji på tangentbordsknappen", FontSize = 13, FontWeight = FontWeights.SemiBold },
                new TextBlock
                {
                    Text = "Välj vilken symbol som visas på knappen som öppnar emoji-rutan.",
                    FontSize = 12, Foreground = SoftKeyPopupDesign.SecondaryText, TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 2, 0, 0)
                }
            }
        });

        var searchField = SavedSuggestionPickerDesign.SearchField(searchBox, "Sök emoji (t.ex. glad, hjärta, tumme)…");
        searchField.Margin = new Thickness(0, 0, 0, 8);

        emojiGrid = new EmojiArrowGrid(
            columns: 7,
            visibleRows: 2,
            cellSize: 46,
            cellGap: 7,
            tileCornerRadius: 9,
            flashOnClick: false,
            onPick: entry =>
            {
                selectedSymbol = entry.Symbol;
                emojiGrid.SetSelectedSymbol(selectedSymbol);
                RefreshState();
            },
            colorEnabled: appliedColorEnabled);
        emojiGrid.RangeChanged += () => countText.Text = emojiGrid.TotalCount == 0
            ? "Inga emojis matchar sökningen"
            : $"{emojiGrid.RangeText}";

        var backupNote = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 8, 0, 0),
            Children =
            {
                new System.Windows.Shapes.Path
                {
                    Data = KeyboardWindow.BackupMenuIcon,
                    Width = 13, Height = 13, Stretch = Stretch.Uniform,
                    Stroke = SoftKeyPopupDesign.SecondaryText, StrokeThickness = 1.5,
                    StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                    StrokeLineJoin = PenLineJoin.Round, Margin = new Thickness(0, 0, 6, 0),
                    VerticalAlignment = VerticalAlignment.Center
                },
                new TextBlock
                {
                    Text = "Gäller enbart skrivbordet och ingår i Arkiv → Säkerhetskopia…",
                    FontSize = 11.5, Foreground = SoftKeyPopupDesign.SecondaryText, VerticalAlignment = VerticalAlignment.Center
                }
            }
        };
        var footerRow = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 8, 0, 0) };
        countText.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(countText, Dock.Left);
        DockPanel.SetDock(emojiGrid.PagerControl, Dock.Right);
        emojiGrid.PagerControl.VerticalAlignment = VerticalAlignment.Center;
        footerRow.Children.Add(countText);
        footerRow.Children.Add(emojiGrid.PagerControl);

        pickerCard = SoftKeySettingsDesign.Card(new StackPanel
        {
            Children = { pickerHeader, searchField, emojiGrid, footerRow, backupNote }
        });
        pickerCard.Padding = new Thickness(13, 11, 13, 11);

        var controls = new StackPanel { Children = { enableToggle, styleSection, pickerCard, errorText } };
        var scroll = new ScrollViewer
        {
            Content = controls,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };

        cancelButton.IsCancel = okButton.IsDefault = true;
        cancelButton.Focusable = applyButton.Focusable = okButton.Focusable = false;
        cancelButton.Click += (_, _) => Close();
        applyButton.Click += async (_, _) => await SaveAsync(closeAfterSave: false);
        okButton.Click += async (_, _) => await SaveAsync(closeAfterSave: true);

        enableToggle.Checked += (_, _) =>
        {
            RefreshState();
            if (IsLoaded) searchBox.Focus();
        };
        enableToggle.Unchecked += (_, _) => RefreshState();
        colorOption.Checked += (_, _) => OnColorChoiceChanged();
        monoOption.Checked += (_, _) => OnColorChoiceChanged();
        searchBox.TextChanged += (_, _) => FilterEmojis(resetPosition: true);

        Loaded += (_, _) =>
        {
            double dpi = CurrentDpiScale();
            if (Math.Abs(dpi - renderedDpiScale) > 0.01) RefreshState();
            InputAvailabilityChanged?.Invoke();
            if (enableToggle.IsChecked == true) searchBox.Focus();
        };
        Closing += (_, e) => { if (saving && Owner?.IsVisible == true) e.Cancel = true; };
        Closed += (_, _) => closed = true;
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape || saving) return;
            e.Handled = true;
            Close();
        };

        AutomationProperties.SetLiveSetting(errorText, AutomationLiveSetting.Polite);

        var panel = SoftKeyPopupDesign.Sections(SoftKeySettingsDesign.Width, scroll, SoftKeyButtonDesign.Row(cancelButton, applyButton, okButton));
        Content = SoftKeyPopupDesign.Frame(Title, panel, Close, () => { if (!saving) DragMove(); },
            SoftKeyPopupDesign.TitleIcon(KeyboardWindow.EmojiMenuIcon), statusBadge);
        SoftKeySettingsDesign.FitDialog(this, panel, scroll, 135, cancelButton, applyButton, okButton);
        SoftKeyPopupDesign.KeepResizeInWorkArea(this);

        FilterEmojis(resetPosition: true);
        RefreshState();
    }

    double CurrentDpiScale() => IsLoaded ? VisualTreeHelper.GetDpi(this).DpiScaleX : 1.0;

    public bool FocusSearchInput() => CanType && ((IsActive && searchBox.IsKeyboardFocusWithin) || (Activate() && searchBox.Focus()));

    void OnColorChoiceChanged()
    {
        emojiGrid.SetColorEnabled(colorOption.IsChecked == true);
        RefreshState();
    }

    void FilterEmojis(bool resetPosition)
    {
        var matches = EmojiCatalog.Filter(EmojiCategory.All, searchBox.Text, null);
        emojiGrid.SetItems(matches, "Inga emojis matchar sökningen.", selectedSymbol, resetPosition);
    }

    bool HasChanges => (enableToggle.IsChecked == true) != appliedEnabled
        || (colorOption.IsChecked == true) != appliedColorEnabled
        || !string.Equals(selectedSymbol, appliedSymbol, StringComparison.Ordinal);

    void RefreshState()
    {
        bool enabled = enableToggle.IsChecked == true;
        bool colorEnabled = colorOption.IsChecked == true;
        renderedDpiScale = CurrentDpiScale();

        statusBadgeText.Text = enabled ? "På" : "Av";
        statusBadgeText.Foreground = enabled ? EnabledBadgeText : SoftKeyPopupDesign.SecondaryText;
        statusBadge.Background = enabled ? EnabledBadgeSurface : SoftKeyKeyDesign.TraySurface;

        tileIconHost.Content = EmojiRenderer.CreateVisual(selectedSymbol, 22, renderedDpiScale, colorEnabled);
        colorOptionIconHost.Content = EmojiRenderer.CreateVisual("😊", 21, renderedDpiScale, color: true);
        monoOptionIconHost.Content = EmojiRenderer.CreateVisual("😊", 21, renderedDpiScale, color: false);

        var entry = EmojiCatalog.FindOrFallback(selectedSymbol);
        chosenChipIconHost.Content = EmojiRenderer.CreateVisual(entry.Symbol, 16, renderedDpiScale, colorEnabled);
        chosenChipText.Text = entry.Name;

        styleSection.IsEnabled = enabled;
        styleSection.Opacity = enabled ? 1.0 : 0.52;
        pickerCard.IsEnabled = enabled;
        pickerCard.Opacity = enabled ? 1.0 : 0.52;
        errorText.Visibility = Visibility.Collapsed;
        SoftKeyButtonDesign.SetApplyState(applyButton, HasChanges, saving);
        InputAvailabilityChanged?.Invoke();
    }

    async Task SaveAsync(bool closeAfterSave)
    {
        if (saving) return;
        bool desiredEnabled = enableToggle.IsChecked == true;
        bool desiredColor = colorOption.IsChecked == true;
        string desiredSymbol = selectedSymbol;
        if (!HasChanges)
        {
            if (closeAfterSave) Close();
            return;
        }

        saving = true;
        InputAvailabilityChanged?.Invoke();
        errorText.Visibility = Visibility.Collapsed;
        cancelButton.IsEnabled = okButton.IsEnabled = enableToggle.IsEnabled = styleSection.IsEnabled = pickerCard.IsEnabled = false;
        SoftKeyButtonDesign.SetApplyState(applyButton, hasChanges: true, saving: true);

        bool saved = false;
        try
        {
            saved = await save(desiredEnabled, desiredSymbol, desiredColor);
            if (!saved) errorText.Text = "Kunde inte spara inställningarna. Försök igen.";
        }
        catch (InvalidOperationException ex)
        {
            errorText.Text = ex.Message;
        }
        finally
        {
            saving = false;
            if (!closed)
            {
                cancelButton.IsEnabled = okButton.IsEnabled = enableToggle.IsEnabled = true;
                InputAvailabilityChanged?.Invoke();
            }
        }

        if (closed) return;
        if (saved)
        {
            appliedEnabled = desiredEnabled;
            appliedColorEnabled = desiredColor;
            appliedSymbol = desiredSymbol;
            RefreshState();
            if (closeAfterSave) Close();
        }
        else
        {
            RefreshState();
            errorText.Visibility = Visibility.Visible;
        }
    }
}
