using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

sealed class SavedSuggestionPickerChrome
{
    readonly Border countBadge;
    readonly TextBlock countText;
    readonly StackPanel pager;
    readonly Button scrollUp;
    readonly Button scrollDown;
    readonly TextBlock rangeText;
    ScrollViewer scrollViewer;
    Panel rowsPanel;
    int totalCount;

    internal SavedSuggestionPickerChrome(Border countBadge, TextBlock countText,
        StackPanel pager, Button scrollUp, Button scrollDown, TextBlock rangeText)
    {
        this.countBadge = countBadge;
        this.countText = countText;
        this.pager = pager;
        this.scrollUp = scrollUp;
        this.scrollDown = scrollDown;
        this.rangeText = rangeText;
        this.scrollUp.Click += (_, _) => StepScroll(-1);
        this.scrollDown.Click += (_, _) => StepScroll(1);
    }

    public void AttachList(ScrollViewer viewer, Panel rows)
    {
        if (scrollViewer != null)
        {
            scrollViewer.ScrollChanged -= OnScrollChanged;
            scrollViewer.PreviewMouseWheel -= OnPreviewMouseWheel;
        }
        scrollViewer = viewer;
        rowsPanel = rows;
        if (scrollViewer != null)
        {
            scrollViewer.ScrollChanged += OnScrollChanged;
            scrollViewer.PreviewMouseWheel += OnPreviewMouseWheel;
        }
        UpdateNavigation();
    }

    public void SetBadgeCount(int? count)
    {
        if (count is null or <= 0)
        {
            countBadge.Visibility = Visibility.Collapsed;
            countText.Text = "";
            return;
        }
        countText.Text = $"{count.Value} st";
        countBadge.Visibility = Visibility.Visible;
    }

    public void SetResultCount(int count)
    {
        totalCount = Math.Max(0, count);
        UpdateNavigation();
    }

    public void StepScroll(int direction)
    {
        if (scrollViewer == null || totalCount <= SavedSuggestionPickerDesign.VisibleCardSlots) return;
        double step = EstimateCardStride() * SavedSuggestionPickerDesign.VisibleCardSlots;
        if (scrollViewer.ViewportHeight > 1) step = Math.Max(EstimateCardStride(), scrollViewer.ViewportHeight);
        double target = Math.Clamp(scrollViewer.VerticalOffset + direction * step, 0, scrollViewer.ScrollableHeight);
        scrollViewer.ScrollToVerticalOffset(target);
        UpdateNavigation();
    }

    void OnScrollChanged(object sender, ScrollChangedEventArgs e) => UpdateNavigation();

    void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (scrollViewer == null || scrollViewer.ScrollableHeight <= 0.5) return;
        double delta = -Math.Sign(e.Delta) * EstimateCardStride();
        double target = Math.Clamp(scrollViewer.VerticalOffset + delta, 0, scrollViewer.ScrollableHeight);
        scrollViewer.ScrollToVerticalOffset(target);
        e.Handled = true;
    }

    double EstimateCardStride()
    {
        if (rowsPanel is { Children.Count: > 0 } && rowsPanel.Children[0] is FrameworkElement first && first.ActualHeight > 1)
            return first.ActualHeight + first.Margin.Top + first.Margin.Bottom;
        return SavedSuggestionPickerDesign.EstimatedCardStride;
    }

    void UpdateNavigation()
    {
        if (totalCount <= SavedSuggestionPickerDesign.VisibleCardSlots || scrollViewer == null)
        {
            pager.Visibility = Visibility.Collapsed;
            return;
        }

        pager.Visibility = Visibility.Visible;
        double stride = EstimateCardStride();
        double offset = scrollViewer.VerticalOffset;
        double scrollable = scrollViewer.ScrollableHeight;
        int visibleSlots = scrollViewer.ViewportHeight > 1
            ? Math.Clamp((int)Math.Floor((scrollViewer.ViewportHeight + 4) / stride), 1, totalCount)
            : Math.Min(SavedSuggestionPickerDesign.VisibleCardSlots, totalCount);

        int firstIndex = scrollable > 0.5
            ? Math.Clamp((int)Math.Round(offset / stride), 0, Math.Max(0, totalCount - visibleSlots))
            : 0;
        if (scrollable > 0.5 && offset >= scrollable - 1)
            firstIndex = Math.Max(0, totalCount - visibleSlots);

        int first = firstIndex + 1;
        int last = Math.Min(totalCount, firstIndex + visibleSlots);
        rangeText.Text = $"Visar {first}\u2013{last} av {totalCount}";

        bool canUp = offset > 0.5;
        bool canDown = scrollable > 0.5 ? offset < scrollable - 0.5 : totalCount > visibleSlots;
        SetStepButtonState(scrollUp, canUp);
        SetStepButtonState(scrollDown, canDown);
    }

    static void SetStepButtonState(Button button, bool enabled)
    {
        button.IsEnabled = enabled;
        button.Opacity = enabled ? 1.0 : 0.42;
    }
}

