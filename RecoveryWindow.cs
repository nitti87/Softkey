using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

sealed record RecoveryStatusReport(
    bool HasWarning,
    string Headline,
    string Subtitle,
    string BadgeText,
    string AutoclickChip,
    bool AutoclickActive,
    bool AutoclickWarning,
    string SignInChip,
    bool SignInOk,
    bool SignInWarning,
    bool RotationPaused,
    string Notice);

sealed class RecoveryWindow : Window
{
    internal static readonly Geometry IconGeometry = Geometry.Parse("M 3,9 A 7,7 0 1 1 5,15 M 3,4 V 9 H 8 M 10,6 V 10 L 13,12");

    const string ShieldOkGlyph = "M 10,2 L 16,4.5 V 9.5 C 16,13.5 13.4,16.4 10,17.8 C 6.6,16.4 4,13.5 4,9.5 V 4.5 Z M 7.2,10 L 9.1,11.9 L 13,8";
    const string ShieldWarnGlyph = "M 10,2 L 16,4.5 V 9.5 C 16,13.5 13.4,16.4 10,17.8 C 6.6,16.4 4,13.5 4,9.5 V 4.5 Z M 10,6.8 V 10.6 M 10,13.3 V 13.6";
    const string LockGlyph = "M 6.5,9.5 V 7 A 3.5,3.5 0 0 1 13.5,7 V 9.5 M 4.5,9.5 H 15.5 Q 16.5,9.5 16.5,10.5 V 16 Q 16.5,17 15.5,17 H 4.5 Q 3.5,17 3.5,16 V 10.5 Q 3.5,9.5 4.5,9.5 Z M 10,12.5 V 14.3";
    const string KeyboardGlyph = "M 2,6.2 Q 2,5 3.2,5 H 16.8 Q 18,5 18,6.2 V 13.8 Q 18,15 16.8,15 H 3.2 Q 2,15 2,13.8 Z M 4.8,8 H 6.2 M 8,8 H 9.4 M 11.2,8 H 12.6 M 14.2,8 H 15.4 M 5,10.5 H 6.4 M 8.2,10.5 H 9.6 M 11.4,10.5 H 12.8 M 6.5,13 H 13.5";
    const string EaseGlyph = "M 10,6 A 1.6,1.6 0 1 1 9.99,6 M 4.5,7.8 H 15.5 M 10,7.8 V 12.5 M 7.2,17 L 10,12.5 L 12.8,17";
    const string ChevronGlyph = "M 4,2.5 L 7.5,6 L 4,9.5";

    static readonly CultureInfo SwedishCulture = CultureInfo.GetCultureInfo("sv-SE");
    static readonly Brush OkBg = SoftKeyPopupDesign.SuccessSurface;
    static readonly Brush OkBorder = SoftKeyPopupDesign.SuccessBorder;
    static readonly Brush OkFg = SoftKeyPopupDesign.SuccessText;
    static readonly Brush NeutralBg = SoftKeyKeyDesign.ModifierFace;
    static readonly Brush NeutralBorder = SoftKeyPopupDesign.CardBorder;
    static readonly Brush NeutralFg = SoftKeyPopupDesign.SecondaryText;
    static readonly Brush InsetSurface = SoftKeyKeyDesign.WindowSurface;
    static readonly Brush LoadingSurface = FrozenBrush(0xF7, 0xF5, 0xF0);
    static readonly Brush SoftDivider = FrozenBrush(0xEC, 0xE9, 0xE1);
    static readonly Brush OlderTileBg = SoftKeyKeyDesign.ModifierFace;
    static readonly Brush CardIdleBorder = FrozenBrush(0xDF, 0xDB, 0xD2);
    static readonly Style PointCardStyle = CreatePointCardStyle();

    readonly SoftKeySmoothScroller smoothScroll = new();
    readonly Border pointsCountBadge = new()
    {
        Background = SoftKeyPopupDesign.TitleBarSurface,
        BorderBrush = NeutralBorder,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(9),
        Padding = new Thickness(8, 1.5, 8, 2),
        Margin = new Thickness(8, 0, 8, 0),
        VerticalAlignment = VerticalAlignment.Center
    };
    readonly TextBlock pointsCountText = new()
    {
        Text = "Kontrollerar…",
        FontSize = 11,
        FontWeight = FontWeights.SemiBold,
        Foreground = SoftKeyPopupDesign.PrimaryText
    };
    readonly StackPanel entriesPanel = new();
    readonly Border timelineLine = new()
    {
        Width = 2, Background = NeutralBorder, HorizontalAlignment = HorizontalAlignment.Left,
        Margin = new Thickness(28, 26, 0, 26), IsHitTestVisible = false, Visibility = Visibility.Collapsed
    };
    readonly Border inlineAlert = new()
    {
        Margin = new Thickness(0, 0, 0, 8),
        Padding = new Thickness(10, 6, 10, 6),
        CornerRadius = new CornerRadius(8),
        Background = SoftKeyPopupDesign.ErrorSurface,
        BorderBrush = SoftKeyPopupDesign.ErrorBorder,
        BorderThickness = new Thickness(1),
        Visibility = Visibility.Collapsed
    };
    readonly TextBlock inlineAlertText = new()
    {
        FontSize = 11.5,
        FontWeight = FontWeights.Medium,
        Foreground = SoftKeyPopupDesign.ErrorText,
        TextWrapping = TextWrapping.Wrap
    };
    readonly Border autoclickChip = StatusChip();
    readonly Border signInChip = StatusChip();

