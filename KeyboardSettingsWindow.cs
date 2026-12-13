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
    static readonly Brush SuggestionStageSurface = SoftKeyPopupDesign.PracticeSurface;
    static readonly Brush SuggestionStageBorder = FrozenBrush(0xEC, 0xE9, 0xE1);
    static readonly Brush SelectedCardFill = FrozenBrush(0xEE, 0xF3, 0xF8);
    static readonly Brush SelectedBadgeBorder = FrozenBrush(0xB8, 0xCD, 0xE0);
    static readonly Brush MiniKeyIdleBorder = FrozenBrush(0xD5, 0xD0, 0xC6);
    static readonly Brush MiniEmojiFill = FrozenBrush(0xF5, 0xA6, 0x23);
    static readonly Brush SecondaryEnabledBadgeSurface = FrozenBrush(0xE7, 0xF1, 0xEB);
    static readonly Brush SecondaryEnabledBadgeText = FrozenBrush(0x27, 0x5A, 0x3F);
    static readonly Brush SecondaryDisabledBadgeSurface = FrozenBrush(0xEC, 0xE9, 0xE1);
    static readonly Brush SecondaryCardDivider = FrozenBrush(0xE6, 0xE2, 0xD9);
    static readonly Brush MiniModActiveSurface = FrozenBrush(0xE3, 0xEC, 0xF5);
    static readonly Brush MiniAltGrTargetSurface = FrozenBrush(0xF2, 0xF7, 0xFC);
    static readonly ControlTemplate SuggestionCardTemplate = CreateSuggestionCardTemplate();

    enum SecondaryPreviewLayer { Normal, Shift, AltGr }

    readonly record struct Choices(KeyboardLayoutSettings Layout, bool ApplyToSignIn, bool MenuAbove,
        WordSuggestionPlacement SuggestionPlacement, SecondaryKeyLegendsSettings SecondaryLegends,
        bool ShareSecondaryAtSignIn);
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
    readonly Border secondaryBadge = new()
    {
        CornerRadius = new CornerRadius(6),
        Padding = new Thickness(7, 2, 7, 2),
        VerticalAlignment = VerticalAlignment.Center
    };
    readonly TextBlock secondaryBadgeText = new() { FontSize = 11, FontWeight = FontWeights.SemiBold };
    readonly Border secondaryPreviewStage = new()
    {
        Background = SuggestionStageSurface, BorderBrush = SuggestionStageBorder, BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(8), Padding = new Thickness(10)
    };
    readonly TextBlock secondaryCaption = new()
    {
        FontSize = 12, Foreground = SoftKeyPopupDesign.SecondaryText, TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 8, 0, 0)
    };
    SecondaryPreviewLayer secondaryPreviewLayer;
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
        : this(settings, canApplyToSignIn, (layout, applyToSignIn, menuAbove, _, _, _) => save(layout, applyToSignIn, menuAbove))
    {
    }

    public KeyboardSettingsWindow(Settings settings, bool canApplyToSignIn,
        Func<KeyboardLayoutSettings, bool, bool, WordSuggestionPlacement, Task<bool>> save)
        : this(settings, canApplyToSignIn, (layout, applyToSignIn, menuAbove, placement, _, _) => save(layout, applyToSignIn, menuAbove, placement))
    {
    }

    public KeyboardSettingsWindow(Settings settings, bool canApplyToSignIn,
        Func<KeyboardLayoutSettings, bool, bool, WordSuggestionPlacement, SecondaryKeyLegendsSettings, bool, Task<bool>> save)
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

        // Flik 3: Sekundära tecken (Kompakta stilkort + SoftKey toggle-växlare)
        const string secondaryMainLabel = "Visa sekundära tecken på tangenterna";
        const string secondaryAltGrLabel = "Visa även AltGr-tecken (@ £ $ { [)";
        const string secondarySignInLabel = "Visa sekundära tecken vid Windows-inloggning";
        const string keyCornerGlyph =
            "M 3,4 H 17 Q 18.5,4 18.5,5.5 V 15 Q 18.5,16.5 17,16.5 H 3 Q 1.5,16.5 1.5,15 V 5.5 Q 1.5,4 3,4 Z " +
            "M 5.4,7.1 V 8.8 M 5.4,10.2 H 5.45 " +
            "M 9.6,12.8 C 9.6,11.6 10.6,11 11.7,11 C 12.7,11 13.5,11.6 13.5,12.4 C 13.5,13.2 12.4,13.7 11.3,14.2 L 9.6,14.9 H 13.6";

        var secondaryEnabled = SoftKeySettingsDesign.CheckOption(secondaryMainLabel,
            "Visar Shift-tecken (! \" # ?) i övre vänstra hörnet på siffer- och symboltangenter.",
            SoftKeySettingsDesign.Icon(keyCornerGlyph));
        secondaryEnabled.Focusable = false;
        secondaryEnabled.IsChecked = settings.SecondaryKeyLegendsEnabled;
        secondaryEnabled.Margin = new Thickness(0, 10, 0, 10);

        var styleOptions = new (string Name, string Detail, bool SlateAltGr, bool HighContrast)[]
        {
            ("Standard", "Skifferblå AltGr", true, false),
            ("Diskret", "Enhetlig varmgrå", false, false),
            ("Tydlig", "Hög kontrast", true, true)
        };
        var styleButtons = new List<(RadioButton Button, TextBlock AltGrCorner, bool SlateAltGr, bool HighContrast)>(3);
        var styleGrid = new UniformGrid { Columns = 3 };
        for (int i = 0; i < styleOptions.Length; i++)
        {
            var opt = styleOptions[i];
            Brush tlBrush = opt.HighContrast ? SoftKeyKeyDesign.CornerLegendHighContrast : SoftKeyKeyDesign.CornerLegendStandard;
            Brush brBrush = opt.SlateAltGr
                ? (opt.HighContrast ? SoftKeyKeyDesign.CornerLegendAltGrHighContrast : SoftKeyKeyDesign.CornerLegendAltGrStandard)
                : (opt.HighContrast ? SoftKeyKeyDesign.CornerLegendHighContrast : SoftKeyKeyDesign.CornerLegendMonoStandard);
            double cornerFont = opt.HighContrast ? 10.5 : 9.5;
            FontWeight cornerWeight = opt.HighContrast ? FontWeights.SemiBold : FontWeights.Normal;
            double mainFont = opt.HighContrast ? 12.0 : 12.5;
            var mainGlyph = new TextBlock
            {
                Text = "2", FontSize = mainFont, FontWeight = FontWeights.Bold,
                Foreground = SoftKeyPopupDesign.PrimaryText,
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(5.5, 0, 0, 1.0)
            };
            TextOptions.SetTextFormattingMode(mainGlyph, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(mainGlyph, TextRenderingMode.Grayscale);
            var shiftCorner = new TextBlock
            {
                Text = "\"", FontSize = cornerFont, FontWeight = cornerWeight, Foreground = tlBrush,
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(3.0, 0.0, 0, 0)
            };
            TextOptions.SetTextFormattingMode(shiftCorner, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(shiftCorner, TextRenderingMode.Grayscale);
            var altGrCorner = new TextBlock
            {
                Text = "@", FontSize = SoftKeyKeyDesign.AtCornerSize, FontWeight = FontWeights.SemiBold, Foreground = brBrush,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 1, 1)
            };
            TextOptions.SetTextFormattingMode(altGrCorner, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(altGrCorner, TextRenderingMode.Grayscale);
            var miniKey = new Border
            {
                Width = 36, Height = 32, CornerRadius = new CornerRadius(5.5),
                Background = SoftKeyPopupDesign.CardSurface, BorderBrush = MiniKeyIdleBorder,
                BorderThickness = new Thickness(1, 1, 1, 1.6), Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new Grid { ClipToBounds = true, Children = { shiftCorner, mainGlyph, altGrCorner } }
            };
            DockPanel.SetDock(miniKey, Dock.Left);
            var textStack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    new TextBlock { Text = opt.Name, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.PrimaryText },
                    new TextBlock { Text = opt.Detail, FontSize = 11, Foreground = SoftKeyPopupDesign.SecondaryText, Margin = new Thickness(0, 1, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis }
                }
            };
            var card = new RadioButton
            {
                GroupName = "SecondaryKeyLegendStyle",
                Content = new DockPanel { Children = { miniKey, textStack } },
                Padding = new Thickness(9, 7, 9, 7),
                MinHeight = 50,
                Margin = new Thickness(i == 0 ? 0 : 3, 0, i == 2 ? 0 : 3, 0),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Focusable = false,
                Template = SuggestionCardTemplate
            };
            AutomationProperties.SetName(card, opt.Name);
            AutomationProperties.SetHelpText(card, opt.Detail);
            styleButtons.Add((card, altGrCorner, opt.SlateAltGr, opt.HighContrast));
            styleGrid.Children.Add(card);
        }
        int initialStyleIndex = settings.SecondaryKeyLegendsHighContrast ? 2 : !settings.SecondaryAltGrSlateColor ? 1 : 0;
        styleButtons[initialStyleIndex].Button.IsChecked = true;

        var secondaryStyleHeading = SoftKeySettingsDesign.Heading("Stil på hörntecken");
        secondaryStyleHeading.Margin = new Thickness(2, 0, 0, 6);

        var secondaryAltGr = CreateInlineSwitch(secondaryAltGrLabel,
            "Visar tredjetecken i nedre högra hörnet, även € på e och µ på m.",
            settings.SecondaryAltGrLegendsEnabled);

        SoftKeyCheckBox secondarySignIn = null;
        if (canApplyToSignIn)
        {
            secondarySignIn = CreateInlineSwitch(secondarySignInLabel,
                "Använd samma inställningar även på låsskärmen och PIN-skärmen.",
                settings.ShareSecondaryKeyLegendsAtSignIn);
        }

        var secondaryOptionsList = new StackPanel { Children = { secondaryAltGr } };
        if (secondarySignIn != null)
        {
            secondaryOptionsList.Children.Add(SecondarySeparator());
            secondaryOptionsList.Children.Add(secondarySignIn);
        }
        var secondaryOptionsCard = SoftKeySettingsDesign.Card(secondaryOptionsList);
        secondaryOptionsCard.Padding = new Thickness(8, 6, 8, 6);
        secondaryOptionsCard.Margin = new Thickness(0, 10, 0, 0);

        var secondaryBackupNote = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(2, 9, 0, 0),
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
                    Text = "Följer Windows aktiva tangentbordslayout och ingår i Arkiv \u2192 Säkerhetskopia\u2026",
                    FontSize = 11.5, Foreground = SoftKeyPopupDesign.SecondaryText, VerticalAlignment = VerticalAlignment.Center
                }
            }
        };

        var secondarySubOptions = new StackPanel
        {
            Children = { secondaryStyleHeading, styleGrid, secondaryOptionsCard }
        };

        var secondarySettings = new StackPanel
        {
            Margin = new Thickness(0, 2, 0, 4),
            Children =
            {
                BuildSecondaryPreviewCard(),
                secondaryEnabled,
                secondarySubOptions,
                secondaryBackupNote
            }
        };

        // Flik 4: Övriga inställningar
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

        var tabs = SoftKeyTabDesign.Headers("Tangentbord", "Ordförslag", "Sekundära tecken", "Övriga inställningar");
        var keyboardPage = new ScrollViewer { Content = controls, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var suggestionsPage = new ScrollViewer
        {
            Content = suggestionsSettings, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Visibility = Visibility.Collapsed
        };
        var secondaryPage = new ScrollViewer
        {
            Content = secondarySettings, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Visibility = Visibility.Collapsed
        };
        var otherPage = new ScrollViewer
        {
            Content = otherSettings, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Visibility = Visibility.Collapsed
        };
        var pages = new Grid { Margin = new Thickness(0, 12, 0, 0), Children = { keyboardPage, suggestionsPage, secondaryPage, otherPage } };
        tabs.SelectedIndex = 0;
        AutomationProperties.SetLiveSetting(error, AutomationLiveSetting.Polite);
        UpdatePreview();
        RenderSuggestionsPreview(initialSuggestionPlacement);
        SecondaryKeyLegendsSettings CurrentSecondaryLegends()
        {
            bool slate = true, highContrast = false;
            foreach (var entry in styleButtons)
            {
                if (entry.Button.IsChecked == true)
                {
                    slate = entry.SlateAltGr;
                    highContrast = entry.HighContrast;
                    break;
                }
            }
            return new(secondaryEnabled.IsChecked == true, secondaryAltGr.IsChecked == true, slate, highContrast);
        }
        void RefreshSecondaryVisualState()
        {
            var current = CurrentSecondaryLegends();
            secondarySubOptions.IsEnabled = current.Enabled;
            secondarySubOptions.Opacity = current.Enabled ? 1.0 : 0.48;
            foreach (var entry in styleButtons)
                entry.AltGrCorner.Visibility = current.ShowAltGr ? Visibility.Visible : Visibility.Collapsed;
            RenderSecondaryPreview(current, () => RefreshSecondaryPreviewAfterLayerClick());
        }
        void RefreshSecondaryPreviewAfterLayerClick() =>
            RenderSecondaryPreview(CurrentSecondaryLegends(), RefreshSecondaryPreviewAfterLayerClick);
        RefreshSecondaryVisualState();

        var cancel = SoftKeyButtonDesign.Action("Avbryt");
        var apply = SoftKeyButtonDesign.Apply();
        var ok = SoftKeyButtonDesign.Action("OK", true);
        var applied = ReadChoices();
        bool signInPending = false;
        bool secondarySignInPending = false;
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
        foreach (var toggle in new[] { secondaryEnabled, secondaryAltGr })
        {
            toggle.Checked += SecondaryChoiceEdited;
            toggle.Unchecked += SecondaryChoiceEdited;
        }
        foreach (var entry in styleButtons)
            entry.Button.Checked += SecondaryChoiceEdited;
        if (secondarySignIn != null)
        {
            secondarySignIn.Checked += ChoiceEdited;
            secondarySignIn.Unchecked += ChoiceEdited;
        }
        RefreshApplyButton();

        WordSuggestionPlacement SelectedSuggestionPlacement()
        {
            foreach (var (placement, radio) in suggestionPlacements)
                if (radio.IsChecked == true) return placement;
            return WordSuggestionPlacement.Left;
        }

        Choices ReadChoices() => new(new KeyboardLayoutSettings((int)horizontal.Value, (int)vertical.Value, (int)fontSize.Value),
            signIn?.IsChecked == true, above.IsChecked == true, SelectedSuggestionPlacement(),
            CurrentSecondaryLegends(), secondarySignIn?.IsChecked == true);
        Choices ReadStoredChoices() => new(KeyboardLayoutSettings.From(settings),
            canApplyToSignIn && settings.ShareKeyboardLayoutAtSignIn, settings.MenuAboveDragKey,
            Enum.IsDefined(settings.WordSuggestionPlacement) ? settings.WordSuggestionPlacement : WordSuggestionPlacement.Left,
            SecondaryKeyLegendsSettings.From(settings),
            canApplyToSignIn && settings.ShareSecondaryKeyLegendsAtSignIn);
        bool HasChanges(Choices choices) => choices != applied
            || (signInPending && choices.ApplyToSignIn)
            || (secondarySignInPending && choices.ShareSecondaryAtSignIn);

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

        void SecondaryChoiceEdited(object sender, RoutedEventArgs args)
        {
            RefreshSecondaryVisualState();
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
            bool waitForSignIn = choices.ApplyToSignIn
                || (choices.ShareSecondaryAtSignIn && (choices.SecondaryLegends != applied.SecondaryLegends
                    || choices.ShareSecondaryAtSignIn != applied.ShareSecondaryAtSignIn
                    || secondarySignInPending));
            IsSaving = true;
            SetSaveControls(false);
            error.Visibility = Visibility.Collapsed;
            bool saved = false;
            KeyboardSettingsProgressWindow progress = null;
            try
            {
                progress = new KeyboardSettingsProgressWindow(this, waitForSignIn);
                progress.Show();
                await Dispatcher.Yield(DispatcherPriority.Background);
                if (closed) return;
                saved = await save(choices.Layout, choices.ApplyToSignIn, choices.MenuAbove,
                    choices.SuggestionPlacement, choices.SecondaryLegends, choices.ShareSecondaryAtSignIn);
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
                    secondarySignInPending = false;
                }
                else
                {
                    // A Windows sign-in save can fail after the desktop values were written.
                    var storedAfter = ReadStoredChoices();
                    if (storedAfter != storedBefore)
                    {
                        applied = storedAfter;
                        signInPending = storedAfter.ApplyToSignIn;
                        secondarySignInPending = storedAfter.ShareSecondaryAtSignIn;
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
            secondaryPage.Visibility = selected == 2 ? Visibility.Visible : Visibility.Collapsed;
            otherPage.Visibility = selected == 3 ? Visibility.Visible : Visibility.Collapsed;
            double newWidth = Math.Min(selected is 0 or 2 ? KeyboardPageWidth : OtherSettingsPageWidth, availableWidth);
            panel.Width = newWidth;
            cancel.Width = apply.Width = ok.Width = Math.Min(90, (newWidth - 44) / 3);

            SoftKeyTabDesign.ResizePage(pageViewport, pages, newWidth - contentInset, animate);
            SoftKeyTabDesign.AnimateSize(panel, WidthProperty, oldWidth, newWidth, animate);
        }
    }

    static SoftKeyCheckBox CreateInlineSwitch(string title, string detail, bool isChecked)
    {
        var text = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock
                {
                    Text = title, FontSize = 13, FontWeight = FontWeights.SemiBold,
                    Foreground = SoftKeyPopupDesign.PrimaryText, TextWrapping = TextWrapping.Wrap
                },
                new TextBlock
                {
                    Text = detail, FontSize = 11.5, Foreground = SoftKeyPopupDesign.SecondaryText,
                    TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1.5, 0, 0)
                }
            }
        };
        var row = SoftKeyCheckBox.InlineSwitch(text, horizontalPadding: 6, verticalPadding: 6);
        row.Focusable = false;
        row.IsChecked = isChecked;
        AutomationProperties.SetName(row, title);
        AutomationProperties.SetHelpText(row, detail);
        return row;
    }

    static Border SecondarySeparator() => SoftKeyPopupDesign.Separator(new Thickness(6, 4, 6, 4));

    Border BuildSecondaryPreviewCard()
    {
        secondaryBadge.Child = secondaryBadgeText;
        DockPanel.SetDock(secondaryBadge, Dock.Right);

        var header = new DockPanel
        {
            Margin = new Thickness(0, 0, 0, 8),
            Children =
            {
                secondaryBadge,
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
            Padding = new Thickness(12, 10, 12, 11),
            Child = new StackPanel { Children = { header, secondaryPreviewStage, secondaryCaption } }
        };
    }

    void RenderSecondaryPreview(SecondaryKeyLegendsSettings settings, Action refresh)
    {
        if (settings.Enabled)
        {
            secondaryBadge.Background = SecondaryEnabledBadgeSurface;
            secondaryBadgeText.Foreground = SecondaryEnabledBadgeText;
            secondaryBadgeText.Text = "Aktiv";
            secondaryCaption.Text = settings.ShowAltGr
                ? $"Shift visas uppe till vänster och AltGr {(settings.SlateAltGrColor ? "i skifferblått" : "i varmgrått")} nere till höger."
                : "Endast Shift-tecken visas uppe till vänster. AltGr-hörn är dolda.";
        }
        else
        {
            secondaryBadge.Background = SecondaryDisabledBadgeSurface;
            secondaryBadgeText.Foreground = SoftKeyPopupDesign.SecondaryText;
            secondaryBadgeText.Text = "Avstängd";
            secondaryCaption.Text = "Endast huvudtecknet visas på tangenterna när inställningen är av.";
        }

        secondaryPreviewStage.Child = BuildSecondaryMiniWindow(settings, refresh);
    }

    Border BuildSecondaryMiniWindow(SecondaryKeyLegendsSettings settings, Action refresh)
    {
        var titleHint = new TextBlock
        {
            Text = "Klicka på Shift eller AltGr",
            FontSize = 10,
            Foreground = SoftKeyPopupDesign.SecondaryText,
            VerticalAlignment = VerticalAlignment.Center
        };
        DockPanel.SetDock(titleHint, Dock.Right);

        var titleBar = new Border
        {
            Height = 20,
            Background = SoftKeyPopupDesign.TitleBarSurface,
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(0, 0, 0, 1),
            CornerRadius = new CornerRadius(8, 8, 0, 0),
            Padding = new Thickness(8, 0, 8, 0),
            Child = new DockPanel
            {
                Children =
                {
                    titleHint,
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        VerticalAlignment = VerticalAlignment.Center,
                        Children =
                        {
                            new Border
                            {
                                Width = 6, Height = 6, CornerRadius = new CornerRadius(1.5),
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
                }
            }
        };

        Brush tlBrush = settings.HighContrast ? SoftKeyKeyDesign.CornerLegendHighContrast : SoftKeyKeyDesign.CornerLegendStandard;
        Brush brBrush = settings.SlateAltGrColor
            ? (settings.HighContrast ? SoftKeyKeyDesign.CornerLegendAltGrHighContrast : SoftKeyKeyDesign.CornerLegendAltGrStandard)
            : (settings.HighContrast ? SoftKeyKeyDesign.CornerLegendHighContrast : SoftKeyKeyDesign.CornerLegendMonoStandard);
        double cornerFont = settings.HighContrast ? 11.0 : 10.0;
        FontWeight cornerWeight = settings.HighContrast ? FontWeights.SemiBold : FontWeights.Normal;
        double mainFont = settings.HighContrast ? 12.0 : 12.5;

        Grid BuildMiniRow((string Base, string Shift, string AltGr, bool IsLetter, string Mod)[] keys)
        {
            var grid = new Grid();
            for (int i = 0; i < keys.Length; i++)
            {
                if (i > 0) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3) });
                grid.ColumnDefinitions.Add(new ColumnDefinition
                {
                    Width = new GridLength(keys[i].Mod != null ? 1.45 : 1.0, GridUnitType.Star)
                });
            }

            for (int i = 0; i < keys.Length; i++)
            {
                var k = keys[i];
                UIElement tile;
                if (k.Mod != null)
                {
                    bool active = (k.Mod == "Shift" && secondaryPreviewLayer == SecondaryPreviewLayer.Shift)
                        || (k.Mod == "AltGr" && secondaryPreviewLayer == SecondaryPreviewLayer.AltGr);
                    var modBtn = new Button
                    {
                        Height = 32,
                        Focusable = false,
                        Padding = new Thickness(0),
                        Cursor = Cursors.Hand,
                        Background = active ? MiniModActiveSurface : SoftKeyPopupDesign.TitleBarSurface,
                        BorderBrush = active ? SoftKeyPopupDesign.Accent : MiniKeyIdleBorder,
                        BorderThickness = new Thickness(1, 1, 1, 1.8),
                        Foreground = active ? SoftKeyPopupDesign.ActionText : SoftKeyPopupDesign.SecondaryText,
                        Content = new TextBlock { Text = k.Base, FontSize = 10.5, FontWeight = FontWeights.SemiBold }
                    };
                    string targetMod = k.Mod;
                    modBtn.Click += (_, _) =>
                    {
                        var clicked = targetMod == "Shift" ? SecondaryPreviewLayer.Shift : SecondaryPreviewLayer.AltGr;
                        secondaryPreviewLayer = secondaryPreviewLayer == clicked ? SecondaryPreviewLayer.Normal : clicked;
                        refresh();
                    };
                    tile = modBtn;
                }
                else
                {
                    string main = k.Base, tl = null, br = null;
                    bool altHit = false;
                    if (secondaryPreviewLayer == SecondaryPreviewLayer.Shift)
                    {
                        main = k.Shift ?? k.Base;
                        if (settings.Enabled && !k.IsLetter)
                        {
                            tl = k.Base;
                            if (settings.ShowAltGr) br = k.AltGr;
                        }
                    }
                    else if (secondaryPreviewLayer == SecondaryPreviewLayer.AltGr)
                    {
                        if (!string.IsNullOrEmpty(k.AltGr))
                        {
                            main = k.AltGr;
                            altHit = true;
                            if (settings.Enabled) tl = k.Base;
                        }
                        else if (settings.Enabled && !k.IsLetter)
                        {
                            tl = k.Shift;
                        }
                    }
                    else if (settings.Enabled)
                    {
                        if (!k.IsLetter) tl = k.Shift;
                        if (settings.ShowAltGr) br = k.AltGr;
                    }

                    bool bothCorners = tl != null && br != null;
                    bool shiftOnly = tl != null && br == null;
                    bool altGrOnly = tl == null && br != null;
                    var capGrid = new Grid { ClipToBounds = true };
                    if (tl != null)
                    {
                        var tlTb = new TextBlock
                        {
                            Text = tl, FontSize = cornerFont, FontWeight = cornerWeight, Foreground = tlBrush,
                            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
                            Margin = new Thickness(3.5, 0.0, 0, 0)
                        };
                        TextOptions.SetTextFormattingMode(tlTb, TextFormattingMode.Display);
                        TextOptions.SetTextRenderingMode(tlTb, TextRenderingMode.Grayscale);
                        capGrid.Children.Add(tlTb);
                    }
                    double previewMainSize = bothCorners ? mainFont
                        : shiftOnly ? (settings.HighContrast ? 12.5 : 13.0)
                        : 13.5;
                    var mainTb = new TextBlock
                    {
                        Text = main, FontSize = previewMainSize, FontWeight = FontWeights.Bold,
                        Foreground = altHit ? SoftKeyPopupDesign.ActionText : SoftKeyPopupDesign.PrimaryText,
                        HorizontalAlignment = bothCorners ? HorizontalAlignment.Left : HorizontalAlignment.Center,
                        VerticalAlignment = (bothCorners || shiftOnly) ? VerticalAlignment.Bottom : VerticalAlignment.Center
                    };
                    if (main is "<" or ">" or "/" or "\\")
                    {
                        TextOptions.SetTextFormattingMode(mainTb, TextFormattingMode.Ideal);
                        TextOptions.SetTextRenderingMode(mainTb, TextRenderingMode.Grayscale);
                    }
                    else
                    {
                        TextOptions.SetTextFormattingMode(mainTb, TextFormattingMode.Display);
                        TextOptions.SetTextRenderingMode(mainTb, TextRenderingMode.Grayscale);
                    }
                    if (bothCorners)
                        mainTb.Margin = new Thickness(5.5, 0, 0, 1.0);
                    else if (shiftOnly)
                        mainTb.Margin = new Thickness(0, 0, 0, 1.0);
                    else if (altGrOnly)
                        mainTb.RenderTransform = new TranslateTransform(-1.5, -1.0);
                    capGrid.Children.Add(mainTb);
                    if (br != null)
                    {
                        var brTb = new TextBlock
                        {
                            Text = br, FontSize = br == "@" ? SoftKeyKeyDesign.AtCornerSize : cornerFont,
                            FontWeight = br == "@" ? FontWeights.SemiBold : cornerWeight, Foreground = brBrush,
                            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
                            Margin = new Thickness(0, 0, br == "@" ? 1 : 3, 1)
                        };
                        TextOptions.SetTextFormattingMode(brTb, TextFormattingMode.Display);
                        TextOptions.SetTextRenderingMode(brTb, TextRenderingMode.Grayscale);
                        capGrid.Children.Add(brTb);
                    }
                    tile = new Border
                    {
                        Height = 32,
                        CornerRadius = new CornerRadius(5.5),
                        Background = altHit ? MiniAltGrTargetSurface : SoftKeyPopupDesign.CardSurface,
                        BorderBrush = altHit ? SoftKeyPopupDesign.ActionBorder : MiniKeyIdleBorder,
                        BorderThickness = new Thickness(1, 1, 1, 1.8),
                        Child = capGrid
                    };
                }
                Grid.SetColumn(tile, i * 2);
                grid.Children.Add(tile);
            }
            return grid;
        }

        var row1 = BuildMiniRow(new (string, string, string, bool, string)[]
        {
            ("1", "!", null, false, null),
            ("2", "\"", "@", false, null),
            ("3", "#", "£", false, null),
            ("4", "¤", "$", false, null),
            ("7", "/", "{", false, null),
            ("8", "(", "[", false, null),
            ("9", ")", "]", false, null),
            ("0", "=", "}", false, null)
        });
        var row2 = BuildMiniRow(new (string, string, string, bool, string)[]
        {
            ("Shift", null, null, false, "Shift"),
            ("<", ">", "|", false, null),
            ("e", "E", "€", true, null),
            ("m", "M", "µ", true, null),
            (",", ";", null, false, null),
            (".", ":", null, false, null),
            ("-", "_", null, false, null),
            ("AltGr", null, null, false, "AltGr")
        });
        row2.Margin = new Thickness(0, 3, 0, 0);

        var tray = new Border
        {
            Background = SoftKeyKeyDesign.TraySurface,
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7),
            Margin = new Thickness(6),
            Padding = new Thickness(5),
            Child = new StackPanel { Children = { row1, row2 } }
        };

        var layerLabel = secondaryPreviewLayer switch
        {
            SecondaryPreviewLayer.Shift => "Shift aktivt",
            SecondaryPreviewLayer.AltGr => "AltGr aktivt",
            _ => "Normalläge"
        };
        var statusLayer = new TextBlock
        {
            Text = layerLabel, FontSize = 10, Foreground = SoftKeyPopupDesign.SecondaryText,
            VerticalAlignment = VerticalAlignment.Center
        };
        DockPanel.SetDock(statusLayer, Dock.Right);
        var statusRow = new Border
        {
            BorderBrush = SoftKeyKeyDesign.MutedDivider,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(8, 3, 8, 3),
            Child = new DockPanel
            {
                Children =
                {
                    statusLayer,
                    new StackPanel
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
                                Text = "Redo", FontSize = 10, FontWeight = FontWeights.SemiBold,
                                Foreground = SoftKeyPopupDesign.SecondaryText, VerticalAlignment = VerticalAlignment.Center
                            }
                        }
                    }
                }
            }
        };

        return new Border
        {
            Width = 436,
            Background = SoftKeyPopupDesign.DialogSurface,
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            HorizontalAlignment = HorizontalAlignment.Center,
            Effect = new DropShadowEffect
            {
                Color = ((SolidColorBrush)SoftKeyPopupDesign.PrimaryText).Color,
                Opacity = 0.10, BlurRadius = 12, ShadowDepth = 2, Direction = 270
            },
            Child = new StackPanel { Children = { titleBar, tray, statusRow } }
        };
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
