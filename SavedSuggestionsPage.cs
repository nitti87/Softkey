using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Mail;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

sealed class SavedSuggestionsPage : UserControl
{
    const string EnableSuggestionsLabel = "Aktivera specifika ordförslag";
    const string BookmarkGlyph = "M 5.5,3.5 H 14.5 Q 16,3.5 16,5 V 16.5 L 10,13.2 L 4,16.5 V 5 Q 4,3.5 5.5,3.5 Z";
    const string EmailIconOutline = "M 2.5,5.5 Q 2.5,4 4,4 H 16 Q 17.5,4 17.5,5.5 V 14.5 Q 17.5,16 16,16 H 4 Q 2.5,16 2.5,14.5 Z M 3.2,5.2 L 10,10.5 L 16.8,5.2";
    const string PencilIconOutline = "M 11.8,3.2 L 14.8,6.2 L 6.2,14.8 H 3.2 V 11.8 Z M 10.2,4.8 L 13.2,7.8";
    const string TrashIconOutline = "M 3.5,5.5 H 14.5 M 6.8,5.5 V 3.8 Q 6.8,2.8 7.8,2.8 H 10.2 Q 11.2,2.8 11.2,3.8 V 5.5 M 4.8,5.5 L 5.5,14.5 Q 5.6,15.5 6.6,15.5 H 11.4 Q 12.4,15.5 12.5,14.5 L 13.2,5.5";
    const string PlusIconOutline = "M 6,2 V 10 M 2,6 H 10";
    const string BackChevronOutline = "M 8.8,3 L 4.8,7 L 8.8,11";
    const string ShieldCheckOutline = "M 8,1.5 L 13.5,3.7 V 8.1 C 13.5,11.4 11.1,13.7 8,14.7 C 4.9,13.7 2.5,11.4 2.5,8.1 V 3.7 Z M 5.6,8.3 L 7.2,9.9 L 10.6,6.5";
    const string InfoCircleOutline = "M 8,2 A 6,6 0 1 1 8,14 A 6,6 0 1 1 8,2 M 8,5.2 V 8.4 M 8,10.7 V 11";

    static readonly Brush SubtleInputSurface = SoftKeyTheme.Paint(0xF7F5F0, 0x1B2028);
    static readonly Brush RowDividerBrush = SoftKeyTheme.Paint(0xECE9E1, 0x363D47);
    static readonly Brush RowHoverBrush = SoftKeyTheme.Paint(0xF5F3EE, 0x303B4A);
    static readonly Brush RowSelectedBrush = SoftKeyTheme.Paint(0xEEF3F8, 0x203A51, ThemeInk.SecondarySurface);

    readonly SavedTextStore store;
    readonly bool hasTarget, passwordTarget;
    readonly Func<SavedTextEntry, Task<string>> useEntry;
    readonly Func<bool, bool> saveEnabled;
    readonly Action close;
    readonly ListBox entries = new() { BorderThickness = new Thickness(0), Background = Brushes.Transparent };
    readonly TextBlock empty = new()
    {
        Text = "Inga sparade förslag ännu.\nKlicka på ”Nytt förslag” ovan för att lägga till ett.",
        FontSize = 12.5, LineHeight = 20, TextAlignment = TextAlignment.Center,
        Foreground = SoftKeyPopupDesign.SecondaryText,
        VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center,
        IsHitTestVisible = false
    };
    readonly TextBlock countText = new() { FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.PrimaryText };
    readonly TextBox name = new() { MaxLength = 55 };
    readonly TextBox text = new() { MaxLength = 512 };
    readonly PasswordBox secret = new() { MaxLength = 512 };
    readonly TextBlock nameLabel = FieldLabel("Namn i förslagslistan");
    readonly TextBlock valueLabel = FieldLabel("E-postadress");
    readonly TextBlock editorHeading = new()
    {
        FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.PrimaryText,
        VerticalAlignment = VerticalAlignment.Center
    };
    readonly TextBlock listFeedback = new()
    {
        FontSize = 11.5, Foreground = SoftKeyPopupDesign.SecondaryText, Margin = new Thickness(0, 0, 14, 0),
        VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
        Visibility = Visibility.Collapsed
    };
    readonly TextBlock editFeedback = Feedback();
    readonly TextBlock toggleFeedback = Feedback();
    readonly Border listReveal = new() { ClipToBounds = true };
    readonly Border disabledNotice;
    readonly Border passwordNote;
    readonly SoftKeyCheckBox enableSuggestions = SoftKeySettingsDesign.CheckOption(
        EnableSuggestionsLabel,
        "Föreslå sparade e-postadresser, lösenord och telefonnummer i rätt fält.",
        SoftKeySettingsDesign.Icon(BookmarkGlyph));
    readonly Dictionary<SavedTextKind, RadioButton> kinds = new();
    readonly Button remove = SoftKeyButtonDesign.Destructive("Ta bort");
    readonly StackPanel listView, editorView;
    readonly SoftKeyListPager entriesPager = new();
    readonly Border listFeedbackToast;
    readonly DispatcherTimer listFeedbackTimer = new() { Interval = TimeSpan.FromSeconds(3.5) };
    SavedTextEntry editingEntry;
    SavedTextKind selectedKind;
    Control activeField;
    bool usingEntry;
    bool suggestionsEnabled;
    int listTransition;

