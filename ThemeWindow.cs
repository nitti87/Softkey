using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

sealed class ThemeWindow : Window
{
    readonly RadioButton light, dark;
    readonly Button cancel = SoftKeyButtonDesign.Action("Avbryt"), apply = SoftKeyButtonDesign.Apply(),
        ok = SoftKeyButtonDesign.Action("OK", true);
    readonly Func<bool, bool> save;
    readonly ProgressBar progress = new()
    {
        Maximum = 100, Height = 7, Margin = new Thickness(0, 10, 0, 0),
        Background = SoftKeyPopupDesign.ActionSurface, Foreground = SoftKeyPopupDesign.Accent,
        Template = SoftKeyPopupDesign.ProgressTemplate
    };
    readonly TextBlock status = new() { FontSize = 14, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
    readonly Grid choices = new();
    readonly TextBlock label = Heading("Välj tema");
    readonly StackPanel loading = new() { Visibility = Visibility.Collapsed, VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(16, 0, 16, 0) };
    readonly TextBlock error = new() { Visibility = Visibility.Collapsed, TextWrapping = TextWrapping.Wrap,
        Foreground = SoftKeyPopupDesign.ErrorText, Margin = new Thickness(2, 8, 2, 0) };
    bool appliedDark, closed;
    internal bool Saving { get; private set; }

    internal ThemeWindow(Settings settings, Func<bool, bool> save)
    {
        this.save = save;
        Title = "Tema";
        ShowActivated = ShowInTaskbar = false;
        Topmost = settings.AlwaysOnTop;
        appliedDark = settings.DarkTheme;
        var sample = new Image { IsHitTestVisible = false };
        AutomationProperties.SetName(sample, "Förhandsvisning av SoftKey");
        var preview = SoftKeySettingsDesign.Card(new StackPanel
        {
            Children = { Heading("Förhandsvisning"), sample }
        });
        label.Margin = new Thickness(1, 15, 0, 9);
        light = Option("Ljust", "M10,5.5 A4.5,4.5 0 1 0 10.01,5.5 M10,0 V3 M10,17 V20 M0,10 H3 M17,10 H20 " +
            "M3,3 L5,5 M15,15 L17,17 M3,17 L5,15 M15,5 L17,3");
        dark = Option("Mörkt", "M10,1 A9,9 0 1 0 19,12 A8.5,8.5 0 0 1 10,1 Z");
        choices.ColumnDefinitions.Add(new ColumnDefinition());
        choices.ColumnDefinitions.Add(new ColumnDefinition());
        choices.Children.Add(light);
        choices.Children.Add(dark);
        Grid.SetColumn(dark, 1);
        light.Margin = new Thickness(0, 0, 6, 0);
        dark.Margin = new Thickness(6, 0, 0, 0);
        void Preview(bool selected)
        {
            sample.Source = ThemePreview.Draw(selected, settings);
            FadeIn(sample);
            error.Visibility = Visibility.Collapsed;
            SoftKeyButtonDesign.SetApplyState(apply, selected != appliedDark);
        }
        light.Checked += (_, _) => Preview(false);
        dark.Checked += (_, _) => Preview(true);
        (appliedDark ? dark : light).IsChecked = true;
        AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
        AutomationProperties.SetLiveSetting(error, AutomationLiveSetting.Assertive);
        AutomationProperties.SetName(progress, "Temabyte");
        loading.Children.Add(status);
        loading.Children.Add(progress);
        var body = new StackPanel
        {
            Children = { preview, label, new Grid { Children = { choices, loading } }, error }
        };
        var scroll = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        var panel = SoftKeyPopupDesign.Sections(716, scroll, SoftKeyButtonDesign.Row(cancel, apply, ok));
        Content = SoftKeyPopupDesign.Frame(Title, panel, Close, () => { if (!Saving) DragMove(); },
            SoftKeyPopupDesign.TitleIcon(KeyboardWindow.ThemeIcon));
        SoftKeySettingsDesign.FitDialog(this, panel, scroll, 164, cancel, apply, ok);
        SoftKeyPopupDesign.KeepResizeInWorkArea(this);
        cancel.IsCancel = ok.IsDefault = true;
        cancel.Click += (_, _) => Close();
        apply.Click += async (_, _) => await CommitAsync(false);
        ok.Click += async (_, _) => await CommitAsync(true);
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; Close(); } };
        Closing += (_, e) => { if (Saving && Owner?.IsVisible == true) e.Cancel = true; };
        Closed += (_, _) => closed = true;
    }

    static TextBlock Heading(string title) => new()
    {
        Text = title, FontSize = 15, FontWeight = FontWeights.Bold, Margin = new Thickness(1, 0, 0, 9)
    };

    static RadioButton Option(string name, string glyph)
    {
        var option = SoftKeyCheckBox.RadioRow("SoftKeyTheme", new DockPanel
        {
            Children =
            {
                SoftKeySettingsDesign.Icon(glyph, highlightedCard: true),
                new TextBlock { Text = name, FontSize = 15, FontWeight = FontWeights.SemiBold,
                    VerticalAlignment = VerticalAlignment.Center }
            }
        });
        AutomationProperties.SetName(option, name);
        option.Template = SoftKeyCheckBox.HighlightedRadioRowTemplate;
        option.MinHeight = 62;
        return option;
    }

    static void FadeIn(UIElement element)
    {
        if (element?.IsVisible == true && SystemParameters.ClientAreaAnimation && element.Opacity == 1)
            element.BeginAnimation(OpacityProperty, new DoubleAnimation(0.78, 1, SoftKeyHoverTransition.Duration)
                { EasingFunction = SoftKeyHoverTransition.Easing(), FillBehavior = FillBehavior.Stop });
    }

    async Task Step(int percent, string caption)
    {
        status.Text = $"{caption}  ·  {percent} %";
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
        bool next = dark.IsChecked == true;
        if (next == appliedDark) { if (close) Close(); return; }
        Saving = true;
        bool saved = false;
        choices.IsEnabled = cancel.IsEnabled = apply.IsEnabled = ok.IsEnabled = false;
        cancel.Opacity = ok.Opacity = apply.Opacity = 0.45;
        label.Text = next ? "Byter till mörkt tema" : "Byter till ljust tema";
        choices.Visibility = Visibility.Hidden;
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
            await Step(67, "Sparar temat");
            if (closed || !save(next)) return;
            saved = true;
            appliedDark = next;
            await Step(100, "Temat är sparat");
        }
        catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex))
        {
            System.Diagnostics.Trace.TraceWarning("Theme switch failed ({0}).", ex.GetType().Name);
        }
        finally
        {
            if (!saved) SoftKeyTheme.Apply(appliedDark);
            Saving = false;
            if (!closed)
            {
                label.Text = "Välj tema";
                loading.Visibility = Visibility.Collapsed;
                choices.Visibility = Visibility.Visible;
                choices.IsEnabled = cancel.IsEnabled = ok.IsEnabled = true;
                cancel.Opacity = ok.Opacity = 1;
                SoftKeyButtonDesign.SetApplyState(apply, next != appliedDark);
                if (!saved)
                {
                    error.Text = "Det gick inte att byta tema. Det tidigare temat är kvar.";
                    error.Visibility = Visibility.Visible;
                    error.BringIntoView();
                }
            }
        }
        if (saved && close && !closed) Close();
    }
}
