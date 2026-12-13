using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;

static class SoftKeyScrollDesign
{
    public static readonly Style ScrollBarStyle = CreateScrollBarStyle();

    public static Border CreateEdgeFade(bool bottom)
    {
        var edge = Color.FromArgb(0xF5, 0xFD, 0xFC, 0xFA);
        var clear = Color.FromArgb(0x00, 0xFD, 0xFC, 0xFA);
        var brush = new LinearGradientBrush(bottom ? clear : edge, bottom ? edge : clear,
            new Point(0, 0), new Point(0, 1));
        brush.Freeze();
        return new Border
        {
            Height = 16,
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed,
            VerticalAlignment = bottom ? VerticalAlignment.Bottom : VerticalAlignment.Top,
            Margin = new Thickness(4, 0, 18, bottom ? 1 : 0),
            Background = brush
        };
    }

    internal static ScrollViewer FindScrollViewer(DependencyObject root)
    {
        if (root == null) return null;
        if (root is ScrollViewer viewer) return viewer;
        int count = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            var found = FindScrollViewer(VisualTreeHelper.GetChild(root, i));
            if (found != null) return found;
        }
        return null;
    }

    static Style CreateScrollBarStyle() => (Style)XamlReader.Parse("""
        <Style xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
               xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
               TargetType="{x:Type ScrollBar}">
            <Setter Property="Width" Value="16"/>
            <Setter Property="MinWidth" Value="16"/>
            <Setter Property="Background" Value="Transparent"/>
            <Setter Property="SnapsToDevicePixels" Value="True"/>
            <Setter Property="Focusable" Value="False"/>
            <Setter Property="Template">
                <Setter.Value>
                    <ControlTemplate TargetType="{x:Type ScrollBar}">
                        <Grid Margin="2,5,4,5" Background="Transparent">
                            <Border x:Name="TrackPill" Width="8" HorizontalAlignment="Center" CornerRadius="4"
                                    Background="#EFECE5" Opacity="0" IsHitTestVisible="False"/>
                            <Track x:Name="PART_Track" IsDirectionReversed="True">
                                <Track.DecreaseRepeatButton>
                                    <RepeatButton Command="{x:Static ScrollBar.PageUpCommand}" OverridesDefaultStyle="True"
                                                  Focusable="False" IsTabStop="False" Background="Transparent">
                                        <RepeatButton.Template>
                                            <ControlTemplate TargetType="{x:Type RepeatButton}">
                                                <Border Background="Transparent"/>
                                            </ControlTemplate>
                                        </RepeatButton.Template>
                                    </RepeatButton>
                                </Track.DecreaseRepeatButton>
                                <Track.IncreaseRepeatButton>
                                    <RepeatButton Command="{x:Static ScrollBar.PageDownCommand}" OverridesDefaultStyle="True"
                                                  Focusable="False" IsTabStop="False" Background="Transparent">
                                        <RepeatButton.Template>
                                            <ControlTemplate TargetType="{x:Type RepeatButton}">
                                                <Border Background="Transparent"/>
                                            </ControlTemplate>
                                        </RepeatButton.Template>
                                    </RepeatButton>
                                </Track.IncreaseRepeatButton>
                                <Track.Thumb>
                                    <Thumb x:Name="Thumb" Focusable="False" MinHeight="28" Cursor="Hand">
                                        <Thumb.Template>
                                            <ControlTemplate TargetType="{x:Type Thumb}">
                                                <Border Background="Transparent">
                                                    <Border x:Name="Pill" Width="6" CornerRadius="3"
                                                            HorizontalAlignment="Center" Background="#C3BDB1"/>
                                                </Border>
                                                <ControlTemplate.Triggers>
                                                    <DataTrigger Binding="{Binding IsMouseOver, RelativeSource={RelativeSource AncestorType={x:Type ScrollBar}}}" Value="True">
                                                        <Setter TargetName="Pill" Property="Width" Value="8"/>
                                                        <Setter TargetName="Pill" Property="CornerRadius" Value="4"/>
                                                        <Setter TargetName="Pill" Property="Background" Value="#5D85A8"/>
                                                    </DataTrigger>
                                                    <Trigger Property="IsMouseOver" Value="True">
                                                        <Setter TargetName="Pill" Property="Width" Value="8"/>
                                                        <Setter TargetName="Pill" Property="CornerRadius" Value="4"/>
                                                        <Setter TargetName="Pill" Property="Background" Value="#5D85A8"/>
                                                    </Trigger>
                                                    <Trigger Property="IsDragging" Value="True">
                                                        <Setter TargetName="Pill" Property="Width" Value="8"/>
                                                        <Setter TargetName="Pill" Property="CornerRadius" Value="4"/>
                                                        <Setter TargetName="Pill" Property="Background" Value="#2B577C"/>
                                                    </Trigger>
                                                </ControlTemplate.Triggers>
                                            </ControlTemplate>
                                        </Thumb.Template>
                                    </Thumb>
                                </Track.Thumb>
                            </Track>
                        </Grid>
                        <ControlTemplate.Triggers>
                            <Trigger Property="IsMouseOver" Value="True">
                                <Setter TargetName="TrackPill" Property="Opacity" Value="1"/>
                            </Trigger>
                            <DataTrigger Binding="{Binding IsDragging, ElementName=Thumb}" Value="True">
                                <Setter TargetName="TrackPill" Property="Opacity" Value="1"/>
                            </DataTrigger>
                            <Trigger Property="IsEnabled" Value="False">
                                <Setter Property="Opacity" Value="0.45"/>
                            </Trigger>
                        </ControlTemplate.Triggers>
                    </ControlTemplate>
                </Setter.Value>
            </Setter>
            <Style.Triggers>
                <Trigger Property="Orientation" Value="Horizontal">
                    <Setter Property="Width" Value="Auto"/>
                    <Setter Property="MinWidth" Value="0"/>
                    <Setter Property="Height" Value="16"/>
                    <Setter Property="MinHeight" Value="16"/>
                    <Setter Property="Template">
                        <Setter.Value>
                            <ControlTemplate TargetType="{x:Type ScrollBar}">
                                <Grid Margin="5,2,5,4" Background="Transparent">
                                    <Border x:Name="TrackPill" Height="8" VerticalAlignment="Center" CornerRadius="4"
                                            Background="#EFECE5" Opacity="0" IsHitTestVisible="False"/>
                                    <Track x:Name="PART_Track" IsDirectionReversed="False">
                                        <Track.DecreaseRepeatButton>
                                            <RepeatButton Command="{x:Static ScrollBar.PageLeftCommand}" OverridesDefaultStyle="True"
                                                          Focusable="False" IsTabStop="False" Background="Transparent">
                                                <RepeatButton.Template>
                                                    <ControlTemplate TargetType="{x:Type RepeatButton}">
                                                        <Border Background="Transparent"/>
                                                    </ControlTemplate>
                                                </RepeatButton.Template>
                                            </RepeatButton>
                                        </Track.DecreaseRepeatButton>
                                        <Track.IncreaseRepeatButton>
                                            <RepeatButton Command="{x:Static ScrollBar.PageRightCommand}" OverridesDefaultStyle="True"
                                                          Focusable="False" IsTabStop="False" Background="Transparent">
                                                <RepeatButton.Template>
                                                    <ControlTemplate TargetType="{x:Type RepeatButton}">
                                                        <Border Background="Transparent"/>
                                                    </ControlTemplate>
                                                </RepeatButton.Template>
                                            </RepeatButton>
                                        </Track.IncreaseRepeatButton>
                                        <Track.Thumb>
                                            <Thumb x:Name="Thumb" Focusable="False" MinWidth="28" Cursor="Hand">
                                                <Thumb.Template>
                                                    <ControlTemplate TargetType="{x:Type Thumb}">
                                                        <Border Background="Transparent">
                                                            <Border x:Name="Pill" Height="6" CornerRadius="3"
                                                                    VerticalAlignment="Center" Background="#C3BDB1"/>
                                                        </Border>
                                                        <ControlTemplate.Triggers>
                                                            <DataTrigger Binding="{Binding IsMouseOver, RelativeSource={RelativeSource AncestorType={x:Type ScrollBar}}}" Value="True">
                                                                <Setter TargetName="Pill" Property="Height" Value="8"/>
                                                                <Setter TargetName="Pill" Property="CornerRadius" Value="4"/>
                                                                <Setter TargetName="Pill" Property="Background" Value="#5D85A8"/>
                                                            </DataTrigger>
                                                            <Trigger Property="IsMouseOver" Value="True">
                                                                <Setter TargetName="Pill" Property="Height" Value="8"/>
                                                                <Setter TargetName="Pill" Property="CornerRadius" Value="4"/>
                                                                <Setter TargetName="Pill" Property="Background" Value="#5D85A8"/>
                                                            </Trigger>
                                                            <Trigger Property="IsDragging" Value="True">
                                                                <Setter TargetName="Pill" Property="Height" Value="8"/>
                                                                <Setter TargetName="Pill" Property="CornerRadius" Value="4"/>
                                                                <Setter TargetName="Pill" Property="Background" Value="#2B577C"/>
                                                            </Trigger>
                                                        </ControlTemplate.Triggers>
                                                    </ControlTemplate>
                                                </Thumb.Template>
                                            </Thumb>
                                        </Track.Thumb>
                                    </Track>
                                </Grid>
                                <ControlTemplate.Triggers>
                                    <Trigger Property="IsMouseOver" Value="True">
                                        <Setter TargetName="TrackPill" Property="Opacity" Value="1"/>
                                    </Trigger>
                                    <DataTrigger Binding="{Binding IsDragging, ElementName=Thumb}" Value="True">
                                        <Setter TargetName="TrackPill" Property="Opacity" Value="1"/>
                                    </DataTrigger>
                                    <Trigger Property="IsEnabled" Value="False">
                                        <Setter Property="Opacity" Value="0.45"/>
                                    </Trigger>
                                </ControlTemplate.Triggers>
                            </ControlTemplate>
                        </Setter.Value>
                    </Setter>
                </Trigger>
            </Style.Triggers>
        </Style>
        """);
}

