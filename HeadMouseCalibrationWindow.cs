using System;
using System.Collections.Generic;
using System.Linq;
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
    const double LargeTargetDiameter = 88;
    const double SmallTargetDiameter = 66;
    const string CrosshairOutline = "M 10,2.5 V 5.5 M 10,14.5 V 17.5 M 2.5,10 H 5.5 M 14.5,10 H 17.5 M 14.5,10 A 4.5,4.5 0 1 1 5.5,10 A 4.5,4.5 0 1 1 14.5,10 M 10,8.6 A 1.4,1.4 0 1 1 9.99,8.6";
    const string CheckOutline = "M 3.2,8.4 L 6.6,11.8 L 13,4.8";
    const string AlertOutline = "M 8,3.8 V 9.4 M 8,12.2 V 12.6";
    const string ChevronRightOutline = "M 5.5,4 L 11,10 L 5.5,16";
    const string ShieldCheckOutline = "M 10,2 L 16,4.5 V 9.5 C 16,13.5 13.4,16.4 10,17.8 C 6.6,16.4 4,13.5 4,9.5 V 4.5 Z M 7.2,10 L 9.1,11.9 L 13,8";
    const string InfoOutline = "M 10,6 V 10.5 M 10,13.5 V 14 M 10,2.5 A 7.5,7.5 0 1 1 9.99,2.5";

    static readonly (int Column, double Diameter)[] RestSchedule =
    [
        (1, LargeTargetDiameter),
        (0, LargeTargetDiameter),
        (2, LargeTargetDiameter),
        (1, SmallTargetDiameter),
        (0, SmallTargetDiameter)
    ];

    static readonly Brush OkBg = SoftKeyPopupDesign.SuccessSurface;
    static readonly Brush OkBorder = SoftKeyPopupDesign.SuccessBorder;
    static readonly Brush OkFg = SoftKeyPopupDesign.SuccessText;
    static readonly Brush NeutralBg = SoftKeyKeyDesign.ModifierFace;
    static readonly Brush NeutralBorder = SoftKeyPopupDesign.CardBorder;
    static readonly Brush NeutralFg = SoftKeyPopupDesign.SecondaryText;
    static readonly Brush InsetSurface = SoftKeyPopupDesign.PracticeSurface;
    static readonly Brush SoftDivider = FrozenBrush(0xE6, 0xE3, 0xDC);
    static readonly Brush TrailSlateFill = FrozenBrush(0xCC, 0xDE, 0xED);
    static readonly Brush TrailAmberFill = FrozenBrush(0xF5, 0xDE, 0xC0);
    static readonly Brush TrailOkFill = FrozenBrush(0xD4, 0xE9, 0xDC);
    static readonly Brush TrailWarnFill = FrozenBrush(0xF5, 0xD2, 0xC9);
    static readonly Brush GoalIdleBg = FrozenBrush(0xEE, 0xF4, 0xF0);

    enum Phase { Rest, Pass, Results }
    enum AttemptState { Pending, Active, Success, Issue }
    readonly record struct Scores(int Intentional, int Accidental, double? AverageSwayPx = null);

    readonly AutoclickTimingSettings current;
    readonly Action<AutoclickTimingSettings> useValues;
    DwellTracker exercise = new();
    readonly DwellTracker controls = new();

    readonly Grid stepperGrid = new() { Margin = new Thickness(0, 0, 0, 12) };
    readonly TextBlock heading = Text("", 16.5, true);
    readonly TextBlock instruction = Text("", 12.5);
    readonly TextBlock attempts = Text("", 12, true);
    readonly TextBlock feedback = Text("", 12, true);
    readonly Border feedbackPill = new()
    {
        CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1),
        Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 10, 0, 0),
        Visibility = Visibility.Collapsed
    };

    readonly Border valuesChip = new()
    {
        Background = NeutralBg, BorderBrush = NeutralBorder, BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(9), Padding = new Thickness(9, 4, 9, 4),
        HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center
    };
    readonly TextBlock values = Text("", 11.5, true);

    readonly Grid arena = new();
    readonly Grid restArena = new() { Height = 144 };
    readonly Border[] restGhosts = new Border[3];
    readonly Path[] restGhostChecks = new Path[3];
    readonly Grid target = new() { Width = LargeTargetDiameter, Height = LargeTargetDiameter, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    readonly Ellipse targetOuterCircle = new() { Fill = SoftKeyPopupDesign.ActionSurface, Stroke = SoftKeyPopupDesign.ControlOutline, StrokeThickness = 2 };
    readonly Ellipse targetGuideCircle = new() { Stroke = SoftKeyPopupDesign.ActionBorder, StrokeThickness = 1, Opacity = 0.55, IsHitTestVisible = false };
    readonly Path ring = new()
    {
        Stroke = SoftKeyPopupDesign.Accent, StrokeThickness = 4,
        StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
    };
    readonly Viewbox targetCrosshair = Glyph(CrosshairOutline, 24, SoftKeyPopupDesign.ActionText, 1.7);
    readonly Viewbox targetCheck = Glyph(CheckOutline, 26, OkFg, 2.2, viewSize: 16);

    readonly Border laneFrame = new()
    {
        Background = InsetSurface, BorderBrush = NeutralBorder, BorderThickness = new Thickness(1.5),
        CornerRadius = new CornerRadius(12), Height = 86, ClipToBounds = true, VerticalAlignment = VerticalAlignment.Center
    };
    readonly Grid lane = new();
    readonly Border trailFill = new() { Width = 0, CornerRadius = new CornerRadius(10.5), HorizontalAlignment = HorizontalAlignment.Left, Background = TrailSlateFill, IsHitTestVisible = false };
    readonly Border startZone = new() { CornerRadius = new CornerRadius(9), Margin = new Thickness(5), Background = SoftKeyPopupDesign.ActionSurface, BorderBrush = SoftKeyPopupDesign.ActionBorder, BorderThickness = new Thickness(1), IsHitTestVisible = false };
    readonly Border goalZone = new() { CornerRadius = new CornerRadius(9), Margin = new Thickness(5), Background = GoalIdleBg, BorderBrush = OkBorder, BorderThickness = new Thickness(1), IsHitTestVisible = false };
    readonly TextBlock startLabel = Text("Start", 13, true);
    readonly TextBlock goalLabel = Text("Mål", 13, true);
    readonly TextBlock corridorLabel = Text("Passera", 11, true);
    readonly StackPanel chevronStrip = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    readonly Path[] passChevrons = new Path[3];
    readonly TranslateTransform[] chevronOffsets = new TranslateTransform[3];
    readonly Canvas clickMarkerCanvas = new() { IsHitTestVisible = false };
    readonly Border clickMarker = new()
    {
        Width = 20, Height = 20, CornerRadius = new CornerRadius(10),
        Background = SoftKeyPopupDesign.ErrorSurface, BorderBrush = SoftKeyPopupDesign.ErrorText, BorderThickness = new Thickness(1.5),
        Visibility = Visibility.Collapsed, Child = Glyph(AlertOutline, 11, SoftKeyPopupDesign.ErrorText, 2.0, viewSize: 16)
    };

    readonly StackPanel attemptDotsPanel = new()
    {
        Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center,
        Margin = new Thickness(0, 12, 0, 6)
    };
    readonly AttemptState[] attemptStates = new AttemptState[Attempts];
    readonly bool[] visitedColumns = new bool[3];
    readonly List<double> restSways = new();

    readonly StackPanel comparison = new();
    readonly Button restart = SoftKeyButtonDesign.Action("Gör om");
    readonly Button cancel = SoftKeyButtonDesign.Action("Avbryt");
    readonly Button next = SoftKeyButtonDesign.Action("Nästa", true);
    readonly Border practice;

    readonly DispatcherTimer passAnimTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(33) };
    readonly DispatcherTimer flashResetTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(950) };

    AutoclickTimingSettings running;
    Scores baseline, scores;
    Phase phase;
    int completed;
    double targetRadius = LargeTargetDiameter / 2 - 4;
    double animPhase;
    bool comparing, recommended, waitToLeave, crossing, crossingClicked, passFlashing;
    double? restDeadline, restAnchorX, restAnchorY, accidentalClickX;
    double currentAttemptMaxSway;
    double shownProgress = -1;

    public HeadMouseCalibrationWindow(AutoclickTimingSettings current, Action<AutoclickTimingSettings> useValues)
    {
        this.current = current;
        this.useValues = useValues;
        Title = "Kalibrera HeadMouse";
        ShowInTaskbar = false;
        ShowActivated = false;
        SourceInitialized += (_, _) => Native.NoActivate(new WindowInteropHelper(this).Handle);

        BuildRestArena();
        BuildPassArena();

        var arenaInset = new Border
        {
            Background = InsetSurface, BorderBrush = SoftDivider, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10), Padding = new Thickness(10),
            Child = arena
        };
        arena.Children.Add(restArena);
        arena.Children.Add(laneFrame);

        heading.Margin = new Thickness(0, 0, 0, 4);
        instruction.Margin = new Thickness(0, 0, 0, 10);
        attempts.HorizontalAlignment = HorizontalAlignment.Center;
        feedback.HorizontalAlignment = HorizontalAlignment.Center;
        feedback.TextAlignment = TextAlignment.Center;
        feedbackPill.Child = feedback;
        AutomationProperties.SetLiveSetting(attempts, AutomationLiveSetting.Polite);
        AutomationProperties.SetLiveSetting(feedback, AutomationLiveSetting.Polite);

        practice = SoftKeySettingsDesign.Card(new StackPanel
        {
            Children = { arenaInset, attemptDotsPanel, attempts, feedbackPill }
        });
        practice.Padding = new Thickness(13, 12, 13, 12);

        var body = new StackPanel { Children = { stepperGrid, heading, instruction, practice, comparison } };
        var scroll = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

        restart.Width = double.NaN;
        restart.MinWidth = 72;
        restart.Padding = new Thickness(10, 4, 10, 4);
        restart.Height = cancel.Height = next.Height = 40;
        cancel.Width = 78;
        next.Width = double.NaN;
        next.MinWidth = 94;
        next.Padding = new Thickness(12, 4, 12, 4);
        restart.Focusable = cancel.Focusable = next.Focusable = false;
        cancel.IsCancel = next.IsDefault = true;
        cancel.Click += (_, _) => Close();
        next.Click += (_, _) => Advance();
        restart.Click += (_, _) => Restart();

        values.Foreground = NeutralFg;
        valuesChip.Child = values;
        var footer = new DockPanel();
        var actions = SoftKeyButtonDesign.Row(restart, cancel, next);
        DockPanel.SetDock(actions, Dock.Right);
        footer.Children.Add(actions);
        footer.Children.Add(valuesChip);

        var sections = SoftKeyPopupDesign.Sections(SoftKeySettingsDesign.Width, scroll, footer);
        var titleGlyph = Glyph(CrosshairOutline, 16, SoftKeyPopupDesign.Accent, 1.65);
        Content = SoftKeyPopupDesign.Frame(Title, sections, Close, DragMove, titleGlyph);
        SoftKeyPopupDesign.ConfigureWindow(this, available =>
        {
            sections.Width = Math.Clamp(available.Width - 20, 300, SoftKeySettingsDesign.Width);
            scroll.MaxHeight = Math.Max(110, available.Height - 140);
        });
        SoftKeyPopupDesign.KeepResizeInWorkArea(this);

        passAnimTimer.Tick += (_, _) => TickPassAnimation();
        flashResetTimer.Tick += (_, _) =>
        {
            flashResetTimer.Stop();
            passFlashing = false;
            ResetPassVisual();
        };

        IsVisibleChanged += (_, _) =>
        {
            if (!IsVisible) { passAnimTimer.Stop(); ResetPointer(); }
            else UpdatePassAnimationTimer();
        };
        Closed += (_, _) => { passAnimTimer.Stop(); flashResetTimer.Stop(); };

        controls.SetMotionFilter(current.MotionFilter, current.CustomMotion);
        Begin(current);
    }

    void BuildRestArena()
    {
        for (int col = 0; col < 3; col++)
            restArena.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        for (int col = 0; col < 3; col++)
        {
            var ghostCheck = new Path
            {
                Data = Geometry.Parse(CheckOutline), Stroke = NeutralFg, StrokeThickness = 1.6,
                Width = 16, Height = 16, Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
                Opacity = 0.55, Visibility = Visibility.Collapsed
            };
            restGhostChecks[col] = ghostCheck;

            var dashRing = new Ellipse
            {
                Width = 76, Height = 76, Stroke = NeutralBorder, StrokeThickness = 1.5,
                StrokeDashArray = new DoubleCollection { 4, 4 }, Opacity = 0.7
            };
            var ghostBox = new Grid { Width = 76, Height = 76, Children = { dashRing, ghostCheck } };
            var ghost = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false, Child = ghostBox
            };
            restGhosts[col] = ghost;
            Grid.SetColumn(ghost, col);
            restArena.Children.Add(ghost);
        }

        targetCheck.Visibility = Visibility.Collapsed;
        target.Children.Add(targetOuterCircle);
        target.Children.Add(targetGuideCircle);
        target.Children.Add(ring);
        target.Children.Add(targetCrosshair);
        target.Children.Add(targetCheck);
        restArena.Children.Add(target);
    }

    void BuildPassArena()
    {
        for (int i = 0; i < 3; i++)
            lane.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        startLabel.Foreground = SoftKeyPopupDesign.ActionText;
        startLabel.HorizontalAlignment = HorizontalAlignment.Center;
        startLabel.VerticalAlignment = VerticalAlignment.Center;
        startZone.Child = startLabel;

        goalLabel.Foreground = OkFg;
        goalLabel.HorizontalAlignment = HorizontalAlignment.Center;
        goalLabel.VerticalAlignment = VerticalAlignment.Center;
        goalZone.Child = goalLabel;

        for (int i = 0; i < 3; i++)
        {
            var offset = new TranslateTransform();
            chevronOffsets[i] = offset;
            var chevron = new Path
            {
                Data = Geometry.Parse(ChevronRightOutline),
                Stroke = SoftKeyPopupDesign.Accent, StrokeThickness = 2.0,
                Width = 14, Height = 16, Stretch = Stretch.Uniform,
                Margin = new Thickness(1.5, 0, 1.5, 0),
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
                RenderTransform = offset, Opacity = 0.65
            };
            passChevrons[i] = chevron;
            chevronStrip.Children.Add(chevron);
        }

        corridorLabel.Foreground = SoftKeyPopupDesign.SecondaryText;
        corridorLabel.HorizontalAlignment = HorizontalAlignment.Center;
        corridorLabel.Margin = new Thickness(0, 4, 0, 0);

        var corridorCenter = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false, Children = { chevronStrip, corridorLabel }
        };
        Grid.SetColumn(corridorCenter, 1);

        lane.Children.Add(trailFill);
        Grid.SetColumnSpan(trailFill, 3);
        lane.Children.Add(startZone);
        lane.Children.Add(corridorCenter);
        lane.Children.Add(goalZone);

        clickMarkerCanvas.Children.Add(clickMarker);
        lane.Children.Add(clickMarkerCanvas);
        Grid.SetColumnSpan(clickMarkerCanvas, 3);

        laneFrame.Child = lane;
        lane.SizeChanged += (_, e) =>
            lane.Clip = new RectangleGeometry(new Rect(e.NewSize), 10.5, 10.5);
    }

    void Begin(AutoclickTimingSettings timing)
    {
        running = timing;
        scores = default;
        restSways.Clear();
        SetPhase(Phase.Rest);
    }

    void Restart()
    {
        if (phase == Phase.Results)
        {
            comparing = false;
            Begin(current);
        }
        else if (phase == Phase.Rest)
        {
            scores = scores with { Intentional = 0, AverageSwayPx = null };
            restSways.Clear();
            SetPhase(Phase.Rest);
        }
        else
        {
            scores = scores with { Accidental = 0 };
            SetPhase(Phase.Pass);
        }
    }

    void SetPhase(Phase nextPhase)
    {
        phase = nextPhase;
        completed = 0;
        Array.Clear(attemptStates);
        Array.Clear(visitedColumns);
        if (phase == Phase.Rest) restSways.Clear();
        if (phase != Phase.Results) attemptStates[0] = AttemptState.Active;
        ResetPointer();
        waitToLeave = false;
        passFlashing = false;
        flashResetTimer.Stop();

        RenderStepper();
        UpdatePassAnimationTimer();

        valuesChip.Visibility = phase == Phase.Results ? Visibility.Collapsed : Visibility.Visible;
        if (phase != Phase.Results)
            values.Text = $"{running.DwellMs} ms  ·  {running.JitterPx} px  ·  {(running.MotionFilter == DwellMotionFilter.Off ? "Filter av" : "Filter på")}";

        restArena.Visibility = phase == Phase.Rest ? Visibility.Visible : Visibility.Collapsed;
        laneFrame.Visibility = phase == Phase.Pass ? Visibility.Visible : Visibility.Collapsed;
        practice.Visibility = phase == Phase.Results ? Visibility.Collapsed : Visibility.Visible;
        comparison.Visibility = phase == Phase.Results ? Visibility.Visible : Visibility.Collapsed;
        instruction.Visibility = phase == Phase.Results ? Visibility.Collapsed : Visibility.Visible;
        SetFeedback("", null);

        if (phase == Phase.Results)
        {
            double? avgSway = restSways.Count > 0 ? Math.Round(restSways.Average()) : null;
            scores = scores with { AverageSwayPx = avgSway };
            ShowResults();
            return;
        }

        PositionRestTarget();
        ConfigurePassDirection();
        ResetPassVisual();

        heading.Text = phase == Phase.Rest ? "Vila på målet" : "För pekaren genom banan";
        instruction.Text = phase == Phase.Rest
            ? "För pekaren till cirkeln och håll stilla tills provklicket registreras."
            : "Börja i Start och för pekaren till Mål i din vanliga hastighet.";
        if (comparing) instruction.Text += " Du testar nu de nya värdena.";

        next.Content = "Nästa";
        next.IsEnabled = false;
        next.Opacity = 0.52;
        restart.Content = "Gör om";
        restart.Visibility = Visibility.Visible;
        cancel.Content = "Avbryt";
        cancel.Visibility = Visibility.Visible;
        ShowAttempts();
    }

    void RenderStepper()
    {
        stepperGrid.Children.Clear();
        stepperGrid.ColumnDefinitions.Clear();
        var steps = new (int Number, string Label, bool Done, bool Active)[]
        {
            (1, "Vila", phase != Phase.Rest, phase == Phase.Rest),
            (2, "Passera", phase == Phase.Results, phase == Phase.Pass),
            (3, "Resultat", false, phase == Phase.Results)
        };

        for (int i = 0; i < steps.Length; i++)
        {
            if (i > 0)
            {
                stepperGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                var connector = new Border
                {
                    Height = 1.5, VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(4, 13, 4, 0),
                    Background = steps[i - 1].Done ? OkBorder : NeutralBorder,
                    IsHitTestVisible = false
                };
                Grid.SetColumn(connector, stepperGrid.ColumnDefinitions.Count - 1);
                stepperGrid.Children.Add(connector);
            }

            stepperGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var (num, label, done, active) = steps[i];
            var circle = new Border
            {
                Width = 26, Height = 26, CornerRadius = new CornerRadius(13),
                BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Center,
                Background = done ? OkBg : active ? SoftKeyPopupDesign.Accent : NeutralBg,
                BorderBrush = done ? OkBorder : active ? SoftKeyPopupDesign.Accent : NeutralBorder,
                Child = done
                    ? Glyph(CheckOutline, 13, OkFg, 2.0, viewSize: 16)
                    : new TextBlock
                    {
                        Text = num.ToString(), FontSize = 12, FontWeight = FontWeights.SemiBold,
                        Foreground = active ? SoftKeyPopupDesign.OnAccentText : NeutralFg,
                        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                    }
            };
            var caption = new TextBlock
            {
                Text = label, FontSize = 11.5,
                FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = active ? SoftKeyPopupDesign.PrimaryText : done ? OkFg : SoftKeyPopupDesign.SecondaryText,
                HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0)
            };
            var stack = new StackPanel { Children = { circle, caption }, IsHitTestVisible = false };
            Grid.SetColumn(stack, stepperGrid.ColumnDefinitions.Count - 1);
            stepperGrid.Children.Add(stack);
        }
    }

    void PositionRestTarget()
    {
        int index = Math.Min(completed, Attempts - 1);
        var (col, diameter) = RestSchedule[index];
        target.Width = target.Height = diameter;
        targetOuterCircle.Width = targetOuterCircle.Height = diameter - 8;
        targetGuideCircle.Width = targetGuideCircle.Height = diameter - 26;
        targetRadius = diameter / 2 - 4;
        Grid.SetColumn(target, col);

        for (int c = 0; c < 3; c++)
        {
            restGhosts[c].Visibility = c == col ? Visibility.Collapsed : Visibility.Visible;
            restGhostChecks[c].Visibility = c != col && visitedColumns[c] ? Visibility.Visible : Visibility.Collapsed;
        }
        SetTargetVisual(clicked: false);
        ShowProgress(0);
    }

    void SetTargetVisual(bool clicked)
    {
        targetOuterCircle.Fill = clicked ? OkBg : SoftKeyPopupDesign.ActionSurface;
        targetOuterCircle.Stroke = clicked ? OkBorder : SoftKeyPopupDesign.ControlOutline;
        targetCrosshair.Visibility = clicked ? Visibility.Collapsed : Visibility.Visible;
        targetCheck.Visibility = clicked ? Visibility.Visible : Visibility.Collapsed;
        ring.Stroke = clicked ? OkFg : SoftKeyPopupDesign.Accent;
    }

    void ConfigurePassDirection()
    {
        bool reverse = (completed % 2) == 1 && completed < Attempts;
        Grid.SetColumn(startZone, reverse ? 2 : 0);
        Grid.SetColumn(goalZone, reverse ? 0 : 2);
        chevronStrip.LayoutTransform = reverse ? new ScaleTransform(-1, 1) : Transform.Identity;
        trailFill.HorizontalAlignment = reverse ? HorizontalAlignment.Right : HorizontalAlignment.Left;
    }

    void UpdatePassAnimationTimer()
    {
        if (phase == Phase.Pass && IsVisible && SystemParameters.ClientAreaAnimation)
            passAnimTimer.Start();
        else
            passAnimTimer.Stop();
    }

    void TickPassAnimation()
    {
        animPhase = (animPhase + 0.14) % Math.Tau;
        for (int i = 0; i < 3; i++)
        {
            double wave = Math.Sin(animPhase - i * 1.15);
            passChevrons[i].Opacity = 0.35 + 0.65 * (0.5 + 0.5 * wave);
            chevronOffsets[i].X = 2.8 * wave;
        }
    }

    void UpdatePassLiveVisual(double travelFraction, bool armed, double dwellProgress)
    {
        if (passFlashing) return;
        startZone.Background = armed ? SoftKeyPopupDesign.ActionSurface : NeutralBg;
        startZone.BorderBrush = armed ? SoftKeyPopupDesign.Accent : SoftKeyPopupDesign.ActionBorder;
        startLabel.Foreground = armed ? SoftKeyPopupDesign.ActionText : NeutralFg;

        if (armed && lane.ActualWidth > 0)
        {
            trailFill.Width = Math.Clamp(travelFraction, 0, 1) * lane.ActualWidth;
            bool warning = crossingClicked || dwellProgress > 0.35;
            trailFill.Background = crossingClicked ? TrailWarnFill : warning ? TrailAmberFill : TrailSlateFill;
            corridorLabel.Text = crossingClicked ? "Oavsiktligt klick" : warning ? "Rör pekaren vidare" : "Passerar…";
            corridorLabel.Foreground = warning ? SoftKeyPopupDesign.ErrorText : SoftKeyPopupDesign.ActionText;
        }
        else
        {
            trailFill.Width = 0;
            trailFill.Background = TrailSlateFill;
            corridorLabel.Text = "Passera";
            corridorLabel.Foreground = SoftKeyPopupDesign.SecondaryText;
        }
        goalZone.Background = GoalIdleBg;
        goalZone.BorderBrush = OkBorder;
        goalLabel.Text = "Mål";
        goalLabel.Foreground = OkFg;
        clickMarker.Visibility = Visibility.Collapsed;
    }

    void TriggerPassFeedbackFlash(bool accidental, double? clickX)
    {
        passFlashing = true;
        flashResetTimer.Stop();
        flashResetTimer.Start();
        if (lane.ActualWidth > 0) trailFill.Width = lane.ActualWidth;
        trailFill.Background = accidental ? TrailWarnFill : TrailOkFill;
        corridorLabel.Text = accidental ? "! Oavsiktligt klick" : "✓ Passage klar";
        corridorLabel.Foreground = accidental ? SoftKeyPopupDesign.ErrorText : OkFg;
        if (accidental && clickX is { } x)
        {
            Canvas.SetLeft(clickMarker, Math.Clamp(x - 10, 4, Math.Max(4, lane.ActualWidth - 24)));
            Canvas.SetTop(clickMarker, Math.Max(4, (lane.ActualHeight - 20) / 2));
            clickMarker.Visibility = Visibility.Visible;
        }
        else clickMarker.Visibility = Visibility.Collapsed;
    }

    void ResetPassVisual()
    {
        passFlashing = false;
        UpdatePassLiveVisual(0, false, 0);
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
        instruction.Text = "";
        instruction.Visibility = Visibility.Collapsed;

        string verdictTitle, verdictDetail, verdictIcon;
        Brush verdictBg, verdictFg;
        if (recommended)
        {
            verdictTitle = "Förbättring uppmätt";
            verdictDetail = "De provade värdena gav bättre resultat. Välj Använd värdena och spara med Verkställ i Autoklick.";
            verdictIcon = ShieldCheckOutline;
            verdictBg = OkBg;
            verdictFg = OkFg;
        }
        else if (comparing)
        {
            verdictTitle = "Behåll nuvarande värden";
            verdictDetail = "De provade värdena gav ingen tydlig förbättring jämfört med dina nuvarande inställningar.";
            verdictIcon = InfoOutline;
            verdictBg = SoftKeyPopupDesign.ActionSurface;
            verdictFg = SoftKeyPopupDesign.Accent;
        }
        else if (candidate is { } suggestion)
        {
            verdictTitle = "Förslag klart att prova";
            verdictDetail = ExplainCandidate(current, suggestion, scores);
            verdictIcon = InfoOutline;
            verdictBg = SoftKeyPopupDesign.ActionSurface;
            verdictFg = SoftKeyPopupDesign.Accent;
        }
        else
        {
            verdictTitle = "Bra balans i inställningarna";
            verdictDetail = "Dina nuvarande värden gav full utdelning utan oavsiktliga klick.";
            verdictIcon = ShieldCheckOutline;
            verdictBg = OkBg;
            verdictFg = OkFg;
        }

        var verdictTile = new Border
        {
            Width = 38, Height = 38, CornerRadius = new CornerRadius(8),
            Background = verdictBg, Margin = new Thickness(0, 0, 12, 0),
            VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false,
            Child = Glyph(verdictIcon, 18, verdictFg, 1.65)
        };
        DockPanel.SetDock(verdictTile, Dock.Left);
        var verdictText = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                Text(verdictTitle, 13.5, true),
                new TextBlock
                {
                    Text = verdictDetail, FontSize = 12, Foreground = SoftKeyPopupDesign.SecondaryText,
                    TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2.5, 0, 0), IsHitTestVisible = false
                }
            }
        };
        var verdictCard = SoftKeySettingsDesign.Card(new DockPanel { Children = { verdictTile, verdictText } });
        verdictCard.Margin = new Thickness(0, 0, 0, 10);
        verdictCard.Padding = new Thickness(13, 11, 13, 11);

        var table = new Grid();
        table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.6, GridUnitType.Star) });
        table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var first = comparing ? baseline : scores;
        var displayed = comparing ? running : candidate;
        string secondHeader = comparing ? "Provade" : candidate.HasValue ? "Förslag" : "";

        AddRow("", Text("Nuvarande", 12, true), Text(secondHeader, 12, true), isHeader: true);
        AddDivider();
        AddRow("Tid före klick",
            Text($"{current.DwellMs} ms", 12, true),
            displayed is { } d ? ValueWithDelta($"{d.DwellMs} ms", d.DwellMs - current.DwellMs, "ms") : Text("—", 12));
        AddDivider();
        AddRow("Rörelsetolerans",
            Text($"{current.JitterPx} px", 12, true),
            displayed is { } j ? ValueWithDelta($"{j.JitterPx} px", j.JitterPx - current.JitterPx, "px") : Text("—", 12));
        AddDivider();
        AddRow("Avsiktliga klick",
            ScorePill($"{first.Intentional} av {Attempts}", first.Intentional == Attempts, false),
            comparing ? ScorePill($"{scores.Intentional} av {Attempts}", scores.Intentional == Attempts, false) : Text("", 12));
        AddDivider();
        AddRow("Oavsiktliga klick",
            ScorePill($"{first.Accidental} av {Attempts}", first.Accidental == 0, first.Accidental > 0),
            comparing ? ScorePill($"{scores.Accidental} av {Attempts}", scores.Accidental == 0, scores.Accidental > 0) : Text("", 12));

        if (first.AverageSwayPx.HasValue || (comparing && scores.AverageSwayPx.HasValue))
        {
            AddDivider();
            AddRow("Rörelse vid vila",
                Text(first.AverageSwayPx is { } s1 ? $"{s1:0} px" : "—", 12, true),
                comparing && scores.AverageSwayPx is { } s2 ? Text($"{s2:0} px", 12, true) : Text("", 12));
        }

        comparison.Children.Clear();
        comparison.Children.Add(verdictCard);
        var tableCard = SoftKeySettingsDesign.Card(table);
        tableCard.Padding = new Thickness(14, 11, 14, 11);
        comparison.Children.Add(tableCard);

        next.Content = candidate.HasValue ? "Prova förslaget" : recommended ? "Använd värdena" : "OK";
        next.IsEnabled = true;
        next.Opacity = 1;
        restart.Visibility = Visibility.Visible;
        cancel.Visibility = next.Content is "OK" ? Visibility.Collapsed : Visibility.Visible;

        void AddRow(string label, UIElement firstCell, UIElement secondCell, bool isHeader = false)
        {
            int row = table.RowDefinitions.Count;
            table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var left = Text(label, 12, !isHeader);
            left.VerticalAlignment = VerticalAlignment.Center;
            left.Margin = new Thickness(0, isHeader ? 0 : 7, 6, isHeader ? 4 : 7);
            Grid.SetRow(left, row);
            table.Children.Add(left);

            Place(firstCell, 1);
            Place(secondCell, 2);

            void Place(UIElement cell, int col)
            {
                if (cell is FrameworkElement fe)
                {
                    fe.HorizontalAlignment = HorizontalAlignment.Center;
                    fe.VerticalAlignment = VerticalAlignment.Center;
                    fe.Margin = new Thickness(4, isHeader ? 0 : 7, 4, isHeader ? 4 : 7);
                }
                Grid.SetRow(cell, row);
                Grid.SetColumn(cell, col);
                table.Children.Add(cell);
            }
        }

        void AddDivider()
        {
            int row = table.RowDefinitions.Count;
            table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var line = new Border { Height = 1, Background = SoftDivider, IsHitTestVisible = false };
            Grid.SetRow(line, row);
            Grid.SetColumnSpan(line, 3);
            table.Children.Add(line);
        }
    }

    static string ExplainCandidate(AutoclickTimingSettings baseline, AutoclickTimingSettings suggestion, Scores result)
    {
        if (result.Accidental > 0)
        {
            if (suggestion.DwellMs > baseline.DwellMs)
                return $"{result.Accidental} oavsiktliga klick registrerades i banan – prova längre väntetid ({suggestion.DwellMs} ms).";
            return $"{result.Accidental} oavsiktliga klick registrerades – prova snävare rörelsetolerans ({suggestion.JitterPx} px).";
        }
        int missed = Attempts - result.Intentional;
        if (suggestion.JitterPx > baseline.JitterPx)
            return $"{missed} klick uteblev vid vila – prova lite större rörelsetolerans ({suggestion.JitterPx} px).";
        return $"{missed} klick uteblev vid vila – prova något kortare väntetid ({suggestion.DwellMs} ms).";
    }

    static StackPanel ValueWithDelta(string value, int delta, string unit)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        panel.Children.Add(Text(value, 12, true));
        if (delta != 0)
        {
            string sign = delta > 0 ? "+" : "−";
            panel.Children.Add(new Border
            {
                Background = SoftKeyPopupDesign.ActionSurface, CornerRadius = new CornerRadius(6),
                Padding = new Thickness(5, 1, 5, 1), Margin = new Thickness(5, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = $"{sign}{Math.Abs(delta)}", FontSize = 10, FontWeight = FontWeights.SemiBold,
                    Foreground = SoftKeyPopupDesign.ActionText
                }
            });
        }
        return panel;
    }

    static Border ScorePill(string text, bool good, bool warning)
    {
        (Brush bg, Brush border, Brush fg) = warning
            ? (SoftKeyPopupDesign.ErrorSurface, SoftKeyPopupDesign.ErrorBorder, SoftKeyPopupDesign.ErrorText)
            : good ? (OkBg, OkBorder, OkFg)
            : (NeutralBg, NeutralBorder, NeutralFg);
        return new Border
        {
            Background = bg, BorderBrush = border, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9), Padding = new Thickness(9, 2.5, 9, 2.5),
            Child = new TextBlock
            {
                Text = text, FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = fg
            }
        };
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
        double centerCoord = target.Width / 2;
        var offset = local - new Point(centerCoord, centerCoord);
        bool inside = offset.Length <= targetRadius;
        if (waitToLeave)
        {
            if (!inside)
            {
                waitToLeave = false;
                if (completed < Attempts)
                {
                    SetFeedback("", null);
                    PositionRestTarget();
                }
                else { SetTargetVisual(clicked: true); ShowProgress(1); SetFeedback("Alla 5 försök klara · Välj Nästa", success: true); }
            }
            return;
        }
        if (inside)
        {
            restDeadline ??= now + Math.Max(2400, running.DwellMs * 2.5);
            if (restAnchorX == null)
            {
                restAnchorX = point.X;
                restAnchorY = point.Y;
                currentAttemptMaxSway = 0;
            }
            else
            {
                double dx = point.X - restAnchorX.Value, dy = point.Y - restAnchorY.Value;
                currentAttemptMaxSway = Math.Max(currentAttemptMaxSway, Math.Sqrt(dx * dx + dy * dy));
            }
            if (ObserveExercise(point, now))
            {
                restSways.Add(currentAttemptMaxSway);
                restAnchorX = restAnchorY = null;
                scores = scores with { Intentional = scores.Intentional + 1 };
                int col = RestSchedule[Math.Min(completed, Attempts - 1)].Column;
                visitedColumns[col] = true;
                bool lastAttempt = completed + 1 == Attempts;
                FinishAttempt(lastAttempt ? "Alla 5 försök klara · Välj Nästa" : "Klick registrerat · För pekaren utanför cirkeln", success: true);
                waitToLeave = true;
                SetTargetVisual(clicked: true);
                ShowProgress(1);
                return;
            }
            ShowProgress(exercise.Progress(now, running.DwellMs));
        }
        else
        {
            restAnchorX = restAnchorY = null;
            exercise.Reset();
            ShowProgress(0);
        }
        if (now >= restDeadline)
        {
            restAnchorX = restAnchorY = null;
            int col = RestSchedule[Math.Min(completed, Attempts - 1)].Column;
            visitedColumns[col] = true;
            bool lastAttempt = completed + 1 == Attempts;
            FinishAttempt(lastAttempt ? "Klicket uteblev · Välj Nästa för att fortsätta" : "Klicket uteblev", success: false);
            waitToLeave = inside;
            if (!inside && completed < Attempts) PositionRestTarget();
        }
    }

    void ObservePass(Native.POINT point, double now, bool inWindow)
    {
        var local = inWindow ? lane.PointFromScreen(new Point(point.X, point.Y)) : new Point(-1, -1);
        double w = lane.ActualWidth;
        if (w <= 0 || !new Rect(lane.RenderSize).Contains(local))
        {
            crossing = crossingClicked = false;
            accidentalClickX = null;
            exercise.Reset();
            UpdatePassLiveVisual(0, false, 0);
            return;
        }
        bool reverse = (completed % 2) == 1;
        bool inStart = reverse ? local.X >= w * 2 / 3 : local.X <= w / 3;
        bool inGoal = reverse ? local.X <= w / 3 : local.X >= w * 2 / 3;
        if (!crossing && inStart)
        {
            passFlashing = false;
            flashResetTimer.Stop();
            SetFeedback("", null);
            crossing = true;
            crossingClicked = false;
            accidentalClickX = null;
            exercise.Reset();
        }
        if (!crossing)
        {
            UpdatePassLiveVisual(0, false, 0);
            return;
        }
        if (!crossingClicked && ObserveExercise(point, now))
        {
            crossingClicked = true;
            accidentalClickX = local.X;
        }
        double travelFraction = reverse ? Math.Clamp((w - local.X) / w, 0, 1) : Math.Clamp(local.X / w, 0, 1);
        double dwellProgress = crossingClicked ? 1.0 : exercise.Progress(now, running.DwellMs);
        UpdatePassLiveVisual(travelFraction, true, dwellProgress);
        if (inGoal)
        {
            if (crossingClicked) scores = scores with { Accidental = scores.Accidental + 1 };
            TriggerPassFeedbackFlash(crossingClicked, accidentalClickX);
            bool lastAttempt = completed + 1 == Attempts;
            FinishAttempt(lastAttempt
                ? (crossingClicked ? "Oavsiktligt klick · Välj Nästa för att se resultat" : "Alla 5 passager klara · Välj Nästa")
                : (crossingClicked ? "Oavsiktligt klick registrerat" : "Passage utan klick"), success: !crossingClicked);
            crossing = false;
            accidentalClickX = null;
            if (completed < Attempts) ConfigurePassDirection();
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

    void FinishAttempt(string result, bool success)
    {
        if (completed < Attempts)
            attemptStates[completed] = success ? AttemptState.Success : AttemptState.Issue;
        completed++;
        if (completed < Attempts)
            attemptStates[completed] = AttemptState.Active;
        restDeadline = null;
        StartExercise();
        SetFeedback(result, success);
        next.IsEnabled = completed == Attempts;
        if (next.IsEnabled) next.Opacity = 1;
        ShowAttempts();
    }

    void SetFeedback(string text, bool? success)
    {
        feedback.Text = string.IsNullOrEmpty(text) ? " " : text;
        if (string.IsNullOrEmpty(text))
        {
            feedbackPill.Visibility = Visibility.Hidden;
            return;
        }
        feedbackPill.Visibility = Visibility.Visible;
        if (success == true)
        {
            feedbackPill.Background = OkBg;
            feedbackPill.BorderBrush = OkBorder;
            feedback.Foreground = OkFg;
        }
        else if (success == false)
        {
            feedbackPill.Background = SoftKeyPopupDesign.ErrorSurface;
            feedbackPill.BorderBrush = SoftKeyPopupDesign.ErrorBorder;
            feedback.Foreground = SoftKeyPopupDesign.ErrorText;
        }
        else
        {
            feedbackPill.Background = NeutralBg;
            feedbackPill.BorderBrush = NeutralBorder;
            feedback.Foreground = NeutralFg;
        }
    }

    void ShowAttempts()
    {
        attempts.Text = completed == Attempts ? $"{Attempts} av {Attempts} klara"
            : $"Försök {completed + 1} av {Attempts}";
        attemptDotsPanel.Children.Clear();
        for (int i = 0; i < Attempts; i++)
        {
            var state = attemptStates[i];
            var dot = new Border
            {
                Width = 18, Height = 18, CornerRadius = new CornerRadius(9),
                Margin = new Thickness(i == 0 ? 0 : 7, 0, 0, 0),
                BorderThickness = new Thickness(state == AttemptState.Active ? 2 : 1),
                Background = state switch
                {
                    AttemptState.Success => OkBg,
                    AttemptState.Issue => SoftKeyPopupDesign.ErrorSurface,
                    AttemptState.Active => SoftKeyPopupDesign.ActionSurface,
                    _ => NeutralBg
                },
                BorderBrush = state switch
                {
                    AttemptState.Success => OkFg,
                    AttemptState.Issue => SoftKeyPopupDesign.ErrorText,
                    AttemptState.Active => SoftKeyPopupDesign.Accent,
                    _ => NeutralBorder
                },
                Child = state switch
                {
                    AttemptState.Success => Glyph(CheckOutline, 10, OkFg, 2.1, viewSize: 16),
                    AttemptState.Issue => Glyph(AlertOutline, 10, SoftKeyPopupDesign.ErrorText, 2.1, viewSize: 16),
                    _ => null
                }
            };
            attemptDotsPanel.Children.Add(dot);
        }
    }

    void ShowProgress(double progress)
    {
        if (shownProgress == progress) return;
        shownProgress = progress;
        double center = target.Width / 2;
        ring.Data = MouseSettingsWindow.DrawRing(new Point(center, center), targetRadius, progress);
    }

    internal void ResetPointer()
    {
        controls.Reset();
        StartExercise();
        restDeadline = restAnchorX = restAnchorY = accidentalClickX = null;
        crossing = crossingClicked = false;
        ShowProgress(0);
    }

    void StartExercise()
    {
        exercise = new DwellTracker();
        exercise.SetMotionFilter(running.MotionFilter, running.CustomMotion);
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

    static TextBlock Text(string text, double size, bool strong = false) => new()
    {
        Text = text, FontSize = size, FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal,
        Foreground = strong ? SoftKeyPopupDesign.PrimaryText : SoftKeyPopupDesign.SecondaryText,
        TextWrapping = TextWrapping.Wrap, IsHitTestVisible = false
    };

    static Brush FrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}
