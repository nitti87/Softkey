using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

sealed class EdgeLaunchSettingsPage : StackPanel
{
    static readonly (EdgeLaunchPosition Position, string Label)[] Placements =
    [
        (EdgeLaunchPosition.TopLeft, "Övre vänster"), (EdgeLaunchPosition.Top, "Överkant"),
        (EdgeLaunchPosition.TopRight, "Övre höger"), (EdgeLaunchPosition.Left, "Vänsterkant"),
        (EdgeLaunchPosition.Right, "Högerkant"), (EdgeLaunchPosition.BottomLeft, "Nedre vänster"),
        (EdgeLaunchPosition.Bottom, "Nederkant"), (EdgeLaunchPosition.BottomRight, "Nedre höger")
    ];
    readonly Dictionary<EdgeLaunchPosition, RadioButton> positions = new();
    readonly Slider areaSize = new();
    readonly Canvas simulator = new() { Height = 148, IsHitTestVisible = false, ClipToBounds = true };
    readonly Border desktop = new()
    {
        Background = SoftKeyPopupDesign.DialogSurface, BorderBrush = SoftKeyPopupDesign.Border,
        BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5)
    };
    readonly Border target = new()
    {
        Background = SoftKeyPopupDesign.ActionSurface, BorderBrush = SoftKeyPopupDesign.Accent,
        BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(2)
    };
    readonly Border startPanel = new()
    {
        Background = SoftKeyPopupDesign.Accent, CornerRadius = new CornerRadius(1)
    };
    readonly TextBlock previewSize = new()
    {
        FontSize = 12, Foreground = SoftKeyPopupDesign.SecondaryText, TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 8, 0, 0)
    };
    EdgeLaunchPosition position = EdgeLaunchSettings.Default.Position;

    internal event Action Changed;
    internal EdgeLaunchSettings Settings => new(position, (int)areaSize.Value);

    internal EdgeLaunchSettingsPage()
    {
        simulator.Children.Add(desktop);
        simulator.Children.Add(target);
        simulator.Children.Add(startPanel);
        simulator.SizeChanged += (_, _) => RefreshPreview();
        Loaded += (_, _) => RefreshPreview();

        var preview = SoftKeySettingsDesign.Card(new StackPanel
        {
            Children =
            {
                SoftKeySettingsDesign.Heading("Förhandsvisning av huvudskärmen"), simulator, previewSize
            }
        });
        preview.Margin = new Thickness(0, 0, 0, 10);
        Children.Add(preview);

        var grid = new UniformGrid { Columns = 3, Margin = new Thickness(-3, 0, -3, 0) };
        var center = new Border { IsHitTestVisible = false };
        foreach (var (placement, label) in Placements)
        {
            var option = SoftKeyCheckBox.RadioRow("EdgeLaunchPosition",
                new TextBlock { Text = label, TextWrapping = TextWrapping.WrapWithOverflow, FontWeight = FontWeights.SemiBold });
            option.FontSize = 12;
            option.Padding = new Thickness(6, 4, 6, 4);
            option.Margin = new Thickness(3, 0, 3, 6);
            AutomationProperties.SetName(option, label);
            option.Checked += (_, _) =>
            {
                position = placement;
                RefreshPreview();
                Changed?.Invoke();
            };
            positions.Add(placement, option);
            grid.Children.Add(option);
        }
        grid.Children.Insert(4, center);
        grid.SizeChanged += (_, e) =>
        {
            if (!e.WidthChanged) return;
            bool narrow = e.NewSize.Width < 370;
            center.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible;
            grid.Columns = !narrow ? 3 : e.NewSize.Width >= 270 ? 2 : 1;
        };
        var placementCard = SoftKeySettingsDesign.Card(new StackPanel
        {
            Children = { SoftKeySettingsDesign.Heading("Placering"), grid }
        });
        placementCard.Margin = new Thickness(0, 0, 0, 10);
        Children.Add(placementCard);

        var size = SoftKeySettingsDesign.SliderRow("Aktiveringsytans storlek", areaSize, EdgeLaunchSettings.Default.SizePercent,
            EdgeLaunchSettings.MinSize, EdgeLaunchSettings.MaxSize, 1, "%");
        Children.Add(SoftKeySettingsDesign.Card(new StackPanel
        {
            Children =
            {
                size,
                new TextBlock
                {
                    Text = "Storleken räknas från skärmens kortsida. Vid kantstart ligger ytan mitt på den valda kanten.",
                    Foreground = SoftKeyPopupDesign.SecondaryText, FontSize = 12, TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 7, 0, 0)
                }
            }
        }));
        positions[position].IsChecked = true;
        areaSize.ValueChanged += (_, _) =>
        {
            RefreshPreview();
            Changed?.Invoke();
        };
    }

    internal void Load(EdgeLaunchSettings settings)
    {
        settings = settings.Normalize();
        positions[settings.Position].IsChecked = true;
        areaSize.Value = settings.SizePercent;
    }

    void RefreshPreview()
    {
        if (!WindowPositioning.TryPrimaryWorkArea(out var area)) return;
        var settings = Settings;
        var zone = settings.Target(area);
        string label = Array.Find(Placements, option => option.Position == settings.Position).Label;
        previewSize.Text = $"{label} · Aktiveringsyta {zone.Right - zone.Left} × {zone.Bottom - zone.Top} px";
        AutomationProperties.SetName(simulator, previewSize.Text);
        if (simulator.ActualWidth <= 0) return;

        double width = area.Right - area.Left, height = area.Bottom - area.Top;
        double scale = Math.Min(simulator.ActualWidth / width, simulator.ActualHeight / height);
        double left = (simulator.ActualWidth - width * scale) / 2, top = (simulator.ActualHeight - height * scale) / 2;
        Place(desktop, area);
        Place(target, zone);
        Place(startPanel, settings.Align(area, Math.Min((int)width, 116), Math.Min((int)height, 36)));

        void Place(FrameworkElement element, Native.RECT bounds)
        {
            Canvas.SetLeft(element, left + (bounds.Left - area.Left) * scale);
            Canvas.SetTop(element, top + (bounds.Top - area.Top) * scale);
            element.Width = (bounds.Right - bounds.Left) * scale;
            element.Height = (bounds.Bottom - bounds.Top) * scale;
        }
    }
}
