using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

sealed class EmojiSettingsWindow : Window
{
    static readonly Brush StageSurface = FrozenBrush(0xF5, 0xF3, 0xEE);
    static readonly Brush StageBorder = FrozenBrush(0xEC, 0xE9, 0xE1);
    static readonly Brush EnabledBadgeSurface = FrozenBrush(0xE7, 0xF1, 0xEB);
    static readonly Brush EnabledBadgeText = FrozenBrush(0x27, 0x5A, 0x3F);

    readonly Func<bool, string, Task<bool>> save;
    readonly SoftKeyCheckBox enableToggle;
    readonly TextBlock tileEmojiText;
    readonly Border statusBadge;
    readonly TextBlock statusBadgeText;
    readonly Border previewEmojiKey;
    readonly TextBlock previewEmojiText;
    readonly TextBlock previewHintText;
    readonly Border chosenChip;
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
    string appliedSymbol;
    string selectedSymbol;

    public event Action InputAvailabilityChanged;
    public bool CanType => IsVisible && !saving;

    static Brush FrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    public EmojiSettingsWindow(Settings settings, Func<bool, string, Task<bool>> save)
    {
        this.save = save;
        appliedEnabled = settings.EmojiKeyEnabled;
        appliedSymbol = selectedSymbol = EmojiCatalog.NormalizeSymbol(settings.EmojiKeySymbol);

        Title = "Emojis";
        ShowActivated = ShowInTaskbar = false;
        Topmost = settings.AlwaysOnTop;

        statusBadgeText = new TextBlock { FontSize = 11, FontWeight = FontWeights.SemiBold };
        statusBadge = new Border
        {
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(7, 2, 7, 2),
            Child = statusBadgeText
        };

        previewEmojiText = new TextBlock
        {
            FontFamily = EmojiCatalog.EmojiFontFamily,
            FontSize = 16,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        previewEmojiKey = new Border
        {
            Width = 34,
            Height = 30,
            CornerRadius = new CornerRadius(6),
            Background = SoftKeyKeyDesign.LetterFace,
            BorderBrush = SoftKeyKeyDesign.Outline,
            BorderThickness = new Thickness(1),
            Margin = new Thickness(4, 0, 0, 0),
            Child = previewEmojiText
        };
        previewHintText = new TextBlock
        {
            FontSize = 11.5,
            Foreground = SoftKeyPopupDesign.SecondaryText,
            VerticalAlignment = VerticalAlignment.Center
        };

        var previewCard = BuildPreviewCard();

        tileEmojiText = new TextBlock
        {
            FontFamily = EmojiCatalog.EmojiFontFamily,
            FontSize = 18,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        enableToggle = SoftKeySettingsDesign.CheckOption(
            "Visa emoji-knapp på tangentbordet",
            "Placerar knappen mellan Alt och mellanslag på skrivbordet och gör tangentbordet något bredare så att mellanrummet mellan Enter och End behålls.",
            SoftKeySettingsDesign.Icon(tileEmojiText));
        enableToggle.IsChecked = appliedEnabled;
        enableToggle.Focusable = false;
        enableToggle.Margin = new Thickness(0, 0, 0, 10);

        chosenChipText = new TextBlock
        {
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.ActionText
        };
        chosenChip = new Border
        {
            Background = SoftKeyPopupDesign.FieldSelected,
            BorderBrush = SoftKeyPopupDesign.ActionBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(9, 4, 9, 4),
            VerticalAlignment = VerticalAlignment.Center,
            Child = chosenChipText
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
            cellGap: 6,
            arrowRailWidth: 42,
            showPageBadge: false,
            flashOnClick: false,
            fadeBaseBrush: SoftKeyPopupDesign.CardSurface,
            onPick: entry =>
            {
                selectedSymbol = entry.Symbol;
                emojiGrid.SetSelectedSymbol(selectedSymbol);
                RefreshState();
            });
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
        DockPanel.SetDock(countText, Dock.Left);
        footerRow.Children.Add(countText);

        pickerCard = SoftKeySettingsDesign.Card(new StackPanel
        {
            Children = { pickerHeader, searchField, emojiGrid, footerRow, backupNote }
        });
        pickerCard.Padding = new Thickness(13, 11, 13, 11);

        var controls = new StackPanel { Children = { previewCard, enableToggle, pickerCard, errorText } };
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

        enableToggle.Checked += (_, _) => RefreshState();
        enableToggle.Unchecked += (_, _) => RefreshState();
        searchBox.TextChanged += (_, _) => FilterEmojis(resetPosition: true);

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

    public bool FocusSearchInput() => CanType && (searchBox.IsKeyboardFocusWithin || (Activate() && searchBox.Focus()));

    Border BuildPreviewCard()
    {
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        DockPanel.SetDock(previewHintText, Dock.Right);
        header.Children.Add(previewHintText);
        header.Children.Add(new TextBlock
        {
            Text = "Förhandsvisning på tangentbordet",
            FontSize = 12.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.PrimaryText
        });

        var leftTray = new Border
        {
            Background = SoftKeyKeyDesign.TraySurface,
            BorderBrush = SoftKeyKeyDesign.MutedDivider,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(6, 5, 6, 5),
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children =
                {
                    PreviewChip("Alt", SoftKeyKeyDesign.ModifierFace, SoftKeyPopupDesign.SecondaryText, SoftKeyKeyDesign.Outline, 38),
                    previewEmojiKey,
                    PreviewChip("Space", SoftKeyKeyDesign.LetterFace, SoftKeyPopupDesign.PrimaryText, SoftKeyKeyDesign.Outline, 74, marginLeft: 4)
                }
            }
        };

        var gapLine = new Border
        {
            Width = 1,
            Height = 18,
            Background = SoftKeyKeyDesign.Outline,
            Margin = new Thickness(7, 0, 7, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        var rightTray = new Border
        {
            Background = SoftKeyKeyDesign.TraySurface,
            BorderBrush = SoftKeyKeyDesign.MutedDivider,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(6, 5, 6, 5),
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children =
                {
                    PreviewChip("Enter", SoftKeyKeyDesign.EnterFace, Brushes.White, SoftKeyKeyDesign.EnterBorder, 48, bold: true),
                    gapLine,
                    PreviewChip("End", SoftKeyKeyDesign.FunctionFace, SoftKeyPopupDesign.SecondaryText, SoftKeyKeyDesign.Outline, 38)
                }
            }
        };

        var stage = new DockPanel
        {
            LastChildFill = false,
            Children = { leftTray, rightTray }
        };
        DockPanel.SetDock(leftTray, Dock.Left);
        DockPanel.SetDock(rightTray, Dock.Right);

        var stageBox = new Border
        {
            Background = StageSurface,
            BorderBrush = StageBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 8, 10, 8),
            Child = stage
        };

        var card = SoftKeySettingsDesign.Card(new StackPanel { Children = { header, stageBox } });
        card.Margin = new Thickness(0, 0, 0, 10);
        return card;
    }

    static Border PreviewChip(string text, Brush background, Brush foreground, Brush border, double width, double marginLeft = 0, bool bold = false) => new()
    {
        Width = width,
        Height = 30,
        Margin = new Thickness(marginLeft, 0, 0, 0),
        CornerRadius = new CornerRadius(6),
        Background = background,
        BorderBrush = border,
        BorderThickness = new Thickness(1),
        Child = new TextBlock
        {
            Text = text,
            FontSize = 11,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            Foreground = foreground,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        }
    };

    void FilterEmojis(bool resetPosition)
    {
        var matches = EmojiCatalog.Filter(EmojiCategory.All, searchBox.Text, null);
        emojiGrid.SetItems(matches, "Inga emojis matchar sökningen.", selectedSymbol, resetPosition);
    }

    bool HasChanges => (enableToggle.IsChecked == true) != appliedEnabled
        || !string.Equals(selectedSymbol, appliedSymbol, StringComparison.Ordinal);

    void RefreshState()
    {
        bool enabled = enableToggle.IsChecked == true;
        statusBadgeText.Text = enabled ? "På" : "Av";
        statusBadgeText.Foreground = enabled ? EnabledBadgeText : SoftKeyPopupDesign.SecondaryText;
        statusBadge.Background = enabled ? EnabledBadgeSurface : SoftKeyKeyDesign.TraySurface;

        tileEmojiText.Text = selectedSymbol;
        previewEmojiText.Text = selectedSymbol;
        previewEmojiKey.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
        previewHintText.Text = enabled ? "Emoji-knapp synlig" : "Avstängd (standard vid nyinstallation)";

        var entry = EmojiCatalog.FindOrFallback(selectedSymbol);
        chosenChipText.Text = $"{entry.Symbol} {entry.Name}";

        pickerCard.IsEnabled = enabled;
        pickerCard.Opacity = enabled ? 1.0 : 0.52;
        errorText.Visibility = Visibility.Collapsed;
        SoftKeyButtonDesign.SetApplyState(applyButton, HasChanges, saving);
    }

    async Task SaveAsync(bool closeAfterSave)
    {
        if (saving) return;
        bool desiredEnabled = enableToggle.IsChecked == true;
        string desiredSymbol = selectedSymbol;
        if (!HasChanges)
        {
            if (closeAfterSave) Close();
            return;
        }

        saving = true;
        InputAvailabilityChanged?.Invoke();
        errorText.Visibility = Visibility.Collapsed;
        cancelButton.IsEnabled = okButton.IsEnabled = enableToggle.IsEnabled = pickerCard.IsEnabled = false;
        SoftKeyButtonDesign.SetApplyState(applyButton, hasChanges: true, saving: true);

        bool saved = false;
        try
        {
            saved = await save(desiredEnabled, desiredSymbol);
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
