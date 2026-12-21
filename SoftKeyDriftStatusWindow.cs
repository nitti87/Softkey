using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

sealed class SoftKeyDriftStatusWindow : Window
{
    const string Pulse = "M 2,10 H 6 L 8,5 L 11,15 L 14,10 H 18";
    internal static readonly Geometry MenuIcon = Geometry.Parse(Pulse);
    const string Download = "M 10,3 V 13 M 6,9 L 10,13 L 14,9 M 4,15 V 17 H 16 V 15";
    const string Verify = "M 10,2 L 16,5 V 10 Q 15,15 10,18 Q 5,15 4,10 V 5 Z M 7,10 L 9,12 L 13,8";
    const string Install = "M 4,6 L 10,3 L 16,6 V 14 L 10,17 L 4,14 Z M 4,6 L 10,9 L 16,6 M 10,9 V 17";
    const string Restore = "M 4,9 A 6,6 0 1 1 5,14 M 4,4 V 9 H 9";
    const string Unlock = "M 6,10 V 7 A 4,4 0 0 1 13,4 M 4,10 H 16 V 17 H 4 Z";
    const string SignInWindows = "M 3,4 H 13 V 12 H 3 Z M 8,8 H 17 V 16 H 8 Z";
    const string Crosshair = "M 10,2.5 V 5.5 M 10,14.5 V 17.5 M 2.5,10 H 5.5 M 14.5,10 H 17.5 M 14.5,10 A 4.5,4.5 0 1 1 5.5,10 A 4.5,4.5 0 1 1 14.5,10 M 10,8.6 A 1.4,1.4 0 1 1 9.99,8.6";
    const string CornerRescue = "M 3,8 V 4 Q 3,3 4,3 H 8 M 12,3 H 16 Q 17,3 17,4 V 8 M 3,12 V 16 Q 3,17 4,17 H 8 M 12,17 H 16 Q 17,17 17,16 V 12 M 8,10 H 12 M 10,8 V 12";
    const string ShieldCheck = "M 10,2 L 16,4.5 V 9.5 C 16,13.5 13.4,16.4 10,17.8 C 6.6,16.4 4,13.5 4,9.5 V 4.5 Z M 7.2,10 L 9.1,11.9 L 13,8";
    const string ShieldInfo = "M 10,2 L 16,4.5 V 9.5 C 16,13.5 13.4,16.4 10,17.8 C 6.6,16.4 4,13.5 4,9.5 V 4.5 Z M 10,6.8 V 7 M 10,9.5 V 13.4";
    const string BackChevron = "M 11.5,5 L 6.5,10 L 11.5,15";
    const string SmallCheck = "M 3.2,8.4 L 6.6,11.8 L 13,4.8";
    const string SmallAlert = "M 8,3.8 V 9.4 M 8,12.2 V 12.6";
    const string SmallDash = "M 4.4,8 H 11.6";

    static readonly Brush OkBg = SoftKeyPopupDesign.SuccessSurface;
    static readonly Brush OkBorder = SoftKeyPopupDesign.SuccessBorder;
    static readonly Brush OkFg = SoftKeyPopupDesign.SuccessText;
    static readonly Brush NeutralBg = SoftKeyKeyDesign.ModifierFace;
    static readonly Brush NeutralBorder = SoftKeyPopupDesign.CardBorder;
    static readonly Brush NeutralFg = SoftKeyPopupDesign.SecondaryText;
    static readonly Brush InsetSurface = SoftKeyKeyDesign.WindowSurface;