    Border heroCard;
    Border heroTile;
    System.Windows.Shapes.Path heroGlyph;
    TextBlock heroTitle;
    TextBlock heroSubtitle;
    Border heroBadge;
    TextBlock heroBadgeText;
    TextBlock heroNoticeText;

    internal bool Reviewed { get; private set; }
    bool unreadablePoints;

    internal RecoveryWindow(RecoveryPoints store, Func<RecoveryStatusReport> readStatus, Action<ProfileBackup, string> preview,
        Func<bool> testKeyboard, Func<bool> configureKeyboard)
    {
        Title = "Återställning";
        ShowInTaskbar = false;
        Typography.SetNumeralAlignment(pointsCountText, FontNumeralAlignment.Tabular);
        pointsCountBadge.Child = pointsCountText;
        inlineAlert.Child = inlineAlertText;

        var initialStatus = readStatus();
        heroCard = BuildHeroCard(initialStatus);

        var body = new StackPanel();
        body.Children.Add(heroCard);
        body.Children.Add(BuildPointsCard());
        body.Children.Add(BuildFallbackCard(out var tryButton, out var settingsButton));

        var scroll = new ScrollViewer
        {
            Content = body,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
            Padding = new Thickness(0)
        };
        var surfaceColor = ((SolidColorBrush)SoftKeyPopupDesign.DialogSurface).Color;
        var topFade = SoftKeyScrollDesign.CreateEdgeFade(bottom: false, surfaceColor);
        var bottomFade = SoftKeyScrollDesign.CreateEdgeFade(bottom: true, surfaceColor);
        topFade.Margin = new Thickness(0, 0, 18, 0);
        bottomFade.Margin = new Thickness(0, 0, 18, 0);

        var scrollHost = new Grid { Children = { scroll, topFade, bottomFade } };

        var ok = SoftKeyButtonDesign.Action("OK", primary: true);
        ok.IsDefault = ok.IsCancel = true;
        ok.Focusable = false;
        ok.Margin = new Thickness(0);
        ok.Click += (_, _) => Close();

        var up = SoftKeyScrollDesign.CreateStepButton("Bläddra upp", "Föregående", "M 7,11 L 7,3 M 3.5,6.5 L 7,3 L 10.5,6.5");
        var down = SoftKeyScrollDesign.CreateStepButton("Bläddra ned", "Nästa", "M 7,3 L 7,11 M 3.5,7.5 L 7,11 L 10.5,7.5");
        down.Margin = new Thickness(6, 0, 10, 0);
        up.Click += (_, _) => smoothScroll.AnimateBy(-Math.Max(80, scroll.ViewportHeight * 0.72), 240);
        down.Click += (_, _) => smoothScroll.AnimateBy(Math.Max(80, scroll.ViewportHeight * 0.72), 240);

        var scrollHint = new TextBlock
        {
            FontSize = 11.5,
            Foreground = NeutralFg,
            VerticalAlignment = VerticalAlignment.Center
        };
        var pager = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
            Children = { up, down, scrollHint }
        };

        void UpdateNavigation()
        {
            bool overflow = scroll.ScrollableHeight > 0.5;
            topFade.Visibility = overflow && scroll.VerticalOffset > 1.5 ? Visibility.Visible : Visibility.Collapsed;
            bottomFade.Visibility = overflow && scroll.VerticalOffset < scroll.ScrollableHeight - 1.5 ? Visibility.Visible : Visibility.Collapsed;
            pager.Visibility = overflow ? Visibility.Visible : Visibility.Collapsed;
            if (!overflow) return;

            bool canUp = scroll.VerticalOffset > 0.5;
            bool canDown = scroll.VerticalOffset < scroll.ScrollableHeight - 0.5;
            up.IsEnabled = canUp;
            up.Opacity = canUp ? 1.0 : 0.42;
            down.IsEnabled = canDown;
            down.Opacity = canDown ? 1.0 : 0.42;
            int first = 0, last = 0;
            for (int i = 0; i < entriesPanel.Children.Count; i++)
            {
                if (entriesPanel.Children[i] is not Button point) continue;
                double center = point.TranslatePoint(new Point(0, point.ActualHeight / 2), scroll).Y;
                if (center < 0 || center > scroll.ViewportHeight) continue;
                if (first == 0) first = i + 1;
                last = i + 1;
            }
            scrollHint.Text = first == 0 ? (canDown ? "Bläddra ned" : "Nederst")
                : first == last ? $"Visar {first} av {entriesPanel.Children.Count}"
                : $"Visar {first}–{last} av {entriesPanel.Children.Count}";
        }

