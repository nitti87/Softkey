using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

enum StartupStepState { Waiting, Running, Done, Slow, Background }

sealed record StartupStepDefinition(string Title, string Detail);

sealed record SoftKeyStartupResult(KeyboardWindow Window, SoftKeyDriftStatus.Snapshot InitialDrift, bool UsedBackupPlan);

sealed class SoftKeyStartupSplashWindow : Window
{
    internal EventWaitHandle SignalEdgeLaunchWhenRendered(string sid)
    {
        var shown = DesktopStartupReady.CreateSplashSignal(sid);
        if (shown != null)
            ContentRendered += (_, _) => { if (IsVisible) shown.Set(); };
        return shown;
    }

    const string KeyboardOutline = "M 2,4.5 H 18 Q 18.8,4.5 18.8,5.3 V 14.7 Q 18.8,15.5 18,15.5 H 2 Q 1.2,15.5 1.2,14.7 V 5.3 Q 1.2,4.5 2,4.5 Z M 5.2,8.2 H 6.8 M 9.2,8.2 H 10.8 M 13.2,8.2 H 14.8 M 5.2,10.6 H 6.8 M 9.2,10.6 H 10.8 M 13.2,10.6 H 14.8 M 6.5,13 H 13.5";
    const string PulseOutline = "M 2,10 H 6 L 8,5 L 11,15 L 14,10 H 18";
    const string ClockOutline = "M 10,2.5 A 7.5,7.5 0 1 1 9.99,2.5 M 10,6 V 10.4 L 12.8,12";
    const string ShieldCheckOutline = "M 10,2 L 16,4.5 V 9.5 C 16,13.5 13.4,16.4 10,17.8 C 6.6,16.4 4,13.5 4,9.5 V 4.5 Z M 7.2,10 L 9.1,11.9 L 13,8";
    const string SmallCheck = "M 3.2,8.4 L 6.6,11.8 L 13,4.8";
    const string SmallClock = "M 8,4.2 V 8.3 L 10.6,9.8";
    const string SmallArrow = "M 3.5,8 H 12.2 M 9.2,5 L 12.2,8 L 9.2,11";
    const string SmallDash = "M 4.4,8 H 11.6";
    const string SmallRingArc = "M 8,3 A 5,5 0 0 1 13,8 A 5,5 0 0 1 8,13 A 5,5 0 0 1 3,8";

    static readonly Brush OkBg = SoftKeyPopupDesign.SuccessSurface;
    static readonly Brush OkBorder = SoftKeyPopupDesign.SuccessBorder;
    static readonly Brush OkFg = SoftKeyPopupDesign.SuccessText;
    static readonly Brush LagBg = FrozenBrush(0xFB, 0xF1, 0xDC);
    static readonly Brush LagBorder = FrozenBrush(0xDF, 0xC3, 0x88);
    static readonly Brush LagFg = FrozenBrush(0x7A, 0x4E, 0x0B);
    static readonly Brush LagCalloutBody = FrozenBrush(0x5B, 0x3A, 0x08);
    static readonly Brush LagFill = FrozenBrush(0xB8, 0x7A, 0x19);
    static readonly Brush NeutralBg = SoftKeyKeyDesign.ModifierFace;
    static readonly Brush NeutralBorder = SoftKeyPopupDesign.CardBorder;
    static readonly Brush NeutralFg = SoftKeyPopupDesign.SecondaryText;
    static readonly Brush StepDividerBrush = FrozenBrush(0xE6, 0xE2, 0xD9);
    static readonly Brush BadgeBorder = FrozenBrush(0xB5, 0xCB, 0xE0);

    internal static readonly StartupStepDefinition[] DefaultSteps =
    {
        new("Inställningar & ordlista", "Läser profil, ordlista och sparade förslag"),
        new("Tangentbord & DragKey", "Förbereder layout, panel och Autoklick"),
        new("Reservstart med mus", "Startar och bekräftar bakgrundstjänsten"),
        new("Driftstatus & behörighet", "Kontrollerar UIAccess och inloggningskopia")
    };

    sealed class StepRowVisual
    {
        public Border Node;
        public TextBlock Detail;
        public Border Pill;
        public TextBlock PillText;
    }

