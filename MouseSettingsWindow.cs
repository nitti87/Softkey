using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;

// Dialog för att ställa in fördröjning, rörelseområde och kalibrering av autoklick.
partial class MouseSettingsWindow : Window
{
    const string SignInSyncMessage = "Tid och tolerans synkas med Windows-inloggningen";
    const string SignInHelpText = "Den här inställningen sparas också för Windows-inloggningen.";
    const int DwellSliderMin = 200;
    const int DwellSliderMax = 2000;
    const int DwellSliderStep = 50;
    const int JitterSliderMin = 2;
    const int JitterSliderMax = 60;
    const int JitterSliderStep = 1;
    const double RingCanvasSize = 92;
    const double RingRadius = 40.25;

    static readonly Brush PresetIdleSurface = Rgb(0xEF, 0xEF, 0xEB);
    static readonly Brush ReadyBadgeBg = Rgb(0xE6, 0xF1, 0xE9);
    static readonly Brush ReadyBadgeBorder = Rgb(0xB8, 0xD6, 0xC0);
    static readonly Brush ReadyBadgeText = Rgb(0x1F, 0x6B, 0x41);
    static readonly Brush DoneBadgeBg = Rgb(0xDF, 0xF2, 0xE4);
    static readonly Brush DoneBadgeBorder = Rgb(0x8C, 0xC5, 0x9D);
    static readonly Brush DoneBadgeText = Rgb(0x17, 0x59, 0x34);
    static readonly Brush PadCheckStroke = Rgb(0x1E, 0x6B, 0x42);

    readonly Settings cfg;
    readonly Func<bool> save;
    readonly Func<AutoclickTimingSettings, Task> shareTiming;
    DwellTracker previewDwell = new();
    bool pointerInPreview;

    readonly SoftKeyCheckBox autoClick;
    readonly SoftKeyCheckBox repeat;
    readonly SoftKeyCheckBox enableMotionFilter;
    readonly TextBlock repeatStatus;
    readonly TextBlock motionStatus;

    readonly TextBox dwell;
    readonly Slider dwellSlider;
    readonly Button dwellStepDown;
    readonly Button dwellStepUp;
    readonly Border dwellPill;
    readonly (Button Button, int Value)[] dwellPresets;

    readonly TextBox jitter;
    readonly Slider jitterSlider;
    readonly Button jitterStepDown;
    readonly Button jitterStepUp;
    readonly Border jitterPill;
    readonly (Button Button, int Value)[] jitterPresets;

    readonly StackPanel advancedMotion;
    readonly TextBox recentDistance;
    readonly TextBox recentPeriod;
    readonly TextBox directionalDistance;
    readonly TextBox directionalGap;
    readonly Button resetMotion;

    readonly TextBlock dwellError;
    readonly TextBlock jitterError;
    readonly TextBlock motionError;
    readonly TextBlock saveError;

    readonly Border stageBadge;
    readonly TextBlock stageBadgeText;
    readonly Border preview;
    readonly Rectangle jitterBoxRect;
    readonly TextBlock jitterBoxLabel;
    readonly Canvas previewIdleIcon;
    readonly System.Windows.Shapes.Path previewArc;
    readonly System.Windows.Shapes.Path previewCheck;
    readonly TextBlock previewSummary;
    readonly Button calibrate;

    readonly Button cancel;
    readonly Button apply;
    readonly Button ok;

    readonly Dictionary<TextBox, Border> boxFrames = new();
    readonly HashSet<KeyDef> chordModifiers = new();
    readonly Grid studioGrid;
    readonly ScrollViewer leftScroll;

    TextBox selected;
    HeadMouseCalibrationWindow calibration;
    double previewProgress;
    bool syncingUi;
    bool saving;
    bool signInTimingPending;
    bool hasInvalidDwell;
    bool hasInvalidJitter;
    DwellMotionTuning rememberedCustomMotion;

    public event Action KeyAvailabilityChanged;

    internal HeadMouseCalibrationWindow Calibration => calibration;
    internal bool IsPointerOverSignInHelp => false;

    static Brush Rgb(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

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
        PreviewMouseLeftButtonDown += OnWindowPreviewMouseDown;

        repeatStatus = StatusSubLabel("Av");
        motionStatus = StatusSubLabel("Av");
        autoClick = SoftKeyCheckBox.InlineSwitch(MasterToggleContent(), horizontalPadding: 4, verticalPadding: 4);
        repeat = SoftKeyCheckBox.InlineSwitch(CompactToggleContent("Upprepa klick", repeatStatus), horizontalPadding: 6, verticalPadding: 4);
        enableMotionFilter = SoftKeyCheckBox.InlineSwitch(CompactToggleContent("Rörelsefilter", motionStatus), horizontalPadding: 6, verticalPadding: 4);

        if (shareTiming != null) AutomationProperties.SetHelpText(enableMotionFilter, SignInHelpText);

        dwell = CreateNumberBox(4, 38, "Tid före klick i millisekunder");
        jitter = CreateNumberBox(3, 30, "Rörelsetolerans i pixlar");
        if (shareTiming != null)
        {
            AutomationProperties.SetHelpText(dwell, SignInHelpText);
            AutomationProperties.SetHelpText(jitter, SignInHelpText);
        }

        dwellPill = WrapUnitPill(dwell, "ms");
        jitterPill = WrapUnitPill(jitter, "px");

        dwellSlider = new Slider();
        SoftKeySettingsDesign.ConfigureSlider(dwellSlider, "Tid före klick", Settings.DefaultDwellMs, DwellSliderMin, DwellSliderMax, DwellSliderStep);
        dwellStepDown = SoftKeySettingsDesign.CreateStepButton("−", "Minska tid före klick", () => StepNumber(dwell, DwellSliderStep, -1, DwellSliderMin, Settings.MaxDwellMs));
        dwellStepUp = SoftKeySettingsDesign.CreateStepButton("+", "Öka tid före klick", () => StepNumber(dwell, DwellSliderStep, 1, DwellSliderMin, Settings.MaxDwellMs));

        jitterSlider = new Slider();
        SoftKeySettingsDesign.ConfigureSlider(jitterSlider, "Rörelsetolerans", Settings.DefaultJitterPx, JitterSliderMin, JitterSliderMax, JitterSliderStep);
        jitterStepDown = SoftKeySettingsDesign.CreateStepButton("−", "Minska rörelsetolerans", () => StepNumber(jitter, JitterSliderStep, -1, JitterSliderMin, Settings.MaxJitterPx));
        jitterStepUp = SoftKeySettingsDesign.CreateStepButton("+", "Öka rörelsetolerans", () => StepNumber(jitter, JitterSliderStep, 1, JitterSliderMin, Settings.MaxJitterPx));

        dwellPresets = new[]
        {
            (CreatePresetPill("Snabb · 600", () => SetDwellValue(600)), 600),
            (CreatePresetPill("Standard · 800", () => SetDwellValue(800)), 800),
            (CreatePresetPill("Lugn · 1000", () => SetDwellValue(1000)), 1000)
        };
        jitterPresets = new[]
        {
            (CreatePresetPill("Snäv · 15", () => SetJitterValue(15)), 15),
            (CreatePresetPill("Standard · 25", () => SetJitterValue(25)), 25),
            (CreatePresetPill("Mjuk · 35", () => SetJitterValue(35)), 35)
        };

        dwellError = CreateErrorText();
        jitterError = CreateErrorText();
        motionError = CreateErrorText();
        saveError = CreateErrorText();
        saveError.Margin = new Thickness(16, 0, 16, 8);

        recentDistance = CreateMotionBox(2, "Senaste flytt i pixlar");
        recentPeriod = CreateMotionBox(3, "Tidsfönster i millisekunder");
        directionalDistance = CreateMotionBox(2, "Riktningsflytt i pixlar");
        directionalGap = CreateMotionBox(3, "Pausgräns i millisekunder");
        resetMotion = SoftKeyButtonDesign.Action("Återställ standard");
        resetMotion.Width = double.NaN;
        resetMotion.MinHeight = 28;
        resetMotion.Height = 28;
        resetMotion.Padding = new Thickness(10, 2, 10, 2);
        resetMotion.FontSize = 11.5;
        resetMotion.Margin = new Thickness(0);

        advancedMotion = BuildAdvancedMotionPanel();

        // Bygger högerstudiokortet ("Testyta live" + Kalibrera).
        stageBadgeText = new TextBlock
        {
            Text = "Redo", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = ReadyBadgeText
        };
        stageBadge = new Border
        {
            CornerRadius = new CornerRadius(11), Padding = new Thickness(10, 3, 10, 3),
            BorderThickness = new Thickness(1), Background = ReadyBadgeBg, BorderBrush = ReadyBadgeBorder,
            VerticalAlignment = VerticalAlignment.Center, Child = stageBadgeText
        };

        jitterBoxRect = new Rectangle
        {
            Stroke = SoftKeyPopupDesign.ControlOutline, StrokeThickness = 1.25,
            StrokeDashArray = new DoubleCollection { 4, 3 }, RadiusX = 4, RadiusY = 4,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };
        jitterBoxLabel = new TextBlock
        {
            Text = "±25 px", FontSize = 11.5, FontWeight = FontWeights.Medium,
            Foreground = SoftKeyPopupDesign.SecondaryText, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(9, 0, 0, 0), IsHitTestVisible = false
        };

        var trackRing = new Ellipse
        {
            Width = 86, Height = 86, Stroke = SoftKeyPopupDesign.CardSurface, StrokeThickness = 5.5,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };
        previewIdleIcon = BuildPadCenterIcon();
        previewCheck = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M 4,11 L 9,16 L 18,5"), Stroke = PadCheckStroke, StrokeThickness = 2.6,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
            Width = 22, Height = 22, Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed, IsHitTestVisible = false
        };
        var innerDisc = new Border
        {
            Width = 66, Height = 66, CornerRadius = new CornerRadius(33),
            Background = SoftKeyPopupDesign.FieldSelected, HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false,
            Child = new Grid { Children = { previewIdleIcon, previewCheck } }
        };
        previewArc = new System.Windows.Shapes.Path
        {
            Data = Geometry.Empty, Stroke = SoftKeyPopupDesign.Accent, StrokeThickness = 5.5,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
            IsHitTestVisible = false
        };
        var ringCanvas = new Canvas { Width = RingCanvasSize, Height = RingCanvasSize, IsHitTestVisible = false };
        ringCanvas.Children.Add(previewArc);
        var dwellPad = new Grid
        {
            Width = RingCanvasSize, Height = RingCanvasSize,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
            Children = { trackRing, innerDisc, ringCanvas }
        };