static class SavedSuggestionPickerDesign
{
    public const int VisibleCardSlots = 4;
    public const double EstimatedCardStride = 62.0;
    public const double CardMinHeight = 54.0;
    const double ListMaxHeight = 252.0;
    static readonly Style CardStyle = CreateCardStyle();
    static readonly Style ClearButtonStyle = CreateClearButtonStyle();

    public static SavedSuggestionPickerChrome Configure(Window window, UIElement body, UIElement titleIcon = null)
    {
        SoftKeyPopupDesign.ConfigureWindow(window);
        window.ShowInTaskbar = false;

        var countText = new TextBlock
        {
            FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.SecondaryText,
            VerticalAlignment = VerticalAlignment.Center
        };
        var countBadge = new Border
        {
            Background = SoftKeyKeyDesign.TraySurface,
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(7, 2, 7, 2),
            Visibility = Visibility.Collapsed,
            Child = countText
        };

        var scrollUp = StepButton("Bläddra upp", "Föregående", "M 7,11 L 7,3 M 3.5,6.5 L 7,3 L 10.5,6.5");
        var scrollDown = StepButton("Bläddra ner", "Nästa", "M 7,3 L 7,11 M 3.5,7.5 L 7,11 L 10.5,7.5");
        scrollDown.Margin = new Thickness(6, 0, 10, 0);
        var rangeText = new TextBlock
        {
            FontSize = 12, Foreground = SoftKeyPopupDesign.SecondaryText,
            VerticalAlignment = VerticalAlignment.Center
        };
        var pager = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed
        };
        pager.Children.Add(scrollUp);
        pager.Children.Add(scrollDown);
        pager.Children.Add(rangeText);

        var close = SoftKeyButtonDesign.Action("Stäng", primary: false);
        close.IsCancel = true;
        close.Click += (_, _) => window.Close();

        var footer = new DockPanel { LastChildFill = false };
        DockPanel.SetDock(pager, Dock.Left);
        DockPanel.SetDock(close, Dock.Right);
        footer.Children.Add(pager);
        footer.Children.Add(close);

