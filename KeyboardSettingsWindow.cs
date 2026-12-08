using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

sealed class KeyboardSettingsWindow : Window
{
    const double PreviewKeyboardHeight = 216;
    const double KeyboardPageWidth = 552, OtherSettingsPageWidth = SoftKeySettingsDesign.Width;
    static readonly Brush SuggestionStageSurface = FrozenBrush(0xF5, 0xF3, 0xEE);
    static readonly Brush SuggestionStageBorder = FrozenBrush(0xEC, 0xE9, 0xE1);
    static readonly Brush SelectedCardFill = FrozenBrush(0xEE, 0xF3, 0xF8);
    static readonly Brush SelectedBadgeBorder = FrozenBrush(0xB8, 0xCD, 0xE0);
    static readonly Brush MiniKeyIdleBorder = FrozenBrush(0xD5, 0xD0, 0xC6);
    static readonly Brush MiniEmojiFill = FrozenBrush(0xF5, 0xA6, 0x23);
    static readonly ControlTemplate SuggestionCardTemplate = CreateSuggestionCardTemplate();

    readonly record struct Choices(KeyboardLayoutSettings Layout, bool ApplyToSignIn, bool MenuAbove,
        WordSuggestionPlacement SuggestionPlacement);
    readonly Slider horizontal = new(), vertical = new(), fontSize = new();
    readonly List<Button> sampleKeys = new();
    readonly bool previewEmojiEnabled;
    readonly bool previewEmojiColor;
    readonly string previewEmojiSymbol;
    readonly Dictionary<WordSuggestionPlacement, RadioButton> suggestionPlacements = new();
    readonly Border suggestionPreviewStage = new()
    {
        Background = SuggestionStageSurface, BorderBrush = SuggestionStageBorder, BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(8), Padding = new Thickness(12), MinHeight = 158
    };
    readonly TextBlock suggestionBadgeText = new()
    {
        FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.ActionText
    };
    readonly TextBlock suggestionCaption = new()
    {
        FontSize = 12, Foreground = SoftKeyPopupDesign.SecondaryText, TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 9, 0, 0)
    };
    internal bool IsSaving { get; private set; }
    readonly TextBlock error = new()
    {
        Foreground = SoftKeyPopupDesign.ErrorText, TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(2, 8, 2, 0), Visibility = Visibility.Collapsed
    };

    static Brush FrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    public KeyboardSettingsWindow(Settings settings, bool canApplyToSignIn,
        Func<KeyboardLayoutSettings, bool, bool, Task<bool>> save)
        : this(settings, canApplyToSignIn, (layout, applyToSignIn, menuAbove, _) => save(layout, applyToSignIn, menuAbove))
    {
    }

    public KeyboardSettingsWindow(Settings settings, bool canApplyToSignIn,
        Func<KeyboardLayoutSettings, bool, bool, WordSuggestionPlacement, Task<bool>> save)
    {
        Title = "Tangentbordsinställningar";
        ShowActivated = ShowInTaskbar = false;
        Topmost = settings.AlwaysOnTop;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale);
        previewEmojiEnabled = settings.EmojiKeyEnabled;
        previewEmojiColor = settings.EmojiColorEnabled;
        previewEmojiSymbol = EmojiCatalog.NormalizeSymbol(settings.EmojiKeySymbol);

        var controls = new StackPanel();
        controls.Children.Add(BuildPreview());
        var spacing = new StackPanel { Children = { SoftKeySettingsDesign.Heading("Tangentavstånd") } };
        spacing.Children.Add(SoftKeySettingsDesign.SliderRow("Horisontellt mellanrum", horizontal, settings.HorizontalKeyGap,
            Settings.MinKeyGap, Settings.MaxKeyGap, 1, "px", scaleWith: fontSize));
        spacing.Children.Add(SoftKeyPopupDesign.Separator(new Thickness(0, 8, 0, 8)));
        spacing.Children.Add(SoftKeySettingsDesign.SliderRow("Vertikalt mellanrum", vertical, settings.VerticalKeyGap,
            Settings.MinKeyGap, Settings.MaxKeyGap, 1, "px", scaleWith: fontSize));
        var spacingCard = SoftKeySettingsDesign.Card(spacing);
        spacingCard.Margin = new Thickness(0, 0, 0, 10);
        controls.Children.Add(spacingCard);
        controls.Children.Add(SoftKeySettingsDesign.Card(SoftKeySettingsDesign.SliderRow("Teckenstorlek", fontSize, settings.KeyFontSizePercent,
            Settings.MinKeyFontSizePercent, Settings.MaxKeyFontSizePercent, 5, "%")));
        SoftKeyCheckBox signIn = null;
        if (canApplyToSignIn)
        {
            const string label = "Använd samma inställningar vid Windows-inloggning";
            signIn = SoftKeySettingsDesign.CheckOption(label,
                "Spara tangenternas mått, mellanrum och teckenstorlek även för låsskärmen och PIN-skärmen.",
                SoftKeySettingsDesign.Icon(SoftKeySettingsDesign.LockGlyph));
            signIn.Margin = new Thickness(0, 10, 0, 0);
            signIn.IsChecked = settings.ShareKeyboardLayoutAtSignIn;
            controls.Children.Add(signIn);
        }

        // Flik 2: Ordförslag (4 sidor)
        var initialSuggestionPlacement = Enum.IsDefined(settings.WordSuggestionPlacement)
            ? settings.WordSuggestionPlacement
            : WordSuggestionPlacement.Left;
        suggestionPlacements[WordSuggestionPlacement.Left] = CreateSuggestionOption(WordSuggestionPlacement.Left, "Vänster", "Standard");
        suggestionPlacements[WordSuggestionPlacement.Right] = CreateSuggestionOption(WordSuggestionPlacement.Right, "Höger", "Vertikal lista");
        suggestionPlacements[WordSuggestionPlacement.Top] = CreateSuggestionOption(WordSuggestionPlacement.Top, "Ovanför", "Horisontell rad");
        suggestionPlacements[WordSuggestionPlacement.Bottom] = CreateSuggestionOption(WordSuggestionPlacement.Bottom, "Nedanför", "Horisontell rad");
        suggestionPlacements[initialSuggestionPlacement].IsChecked = true;

        var placementGrid = new UniformGrid { Columns = 2 };
        foreach (var place in new[] { WordSuggestionPlacement.Left, WordSuggestionPlacement.Right,
            WordSuggestionPlacement.Top, WordSuggestionPlacement.Bottom })
        {
            var card = suggestionPlacements[place];
            card.Margin = new Thickness(place is WordSuggestionPlacement.Right or WordSuggestionPlacement.Bottom ? 4 : 0,
                place is WordSuggestionPlacement.Top or WordSuggestionPlacement.Bottom ? 4 : 0,
                place is WordSuggestionPlacement.Left or WordSuggestionPlacement.Top ? 4 : 0,
                place is WordSuggestionPlacement.Left or WordSuggestionPlacement.Right ? 4 : 0);
            placementGrid.Children.Add(card);
        }

        var suggestionsHeading = SoftKeySettingsDesign.Heading("Placering runt tangentbordet");
        suggestionsHeading.Margin = new Thickness(2, 12, 0, 7);

        var backupNote = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(2, 10, 0, 0),
            Children =
            {
                new Path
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

        var suggestionsSettings = new StackPanel
        {
            Margin = new Thickness(0, 2, 0, 4),
            Children =
            {
                BuildSuggestionsPreviewCard(),
                suggestionsHeading,
                placementGrid,
                backupNote
            }
        };

        // Flik 3: Övriga inställningar
        var beside = SoftKeySettingsDesign.RadioOption("DesktopMenuPlacement", "Bredvid DragKey", "Menyn ligger kvar när titelraden döljs.",
            SoftKeySettingsDesign.Icon(
                "M 2.5,5.8 H 7.5 " +
                "M 10.8,4.2 H 16.5 Q 17.5,4.2 17.5,5.2 V 6.4 Q 17.5,7.4 16.5,7.4 H 10.8 Q 9.8,7.4 9.8,6.4 V 5.2 Q 9.8,4.2 10.8,4.2 Z " +
                "M 3.5,10.5 H 16.5 Q 17.5,10.5 17.5,11.5 V 16.5 Q 17.5,17.5 16.5,17.5 H 3.5 Q 2.5,17.5 2.5,16.5 V 11.5 Q 2.5,10.5 3.5,10.5 Z " +
                "M 6.2,14.2 H 13.8"));
        var above = SoftKeySettingsDesign.RadioOption("DesktopMenuPlacement", "Ovanför DragKey", "Menyn döljs tillsammans med titelraden.",
            SoftKeySettingsDesign.Icon(
                "M 2.5,2.5 H 9.5 " +
                "M 10.8,5.4 H 16.5 Q 17.5,5.4 17.5,6.4 V 7.4 Q 17.5,8.4 16.5,8.4 H 10.8 Q 9.8,8.4 9.8,7.4 V 6.4 Q 9.8,5.4 10.8,5.4 Z " +
                "M 3.5,11.0 H 16.5 Q 17.5,11.0 17.5,12.0 V 16.5 Q 17.5,17.5 16.5,17.5 H 3.5 Q 2.5,17.5 2.5,16.5 V 12.0 Q 2.5,11.0 3.5,11.0 Z " +
                "M 6.2,14.4 H 13.8"));
        beside.IsChecked = !settings.MenuAboveDragKey;
        above.IsChecked = settings.MenuAboveDragKey;
        beside.Margin = new Thickness(0, 0, 0, 10);
        var otherSettings = new StackPanel
        {
            Margin = new Thickness(0, 4, 0, 6),
            Children =
            {
                SoftKeySettingsDesign.Heading("Menyplacering på skrivbordet"),
                beside,
                above
            }
        };

        var tabs = SoftKeyTabDesign.Headers("Tangentbord", "Ordförslag", "Övriga inställningar");
        var keyboardPage = new ScrollViewer { Content = controls, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var suggestionsPage = new ScrollViewer
        {
            Content = suggestionsSettings, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Visibility = Visibility.Collapsed
        };
        var otherPage = new ScrollViewer
        {
            Content = otherSettings, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Visibility = Visibility.Collapsed
        };
        var pages = new Grid { Margin = new Thickness(0, 12, 0, 0), Children = { keyboardPage, suggestionsPage, otherPage } };
        tabs.SelectedIndex = 0;
        AutomationProperties.SetLiveSetting(error, AutomationLiveSetting.Polite);
        UpdatePreview();
        RenderSuggestionsPreview(initialSuggestionPlacement);

        var cancel = SoftKeyButtonDesign.Action("Avbryt");
        var apply = SoftKeyButtonDesign.Apply();
        var ok = SoftKeyButtonDesign.Action("OK", true);
        var applied = ReadChoices();
        bool signInPending = false;
        cancel.IsCancel = ok.IsDefault = true;
        cancel.Click += (_, _) => Close();
        bool closed = false;
        apply.Click += async (_, _) => await SaveAsync(false);
        ok.Click += async (_, _) => await SaveAsync(true);
        horizontal.ValueChanged += LayoutEdited;
        vertical.ValueChanged += LayoutEdited;
        fontSize.ValueChanged += LayoutEdited;
        above.Checked += ChoiceEdited;
        above.Unchecked += ChoiceEdited;
        foreach (var radio in suggestionPlacements.Values)
            radio.Checked += SuggestionPlacementEdited;
        if (signIn != null)
        {
            signIn.Checked += ChoiceEdited;
            signIn.Unchecked += ChoiceEdited;
        }
        RefreshApplyButton();

        WordSuggestionPlacement SelectedSuggestionPlacement()
        {
            foreach (var (placement, radio) in suggestionPlacements)
                if (radio.IsChecked == true) return placement;
            return WordSuggestionPlacement.Left;
        }

        Choices ReadChoices() => new(new KeyboardLayoutSettings((int)horizontal.Value, (int)vertical.Value, (int)fontSize.Value),
            signIn?.IsChecked == true, above.IsChecked == true, SelectedSuggestionPlacement());
        Choices ReadStoredChoices() => new(KeyboardLayoutSettings.From(settings),
            canApplyToSignIn && settings.ShareKeyboardLayoutAtSignIn, settings.MenuAboveDragKey,
            Enum.IsDefined(settings.WordSuggestionPlacement) ? settings.WordSuggestionPlacement : WordSuggestionPlacement.Left);
        bool HasChanges(Choices choices) => choices != applied || (signInPending && choices.ApplyToSignIn);

        void LayoutEdited(object sender, RoutedPropertyChangedEventArgs<double> args)
        {
            UpdatePreview();
            RefreshApplyButton();
        }

        void ChoiceEdited(object sender, RoutedEventArgs args)
        {
            error.Visibility = Visibility.Collapsed;
            RefreshApplyButton();
        }

        void SuggestionPlacementEdited(object sender, RoutedEventArgs args)
        {
            RenderSuggestionsPreview(SelectedSuggestionPlacement());
            error.Visibility = Visibility.Collapsed;
            RefreshApplyButton();
        }

        void RefreshApplyButton() => SoftKeyButtonDesign.SetApplyState(apply, HasChanges(ReadChoices()), IsSaving);

        async Task SaveAsync(bool closeAfterSave)
        {
            if (IsSaving) return;
            var choices = ReadChoices();
            if (!HasChanges(choices))
            {
                if (closeAfterSave) Close();
                return;
            }
            var storedBefore = ReadStoredChoices();
            IsSaving = true;
            SetSaveControls(false);
            error.Visibility = Visibility.Collapsed;
            bool saved = false;
            KeyboardSettingsProgressWindow progress = null;
            try
            {
                progress = new KeyboardSettingsProgressWindow(this, choices.ApplyToSignIn);
                progress.Show();
                await Dispatcher.Yield(DispatcherPriority.Background);
                if (closed) return;
                saved = await save(choices.Layout, choices.ApplyToSignIn, choices.MenuAbove, choices.SuggestionPlacement);
                error.Text = "Kunde inte spara inställningarna. Försök igen.";
            }
            catch (InvalidOperationException ex)
            {
                error.Text = ex.Message;
            }
            finally
            {
                if (!closed && progress != null) await progress.FinishAsync();
                if (saved)
                {
                    applied = choices;
                    signInPending = false;
                }
                else
                {
                    // A Windows sign-in save can fail after the desktop values were written.
                    var storedAfter = ReadStoredChoices();
                    if (storedAfter != storedBefore)
                    {
                        applied = storedAfter;
                        signInPending = storedAfter.ApplyToSignIn;
                    }
                }
                IsSaving = false;
                if (!closed) SetSaveControls(true);
            }
            if (closed) return;
            if (!saved) error.Visibility = Visibility.Visible;
            else if (closeAfterSave) Close();
        }

        void SetSaveControls(bool enabled)
        {
            tabs.IsEnabled = pages.IsEnabled = cancel.IsEnabled = ok.IsEnabled = enabled;
            RefreshApplyButton();
        }

        Closing += (_, e) => { if (IsSaving && Owner?.IsVisible == true) e.Cancel = true; };
        Closed += (_, _) => closed = true;
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            e.Handled = true;
            Close();
        };

        var pageViewport = new StackPanel { ClipToBounds = true, Children = { pages } };
        var content = new StackPanel { Children = { tabs, pageViewport, error } };
        var panel = SoftKeyPopupDesign.Sections(KeyboardPageWidth, content, SoftKeyButtonDesign.Row(cancel, apply, ok));
        double availableWidth = KeyboardPageWidth;
        tabs.SelectionChanged += (_, e) =>
        {
            if (e.Source == tabs) FitActiveTab(animate: true);
        };
        Content = SoftKeyPopupDesign.Frame(Title, panel, Close, () => { if (!IsSaving) DragMove(); },
            SoftKeyPopupDesign.TitleIcon(KeyboardWindow.KeyboardSettingsMenuIcon));
        SoftKeyPopupDesign.ConfigureWindow(this, available =>
        {
            availableWidth = Math.Max(280, available.Width - 20);
            pages.MaxHeight = Math.Max(80, available.Height - 200);
            FitActiveTab();
        });
        SoftKeyPopupDesign.KeepResizeInWorkArea(this);

        void FitActiveTab(bool animate = false)
        {
            double oldWidth = panel.ActualWidth, contentInset = oldWidth - content.ActualWidth;
            int selected = tabs.SelectedIndex;
            keyboardPage.Visibility = selected == 0 ? Visibility.Visible : Visibility.Collapsed;
            suggestionsPage.Visibility = selected == 1 ? Visibility.Visible : Visibility.Collapsed;
            otherPage.Visibility = selected == 2 ? Visibility.Visible : Visibility.Collapsed;
            double newWidth = Math.Min(selected == 0 ? KeyboardPageWidth : OtherSettingsPageWidth, availableWidth);
            panel.Width = newWidth;
            cancel.Width = apply.Width = ok.Width = Math.Min(90, (newWidth - 44) / 3);

            SoftKeyTabDesign.ResizePage(pageViewport, pages, newWidth - contentInset, animate);
            SoftKeyTabDesign.AnimateSize(panel, WidthProperty, oldWidth, newWidth, animate);
        }
    }

    Border BuildSuggestionsPreviewCard()
    {
        var badge = new Border
        {
            Background = SelectedCardFill,
            BorderBrush = SelectedBadgeBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(9, 2, 9, 2),
            VerticalAlignment = VerticalAlignment.Center,
            Child = suggestionBadgeText
        };
        DockPanel.SetDock(badge, Dock.Right);

        var header = new DockPanel
        {
            Margin = new Thickness(0, 0, 0, 9),
            Children =
            {
                badge,
                new TextBlock
                {
                    Text = "Förhandsvisning",
                    FontSize = 13,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = SoftKeyPopupDesign.PrimaryText,
                    VerticalAlignment = VerticalAlignment.Center
                }
            }
        };

        return new Border
        {
            Background = SoftKeyPopupDesign.CardSurface,
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(SoftKeyPopupDesign.CardCornerRadius),
            Padding = new Thickness(12, 10, 12, 12),
            IsHitTestVisible = false,
            Child = new StackPanel { Children = { header, suggestionPreviewStage, suggestionCaption } }
        };
    }

    void RenderSuggestionsPreview(WordSuggestionPlacement placement)
    {
        bool horizontal = placement is WordSuggestionPlacement.Top or WordSuggestionPlacement.Bottom;
        string label = placement switch
        {
            WordSuggestionPlacement.Right => "Höger",
            WordSuggestionPlacement.Top => "Ovanför",
            WordSuggestionPlacement.Bottom => "Nedanför",
            _ => "Vänster"
        };
        suggestionBadgeText.Text = $"{label} \u00B7 {(horizontal ? "Horisontell rad" : "Vertikal lista")}";
        suggestionCaption.Text = placement switch
        {
            WordSuggestionPlacement.Right => "Speglar listan till höger om tangenterna \u2014 smidigt om du oftast vilar åt höger.",
            WordSuggestionPlacement.Top => "Ordförslagen lägger sig i en bred, lättläst rad direkt ovanför tangenterna.",
            WordSuggestionPlacement.Bottom => "Ordförslagen lägger sig längst ned ovanför statusraden \u2014 gott om plats för långa ord och e-post.",
            _ => "Standardplacering till vänster om tangenterna med kompakt, bekant fönsterhöjd."
        };

        var miniWindow = BuildMiniatureSoftKeyWindow(placement);
        suggestionPreviewStage.Child = miniWindow;
    }

    static Border BuildMiniatureSoftKeyWindow(WordSuggestionPlacement placement)
    {
        bool horizontal = placement is WordSuggestionPlacement.Top or WordSuggestionPlacement.Bottom;

        var titleBar = new Border
        {
            Height = 19,
            Background = SoftKeyPopupDesign.TitleBarSurface,
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(0, 0, 0, 1),
            CornerRadius = new CornerRadius(8, 8, 0, 0),
            Padding = new Thickness(8, 0, 8, 0),
            Child = new DockPanel
            {
                Children =
                {
                    new Border
                    {
                        Width = 7, Height = 7, CornerRadius = new CornerRadius(2),
                        Background = SoftKeyPopupDesign.Accent, VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(0, 0, 5, 0)
                    },
                    new TextBlock
                    {
                        Text = "SoftKey", FontSize = 10, FontWeight = FontWeights.SemiBold,
                        Foreground = SoftKeyPopupDesign.PrimaryText, VerticalAlignment = VerticalAlignment.Center
                    }
                }
            }
        };

        var keyDeck = BuildMiniatureKeyDeck();
        var suggestionCard = BuildMiniatureSuggestionCard(horizontal);

        FrameworkElement body;
        if (horizontal)
        {
            var stack = new StackPanel();
            if (placement == WordSuggestionPlacement.Top)
            {
                suggestionCard.Margin = new Thickness(0, 0, 0, 6);
                stack.Children.Add(suggestionCard);
                stack.Children.Add(keyDeck);
            }
            else
            {
                suggestionCard.Margin = new Thickness(0, 6, 0, 0);
                stack.Children.Add(keyDeck);
                stack.Children.Add(suggestionCard);
            }
            body = stack;
        }
        else
        {
            var grid = new Grid();
            if (placement == WordSuggestionPlacement.Left)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(86) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                Grid.SetColumn(suggestionCard, 0);
                Grid.SetColumn(keyDeck, 2);
            }
            else
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(86) });
                Grid.SetColumn(keyDeck, 0);
                Grid.SetColumn(suggestionCard, 2);
            }
            grid.Children.Add(suggestionCard);
            grid.Children.Add(keyDeck);
            body = grid;
        }

        var statusRow = new Border
        {
            BorderBrush = SoftKeyKeyDesign.MutedDivider,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(8, 3, 8, 3),
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children =
                {
                    new Ellipse
                    {
                        Width = 5, Height = 5, Fill = SoftKeyKeyDesign.StatusReadyDot,
                        VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 5, 0)
                    },
                    new TextBlock
                    {
                        Text = "b", FontSize = 10, FontWeight = FontWeights.SemiBold,
                        Foreground = SoftKeyPopupDesign.SecondaryText, VerticalAlignment = VerticalAlignment.Center
                    }
                }
            }
        };

        var workspace = new Border { Padding = new Thickness(6), Child = body };
        return new Border
        {
            Width = 376,
            Background = SoftKeyPopupDesign.DialogSurface,
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Effect = new DropShadowEffect
            {
                Color = ((SolidColorBrush)SoftKeyPopupDesign.PrimaryText).Color,
                Opacity = 0.14, BlurRadius = 14, ShadowDepth = 3, Direction = 270
            },
            Child = new StackPanel { Children = { titleBar, workspace, statusRow } }
        };
    }

    static Border BuildMiniatureKeyDeck()
    {
        static Border MiniCap(bool modifier = false, bool enter = false, bool emoji = false, Thickness? margin = null) => new()
        {
            Height = 11,
            Margin = margin ?? new Thickness(0),
            Background = enter ? SoftKeyPopupDesign.Accent
                : modifier ? SoftKeyPopupDesign.TitleBarSurface
                : SoftKeyPopupDesign.CardSurface,
            BorderBrush = enter ? SoftKeyPopupDesign.ActionText : MiniKeyIdleBorder,
            BorderThickness = new Thickness(1, 1, 1, 1.5),
            CornerRadius = new CornerRadius(3),
            Child = emoji
                ? new Ellipse { Width = 5.5, Height = 5.5, Fill = MiniEmojiFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
                : null
        };

        var mainRows = new StackPanel();
        for (int r = 0; r < 4; r++)
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, r == 3 ? 0 : 3) };
            if (r == 3)
            {
                double[] widths = { 1.4, 1.0, 1.0, 4.6, 1.4 };
                for (int i = 0; i < widths.Length; i++)
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(widths[i], GridUnitType.Star) });
                var caps = new[]
                {
                    MiniCap(modifier: true, margin: new Thickness(0, 0, 2, 0)),
                    MiniCap(modifier: true, margin: new Thickness(0, 0, 2, 0)),
                    MiniCap(emoji: true, margin: new Thickness(0, 0, 2, 0)),
                    MiniCap(margin: new Thickness(0, 0, 2, 0)),
                    MiniCap(modifier: true)
                };
                for (int i = 0; i < caps.Length; i++) { Grid.SetColumn(caps[i], i); row.Children.Add(caps[i]); }
            }
            else
            {
                int cols = 10;
                for (int i = 0; i < cols; i++)
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(r == 2 && i is 0 or 9 ? 1.5 : 1.0, GridUnitType.Star) });
                for (int i = 0; i < cols; i++)
                {
                    bool isEnter = (r == 1 && i == cols - 1) || (r == 2 && i == cols - 1);
                    bool isMod = r == 2 && i == 0;
                    var cap = MiniCap(modifier: isMod, enter: isEnter, margin: new Thickness(0, 0, i == cols - 1 ? 0 : 2, 0));
                    Grid.SetColumn(cap, i);
                    row.Children.Add(cap);
                }
            }
            mainRows.Children.Add(row);
        }

        var navRows = new StackPanel { Width = 24, Margin = new Thickness(5, 0, 0, 0) };
        for (int r = 0; r < 4; r++)
        {
            var navRow = new Grid { Margin = new Thickness(0, 0, 0, r == 3 ? 0 : 3) };
            navRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            navRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var c0 = MiniCap(modifier: true, margin: new Thickness(0, 0, 2, 0));
            var c1 = MiniCap(modifier: true);
            Grid.SetColumn(c0, 0); Grid.SetColumn(c1, 1);
            navRow.Children.Add(c0); navRow.Children.Add(c1);
            navRows.Children.Add(navRow);
        }

        var deckGrid = new Grid();
        deckGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        deckGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(mainRows, 0);
        Grid.SetColumn(navRows, 1);
        deckGrid.Children.Add(mainRows);
        deckGrid.Children.Add(navRows);

        return new Border
        {
            Background = SoftKeyKeyDesign.TraySurface,
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(4),
            Child = deckGrid
        };
    }

    static Border BuildMiniatureSuggestionCard(bool horizontal)
    {
        static TextBlock MiniWord(string rest, bool top)
        {
            var tb = new TextBlock
            {
                FontSize = 10.5,
                Foreground = top ? SoftKeyPopupDesign.ActionText : SoftKeyPopupDesign.PrimaryText,
                FontWeight = top ? FontWeights.SemiBold : FontWeights.Normal,
                VerticalAlignment = VerticalAlignment.Center
            };
            tb.Inlines.Add(new Run("b") { FontWeight = FontWeights.Bold, Foreground = SoftKeyPopupDesign.Accent });
            tb.Inlines.Add(new Run(rest));
            return tb;
        }

        var frame = new Border
        {
            Background = SoftKeyPopupDesign.CardSurface,
            BorderBrush = SoftKeyPopupDesign.Accent,
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(7),
            Effect = new DropShadowEffect
            {
                Color = ((SolidColorBrush)SoftKeyPopupDesign.Accent).Color,
                Opacity = 0.20, BlurRadius = 8, ShadowDepth = 1, Direction = 270
            }
        };

        if (horizontal)
        {
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var head = new Border
            {
                Background = SuggestionStageSurface,
                BorderBrush = SuggestionStageBorder,
                BorderThickness = new Thickness(0, 0, 1, 0),
                CornerRadius = new CornerRadius(5, 0, 0, 5),
                Padding = new Thickness(7, 3, 7, 3),
                Child = new TextBlock { Text = "\u201Db\u2026\u201D", FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.SecondaryText, VerticalAlignment = VerticalAlignment.Center }
            };
            Grid.SetColumn(head, 0);
            row.Children.Add(head);

            string[] words = { "ra", "ara", "arn" };
            for (int i = 0; i < words.Length; i++)
            {
                bool top = i == 0;
                var cell = new Grid
                {
                    Background = top ? SelectedCardFill : Brushes.Transparent,
                    Children =
                    {
                        new Border
                        {
                            BorderBrush = SuggestionStageBorder,
                            BorderThickness = new Thickness(i == 0 ? 0 : 1, 0, 0, 0),
                            Padding = new Thickness(6, 3, 6, 3),
                            Child = new Viewbox
                            {
                                StretchDirection = StretchDirection.DownOnly,
                                Child = MiniWord(words[i], top)
                            }
                        }
                    }
                };
                if (top)
                {
                    cell.Children.Add(new Border
                    {
                        Height = 2.5, CornerRadius = new CornerRadius(1.5, 1.5, 0, 0),
                        Margin = new Thickness(6, 0, 6, 0),
                        Background = SoftKeyPopupDesign.Accent, VerticalAlignment = VerticalAlignment.Bottom
                    });
                }
                Grid.SetColumn(cell, i + 1);
                row.Children.Add(cell);
            }
            frame.Child = row;
            return frame;
        }

        var stack = new StackPanel();
        stack.Children.Add(new Border
        {
            Background = SuggestionStageSurface,
            BorderBrush = SuggestionStageBorder,
            BorderThickness = new Thickness(0, 0, 0, 1),
            CornerRadius = new CornerRadius(5, 5, 0, 0),
            Padding = new Thickness(7, 2, 7, 2),
            Child = new TextBlock { Text = "\u201Db\u2026\u201D", FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.SecondaryText }
        });

        string[] vWords = { "ra", "ara", "arn" };
        for (int i = 0; i < vWords.Length; i++)
        {
            bool top = i == 0;
            var cellGrid = new Grid
            {
                Background = top ? SelectedCardFill : Brushes.Transparent
            };
            if (top)
            {
                cellGrid.Children.Add(new Border
                {
                    Width = 2.5, CornerRadius = new CornerRadius(0, 1.5, 1.5, 0),
                    Margin = new Thickness(0, 2, 0, 2),
                    Background = SoftKeyPopupDesign.Accent, HorizontalAlignment = HorizontalAlignment.Left
                });
            }
            var label = MiniWord(vWords[i], top);
            label.Margin = new Thickness(8, 2, 6, 2);
            cellGrid.Children.Add(label);
            stack.Children.Add(new Border
            {
                BorderBrush = SuggestionStageBorder,
                BorderThickness = new Thickness(0, top ? 0 : 1, 0, 0),
                Child = cellGrid
            });
        }
        frame.Child = stack;
        return frame;
    }

    RadioButton CreateSuggestionOption(WordSuggestionPlacement placement, string title, string subtitle)
    {
        var diagram = CreatePlacementDiagram(placement);
        DockPanel.SetDock(diagram, Dock.Left);
        var textStack = new StackPanel
        {
            Margin = new Thickness(10, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.PrimaryText },
                new TextBlock { Text = subtitle, FontSize = 11.5, Foreground = SoftKeyPopupDesign.SecondaryText, Margin = new Thickness(0, 1, 0, 0) }
            }
        };
        var body = new DockPanel { Children = { diagram, textStack } };
        var button = new RadioButton
        {
            GroupName = "DesktopWordSuggestionPlacement",
            Content = body,
            Padding = new Thickness(11, 9, 11, 9),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Focusable = false,
            Template = SuggestionCardTemplate
        };
        AutomationProperties.SetName(button, title);
        return button;
    }

    static Canvas CreatePlacementDiagram(WordSuggestionPlacement placement)
    {
        (double kx, double ky, double kw, double kh, double sx, double sy, double sw, double sh) = placement switch
        {
            WordSuggestionPlacement.Right => (6.0, 5.0, 26.0, 22.0, 34.0, 5.0, 7.0, 22.0),
            WordSuggestionPlacement.Top => (6.0, 12.0, 34.0, 15.0, 6.0, 5.0, 34.0, 5.5),
            WordSuggestionPlacement.Bottom => (6.0, 5.0, 34.0, 15.0, 6.0, 21.5, 34.0, 5.5),
            _ => (14.0, 5.0, 26.0, 22.0, 5.0, 5.0, 7.0, 22.0)
        };

        var canvas = new Canvas { Width = 46, Height = 32, IsHitTestVisible = false };
        var frame = new Rectangle
        {
            Width = 43, Height = 29, RadiusX = 5, RadiusY = 5,
            Fill = SoftKeyPopupDesign.CardSurface, Stroke = SoftKeyKeyDesign.MutedDivider, StrokeThickness = 1
        };
        Canvas.SetLeft(frame, 1.5); Canvas.SetTop(frame, 1.5);
        canvas.Children.Add(frame);

        var deck = new Rectangle
        {
            Width = kw, Height = kh, RadiusX = 3, RadiusY = 3,
            Fill = SoftKeyPopupDesign.DialogSurface, Stroke = SoftKeyPopupDesign.CardBorder, StrokeThickness = 1
        };
        Canvas.SetLeft(deck, kx); Canvas.SetTop(deck, ky);
        canvas.Children.Add(deck);

        double[] rowY = { ky + 2.5, ky + kh * 0.36, ky + kh * 0.67 };
        for (int r = 0; r < rowY.Length; r++)
        {
            double barW = r == 1 ? kw - 8.5 : r == 2 ? kw - 10 : kw - 4;
            double barX = r == 2 ? kx + 5 : kx + 2;
            var keyBar = new Rectangle
            {
                Width = barW, Height = 3, RadiusX = 1, RadiusY = 1,
                Fill = SoftKeyPopupDesign.CardSurface
            };
            Canvas.SetLeft(keyBar, barX); Canvas.SetTop(keyBar, rowY[r]);
            canvas.Children.Add(keyBar);
            if (r == 1)
            {
                var enterDot = new Rectangle
                {
                    Width = 3.5, Height = 3, RadiusX = 1, RadiusY = 1,
                    Fill = SoftKeyPopupDesign.Accent
                };
                Canvas.SetLeft(enterDot, kx + kw - 5.5); Canvas.SetTop(enterDot, rowY[r]);
                canvas.Children.Add(enterDot);
            }
        }

        var suggestionBar = new Rectangle
        {
            Width = sw, Height = sh, RadiusX = 2.5, RadiusY = 2.5,
            Fill = SelectedBadgeBorder, Stroke = SoftKeyPopupDesign.Accent, StrokeThickness = 1.2
        };
        Canvas.SetLeft(suggestionBar, sx); Canvas.SetTop(suggestionBar, sy);
        canvas.Children.Add(suggestionBar);
        return canvas;
    }

    static ControlTemplate CreateSuggestionCardTemplate()
    {
        var surface = new FrameworkElementFactory(typeof(Border), "Root");
        surface.SetValue(Border.CornerRadiusProperty, new CornerRadius(SoftKeyPopupDesign.CardCornerRadius));
        surface.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        surface.SetValue(SoftKeyHoverTransition.BackgroundProperty, SoftKeyPopupDesign.CardSurface);
        surface.SetValue(SoftKeyHoverTransition.BorderBrushProperty, SoftKeyPopupDesign.CardBorder);
        surface.SetBinding(Border.PaddingProperty, new Binding(nameof(Control.Padding))
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
        });
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
        content.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        surface.AppendChild(content);

        var template = new ControlTemplate(typeof(RadioButton)) { VisualTree = surface };
        var selected = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
        selected.Setters.Add(new Setter(SoftKeyHoverTransition.BackgroundProperty, SelectedCardFill, "Root"));
        selected.Setters.Add(new Setter(SoftKeyHoverTransition.BorderBrushProperty, SoftKeyPopupDesign.Accent, "Root"));
        selected.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(1.5), "Root"));
        template.Triggers.Add(selected);

        var hovered = new MultiTrigger { Conditions = { new(IsMouseOverProperty, true), new(IsEnabledProperty, true) } };
        hovered.Setters.Add(new Setter(SoftKeyHoverTransition.BackgroundProperty, SoftKeyPopupDesign.CardHoverSurface, "Root"));
        hovered.Setters.Add(new Setter(SoftKeyHoverTransition.BorderBrushProperty, SoftKeyPopupDesign.CardHoverBorder, "Root"));
        template.Triggers.Add(hovered);
        return template;
    }

    FrameworkElement BuildPreview()
    {
        Button previewEmojiKey = null;
        if (previewEmojiEnabled)
        {
            previewEmojiKey = KeyboardWindow.CreatePreviewKey(new KeyDef(previewEmojiSymbol, 0, KeyboardLayout.EmojiKeyUnits));
            previewEmojiKey.Content = EmojiRenderer.CreateVisual(previewEmojiSymbol, 20, 1.0, previewEmojiColor);
            sampleKeys.Add(previewEmojiKey);
        }
        var sample = KeyboardWindow.BuildKeyDeck(PreviewKey, out _, emojiKey: previewEmojiKey, emojiEnabled: previewEmojiEnabled);
        sample.Width = KeyboardLayout.KeyAreaWeightFor(previewEmojiEnabled);
        sample.Height = PreviewKeyboardHeight;
        sample.UseLayoutRounding = sample.SnapsToDevicePixels = true;
        var content = new StackPanel();
        content.Children.Add(new TextBlock
        {
            Text = "Förhandsvisning", FontSize = 13, FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.PrimaryText, Margin = new Thickness(1, 0, 0, 9)
        });
        content.Children.Add(new Viewbox { StretchDirection = StretchDirection.DownOnly, Child = sample, IsEnabled = false });
        return new Border
        {
            Background = SoftKeyPopupDesign.CardSurface, BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(SoftKeyPopupDesign.CardCornerRadius),
            Margin = new Thickness(0, 0, 0, 10), Padding = new Thickness(12, 10, 12, 12),
            Child = content, IsHitTestVisible = false
        };

        Button PreviewKey(KeyDef key)
        {
            var button = KeyboardWindow.CreatePreviewKey(key);
            sampleKeys.Add(button);
            return button;
        }
    }

    void UpdatePreview()
    {
        double baseline = KeyboardLayout.LegendFontSize(PreviewKeyboardHeight / KeyboardLayout.Rows.Length,
            KeyboardLayout.MainColumnWeight(previewEmojiEnabled) / KeyboardLayout.UnitsPerRow(previewEmojiEnabled));
        int percent = (int)fontSize.Value;
        foreach (var key in sampleKeys)
        {
            KeyboardWindow.SetKeySpacing(key, (int)horizontal.Value, (int)vertical.Value, percent);
            KeyboardWindow.SetKeyLegendSize(key, baseline, percent);
        }
        error.Visibility = Visibility.Collapsed;
    }
}
