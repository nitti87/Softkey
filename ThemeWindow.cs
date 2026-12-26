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
    readonly DockPanel previewHeader = new() { Margin = new Thickness(0, 0, 0, 8), LastChildFill = false };
    readonly Grid bodyGrid = new();
    readonly Grid choices = new();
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

        AutomationProperties.SetLiveSetting(error, AutomationLiveSetting.Assertive);

        choices.Margin = new Thickness(0, 10, 0, 0);
        bodyGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        bodyGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(choices, 1);
        bodyGrid.Children.Add(preview);
        bodyGrid.Children.Add(choices);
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
        SoftKeyButtonDesign.SetApplyState(apply, signInPending || pending != applied, Saving);
    }

    void SetSaveControls(bool enabled)
    {
        tabs.IsEnabled = choices.IsEnabled = cancel.IsEnabled = ok.IsEnabled = enabled;
        SoftKeyButtonDesign.SetApplyState(apply, signInPending || pending != applied, Saving);
    }

    static void FadeIn(UIElement element)
    {
        if (element?.IsVisible == true && SystemParameters.ClientAreaAnimation && element.Opacity == 1)
            element.BeginAnimation(OpacityProperty, new DoubleAnimation(0.78, 1, SoftKeyHoverTransition.Duration)
                { EasingFunction = SoftKeyHoverTransition.Easing(), FillBehavior = FillBehavior.Stop });
    }

    async Task CommitAsync(bool close)
    {
        if (Saving || closed) return;
        var next = pending;
        RefreshSyncState();
        if (next == applied && !signInPending) { if (close) Close(); return; }
        Saving = true;
        sample.Stop();
        SetSaveControls(false);
        syncHint.Visibility = Visibility.Collapsed;
        error.Visibility = Visibility.Collapsed;
        bool saved = false;
        bool desktopSaved = false;
        string signInWarning = null;
        KeyboardSettingsProgressWindow progress = null;
        try
        {
            progress = new KeyboardSettingsProgressWindow(this, readSignIn != null, "Sparar tema…");
            progress.Show();
            await Dispatcher.Yield(DispatcherPriority.Background);
            if (closed) return;
            SoftKeyTheme.Apply(next);
            Owner?.UpdateLayout();
            UpdateLayout();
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
        }
        catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex))
        {
            System.Diagnostics.Trace.TraceWarning("Theme switch failed ({0}).", ex.GetType().Name);
        }
        finally
        {
            if (!desktopSaved || applied.Options.FollowWindows) SoftKeyTheme.Apply(applied);
            if (!closed && progress != null) await progress.FinishAsync();
            Saving = false;
            if (!closed)
            {
                SetSaveControls(true);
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
