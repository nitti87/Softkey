using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using static SoftKeyPopupDesign;

// Menu bar, dropdown actions, and outside-click dismissal for KeyboardWindow.
partial class KeyboardWindow
{
    const double MenuTextScale = 1.08;
    const int WordMenuIndex = 4;
    const int KeyboardMenuIndex = 1;

    internal static readonly DependencyProperty MenuIconDataProperty = DependencyProperty.RegisterAttached(
        "MenuIconData", typeof(Geometry), typeof(KeyboardWindow), new PropertyMetadata(null));
    internal static readonly DependencyProperty MenuDestructiveProperty = DependencyProperty.RegisterAttached(
        "MenuDestructive", typeof(bool), typeof(KeyboardWindow), new PropertyMetadata(false));

    internal static readonly Geometry UpdateMenuIcon = FrozenGeometry(
        "M 13.2,5.6 A 5.8,5.8 0 0 0 3.0,6.8 M 3.0,3.2 V 6.8 H 6.6 " +
        "M 2.8,10.4 A 5.8,5.8 0 0 0 13.0,9.2 M 13.0,12.8 V 9.2 H 9.4");
    internal static readonly Geometry StartupMenuIcon = FrozenGeometry(
        "M 2,3.5 Q 2,2 3.5,2 H 12.5 Q 14,2 14,3.5 V 12.5 Q 14,14 12.5,14 H 3.5 Q 2,14 2,12.5 Z " +
        "M 2,5.5 H 14 M 6.8,7.6 L 10.6,9.8 L 6.8,12.0 Z");
    internal static readonly Geometry BackupMenuIcon = FrozenGeometry(
        "M 8,1.6 L 13.6,3.8 V 8.0 C 13.6,11.4 11.2,13.6 8,14.8 C 4.8,13.6 2.4,11.4 2.4,8.0 V 3.8 Z " +
        "M 5.8,8.2 L 7.4,9.8 L 10.4,6.6");
    static readonly Geometry ExitMenuIcon = FrozenGeometry(
        "M 5.1,4.1 A 5.6,5.6 0 1 0 10.9,4.1 M 8,2 V 7.5");
    internal static readonly Geometry KeyboardSettingsMenuIcon = FrozenGeometry(
        "M 1.8,4.2 Q 1.8,3 3,3 H 13 Q 14.2,3 14.2,4.2 V 11.8 Q 14.2,13 13,13 H 3 Q 1.8,13 1.8,11.8 Z " +
        "M 4.2,6.0 H 5.4 M 7.4,6.0 H 8.6 M 10.6,6.0 H 11.8 " +
        "M 4.2,8.4 H 5.4 M 7.4,8.4 H 8.6 M 10.6,8.4 H 11.8 M 5.2,10.7 H 10.8");
    internal static readonly Geometry WordListMenuIcon = FrozenGeometry(
        "M 2.8,4.2 H 3.2 M 2.8,8.0 H 3.2 M 2.8,11.8 H 3.2 " +
        "M 5.8,4.2 H 13.5 M 5.8,8.0 H 12.0 M 5.8,11.8 H 13.5");
    internal static readonly Geometry EmojiMenuIcon = FrozenGeometry(
        "M 8,2 A 6,6 0 1 0 8,14 A 6,6 0 1 0 8,2 " +
        "M 5.6,9.5 Q 8,11.8 10.4,9.5 M 5.9,6.2 H 6.1 M 9.9,6.2 H 10.1");
    static readonly Geometry PinMenuIcon = FrozenGeometry(
        "M 9.4,2.4 L 13.6,6.6 M 12.6,5.6 L 9.8,8.8 L 10.8,11.2 L 4.8,5.2 L 7.2,6.2 L 10.4,3.4 M 7.8,8.2 L 2.4,13.6");
    static readonly Geometry AutoclickMenuIcon = FrozenGeometry(
        "M 9.2,4.8 A 4.0,4.0 0 1 0 4.8,9.2 M 6.6,6.6 L 14.0,9.8 L 10.7,11.0 L 9.5,14.2 Z");
    internal static readonly Geometry DragKeyMenuIcon = FrozenGeometry(
        "M 3.5,3.8 H 12.5 Q 14.5,3.8 14.5,5.8 V 10.2 Q 14.5,12.2 12.5,12.2 H 3.5 Q 1.5,12.2 1.5,10.2 V 5.8 Q 1.5,3.8 3.5,3.8 Z " +
        "M 5.8,3.8 V 12.2 M 10.2,3.8 V 12.2 M 3.65,8.0 H 3.75");
    static readonly Geometry SaveWordMenuIcon = FrozenGeometry(
        "M 2.2,4.5 H 10.2 M 2.2,8.5 H 8.2 M 2.2,12.5 H 8.2 M 11.8,8.8 V 13.6 M 9.4,11.2 H 14.2");