    readonly Func<Task<SoftKeyDriftStatus.Snapshot>> refreshAsync;
    readonly Action openUpdate;
    readonly Action openStartup;
    readonly Action<string> copyToClipboard;
    readonly StackPanel cards = new();
    readonly TextBlock version = Label("", 11.5);
    readonly Button copyButton = SoftKeyButtonDesign.Action("Kopiera");
    readonly Button closeButton = SoftKeyButtonDesign.Action("OK", true);
    readonly ScrollViewer scroll;
    readonly DispatcherTimer refreshTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMinutes(1) };
    readonly DispatcherTimer copyResetTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2) };
    SoftKeyDriftStatus.Snapshot snapshot;
    TextBlock heroSubtitle;
    bool details, closed, refreshing;

    public SoftKeyDriftStatusWindow(
        SoftKeyDriftStatus.Snapshot initialSnapshot = null,
        Func<Task<SoftKeyDriftStatus.Snapshot>> refreshAsync = null,
        Action openUpdate = null,
        Action openStartup = null,
        Action<string> copyToClipboard = null)
    {
        this.refreshAsync = refreshAsync;
        this.openUpdate = openUpdate;
        this.openStartup = openStartup;
        this.copyToClipboard = copyToClipboard ?? Clipboard.SetText;
        snapshot = initialSnapshot;

        Title = "Driftstatus";
        ShowInTaskbar = false;
        ShowActivated = false;
        SourceInitialized += (_, _) => Native.NoActivate(new WindowInteropHelper(this).Handle);

        closeButton.IsDefault = closeButton.IsCancel = true;
        closeButton.Focusable = copyButton.Focusable = false;
        closeButton.Width = 84;
        closeButton.Height = copyButton.Height = 34;
        closeButton.Click += (_, _) => Close();

        copyButton.Width = double.NaN;
        copyButton.MinWidth = 92;
        copyButton.Padding = new Thickness(12, 4, 12, 4);
        copyButton.Click += (_, _) => CopyReport();
        AutomationProperties.SetName(copyButton, "Kopiera driftstatus");

        var actions = SoftKeyButtonDesign.Row(copyButton, closeButton);
        DockPanel.SetDock(actions, Dock.Right);
        version.VerticalAlignment = VerticalAlignment.Center;
        version.Margin = new Thickness(0, 0, 12, 0);
        var footer = new DockPanel { LastChildFill = true, Children = { actions, version } };

        scroll = new ScrollViewer { Content = cards, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var sections = SoftKeyPopupDesign.Sections(SoftKeySettingsDesign.Width, scroll, footer);
        var titleGlyph = Glyph(Pulse, 16, SoftKeyPopupDesign.IconAccent, 1.65);
        Content = SoftKeyPopupDesign.Frame(Title, sections, Close, DragMove, titleGlyph);
        SoftKeyPopupDesign.ConfigureWindow(this, available =>
        {
            sections.Width = Math.Clamp(available.Width - 20, 300, SoftKeySettingsDesign.Width);
            scroll.MaxHeight = Math.Max(100, available.Height - 140);
        });
        SoftKeyPopupDesign.KeepResizeInWorkArea(this);

        refreshTimer.Tick += async (_, _) => await RefreshSilentlyAsync();
        copyResetTimer.Tick += (_, _) =>
        {
            copyResetTimer.Stop();
            copyButton.Content = "Kopiera";
        };
        Loaded += async (_, _) =>
        {
            refreshTimer.Start();
            await RefreshSilentlyAsync();
        };
        Closed += (_, _) =>
        {
            closed = true;
            refreshTimer.Stop();
            copyResetTimer.Stop();
        };

        if (snapshot != null) RenderStatus();
        else UpdateCopyButtonState();
    }

    internal void ApplySnapshot(SoftKeyDriftStatus.Snapshot updated)
    {
        if (closed || updated == null) return;
        if (SameStatusContent(snapshot, updated))
        {
            snapshot = updated;
            if (!details && heroSubtitle != null)
                heroSubtitle.Text = $"Senast kontrollerad {SoftKeyDriftStatus.CheckedTimeLabel(updated.CheckedAtUtc)}  ·  Automatisk kontroll";
            return;
        }
        snapshot = updated;
        RenderStatus();
    }

    static bool SameStatusContent(SoftKeyDriftStatus.Snapshot a, SoftKeyDriftStatus.Snapshot b) =>
        a != null && b != null && a.InstalledBuild == b.InstalledBuild
        && Equals(a.Update, b.Update) && Equals(a.Unlock, b.Unlock)
        && Equals(a.SignIn, b.SignIn) && Equals(a.AutoclickAndPrivilege, b.AutoclickAndPrivilege)
        && Equals(a.EdgeLaunch, b.EdgeLaunch)
        && Equals(a.DesktopRecovery, b.DesktopRecovery)
        && Equals(a.ReserveCopy, b.ReserveCopy)
        && Equals(a.SigningCertificate, b.SigningCertificate);

    async Task RefreshSilentlyAsync()
    {
        if (closed || refreshing) return;
        refreshing = true;
        if (snapshot == null)
        {
            cards.Children.Clear();
            var progress = new ProgressBar
            {
                Height = 3, IsIndeterminate = true, Margin = new Thickness(0, 10, 0, 0),
                Foreground = SoftKeyPopupDesign.Accent, Background = SoftKeyPopupDesign.ActionSurface,
                Template = SoftKeyPopupDesign.ProgressTemplate, BorderThickness = new Thickness(0)
            };
            cards.Children.Add(SoftKeySettingsDesign.Card(new StackPanel
            {
                Children = { Label("Läser driftstatus…", 13, true), progress }
            }));
            UpdateCopyButtonState();
        }
        try
        {
            var updated = refreshAsync != null
                ? await refreshAsync()
                : await Task.Run(() => SoftKeyDriftStatus.Read());
            if (!closed && updated != null) ApplySnapshot(updated);
        }
        finally { refreshing = false; }
    }

    void CopyReport()
    {
        if (snapshot == null) return;
        try
        {
            copyToClipboard(SoftKeyDriftStatus.FormatReport(snapshot));
            copyButton.Content = "✓ Kopierad";
            copyResetTimer.Stop();
            copyResetTimer.Start();
        }
        catch (COMException) { }
    }

    void UpdateCopyButtonState()
    {
        copyButton.IsEnabled = snapshot != null;
        copyButton.Opacity = copyButton.IsEnabled ? 1 : 0.55;
    }

    void RenderStatus()
    {
        if (snapshot == null) return;
        cards.Children.Clear();
        version.Text = snapshot.InstalledBuild > 0
            ? $"Installerat bygge {snapshot.InstalledBuild}"
            : "Byggnummer saknas";
        UpdateCopyButtonState();
        if (details) RenderDetails();
        else RenderOverview();
        scroll.ScrollToTop();
    }

    void RenderOverview()
    {
        var update = SoftKeyDriftStatus.UpdateSummary(snapshot.Update);
        cards.Children.Add(BuildHeroCard());
        cards.Children.Add(SoftKeySettingsDesign.Heading("Systemöversikt"));

        string updateDetail = snapshot.Update is { Outcome: UpdateOutcome.Succeeded }
            ? $"SoftKey {snapshot.Update.BuildNumber} installerades  ·  {SoftKeyDriftStatus.LocalTime(snapshot.Update.TimeUtc)}"
            : update.Detail;
        var updateItem = update with { Detail = updateDetail };
        var updateAction = SoftKeyButtonDesign.Action("Uppdatering", contentAlignment: HorizontalAlignment.Stretch);
        updateAction.Width = updateAction.Height = double.NaN;
        updateAction.Margin = new Thickness(0, 0, 0, 8);
        updateAction.Padding = new Thickness(12, 10, 12, 10);
        updateAction.Focusable = false;
        updateAction.Content = Row(Download, "Uppdatering", updateItem, hasDetails: true, preferSlateTile: true);
        AutomationProperties.SetName(updateAction, $"Uppdatering, {updateItem.State}. Visa senaste uppdateringen.");
        updateAction.Click += (_, _) => { details = true; RenderStatus(); };
        cards.Children.Add(updateAction);

        AddCard(Unlock, "Start efter upplåsning", snapshot.Unlock,
            snapshot.Unlock?.Warning == true && openStartup != null ? ("Öppna Startup…", openStartup) : null);
        AddCard(SignInWindows, "Inloggningskopian", snapshot.SignIn,
            snapshot.SignIn?.Warning == true && openStartup != null ? ("Öppna Startup…", openStartup) : null);
        if (snapshot.AutoclickAndPrivilege != null)
            AddCard(Crosshair, "Autoklick & behörighet", snapshot.AutoclickAndPrivilege, preferSlateTile: true);
        if (snapshot.EdgeLaunch != null)
            AddCard(CornerRescue, "Reservstart med mus", snapshot.EdgeLaunch,
                snapshot.EdgeLaunch.Warning && openStartup != null ? ("Öppna Startup…", openStartup) : null,
                preferSlateTile: !snapshot.EdgeLaunch.Warning);
        if (snapshot.SigningCertificate != null)
            AddCard(SignInWindows, "Signeringscertifikat", snapshot.SigningCertificate);
        if (snapshot.ReserveCopy != null)
            AddCard(CornerRescue, "Reservkopia av SoftKey", snapshot.ReserveCopy, preferSlateTile: !snapshot.ReserveCopy.Warning);
        if (snapshot.DesktopRecovery != null)
            AddCard(CornerRescue, "Återstart efter krasch", snapshot.DesktopRecovery, preferSlateTile: !snapshot.DesktopRecovery.Warning);
    }

    Border BuildHeroCard()
    {
        int warnings = SoftKeyDriftStatus.WarningCount(snapshot);
        bool allGood = warnings == 0;
        var tile = Tile(42, 9, allGood ? OkBg : SoftKeyPopupDesign.ErrorSurface,
            Glyph(allGood ? ShieldCheck : ShieldInfo, 20, allGood ? OkFg : SoftKeyPopupDesign.ErrorText, 1.65));
        tile.VerticalAlignment = VerticalAlignment.Center;
        tile.Margin = new Thickness(0, 0, 13, 0);
        DockPanel.SetDock(tile, Dock.Left);

        heroSubtitle = new TextBlock
        {
            Text = $"Senast kontrollerad {SoftKeyDriftStatus.CheckedTimeLabel(snapshot.CheckedAtUtc)}  ·  Automatisk kontroll",
            FontSize = 12, Foreground = SoftKeyPopupDesign.SecondaryText,
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0), IsHitTestVisible = false
        };
        var text = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                Label(allGood ? "Allt fungerar som det ska"
                    : warnings == 1 ? "1 punkt behöver kontrolleras"
                    : $"{warnings} punkter behöver kontrolleras", 15, true),
                heroSubtitle
            }
        };

        var layout = new DockPanel { Children = { tile } };
        if (snapshot.InstalledBuild > 0)
        {
            var buildBadge = new Border
            {
                Background = SoftKeyPopupDesign.ActionSurface,
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(9, 3, 9, 3),
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
                Child = new TextBlock
                {
                    Text = $"Bygge {snapshot.InstalledBuild}",
                    FontSize = 11.5, FontWeight = FontWeights.SemiBold,
                    Foreground = SoftKeyPopupDesign.ActionText
                }
            };
            DockPanel.SetDock(buildBadge, Dock.Right);
            layout.Children.Add(buildBadge);
        }
        layout.Children.Add(text);

        var card = SoftKeySettingsDesign.Card(layout);
        card.Padding = new Thickness(14, 12, 14, 12);
        card.Margin = new Thickness(0, 0, 0, 12);
        return card;
    }

    void RenderDetails()
    {
        heroSubtitle = null;
        var update = snapshot.Update;
        var nav = new DockPanel { Margin = new Thickness(0, 0, 0, 12), LastChildFill = false };
        var backContent = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var backChevron = Glyph(BackChevron, 13, SoftKeyPopupDesign.PrimaryText, 1.75);
        backChevron.Margin = new Thickness(0, 0, 5, 0);
        backContent.Children.Add(backChevron);
        backContent.Children.Add(new TextBlock
        {
            Text = "Översikt", FontSize = 12, FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.PrimaryText, VerticalAlignment = VerticalAlignment.Center
        });
        var back = SoftKeyButtonDesign.Action("Översikt");
        back.Content = backContent;
        back.Width = double.NaN;
        back.Height = 32;
        back.Margin = new Thickness(0);
        back.Padding = new Thickness(10, 4, 13, 4);
        back.Focusable = false;
        AutomationProperties.SetName(back, "Tillbaka till översikt");
        back.Click += (_, _) => { details = false; RenderStatus(); };
        DockPanel.SetDock(back, Dock.Left);
        nav.Children.Add(back);
        if (update is { BuildNumber: > 0 })
        {
            var metaPill = new Border
            {
                Background = NeutralBg, BorderBrush = NeutralBorder, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9), Padding = new Thickness(9, 3, 9, 3),
                VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false,
                Child = new TextBlock
                {
                    Text = $"SoftKey {update.BuildNumber}  ·  {SoftKeyDriftStatus.LocalTime(update.TimeUtc)}",
                    FontSize = 11.5, Foreground = SoftKeyPopupDesign.SecondaryText
                }
            };
            DockPanel.SetDock(metaPill, Dock.Right);
            nav.Children.Add(metaPill);
        }
        cards.Children.Add(nav);
        cards.Children.Add(SoftKeySettingsDesign.Heading("Senaste uppdateringen"));

        if (update == null)
        {
            cards.Children.Add(SoftKeySettingsDesign.Card(Label("Det finns ingen registrerad uppdatering.", 13)));
            return;
        }

        var dl = SoftKeyDriftStatus.UpdateStageItem(update, UpdateStage.Download);
        var ver = SoftKeyDriftStatus.UpdateStageItem(update, UpdateStage.Verification);
        var inst = SoftKeyDriftStatus.UpdateStageItem(update, UpdateStage.Installation);
        var rb = SoftKeyDriftStatus.UpdateRollbackItem(update.Rollback);

        var stages = new (string Title, string Detail, SoftKeyDriftStatus.Item Status)[]
        {
            ("Hämtning", StageDetail(dl, "Uppdateringspaket hämtat", "Ej påbörjad", "Hämtningen stannade"), dl),
            ("Verifiering", StageDetail(ver, "Signatur och filhash kontrollerad", "Väntar på hämtning", "Verifieringen stannade"), ver),
            ("Installation", StageDetail(inst, "Programfiler och inloggningskopia uppdaterade", "Väntar på verifiering", "Installationen stannade"), inst),
            ("Återställning", update.Rollback switch
            {
                UpdateRollback.Restored => "Föregående version återställdes",
                UpdateRollback.Pending => "Återställning väntar vid omstart",
                UpdateRollback.Unknown => "Återställningsstatus saknas",
                _ => "Ingen återställning behövdes"
            }, rb)
        };

        var timelineGrid = new Grid();
        timelineGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
        timelineGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        timelineGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        for (int i = 0; i < stages.Length; i++)
        {
            timelineGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var (stageTitle, stageDetail, item) = stages[i];
            bool last = i == stages.Length - 1;

            var trackCell = new Grid();
            if (i > 0)
            {
                bool prevGood = stages[i - 1].Status.Good;
                trackCell.Children.Add(new Border
                {
                    Width = 1.5, Height = 4, HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Top,
                    Background = prevGood ? OkBorder : NeutralBorder, IsHitTestVisible = false
                });
            }
            if (!last)
            {
                trackCell.Children.Add(new Border
                {
                    Width = 1.5, HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Stretch, Margin = new Thickness(0, 30, 0, 0),
                    Background = item.Good ? OkBorder : NeutralBorder, IsHitTestVisible = false
                });
            }
            var node = TimelineNode(item);
            node.VerticalAlignment = VerticalAlignment.Top;
            node.Margin = new Thickness(0, 4, 0, 0);
            trackCell.Children.Add(node);
            Grid.SetRow(trackCell, i);
            timelineGrid.Children.Add(trackCell);

            var textStack = new StackPanel
            {
                Margin = new Thickness(8, 0, 0, last ? 0 : 14),
                Children =
                {
                    Label(stageTitle, 13, true),
                    new TextBlock
                    {
                        Text = stageDetail, FontSize = 12, Foreground = SoftKeyPopupDesign.SecondaryText,
                        TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0), IsHitTestVisible = false
                    }
                }
            };
            Grid.SetRow(textStack, i);
            Grid.SetColumn(textStack, 1);
            timelineGrid.Children.Add(textStack);

            var pill = StatusPill(item);
            pill.VerticalAlignment = VerticalAlignment.Center;
            pill.Margin = new Thickness(10, 0, 0, last ? 0 : 14);
            Grid.SetRow(pill, i);
            Grid.SetColumn(pill, 2);
            timelineGrid.Children.Add(pill);
        }

        var timelineCard = SoftKeySettingsDesign.Card(timelineGrid);
        timelineCard.Padding = new Thickness(14, 12, 14, 12);
        cards.Children.Add(timelineCard);

        var summary = SoftKeyDriftStatus.UpdateSummary(update);
        bool succeeded = update.Outcome == UpdateOutcome.Succeeded;
        var (tileBg, tileFg, shieldOutline) = summary.Warning
            ? (SoftKeyPopupDesign.ErrorSurface, SoftKeyPopupDesign.ErrorText, ShieldInfo)
            : succeeded ? (OkBg, OkFg, ShieldCheck)
            : (SoftKeyPopupDesign.ActionSurface, SoftKeyPopupDesign.IconAccent, ShieldInfo);

        var summaryTile = Tile(38, 8, tileBg, Glyph(shieldOutline, 18, tileFg, 1.6));
        summaryTile.Margin = new Thickness(0, 0, 12, 0);
        DockPanel.SetDock(summaryTile, Dock.Left);

        string summaryHeading = update.Outcome == UpdateOutcome.Succeeded ? "Uppdateringen slutfördes"
            : update.Rollback == UpdateRollback.Restored ? "Uppdateringen återställdes"
            : update.Rollback == UpdateRollback.Pending ? "Återställning väntar"
            : update.Outcome == UpdateOutcome.Cancelled ? "Uppdateringen avbröts"
            : "Uppdateringen slutfördes inte";

        var summaryLayout = new DockPanel { Children = { summaryTile } };
        if (summary.Warning && openUpdate != null)
        {
            var openBtn = QuickActionButton("Öppna Uppdatering…", openUpdate);
            openBtn.Margin = new Thickness(12, 0, 0, 0);
            openBtn.VerticalAlignment = VerticalAlignment.Center;
            openBtn.Height = 32;
            openBtn.Padding = new Thickness(12, 4, 12, 4);
            DockPanel.SetDock(openBtn, Dock.Right);
            summaryLayout.Children.Add(openBtn);
        }

        var summaryText = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        summaryText.Children.Add(Label(summaryHeading, 13, true));
        var noteText = Label(summary.Detail, 12);
        noteText.Margin = new Thickness(0, 2, 0, 0);
        summaryText.Children.Add(noteText);
        summaryLayout.Children.Add(summaryText);

        var noteCard = SoftKeySettingsDesign.Card(summaryLayout);
        noteCard.Margin = new Thickness(0, 10, 0, 0);
        noteCard.Padding = new Thickness(13, 11, 13, 11);
        noteCard.Background = summary.Warning ? SoftKeyPopupDesign.CardSurface : InsetSurface;
        noteCard.BorderBrush = summary.Warning ? SoftKeyPopupDesign.ErrorBorder : SoftKeyPopupDesign.CardBorder;
        cards.Children.Add(noteCard);
    }

    static string StageDetail(SoftKeyDriftStatus.Item item, string goodText, string notStartedText, string issueText)
    {
        if (item.Good) return goodText;
        if (item.State == "Ej startad") return notStartedText;
        return issueText;
    }

    void AddCard(string icon, string title, SoftKeyDriftStatus.Item item,
        (string Label, Action Handler)? quickAction = null, bool preferSlateTile = false)
    {
        UIElement content = Row(icon, title, item, hasDetails: false, preferSlateTile: preferSlateTile);
        if (quickAction is { } action)
        {
            var stack = new StackPanel();
            stack.Children.Add(content);
            var button = QuickActionButton(action.Label, action.Handler);
            button.Margin = new Thickness(51, 8, 0, 0);
            stack.Children.Add(button);
            content = stack;
        }
        var card = SoftKeySettingsDesign.Card(content);
        card.Padding = new Thickness(12, 10, 12, 10);
        card.Margin = new Thickness(0, 0, 0, 8);
        cards.Children.Add(card);
    }

    Button QuickActionButton(string label, Action handler)
    {
        var button = SoftKeyButtonDesign.Action(label);
        button.Width = double.NaN;
        button.Height = 30;
        button.Margin = new Thickness(0);
        button.Padding = new Thickness(11, 3, 11, 3);
        button.HorizontalAlignment = HorizontalAlignment.Left;
        button.Focusable = false;
        button.Click += (_, _) =>
        {
            Close();
            handler();
        };
        return button;
    }

    static Grid Row(string icon, string title, SoftKeyDriftStatus.Item item, bool hasDetails = false, bool preferSlateTile = false)
    {
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var (tileBg, tileFg) = item.Warning ? (SoftKeyPopupDesign.ErrorSurface, SoftKeyPopupDesign.ErrorText)
            : preferSlateTile ? (SoftKeyPopupDesign.ActionSurface, SoftKeyPopupDesign.IconAccent)
            : item.Good ? (OkBg, OkFg)
            : (NeutralBg, NeutralFg);
        var tile = Tile(38, 8, tileBg, Glyph(icon, 18, tileFg, 1.6));
        tile.Margin = new Thickness(0, 0, 13, 0);
        row.Children.Add(tile);

        var content = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { Label(title, 13, true) } };
        if (!string.IsNullOrEmpty(item.Detail))
        {
            var detail = Label(item.Detail, 12);
            detail.Margin = new Thickness(0, 2.5, 0, 0);
            content.Children.Add(detail);
        }
        Grid.SetColumn(content, 1);
        row.Children.Add(content);

        var right = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 0, 0, 0)
        };
        right.Children.Add(StatusPill(item));
        if (hasDetails)
        {
            right.Children.Add(new TextBlock
            {
                Text = "›", FontSize = 16, FontWeight = FontWeights.SemiBold,
                Foreground = SoftKeyPopupDesign.SecondaryText,
                Margin = new Thickness(8, -1, 2, 0), VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            });
        }
        Grid.SetColumn(right, 2);
        row.Children.Add(right);
        return row;
    }

    static Border TimelineNode(SoftKeyDriftStatus.Item item)
    {
        (Brush bg, Brush border, Brush fg, string glyph) = item.Warning
            ? (SoftKeyPopupDesign.ErrorSurface, SoftKeyPopupDesign.ErrorBorder, SoftKeyPopupDesign.ErrorText, SmallAlert)
            : item.Good ? (OkBg, OkBorder, OkFg, SmallCheck)
            : (NeutralBg, NeutralBorder, NeutralFg, SmallDash);
        return new Border
        {
            Width = 26, Height = 26, CornerRadius = new CornerRadius(13),
            Background = bg, BorderBrush = border, BorderThickness = new Thickness(1),
            IsHitTestVisible = false,
            Child = Glyph(glyph, 13, fg, 1.9, viewSize: 16)
        };
    }

    static Border StatusPill(SoftKeyDriftStatus.Item item)
    {
        (Brush bg, Brush border, Brush fg) = item.Warning
            ? (SoftKeyPopupDesign.ErrorSurface, SoftKeyPopupDesign.ErrorBorder, SoftKeyPopupDesign.ErrorText)
            : item.Good ? (OkBg, OkBorder, OkFg)
            : (NeutralBg, NeutralBorder, NeutralFg);
        return new Border
        {
            Background = bg, BorderBrush = border, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9), Padding = new Thickness(9, 3, 9, 3),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center, MaxWidth = 128, IsHitTestVisible = false,
            Child = new TextBlock
            {
                Text = item.State, FontSize = 11, FontWeight = FontWeights.SemiBold,
                Foreground = fg, HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis
            }
        };
    }

    static Border Tile(double size, double radius, Brush background, UIElement child) => new()
    {
        Width = size, Height = size, CornerRadius = new CornerRadius(radius),
        Background = background, VerticalAlignment = VerticalAlignment.Center,
        IsHitTestVisible = false, Child = child
    };

    static Viewbox Glyph(string outline, double size, Brush stroke, double thickness, double viewSize = 20) => new()
    {
        Width = size, Height = size, Stretch = Stretch.Uniform, IsHitTestVisible = false,
        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        Child = new Path
        {
            Data = Geometry.Parse(outline), Stroke = stroke, StrokeThickness = thickness,
            Width = viewSize, Height = viewSize,
            StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
        }
    };

    static TextBlock Label(string text, double size, bool strong = false) => new()
    {
        Text = text, FontSize = size, FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal,
        Foreground = strong ? SoftKeyPopupDesign.PrimaryText : SoftKeyPopupDesign.SecondaryText,
        TextWrapping = TextWrapping.Wrap, IsHitTestVisible = false
    };
}