    readonly StepRowVisual[] stepRows = new StepRowVisual[DefaultSteps.Length];
    readonly Border heroTile;
    readonly TextBlock heroTitle;
    readonly TextBlock heroSubtitle;
    readonly Border percentPill;
    readonly TextBlock percentText;
    readonly ProgressBar progressBar;
    readonly Border lagCallout;
    readonly TextBlock lagCalloutText;
    readonly StackPanel normalFooterRow;
    readonly Ellipse footerDot;
    readonly TextBlock footerNoteText;
    readonly DockPanel lagFooterRow;
    readonly TextBlock lagCountdownText;
    readonly Button openNowButton;
    readonly Border openNowDwellBar;
    readonly DwellTracker dwellTracker = new();
    readonly DispatcherTimer dwellTimer = new(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(32) };

    int dwellMs = 900;
    int jitterPx = 25;
    bool armedOnOpenNow;
    bool allowClose;
    bool openNowSignaled;

    internal event Action OpenNowRequested;
    readonly EdgeStartupCard edgeCard;
    int edgeStep = 1;
    internal bool IsEdgeLaunch => edgeCard != null;

    internal async Task PrepareKeyboardFallbackAsync(CancellationToken token)
    {
        if (edgeCard == null || token.IsCancellationRequested) return;
        HideLagBackup();
        edgeCard.Rebuilding();
        try { await Task.Delay(750, token); }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }

    public SoftKeyStartupSplashWindow(long buildNumber = 0, bool fromEdge = false)
    {
        Title = "Startar SoftKey";
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        SourceInitialized += (_, _) => Native.NoActivate(new WindowInteropHelper(this).Handle);
        SoftKeyPopupDesign.ConfigureWindow(this);
        SoftKeyPopupDesign.KeepResizeInWorkArea(this);
        Closing += (_, e) => { if (!allowClose) e.Cancel = true; };

        heroTile = new Border
        {
            Width = 40, Height = 40, CornerRadius = new CornerRadius(9),
            Background = SoftKeyPopupDesign.ActionSurface,
            Margin = new Thickness(0, 0, 12, 0),
            VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false,
            Child = Glyph(PulseOutline, 20, SoftKeyPopupDesign.Accent, 1.7)
        };
        DockPanel.SetDock(heroTile, Dock.Left);

        percentText = new TextBlock
        {
            Text = "0 %", FontSize = 11.5, FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.ActionText, IsHitTestVisible = false
        };
        percentPill = new Border
        {
            Background = SoftKeyPopupDesign.ActionSurface,
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(9, 2.5, 9, 2.5),
            Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false,
            Child = percentText
        };
        DockPanel.SetDock(percentPill, Dock.Right);

        heroTitle = new TextBlock
        {
            Text = "Startar SoftKey…", FontSize = 14.5, FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.PrimaryText, TextWrapping = TextWrapping.Wrap,
            IsHitTestVisible = false
        };
        var titleRow = new DockPanel { Children = { percentPill, heroTitle } };

        heroSubtitle = new TextBlock
        {
            Text = "Förbereder dina inställningar", FontSize = 12,
            Foreground = SoftKeyPopupDesign.SecondaryText, TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 2, 0, 0), IsHitTestVisible = false
        };

