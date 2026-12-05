using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

sealed class HeadMouseCalibrationWindow : Window
{
    const int Attempts = 5;
    const double TargetSize = 96;
    const double TargetCenter = TargetSize / 2;
    const double RingRadius = 43;
    enum Phase { Rest, Pass, Results }
    readonly record struct Scores(int Intentional, int Accidental);

    readonly AutoclickTimingSettings current;
    readonly Action<AutoclickTimingSettings> useValues;
    DwellTracker exercise = new();
    readonly DwellTracker controls = new();
    readonly TextBlock steps = Text("", 12), heading = Text("", 17, true);
    readonly TextBlock instruction = Text("", 13), attempts = Text("", 12, true), feedback = Text("", 12);
    readonly TextBlock values = Text("", 12, true);
    readonly Grid arena = new() { Height = 122, Background = Brushes.Transparent };
    readonly Grid target = new() { Width = TargetSize, Height = TargetSize };
    readonly Path ring = new() { Stroke = SoftKeyPopupDesign.Accent, StrokeThickness = 4,
        StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
    readonly Grid lane = new() { Height = 68 };
    readonly StackPanel comparison = new();
    readonly Button next = SoftKeyButtonDesign.Action("Nästa", true);
    readonly Button cancel = SoftKeyButtonDesign.Action("Avbryt");
    readonly Border practice;

    AutoclickTimingSettings running;
    Scores baseline, scores;
    Phase phase;
    int completed;
    bool comparing, recommended, waitToLeave, crossing, crossingClicked;
    double? restDeadline;
    double shownProgress = -1;

    public HeadMouseCalibrationWindow(AutoclickTimingSettings current, Action<AutoclickTimingSettings> useValues)
    {
        this.current = current;
        this.useValues = useValues;
        Title = "Kalibrera HeadMouse";
        ShowInTaskbar = false;
        TextBlock targetIcon = Text("·", 35, true);
        targetIcon.HorizontalAlignment = HorizontalAlignment.Center;
        targetIcon.VerticalAlignment = VerticalAlignment.Center;
        target.Children.Add(new Ellipse { Width = 86, Height = 86, Fill = SoftKeyPopupDesign.ActionSurface,
            Stroke = SoftKeyPopupDesign.ControlOutline, StrokeThickness = 2 });
        target.Children.Add(ring);
        target.Children.Add(targetIcon);
        lane.Background = SoftKeyPopupDesign.ActionSurface;
        lane.ColumnDefinitions.Add(new ColumnDefinition());
        lane.ColumnDefinitions.Add(new ColumnDefinition());
        lane.ColumnDefinitions.Add(new ColumnDefinition());
        AddLaneLabel("Start", 0);
        AddLaneLabel("→", 1);
        AddLaneLabel("Mål", 2);
        arena.Children.Add(target);
        arena.Children.Add(lane);

        steps.Foreground = SoftKeyPopupDesign.ActionText;
        steps.Margin = new Thickness(0, 0, 0, 12);
        heading.Margin = new Thickness(0, 0, 0, 5);
        instruction.Margin = new Thickness(0, 0, 0, 10);
        feedback.Margin = new Thickness(0, 5, 0, 0);
        AutomationProperties.SetLiveSetting(attempts, AutomationLiveSetting.Polite);
        practice = SoftKeySettingsDesign.Card(new StackPanel { Children = { arena, attempts, feedback } });
        var body = new StackPanel { Children = { steps, heading, instruction, practice, comparison } };
        var scroll = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        cancel.IsCancel = next.IsDefault = true;
        cancel.Click += (_, _) => Close();
        next.Width = double.NaN;
        next.MinWidth = 94;
        next.Padding = new Thickness(10, 4, 10, 4);
        next.Height = cancel.Height = 40;
        next.Click += (_, _) => Advance();
        var footer = new DockPanel();
        var actions = SoftKeyButtonDesign.Row(cancel, next);
        DockPanel.SetDock(actions, Dock.Right);
        footer.Children.Add(actions);
        values.VerticalAlignment = VerticalAlignment.Center;
        values.Foreground = SoftKeyPopupDesign.ActionText;
        footer.Children.Add(values);
        var sections = SoftKeyPopupDesign.Sections(454, scroll, footer);
        Content = SoftKeyPopupDesign.Frame(Title, sections, Close, DragMove);
        SoftKeyPopupDesign.ConfigureWindow(this, available =>
        {
            sections.Width = Math.Min(454, available.Width - 24);
            scroll.MaxHeight = Math.Max(100, available.Height - 138);
        });
        SoftKeyPopupDesign.KeepResizeInWorkArea(this);
        controls.SetMotionFilter(current.MotionFilter, current.CustomMotion);
        Begin(current);

        void AddLaneLabel(string label, int column)
        {
            var text = Text(label, column == 1 ? 26 : 13, true);
            text.HorizontalAlignment = HorizontalAlignment.Center;
            text.VerticalAlignment = VerticalAlignment.Center;
            text.Foreground = SoftKeyPopupDesign.ActionText;
            Grid.SetColumn(text, column);
            lane.Children.Add(text);
        }

        IsVisibleChanged += (_, _) =>
        {
            if (!IsVisible) ResetPointer();
        };
    }

    static TextBlock Text(string text, double size, bool strong = false) => new()
    {
        Text = text, FontSize = size, FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal,
        Foreground = strong ? SoftKeyPopupDesign.PrimaryText : SoftKeyPopupDesign.SecondaryText,
        TextWrapping = TextWrapping.Wrap, IsHitTestVisible = false
    };

    void Begin(AutoclickTimingSettings timing)
    {
        running = timing;
        scores = default;
        SetPhase(Phase.Rest);
    }

    void SetPhase(Phase nextPhase)
    {
        phase = nextPhase;
        completed = 0;
        ResetPointer();
        waitToLeave = false;
        steps.Text = phase switch
        {
            Phase.Rest => "● Vila      ○ Passera      ○ Resultat",
            Phase.Pass => "✓ Vila      ● Passera      ○ Resultat",
            _ => "✓ Vila      ✓ Passera      ● Resultat"
        };
        values.Text = phase == Phase.Results ? "" : $"{running.DwellMs} ms  ·  {running.JitterPx} px";
        target.Visibility = phase == Phase.Rest ? Visibility.Visible : Visibility.Collapsed;
        lane.Visibility = phase == Phase.Pass ? Visibility.Visible : Visibility.Collapsed;
        practice.Visibility = phase == Phase.Results ? Visibility.Collapsed : Visibility.Visible;
        comparison.Visibility = phase == Phase.Results ? Visibility.Visible : Visibility.Collapsed;
        feedback.Text = "";
        if (phase == Phase.Results) { ShowResults(); return; }
        heading.Text = phase == Phase.Rest ? "Vila på målet" : "För pekaren genom banan";
        instruction.Text = phase == Phase.Rest ? "Håll pekaren på cirkeln tills provklicket registreras."
            : "Börja i Start och för pekaren genom banan till Mål i din vanliga hastighet.";
        if (comparing) instruction.Text += " Du testar nu de nya värdena.";
        next.Content = "Nästa";
        next.IsEnabled = false;
        next.Opacity = 0.52;
        cancel.Content = "Avbryt";
        cancel.Visibility = Visibility.Visible;
        ShowAttempts();
    }

    void Advance()
    {
        switch (phase)
        {
            case Phase.Rest: SetPhase(Phase.Pass); break;
            case Phase.Pass: SetPhase(Phase.Results); break;
            case Phase.Results when !comparing && Candidate(current, scores) is { } trial:
                baseline = scores;
                comparing = true;
                Begin(trial);
                break;
            default:
                if (recommended) useValues(running);
                Close();
                break;
        }
    }

    static AutoclickTimingSettings? Candidate(AutoclickTimingSettings timing, Scores result)
    {
        if (result.Accidental > 0)
        {
            int delay = Math.Min(Settings.MaxDwellMs, timing.DwellMs + 100);
            if (delay != timing.DwellMs) return timing with { DwellMs = delay };
            if (timing.JitterPx > Settings.MinJitterPx)
                return timing with { JitterPx = Math.Max(Settings.MinJitterPx, timing.JitterPx - 5) };
        }
        else if (result.Intentional < Attempts)
        {
            int tolerance = Math.Min(Settings.MaxJitterPx, timing.JitterPx + 5);
            if (tolerance != timing.JitterPx) return timing with { JitterPx = tolerance };
            if (timing.DwellMs > Settings.MinDwellMs)
                return timing with { DwellMs = Math.Max(Settings.MinDwellMs, timing.DwellMs - 100) };
        }
        return null;
    }

    void ShowResults()
    {
        var candidate = comparing ? null : Candidate(current, scores);
        recommended = comparing && scores.Intentional >= baseline.Intentional && scores.Accidental <= baseline.Accidental
            && scores != baseline;
        heading.Text = "Jämför dina inställningar";
        instruction.Text = recommended ? "De provade värdena gav bättre resultat. Välj dem här och spara sedan med Verkställ i Autoklick."
            : comparing ? "De provade värdena gav ingen tydlig förbättring. Behåll dina nuvarande värden."
            : candidate.HasValue ? "Prova en ändring och gör om båda testen för att jämföra utfallet."
            : "Dina resultat för de nuvarande värdena visas här.";
        var table = new Grid();
        table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.6, GridUnitType.Star) });
        table.ColumnDefinitions.Add(new ColumnDefinition());
        table.ColumnDefinitions.Add(new ColumnDefinition());
        var first = comparing ? baseline : scores;
        AddRow("", "Nuvarande", comparing ? "Provade" : candidate.HasValue ? "Förslag" : "", true);
        var displayed = comparing ? running : candidate;
        AddRow("Tid före klick", $"{current.DwellMs} ms", displayed is { } d ? $"{d.DwellMs} ms" : "");
        AddRow("Rörelsetolerans", $"{current.JitterPx} px", displayed is { } j ? $"{j.JitterPx} px" : "");
        AddRow("Avsiktliga klick", $"{first.Intentional} av {Attempts}", comparing ? $"{scores.Intentional} av {Attempts}" : "");
        AddRow("Oavsiktliga klick", $"{first.Accidental} av {Attempts}", comparing ? $"{scores.Accidental} av {Attempts}" : "");
        comparison.Children.Clear();
        comparison.Children.Add(SoftKeySettingsDesign.Card(table));
        next.Content = candidate.HasValue ? "Prova förslaget" : recommended ? "Använd värdena" : "OK";
        next.IsEnabled = true;
        next.Opacity = 1;
        cancel.Visibility = next.Content is "OK" ? Visibility.Collapsed : Visibility.Visible;

        void AddRow(string label, string firstValue, string secondValue, bool title = false)
        {
            int row = table.RowDefinitions.Count;
            table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Add(label, 0);
            Add(firstValue, 1);
            Add(secondValue, 2);

            void Add(string value, int column)
            {
                var cell = Text(value, 12, title || column > 0);
                cell.Margin = new Thickness(0, row == 0 ? 0 : 7, 4, 3);
                Grid.SetRow(cell, row);
                Grid.SetColumn(cell, column);
                table.Children.Add(cell);
            }
        }
    }

    internal void UpdatePointer(Native.POINT point, double now)
    {
        bool inWindow = PresentationSource.FromVisual(this) is HwndSource source && Native.IsWindowAt(point, source.Handle);
        if (phase != Phase.Results && completed < Attempts)
        {
            if (phase == Phase.Rest) ObserveRest(point, now, inWindow);
            else ObservePass(point, now, inWindow);
        }
        if (inWindow && DesktopDwellTargets.FindLocal(point, null) is ValueTuple<DependencyObject, object>
            { Item1: Button { IsEnabled: true } button })
        {
            if (controls.ObserveMovement(point.X, point.Y, current.JitterPx, now)
                && controls.Update(point.X, point.Y, DwellTarget.SoftKeyControl, now, current.DwellMs, current.JitterPx, false, button))
            {
                controls.Complete(now, false);
                _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
                {
                    if (IsVisible && button.IsEnabled && button.IsMouseOver)
                        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, button));
                }));
            }
        }
        else controls.Reset();
    }

    void ObserveRest(Native.POINT point, double now, bool inWindow)
    {
        var local = inWindow ? target.PointFromScreen(new Point(point.X, point.Y)) : new Point(-1, -1);
        var offset = local - new Point(TargetCenter, TargetCenter);
        bool inside = offset.Length <= RingRadius;
        if (waitToLeave)
        {
            if (!inside) { waitToLeave = false; ShowProgress(0); }
            return;
        }
        if (inside)
        {
            restDeadline ??= now + Math.Max(2400, running.DwellMs * 2.5);
            if (ObserveExercise(point, now))
            {
                scores = scores with { Intentional = scores.Intentional + 1 };
                FinishAttempt("Klick registrerat");
                waitToLeave = true;
                ShowProgress(1);
                return;
            }
            ShowProgress(exercise.Progress(now, running.DwellMs));
        }
        else { exercise.Reset(); ShowProgress(0); }
        if (now >= restDeadline)
        {
            FinishAttempt("Klicket uteblev");
            waitToLeave = inside;
        }
    }

    void ObservePass(Native.POINT point, double now, bool inWindow)
    {
        var local = inWindow ? lane.PointFromScreen(new Point(point.X, point.Y)) : new Point(-1, -1);
        if (!new Rect(lane.RenderSize).Contains(local))
        {
            crossing = crossingClicked = false;
            exercise.Reset();
            return;
        }
        if (!crossing && local.X <= lane.ActualWidth / 3)
        {
            crossing = true;
            crossingClicked = false;
            exercise.Reset();
        }
        if (!crossing) return;
        if (!crossingClicked && ObserveExercise(point, now)) crossingClicked = true;
        if (local.X >= lane.ActualWidth * 2 / 3)
        {
            if (crossingClicked) scores = scores with { Accidental = scores.Accidental + 1 };
            FinishAttempt(crossingClicked ? "Oavsiktligt klick registrerat" : "Passage utan klick");
            crossing = false;
        }
    }

    bool ObserveExercise(Native.POINT point, double now)
    {
        if (!exercise.ObserveMovement(point.X, point.Y, running.JitterPx, now)
            || !exercise.Update(point.X, point.Y, DwellTarget.External, now, running.DwellMs, running.JitterPx, false))
            return false;
        exercise.Complete(now, false);
        return true;
    }

    void FinishAttempt(string result)
    {
        completed++;
        restDeadline = null;
        StartExercise();
        feedback.Text = result;
        next.IsEnabled = completed == Attempts;
        if (next.IsEnabled) next.Opacity = 1;
        ShowAttempts();
    }

    void ShowAttempts() => attempts.Text = completed == Attempts ? $"{Attempts} av {Attempts} klara"
        : $"Försök {completed + 1} av {Attempts}";

    void ShowProgress(double progress)
    {
        if (shownProgress == progress) return;
        shownProgress = progress;
        ring.Data = MouseSettingsWindow.DrawRing(new Point(TargetCenter, TargetCenter), RingRadius, progress);
    }

    internal void ResetPointer()
    {
        controls.Reset();
        StartExercise();
        restDeadline = null;
        crossing = crossingClicked = false;
        ShowProgress(0);
    }

    void StartExercise()
    {
        exercise = new DwellTracker();
        exercise.SetMotionFilter(running.MotionFilter, running.CustomMotion);
    }
}
