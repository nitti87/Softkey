using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

sealed class DragKeySettingsWindow : Window
{
    const double DialogWidth = 512;
    const string NormalGridGlyph = "M 3.5,4 H 8.5 Q 9.2,4 9.2,4.7 V 9.7 Q 9.2,10.4 8.5,10.4 H 3.5 Q 2.8,10.4 2.8,9.7 V 4.7 Q 2.8,4 3.5,4 Z " +
        "M 11.5,4 H 16.5 Q 17.2,4 17.2,4.7 V 9.7 Q 17.2,10.4 16.5,10.4 H 11.5 Q 10.8,10.4 10.8,9.7 V 4.7 Q 10.8,4 11.5,4 Z " +
        "M 3.2,13.5 H 16.8";
    const string SmallGridGlyph = "M 4.5,5.5 H 8.5 Q 9.1,5.5 9.1,6.1 V 10.1 Q 9.1,10.7 8.5,10.7 H 4.5 Q 3.9,10.7 3.9,10.1 V 6.1 Q 3.9,5.5 4.5,5.5 Z " +
        "M 11.5,5.5 H 15.5 Q 16.1,5.5 16.1,6.1 V 10.1 Q 16.1,10.7 15.5,10.7 H 11.5 Q 10.9,10.7 10.9,10.1 V 6.1 Q 10.9,5.5 11.5,5.5 Z " +
        "M 4.5,13.2 H 15.5";
    const string ShieldCheckOutline = "M 8,1.5 L 13.5,3.7 V 8.1 C 13.5,11.4 11.1,13.7 8,14.7 C 4.9,13.7 2.5,11.4 2.5,8.1 V 3.7 Z M 5.6,8.3 L 7.2,9.9 L 10.6,6.5";
    const string DragMoveArrowOutline = "M 8,1.8 V 14.2 M 1.8,8 H 14.2 " +
        "M 8,1.8 L 6,3.8 M 8,1.8 L 10,3.8 M 8,14.2 L 6,12.2 M 8,14.2 L 10,12.2 " +
        "M 1.8,8 L 3.8,6 M 1.8,8 L 3.8,10 M 14.2,8 L 12.2,6 M 14.2,8 L 12.2,10";

    static readonly Brush StageSurface = SoftKeyPopupDesign.PracticeSurface;
    static readonly Brush StageBorder = FrozenBrush(0xEC, 0xE9, 0xE1);
    static readonly Brush SelectedCardFill = FrozenBrush(0xEE, 0xF3, 0xF8);
    static readonly Brush PresetIdleSurface = FrozenBrush(0xEC, 0xE8, 0xDF);
    static readonly Brush InactiveDiagramBrush = FrozenBrush(0x5C, 0x58, 0x50);
    static readonly Brush ClickLegendBrush = FrozenBrush(0xE8, 0xB1, 0x2B);
    static readonly Brush DragLegendBrush = FrozenBrush(0xC9, 0x3F, 0x32);
    static readonly Brush GripDotBrush = FrozenBrush(0x9A, 0x95, 0x8C);
    static readonly Brush SplitHighlightFill = FrozenBrush(0xD6, 0xE3, 0xEE);
    static readonly ControlTemplate PlacementCardTemplate = CreatePlacementCardTemplate();
    static readonly ControlTemplate PreviewKeyTemplate = CreatePreviewKeyTemplate();

    readonly record struct PreviewButtonInfo(DragKeySymbol Symbol, string Name, string Description,
        bool WindowGroup = false, bool DockedOnly = false);
    static readonly PreviewButtonInfo[] PreviewCatalog =
    {
        new(DragKeySymbol.AutoClick, "AutoClick", "Pausar eller återupptar autoklick."),
        new(DragKeySymbol.RightClick, "Högerklick", "Nästa vilopunkt utför ett högerklick."),
        new(DragKeySymbol.DoubleClick, "Dubbelklick", "Nästa vilopunkt utför ett dubbelklick."),
        new(DragKeySymbol.LeftDrag, DragKeyWindow.LeftDragLabel, "Håller ned vänster musknapp tills du vilar igen."),
        new(DragKeySymbol.RightDrag, DragKeyWindow.RightDragLabel, "Håller ned höger musknapp tills du vilar igen."),
        new(DragKeySymbol.MiddleDrag, DragKeyWindow.MiddleDragLabel, "Håller ned mushjulet som en knapp tills du vilar igen."),
        new(DragKeySymbol.Keyboard, "Dölj / visa tangentbordet", "Fäller ihop tangentbordet och lämnar DragKey framme.", WindowGroup: true),
        new(DragKeySymbol.WindowHeader, "Dölj / visa titelrad", "Sparar skärmhöjd genom att dölja tangentbordets titelrad.", WindowGroup: true),
        new(DragKeySymbol.KeyboardToTop, "Flytta tangentbordet", "Växlar snabbt mellan skärmens överkant och nederkant.", WindowGroup: true),
        new(DragKeySymbol.Undock, "Avdocka DragKey", "Lossar panelen från tangentbordet så den kan flyttas fritt.", WindowGroup: true, DockedOnly: true),
        new(DragKeySymbol.Power, "Stäng SoftKey", "Öppnar bekräftelserutan för att avsluta SoftKey.", WindowGroup: true)
    };