        smoothScroll.ScrollUpdated += UpdateNavigation;
        smoothScroll.Attach(scroll, scroll, () => 56.0 * 2.5, () => Math.Max(80, scroll.ViewportHeight * 0.72));
        scroll.SizeChanged += (_, _) => UpdateNavigation();
        scroll.Loaded += (_, _) => UpdateNavigation();

        var footer = new Grid();
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        footer.Children.Add(pager);
        Grid.SetColumn(ok, 1);
        footer.Children.Add(ok);

        var sections = SoftKeyPopupDesign.Sections(SoftKeySettingsDesign.Width, scrollHost, footer, new Thickness(14, 12, 6, 12));
        Content = SoftKeyPopupDesign.Frame(Title, sections, Close, DragMove, SoftKeyPopupDesign.TitleIcon(IconGeometry));
        SoftKeyPopupDesign.ConfigureWindow(this, available =>
        {
            sections.Width = Math.Clamp(available.Width - 20, 300, SoftKeySettingsDesign.Width);
            scroll.MaxHeight = Math.Max(160, Math.Min(630, available.Height - 150));
        });
        SoftKeyPopupDesign.KeepResizeInWorkArea(this);

        ShowLoadingState();

        void Error(string text)
        {
            inlineAlertText.Text = text;
            inlineAlert.Visibility = Visibility.Visible;
            inlineAlert.BringIntoView();
        }

