using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

sealed class RecoveryWindow : Window
{
    internal static readonly Geometry IconGeometry = Geometry.Parse("M 3,9 A 7,7 0 1 1 5,15 M 3,4 V 9 H 8 M 10,6 V 10 L 13,12");
    internal bool Reviewed { get; private set; }

    internal RecoveryWindow(RecoveryPoints store, Func<string> report, Action<ProfileBackup, DateTime> preview,
        Func<bool> testKeyboard, Func<bool> configureKeyboard)
    {
        Title = "Återställning";
        ShowInTaskbar = false;
        var body = new StackPanel();
        var summary = Label(report());
        body.Children.Add(SoftKeyPopupDesign.Group("Kontroll efter start", null, summary));
        var entries = new StackPanel { MinHeight = RecoveryPoints.Limit * 43 };
        var notice = Label("Kontrollerar kopiorna…");
        body.Children.Add(SoftKeyPopupDesign.Group("Lokala återställningspunkter", null,
            Label("Upp till fem kopior krypteras för ditt Windows-konto. Sparade kontaktuppgifter och lösenord ingår inte."),
            entries, notice));

        var tryButton = ActionButton("Prova skärmtangentbordet");
        var settings = ActionButton("Öppna Hjälpmedelscenter");
        body.Children.Add(SoftKeyPopupDesign.Group("Reserv vid Windows-inloggning", null,
            Label("Välj Hjälpmedel → Skärmtangentbordet på inloggningsskärmen. Prova först Alternativ → Hovra över tangenter på skrivbordet."),
            tryButton, Label("För start redan före inloggning, välj Ändra inloggningsinställningar i Windows och markera skärmtangentbordet före inloggning. Båda tangentborden kan då visas."),
            settings));
        var scroll = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var ok = SoftKeyButtonDesign.Action("OK", true);
        ok.IsDefault = ok.IsCancel = true;
        ok.Click += (_, _) => Close();
        var up = SoftKeyButtonDesign.Action("↑");
        var down = SoftKeyButtonDesign.Action("↓");
        up.Width = down.Width = 40;
        AutomationProperties.SetName(up, "Bläddra upp");
        AutomationProperties.SetName(down, "Bläddra ned");
        up.Click += (_, _) => scroll.PageUp();
        down.Click += (_, _) => scroll.PageDown();
        var arrows = SoftKeyButtonDesign.Row(up, down);
        arrows.HorizontalAlignment = HorizontalAlignment.Left;
        scroll.ScrollChanged += (_, _) =>
        {
            arrows.Visibility = scroll.ScrollableHeight > 0 ? Visibility.Visible : Visibility.Hidden;
            up.IsEnabled = scroll.VerticalOffset > 0;
            down.IsEnabled = scroll.VerticalOffset < scroll.ScrollableHeight;
        };
        var actions = new Grid { Children = { arrows, SoftKeyButtonDesign.Row(ok) } };
        var sections = SoftKeyPopupDesign.Sections(468, scroll, actions);
        Content = SoftKeyPopupDesign.Frame(Title, sections, Close, DragMove, SoftKeyPopupDesign.TitleIcon(IconGeometry));
        SoftKeyPopupDesign.ConfigureWindow(this, available =>
        {
            sections.Width = Math.Clamp(available.Width - 24, 280, 468);
            scroll.MaxHeight = Math.Max(90, available.Height - 150);
        });

        void Error(string text)
        {
            notice.Foreground = SoftKeyPopupDesign.ErrorText;
            notice.Text = text;
            notice.BringIntoView();
        }

        void Launch(Func<bool> open)
        {
            if (!IsVisible) return;
            try { if (open()) { Close(); return; } }
            catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex)) { }
            Error("Windows kunde inte öppna hjälpmedlet. Försök igen på det upplåsta skrivbordet.");
        }
        tryButton.Click += (_, _) => Launch(testKeyboard);
        settings.Click += (_, _) => Launch(configureKeyboard);

        async Task SelectAsync(RecoveryPoints.Point point)
        {
            if (!IsVisible || !entries.IsEnabled) return;
            entries.IsEnabled = false;
            try
            {
                var verified = await Task.Run(() => store.Open(point));
                if (!IsVisible) return;
                Close();
                preview(verified, point.CreatedUtc.ToLocalTime());
            }
            catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex))
            {
                if (IsVisible) Error("Punkten kunde inte öppnas. Prova en annan tid.");
            }
            finally { entries.IsEnabled = true; }
        }

        ContentRendered += Populate;
        async void Populate(object sender, EventArgs args)
        {
            ContentRendered -= Populate;
            try
            {
                var index = await Task.Run(store.Inspect);
                if (!IsLoaded) return;
                summary.Text = report();
                entries.MinHeight = 0;
                foreach (var point in index.Points)
                {
                    var choice = ActionButton($"{entries.Children.Count + 1}.    {point.CreatedUtc.ToLocalTime():yyyy-MM-dd   HH:mm:ss}     ·     Granska ›");
                    choice.Click += async (_, _) => await SelectAsync(point);
                    entries.Children.Add(choice);
                }
                if (index.Unreadable > 0) Error("En eller flera kopior kunde inte läsas och har dolts.");
                else notice.Text = index.Points.Length == 0 ? "Inga återställningspunkter ännu." :
                    "Inget ändras förrän du bekräftar återställningen.";
                Reviewed = true;
            }
            catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex))
            {
                if (IsLoaded) Error("Återställningspunkterna kunde inte kontrolleras.");
            }
        }
    }

    static TextBlock Label(string text) => new()
    {
        Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 12, Margin = new Thickness(0, 3, 0, 6),
        Foreground = SoftKeyPopupDesign.SecondaryText
    };

    static Button ActionButton(string text)
    {
        var button = SoftKeyButtonDesign.Action(text);
        button.Width = double.NaN;
        button.Height = 38;
        button.Margin = new Thickness(0, 0, 0, 5);
        return button;
    }

    internal static bool OpenEaseOfAccess()
    {
        if (!StartupLauncher.IsUnlockedDesktop()) return false;
        using var panel = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "control.exe"))
            { UseShellExecute = true, Arguments = "/name Microsoft.EaseOfAccessCenter" });
        return true;
    }
}
