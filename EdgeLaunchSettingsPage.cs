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

sealed class EdgeLaunchSettingsPage : StackPanel
{
    const string CornerLaunchGlyph = "M 10.5,5 H 4.5 Q 3,5 3,6.5 V 13.5 Q 3,15 4.5,15 H 15.5 Q 17,15 17,13.5 V 10.5 M 1.8,17.2 H 18.2 M 17.1,5.5 A 2.3,2.3 0 1 1 12.5,5.5 A 2.3,2.3 0 1 1 17.1,5.5 M 14.8,2.1 V 3.2 M 14.8,7.8 V 8.9 M 11.4,5.5 H 12.5 M 17.1,5.5 H 18.2";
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

    static readonly (int Percent, string Label)[] SizePresets =
    [
        (3, "Smal 3 %"),
        (6, "Standard 6 %"),
        (12, "Bred 12 %"),
        (18, "Stor 18 %")
    ];

    static readonly Brush BezelBrush = FrozenBrush(0x7A, 0x75, 0x6C);
    static readonly Brush StandFootBrush = FrozenBrush(0x8D, 0x88, 0x7E);
    static readonly Brush ScreenSurfaceBrush = FrozenBrush(0xF5, 0xF3, 0xEE);
    static readonly Brush TaskbarSurfaceBrush = FrozenBrush(0xE4, 0xE1, 0xD9);
    static readonly Brush GuideTickBrush = FrozenBrush(0xA7, 0xA2, 0x98);
    static readonly Brush ActiveZoneFillBrush = FrozenArgb(0xCC, 0xD6, 0xE3, 0xEE);
    static readonly ControlTemplate ChipRadioTemplate = CreateChipRadioTemplate();

    readonly Dictionary<EdgeLaunchPosition, RadioButton> positions = new();
    readonly Dictionary<int, Button> presetButtons = new();
    readonly Dictionary<EdgeLaunchPosition, Border> screenHitZones = new();
    readonly SoftKeyCheckBox enableToggle;
    readonly Border statusBadge;
    readonly TextBlock statusBadgeText = new() { FontSize = 11, FontWeight = FontWeights.SemiBold };
    readonly StackPanel configurationBody = new();
    readonly Slider areaSize = new();
    readonly TextBlock sizeBadgeText = new()
    {
        FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.PrimaryText
    };
    readonly Grid monitorStage = new() { Height = 138 };
    readonly Border monitorBezel;
    readonly Canvas simulator = new() { Background = ScreenSurfaceBrush, ClipToBounds = true };
    readonly Border taskbarStrip = new() { Background = TaskbarSurfaceBrush, IsHitTestVisible = false };
    readonly Canvas guideTicks = new() { IsHitTestVisible = false };
    readonly Border target = new()
    {
        Background = ActiveZoneFillBrush,
        BorderBrush = SoftKeyPopupDesign.Accent,
        BorderThickness = new Thickness(1.5),
        CornerRadius = new CornerRadius(3),
        IsHitTestVisible = false
    };
    readonly Border startPanel;
    readonly Border previewPill;
    readonly TextBlock previewSize = new()
    {
        FontSize = 11.5, FontWeight = FontWeights.Medium, Foreground = SoftKeyPopupDesign.PrimaryText,
        TextAlignment = TextAlignment.Center
    };

    EdgeLaunchPosition position = EdgeLaunchSettings.Default.Position;
    bool updatingControls;

    internal event Action Changed;
    internal SoftKeyCheckBox EnableToggle => enableToggle;
    internal EdgeLaunchSettings Settings => new(position, (int)Math.Round(areaSize.Value));