    static readonly Brush MenuText = SoftKeyTheme.Paint(0x253342, 0xDAE4F0);
    static readonly Brush MenuStroke = SoftKeyKeyDesign.Outline;
    static readonly Brush MenuSeparatorBrush = SoftKeyTheme.Paint(0xE6E3DC, 0x39424D);
    static readonly Brush MenuHeaderHover = SoftKeyKeyDesign.HeaderHover;
    static readonly Brush ActiveMenu = SoftKeyKeyDesign.KeyHeld;
    static readonly Brush ActiveMenuBorder = SoftKeyKeyDesign.SlateOutline;
    static readonly Brush ActiveMenuText = SoftKeyKeyDesign.SlateAccentText;
    static readonly ControlTemplate MenuHeaderTemplate = KeyButtonTemplate(cornerRadius: 7);
    static readonly ControlTemplate MenuActionTemplate = CreateMenuActionTemplate();

    static Geometry FrozenGeometry(string data)
    {
        var geometry = Geometry.Parse(data);
        geometry.Freeze();
        return geometry;
    }

    static ControlTemplate CreateMenuActionTemplate()
    {
        var template = new ControlTemplate(typeof(Button));
        Binding TemplateBinding(string path) => new(path)
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
        };

        var container = new FrameworkElementFactory(typeof(Grid));
        var root = new FrameworkElementFactory(typeof(System.Windows.Controls.Border), "Root");
        root.SetValue(System.Windows.Controls.Border.CornerRadiusProperty, new CornerRadius(7));
        root.SetValue(UIElement.SnapsToDevicePixelsProperty, true);
        root.SetBinding(System.Windows.Controls.Border.BackgroundProperty, TemplateBinding("Background"));
        container.AppendChild(root);