        void Launch(Func<bool> open)
        {
            if (!IsVisible) return;
            try { if (open()) { Close(); return; } }
            catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex)) { }
            Error("Windows kunde inte öppna hjälpmedlet. Försök igen på det upplåsta skrivbordet.");
        }
        tryButton.Click += (_, _) => Launch(testKeyboard);
        settingsButton.Click += (_, _) => Launch(configureKeyboard);

        async Task SelectAsync(RecoveryPoints.Point point, string timeLabel)
        {
            if (!IsVisible || !entriesPanel.IsEnabled) return;
            entriesPanel.IsEnabled = false;
            try
            {
                var verified = await Task.Run(() => store.Open(point));
                if (!IsVisible) return;
                Close();
                preview(verified, timeLabel);
            }
            catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex))
            {
                if (IsVisible) Error("Punkten kunde inte öppnas. Prova en annan tid.");
            }
            finally { entriesPanel.IsEnabled = true; }
        }

        ContentRendered += Populate;
        async void Populate(object sender, EventArgs args)
        {
            ContentRendered -= Populate;
            try
            {
                var index = await Task.Run(store.Inspect);
                if (!IsLoaded) return;

                unreadablePoints = index.Unreadable > 0;
                RefreshStatus(readStatus());
                pointsCountText.Text = $"{index.Points.Length} av {RecoveryPoints.Limit}";

                entriesPanel.Children.Clear();
                timelineLine.Visibility = index.Points.Length > 1 ? Visibility.Visible : Visibility.Collapsed;
                if (index.Points.Length == 0)
                    entriesPanel.Children.Add(BuildEmptyState());
                else
                {
                    var displayedTimes = new HashSet<string>();
                    for (int i = 0; i < index.Points.Length; i++)
                    {
                        var point = index.Points[i];
                        var localTime = point.CreatedUtc.ToLocalTime();
                        string label = FormatRelativeTime(localTime);
                        if (!displayedTimes.Add(label)) label += $" · nr {i + 1}";
                        var card = BuildPointCard(localTime, label, i, () => _ = SelectAsync(point, label));
                        if (i < index.Points.Length - 1)
                            card.Margin = new Thickness(0, 0, 0, 8);
                        entriesPanel.Children.Add(card);
                    }
                }

                if (index.Unreadable > 0)
                {
                    inlineAlertText.Text = index.Unreadable == 1
                        ? "1 kopia kunde inte läsas och har dolts."
                        : $"{index.Unreadable} kopior kunde inte läsas och har dolts.";
                    inlineAlert.Visibility = Visibility.Visible;
                }
                else inlineAlert.Visibility = Visibility.Collapsed;

                Reviewed = true;
                _ = Dispatcher.InvokeAsync(UpdateNavigation, System.Windows.Threading.DispatcherPriority.Loaded);
            }
            catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex))
            {
                if (!IsLoaded) return;
                entriesPanel.Children.Clear();
                timelineLine.Visibility = Visibility.Collapsed;
                pointsCountText.Text = "Ej kontrollerade";
                unreadablePoints = true;
                RefreshStatus(readStatus());
                Error("Återställningspunkterna kunde inte kontrolleras.");
            }
        }
    }

    Border BuildHeroCard(RecoveryStatusReport status)
    {
        heroGlyph = Glyph(status.HasWarning ? ShieldWarnGlyph : ShieldOkGlyph, 20,
            status.HasWarning ? SoftKeyPopupDesign.ErrorText : OkFg, 1.65);
        heroTile = new Border
        {
            Width = 42,
            Height = 42,
            CornerRadius = new CornerRadius(9),
            Background = status.HasWarning ? SoftKeyPopupDesign.ErrorSurface : OkBg,
            Margin = new Thickness(0, 1, 12, 0),
            VerticalAlignment = VerticalAlignment.Top,
            IsHitTestVisible = false,
            Child = heroGlyph
        };

        heroTitle = new TextBlock
        {
            Text = status.Headline,
            FontSize = 14.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.PrimaryText,
            TextWrapping = TextWrapping.Wrap
        };
        heroSubtitle = new TextBlock
        {
            Text = status.Subtitle,
            FontSize = 12,
            Foreground = SoftKeyPopupDesign.SecondaryText,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 2.5, 0, 0)
        };
        heroBadgeText = new TextBlock
        {
            Text = status.BadgeText,
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = status.HasWarning ? SoftKeyPopupDesign.ErrorText : OkFg
        };
        heroBadge = new Border
        {
            Background = status.HasWarning ? SoftKeyPopupDesign.ErrorSurface : OkBg,
            BorderBrush = status.HasWarning ? SoftKeyPopupDesign.ErrorBorder : OkBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(8, 2, 8, 2),
            Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Top,
            IsHitTestVisible = false,
            Child = heroBadgeText
        };

        var titleLine = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(heroBadge, Dock.Right);
        titleLine.Children.Add(heroBadge);
        titleLine.Children.Add(heroTitle);

        var textColumn = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children = { titleLine, heroSubtitle }
        };

        var topRow = new DockPanel();
        DockPanel.SetDock(heroTile, Dock.Left);
        topRow.Children.Add(heroTile);
        topRow.Children.Add(textColumn);

        heroNoticeText = new TextBlock
        {
            FontSize = 12, TextWrapping = TextWrapping.Wrap, Foreground = SoftKeyPopupDesign.SecondaryText,
            Margin = new Thickness(0, 3, 0, 0)
        };
        textColumn.Children.Add(heroNoticeText);
        UpdateStatusRows(status);
        var stack = new StackPanel
        {
            Children =
            {
                topRow,
                StatusRow("Autoklick", autoclickChip),
                StatusRow("Inloggning", signInChip)
            }
        };


        return new Border
        {
            Background = SoftKeyPopupDesign.CardSurface,
            BorderBrush = status.HasWarning ? SoftKeyPopupDesign.ErrorBorder : SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(SoftKeyPopupDesign.CardCornerRadius),
            Padding = new Thickness(13, 11, 13, 11),
            Margin = new Thickness(0, 0, 10, 10),
            Child = stack
        };
    }

    internal void RefreshStatus(RecoveryStatusReport status)
    {
        bool warn = status.HasWarning || unreadablePoints;
        heroCard.BorderBrush = warn ? SoftKeyPopupDesign.ErrorBorder : SoftKeyPopupDesign.CardBorder;
        heroTile.Background = warn ? SoftKeyPopupDesign.ErrorSurface : OkBg;
        heroGlyph.Data = Geometry.Parse(warn ? ShieldWarnGlyph : ShieldOkGlyph);
        heroGlyph.Stroke = warn ? SoftKeyPopupDesign.ErrorText : OkFg;
        heroTitle.Text = unreadablePoints && !status.HasWarning ? "Problem med återställningspunkterna" : status.Headline;
        heroSubtitle.Text = status.Subtitle;
        heroBadgeText.Text = unreadablePoints && !status.HasWarning ? "Kontrollera" : status.BadgeText;
        heroBadge.Background = warn ? SoftKeyPopupDesign.ErrorSurface : OkBg;
        heroBadge.BorderBrush = warn ? SoftKeyPopupDesign.ErrorBorder : OkBorder;
        heroBadgeText.Foreground = warn ? SoftKeyPopupDesign.ErrorText : OkFg;

        UpdateStatusRows(status);
    }

    void UpdateStatusRows(RecoveryStatusReport status)
    {
        heroSubtitle.Visibility = status.RotationPaused && !string.IsNullOrWhiteSpace(status.Notice)
            ? Visibility.Collapsed : Visibility.Visible;
        heroNoticeText.Text = status.Notice;
        heroNoticeText.Visibility = string.IsNullOrWhiteSpace(status.Notice) ? Visibility.Collapsed : Visibility.Visible;
        UpdateChip(autoclickChip, status.AutoclickChip, status.AutoclickWarning ? ChipTone.Warn
            : status.AutoclickActive ? ChipTone.Ok : ChipTone.Neutral);
        UpdateChip(signInChip, status.SignInChip, status.SignInWarning ? ChipTone.Warn
            : status.SignInOk ? ChipTone.Ok : ChipTone.Neutral);
    }

    static Border StatusRow(string label, Border chip)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.Children.Add(new TextBlock
        {
            Text = label, FontSize = 12.5, FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap
        });
        Grid.SetColumn(chip, 1);
        grid.Children.Add(chip);
        return new Border
        {
            BorderBrush = SoftDivider, BorderThickness = new Thickness(0, 1, 0, 0),
            Margin = new Thickness(0, 7, 0, 0), Padding = new Thickness(2, 6, 2, 0), Child = grid
        };
    }


    Border BuildPointsCard()
    {
        var lockBadge = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
            Children =
            {
                Glyph(LockGlyph, 12, NeutralFg, 1.45),
                new TextBlock
                {
                    Text = "Krypterade",
                    FontSize = 11,
                    Foreground = NeutralFg,
                    Margin = new Thickness(4, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center
                }
            }
        };
        DockPanel.SetDock(lockBadge, Dock.Right);

        var headingGroup = new WrapPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        headingGroup.Children.Add(new TextBlock
        {
            Text = "Återställningspunkter",
            FontSize = 13.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.PrimaryText,
            VerticalAlignment = VerticalAlignment.Center
        });
        headingGroup.Children.Add(pointsCountBadge);

        var header = new DockPanel { Margin = new Thickness(2, 2, 2, 9) };
        header.Children.Add(lockBadge);
        header.Children.Add(headingGroup);


        var lockIcon = Glyph(LockGlyph, 13, SoftKeyPopupDesign.Accent, 1.5);
        lockIcon.Margin = new Thickness(0, 1, 8, 0);
        lockIcon.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(lockIcon, Dock.Left);

        var privacyText = new TextBlock
        {
            Text = "Sparade lösenord och kontaktuppgifter ingår inte  ·  Inget ändras förrän du bekräftar.",
            FontSize = 11,
            Foreground = NeutralFg,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        };
        var footerStrip = new Border
        {
            Background = InsetSurface,
            BorderBrush = SoftDivider,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 7, 12, 7),
            Child = new DockPanel { Children = { lockIcon, privacyText } }
        };

        // The connecting line sits beneath the opaque cards and is visible only in the gaps.
        var timeline = new Grid { Children = { timelineLine, entriesPanel } };
        return new Border
        {
            Margin = new Thickness(0, 0, 10, 4),
            Child = new StackPanel { Children = { header, inlineAlert, timeline, footerStrip } }
        };
    }


    void ShowLoadingState()
    {
        entriesPanel.Children.Clear();
        var iconTile = new Border
        {
            Width = 38,
            Height = 38,
            CornerRadius = new CornerRadius(9),
            Background = SoftKeyPopupDesign.ActionSurface,
            Margin = new Thickness(0, 0, 12, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = Glyph(IconGeometry, 18, SoftKeyPopupDesign.Accent, 1.6)
        };
        DockPanel.SetDock(iconTile, Dock.Left);

        var bar = new ProgressBar
        {
            Height = 5,
            IsIndeterminate = true,
            Foreground = SoftKeyPopupDesign.Accent,
            Background = SoftKeyKeyDesign.TraySurface,
            Template = SoftKeyPopupDesign.ProgressTemplate,
            BorderThickness = new Thickness(0)
        };
        var stack = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock
                {
                    Text = "Läser lokala återställningspunkter…",
                    FontSize = 13,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = SoftKeyPopupDesign.PrimaryText,
                    TextWrapping = TextWrapping.Wrap
                },
                new TextBlock
                {
                    Text = "Verifierar kryptering och kontrollsummor för ditt Windows-konto.",
                    FontSize = 11.5,
                    Foreground = SoftKeyPopupDesign.SecondaryText,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 2, 0, 8)
                },
                bar
            }
        };

        entriesPanel.Children.Add(new Border
        {
            Background = LoadingSurface,
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(12, 11, 13, 11),
            Child = new DockPanel { Children = { iconTile, stack } }
        });
    }

    static Border BuildEmptyState()
    {
        var iconTile = new Border
        {
            Width = 38,
            Height = 38,
            CornerRadius = new CornerRadius(9),
            Background = NeutralBg,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 8),
            Child = Glyph(IconGeometry, 18, NeutralFg, 1.55)
        };
        var title = new TextBlock
        {
            Text = "Inga återställningspunkter ännu",
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.PrimaryText,
            TextAlignment = TextAlignment.Center
        };
        var detail = new TextBlock
        {
            Text = "Den första krypterade punkten sparas automatiskt när profilen är aktiv. Inget ändras i systemet förrän du bekräftar.",
            FontSize = 12,
            Foreground = SoftKeyPopupDesign.SecondaryText,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 340,
            Margin = new Thickness(0, 3, 0, 0)
        };
        return new Border
        {
            Padding = new Thickness(12, 16, 12, 16),
            Child = new StackPanel { Children = { iconTile, title, detail } }
        };
    }

    static Button BuildPointCard(DateTime localTime, string label, int index, Action onClick)
    {
        bool newest = index == 0;

        var tile = new Border
        {
            Width = 34,
            Height = 34,
            CornerRadius = new CornerRadius(8),
            Background = newest ? SoftKeyPopupDesign.ActionSurface : OlderTileBg,
            Margin = new Thickness(0, 0, 11, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = Glyph(IconGeometry, 16, newest ? SoftKeyPopupDesign.Accent : NeutralFg, 1.6)
        };
        DockPanel.SetDock(tile, Dock.Left);

        var reviewCue = new TextBlock
        {
            Text = "Granska",
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.Accent,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 3, 0),
            Opacity = 0.0
        };
        var chevron = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse(ChevronGlyph),
            Width = 10,
            Height = 11,
            Stretch = Stretch.Uniform,
            Stroke = NeutralFg,
            StrokeThickness = 1.6,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            VerticalAlignment = VerticalAlignment.Center
        };
        var trailing = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { reviewCue, chevron }
        };
        DockPanel.SetDock(trailing, Dock.Right);

        var primaryRow = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center
        };
        var relLabel = new TextBlock
        {
            Text = label,
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.PrimaryText,
            VerticalAlignment = VerticalAlignment.Center
        };
        Typography.SetNumeralAlignment(relLabel, FontNumeralAlignment.Tabular);
        primaryRow.Children.Add(relLabel);

        if (newest)
        {
            primaryRow.Children.Add(new Border
            {
                Background = SoftKeyPopupDesign.ActionSurface,
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(6, 1, 6, 1),
                Margin = new Thickness(7, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = "Senaste",
                    FontSize = 10.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = SoftKeyPopupDesign.ActionText
                }
            });
        }

        var detailLabel = new TextBlock
        {
            Text = "Inställningar och ordlista",
            FontSize = 11.5,
            Foreground = SoftKeyPopupDesign.SecondaryText,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 1.5, 0, 0)
        };
        Typography.SetNumeralAlignment(detailLabel, FontNumeralAlignment.Tabular);

        var labels = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children = { primaryRow, detailLabel }
        };

        var row = new DockPanel { IsHitTestVisible = false };
        row.Children.Add(tile);
        row.Children.Add(trailing);
        row.Children.Add(labels);

        var button = new Button
        {
            Style = PointCardStyle,
            Content = row,
            Focusable = false
        };
        AutomationProperties.SetName(button, $"{index + 1}. {localTime:yyyy-MM-dd HH:mm:ss}, Granska");
        button.ToolTip = $"{localTime:yyyy-MM-dd HH:mm:ss}";

        void UpdateCue(bool active)
        {
            double target = active ? 1.0 : 0.0;
            var duration = SoftKeyHoverTransition.Duration;
            if (!button.IsLoaded || duration == TimeSpan.Zero)
            {
                reviewCue.BeginAnimation(UIElement.OpacityProperty, null);
                reviewCue.Opacity = target;
            }
            else
            {
                reviewCue.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation
                {
                    To = target,
                    Duration = duration,
                    EasingFunction = SoftKeyHoverTransition.Easing()
                });
            }
            chevron.Stroke = active ? SoftKeyPopupDesign.Accent : NeutralFg;
        }

        button.MouseEnter += (_, _) => { if (button.IsEnabled) UpdateCue(true); };
        button.MouseLeave += (_, _) => UpdateCue(button.IsKeyboardFocused && button.IsEnabled);
        button.GotKeyboardFocus += (_, _) => { if (button.IsEnabled) UpdateCue(true); };
        button.LostKeyboardFocus += (_, _) => UpdateCue(button.IsMouseOver && button.IsEnabled);
        button.Click += (_, _) => onClick();
        return button;
    }

    static Border BuildFallbackCard(out Button tryButton, out Button settingsButton)
    {
        var chevron = Glyph(ChevronGlyph, 11, NeutralFg, 1.6);
        chevron.RenderTransformOrigin = new Point(0.5, 0.5);
        DockPanel.SetDock(chevron, Dock.Right);
        var icon = new Border
        {
            Width = 34, Height = 34, CornerRadius = new CornerRadius(8),
            Margin = new Thickness(0, 0, 11, 0), Background = SoftKeyPopupDesign.ActionSurface,
            Child = Glyph("M 3,14 V 4 H 17 V 14 Z M 1,17 H 19", 17, SoftKeyPopupDesign.Accent, 1.6)
        };
        DockPanel.SetDock(icon, Dock.Left);
        const string label = "Reservalternativ för Windows";
        var header = new Button
        {
            Style = PointCardStyle, Focusable = false,
            Content = new DockPanel
            {
                IsHitTestVisible = false,
                Children =
                {
                    icon, chevron,
                    new TextBlock
                    {
                        Text = label, FontSize = 13, FontWeight = FontWeights.SemiBold,
                        Foreground = SoftKeyPopupDesign.PrimaryText, TextWrapping = TextWrapping.Wrap,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                }
            }
        };
        AutomationProperties.SetName(header, label);
        AutomationProperties.SetItemStatus(header, "Hopfälld");


        var description = new TextBlock
        {
            Text = "Välj Hjälpmedel → Skärmtangentbordet på inloggningsskärmen (gärna med Hovra över tangenter). I Hjälpmedelscenter kan det även aktiveras före inloggning.",
            FontSize = 12,
            Foreground = SoftKeyPopupDesign.SecondaryText,
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 17,
            Margin = new Thickness(0, 5, 0, 10)
        };

        tryButton = IconActionButton("Prova skärmtangentbordet", KeyboardGlyph);
        tryButton.Margin = new Thickness(0, 0, 4, 0);
        settingsButton = IconActionButton("Öppna Hjälpmedelscenter", EaseGlyph);
        settingsButton.Margin = new Thickness(4, 0, 0, 0);

        var buttons = new UniformGrid { Columns = 2, Children = { tryButton, settingsButton } };
        buttons.SizeChanged += (_, e) =>
        {
            if (e.WidthChanged) buttons.Columns = e.NewSize.Width < 360 ? 1 : 2;
        };
        var details = new StackPanel
        {
            Margin = new Thickness(10, 3, 10, 6), Visibility = Visibility.Collapsed,
            Children = { description, buttons }
        };
        var fallback = new Border
        {
            Margin = new Thickness(0, 0, 10, 0),
            Child = new StackPanel { Children = { header, details } }
        };
        header.Click += (_, _) =>
        {
            bool expand = details.Visibility != Visibility.Visible;
            details.Visibility = expand ? Visibility.Visible : Visibility.Collapsed;
            chevron.RenderTransform = expand ? new RotateTransform(90) : Transform.Identity;
            AutomationProperties.SetItemStatus(header, expand ? "Utfälld" : "Hopfälld");
            if (expand) fallback.BringIntoView();
        };
        return fallback;
    }


    static Button IconActionButton(string label, string iconGeometry)
    {
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));

        var row = new FrameworkElementFactory(typeof(StackPanel));
        row.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
        row.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        row.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);

        var icon = new FrameworkElementFactory(typeof(System.Windows.Shapes.Path));
        icon.SetValue(System.Windows.Shapes.Path.DataProperty, Geometry.Parse(iconGeometry));
        icon.SetValue(Shape.StrokeProperty, SoftKeyPopupDesign.Accent);
        icon.SetValue(Shape.StrokeThicknessProperty, 1.5);
        icon.SetValue(Shape.StretchProperty, Stretch.Uniform);
        icon.SetValue(Shape.StrokeStartLineCapProperty, PenLineCap.Round);
        icon.SetValue(Shape.StrokeEndLineCapProperty, PenLineCap.Round);
        icon.SetValue(Shape.StrokeLineJoinProperty, PenLineJoin.Round);
        icon.SetValue(FrameworkElement.WidthProperty, 14.0);
        icon.SetValue(FrameworkElement.HeightProperty, 14.0);
        icon.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 6, 0));
        icon.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        icon.SetValue(UIElement.IsHitTestVisibleProperty, false);

        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);

        row.AppendChild(icon);
        row.AppendChild(presenter);
        border.AppendChild(row);

        var button = new Button
        {
            Content = label,
            Height = 36,
            FontSize = 12,
            FontWeight = FontWeights.Medium,
            Background = SoftKeyPopupDesign.CardSurface,
            Foreground = SoftKeyPopupDesign.PrimaryText,
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(8, 3, 8, 3),
            Focusable = false,
            Cursor = System.Windows.Input.Cursors.Hand,
            Template = new ControlTemplate(typeof(Button)) { VisualTree = border }
        };
        void ChangeHover(bool hovered)
        {
            SoftKeyHoverTransition.Apply(button, Control.BackgroundProperty,
                hovered ? SoftKeyPopupDesign.CardHoverSurface : SoftKeyPopupDesign.CardSurface);
            SoftKeyHoverTransition.Apply(button, Control.BorderBrushProperty,
                hovered ? SoftKeyPopupDesign.CardHoverBorder : SoftKeyPopupDesign.CardBorder);
        }
        button.MouseEnter += (_, _) => ChangeHover(true);
        button.PreviewMouseLeftButtonDown += (_, _) => button.Background = SoftKeyPopupDesign.ActionPressed;
        button.PreviewMouseLeftButtonUp += (_, _) => ChangeHover(button.IsMouseOver);
        button.MouseLeave += (_, _) => ChangeHover(false);
        return button;
    }

    static Style CreatePointCardStyle()
    {
        var style = new Style(typeof(Button));
        style.Setters.Add(new Setter(Control.BackgroundProperty, SoftKeyPopupDesign.CardSurface));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, CardIdleBorder));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(11, 8, 11, 8)));
        style.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 52.0));
        style.Setters.Add(new Setter(FrameworkElement.CursorProperty, System.Windows.Input.Cursors.Hand));
        style.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, null));

        const string hoverLayerName = "HoverLayer";
        var template = new ControlTemplate(typeof(Button));
        var layers = new FrameworkElementFactory(typeof(Grid));
        var card = new FrameworkElementFactory(typeof(Border));
        card.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
        card.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        card.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        card.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        layers.AppendChild(card);

        var hoverLayer = new FrameworkElementFactory(typeof(Border), hoverLayerName);
        hoverLayer.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
        hoverLayer.SetValue(Border.BackgroundProperty, SoftKeyPopupDesign.CardHoverSurface);
        hoverLayer.SetValue(Border.BorderBrushProperty, SoftKeyPopupDesign.CardHoverBorder);
        hoverLayer.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        hoverLayer.SetValue(UIElement.IsHitTestVisibleProperty, false);
        hoverLayer.SetValue(UIElement.OpacityProperty, 0.0);
        hoverLayer.SetValue(UIElement.EffectProperty, new DropShadowEffect
        {
            Color = ((SolidColorBrush)SoftKeyPopupDesign.ActionText).Color,
            Opacity = 0.20,
            BlurRadius = 8,
            ShadowDepth = 2,
            Direction = 270
        });
        var accentBar = new FrameworkElementFactory(typeof(Border));
        accentBar.SetValue(FrameworkElement.WidthProperty, 3.5);
        accentBar.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
        accentBar.SetValue(Border.BackgroundProperty, SoftKeyPopupDesign.Accent);
        accentBar.SetValue(Border.CornerRadiusProperty, new CornerRadius(8, 0, 0, 8));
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
            Property = Button.IsPressedProperty,
            Value = true,
            Setters = { new Setter(Border.BackgroundProperty, SoftKeyPopupDesign.ActionHover, hoverLayerName) }
        });
        style.Setters.Add(new Setter(Control.TemplateProperty, template));

        style.Triggers.Add(new Trigger
        {
            Property = UIElement.IsKeyboardFocusedProperty,
            Value = true,
            Setters = { new Setter(Control.BorderBrushProperty, SoftKeyPopupDesign.Accent) }
        });
        style.Triggers.Add(new Trigger
        {
            Property = Button.IsPressedProperty,
            Value = true,
            Setters = { new Setter(Control.BackgroundProperty, SoftKeyPopupDesign.ActionHover) }
        });
        style.Triggers.Add(new Trigger
        {
            Property = UIElement.IsEnabledProperty,
            Value = false,
            Setters = { new Setter(UIElement.OpacityProperty, 0.56) }
        });
        return style;

        BeginStoryboard FadeHoverLayer(double opacity)
        {
            var fade = new DoubleAnimation
            {
                To = opacity,
                Duration = SoftKeyHoverTransition.Duration,
                EasingFunction = SoftKeyHoverTransition.Easing()
            };
            Storyboard.SetTargetName(fade, hoverLayerName);
            Storyboard.SetTargetProperty(fade, new PropertyPath(UIElement.OpacityProperty));
            return new BeginStoryboard { Storyboard = new Storyboard { Children = { fade } } };
        }
    }

    enum ChipTone { Ok, Neutral, Warn }

    static Border StatusChip() => new()
    {
        BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8),
        Padding = new Thickness(8, 2, 8, 2), HorizontalAlignment = HorizontalAlignment.Left,
        Child = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap }
    };

    static void UpdateChip(Border chip, string text, ChipTone tone)
    {
        var textBlock = (TextBlock)chip.Child;
        textBlock.Text = text;

        (chip.Background, chip.BorderBrush, textBlock.Foreground) = tone switch
        {
            ChipTone.Ok => (OkBg, OkBorder, OkFg),
            ChipTone.Warn => (SoftKeyPopupDesign.ErrorSurface, SoftKeyPopupDesign.ErrorBorder, SoftKeyPopupDesign.ErrorText),
            _ => (NeutralBg, NeutralBorder, NeutralFg)
        };
    }

    static string FormatRelativeTime(DateTime localTime)
    {
        var today = DateTime.Now.Date;
        string day = localTime.Date == today ? "Idag" : localTime.Date == today.AddDays(-1) ? "Igår" :
            localTime.ToString(localTime.Year == today.Year ? "d MMM" : "yyyy-MM-dd", SwedishCulture);
        return $"{day} · {localTime:HH:mm:ss}";
    }

    static System.Windows.Shapes.Path Glyph(string outline, double size, Brush stroke, double thickness)
        => Glyph(Geometry.Parse(outline), size, stroke, thickness);

    static System.Windows.Shapes.Path Glyph(Geometry geometry, double size, Brush stroke, double thickness) => new()
    {
        Data = geometry,
        Width = size,
        Height = size,
        Stretch = Stretch.Uniform,
        Stroke = stroke,
        StrokeThickness = thickness,
        StrokeStartLineCap = PenLineCap.Round,
        StrokeEndLineCap = PenLineCap.Round,
        StrokeLineJoin = PenLineJoin.Round,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
        IsHitTestVisible = false
    };

    static Brush FrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    internal static bool OpenEaseOfAccess()
    {
        if (!StartupLauncher.IsUnlockedDesktop()) return false;
        using var panel = Process.Start(new ProcessStartInfo(System.IO.Path.Combine(Environment.SystemDirectory, "control.exe"))
            { UseShellExecute = true, Arguments = "/name Microsoft.EaseOfAccessCenter" });
        return true;
    }
}