        var heroTextStack = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children = { titleRow, heroSubtitle }
        };

        var heroHeader = new DockPanel { Children = { heroTile, heroTextStack } };

        progressBar = new ProgressBar
        {
            Height = 6, Minimum = 0, Maximum = 100, Value = 0,
            Foreground = SoftKeyPopupDesign.Accent,
            Background = SoftKeyPopupDesign.ActionSurface,
            Template = SoftKeyPopupDesign.ProgressTemplate,
            BorderThickness = new Thickness(0),
            Margin = new Thickness(0, 12, 0, 0)
        };

        var heroCard = SoftKeySettingsDesign.Card(new StackPanel { Children = { heroHeader, progressBar } });
        heroCard.Padding = new Thickness(14, 13, 14, 13);

        var lagIcon = Glyph(ClockOutline, 16, LagFg, 1.65);
        lagIcon.Margin = new Thickness(0, 1.5, 10, 0);
        lagIcon.VerticalAlignment = VerticalAlignment.Top;
        DockPanel.SetDock(lagIcon, Dock.Left);

        lagCalloutText = new TextBlock
        {
            FontSize = 12, Foreground = LagCalloutBody, TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 2, 0, 0), IsHitTestVisible = false
        };
        var lagStack = new StackPanel
        {
            Children =
            {
                new TextBlock
                {
                    Text = "Backup-plan aktiv", FontSize = 12, FontWeight = FontWeights.SemiBold,
                    Foreground = LagFg, IsHitTestVisible = false
                },
                lagCalloutText
            }
        };
        lagCallout = new Border
        {
            Background = LagBg, BorderBrush = LagBorder, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 9, 12, 9),
            Margin = new Thickness(0, 10, 0, 0), Visibility = Visibility.Collapsed,
            Child = new DockPanel { Children = { lagIcon, lagStack } }
        };

        var stepsPanel = new StackPanel();
        for (int i = 0; i < DefaultSteps.Length; i++)
        {
            stepsPanel.Children.Add(BuildStepRow(i, DefaultSteps[i]));
            if (i < DefaultSteps.Length - 1)
            {
                stepsPanel.Children.Add(new Border
                {
                    Height = 1, Background = StepDividerBrush,
                    Margin = new Thickness(12, 0, 12, 0), IsHitTestVisible = false
                });
            }
        }
        var stepsCard = SoftKeySettingsDesign.Card(stepsPanel);
        stepsCard.Padding = new Thickness(0, 4, 0, 4);
        stepsCard.Margin = new Thickness(0, 10, 0, 0);

        var body = new StackPanel { Children = { heroCard, lagCallout, stepsCard } };

        footerDot = new Ellipse
        {
            Width = 7, Height = 7, Fill = SoftKeyPopupDesign.Accent,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0),
            IsHitTestVisible = false
        };
        footerNoteText = new TextBlock
        {
            Text = "Kontrollerar att allt är klart innan tangentbordet öppnas",
            FontSize = 12, Foreground = SoftKeyPopupDesign.SecondaryText,
            VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap,
            IsHitTestVisible = false
        };
        normalFooterRow = new StackPanel
        {
            Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center,
            Children = { footerDot, footerNoteText }
        };

        lagCountdownText = new TextBlock
        {
            Text = "Automatisk öppning om 3 s", FontSize = 12,
            Foreground = SoftKeyPopupDesign.SecondaryText, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0), IsHitTestVisible = false
        };

        openNowButton = SoftKeyButtonDesign.Action("Öppna SoftKey nu", primary: true,
            contentAlignment: HorizontalAlignment.Stretch);
        openNowButton.Width = double.NaN;
        openNowButton.MinWidth = 148;
        openNowButton.Height = double.NaN;
        openNowButton.MinHeight = 38;
        openNowButton.Margin = new Thickness(0);
        openNowButton.Padding = new Thickness(14, 4, 14, 2);
        openNowButton.Focusable = false;
        AutomationProperties.SetName(openNowButton, "Öppna SoftKey nu");

        openNowDwellBar = new Border
        {
            Height = 3, Width = 0, CornerRadius = new CornerRadius(1.5),
            Background = Brushes.White, Opacity = 0.9,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(-8, 0, -8, 0), IsHitTestVisible = false
        };
        var openNowLabel = new TextBlock
        {
            Text = "Öppna SoftKey nu", FontSize = 12.5, FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.OnAccentText,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 3), IsHitTestVisible = false
        };
        openNowButton.Content = new Grid { Children = { openNowLabel, openNowDwellBar } };
        openNowButton.Click += (_, _) => TriggerOpenNow();
        DockPanel.SetDock(openNowButton, Dock.Right);

        lagFooterRow = new DockPanel
        {
            LastChildFill = true, Visibility = Visibility.Collapsed,
            Children = { openNowButton, lagCountdownText }
        };

        var footer = new Grid
        {
            MinHeight = 38,
            Children = { normalFooterRow, lagFooterRow }
        };

        Border titleBadge = buildNumber > 0
            ? new Border
            {
                Background = SoftKeyPopupDesign.ActionSurface,
                BorderBrush = BadgeBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(8, 2, 8, 2),
                Child = new TextBlock
                {
                    Text = FormattableString.Invariant($"Bygge {buildNumber}"),
                    FontSize = 11, FontWeight = FontWeights.SemiBold,
                    Foreground = SoftKeyPopupDesign.ActionText
                }
            }
            : null;

        var sections = SoftKeyPopupDesign.Sections(420, body, footer, new Thickness(16, 12, 16, 14));
        if (fromEdge)
        {
            edgeCard = new EdgeStartupCard();
            // The normal slow-step action stays available, including dwell activation.
            footer.Children.Remove(lagFooterRow);
            lagFooterRow.Margin = new Thickness(24, 114, 24, 10);
            edgeCard.Children.Add(lagFooterRow);
            // Set the final bounds before the first frame, even when the pointer has crossed monitors.
            var center = EdgeLaunchFlyout.CenterBounds(SystemParameters.WorkArea);
            double padding = EdgeStartupCard.Shadow * center.Width / EdgeStartupCard.FullWidth;
            WindowStartupLocation = WindowStartupLocation.Manual;
            SizeToContent = SizeToContent.Manual;
            Left = center.Left - padding;
            Top = center.Top - padding;
            Width = center.Width + 2 * padding;
            Height = center.Height + 2 * padding;
            Content = new Viewbox
            {
                Child = new Border { Padding = new Thickness(EdgeStartupCard.Shadow), Child = edgeCard },
                StretchDirection = StretchDirection.DownOnly
            };
            Closed += (_, _) => edgeCard.Stop();
        }
        else Content = SoftKeyPopupDesign.Frame(Title, sections, close: null, beginDrag: DragMove,
            titleIcon: SoftKeyPopupDesign.TitleIcon(Geometry.Parse(KeyboardOutline)),
            titleBadge: titleBadge);

        dwellTimer.Tick += OnDwellTick;
        Closed += (_, _) => dwellTimer.Stop();

        for (int i = 0; i < DefaultSteps.Length; i++)
            SetStepState(i, StartupStepState.Waiting);
    }

    UIElement BuildStepRow(int index, StartupStepDefinition step)
    {
        var row = new Grid { Margin = new Thickness(12, 9, 12, 9) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var node = new Border
        {
            Width = 24, Height = 24, CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0), IsHitTestVisible = false
        };
        row.Children.Add(node);

        var title = new TextBlock
        {
            Text = step.Title, FontSize = 13, FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.PrimaryText, TextWrapping = TextWrapping.Wrap,
            IsHitTestVisible = false
        };
        var detail = new TextBlock
        {
            Text = step.Detail, FontSize = 11.5,
            Foreground = NeutralFg, TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 1.5, 0, 0), IsHitTestVisible = false
        };
        var textStack = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children = { title, detail }
        };
        Grid.SetColumn(textStack, 1);
        row.Children.Add(textStack);

        var pillText = new TextBlock
        {
            FontSize = 11, FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center,
            TextAlignment = TextAlignment.Center,
            IsHitTestVisible = false
        };
        var pill = new Border
        {
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(9),
            Padding = new Thickness(9, 2.5, 9, 2.5), Margin = new Thickness(10, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false,
            Child = pillText
        };
        Grid.SetColumn(pill, 2);
        row.Children.Add(pill);

        stepRows[index] = new StepRowVisual { Node = node, Detail = detail, Pill = pill, PillText = pillText };
        return row;
    }

    internal void ConfigureDwell(int dwellMs, int jitterPx)
    {
        this.dwellMs = Math.Clamp(dwellMs, 600, 1500);
        this.jitterPx = Math.Clamp(jitterPx, 10, 60);
    }

    internal void SetProgress(double percent, string heading, string subtitle, string footerNote = null,
        bool ready = false, bool lag = false)
    {
        double clamped = Math.Clamp(percent, 0, 100);
        if (edgeCard != null && ready)
            edgeCard.Report(clamped, edgeStep, "Tangentbordet kan användas", true, false);
        progressBar.Value = clamped;
        percentText.Text = FormattableString.Invariant($"{Math.Round(clamped)} %");
        heroTitle.Text = heading ?? "";
        heroSubtitle.Text = subtitle ?? "";

        if (ready)
        {
            heroTile.Background = OkBg;
            heroTile.Child = Glyph(ShieldCheckOutline, 20, OkFg, 1.65);
            percentPill.Background = OkBg;
            percentText.Foreground = OkFg;
            progressBar.Foreground = OkFg;
            footerDot.Fill = OkFg;
        }
        else if (lag)
        {
            heroTile.Background = LagBg;
            heroTile.Child = Glyph(ClockOutline, 20, LagFg, 1.65);
            percentPill.Background = LagBg;
            percentText.Foreground = LagFg;
            progressBar.Foreground = LagFill;
            footerDot.Fill = LagFill;
        }
        else
        {
            heroTile.Background = SoftKeyPopupDesign.ActionSurface;
            heroTile.Child = Glyph(PulseOutline, 20, SoftKeyPopupDesign.Accent, 1.7);
            percentPill.Background = SoftKeyPopupDesign.ActionSurface;
            percentText.Foreground = SoftKeyPopupDesign.ActionText;
            progressBar.Foreground = SoftKeyPopupDesign.Accent;
            footerDot.Fill = SoftKeyPopupDesign.Accent;
        }

        if (!string.IsNullOrEmpty(footerNote))
            footerNoteText.Text = footerNote;
    }

    internal void SetStepState(int index, StartupStepState state, string detailOverride = null)
    {
        if (index < 0 || index >= stepRows.Length) return;
        if (edgeCard != null && state == StartupStepState.Running)
        {
            edgeStep = index + 1;
            string message = index switch
            {
                0 => "Läser inställningar och ordlista",
                1 => "Förbereder tangentbordet och DragKey",
                2 => "Kontrollerar kantstarten",
                _ => "Kontrollerar driftstatus och behörigheter"
            };
            edgeCard.Report(progressBar.Value, edgeStep, message, false, false);
        }
        var row = stepRows[index];
        row.Detail.Text = detailOverride ?? state switch
        {
            StartupStepState.Slow => "Svarar långsammare än vanligt — backup-plan redo",
            StartupStepState.Background => "Fortsätter automatiskt efter att tangentbordet öppnats",
            _ => DefaultSteps[index].Detail
        };

        var (bg, border, fg, glyph, pillText) = state switch
        {
            StartupStepState.Done => (OkBg, OkBorder, OkFg, SmallCheck, "Klar"),
            StartupStepState.Running => (SoftKeyPopupDesign.ActionSurface, SoftKeyPopupDesign.ActionBorder,
                SoftKeyPopupDesign.ActionText, SmallRingArc, "Pågår…"),
            StartupStepState.Slow => (LagBg, LagBorder, LagFg, SmallClock, "Långsam…"),
            StartupStepState.Background => (SoftKeyPopupDesign.ActionSurface, SoftKeyPopupDesign.ActionBorder,
                SoftKeyPopupDesign.ActionText, SmallArrow, "I bakgrunden"),
            _ => (NeutralBg, NeutralBorder, NeutralFg, SmallDash, "Väntar")
        };

        row.Node.Background = bg;
        row.Node.BorderBrush = border;
        row.Node.Child = Glyph(glyph, 12.5, fg, 1.9, viewSize: 16);

        row.Pill.Background = bg;
        row.Pill.BorderBrush = border;
        row.PillText.Text = pillText;
        row.PillText.Foreground = fg;
    }

    internal void ShowLagBackup(string stepTitle, int secondsRemaining)
    {
        int seconds = Math.Max(1, secondsRemaining);
        string stepName = string.IsNullOrWhiteSpace(stepTitle) ? "Uppstarten" : stepTitle;
        lagCalloutText.Text = FormattableString.Invariant(
            $"{stepName} tar längre tid än vanligt. SoftKey öppnas ändå om {seconds} s och slutför kontrollen i bakgrunden.");
        lagCountdownText.Text = FormattableString.Invariant($"Automatisk öppning om {seconds} s");

        edgeCard?.Report(progressBar.Value, edgeStep, "Kontrollen kan fortsätta i bakgrunden.", false, true);
        lagCallout.Visibility = Visibility.Visible;
        normalFooterRow.Visibility = Visibility.Collapsed;
        lagFooterRow.Visibility = Visibility.Visible;

        if (!dwellTimer.IsEnabled && !openNowSignaled)
        {
            armedOnOpenNow = false;
            dwellTracker.Reset();
            SetDwellProgress(0);
            dwellTimer.Start();
        }
    }

    internal void HideLagBackup()
    {
        dwellTimer.Stop();
        dwellTracker.Reset();
        SetDwellProgress(0);
        lagCallout.Visibility = Visibility.Collapsed;
        lagFooterRow.Visibility = Visibility.Collapsed;
        normalFooterRow.Visibility = Visibility.Visible;
    }

    internal void TriggerOpenNow()
    {
        if (openNowSignaled) return;
        openNowSignaled = true;
        dwellTimer.Stop();
        SetDwellProgress(1);
        OpenNowRequested?.Invoke();
    }

    internal void AllowCloseAndClose()
    {
        allowClose = true;
        dwellTimer.Stop();
        if (IsLoaded || IsVisible) Close();
    }

    void OnDwellTick(object sender, EventArgs e)
    {
        try
        {
            if (openNowSignaled || !IsVisible || lagFooterRow.Visibility != Visibility.Visible)
            {
                dwellTimer.Stop();
                SetDwellProgress(0);
                return;
            }
            var handle = new WindowInteropHelper(this).Handle;
            if (handle == IntPtr.Zero || !Native.GetCursorPos(out var point))
            {
                ResetOpenNowDwell();
                return;
            }

            bool over = Native.IsWindowAt(point, handle) && ContainsPoint(openNowButton, point);
            double now = Environment.TickCount64;
            if (!over)
            {
                armedOnOpenNow = true;
                dwellTracker.ObserveMovement(point.X, point.Y, jitterPx, now);
                dwellTracker.Reset();
                SetDwellProgress(0);
                return;
            }
            if (!armedOnOpenNow)
            {
                SetDwellProgress(0);
                return;
            }
            if (!dwellTracker.Update(point.X, point.Y, DwellTarget.SoftKeyControl, now, dwellMs, jitterPx, false, openNowButton))
            {
                SetDwellProgress(dwellTracker.Progress(now, dwellMs));
                return;
            }
            dwellTracker.Complete(now, false);
            TriggerOpenNow();
        }
        catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex))
        {
            ResetOpenNowDwell();
        }
    }

    void ResetOpenNowDwell()
    {
        dwellTracker.Reset();
        SetDwellProgress(0);
    }

    void SetDwellProgress(double progress)
    {
        double clamped = Math.Clamp(progress, 0, 1);
        double trackWidth = openNowButton.ActualWidth > 0 ? openNowButton.ActualWidth - 12 : 136;
        openNowDwellBar.Width = clamped <= 0 ? 0 : Math.Max(0, trackWidth * clamped);
    }

    static bool ContainsPoint(FrameworkElement element, Native.POINT point)
    {
        if (element.ActualWidth <= 0 || element.ActualHeight <= 0 || PresentationSource.FromVisual(element) == null)
            return false;
        var local = element.PointFromScreen(new Point(point.X, point.Y));
        return new Rect(element.RenderSize).Contains(local);
    }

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

    static Brush FrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}

