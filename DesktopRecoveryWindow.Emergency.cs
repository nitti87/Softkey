using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

sealed partial class DesktopRecoveryWindow
{
    const string KeyboardOutline = "M 2,4 H 18 Q 19,4 19,5 V 15 Q 19,16 18,16 H 2 Q 1,16 1,15 V 5 Q 1,4 2,4 Z M 5,8 H 6 M 9.5,8 H 10.5 M 14,8 H 15 M 5,12 H 6 M 9.5,12 H 15";
    const string PowerOutline = "M 10,1 V 10 M 5.5,4 A 8,8 0 1 0 14.5,4";
    const string Instruction = "Klicka eller vila pekaren på ditt val.";
    const string KeyboardTip = "Skriv utan klick i Windows skärmtangentbord\nAlternativ → Hovra över tangenter";
    static readonly SoftKeyButtonDesign.ActionColors RestartColors = new(
        SoftKeyPopupDesign.ErrorSurface, SoftKeyPopupDesign.ErrorText, SoftKeyPopupDesign.ErrorText,
        SoftKeyKeyDesign.FrozenBrush(0xF5, 0xDC, 0xD4), SoftKeyPopupDesign.ErrorBorder);
    static readonly SoftKeyButtonDesign.ActionColors RetryColors = new(
        SoftKeyPopupDesign.PracticeSurface, SoftKeyPopupDesign.ActionText, SoftKeyPopupDesign.Accent,
        SoftKeyPopupDesign.ActionSurface, SoftKeyPopupDesign.ActionPressed);

