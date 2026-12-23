using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

partial class KeyboardWindow
{
    const double SignInMoveGripHeight = 20;
    const double SignInFullHeaderHeight = 38, SignInCompactHeaderHeight = 32, SignInHeaderDividerHeight = 1;
    const double SignInActionHeight = 28, SignInCompactSpacing = 3, SignInFullBottomSpacing = 2, SignInCompactBottomSpacing = 0;
    const double SignInParkedWidth = 200, SignInParkedHeight = 50;
    const double SignInParkedRightMargin = 12, SignInParkedBottomMargin = 64;
    const double SignInPinWidth = 304, SignInPinHeight = 303;
    const double SignInPinMinWidth = 280, SignInPinMinHeight = 195;
    const int SignInCompactRows = 4;
    static readonly Geometry SignInFoldGlyph = FrozenGeometry("M 3.5,4.2 L 8,8.7 L 12.5,4.2 M 2.5,12.2 H 13.5");
    static readonly Geometry SignInMoveToTopGlyph = FrozenGeometry("M 3,2.5 H 13 M 8,5.2 V 13.2 M 4.8,8.4 L 8,5.2 L 11.2,8.4");
    static readonly Geometry SignInMoveToBottomGlyph = FrozenGeometry("M 3,13.5 H 13 M 8,2.8 V 10.8 M 4.8,7.6 L 8,10.8 L 11.2,7.6");
    static readonly Geometry SignInBackspaceGlyph = FrozenGeometry(
        "M 6.2,4.5 H 14.5 Q 15.5,4.5 15.5,5.5 V 11.5 Q 15.5,12.5 14.5,12.5 H 6.2 L 2.5,8.5 Z M 8.6,6.8 L 12.0,10.2 M 12.0,6.8 L 8.6,10.2");
    static readonly Geometry SignInEnterGlyph = FrozenGeometry(
        "M 13.5,3.5 V 8.2 Q 13.5,9.5 12.2,9.5 H 3.5 M 3.5,9.5 L 6.3,6.7 M 3.5,9.5 L 6.3,12.3");
    static readonly Brush SignInCapsuleSurfaceBrush = SoftKeyTheme.Paint(0xE2DFD7, 0x242A34);
    static readonly Brush SignInCapsuleDividerBrush = SoftKeyTheme.Paint(0xC8C4BA, 0x3C4654);
    static readonly Brush SignInCapsuleHoverBrush = SoftKeyTheme.Paint(0xD6D2C9, 0x323C4A);
    static readonly Brush SignInSegmentTrackBrush = SoftKeyTheme.Paint(0xDFDCD4, 0x161B22);
    static readonly Brush SignInGripHoverBrush = SoftKeyTheme.Paint(0xE2DFD7, 0x262F3B, ThemeInk.Accent);
    static readonly Brush SignInMoveGripActiveBrush = SoftKeyTheme.Paint(0x285879, 0x96D3FF, ThemeInk.Accent);
    static readonly Brush SignInParkedDotBrush = SoftKeyTheme.Paint(0x9A958C, 0xBFCDE0);
    static readonly Brush PinKeyRimBrush = SoftKeyTheme.Paint(0xC2C1BC, 0x0B0F14);
    Border signInMoveGrip, signInMoveGripBar, signInHeaderBand, signInRightCapsule, signInLettersSegment, signInSymbolsSegment, signInPinPanel, signInParkedGrip;
    TextBlock signInLettersText, signInSymbolsText, signInPinToggleText, signInPinEnterText;
    FrameworkElement signInPinKeypadGlyph;
    Image signInPinKeyboardGlyph;
    Path signInMoveEdgeGlyph;
    Grid signInHeader, signInRoot, signInNavigation;
    Border signInParkedBar;
    Grid[] signInKeyRows;
    Button[] signInPinDigitButtons = Array.Empty<Button>();
    readonly Dictionary<KeyDef, (Button Button, Brush Face)> signInPinKeys = new();
    bool darkPinTemplate;
    KeyDef signInPinFlash;
    Button signInPinButton, signInPage, signInBackspace, signInEnter, signInMoveEdge, signInHide, signInShow, signInParkedAutoclick;
    bool adaptiveSignIn, signInCompact, signInSymbols, signInPinMode, signInParked, signInFitQueued;
    bool signInMoveEdgeToTop = true, signInMoveHovered;
    KeyboardAreaSize? originalSignInKeyArea;
    KeyboardAreaSize? appliedSignInKeyboardArea;
    Native.RECT? signInKeyboardBoundsBeforePin;
    Native.RECT? signInLastWorkArea;

    double DockedSignInAutoClickHeight => cfg.DragKeyPlacement == DragKeyPlacement.Top ? ToolbarSize.TopHeight * SignInToolbarScale : 0;
    double SignInHeaderHeight => Math.Max(signInCompact ? SignInCompactHeaderHeight : SignInFullHeaderHeight, DockedSignInAutoClickHeight);
    double SignInHeaderTotalHeight => SignInHeaderHeight + SignInHeaderDividerHeight;

    internal void EnableAdaptiveSignInLayout(SignInStartView startView = SignInStartView.Alphabetic)
    {
        adaptiveSignIn = secureMode;
        signInPinMode = adaptiveSignIn && startView == SignInStartView.Pin;
    }

    UIElement BuildSignInMoveGrip()
    {
        signInMoveGripBar = new Border
        {
            Width = 40, Height = 4, CornerRadius = new CornerRadius(2),
            Background = TitleBarDragGripBrush,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };
        signInMoveGrip = new Border
        {
            MinHeight = SignInMoveGripHeight, CornerRadius = new CornerRadius(6),
            Margin = new Thickness(6, 5, 6, 5),
            Background = Brushes.Transparent, Cursor = Cursors.SizeAll,
            VerticalAlignment = VerticalAlignment.Stretch,
            Child = signInMoveGripBar
        };
        System.Windows.Automation.AutomationProperties.SetName(signInMoveGrip, "Flytta tangentbordet");
        System.Windows.Automation.AutomationProperties.SetHelpText(signInMoveGrip,
            "Vila här för att flytta tangentbordet. Flytta pekaren och vila igen för att släppa.");
        signInMoveGrip.MouseEnter += (_, _) => { signInMoveHovered = true; RefreshSignInGripVisual(); };
        signInMoveGrip.MouseLeave += (_, _) => { signInMoveHovered = false; RefreshSignInGripVisual(); };
        signInMoveGrip.SizeChanged += (_, _) => CenterSignInMoveGripBar();
        signInMoveGrip.MouseLeftButtonDown += (_, e) =>
        {
            if (!inputDesktopActive() || !CancelMouseAction()) return;
            e.Handled = true;
            try { DragMove(); }
            finally { SuppressCurrentDwell(); }
        };
        var header = signInHeader = new Grid();
        for (int i = 0; i < 6; i++)
            header.ColumnDefinitions.Add(i == 1 ? Col(1) : new ColumnDefinition { Width = GridLength.Auto });
        header.SizeChanged += (_, _) => CenterSignInMoveGripBar();

        Grid.SetColumn(signInMoveGrip, 1);
        header.Children.Add(signInMoveGrip);

        signInPage = BuildSignInPageToggle();
        var backspace = btn.Keys.Single(key => key.Label == "BkSp");
        var enter = btn.Keys.Single(key => key.Label == "Enter");
        signInBackspace = BuildSignInCompactAction(SignInBackspaceGlyph, "Backsteg", primary: false, () => Press(backspace), 34);
        signInEnter = BuildSignInCompactAction(SignInEnterGlyph, "Enter", primary: true, () => Press(enter), 62, "Enter");
        signInPinButton = BuildSignInPinButton();
        signInMoveEdge = BuildSignInMoveEdgeButton();
        signInHide = BuildSignInFoldButton();
        signInRightCapsule = BuildSignInRightCapsule();

        Grid.SetColumn(signInPage, 2);
        Grid.SetColumn(signInBackspace, 3);
        Grid.SetColumn(signInEnter, 4);
        Grid.SetColumn(signInRightCapsule, 5);
        signInPage.Visibility = signInBackspace.Visibility = signInEnter.Visibility
            = signInRightCapsule.Visibility = Visibility.Collapsed;
        header.Children.Add(signInPage);
        header.Children.Add(signInBackspace);
        header.Children.Add(signInEnter);
        header.Children.Add(signInRightCapsule);

        signInHeaderBand = new Border
        {
            Height = SignInHeaderTotalHeight,
            Background = SoftKeyPopupDesign.TitleBarSurface,
            BorderBrush = SoftKeyKeyDesign.MutedDivider,
            BorderThickness = new Thickness(0, 0, 0, SignInHeaderDividerHeight),
            Padding = new Thickness(8, 0, 8, 0),
            SnapsToDevicePixels = true,
            Child = header
        };
        return signInHeaderBand;
    }