        var accentBar = new FrameworkElementFactory(typeof(System.Windows.Controls.Border), "AccentBar");
        accentBar.SetValue(FrameworkElement.WidthProperty, 3.0);
        accentBar.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
        accentBar.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 5, 0, 5));
        accentBar.SetValue(System.Windows.Controls.Border.CornerRadiusProperty, new CornerRadius(1.5));
        accentBar.SetValue(System.Windows.Controls.Border.BackgroundProperty, SoftKeyPopupDesign.Accent);
        accentBar.SetValue(UIElement.OpacityProperty, 0.0);
        accentBar.SetValue(UIElement.IsHitTestVisibleProperty, false);
        container.AppendChild(accentBar);

        var contentFrame = new FrameworkElementFactory(typeof(System.Windows.Controls.Border));
        contentFrame.SetBinding(System.Windows.Controls.Border.PaddingProperty, TemplateBinding("Padding"));
        var row = new FrameworkElementFactory(typeof(DockPanel));

        row.AppendChild(MenuIconSlot(MenuIconDataProperty));

        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
        content.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
        content.SetValue(TextOptions.TextFormattingModeProperty, TextFormattingMode.Display);
        content.SetValue(TextOptions.TextRenderingModeProperty, TextRenderingMode.Grayscale);
        content.SetBinding(ContentPresenter.ContentProperty, TemplateBinding("Content"));
        row.AppendChild(content);

        contentFrame.AppendChild(row);
        container.AppendChild(contentFrame);
        template.VisualTree = container;

        var noIcon = new Trigger { Property = MenuIconDataProperty, Value = null };
        noIcon.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Collapsed, "IconSlot"));
        template.Triggers.Add(noIcon);

        var destructive = new Trigger { Property = MenuDestructiveProperty, Value = true };
        destructive.Setters.Add(new Setter(Shape.StrokeProperty, SoftKeyPopupDesign.ErrorText, "IconPath"));
        destructive.Setters.Add(new Setter(System.Windows.Controls.Border.BackgroundProperty, SoftKeyPopupDesign.ErrorText, "AccentBar"));
        template.Triggers.Add(destructive);

        var hovered = new MultiTrigger { Conditions = { new(IsMouseOverProperty, true), new(IsEnabledProperty, true) } };
        hovered.Setters.Add(new Setter(UIElement.OpacityProperty, 1.0, "AccentBar"));
        template.Triggers.Add(hovered);
        return template;
    }

    readonly Button[] menuHeaders = new Button[4];
    readonly List<Control> menuTextControls = new();
    double menuFontSize = 13;
    Button menuReferenceKey;
    double requestedMenuSize;
    bool menuSizeQueued;
    StackPanel menuLayer;
    TextBlock archiveLabel;
    Border wordMenuAnchor;
    Border menuPanel;
    Border updateIndicator;
    Border updateMenuBadge;
    Button updateMenuAction;
    Border driftMenuBadge;
    Button driftMenuAction;
    Popup menuPopup;
    int openMenu = -1;
    IntPtr outsideClickHook;
    LowLevelMouseProc outsideClickProc;
    bool inOutsideClickCallback;

    double MenuHeightForLayout(double unitWidth, double bandHeight)
    {
        double available = keyboardKeyGrid.ActualHeight + Math.Max(0, bandHeight - MinMenuRowHeight);
        double upperSize = KeyboardLayout.LegendFontSize(available / KeyboardLayout.Rows.Length, unitWidth);
        return Math.Max(MinMenuRowHeight, Math.Ceiling(10 + 1.4 * ScaledLegendSize(upperSize, cfg.KeyFontSizePercent)));
    }

    void ScaleMenuText(double letterSize, double unitWidth)
    {
        // Use the combined space so rounding the menu row cannot resize the keys
        // back and forth. Header transitions measure both states at the same size.
        if (!changingKeyboardHeader)
        {
            double height = MenuHeightForLayout(unitWidth, desktopHeaderBand.ActualHeight);
            if (KeyboardHeaderHidden && cfg.MenuAboveDragKey)
            {
                // A collapsed band measures zero. Include the missing row in its own
                // height budget until the visible layout would choose the same size.
                double next;
                while ((next = MenuHeightForLayout(unitWidth, height)) > height) height = next;
                if (hiddenHeaderHeight != DesktopTitleBarTotalHeight + height)
                {
                    hiddenHeaderHeight = DesktopTitleBarTotalHeight + height;
                    // Window.SizeChanged can run before the resized keys have been measured.
                    RememberKeyboardSize();
                }
            }
            menuLayer.Height = height;
        }
        // A short key can fit fewer pixels than requested. Read the letter after
        // WPF has measured it, once per layout change, including a change of DPI.
        requestedMenuSize = letterSize;
        if (menuSizeQueued) return;
        menuSizeQueued = true;
        Dispatcher.InvokeAsync(ApplyMeasuredMenuSize, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    void ApplyMeasuredMenuSize()
    {
        menuSizeQueued = false;
        double pixelsPerDip = VisualTreeHelper.GetDpi(keyboardKeyGrid).PixelsPerDip;
        double letterSize = SoftKeyKeyDesign.SnapLegendPixels(requestedMenuSize, pixelsPerDip);
        if (menuReferenceKey is { Content: string { Length: 1 } } key && key.FontSize == requestedMenuSize
            && key.Template.FindName("KeyLegendContent", key) is ContentPresenter presenter)
            letterSize = TextElement.GetFontSize(presenter);

        // Balance semibold words against bold keys without taking height from the keyboard.
        menuFontSize = SoftKeyKeyDesign.SnapLegendPixels(letterSize * MenuTextScale, pixelsPerDip);
        double inset = Math.Clamp(Math.Round(menuFontSize * 0.65), 9, 12);
        var padding = new Thickness(inset, 1, inset, 1);
        foreach (var header in menuHeaders)
        {
            header.FontSize = menuFontSize;
            if (header.Content is string) header.Padding = padding;
        }
        archiveLabel.Margin = padding;
        double dot = Math.Max(6, Math.Round(menuFontSize * 0.32));
        updateIndicator.Width = updateIndicator.Height = dot;
        updateIndicator.CornerRadius = new CornerRadius(dot / 2);
        foreach (var control in menuTextControls) SizeMenuItem(control);
        SizeMenuBadges();
    }

    void SizeMenuItem(Control item)
    {
        item.FontSize = menuFontSize;
        item.SetValue(MenuIconSizeProperty, menuFontSize * 1.15);
        item.FontWeight = FontWeights.SemiBold;
        double x = Math.Max(MenuRowPadding.Left, Math.Round(menuFontSize * 0.7));
        double y = Math.Max(MenuRowPadding.Top, Math.Round(menuFontSize * 0.3));
        item.Padding = new Thickness(x, y, x, y);
    }

    void SizeMenuBadges()
    {
        double badgeSize = menuFontSize * 0.8;
        if (updateMenuBadge?.Child is TextBlock update) update.FontSize = badgeSize;
        if (driftMenuBadge?.Child is TextBlock warning) warning.FontSize = badgeSize;
    }

    UIElement TopMenu()
    {
        menuLayer = new StackPanel
        {
            Height = MinMenuRowHeight,
            Orientation = Orientation.Horizontal,
            Background = SoftKeyKeyDesign.WindowSurface,
            UseLayoutRounding = true,
            Visibility = secureMode ? Visibility.Collapsed : Visibility.Visible
        };
        TextOptions.SetTextFormattingMode(menuLayer, TextFormattingMode.Display);
        TextOptions.SetTextRenderingMode(menuLayer, TextRenderingMode.Grayscale);
        menuHeaders[0] = MenuHeader("Arkiv", 0);
        if (!secureMode)
        {
            updateIndicator = CreateUpdateDot();
            var header = new Grid();
            archiveLabel = new TextBlock
            {
                Text = "Arkiv", VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(9, 3, 9, 3)
            };
            header.Children.Add(archiveLabel);
            header.Children.Add(updateIndicator);
            menuHeaders[0].Padding = new Thickness(0);
            menuHeaders[0].Content = header;
            RefreshUpdateIndicator();
        }
        menuHeaders[1] = MenuHeader("Tangentbord", 1);
        menuHeaders[2] = MenuHeader("Visa", 2);
        menuHeaders[3] = MenuHeader("Mus", 3);
        for (int i = 0; i < menuHeaders.Length; i++)
        {
            if (secureMode) menuHeaders[i].Visibility = Visibility.Collapsed;
            menuLayer.Children.Add(menuHeaders[i]);
        }

        menuPanel = new Border
        {
            Background = MenuSurface,
            BorderBrush = CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(11),
            Padding = new Thickness(6),
            Margin = new Thickness(12, 5, 12, 16),
            MinWidth = 242,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Visibility = Visibility.Collapsed,
            SnapsToDevicePixels = true,
            UseLayoutRounding = true,
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                Color = SoftKeyTheme.Rgb(0x202B35), Opacity = 0.16, BlurRadius = 16,
                ShadowDepth = 4, Direction = 270
            }
        };
        TextOptions.SetTextFormattingMode(menuPanel, TextFormattingMode.Display);
        TextOptions.SetTextRenderingMode(menuPanel, TextRenderingMode.Grayscale);
        menuPopup = new Popup
        {
            Child = menuPanel, PlacementTarget = menuLayer, Placement = PlacementMode.Custom,
            CustomPopupPlacementCallback = CenterMenu,
            StaysOpen = true, AllowsTransparency = true
        };

        RefreshTopBar();
        return menuLayer;
    }

    static Border CreateUpdateDot() => new()
    {
        Width = 6, Height = 6, CornerRadius = new CornerRadius(3),
        Background = SoftKeyKeyDesign.SlateAccent, Opacity = 0.92,
        Margin = new Thickness(0, 2, 2, 0),
        HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
        IsHitTestVisible = false, SnapsToDevicePixels = true
    };

    static Border CreateNewMenuBadge() => new()
    {
        Background = Accent, CornerRadius = new CornerRadius(6),
        Padding = new Thickness(7, 1, 7, 2), Margin = new Thickness(14, 0, 0, 0),
        VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false,
        Child = new TextBlock
        {
            Text = "Ny", FontSize = 11, FontWeight = FontWeights.SemiBold,
            Foreground = OnAccentText, VerticalAlignment = VerticalAlignment.Center
        }
    };

    static Border CreateDriftWarningMenuBadge() => new()
    {
        Background = ErrorSurface, BorderBrush = ErrorBorder, BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(6), Padding = new Thickness(7, 1, 7, 2),
        Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false,
        Child = new TextBlock
        {
            Text = "Kontrollera", FontSize = 11, FontWeight = FontWeights.SemiBold,
            Foreground = ErrorText, VerticalAlignment = VerticalAlignment.Center
        }
    };

    void RefreshUpdateIndicator()
    {
        if (updateIndicator == null) return;
        bool updateAvailable = availableUpdate != null;
        bool driftWarning = SoftKeyDriftStatus.HasWarning(latestDriftSnapshot);
        updateIndicator.Visibility = (updateAvailable || driftWarning) ? Visibility.Visible : Visibility.Collapsed;
        updateIndicator.Background = driftWarning ? ErrorText : SoftKeyKeyDesign.SlateAccent;
        menuHeaders[0].ToolTip = (driftWarning, updateAvailable) switch
        {
            (true, true) => "Driftstatus behöver kontrolleras och en uppdatering är tillgänglig",
            (true, false) => "Driftstatus behöver kontrolleras",
            (false, true) => "En SoftKey-uppdatering är tillgänglig",
            _ => null
        };
        AutomationProperties.SetName(menuHeaders[0], (driftWarning, updateAvailable) switch
        {
            (true, true) => "Arkiv, driftstatus behöver kontrolleras och uppdatering tillgänglig",
            (true, false) => "Arkiv, driftstatus behöver kontrolleras",
            (false, true) => "Arkiv, uppdatering tillgänglig",
            _ => "Arkiv"
        });
        if (updateMenuBadge != null)
        {
            updateMenuBadge.Visibility = updateAvailable ? Visibility.Visible : Visibility.Collapsed;
            AutomationProperties.SetName(updateMenuAction, updateAvailable ? "Uppdatering…, ny uppdatering tillgänglig" : "Uppdatering…");
        }
        if (driftMenuBadge != null)
        {
            driftMenuBadge.Visibility = driftWarning ? Visibility.Visible : Visibility.Collapsed;
            AutomationProperties.SetName(driftMenuAction, driftWarning ? "Driftstatus…, behöver kontrolleras" : "Driftstatus…");
        }
    }

    void RefreshTopBar()
    {
        for (int i = 0; i < menuHeaders.Length; i++)
        {
            if (menuHeaders[i] == null) continue;
            bool active = i == openMenu;
            SoftKeyHoverTransition.Apply(menuHeaders[i], BackgroundProperty, active ? ActiveMenu : SoftKeyKeyDesign.WindowSurface, animate: false);
            menuHeaders[i].Foreground = !menuLayer.IsEnabled ? SystemColors.GrayTextBrush
                : active ? ActiveMenuText : MenuText;
            SoftKeyHoverTransition.Apply(menuHeaders[i], BorderBrushProperty, active ? ActiveMenuBorder : Brushes.Transparent, animate: false);
        }
        RefreshUpdateIndicator();
    }

    Button MenuHeader(string label, int index)
    {
        var button = new Button
        {
            Content = label, Foreground = MenuText,
            Background = SoftKeyKeyDesign.WindowSurface, BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(1), Padding = new Thickness(9, 3, 9, 3),
            Margin = new Thickness(0, 1, 3, 1), FontSize = 13,
            FontWeight = FontWeights.SemiBold, Focusable = false, Template = MenuHeaderTemplate
        };
        button.Click += (_, _) => ToggleMenu(index);
        button.MouseEnter += (_, _) =>
        {
            if (!button.IsEnabled) return;
            if (openMenu >= 0 && openMenu < menuHeaders.Length && openMenu != index) OpenMenu(index);
            else if (openMenu == index) RefreshTopBar();
            else
            {
                SoftKeyHoverTransition.Apply(button, BackgroundProperty, KeyboardHeaderHidden ? KeyHover : MenuHeaderHover);
                button.Foreground = MenuText;
                SoftKeyHoverTransition.Apply(button, BorderBrushProperty, KeyboardHeaderHidden ? ActiveMenuBorder : MenuStroke);
            }
        };
        button.MouseLeave += (_, _) =>
        {
            if (openMenu == index) RefreshTopBar();
            else
            {
                SoftKeyHoverTransition.Apply(button, BackgroundProperty, SoftKeyKeyDesign.WindowSurface);
                SoftKeyHoverTransition.Apply(button, BorderBrushProperty, Brushes.Transparent);
            }
        };
        return button;
    }

    void ToggleMenu(int index)
    {
        if (openMenu == index && menuPopup.IsOpen) { CloseMenu(); return; }
        OpenMenu(index);
    }

    void OpenMenu(int index)
    {
        if (secureMode) return;
        var header = menuHeaders[index];
        OpenMenu(index, header.TransformToAncestor(menuLayer).TransformBounds(new Rect(header.RenderSize)));
    }

    void ToggleWordMenu(Point point)
    {
        if (secureMode) return;
        if (openMenu == WordMenuIndex) { CloseMenu(); return; }
        OpenMenu(WordMenuIndex, new Rect(point.X, point.Y - 3, 1, 6));
    }

    void OpenMenu(int index, Rect target)
    {
        if (desktopSessionSuspended || secureMode || safeDesktop) return;
        openMenu = index;
        if (menuPopup.IsOpen) menuPopup.IsOpen = false;
        menuTextControls.Clear();
        var scroll = new ScrollViewer
        {
            Content = BuildMenuPanel(index), Focusable = false,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        scroll.Resources[typeof(ScrollBar)] = SoftKeyScrollDesign.ScrollBarStyle;
        if (Native.GetWindowRect(new WindowInteropHelper(this).Handle, out var bounds)
            && WindowPositioning.TryWorkArea(bounds, out var area))
            scroll.MaxHeight = Math.Max(80, (area.Bottom - area.Top) / VisualTreeHelper.GetDpi(this).DpiScaleY - 40);
        menuPanel.Child = scroll;
        menuPopup.PlacementTarget = index == WordMenuIndex ? wordMenuAnchor : menuLayer;
        // Ändrad PlacementRectangle flyttar även en meny som redan är öppen.
        menuPopup.PlacementRectangle = target;
        menuPanel.Visibility = Visibility.Visible;
        menuPopup.IsOpen = true;
        InvalidateIdleDwellPoint();
        RefreshOutsideClickHook();
        RefreshTopBar();
        if (index == 0)
        {
            CheckUpdateOnMenuOpen();
            CheckDriftStatusOnMenuOpen();
        }
    }

    static CustomPopupPlacement[] CenterMenu(Size popupSize, Size targetSize, Point offset)
    {
        double left = (targetSize.Width - popupSize.Width) / 2;
        return new[]
        {
            new CustomPopupPlacement(new Point(left, targetSize.Height), PopupPrimaryAxis.Horizontal),
            new CustomPopupPlacement(new Point(left, -popupSize.Height), PopupPrimaryAxis.Horizontal)
        };
    }

    void CloseMenu()
    {
        if (openMenu < 0) return;
        openMenu = -1;
        menuPopup.IsOpen = false;
        menuPanel.Visibility = Visibility.Collapsed;
        menuPanel.Child = null;
        updateMenuBadge = null;
        updateMenuAction = null;
        driftMenuBadge = null;
        driftMenuAction = null;
        menuTextControls.Clear();
        InvalidateIdleDwellPoint();
        RefreshOutsideClickHook();
        RefreshTopBar();
    }

    void SetMenuAvailable(bool available)
    {
        if (!available) CloseMenu();
        menuLayer.IsEnabled = available;
        wordMenuAnchor.IsEnabled = available;
        RefreshTopBar();
    }

    UIElement BuildMenuPanel(int index)
    {
        var items = new StackPanel();
        updateMenuBadge = null;
        updateMenuAction = null;
        driftMenuBadge = null;
        driftMenuAction = null;
        if (index == 0)
        {
            updateMenuAction = MenuAction("Uppdatering…", OpenUpdateSettings, UpdateMenuIcon);
            updateMenuBadge = CreateNewMenuBadge();
            DockPanel.SetDock(updateMenuBadge, Dock.Right);
            updateMenuAction.Content = new DockPanel
            {
                Children = { updateMenuBadge, new TextBlock { Text = "Uppdatering…", VerticalAlignment = VerticalAlignment.Center } }
            };
            driftMenuAction = MenuAction("Driftstatus…", OpenDriftStatus, SoftKeyDriftStatusWindow.MenuIcon);
            driftMenuBadge = CreateDriftWarningMenuBadge();
            DockPanel.SetDock(driftMenuBadge, Dock.Right);
            driftMenuAction.Content = new DockPanel
            {
                Children = { driftMenuBadge, new TextBlock { Text = "Driftstatus…", VerticalAlignment = VerticalAlignment.Center } }
            };
            SizeMenuBadges();
            RefreshUpdateIndicator();
            items.Children.Add(updateMenuAction);
            items.Children.Add(driftMenuAction);
            items.Children.Add(MenuAction("Startup…", OpenStartupSettings, StartupMenuIcon));
            items.Children.Add(MenuAction("Säkerhetskopia…", OpenProfileBackup, BackupMenuIcon));
            if (recoveryPoints != null)
                items.Children.Add(MenuAction("Återställning…", OpenRecovery, RecoveryWindow.IconGeometry));
            items.Children.Add(MenuSeparator());
            items.Children.Add(MenuAction("Avsluta", Close, ExitMenuIcon, destructive: true));
        }
        else if (index == KeyboardMenuIndex)
        {
            items.Children.Add(MenuAction("Inställningar…", OpenKeyboardSettings, KeyboardSettingsMenuIcon));
            items.Children.Add(MenuAction("Ordlista…", OpenWordList, WordListMenuIcon));
            items.Children.Add(MenuAction("Emojis…", OpenEmojiSettings, EmojiMenuIcon));
        }
        else if (index == 2)
        {
            var alwaysOnTop = SoftKeyCheckBox.Menu("Alltid överst", menuFontSize, PinMenuIcon);
            alwaysOnTop.Foreground = MenuText;
            SizeMenuItem(alwaysOnTop);
            alwaysOnTop.IsChecked = cfg.AlwaysOnTop;
            alwaysOnTop.ToolTip = "Håll SoftKey framför vanliga programfönster.";
            menuTextControls.Add(alwaysOnTop);
            alwaysOnTop.Click += (_, _) => { ToggleAlwaysOnTop(); CloseMenu(); };
            items.Children.Add(alwaysOnTop);
            if (!safeDesktop && !secureMode) items.Children.Add(MenuAction("Tema…", OpenTheme, ThemeIcon));
        }
        else if (index == WordMenuIndex)
        {
            string word = currentWord;
            string label = $"Spara ”{word}”";
            var save = MenuAction(label, () => SaveWord(word), SaveWordMenuIcon);
            save.Content = new TextBlock { Text = label, TextTrimming = TextTrimming.CharacterEllipsis };
            save.MaxWidth = Math.Max(336, menuFontSize * 18);
            save.ToolTip = label;
            AutomationProperties.SetName(save, label);
            items.Children.Add(save);
        }
        else
        {
            items.Children.Add(MenuAction("Autoklick…", OpenMouseSettings, AutoclickMenuIcon));
            items.Children.Add(MenuSeparator());
            items.Children.Add(MenuAction(DragKeyWindow.DisplayName + "…", OpenDragKeySettings, DragKeyMenuIcon));
        }
        return items;
    }

    static Border MenuSeparator() => new()
    {
        Height = 1, Background = MenuSeparatorBrush,
        Margin = new Thickness(10, 4, 10, 4), IsHitTestVisible = false
    };

    Button MenuAction(string label, Action action, Geometry iconData = null, bool destructive = false)
    {
        var button = new Button
        {
            Content = label, Template = MenuActionTemplate,
            Background = MenuSurface, Foreground = destructive ? ErrorText : MenuText,
            BorderThickness = new Thickness(0),
            Margin = MenuRowMargin,
            MinHeight = MenuRowHeight, Focusable = false
        };
        SizeMenuItem(button);
        if (iconData != null) button.SetValue(MenuIconDataProperty, iconData);
        if (destructive) button.SetValue(MenuDestructiveProperty, true);
        menuTextControls.Add(button);
        button.MouseEnter += (_, _) => SetMenuButtonState(button, button.IsPressed, true, destructive);
        button.PreviewMouseLeftButtonDown += (_, _) => SetMenuButtonState(button, true, true, destructive);
        button.PreviewMouseLeftButtonUp += (_, _) => SetMenuButtonState(button, false, button.IsMouseOver, destructive);
        button.MouseLeave += (_, _) => SetMenuButtonState(button, false, false, destructive);
        button.Click += (_, _) => { CloseMenu(); action(); };
        return button;
    }

    static void SetMenuButtonState(Button button, bool pressed, bool hovered, bool destructive)
    {
        Brush next = pressed ? (destructive ? ErrorBorder : ActionHover)
            : hovered ? (destructive ? ErrorSurface : CardHoverSurface)
            : MenuSurface;
        if (!destructive) button.Foreground = hovered || pressed ? ActionText : MenuText;
        SoftKeyHoverTransition.Apply(button, BackgroundProperty, next, animate: !pressed);
    }

    bool NeedsOutsideClickHook => !IsKeyboardActivitySuspended && IsSourceInitialized
        && (mouseActions?.IsWindowDragging == true || openMenu >= 0 || currentWord.Length > 0
            || ShowingEmailSuggestions || emojiPickerWin?.IsSearchModeActive == true);

    bool IsSourceInitialized => PresentationSource.FromVisual(this) != null;

    void InitializeMenuDismissHook()
    {
        outsideClickProc ??= OutsideClickHook;
        RefreshOutsideClickHook();
    }

    void RefreshOutsideClickHook()
    {
        if (Dispatcher.HasShutdownStarted) return;
        if (NeedsOutsideClickHook)
        {
            if (outsideClickHook != IntPtr.Zero) return;
            outsideClickProc ??= OutsideClickHook;
            outsideClickHook = SetWindowsHookEx(14, outsideClickProc, IntPtr.Zero, 0);
            if (outsideClickHook == IntPtr.Zero)
            {
                using var process = Process.GetCurrentProcess();
                outsideClickHook = SetWindowsHookEx(14, outsideClickProc, GetModuleHandle(process.MainModule.ModuleName), 0);
            }
            if (outsideClickHook == IntPtr.Zero)
                Trace.WriteLine($"Unable to install outside-click hook. Win32 error: {Marshal.GetLastWin32Error()}");
            return;
        }
        if (outsideClickHook != IntPtr.Zero && !inOutsideClickCallback)
            DisposeMenuDismissHook();
    }

    void DisposeMenuDismissHook()
    {
        if (outsideClickHook != IntPtr.Zero) UnhookWindowsHookEx(outsideClickHook);
        outsideClickHook = IntPtr.Zero;
    }

    delegate IntPtr LowLevelMouseProc(int code, IntPtr message, IntPtr data);
    [StructLayout(LayoutKind.Sequential)] struct MouseHookData
    {
        public Native.POINT Point;
        public uint MouseData, Flags, Time;
        public IntPtr ExtraInfo;
    }
    [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc callback, IntPtr module, uint threadId);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string moduleName);

    IntPtr OutsideClickHook(int code, IntPtr message, IntPtr data)
    {
        IntPtr currentHook = outsideClickHook;
        // Managed exceptions must not escape through a native Windows callback.
        inOutsideClickCallback = true;
        try
        {
            if (code < 0 || data == IntPtr.Zero || Dispatcher.HasShutdownStarted)
                return CallNextHookEx(currentHook, code, message, data);
            const int WmMouseMove = 0x0200;
            if (message.ToInt32() == WmMouseMove && mouseActions.IsWindowDragging)
                TrackWindowDragPointer(Marshal.PtrToStructure<MouseHookData>(data).Point);
            const int WmLeftButtonDown = 0x0201, WmRightButtonDown = 0x0204, WmMiddleButtonDown = 0x0207;
            if ((openMenu >= 0 || currentWord.Length > 0 || ShowingEmailSuggestions || emojiPickerWin?.IsSearchModeActive == true)
                && message.ToInt32() is WmLeftButtonDown or WmRightButtonDown or WmMiddleButtonDown)
            {
                var mouse = Marshal.PtrToStructure<MouseHookData>(data);
                Point screen = new(mouse.Point.X, mouse.Point.Y);
                var target = Native.RootWindowAt(mouse.Point);
                if (!IsClickInsideSoftKey(target, screen))
                {
                    if (emojiPickerWin?.IsSearchModeActive == true)
                        Dispatcher.BeginInvoke(new Action(() => emojiPickerWin?.SetSearchMode(false)));
                    if ((currentWord.Length > 0 || ShowingEmailSuggestions)
                        && !isScreenClippingWindow(target))
                    {
                        currentWord = "";
                        Dispatcher.BeginInvoke(new Action(() =>
                        {
                            ClearFocusedSuggestions();
                            RefreshWordFeedback();
                            // Clicking a different place in the same field may not raise a focus event.
                            ScheduleDesktopTypingCheck();
                        }));
                    }
                }
                if (openMenu >= 0)
                {
                    bool inPopup = IsPointInside(menuPanel, screen);
                    bool inHeader = Array.Exists(menuHeaders, header => IsPointInside(header, screen));
                    bool inWordAnchor = message.ToInt32() == WmLeftButtonDown && IsPointOnWordMenuAnchor(screen);
                    if (!inPopup && !inHeader && !inWordAnchor) Dispatcher.BeginInvoke(CloseMenu);
                }
            }
        }
        catch (Exception ex) { Trace.WriteLine($"Mouse callback failed: {ex.GetType().Name}"); }
        finally
        {
            inOutsideClickCallback = false;
            if (outsideClickHook != IntPtr.Zero && !NeedsOutsideClickHook)
                DisposeMenuDismissHook();
        }
        return CallNextHookEx(currentHook, code, message, data);
    }

    bool IsClickInsideSoftKey(IntPtr target, Point screen)
    {
        if (Native.OwnsWindow(target)) return true;
        // A hit on an empty part of the keyboard can resolve to the window behind it.
        return IsPointInside(this, screen)
            && PresentationSource.FromVisual(this) is HwndSource source
            && !Native.IsWindowAbove(target, source.Handle);
    }

    bool IsPointerOnMenu(Native.POINT pointer)
    {
        if (!Native.IsSoftKeyWindowAt(pointer)) return false;
        Point screen = new(pointer.X, pointer.Y);
        return Array.Exists(menuHeaders, header => IsPointInside(header, screen))
            || IsPointOnWordMenuAnchor(screen)
            || IsPointInside(wordListWin, screen)
            || IsPointInside(wordListWin?.RemovalConfirmation, screen)
            || IsPointInside(startupWin, screen)
            || IsPointInside(keyboardSettingsWin, screen)
            || IsPointInside(themeWindow, screen)
            || IsPointInside(dragKeySettingsWin, screen)
            || IsPointInside(emojiSettingsWin, screen)
            || IsPointInside(emojiPickerWin, screen)
            || IsPointInside(updateWindow, screen)
            || IsPointInside(driftStatusWindow, screen)
            || IsPointInside(recoveryWindow, screen)
            || (openMenu >= 0 && IsPointInside(menuPanel, screen));
    }

    bool IsPointOnWordMenuAnchor(Point screen) => CanSaveCurrentWord && IsPointInside(wordMenuAnchor, screen);

    static bool IsPointInside(FrameworkElement element, Point screen)
    {
        if (element == null || !element.IsVisible || PresentationSource.FromVisual(element) == null) return false;
        Point p = element.PointFromScreen(screen);
        return p.X >= 0 && p.Y >= 0 && p.X <= element.ActualWidth && p.Y <= element.ActualHeight;
    }
}