    internal EdgeLaunchSettingsPage()
    {
        statusBadge = CreatePill(statusBadgeText, new Thickness(0));
        enableToggle = BuildEnableToggleCard(statusBadge);
        enableToggle.Margin = new Thickness(0, 0, 0, 12);
        Children.Add(enableToggle);

        startPanel = BuildMiniStartBadge();
        previewPill = new Border
        {
            Background = SoftKeyPopupDesign.CardSurface,
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(11),
            Padding = new Thickness(10, 2.5, 10, 3),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
            Child = previewSize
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
        simulator.Children.Add(startPanel);

        var screenFrame = new Grid
        {
            Children = { simulator, previewPill }
        };
        monitorBezel = new Border
        {
            Background = BezelBrush,
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(4.5),
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = new Border
            {
                CornerRadius = new CornerRadius(3.5),
                ClipToBounds = true,
                Child = screenFrame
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
                if (!updatingControls) Changed?.Invoke();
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

        var sizeCard = BuildSizeCard();
        configurationBody.Children.Add(SoftKeySettingsDesign.Heading("Placering på huvudskärmen"));
        configurationBody.Children.Add(placementCard);
        configurationBody.Children.Add(SoftKeySettingsDesign.Heading("Aktiveringsytans storlek"));
        configurationBody.Children.Add(sizeCard);
        Children.Add(configurationBody);

        updatingControls = true;
        positions[position].IsChecked = true;
        areaSize.Value = EdgeLaunchSettings.Default.SizePercent;
        updatingControls = false;

        enableToggle.Checked += (_, _) =>
        {
            RefreshEnabledVisuals();
            if (!updatingControls) Changed?.Invoke();
        };
        enableToggle.Unchecked += (_, _) =>
        {
            RefreshEnabledVisuals();
            if (!updatingControls) Changed?.Invoke();
        };
        areaSize.ValueChanged += (_, _) =>
        {
            RefreshPreview();
            RefreshPresetSelection();
            if (!updatingControls) Changed?.Invoke();
        };

        RefreshPresetSelection();
        RefreshEnabledVisuals();
        RefreshPreview();
    }

    internal void Load(EdgeLaunchSettings settings, bool? enabled = null)
    {
        updatingControls = true;
        try
        {
            settings = settings.Normalize();
            position = settings.Position;
            positions[settings.Position].IsChecked = true;
            areaSize.Value = settings.SizePercent;
            if (enabled.HasValue) enableToggle.IsChecked = enabled.Value;
        }
        finally
        {
            updatingControls = false;
        }
        RefreshPresetSelection();
        RefreshEnabledVisuals();
        RefreshPreview();
    }

    internal void SetEnabledChecked(bool enabled)
    {
        if ((enableToggle.IsChecked == true) == enabled)
        {
            RefreshEnabledVisuals();
            return;
        }
        updatingControls = true;
        try { enableToggle.IsChecked = enabled; }
        finally { updatingControls = false; }
        RefreshEnabledVisuals();
    }

    void RefreshEnabledVisuals()
    {
        bool active = enableToggle.IsChecked == true;
        string label = PositionLabel(position);
        statusBadgeText.Text = active ? $"Aktiv · {label}" : "Avstängd";
        statusBadge.Background = active ? SoftKeyPopupDesign.DialogFooter : SoftKeyPopupDesign.DialogSurface;
        statusBadgeText.Foreground = active ? SoftKeyPopupDesign.PrimaryText : SoftKeyPopupDesign.SecondaryText;
        configurationBody.IsEnabled = active;
        configurationBody.Opacity = active ? 1.0 : 0.56;
    }

    void RefreshPresetSelection()
    {
        int current = (int)Math.Round(areaSize.Value);
        foreach (var (percent, button) in presetButtons)
        {
            bool selected = current == percent;
            button.Background = selected ? SoftKeyPopupDesign.ActionSurface : SoftKeyPopupDesign.CardSurface;
            button.BorderBrush = selected ? SoftKeyPopupDesign.ActionBorder : SoftKeyPopupDesign.CardBorder;
            button.BorderThickness = new Thickness(selected ? 1.5 : 1);
            button.Foreground = selected ? SoftKeyPopupDesign.ActionText : SoftKeyPopupDesign.PrimaryText;
            button.FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal;
        }
    }

    void RefreshPreview()
    {
        if (!WindowPositioning.TryPrimaryWorkArea(out var area))
            area = new Native.RECT { Left = 0, Top = 0, Right = 1920, Bottom = 1080 };

        var settings = Settings;
        var zone = settings.Target(area);
        int zoneWidth = Math.Max(1, zone.Right - zone.Left);
        int zoneHeight = Math.Max(1, zone.Bottom - zone.Top);
        int shortEdgeDepth = Math.Min(zoneWidth, zoneHeight);
        string label = PositionLabel(settings.Position);

        previewSize.Text = $"{label} · {zoneWidth} × {zoneHeight} px · 2 sek vila";
        sizeBadgeText.Text = $"{settings.SizePercent} % · {shortEdgeDepth} px";
        AutomationProperties.SetName(simulator, previewSize.Text);
        RefreshEnabledVisuals();

        double stageWidth = monitorStage.ActualWidth > 0 ? monitorStage.ActualWidth : 400;
        double maxScreenHeight = 114;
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

        double targetLeft = (zone.Left - area.Left) * scale;
        double targetTop = (zone.Top - area.Top) * scale;
        double targetW = Math.Max(14, zoneWidth * scale);
        double targetH = Math.Max(10, zoneHeight * scale);
        if (targetLeft + targetW > screenWidth) targetLeft = Math.Max(0, screenWidth - targetW);
        if (targetTop + targetH > screenHeight) targetTop = Math.Max(0, screenHeight - targetH);
        Canvas.SetLeft(target, targetLeft);
        Canvas.SetTop(target, targetTop);
        target.Width = targetW;
        target.Height = targetH;

        startPanel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double badgeW = Math.Min(screenWidth - 6, Math.Max(68, startPanel.DesiredSize.Width));
        double badgeH = Math.Min(screenHeight - 6, Math.Max(20, startPanel.DesiredSize.Height));
        double badgeLeft = settings.Position switch
        {
            EdgeLaunchPosition.TopLeft or EdgeLaunchPosition.Left or EdgeLaunchPosition.BottomLeft => 4,
            EdgeLaunchPosition.TopRight or EdgeLaunchPosition.Right or EdgeLaunchPosition.BottomRight => screenWidth - badgeW - 4,
            _ => (screenWidth - badgeW) / 2
        };
        double badgeTop = settings.Position switch
        {
            EdgeLaunchPosition.TopLeft or EdgeLaunchPosition.Top or EdgeLaunchPosition.TopRight => 4,
            EdgeLaunchPosition.BottomLeft or EdgeLaunchPosition.Bottom or EdgeLaunchPosition.BottomRight => screenHeight - badgeH - 6,
            _ => (screenHeight - badgeH) / 2
        };
        Canvas.SetLeft(startPanel, badgeLeft);
        Canvas.SetTop(startPanel, badgeTop);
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

    Border BuildSizeCard()
    {
        areaSize.Minimum = EdgeLaunchSettings.MinSize;
        areaSize.Maximum = EdgeLaunchSettings.MaxSize;
        areaSize.Value = EdgeLaunchSettings.Default.SizePercent;
        areaSize.SmallChange = 1;
        areaSize.LargeChange = 1;
        areaSize.TickFrequency = 1;
        areaSize.IsSnapToTickEnabled = true;
        areaSize.IsMoveToPointEnabled = true;
        areaSize.Height = 34;

        // Reuse shared slider visual template via SliderRow, then replace its top header with our custom px-enriched header.
        var sliderBlock = (StackPanel)SoftKeySettingsDesign.SliderRow("Storlek vid skärmkanten", areaSize,
            EdgeLaunchSettings.Default.SizePercent, EdgeLaunchSettings.MinSize, EdgeLaunchSettings.MaxSize, 1, "%");
        var rail = sliderBlock.Children[1];
        sliderBlock.Children.Remove(rail);

        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        var sizeBadge = CreatePill(sizeBadgeText, new Thickness(0));
        DockPanel.SetDock(sizeBadge, Dock.Right);
        header.Children.Add(sizeBadge);
        header.Children.Add(new TextBlock
        {
            Text = "Storlek vid skärmkanten", FontSize = 13, FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.PrimaryText, VerticalAlignment = VerticalAlignment.Center
        });

        var presetGrid = new UniformGrid { Rows = 1, Columns = SizePresets.Length, Margin = new Thickness(-3, 8, -3, 0) };
        foreach (var (percent, label) in SizePresets)
        {
            var preset = SoftKeyButtonDesign.Action(label);
            preset.Width = double.NaN;
            preset.Height = 31;
            preset.FontSize = 11.5;
            preset.Padding = new Thickness(4, 2, 4, 2);
            preset.Margin = new Thickness(3, 0, 3, 0);
            preset.Focusable = false;
            int targetPercent = percent;
            preset.Click += (_, _) => areaSize.Value = targetPercent;
            preset.MouseLeave += (_, _) => RefreshPresetSelection();
            presetButtons.Add(percent, preset);
            presetGrid.Children.Add(preset);
        }

        var caption = new TextBlock
        {
            Text = "Större yta är lättare att träffa med HeadMouse. Mindre yta undviker krock med fönsterknappar.",
            FontSize = 11.5,
            Foreground = SoftKeyPopupDesign.SecondaryText,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 8, 0, 0)
        };

        return new Border
        {
            Background = SoftKeyPopupDesign.CardSurface,
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(SoftKeyPopupDesign.CardCornerRadius),
            Padding = new Thickness(13, 11, 13, 11),
            Child = new StackPanel { Children = { header, rail, presetGrid, caption } }
        };
    }

    static SoftKeyCheckBox BuildEnableToggleCard(Border badge)
    {
        const string label = "Aktivera kantstart";
        const string detail = "Vila pekaren i den valda ytan i två sekunder när SoftKey är stängt.";
        var titleRow = new WrapPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        titleRow.Children.Add(new TextBlock
        {
            Text = label, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.PrimaryText,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0)
        });
        titleRow.Children.Add(badge);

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
        var icon = SoftKeySettingsDesign.Icon(CornerLaunchGlyph);
        DockPanel.SetDock(icon, Dock.Left);
        var card = SoftKeyCheckBox.SettingsRow(new DockPanel { Children = { icon, text } });
        card.MinHeight = 68;
        card.Padding = new Thickness(13, 10, 14, 10);
        card.Focusable = false;
        AutomationProperties.SetName(card, label);
        AutomationProperties.SetHelpText(card, detail);
        return card;
    }

    static Border BuildMiniStartBadge()
    {
        var bar = new Border
        {
            Height = 3, CornerRadius = new CornerRadius(1.5), Background = SoftKeyPopupDesign.ActionSurface,
            Margin = new Thickness(0, 2.5, 0, 0),
            Child = new Border
            {
                Width = 34, HorizontalAlignment = HorizontalAlignment.Left,
                CornerRadius = new CornerRadius(1.5), Background = SoftKeyPopupDesign.Accent
            }
        };
        return new Border
        {
            Background = SoftKeyPopupDesign.CardSurface,
            BorderBrush = SoftKeyPopupDesign.ActionBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(6, 2, 6, 3),
            IsHitTestVisible = false,
            Child = new StackPanel
            {
                Children =
                {
                    new TextBlock
                    {
                        Text = "Starta SoftKey", FontSize = 9, FontWeight = FontWeights.SemiBold,
                        Foreground = SoftKeyPopupDesign.PrimaryText
                    },
                    bar
                }
            }
        };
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