    // All operations are supplied by the independent startup helper. No keyboard dispatcher,
    // settings file or running Autoclick service is required to use these controls.
    internal DesktopRecoveryWindow(Func<bool> needed, Func<CancellationToken, Task<bool>> retry,
        Func<bool> openKeyboard, Func<bool> restartComputer, int dwellMs, int jitterPx)
    {
        Title = "SoftKey · Starthjälp";
        SoftKeyPopupDesign.ConfigureWindow(this, workArea =>
        {
            double scale = Math.Min(workArea.Width / ActualWidth, workArea.Height / ActualHeight);
            if (scale > 0 && scale < 1) ((FrameworkElement)Content).LayoutTransform = new ScaleTransform(scale, scale);
        });
        ShowInTaskbar = false;
        Topmost = true;
        var lifetime = new CancellationTokenSource();
        Closed += (_, _) => { lifetime.Cancel(); lifetime.Dispose(); };

        var again = Choice("Försök starta SoftKey igen", RestartOutline, RetryColors);
        var keyboard = Choice("Öppna Windows skärmtangentbord", KeyboardOutline);
        var restart = Choice("Starta om datorn", PowerOutline, RestartColors);
        again.Margin = new Thickness(0, 20, 0, 14);
        var close = SoftKeyButtonDesign.Action("Stäng");
        close.Width = 118;
        close.Height = 46;
        close.FontSize = 16;
        close.FontWeight = FontWeights.SemiBold;
        var status = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap, FontSize = 14, LineHeight = 20,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0)
        };
        AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
        var closeRow = SoftKeyButtonDesign.Row(close);
        DockPanel.SetDock(closeRow, Dock.Right);
        var footer = new DockPanel { Children = { closeRow, status } };

        const double width = 500, gap = 18;
        var cancel = SoftKeyButtonDesign.Action("Avbryt", colors: new(
            SoftKeyPopupDesign.CardSurface, SoftKeyPopupDesign.PrimaryText, SoftKeyPopupDesign.SecondaryText,
            SoftKeyPopupDesign.CardHoverSurface, SoftKeyPopupDesign.ActionPressed));
        var confirm = SoftKeyButtonDesign.Action("Starta om datorn", colors: RestartColors);
        AutomationProperties.SetName(confirm, "Ja, starta om datorn");
        cancel.Width = confirm.Width = (width - 32 - gap) / 2;
        cancel.Height = confirm.Height = 52;
        cancel.FontSize = confirm.FontSize = 18;
        cancel.FontWeight = confirm.FontWeight = FontWeights.SemiBold;
        confirm.Margin = new Thickness(gap, 0, 0, 0);
        var confirmRow = SoftKeyButtonDesign.Row(cancel, confirm);
        confirmRow.Margin = new Thickness(0, 4, 0, 4);

        var introduction = Prompt("SoftKey kunde inte öppnas", Instruction, false);
        var warning = new StackPanel();
        warning.Children.Add(Prompt("Starta om datorn?",
            "Spara ditt arbete först. Windows stänger alla program och osparade ändringar kan gå förlorade.", true));
        warning.Children.Add(SoftKeyPopupDesign.Separator(new Thickness(0, 18, 0, 14)));
        warning.Children.Add(new TextBlock { Text = Instruction, FontSize = 15, Foreground = SoftKeyPopupDesign.PrimaryText });
        var choices = new StackPanel();
        choices.Children.Add(again);
        choices.Children.Add(keyboard);
        choices.Children.Add(SoftKeyPopupDesign.Separator(new Thickness(0, 17, 0, 17)));
        choices.Children.Add(restart);
        dwellBar.Height = 7;
        dwellBar.Background = SoftKeyPopupDesign.CardBorder;
        AutomationProperties.SetName(dwellBar, "Tid till viloklick");
        var body = new StackPanel();
        body.Children.Add(introduction);
        body.Children.Add(warning);
        body.Children.Add(dwellBar);
        body.Children.Add(choices);
        bool confirming = false, busy = false;
        Content = SoftKeyPopupDesign.Frame(Title,
            SoftKeyPopupDesign.Sections(width, body, new Grid { Children = { footer, confirmRow } },
                new Thickness(16, 22, 16, 20)),
            GoBack, () => DragMove(), SoftKeyPopupDesign.TitleIcon(Geometry.Parse(KeyboardOutline)));
        SetPage(false);
        MonitorButtons(needed, dwellMs, jitterPx, again, keyboard, restart, close, cancel, confirm);
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            e.Handled = true;
            GoBack();
        };
        Deactivated += (_, _) => { if (confirming) SetPage(false); };
        close.Click += (_, _) => GoBack();
        cancel.Click += (_, _) => GoBack();
        restart.Click += (_, _) =>
        {
            if (!busy && !confirming && StillNeeded()) SetPage(true);
        };
        confirm.Click += (_, _) =>
        {
            if (!confirming || busy || !StillNeeded()) return;
            SetPage(false);
            if (Run(restartComputer)) Close();
            else Status("Windows kunde inte starta om datorn. Välj ett annat alternativ eller försök igen.", true);
        };
        keyboard.Click += (_, _) =>
        {
            if (confirming || !StillNeeded()) return;
            Disarm();
            OpenedWindowsKeyboard = Run(openKeyboard);
            if (OpenedWindowsKeyboard) Close();
            else Status("Windows skärmtangentbord kunde inte öppnas. Försök igen.", true);
        };
        again.Click += async (_, _) =>
        {
            if (busy || confirming || !StillNeeded()) return;
            Disarm();
            busy = true;
            again.IsEnabled = restart.IsEnabled = false;
            again.Opacity = restart.Opacity = .55;
            Status("Försöker starta SoftKey… Du kan fortfarande öppna Windows skärmtangentbord.");
            bool success = false;
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(50));
            try { success = await retry(timeout.Token).WaitAsync(timeout.Token); }
            catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex)) { }
            if (!IsVisible) return;
            if (success || !needed()) { Close(); return; }
            busy = false;
            again.IsEnabled = restart.IsEnabled = true;
            again.Opacity = restart.Opacity = 1;
            Disarm();
            Status("SoftKey kunde inte öppnas. Försök igen eller välj ett annat alternativ.", true);
        };

        bool StillNeeded()
        {
            if (!IsVisible) return false;
            if (needed()) return true;
            Close();
            return false;
        }

        void SetPage(bool ask)
        {
            Disarm();
            confirming = ask;
            // Keep the title bar fixed. Collapsing the choices moves confirmation above
            // the original restart target, out of reach of a stationary double click.
            introduction.Visibility = choices.Visibility = footer.Visibility = ask ? Visibility.Collapsed : Visibility.Visible;
            warning.Visibility = confirmRow.Visibility = ask ? Visibility.Visible : Visibility.Collapsed;
            dwellBar.Margin = new Thickness(0, ask ? 10 : 18, 0, 0);
            close.IsDefault = !ask;
            cancel.IsDefault = ask;
            if (IsVisible) (ask ? cancel : close).Focus();
            if (!ask) Status(KeyboardTip);
        }

        void GoBack()
        {
            if (confirming) SetPage(false);
            else Close();
        }

        void Status(string text, bool error = false)
        {
            status.Text = text;
            status.Foreground = error ? SoftKeyPopupDesign.ErrorText : SoftKeyPopupDesign.SecondaryText;
        }
    }

    static bool Run(Func<bool> action)
    {
        try { return action(); }
        catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex)) { return false; }
    }

    static Button Choice(string text, string outline, SoftKeyButtonDesign.ActionColors colors = null)
    {
        var button = SoftKeyButtonDesign.Action(text, contentAlignment: HorizontalAlignment.Left, colors: colors);
        button.Width = double.NaN;
        button.Height = 56;
        button.FontSize = 21;
        button.FontWeight = FontWeights.SemiBold;
        button.Margin = new Thickness(0);
        button.Padding = new Thickness(20, 0, 12, 0);
        var glyph = ActionGlyph(outline, button.Foreground);
        glyph.Margin = new Thickness(0, 0, 20, 0);
        button.Content = new StackPanel
        {
            Orientation = Orientation.Horizontal, IsHitTestVisible = false,
            Children = { glyph, new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center } }
        };
        AutomationProperties.SetName(button, text);
        return button;
    }

    static FrameworkElement ActionGlyph(string outline, Brush ink) => new System.Windows.Shapes.Path
    {
        Data = Geometry.Parse(outline), Stroke = ink, StrokeThickness = 2.4,
        Width = 26, Height = 24, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center,
        StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
    };

    static DockPanel Prompt(string title, string detail, bool warning)
    {
        var tile = new Border
        {
            Width = 56, Height = 56, CornerRadius = new CornerRadius(13),
            Background = warning ? SoftKeyPopupDesign.ErrorSurface : SoftKeyPopupDesign.MenuPressed,
            Margin = new Thickness(0, 3, 16, 0), VerticalAlignment = VerticalAlignment.Top,
            Child = ActionGlyph(RestartOutline, warning ? SoftKeyPopupDesign.ErrorText : SoftKeyPopupDesign.PrimaryText)
        };
        var text = new StackPanel();
        text.Children.Add(new TextBlock
        {
            Text = title, FontSize = 26, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap,
            Foreground = SoftKeyPopupDesign.PrimaryText
        });
        text.Children.Add(new TextBlock
        {
            Text = detail, FontSize = warning ? 16 : 17, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 5, 0, 0),
            Foreground = SoftKeyPopupDesign.PrimaryText
        });
        return new DockPanel { Children = { tile, text } };
    }
}
