using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

sealed class EdgeLaunchSettingsPage : StackPanel
{
    const string MiniMonitorGlyph = "M 2.5,3.5 H 13.5 Q 14.5,3.5 14.5,4.5 V 10.5 Q 14.5,11.5 13.5,11.5 H 2.5 Q 1.5,11.5 1.5,10.5 V 4.5 Q 1.5,3.5 2.5,3.5 Z M 8,11.5 V 13.8 M 5.2,13.8 H 10.8";

    static readonly (EdgeLaunchPosition Position, string Label, string Glyph)[] Placements =
    [
        (EdgeLaunchPosition.TopLeft, "Övre vänster", "M 2.5,9.5 V 2.5 H 9.5"),
        (EdgeLaunchPosition.Top, "Överkant", "M 2,2.5 H 10 M 6,2.5 V 9.5"),
        (EdgeLaunchPosition.TopRight, "Övre höger", "M 2.5,2.5 H 9.5 V 9.5"),
        (EdgeLaunchPosition.Left, "Vänsterkant", "M 2.5,2 V 10 M 2.5,6 H 9.5"),
        (EdgeLaunchPosition.Right, "Högerkant", "M 9.5,2 V 10 M 2.5,6 H 9.5"),
        (EdgeLaunchPosition.BottomLeft, "Nedre vänster", "M 2.5,2.5 V 9.5 H 9.5"),
        (EdgeLaunchPosition.Bottom, "Nederkant", "M 2,9.5 H 10 M 6,2.5 V 9.5"),
        (EdgeLaunchPosition.BottomRight, "Nedre höger", "M 9.5,2.5 V 9.5 H 2.5")
    ];

    static readonly Brush BezelBrush = FrozenBrush(0x7A, 0x75, 0x6C);
    static readonly Brush StandFootBrush = FrozenBrush(0x8D, 0x88, 0x7E);
    static readonly Brush ScreenSurfaceBrush = FrozenBrush(0xF5, 0xF3, 0xEE);
    static readonly Brush TaskbarSurfaceBrush = FrozenBrush(0xE4, 0xE1, 0xD9);
    static readonly Brush GuideTickBrush = FrozenBrush(0xA7, 0xA2, 0x98);
    static readonly Brush BrickFillBrush = FrozenArgb(0xE6, 0xD6, 0xE3, 0xEE);
    static readonly ControlTemplate ChipRadioTemplate = CreateChipRadioTemplate();

    readonly Dictionary<EdgeLaunchPosition, RadioButton> positions = new();
    readonly Dictionary<EdgeLaunchPosition, Border> screenHitZones = new();
    readonly Slider areaSize = new();
    readonly Slider holdTime = new();
    readonly SoftKeyCheckBox tolerance = SoftKeyCheckBox.InlineSwitch("Tolerans för små rörelser",
        "Pausa i upp till 0,3 s om pekaren glider strax utanför ytan.");
    readonly Button play = SoftKeyButtonDesign.Action("Visa nedräkning");
    readonly SoftKeyCheckBox sound;
    readonly Button listen = SoftKeyButtonDesign.Action("Provlyssna");
    readonly DispatcherTimer playback = new() { Interval = TimeSpan.FromMilliseconds(50) };
    EdgeLaunchFlyout preview;
    long playbackStart;
    readonly TextBlock previewSize = new()
    {
        FontSize = 11.5, FontWeight = FontWeights.Medium, Foreground = SoftKeyPopupDesign.SecondaryText
    };
    const double MonitorHeight = 94;
    readonly Grid monitorStage = new() { Height = MonitorHeight + 24 };
    readonly Canvas simulator = new() { Background = ScreenSurfaceBrush, ClipToBounds = true };
    readonly Border taskbarStrip = new() { Background = TaskbarSurfaceBrush, IsHitTestVisible = false };
    readonly Canvas guideTicks = new() { IsHitTestVisible = false };
    readonly Border targetProgressBar = new()
    {
        Height = 2.5,
        CornerRadius = new CornerRadius(1.25),
        Background = SoftKeyPopupDesign.Accent,
        HorizontalAlignment = HorizontalAlignment.Stretch,
        VerticalAlignment = VerticalAlignment.Bottom,
        Margin = new Thickness(2, 0, 2, 1.5),
        Visibility = Visibility.Collapsed
    };
    readonly Border target;