    public SavedSuggestionsPage(SavedTextStore store, bool hasTarget, bool passwordTarget,
        Func<SavedTextEntry, Task<string>> useEntry, Action close, bool suggestionsEnabled, Func<bool, bool> saveEnabled)
    {
        this.store = store;
        this.hasTarget = hasTarget;
        this.passwordTarget = passwordTarget;
        this.useEntry = useEntry;
        this.close = close;
        this.suggestionsEnabled = suggestionsEnabled;
        this.saveEnabled = saveEnabled;
        disabledNotice = InfoStrip(InfoCircleOutline,
            "Specifika förslag är avstängda. Slå på för att hantera och föreslå sparade värden.",
            new Thickness(16, 10, 16, 14));
        passwordNote = InfoStrip(ShieldCheckOutline,
            "Lösenordet skyddas lokalt med Windows kryptering.",
            new Thickness(0, 10, 0, 0));
        AutomationProperties.SetLiveSetting(listFeedback, AutomationLiveSetting.Polite);
        listFeedbackToast = SoftKeyScrollDesign.CreateFeedbackToast(listFeedback);
        listFeedbackTimer.Tick += (_, _) => ShowListFeedback();
        Unloaded += (_, _) => listFeedbackTimer.Stop();
        listView = BuildList();
        editorView = BuildEditor();
        editorView.Visibility = Visibility.Collapsed;
        var pages = new Grid();
        pages.Children.Add(listView);
        pages.Children.Add(editorView);
        Content = pages;
        SetListVisibility(animate: false);
        Reload();
    }

    public event Action EditingChanged;
    public bool IsEditing => editorView.Visibility == Visibility.Visible;

    public bool FocusInput() => IsEditing && (activeField is { IsVisible: true } ? activeField : name).Focus();
    public void ClearSecret() => secret.Clear();

    StackPanel BuildList()
    {
        enableSuggestions.Focusable = false;
        enableSuggestions.Margin = new Thickness(16, 14, 16, 0);
        enableSuggestions.IsChecked = suggestionsEnabled;
        AutomationProperties.SetName(enableSuggestions, EnableSuggestionsLabel);
        enableSuggestions.Checked += ChangeSuggestionsEnabled;
        enableSuggestions.Unchecked += ChangeSuggestionsEnabled;
        toggleFeedback.Margin = new Thickness(16, 4, 16, 0);

        var addContent = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        addContent.Children.Add(new Path
        {
            Data = Geometry.Parse(PlusIconOutline), Stroke = SoftKeyPopupDesign.OnAccentText, StrokeThickness = 1.7,
            Width = 11, Height = 11, Stretch = Stretch.Uniform,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
            Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false
        });
        addContent.Children.Add(new TextBlock
        {
            Text = "Nytt förslag", FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center
        });
        var add = SoftKeyButtonDesign.Action("", primary: true);
        add.Content = addContent;
        add.Width = double.NaN;
        add.MinWidth = 112;
        add.Height = 34;
        add.Padding = new Thickness(11, 0, 12, 0);
        add.Margin = new Thickness(0);
        add.Focusable = false;
        AutomationProperties.SetName(add, "Nytt förslag");
        add.Click += (_, _) => OpenEditor(null);

        var countBadge = new Border
        {
            Background = SoftKeyPopupDesign.DialogFooter, BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(9),
            Padding = new Thickness(8, 1.5, 8, 2), Margin = new Thickness(8, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center, Child = countText
        };
        var headingGroup = new WrapPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        headingGroup.Children.Add(new TextBlock
        {
            Text = "Sparade förslag", FontSize = 13.5, FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.PrimaryText, VerticalAlignment = VerticalAlignment.Center
        });
        headingGroup.Children.Add(countBadge);

        var cardHeaderRow = new DockPanel { Margin = new Thickness(13, 8, 10, 8) };
        DockPanel.SetDock(add, Dock.Right);
        cardHeaderRow.Children.Add(add);
        cardHeaderRow.Children.Add(headingGroup);
        var cardHeader = new Border
        {
            Background = SoftKeyPopupDesign.CardSurface, BorderBrush = RowDividerBrush,
            BorderThickness = new Thickness(0, 0, 0, 1),
            CornerRadius = new CornerRadius(SoftKeyPopupDesign.CardCornerRadius, SoftKeyPopupDesign.CardCornerRadius, 0, 0),
            Child = cardHeaderRow
        };

        var cardBody = new Grid();
        cardBody.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        cardBody.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        cardBody.Children.Add(cardHeader);
        var entriesHost = EntryList();
        Grid.SetRow(entriesHost, 1);
        cardBody.Children.Add(entriesHost);

        var listCard = new Border
        {
            Background = SoftKeyPopupDesign.CardSurface, BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(SoftKeyPopupDesign.CardCornerRadius),
            Child = cardBody
        };
        listReveal.Child = new Border
        {
            Padding = new Thickness(16, 11, 16, 14),
            Child = listCard
        };

        var done = SoftKeyButtonDesign.Action("OK", primary: true);
        done.Margin = new Thickness(0);
        done.Focusable = false;
        done.Click += (_, _) => close();
        var footer = new Grid();
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        footer.Children.Add(entriesPager.Control);
        Grid.SetColumn(done, 1);
        footer.Children.Add(done);

        var bodyContent = new StackPanel
        {
            Children = { enableSuggestions, toggleFeedback, disabledNotice, listReveal }
        };
        return SoftKeyPopupDesign.Sections(double.NaN, bodyContent, footer, new Thickness(0));
    }

    void ChangeSuggestionsEnabled(object sender, RoutedEventArgs e)
    {
        bool enabled = enableSuggestions.IsChecked == true;
        if (enabled == suggestionsEnabled) return;
        if (!saveEnabled(enabled))
        {
            enableSuggestions.IsChecked = suggestionsEnabled;
            ShowFeedback(toggleFeedback, "Kunde inte spara inställningen. Försök igen.", true);
            return;
        }
        suggestionsEnabled = enabled;
        ShowFeedback(toggleFeedback);
        if (!enabled) ShowListFeedback();
        SetListVisibility(animate: true);
    }

    void SetListVisibility(bool animate)
    {
        bool enabled = suggestionsEnabled;
        int transition = ++listTransition;
        var body = (FrameworkElement)listReveal.Child;
        double startHeight = listReveal.Visibility == Visibility.Visible ? listReveal.ActualHeight : 0;
        double startOpacity = listReveal.Opacity;
        listReveal.IsEnabled = enabled;
        disabledNotice.Visibility = enabled ? Visibility.Collapsed : Visibility.Visible;
        SyncPagerSuppression();

        void Finish()
        {
            listReveal.BeginAnimation(HeightProperty, null);
            listReveal.BeginAnimation(OpacityProperty, null);
            body.Height = double.NaN;
            listReveal.Height = double.NaN;
            listReveal.Opacity = enabled ? 1 : 0;
            listReveal.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
            if (enabled)
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => entriesPager.Refresh(entries.Items.Count)));
        }