        var padHost = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Children = { jitterBoxRect, dwellPad }
        };
        var visualStage = new Grid
        {
            MinHeight = 148, Margin = new Thickness(0, 2, 0, 10),
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = GridLength.Auto },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
            }
        };
        Grid.SetColumn(padHost, 1);
        Grid.SetColumn(jitterBoxLabel, 2);
        visualStage.Children.Add(padHost);
        visualStage.Children.Add(jitterBoxLabel);

        previewSummary = new TextBlock
        {
            FontSize = 11.5, Foreground = SoftKeyPopupDesign.SecondaryText,
            HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 3, 0, 0),
            TextAlignment = TextAlignment.Center
        };
        preview = new Border
        {
            Background = SoftKeyPopupDesign.PracticeSurface, BorderBrush = SoftKeyPopupDesign.PracticeSurface,
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10),
            Padding = new Thickness(12, 16, 12, 14), MinHeight = 204,
            Child = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    visualStage,
                    new TextBlock
                    {
                        Text = "Vila här för att prova", FontSize = 15, FontWeight = FontWeights.SemiBold,
                        Foreground = SoftKeyPopupDesign.ActionText, HorizontalAlignment = HorizontalAlignment.Center
                    },
                    previewSummary
                }
            }
        };

        calibrate = BuildCalibrateButton();

        cancel = SoftKeyButtonDesign.Action("Avbryt");
        apply = SoftKeyButtonDesign.Apply();
        ok = SoftKeyButtonDesign.Action("OK", primary: true);

        var masterCard = BuildMasterCard();
        var tuningCard = BuildTuningCard();
        var leftStack = new StackPanel { Children = { masterCard, tuningCard } };
        leftScroll = new ScrollViewer
        {
            Content = leftStack, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };

        var rightCard = BuildRightStudioCard();

        studioGrid = new Grid
        {
            Margin = new Thickness(16, 14, 16, 14), Width = 720,
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(362) },
                new ColumnDefinition { Width = new GridLength(12) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
            }
        };
        Grid.SetColumn(leftScroll, 0);
        Grid.SetColumn(rightCard, 2);
        studioGrid.Children.Add(leftScroll);
        studioGrid.Children.Add(rightCard);

        var body = new StackPanel { Children = { studioGrid, saveError, BuildFooter() } };

        var titleIcon = new Viewbox
        {
            Width = 16, Height = 16, Stretch = Stretch.Uniform,
            Child = DragKeyButton.CreateSymbol(DragKeySymbol.AutoClick)
        };
        Content = SoftKeyPopupDesign.Frame("Autoklick", body, CloseDialog, DragMove, titleIcon);
        SoftKeyPopupDesign.ConfigureWindow(this, available =>
        {
            double width = Math.Clamp(available.Width - 40, 640, 720);
            studioGrid.Width = width;
            studioGrid.ColumnDefinitions[0].Width = new GridLength(Math.Round(width * 0.505));
            leftScroll.MaxHeight = Math.Max(260, available.Height - 135);
        });
        SoftKeyPopupDesign.KeepResizeInWorkArea(this);

        WireEvents();
        Reload();
        Loaded += (_, _) =>
        {
            Select(dwell);
            dwell.SelectAll();
        };
        Closed += (_, _) =>
        {
            calibration?.Close();
            calibration = null;
        };
    }

    Border BuildMasterCard()
    {
        var bottomRow = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = GridLength.Auto },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
            }
        };
        var divider = new Border
        {
            Width = 1, Background = SoftKeyPopupDesign.Border, Opacity = 0.65,
            Margin = new Thickness(6, 3, 6, 3), IsHitTestVisible = false
        };
        Grid.SetColumn(repeat, 0);
        Grid.SetColumn(divider, 1);
        Grid.SetColumn(enableMotionFilter, 2);
        bottomRow.Children.Add(repeat);
        bottomRow.Children.Add(divider);
        bottomRow.Children.Add(enableMotionFilter);

        return StudioCard(new Thickness(14, 11, 14, 10), new Thickness(0, 0, 0, 10),
            new StackPanel { Children = { autoClick, SoftKeyPopupDesign.Separator(new Thickness(0, 8, 0, 7)), bottomRow } });
    }

    Border BuildTuningCard()
    {
        var dwellHeader = new DockPanel();
        DockPanel.SetDock(dwellPill, Dock.Right);
        dwellHeader.Children.Add(dwellPill);
        dwellHeader.Children.Add(new TextBlock
        {
            Text = "Tid före klick", FontSize = 13, FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.PrimaryText, VerticalAlignment = VerticalAlignment.Center
        });

        var dwellRail = SliderRail(dwellSlider, dwellStepDown, dwellStepUp);
        var dwellPresetRow = PresetGrid(dwellPresets.Select(p => p.Button));

        var jitterHeader = new DockPanel();
        DockPanel.SetDock(jitterPill, Dock.Right);
        jitterHeader.Children.Add(jitterPill);
        jitterHeader.Children.Add(new TextBlock
        {
            Text = "Rörelsetolerans", FontSize = 13, FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.PrimaryText, VerticalAlignment = VerticalAlignment.Center
        });

        var jitterRail = SliderRail(jitterSlider, jitterStepDown, jitterStepUp);
        var jitterPresetRow = PresetGrid(jitterPresets.Select(p => p.Button));

        return StudioCard(new Thickness(14, 12, 14, 12), new Thickness(0),
            new StackPanel
            {
                Children =
                {
                    dwellHeader, dwellRail, dwellPresetRow, dwellError,
                    SoftKeyPopupDesign.Separator(new Thickness(0, 12, 0, 11)),
                    jitterHeader, jitterRail, jitterPresetRow, jitterError,
                    advancedMotion
                }
            });
    }

    StackPanel BuildAdvancedMotionPanel()
    {
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        DockPanel.SetDock(resetMotion, Dock.Right);
        header.Children.Add(resetMotion);
        header.Children.Add(new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0),
            Children =
            {
                new TextBlock { Text = "Finjustering av rörelsefilter", FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.PrimaryText },
                new TextBlock { Text = "Dämpar skakningar utan att fördröja avsiktlig flytt.", FontSize = 11, Foreground = SoftKeyPopupDesign.SecondaryText, TextWrapping = TextWrapping.Wrap }
            }
        });

        var grid = new UniformGrid { Columns = 2 };
        grid.Children.Add(MotionFieldCard("Senaste flytt", "px", recentDistance, new Thickness(0, 0, 5, 6)));
        grid.Children.Add(MotionFieldCard("Tidsfönster", "ms", recentPeriod, new Thickness(5, 0, 0, 6)));
        grid.Children.Add(MotionFieldCard("Riktningsflytt", "px", directionalDistance, new Thickness(0, 0, 5, 0)));
        grid.Children.Add(MotionFieldCard("Pausgräns", "ms", directionalGap, new Thickness(5, 0, 0, 0)));

        return new StackPanel
        {
            Visibility = Visibility.Collapsed,
            Children =
            {
                SoftKeyPopupDesign.Separator(new Thickness(0, 12, 0, 10)),
                header,
                grid,
                motionError
            }
        };
    }

    Border BuildRightStudioCard()
    {
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        DockPanel.SetDock(stageBadge, Dock.Right);
        header.Children.Add(stageBadge);
        header.Children.Add(new TextBlock
        {
            Text = "Testyta live", FontSize = 13.5, FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.PrimaryText, VerticalAlignment = VerticalAlignment.Center
        });

        var caption = new TextBlock
        {
            Text = "Kör ett kort test som föreslår bästa värden.",
            FontSize = 11, Foreground = SoftKeyPopupDesign.SecondaryText,
            HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0)
        };

        var layout = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) },
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = GridLength.Auto }
            }
        };
        Grid.SetRow(header, 0);
        Grid.SetRow(preview, 1);
        Grid.SetRow(calibrate, 2);
        Grid.SetRow(caption, 3);
        layout.Children.Add(header);
        layout.Children.Add(preview);
        layout.Children.Add(calibrate);
        layout.Children.Add(caption);

        return new Border
        {
            Background = SoftKeyPopupDesign.CardSurface, BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12),
            Padding = new Thickness(14, 12, 14, 12), VerticalAlignment = VerticalAlignment.Stretch,
            Child = layout
        };
    }

    Border BuildFooter()
    {
        var buttons = SoftKeyButtonDesign.Row(cancel, apply, ok);
        buttons.Margin = new Thickness(0);
        DockPanel.SetDock(buttons, Dock.Right);

        var bar = new DockPanel { LastChildFill = false };
        bar.Children.Add(buttons);

        if (shareTiming != null)
        {
            var lockIcon = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 4,7 V 5 A 3,3 0 0 1 10,5 V 7 M 2.5,7 H 11.5 A 1,1 0 0 1 12.5,8 V 13 A 1,1 0 0 1 11.5,14 H 2.5 A 1,1 0 0 1 1.5,13 V 8 A 1,1 0 0 1 2.5,7 Z"),
                Stroke = SoftKeyPopupDesign.SecondaryText, StrokeThickness = 1.3,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
                Width = 14, Height = 14, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 7, 0), IsHitTestVisible = false
            };
            var syncNote = new StackPanel
            {
                Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    lockIcon,
                    new TextBlock
                    {
                        Text = SignInSyncMessage, FontSize = 11.5,
                        Foreground = SoftKeyPopupDesign.SecondaryText, VerticalAlignment = VerticalAlignment.Center
                    }
                }
            };
            DockPanel.SetDock(syncNote, Dock.Left);
            bar.Children.Add(syncNote);
        }

        return new Border
        {
            Background = SoftKeyPopupDesign.DialogFooter,
            BorderBrush = SoftKeyPopupDesign.Border,
            BorderThickness = new Thickness(0, 1, 0, 0),
            CornerRadius = new CornerRadius(0, 0, SoftKeyPopupDesign.CardCornerRadius, SoftKeyPopupDesign.CardCornerRadius),
            Padding = new Thickness(16, 10, 16, 10),
            Child = bar
        };
    }

    static Border StudioCard(Thickness padding, Thickness margin, UIElement child) => new()
    {
        Background = SoftKeyPopupDesign.CardSurface, BorderBrush = SoftKeyPopupDesign.CardBorder,
        BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12),
        Padding = padding, Margin = margin, Child = child
    };

    static UIElement MasterToggleContent()
    {
        var icon = new Viewbox
        {
            Width = 20, Height = 20, Stretch = Stretch.Uniform,
            Child = DragKeyButton.CreateSymbol(DragKeySymbol.AutoClick)
        };
        var tile = new Border
        {
            Width = 38, Height = 38, CornerRadius = new CornerRadius(9),
            Background = SoftKeyPopupDesign.FieldSelected, Margin = new Thickness(0, 0, 11, 0),
            VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false, Child = icon
        };
        DockPanel.SetDock(tile, Dock.Left);

        var text = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock { Text = "Aktivera autoklick", FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.PrimaryText },
                new TextBlock { Text = "Klicka automatiskt när pekaren vilar", FontSize = 11.5, Foreground = SoftKeyPopupDesign.SecondaryText, Margin = new Thickness(0, 1, 0, 0) }
            }
        };
        return new DockPanel { Children = { tile, text } };
    }

    static UIElement CompactToggleContent(string title, TextBlock status) => new StackPanel
    {
        VerticalAlignment = VerticalAlignment.Center,
        Children =
        {
            new TextBlock { Text = title, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.PrimaryText },
            status
        }
    };

    static TextBlock StatusSubLabel(string text) => new()
    {
        Text = text, FontSize = 11, Foreground = SoftKeyPopupDesign.SecondaryText, Margin = new Thickness(0, 1, 0, 0)
    };

    static DockPanel SliderRail(Slider slider, Button down, Button up)
    {
        var rail = new DockPanel { Margin = new Thickness(0, 7, 0, 7) };
        DockPanel.SetDock(down, Dock.Left);
        DockPanel.SetDock(up, Dock.Right);
        rail.Children.Add(down);
        rail.Children.Add(up);
        slider.Margin = new Thickness(8, 0, 8, 0);
        rail.Children.Add(slider);
        return rail;
    }

    static UniformGrid PresetGrid(IEnumerable<Button> buttons)
    {
        var list = buttons.ToArray();
        var grid = new UniformGrid { Columns = list.Length };
        for (int i = 0; i < list.Length; i++)
        {
            list[i].Margin = new Thickness(i == 0 ? 0 : 4, 0, i == list.Length - 1 ? 0 : 4, 0);
            grid.Children.Add(list[i]);
        }
        return grid;
    }

    static Button CreatePresetPill(string label, Action onClick)
    {
        var button = new Button
        {
            Content = label, Height = 32, FontSize = 12, Padding = new Thickness(6, 2, 6, 2),
            Background = PresetIdleSurface, Foreground = SoftKeyPopupDesign.PrimaryText,
            BorderBrush = SoftKeyPopupDesign.CardBorder, BorderThickness = new Thickness(1),
            FocusVisualStyle = null, Template = SoftKeyButtonDesign.ButtonTemplate(8)
        };
        button.MouseEnter += (_, _) =>
        {
            bool active = Equals(button.Tag, true);
            SoftKeyHoverTransition.Apply(button, Control.BackgroundProperty,
                active ? SoftKeyPopupDesign.FieldSelected : SoftKeyPopupDesign.CardHoverSurface);
            SoftKeyHoverTransition.Apply(button, Control.BorderBrushProperty,
                active ? SoftKeyPopupDesign.Accent : SoftKeyPopupDesign.CardHoverBorder);
        };
        button.MouseLeave += (_, _) =>
        {
            bool active = Equals(button.Tag, true);
            SoftKeyHoverTransition.Apply(button, Control.BackgroundProperty,
                active ? SoftKeyPopupDesign.FieldSelected : PresetIdleSurface);
            SoftKeyHoverTransition.Apply(button, Control.BorderBrushProperty,
                active ? SoftKeyPopupDesign.Accent : SoftKeyPopupDesign.CardBorder);
        };
        button.PreviewMouseLeftButtonDown += (_, _) => button.Background = SoftKeyPopupDesign.ActionPressed;
        button.PreviewMouseLeftButtonUp += (_, _) =>
        {
            bool active = Equals(button.Tag, true);
            button.Background = active ? SoftKeyPopupDesign.FieldSelected : PresetIdleSurface;
        };
        button.Click += (_, _) => onClick();
        return button;
    }

    TextBox CreateNumberBox(int maxLength, double minWidth, string accessibleName)
    {
        var box = new TextBox
        {
            MaxLength = maxLength, MinWidth = minWidth, BorderThickness = new Thickness(0),
            Background = Brushes.Transparent, Padding = new Thickness(0),
            FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.Accent,
            TextAlignment = TextAlignment.Right, VerticalContentAlignment = VerticalAlignment.Center,
            HorizontalContentAlignment = HorizontalAlignment.Right, IsInactiveSelectionHighlightEnabled = true
        };
        AutomationProperties.SetName(box, accessibleName);
        return box;
    }

    Border WrapUnitPill(TextBox box, string unit)
    {
        box.MinWidth = 0;
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            Children =
            {
                box,
                new TextBlock
                {
                    Text = " " + unit, FontSize = 14, FontWeight = FontWeights.SemiBold,
                    Foreground = SoftKeyPopupDesign.Accent, VerticalAlignment = VerticalAlignment.Center,
                    IsHitTestVisible = false
                }
            }
        };
        var pill = new Border
        {
            Background = Brushes.Transparent, BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8),
            Padding = new Thickness(9, 3, 9, 3), MinWidth = 76, Cursor = Cursors.IBeam, Child = row
        };
        pill.MouseLeftButtonDown += (_, _) =>
        {
            Select(box);
            box.Focus();
        };
        boxFrames[box] = pill;
        return pill;
    }

    TextBox CreateMotionBox(int maxLength, string accessibleName)
    {
        var box = new TextBox
        {
            MaxLength = maxLength, MinWidth = 36, BorderThickness = new Thickness(0),
            Background = Brushes.Transparent, Padding = new Thickness(0),
            FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.PrimaryText,
            TextAlignment = TextAlignment.Right, VerticalContentAlignment = VerticalAlignment.Center,
            IsInactiveSelectionHighlightEnabled = true
        };
        AutomationProperties.SetName(box, accessibleName);
        return box;
    }

    Border MotionFieldCard(string label, string unit, TextBox box, Thickness margin)
    {
        var unitText = new TextBlock
        {
            Text = unit, FontSize = 11.5, Foreground = SoftKeyPopupDesign.SecondaryText,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 0, 0),
            IsHitTestVisible = false
        };
        DockPanel.SetDock(unitText, Dock.Right);
        DockPanel.SetDock(box, Dock.Right);
        var inner = new DockPanel
        {
            Children =
            {
                unitText,
                box,
                new TextBlock
                {
                    Text = label, FontSize = 11.5, Foreground = SoftKeyPopupDesign.SecondaryText,
                    VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false
                }
            }
        };
        var border = new Border
        {
            Background = SoftKeyKeyDesign.WindowSurface, BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8),
            Padding = new Thickness(8, 5, 8, 5), Margin = margin, Cursor = Cursors.IBeam,
            Child = inner
        };
        border.MouseLeftButtonDown += (_, _) =>
        {
            Select(box);
            box.Focus();
        };
        boxFrames[box] = border;
        return border;
    }

    static Canvas BuildPadCenterIcon()
    {
        var canvas = new Canvas { Width = 28, Height = 28 };
        canvas.Children.Add(new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M 14,3 A 11,11 0 1 1 3,14 A 11,11 0 0 1 14,3 M 14,1 V 6 M 14,22 V 27 M 1,14 H 6 M 22,14 H 27"),
            Stroke = SoftKeyPopupDesign.Accent, StrokeThickness = 1.6, Opacity = 0.72,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
        });
        canvas.Children.Add(new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M 13,12 L 15.5,24 L 18.2,20.2 L 22.8,21.4 Z"),
            Fill = SoftKeyPopupDesign.Accent, Stroke = SoftKeyPopupDesign.CardSurface,
            StrokeThickness = 1, StrokeLineJoin = PenLineJoin.Round
        });
        return canvas;
    }

    Button BuildCalibrateButton()
    {
        var button = SoftKeyButtonDesign.Action("Kalibrera HeadMouse", contentAlignment: HorizontalAlignment.Stretch);
        button.Width = double.NaN;
        button.MinHeight = 44;
        button.Height = 44;
        button.Margin = new Thickness(0, 12, 0, 0);
        button.Padding = new Thickness(12, 0, 12, 0);
        button.HorizontalContentAlignment = HorizontalAlignment.Stretch;

        var icon = new Viewbox
        {
            Width = 18, Height = 18, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center,
            Child = DragKeyButton.CreateSymbol(DragKeySymbol.AutoClick)
        };
        var chevron = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M 1,1 L 6,6 L 1,11"), Stroke = SoftKeyPopupDesign.SecondaryText,
            StrokeThickness = 1.8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false
        };
        DockPanel.SetDock(icon, Dock.Left);
        DockPanel.SetDock(chevron, Dock.Right);

        var title = new TextBlock
        {
            Text = "Kalibrera HeadMouse", FontSize = 13.5, FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.PrimaryText, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 0, 8, 0)
        };
        button.Content = new DockPanel { Children = { icon, chevron, title } };
        AutomationProperties.SetName(button, "Kalibrera HeadMouse");
        return button;
    }

    static TextBlock CreateErrorText() => new()
    {
        Foreground = SoftKeyPopupDesign.ErrorText, FontSize = 11.5, TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 5, 0, 0), Visibility = Visibility.Collapsed
    };

    void WireEvents()
    {
        autoClick.Checked += OnOptionChanged;
        autoClick.Unchecked += OnOptionChanged;
        repeat.Checked += OnOptionChanged;
        repeat.Unchecked += OnOptionChanged;
        enableMotionFilter.Checked += (_, _) => OnMotionToggleChanged();
        enableMotionFilter.Unchecked += (_, _) => OnMotionToggleChanged();

        dwellSlider.ValueChanged += (_, _) =>
        {
            if (syncingUi) return;
            SetDwellValue((int)Math.Round(dwellSlider.Value));
        };
        jitterSlider.ValueChanged += (_, _) =>
        {
            if (syncingUi) return;
            SetJitterValue((int)Math.Round(jitterSlider.Value));
        };

        WireNumberBox(dwell, OnDwellTextChanged);
        WireNumberBox(jitter, OnJitterTextChanged);
        WireNumberBox(recentDistance, OnMotionTextChanged);
        WireNumberBox(recentPeriod, OnMotionTextChanged);
        WireNumberBox(directionalDistance, OnMotionTextChanged);
        WireNumberBox(directionalGap, OnMotionTextChanged);

        resetMotion.Click += (_, _) => ResetMotionToBaseline();
        calibrate.Click += (_, _) => OpenCalibration();
        cancel.Click += (_, _) => CloseDialog();
        apply.Click += async (_, _) => await ApplyAsync(false);
        ok.Click += async (_, _) => await ApplyAsync(true);
    }

    void OnWindowPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source)
        {
            Select(null);
            return;
        }
        for (DependencyObject node = source; node != null;)
        {
            if (node is TextBox box && boxFrames.ContainsKey(box)) return;
            if (node is Border border && boxFrames.ContainsValue(border)) return;
            node = node is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(node)
                : LogicalTreeHelper.GetParent(node);
        }
        Select(null);
    }

    void WireNumberBox(TextBox box, Action onTextChanged)
    {
        box.PreviewTextInput += (_, e) => e.Handled = !e.Text.All(char.IsDigit);
        DataObject.AddPastingHandler(box, (_, e) => e.CancelCommand());
        box.GotKeyboardFocus += (_, _) => Select(box);
        box.PreviewMouseLeftButtonDown += (_, _) => Select(box);
        box.TextChanged += (_, _) => onTextChanged();
    }

    void OnOptionChanged(object sender, RoutedEventArgs e)
    {
        if (syncingUi) return;
        UpdateToggleSubLabels();
        UpdateApplyState();
    }

    void OnMotionToggleChanged()
    {
        if (syncingUi) return;
        bool on = enableMotionFilter.IsChecked == true;
        if (on && string.IsNullOrWhiteSpace(recentDistance.Text))
            SetMotionBoxes(rememberedCustomMotion);
        advancedMotion.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        motionError.Visibility = Visibility.Collapsed;
        UpdateToggleSubLabels();
        ResetPreviewTracker();
        UpdatePreviewPresentation();
        UpdateApplyState();
        KeyAvailabilityChanged?.Invoke();
    }

    void OnDwellTextChanged()
    {
        if (syncingUi) return;
        hasInvalidDwell = false;
        dwellError.Visibility = Visibility.Collapsed;
        if (TryParseDwell(out int ms))
        {
            syncingUi = true;
            dwellSlider.Value = Math.Clamp(ms, DwellSliderMin, DwellSliderMax);
            syncingUi = false;
        }
        ResetPreviewTracker();
        UpdateTuningVisuals();
        UpdateApplyState();
    }

    void OnJitterTextChanged()
    {
        if (syncingUi) return;
        hasInvalidJitter = false;
        jitterError.Visibility = Visibility.Collapsed;
        if (TryParseJitter(out int px))
        {
            syncingUi = true;
            jitterSlider.Value = Math.Clamp(px, JitterSliderMin, JitterSliderMax);
            syncingUi = false;
        }
        ResetPreviewTracker();
        UpdateTuningVisuals();
        UpdateApplyState();
    }

    void OnMotionTextChanged()
    {
        if (syncingUi) return;
        motionError.Visibility = Visibility.Collapsed;
        if (TryParseMotion(out var tuning)) rememberedCustomMotion = tuning;
        ResetPreviewTracker();
        UpdateApplyState();
    }

    void ResetMotionToBaseline()
    {
        rememberedCustomMotion = DwellMotionTuning.Standard;
        syncingUi = true;
        SetMotionBoxes(DwellMotionTuning.Standard);
        syncingUi = false;
        motionError.Visibility = Visibility.Collapsed;
        ResetPreviewTracker();
        UpdateApplyState();
    }

    void SetDwellValue(int value)
    {
        int clamped = Math.Clamp(value, Settings.MinDwellMs, Settings.MaxDwellMs);
        syncingUi = true;
        dwell.Text = clamped.ToString(CultureInfo.InvariantCulture);
        dwell.CaretIndex = dwell.Text.Length;
        dwellSlider.Value = Math.Clamp(clamped, DwellSliderMin, DwellSliderMax);
        syncingUi = false;
        hasInvalidDwell = false;
        dwellError.Visibility = Visibility.Collapsed;
        ResetPreviewTracker();
        UpdateTuningVisuals();
        UpdateApplyState();
    }

    void SetJitterValue(int value)
    {
        int clamped = Math.Clamp(value, Settings.MinJitterPx, Settings.MaxJitterPx);
        syncingUi = true;
        jitter.Text = clamped.ToString(CultureInfo.InvariantCulture);
        jitter.CaretIndex = jitter.Text.Length;
        jitterSlider.Value = Math.Clamp(clamped, JitterSliderMin, JitterSliderMax);
        syncingUi = false;
        hasInvalidJitter = false;
        jitterError.Visibility = Visibility.Collapsed;
        ResetPreviewTracker();
        UpdateTuningVisuals();
        UpdateApplyState();
    }

    void StepNumber(TextBox target, int step, int direction, int min, int max)
    {
        int current = target == dwell
            ? (TryParseDwell(out int ms) ? ms : (int)Math.Round(dwellSlider.Value))
            : (TryParseJitter(out int px) ? px : (int)Math.Round(jitterSlider.Value));
        int next = Math.Clamp(current + direction * step, min, max);
        if (target == dwell) SetDwellValue(next);
        else SetJitterValue(next);
    }

    void SetMotionBoxes(DwellMotionTuning tuning)
    {
        recentDistance.Text = tuning.RecentDistancePx.ToString(CultureInfo.InvariantCulture);
        recentPeriod.Text = tuning.RecentPeriodMs.ToString(CultureInfo.InvariantCulture);
        directionalDistance.Text = tuning.DirectionalDistancePx.ToString(CultureInfo.InvariantCulture);
        directionalGap.Text = tuning.DirectionalGapMs.ToString(CultureInfo.InvariantCulture);
    }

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
        if (enableMotionFilter.IsChecked != true)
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

    static bool TrySettingValue(TextBox field, int min, int max, out int value) =>
        int.TryParse(field.Text, NumberStyles.None, CultureInfo.InvariantCulture, out value)
        && value >= min && value <= max;

    public void Reload()
    {
        syncingUi = true;
        autoClick.IsChecked = cfg.AutoClick;
        repeat.IsChecked = cfg.Repeat;
        bool filterOn = cfg.MotionFilter != DwellMotionFilter.Off;
        enableMotionFilter.IsChecked = filterOn;
        advancedMotion.Visibility = filterOn ? Visibility.Visible : Visibility.Collapsed;

        rememberedCustomMotion = EffectiveTuning(cfg);
        SetMotionBoxes(rememberedCustomMotion);

        dwell.Text = cfg.DwellMs.ToString(CultureInfo.InvariantCulture);
        dwellSlider.Value = Math.Clamp(cfg.DwellMs, DwellSliderMin, DwellSliderMax);
        jitter.Text = cfg.JitterPx.ToString(CultureInfo.InvariantCulture);
        jitterSlider.Value = Math.Clamp(cfg.JitterPx, JitterSliderMin, JitterSliderMax);
        syncingUi = false;

        hasInvalidDwell = false;
        hasInvalidJitter = false;
        dwellError.Visibility = Visibility.Collapsed;
        jitterError.Visibility = Visibility.Collapsed;
        motionError.Visibility = Visibility.Collapsed;
        saveError.Visibility = Visibility.Collapsed;

        UpdateToggleSubLabels();
        UpdateTuningVisuals();
        ResetPreviewTracker();
        UpdateApplyState();
    }

    public void RefreshAutoClickState()
    {
        if (autoClick.IsChecked == cfg.AutoClick) return;
        syncingUi = true;
        autoClick.IsChecked = cfg.AutoClick;
        syncingUi = false;
        UpdateApplyState();
    }

    void UpdateToggleSubLabels()
    {
        repeatStatus.Text = repeat.IsChecked == true ? "På" : "Av";
        motionStatus.Text = enableMotionFilter.IsChecked == true ? "Aktivt" : "Av";
    }

    void UpdateTuningVisuals()
    {
        bool validDwell = TryParseDwell(out int ms);
        bool validJitter = TryParseJitter(out int px);

        dwellStepDown.IsEnabled = !validDwell || ms > Settings.MinDwellMs;
        dwellStepUp.IsEnabled = !validDwell || ms < Settings.MaxDwellMs;
        dwellStepDown.Opacity = dwellStepDown.IsEnabled ? 1 : 0.45;
        dwellStepUp.Opacity = dwellStepUp.IsEnabled ? 1 : 0.45;

        jitterStepDown.IsEnabled = !validJitter || px > Settings.MinJitterPx;
        jitterStepUp.IsEnabled = !validJitter || px < Settings.MaxJitterPx;
        jitterStepDown.Opacity = jitterStepDown.IsEnabled ? 1 : 0.45;
        jitterStepUp.Opacity = jitterStepUp.IsEnabled ? 1 : 0.45;

        StylePresetRow(dwellPresets, validDwell ? ms : -1);
        StylePresetRow(jitterPresets, validJitter ? px : -1);

        int visualJitter = validJitter ? px : cfg.JitterPx;
        double side = Math.Clamp(64 + visualJitter * 1.4, 72, 162);
        jitterBoxRect.Width = side;
        jitterBoxRect.Height = side;
        jitterBoxLabel.Text = $"±{visualJitter} px";

        UpdatePreviewPresentation();
    }

    static void StylePresetRow((Button Button, int Value)[] presets, int activeValue)
    {
        foreach (var (button, value) in presets)
        {
            bool active = value == activeValue;
            button.Tag = active;
            button.Background = active ? SoftKeyPopupDesign.FieldSelected : PresetIdleSurface;
            button.BorderBrush = active ? SoftKeyPopupDesign.Accent : SoftKeyPopupDesign.CardBorder;
            button.Foreground = active ? SoftKeyPopupDesign.Accent : SoftKeyPopupDesign.PrimaryText;
            button.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
        }
    }

    void UpdatePreviewPresentation()
    {
        bool validDwell = TryParseDwell(out int ms);
        bool validJitter = TryParseJitter(out int px);
        bool filterOn = enableMotionFilter.IsChecked == true;
        bool validMotion = !filterOn || TryParseMotion(out _);

        int showMs = validDwell ? ms : cfg.DwellMs;
        int showPx = validJitter ? px : cfg.JitterPx;
        string filterLabel = filterOn ? "Filter aktivt" : "Filter av";
        previewSummary.Text = $"{showMs} ms  ·  ±{showPx} px  ·  {filterLabel}";

        if (!validDwell || !validJitter || !validMotion)
        {
            SetStageBadge("Justera", SoftKeyPopupDesign.ErrorSurface, SoftKeyPopupDesign.ErrorBorder, SoftKeyPopupDesign.ErrorText);
            jitterBoxRect.Stroke = SoftKeyPopupDesign.ControlOutline;
        }
        else if (previewProgress >= 1)
        {
            SetStageBadge("✓ Klick!", DoneBadgeBg, DoneBadgeBorder, DoneBadgeText);
            jitterBoxRect.Stroke = DoneBadgeBorder;
        }
        else if (previewProgress > 0)
        {
            SetStageBadge("Mäter…", SoftKeyPopupDesign.FieldSelected, SoftKeyPopupDesign.ActionBorder, SoftKeyPopupDesign.Accent);
            jitterBoxRect.Stroke = SoftKeyPopupDesign.Accent;
        }
        else
        {
            SetStageBadge("Redo", ReadyBadgeBg, ReadyBadgeBorder, ReadyBadgeText);
            jitterBoxRect.Stroke = SoftKeyPopupDesign.ControlOutline;
        }
    }

    void SetStageBadge(string text, Brush bg, Brush border, Brush fg)
    {
        stageBadgeText.Text = text;
        stageBadgeText.Foreground = fg;
        stageBadge.Background = bg;
        stageBadge.BorderBrush = border;
    }

    void Select(TextBox box)
    {
        selected = box;
        if (box != null && box.IsVisible)
        {
            box.CaretIndex = Math.Clamp(box.CaretIndex, 0, box.Text.Length);
        }
        RefreshBoxHighlights();
        KeyAvailabilityChanged?.Invoke();
    }

    void RefreshBoxHighlights()
    {
        foreach (var (box, border) in boxFrames)
        {
            bool isSelected = ReferenceEquals(box, selected);
            bool hasError = (box == dwell && hasInvalidDwell)
                || (box == jitter && hasInvalidJitter)
                || (box != dwell && box != jitter && motionError.IsVisible);
            border.BorderBrush = hasError
                ? SoftKeyPopupDesign.ErrorBorder
                : isSelected
                    ? SoftKeyPopupDesign.Accent
                    : box == dwell || box == jitter
                        ? Brushes.Transparent
                        : SoftKeyPopupDesign.CardBorder;
            border.Background = hasError ? SoftKeyPopupDesign.ErrorSurface
                : isSelected ? SoftKeyPopupDesign.FieldSelected
                : box == dwell || box == jitter ? Brushes.Transparent : SoftKeyKeyDesign.WindowSurface;
        }
    }

    public bool IsChordModifierSelected(KeyDef key) => chordModifiers.Contains(key);

    public bool CanUseKey(KeyDef k)
    {
        if (k == null || saving || calibration != null) return false;
        if (k.Label is "Ctl" or "Alt" or "PrtScr" or "Enter" or "Esc" || SecureAttention.IsChord(k, chordModifiers)) return true;
        return selected != null && selected.IsVisible
            && (k.Label is "BkSp" or "Del" or "←" or "→" or "Hme" or "End" || IsDigitKey(k));
    }

    public bool TryType(KeyDef k, Action requestSecureAttention = null)
    {
        if (k == null || saving || calibration != null) return true;
        if (k.Label == "PrtScr") return false;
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
        if (secureAttention)
        {
            requestSecureAttention?.Invoke();
            return true;
        }
        if (k.Label == "Enter")
        {
            _ = ApplyAsync(true);
            return true;
        }
        if (k.Label == "Esc")
        {
            CloseDialog();
            return true;
        }
        if (selected == null || !selected.IsVisible) return true;
        string l = k.Label;
        if (IsDigitKey(k)) InsertDigit(l);
        else if (l == "BkSp") BackspaceSelected();
        else if (l == "Del") DeleteSelected();
        else if (l == "←") selected.CaretIndex = Math.Max(0, selected.CaretIndex - 1);
        else if (l == "→") selected.CaretIndex = Math.Min(selected.Text.Length, selected.CaretIndex + 1);
        else if (l == "Hme") selected.CaretIndex = 0;
        else if (l == "End") selected.CaretIndex = selected.Text.Length;
        return true;
    }

    static bool IsDigitKey(KeyDef k) =>
        k.Label is { Length: 1 } label && char.IsAsciiDigit(label[0]);

    void InsertDigit(string digit)
    {
        if (selected == null) return;
        string current = selected.Text ?? "";
        int start = selected.SelectionStart;
        int length = selected.SelectionLength;
        string withoutSelection = current.Remove(start, length);
        if (withoutSelection.Length + digit.Length > selected.MaxLength) return;
        selected.Text = withoutSelection.Insert(start, digit);
        selected.SelectionLength = 0;
        selected.CaretIndex = Math.Min(selected.Text.Length, start + digit.Length);
    }

    void BackspaceSelected()
    {
        if (selected == null) return;
        string current = selected.Text ?? "";
        int start = selected.SelectionStart;
        int length = selected.SelectionLength;
        if (length > 0)
        {
            selected.Text = current.Remove(start, length);
            selected.SelectionLength = 0;
            selected.CaretIndex = start;
            return;
        }
        if (start <= 0) return;
        selected.Text = current.Remove(start - 1, 1);
        selected.CaretIndex = start - 1;
    }

    void DeleteSelected()
    {
        if (selected == null) return;
        string current = selected.Text ?? "";
        int start = selected.SelectionStart;
        int length = selected.SelectionLength;
        if (length > 0)
        {
            selected.Text = current.Remove(start, length);
            selected.SelectionLength = 0;
            selected.CaretIndex = start;
            return;
        }
        if (start >= current.Length) return;
        selected.Text = current.Remove(start, 1);
        selected.CaretIndex = start;
    }

    bool TryParseDwell(out int ms) =>
        int.TryParse(dwell.Text, NumberStyles.None, CultureInfo.InvariantCulture, out ms)
        && ms is >= Settings.MinDwellMs and <= Settings.MaxDwellMs;

    bool TryParseJitter(out int px) =>
        int.TryParse(jitter.Text, NumberStyles.None, CultureInfo.InvariantCulture, out px)
        && px is >= Settings.MinJitterPx and <= Settings.MaxJitterPx;

    bool TryParseMotion(out DwellMotionTuning tuning)
    {
        tuning = default;
        if (!int.TryParse(recentDistance.Text, NumberStyles.None, CultureInfo.InvariantCulture, out int rd)
            || !int.TryParse(recentPeriod.Text, NumberStyles.None, CultureInfo.InvariantCulture, out int rp)
            || !int.TryParse(directionalDistance.Text, NumberStyles.None, CultureInfo.InvariantCulture, out int dd)
            || !int.TryParse(directionalGap.Text, NumberStyles.None, CultureInfo.InvariantCulture, out int dg))
            return false;
        var candidate = new DwellMotionTuning(rd, rp, dd, dg);
        if (!candidate.IsValid) return false;
        tuning = candidate;
        return true;
    }

    bool HasChanges() => signInTimingPending
        || (autoClick.IsChecked == true) != cfg.AutoClick
        || (repeat.IsChecked == true) != cfg.Repeat
        || !TryParseDwell(out int ms) || ms != cfg.DwellMs
        || !TryParseJitter(out int px) || px != cfg.JitterPx
        || !TryReadMotion(out var filter, out var tuning, out _)
        || (filter, tuning) != StoredMotionChoice(cfg);

    void UpdateApplyState() => SoftKeyButtonDesign.SetApplyState(apply, HasChanges(), saving);

    bool Apply()
    {
        bool okDwell = TryParseDwell(out int ms);
        bool okJitter = TryParseJitter(out int px);
        hasInvalidDwell = !okDwell;
        hasInvalidJitter = !okJitter;

        dwellError.Text = okDwell ? "" : $"Ange ett heltal mellan {Settings.MinDwellMs} och {Settings.MaxDwellMs} ms.";
        dwellError.Visibility = okDwell ? Visibility.Collapsed : Visibility.Visible;

        jitterError.Text = okJitter ? "" : $"Ange ett heltal mellan {Settings.MinJitterPx} och {Settings.MaxJitterPx} px.";
        jitterError.Visibility = okJitter ? Visibility.Collapsed : Visibility.Visible;

        if (!okDwell || !okJitter)
        {
            motionError.Visibility = Visibility.Collapsed;
            RefreshBoxHighlights();
            TextBox focusBox = okDwell ? jitter : dwell;
            Select(focusBox);
            focusBox.SelectAll();
            return false;
        }

        if (!TryReadMotion(out var filter, out var tuning, out var invalid))
        {
            motionError.Text = $"Ange ett värde i intervallet vid {AutomationProperties.GetName(invalid).ToLowerInvariant()}.";
            motionError.Visibility = Visibility.Visible;
            RefreshBoxHighlights();
            invalid.BringIntoView();
            Select(invalid);
            invalid.SelectAll();
            return false;
        }

        motionError.Visibility = Visibility.Collapsed;
        RefreshBoxHighlights();

        var previous = (cfg.AutoClick, cfg.DwellMs, cfg.JitterPx, cfg.Repeat, cfg.MotionFilter, cfg.CustomMotion);
        cfg.AutoClick = autoClick.IsChecked == true;
        cfg.DwellMs = ms;
        cfg.JitterPx = px;
        cfg.Repeat = repeat.IsChecked == true;
        cfg.MotionFilter = filter;
        if (filter == DwellMotionFilter.Custom) cfg.CustomMotion = tuning;
        else if (filter == DwellMotionFilter.Standard) cfg.CustomMotion = null;

        if (save())
        {
            UpdateApplyState();
            return true;
        }

        (cfg.AutoClick, cfg.DwellMs, cfg.JitterPx, cfg.Repeat, cfg.MotionFilter, cfg.CustomMotion) = previous;
        UpdateApplyState();
        saveError.Text = "Kunde inte spara inställningarna. Försök igen.";
        saveError.Visibility = Visibility.Visible;
        return false;
    }

    async Task ApplyAsync(bool closeAfterSave)
    {
        if (saving) return;
        if (!HasChanges())
        {
            if (closeAfterSave) CloseDialog();
            return;
        }
        saveError.Visibility = Visibility.Collapsed;
        if (!Apply()) return;

        if (shareTiming != null)
        {
            SetBusy(true);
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
            finally
            {
                SetBusy(false);
            }
        }
        if (closeAfterSave && IsLoaded) CloseDialog();
    }

    void SetBusy(bool busy)
    {
        saving = busy;
        autoClick.IsEnabled = !busy;
        repeat.IsEnabled = !busy;
        enableMotionFilter.IsEnabled = !busy;
        advancedMotion.IsEnabled = !busy;
        dwell.IsEnabled = !busy;
        dwellSlider.IsEnabled = !busy;
        dwellStepDown.IsEnabled = !busy && (!TryParseDwell(out int ms) || ms > Settings.MinDwellMs);
        dwellStepUp.IsEnabled = !busy && (!TryParseDwell(out ms) || ms < Settings.MaxDwellMs);
        jitter.IsEnabled = !busy;
        jitterSlider.IsEnabled = !busy;
        jitterStepDown.IsEnabled = !busy && (!TryParseJitter(out int px) || px > Settings.MinJitterPx);
        jitterStepUp.IsEnabled = !busy && (!TryParseJitter(out px) || px < Settings.MaxJitterPx);
        foreach (var (button, _) in dwellPresets) button.IsEnabled = !busy;
        foreach (var (button, _) in jitterPresets) button.IsEnabled = !busy;
        calibrate.IsEnabled = !busy && TryParseDwell(out _);
        calibrate.Opacity = calibrate.IsEnabled ? 1 : 0.55;
        cancel.IsEnabled = !busy;
        ok.IsEnabled = !busy;
        UpdateApplyState();
        KeyAvailabilityChanged?.Invoke();
    }

    void ResetPreviewTracker()
    {
        previewDwell = new DwellTracker();
        if (TryReadMotion(out var filter, out var custom, out _))
            previewDwell.SetMotionFilter(filter, custom);
        ResetDwellPreview();
    }

    internal bool UpdateDwellPreview(Native.POINT point, double now)
    {
        int px = TryParseJitter(out int validPx) ? validPx : cfg.JitterPx;
        previewDwell.ObserveMovement(point.X, point.Y, px, now);
        if (!InsidePreview(point))
        {
            if (pointerInPreview) ResetDwellPreview();
            return false;
        }
        pointerInPreview = true;
        if (!TryParseDwell(out int ms) || !TryParseJitter(out _) || !TryReadMotion(out var filter, out var custom, out _))
        {
            UpdatePreviewPresentation();
            return true;
        }

        previewDwell.SetMotionFilter(filter, custom);
        if (previewDwell.Update(point.X, point.Y, DwellTarget.SoftKeyControl, now, ms, px, false))
            previewDwell.Complete(now, allowRepeat: false);

        previewProgress = previewDwell.Progress(now, ms);
        var center = new Point(RingCanvasSize / 2, RingCanvasSize / 2);
        previewArc.Data = DrawRing(center, RingRadius, previewProgress);
        bool done = previewProgress >= 1;
        previewCheck.Visibility = done ? Visibility.Visible : Visibility.Collapsed;
        previewIdleIcon.Visibility = done ? Visibility.Collapsed : Visibility.Visible;
        UpdatePreviewPresentation();
        return true;
    }

    internal void ResetDwellPreview()
    {
        calibration?.ResetPointer();
        previewDwell.Reset();
        pointerInPreview = false;
        previewProgress = 0;
        previewArc.Data = Geometry.Empty;
        previewCheck.Visibility = Visibility.Collapsed;
        previewIdleIcon.Visibility = Visibility.Visible;
        UpdatePreviewPresentation();
    }

    bool InsidePreview(Native.POINT point) =>
        PresentationSource.FromVisual(preview) is HwndSource && preview.IsVisible
        && new Rect(preview.RenderSize).Contains(preview.PointFromScreen(new Point(point.X, point.Y)));

    internal static Geometry DrawRing(Point center, double radius, double progress)
    {
        if (progress <= 0) return Geometry.Empty;
        if (progress >= 1) return new EllipseGeometry(center, radius, radius);
        double angle = progress * Math.PI * 2;
        var start = new Point(center.X, center.Y - radius);
        var end = new Point(center.X + Math.Sin(angle) * radius, center.Y - Math.Cos(angle) * radius);
        var segment = new ArcSegment(end, new Size(radius, radius), 0, progress > 0.5, SweepDirection.Clockwise, true);
        var figure = new PathFigure(start, new[] { segment }, false);
        var geometry = new PathGeometry(new[] { figure });
        geometry.Freeze();
        return geometry;
    }

    void OpenCalibration()
    {
        if (calibration is { IsVisible: true })
        {
            calibration.Activate();
            return;
        }
        int ms = TryParseDwell(out int parsedMs) ? parsedMs : cfg.DwellMs;
        int px = TryParseJitter(out int parsedPx) ? parsedPx : cfg.JitterPx;
        if (!TryReadMotion(out var filter, out var custom, out _))
        {
            filter = cfg.MotionFilter;
            custom = cfg.CustomMotion;
        }
        var current = new AutoclickTimingSettings(ms, px, filter, filter == DwellMotionFilter.Custom ? custom : null);

        calibration = new HeadMouseCalibrationWindow(current, chosen =>
        {
            syncingUi = true;
            dwell.Text = chosen.DwellMs.ToString(CultureInfo.InvariantCulture);
            dwellSlider.Value = Math.Clamp(chosen.DwellMs, DwellSliderMin, DwellSliderMax);
            jitter.Text = chosen.JitterPx.ToString(CultureInfo.InvariantCulture);
            jitterSlider.Value = Math.Clamp(chosen.JitterPx, JitterSliderMin, JitterSliderMax);
            bool filterOn = chosen.MotionFilter != DwellMotionFilter.Off;
            enableMotionFilter.IsChecked = filterOn;
            advancedMotion.Visibility = filterOn ? Visibility.Visible : Visibility.Collapsed;
            if (chosen.CustomMotion is { IsValid: true } customMotion)
            {
                rememberedCustomMotion = customMotion;
                SetMotionBoxes(customMotion);
            }
            else if (chosen.MotionFilter == DwellMotionFilter.Gentle)
            {
                rememberedCustomMotion = DwellMotionTuning.Gentle;
                SetMotionBoxes(DwellMotionTuning.Gentle);
            }
            syncingUi = false;

            hasInvalidDwell = false;
            hasInvalidJitter = false;
            dwellError.Visibility = Visibility.Collapsed;
            jitterError.Visibility = Visibility.Collapsed;
            motionError.Visibility = Visibility.Collapsed;
            UpdateToggleSubLabels();
            UpdateTuningVisuals();
            ResetPreviewTracker();
            UpdateApplyState();
            KeyAvailabilityChanged?.Invoke();
        })
        {
            Owner = this,
            Topmost = Topmost
        };
        calibration.Closed += (_, _) =>
        {
            calibration = null;
            KeyAvailabilityChanged?.Invoke();
        };
        calibration.Show();
        KeyAvailabilityChanged?.Invoke();
    }

    void CloseDialog()
    {
        if (saving) return;
        Close();
    }
}