    EdgeLaunchPosition position = EdgeLaunchSettings.Default.Position;
    bool updatingControls;

    internal event Action Changed;
    internal EdgeLaunchSettings Settings => new(position, (int)Math.Round(areaSize.Value))
    {
        HoldMilliseconds = (int)holdTime.Value,
        MovementTolerance = tolerance.IsChecked == true,
        PlayStartupSound = sound.IsChecked == true
    };

    internal EdgeLaunchSettingsPage(Action previewSound = null)
    {
        target = new Border
        {
            Background = BrickFillBrush,
            BorderBrush = SoftKeyPopupDesign.Accent,
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(2.5),
            IsHitTestVisible = false,
            Child = targetProgressBar
        };

        simulator.Children.Add(taskbarStrip);
        simulator.Children.Add(guideTicks);
        foreach (var (placement, label, _) in Placements)
        {
            var hitZone = new Border
            {
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                ToolTip = label
            };
            var captured = placement;
            hitZone.MouseLeftButtonDown += (_, e) =>
            {
                positions[captured].IsChecked = true;
                e.Handled = true;
            };
            screenHitZones.Add(placement, hitZone);
            simulator.Children.Add(hitZone);
        }
        simulator.Children.Add(target);

        var monitorBezel = new Border
        {
            Background = BezelBrush,
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(4.5),
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = new Border
            {
                CornerRadius = new CornerRadius(3.5),
                ClipToBounds = true,
                Child = simulator
            }
        };
        var standNeck = new Border
        {
            Width = 30, Height = 9, Background = BezelBrush, HorizontalAlignment = HorizontalAlignment.Center
        };
        var standFoot = new Border
        {
            Width = 68, Height = 4, CornerRadius = new CornerRadius(2),
            Background = StandFootBrush, HorizontalAlignment = HorizontalAlignment.Center
        };
        monitorStage.Children.Add(new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { monitorBezel, standNeck, standFoot }
        });
        monitorStage.SizeChanged += (_, _) => RefreshPreview();
        Loaded += (_, _) => RefreshPreview();

        var grid = new UniformGrid { Columns = 3, Margin = new Thickness(-3, 0, -3, 0) };
        var centerCell = BuildCenterLabel();
        foreach (var (placement, label, glyph) in Placements)
        {
            var option = CreateChipRadio(label, glyph);
            option.Margin = new Thickness(3, 0, 3, 6);
            option.Checked += (_, _) =>
            {
                position = placement;
                RefreshPreview();
                OnEdited();
            };
            positions.Add(placement, option);
            grid.Children.Add(option);
        }
        grid.Children.Insert(4, centerCell);
        grid.SizeChanged += (_, e) =>
        {
            if (!e.WidthChanged) return;
            bool narrow = e.NewSize.Width < 340;
            centerCell.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible;
            grid.Columns = !narrow ? 3 : e.NewSize.Width >= 230 ? 2 : 1;
        };

        var placementHeader = new DockPanel { Margin = new Thickness(2, 0, 0, 8) };
        var placementSummaryPill = CreatePill(previewSize, new Thickness(8, 0, 0, 0));
        DockPanel.SetDock(placementSummaryPill, Dock.Right);
        placementHeader.Children.Add(placementSummaryPill);
        placementHeader.Children.Add(new TextBlock
        {
            Text = "Placering på huvudskärmen",
            FontSize = 13.5,
            FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        });

        var placementCard = new Border
        {
            Background = SoftKeyPopupDesign.CardSurface,
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(SoftKeyPopupDesign.CardCornerRadius),
            Padding = new Thickness(13, 12, 13, 7),
            Margin = new Thickness(0, 0, 0, 12),
            Child = new StackPanel
            {
                Children =
                {
                    monitorStage,
                    SoftKeyPopupDesign.Separator(new Thickness(0, 10, 0, 10)),
                    grid
                }
            }
        };

