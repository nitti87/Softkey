using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

static class SoftKeyScrollDesign
{
    public static readonly Style ScrollBarStyle = CreateScrollBarStyle();

    public static Border CreateEdgeFade(bool bottom, Color? surfaceColor = null)
    {
        var baseColor = surfaceColor ?? ((SolidColorBrush)SoftKeyPopupDesign.CardSurface).Color;
        var edge = Color.FromArgb(0xF5, baseColor.R, baseColor.G, baseColor.B);
        var clear = Color.FromArgb(0x00, baseColor.R, baseColor.G, baseColor.B);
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

    internal static Button CreateStepButton(string accessibleName, string tooltip, string iconGeometry)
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

    public static Border CreateFeedbackToast(TextBlock label)
    {
        label.FontSize = 12;
        label.FontWeight = FontWeights.Medium;
        label.TextTrimming = TextTrimming.CharacterEllipsis;
        label.MaxWidth = 370;
        label.VerticalAlignment = VerticalAlignment.Center;
        label.Margin = new Thickness(0);
        label.Visibility = Visibility.Collapsed;

        return new Border
        {
            Child = label,
            IsHitTestVisible = false,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(14, 0, 22, 9),
            CornerRadius = new CornerRadius(8),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12, 5, 12, 5),
            Visibility = Visibility.Collapsed,
            Opacity = 0,
            RenderTransform = new TranslateTransform(0, 6),
            Effect = new DropShadowEffect
            {
                Color = SoftKeyTheme.Rgb(0x202B35),
                Opacity = 0.14,
                BlurRadius = 8,
                ShadowDepth = 2,
                Direction = 270
            },
            SnapsToDevicePixels = true
        };
    }

