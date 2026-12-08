using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

// Bygger WPF-gränssnittet från tangentbeskrivningarna i KeyboardLayout.
partial class KeyboardWindow
{
    const double DesktopHeaderGap = 4, SignInHeaderGap = 6, KeyboardInset = 8;
    const double FunctionGroupGap = 0.24, NavigationGroupGap = 4;
    static readonly Brush KeyboardTray = SoftKeyKeyDesign.TraySurface;
    static readonly Brush SuggestionHeaderSurface = FrozenBrush(0xF5, 0xF3, 0xEE);
    static readonly Brush SuggestionDividerBrush = FrozenBrush(0xEC, 0xE9, 0xE1);
    static readonly Brush SuggestionCountBrush = FrozenBrush(0x6E, 0x69, 0x5F);
    internal static readonly DependencyProperty SuggestionAccentVisibleProperty = DependencyProperty.RegisterAttached(
        "SuggestionAccentVisible", typeof(bool), typeof(KeyboardWindow), new PropertyMetadata(false));
    Grid keyboardKeyGrid;
    RowDefinition headerSpacing;
    Border suggestionCard;
    Border suggestionHeader;
    TextBlock suggestionHeaderPrefix;
    TextBlock suggestionHeaderCount;

    static ControlTemplate SuggestionRowTemplate()
    {
        var template = new ControlTemplate(typeof(Button));
        Binding TemplateBinding(string path) => new(path)
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
        };

        var root = new FrameworkElementFactory(typeof(Grid));
        root.SetValue(SnapsToDevicePixelsProperty, true);
        root.SetValue(UseLayoutRoundingProperty, true);

        var rowSurface = new FrameworkElementFactory(typeof(Border), "RowSurface");
        rowSurface.SetValue(SnapsToDevicePixelsProperty, true);
        rowSurface.SetBinding(Border.BackgroundProperty, TemplateBinding("Background"));
        rowSurface.SetBinding(Border.BorderBrushProperty, TemplateBinding("BorderBrush"));
        rowSurface.SetBinding(Border.BorderThicknessProperty, TemplateBinding("BorderThickness"));
        root.AppendChild(rowSurface);