        Children.Add(placementHeader);
        Children.Add(placementCard);
        Children.Add(SoftKeySettingsDesign.Heading("Aktivering"));
        Children.Add(BuildActivationCard());
        var icon = SoftKeySettingsDesign.Icon("M 2,8 H 6 L 11,4 V 16 L 6,12 H 2 Z M 14,7 Q 17,10 14,13 M 16.5,4.5 Q 22,10 16.5,15.5");
        icon.Background = SoftKeyKeyDesign.ModifierFace;
        ((Path)icon.Child).Stroke = SoftKeyPopupDesign.SecondaryText;
        sound = SoftKeySettingsDesign.CheckOption("Ljud vid kantstart",
            "Spela ett kort ljud när SoftKey har öppnats.", icon, inline: true);
        Children.Add(BuildSoundCard(previewSound ?? EdgeLaunchSound.Preview));
        Load(EdgeLaunchSettings.Default);

        areaSize.ValueChanged += (_, _) =>
        {
            RefreshPreview();
            OnEdited();
        };
        holdTime.ValueChanged += (_, _) => OnEdited();
        tolerance.Checked += (_, _) => OnEdited();
        tolerance.Unchecked += (_, _) => OnEdited();
        sound.Checked += (_, _) => OnEdited();
        sound.Unchecked += (_, _) => OnEdited();
        play.Click += (_, _) => TogglePreview();
        playback.Tick += (_, _) =>
        {
            long elapsed = Environment.TickCount64 - playbackStart;
            if (elapsed >= (int)holdTime.Value || !StartupLauncher.IsUnlockedDesktop()) StopPreview();
            else preview.UpdateCountdown((int)elapsed);
        };
        IsVisibleChanged += (_, _) => { if (!IsVisible) StopPreview(); };
        IsEnabledChanged += (_, _) => { if (!IsEnabled) StopPreview(); };
        Unloaded += (_, _) => StopPreview();
    }

    void OnEdited()
    {
        if (updatingControls) return;
        StopPreview();
        Changed?.Invoke();
    }

    void TogglePreview()
    {
        if (preview != null) { StopPreview(); return; }
        if (!IsVisible || !IsEnabled || !WindowPositioning.TryPrimaryWorkArea(out var area)) return;
        preview = new EdgeLaunchFlyout { Owner = Window.GetWindow(this) };
        preview.Closed += (_, _) =>
        {
            playback.Stop();
            preview = null;
            SetPlaybackLabel(false);
        };
        if (!preview.Position(area, Settings)) { StopPreview(); return; }
        preview.UpdateCountdown(0);
        preview.Show();
        SetPlaybackLabel(true);
        playbackStart = Environment.TickCount64;
        playback.Start();
    }

    void StopPreview()
    {
        preview?.Close();
    }

    void SetPlaybackLabel(bool playing)
    {
        string text = playing ? "Avbryt test" : "Visa nedräkning";
        AutomationProperties.SetName(play, text);
        play.Content = (playing ? "■  " : "▷  ") + text;
    }

    internal void Load(EdgeLaunchSettings settings)
    {
        StopPreview();
        updatingControls = true;
        try
        {
            settings = settings.Normalize();
            position = settings.Position;
            positions[settings.Position].IsChecked = true;
            areaSize.Value = settings.SizePercent;
            holdTime.Value = settings.HoldMilliseconds;
            tolerance.IsChecked = settings.MovementTolerance;
            sound.IsChecked = settings.PlayStartupSound;
        }
        finally
        {
            updatingControls = false;
        }
        RefreshPreview();
    }

    void RefreshPreview()
    {
        if (!WindowPositioning.TryPrimaryWorkArea(out var area))
            area = new Native.RECT { Left = 0, Top = 0, Right = 1920, Bottom = 1080 };

        var settings = Settings;
        var zone = settings.Target(area);
        int zoneWidth = Math.Max(1, zone.Right - zone.Left);
        int zoneHeight = Math.Max(1, zone.Bottom - zone.Top);
        string label = PositionLabel(settings.Position);

        previewSize.Text = $"{label} · {zoneWidth} × {zoneHeight} px";
        AutomationProperties.SetName(simulator, previewSize.Text);

        double stageWidth = monitorStage.ActualWidth > 0 ? monitorStage.ActualWidth : 400;
        double maxScreenHeight = MonitorHeight;
        double maxScreenWidth = Math.Max(180, stageWidth - 24);
        double areaWidth = Math.Max(1, area.Right - area.Left);
        double areaHeight = Math.Max(1, area.Bottom - area.Top);
        double scale = Math.Min(maxScreenWidth / areaWidth, maxScreenHeight / areaHeight);
        double screenWidth = Math.Round(areaWidth * scale);
        double screenHeight = Math.Round(areaHeight * scale);

        simulator.Width = screenWidth;
        simulator.Height = screenHeight;

        Canvas.SetLeft(taskbarStrip, 0);
        Canvas.SetTop(taskbarStrip, Math.Max(0, screenHeight - 5));
        taskbarStrip.Width = screenWidth;
        taskbarStrip.Height = 5;

        DrawGuideTicks(screenWidth, screenHeight);
        PlaceHitZones(screenWidth, screenHeight);

        // Startbrickan i skärmmodellen har exakt samma skalenliga mått som aktiveringsytan.
        double brickW = Math.Max(3, zoneWidth * scale);
        double brickH = Math.Max(3, zoneHeight * scale);
        double brickLeft = (zone.Left - area.Left) * scale;
        double brickTop = (zone.Top - area.Top) * scale;
        if (brickLeft + brickW > screenWidth) brickLeft = Math.Max(0, screenWidth - brickW);
        if (brickTop + brickH > screenHeight) brickTop = Math.Max(0, screenHeight - brickH);
        Canvas.SetLeft(target, brickLeft);
        Canvas.SetTop(target, brickTop);
        target.Width = brickW;
        target.Height = brickH;
        targetProgressBar.Visibility = brickW >= 14 && brickH >= 9 ? Visibility.Visible : Visibility.Collapsed;
    }

    void DrawGuideTicks(double width, double height)
    {
        guideTicks.Children.Clear();
        const double inset = 5;
        const double arm = 9;
        const double edgeLen = 14;

        void AddTick(string pathData) => guideTicks.Children.Add(new Path
        {
            Data = Geometry.Parse(pathData),
            Stroke = GuideTickBrush,
            StrokeThickness = 1.15,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round
        });

        string F(double v) => v.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
        AddTick($"M {F(inset)},{F(inset + arm)} V {F(inset)} H {F(inset + arm)}");
        AddTick($"M {F(width - inset - arm)},{F(inset)} H {F(width - inset)} V {F(inset + arm)}");
        AddTick($"M {F(inset)},{F(height - inset - arm - 3)} V {F(height - inset - 3)} H {F(inset + arm)}");
        AddTick($"M {F(width - inset - arm)},{F(height - inset - 3)} H {F(width - inset)} V {F(height - inset - arm - 3)}");
        AddTick($"M {F((width - edgeLen) / 2)},{F(inset)} H {F((width + edgeLen) / 2)}");
        AddTick($"M {F((width - edgeLen) / 2)},{F(height - inset - 3)} H {F((width + edgeLen) / 2)}");
        AddTick($"M {F(inset)},{F((height - edgeLen) / 2)} V {F((height + edgeLen) / 2)}");
        AddTick($"M {F(width - inset)},{F((height - edgeLen) / 2)} V {F((height + edgeLen) / 2)}");
    }

    void PlaceHitZones(double width, double height)
    {
        double cw = Math.Max(26, width * 0.24);
        double ch = Math.Max(22, height * 0.28);
        void SetZone(EdgeLaunchPosition pos, double x, double y, double w, double h)
        {
            var zone = screenHitZones[pos];
            Canvas.SetLeft(zone, x);
            Canvas.SetTop(zone, y);
            zone.Width = Math.Max(8, w);
            zone.Height = Math.Max(8, h);
        }
        SetZone(EdgeLaunchPosition.TopLeft, 0, 0, cw, ch);
        SetZone(EdgeLaunchPosition.Top, cw, 0, width - cw * 2, ch);
        SetZone(EdgeLaunchPosition.TopRight, width - cw, 0, cw, ch);
        SetZone(EdgeLaunchPosition.Left, 0, ch, cw, height - ch * 2);
        SetZone(EdgeLaunchPosition.Right, width - cw, ch, cw, height - ch * 2);
        SetZone(EdgeLaunchPosition.BottomLeft, 0, height - ch, cw, ch);
        SetZone(EdgeLaunchPosition.Bottom, cw, height - ch, width - cw * 2, ch);
        SetZone(EdgeLaunchPosition.BottomRight, width - cw, height - ch, cw, ch);
    }

    Border BuildActivationCard()
    {
        var size = SoftKeySettingsDesign.SliderRow("Aktiveringsyta", areaSize, EdgeLaunchSettings.Default.SizePercent,
            EdgeLaunchSettings.MinSize, EdgeLaunchSettings.MaxSize, 1, "%");
        var time = SoftKeySettingsDesign.SliderRow("Tid före start", holdTime, EdgeLaunchSettings.Default.HoldMilliseconds,
            EdgeLaunchSettings.MinHold, EdgeLaunchSettings.MaxHold, EdgeLaunchSettings.HoldStep, "s",
            formatValue: EdgeLaunchSettings.Seconds);
        const double halfGap = 13, minColumnWidth = 200;
        areaSize.Margin = holdTime.Margin = new Thickness(14, 0, 14, 0);
        size.Margin = time.Margin = new Thickness(halfGap, 0, halfGap, 0);
        var sliders = new UniformGrid
        {
            Columns = 2, Margin = new Thickness(-halfGap, 0, -halfGap, 0), Children = { size, time }
        };
        sliders.SizeChanged += (_, e) =>
        {
            if (!e.WidthChanged) return;
            bool narrow = e.NewSize.Width / 2 - 2 * halfGap < minColumnWidth;
            sliders.Columns = narrow ? 1 : 2;
            time.Margin = new Thickness(halfGap, narrow ? 12 : 0, halfGap, 0);
        };
        tolerance.Focusable = play.Focusable = false;
        AutomationProperties.SetName(tolerance, "Tolerans för små rörelser");
        tolerance.Padding = new Thickness(6, 6, 6, 6);
        tolerance.Margin = new Thickness(-6, 0, -6, 8);
        SetPlaybackLabel(false);
        play.Width = double.NaN;
        play.Margin = new Thickness(0);
        play.FontWeight = FontWeights.SemiBold;
        play.Foreground = SoftKeyPopupDesign.ActionText;
        AutomationProperties.SetHelpText(play, "Visa nedräkningen vid den valda kanten utan att starta SoftKey.");

        return new Border
        {
            Background = SoftKeyPopupDesign.CardSurface,
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(SoftKeyPopupDesign.CardCornerRadius),
            Padding = new Thickness(13, 11, 13, 12),
            Child = new StackPanel { Children = { sliders, SoftKeyPopupDesign.Separator(new Thickness(0, 8, 0, 8)), tolerance, play } }
        };
    }

    Border BuildSoundCard(Action previewSound)
    {
        sound.Focusable = listen.Focusable = false;
        sound.MinHeight = 50;
        sound.Margin = new Thickness(-6, -4, -6, 12);
        sound.Padding = new Thickness(6, 5, 6, 5);
        listen.HorizontalAlignment = HorizontalAlignment.Left;
        listen.Width = 156;
        listen.Height = 38;
        listen.Margin = new Thickness(0);
        listen.FontWeight = FontWeights.SemiBold;
        listen.Content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            IsHitTestVisible = false,
            Children =
            {
                new Path
                {
                    Data = Geometry.Parse("M 1,8 V 10 M 5,5 V 13 M 9,1 V 17 M 13,5 V 13 M 17,8 V 10"),
                    Stroke = SoftKeyPopupDesign.SecondaryText, StrokeThickness = 1.8,
                    StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                    VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 9, 0)
                },
                new TextBlock { Text = "Provlyssna", VerticalAlignment = VerticalAlignment.Center }
            }
        };
        AutomationProperties.SetName(listen, "Provlyssna");
        AutomationProperties.SetHelpText(listen, "Spela startljudet en gång utan att ändra inställningen.");
        listen.Click += (_, _) => previewSound();

        var card = SoftKeySettingsDesign.Card(new StackPanel { Children = { sound, listen } });
        card.Padding = new Thickness(13, 12, 13, 12);
        card.Margin = new Thickness(0, 12, 0, 0);
        return card;
    }

    static Border BuildCenterLabel()
    {
        var icon = new Path
        {
            Data = Geometry.Parse(MiniMonitorGlyph),
            Stroke = SoftKeyPopupDesign.SecondaryText,
            StrokeThickness = 1.3,
            Width = 14, Height = 14, Stretch = Stretch.Uniform,
            StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 5, 0)
        };
        return new Border
        {
            Margin = new Thickness(3, 0, 3, 6),
            IsHitTestVisible = false,
            Opacity = 0.82,
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    icon,
                    new TextBlock
                    {
                        Text = "Huvudskärm", FontSize = 11.5, Foreground = SoftKeyPopupDesign.SecondaryText,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                }
            }
        };
    }

    static RadioButton CreateChipRadio(string label, string glyphOutline)
    {
        var glyph = new Path
        {
            Data = Geometry.Parse(glyphOutline),
            StrokeThickness = 1.55,
            Width = 11, Height = 11, Stretch = Stretch.Uniform,
            StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 5.5, 0)
        };
        glyph.SetBinding(Shape.StrokeProperty, new Binding("Foreground")
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(RadioButton), 1)
        });

        var text = new TextBlock
        {
            Text = label,
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };

        var radio = new RadioButton
        {
            GroupName = "EdgeLaunchPosition",
            Template = ChipRadioTemplate,
            Height = 34,
            Padding = new Thickness(7, 3, 7, 3),
            Foreground = SoftKeyPopupDesign.PrimaryText,
            Focusable = false,
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Children = { glyph, text }
            }
        };
        AutomationProperties.SetName(radio, label);
        return radio;
    }

    static ControlTemplate CreateChipRadioTemplate()
    {
        var template = new ControlTemplate(typeof(RadioButton));
        Binding TemplateBinding(string path) => new(path)
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
        };

        var root = new FrameworkElementFactory(typeof(Border), "ChipRoot");
        root.SetValue(SoftKeyHoverTransition.BackgroundProperty, SoftKeyPopupDesign.CardSurface);
        root.SetValue(SoftKeyHoverTransition.BorderBrushProperty, SoftKeyPopupDesign.CardBorder);
        root.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        root.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
        root.SetValue(UIElement.SnapsToDevicePixelsProperty, true);
        root.SetBinding(Border.PaddingProperty, TemplateBinding("Padding"));

        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        presenter.SetBinding(ContentPresenter.ContentProperty, TemplateBinding("Content"));
        root.AppendChild(presenter);
        template.VisualTree = root;

        var hovered = new MultiTrigger
        {
            Conditions =
            {
                new System.Windows.Condition(UIElement.IsMouseOverProperty, true),
                new System.Windows.Condition(ToggleButton.IsCheckedProperty, false)
            }
        };
        hovered.Setters.Add(new Setter(SoftKeyHoverTransition.BackgroundProperty, SoftKeyPopupDesign.CardHoverSurface, "ChipRoot"));
        hovered.Setters.Add(new Setter(SoftKeyHoverTransition.BorderBrushProperty, SoftKeyPopupDesign.CardHoverBorder, "ChipRoot"));
        template.Triggers.Add(hovered);

        var selected = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
        selected.Setters.Add(new Setter(SoftKeyHoverTransition.BackgroundProperty, SoftKeyPopupDesign.ActionSurface, "ChipRoot"));
        selected.Setters.Add(new Setter(SoftKeyHoverTransition.BorderBrushProperty, SoftKeyPopupDesign.Accent, "ChipRoot"));
        selected.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(1.5), "ChipRoot"));
        selected.Setters.Add(new Setter(Control.ForegroundProperty, SoftKeyPopupDesign.ActionText));
        selected.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.SemiBold));
        template.Triggers.Add(selected);

        var pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
        pressed.Setters.Add(new Setter(SoftKeyHoverTransition.BackgroundProperty, SoftKeyPopupDesign.ActionPressed, "ChipRoot"));
        template.Triggers.Add(pressed);

        return template;
    }

    static Border CreatePill(UIElement child, Thickness margin) => new()
    {
        Background = SoftKeyPopupDesign.DialogFooter,
        BorderBrush = SoftKeyPopupDesign.CardBorder,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(10),
        Padding = new Thickness(8, 1.5, 8, 2),
        Margin = margin,
        VerticalAlignment = VerticalAlignment.Center,
        Child = child
    };

    static string PositionLabel(EdgeLaunchPosition targetPosition) =>
        Array.Find(Placements, option => option.Position == targetPosition).Label;

    static Brush FrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    static Brush FrozenArgb(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }
}