sealed class SoftKeyStartupRunner
{
    readonly TimeSpan stepTimeout;
    readonly TimeSpan lagNoticeDelay;
    readonly TimeSpan hardTotalTimeout;
    readonly TimeSpan readyDisplayDelay;

    public SoftKeyStartupRunner(
        TimeSpan? stepTimeout = null,
        TimeSpan? lagNoticeDelay = null,
        TimeSpan? hardTotalTimeout = null,
        TimeSpan? readyDisplayDelay = null)
    {
        this.stepTimeout = stepTimeout ?? TimeSpan.FromMilliseconds(3500);
        this.lagNoticeDelay = lagNoticeDelay ?? TimeSpan.FromMilliseconds(2200);
        this.hardTotalTimeout = hardTotalTimeout ?? TimeSpan.FromMilliseconds(7000);
        this.readyDisplayDelay = readyDisplayDelay ?? TimeSpan.FromMilliseconds(220);
    }

    internal async Task<SoftKeyStartupResult> RunAsync(
        SoftKeyStartupSplashWindow splash,
        Action preloadSettings,
        Func<KeyboardWindow> createKeyboardWindow,
        Func<CancellationToken, bool> ensureEdgeLaunch,
        Func<KeyboardWindow, CancellationToken, SoftKeyDriftStatus.Snapshot> readDriftStatus,
        CancellationToken shutdownToken = default,
        Func<bool> isSessionLocked = null)
    {
        var total = Stopwatch.StartNew();
        bool locked() => isSessionLocked?.Invoke() == true;
        bool usedBackupPlan = false;
        bool openedEarly = false;

        using var earlyOpenCts = new CancellationTokenSource();
        void OnOpenNow()
        {
            openedEarly = true;
            try { if (!earlyOpenCts.IsCancellationRequested) earlyOpenCts.Cancel(); }
            catch (ObjectDisposedException) { }
        }
        if (splash != null) splash.OpenNowRequested += OnOpenNow;

        KeyboardWindow window = null;
        SoftKeyDriftStatus.Snapshot initialDrift = null;

        try
        {
            // Step 0: Inställningar & ordlista
            splash?.SetProgress(18, "Läser inställningar & ordlista…", "Steg 1 av 4 · Återställer personlig profil",
                "Kontrollerar att allt är klart innan tangentbordet öppnas");
            splash?.SetStepState(0, StartupStepState.Running);
            if (preloadSettings != null && !shutdownToken.IsCancellationRequested && !locked())
            {
                var preloadCompleted = await RunWithBackupPlanAsync(
                    splash, stepIndex: 0, stepTitle: SoftKeyStartupSplashWindow.DefaultSteps[0].Title,
                    work: _ => { preloadSettings(); return true; },
                    totalElapsed: () => total.Elapsed,
                    earlyOpenToken: earlyOpenCts.Token,
                    shutdownToken: shutdownToken,
                    onLagActiveChanged: () => { });
                if (preloadCompleted.TimedOutOrSkipped)
                {
                    usedBackupPlan = true;
                    splash?.SetStepState(0, StartupStepState.Background);
                }
                else
                {
                    splash?.SetStepState(0, StartupStepState.Done);
                }
            }
            else
            {
                splash?.SetStepState(0, StartupStepState.Done);
            }

            // Step 1: Tangentbord & DragKey
            if (!shutdownToken.IsCancellationRequested && !locked())
            {
                splash?.SetProgress(45, "Förbereder tangentbord & DragKey…", "Steg 2 av 4 · Laddar layout och Autoklick",
                    "Kontrollerar att allt är klart innan tangentbordet öppnas");
                splash?.SetStepState(1, StartupStepState.Running);
                if (splash?.IsEdgeLaunch == true)
                    await Dispatcher.Yield(DispatcherPriority.Background);
                if (!locked() && !shutdownToken.IsCancellationRequested)
                    window = createKeyboardWindow();
                splash?.SetStepState(1, StartupStepState.Done);
            }

            // Step 2: Reservstart med mus
            if (openedEarly || shutdownToken.IsCancellationRequested || locked() || total.Elapsed >= hardTotalTimeout)
            {
                usedBackupPlan = true;
                splash?.SetStepState(2, StartupStepState.Background);
            }
            else if (ensureEdgeLaunch != null)
            {
                splash?.SetProgress(70, "Startar reservstart med mus…", "Steg 3 av 4 · Bekräftar bakgrundstjänsten",
                    "Kontrollerar att allt är klart innan tangentbordet öppnas");
                splash?.SetStepState(2, StartupStepState.Running);
                var edgeOutcome = await RunWithBackupPlanAsync(
                    splash, stepIndex: 2, stepTitle: SoftKeyStartupSplashWindow.DefaultSteps[2].Title,
                    work: ensureEdgeLaunch,
                    totalElapsed: () => total.Elapsed,
                    earlyOpenToken: earlyOpenCts.Token,
                    shutdownToken: shutdownToken,
                    onLagActiveChanged: () => splash?.SetProgress(70, "Reservstart tar längre tid…",
                        "Backup-plan aktiv · Övriga delar är startklara", lag: true));

                if (edgeOutcome.TimedOutOrSkipped)
                {
                    usedBackupPlan = true;
                    splash?.SetStepState(2, StartupStepState.Background);
                }
                else
                {
                    splash?.SetStepState(2, StartupStepState.Done);
                }
            }
            else
            {
                splash?.SetStepState(2, StartupStepState.Done);
            }

            // Step 3: Driftstatus & behörighet
            if (window == null || openedEarly || shutdownToken.IsCancellationRequested || locked() || total.Elapsed >= hardTotalTimeout)
            {
                usedBackupPlan = true;
                splash?.SetStepState(3, StartupStepState.Background);
            }
            else if (readDriftStatus != null)
            {
                string subtitle = usedBackupPlan
                    ? "Reservstart flyttades till bakgrunden · Kontrollerar UIAccess"
                    : "Steg 4 av 4 · Kontrollerar UIAccess och inloggningskopia";
                splash?.SetProgress(90, "Verifierar driftstatus & behörighet…", subtitle, "Nästan klar…");
                splash?.SetStepState(3, StartupStepState.Running);

                var capturedWindow = window;
                var driftOutcome = await RunWithBackupPlanAsync(
                    splash, stepIndex: 3, stepTitle: SoftKeyStartupSplashWindow.DefaultSteps[3].Title,
                    work: ct => readDriftStatus(capturedWindow, ct),
                    totalElapsed: () => total.Elapsed,
                    earlyOpenToken: earlyOpenCts.Token,
                    shutdownToken: shutdownToken,
                    onLagActiveChanged: () => splash?.SetProgress(90, "Driftkontrollen tar längre tid…",
                        "Backup-plan aktiv · Tangentbordet är startklart", lag: true));

                if (driftOutcome.TimedOutOrSkipped)
                {
                    usedBackupPlan = true;
                    splash?.SetStepState(3, StartupStepState.Background);
                }
                else
                {
                    initialDrift = driftOutcome.Value;
                    splash?.SetStepState(3, StartupStepState.Done);
                }
            }
            else
            {
                splash?.SetStepState(3, StartupStepState.Done);
            }

            splash?.HideLagBackup();
            splash?.SetProgress(
                100,
                "SoftKey är redo",
                usedBackupPlan ? "Återstående kontroller slutförs i bakgrunden" : "Alla 4 kontroller slutförda · Tangentbordet öppnas",
                usedBackupPlan ? "Backup-plan använd · Öppnar tangentbordet…" : "Allt verifierat · Öppnar tangentbordet…",
                ready: true);

            if (!openedEarly && !usedBackupPlan && !locked() && !shutdownToken.IsCancellationRequested && readyDisplayDelay > TimeSpan.Zero)
            {
                try { await Task.Delay(readyDisplayDelay, shutdownToken); }
                catch (OperationCanceledException) { }
            }

            return new SoftKeyStartupResult(window, initialDrift, usedBackupPlan);
        }
        finally
        {
            if (splash != null) splash.OpenNowRequested -= OnOpenNow;
        }
    }

