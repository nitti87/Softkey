using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

sealed class SoftKeyDriftStatusWindow : Window
{
    const string Pulse = "M 2,10 H 6 L 8,5 L 11,15 L 14,10 H 18";
    internal static readonly Geometry MenuIcon = Geometry.Parse(Pulse);
    const string Download = "M 10,3 V 13 M 6,9 L 10,13 L 14,9 M 4,15 V 17 H 16 V 15";
    const string Verify = "M 10,2 L 16,5 V 10 Q 15,15 10,18 Q 5,15 4,10 V 5 Z M 7,10 L 9,12 L 13,8";
    const string Install = "M 4,6 L 10,3 L 16,6 V 14 L 10,17 L 4,14 Z M 4,6 L 10,9 L 16,6 M 10,9 V 17";
    const string Restore = "M 4,9 A 6,6 0 1 1 5,14 M 4,4 V 9 H 9";
    const string Unlock = "M 6,10 V 7 A 4,4 0 0 1 13,4 M 4,10 H 16 V 17 H 4 Z";
    readonly StackPanel cards = new();
    readonly TextBlock version = Label("", 12);
    readonly Button reload = SoftKeyButtonDesign.Action("Uppdatera status");
    readonly ScrollViewer scroll;
    SoftKeyDriftStatus.Snapshot snapshot;
    bool details, closed;

