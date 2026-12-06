using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Collections.Generic;
using System.Windows.Shapes;
using System.Linq;

// Skrivbordets inställningar för viloklick.
// Siffrorna kan skrivas med SoftKey utan att fönstret behöver ha fokus (se TryType).
class MouseSettingsWindow : Window
{
    const string PreviewPrompt = "Vila här";
    const string PreviewInvalid = "Justera värdena";
    const string SignInHelp = "Den här inställningen sparas också för Windows-inloggningen.";
    const string FilterIconOutline = "M 3,4.5 H 17 L 11.8,10.6 V 16.2 L 8.2,14.6 V 10.6 Z";
    const string CalibrationIconOutline = "M 10,2.5 V 5.5 M 10,14.5 V 17.5 M 2.5,10 H 5.5 M 14.5,10 H 17.5 M 14.5,10 A 4.5,4.5 0 1 1 5.5,10 A 4.5,4.5 0 1 1 14.5,10 M 10,8.6 A 1.4,1.4 0 1 1 9.99,8.6";
    static readonly ControlTemplate HelpTipTemplate = new(typeof(ToolTip))
    {
        VisualTree = new FrameworkElementFactory(typeof(ContentPresenter))
    };
    static readonly ControlTemplate TimingInputTemplate = (ControlTemplate)XamlReader.Parse("""
        <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                         xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="{x:Type TextBox}">
            <Border CornerRadius="6" Background="{TemplateBinding Background}"
                    BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="{TemplateBinding BorderThickness}">
                <ScrollViewer x:Name="PART_ContentHost" Focusable="False"/>
            </Border>
        </ControlTemplate>
        """);
    static readonly Point RingCenter = new(26, 26);
    const double RingRadius = 23;
    readonly Settings cfg;
    readonly Func<bool> save;
    readonly Func<AutoclickTimingSettings, Task> shareTiming;
    bool isSaving;
    readonly TextBox dwell = new(), jitter = new();
    readonly TextBox recentDistance = new(), recentPeriod = new(), directionalDistance = new(), directionalGap = new();
    readonly TextBlock motionError = ErrorMessage();
    readonly StackPanel advancedMotion = new() { Margin = new Thickness(0, 9, 0, 0) };
    readonly Border dwellSignInHelp, jitterSignInHelp, motionFilterSignInHelp;
    readonly TabControl tabs = SoftKeyTabDesign.Headers("Grundval", "Rörelsefilter");
    readonly SoftKeyCheckBox enableMotionFilter;
    readonly Button resetMotion = SoftKeyButtonDesign.Action("Återställ standardvärden");
    readonly TextBlock dwellError = ErrorMessage(), jitterError = ErrorMessage(), saveError = ErrorMessage();
    readonly Border preview = new()
    {
        Background = SoftKeyPopupDesign.DialogSurface, BorderBrush = SoftKeyPopupDesign.CardBorder,
        BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10),
        Padding = new Thickness(6, 3, 10, 3), MinHeight = 52, MinWidth = 136, VerticalAlignment = VerticalAlignment.Center
    };
    readonly TextBlock previewStatus = new()
    {
        FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.SecondaryText,
        TextWrapping = TextWrapping.Wrap
    };
    readonly Path previewArc = new()
    {
        Data = Geometry.Empty, Stroke = SoftKeyPopupDesign.Accent, StrokeThickness = 3.4,
        StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
    };
    readonly Viewbox previewPointer = DragKeyButton.CreateSymbol(DragKeySymbol.AutoClick);
    readonly Path previewCheck = new()
    {
        Data = Geometry.Parse("M 6,12 L 10,16 L 18,8"), Stroke = SoftKeyPopupDesign.Accent, StrokeThickness = 2.6,
        StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
        Width = 24, Height = 24, HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Hidden
    };
    DwellTracker previewTracker = new();
    int previewDelay, previewTolerance;
    bool pointerInPreview;
    double previewProgress;
    readonly HashSet<KeyDef> chordModifiers = new();
    public event Action KeyAvailabilityChanged;
    readonly SoftKeyCheckBox autoClick = SoftKeySettingsDesign.CheckOption("Aktivera autoklick",
        "Klicka när pekaren vilar den tid du har valt.", SoftKeySettingsDesign.Icon(DragKeyButton.CreateSymbol(DragKeySymbol.AutoClick)));
    readonly SoftKeyCheckBox repeat = SoftKeySettingsDesign.CheckOption("Upprepa klick",
        "Fortsätt klicka medan pekaren står stilla.",
        SoftKeySettingsDesign.Icon("M 3,9 A 7,7 0 0 1 15,5 L 17,7 M 17,3 V 7 H 13 M 17,11 A 7,7 0 0 1 5,15 L 3,13 M 3,17 V 13 H 7"));
    readonly Button apply = SoftKeyButtonDesign.Apply();
    readonly Button ok = SoftKeyButtonDesign.Action("OK", true);
    bool signInTimingPending;
    HeadMouseCalibrationWindow calibration;
    readonly Button calibrate = SoftKeyButtonDesign.Action("Kalibrera HeadMouse", contentAlignment: HorizontalAlignment.Stretch);
    readonly Button cancel = SoftKeyButtonDesign.Action("Avbryt");
    TextBox activeBox;   // rutan som SoftKey skriver i just nu (null = ingen)
    readonly Dictionary<TextBox, Rectangle> carets = new();   // vår egen markör för varje ruta
    internal bool IsPointerOverSignInHelp => dwellSignInHelp?.IsMouseOver == true || jitterSignInHelp?.IsMouseOver == true
        || motionFilterSignInHelp?.IsMouseOver == true;
    bool IsMotionFilterEnabled => enableMotionFilter.IsChecked == true;
    internal HeadMouseCalibrationWindow Calibration => calibration;

    public MouseSettingsWindow(Settings cfg, Func<bool> save, Func<AutoclickTimingSettings, Task> shareTiming = null)
    {
        this.cfg = cfg;
        this.save = save;
        this.shareTiming = shareTiming;
        Title = "Autoklick";
        ShowActivated = false;
        SourceInitialized += (_, _) => Native.NoActivate(new WindowInteropHelper(this).Handle);
        Topmost = cfg.AlwaysOnTop;
        ShowInTaskbar = false;

        // Klick på något annat än en talruta avslutar "skriv i rutan"-läget.
        PreviewMouseLeftButtonDown += (_, e) => { if (e.Source is not TextBox && !IsPointerOverSignInHelp) Select(null); };

        if (shareTiming != null)
        {
            dwellSignInHelp = SignInHelpIcon("Tid före klick");
            jitterSignInHelp = SignInHelpIcon("Rörelsetolerans");
            motionFilterSignInHelp = SignInHelpIcon("Rörelsefilter");
        }

        // Flik 1: Grundval (befintlig layout oförändrad)
        var generalOptions = new StackPanel { Children = { SoftKeySettingsDesign.Heading("Klickbeteende") } };
        autoClick.Margin = new Thickness(0, 0, 0, 8);
        generalOptions.Children.Add(autoClick);
        generalOptions.Children.Add(repeat);
        generalOptions.Children.Add(SoftKeyPopupDesign.Separator(new Thickness(1, 14, 1, 13)));
        generalOptions.Children.Add(SoftKeySettingsDesign.Heading("Tid och rörelse"));
        var timing = new StackPanel();
        timing.Children.Add(Row("Tid före klick", dwell, "ms  (200–5000)", dwellError, dwellSignInHelp));
        const string toleranceHelp = "Största avståndet från punkten där väntetiden började.";
        timing.Children.Add(Row("Rörelsetolerans", jitter, "px  (2–100)", jitterError, jitterSignInHelp, toleranceHelp));
        generalOptions.Children.Add(SoftKeySettingsDesign.Card(timing));
        generalOptions.Children.Add(BuildCalibrationCard());

        // Flik 2: Rörelsefilter (direkt öppen utan Standard/Mjuk)
        enableMotionFilter = BuildMotionToggleCard();
        BuildAdvancedMotion();
        var motionOptions = new StackPanel { Children = { enableMotionFilter, advancedMotion } };

        var generalPage = new ScrollViewer { Content = generalOptions, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var motionPage = new ScrollViewer
        {
            Content = motionOptions, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Visibility = Visibility.Collapsed
        };
        var pages = new Grid { Margin = new Thickness(0, 12, 0, 0), Children = { generalPage, motionPage } };
        var pageViewport = new StackPanel { ClipToBounds = true, Children = { pages } };
        tabs.SelectedIndex = 0;

        saveError.Margin = new Thickness(2, 8, 2, 0);
        AutomationProperties.SetLiveSetting(saveError, AutomationLiveSetting.Polite);
        var content = new StackPanel { Children = { tabs, pageViewport, saveError } };

        jitter.MaxLength = 3; dwell.MaxLength = 4;
        autoClick.Checked += (_, _) => RefreshApplyButton();
        autoClick.Unchecked += (_, _) => RefreshApplyButton();
        repeat.Checked += (_, _) => RefreshApplyButton();
        repeat.Unchecked += (_, _) => RefreshApplyButton();

        ok.IsDefault = cancel.IsCancel = true;
        apply.Click += async (_, _) => await ApplyAsync(false);
        ok.Click += async (_, _) => await ApplyAsync(true);
        cancel.Click += (_, _) => Close();
        calibrate.Click += (_, _) => OpenCalibration();
        Closing += (_, e) => { if (isSaving && Owner?.IsVisible == true) e.Cancel = true; };
        var panel = SoftKeyPopupDesign.Sections(SoftKeySettingsDesign.Width, content, BuildFooter());
        var titleIcon = DragKeyButton.CreateSymbol(DragKeySymbol.AutoClick);
        titleIcon.Width = 17;
        titleIcon.Height = 17;
        Content = SoftKeyPopupDesign.Frame("Autoklick", panel, Close, () => { if (!isSaving) DragMove(); }, titleIcon);
        SoftKeyPopupDesign.ConfigureWindow(this, available =>
        {
            panel.Width = Math.Min(SoftKeySettingsDesign.Width, Math.Max(280, available.Width - 20));
            double maxPageHeight = Math.Max(80, available.Height - 230);
            generalPage.MaxHeight = motionPage.MaxHeight = maxPageHeight;
            cancel.Width = ok.Width = Math.Min(82, (panel.Width - 44) / 3);
            apply.Width = Math.Min(86, (panel.Width - 44) / 3);
        });
        SoftKeyPopupDesign.KeepResizeInWorkArea(this);
        tabs.SelectionChanged += (_, e) =>
        {
            if (e.Source != tabs) return;
            bool showMotion = tabs.SelectedIndex == 1;
            generalPage.Visibility = showMotion ? Visibility.Collapsed : Visibility.Visible;
            motionPage.Visibility = showMotion ? Visibility.Visible : Visibility.Collapsed;
            if (activeBox != null && !activeBox.IsVisible) Select(null);
            double contentWidth = Math.Max(240, panel.Width - 32);
            SoftKeyTabDesign.ResizePage(pageViewport, pages, contentWidth, animate: IsLoaded);
        };
        Reload();
        Loaded += (_, _) =>
        {
            if (tabs.SelectedIndex == 0)
            {
                Select(dwell);
                dwell.SelectAll();
            }
        };
    }

    SoftKeyCheckBox BuildMotionToggleCard()
    {
        const string label = "Aktivera rörelsefilter";
        const string detail = "Nollställer väntetiden vid medveten rörelse, även inom rörelsetoleransen.";
        var titleRow = new WrapPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        titleRow.Children.Add(new TextBlock
        {
            Text = label, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0)
        });
        if (motionFilterSignInHelp != null)
        {
            motionFilterSignInHelp.Margin = new Thickness(0);
            titleRow.Children.Add(motionFilterSignInHelp);
        }
        var text = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                titleRow,
                new TextBlock
                {
                    Text = detail, FontSize = 12, Foreground = SoftKeyPopupDesign.SecondaryText,
                    TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2.5, 0, 0)
                }
            }
        };
        var icon = SoftKeySettingsDesign.Icon(FilterIconOutline);
        DockPanel.SetDock(icon, Dock.Left);
        var card = SoftKeyCheckBox.SettingsRow(new DockPanel { Children = { icon, text } });
        card.MinHeight = 68;
        card.Padding = new Thickness(13, 10, 14, 10);
        card.Margin = new Thickness(0);
        AutomationProperties.SetName(card, label);
        AutomationProperties.SetHelpText(card, motionFilterSignInHelp == null ? detail : detail + " " + SignInHelp);
        card.Checked += (_, _) => OnMotionToggleChanged();
        card.Unchecked += (_, _) => OnMotionToggleChanged();
        return card;
    }

    void OnMotionToggleChanged()
    {
        advancedMotion.Visibility = IsMotionFilterEnabled ? Visibility.Visible : Visibility.Collapsed;
        if (activeBox != null && !activeBox.IsVisible) Select(null);
        saveError.Visibility = motionError.Visibility = Visibility.Collapsed;
        ReadPreviewSettings();
        RefreshApplyButton();
    }

    void BuildAdvancedMotion()
    {
        advancedMotion.Children.Add(MotionGroup("Snabba rörelser",
            "Väntetiden börjar om när pekaren rör sig längre än gränsen under mätperioden.",
            MotionField("Rörelsegräns", recentDistance, "px", DwellMotionTuning.MinDistancePx, DwellMotionTuning.MaxDistancePx),
            MotionField("Mätperiod", recentPeriod, "ms", DwellMotionTuning.MinPeriodMs, DwellMotionTuning.MaxPeriodMs)));
        advancedMotion.Children.Add(MotionGroup("Rörelse åt samma håll",
            "Små rörelser i samma riktning startar om väntetiden när sträckan uppnås.",
            MotionField("Riktad sträcka", directionalDistance, "px", DwellMotionTuning.MinDistancePx, DwellMotionTuning.MaxDistancePx),
            MotionField("Längsta paus", directionalGap, "ms", DwellMotionTuning.MinPeriodMs, DwellMotionTuning.MaxPeriodMs)));
        motionError.Margin = new Thickness(2, 2, 2, 4);
        advancedMotion.Children.Add(motionError);
        resetMotion.Width = 172;
        resetMotion.Height = 32;
        resetMotion.HorizontalAlignment = HorizontalAlignment.Right;
        resetMotion.Margin = new Thickness(0, 2, 0, 0);
        AutomationProperties.SetHelpText(resetMotion, "Återställ de fyra rörelsevärdena till grundvärdena.");
        resetMotion.Click += (_, _) => DisplayMotionValues(DwellMotionTuning.Standard);
        advancedMotion.Children.Add(resetMotion);
    }

    static Border MotionGroup(string title, string detail, UIElement first, UIElement second)
    {
        var fields = new UniformGrid { Columns = 2, Margin = new Thickness(-4, 10, -4, 0), Children = { first, second } };
        fields.SizeChanged += (_, e) =>
        {
            if (e.WidthChanged) fields.Columns = e.NewSize.Width < 320 ? 1 : 2;
        };
        var card = SoftKeySettingsDesign.Card(new StackPanel
        {
            Children =
            {
                new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, FontSize = 13 },
                new TextBlock { Text = detail, FontSize = 12, Foreground = SoftKeyPopupDesign.SecondaryText,
                    TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0) },
                fields
            }
        });
        card.Margin = new Thickness(0, 0, 0, 9);
        return card;
    }

    StackPanel MotionField(string label, TextBox box, string unit, int min, int max)
    {
        string range = $"{min}–{max} {unit}";
        var input = NumberInput(box, label, range, motionError);
        box.MaxLength = max.ToString().Length;
        var value = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
        DockPanel.SetDock(input, Dock.Left);
        value.Children.Add(input);
        value.Children.Add(new TextBlock
        {
            Text = range, FontSize = 11, Foreground = SoftKeyPopupDesign.SecondaryText,
            TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center
        });
        return new StackPanel
        {
            Margin = new Thickness(4, 0, 4, 3),
            Children = { new TextBlock { Text = label, FontSize = 12, FontWeight = FontWeights.SemiBold }, value }
        };
    }

    void TimingEdited(object sender, TextChangedEventArgs e)
    {
        ReadPreviewSettings();
        RefreshApplyButton();
    }

    Button BuildCalibrationCard()
    {
        const string subtitle = "Prova ut bästa väntetid och rörelsetolerans med ett kort test.";
        calibrate.Width = calibrate.Height = double.NaN;
        calibrate.MinHeight = 62;
        calibrate.Margin = new Thickness(0, 9, 0, 0);
        calibrate.Padding = new Thickness(12, 10, 12, 10);
        calibrate.Focusable = false;
        AutomationProperties.SetName(calibrate, "Kalibrera HeadMouse");
        AutomationProperties.SetHelpText(calibrate, subtitle);

        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var tile = new Border
        {
            Width = 38, Height = 38, CornerRadius = new CornerRadius(8),
            Background = SoftKeyPopupDesign.ActionSurface,
            Margin = new Thickness(0, 0, 13, 0), VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
            Child = new Viewbox
            {
                Width = 18, Height = 18, Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                Child = new Path
                {
                    Data = Geometry.Parse(CalibrationIconOutline),
                    Stroke = SoftKeyPopupDesign.Accent, StrokeThickness = 1.6,
                    Width = 20, Height = 20,
                    StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
                }
            }
        };
        row.Children.Add(tile);

        var text = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock
                {
                    Text = "Kalibrera HeadMouse", FontSize = 13, FontWeight = FontWeights.SemiBold,
                    Foreground = SoftKeyPopupDesign.PrimaryText, TextWrapping = TextWrapping.Wrap, IsHitTestVisible = false
                },
                new TextBlock
                {
                    Text = subtitle, FontSize = 12, Foreground = SoftKeyPopupDesign.SecondaryText,
                    TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0), IsHitTestVisible = false
                }
            }
        };
        Grid.SetColumn(text, 1);
        row.Children.Add(text);

        var chevron = new TextBlock
        {
            Text = "›", FontSize = 16, FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.SecondaryText,
            Margin = new Thickness(10, -1, 2, 0), VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };
        Grid.SetColumn(chevron, 2);
        row.Children.Add(chevron);

        calibrate.Content = row;
        return calibrate;
    }

    Grid BuildFooter()
    {
        var footer = new Grid();
        footer.ColumnDefinitions.Add(new ColumnDefinition());
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        footer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        footer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var actions = SoftKeyButtonDesign.Row(cancel, apply, ok);
        actions.VerticalAlignment = VerticalAlignment.Center;
        var previewCard = BuildPreview();
        previewCard.HorizontalAlignment = HorizontalAlignment.Left;
        footer.Children.Add(previewCard);
        Grid.SetColumn(actions, 1);
        footer.Children.Add(actions);
        footer.SizeChanged += (_, e) =>
        {
            if (!e.WidthChanged) return;
            bool stack = e.NewSize.Width < 410;
            Grid.SetColumnSpan(previewCard, stack ? 2 : 1);
            Grid.SetColumn(actions, stack ? 0 : 1);
            Grid.SetColumnSpan(actions, stack ? 2 : 1);
            Grid.SetRow(actions, stack ? 1 : 0);
            actions.Margin = stack ? new Thickness(0, 8, 0, 0) : new Thickness(12, 0, 0, 0);
        };
        return footer;
    }

    void OpenCalibration()
    {
        if (isSaving || calibration != null || previewDelay == 0
            || !TryReadMotion(out var filter, out var tuning, out _)) return;
        Select(null);
        var current = new AutoclickTimingSettings(previewDelay, previewTolerance, filter, tuning);
        var dialog = new HeadMouseCalibrationWindow(current, values =>
        {
            dwell.Text = values.DwellMs.ToString();
            jitter.Text = values.JitterPx.ToString();
        }) { Owner = this, Topmost = Topmost };
        calibration = dialog;
        KeyAvailabilityChanged?.Invoke();
        try { dialog.ShowDialog(); }
        finally
        {
            calibration = null;
            ResetDwellPreview();
            KeyAvailabilityChanged?.Invoke();
        }
    }

    Border BuildPreview()
    {
        var content = new DockPanel { IsHitTestVisible = false };
        var target = new Grid { Width = 52, Height = 52, HorizontalAlignment = HorizontalAlignment.Center };
        target.Children.Add(new Ellipse
        {
            Width = 46, Height = 46, Fill = SoftKeyPopupDesign.CardSurface,
            Stroke = SoftKeyPopupDesign.CardBorder, StrokeThickness = 2
        });
        previewPointer.HorizontalAlignment = HorizontalAlignment.Center;
        target.Children.Add(previewArc);
        target.Children.Add(previewPointer);
        target.Children.Add(previewCheck);
        DockPanel.SetDock(target, Dock.Left);
        content.Children.Add(target);
        AutomationProperties.SetName(preview, "Prova Autoklick");
        AutomationProperties.SetHelpText(preview, "Vila här för att prova väntetiden, rörelsetoleransen och rörelsefiltret.");
        AutomationProperties.SetLiveSetting(previewStatus, AutomationLiveSetting.Polite);
        content.Children.Add(new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0),
            Children =
            {
                new TextBlock { Text = "Provklick", FontSize = 12, FontWeight = FontWeights.SemiBold },
                previewStatus
            }
        });
        preview.Child = content;
        return preview;
    }

    void ReadPreviewSettings()
    {
        bool validDelay = TrySettingValue(dwell, Settings.MinDwellMs, Settings.MaxDwellMs, out int delay);
        bool validTolerance = TrySettingValue(jitter, Settings.MinJitterPx, Settings.MaxJitterPx, out previewTolerance);
        bool validMotion = TryReadMotion(out var filter, out var tuning, out _);
        previewDelay = validDelay && validTolerance && validMotion ? delay : 0;
        calibrate.IsEnabled = previewDelay > 0 && !isSaving;
        calibrate.Opacity = calibrate.IsEnabled ? 1 : 0.55;
        previewTracker = new DwellTracker();
        previewTracker.SetMotionFilter(filter, tuning);
        ResetDwellPreview();
    }

    internal bool UpdateDwellPreview(Native.POINT point, double now)
    {
        previewTracker.ObserveMovement(point.X, point.Y, previewTolerance, now);
        if (PresentationSource.FromVisual(preview) is not HwndSource source || !preview.IsVisible
            || !Native.IsWindowAt(point, source.Handle)
            || !new Rect(preview.RenderSize).Contains(preview.PointFromScreen(new Point(point.X, point.Y))))
        {
            if (pointerInPreview) ResetDwellPreview();
            return false;
        }
        pointerInPreview = true;
        if (previewDelay == 0) return true;
        if (previewTracker.Update(point.X, point.Y, DwellTarget.SoftKeyControl, now, previewDelay, previewTolerance, false))
            previewTracker.Complete(now, allowRepeat: false);
        ShowPreviewProgress(previewTracker.Progress(now, previewDelay));
        return true;
    }

    internal void ResetDwellPreview()
    {
        calibration?.ResetPointer();
        previewTracker.Reset();
        pointerInPreview = false;
        ShowPreviewProgress(0);
    }

    void ShowPreviewProgress(double progress)
    {
        bool clicked = progress == 1;
        if (previewProgress != progress)
        {
            previewProgress = progress;
            previewArc.Data = DrawRing(RingCenter, RingRadius, progress);
            previewPointer.Visibility = clicked ? Visibility.Hidden : Visibility.Visible;
            previewCheck.Visibility = clicked ? Visibility.Visible : Visibility.Hidden;
        }
        string status = previewDelay == 0 ? PreviewInvalid : clicked ? "Klick registrerat" : PreviewPrompt;
        if (previewStatus.Text != status) previewStatus.Text = status;
    }

    internal static Geometry DrawRing(Point center, double radius, double progress)
    {
        if (progress == 0) return Geometry.Empty;
        if (progress == 1) return new EllipseGeometry(center, radius, radius);
        double angle = progress * Math.Tau;
        var end = new Point(center.X + radius * Math.Sin(angle), center.Y - radius * Math.Cos(angle));
        var ring = new StreamGeometry();
        using (var geometry = ring.Open())
        {
            geometry.BeginFigure(new Point(center.X, center.Y - radius), false, false);
            geometry.ArcTo(end, new Size(radius, radius), 0, progress > 0.5, SweepDirection.Clockwise, true, false);
        }
        ring.Freeze();
        return ring;
    }

    static TextBlock ErrorMessage()
    {
        var message = new TextBlock { FontSize = 12, Foreground = SoftKeyPopupDesign.ErrorText,
            Visibility = Visibility.Collapsed, TextWrapping = TextWrapping.Wrap };
        AutomationProperties.SetLiveSetting(message, AutomationLiveSetting.Polite);
        return message;
    }

    static Border SignInHelpIcon(string label)
    {
        var glyph = new Border
        {
            Width = 16, Height = 16, CornerRadius = new CornerRadius(8),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            BorderBrush = SoftKeyPopupDesign.ActionText, BorderThickness = new Thickness(1), IsHitTestVisible = false,
            Child = new TextBlock
            {
                Text = "?", Foreground = SoftKeyPopupDesign.ActionText, FontSize = 11, FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            }
        };
        var icon = new Border
        {
            Width = 24, Height = 24, Margin = new Thickness(0, 0, 4, 0), CornerRadius = new CornerRadius(6),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
            Background = Brushes.Transparent, Child = glyph,
            ToolTip = new ToolTip
            {
                Template = HelpTipTemplate, IsHitTestVisible = false, Placement = PlacementMode.Top, HorizontalOffset = -6,
                Content = new Border
                {
                    Background = SoftKeyPopupDesign.ActionText, CornerRadius = new CornerRadius(8),
                    Margin = new Thickness(6), Padding = new Thickness(12, 8, 12, 8),
                    Effect = new DropShadowEffect { BlurRadius = 10, ShadowDepth = 2, Opacity = 0.26, Direction = 270 },
                    Child = new TextBlock
                    {
                        Text = SignInHelp, MaxWidth = 210, TextWrapping = TextWrapping.Wrap,
                        Foreground = SoftKeyPopupDesign.OnAccentText, FontFamily = new FontFamily("Segoe UI"), FontSize = 12, LineHeight = 17
                    }
                }
            }
        };
        ToolTipService.SetInitialShowDelay(icon, 250);
        ToolTipService.SetShowDuration(icon, 20000);
        AutomationProperties.SetName(icon, $"Hjälp om {label.ToLowerInvariant()}");
        AutomationProperties.SetHelpText(icon, SignInHelp);
        icon.MouseEnter += (_, _) => SoftKeyHoverTransition.Apply(icon, Border.BackgroundProperty, SoftKeyPopupDesign.ActionSurface);
        icon.MouseLeave += (_, _) => SoftKeyHoverTransition.Apply(icon, Border.BackgroundProperty, Brushes.Transparent);
        return icon;
    }

    Grid NumberInput(TextBox box, string label, string help, TextBlock error)
    {
        box.Width = 62; box.Height = 30; box.FontSize = 13; box.MaxLength = 4; box.TextAlignment = TextAlignment.Right;
        box.VerticalContentAlignment = VerticalAlignment.Center;
        box.Padding = new Thickness(6, 1, 6, 1);
        box.Template = TimingInputTemplate;
        box.BorderBrush = SoftKeyPopupDesign.ControlOutline;
        box.Background = SoftKeyPopupDesign.CardSurface;
        AutomationProperties.SetName(box, label);
        AutomationProperties.SetHelpText(box, help);
        box.CaretBrush = Brushes.Transparent;                    // gömmer Windows markör, vi ritar vår egen
        box.PreviewMouseLeftButtonDown += (_, _) => Select(box);
        box.SelectionChanged += (_, _) => UpdateCaret();         // markören flyttades (klick, pil, skrivning)
        box.PreviewTextInput += (_, e) => e.Handled = !e.Text.All(char.IsDigit);   // blockerar allt utom siffror
        DataObject.AddPastingHandler(box, (_, e) => e.CancelCommand());            // blockerar inklistring
        box.TextChanged += (_, _) =>
        {
            error.Visibility = saveError.Visibility = Visibility.Collapsed;
        };
        box.TextChanged += TimingEdited;

        var caret = new Rectangle { Width = 2, Fill = SoftKeyPopupDesign.PrimaryText, Visibility = Visibility.Collapsed, IsHitTestVisible = false };
        carets[box] = caret;
        var overlay = new Canvas { IsHitTestVisible = false };   // ett genomskinligt lager ovanpå rutan
        overlay.Children.Add(caret);
        var holder = new Grid { Margin = new Thickness(0, 0, 10, 0) };
        holder.Children.Add(box);
        holder.Children.Add(overlay);
        return holder;
    }

    UIElement Row(string label, TextBox box, string unit, TextBlock error, Border signInHelp, string help = null)
    {
        string fieldHelp = help == null ? unit : help + " " + unit;
        var holder = NumberInput(box, label, signInHelp == null ? fieldHelp : fieldHelp + ". " + SignInHelp, error);
        var grid = new Grid { Margin = new Thickness(0, 0, 8, 8) };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(signInHelp == null ? 105 : 122) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var labelText = new TextBlock
        {
            Text = label, FontSize = 13, FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap
        };
        if (signInHelp != null) labelText.Margin = new Thickness(0, 0, signInHelp.Width + signInHelp.Margin.Right, 0);
        grid.Children.Add(labelText);
        if (signInHelp != null) grid.Children.Add(signInHelp);
        Grid.SetColumn(holder, 1); grid.Children.Add(holder);
        var unitText = new TextBlock
        {
            Text = unit, FontSize = 11, Foreground = SoftKeyPopupDesign.SecondaryText,
            VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap
        };
        Grid.SetColumn(unitText, 2); grid.Children.Add(unitText);
        if (help != null)
        {
            var explanation = new TextBlock { Text = help, FontSize = 12, Foreground = SoftKeyPopupDesign.SecondaryText,
                Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap };
            Grid.SetRow(explanation, 1); Grid.SetColumnSpan(explanation, 3); grid.Children.Add(explanation);
        }
        Grid.SetRow(error, 2); Grid.SetColumnSpan(error, 3); grid.Children.Add(error);
        return grid;
    }

    // Markera fältet som tar emot inmatning från SoftKey.
    void Select(TextBox t)
    {
        activeBox = t;
        foreach (var box in carets.Keys)
        {
            box.Background = t == box ? SoftKeyPopupDesign.FieldSelected : SoftKeyPopupDesign.CardSurface;
            box.BorderBrush = t == box ? SoftKeyPopupDesign.Accent : SoftKeyPopupDesign.ControlOutline;
        }
        UpdateCaret();
        KeyAvailabilityChanged?.Invoke();
    }

    // Ritar markören på rätt plats i den valda rutan, och döljer den i de andra.
    void UpdateCaret()
    {
        foreach (var (box, caret) in carets)
        {
            if (box != activeBox) { caret.Visibility = Visibility.Collapsed; continue; }
            box.UpdateLayout();
            var r = box.GetRectFromCharacterIndex(box.CaretIndex);
            if (r.IsEmpty) r = new Rect(box.ActualWidth - 6, 4, 0, box.ActualHeight - 8);   // tom ruta
            Canvas.SetLeft(caret, r.Left - 1);
            Canvas.SetTop(caret, r.Top + 2);
            caret.Height = Math.Max(4, r.Height - 4);
            caret.Visibility = Visibility.Visible;
        }
    }

    // Anropas från SoftKey innan en tangent skickas till Windows. true = tangenten är hanterad här.
    // Rutan redigeras som en vanlig textruta: på textmarkörens plats, alltså där du klickade.
    public bool IsChordModifierSelected(KeyDef key) => chordModifiers.Contains(key);

    public bool CanUseKey(KeyDef k)
    {
        if (isSaving || calibration != null) return false;
        if (k.Label is "Ctl" or "Alt" or "PrtScr" or "Enter" or "Esc" || SecureAttention.IsChord(k, chordModifiers)) return true;
        return activeBox != null && (k.Label is "BkSp" or "Del" or "←" or "→" or "Hme" or "End"
            || (k.Label.Length == 1 && char.IsAsciiDigit(k.Label[0])));
    }

    public bool TryType(KeyDef k, Action requestSecureAttention = null)
    {
        if (isSaving || calibration != null) return true;
        // Print Screen is a system action, not text input; let Press send it onward.
        if (k.Label == "PrtScr") return false;
        // Stage Ctrl/Alt locally so a dialog gesture cannot activate shortcuts in the previous document.
        if (k.Label is "Ctl" or "Alt")
        {
            if (!chordModifiers.Add(k)) chordModifiers.Remove(k);
            KeyAvailabilityChanged?.Invoke();
            return true;
        }
        bool secureAttention = SecureAttention.IsChord(k, chordModifiers);
        if (chordModifiers.Count > 0)
        {
            chordModifiers.Clear();
            KeyAvailabilityChanged?.Invoke();
        }
        if (secureAttention) { requestSecureAttention?.Invoke(); return true; }
        if (k.Label == "Enter") { _ = ApplyAsync(true); return true; }
        if (k.Label == "Esc") { Close(); return true; }
        if (activeBox == null) return true;
        var l = k.Label;
        if (l.Length == 1 && char.IsDigit(l[0])) Edit(l, 0, 0);          // siffra: skrivs in vid markören
        else if (l == "BkSp") Edit("", 1, 0);                             // tar bort tecknet före markören
        else if (l == "Del") Edit("", 0, 1);                              // tar bort tecknet efter markören
        else if (l == "←") activeBox.CaretIndex = Math.Max(0, activeBox.CaretIndex - 1);
        else if (l == "→") activeBox.CaretIndex = Math.Min(activeBox.Text.Length, activeBox.CaretIndex + 1);
        else if (l == "Hme") activeBox.CaretIndex = 0;
        else if (l == "End") activeBox.CaretIndex = activeBox.Text.Length;
        return true;   // övriga tangenter ignoreras medan en ruta är vald
    }

    // Tar bort "delBefore" tecken före markören och "delAfter" tecken efter den (eller den markerade texten,
    // om något är markerat) och skriver sedan in "insert" på platsen. Högst fyra tecken får plats.
    void Edit(string insert, int delBefore, int delAfter)
    {
        var t = activeBox.Text;
        int start = activeBox.SelectionStart, len = activeBox.SelectionLength;
        if (len == 0)
        {
            int from = Math.Max(0, start - delBefore);
            int to = Math.Min(t.Length, start + delAfter);
            start = from; len = to - from;
        }
        t = t.Remove(start, len);
        if (t.Length + insert.Length > activeBox.MaxLength) return;
        activeBox.Text = t.Insert(start, insert);
        activeBox.CaretIndex = start + insert.Length;
    }

    static bool ReadValue(TextBox field, TextBlock error, int min, int max, string unit, out int value)
    {
        bool valid = TrySettingValue(field, min, max, out value);
        error.Text = valid ? "" : $"Ange ett heltal mellan {min} och {max} {unit}.";
        error.Visibility = valid ? Visibility.Collapsed : Visibility.Visible;
        return valid;
    }

    static bool TrySettingValue(TextBox field, int min, int max, out int value)
        => int.TryParse(field.Text, out value) && value >= min && value <= max;

    static DwellMotionTuning EffectiveTuning(Settings s) => s.MotionFilter switch
    {
        DwellMotionFilter.Custom when s.CustomMotion is { IsValid: true } custom => custom,
        DwellMotionFilter.Gentle => DwellMotionTuning.Gentle,
        _ => s.CustomMotion is { IsValid: true } saved ? saved : DwellMotionTuning.Standard
    };

    static (DwellMotionFilter Filter, DwellMotionTuning? Custom) StoredMotionChoice(Settings s) => s.MotionFilter switch
    {
        DwellMotionFilter.Off => (DwellMotionFilter.Off, null),
        DwellMotionFilter.Gentle => (DwellMotionFilter.Custom, DwellMotionTuning.Gentle),
        DwellMotionFilter.Custom when s.CustomMotion is { IsValid: true } custom && custom != DwellMotionTuning.Standard
            => (DwellMotionFilter.Custom, custom),
        _ => (DwellMotionFilter.Standard, null)
    };

    bool TryReadMotion(out DwellMotionFilter filter, out DwellMotionTuning? tuning, out TextBox invalid)
    {
        tuning = null;
        invalid = null;
        if (!IsMotionFilterEnabled)
        {
            filter = DwellMotionFilter.Off;
            return true;
        }
        bool Distance(TextBox box, out int value) => TrySettingValue(box, DwellMotionTuning.MinDistancePx, DwellMotionTuning.MaxDistancePx, out value);
        bool Period(TextBox box, out int value) => TrySettingValue(box, DwellMotionTuning.MinPeriodMs, DwellMotionTuning.MaxPeriodMs, out value);
        if (!Distance(recentDistance, out int distance)) invalid = recentDistance;
        else if (!Period(recentPeriod, out int period)) invalid = recentPeriod;
        else if (!Distance(directionalDistance, out int directional)) invalid = directionalDistance;
        else if (!Period(directionalGap, out int gap)) invalid = directionalGap;
        else
        {
            var parsed = new DwellMotionTuning(distance, period, directional, gap);
            if (parsed == DwellMotionTuning.Standard)
            {
                filter = DwellMotionFilter.Standard;
                tuning = null;
            }
            else
            {
                filter = DwellMotionFilter.Custom;
                tuning = parsed;
            }
            return true;
        }
        filter = DwellMotionFilter.Custom;
        return false;
    }

    void DisplayMotionValues(DwellMotionTuning tuning)
    {
        recentDistance.Text = tuning.RecentDistancePx.ToString();
        recentPeriod.Text = tuning.RecentPeriodMs.ToString();
        directionalDistance.Text = tuning.DirectionalDistancePx.ToString();
        directionalGap.Text = tuning.DirectionalGapMs.ToString();
    }

    // Visar de sparade värdena i rutan.
    public void Reload()
    {
        autoClick.IsChecked = cfg.AutoClick;
        dwell.Text = cfg.DwellMs.ToString();
        jitter.Text = cfg.JitterPx.ToString();
        repeat.IsChecked = cfg.Repeat;
        DisplayMotionValues(EffectiveTuning(cfg));
        enableMotionFilter.IsChecked = cfg.MotionFilter != DwellMotionFilter.Off;
        advancedMotion.Visibility = IsMotionFilterEnabled ? Visibility.Visible : Visibility.Collapsed;
        ReadPreviewSettings();
        RefreshApplyButton();
    }

    public void RefreshAutoClickState()
    {
        autoClick.IsChecked = cfg.AutoClick;
        RefreshApplyButton();
    }

    bool HasChanges() => signInTimingPending || (autoClick.IsChecked == true) != cfg.AutoClick
        || (repeat.IsChecked == true) != cfg.Repeat || !int.TryParse(dwell.Text, out int delay) || delay != cfg.DwellMs
        || !int.TryParse(jitter.Text, out int tolerance) || tolerance != cfg.JitterPx
        || !TryReadMotion(out var filter, out var tuning, out _)
        || (filter, tuning) != StoredMotionChoice(cfg);

    void RefreshApplyButton() => SoftKeyButtonDesign.SetApplyState(apply, HasChanges(), isSaving);

    async Task ApplyAsync(bool closeAfterSave)
    {
        if (isSaving) return;
        if (!HasChanges())
        {
            if (closeAfterSave) Close();
            return;
        }
        saveError.Visibility = Visibility.Collapsed;
        if (!Apply()) return;

        if (shareTiming != null)
        {
            SetSaving(true);
            try
            {
                await shareTiming(AutoclickTimingSettings.From(cfg));
                signInTimingPending = false;
            }
            catch (InvalidOperationException ex)
            {
                signInTimingPending = true;
                saveError.Text = ex.Message;
                saveError.Visibility = Visibility.Visible;
                return;
            }
            finally { SetSaving(false); }
        }
        if (closeAfterSave && IsLoaded) Close();
    }

    void SetSaving(bool saving)
    {
        isSaving = saving;
        calibrate.IsEnabled = !saving && previewDelay > 0;
        calibrate.Opacity = calibrate.IsEnabled ? 1 : 0.55;
        tabs.IsEnabled = cancel.IsEnabled = ok.IsEnabled = autoClick.IsEnabled = repeat.IsEnabled = dwell.IsEnabled = jitter.IsEnabled = !saving;
        enableMotionFilter.IsEnabled = advancedMotion.IsEnabled = !saving;
        RefreshApplyButton();
        KeyAvailabilityChanged?.Invoke();
    }

    bool Apply()
    {
        bool validDwell = ReadValue(dwell, dwellError, Settings.MinDwellMs, Settings.MaxDwellMs, "ms", out int delay);
        bool validJitter = ReadValue(jitter, jitterError, Settings.MinJitterPx, Settings.MaxJitterPx, "px", out int tolerance);
        if (!validDwell || !validJitter)
        {
            tabs.SelectedIndex = 0;
            UpdateLayout();
            Select(validDwell ? jitter : dwell);
            activeBox.SelectAll();
            return false;
        }
        if (!TryReadMotion(out var filter, out var tuning, out var invalid))
        {
            tabs.SelectedIndex = 1;
            UpdateLayout();
            motionError.Text = $"Ange ett värde i intervallet vid {AutomationProperties.GetName(invalid).ToLowerInvariant()}.";
            motionError.Visibility = Visibility.Visible;
            invalid.BringIntoView();
            Select(invalid);
            invalid.SelectAll();
            return false;
        }
        var previous = (cfg.AutoClick, cfg.DwellMs, cfg.JitterPx, cfg.Repeat, cfg.MotionFilter, cfg.CustomMotion);
        cfg.AutoClick = autoClick.IsChecked == true;
        cfg.DwellMs = delay;
        cfg.JitterPx = tolerance;
        cfg.Repeat = repeat.IsChecked == true;
        cfg.MotionFilter = filter;
        if (filter == DwellMotionFilter.Custom) cfg.CustomMotion = tuning;
        else if (filter == DwellMotionFilter.Standard) cfg.CustomMotion = null;
        if (save())
        {
            RefreshApplyButton();
            return true;
        }
        (cfg.AutoClick, cfg.DwellMs, cfg.JitterPx, cfg.Repeat, cfg.MotionFilter, cfg.CustomMotion) = previous;
        RefreshApplyButton();
        saveError.Text = "Kunde inte spara inställningarna. Försök igen.";
        saveError.Visibility = Visibility.Visible;
        return false;
    }
}