    public static void SetFeedbackToast(Border toast, TextBlock label, string message, bool error)
    {
        var transform = (TranslateTransform)toast.RenderTransform;
        toast.BeginAnimation(UIElement.OpacityProperty, null);
        transform.BeginAnimation(TranslateTransform.YProperty, null);
        bool animate = SystemParameters.ClientAreaAnimation && toast.IsLoaded;

        if (string.IsNullOrEmpty(message))
        {
            label.Text = "";
            label.ToolTip = null;
            label.Visibility = Visibility.Collapsed;
            if (toast.Visibility != Visibility.Visible)
            {
                toast.Opacity = 0;
                transform.Y = 6;
                return;
            }
            if (!animate)
            {
                toast.Opacity = 0;
                transform.Y = 6;
                toast.Visibility = Visibility.Collapsed;
                return;
            }
            var fadeOut = new DoubleAnimation(toast.Opacity, 0, TimeSpan.FromMilliseconds(140))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            fadeOut.Completed += (_, _) =>
            {
                if (string.IsNullOrEmpty(label.Text)) toast.Visibility = Visibility.Collapsed;
            };
            toast.BeginAnimation(UIElement.OpacityProperty, fadeOut);
            transform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(transform.Y, 6, TimeSpan.FromMilliseconds(140))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            });
            return;
        }

        label.Text = message;
        label.ToolTip = message;
        label.Visibility = Visibility.Visible;
        if (error)
        {
            toast.Background = SoftKeyPopupDesign.ErrorSurface;
            toast.BorderBrush = SoftKeyPopupDesign.ErrorBorder;
            label.Foreground = SoftKeyPopupDesign.ErrorText;
        }
        else
        {
            toast.Background = SoftKeyPopupDesign.TitleBarSurface;
            toast.BorderBrush = SoftKeyPopupDesign.CardBorder;
            label.Foreground = SoftKeyPopupDesign.PrimaryText;
        }

        toast.Visibility = Visibility.Visible;
        if (!animate)
        {
            toast.Opacity = 1;
            transform.Y = 0;
            return;
        }
        double startY = toast.Opacity < 0.05 ? 6 : transform.Y;
        toast.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(toast.Opacity, 1, TimeSpan.FromMilliseconds(160))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        });
        transform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(startY, 0, TimeSpan.FromMilliseconds(160))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        });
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

    static Style CreateScrollBarStyle()
    {
        var style = (Style)XamlReader.Parse("""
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
                                    Background="{DynamicResource TrackSurface}" Opacity="0" IsHitTestVisible="False"/>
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
                                                            HorizontalAlignment="Center" Background="{DynamicResource ThumbFace}"/>
                                                </Border>
                                                <ControlTemplate.Triggers>
                                                    <DataTrigger Binding="{Binding IsMouseOver, RelativeSource={RelativeSource AncestorType={x:Type ScrollBar}}}" Value="True">
                                                        <Setter TargetName="Pill" Property="Width" Value="8"/>
                                                        <Setter TargetName="Pill" Property="CornerRadius" Value="4"/>
                                                        <Setter TargetName="Pill" Property="Background" Value="{DynamicResource ThumbHover}"/>
                                                    </DataTrigger>
                                                    <Trigger Property="IsMouseOver" Value="True">
                                                        <Setter TargetName="Pill" Property="Width" Value="8"/>
                                                        <Setter TargetName="Pill" Property="CornerRadius" Value="4"/>
                                                        <Setter TargetName="Pill" Property="Background" Value="{DynamicResource ThumbHover}"/>
                                                    </Trigger>
                                                    <Trigger Property="IsDragging" Value="True">
                                                        <Setter TargetName="Pill" Property="Width" Value="8"/>
                                                        <Setter TargetName="Pill" Property="CornerRadius" Value="4"/>
                                                        <Setter TargetName="Pill" Property="Background" Value="{DynamicResource ThumbPressed}"/>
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
                                            Background="{DynamicResource TrackSurface}" Opacity="0" IsHitTestVisible="False"/>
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
                                                                    VerticalAlignment="Center" Background="{DynamicResource ThumbFace}"/>
                                                        </Border>
                                                        <ControlTemplate.Triggers>
                                                            <DataTrigger Binding="{Binding IsMouseOver, RelativeSource={RelativeSource AncestorType={x:Type ScrollBar}}}" Value="True">
                                                                <Setter TargetName="Pill" Property="Height" Value="8"/>
                                                                <Setter TargetName="Pill" Property="CornerRadius" Value="4"/>
                                                                <Setter TargetName="Pill" Property="Background" Value="{DynamicResource ThumbHover}"/>
                                                            </DataTrigger>
                                                            <Trigger Property="IsMouseOver" Value="True">
                                                                <Setter TargetName="Pill" Property="Height" Value="8"/>
                                                                <Setter TargetName="Pill" Property="CornerRadius" Value="4"/>
                                                                <Setter TargetName="Pill" Property="Background" Value="{DynamicResource ThumbHover}"/>
                                                            </Trigger>
                                                            <Trigger Property="IsDragging" Value="True">
                                                                <Setter TargetName="Pill" Property="Height" Value="8"/>
                                                                <Setter TargetName="Pill" Property="CornerRadius" Value="4"/>
                                                                <Setter TargetName="Pill" Property="Background" Value="{DynamicResource ThumbPressed}"/>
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
        style.Resources["TrackSurface"] = SoftKeyTheme.Paint(0xEFECE5, 0x313943);
        style.Resources["ThumbFace"] = SoftKeyTheme.Paint(0xC3BDB1, 0x798899);
        style.Resources["ThumbHover"] = SoftKeyKeyDesign.HoverBorder;
        style.Resources["ThumbPressed"] = SoftKeyTheme.Paint(0x2B577C, 0x96D3FF);
        return style;
    }
}

sealed class SoftKeySmoothScroller
{
    readonly DispatcherTimer timer = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(12) };
    ScrollViewer scrollViewer;
    Func<double> readWheelStep;
    Func<double> readPageStep;
    bool attachedCommandHandler;
    bool isAnimating;
    double startOffset;
    double targetOffset;
    double startTimeMs;
    double durationMs;
    double lastAnimatedOffset;

    public bool IsAnimating => isAnimating;
    public event Action ScrollUpdated;

    public SoftKeySmoothScroller()
    {
        timer.Tick += OnTick;
    }

    public void Attach(ScrollViewer viewer, FrameworkElement commandHost = null,
        Func<double> wheelStep = null, Func<double> pageStep = null)
    {
        if (scrollViewer == viewer) return;
        scrollViewer = viewer;
        readWheelStep = wheelStep;
        readPageStep = pageStep;
        if (scrollViewer == null) return;

        var host = commandHost ?? scrollViewer;
        if (!attachedCommandHandler)
        {
            host.AddHandler(Thumb.DragStartedEvent, new DragStartedEventHandler((_, _) => Cancel()));
            CommandManager.AddPreviewExecutedHandler(host, OnPreviewExecuted);
            host.Unloaded += (_, _) => Cancel();
            attachedCommandHandler = true;
        }

        scrollViewer.ScrollChanged += OnScrollChanged;
        scrollViewer.PreviewMouseWheel += OnPreviewMouseWheel;
    }

    public void AnimateBy(double delta, double durationMs)
    {
        if (scrollViewer == null || scrollViewer.ScrollableHeight <= 0.5) return;
        double origin = isAnimating ? targetOffset : scrollViewer.VerticalOffset;
        AnimateTo(origin + delta, durationMs);
    }

    public void AnimateTo(double target, double durationMs)
    {
        if (scrollViewer == null || scrollViewer.ScrollableHeight <= 0.5) return;
        target = Math.Clamp(target, 0, scrollViewer.ScrollableHeight);
        if (!SystemParameters.ClientAreaAnimation || durationMs <= 0 || Math.Abs(target - scrollViewer.VerticalOffset) < 0.5)
        {
            Cancel();
            scrollViewer.ScrollToVerticalOffset(target);
            ScrollUpdated?.Invoke();
            return;
        }

        startOffset = scrollViewer.VerticalOffset;
        targetOffset = target;
        startTimeMs = Stopwatch.GetElapsedTime(0).TotalMilliseconds;
        this.durationMs = durationMs;
        lastAnimatedOffset = startOffset;
        isAnimating = true;
        timer.Start();
    }

    public void Cancel()
    {
        isAnimating = false;
        timer.Stop();
    }

    void OnPreviewExecuted(object sender, ExecutedRoutedEventArgs e)
    {
        if (scrollViewer == null || scrollViewer.ScrollableHeight <= 0.5) return;
        if (e.Command != ScrollBar.PageUpCommand && e.Command != ScrollBar.PageDownCommand) return;
        double step = readPageStep?.Invoke() ?? Math.Max(48, scrollViewer.ViewportHeight * 0.72);
        AnimateBy(e.Command == ScrollBar.PageUpCommand ? -step : step, 240);
        e.Handled = true;
    }

    void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (scrollViewer == null || scrollViewer.ScrollableHeight <= 0.5) return;
        double baseStep = readWheelStep?.Invoke() ?? 48.0;
        double delta = -(e.Delta / 120.0) * baseStep;
        AnimateBy(delta, 180);
        e.Handled = true;
    }

    void OnTick(object sender, EventArgs e)
    {
        if (!isAnimating || scrollViewer == null || scrollViewer.ScrollableHeight <= 0.5)
        {
            Cancel();
            return;
        }

        double elapsed = Stopwatch.GetElapsedTime(0).TotalMilliseconds - startTimeMs;
        double t = Math.Clamp(elapsed / durationMs, 0.0, 1.0);
        double eased = 1.0 - Math.Pow(1.0 - t, 3.0);
        double clampedTarget = Math.Clamp(targetOffset, 0, scrollViewer.ScrollableHeight);
        double next = t >= 1.0
            ? clampedTarget
            : Math.Clamp(startOffset + (clampedTarget - startOffset) * eased, 0, scrollViewer.ScrollableHeight);
        lastAnimatedOffset = next;
        scrollViewer.ScrollToVerticalOffset(next);
        if (t >= 1.0) Cancel();
        ScrollUpdated?.Invoke();
    }

    void OnScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (isAnimating && Math.Abs(scrollViewer.VerticalOffset - lastAnimatedOffset) > 1.5)
            Cancel();
        ScrollUpdated?.Invoke();
    }
}

sealed class SoftKeyListPager
{
    readonly Button scrollUp;
    readonly Button scrollDown;
    readonly TextBlock rangeText;
    readonly SoftKeySmoothScroller scroller = new();
    ListBox listBox;
    ScrollViewer scrollViewer;
    Border topFade;
    Border bottomFade;
    double fallbackStride = 36.0;
    int totalCount;
    bool suppressed;

    internal bool IsAnimating => scroller.IsAnimating;
    public StackPanel Control { get; }

    public SoftKeyListPager()
    {
        scroller.ScrollUpdated += UpdateNavigation;
        scrollUp = SoftKeyScrollDesign.CreateStepButton("Bläddra upp", "Föregående", "M 7,11 L 7,3 M 3.5,6.5 L 7,3 L 10.5,6.5");
        scrollDown = SoftKeyScrollDesign.CreateStepButton("Bläddra ner", "Nästa", "M 7,3 L 7,11 M 3.5,7.5 L 7,11 L 10.5,7.5");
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
        int nextCount = Math.Max(0, itemCount);
        if (nextCount != totalCount) scroller.Cancel();
        totalCount = nextCount;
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
        scroller.AnimateBy(direction * StepSize(), 240);
    }

    double StepSize()
    {
        double stride = MeasureItemStride();
        return scrollViewer != null ? Math.Max(stride, scrollViewer.ViewportHeight - stride) : stride;
    }

    void EnsureScrollViewer()
    {
        if (scrollViewer != null || listBox == null) return;
        listBox.ApplyTemplate();
        scrollViewer = SoftKeyScrollDesign.FindScrollViewer(listBox);
        if (scrollViewer == null) return;
        scroller.Attach(scrollViewer, listBox, () => MeasureItemStride() * 2.5, StepSize);
        scrollViewer.SizeChanged += (_, _) => UpdateNavigation();
    }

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
}