    public SoftKeyDriftStatusWindow()
    {
        Title = "Driftstatus";
        ShowInTaskbar = false;
        var close = SoftKeyButtonDesign.Action("OK", true);
        close.IsDefault = close.IsCancel = true;
        close.Click += (_, _) => Close();
        reload.Width = double.NaN;
        reload.Padding = new Thickness(10, 4, 10, 4);
        reload.Click += async (_, _) => await LoadStatus();
        var actions = SoftKeyButtonDesign.Row(reload, close);
        version.Margin = new Thickness(0, 0, 0, 9);
        var footer = new StackPanel { Children = { version, actions } };
        scroll = new ScrollViewer { Content = cards, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var sections = SoftKeyPopupDesign.Sections(454, scroll, footer);
        Content = SoftKeyPopupDesign.Frame(Title, sections, Close, DragMove, SoftKeySettingsDesign.Icon(Pulse));
        SoftKeyPopupDesign.ConfigureWindow(this, available =>
        {
            sections.Width = Math.Min(454, available.Width - 24);
            scroll.MaxHeight = Math.Max(75, available.Height - 150);
        });
        SoftKeyPopupDesign.KeepResizeInWorkArea(this);
        Loaded += async (_, _) => await LoadStatus();
        Closed += (_, _) => closed = true;
    }

    async Task LoadStatus()
    {
        reload.IsEnabled = false;
        cards.Children.Clear();
        cards.Children.Add(SoftKeySettingsDesign.Card(Label("Läser driftstatus…", 13)));
        snapshot = await Task.Run(SoftKeyDriftStatus.Read);
        if (closed) return;
        reload.IsEnabled = true;
        RenderStatus();
    }

    void RenderStatus()
    {
        cards.Children.Clear();
        version.Text = snapshot.InstalledBuild > 0 ? $"Installerat bygge {snapshot.InstalledBuild}" : "Byggnummer saknas";
        if (details) RenderDetails();
        else
        {
            var update = Summary(snapshot.Update);
            var action = SoftKeyButtonDesign.Action("Uppdatering", contentAlignment: HorizontalAlignment.Stretch);
            action.Width = action.Height = double.NaN;
            action.Margin = new Thickness(0, 0, 0, 9);
            action.Padding = new Thickness(12, 10, 12, 10);
            action.Content = Row(Download, "Uppdatering", update, hasDetails: true);
            AutomationProperties.SetName(action, $"Uppdatering, {update.State}. Visa senaste uppdateringen.");
            action.Click += (_, _) => { details = true; RenderStatus(); };
            cards.Children.Add(action);
            AddCard(Unlock, "Start efter upplåsning", snapshot.Unlock);
            AddCard("M 3,4 H 13 V 12 H 3 Z M 8,8 H 17 V 16 H 8 Z", "Inloggningskopian", snapshot.SignIn);
        }
        scroll.ScrollToTop();
    }

    void RenderDetails()
    {
        var back = SoftKeyButtonDesign.Action("‹ Översikt");
        back.HorizontalAlignment = HorizontalAlignment.Left;
        back.Margin = new Thickness(0, 0, 0, 12);
        back.Click += (_, _) => { details = false; RenderStatus(); };
        cards.Children.Add(back);
        cards.Children.Add(SoftKeySettingsDesign.Heading("Senaste uppdateringen"));
        var update = snapshot.Update;
        if (update == null)
        {
            cards.Children.Add(SoftKeySettingsDesign.Card(Label("Det finns ingen registrerad uppdatering.", 13)));
            return;
        }
        if (update.BuildNumber > 0)
        {
            var info = Label($"SoftKey {update.BuildNumber}  ·  {SoftKeyDriftStatus.LocalTime(update.TimeUtc)}", 12);
            info.Margin = new Thickness(2, 0, 0, 9);
            cards.Children.Add(info);
        }
        var timeline = new StackPanel();
        timeline.Children.Add(Row(Download, "Hämtning", Stage(update, UpdateStage.Download)));
        timeline.Children.Add(SoftKeyPopupDesign.Separator(new Thickness(0, 7, 0, 7)));
        timeline.Children.Add(Row(Verify, "Verifiering", Stage(update, UpdateStage.Verification)));
        timeline.Children.Add(SoftKeyPopupDesign.Separator(new Thickness(0, 7, 0, 7)));
        timeline.Children.Add(Row(Install, "Installation", Stage(update, UpdateStage.Installation)));
        timeline.Children.Add(SoftKeyPopupDesign.Separator(new Thickness(0, 7, 0, 7)));
        timeline.Children.Add(Row(Restore, "Återställning", update.Rollback switch
        {
            UpdateRollback.Restored => new("Klar", "", Good: true),
            UpdateRollback.Pending => new("Väntar", "", Warning: true),
            UpdateRollback.Unknown => new("Okänd", ""),
            _ => new("Behövdes ej", "")
        }));
        cards.Children.Add(SoftKeySettingsDesign.Card(timeline));

        var summary = Summary(update);
        var note = SoftKeySettingsDesign.Card(Label(summary.Detail, 12));
        note.Margin = new Thickness(0, 10, 0, 0);
        note.Background = SoftKeyPopupDesign.DialogFooter;
        cards.Children.Add(note);
    }

    static SoftKeyDriftStatus.Item Stage(UpdateActivity update, UpdateStage stage)
    {
        if (stage < update.Stage || update.Outcome == UpdateOutcome.Succeeded) return new("Klar", "", Good: true);
        if (stage > update.Stage) return new("Ej startad", "");
        return new(StatusText(update.Outcome), "", Warning: update.Outcome != UpdateOutcome.Cancelled);
    }

    static SoftKeyDriftStatus.Item Summary(UpdateActivity update)
    {
        if (update == null) return new("Ingen historik", "Inget uppdateringsförsök har registrerats.");
        if (update.Outcome == UpdateOutcome.Succeeded) return new("Klar", $"SoftKey {update.BuildNumber} installerades.", Good: true);
        string detail = update.Rollback switch
        {
            UpdateRollback.Restored => "Föregående version återställd.",
            UpdateRollback.Pending => "Windows försöker återställa föregående version vid nästa omstart.",
            UpdateRollback.Unknown => "Det finns inga uppgifter om återställningen.",
            _ => update.Stage switch
            {
                UpdateStage.Download => "Uppdateringen stannade vid hämtningen.",
                UpdateStage.Verification => "Uppdateringen stannade vid verifieringen.",
                _ => "Uppdateringen stannade vid installationen."
            }
        };
        return new(StatusText(update.Outcome), detail, Warning: update.Outcome != UpdateOutcome.Cancelled);
    }

    static string StatusText(UpdateOutcome outcome) => outcome switch
    {
        UpdateOutcome.Failed => "Misslyckades",
        UpdateOutcome.Cancelled => "Avbröts",
        UpdateOutcome.Interrupted => "Avbruten",
        _ => "Pågår"
    };

    void AddCard(string icon, string title, SoftKeyDriftStatus.Item item)
    {
        var card = SoftKeySettingsDesign.Card(Row(icon, title, item));
        card.Margin = new Thickness(0, 0, 0, 9);
        cards.Children.Add(card);
    }

    static Grid Row(string icon, string title, SoftKeyDriftStatus.Item item, bool hasDetails = false)
    {
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.Children.Add(SoftKeySettingsDesign.Icon(icon));
        var content = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { Label(title, 13, true) } };
        if (!string.IsNullOrEmpty(item.Detail))
        {
            var detail = Label(item.Detail, 12);
            detail.Margin = new Thickness(0, 3, 0, 0);
            content.Children.Add(detail);
        }
        Grid.SetColumn(content, 1);
        row.Children.Add(content);
        var label = Label(item.State + (hasDetails ? "  ›" : ""), 11, true);
        label.Foreground = item.Warning ? SoftKeyPopupDesign.ErrorText
            : item.Good ? SoftKeyPopupDesign.ActionText : SoftKeyPopupDesign.SecondaryText;
        var badge = new Border
        {
            Background = item.Good ? SoftKeyPopupDesign.ActionSurface : SoftKeyPopupDesign.DialogFooter,
            CornerRadius = new CornerRadius(8), Padding = new Thickness(8, 4, 8, 4),
            Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
            MaxWidth = 115, Child = label
        };
        Grid.SetColumn(badge, 2);
        row.Children.Add(badge);
        return row;
    }

    static TextBlock Label(string text, double size, bool strong = false) => new()
    {
        Text = text, FontSize = size, FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal,
        Foreground = strong ? SoftKeyPopupDesign.PrimaryText : SoftKeyPopupDesign.SecondaryText,
        TextWrapping = TextWrapping.Wrap, IsHitTestVisible = false
    };
}