    readonly TabControl tabs = SoftKeyTabDesign.Headers("Placering", "Panel & knappar", "Mellanrum");
    readonly TextBlock previewBadgeText = new() { FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.PrimaryText };
    readonly Border previewStage = new()
    {
        Background = StageSurface, BorderBrush = StageBorder, BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 12, 10, 12),
        MinHeight = 140, Margin = new Thickness(0, 8, 0, 8)
    };
    readonly TextBlock inspectReadout = new()
    {
        FontSize = 12, Foreground = SoftKeyPopupDesign.SecondaryText,
        TextWrapping = TextWrapping.Wrap, MinHeight = 18
    };
    DragKeySymbol? inspectedSymbol;
    bool highlightGroupGap;
    DragKeyPlacement lastPlacement;
    bool lastRight, lastMiddle, lastSmall;
    int lastButtonGap, lastGroupGap;

    static Brush FrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    public DragKeySettingsWindow(Settings settings, Func<bool, bool, bool, Task<bool>> save)
        : this(settings, (_, right, middle, small, _, _) => save(right, middle, small))
    {
    }

    public DragKeySettingsWindow(Settings settings, Func<DragKeyPlacement, bool, bool, bool, int, int, Task<bool>> save)
    {
        Title = "DragKey";
        ShowActivated = ShowInTaskbar = false;
        Topmost = settings.AlwaysOnTop;
        SourceInitialized += (_, _) => Native.NoActivate(new WindowInteropHelper(this).Handle);

        var placements = new Dictionary<DragKeyPlacement, RadioButton>
        {
            [DragKeyPlacement.Top] = PlacementOption(DragKeyPlacement.Top, "Ovanför"),
            [DragKeyPlacement.Bottom] = PlacementOption(DragKeyPlacement.Bottom, "Nedanför"),
            [DragKeyPlacement.Left] = PlacementOption(DragKeyPlacement.Left, "Vänster"),
            [DragKeyPlacement.Right] = PlacementOption(DragKeyPlacement.Right, "Höger"),
            [DragKeyPlacement.Floating] = PlacementOption(DragKeyPlacement.Floating, "Fristående")
        };
        var initialPlacement = Enum.IsDefined(settings.DragKeyPlacement) ? settings.DragKeyPlacement : DragKeyPlacement.Top;
        placements[initialPlacement].IsChecked = true;

        var placementRow1 = new UniformGrid { Columns = 2, Margin = new Thickness(0, 0, 0, 6) };
        foreach (var placement in new[] { DragKeyPlacement.Top, DragKeyPlacement.Bottom })
            placementRow1.Children.Add(placements[placement]);

        var placementRow2 = new UniformGrid { Columns = 3 };
        foreach (var placement in new[] { DragKeyPlacement.Left, DragKeyPlacement.Right, DragKeyPlacement.Floating })
            placementRow2.Children.Add(placements[placement]);
        placementRow2.SizeChanged += (_, e) =>
        {
            if (e.WidthChanged) placementRow2.Columns = e.NewSize.Width < 360 ? 2 : 3;
        };

        var placementPage = new StackPanel
        {
            Children =
            {
                SectionHeading("Placering runt tangentbordet", new Thickness(2, 0, 0, 7)),
                placementRow1,
                placementRow2,
                BuildDragHintStrip()
            }
        };

        var normalSize = SoftKeySettingsDesign.RadioOption("DragKeySize", "Normal", "Standardstorlek",
            SoftKeySettingsDesign.Icon(NormalGridGlyph));
        var smallSize = SoftKeySettingsDesign.RadioOption("DragKeySize", "Liten", "15 % mindre och tätare",
            SoftKeySettingsDesign.Icon(SmallGridGlyph));
        normalSize.Focusable = smallSize.Focusable = false;
        normalSize.MinHeight = smallSize.MinHeight = 58;
        normalSize.Padding = smallSize.Padding = new Thickness(12, 8, 12, 8);
        normalSize.IsChecked = !settings.SmallDragKeyIcons;
        smallSize.IsChecked = settings.SmallDragKeyIcons;

        var sizeGrid = new UniformGrid { Columns = 2, Children = { normalSize, smallSize } };
        void ArrangeSizeColumns(bool stack)
        {
            sizeGrid.Columns = stack ? 1 : 2;
            normalSize.Margin = stack ? new Thickness(0, 0, 0, 8) : new Thickness(0, 0, 5, 0);
            smallSize.Margin = stack ? new Thickness(0) : new Thickness(5, 0, 0, 0);
        }
        ArrangeSizeColumns(false);
        sizeGrid.SizeChanged += (_, e) =>
        {
            if (e.WidthChanged) ArrangeSizeColumns(e.NewSize.Width < 360);
        };

        var rightDrag = Option(DragKeyWindow.RightDragLabel, "Håller ned höger musknapp.", DragKeySymbol.RightDrag);
        var middleDrag = Option(DragKeyWindow.MiddleDragLabel, "Håller ned mushjulet som en knapp.", DragKeySymbol.MiddleDrag);
        rightDrag.IsChecked = settings.RightDragEnabled;
        middleDrag.IsChecked = settings.MiddleDragEnabled;
        rightDrag.Focusable = middleDrag.Focusable = false;
        rightDrag.MinHeight = middleDrag.MinHeight = 58;
        rightDrag.Padding = middleDrag.Padding = new Thickness(12, 8, 13, 8);
        rightDrag.Margin = new Thickness(0, 0, 0, 8);

        var panelPage = new StackPanel
        {
            Visibility = Visibility.Collapsed,
            Children =
            {
                SectionHeading("Panelstorlek", new Thickness(2, 0, 0, 7)),
                sizeGrid,
                SectionHeading("Extra dragknappar", new Thickness(2, 11, 0, 7)),
                rightDrag,
                middleDrag,
                BuildSyncInfoStrip()
            }
        };

        int initialButtonGap = Math.Clamp(settings.DragKeyButtonGap, Settings.MinDragKeyButtonGap, Settings.MaxDragKeyButtonGap);
        int initialGroupGap = Math.Clamp(settings.DragKeyGroupGap, Settings.MinDragKeyGroupGap, Settings.MaxDragKeyGroupGap);

        var buttonGapSlider = new Slider { Focusable = false };
        var buttonGapControl = BuildGapControl(
            title: "Mellanrum mellan knappar",
            subtitle: "Justerar luften mellan varje knapp på hela panelen.",
            slider: buttonGapSlider,
            value: initialButtonGap,
            minimum: Settings.MinDragKeyButtonGap,
            maximum: Settings.MaxDragKeyButtonGap,
            zeroLabel: "0 px",
            presets: new[] { ("Tätt · 2 px", 2), ("Standard · 4 px", 4), ("Luftigt · 8 px", 8) },
            out var refreshButtonGapControl);

        var groupGapSlider = new Slider { Focusable = false };
        var groupGapControl = BuildGapControl(
            title: "Mellanrum mellan knappgrupper",
            subtitle: "Extra luft mellan musknapparna och tangentbords-/fönsterknapparna.",
            slider: groupGapSlider,
            value: initialGroupGap,
            minimum: Settings.MinDragKeyGroupGap,
            maximum: Settings.MaxDragKeyGroupGap,
            zeroLabel: "Av",
            presets: new[] { ("Av · 0 px", 0), ("Standard · 6 px", 6), ("Brett · 14 px", 14) },
            out var refreshGroupGapControl);

        var sideSplitHint = new Border
        {
            Background = StageSurface, BorderBrush = StageBorder, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7), Padding = new Thickness(10, 6, 10, 6),
            Margin = new Thickness(0, 10, 0, 0), Visibility = Visibility.Collapsed,
            Child = new TextBlock
            {
                Text = "Gruppmellanrummet visas i liggande panel (Ovanför, Nedanför eller Fristående).",
                FontSize = 11.5, Foreground = SoftKeyPopupDesign.SecondaryText, TextWrapping = TextWrapping.Wrap
            }
        };

        var groupGapSection = new StackPanel { Background = Brushes.Transparent, Children = { groupGapControl, sideSplitHint } };
        groupGapSection.MouseEnter += (_, _) => { highlightGroupGap = true; RefreshPreviewOnly(); };
        groupGapSection.MouseLeave += (_, _) => { highlightGroupGap = false; RefreshPreviewOnly(); };

        var spacingCard = SoftKeySettingsDesign.Card(new StackPanel
        {
            Children =
            {
                buttonGapControl,
                SoftKeyPopupDesign.Separator(new Thickness(0, 13, 0, 12)),
                groupGapSection
            }
        });
        spacingCard.Padding = new Thickness(14, 13, 14, 13);

        var spacingPage = new StackPanel
        {
            Visibility = Visibility.Collapsed,
            Children = { spacingCard }
        };

        tabs.SelectedIndex = 0;
        tabs.Margin = new Thickness(0, 11, 0, 10);
        var tabPages = new Grid { Children = { placementPage, panelPage, spacingPage } };
        var tabViewport = new StackPanel { ClipToBounds = true, Children = { tabPages } };
        var scroll = new ScrollViewer
        {
            Content = tabViewport,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };

        var message = new TextBlock
        {
            Foreground = SoftKeyPopupDesign.ErrorText, FontSize = 12,
            Margin = new Thickness(2, 10, 2, 0), Visibility = Visibility.Collapsed,
            TextWrapping = TextWrapping.Wrap
        };
        AutomationProperties.SetLiveSetting(message, AutomationLiveSetting.Polite);

        var previewCard = BuildPreviewCard();
        var bodyStack = new StackPanel { Children = { previewCard, tabs, scroll, message } };

        var cancel = SoftKeyButtonDesign.Action("Avbryt");
        var apply = SoftKeyButtonDesign.Apply();
        var ok = SoftKeyButtonDesign.Action("OK", true);
        cancel.Focusable = apply.Focusable = ok.Focusable = false;
        cancel.IsCancel = ok.IsDefault = true;
        cancel.Click += (_, _) => Close();
        bool saving = false, closed = false, signInPending = false;
        Closing += (_, e) => { if (saving && Owner?.IsVisible == true) e.Cancel = true; };
        Closed += (_, _) => closed = true;
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape || saving) return;
            e.Handled = true;
            Close();
        };

        (DragKeyPlacement Placement, bool Right, bool Middle, bool Small, int ButtonGap, int GroupGap) ReadChoices()
        {
            var placement = placements.FirstOrDefault(p => p.Value.IsChecked == true).Key;
            if (!placements.TryGetValue(placement, out var chosen) || chosen.IsChecked != true)
                placement = DragKeyPlacement.Top;
            return (placement, rightDrag.IsChecked == true, middleDrag.IsChecked == true,
                smallSize.IsChecked == true, (int)buttonGapSlider.Value, (int)groupGapSlider.Value);
        }

        (DragKeyPlacement Placement, bool Right, bool Middle, bool Small, int ButtonGap, int GroupGap) StoredChoices()
            => (Enum.IsDefined(settings.DragKeyPlacement) ? settings.DragKeyPlacement : DragKeyPlacement.Top,
                settings.RightDragEnabled, settings.MiddleDragEnabled, settings.SmallDragKeyIcons,
                Math.Clamp(settings.DragKeyButtonGap, Settings.MinDragKeyButtonGap, Settings.MaxDragKeyButtonGap),
                Math.Clamp(settings.DragKeyGroupGap, Settings.MinDragKeyGroupGap, Settings.MaxDragKeyGroupGap));

        bool HasChanges() => signInPending || ReadChoices() != StoredChoices();
        void RefreshApplyButton() => SoftKeyButtonDesign.SetApplyState(apply, HasChanges(), saving);
        void RefreshAll()
        {
            var choices = ReadChoices();
            sideSplitHint.Visibility = choices.Placement is DragKeyPlacement.Left or DragKeyPlacement.Right
                ? Visibility.Visible : Visibility.Collapsed;
            refreshButtonGapControl();
            refreshGroupGapControl();
            RenderPreview(choices.Placement, choices.Right, choices.Middle, choices.Small, choices.ButtonGap, choices.GroupGap);
            RefreshApplyButton();
        }

        foreach (var control in placements.Values.Cast<ToggleButton>()
            .Concat(new ToggleButton[] { rightDrag, middleDrag, normalSize, smallSize }))
        {
            control.Checked += (_, _) => RefreshAll();
            control.Unchecked += (_, _) => RefreshAll();
        }
        buttonGapSlider.ValueChanged += (_, _) => RefreshAll();
        groupGapSlider.ValueChanged += (_, _) => RefreshAll();

        tabs.SelectionChanged += (_, e) =>
        {
            if (e.Source != tabs) return;
            int index = tabs.SelectedIndex;
            placementPage.Visibility = index == 0 ? Visibility.Visible : Visibility.Collapsed;
            panelPage.Visibility = index == 1 ? Visibility.Visible : Visibility.Collapsed;
            spacingPage.Visibility = index == 2 ? Visibility.Visible : Visibility.Collapsed;
            scroll.ScrollToTop();
            SoftKeyTabDesign.ResizePage(tabViewport, tabPages, Math.Max(240, scroll.ViewportWidth), animate: IsLoaded);
        };

        apply.Click += async (_, _) => await SaveAsync(false);
        ok.Click += async (_, _) => await SaveAsync(true);

        async Task SaveAsync(bool closeAfterSave)
        {
            if (saving) return;
            if (!HasChanges())
            {
                if (closeAfterSave) Close();
                return;
            }
            var choices = ReadChoices();
            var previous = StoredChoices();
            saving = true;
            message.Visibility = Visibility.Collapsed;
            cancel.IsEnabled = ok.IsEnabled = bodyStack.IsEnabled = false;
            RefreshApplyButton();
            bool saved = false;
            try
            {
                saved = await save(choices.Placement, choices.Right, choices.Middle, choices.Small,
                    choices.ButtonGap, choices.GroupGap);
                if (!saved) message.Text = "Kunde inte spara inställningarna. Försök igen.";
            }
            catch (InvalidOperationException ex) { message.Text = ex.Message; }
            finally
            {
                saving = false;
                // Desktop settings can be saved before Windows accepts the sign-in setting.
                signInPending = !saved && (signInPending || StoredChoices() != previous);
                if (!closed)
                {
                    cancel.IsEnabled = ok.IsEnabled = bodyStack.IsEnabled = true;
                    RefreshAll();
                }
            }
            if (closed) return;
            if (!saved) message.Visibility = Visibility.Visible;
            else if (closeAfterSave) Close();
        }

        var panel = SoftKeyPopupDesign.Sections(DialogWidth, bodyStack, SoftKeyButtonDesign.Row(cancel, apply, ok));
        Content = SoftKeyPopupDesign.Frame(Title, panel, Close, () => { if (!saving) DragMove(); },
            SoftKeyPopupDesign.TitleIcon(KeyboardWindow.DragKeyMenuIcon));
        SoftKeyPopupDesign.ConfigureWindow(this, available =>
        {
            panel.Width = Math.Min(DialogWidth, Math.Max(300, available.Width - 20));
            scroll.MaxHeight = Math.Max(140, available.Height - 430);
            foreach (var action in new[] { cancel, apply, ok })
                action.Width = Math.Min(90, (panel.Width - 44) / 3);
        });
        SoftKeyPopupDesign.KeepResizeInWorkArea(this);

        RefreshAll();
    }

    void RefreshPreviewOnly()
        => RenderPreview(lastPlacement, lastRight, lastMiddle, lastSmall, lastButtonGap, lastGroupGap);

    static TextBlock SectionHeading(string label, Thickness margin)
    {
        var heading = SoftKeySettingsDesign.Heading(label);
        heading.Margin = margin;
        return heading;
    }

    static FrameworkElement BuildGapControl(string title, string subtitle, Slider slider, int value,
        int minimum, int maximum, string zeroLabel, (string Label, int Value)[] presets, out Action refresh)
    {
        SoftKeySettingsDesign.ConfigureSlider(slider, title, value, minimum, maximum, 1);

        var pillText = new TextBlock
        {
            FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.ActionText,
            TextAlignment = TextAlignment.Center
        };
        var pill = new Border
        {
            MinWidth = 48, CornerRadius = new CornerRadius(8), Padding = new Thickness(9, 2, 9, 2),
            Background = SoftKeyPopupDesign.FieldSelected, BorderBrush = SoftKeyPopupDesign.ActionBorder,
            BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Top, Child = pillText
        };
        DockPanel.SetDock(pill, Dock.Right);

        var headerText = new StackPanel
        {
            Margin = new Thickness(0, 0, 10, 0),
            Children =
            {
                new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.PrimaryText },
                new TextBlock { Text = subtitle, FontSize = 11.5, Foreground = SoftKeyPopupDesign.SecondaryText, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1, 0, 0) }
            }
        };
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 8), Children = { pill, headerText } };

        var stepDown = SoftKeySettingsDesign.CreateStepButton("−", "Minska " + title.ToLowerInvariant(), () => slider.Value -= 1);
        var stepUp = SoftKeySettingsDesign.CreateStepButton("+", "Öka " + title.ToLowerInvariant(), () => slider.Value += 1);
        stepDown.Focusable = stepUp.Focusable = false;
        DockPanel.SetDock(stepDown, Dock.Left);
        DockPanel.SetDock(stepUp, Dock.Right);
        slider.Margin = new Thickness(8, 0, 8, 0);
        var rail = new DockPanel { Margin = new Thickness(0, 0, 0, 8), Children = { stepDown, stepUp, slider } };

        var presetGrid = new UniformGrid { Columns = presets.Length };
        var presetButtons = new List<(Button Button, int Value)>();
        for (int i = 0; i < presets.Length; i++)
        {
            var (label, presetValue) = presets[i];
            var button = CreatePresetPill(label, () => slider.Value = presetValue);
            button.Margin = new Thickness(i == 0 ? 0 : 4, 0, i == presets.Length - 1 ? 0 : 4, 0);
            presetButtons.Add((button, presetValue));
            presetGrid.Children.Add(button);
        }

        refresh = () =>
        {
            int current = (int)slider.Value;
            pillText.Text = current == 0 ? zeroLabel : $"{current} px";
            stepDown.IsEnabled = slider.Value > slider.Minimum;
            stepUp.IsEnabled = slider.Value < slider.Maximum;
            stepDown.Opacity = stepDown.IsEnabled ? 1 : 0.45;
            stepUp.Opacity = stepUp.IsEnabled ? 1 : 0.45;
            foreach (var (button, presetValue) in presetButtons)
            {
                bool active = current == presetValue;
                button.Tag = active;
                button.Background = active ? SoftKeyPopupDesign.FieldSelected : PresetIdleSurface;
                button.BorderBrush = active ? SoftKeyPopupDesign.Accent : SoftKeyPopupDesign.CardBorder;
                button.Foreground = active ? SoftKeyPopupDesign.ActionText : SoftKeyPopupDesign.PrimaryText;
                button.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
            }
        };
        refresh();

        return new StackPanel { Children = { header, rail, presetGrid } };
    }

    static Button CreatePresetPill(string label, Action onClick)
    {
        var button = new Button
        {
            Content = label, Height = 30, FontSize = 11.5, Padding = new Thickness(6, 2, 6, 2),
            Background = PresetIdleSurface, Foreground = SoftKeyPopupDesign.PrimaryText,
            BorderBrush = SoftKeyPopupDesign.CardBorder, BorderThickness = new Thickness(1),
            Focusable = false, FocusVisualStyle = null, Template = SoftKeyButtonDesign.ButtonTemplate(8)
        };
        button.MouseEnter += (_, _) =>
        {
            bool active = Equals(button.Tag, true);
            SoftKeyHoverTransition.Apply(button, Control.BackgroundProperty,
                active ? SoftKeyPopupDesign.FieldSelected : SoftKeyPopupDesign.CardHoverSurface);
            SoftKeyHoverTransition.Apply(button, Control.BorderBrushProperty,
                active ? SoftKeyPopupDesign.Accent : SoftKeyPopupDesign.CardHoverBorder);
        };
        button.MouseLeave += (_, _) =>
        {
            bool active = Equals(button.Tag, true);
            SoftKeyHoverTransition.Apply(button, Control.BackgroundProperty,
                active ? SoftKeyPopupDesign.FieldSelected : PresetIdleSurface);
            SoftKeyHoverTransition.Apply(button, Control.BorderBrushProperty,
                active ? SoftKeyPopupDesign.Accent : SoftKeyPopupDesign.CardBorder);
        };
        button.PreviewMouseLeftButtonDown += (_, _) => button.Background = SoftKeyPopupDesign.ActionPressed;
        button.PreviewMouseLeftButtonUp += (_, _) =>
        {
            bool active = Equals(button.Tag, true);
            button.Background = active ? SoftKeyPopupDesign.FieldSelected : PresetIdleSurface;
        };
        button.Click += (_, _) => onClick();
        return button;
    }

    Border BuildPreviewCard()
    {
        var badge = new Border
        {
            Background = SoftKeyPopupDesign.DialogFooter, BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(9),
            Padding = new Thickness(9, 2, 9, 2), VerticalAlignment = VerticalAlignment.Center,
            Child = previewBadgeText
        };
        var header = new DockPanel { LastChildFill = false };
        DockPanel.SetDock(badge, Dock.Right);
        header.Children.Add(badge);
        header.Children.Add(new TextBlock
        {
            Text = "Förhandsvisning", FontSize = 13.5, FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.PrimaryText, VerticalAlignment = VerticalAlignment.Center
        });

        var legend = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            Children =
            {
                LegendDot(SoftKeyPopupDesign.Accent, "Autoklick"),
                LegendDot(ClickLegendBrush, "Klick"),
                LegendDot(DragLegendBrush, "Håll / drag")
            }
        };
        var legendHost = new Border
        {
            BorderBrush = StageBorder, BorderThickness = new Thickness(0, 1, 0, 0),
            Margin = new Thickness(0, 6, 0, 0), Padding = new Thickness(0, 6, 0, 0),
            Child = legend
        };
        var inspectBox = new Border
        {
            Background = StageSurface, BorderBrush = StageBorder, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 7, 10, 7),
            Child = new StackPanel { Children = { inspectReadout, legendHost } }
        };

        return SoftKeySettingsDesign.Card(new StackPanel
        {
            Children = { header, previewStage, inspectBox }
        });
    }

    static StackPanel LegendDot(Brush color, string text) => new()
    {
        Orientation = Orientation.Horizontal,
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(0, 0, 16, 0),
        Children =
        {
            new Ellipse
            {
                Width = 9, Height = 9, Fill = color, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            },
            new TextBlock
            {
                Text = text, FontSize = 12, Foreground = SoftKeyPopupDesign.SecondaryText,
                VerticalAlignment = VerticalAlignment.Center
            }
        }
    };

    void RenderPreview(DragKeyPlacement placement, bool right, bool middle, bool small, int buttonGap, int groupGap)
    {
        bool docked = placement != DragKeyPlacement.Floating;
        bool isSide = placement is DragKeyPlacement.Left or DragKeyPlacement.Right;
        var visibleButtons = PreviewCatalog.Where(b =>
            (!b.DockedOnly || docked)
            && (b.Symbol != DragKeySymbol.RightDrag || right)
            && (b.Symbol != DragKeySymbol.MiddleDrag || middle)).ToArray();

        if (inspectedSymbol is { } pinned && !visibleButtons.Any(b => b.Symbol == pinned))
            inspectedSymbol = null;

        lastPlacement = placement;
        lastRight = right;
        lastMiddle = middle;
        lastSmall = small;
        lastButtonGap = buttonGap;
        lastGroupGap = groupGap;

        string splitSummary = isSide ? "" : groupGap == 0 ? " · ej delad" : $" / +{groupGap} px";
        previewBadgeText.Text = $"{PlacementLabel(placement)} · {(small ? "Liten" : "Normal")} · {buttonGap} px{splitSummary}";

        var panel = BuildMiniDragKeyPanel(visibleButtons, vertical: isSide, floating: placement == DragKeyPlacement.Floating,
            small: small, buttonGap: buttonGap, groupGap: groupGap);

        FrameworkElement composition;
        if (placement == DragKeyPlacement.Top)
        {
            var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            panel.Margin = new Thickness(0, 0, 0, 6);
            stack.Children.Add(panel);
            stack.Children.Add(BuildKeyboardSilhouette(compact: false, dimmed: false));
            composition = stack;
        }
        else if (placement == DragKeyPlacement.Bottom)
        {
            var statusRow = new StackPanel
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
                        Text = "Redo", FontSize = 9.5, Foreground = SoftKeyPopupDesign.SecondaryText,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                }
            };
            var statusLine = new Border
            {
                Width = 292,
                BorderBrush = SoftKeyKeyDesign.MutedDivider,
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(4, 3, 4, 0),
                Child = statusRow
            };
            var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            panel.Margin = new Thickness(0, 6, 0, 5);
            stack.Children.Add(BuildKeyboardSilhouette(compact: false, dimmed: false));
            stack.Children.Add(panel);
            stack.Children.Add(statusLine);
            composition = stack;
        }
        else if (isSide)
        {
            var row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            var kb = BuildKeyboardSilhouette(compact: true, dimmed: false);
            if (placement == DragKeyPlacement.Left)
            {
                panel.Margin = new Thickness(0, 0, 8, 0);
                row.Children.Add(panel);
                row.Children.Add(kb);
            }
            else
            {
                panel.Margin = new Thickness(8, 0, 0, 0);
                row.Children.Add(kb);
                row.Children.Add(panel);
            }
            composition = row;
        }
        else
        {
            var grid = new Grid { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var kb = BuildKeyboardSilhouette(compact: false, dimmed: true);
            kb.Margin = new Thickness(0, 28, 0, 0);
            panel.HorizontalAlignment = HorizontalAlignment.Center;
            panel.VerticalAlignment = VerticalAlignment.Top;
            grid.Children.Add(kb);
            grid.Children.Add(panel);
            composition = grid;
        }

        previewStage.Child = composition;
        ShowInspectedInfo(visibleButtons.FirstOrDefault(b => b.Symbol == inspectedSymbol));
    }

    Border BuildMiniDragKeyPanel(PreviewButtonInfo[] buttons, bool vertical, bool floating, bool small, int buttonGap, int groupGap)
    {
        double halfGap = (small ? Math.Max(0, buttonGap - 2) : buttonGap) / 2.0;
        double buttonSize = small ? 23 : 26;
        Panel keyHost;
        if (vertical)
        {
            var grid = new UniformGrid
            {
                Columns = 2, Rows = 0,
                Margin = new Thickness(small ? 3 : 4)
            };
            foreach (var info in buttons)
                grid.Children.Add(CreatePreviewButton(info, new Thickness(halfGap)));
            keyHost = grid;
        }
        else
        {
            var row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(small ? 3 : 4)
            };
            bool insertedSplit = false;
            for (int i = 0; i < buttons.Length; i++)
            {
                var info = buttons[i];
                if (!insertedSplit && info.WindowGroup)
                {
                    insertedSplit = true;
                    if (groupGap > 0)
                    {
                        row.Children.Add(new Border
                        {
                            Width = groupGap, Height = 20, CornerRadius = new CornerRadius(3),
                            VerticalAlignment = VerticalAlignment.Center,
                            Background = highlightGroupGap ? SplitHighlightFill : Brushes.Transparent,
                            BorderBrush = highlightGroupGap ? SoftKeyPopupDesign.Accent : Brushes.Transparent,
                            BorderThickness = new Thickness(highlightGroupGap ? 1 : 0)
                        });
                    }
                }
                double leftMargin = i == 0 ? 0 : halfGap;
                double rightMargin = i == buttons.Length - 1 ? 0 : halfGap;
                row.Children.Add(CreatePreviewButton(info, new Thickness(leftMargin, 0, rightMargin, 0)));
            }
            keyHost = row;
        }

        Button CreatePreviewButton(PreviewButtonInfo info, Thickness margin)
        {
            var icon = DragKeyButton.CreateSymbol(info.Symbol, preview: true);
            DragKeyButton.SetIconSize(icon, small);
            var key = new Button
            {
                Width = buttonSize, Height = buttonSize,
                Margin = margin, Padding = new Thickness(2), Focusable = false, Cursor = Cursors.Hand,
                Background = DragKeyButton.FaceFor(info.Symbol),
                BorderBrush = inspectedSymbol == info.Symbol ? SoftKeyPopupDesign.Accent : SoftKeyKeyDesign.Outline,
                BorderThickness = new Thickness(inspectedSymbol == info.Symbol ? 1.5 : 1),
                Template = PreviewKeyTemplate, Content = icon, ToolTip = info.Name
            };
            AutomationProperties.SetName(key, info.Name);
            key.MouseEnter += (_, _) => ShowInspectedInfo(info);
            key.MouseLeave += (_, _) => ShowInspectedInfo(buttons.FirstOrDefault(b => b.Symbol == inspectedSymbol));
            key.Click += (_, _) =>
            {
                inspectedSymbol = inspectedSymbol == info.Symbol ? null : info.Symbol;
                RefreshPreviewOnly();
            };
            return key;
        }

        var container = new StackPanel();
        if (floating)
        {
            var grip = new UniformGrid { Columns = 2, Rows = 3, Width = 6, Height = 8, VerticalAlignment = VerticalAlignment.Center };
            for (int i = 0; i < 6; i++) grip.Children.Add(new Ellipse { Width = 1.8, Height = 1.8, Fill = GripDotBrush });
            DockPanel.SetDock(grip, Dock.Right);

            var dot = new Ellipse
            {
                Width = 5, Height = 5, Fill = SoftKeyPopupDesign.Accent,
                Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center
            };
            var titleRow = new DockPanel { Children = { grip, dot, new TextBlock { Text = "DragKey", FontSize = 9.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center } } };
            container.Children.Add(new Border
            {
                Height = 16, Background = SoftKeyKeyDesign.TraySurface,
                CornerRadius = new CornerRadius(6, 6, 0, 0),
                Padding = new Thickness(6, 1, 6, 1), Child = titleRow
            });
        }
        container.Children.Add(keyHost);

        var frame = new Border
        {
            Background = SoftKeyKeyDesign.WindowSurface, BorderBrush = SoftKeyKeyDesign.Outline,
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(7),
            VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center,
            Child = container
        };
        if (floating)
        {
            frame.Effect = new DropShadowEffect
            {
                Color = ((SolidColorBrush)SoftKeyPopupDesign.PrimaryText).Color,
                Opacity = 0.22, BlurRadius = 10, ShadowDepth = 2, Direction = 270
            };
        }
        return frame;
    }

    void ShowInspectedInfo(PreviewButtonInfo info)
    {
        inspectReadout.Inlines.Clear();
        if (info.Name == null)
        {
            inspectReadout.Inlines.Add(new Run("Håll pekaren över eller klicka på en knapp ovan för att se vad den gör.")
            {
                Foreground = SoftKeyPopupDesign.SecondaryText
            });
            return;
        }
        inspectReadout.Inlines.Add(new Run(info.Name)
        {
            FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.PrimaryText
        });
        inspectReadout.Inlines.Add(new Run($" — {info.Description}")
        {
            Foreground = SoftKeyPopupDesign.SecondaryText
        });
    }

    static Border BuildKeyboardSilhouette(bool compact, bool dimmed)
    {
        double width = compact ? 216 : 292;
        var rows = new StackPanel { Margin = new Thickness(5) };

        FrameworkElement KeyRow(int count, bool withEnter = false, bool bottomRow = false)
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, bottomRow ? 0 : 3) };
            if (bottomRow)
            {
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
                var leftMod = KeyCap(SoftKeyKeyDesign.TraySurface, new Thickness(0, 0, 3, 0));
                var space = KeyCap(SoftKeyPopupDesign.CardSurface, new Thickness(0, 0, 3, 0));
                var rightMod = KeyCap(SoftKeyKeyDesign.TraySurface, new Thickness(0));
                Grid.SetColumn(leftMod, 0);
                Grid.SetColumn(space, 1);
                Grid.SetColumn(rightMod, 2);
                row.Children.Add(leftMod);
                row.Children.Add(space);
                row.Children.Add(rightMod);
                return row;
            }
            for (int i = 0; i < count; i++) row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            if (withEnter) row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });
            for (int i = 0; i < count; i++)
            {
                var cap = KeyCap(SoftKeyPopupDesign.CardSurface, new Thickness(0, 0, i == count - 1 && !withEnter ? 0 : 3, 0));
                Grid.SetColumn(cap, i);
                row.Children.Add(cap);
            }
            if (withEnter)
            {
                var enter = KeyCap(SoftKeyPopupDesign.Accent, new Thickness(0));
                enter.BorderThickness = new Thickness(0);
                Grid.SetColumn(enter, count);
                row.Children.Add(enter);
            }
            return row;
        }

        static Border KeyCap(Brush fill, Thickness margin) => new()
        {
            Height = 11, Background = fill, BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(0.8), CornerRadius = new CornerRadius(2), Margin = margin
        };

        rows.Children.Add(KeyRow(10));
        rows.Children.Add(KeyRow(9, withEnter: true));
        rows.Children.Add(KeyRow(8));
        rows.Children.Add(KeyRow(3, bottomRow: true));

        return new Border
        {
            Width = width, Background = SoftKeyPopupDesign.TitleBarSurface,
            BorderBrush = SoftKeyPopupDesign.CardBorder, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7), Opacity = dimmed ? 0.72 : 1.0,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false, Child = rows
        };
    }

    static RadioButton PlacementOption(DragKeyPlacement placement, string label)
    {
        var diagram = new Canvas { Width = 36, Height = 24, HorizontalAlignment = HorizontalAlignment.Center, IsHitTestVisible = false };
        var kbFrame = new Rectangle
        {
            Width = 32, Height = 20, RadiusX = 3, RadiusY = 3,
            Fill = SoftKeyPopupDesign.CardSurface, Stroke = SoftKeyKeyDesign.Outline, StrokeThickness = 1.2
        };
        Canvas.SetLeft(kbFrame, 2);
        Canvas.SetTop(kbFrame, 2);
        diagram.Children.Add(kbFrame);

        var kbArea = new Rectangle { RadiusX = 1.5, RadiusY = 1.5, Fill = SoftKeyPopupDesign.TitleBarSurface };
        var dkBar = new Rectangle { RadiusX = 1.2, RadiusY = 1.2 };
        var barStyle = new Style(typeof(Rectangle));
        barStyle.Setters.Add(new Setter(Shape.FillProperty, InactiveDiagramBrush));
        var activeBar = new DataTrigger
        {
            Binding = new Binding(nameof(ToggleButton.IsChecked))
            {
                RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(RadioButton), 1),
                FallbackValue = false
            },
            Value = true
        };
        activeBar.Setters.Add(new Setter(Shape.FillProperty, SoftKeyPopupDesign.Accent));
        barStyle.Triggers.Add(activeBar);
        dkBar.Style = barStyle;

        switch (placement)
        {
            case DragKeyPlacement.Top:
                dkBar.Width = 26; dkBar.Height = 4.5; Canvas.SetLeft(dkBar, 5); Canvas.SetTop(dkBar, 4.2);
                kbArea.Width = 26; kbArea.Height = 8.5; Canvas.SetLeft(kbArea, 5); Canvas.SetTop(kbArea, 10.2);
                diagram.Children.Add(new Line { X1 = 5, X2 = 31, Y1 = 20.2, Y2 = 20.2, Stroke = SoftKeyKeyDesign.MutedDivider, StrokeThickness = 1 });
                break;
            case DragKeyPlacement.Bottom:
                kbArea.Width = 26; kbArea.Height = 8.5; Canvas.SetLeft(kbArea, 5); Canvas.SetTop(kbArea, 4.2);
                dkBar.Width = 26; dkBar.Height = 4.5; Canvas.SetLeft(dkBar, 5); Canvas.SetTop(dkBar, 14.2);
                diagram.Children.Add(new Line { X1 = 5, X2 = 31, Y1 = 20.2, Y2 = 20.2, Stroke = SoftKeyKeyDesign.MutedDivider, StrokeThickness = 1 });
                break;
            case DragKeyPlacement.Left:
                dkBar.Width = 6.5; dkBar.Height = 15; Canvas.SetLeft(dkBar, 4.5); Canvas.SetTop(dkBar, 4.5);
                kbArea.Width = 18.5; kbArea.Height = 15; Canvas.SetLeft(kbArea, 13); Canvas.SetTop(kbArea, 4.5);
                break;
            case DragKeyPlacement.Right:
                kbArea.Width = 18.5; kbArea.Height = 15; Canvas.SetLeft(kbArea, 4.5); Canvas.SetTop(kbArea, 4.5);
                dkBar.Width = 6.5; dkBar.Height = 15; Canvas.SetLeft(dkBar, 25); Canvas.SetTop(dkBar, 4.5);
                break;
            default:
                kbFrame.Visibility = Visibility.Collapsed;
                kbArea.Width = 26; kbArea.Height = 15; kbArea.Stroke = SoftKeyKeyDesign.Outline; kbArea.StrokeThickness = 1.1;
                Canvas.SetLeft(kbArea, 2); Canvas.SetTop(kbArea, 7);
                dkBar.Width = 24; dkBar.Height = 7; dkBar.RadiusX = 1.8; dkBar.RadiusY = 1.8;
                dkBar.Stroke = SoftKeyPopupDesign.CardSurface; dkBar.StrokeThickness = 1;
                Canvas.SetLeft(dkBar, 10); Canvas.SetTop(dkBar, 2.5);
                break;
        }
        diagram.Children.Add(kbArea);
        diagram.Children.Add(dkBar);

        var text = new TextBlock
        {
            Text = label, FontSize = 12, FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0),
            IsHitTestVisible = false
        };
        var content = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false, Children = { diagram, text }
        };

        var radio = new RadioButton
        {
            GroupName = "DragKeyPlacement",
            Content = content,
            Template = PlacementCardTemplate,
            Foreground = SoftKeyPopupDesign.PrimaryText,
            Padding = new Thickness(6, 7, 6, 7),
            Margin = new Thickness(3, 0, 3, 2),
            MinHeight = 56,
            Focusable = false,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetName(radio, label);
        return radio;
    }

    static ControlTemplate CreatePlacementCardTemplate()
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
        content.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        content.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        surface.AppendChild(content);

        var template = new ControlTemplate(typeof(RadioButton)) { VisualTree = surface };
        var selected = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
        selected.Setters.Add(new Setter(SoftKeyHoverTransition.BackgroundProperty, SelectedCardFill, "Root"));
        selected.Setters.Add(new Setter(SoftKeyHoverTransition.BorderBrushProperty, SoftKeyPopupDesign.ActionBorder, "Root"));
        selected.Setters.Add(new Setter(Control.ForegroundProperty, SoftKeyPopupDesign.ActionText));
        template.Triggers.Add(selected);

        var hovered = new MultiTrigger { Conditions = { new(IsMouseOverProperty, true), new(IsEnabledProperty, true) } };
        hovered.Setters.Add(new Setter(SoftKeyHoverTransition.BackgroundProperty, SoftKeyPopupDesign.CardHoverSurface, "Root"));
        hovered.Setters.Add(new Setter(SoftKeyHoverTransition.BorderBrushProperty, SoftKeyPopupDesign.CardHoverBorder, "Root"));
        template.Triggers.Add(hovered);

        var focused = new Trigger { Property = IsKeyboardFocusedProperty, Value = true };
        focused.Setters.Add(new Setter(SoftKeyHoverTransition.BorderBrushProperty, SoftKeyPopupDesign.Accent, "Root"));
        template.Triggers.Add(focused);
        return template;
    }

    static ControlTemplate CreatePreviewKeyTemplate()
    {
        var border = new FrameworkElementFactory(typeof(Border), "KeyFrame");
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(5));
        border.SetBinding(Border.BackgroundProperty, new Binding(nameof(Control.Background))
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
        });
        border.SetBinding(Border.BorderBrushProperty, new Binding(nameof(Control.BorderBrush))
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
        });
        border.SetBinding(Border.BorderThicknessProperty, new Binding(nameof(Control.BorderThickness))
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
        });
        border.SetBinding(Border.PaddingProperty, new Binding(nameof(Control.Padding))
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
        });
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        content.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        border.AppendChild(content);

        var template = new ControlTemplate(typeof(Button)) { VisualTree = border };
        var hovered = new Trigger { Property = IsMouseOverProperty, Value = true };
        hovered.Setters.Add(new Setter(Border.BorderBrushProperty, SoftKeyPopupDesign.Accent, "KeyFrame"));
        template.Triggers.Add(hovered);
        return template;
    }

    static Border BuildDragHintStrip()
        => BuildInfoStrip(DragMoveArrowOutline, "Du kan även dra DragKey direkt till över-, under-, vänster- eller högerkanten.");

    static Border BuildSyncInfoStrip()
        => BuildInfoStrip(ShieldCheckOutline, "Panelstorleken synkas även med Windows-inloggningen.");

    static Border BuildInfoStrip(string glyphData, string text)
    {
        var iconCanvas = new Canvas
        {
            Width = 16, Height = 16, Margin = new Thickness(0, 0, 9, 0),
            VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false
        };
        iconCanvas.Children.Add(new Path
        {
            Data = Geometry.Parse(glyphData), Stroke = SoftKeyPopupDesign.Accent, StrokeThickness = 1.45,
            StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
        });
        DockPanel.SetDock(iconCanvas, Dock.Left);

        var note = new TextBlock
        {
            Text = text, FontSize = 11.5, Foreground = SoftKeyPopupDesign.SecondaryText,
            TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center
        };
        return new Border
        {
            Background = SoftKeyKeyDesign.ModifierFace, CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 10, 0, 0),
            Child = new DockPanel { Children = { iconCanvas, note } }
        };
    }

    static string PlacementLabel(DragKeyPlacement placement) => placement switch
    {
        DragKeyPlacement.Bottom => "Nedanför",
        DragKeyPlacement.Left => "Vänster",
        DragKeyPlacement.Right => "Höger",
        DragKeyPlacement.Floating => "Fristående",
        _ => "Ovanför"
    };

    static SoftKeyCheckBox Option(string label, string description, DragKeySymbol symbol)
        => SoftKeySettingsDesign.CheckOption(label, description, SoftKeySettingsDesign.Icon(DragKeyButton.CreateSymbol(symbol)));
}