sealed class SoftKeyListPager
{
    readonly Button scrollUp;
    readonly Button scrollDown;
    readonly TextBlock rangeText;
    ListBox listBox;
    ScrollViewer scrollViewer;
    Border topFade;
    Border bottomFade;
    double fallbackStride = 36.0;
    int totalCount;
    bool suppressed;

    public StackPanel Control { get; }

    public SoftKeyListPager()
    {
        scrollUp = StepButton("Bläddra upp", "Föregående", "M 7,11 L 7,3 M 3.5,6.5 L 7,3 L 10.5,6.5");
        scrollDown = StepButton("Bläddra ner", "Nästa", "M 7,3 L 7,11 M 3.5,7.5 L 7,11 L 10.5,7.5");
        scrollDown.Margin = new Thickness(6, 0, 10, 0);
        scrollUp.Click += (_, _) => StepScroll(-1);
        scrollDown.Click += (_, _) => StepScroll(1);

        rangeText = new TextBlock
        {
            FontSize = 12,
            Foreground = SoftKeyPopupDesign.SecondaryText,
            VerticalAlignment = VerticalAlignment.Center
        };
        Typography.SetNumeralAlignment(rangeText, FontNumeralAlignment.Tabular);

        Control = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
            Children = { scrollUp, scrollDown, rangeText }
        };
    }

    public void Attach(ListBox list, Border topFade, Border bottomFade, double fallbackStride)
    {
        listBox = list;
        this.topFade = topFade;
        this.bottomFade = bottomFade;
        this.fallbackStride = Math.Max(1.0, fallbackStride);
        VirtualizingPanel.SetScrollUnit(list, ScrollUnit.Pixel);
        list.Loaded += (_, _) =>
        {
            EnsureScrollViewer();
            UpdateNavigation();
        };
        list.SizeChanged += (_, _) =>
        {
            EnsureScrollViewer();
            UpdateNavigation();
        };
    }

    public void Refresh(int itemCount)
    {
        totalCount = Math.Max(0, itemCount);
        EnsureScrollViewer();
        UpdateNavigation();
    }

    public void SetSuppressed(bool value)
    {
        if (suppressed == value) return;
        suppressed = value;
        UpdateNavigation();
    }

    public void StepScroll(int direction)
    {
        EnsureScrollViewer();
        if (scrollViewer == null || scrollViewer.ScrollableHeight <= 0.5) return;
        double stride = MeasureItemStride();
        double step = Math.Max(stride, scrollViewer.ViewportHeight - stride);
        double target = Math.Clamp(scrollViewer.VerticalOffset + direction * step, 0, scrollViewer.ScrollableHeight);
        scrollViewer.ScrollToVerticalOffset(target);
        UpdateNavigation();
    }

    void EnsureScrollViewer()
    {
        if (scrollViewer != null || listBox == null) return;
        listBox.ApplyTemplate();
        scrollViewer = SoftKeyScrollDesign.FindScrollViewer(listBox);
        if (scrollViewer == null) return;
        scrollViewer.ScrollChanged += OnScrollChanged;
        scrollViewer.SizeChanged += OnScrollSizeChanged;
    }

    void OnScrollChanged(object sender, ScrollChangedEventArgs e) => UpdateNavigation();
    void OnScrollSizeChanged(object sender, SizeChangedEventArgs e) => UpdateNavigation();

    double MeasureItemStride()
    {
        if (listBox != null && totalCount > 0)
        {
            int approx = scrollViewer != null
                ? Math.Clamp((int)(scrollViewer.VerticalOffset / fallbackStride), 0, totalCount - 1)
                : 0;
            for (int delta = 0; delta < 6; delta++)
            {
                int idx = approx + delta;
                if (idx >= totalCount) break;
                if (listBox.ItemContainerGenerator.ContainerFromIndex(idx) is ListBoxItem item && item.ActualHeight > 1)
                    return item.ActualHeight + item.Margin.Top + item.Margin.Bottom;
            }
            for (int i = 0; i < totalCount; i++)
            {
                if (listBox.ItemContainerGenerator.ContainerFromIndex(i) is ListBoxItem item && item.ActualHeight > 1)
                    return item.ActualHeight + item.Margin.Top + item.Margin.Bottom;
            }
        }
        return fallbackStride;
    }

    void UpdateNavigation()
    {
        bool hasOverflow = totalCount > 0 && scrollViewer != null && scrollViewer.ScrollableHeight > 0.5;
        if (topFade != null)
            topFade.Visibility = hasOverflow && scrollViewer.VerticalOffset > 1.5 ? Visibility.Visible : Visibility.Collapsed;
        if (bottomFade != null)
            bottomFade.Visibility = hasOverflow && scrollViewer.VerticalOffset < scrollViewer.ScrollableHeight - 1.5
                ? Visibility.Visible
                : Visibility.Collapsed;

        if (!hasOverflow || suppressed)
        {
            Control.Visibility = Visibility.Collapsed;
            return;
        }

        Control.Visibility = Visibility.Visible;
        double stride = MeasureItemStride();
        double offset = scrollViewer.VerticalOffset;
        double scrollable = scrollViewer.ScrollableHeight;
        int visibleSlots = scrollViewer.ViewportHeight > 1
            ? Math.Clamp((int)Math.Floor((scrollViewer.ViewportHeight + 4) / stride), 1, totalCount)
            : 1;

        int firstIndex = scrollable > 0.5
            ? Math.Clamp((int)Math.Round(offset / stride), 0, Math.Max(0, totalCount - visibleSlots))
            : 0;
        if (scrollable > 0.5 && offset >= scrollable - 1)
            firstIndex = Math.Max(0, totalCount - visibleSlots);

        int first = firstIndex + 1;
        int last = Math.Min(totalCount, firstIndex + visibleSlots);
        rangeText.Text = $"Visar {first}\u2013{last} av {totalCount}";

        bool canUp = offset > 0.5;
        bool canDown = offset < scrollable - 0.5;
        SetStepButtonState(scrollUp, canUp);
        SetStepButtonState(scrollDown, canDown);
    }

    static void SetStepButtonState(Button button, bool enabled)
    {
        button.IsEnabled = enabled;
        button.Opacity = enabled ? 1.0 : 0.42;
    }

    static Button StepButton(string accessibleName, string tooltip, string iconGeometry)
    {
        var button = SoftKeyButtonDesign.Action("", primary: false);
        button.Width = 34;
        button.Height = 34;
        button.Margin = new Thickness(0);
        button.Padding = new Thickness(0);
        button.Focusable = false;
        button.ToolTip = tooltip;
        button.Content = new Path
        {
            Data = Geometry.Parse(iconGeometry),
            Width = 13,
            Height = 13,
            Stretch = Stretch.Uniform,
            Stroke = SoftKeyPopupDesign.PrimaryText,
            StrokeThickness = 1.6,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            IsHitTestVisible = false
        };
        AutomationProperties.SetName(button, accessibleName);
        return button;
    }
}