        var accentBar = new FrameworkElementFactory(typeof(Border), "AccentBar");
        accentBar.SetValue(WidthProperty, 3.0);
        accentBar.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Left);
        accentBar.SetValue(MarginProperty, new Thickness(0, 6, 0, 6));
        accentBar.SetValue(Border.CornerRadiusProperty, new CornerRadius(0, 2, 2, 0));
        accentBar.SetValue(Border.BackgroundProperty, SoftKeyPopupDesign.Accent);
        accentBar.SetValue(OpacityProperty, 0.0);
        accentBar.SetValue(IsHitTestVisibleProperty, false);
        root.AppendChild(accentBar);

        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        content.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
        content.SetValue(TextOptions.TextFormattingModeProperty, TextFormattingMode.Display);
        content.SetValue(TextOptions.TextRenderingModeProperty, TextRenderingMode.Grayscale);
        content.SetBinding(ContentPresenter.ContentProperty, TemplateBinding("Content"));
        content.SetBinding(ContentPresenter.ContentTemplateProperty, TemplateBinding("ContentTemplate"));
        root.AppendChild(content);

        template.VisualTree = root;

        var accentVisible = new Trigger { Property = SuggestionAccentVisibleProperty, Value = true };
        accentVisible.Setters.Add(new Setter(OpacityProperty, 1.0, "AccentBar"));
        template.Triggers.Add(accentVisible);
        return template;
    }

    internal static void SetKeySpacing(Button button, int horizontal, int vertical, int fontSizePercent)
    {
        horizontal = KeyboardLayout.ScaledGap(horizontal, fontSizePercent);
        vertical = KeyboardLayout.ScaledGap(vertical, fontSizePercent);

        // Use part of the visible gap for the inset so the two effects do not add up.
        const int maxFaceInset = 3;
        int fontRange = Settings.MaxKeyFontSizePercent - Settings.MinKeyFontSizePercent;
        int inset = button.Content is string ? maxFaceInset * (Settings.MaxKeyFontSizePercent - fontSizePercent) / fontRange : 0;
        int insetX = Math.Min(inset, (horizontal - Settings.MinKeyGap) / 2);
        int insetY = Math.Min(inset, (vertical - Settings.MinKeyGap) / 2);
        button.SetValue(KeyboardKeySurface.InsetProperty, new Size(insetX, insetY));
        horizontal -= 2 * insetX;
        vertical -= 2 * insetY;

        // Split odd values into whole pixels so rounding does not lose a one-pixel gap.
        int left = horizontal / 2, top = vertical / 2;
        button.Margin = new Thickness(left, top, horizontal - left, vertical - top);
    }

    void ApplyKeyboardSpacing()
    {
        foreach (var button in btn.Values) SetKeySpacing(button, cfg.HorizontalKeyGap, cfg.VerticalKeyGap, cfg.KeyFontSizePercent);
        if (phoneNumberKey != null) SetKeySpacing(phoneNumberKey, cfg.HorizontalKeyGap, cfg.VerticalKeyGap, cfg.KeyFontSizePercent);
        if (emojiKey != null) SetKeySpacing(emojiKey, cfg.HorizontalKeyGap, cfg.VerticalKeyGap, cfg.KeyFontSizePercent);
    }

    UIElement Build()
    {
        var root = new Grid { Margin = new Thickness(KeyboardInset, 0, KeyboardInset, 0) };
        root.ColumnDefinitions.Add(secureMode ? new ColumnDefinition { Width = new GridLength(0) } : Col(KeyboardLayout.SuggestionColumnWeight));
        root.ColumnDefinitions.Add(Col(KeyboardLayout.KeyAreaWeightFor(IsDesktopEmojiKeyActive)));
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        headerSpacing = new RowDefinition { Height = new GridLength(secureMode ? SignInHeaderGap : DesktopHeaderGap) };
        root.RowDefinitions.Add(headerSpacing);
        root.RowDefinitions.Add(Row1());
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(secureMode ? SignInFullBottomSpacing : StatusRowHeight) });
        var keys = keyboardKeyGrid = BuildKeyDeck(KeyBtn, out var navigation, secureMode,
            BuildEmojiKeyButton(), col => emojiKeyColumn = col, IsDesktopEmojiKeyActive);

        suggestionViewport = new Canvas { ClipToBounds = true, UseLayoutRounding = true };
        suggestionViewport.SizeChanged += (_, _) => RefreshSuggestionButtons();
        var suggestionButtonTemplate = SuggestionRowTemplate();
        for (int i = 0; i < sugg.Length; i++)
        {
            int n = i;
            sugg[i] = Btn("", SoftKeyPopupDesign.PrimaryText, () => PickWord(n));
            sugg[i].HorizontalContentAlignment = HorizontalAlignment.Stretch;
            sugg[i].Content = new TextBlock
            {
                FontFamily = FontFamily, FontWeight = FontWeights.Normal, UseLayoutRounding = true,
                Padding = new Thickness(11, 3, 8, 3), TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Left, IsHitTestVisible = false
            };
            sugg[i].Template = suggestionButtonTemplate;
            sugg[i].Padding = new Thickness(0);
            sugg[i].IsEnabled = false;
            sugg[i].Visibility = Visibility.Collapsed;
            RefreshButtonVisual(sugg[i], false);
            suggestionViewport.Children.Add(sugg[i]);
        }
        var suggestionArea = new Grid();
        if (!secureMode)
        {
            suggestionCard = new Border
            {
                Background = SoftKeyKeyDesign.TraySurface,
                BorderBrush = SoftKeyKeyDesign.MutedDivider,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Margin = new Thickness(0, -1, 6, 0),
                IsHitTestVisible = false,
                SnapsToDevicePixels = true,
                UseLayoutRounding = true
            };
            suggestionArea.Children.Add(suggestionCard);

            suggestionHeaderPrefix = new TextBlock
            {
                FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.SecondaryText,
                VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis
            };
            suggestionHeaderCount = new TextBlock
            {
                FontSize = 11.5, Foreground = SuggestionCountBrush,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0)
            };
            var headerDock = new DockPanel();
            DockPanel.SetDock(suggestionHeaderCount, Dock.Right);
            headerDock.Children.Add(suggestionHeaderCount);
            headerDock.Children.Add(suggestionHeaderPrefix);

            suggestionHeader = new Border
            {
                Height = 24,
                Background = SuggestionHeaderSurface,
                BorderBrush = SuggestionDividerBrush,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(10, 0, 9, 0),
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
                SnapsToDevicePixels = true,
                UseLayoutRounding = true,
                Child = headerDock
            };

            var suggestionCardInner = new Grid
            {
                Margin = new Thickness(1, 0, 7, 1),
                UseLayoutRounding = true
            };
            suggestionCardInner.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            suggestionCardInner.RowDefinitions.Add(Row1());
            Grid.SetRow(suggestionHeader, 0);
            Grid.SetRow(suggestionViewport, 1);
            suggestionCardInner.Children.Add(suggestionHeader);
            suggestionCardInner.Children.Add(suggestionViewport);
            suggestionCardInner.SizeChanged += (_, e) =>
            {
                if (e.NewSize.Width > 0 && e.NewSize.Height > 0)
                    suggestionCardInner.Clip = new RectangleGeometry(new Rect(0, 0, e.NewSize.Width, e.NewSize.Height), 9, 9);
            };
            suggestionArea.Children.Add(suggestionCardInner);
        }
        else
        {
            suggestionViewport.Margin = new Thickness(3, 3, 9, 3);
            suggestionArea.Children.Add(suggestionViewport);
        }
        var emptyStrokeBrush = new SolidColorBrush(Color.FromRgb(0x3D, 0x3A, 0x35));
        emptyStrokeBrush.Freeze();
        var emptySuggestionsDrawing = new GeometryDrawing
        {
            Geometry = Geometry.Parse("M 6.2,3.5 V 7.5 M 4.2,5.5 H 8.2 M 11,5.5 H 19 M 5,11 H 19 M 5,16.5 H 15.5"),
            Pen = new Pen(emptyStrokeBrush, 1.55)
            {
                StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round
            }
        };
        var emptySuggestionsSource = new DrawingImage(emptySuggestionsDrawing);
        emptySuggestionsSource.Freeze();
        emptySuggestionsIcon = new Image
        {
            Source = emptySuggestionsSource, Width = 18, Height = 18,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };
        System.Windows.Automation.AutomationProperties.SetName(emptySuggestionsIcon, "Inga ordförslag");

        var emptyIconBadge = new Border
        {
            Width = 36, Height = 36, CornerRadius = new CornerRadius(9),
            Background = SoftKeyKeyDesign.LetterFace, BorderBrush = SoftKeyKeyDesign.MutedDivider,
            BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Center,
            Child = emptySuggestionsIcon, IsHitTestVisible = false
        };
        var emptySuggestionsLabel = new TextBlock
        {
            Text = "Ordförslag", FontSize = 10.5, FontWeight = FontWeights.Medium,
            Foreground = SoftKeyPopupDesign.SecondaryText, TextAlignment = TextAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0),
            IsHitTestVisible = false
        };
        var emptyCenterStack = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 2, 6, 2), IsHitTestVisible = false,
            Children = { emptyIconBadge, emptySuggestionsLabel }
        };
        var emptyStateOverlay = new Grid { IsHitTestVisible = false };
        emptyStateOverlay.SetBinding(VisibilityProperty,
            new System.Windows.Data.Binding(nameof(UIElement.Visibility)) { Source = emptySuggestionsIcon });
        emptyStateOverlay.Children.Add(emptyCenterStack);
        suggestionArea.Children.Add(emptyStateOverlay);

        if (!secureMode)
        {
            var caption = new TextBlock
            {
                Text = PasswordSuggestionWindow.ChooseLabel, TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 5, 0, 0)
            };
            var content = new StackPanel();
            content.Children.Add(PasswordSuggestionWindow.LockIcon(22, SoftKeyPopupDesign.OnAccentText));
            content.Children.Add(caption);
            passwordSuggestionAction = SoftKeyButtonDesign.Action(PasswordSuggestionWindow.ChooseLabel, primary: true,
                contentAlignment: HorizontalAlignment.Stretch, animateHover: false);
            passwordSuggestionAction.Content = content;
            passwordSuggestionAction.Width = passwordSuggestionAction.Height = double.NaN;
            passwordSuggestionAction.MinHeight = 76;
            passwordSuggestionAction.FontWeight = FontWeights.SemiBold;
            passwordSuggestionAction.Padding = new Thickness(4, 8, 4, 8);
            passwordSuggestionAction.Margin = new Thickness(3, 3, 9, 3);
            passwordSuggestionAction.VerticalAlignment = VerticalAlignment.Top;
            passwordSuggestionAction.Focusable = false;
            passwordSuggestionAction.Visibility = Visibility.Collapsed;
            passwordSuggestionAction.Click += (_, _) => OpenPasswordPicker();
            System.Windows.Automation.AutomationProperties.SetName(passwordSuggestionAction, PasswordSuggestionWindow.ChooseLabel);
            suggestionArea.Children.Add(passwordSuggestionAction);
        }
        suggestionArea.SizeChanged += (_, e) =>
        {
            double usableWidth = Math.Max(0, e.NewSize.Width - 6);
            double badgeSize = Math.Clamp(Math.Min(usableWidth * 0.52, e.NewSize.Height * 0.24), 24, 38);
            emptyIconBadge.Width = emptyIconBadge.Height = badgeSize;
            emptySuggestionsIcon.Width = emptySuggestionsIcon.Height = Math.Clamp(badgeSize * 0.5, 13, 19);
            bool showLabel = usableWidth >= 56 && e.NewSize.Height >= 115;
            emptySuggestionsLabel.Visibility = showLabel ? Visibility.Visible : Visibility.Collapsed;
            emptyCenterStack.Margin = new Thickness(0, 2, 6, 2);
        };
        Grid.SetColumn(suggestionArea, 0); Grid.SetRow(suggestionArea, 2);
        root.Children.Add(suggestionArea);

        // Build the shared menu and status areas.
        var menu = TopMenu();
        // Both hosts share the key layout. Only the small sign-in shell differs.
        var topBar = secureMode ? BuildSignInMoveGrip() : BuildDesktopHeader(menu);

        if (!secureMode)
        {
            var status = StatusRow();
            Grid.SetColumn(status, 0); Grid.SetColumnSpan(status, root.ColumnDefinitions.Count); Grid.SetRow(status, 3);
            root.Children.Add(status);
        }

        wordMenuAnchor = new Border { Background = Brushes.Transparent };
        wordMenuAnchor.MouseLeftButtonDown += (_, e) =>
        {
            if (!CanSaveCurrentWord) return;
            ToggleWordMenu(e.GetPosition(wordMenuAnchor));
            e.Handled = true;
        };
        Grid.SetColumn(wordMenuAnchor, 1); Grid.SetRow(wordMenuAnchor, 0); Grid.SetRowSpan(wordMenuAnchor, KeyboardLayout.Rows.Length);
        keys.Children.Add(wordMenuAnchor);

        BuildPhoneNumberKeySlot(navigation);

        Grid.SetColumn(topBar, 0); Grid.SetColumnSpan(topBar, root.ColumnDefinitions.Count); Grid.SetRow(topBar, 0);
        root.Children.Add(topBar);

        var keyLayout = BuildDragKeyLayout(keys);
        Grid.SetColumn(keyLayout, 1); Grid.SetRow(keyLayout, 2);
        root.Children.Add(keyLayout);
        keys.SizeChanged += (_, _) =>
        {
            UpdateKeyboardTextForSize();
            RememberDesktopKeyboardArea();
        };
        if (secureMode) return WrapSignInLayout(root, keys, navigation);

        desktopBodyRoot = root;
        var titleBar = BuildDesktopTitleBar();
        DockPanel.SetDock(titleBar, Dock.Top);
        var shell = new DockPanel { LastChildFill = true };
        shell.Children.Add(titleBar);
        shell.Children.Add(desktopBodyRoot);
        return shell;
    }

    KeyboardAreaSize? CurrentKeyboardArea() => KeyboardAreaSize.Measure(keyboardKeyGrid.ActualWidth, keyboardKeyGrid.ActualHeight);

    void RememberDesktopKeyboardArea()
    {
        if (secureMode || !useInstalledLayout || !positionTrackingReady || desktopSessionSuspended || keyboardHidden
            || WindowState != WindowState.Normal || CurrentKeyboardArea() is not { } measured || cfg.KeyboardArea == measured) return;
        cfg.KeyboardArea = measured;
        positionSaveTimer.Stop();
        positionSaveTimer.Start();
    }

    internal static Grid BuildKeyDeck(Func<KeyDef, Button> createKey, out Grid navigation, bool secureMode = false,
        Button emojiKey = null, Action<ColumnDefinition> registerEmojiColumn = null, bool emojiEnabled = false)
    {
        var rows = secureMode ? KeyboardLayout.Rows : KeyboardLayout.DesktopRows;
        var deck = new Grid();
        deck.ColumnDefinitions.Add(Col(KeyboardLayout.MainColumnWeight(!secureMode && emojiEnabled)));
        deck.ColumnDefinitions.Add(Col(KeyboardLayout.NavigationGapWeight));
        deck.ColumnDefinitions.Add(Col(KeyboardLayout.NavigationColumnWeight));
        var tray = new Border
        {
            Background = KeyboardTray, BorderBrush = SoftKeyKeyDesign.MutedDivider,
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10),
            Margin = new Thickness(-3, -1, -3, 0), IsHitTestVisible = false, SnapsToDevicePixels = true
        };
        Grid.SetColumnSpan(tray, 3);
        Grid.SetRowSpan(tray, rows.Length);
        deck.Children.Add(tray);
        for (int i = 0; i < rows.Length; i++)
        {
            deck.RowDefinitions.Add(Row1());
            var row = BuildKeyRow(rows[i], createKey, groupFunctions: i == 0,
                emojiKey: !secureMode && i == rows.Length - 1 ? emojiKey : null,
                registerEmojiColumn: registerEmojiColumn,
                emojiEnabled: emojiEnabled);
            Grid.SetRow(row, i);
            deck.Children.Add(row);
        }

        navigation = new Grid();
        for (int i = 0; i < KeyboardLayout.NavigationKeys.Length; i++)
        {
            if (i > 0 && i % 2 == 0)
                navigation.RowDefinitions.Add(new RowDefinition { Height = new GridLength(NavigationGroupGap) });
            var button = createKey(KeyboardLayout.NavigationKeys[i]);
            Grid.SetRow(button, navigation.RowDefinitions.Count);
            navigation.RowDefinitions.Add(Row1());
            navigation.Children.Add(button);
        }
        // The desktop phone shortcut has a reserved row so the other keys keep their positions.
        navigation.RowDefinitions.Add(new RowDefinition { Height = new GridLength(7) });
        navigation.RowDefinitions.Add(Row1());
        Grid.SetColumn(navigation, 2);
        Grid.SetRowSpan(navigation, rows.Length);
        deck.Children.Add(navigation);
        return deck;
    }

    static Grid BuildKeyRow(KeyDef[] keys, Func<KeyDef, Button> createKey, bool groupFunctions,
        Button emojiKey = null, Action<ColumnDefinition> registerEmojiColumn = null, bool emojiEnabled = false)
    {
        var grid = new Grid();
        for (int i = 0; i < keys.Length; i++)
        {
            if (groupFunctions && i > 0 && i % 4 == 0) grid.ColumnDefinitions.Add(Col(FunctionGroupGap));
            var button = createKey(keys[i]);
            Grid.SetColumn(button, grid.ColumnDefinitions.Count);
            grid.ColumnDefinitions.Add(Col(keys[i].W));
            grid.Children.Add(button);
            if (!groupFunctions && emojiKey != null && keys[i].Label == "Alt")
            {
                var emojiColumn = new ColumnDefinition
                {
                    Width = new GridLength(emojiEnabled ? KeyboardLayout.EmojiKeyUnits : 0, GridUnitType.Star)
                };
                registerEmojiColumn?.Invoke(emojiColumn);
                Grid.SetColumn(emojiKey, grid.ColumnDefinitions.Count);
                grid.ColumnDefinitions.Add(emojiColumn);
                grid.Children.Add(emojiKey);
            }
        }
        return grid;
    }
}
