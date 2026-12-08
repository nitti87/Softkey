using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

sealed class KeyboardSettingsWindow : Window
{
    const double PreviewKeyboardHeight = 216;
    const double KeyboardPageWidth = 552, OtherSettingsPageWidth = SoftKeySettingsDesign.Width;
    readonly record struct Choices(KeyboardLayoutSettings Layout, bool ApplyToSignIn, bool MenuAbove);
    readonly Slider horizontal = new(), vertical = new(), fontSize = new();
    readonly List<Button> sampleKeys = new();
    readonly bool previewEmojiEnabled;
    readonly bool previewEmojiColor;
    readonly string previewEmojiSymbol;
    internal bool IsSaving { get; private set; }
    readonly TextBlock error = new()
    {
        Foreground = SoftKeyPopupDesign.ErrorText, TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(2, 8, 2, 0), Visibility = Visibility.Collapsed
    };

    public KeyboardSettingsWindow(Settings settings, bool canApplyToSignIn,
        Func<KeyboardLayoutSettings, bool, bool, Task<bool>> save)
    {
        Title = "Tangentbordsinställningar";
        ShowActivated = ShowInTaskbar = false;
        Topmost = settings.AlwaysOnTop;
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
        var tabs = SoftKeyTabDesign.Headers("Tangentbord", "Övriga inställningar");
        var keyboardPage = new ScrollViewer { Content = controls, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var otherPage = new ScrollViewer
        {
            Content = otherSettings, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Visibility = Visibility.Collapsed
        };
        var pages = new Grid { Margin = new Thickness(0, 12, 0, 0), Children = { keyboardPage, otherPage } };
        tabs.SelectedIndex = 0;
        AutomationProperties.SetLiveSetting(error, AutomationLiveSetting.Polite);
        UpdatePreview();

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
        if (signIn != null)
        {
            signIn.Checked += ChoiceEdited;
            signIn.Unchecked += ChoiceEdited;
        }
        RefreshApplyButton();

        Choices ReadChoices() => new(new KeyboardLayoutSettings((int)horizontal.Value, (int)vertical.Value, (int)fontSize.Value),
            signIn?.IsChecked == true, above.IsChecked == true);
        Choices ReadStoredChoices() => new(KeyboardLayoutSettings.From(settings),
            canApplyToSignIn && settings.ShareKeyboardLayoutAtSignIn, settings.MenuAboveDragKey);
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
                saved = await save(choices.Layout, choices.ApplyToSignIn, choices.MenuAbove);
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
            bool showOther = tabs.SelectedIndex == 1;
            keyboardPage.Visibility = showOther ? Visibility.Collapsed : Visibility.Visible;
            otherPage.Visibility = showOther ? Visibility.Visible : Visibility.Collapsed;
            double newWidth = Math.Min(showOther ? OtherSettingsPageWidth : KeyboardPageWidth, availableWidth);
            panel.Width = newWidth;
            cancel.Width = apply.Width = ok.Width = Math.Min(90, (newWidth - 44) / 3);

            SoftKeyTabDesign.ResizePage(pageViewport, pages, newWidth - contentInset, animate);
            SoftKeyTabDesign.AnimateSize(panel, WidthProperty, oldWidth, newWidth, animate);
        }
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
