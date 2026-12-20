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
using System.Windows.Shapes;

sealed class DragKeySettingsWindow : Window
{
    const double DialogWidth = 552;
    const string DragMoveArrowOutline = "M 8,1.8 V 14.2 M 1.8,8 H 14.2 " +
        "M 8,1.8 L 6,3.8 M 8,1.8 L 10,3.8 M 8,14.2 L 6,12.2 M 8,14.2 L 10,12.2 " +
        "M 1.8,8 L 3.8,6 M 1.8,8 L 3.8,10 M 14.2,8 L 12.2,6 M 14.2,8 L 12.2,10";

    static readonly DependencyProperty TabCornerRadiusProperty = DependencyProperty.RegisterAttached(
        "TabCornerRadius", typeof(CornerRadius), typeof(DragKeySettingsWindow),
        new PropertyMetadata(new CornerRadius(SoftKeyPopupDesign.CardCornerRadius)));
    static readonly DependencyProperty EdgeBarVisibilityProperty = DependencyProperty.RegisterAttached(
        "EdgeBarVisibility", typeof(Visibility), typeof(DragKeySettingsWindow),
        new PropertyMetadata(Visibility.Visible));
    static readonly Brush SelectedCardFill = SoftKeyPopupDesign.FieldSelected;
    static readonly Brush PresetIdleSurface = SoftKeyTheme.Paint(0xECE8DF, 0x313946);
    static readonly Brush AutoClickLegendBrush = SoftKeyTheme.Paint(0x285879, 0x72B8EE);
    static readonly Brush ClickLegendBrush = SoftKeyTheme.Paint(0x506D89, 0x6B9FD0);
    static readonly Brush DragLegendBrush = SoftKeyTheme.Paint(0xA45E3C, 0xC78C6B);
    static readonly Brush DockTabBorder = SoftKeyTheme.Paint(0xCFCBC2, 0x465264);
    static readonly Brush DockTabEdgeHighlight = SoftKeyTheme.Paint(0x89BCE0, 0x7BC1F8);
    static readonly ControlTemplate TopDockTabTemplate = CreateDockTabTemplate(DragKeyPlacement.Top);
    static readonly ControlTemplate BottomDockTabTemplate = CreateDockTabTemplate(DragKeyPlacement.Bottom);
    static readonly ControlTemplate LeftDockTabTemplate = CreateDockTabTemplate(DragKeyPlacement.Left);
    static readonly ControlTemplate RightDockTabTemplate = CreateDockTabTemplate(DragKeyPlacement.Right);
    static readonly ControlTemplate SizeCardTemplate = CreatePlacementCardTemplate(stretch: true);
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
    readonly DragKeyPlacementPreview placementPreview = new();
    readonly Border previewStage = new() { Height = 60, Margin = new Thickness(0, 7, 0, 0) };
    readonly WrapPanel legend = new() { HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0) };
    readonly Border spacingStage = new() { Height = 92, Margin = new Thickness(0, 8, 0, 0) };
    readonly StackPanel previewKeys = new() { Orientation = Orientation.Horizontal };
    readonly StackPanel spacingKeys = new() { Orientation = Orientation.Horizontal };
    readonly Canvas measures = new() { Height = 38, Margin = new Thickness(7, 0, 7, 0), IsHitTestVisible = false };
    readonly TextBlock spacingNote = new() { FontSize = 13, Foreground = SoftKeyPopupDesign.SecondaryText,
        TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock inspectReadout = new()
    {
        FontSize = 12, Foreground = SoftKeyPopupDesign.SecondaryText,
        TextWrapping = TextWrapping.Wrap, MinHeight = 18
    };
    DragKeySymbol? inspectedSymbol;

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

        previewStage.Child = Toolbar(previewKeys);
        spacingStage.Child = Toolbar(spacingKeys, measures);
        var placementPage = PlacementPage(placements);
        var normalSize = SizeOption("Normal", "Standardstorlek", false);
        var smallSize = SizeOption("Liten", "15 % mindre", true);
        normalSize.Focusable = smallSize.Focusable = false;
        normalSize.MinHeight = smallSize.MinHeight = 99;
        normalSize.Padding = smallSize.Padding = new Thickness(13, 9, 13, 9);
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
        var middleDrag = Option(DragKeyWindow.MiddleDragLabel, "Håller ned mushjulet.", DragKeySymbol.MiddleDrag);
        rightDrag.IsChecked = settings.RightDragEnabled;
        middleDrag.IsChecked = settings.MiddleDragEnabled;
        rightDrag.Focusable = middleDrag.Focusable = false;
        rightDrag.MinHeight = middleDrag.MinHeight = 61;
        rightDrag.Padding = middleDrag.Padding = new Thickness(12, 8, 13, 8);
        var extra = SoftKeySettingsDesign.Card(new StackPanel
        {
            Children = { rightDrag, SoftKeyPopupDesign.Separator(new Thickness(10, 0, 10, 0)), middleDrag }
        });
        extra.Padding = new Thickness(2);
        var panelPage = new StackPanel
        {
            Visibility = Visibility.Hidden,
            Children =
            {
                BuildPreviewCard(),
                DetailHeading("Panelstorlek", true),
                sizeGrid,
                DetailHeading("Extra dragknappar", true),
                extra,
                BuildSyncInfoStrip()
            }
        };

        int initialButtonGap = Math.Clamp(settings.DragKeyButtonGap, Settings.MinDragKeyButtonGap, Settings.MaxDragKeyButtonGap);
        int initialGroupGap = Math.Clamp(settings.DragKeyGroupGap, Settings.MinDragKeyGroupGap, Settings.MaxDragKeyGroupGap);

        var buttonGapSlider = new Slider { Focusable = false };
        var buttonGapControl = BuildGapControl(
            title: "Mellan knappar",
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
            title: "Mellan knappgrupper",
            subtitle: "Extra luft mellan musknapparna och tangentbords-/fönsterknapparna.",
            slider: groupGapSlider,
            value: initialGroupGap,
            minimum: Settings.MinDragKeyGroupGap,
            maximum: Settings.MaxDragKeyGroupGap,
            zeroLabel: "Av",
            presets: new[] { ("Av · 0 px", 0), ("Standard · 6 px", 6), ("Brett · 14 px", 14) },
            out var refreshGroupGapControl);

        var spacingPage = new StackPanel
        {
            Visibility = Visibility.Hidden,
            Children =
            {
                SoftKeySettingsDesign.Card(new StackPanel
                {
                    Children = { DetailHeading("Förhandsvisning"), spacingStage }
                }),
                GapCard(buttonGapControl),
                GapCard(groupGapControl),
                DetailNote("M 8,1 A 7,7 0 1 1 7.99,1 M 8,7 V 11 M 8,4.5 V 4.7",
                    spacingNote)
            }
        };
        static Border GapCard(FrameworkElement control)
        {
            var card = SoftKeySettingsDesign.Card(control);
            card.Margin = new Thickness(0, 12, 0, 0);
            card.Padding = new Thickness(14, 11, 14, 12);
            return card;
        }

        tabs.SelectedIndex = 0;
        tabs.Margin = new Thickness(0, 0, 0, 12);
        // Hidden pages still contribute to measurement. Neither the tabs nor the footer move.
        var tabPages = new Grid { Children = { placementPage, panelPage, spacingPage } };
        var scroll = new ScrollViewer
        {
            Content = tabPages,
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

        var bodyStack = new StackPanel { Children = { tabs, scroll, message } };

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
            refreshButtonGapControl();
            refreshGroupGapControl();
            RenderPreview(choices.Placement, choices.Right, choices.Middle, choices.Small, choices.ButtonGap, choices.GroupGap);
            RefreshApplyButton();
        }

        foreach (var control in placements.Values.Cast<ToggleButton>()
            .Concat(new ToggleButton[] { rightDrag, middleDrag, normalSize, smallSize }))
        {
            control.Checked += (_, _) => RefreshAll();
            if (control is not RadioButton) control.Unchecked += (_, _) => RefreshAll();
        }
        buttonGapSlider.ValueChanged += (_, _) => RefreshAll();
        groupGapSlider.ValueChanged += (_, _) => RefreshAll();

        tabs.SelectionChanged += (_, e) =>
        {
            if (e.Source != tabs) return;
            int index = tabs.SelectedIndex;
            placementPage.Visibility = index == 0 ? Visibility.Visible : Visibility.Hidden;
            panelPage.Visibility = index == 1 ? Visibility.Visible : Visibility.Hidden;
            spacingPage.Visibility = index == 2 ? Visibility.Visible : Visibility.Hidden;
            scroll.ScrollToTop();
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
            scroll.MaxHeight = Math.Max(80, available.Height - 215);
            foreach (var action in new[] { cancel, apply, ok })
                action.Width = Math.Min(90, (panel.Width - 44) / 3);
        });
        SoftKeyPopupDesign.KeepResizeInWorkArea(this);

        RefreshAll();
    }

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
        AutomationProperties.SetHelpText(slider, subtitle);

        var pillText = new TextBlock
        {
            FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.ActionText,
            TextAlignment = TextAlignment.Center
        };
        var pill = new Border
        {
            MinWidth = 58, CornerRadius = new CornerRadius(13), Padding = new Thickness(9, 3, 9, 3),
            Background = SoftKeyPopupDesign.FieldSelected, BorderBrush = SoftKeyPopupDesign.ActionBorder,
            BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Top, Child = pillText
        };
        DockPanel.SetDock(pill, Dock.Right);

        var header = new DockPanel
        {
            Margin = new Thickness(0, 0, 0, 9),
            Children = { pill, DetailHeading(title) }
        };

        var stepDown = SoftKeySettingsDesign.CreateStepButton("−", "Minska " + title.ToLowerInvariant(), () => slider.Value -= 1);
        var stepUp = SoftKeySettingsDesign.CreateStepButton("+", "Öka " + title.ToLowerInvariant(), () => slider.Value += 1);
        stepDown.Focusable = stepUp.Focusable = false;
        stepDown.Width = stepUp.Width = 44;
        stepDown.Height = stepUp.Height = 38;
        DockPanel.SetDock(stepDown, Dock.Left);
        DockPanel.SetDock(stepUp, Dock.Right);
        slider.Margin = new Thickness(12, 0, 12, 0);
        var rail = new DockPanel { Margin = new Thickness(0, 0, 0, 11), Children = { stepDown, stepUp, slider } };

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
        presetGrid.SizeChanged += (_, e) =>
        {
            if (!e.WidthChanged) return;
            bool narrow = e.NewSize.Width / presets.Length < 120;
            for (int i = 0; i < presets.Length; i++)
            {
                var button = presetButtons[i].Button;
                string label = presets[i].Label;
                button.Content = narrow ? label.Replace(" · ", "\n") : label;
                button.Height = narrow ? 44 : 34;
                AutomationProperties.SetName(button, label);
            }
        };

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
            Content = label, Height = 34, FontSize = 13, Padding = new Thickness(4, 2, 4, 2),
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

    static TextBlock DetailHeading(string text, bool section = false) => new()
    {
        Text = text, FontSize = 15.5, FontWeight = FontWeights.SemiBold,
        Foreground = SoftKeyPopupDesign.PrimaryText, VerticalAlignment = VerticalAlignment.Center,
        Margin = section ? new Thickness(4, 11, 0, 6) : new Thickness(2, 0, 0, 0),
        TextWrapping = TextWrapping.Wrap
    };

    Border BuildPreviewCard()
    {
        legend.Children.Add(LegendDot(AutoClickLegendBrush, "Autoklick"));
        legend.Children.Add(LegendDot(ClickLegendBrush, "Klick"));
        legend.Children.Add(LegendDot(DragLegendBrush, "Håll / drag"));
        inspectReadout.TextAlignment = TextAlignment.Center;
        inspectReadout.VerticalAlignment = VerticalAlignment.Center;
        var description = new Grid { MinHeight = 34, Children = { legend, inspectReadout } };
        return SoftKeySettingsDesign.Card(new StackPanel
        {
            Children = { DetailHeading("Förhandsvisning"), previewStage, description }
        });
    }

    static StackPanel LegendDot(Brush color, string text) => new()
    {
        Orientation = Orientation.Horizontal,
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(0, 0, 19, 0),
        Children =
        {
            new Ellipse
            {
                Width = 11, Height = 11, Fill = color, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            },
            new TextBlock
            {
                Text = text, FontSize = 13.5, Foreground = SoftKeyPopupDesign.PrimaryText,
                VerticalAlignment = VerticalAlignment.Center
            }
        }
    };

    void RenderPreview(DragKeyPlacement placement, bool right, bool middle, bool small, int buttonGap, int groupGap)
    {
        bool docked = placement != DragKeyPlacement.Floating;
        bool isSide = placement is DragKeyPlacement.Left or DragKeyPlacement.Right;
        var enabled = PreviewCatalog.Where(b =>
            (b.Symbol != DragKeySymbol.RightDrag || right)
            && (b.Symbol != DragKeySymbol.MiddleDrag || middle)).ToArray();

        if (inspectedSymbol is { } pinned && !enabled.Any(b => b.Symbol == pinned && (docked || !b.DockedOnly)))
            inspectedSymbol = null;

        placementPreview.Show(placement, enabled.Select(b => b.Symbol).ToArray(), small, buttonGap, groupGap);
        double gap = DragKeySize.FromSetting(small, buttonGap, groupGap).HorizontalButtonMargin.Left * 2;
        spacingNote.Text = small
            ? "Liten minskar avståndet med upp till 2 px. Gruppavstånd gäller i liggande läge."
            : "Gruppavståndet gäller liggande paneler.";
        string splitSummary = isSide ? "" : groupGap == 0 ? " · ej delad" : $" / +{groupGap} px";
        previewBadgeText.Text = $"{PlacementLabel(placement)} · {(small ? "Liten" : "Normal")} · {gap} px{splitSummary}";

        measures.Children.Clear();
        double size = small ? 37 : 44;
        double offset = 0;
        bool windowGroup = false;
        int index = 0;
        for (int i = 0; i < PreviewCatalog.Length; i++)
        {
            var info = PreviewCatalog[i];
            bool visible = (docked || !info.DockedOnly) && enabled.Contains(info);
            bool boundary = info.WindowGroup && !windowGroup;
            double before = index == 0 ? 0 : gap + (boundary ? groupGap : 0);
            UpdateKey((Button)previewKeys.Children[i]);
            UpdateKey((Button)spacingKeys.Children[i]);
            if (!visible) continue;
            if (index == 1 || boundary)
                AddMeasure(measures, offset + before / 2, boundary ? groupGap : gap,
                    boundary ? $"+{groupGap} px" : $"{gap} px");
            offset += before + size;
            windowGroup = info.WindowGroup;
            index++;

            void UpdateKey(Button key)
            {
                key.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
                key.Width = size;
                key.Height = small ? 33 : 39;
                key.Margin = new Thickness(before, 0, 0, 0);
                DragKeyButton.SetIconSize((Viewbox)key.Content, small);
                key.BorderBrush = key.Parent == previewKeys && inspectedSymbol == info.Symbol ? SoftKeyPopupDesign.ActionBorder : SoftKeyKeyDesign.Outline;
            }
        }
        ShowInspectedInfo(PreviewCatalog.FirstOrDefault(b => b.Symbol == inspectedSymbol));
    }

    // Keep the preview buttons in place when a gap changes or a description is pinned.
    Viewbox Toolbar(StackPanel row, Canvas marks = null)
    {
        foreach (var info in PreviewCatalog)
        {
            var icon = DragKeyButton.CreateSymbol(info.Symbol);
            icon.LayoutTransform = new ScaleTransform(1.4, 1.4);
            var key = new Button
            {
                Padding = new Thickness(2), Focusable = false, Content = icon,
                Background = DragKeyButton.FaceFor(info.Symbol), BorderThickness = new Thickness(1),
                Template = PreviewKeyTemplate, ToolTip = info.Name
            };
            AutomationProperties.SetName(key, info.Name);
            if (marks == null)
            {
                key.Cursor = Cursors.Hand;
                key.MouseEnter += (_, _) => ShowInspectedInfo(info);
                key.MouseLeave += (_, _) => ShowInspectedInfo(PreviewCatalog.FirstOrDefault(b => b.Symbol == inspectedSymbol));
                key.Click += (_, _) =>
                {
                    inspectedSymbol = inspectedSymbol == info.Symbol ? null : info.Symbol;
                    foreach (Button item in row.Children)
                        item.BorderBrush = item == key && inspectedSymbol != null
                            ? SoftKeyPopupDesign.ActionBorder : SoftKeyKeyDesign.Outline;
                    ShowInspectedInfo(PreviewCatalog.FirstOrDefault(b => b.Symbol == inspectedSymbol));
                };
            }
            row.Children.Add(key);
        }
        var strip = new Border
        {
            BorderBrush = SoftKeyKeyDesign.DockCapsuleBorder, Background = SoftKeyKeyDesign.DockCapsuleSurface,
            BorderThickness = new Thickness(1), Padding = new Thickness(6), CornerRadius = new CornerRadius(11),
            Child = row, IsHitTestVisible = marks == null
        };
        var stack = new StackPanel { Children = { strip } };
        if (marks != null) stack.Children.Add(marks);
        return new Viewbox { StretchDirection = StretchDirection.DownOnly, Child = stack };
    }

    static void AddMeasure(Canvas canvas, double center, double width, string label)
    {
        // Extend the dimension line for tiny gaps so that both arrowheads remain legible.
        double half = Math.Max(5, width / 2);
        var ink = SoftKeyPopupDesign.ActionText;
        void Line(double x1, double y1, double x2, double y2) => canvas.Children.Add(new Line
        {
            X1 = center + x1, X2 = center + x2, Y1 = y1, Y2 = y2,
            Stroke = ink, StrokeThickness = 1.35,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
        });
        if (width > 0)
        {
            Line(-half, 7, half, 7);
            foreach (int side in new[] { -1, 1 })
            {
                double tip = side * half;
                Line(tip, 0, tip, 14);
                Line(tip, 7, tip - side * 3, 4.5);
                Line(tip, 7, tip - side * 3, 9.5);
            }
        }
        else Line(0, 0, 0, 14);
        var value = new TextBlock
        {
            Text = label, Width = 60, TextAlignment = TextAlignment.Center, FontSize = 14,
            FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.PrimaryText
        };
        Canvas.SetTop(value, 16);
        Canvas.SetLeft(value, center - 30);
        canvas.Children.Add(value);
    }

    void ShowInspectedInfo(PreviewButtonInfo info)
    {
        inspectReadout.Inlines.Clear();
        legend.Visibility = info.Name == null ? Visibility.Visible : Visibility.Hidden;
        if (info.Name == null) return;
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

    FrameworkElement PlacementPage(Dictionary<DragKeyPlacement, RadioButton> choices)
    {
        var dots = new DrawingBrush(new GeometryDrawing(SoftKeyPopupDesign.CardBorder, null,
            new EllipseGeometry(new Point(5, 5), .7, .7)))
        {
            Viewport = new Rect(0, 0, 11, 11), ViewportUnits = BrushMappingMode.Absolute,
            Viewbox = new Rect(0, 0, 11, 11), ViewboxUnits = BrushMappingMode.Absolute,
            TileMode = TileMode.Tile
        };
        if (dots.CanFreeze) dots.Freeze();
        var board = new Grid { Height = 316, Background = dots };
        var stage = new Border
        {
            Background = SoftKeyPopupDesign.DialogSurface, CornerRadius = new CornerRadius(8),
            BorderBrush = SoftKeyPopupDesign.CardBorder, BorderThickness = new Thickness(1),
            Child = board
        };
        board.Children.Add(placementPreview);
        var compactChoices = new UniformGrid { Columns = 2, Visibility = Visibility.Collapsed };
        void ArrangeChoices(bool compact)
        {
            compactChoices.Visibility = compact ? Visibility.Visible : Visibility.Collapsed;
            board.Height = compact ? 210 : 316;
            foreach (var (position, radio) in choices)
            {
                if (position == DragKeyPlacement.Floating) continue;
                if (radio.Parent is Panel old) old.Children.Remove(radio);
                bool side = position is DragKeyPlacement.Left or DragKeyPlacement.Right;
                if (compact)
                {
                    radio.Width = double.NaN;
                    radio.Height = double.NaN;
                    radio.MinHeight = 38;
                    radio.HorizontalAlignment = HorizontalAlignment.Stretch;
                    radio.VerticalAlignment = VerticalAlignment.Stretch;
                    radio.Margin = new Thickness(3);
                    radio.BorderThickness = new Thickness(1);
                    radio.SetValue(TabCornerRadiusProperty, new CornerRadius(SoftKeyPopupDesign.CardCornerRadius));
                    radio.SetValue(EdgeBarVisibilityProperty, Visibility.Collapsed);
                    if (side && radio.Content is StackPanel stack)
                    {
                        stack.Orientation = Orientation.Horizontal;
                        ((FrameworkElement)stack.Children[0]).Margin = new Thickness(0, 0, 7, 0);
                    }
                    compactChoices.Children.Add(radio);
                }
                else
                {
                    radio.Width = side ? 72 : 156;
                    radio.Height = side ? 94 : 38;
                    radio.MinHeight = 38;
                    radio.HorizontalAlignment = position == DragKeyPlacement.Left ? HorizontalAlignment.Left :
                        position == DragKeyPlacement.Right ? HorizontalAlignment.Right : HorizontalAlignment.Center;
                    radio.VerticalAlignment = position == DragKeyPlacement.Top ? VerticalAlignment.Top :
                        position == DragKeyPlacement.Bottom ? VerticalAlignment.Bottom : VerticalAlignment.Center;
                    radio.Margin = new Thickness(0);
                    radio.BorderThickness = position switch
                    {
                        DragKeyPlacement.Top => new Thickness(1, 0, 1, 1),
                        DragKeyPlacement.Bottom => new Thickness(1, 1, 1, 0),
                        DragKeyPlacement.Left => new Thickness(0, 1, 1, 1),
                        _ => new Thickness(1, 1, 0, 1)
                    };
                    radio.SetValue(TabCornerRadiusProperty, position switch
                    {
                        DragKeyPlacement.Top => new CornerRadius(0, 0, 12, 12),
                        DragKeyPlacement.Bottom => new CornerRadius(12, 12, 0, 0),
                        DragKeyPlacement.Left => new CornerRadius(0, 12, 12, 0),
                        _ => new CornerRadius(12, 0, 0, 12)
                    });
                    radio.SetValue(EdgeBarVisibilityProperty, Visibility.Visible);
                    if (side && radio.Content is StackPanel stack)
                    {
                        stack.Orientation = Orientation.Vertical;
                        ((FrameworkElement)stack.Children[0]).Margin = new Thickness(0, 0, 0, 5);
                    }
                    board.Children.Add(radio);
                }
            }
        }
        ArrangeChoices(false);
        board.SizeChanged += (_, e) =>
        {
            if (e.WidthChanged && (e.NewSize.Width < 476) != (compactChoices.Visibility == Visibility.Visible))
                ArrangeChoices(e.NewSize.Width < 476);
        };
        var heading = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        DockPanel.SetDock(previewBadgeText, Dock.Right);
        previewBadgeText.VerticalAlignment = VerticalAlignment.Center;
        previewBadgeText.Foreground = SoftKeyPopupDesign.SecondaryText;
        previewBadgeText.FontWeight = FontWeights.Normal;
        heading.Children.Add(previewBadgeText);
        heading.Children.Add(SectionHeading("Placering runt tangentbordet", new Thickness(0)));
        heading.SizeChanged += (_, e) => previewBadgeText.Visibility =
            e.NewSize.Width < 410 ? Visibility.Collapsed : Visibility.Visible;

        var card = SoftKeySettingsDesign.Card(new StackPanel
        {
            Children = { heading, stage, compactChoices, SoftKeyPopupDesign.Separator(new Thickness(0, 10, 0, 8)),
                choices[DragKeyPlacement.Floating] }
        });
        return new StackPanel { Children = { card, BuildDragHintStrip() } };
    }

    RadioButton PlacementOption(DragKeyPlacement placement, string label)
    {
        const string group = "DragKeyPlacement";
        RadioButton radio;
        if (placement == DragKeyPlacement.Floating)
        {
            radio = SoftKeySettingsDesign.RadioOption(group, label, "Placera DragKey fritt på skärmen.",
                SoftKeySettingsDesign.Icon("M 2,7 H 14 V 17 H 2 Z M 6,7 V 3 H 18 V 13 H 14"));
            radio.MinHeight = 54;
            radio.Padding = new Thickness(8, 6, 10, 6);
        }
        else
        {
            string chevronData = placement switch
            {
                DragKeyPlacement.Top => "M 4,10 L 8,6 L 12,10",
                DragKeyPlacement.Bottom => "M 4,6 L 8,10 L 12,6",
                DragKeyPlacement.Right => "M 6,4 L 10,8 L 6,12",
                _ => "M 10,4 L 6,8 L 10,12"
            };
            var chevronPath = new Path
            {
                Data = Geometry.Parse(chevronData), Stretch = Stretch.None, StrokeThickness = 2.1,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round, IsHitTestVisible = false
            };
            chevronPath.SetBinding(Shape.StrokeProperty, new Binding
            {
                Path = new PropertyPath(TextElement.ForegroundProperty),
                RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(RadioButton), 1)
            });
            var chevron = new Canvas
            {
                Width = 16, Height = 16, VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center, IsHitTestVisible = false,
                Children = { chevronPath }
            };
            var text = new TextBlock
            {
                Text = label, FontSize = 13, FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center
            };
            var contentStack = new StackPanel
            {
                IsHitTestVisible = false,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            if (placement == DragKeyPlacement.Top)
            {
                contentStack.Orientation = Orientation.Horizontal;
                chevron.Margin = new Thickness(0, 0, 7, 0);
                contentStack.Children.Add(chevron);
                contentStack.Children.Add(text);
            }
            else if (placement == DragKeyPlacement.Bottom)
            {
                contentStack.Orientation = Orientation.Horizontal;
                chevron.Margin = new Thickness(7, 0, 0, 0);
                contentStack.Children.Add(text);
                contentStack.Children.Add(chevron);
            }
            else
            {
                contentStack.Orientation = Orientation.Vertical;
                chevron.Margin = new Thickness(0, 0, 0, 5);
                contentStack.Children.Add(chevron);
                contentStack.Children.Add(text);
            }
            radio = new RadioButton
            {
                GroupName = group,
                Style = DockTabStyle,
                Template = placement switch
                {
                    DragKeyPlacement.Top => TopDockTabTemplate,
                    DragKeyPlacement.Bottom => BottomDockTabTemplate,
                    DragKeyPlacement.Left => LeftDockTabTemplate,
                    _ => RightDockTabTemplate
                },
                Content = contentStack
            };
        }
        AutomationProperties.SetName(radio, label);
        radio.Focusable = false;
        radio.MouseEnter += (_, _) => placementPreview.Hover(placement);
        radio.MouseLeave += (_, _) => placementPreview.Hover(null);
        return radio;
    }

    static RadioButton SizeOption(string name, string detail, bool compact)
    {
        var dot = new Ellipse { Width = 8, Height = 8, Fill = SoftKeyPopupDesign.OnAccentText, Visibility = Visibility.Hidden };
        var ring = new Border
        {
            Width = 19, Height = 19, CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1.6),
            Background = SoftKeyPopupDesign.CardSurface, BorderBrush = SoftKeyPopupDesign.ControlOutline,
            Margin = new Thickness(0, 0, 10, 0), Child = dot
        };
        var heading = new StackPanel
        {
            Orientation = Orientation.Horizontal, Children = { ring, DetailHeading(name) }
        };
        var example = new StackPanel { Orientation = Orientation.Horizontal };
        double size = compact ? 14 : 17;
        for (int i = 0; i < 9; i++)
            example.Children.Add(new Border
            {
                Width = size, Height = size, Margin = new Thickness(1.5, 0, 1.5, 0),
                Background = SoftKeyPopupDesign.CardSurface, BorderBrush = SoftKeyKeyDesign.Outline,
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3.5)
            });
        var strip = new Border
        {
            Background = SoftKeyKeyDesign.DockCapsuleSurface, BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6),
            Padding = new Thickness(3, 4, 3, 4), Child = example
        };
        var content = new StackPanel
        {
            IsHitTestVisible = false,
            Children =
            {
                heading,
                new TextBlock
                {
                    Text = compact ? detail : "", FontSize = 13, Margin = new Thickness(31, 0, 0, 5),
                    Height = 18, Foreground = SoftKeyPopupDesign.SecondaryText
                },
                new Viewbox { StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Center,
                    Height = 28, Child = strip }
            }
        };
        var option = new RadioButton { GroupName = "DragKeySize", Template = SizeCardTemplate, Content = content };
        option.Checked += (_, _) =>
        {
            dot.Visibility = Visibility.Visible;
            ring.Background = ring.BorderBrush = SoftKeyPopupDesign.Accent;
        };
        option.Unchecked += (_, _) =>
        {
            dot.Visibility = Visibility.Hidden;
            ring.Background = SoftKeyPopupDesign.CardSurface;
            ring.BorderBrush = SoftKeyPopupDesign.ControlOutline;
        };
        AutomationProperties.SetName(option, name);
        AutomationProperties.SetHelpText(option, detail);
        return option;
    }

    static ControlTemplate CreatePlacementCardTemplate(bool stretch = false)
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
        content.SetValue(HorizontalAlignmentProperty, stretch ? HorizontalAlignment.Stretch : HorizontalAlignment.Center);
        content.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        surface.AppendChild(content);

        var template = new ControlTemplate(typeof(RadioButton)) { VisualTree = surface };
        var selected = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
        selected.Setters.Add(new Setter(SoftKeyHoverTransition.BackgroundProperty, SelectedCardFill, "Root"));
        selected.Setters.Add(new Setter(SoftKeyHoverTransition.BorderBrushProperty, SoftKeyPopupDesign.ActionBorder, "Root"));
        selected.Setters.Add(new Setter(Control.ForegroundProperty, SoftKeyPopupDesign.ActionText));
        template.Triggers.Add(selected);

        var hovered = new MultiTrigger { Conditions = { new(IsMouseOverProperty, true), new(IsEnabledProperty, true) } };
        if (stretch) hovered.Conditions.Add(new System.Windows.Condition(ToggleButton.IsCheckedProperty, false));
        hovered.Setters.Add(new Setter(SoftKeyHoverTransition.BackgroundProperty, SoftKeyPopupDesign.CardHoverSurface, "Root"));
        hovered.Setters.Add(new Setter(SoftKeyHoverTransition.BorderBrushProperty, SoftKeyPopupDesign.CardHoverBorder, "Root"));
        template.Triggers.Add(hovered);

        var focused = new Trigger { Property = IsKeyboardFocusedProperty, Value = true };
        focused.Setters.Add(new Setter(SoftKeyHoverTransition.BorderBrushProperty, SoftKeyPopupDesign.Accent, "Root"));
        template.Triggers.Add(focused);
        return template;
    }

    static readonly Style DockTabStyle = CreateDockTabStyle();

    static Style CreateDockTabStyle()
    {
        var style = new Style(typeof(RadioButton));
        style.Setters.Add(new Setter(Control.ForegroundProperty, new Binding { Source = SoftKeyPopupDesign.PrimaryText }));
        style.Seal();
        return style;
    }

    static ControlTemplate CreateDockTabTemplate(DragKeyPlacement placement)
    {
        var surface = new FrameworkElementFactory(typeof(Border), "Root");
        surface.SetBinding(Border.CornerRadiusProperty, new Binding
        {
            Path = new PropertyPath(TabCornerRadiusProperty),
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
        });
        surface.SetBinding(Border.BorderThicknessProperty, new Binding(nameof(Control.BorderThickness))
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
        });
        surface.SetValue(UIElement.SnapsToDevicePixelsProperty, true);
        surface.SetValue(SoftKeyHoverTransition.BackgroundProperty, SoftKeyPopupDesign.CardSurface);
        surface.SetValue(SoftKeyHoverTransition.BorderBrushProperty, DockTabBorder);

        var grid = new FrameworkElementFactory(typeof(Grid));
        var edgeBar = new FrameworkElementFactory(typeof(Border), "EdgeBar");
        edgeBar.SetValue(UIElement.IsHitTestVisibleProperty, false);
        edgeBar.SetBinding(UIElement.VisibilityProperty, new Binding
        {
            Path = new PropertyPath(EdgeBarVisibilityProperty),
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
        });
        edgeBar.SetValue(Border.BackgroundProperty, SoftKeyPopupDesign.Accent);
        edgeBar.SetValue(UIElement.OpacityProperty, 0.0);
        switch (placement)
        {
            case DragKeyPlacement.Top:
                edgeBar.SetValue(FrameworkElement.HeightProperty, 3.0);
                edgeBar.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
                edgeBar.SetValue(VerticalAlignmentProperty, VerticalAlignment.Top);
                edgeBar.SetValue(FrameworkElement.MarginProperty, new Thickness(28, 0, 28, 0));
                edgeBar.SetValue(Border.CornerRadiusProperty, new CornerRadius(0, 0, 2, 2));
                break;
            case DragKeyPlacement.Bottom:
                edgeBar.SetValue(FrameworkElement.HeightProperty, 3.0);
                edgeBar.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
                edgeBar.SetValue(VerticalAlignmentProperty, VerticalAlignment.Bottom);
                edgeBar.SetValue(FrameworkElement.MarginProperty, new Thickness(28, 0, 28, 0));
                edgeBar.SetValue(Border.CornerRadiusProperty, new CornerRadius(2, 2, 0, 0));
                break;
            case DragKeyPlacement.Left:
                edgeBar.SetValue(FrameworkElement.WidthProperty, 3.0);
                edgeBar.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Left);
                edgeBar.SetValue(VerticalAlignmentProperty, VerticalAlignment.Stretch);
                edgeBar.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 20, 0, 20));
                edgeBar.SetValue(Border.CornerRadiusProperty, new CornerRadius(0, 2, 2, 0));
                break;
            default:
                edgeBar.SetValue(FrameworkElement.WidthProperty, 3.0);
                edgeBar.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Right);
                edgeBar.SetValue(VerticalAlignmentProperty, VerticalAlignment.Stretch);
                edgeBar.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 20, 0, 20));
                edgeBar.SetValue(Border.CornerRadiusProperty, new CornerRadius(2, 0, 0, 2));
                break;
        }
        grid.AppendChild(edgeBar);

        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        content.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        content.SetBinding(FrameworkElement.MarginProperty, new Binding(nameof(Control.Padding))
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
        });
        grid.AppendChild(content);
        surface.AppendChild(grid);

        var template = new ControlTemplate(typeof(RadioButton)) { VisualTree = surface };

        var hovered = new MultiTrigger
        {
            Conditions =
            {
                new(IsMouseOverProperty, true),
                new(IsEnabledProperty, true),
                new(ToggleButton.IsCheckedProperty, false)
            }
        };
        hovered.Setters.Add(new Setter(SoftKeyHoverTransition.BackgroundProperty, SoftKeyPopupDesign.CardHoverSurface, "Root"));
        hovered.Setters.Add(new Setter(SoftKeyHoverTransition.BorderBrushProperty, SoftKeyPopupDesign.CardHoverBorder, "Root"));
        hovered.Setters.Add(new Setter(Control.ForegroundProperty, SoftKeyPopupDesign.ActionText));
        hovered.Setters.Add(new Setter(UIElement.OpacityProperty, 0.45, "EdgeBar"));
        hovered.Setters.Add(new Setter(Border.BackgroundProperty, SoftKeyPopupDesign.Accent, "EdgeBar"));
        template.Triggers.Add(hovered);

        var selected = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
        selected.Setters.Add(new Setter(SoftKeyHoverTransition.BackgroundProperty, SoftKeyKeyDesign.EnterFace, "Root"));
        selected.Setters.Add(new Setter(SoftKeyHoverTransition.BorderBrushProperty, SoftKeyKeyDesign.EnterFace, "Root"));
        selected.Setters.Add(new Setter(Control.ForegroundProperty, SoftKeyPopupDesign.OnAccentText));
        selected.Setters.Add(new Setter(UIElement.OpacityProperty, 1.0, "EdgeBar"));
        selected.Setters.Add(new Setter(Border.BackgroundProperty, DockTabEdgeHighlight, "EdgeBar"));
        template.Triggers.Add(selected);

        var focused = new Trigger { Property = IsKeyboardFocusedProperty, Value = true };
        focused.Setters.Add(new Setter(SoftKeyHoverTransition.BorderBrushProperty, SoftKeyPopupDesign.Accent, "Root"));
        template.Triggers.Add(focused);

        return template;
    }

    static ControlTemplate CreatePreviewKeyTemplate()
    {
        var border = new FrameworkElementFactory(typeof(Border), "KeyFrame");
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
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
        hovered.Setters.Add(new Setter(Border.BorderBrushProperty, SoftKeyPopupDesign.ActionBorder, "KeyFrame"));
        template.Triggers.Add(hovered);
        return template;
    }

    static Border BuildDragHintStrip()
        => BuildInfoStrip(DragMoveArrowOutline, "Du kan också dra DragKey direkt till en kant.");

    static Border BuildSyncInfoStrip()
        => DetailNote("M 4,7 V 5 A 4,4 0 0 1 12,5 V 7 M 2.5,7 H 13.5 V 15 H 2.5 Z M 8,10 V 12",
            new TextBlock { Text = "Panelstorleken synkas med Windows-inloggningen.", FontSize = 13,
                Foreground = SoftKeyPopupDesign.PrimaryText, TextWrapping = TextWrapping.Wrap });

    static Border DetailNote(string glyph, TextBlock text)
    {
        var note = BuildInfoStrip(glyph, text);
        note.Background = Brushes.Transparent;
        note.Padding = new Thickness(5, 4, 5, 4);
        return note;
    }

    static Border BuildInfoStrip(string glyphData, string text)
        => BuildInfoStrip(glyphData, new TextBlock
        {
            Text = text, FontSize = 11.5, Foreground = SoftKeyPopupDesign.SecondaryText,
            TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center
        });

    static Border BuildInfoStrip(string glyphData, TextBlock note)
    {
        var iconCanvas = new Canvas
        {
            Width = 16, Height = 16, Margin = new Thickness(0, 0, 9, 0),
            VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false
        };
        iconCanvas.Children.Add(new Path
        {
            Data = Geometry.Parse(glyphData), Stroke = SoftKeyPopupDesign.ActionText, StrokeThickness = 1.45,
            StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
        });
        DockPanel.SetDock(iconCanvas, Dock.Left);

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
    {
        bool right = symbol == DragKeySymbol.RightDrag;
        var mouse = new Canvas { Width = 25, Height = 33, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(2, 0, 18, 0), IsHitTestVisible = false };
        mouse.Children.Add(new Path
        {
            Data = Geometry.Parse(right
                ? "M 12.5,1.5 Q 23.5,1.5 23.5,13 V 14.5 H 12.5 Z"
                : "M 10,6 A 2.5,2.5 0 0 1 15,6 V 12 A 2.5,2.5 0 0 1 10,12 Z"),
            Fill = DragLegendBrush
        });
        mouse.Children.Add(new Path
        {
            Data = Geometry.Parse("M 1.5,12 A 11,10.5 0 0 1 23.5,12 V 21 A 11,10.5 0 0 1 1.5,21 Z " +
                "M 1.5,14.5 H 23.5 " + (right ? "M 12.5,1.5 V 14.5" : "M 12.5,1.5 V 4")),
            Stroke = SoftKeyPopupDesign.PrimaryText, StrokeThickness = 1.9, StrokeLineJoin = PenLineJoin.Round
        });
        DockPanel.SetDock(mouse, Dock.Left);
        var text = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock { Text = label, FontSize = 15, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap },
                new TextBlock { Text = description, FontSize = 13, Foreground = SoftKeyPopupDesign.SecondaryText,
                    Margin = new Thickness(0, 2, 0, 0), TextWrapping = TextWrapping.Wrap }
            }
        };
        var option = SoftKeyCheckBox.InlineSwitch(new DockPanel { Children = { mouse, text } });
        AutomationProperties.SetName(option, label);
        AutomationProperties.SetHelpText(option, description);
        return option;
    }
}
