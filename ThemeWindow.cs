using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

sealed partial class ThemeWindow : Window
{
    readonly RadioButton light, dark, system;
    readonly Settings settings;
    readonly TabControl tabs = SoftKeyTabDesign.Headers("Utseende", "Stil", "Kontrast", "Återkoppling");
    readonly ThemeSamples sample = new();
    readonly TextBlock previewBadge = new()
    {
        FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.ActionText
    };
    readonly ScrollViewer scroll = new()
    {
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
    };
    readonly Button cancel = SoftKeyButtonDesign.Action("Avbryt"), apply = SoftKeyButtonDesign.Apply(),
        ok = SoftKeyButtonDesign.Action("OK", true);
    readonly Func<ThemeChoice, Task<bool>> save;
    readonly ProgressBar progress = new()
    {
        Maximum = 100, Height = 8, Margin = new Thickness(0, 14, 0, 14),
        Background = SoftKeyPopupDesign.ActionSurface, Foreground = SoftKeyPopupDesign.Accent,
        Template = SoftKeyPopupDesign.ProgressTemplate
    };
    readonly TextBlock progressPercentText = new()
    {
        Text = "0 %", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.ActionText
    };
    readonly TextBlock status = new()
    {
        FontSize = 12, Foreground = SoftKeyPopupDesign.SecondaryText, TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 2, 0, 0)
    };
    readonly Border[] savingStepChips = new Border[3];
    readonly TextBlock[] savingStepIcons = new TextBlock[3];
    readonly TextBlock[] savingStepLabels = new TextBlock[3];
    readonly DockPanel previewHeader = new() { Margin = new Thickness(0, 0, 0, 8), LastChildFill = false };
    readonly Grid bodyGrid = new();
    readonly Grid choices = new();
    readonly Border loading;
    readonly TextBlock error = new()
    {
        Visibility = Visibility.Collapsed, TextWrapping = TextWrapping.Wrap,
        Foreground = SoftKeyPopupDesign.ErrorText, Margin = new Thickness(2, 8, 2, 0)
    };
    ThemeChoice applied, pending;
    readonly Func<SignInThemeSettings?> readSignIn;
    readonly Func<bool?> readLiveDark;
    readonly Func<ThemeAccent?> readLiveAccent;
    readonly TextBlock syncHint = new()
    {
        Text = "Välj Verkställ för att synka temat med Windows-inloggningen.",
        Foreground = SoftKeyPopupDesign.SecondaryText, FontSize = 12.5,
        TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 8, 2, 0), Visibility = Visibility.Collapsed
    };
    bool closed, signInPending;
    int lastPreviewPage = -1;
    internal bool Saving { get; private set; }

    internal ThemeWindow(Settings settings, Func<ThemeChoice, Task<bool>> save,
        Func<SignInThemeSettings?> readSignIn = null, Func<bool?> readLiveDark = null, Func<ThemeAccent?> readLiveAccent = null)
    {
        this.save = save;
        this.readSignIn = readSignIn;
        this.readLiveDark = readLiveDark;
        this.readLiveAccent = readLiveAccent;
        Title = "Tema";
        ShowActivated = ShowInTaskbar = false;
        Topmost = settings.AlwaysOnTop;
        this.settings = settings;
        applied = pending = ThemeChoice.From(settings);

        var previewTitle = new TextBlock
        {
            Text = "Förhandsvisning", FontSize = 14, FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.PrimaryText, VerticalAlignment = VerticalAlignment.Center
        };
        var badgePill = new Border
        {
            CornerRadius = new CornerRadius(11), Padding = new Thickness(9, 2, 9, 2),
            Background = SoftKeyPopupDesign.ActionSurface, BorderBrush = SoftKeyPopupDesign.ActionBorder,
            BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center,
            Child = previewBadge
        };
        DockPanel.SetDock(previewTitle, Dock.Left);
        DockPanel.SetDock(badgePill, Dock.Right);
        previewHeader.Children.Add(previewTitle);
        previewHeader.Children.Add(badgePill);

        var preview = SoftKeySettingsDesign.Card(new StackPanel { Children = { previewHeader, sample } });

        light = Mode("Ljust", ThemeThumbKind.Light);
        dark = Mode("Mörkt", ThemeThumbKind.Dark);
        system = Mode("Följ Windows", ThemeThumbKind.System);

        choices.Children.Add(AppearancePage());
        choices.Children.Add(StylePage());
        choices.Children.Add(ContrastPage());
        choices.Children.Add(FeedbackPage());

        loading = BuildSavingCard();
        loading.Visibility = Visibility.Collapsed;

        SoftKeyTabDesign.WrapHeadersBelow(tabs, 322);
        tabs.Margin = new Thickness(0, 0, 0, 12);
        tabs.SelectedIndex = 0;
        tabs.SelectionChanged += (_, e) =>
        {
            if (e.Source != tabs) return;
            scroll.ScrollToTop();
            RefreshPreview();
        };
        RefreshPreview();

        AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
        AutomationProperties.SetLiveSetting(error, AutomationLiveSetting.Assertive);
        AutomationProperties.SetName(progress, "Temabyte");

        var contentGrid = new Grid { Margin = new Thickness(0, 10, 0, 0), Children = { choices, loading } };
        bodyGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        bodyGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(contentGrid, 1);
        bodyGrid.Children.Add(preview);
        bodyGrid.Children.Add(contentGrid);
        LockBodyHeight(552);
        var body = new StackPanel
        {
            Children = { bodyGrid, syncHint, error }
        };
        scroll.Content = body;
        var panel = SoftKeyPopupDesign.Sections(552, new StackPanel { Children = { tabs, scroll } },
            SoftKeyButtonDesign.Row(cancel, apply, ok));
        panel.SizeChanged += (_, e) => { if (e.WidthChanged && e.NewSize.Width > 0) LockBodyHeight(e.NewSize.Width); };
        Content = SoftKeyPopupDesign.Frame(Title, panel, Close, () => { if (!Saving) DragMove(); },
            SoftKeyPopupDesign.TitleIcon(KeyboardWindow.ThemeIcon));
        SoftKeySettingsDesign.FitDialog(this, panel, scroll, 205, cancel, apply, ok);
        SoftKeyPopupDesign.KeepResizeInWorkArea(this);
        cancel.IsCancel = ok.IsDefault = true;
        cancel.Click += (_, _) => Close();
        apply.Click += async (_, _) => await CommitAsync(false);
        ok.Click += async (_, _) => await CommitAsync(true);
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; Close(); } };
        Closing += (_, e) => { if (Saving && Owner?.IsVisible == true) e.Cancel = true; };
        Closed += (_, _) => { closed = true; sample.Stop(); };
    }

    Border BuildSavingCard()
    {
        var iconTile = new Border
        {
            Width = 40, Height = 40, CornerRadius = new CornerRadius(10),
            Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center,
            Background = SoftKeyPopupDesign.ActionSurface, BorderBrush = SoftKeyPopupDesign.ActionBorder,
            BorderThickness = new Thickness(1),
            Child = SoftKeyPopupDesign.TitleIcon(KeyboardWindow.ThemeIcon)
        };
        var percentPill = new Border
        {
            CornerRadius = new CornerRadius(11), Padding = new Thickness(9, 3, 9, 3),
            VerticalAlignment = VerticalAlignment.Top, Background = SoftKeyPopupDesign.ActionSurface,
            Child = progressPercentText
        };
        var headingStack = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock
                {
                    Text = "Uppdaterar utseendet", FontSize = 14, FontWeight = FontWeights.SemiBold,
                    Foreground = SoftKeyPopupDesign.PrimaryText
                },
                status
            }
        };
        var header = new DockPanel();
        DockPanel.SetDock(iconTile, Dock.Left);
        DockPanel.SetDock(percentPill, Dock.Right);
        header.Children.Add(iconTile);
        header.Children.Add(percentPill);
        header.Children.Add(headingStack);

        var stepNames = new[] { "Färger bytta", "Layout klar", "Sparar profil" };
        var stepsGrid = new UniformGrid { Rows = 1, Columns = 3 };
        for (int i = 0; i < 3; i++)
        {
            var icon = new TextBlock
            {
                Text = "○", FontSize = 11, FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0)
            };
            var label = new TextBlock
            {
                Text = stepNames[i], FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            var chip = new Border
            {
                CornerRadius = new CornerRadius(7), BorderThickness = new Thickness(1),
                Padding = new Thickness(9, 6, 9, 6),
                Margin = new Thickness(i == 0 ? 0 : 4, 0, i == 2 ? 0 : 4, 0),
                Child = new StackPanel
                {
                    Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center,
                    Children = { icon, label }
                }
            };
            savingStepChips[i] = chip;
            savingStepIcons[i] = icon;
            savingStepLabels[i] = label;
            stepsGrid.Children.Add(chip);
        }

        UpdateSavingSteps(0);
        var card = SoftKeySettingsDesign.Card(new StackPanel { Children = { header, progress, stepsGrid } });
        card.Padding = new Thickness(16, 16, 16, 16);
        card.VerticalAlignment = VerticalAlignment.Center;
        return card;
    }

    void UpdateSavingSteps(int percent)
    {
        for (int i = 0; i < 3; i++)
        {
            bool done = i == 0 ? percent >= 33 : i == 1 ? percent >= 67 : percent >= 100;
            bool active = !done && (i == 0 ? percent < 33 : i == 1 ? percent >= 33 && percent < 67 : percent >= 67);
            savingStepChips[i].Background = active ? SoftKeyPopupDesign.ActionSurface : SoftKeyPopupDesign.DialogSurface;
            savingStepChips[i].BorderBrush = active ? SoftKeyPopupDesign.ActionBorder : SoftKeyPopupDesign.CardBorder;
            savingStepIcons[i].Text = done ? "✓" : active ? "●" : "○";
            savingStepIcons[i].Foreground = done ? SoftKeyPopupDesign.SuccessText
                : active ? SoftKeyPopupDesign.ActionText : SoftKeyPopupDesign.SecondaryText;
            savingStepLabels[i].Foreground = active ? SoftKeyPopupDesign.ActionText
                : done ? SoftKeyPopupDesign.PrimaryText : SoftKeyPopupDesign.SecondaryText;
            savingStepLabels[i].FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
        }
    }

    internal void RefreshWindowsPreview()
    {
        if (Saving || closed) return;
        if (pending.Options.FollowWindows) RefreshPreview();
        else RefreshSyncState();
    }

    void Change(ThemeChoice value)
    {
        if (Saving || pending == value) return;
        pending = value;
        error.Visibility = Visibility.Collapsed;
        RefreshPreview();
    }

    void LockBodyHeight(double panelWidth)
    {
        double contentWidth = Math.Max(248, panelWidth - 32);
        double previewInnerWidth = Math.Max(200, contentWidth - 26);
        previewHeader.Measure(new Size(previewInnerWidth, double.PositiveInfinity));
        double headerHeight = previewHeader.DesiredSize.Height;
        double maxHeight = 0;
        for (int i = 0; i < choices.Children.Count; i++)
        {
            var child = choices.Children[i];
            var previous = child.Visibility;
            if (previous == Visibility.Collapsed) child.Visibility = Visibility.Hidden;
            child.Measure(new Size(contentWidth, double.PositiveInfinity));
            double pageHeight = child.DesiredSize.Height;
            if (previous == Visibility.Collapsed) child.Visibility = previous;
            double stageHeight = (i == 1 ? 120.0 : 208.0) * (previewInnerWidth / 480.0);
            double previewHeight = 22.0 + headerHeight + stageHeight;
            maxHeight = Math.Max(maxHeight, previewHeight + 10.0 + pageHeight);
        }
        bodyGrid.MinHeight = Math.Ceiling(maxHeight);
    }

    void RefreshPreview()
    {
        int page = tabs.SelectedIndex;
        for (int i = 0; i < choices.Children.Count; i++)
            choices.Children[i].Visibility = i == page ? Visibility.Visible : Visibility.Collapsed;

        var resolved = pending.Resolve();
        if (page == 0)
        {
            string modeText = pending.Options.FollowWindows
                ? $"Följ Windows ({(resolved.Dark ? "Mörkt" : "Ljust")})"
                : pending.Dark ? "Mörkt" : "Ljust";
            previewBadge.Text = $"{modeText} · {ThemePalette.Name(resolved.Options.Accent)}";
        }
        else if (page == 1)
        {
            var finish = resolved.Options.Finish;
            string profile = finish.Custom ? "Anpassad" : ProfileName(finish.Profile);
            previewBadge.Text = $"{ThemePalette.StyleName(resolved.Options.Style)} · {profile} · 3D {resolved.Options.EffectiveDepth3D} %";
        }
        else if (page == 2)
        {
            previewBadge.Text = pending.Options.Contrast switch
            {
                KeyContrast.Soft => "Mjuk kontrast",
                KeyContrast.Strong => "Förstärkt kontrast",
                _ => "Standard"
            };
        }
        else
        {
            previewBadge.Text = pending.Options.Feedback switch
            {
                KeyFeedback.Subtle => "Diskret återkoppling",
                KeyFeedback.Clear => "Tydlig återkoppling",
                _ => "Standard"
            };
        }

        UpdateModeThumbnails(resolved);
        UpdateStyleThumbnails(resolved);
        sample.Show(page, resolved, settings);
        if (page != lastPreviewPage)
        {
            lastPreviewPage = page;
            FadeIn(sample);
        }
        RefreshSyncState();
    }

    bool IsSignInSynced(ThemeChoice choice)
    {
        if (readSignIn == null) return true;
        var installed = readSignIn();
        bool? liveDark = readLiveDark != null ? readLiveDark() : installed?.Dark;
        ThemeAccent? liveAccent = readLiveAccent != null ? readLiveAccent() : installed?.Accent;
        return choice.ToSignIn().IsSyncedWith(installed, liveDark, liveAccent);
    }

    void RefreshSyncState()
    {
        if (readSignIn != null) signInPending = !IsSignInSynced(applied);
        syncHint.Visibility = signInPending && pending == applied && error.Visibility != Visibility.Visible
            ? Visibility.Visible : Visibility.Collapsed;
        SoftKeyButtonDesign.SetApplyState(apply, signInPending || pending != applied);
    }

    static void FadeIn(UIElement element)
    {
        if (element?.IsVisible == true && SystemParameters.ClientAreaAnimation && element.Opacity == 1)
            element.BeginAnimation(OpacityProperty, new DoubleAnimation(0.78, 1, SoftKeyHoverTransition.Duration)
                { EasingFunction = SoftKeyHoverTransition.Easing(), FillBehavior = FillBehavior.Stop });
    }

    async Task Step(int percent, string caption)
    {
        status.Text = caption;
        progressPercentText.Text = $"{percent} %";
        UpdateSavingSteps(percent);
        double previous = progress.Value;
        progress.Value = percent;
        progress.BringIntoView();
        if (percent > previous && SystemParameters.ClientAreaAnimation &&
            progress.Template.FindName("PART_Indicator", progress) is FrameworkElement fill)
        {
            var scale = new ScaleTransform();
            fill.RenderTransform = scale;
            scale.BeginAnimation(ScaleTransform.ScaleXProperty,
                new DoubleAnimation(previous / percent, 1, TimeSpan.FromMilliseconds(130))
                { EasingFunction = SoftKeyHoverTransition.Easing(), FillBehavior = FillBehavior.Stop });
        }
        await Dispatcher.Yield(DispatcherPriority.Background);
        // Keep completed stages readable, without estimating elapsed or remaining time.
        await Task.Delay(percent == 100 ? 300 : 180);
    }

    async Task CommitAsync(bool close)
    {
        if (Saving || closed) return;
        var next = pending;
        RefreshSyncState();
        if (next == applied && !signInPending) { if (close) Close(); return; }
        Saving = true;
        sample.Stop();
        bool saved = false;
        bool desktopSaved = false;
        string signInWarning = null;
        tabs.IsEnabled = choices.IsEnabled = cancel.IsEnabled = apply.IsEnabled = ok.IsEnabled = false;
        cancel.Opacity = ok.Opacity = apply.Opacity = 0.45;
        choices.Visibility = Visibility.Hidden;
        syncHint.Visibility = Visibility.Collapsed;
        loading.Visibility = Visibility.Visible;
        error.Visibility = Visibility.Collapsed;
        try
        {
            await Step(0, "Förbereder temabyte");
            if (closed) return;
            SoftKeyTheme.Apply(next);
            FadeIn(Owner?.Content as UIElement);
            await Step(33, "Färgerna har bytts");
            if (closed) return;
            Owner?.UpdateLayout();
            UpdateLayout();
            await Step(67, readSignIn == null ? "Sparar temat och uppdaterar fönsterfärgerna"
                : "Sparar temat för skrivbordet och Windows-inloggningen");
            try
            {
                if (closed || !await save(next)) return;
                if (readSignIn != null && !IsSignInSynced(next))
                    throw new InvalidOperationException("Sparat för skrivbordet. Välj Verkställ för att synka Windows-inloggningen igen.");
                saved = desktopSaved = true;
                signInPending = false;
            }
            catch (InvalidOperationException ex)
            {
                // Desktop settings were written; only the optional Windows sign-in sync failed or was cancelled.
                desktopSaved = true;
                signInPending = true;
                signInWarning = ex.Message;
                applied = next;
                return;
            }
            applied = next;
            await Step(100, "Temat är sparat");
        }
        catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex))
        {
            System.Diagnostics.Trace.TraceWarning("Theme switch failed ({0}).", ex.GetType().Name);
        }
        finally
        {
            if (!desktopSaved || applied.Options.FollowWindows) SoftKeyTheme.Apply(applied);
            Saving = false;
            if (!closed)
            {
                loading.Visibility = Visibility.Collapsed;
                choices.Visibility = Visibility.Visible;
                tabs.IsEnabled = choices.IsEnabled = cancel.IsEnabled = ok.IsEnabled = true;
                cancel.Opacity = ok.Opacity = 1;
                RefreshPreview();
                if (!saved)
                {
                    error.Text = signInWarning ?? "Det gick inte att byta tema. Det tidigare temat är kvar.";
                    syncHint.Visibility = Visibility.Collapsed;
                    error.Visibility = Visibility.Visible;
                    error.BringIntoView();
                }
            }
        }
        if (saved && close && !closed) Close();
    }
}