        var sections = SoftKeyPopupDesign.Sections(478, body, footer, new Thickness(8, 5, 8, 7));
        window.Content = SoftKeyPopupDesign.Frame(window.Title, sections, window.Close, window.DragMove, titleIcon, countBadge);
        return new SavedSuggestionPickerChrome(countBadge, countText, pager, scrollUp, scrollDown, rangeText);
    }

    public static ScrollViewer ScrollCards(Panel rows) => new()
    {
        Content = rows, MaxHeight = ListMaxHeight, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false
    };

    public static Border SearchField(TextBox search, string placeholderText)
    {
        var icon = new Path
        {
            Data = Geometry.Parse("M 11,11 L 15,15 M 12,7 A 5,5 0 1 1 2,7 A 5,5 0 1 1 12,7"),
            Stroke = SoftKeyPopupDesign.ActionText, StrokeThickness = 1.5, Stretch = Stretch.Uniform,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
            Width = 15, Height = 15, Margin = new Thickness(10, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };
        var placeholder = new TextBlock
        {
            Text = placeholderText, Foreground = SoftKeyPopupDesign.ActionText, Opacity = 0.72, FontSize = 13,
            IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 8, 0)
        };
        var clear = new Button
        {
            Style = ClearButtonStyle,
            Width = 30, Height = 30, Margin = new Thickness(2, 0, 4, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Focusable = false, ToolTip = "Rensa sökning",
            Visibility = Visibility.Collapsed,
            Content = new Path
            {
                Data = Geometry.Parse("M 3,3 L 11,11 M 11,3 L 3,11"),
                Width = 10, Height = 10, Stretch = Stretch.Uniform,
                Stroke = SoftKeyPopupDesign.SecondaryText, StrokeThickness = 1.5,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                IsHitTestVisible = false
            }
        };
        AutomationProperties.SetName(clear, "Rensa sökning");
        clear.Click += (_, _) =>
        {
            search.Text = "";
            search.Focus();
        };

        AutomationProperties.SetName(search, placeholderText);
        DockPanel.SetDock(icon, Dock.Left);
        DockPanel.SetDock(clear, Dock.Right);
        var content = new DockPanel { Children = { icon, clear, new Grid { Children = { search, placeholder } } } };
        var field = new Border
        {
            Height = 38, Margin = new Thickness(7, 4, 7, 5), Background = SoftKeyPopupDesign.CardSurface,
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(9),
            BorderBrush = SoftKeyPopupDesign.ControlOutline, Child = content
        };
        search.GotKeyboardFocus += (_, _) =>
        {
            field.BorderBrush = SoftKeyPopupDesign.Accent;
            field.BorderThickness = new Thickness(1.5);
        };
        search.LostKeyboardFocus += (_, _) =>
        {
            field.BorderBrush = SoftKeyPopupDesign.ControlOutline;
            field.BorderThickness = new Thickness(1);
        };
        void SyncSearchState()
        {
            bool empty = search.Text.Length == 0;
            placeholder.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            clear.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        }
        search.TextChanged += (_, _) => SyncSearchState();
        SyncSearchState();
        return field;
    }

    public static StackPanel SecurityBanner(string text)
    {
        var shield = new Path
        {
            Data = Geometry.Parse("M 8,1.5 L 14,4 V 8.3 C 14,12 11.4,14.7 8,16 C 4.6,14.7 2,12 2,8.3 V 4 Z M 5.4,8.6 L 7.2,10.4 L 10.8,6.7"),
            Width = 14, Height = 15, Stretch = Stretch.Uniform,
            Stroke = SoftKeyPopupDesign.ActionText, StrokeThickness = 1.5,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
            Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false
        };
        var label = new TextBlock
        {
            Text = text, FontSize = 12, Foreground = SoftKeyPopupDesign.SecondaryText,
            VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap
        };
        var banner = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(9, 4, 9, 4),
            VerticalAlignment = VerticalAlignment.Center
        };
        banner.Children.Add(shield);
        banner.Children.Add(label);
        return banner;
    }

    public static Border LoadingCard(UIElement icon, string heading, string detail)
    {
        var tile = new Border
        {
            Width = 38, Height = 38, CornerRadius = new CornerRadius(10),
            Background = SoftKeyPopupDesign.ActionSurface, Margin = new Thickness(0, 0, 12, 0),
            VerticalAlignment = VerticalAlignment.Center, Child = icon
        };
        var titleBlock = new TextBlock
        {
            Text = heading, FontSize = 14, FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.PrimaryText, TextWrapping = TextWrapping.Wrap
        };
        var detailBlock = new TextBlock
        {
            Text = detail, FontSize = 12, Foreground = SoftKeyPopupDesign.SecondaryText,
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 8)
        };
        var bar = new ProgressBar
        {
            Height = 5, IsIndeterminate = true,
            Foreground = SoftKeyPopupDesign.Accent, Background = SoftKeyKeyDesign.TraySurface,
            Template = SoftKeyPopupDesign.ProgressTemplate
        };
        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        stack.Children.Add(titleBlock);
        stack.Children.Add(detailBlock);
        stack.Children.Add(bar);

        var row = new DockPanel();
        DockPanel.SetDock(tile, Dock.Left);
        row.Children.Add(tile);
        row.Children.Add(stack);

        return new Border
        {
            Background = SoftKeyPopupDesign.CardSurface,
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(SoftKeyPopupDesign.CardCornerRadius),
            Padding = new Thickness(12, 11, 14, 11),
            Margin = new Thickness(7, 5, 7, 5),
            Child = row
        };
    }

    public static Button Card(string title, UIElement icon, string detail = null,
        bool showLockDot = false, bool tabularDetail = false, bool subtleDetail = false, string accessibleName = null)
    {
        UIElement tileChild = icon;
        if (showLockDot)
        {
            var badgeGrid = new Grid();
            badgeGrid.Children.Add(icon);
            var tinyLock = new Path
            {
                Width = 9, Height = 10, Stretch = Stretch.Uniform,
                Stroke = SoftKeyPopupDesign.ActionText, Fill = SoftKeyPopupDesign.ActionText,
                StrokeThickness = 1.2,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 3, 3),
                Data = Geometry.Parse("M 4,6 V 4 A 3,3 0 0 1 10,4 V 6 M 2.5,6 H 11.5 V 12.5 H 2.5 Z")
            };
            badgeGrid.Children.Add(tinyLock);
            tileChild = badgeGrid;
        }
        var mark = new Border
        {
            Width = 38, Height = 38, CornerRadius = new CornerRadius(10),
            Background = SoftKeyPopupDesign.ActionSurface, Margin = new Thickness(0, 0, 12, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = tileChild
        };
        var fillCue = new TextBlock
        {
            Text = "Fyll i", FontSize = 12.5, FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.Accent, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 4, 0), Opacity = 0.0
        };
        var arrow = new Path
        {
            Data = Geometry.Parse("M 3,2 L 7,6 L 3,10"), Width = 10, Height = 11,
            Stroke = SoftKeyPopupDesign.ActionText, StrokeThickness = 1.35, StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, Stretch = Stretch.Uniform,
            Margin = new Thickness(2, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center
        };
        var trailing = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center
        };
        trailing.Children.Add(fillCue);
        trailing.Children.Add(arrow);

        DockPanel.SetDock(mark, Dock.Left);
        DockPanel.SetDock(trailing, Dock.Right);
        var content = new DockPanel { IsHitTestVisible = false };
        content.Children.Add(mark);
        content.Children.Add(trailing);

        var labels = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        labels.Children.Add(new TextBlock
        {
            Text = title, TextWrapping = TextWrapping.Wrap, Foreground = SoftKeyPopupDesign.PrimaryText,
            FontSize = 14.5, FontWeight = FontWeights.SemiBold
        });
        if (detail != null)
        {
            var detailBlock = new TextBlock
            {
                Text = detail, TextWrapping = TextWrapping.Wrap,
                Foreground = subtleDetail ? SoftKeyPopupDesign.SecondaryText : SoftKeyPopupDesign.ActionText,
                FontSize = subtleDetail ? 11.5 : 12.5,
                Opacity = subtleDetail ? 0.78 : 1.0,
                Margin = new Thickness(0, 1, 0, 0)
            };
            if (tabularDetail) Typography.SetNumeralAlignment(detailBlock, FontNumeralAlignment.Tabular);
            labels.Children.Add(detailBlock);
        }
        content.Children.Add(labels);

        var button = new Button { Style = CardStyle, Content = content };
        void UpdateCue(bool active)
        {
            double target = active ? 1.0 : 0.0;
            var duration = SoftKeyHoverTransition.Duration;
            if (!button.IsLoaded || duration == TimeSpan.Zero)
            {
                fillCue.BeginAnimation(UIElement.OpacityProperty, null);
                fillCue.Opacity = target;
            }
            else
            {
                fillCue.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation
                {
                    To = target, Duration = duration, EasingFunction = SoftKeyHoverTransition.Easing()
                });
            }
            arrow.Stroke = active ? SoftKeyPopupDesign.Accent : SoftKeyPopupDesign.ActionText;
        }
        button.MouseEnter += (_, _) => { if (button.IsEnabled) UpdateCue(true); };
        button.MouseLeave += (_, _) => UpdateCue(button.IsKeyboardFocused && button.IsEnabled);
        button.GotKeyboardFocus += (_, _) => { if (button.IsEnabled) UpdateCue(true); };
        button.LostKeyboardFocus += (_, _) => UpdateCue(button.IsMouseOver && button.IsEnabled);
        button.IsEnabledChanged += (_, _) => UpdateCue(button.IsEnabled && (button.IsMouseOver || button.IsKeyboardFocused));
        AutomationProperties.SetName(button, accessibleName ?? (detail == null ? title : $"{title}, {detail}"));
        return button;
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
            Width = 13, Height = 13, Stretch = Stretch.Uniform,
            Stroke = SoftKeyPopupDesign.PrimaryText, StrokeThickness = 1.6,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
            IsHitTestVisible = false
        };
        AutomationProperties.SetName(button, accessibleName);
        return button;
    }

    static Style CreateClearButtonStyle()
    {
        var style = new Style(typeof(Button));
        style.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
        style.Setters.Add(new Setter(Control.CursorProperty, Cursors.Hand));
        var template = new ControlTemplate(typeof(Button));
        var border = new FrameworkElementFactory(typeof(Border), "Surface");
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
        border.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        border.AppendChild(presenter);
        template.VisualTree = border;
        template.Triggers.Add(new Trigger
        {
            Property = UIElement.IsMouseOverProperty, Value = true,
            Setters = { new Setter(Border.BackgroundProperty, SoftKeyPopupDesign.MenuHover, "Surface") }
        });
        template.Triggers.Add(new Trigger
        {
            Property = Button.IsPressedProperty, Value = true,
            Setters = { new Setter(Border.BackgroundProperty, SoftKeyPopupDesign.MenuPressed, "Surface") }
        });
        style.Setters.Add(new Setter(Control.TemplateProperty, template));
        return style;
    }

    static Style CreateCardStyle()
    {
        var style = new Style(typeof(Button));
        style.Setters.Add(new Setter(Control.BackgroundProperty, SoftKeyPopupDesign.CardSurface));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, SoftKeyPopupDesign.CardBorder));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(11, 7, 13, 7)));
        style.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, CardMinHeight));
        style.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(7, 4, 7, 4)));
        style.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, null));

        const string hoverLayerName = "HoverLayer";
        var template = new ControlTemplate(typeof(Button));
        var layers = new FrameworkElementFactory(typeof(Grid));
        var card = new FrameworkElementFactory(typeof(Border));
        card.SetValue(Border.CornerRadiusProperty, new CornerRadius(SoftKeyPopupDesign.CardCornerRadius));
        card.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        card.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        card.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        layers.AppendChild(card);

        var hoverLayer = new FrameworkElementFactory(typeof(Border), hoverLayerName);
        hoverLayer.SetValue(Border.CornerRadiusProperty, new CornerRadius(SoftKeyPopupDesign.CardCornerRadius));
        hoverLayer.SetValue(Border.BackgroundProperty, SoftKeyPopupDesign.CardHoverSurface);
        hoverLayer.SetValue(Border.BorderBrushProperty, SoftKeyPopupDesign.CardHoverBorder);
        hoverLayer.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        hoverLayer.SetValue(UIElement.IsHitTestVisibleProperty, false);
        hoverLayer.SetValue(UIElement.OpacityProperty, 0.0);
        hoverLayer.SetValue(UIElement.EffectProperty, new DropShadowEffect
        {
            Color = ((SolidColorBrush)SoftKeyPopupDesign.ActionText).Color, Opacity = 0.24, BlurRadius = 9,
            ShadowDepth = 2, Direction = 270
        });
        var accentBar = new FrameworkElementFactory(typeof(Border));
        accentBar.SetValue(FrameworkElement.WidthProperty, 3.5);
        accentBar.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
        accentBar.SetValue(Border.BackgroundProperty, SoftKeyPopupDesign.Accent);
        accentBar.SetValue(Border.CornerRadiusProperty, new CornerRadius(SoftKeyPopupDesign.CardCornerRadius - 1, 0, 0, SoftKeyPopupDesign.CardCornerRadius - 1));
        hoverLayer.AppendChild(accentBar);
        layers.AppendChild(hoverLayer);

        var contentFrame = new FrameworkElementFactory(typeof(Border));
        contentFrame.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        contentFrame.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        contentFrame.AppendChild(content);
        layers.AppendChild(contentFrame);
        template.VisualTree = layers;

        template.Triggers.Add(new MultiTrigger
        {
            Conditions = { new(UIElement.IsMouseOverProperty, true), new(UIElement.IsEnabledProperty, true) },
            Setters = { new Setter(Panel.ZIndexProperty, 1) },
            EnterActions = { FadeHoverLayer(1) },
            ExitActions = { FadeHoverLayer(0) }
        });
        template.Triggers.Add(new Trigger
        {
            Property = Button.IsPressedProperty, Value = true,
            Setters = { new Setter(Border.BackgroundProperty, SoftKeyPopupDesign.ActionHover, hoverLayerName) }
        });
        style.Setters.Add(new Setter(Control.TemplateProperty, template));

        style.Triggers.Add(new Trigger
        {
            Property = UIElement.IsKeyboardFocusedProperty, Value = true,
            Setters = { new Setter(Control.BorderBrushProperty, SoftKeyPopupDesign.Accent) }
        });
        style.Triggers.Add(new Trigger
        {
            Property = Button.IsPressedProperty, Value = true,
            Setters = { new Setter(Control.BackgroundProperty, SoftKeyPopupDesign.ActionHover) }
        });
        style.Triggers.Add(new Trigger
        {
            Property = UIElement.IsEnabledProperty, Value = false,
            Setters = { new Setter(UIElement.OpacityProperty, 0.56) }
        });
        return style;

        BeginStoryboard FadeHoverLayer(double opacity)
        {
            var fade = new DoubleAnimation
            {
                To = opacity, Duration = SoftKeyHoverTransition.Duration,
                EasingFunction = SoftKeyHoverTransition.Easing()
            };
            Storyboard.SetTargetName(fade, hoverLayerName);
            Storyboard.SetTargetProperty(fade, new PropertyPath(UIElement.OpacityProperty));
            return new BeginStoryboard { Storyboard = new Storyboard { Children = { fade } } };
        }
    }
}
