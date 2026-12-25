using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

sealed partial class ThemeWindow
{
    readonly List<RadioButton> profiles = new();
    readonly List<Action<KeyFinish>> refreshControls = new();
    readonly Button finishToggle = SoftKeyButtonDesign.Action("Finjustera  ⌄");
    readonly Button resetFinish = SoftKeyButtonDesign.Action("Återställ profil");
    readonly StackPanel profileSelector;
    readonly StackPanel fineTuning = new();
    Border tuningCard, styles;

    static string ProfileName(KeyProfile profile) => profile switch
    {
        KeyProfile.Mechanical => "Mekanisk",
        KeyProfile.Porcelain => "Porslin",
        KeyProfile.Nordic => "Nordisk",
        _ => "Standard"
    };

    void ChangeFinish(KeyFinish value)
    {
        if (!syncingStyles)
            Change(pending with { Options = pending.Options with { Finish = value.Validated() } });
    }

    void RefreshFinish(KeyFinish value)
    {
        foreach (var radio in profiles) radio.IsChecked = (KeyProfile)radio.Tag == value.Profile;
        foreach (var refresh in refreshControls) refresh(value);
        resetFinish.IsEnabled = value.Custom;
        resetFinish.Opacity = value.Custom ? 1 : 0.5;
    }

    RadioButton ProfileChoice(KeyProfile profile)
    {
        var check = CheckGlyph(10, SoftKeyPopupDesign.IconAccent, 2);
        check.Margin = new Thickness(5, 0, 0, 0);
        string name = ProfileName(profile);
        var face = new Border
        {
            CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1),
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Children = { new TextBlock { Text = name, FontSize = 12.5, FontWeight = FontWeights.SemiBold }, check }
            }
        };
        var radio = new RadioButton
        {
            Template = OptionTemplate, Content = face, Tag = profile, GroupName = nameof(KeyProfile),
            Foreground = SoftKeyPopupDesign.PrimaryText, MinHeight = 38,
            HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch,
            Margin = new Thickness(profile == KeyProfile.Standard ? 0 : 3, 0, profile == KeyProfile.Nordic ? 0 : 3, 0)
        };
        AutomationProperties.SetName(radio, name);
        AutomationProperties.SetHelpText(radio, profile switch
        {
            KeyProfile.Mechanical => "Matt yta med skålade tangenter och tydliga kanter.",
            KeyProfile.Porcelain => "Rundade tangenter med mjuka reflexer.",
            KeyProfile.Nordic => "Låg profil med diskret skugga.",
            _ => "SoftKeys ursprungliga tangentform."
        });
        void Paint()
        {
            bool on = radio.IsChecked == true;
            bool hover = radio.IsMouseOver || radio.IsKeyboardFocusWithin;
            check.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            face.Background = on ? OptionSelectedFill : hover ? SoftKeyPopupDesign.CardHoverSurface : SoftKeyPopupDesign.DialogSurface;
            face.BorderBrush = on ? SoftKeyPopupDesign.ActionBorder : hover ? SoftKeyPopupDesign.ControlOutline : SoftKeyPopupDesign.CardBorder;
        }
        radio.Checked += (_, _) => { Paint(); ChangeFinish(new KeyFinish(profile)); };
        radio.Unchecked += (_, _) => Paint();
        radio.MouseEnter += (_, _) => Paint();
        radio.MouseLeave += (_, _) => Paint();
        radio.IsKeyboardFocusWithinChanged += (_, _) => Paint();
        profiles.Add(radio);
        Paint();
        return radio;
    }

    void AddFinishControl(string name, Func<KeyFinish, int> read, Func<KeyFinish, int, KeyFinish> write)
    {
        var slider = new Slider { Margin = new Thickness(8, 0, 8, 0) };
        SoftKeySettingsDesign.ConfigureSlider(slider, name, read(pending.Options.Finish), 0, 100, KeyFinish.Step);
        var down = SoftKeySettingsDesign.CreateStepButton("−", "Minska " + name.ToLowerInvariant(), () => slider.Value -= KeyFinish.Step);
        var up = SoftKeySettingsDesign.CreateStepButton("+", "Öka " + name.ToLowerInvariant(), () => slider.Value += KeyFinish.Step);
        var label = new TextBlock { Text = name, Width = 96, FontSize = 12.5, FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.PrimaryText, VerticalAlignment = VerticalAlignment.Center };
        var percent = new TextBlock { Width = 55, TextAlignment = TextAlignment.Right, FontSize = 12,
            Foreground = SoftKeyPopupDesign.ActionText, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(percent, Dock.Right);
        DockPanel.SetDock(up, Dock.Right);
        fineTuning.Children.Add(new DockPanel { Margin = new Thickness(0, 5, 0, 0), Children = { label, down, percent, up, slider } });
        slider.ValueChanged += (_, _) => ChangeFinish(write(pending.Options.Finish, (int)slider.Value));
        refreshControls.Add(value =>
        {
            int v = read(value);
            slider.Value = v;
            percent.Text = $"{v} %";
            down.IsEnabled = v > 0;
            up.IsEnabled = v < 100;
            down.Opacity = down.IsEnabled ? 1 : 0.45;
            up.Opacity = up.IsEnabled ? 1 : 0.45;
        });
    }

    StackPanel ProfileSelector()
    {
        var row = new UniformGrid { Rows = 1, Columns = 4, Margin = new Thickness(0, 8, 0, 0) };
        foreach (var profile in Enum.GetValues<KeyProfile>()) row.Children.Add(ProfileChoice(profile));
        var heading = new TextBlock
        {
            Text = "Tangentprofil", FontSize = 13.5, FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center, Foreground = SoftKeyPopupDesign.PrimaryText
        };
        finishToggle.Width = 110;
        resetFinish.Width = 112;
        resetFinish.Visibility = Visibility.Collapsed;
        resetFinish.Click += (_, _) => ChangeFinish(new KeyFinish(pending.Options.Finish.Profile));
        DockPanel.SetDock(finishToggle, Dock.Right);
        DockPanel.SetDock(resetFinish, Dock.Right);
        var header = new DockPanel { Children = { finishToggle, resetFinish, heading } };
        AddFinishControl("Glans", f => f.Values.Gloss, (f, n) => f with { Gloss = n });
        AddFinishControl("Skuggstyrka", f => f.Values.Shadow, (f, n) => f with { Shadow = n });
        AddFinishControl("Hörnradie", f => f.Values.Rounding, (f, n) => f with { Rounding = n });
        AddFinishControl("Skålning", f => f.Values.Dish, (f, n) => f with { Dish = n });
        finishToggle.Click += (_, _) =>
        {
            bool expand = tuningCard.Visibility != Visibility.Visible;
            tuningCard.Visibility = expand ? Visibility.Visible : Visibility.Hidden;
            styles.Visibility = expand ? Visibility.Hidden : Visibility.Visible;
            resetFinish.Visibility = expand ? Visibility.Visible : Visibility.Collapsed;
            finishToggle.Content = expand ? "Fäll ihop  ⌃" : "Finjustera  ⌄";
            AutomationProperties.SetName(finishToggle, expand ? "Fäll ihop finjustering" : "Finjustera tangentprofil");
        };
        AutomationProperties.SetName(finishToggle, "Finjustera tangentprofil");
        return new StackPanel { Margin = new Thickness(0, 8, 0, 0), Children = { header, row } };
    }
}