    Border BuildSignInRightCapsule()
    {
        var items = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        items.Children.Add(signInPinButton);
        items.Children.Add(CapsuleDivider());
        items.Children.Add(signInMoveEdge);
        items.Children.Add(CapsuleDivider());
        items.Children.Add(signInHide);
        return new Border
        {
            Height = SignInActionHeight,
            Margin = new Thickness(6, 0, 0, 0),
            Padding = new Thickness(2),
            CornerRadius = new CornerRadius(14),
            Background = SignInCapsuleSurfaceBrush,
            BorderBrush = SoftKeyKeyDesign.MutedDivider,
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center,
            SnapsToDevicePixels = true,
            Child = items
        };

        static Border CapsuleDivider() => new()
        {
            Width = 1, Height = 14, Background = SignInCapsuleDividerBrush,
            Margin = new Thickness(2, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };
    }

    Button BuildSignInPinButton()
    {
        var dots = new System.Windows.Controls.Primitives.UniformGrid
        {
            Columns = 3, Rows = 3, Width = 11, Height = 11,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0),
            IsHitTestVisible = false
        };
        var foregroundBinding = new Binding("Foreground")
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Button), 1)
        };
        for (int i = 0; i < 9; i++)
        {
            var dot = new Border
            {
                Width = 2.5, Height = 2.5, CornerRadius = new CornerRadius(0.6),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            };
            dot.SetBinding(Border.BackgroundProperty, foregroundBinding);
            dots.Children.Add(dot);
        }
        signInPinKeypadGlyph = dots;

        signInPinKeyboardGlyph = SignInKeyboardGlyph(SoftKeyKeyDesign.SlateAccentText, 14);
        signInPinKeyboardGlyph.Margin = new Thickness(0, 0, 5, 0);
        signInPinKeyboardGlyph.Visibility = Visibility.Collapsed;

        signInPinToggleText = new TextBlock
        {
            Text = "PIN", FontSize = 11.5, FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        };
        TextOptions.SetTextFormattingMode(signInPinToggleText, TextFormattingMode.Display);

        var row = new StackPanel { Orientation = Orientation.Horizontal, IsHitTestVisible = false };
        row.Children.Add(signInPinKeypadGlyph);
        row.Children.Add(signInPinKeyboardGlyph);
        row.Children.Add(signInPinToggleText);

        var button = new Button
        {
            MinWidth = 62, Height = 22, Padding = new Thickness(9, 0, 10, 0),
            Focusable = false, VerticalAlignment = VerticalAlignment.Center,
            Background = Brushes.Transparent, BorderBrush = Brushes.Transparent, BorderThickness = new Thickness(0),
            Foreground = SoftKeyKeyDesign.PrimaryText,
            Template = CreateSignInPillTemplate(new CornerRadius(11, 5, 5, 11), Brushes.Transparent, SignInCapsuleHoverBrush),
            Content = row, ToolTip = "Växla till PIN-tangentbord"
        };
        AutomationProperties.SetName(button, "PIN-tangentbord");
        button.Click += (_, _) => ToggleSignInPinMode();
        return button;
    }

    Button BuildSignInMoveEdgeButton()
    {
        var button = new Button
        {
            Width = 34, Height = 22, Padding = new Thickness(0),
            Focusable = false, VerticalAlignment = VerticalAlignment.Center,
            Background = Brushes.Transparent, BorderBrush = Brushes.Transparent, BorderThickness = new Thickness(0),
            Foreground = SoftKeyPopupDesign.PrimaryText,
            Template = CreateSignInPillTemplate(new CornerRadius(5), Brushes.Transparent, SignInCapsuleHoverBrush),
            ToolTip = "Flytta tangentbordet till överkanten"
        };
        signInMoveEdgeGlyph = SignInGlyph(SignInMoveToTopGlyph, button.Foreground, 14);
        signInMoveEdgeGlyph.StrokeThickness = 1.5;
        button.Content = signInMoveEdgeGlyph;
        AutomationProperties.SetName(button, "Flytta tangentbordet till överkanten");
        button.Click += (_, _) => MoveSignInKeyboardToEdge();
        return button;
    }

    Button BuildSignInPageToggle()
    {
        var segments = new Grid();
        segments.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        segments.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        (signInLettersSegment, signInLettersText) = CreatePageSegment("ABC");
        (signInSymbolsSegment, signInSymbolsText) = CreatePageSegment("123 · F1–F12");
        Grid.SetColumn(signInSymbolsSegment, 1);
        segments.Children.Add(signInLettersSegment);
        segments.Children.Add(signInSymbolsSegment);

        var button = new Button
        {
            Height = SignInActionHeight, Margin = new Thickness(4, 0, 0, 0), Padding = new Thickness(2),
            Background = SignInSegmentTrackBrush, BorderBrush = SoftKeyKeyDesign.MutedDivider,
            BorderThickness = new Thickness(1), Focusable = false,
            VerticalAlignment = VerticalAlignment.Center,
            Template = CreateSignInPillTemplate(new CornerRadius(14), SoftKeyKeyDesign.SlateOutline),
            Content = segments
        };
        button.Click += (_, _) => ToggleSignInSymbols();
        return button;

        static (Border Card, TextBlock Label) CreatePageSegment(string text)
        {
            var label = new TextBlock
            {
                Text = text, FontSize = 11, FontWeight = FontWeights.SemiBold,
                Foreground = SoftKeyKeyDesign.PrimaryText, VerticalAlignment = VerticalAlignment.Center
            };
            TextOptions.SetTextFormattingMode(label, TextFormattingMode.Display);
            var card = new Border
            {
                CornerRadius = new CornerRadius(11), Padding = new Thickness(8, 0, 8, 0),
                BorderThickness = new Thickness(1), BorderBrush = Brushes.Transparent,
                VerticalAlignment = VerticalAlignment.Stretch, Child = label
            };
            return (card, label);
        }
    }

    Button BuildSignInCompactAction(Geometry glyph, string label, bool primary, Action action, double minWidth, string caption = null)
    {
        var button = new Button
        {
            MinWidth = minWidth, Height = SignInActionHeight,
            Margin = new Thickness(4, 0, 0, 0),
            Padding = new Thickness(caption == null ? 9 : 10, 0, caption == null ? 9 : 11, 0),
            Focusable = false, VerticalAlignment = VerticalAlignment.Center,
            Background = primary ? SoftKeyKeyDesign.EnterFace : SoftKeyKeyDesign.LetterFace,
            BorderBrush = primary ? SoftKeyKeyDesign.EnterBorder : SoftKeyKeyDesign.MutedDivider,
            BorderThickness = new Thickness(1),
            Foreground = primary ? Brushes.White : SoftKeyKeyDesign.PrimaryText,
            Template = CreateSignInPillTemplate(new CornerRadius(14), primary ? SoftKeyKeyDesign.EnterHover : SoftKeyKeyDesign.SlateOutline),
            ToolTip = label
        };
        AutomationProperties.SetName(button, label);
        var path = SignInGlyph(glyph, button.Foreground, 14);
        if (caption == null)
        {
            button.Content = path;
        }
        else
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, IsHitTestVisible = false };
            row.Children.Add(path);
            var text = new TextBlock
            {
                Text = caption, FontSize = 11.5, FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(5, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center
            };
            TextOptions.SetTextFormattingMode(text, TextFormattingMode.Display);
            row.Children.Add(text);
            button.Content = row;
        }
        button.Click += (_, _) => action();
        return button;
    }

    Button BuildSignInFoldButton()
    {
        var button = new Button
        {
            MinWidth = 48, Height = 22, Margin = new Thickness(0),
            Padding = new Thickness(0), Focusable = false, VerticalAlignment = VerticalAlignment.Center,
            Background = Brushes.Transparent, BorderBrush = Brushes.Transparent, BorderThickness = new Thickness(0),
            Foreground = SoftKeyPopupDesign.PrimaryText,
            Template = CreateSignInPillTemplate(new CornerRadius(5, 11, 11, 5), Brushes.Transparent, SignInCapsuleHoverBrush),
            ToolTip = "Fäll ihop tangentbordet"
        };
        AutomationProperties.SetName(button, "Fäll ihop tangentbordet");
        AutomationProperties.SetHelpText(button, "Frilägger inloggningsfältet.");
        var foldGlyph = SignInGlyph(SignInFoldGlyph, button.Foreground, 14);
        foldGlyph.StrokeThickness = 1.5;
        button.Content = foldGlyph;
        button.Click += (_, _) => ToggleSignInParked();
        return button;
    }

    UIElement WrapSignInLayout(Grid root, Grid keys, Grid navigation)
    {
        signInRoot = root;
        signInNavigation = navigation;
        signInKeyRows = keys.Children.OfType<Grid>().Where(child => child != navigation).ToArray();
        var outer = new Grid();
        root.Margin = new Thickness(0);
        if (dragKeyLayout != null) dragKeyLayout.Margin = new Thickness(KeyboardInset, 0, KeyboardInset, 0);
        signInPinPanel = BuildSignInPinPanel();
        Grid.SetColumn(signInPinPanel, 0);
        Grid.SetRow(signInPinPanel, 2);
        root.Children.Add(signInPinPanel);
        outer.Children.Add(root);

        var dots = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Rows = 3, Width = 8, Height = 12 };
        for (int i = 0; i < 6; i++)
            dots.Children.Add(new Ellipse { Width = 2.2, Height = 2.2, Fill = SignInParkedDotBrush });
        signInParkedGrip = new Border
        {
            Width = 22, Height = 36, CornerRadius = new CornerRadius(7), Margin = new Thickness(0, 0, 4, 0),
            Background = Brushes.Transparent, Cursor = Cursors.SizeAll,
            VerticalAlignment = VerticalAlignment.Center, Child = dots
        };
        AutomationProperties.SetName(signInParkedGrip, "Flytta knappfältet");
        AutomationProperties.SetHelpText(signInParkedGrip, "Vila här eller dra med musen för att flytta knappraden.");
        signInParkedGrip.MouseEnter += (_, _) => signInParkedGrip.Background = SignInGripHoverBrush;
        signInParkedGrip.MouseLeave += (_, _) => signInParkedGrip.Background = Brushes.Transparent;
        signInParkedGrip.MouseLeftButtonDown += (_, e) =>
        {
            if (!inputDesktopActive() || !CancelMouseAction()) return;
            e.Handled = true;
            try { DragMove(); }
            finally { SuppressCurrentDwell(); }
        };

        var actions = new Grid();
        actions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        actions.ColumnDefinitions.Add(Col(1));
        actions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        actions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        signInShow = new Button
        {
            MinWidth = 84, Height = 36, Focusable = false,
            Background = SoftKeyKeyDesign.EnterFace, BorderBrush = SoftKeyKeyDesign.EnterBorder,
            BorderThickness = new Thickness(1), Foreground = Brushes.White,
            Padding = new Thickness(10, 0, 12, 0),
            Template = CreateSignInPillTemplate(new CornerRadius(9), SoftKeyKeyDesign.EnterHover)
        };
        AutomationProperties.SetName(signInShow, "Visa tangentbordet");
        var showContent = new StackPanel { Orientation = Orientation.Horizontal, IsHitTestVisible = false };
        showContent.Children.Add(SignInKeyboardGlyph(signInShow.Foreground, 16));
        showContent.Children.Add(new TextBlock
        {
            Text = "Visa", FontWeight = FontWeights.SemiBold, FontSize = 12.5,
            Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center
        });
        signInShow.Content = showContent;
        signInShow.Click += (_, _) => ToggleSignInParked();
        Grid.SetColumn(signInShow, 1);

        var divider = new Border
        {
            Width = 1, Height = 22, Background = SoftKeyKeyDesign.MutedDivider,
            Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };
        Grid.SetColumn(divider, 2);

        signInParkedAutoclick = new Button
        {
            MinWidth = 54, Height = 36, Focusable = false, BorderThickness = new Thickness(1),
            Padding = new Thickness(2),
            Template = CreateSignInPillTemplate(new CornerRadius(9), SoftKeyKeyDesign.SlateAccent, includeIndicator: true)
        };
        AutomationProperties.SetName(signInParkedAutoclick, "Autoklick");
        signInParkedAutoclick.Click += (_, _) => ToggleAutoClick();
        Grid.SetColumn(signInParkedAutoclick, 3);

        actions.Children.Add(signInParkedGrip);
        actions.Children.Add(signInShow);
        actions.Children.Add(divider);
        actions.Children.Add(signInParkedAutoclick);
        signInParkedBar = new Border
        {
            Visibility = Visibility.Collapsed, Background = WindowSurface, BorderBrush = SoftKeyKeyDesign.Outline,
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12),
            Margin = new Thickness(0), Padding = new Thickness(6), Child = actions
        };
        outer.Children.Add(signInParkedBar);
        bool win11 = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000);
        outer.Children.Add(new Border
        {
            IsHitTestVisible = false,
            BorderThickness = new Thickness(1),
            CornerRadius = win11 ? new CornerRadius(7) : new CornerRadius(0),
            BorderBrush = win11 ? DesktopWin11InnerRimBrush : DesktopWin10OuterRimBrush
        });
        RefreshParkedSignInAutoclick();
        RefreshSignInGripVisual();
        return outer;
    }

    static ControlTemplate CreatePinKeyTemplate()
    {
        var template = KeyButtonTemplate(raised: true, tactile3D: false);
        if (SoftKeyTheme.Dark) return DarkPinKeys.Configure(template);
        var shadow = new System.Windows.Media.Effects.DropShadowEffect
        {
            BlurRadius = 2.3, ShadowDepth = 1.15, Direction = 270,
            Color = Color.FromRgb(0x27, 0x2E, 0x33), Opacity = 0.22
        };
        shadow.Freeze();
        var sheen = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0), EndPoint = new Point(0, 1),
            GradientStops =
            {
                new GradientStop(Color.FromArgb(0x28, 255, 255, 255), 0),
                new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.4),
                new GradientStop(Color.FromArgb(0, 0x42, 0x3A, 0x30), 0.55),
                new GradientStop(Color.FromArgb(0x10, 0x42, 0x3A, 0x30), 1)
            }
        };
        sheen.Freeze();

        // Keep the existing blue edge on Enter and during pointer feedback.
        var neutral = new Trigger { Property = SoftKeyKeyDesign.EdgeBrushProperty, Value = KeyShadow };
        neutral.Setters.Add(new Setter(Border.BackgroundProperty, new Binding { Source = PinKeyRimBrush }, "KeyEdge"));
        neutral.Setters.Add(new Setter(Border.BorderBrushProperty, new Binding { Source = KeyBorder }, "KeyEdge"));
        neutral.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(0, 0, 0, 1), "KeyEdge"));
        template.Triggers.Add(neutral);

        // The PIN indicator covers both pointer presses and click feedback.
        // Release the extra depth on press, keeping the legend's fitting area constant.
        var raised = new Trigger { Property = SoftKeyKeyDesign.IndicatorBrushProperty, Value = null };
        raised.Setters.Add(new Setter(EffectProperty, shadow, "KeyEdge"));
        raised.Setters.Add(new Setter(MarginProperty, new Thickness(0, 0, 0, 3), "KeyFace"));
        raised.Setters.Add(new Setter(MarginProperty, new Thickness(0, -1, 0, -1), "KeyLegend"));
        raised.Setters.Add(new Setter(MarginProperty, new Thickness(1, 1, 1, 4), "KeySheen"));
        raised.Setters.Add(new Setter(Border.BackgroundProperty, sheen, "KeySheen"));
        template.Triggers.Add(raised);
        return template;
    }

    Border BuildSignInPinPanel()
    {
        darkPinTemplate = SoftKeyTheme.Dark;
        var pinTemplate = CreatePinKeyTemplate();
        var pad = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Rows = 4 };
        var digitButtons = new Button[10];
        int digitIndex = 0;

        Button PinDigit(string label)
        {
            var key = btn.Keys.Single(k => k.Label == label);
            var b = new Button
            {
                Content = label,
                FontFamily = FontFamily,
                FontWeight = FontWeights.SemiBold,
                FontSize = 22,
                Foreground = SoftKeyKeyDesign.PrimaryText,
                Background = SoftKeyKeyDesign.PinDigitKey,
                BorderBrush = SoftKeyKeyDesign.KeyOutline,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(4),
                Padding = new Thickness(0),
                Focusable = false,
                Template = pinTemplate
            };
            TextOptions.SetTextFormattingMode(b, TextFormattingMode.Display);
            ConnectPinKey(b, key, label);
            digitButtons[digitIndex++] = b;
            return b;
        }

        foreach (string digit in new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9" })
            pad.Children.Add(PinDigit(digit));

        var backspaceKey = btn.Keys.Single(k => k.Label == "BkSp");
        var backGlyph = SignInGlyph(SignInBackspaceGlyph, SoftKeyKeyDesign.PrimaryText, 20);
        backGlyph.StrokeThickness = 1.65;
        var backButton = new Button
        {
            Content = backGlyph,
            Background = SoftKeyKeyDesign.FunctionKey,
            BorderBrush = SoftKeyKeyDesign.KeyOutline,
            BorderThickness = new Thickness(1),
            Foreground = SoftKeyKeyDesign.PrimaryText,
            Margin = new Thickness(4),
            Padding = new Thickness(0),
            Focusable = false,
            Template = pinTemplate,
            ToolTip = "Backsteg"
        };
        ConnectPinKey(backButton, backspaceKey, "Backsteg");
        pad.Children.Add(backButton);

        pad.Children.Add(PinDigit("0"));

        var enterKey = btn.Keys.Single(k => k.Label == "Enter");
        var enterRow = new StackPanel
        {
            Orientation = Orientation.Vertical,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };
        var enterGlyph = SignInGlyph(SignInEnterGlyph, Brushes.White, 16);
        enterGlyph.StrokeThickness = 1.75;
        enterGlyph.HorizontalAlignment = HorizontalAlignment.Center;
        enterRow.Children.Add(enterGlyph);
        signInPinEnterText = new TextBlock
        {
            Text = "Enter", FontSize = 12.5, FontWeight = FontWeights.SemiBold,
            Foreground = Brushes.White, Margin = new Thickness(0, 1, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Center
        };
        TextOptions.SetTextFormattingMode(signInPinEnterText, TextFormattingMode.Display);
        enterRow.Children.Add(signInPinEnterText);
        var enterButton = new Button
        {
            Content = enterRow,
            Background = SoftKeyKeyDesign.EnterFace,
            BorderBrush = SoftKeyKeyDesign.EnterBorder,
            BorderThickness = new Thickness(1),
            Foreground = Brushes.White,
            Margin = new Thickness(4),
            Padding = new Thickness(0),
            Focusable = false,
            Template = pinTemplate,
            ToolTip = "Enter"
        };
        enterButton.SetValue(SoftKeyKeyDesign.EdgeBrushProperty, SoftKeyKeyDesign.EnterShadow);
        enterButton.SetValue(SoftKeyKeyDesign.KeyDarkSurfaceProperty, true);
        ConnectPinKey(enterButton, enterKey, "Enter");
        pad.Children.Add(enterButton);

        signInPinDigitButtons = digitButtons;
        var tray = new Border
        {
            Background = darkPinTemplate ? DarkPinKeys.Tray : KeyboardTray,
            BorderBrush = darkPinTemplate ? DarkPinKeys.TrayBorder : SoftKeyKeyDesign.MutedDivider,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(8),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            SnapsToDevicePixels = true,
            Child = pad
        };
        var container = new Border
        {
            Visibility = Visibility.Collapsed,
            Margin = new Thickness(KeyboardInset, 0, KeyboardInset, 0),
            Child = tray
        };
        container.SizeChanged += (_, e) =>
        {
            double size = Math.Clamp(Math.Min(e.NewSize.Height / 4 * 0.44, e.NewSize.Width / 3 * 0.36), 17, 28);
            foreach (var button in signInPinDigitButtons) button.FontSize = size;
            if (signInPinEnterText != null) signInPinEnterText.FontSize = Math.Clamp(e.NewSize.Height / 4 * 0.24, 10.5, 13);
        };
        return container;
    }

    void ConnectPinKey(Button button, KeyDef key, string name)
    {
        signInPinKeys.Add(key, (button, button.Background));
        if (darkPinTemplate) UpdatePinKeyVisual(key);
        TrackKeyPointer(button, (hovered, pressed) => UpdatePinKeyVisual(key, hovered, pressed));
        button.Click += (_, _) => Press(key);
        AutomationProperties.SetName(button, name);
    }

    bool FlashPinKey(KeyDef key)
    {
        if (!signInPinKeys.TryGetValue(key, out var pin) || !pin.Button.IsVisible) return false;
        var previous = signInPinFlash;
        signInPinFlash = key;
        if (previous != null && previous != key) UpdatePinKeyVisual(previous);
        UpdatePinKeyVisual(key);
        return true;
    }

    void ClearPinKeyFlash()
    {
        if (signInPinFlash is not { } key) return;
        signInPinFlash = null;
        UpdatePinKeyVisual(key);
    }

    void UpdatePinKeyVisual(KeyDef key, bool? hovered = null, bool? pressed = null)
    {
        var (button, normalFace) = signInPinKeys[key];
        bool isHovered = hovered ?? button.IsMouseOver;
        bool isPressed = key == signInPinFlash || (isHovered && (pressed ?? button.IsPressed));
        bool isEnter = key.Label == "Enter";
        Brush face, outline, edge;
        if (darkPinTemplate)
        {
            (face, outline, edge) = DarkPinKeys.KeyBrushes(normalFace, isEnter, key.Label == "BkSp", isHovered, isPressed);
            button.SetValue(SoftKeyKeyDesign.KeyPressedProperty, isPressed);
        }
        else
        {
            face = isPressed ? (isEnter ? EnterKeyPressed : KeyFlash)
                : isHovered ? (isEnter ? EnterKeyHover : KeyHover) : normalFace;
            outline = isEnter ? SoftKeyKeyDesign.EnterBorder
                : isPressed ? KeyActiveBorder
                : isHovered ? SoftKeyKeyDesign.HoverBorder : KeyBorder;
            edge = isEnter ? SoftKeyKeyDesign.EnterShadow
                : isPressed ? SoftKeyKeyDesign.PressedShadow
                : isHovered ? SoftKeyKeyDesign.HoverShadow : KeyShadow;
        }
        SoftKeyHoverTransition.Apply(button, Control.BackgroundProperty, face, animate: !isPressed);
        SoftKeyHoverTransition.Apply(button, Control.BorderBrushProperty, outline, animate: !isPressed);
        button.SetValue(SoftKeyKeyDesign.EdgeBrushProperty, edge);
        button.SetValue(SoftKeyKeyDesign.KeyDarkSurfaceProperty, darkPinTemplate || isEnter);
        button.SetValue(SoftKeyKeyDesign.IndicatorBrushProperty,
            !isPressed ? null : isEnter ? Brushes.White : darkPinTemplate ? SoftKeyKeyDesign.SlateOutline : SoftKeyKeyDesign.SlateAccent);
    }

    static Image SignInKeyboardGlyph(Brush ink, double size) => new()
    {
        Source = DragKeySymbols.KeyboardImage(size, ink), Width = size, Height = size,
        SnapsToDevicePixels = true, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false
    };

    static Path SignInGlyph(Geometry geometry, Brush stroke, double size = 16) => new()
    {
        Data = geometry, Stroke = stroke, Width = size, Height = size, Stretch = Stretch.Uniform,
        StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
        StrokeLineJoin = PenLineJoin.Round, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false
    };

    static ControlTemplate CreateSignInPillTemplate(CornerRadius cornerRadius, Brush hoverBorder,
        Brush hoverBackground = null, bool includeIndicator = false)
    {
        var template = new ControlTemplate(typeof(Button));
        Binding TemplateBinding(string path) => new(path)
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
        };
        var border = new FrameworkElementFactory(typeof(Border), "PillFrame");
        border.SetValue(Border.CornerRadiusProperty, cornerRadius);
        border.SetValue(Border.SnapsToDevicePixelsProperty, true);
        border.SetBinding(Border.BackgroundProperty, TemplateBinding("Background"));
        border.SetBinding(Border.BorderBrushProperty, TemplateBinding("BorderBrush"));
        border.SetBinding(Border.BorderThicknessProperty, TemplateBinding("BorderThickness"));

        var grid = new FrameworkElementFactory(typeof(Grid));
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        content.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
        content.SetBinding(MarginProperty, TemplateBinding("Padding"));
        grid.AppendChild(content);

        if (includeIndicator)
        {
            var indicator = new FrameworkElementFactory(typeof(Ellipse), "PillIndicator");
            indicator.SetValue(WidthProperty, 4.5);
            indicator.SetValue(HeightProperty, 4.5);
            indicator.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Right);
            indicator.SetValue(VerticalAlignmentProperty, VerticalAlignment.Top);
            indicator.SetValue(MarginProperty, new Thickness(0, 4.5, 4.5, 0));
            indicator.SetValue(IsHitTestVisibleProperty, false);
            indicator.SetValue(Shape.FillProperty, new TemplateBindingExtension(SoftKeyKeyDesign.IndicatorBrushProperty));
            grid.AppendChild(indicator);
            var off = new Trigger { Property = SoftKeyKeyDesign.IndicatorBrushProperty, Value = null };
            off.Setters.Add(new Setter(VisibilityProperty, Visibility.Collapsed, "PillIndicator"));
            template.Triggers.Add(off);
        }

        border.AppendChild(grid);
        template.VisualTree = border;

        var hover = new Trigger { Property = IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Border.BorderBrushProperty, new Binding { Source = hoverBorder }, "PillFrame"));
        if (hoverBackground != null) hover.Setters.Add(new Setter(Border.BackgroundProperty, new Binding { Source = hoverBackground }, "PillFrame"));
        template.Triggers.Add(hover);
        return template;
    }

    void RefreshParkedSignInAutoclick()
    {
        if (signInParkedAutoclick == null) return;
        string status = cfg.AutoClick ? "På" : "Av";
        signInParkedAutoclick.Background = cfg.AutoClick ? SoftKeyKeyDesign.AccentFace : SoftKeyKeyDesign.LetterFace;
        signInParkedAutoclick.BorderBrush = cfg.AutoClick ? SoftKeyKeyDesign.SlateOutline : SoftKeyKeyDesign.Outline;
        signInParkedAutoclick.SetValue(SoftKeyKeyDesign.IndicatorBrushProperty, cfg.AutoClick ? SoftKeyKeyDesign.SlateAccent : null);
        if (AutomationProperties.GetItemStatus(signInParkedAutoclick) == status) return;
        var symbol = cfg.AutoClick ? DragKeySymbol.AutoClick : DragKeySymbol.AutoClickPaused;
        signInParkedAutoclick.Content = DragKeyButton.CreateSymbol(symbol, signIn: true);
        AutomationProperties.SetItemStatus(signInParkedAutoclick, status);
    }

    bool TryGetSignInWorkArea(IntPtr handle, out Native.RECT current, out Native.RECT area)
    {
        current = default;
        area = default;
        if (handle == IntPtr.Zero || !Native.GetWindowRect(handle, out current)) return false;
        if (signInLastWorkArea is { } explicitArea && explicitArea.Right > explicitArea.Left && explicitArea.Bottom > explicitArea.Top)
        {
            area = explicitArea;
            return true;
        }
        return WindowPositioning.TryWorkArea(current, out area);
    }

    void ApplySignInPinBounds(IntPtr handle, Native.RECT current, Native.RECT area)
    {
        var dpi = VisualTreeHelper.GetDpi(this);
        var screen = new Rect(area.Left, area.Top, area.Right - area.Left, area.Bottom - area.Top);
        var reserved = SignInPlacement.ReservedArea(screen);
        int availW = area.Right - area.Left, availH = area.Bottom - area.Top;
        int minW = Math.Min(availW, (int)Math.Ceiling(SignInPinMinWidth * dpi.DpiScaleX));
        int minH = Math.Min(availH, (int)Math.Ceiling(SignInPinMinHeight * dpi.DpiScaleY));
        int width = Math.Clamp((int)Math.Round(SignInPinWidth * dpi.DpiScaleX), minW, availW);
        int desiredHeight = (int)Math.Round(SignInPinHeight * dpi.DpiScaleY);
        bool anchorTop = current.Top <= area.Top + 4 || (current.Top - area.Top) < (area.Bottom - current.Bottom);
        int clearH = anchorTop ? (int)Math.Floor(reserved.Top - current.Top) : (int)Math.Floor(current.Bottom - reserved.Bottom);
        int height = clearH >= minH ? Math.Clamp(desiredHeight, minH, Math.Min(clearH, availH))
            : Math.Clamp(desiredHeight, minH, availH);
        int centerX = (current.Left + current.Right) / 2;
        int left = Math.Clamp(centerX - width / 2, area.Left, area.Right - width);
        int top = anchorTop ? Math.Clamp(current.Top, area.Top, area.Bottom - height)
            : Math.Clamp(current.Bottom - height, area.Top, area.Bottom - height);
        Native.ResizeWithoutActivation(handle, left, top, width, height);
        UpdateLayout();
        CenterSignInMoveGripBar();
        UpdateLayout();
        RefreshKeyboardMoveDestination();
    }

    void ToggleSignInPinMode()
    {
        if (!adaptiveSignIn || signInParked || !inputDesktopActive()) return;
        var handle = new WindowInteropHelper(this).Handle;
        if (!signInPinMode)
        {
            bool hasArea = TryGetSignInWorkArea(handle, out var current, out var area);
            if (hasArea) signInKeyboardBoundsBeforePin = current;
            signInPinMode = true;
            ApplySignInRows();
            UpdateKeyboardMinimumSize();
            if (hasArea) ApplySignInPinBounds(handle, current, area);
        }
        else
        {
            var savedBounds = signInKeyboardBoundsBeforePin;
            signInKeyboardBoundsBeforePin = null;
            bool hasArea = TryGetSignInWorkArea(handle, out var current, out var area);
            signInPinMode = false;
            ApplySignInRows();
            UpdateKeyboardMinimumSize();
            if (savedBounds is { } saved && hasArea)
            {
                var dpi = VisualTreeHelper.GetDpi(this);
                int availW = area.Right - area.Left, availH = area.Bottom - area.Top;
                int minW = Math.Min(availW, (int)Math.Ceiling(MinWidth * dpi.DpiScaleX));
                int minH = Math.Min(availH, (int)Math.Ceiling(MinHeight * dpi.DpiScaleY));
                int width = Math.Clamp(saved.Right - saved.Left, minW, availW);
                int height = Math.Clamp(saved.Bottom - saved.Top, minH, availH);
                int centerX = (current.Left + current.Right) / 2;
                int left = Math.Clamp(centerX - width / 2, area.Left, area.Right - width);
                bool anchorTop = current.Top <= area.Top + 4 || (current.Top - area.Top) < (area.Bottom - current.Bottom);
                int top = anchorTop ? Math.Clamp(current.Top, area.Top, area.Bottom - height)
                    : Math.Clamp(current.Bottom - height, area.Top, area.Bottom - height);
                Native.ResizeWithoutActivation(handle, left, top, width, height);
                UpdateLayout();
                CenterSignInMoveGripBar();
                UpdateLayout();
                RefreshKeyboardMoveDestination();
            }
            else
            {
                ArrangeAdaptiveSignIn(workArea: signInLastWorkArea);
            }
        }
        SuppressCurrentDwell();
    }

    void ToggleSignInSymbols()
    {
        if (!adaptiveSignIn || !signInCompact || signInParked || signInPinMode || !inputDesktopActive()) return;
        signInSymbols = !signInSymbols;
        ApplySignInRows();
        SuppressCurrentDwell();
    }

    void MoveSignInKeyboardToEdge()
    {
        if (!adaptiveSignIn || signInParked || !inputDesktopActive() || mainWindowActionsLocked
            || mouseActions.IsDragging || !IsVisible || WindowState != WindowState.Normal) return;
        var window = new WindowInteropHelper(this).Handle;
        if (!TryKeyboardEdgeDestination(window, out var bounds, out _)
            || !CancelMouseAction() || !ReleaseHeldModifiers()) return;
        ReportInputResult(Native.ResizeWithoutActivation(window, bounds.Left, bounds.Top,
            bounds.Right - bounds.Left, bounds.Bottom - bounds.Top));
        RefreshKeyboardMoveDestination();
        SuppressCurrentDwell();
    }

    void UpdateSignInMoveEdgeVisual(bool toTop)
    {
        signInMoveEdgeToTop = toTop;
        if (signInMoveEdge == null || signInMoveEdgeGlyph == null) return;
        string label = toTop ? "Flytta tangentbordet till överkanten" : "Flytta tangentbordet till nederkanten";
        signInMoveEdgeGlyph.Data = toTop ? SignInMoveToTopGlyph : SignInMoveToBottomGlyph;
        signInMoveEdge.ToolTip = label;
        AutomationProperties.SetName(signInMoveEdge, label);
    }

    void RefreshSignInGripVisual()
    {
        if (signInMoveGrip == null || signInMoveGripBar == null) return;
        bool dragging = mouseActions.IsWindowDragging && draggedWindow == this;
        signInMoveGrip.Background = dragging ? SoftKeyKeyDesign.AccentFace
            : signInMoveHovered ? SignInGripHoverBrush : Brushes.Transparent;
        signInMoveGripBar.Background = dragging || signInMoveHovered ? SignInMoveGripActiveBrush : TitleBarDragGripBrush;
    }

    void RefreshSignInThemeVisuals()
    {
        if (!secureMode) return;
        if (signInPinPanel?.Child is Border tray && darkPinTemplate != SoftKeyTheme.Dark)
        {
            darkPinTemplate = SoftKeyTheme.Dark;
            tray.Background = darkPinTemplate ? DarkPinKeys.Tray : KeyboardTray;
            tray.BorderBrush = darkPinTemplate ? DarkPinKeys.TrayBorder : SoftKeyKeyDesign.MutedDivider;
            var template = CreatePinKeyTemplate();
            foreach (var pin in signInPinKeys.Values)
            {
                pin.Button.ClearValue(SoftKeyKeyDesign.KeyPressedProperty);
                pin.Button.Template = template;
            }
        }
        foreach (var key in signInPinKeys.Keys) UpdatePinKeyVisual(key);
        RefreshSignInGripVisual();
        RefreshParkedSignInAutoclick();
        if (signInPinKeyboardGlyph != null)
            signInPinKeyboardGlyph.Source = DragKeySymbols.KeyboardImage(14, SoftKeyKeyDesign.SlateAccentText);
        if (signInShow?.Content is StackPanel row && row.Children.Count > 0 && row.Children[0] is Image showGlyph)
            showGlyph.Source = DragKeySymbols.KeyboardImage(16, signInShow.Foreground);
    }

    void CenterSignInMoveGripBar()
    {
        if (signInHeader == null || signInMoveGrip == null || signInMoveGripBar == null) return;
        double barWidth = signInPinMode ? 30 : 40;
        if (Math.Abs(signInMoveGripBar.Width - barWidth) > 0.1) signInMoveGripBar.Width = barWidth;
        if (signInHeader.ActualWidth <= 0 || signInMoveGrip.ActualWidth <= 0) return;
        if (signInMoveGrip.ActualWidth <= barWidth + 8)
        {
            signInMoveGripBar.Margin = new Thickness(Math.Max(0, (signInMoveGrip.ActualWidth - barWidth) / 2.0), 0, 0, 0);
            return;
        }
        double gripX = signInMoveGrip.TranslatePoint(default, signInHeader).X;
        double targetLeft = (signInHeader.ActualWidth - barWidth) / 2.0 - gripX;
        double maxLeft = signInMoveGrip.ActualWidth - barWidth - 4;
        double left = targetLeft >= 4 && targetLeft <= maxLeft
            ? targetLeft
            : (signInMoveGrip.ActualWidth - barWidth) / 2.0;
        signInMoveGripBar.Margin = new Thickness(left, 0, 0, 0);
    }

    void ApplySignInRows()
    {
        for (int i = 0; i < signInKeyRows.Length; i++)
        {
            // Both compact pages keep Shift and the other modifiers. The fixed
            // header supplies Enter and Backspace while the key rows change.
            bool visible = !signInCompact || i >= 4 || (signInSymbols ? i < 2 : i is 2 or 3);
            signInKeyRows[i].Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            keyboardKeyGrid.RowDefinitions[i].Height = visible ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        }
        signInNavigation.RowDefinitions[^2].Height = new GridLength(signInCompact ? 0 : 7);
        signInNavigation.RowDefinitions[^1].Height = new GridLength(signInCompact ? 0 : 1, GridUnitType.Star);
        if (dragKeyLayout != null) dragKeyLayout.Visibility = signInPinMode ? Visibility.Collapsed : Visibility.Visible;
        if (signInPinPanel != null) signInPinPanel.Visibility = signInPinMode ? Visibility.Visible : Visibility.Collapsed;
        if (signInMoveGripBar != null) signInMoveGripBar.Width = signInPinMode ? 30 : 40;
        if (signInRightCapsule != null) signInRightCapsule.Visibility = adaptiveSignIn ? Visibility.Visible : Visibility.Collapsed;
        if (signInPinButton != null && signInPinToggleText != null)
        {
            signInPinButton.Visibility = adaptiveSignIn ? Visibility.Visible : Visibility.Collapsed;
            signInPinToggleText.Text = signInPinMode ? "ABC" : "PIN";
            if (signInPinKeypadGlyph != null) signInPinKeypadGlyph.Visibility = signInPinMode ? Visibility.Collapsed : Visibility.Visible;
            if (signInPinKeyboardGlyph != null) signInPinKeyboardGlyph.Visibility = signInPinMode ? Visibility.Visible : Visibility.Collapsed;
            signInPinButton.Background = signInPinMode ? SoftKeyKeyDesign.AccentFace : Brushes.Transparent;
            signInPinButton.Foreground = signInPinMode ? SoftKeyKeyDesign.SlateAccentText : SoftKeyKeyDesign.PrimaryText;
            string pinName = signInPinMode ? "Vanligt tangentbord" : "PIN-tangentbord";
            AutomationProperties.SetName(signInPinButton, pinName);
            signInPinButton.ToolTip = signInPinMode ? "Återgå till vanligt tangentbord" : "Växla till PIN-tangentbord";
        }
        if (signInPage != null) signInPage.Visibility = signInCompact && !signInPinMode ? Visibility.Visible : Visibility.Collapsed;
        if (signInBackspace != null) signInBackspace.Visibility = signInCompact && !signInPinMode ? Visibility.Visible : Visibility.Collapsed;
        // Hide the header Enter button on the compact letters page where the main Enter key is visible.
        if (signInEnter != null) signInEnter.Visibility = signInCompact && signInSymbols && !signInPinMode ? Visibility.Visible : Visibility.Collapsed;

        ApplySegmentState(signInLettersSegment, signInLettersText, active: !signInSymbols);
        ApplySegmentState(signInSymbolsSegment, signInSymbolsText, active: signInSymbols);
        string activePage = signInSymbols ? "123 · F1–F12" : "ABC";
        string nextPage = signInSymbols ? "ABC" : "123 · F1–F12";
        AutomationProperties.SetName(signInPage, activePage);
        signInPage.ToolTip = $"Växla till {nextPage}";

        static void ApplySegmentState(Border segment, TextBlock label, bool active)
        {
            segment.Background = active ? SoftKeyKeyDesign.LetterFace : Brushes.Transparent;
            segment.BorderBrush = active ? SoftKeyKeyDesign.MutedDivider : Brushes.Transparent;
            label.Foreground = active ? SoftKeyKeyDesign.PrimaryText : SoftKeyKeyDesign.SecondaryText;
            label.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
        }
    }

    bool IsSignInActionAt(Point screen) => adaptiveSignIn && (IsPointInside(signInPinButton, screen)
        || IsPointInside(signInPage, screen) || IsPointInside(signInMoveEdge, screen)
        || IsPointInside(signInHide, screen) || IsPointInside(signInShow, screen)
        || IsPointInside(signInBackspace, screen) || IsPointInside(signInEnter, screen));

    void PlaceSignInHeaderDock(FrameworkElement host)
    {
        if (host.Parent is Grid previous && previous != signInHeader)
        {
            previous.Children.Remove(host);
            signInHeader.Children.Add(host);
        }
        Grid.SetColumn(host, 0);
        Grid.SetRow(host, 0);
        Grid.SetColumnSpan(host, 1);
        host.Margin = new Thickness(0);
        host.HorizontalAlignment = HorizontalAlignment.Left;
        host.VerticalAlignment = VerticalAlignment.Center;
    }

    void UpdateSignInHeaderHeight()
    {
        if (signInHeaderBand != null) signInHeaderBand.Height = SignInHeaderTotalHeight;
    }

    void SetAdaptiveSignInView(bool compact, bool parked)
    {
        signInCompact = compact;
        signInParked = parked;
        signInRoot.Visibility = parked ? Visibility.Collapsed : Visibility.Visible;
        signInParkedBar.Visibility = parked ? Visibility.Visible : Visibility.Collapsed;
        signInMoveEdge.Visibility = signInHide.Visibility = Visibility.Visible;
        UpdateSignInHeaderHeight();
        headerSpacing.Height = new GridLength(compact ? SignInCompactSpacing : SignInHeaderGap);
        signInRoot.RowDefinitions[3].Height = new GridLength(compact ? SignInCompactBottomSpacing : SignInFullBottomSpacing);
        ApplySignInRows();
        UpdateKeyboardMinimumSize();
        UpdateDragKeyHostLocations();
        UpdateLayout();
        CenterSignInMoveGripBar();
        UpdateLayout();
        RefreshDragKey();
        RefreshKeyboardMoveDestination();
    }

    void ToggleSignInParked()
    {
        if (!adaptiveSignIn || !inputDesktopActive() || !CancelMouseAction() || !ReleaseHeldModifiers()) return;
        ArrangeAdaptiveSignIn(reopen: signInParked, park: !signInParked);
        SuppressCurrentDwell();
    }

    void QueueAdaptiveSignInLayout()
    {
        if (!adaptiveSignIn || !positionTrackingReady || signInFitQueued) return;
        signInFitQueued = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
        {
            signInFitQueued = false;
            if (IsVisible) ArrangeAdaptiveSignIn();
        }));
    }

    internal void ArrangeAdaptiveSignIn(bool reopen = false, bool park = false, Native.RECT? workArea = null, bool starting = false)
    {
        if (!adaptiveSignIn || !IsVisible) return;
        var handle = new WindowInteropHelper(this).Handle;
        if (!Native.GetWindowRect(handle, out var current)) return;
        Native.RECT area = workArea ?? default;
        if (!workArea.HasValue && !WindowPositioning.TryWorkArea(current, out area)) return;
        if (area.Right <= area.Left || area.Bottom <= area.Top) return;
        signInLastWorkArea = workArea;

        var screen = new Rect(area.Left, area.Top, area.Right - area.Left, area.Bottom - area.Top);
        var reserved = SignInPlacement.ReservedArea(screen);
        var dpi = VisualTreeHelper.GetDpi(this);
        UpdateLayout();
        originalSignInKeyArea ??= CurrentKeyboardArea();
        var preferred = cfg.KeyboardArea ?? originalSignInKeyArea ?? new KeyboardAreaSize(566, 244);
        if (!park && (!signInParked || reopen))
        {
            if (signInPinMode)
            {
                bool fitsBelowField = screen.Width >= Math.Ceiling(SignInPinMinWidth * dpi.DpiScaleX)
                    && screen.Bottom - reserved.Bottom >= Math.Ceiling(SignInPinMinHeight * dpi.DpiScaleY);
                if (!starting || fitsBelowField)
                {
                    bool positionAtBottom = signInParked || starting;
                    SetAdaptiveSignInView(compact: false, parked: false);
                    var anchor = positionAtBottom
                        ? new Native.RECT { Left = area.Left, Right = area.Right, Top = area.Bottom - 1, Bottom = area.Bottom }
                        : current;
                    ApplySignInPinBounds(handle, anchor, area);
                    return;
                }
            }
            else
            {
                SetAdaptiveSignInView(compact: false, parked: false);
                if (TryPlace(preferred.Height, reserveMiddle: true)) return;
                SetAdaptiveSignInView(compact: true, parked: false);
                double compactHeight = preferred.Height * SignInCompactRows / (double)KeyboardLayout.Rows.Length;
                if (TryPlace(compactHeight, reserveMiddle: true)) return;
                if (reopen)
                {
                    // In the smallest modes, reopening must still let the user type
                    // after selecting the Windows field with SoftKey parked.
                    MinWidth = Math.Min(MinWidth, Math.Floor(screen.Width / dpi.DpiScaleX));
                    MinHeight = Math.Min(MinHeight, Math.Floor(screen.Height / dpi.DpiScaleY));
                    if (TryPlace(compactHeight, reserveMiddle: false)) return;
                }
            }
        }

        SetAdaptiveSignInView(compact: true, parked: true);
        int width = (int)Math.Min(screen.Width, Math.Round(SignInParkedWidth * dpi.DpiScaleX));
        int height = (int)Math.Min(screen.Height, Math.Round(SignInParkedHeight * dpi.DpiScaleY));
        double rightMargin = Math.Round(SignInParkedRightMargin * dpi.DpiScaleX);
        double bottomMargin = Math.Round(SignInParkedBottomMargin * dpi.DpiScaleY);
        double minSafeTop = reserved.Bottom + Math.Round(4 * dpi.DpiScaleY);
        double desiredTop = screen.Bottom - height - bottomMargin;
        double top = Math.Clamp(Math.Max(desiredTop, minSafeTop), screen.Top, screen.Bottom - height);
        double left = Math.Clamp(screen.Right - width - rightMargin, screen.Left, screen.Right - width);
        Resize(new Rect(left, top, width, height));

        bool TryPlace(double preferredHeight, bool reserveMiddle)
        {
            // Measure the fixed rows rather than subtracting the keys from a
            // frame that can still have the dimensions of the parked button.
            double chromeWidth = dragKeyLayout.Margin.Left + dragKeyLayout.Margin.Right;
            double chromeHeight = signInHeaderBand.Height + headerSpacing.Height.Value
                + signInRoot.RowDefinitions[3].Height.Value + signInRoot.Margin.Bottom + dragKeyLayout.RowDefinitions[0].ActualHeight;
            var chrome = new Size(chromeWidth * dpi.DpiScaleX, chromeHeight * dpi.DpiScaleY);
            var keys = new Size(preferred.Width * dpi.DpiScaleX, preferredHeight * dpi.DpiScaleY);
            var minimum = new Size(Math.Ceiling(MinWidth * dpi.DpiScaleX), Math.Ceiling(MinHeight * dpi.DpiScaleY));
            var bounds = SignInPlacement.Fit(screen, keys, chrome, minimum, reserveMiddle);
            return !bounds.IsEmpty && Resize(bounds);
        }

        bool Resize(Rect bounds)
        {
            if (!Native.ResizeWithoutActivation(handle, (int)bounds.Left, (int)bounds.Top, (int)bounds.Width, (int)bounds.Height))
                return false;
            UpdateLayout();
            RefreshKeyboardMoveDestination();
            return true;
        }
    }

    void ApplySignInKeyboardArea(KeyboardAreaSize? size)
    {
        if (!secureMode || size is not { IsValid: true } target || appliedSignInKeyboardArea == target) return;
        if (FitSignInKeyboardArea(target)) appliedSignInKeyboardArea = target;
    }

    void ApplySignInDragKeySize(bool small, KeyboardAreaSize? savedArea)
    {
        if (!secureMode || cfg.SmallDragKeyIcons == small) return;
        var currentArea = CurrentKeyboardArea();
        cfg.SmallDragKeyIcons = small;
        UpdateSignInHeaderHeight();
        UpdateKeyboardMinimumSize();
        ApplyDragKeyButtons();
        // Resizing DragKey should not undo a manual resize of the keys in this session.
        if ((savedArea == null || savedArea == appliedSignInKeyboardArea) && !signInPinMode && currentArea is { } area)
            FitSignInKeyboardArea(area);
        SuppressCurrentDwell();
    }

    bool FitSignInKeyboardArea(KeyboardAreaSize target)
    {
        UpdateLayout();
        if (keyboardKeyGrid.ActualWidth <= 0 || keyboardKeyGrid.ActualHeight <= 0) return false;
        var handle = new WindowInteropHelper(this).Handle;
        if (!Native.GetWindowRect(handle, out var current) || !WindowPositioning.TryWorkArea(current, out var area)) return false;

        var dpi = VisualTreeHelper.GetDpi(this);
        int oldWidth = current.Right - current.Left, oldHeight = current.Bottom - current.Top;
        int availableWidth = area.Right - area.Left, availableHeight = area.Bottom - area.Top;
        double frameWidth = Math.Max(0, oldWidth - keyboardKeyGrid.ActualWidth * dpi.DpiScaleX);
        double frameHeight = Math.Max(0, oldHeight - keyboardKeyGrid.ActualHeight * dpi.DpiScaleY);
        double keyWidth = target.Width * dpi.DpiScaleX, keyHeight = target.Height * dpi.DpiScaleY;
        double fit = Math.Clamp(Math.Min((availableWidth - frameWidth) / keyWidth, (availableHeight - frameHeight) / keyHeight), 0, 1);
        int width = Math.Min(availableWidth, Math.Max((int)Math.Ceiling(MinWidth * dpi.DpiScaleX), (int)Math.Round(frameWidth + keyWidth * fit)));
        int height = Math.Min(availableHeight, Math.Max((int)Math.Ceiling(MinHeight * dpi.DpiScaleY), (int)Math.Round(frameHeight + keyHeight * fit)));
        int left = Math.Clamp(current.Left + (oldWidth - width) / 2, area.Left, area.Right - width);
        int top = current.Top == area.Top ? area.Top : Math.Clamp(current.Bottom - height, area.Top, area.Bottom - height);

        // Keep AutoClick's current scale while fitting the key area around it.
        var previousReference = dragKeyReferenceSize;
        dragKeyReferenceSize = new Size(previousReference.Width * width / oldWidth, previousReference.Height * height / oldHeight);
        if (!Native.ResizeWithoutActivation(handle, left, top, width, height))
        {
            dragKeyReferenceSize = previousReference;
            return false;
        }
        UpdateLayout();
        return true;
    }

    bool IsSignInMoveAreaAt(Point screen)
    {
        if (!secureMode) return false;
        var grip = signInParked ? signInParkedGrip : signInMoveGrip;
        if (grip?.IsVisible != true || PresentationSource.FromVisual(grip) == null) return false;
        Point local = grip.PointFromScreen(screen);
        return local.X >= 0 && local.Y >= 0 && local.X < grip.ActualWidth && local.Y < grip.ActualHeight;
    }

    bool BeginSignInWindowDrag(Native.POINT point)
    {
        if (!secureMode || !inputDesktopActive() || !cfg.AutoClick || mainWindowActionsLocked || !CancelMouseAction()) return false;
        // Reuse the existing own-window move. No Windows mouse button is held or injected.
        mouseActions.Select(MouseAction.Drag);
        if (BeginWindowDrag(this, point)) return true;
        CancelMouseAction();
        return false;
    }

    internal void SetSecureDesktopActive(bool active)
    {
        if (!secureMode) return;
        bool shouldSuspend = !active;
        if (secureDesktopInactive == shouldSuspend)
        {
            if (active) RefreshSignInSettings();
            return;
        }
        secureDesktopInactive = shouldSuspend;
        if (shouldSuspend)
        {
            CancelMouseActionCore(false);
            ReleaseHeldModifiersCore(false);
            StopWindowDragTracking();
            dwellTracker.Reset();
            dwellTimer.Stop();
            StopTopmostEnforcement();
            DisposeMenuDismissHook();
            return;
        }
        RefreshSignInSettings();
        capsLockOn = lastSystemCapsLock = Native.CapsLockOn;
        RefreshKeyboardLabels();
        dwellTracker.Reset();
        SuppressCurrentDwell();
        if (IsLoaded && cfg.AlwaysOnTop) StartTopmostEnforcement();
        UpdateDwellTimer();
        RefreshOutsideClickHook();
    }
}
