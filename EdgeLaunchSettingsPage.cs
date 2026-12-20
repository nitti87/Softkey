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

    static readonly ControlTemplate ChipRadioTemplate = CreateChipRadioTemplate();

    readonly Dictionary<EdgeLaunchPosition, RadioButton> positions = new();
    readonly Dictionary<EdgeLaunchPosition, Border> screenHitZones = new();
    readonly Slider areaSize = new();
    readonly Slider holdTime = new();
    readonly SoftKeyCheckBox tolerance = SoftKeySettingsDesign.CheckOption("Tolerans för små rörelser",
        "Pausa i upp till 0,3 s om pekaren glider strax utanför ytan.",
        RowIcon("M 5,11 V 5 A 1.5,1.5 0 0 1 8,5 V 9 V 3 A 1.5,1.5 0 0 1 11,3 V 9 V 4 A 1.5,1.5 0 0 1 14,4 V 10 V 6 A 1.5,1.5 0 0 1 17,6 V 12 Q 17,19 11,19 H 10 Q 7,19 5,16 L 1,11 Q 0,8 3,9 Z"),
        inline: true);
    readonly Button play = SoftKeyButtonDesign.Action("Visa nedräkning");
    readonly SoftKeyCheckBox sound;
    readonly Button listen = SoftKeyButtonDesign.Action("Provlyssna");
    readonly DispatcherTimer playback = new() { Interval = TimeSpan.FromMilliseconds(50) };
    EdgeLaunchFlyout preview;
    long playbackStart;
    readonly TextBlock previewSize = new()
    {
        FontSize = 12.5, FontWeight = FontWeights.Medium, Foreground = SoftKeyPopupDesign.PrimaryText,
        TextAlignment = TextAlignment.Center, IsHitTestVisible = false
    };
    readonly Canvas monitorStage = new() { Height = 134 };
    readonly EdgePlacementDiagram diagram = new() { IsHitTestVisible = false, Height = 134 };
    readonly Canvas simulator = new() { Background = Brushes.Transparent, ClipToBounds = true };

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
        monitorStage.Children.Add(diagram);
        monitorStage.Children.Add(simulator);
        monitorStage.Children.Add(previewSize);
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
                RefreshPreview(animate: !updatingControls);
                OnEdited();
            };
            positions.Add(placement, option);
            grid.Children.Add(option);
        }
        grid.Children.Insert(4, centerCell);
        grid.SizeChanged += (_, e) =>
        {
            if (!e.WidthChanged) return;
            bool narrow = e.NewSize.Width < 276;
            bool compact = !narrow && e.NewSize.Width < 390;
            foreach (var chip in positions.Values)
            {
                chip.Padding = compact ? new Thickness(2, 0, 2, 0) : new Thickness(7, 3, 7, 3);
                chip.Height = compact ? 40 : 36;
                chip.FontSize = compact ? 12 : 13;
            }
            centerCell.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible;
            grid.Columns = !narrow ? 3 : e.NewSize.Width >= 230 ? 2 : 1;
        };

        var placementHeader = SoftKeySettingsDesign.Heading("Placering på huvudskärmen");
        placementHeader.FontSize = 15;
        grid.Margin = new Thickness(-3, 10, -3, 0);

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
                    grid
                }
            }
        };

        Children.Add(placementHeader);
        Children.Add(placementCard);
        sound = SoftKeySettingsDesign.CheckOption("Ljud vid kantstart",
            "Spela ett kort ljud när nedräkningen når noll.",
            RowIcon("M 2,8 H 6 L 11,4 V 16 L 6,12 H 2 Z M 14,7 Q 17,10 14,13 M 16.5,4.5 Q 22,10 16.5,15.5"), inline: true);
        Children.Add(ActivationHeader());
        Children.Add(BuildActivationCard(previewSound ?? EdgeLaunchSound.Play));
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

    void RefreshPreview(bool animate = false)
    {
        if (!WindowPositioning.TryPrimaryWorkArea(out var area))
            area = new Native.RECT { Left = 0, Top = 0, Right = 1920, Bottom = 1080 };

        var settings = Settings;
        var zone = settings.Target(area);
        int zoneWidth = Math.Max(1, zone.Right - zone.Left);
        int zoneHeight = Math.Max(1, zone.Bottom - zone.Top);
        string label = PositionLabel(settings.Position);

        previewSize.Text = $"{zoneWidth} × {zoneHeight} px";
        AutomationProperties.SetName(simulator, $"{label} · {previewSize.Text}");

        double width = monitorStage.ActualWidth;
        if (width <= 0) return;
        diagram.Width = width;
        diagram.Update(width, area, zone, animate);
        var screen = diagram.Screen;
        Canvas.SetLeft(simulator, screen.X);
        Canvas.SetTop(simulator, screen.Y);
        simulator.Width = screen.Width;
        simulator.Height = screen.Height;
        PlaceHitZones(screen.Width, screen.Height);

        previewSize.Width = 2 * Math.Min(diagram.Lens.X, width - diagram.Lens.X);
        Canvas.SetLeft(previewSize, diagram.Lens.X - previewSize.Width / 2);
        Canvas.SetTop(previewSize, diagram.Lens.Y + diagram.Radius + 9);
    }

    void PlaceHitZones(double width, double height)
    {
        double cw = Math.Min(width / 3, Math.Max(26, width * 0.24));
        double ch = Math.Min(height / 3, Math.Max(22, height * 0.28));
        void SetZone(EdgeLaunchPosition pos, double x, double y, double w, double h)
        {
            var zone = screenHitZones[pos];
            Canvas.SetLeft(zone, x);
            Canvas.SetTop(zone, y);
            zone.Width = w;
            zone.Height = h;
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

    static Border RowIcon(string geometry)
    {
        var icon = SoftKeySettingsDesign.Icon(geometry);
        icon.Background = Brushes.Transparent;
        icon.Padding = new Thickness(0);
        icon.MinWidth = 24;
        icon.Height = 28;
        ((Path)icon.Child).Stroke = SoftKeyPopupDesign.PrimaryText;
        return icon;
    }

    DockPanel ActivationHeader()
    {
        var heading = SoftKeySettingsDesign.Heading("Aktivering");
        heading.FontSize = 15;
        heading.VerticalAlignment = VerticalAlignment.Center;
        heading.Margin = new Thickness(2, 0, 0, 0);
        SetPlaybackLabel(false);
        play.Width = 154;
        play.Margin = new Thickness(0);
        play.FontWeight = FontWeights.SemiBold;
        play.Focusable = false;
        AutomationProperties.SetHelpText(play, "Visa nedräkningen vid den valda kanten utan att starta SoftKey.");
        DockPanel.SetDock(play, Dock.Right);
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 8), Children = { play, heading } };
        header.SizeChanged += (_, e) =>
        {
            if (!e.WidthChanged) return;
            bool narrow = e.NewSize.Width < 260;
            DockPanel.SetDock(play, narrow ? Dock.Bottom : Dock.Right);
            play.Margin = new Thickness(0, narrow ? 6 : 0, 0, 0);
        };
        return header;
    }

    Border BuildActivationCard(Action previewSound)
    {
        var size = SoftKeySettingsDesign.SliderRow("Aktiveringsyta", areaSize, EdgeLaunchSettings.Default.SizePercent,
            EdgeLaunchSettings.MinSize, EdgeLaunchSettings.MaxSize, 1, "%",
            rowIcon: RowIcon("M 2,7 V 2 H 7 M 13,2 H 18 V 7 M 18,13 V 18 H 13 M 7,18 H 2 V 13 M 2,10 h 0.3 M 18,10 h -0.3 M 10,2 v 0.3 M 10,18 v -0.3"));
        var time = SoftKeySettingsDesign.SliderRow("Tid före start", holdTime, EdgeLaunchSettings.Default.HoldMilliseconds,
            EdgeLaunchSettings.MinHold, EdgeLaunchSettings.MaxHold, EdgeLaunchSettings.HoldStep, "s",
            formatValue: EdgeLaunchSettings.Seconds,
            rowIcon: RowIcon("M 17.5,11.5 A 7.5,7.5 0 1 1 2.5,11.5 A 7.5,7.5 0 1 1 17.5,11.5 M 10,11.5 V 7 M 10,4 V 1 M 7.5,1 H 12.5 M 15.5,6 L 17.5,4"));
        areaSize.Margin = holdTime.Margin = new Thickness(14, 0, 14, 0);
        tolerance.Focusable = sound.Focusable = listen.Focusable = false;
        tolerance.MinHeight = sound.MinHeight = 54;
        tolerance.Padding = sound.Padding = new Thickness(5, 6, 5, 6);
        tolerance.Margin = sound.Margin = new Thickness(-6, 0, -6, 0);
        listen.Width = 140;
        listen.Height = 38;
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

        // Keep the preview independent of the switch, including for dwell clicks.
        var soundRow = new Grid
        {
            RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition { Height = GridLength.Auto } },
            Children = { sound, listen }
        };
        void ArrangeSound(bool narrow)
        {
            Grid.SetRow(listen, narrow ? 1 : 0);
            listen.HorizontalAlignment = narrow ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            listen.Margin = narrow ? new Thickness(0, 10, 0, 0) : new Thickness(0, 0, 60, 0);
            ((FrameworkElement)sound.Content).Margin = new Thickness(0, 0, narrow ? 0 : listen.Width + 22, 0);
        }
        ArrangeSound(false);
        soundRow.SizeChanged += (_, e) => { if (e.WidthChanged) ArrangeSound(e.NewSize.Width < 440); };
        var rows = new StackPanel
        {
            Children =
            {
                size, SoftKeyPopupDesign.Separator(new Thickness(0, 10, 0, 10)),
                time, SoftKeyPopupDesign.Separator(new Thickness(0, 10, 0, 3)),
                tolerance, SoftKeyPopupDesign.Separator(new Thickness(0, 3, 0, 3)), soundRow
            }
        };
        var card = SoftKeySettingsDesign.Card(rows);
        card.Padding = new Thickness(13, 12, 13, 7);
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
            Margin = new Thickness(1, 0, 1, 6),
            IsHitTestVisible = false,
            Opacity = 0.82,
            Child = new DockPanel
            {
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
            TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        var radio = new RadioButton
        {
            GroupName = "EdgeLaunchPosition",
            Style = ChipRadioStyle,
            Height = 36, FontSize = 13,
            Padding = new Thickness(7, 3, 7, 3),
            Focusable = false,
            Content = new DockPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Children = { glyph, text }
            }
        };
        AutomationProperties.SetName(radio, label);
        return radio;
    }

    static readonly Style ChipRadioStyle = CreateChipRadioStyle();

    static Style CreateChipRadioStyle()
    {
        var style = new Style(typeof(RadioButton));
        style.Setters.Add(new Setter(Control.TemplateProperty, ChipRadioTemplate));
        style.Setters.Add(new Setter(Control.ForegroundProperty, SoftKeyPopupDesign.PrimaryText));
        style.Seal();
        return style;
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

    static string PositionLabel(EdgeLaunchPosition targetPosition) =>
        Array.Find(Placements, option => option.Position == targetPosition).Label;
}