    async Task<(bool TimedOutOrSkipped, T Value)> RunWithBackupPlanAsync<T>(
        SoftKeyStartupSplashWindow splash,
        int stepIndex,
        string stepTitle,
        Func<CancellationToken, T> work,
        Func<TimeSpan> totalElapsed,
        CancellationToken earlyOpenToken,
        CancellationToken shutdownToken,
        Action onLagActiveChanged)
    {
        TimeSpan remainingTotal = hardTotalTimeout - totalElapsed();
        if (remainingTotal <= TimeSpan.Zero || earlyOpenToken.IsCancellationRequested || shutdownToken.IsCancellationRequested)
            return (true, default);

        TimeSpan effectiveTimeout = remainingTotal < stepTimeout ? remainingTotal : stepTimeout;
        using var workCts = CancellationTokenSource.CreateLinkedTokenSource(shutdownToken, earlyOpenToken);
        using var timeoutCts = new CancellationTokenSource();
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(workCts.Token, timeoutCts.Token);
        timeoutCts.CancelAfter(effectiveTimeout);

        var workTask = Task.Run(() => work(linkedCts.Token));
        ObserveFault(workTask);

        TimeSpan effectiveLagDelay = lagNoticeDelay < effectiveTimeout ? lagNoticeDelay : effectiveTimeout;
        var lagTask = effectiveLagDelay > TimeSpan.Zero
            ? Task.Delay(effectiveLagDelay, linkedCts.Token)
            : Task.CompletedTask;

        var first = await Task.WhenAny(workTask, lagTask);
        if (ReferenceEquals(first, workTask))
        {
            if (timeoutCts.IsCancellationRequested || earlyOpenToken.IsCancellationRequested || shutdownToken.IsCancellationRequested)
                return (true, default);
            timeoutCts.Cancel();
            return workTask.IsCompletedSuccessfully ? (false, await workTask) : (true, default);
        }

        if (earlyOpenToken.IsCancellationRequested || shutdownToken.IsCancellationRequested || timeoutCts.IsCancellationRequested)
            return (true, default);

        // Step is lagging behind normal expectations — surface the backup-plan banner, countdown, and "Öppna SoftKey nu".
        onLagActiveChanged?.Invoke();
        splash?.SetStepState(stepIndex, StartupStepState.Slow);
        var lagStarted = Stopwatch.StartNew();
        TimeSpan remainingStep = effectiveTimeout - effectiveLagDelay;

        while (!workTask.IsCompleted && !linkedCts.IsCancellationRequested)
        {
            TimeSpan timeLeft = remainingStep - lagStarted.Elapsed;
            if (timeLeft <= TimeSpan.Zero) break;
            int secsLeft = Math.Max(1, (int)Math.Ceiling(timeLeft.TotalSeconds));
            splash?.ShowLagBackup(stepTitle, secsLeft);
            int waitSliceMs = Math.Min(400, Math.Max(40, (int)timeLeft.TotalMilliseconds));
            try
            {
                var tickTask = Task.Delay(waitSliceMs, linkedCts.Token);
                var finished = await Task.WhenAny(workTask, tickTask);
                if (ReferenceEquals(finished, workTask)) break;
            }
            catch (OperationCanceledException) { break; }
        }

        splash?.HideLagBackup();
        if (timeoutCts.IsCancellationRequested || earlyOpenToken.IsCancellationRequested || shutdownToken.IsCancellationRequested)
            return (true, default);
        if (workTask.IsCompletedSuccessfully)
        {
            timeoutCts.Cancel();
            return (false, await workTask);
        }
        return (true, default);
    }

    static void ObserveFault(Task task)
    {
        _ = task.ContinueWith(static t => _ = t.Exception, CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }
}