        if (!animate || !SystemParameters.ClientAreaAnimation || !IsVisible || listView.ActualWidth <= 0)
        {
            Finish();
            return;
        }

        body.Height = double.NaN;
        body.Measure(new Size(listView.ActualWidth, double.PositiveInfinity));
        double expandedHeight = body.DesiredSize.Height;
        body.Height = expandedHeight;
        listReveal.Visibility = Visibility.Visible;
        var duration = new Duration(TimeSpan.FromMilliseconds(180));
        var height = new DoubleAnimation(startHeight, enabled ? expandedHeight : 0, duration)
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        height.Completed += (_, _) => { if (transition == listTransition) Finish(); };
        listReveal.BeginAnimation(HeightProperty, height);
        listReveal.BeginAnimation(OpacityProperty, new DoubleAnimation(startOpacity, enabled ? 1 : 0, duration));
    }

    StackPanel BuildEditor()
    {
        var backContent = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        backContent.Children.Add(new Path
        {
            Data = Geometry.Parse(BackChevronOutline), Stroke = SoftKeyPopupDesign.IconAccent, StrokeThickness = 1.6,
            Width = 10, Height = 10, Stretch = Stretch.Uniform,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
            Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false
        });
        backContent.Children.Add(new TextBlock
        {
            Text = "Tillbaka", FontSize = 12, FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.ActionText, VerticalAlignment = VerticalAlignment.Center
        });
        var back = SoftKeyButtonDesign.Action("");
        back.Content = backContent;
        back.Width = double.NaN;
        back.Height = 30;
        back.Margin = new Thickness(0);
        back.Padding = new Thickness(9, 0, 11, 0);
        back.Focusable = false;
        AutomationProperties.SetName(back, "Tillbaka till listan");
        back.Click += (_, _) => CloseEditor();

        var headerRow = new DockPanel { Margin = new Thickness(0, 0, 0, 10), LastChildFill = false };
        DockPanel.SetDock(back, Dock.Left);
        DockPanel.SetDock(editorHeading, Dock.Right);
        headerRow.Children.Add(back);
        headerRow.Children.Add(editorHeading);

        var cardStack = new StackPanel();
        cardStack.Children.Add(FieldLabel("Typ"));
        var choices = new UniformGrid { Rows = 1 };
        foreach (var (kind, label, accessibleLabel, iconOutline) in new[]
        {
            (SavedTextKind.Email, "E-post", "E-post", EmailIconOutline),
            (SavedTextKind.Password, "Lösenord", "Lösenord", SoftKeySettingsDesign.LockGlyph),
            (SavedTextKind.Phone, "Telefon", "Telefonnummer", PhoneNumberWindow.PhoneIconGeometry)
        })
        {
            var pillContent = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var iconPath = new Path
            {
                Data = Geometry.Parse(iconOutline), Width = 14, Height = 14, Stretch = Stretch.Uniform,
                StrokeThickness = 1.5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round, Margin = new Thickness(0, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false
            };
            iconPath.SetBinding(Shape.StrokeProperty, new Binding(nameof(Control.Foreground))
            {
                RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(RadioButton), 1)
            });
            pillContent.Children.Add(iconPath);
            pillContent.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });

            var choice = new RadioButton
            {
                GroupName = "SavedSuggestionKind",
                Content = pillContent,
                MinHeight = 34,
                Focusable = false,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = SoftKeyPopupDesign.SecondaryText,
                Padding = new Thickness(6, 2, 6, 2),
                Margin = new Thickness(kind == SavedTextKind.Email ? 0 : 2, 0, kind == SavedTextKind.Phone ? 0 : 2, 0),
                Template = SegmentPillTemplate()
            };
            AutomationProperties.SetName(choice, accessibleLabel);
            choice.Checked += (_, _) => { selectedKind = kind; RefreshValueField(); };
            kinds.Add(kind, choice);
            choices.Children.Add(choice);
        }

        var tray = new Border
        {
            Background = SoftKeyKeyDesign.TraySurface, BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(9),
            Padding = new Thickness(3), Child = choices
        };
        cardStack.Children.Add(tray);
        cardStack.Children.Add(new Border
        {
            Height = 1, Background = RowDividerBrush, Margin = new Thickness(0, 12, 0, 11), IsHitTestVisible = false
        });

        nameLabel.Margin = new Thickness(0, 0, 0, 5);
        cardStack.Children.Add(nameLabel);
        cardStack.Children.Add(InputFrame(name));
        valueLabel.Margin = new Thickness(0, 11, 0, 5);
        cardStack.Children.Add(valueLabel);
        cardStack.Children.Add(InputFrame(text));
        cardStack.Children.Add(InputFrame(secret));
        AutomationProperties.SetName(secret, "Lösenord");
        foreach (var field in new Control[] { name, text, secret }) field.GotKeyboardFocus += (_, _) => activeField = field;
        name.TextChanged += (_, _) => ShowFeedback(editFeedback);
        text.TextChanged += (_, _) => ShowFeedback(editFeedback);
        secret.PasswordChanged += (_, _) => ShowFeedback(editFeedback);
        cardStack.Children.Add(passwordNote);
        cardStack.Children.Add(editFeedback);

        var formCard = new Border
        {
            Background = SoftKeyPopupDesign.CardSurface, BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(SoftKeyPopupDesign.CardCornerRadius),
            Padding = new Thickness(13), Child = cardStack
        };

        remove.Focusable = false;
        remove.Margin = new Thickness(0);
        remove.Click += (_, _) => RemoveEntry(editingEntry, fromEditor: true);
        var cancel = SoftKeyButtonDesign.Action("Avbryt");
        cancel.Focusable = false;
        cancel.Click += (_, _) => CloseEditor();
        var save = SoftKeyButtonDesign.Action("Spara", primary: true);
        save.Focusable = false;
        save.Click += (_, _) => SaveEntry();

        var rightButtons = SoftKeyButtonDesign.Row(cancel, save);
        var footer = new DockPanel { LastChildFill = false };
        DockPanel.SetDock(remove, Dock.Left);
        DockPanel.SetDock(rightButtons, Dock.Right);
        footer.Children.Add(remove);
        footer.Children.Add(rightButtons);

        return SoftKeyPopupDesign.Sections(double.NaN, new StackPanel { Children = { headerRow, formCard } }, footer);
    }

    Grid EntryList()
    {
        var row = new FrameworkElementFactory(typeof(DockPanel));

        var actions = new FrameworkElementFactory(typeof(StackPanel), "RowActions");
        actions.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
        actions.SetValue(DockPanel.DockProperty, Dock.Right);
        actions.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        actions.SetValue(MarginProperty, new Thickness(6, 0, 0, 0));
        actions.SetValue(VisibilityProperty, Visibility.Collapsed);

        var fill = new FrameworkElementFactory(typeof(Button), "FillAction");
        fill.SetValue(ContentProperty, "Fyll i");
        fill.SetValue(HeightProperty, 28.0);
        fill.SetValue(PaddingProperty, new Thickness(10, 0, 10, 0));
        fill.SetValue(MarginProperty, new Thickness(0, 0, 4, 0));
        fill.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        fill.SetValue(FocusableProperty, false);
        fill.SetValue(FontSizeProperty, 12.0);
        fill.SetValue(FontWeightProperty, FontWeights.SemiBold);
        fill.SetValue(ForegroundProperty, SoftKeyPopupDesign.ActionText);
        fill.SetValue(ToolTipProperty, "Fyll i förslaget i fältet du valde innan du öppnade ordlistan.");
        fill.SetBinding(AutomationProperties.NameProperty, new Binding(nameof(SavedTextEntry.Name)) { StringFormat = "Fyll i {0}" });
        fill.SetValue(StyleProperty, FillPillStyle());
        if (!hasTarget) fill.SetValue(VisibilityProperty, Visibility.Collapsed);
        fill.AddHandler(Button.ClickEvent, new RoutedEventHandler(async (sender, e) =>
        {
            e.Handled = true;
            if (sender is Button { DataContext: SavedTextEntry entry })
            {
                entries.SelectedItem = entry;
                await UseEntry(entry);
            }
        }));
        actions.AppendChild(fill);

        var editBtn = RowIconAction(PencilIconOutline, "EditAction", "Redigera förslaget", "Redigera {0}",
            destructive: false, entry => OpenEditor(entry));
        actions.AppendChild(editBtn);

        var removeBtn = RowIconAction(TrashIconOutline, "RemoveAction", "Ta bort förslaget", "Ta bort {0}",
            destructive: true, entry => RemoveEntry(entry, fromEditor: false));
        actions.AppendChild(removeBtn);
        row.AppendChild(actions);

        var iconTile = new FrameworkElementFactory(typeof(Border));
        iconTile.SetValue(DockPanel.DockProperty, Dock.Left);
        iconTile.SetValue(WidthProperty, 34.0);
        iconTile.SetValue(HeightProperty, 34.0);
        iconTile.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
        iconTile.SetValue(Border.BackgroundProperty, SoftKeyPopupDesign.ActionSurface);
        iconTile.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        iconTile.SetValue(MarginProperty, new Thickness(6, 0, 11, 0));
        iconTile.SetValue(IsHitTestVisibleProperty, false);

        var icon = new FrameworkElementFactory(typeof(Path));
        icon.SetValue(WidthProperty, 17.0);
        icon.SetValue(HeightProperty, 17.0);
        icon.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        icon.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        icon.SetValue(Shape.StretchProperty, Stretch.Uniform);
        icon.SetValue(Shape.StrokeProperty, SoftKeyPopupDesign.IconAccent);
        icon.SetValue(Shape.StrokeThicknessProperty, 1.5);
        icon.SetValue(Shape.StrokeLineJoinProperty, PenLineJoin.Round);
        icon.SetValue(Shape.StrokeStartLineCapProperty, PenLineCap.Round);
        icon.SetValue(Shape.StrokeEndLineCapProperty, PenLineCap.Round);
        var iconStyle = new Style(typeof(Path));
        foreach (var (kind, drawing) in new[]
        {
            (SavedTextKind.Email, EmailIconOutline),
            (SavedTextKind.Password, SoftKeySettingsDesign.LockGlyph),
            (SavedTextKind.Phone, PhoneNumberWindow.PhoneIconGeometry)
        })
        {
            var state = new DataTrigger { Binding = new Binding(nameof(SavedTextEntry.Kind)), Value = kind };
            state.Setters.Add(new Setter(Path.DataProperty, Geometry.Parse(drawing)));
            iconStyle.Triggers.Add(state);
        }
        icon.SetValue(StyleProperty, iconStyle);
        iconTile.AppendChild(icon);
        row.AppendChild(iconTile);

        var labels = new FrameworkElementFactory(typeof(StackPanel));
        labels.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        var label = new FrameworkElementFactory(typeof(TextBlock));
        label.SetBinding(TextBlock.TextProperty, new Binding(nameof(SavedTextEntry.Name)));
        label.SetValue(TextBlock.FontSizeProperty, 13.0);
        label.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
        label.SetValue(TextBlock.ForegroundProperty, SoftKeyPopupDesign.PrimaryText);
        label.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
        labels.AppendChild(label);

        var subtitle = new FrameworkElementFactory(typeof(TextBlock));
        subtitle.SetValue(TextBlock.ForegroundProperty, SoftKeyPopupDesign.SecondaryText);
        subtitle.SetValue(TextBlock.FontSizeProperty, 12.0);
        subtitle.SetValue(MarginProperty, new Thickness(0, 1.5, 0, 0));
        var subtitleStyle = new Style(typeof(TextBlock));
        subtitleStyle.Setters.Add(new Setter(TextBlock.TextProperty, new Binding(nameof(SavedTextEntry.KindLabel))));
        var passwordSubtitle = new DataTrigger { Binding = new Binding(nameof(SavedTextEntry.Kind)), Value = SavedTextKind.Password };
        passwordSubtitle.Setters.Add(new Setter(TextBlock.TextProperty, "Lösenord · krypterat"));
        subtitleStyle.Triggers.Add(passwordSubtitle);
        subtitle.SetValue(StyleProperty, subtitleStyle);
        labels.AppendChild(subtitle);
        row.AppendChild(labels);

        var template = new DataTemplate { VisualTree = row };
        var showHoveredActions = new DataTrigger
        {
            Binding = new Binding("IsMouseOver") { RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(ListBoxItem), 1) },
            Value = true
        };
        showHoveredActions.Setters.Add(new Setter(VisibilityProperty, Visibility.Visible, "RowActions"));
        template.Triggers.Add(showHoveredActions);

        var showSelectedActions = new DataTrigger
        {
            Binding = new Binding("IsSelected") { RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(ListBoxItem), 1) },
            Value = true
        };
        showSelectedActions.Setters.Add(new Setter(VisibilityProperty, Visibility.Visible, "RowActions"));
        template.Triggers.Add(showSelectedActions);

        if (hasTarget && !passwordTarget)
        {
            var hidePasswordFill = new DataTrigger { Binding = new Binding(nameof(SavedTextEntry.Kind)), Value = SavedTextKind.Password };
            hidePasswordFill.Setters.Add(new Setter(VisibilityProperty, Visibility.Collapsed, "FillAction"));
            template.Triggers.Add(hidePasswordFill);
        }

        entries.ItemTemplate = template;
        entries.ItemContainerStyle = EntryItemStyle();
        entries.Padding = new Thickness(4, 2, 4, 4);
        entries.FontSize = 13;
        entries.SelectionChanged += (_, _) => ShowListFeedback();
        AutomationProperties.SetName(entries, "Sparade specifika förslag");
        ScrollViewer.SetHorizontalScrollBarVisibility(entries, ScrollBarVisibility.Disabled);
        ScrollViewer.SetVerticalScrollBarVisibility(entries, ScrollBarVisibility.Auto);

        var topFade = SoftKeyScrollDesign.CreateEdgeFade(bottom: false);
        var bottomFade = SoftKeyScrollDesign.CreateEdgeFade(bottom: true);
        entriesPager.Attach(entries, topFade, bottomFade, fallbackStride: 55.0);

        var body = new Grid { MinHeight = 148, MaxHeight = 208 };
        body.Children.Add(entries);
        body.Children.Add(topFade);
        body.Children.Add(bottomFade);
        body.Children.Add(empty);
        body.Children.Add(listFeedbackToast);
        return body;
    }

    static Style EntryItemStyle()
    {
        var template = new ControlTemplate(typeof(ListBoxItem));
        var container = new FrameworkElementFactory(typeof(Grid));
        var surface = new FrameworkElementFactory(typeof(Border), "RowSurface");
        surface.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
        surface.SetValue(Border.BorderThicknessProperty, new Thickness(0, 0, 0, 1));
        surface.SetValue(Border.PaddingProperty, new Thickness(8, 6, 8, 6));
        surface.SetValue(SoftKeyHoverTransition.BorderBrushProperty, RowDividerBrush);
        surface.SetBinding(SoftKeyHoverTransition.BackgroundProperty, new Binding("Background")
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
        });
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        surface.AppendChild(content);
        container.AppendChild(surface);

        var indicator = new FrameworkElementFactory(typeof(Border), "SelectionIndicator");
        indicator.SetValue(WidthProperty, 3.0);
        indicator.SetValue(HeightProperty, 24.0);
        indicator.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Left);
        indicator.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        indicator.SetValue(MarginProperty, new Thickness(4, 0, 0, 0));
        indicator.SetValue(Border.CornerRadiusProperty, new CornerRadius(2));
        indicator.SetValue(Border.BackgroundProperty, SoftKeyPopupDesign.Accent);
        indicator.SetValue(VisibilityProperty, Visibility.Collapsed);
        indicator.SetValue(IsHitTestVisibleProperty, false);
        container.AppendChild(indicator);
        template.VisualTree = container;

        var selectedIndicator = new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true };
        selectedIndicator.Setters.Add(new Setter(VisibilityProperty, Visibility.Visible, "SelectionIndicator"));
        template.Triggers.Add(selectedIndicator);

        var focused = new Trigger { Property = IsKeyboardFocusedProperty, Value = true };
        focused.Setters.Add(new Setter(SoftKeyHoverTransition.BorderBrushProperty, SoftKeyPopupDesign.Accent, "RowSurface"));
        template.Triggers.Add(focused);

        var style = new Style(typeof(ListBoxItem));
        style.Setters.Add(new Setter(TemplateProperty, template));
        style.Setters.Add(new Setter(MinHeightProperty, 54.0));
        style.Setters.Add(new Setter(BackgroundProperty, Brushes.Transparent));
        style.Setters.Add(new Setter(MarginProperty, new Thickness(3, 1, 3, 0)));

        var hovered = new Trigger { Property = IsMouseOverProperty, Value = true };
        hovered.Setters.Add(new Setter(BackgroundProperty, RowHoverBrush));
        style.Triggers.Add(hovered);

        var selected = new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true };
        selected.Setters.Add(new Setter(BackgroundProperty, RowSelectedBrush));
        style.Triggers.Add(selected);
        return style;
    }

    FrameworkElementFactory RowIconAction(string outline, string name, string tooltip, string accessibleName,
        bool destructive, Action<SavedTextEntry> onClick)
    {
        var button = new FrameworkElementFactory(typeof(Button), name);
        button.SetValue(WidthProperty, 28.0);
        button.SetValue(HeightProperty, 28.0);
        button.SetValue(MarginProperty, new Thickness(2, 0, 2, 0));
        button.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        button.SetValue(FocusableProperty, false);
        button.SetValue(ToolTipProperty, tooltip);
        button.SetBinding(AutomationProperties.NameProperty, new Binding(nameof(SavedTextEntry.Name)) { StringFormat = accessibleName });
        button.SetValue(StyleProperty, RowIconActionStyle(destructive));

        var glyph = new FrameworkElementFactory(typeof(Path));
        glyph.SetValue(Path.DataProperty, Geometry.Parse(outline));
        glyph.SetBinding(Shape.StrokeProperty, new Binding(nameof(Control.Foreground))
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Button), 1)
        });
        glyph.SetValue(Shape.StrokeThicknessProperty, 1.45);
        glyph.SetValue(Shape.StretchProperty, Stretch.Uniform);
        glyph.SetValue(Shape.StrokeStartLineCapProperty, PenLineCap.Round);
        glyph.SetValue(Shape.StrokeEndLineCapProperty, PenLineCap.Round);
        glyph.SetValue(Shape.StrokeLineJoinProperty, PenLineJoin.Round);
        glyph.SetValue(WidthProperty, 13.5);
        glyph.SetValue(HeightProperty, 13.5);
        button.AppendChild(glyph);

        button.AddHandler(Button.ClickEvent, new RoutedEventHandler((sender, e) =>
        {
            e.Handled = true;
            if (sender is Button { DataContext: SavedTextEntry entry })
            {
                entries.SelectedItem = entry;
                onClick(entry);
            }
        }));
        return button;
    }

    static Style RowIconActionStyle(bool destructive)
    {
        var template = new ControlTemplate(typeof(Button));
        var surface = new FrameworkElementFactory(typeof(Border));
        surface.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
        surface.SetBinding(SoftKeyHoverTransition.BackgroundProperty, new Binding("Background")
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
        });
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        content.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        surface.AppendChild(content);
        template.VisualTree = surface;

        var style = new Style(typeof(Button));
        style.Setters.Add(new Setter(TemplateProperty, template));
        style.Setters.Add(new Setter(BackgroundProperty, Brushes.Transparent));
        style.Setters.Add(new Setter(ForegroundProperty, SoftKeyPopupDesign.SecondaryText));
        var hovered = new Trigger { Property = IsMouseOverProperty, Value = true };
        hovered.Setters.Add(new Setter(BackgroundProperty, destructive ? SoftKeyPopupDesign.ErrorSurface : SoftKeyPopupDesign.CardHoverSurface));
        if (destructive) hovered.Setters.Add(new Setter(ForegroundProperty, SoftKeyPopupDesign.ErrorText));
        style.Triggers.Add(hovered);
        var pressed = new Trigger { Property = Button.IsPressedProperty, Value = true };
        pressed.Setters.Add(new Setter(BackgroundProperty, destructive ? SoftKeyPopupDesign.ErrorBorder : SoftKeyPopupDesign.ActionPressed));
        style.Triggers.Add(pressed);
        return style;
    }

    static Style FillPillStyle()
    {
        var template = new ControlTemplate(typeof(Button));
        var surface = new FrameworkElementFactory(typeof(Border));
        surface.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
        surface.SetBinding(SoftKeyHoverTransition.BackgroundProperty, new Binding("Background")
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
        });
        surface.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush")
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
        });
        surface.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        surface.SetBinding(Border.PaddingProperty, new Binding("Padding")
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
        });
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        content.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        surface.AppendChild(content);
        template.VisualTree = surface;

        var style = new Style(typeof(Button));
        style.Setters.Add(new Setter(TemplateProperty, template));
        style.Setters.Add(new Setter(BackgroundProperty, SoftKeyPopupDesign.ActionSurface));
        style.Setters.Add(new Setter(BorderBrushProperty, SoftKeyPopupDesign.ActionBorder));
        var hovered = new Trigger { Property = IsMouseOverProperty, Value = true };
        hovered.Setters.Add(new Setter(BackgroundProperty, SoftKeyPopupDesign.ActionHover));
        style.Triggers.Add(hovered);
        var pressed = new Trigger { Property = Button.IsPressedProperty, Value = true };
        pressed.Setters.Add(new Setter(BackgroundProperty, SoftKeyPopupDesign.ActionPressed));
        style.Triggers.Add(pressed);
        var disabled = new Trigger { Property = IsEnabledProperty, Value = false };
        disabled.Setters.Add(new Setter(OpacityProperty, 0.55));
        style.Triggers.Add(disabled);
        return style;
    }

    static ControlTemplate SegmentPillTemplate()
    {
        var surface = new FrameworkElementFactory(typeof(Border), "Surface");
        surface.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        surface.SetValue(SoftKeyHoverTransition.BorderBrushProperty, Brushes.Transparent);
        surface.SetValue(SoftKeyHoverTransition.BackgroundProperty, Brushes.Transparent);
        surface.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetBinding(MarginProperty, new Binding(nameof(Control.Padding)) { RelativeSource = RelativeSource.TemplatedParent });
        content.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        content.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        surface.AppendChild(content);

        var template = new ControlTemplate(typeof(RadioButton)) { VisualTree = surface };
        var hover = new MultiTrigger
        {
            Conditions = { new(IsMouseOverProperty, true), new(ToggleButton.IsCheckedProperty, false) }
        };
        hover.Setters.Add(new Setter(SoftKeyHoverTransition.BackgroundProperty, SoftKeyPopupDesign.CardHoverSurface, "Surface"));
        hover.Setters.Add(new Setter(Control.ForegroundProperty, SoftKeyPopupDesign.ActionText));
        template.Triggers.Add(hover);

        var active = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
        active.Setters.Add(new Setter(SoftKeyHoverTransition.BackgroundProperty, SoftKeyPopupDesign.CardSurface, "Surface"));
        active.Setters.Add(new Setter(SoftKeyHoverTransition.BorderBrushProperty, SoftKeyPopupDesign.ActionBorder, "Surface"));
        active.Setters.Add(new Setter(Control.ForegroundProperty, SoftKeyPopupDesign.ActionText));
        template.Triggers.Add(active);
        return template;
    }

    static Border InfoStrip(string iconGeometry, string message, Thickness margin)
    {
        var iconCanvas = new Canvas
        {
            Width = 16, Height = 16, Margin = new Thickness(0, 0, 9, 0),
            VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false
        };
        iconCanvas.Children.Add(new Path
        {
            Data = Geometry.Parse(iconGeometry), Stroke = SoftKeyPopupDesign.IconAccent, StrokeThickness = 1.45,
            StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
        });
        DockPanel.SetDock(iconCanvas, Dock.Left);

        var note = new TextBlock
        {
            Text = message, FontSize = 11.5, Foreground = SoftKeyPopupDesign.SecondaryText,
            TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center
        };
        return new Border
        {
            Background = SoftKeyKeyDesign.ModifierFace, CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 8.5, 12, 8.5), Margin = margin,
            Child = new DockPanel { Children = { iconCanvas, note } }
        };
    }

    static TextBlock FieldLabel(string label) => new()
    {
        Text = label, FontSize = 13, FontWeight = FontWeights.SemiBold,
        Foreground = SoftKeyPopupDesign.PrimaryText, Margin = new Thickness(0, 0, 0, 5)
    };

    static TextBlock Feedback()
    {
        var item = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap, FontSize = 12,
            Margin = new Thickness(0, 10, 0, 0), Visibility = Visibility.Collapsed
        };
        AutomationProperties.SetLiveSetting(item, AutomationLiveSetting.Polite);
        return item;
    }

    static Border InputFrame(Control input)
    {
        input.Height = 34;
        input.FontSize = 13;
        input.Foreground = SoftKeyPopupDesign.PrimaryText;
        if (input is TextBox tb) tb.CaretBrush = SoftKeyPopupDesign.PrimaryText;
        else if (input is PasswordBox pb) pb.CaretBrush = SoftKeyPopupDesign.PrimaryText;
        input.Padding = new Thickness(9, 4, 9, 4);
        input.VerticalContentAlignment = VerticalAlignment.Center;
        input.BorderThickness = new Thickness(0);
        input.Background = Brushes.Transparent;
        var frame = new Border
        {
            Child = input, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8),
            Background = SubtleInputSurface, BorderBrush = SoftKeyPopupDesign.CardBorder
        };
        frame.SetBinding(VisibilityProperty, new Binding(nameof(Visibility)) { Source = input });
        input.GotKeyboardFocus += (_, _) =>
        {
            frame.BorderBrush = SoftKeyPopupDesign.Accent;
            frame.Background = SoftKeyPopupDesign.CardSurface;
        };
        input.LostKeyboardFocus += (_, _) =>
        {
            frame.BorderBrush = SoftKeyPopupDesign.CardBorder;
            frame.Background = SubtleInputSurface;
        };
        return frame;
    }

    void RefreshValueField()
    {
        bool password = selectedKind == SavedTextKind.Password;
        nameLabel.Text = selectedKind == SavedTextKind.Phone ? "Namn i förslagslistan (valfritt)" : "Namn i förslagslistan";
        AutomationProperties.SetName(name, nameLabel.Text);
        valueLabel.Text = selectedKind switch
        {
            SavedTextKind.Password => "Lösenord",
            SavedTextKind.Phone => "Telefonnummer",
            _ => "E-postadress"
        };
        AutomationProperties.SetName(text, valueLabel.Text);
        text.Visibility = password ? Visibility.Collapsed : Visibility.Visible;
        secret.Visibility = password ? Visibility.Visible : Visibility.Collapsed;
        passwordNote.Visibility = password ? Visibility.Visible : Visibility.Collapsed;
        text.Clear();
        ClearSecret();
    }

    void OpenEditor(SavedTextEntry entry)
    {
        editingEntry = entry;
        editorHeading.Text = entry == null ? "Nytt förslag" : "Redigera förslag";
        selectedKind = entry?.Kind ?? SavedTextKind.Email;
        kinds[selectedKind].IsChecked = true;
        RefreshValueField();
        name.Text = entry?.Name ?? "";
        ShowFeedback(editFeedback);
        if (entry is { Kind: not SavedTextKind.Password })
        {
            var value = SavedTextStore.Open(entry);
            if (value == null) ShowFeedback(editFeedback, "Kunde inte öppna förslaget.", true);
            else
            {
                try { text.Text = Encoding.Unicode.GetString(value); }
                finally { CryptographicOperations.ZeroMemory(value); }
            }
        }
        remove.Visibility = entry == null ? Visibility.Collapsed : Visibility.Visible;
        listView.Visibility = Visibility.Collapsed;
        editorView.Visibility = Visibility.Visible;
        activeField = name;
        name.Focus();
        EditingChanged?.Invoke();
    }

    public void CloseEditor()
    {
        ClearSecret();
        text.Clear();
        editingEntry = null;
        editorView.Visibility = Visibility.Collapsed;
        listView.Visibility = Visibility.Visible;
        EditingChanged?.Invoke();
    }

    void Reload(Guid? select = null)
    {
        var items = store.Read();
        entries.ItemsSource = items;
        entries.SelectedItem = Array.Find(items, entry => entry.Id == select);
        countText.Text = $"{items.Length} st";
        empty.Visibility = items.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        entriesPager.Refresh(items.Length);
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => entriesPager.Refresh(items.Length)));
    }

    async Task UseEntry(SavedTextEntry entry)
    {
        if (!suggestionsEnabled || usingEntry || entry == null || !hasTarget) return;
        if (entry.Kind == SavedTextKind.Password && !passwordTarget) return;
        usingEntry = true;
        entries.IsEnabled = false;
        try
        {
            string error = await useEntry(entry);
            if (error == null) close();
            else ShowListFeedback(error, true);
        }
        finally
        {
            usingEntry = false;
            entries.IsEnabled = true;
        }
    }

    void SaveEntry()
    {
        var type = selectedKind;
        string label = name.Text.Trim();
        if (label.Length == 0)
        {
            if (type != SavedTextKind.Phone) { ShowFeedback(editFeedback, "Ge förslaget ett namn.", true); name.Focus(); return; }
            label = text.Text.Trim();
        }
        var id = editingEntry?.Id ?? Guid.NewGuid();
        if (store.Read().Any(entry => entry.Id != id && entry.Kind == type
            && string.Equals(entry.Name, label, StringComparison.CurrentCultureIgnoreCase)))
        {
            ShowFeedback(editFeedback, "Det finns redan ett förslag med det namnet.", true);
            name.Focus();
            return;
        }
        byte[] value;
        if (type == SavedTextKind.Password)
        {
            using var password = secret.SecurePassword;
            if (password.Length == 0) { ShowFeedback(editFeedback, "Skriv lösenordet som ska sparas.", true); secret.Focus(); return; }
            var memory = Marshal.SecureStringToGlobalAllocUnicode(password);
            try
            {
                value = new byte[password.Length * 2];
                Marshal.Copy(memory, value, 0, value.Length);
            }
            finally { Marshal.ZeroFreeGlobalAllocUnicode(memory); }
        }
        else
        {
            string input = text.Text.Trim();
            bool valid = type == SavedTextKind.Email
                ? MailAddress.TryCreate(input, out var address) && address.Address == input
                : SavedTextStore.IsPhoneNumber(input);
            if (!valid)
            {
                ShowFeedback(editFeedback, type == SavedTextKind.Email ? "Skriv hela e-postadressen." : "Skriv ett telefonnummer.", true);
                text.Focus();
                return;
            }
            value = Encoding.Unicode.GetBytes(input);
        }
        try
        {
            for (int i = 0; i < value.Length; i += 2)
                if (char.IsControl((char)(value[i] | (value[i + 1] << 8))))
                {
                    ShowFeedback(editFeedback, "Använd ett värde på en rad.", true);
                    return;
                }
            if (!store.Save(id, label, type, value))
            {
                ShowFeedback(editFeedback, "Kunde inte spara förslaget. Försök igen.", true);
                return;
            }
            CloseEditor();
            Reload(id);
            ShowListFeedback("Förslaget är sparat.");
        }
        finally { CryptographicOperations.ZeroMemory(value); }
    }

    void RemoveEntry(SavedTextEntry entry, bool fromEditor)
    {
        if (entry == null) return;
        if (!store.Remove(entry.Id))
        {
            if (fromEditor) ShowFeedback(editFeedback, "Kunde inte ta bort förslaget. Försök igen.", true);
            else ShowListFeedback("Kunde inte ta bort förslaget. Försök igen.", true);
            return;
        }
        if (fromEditor) CloseEditor();
        Reload();
        ShowListFeedback("Förslaget är borttaget.");
    }

    void ShowListFeedback(string message = null, bool error = false)
    {
        listFeedbackTimer.Stop();
        SoftKeyScrollDesign.SetFeedbackToast(listFeedbackToast, listFeedback, message, error);
        if (!string.IsNullOrEmpty(message) && !error) listFeedbackTimer.Start();
    }

    void SyncPagerSuppression()
        => entriesPager.SetSuppressed(!suggestionsEnabled);

    static void ShowFeedback(TextBlock feedback, string message = null, bool error = false)
    {
        feedback.Text = message ?? "";
        feedback.Foreground = error ? SoftKeyPopupDesign.ErrorText : SoftKeyPopupDesign.SecondaryText;
        feedback.Visibility = message == null ? Visibility.Collapsed : Visibility.Visible;
    }
}
