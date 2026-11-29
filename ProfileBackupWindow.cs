using System;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

sealed class ProfileBackupWindow : Window
{
    const string OverviewTrayGlyph = "M 3.5,8.5 L 5.5,4 H 14.5 L 16.5,8.5 M 3,8.5 H 17 V 15.5 Q 17,17 15.5,17 H 4.5 Q 3,17 3,15.5 Z M 3.2,11.5 H 7.2 L 8.3,13.2 H 11.7 L 12.8,11.5 H 16.8";
    const string SaveGlyph = "M 10,3.5 V 12.2 M 10,12.2 L 6.8,9 M 10,12.2 L 13.2,9 M 4,13.5 V 15.3 Q 4,16.5 5.2,16.5 H 14.8 Q 16,16.5 16,15.3 V 13.5";
    const string FolderGlyph = "M 3,6.5 Q 3,5 4.5,5 H 8.2 L 9.8,6.8 H 15.5 Q 17,6.8 17,8.3 V 14.5 Q 17,16 15.5,16 H 4.5 Q 3,16 3,14.5 Z";
    const string FileCheckGlyph = "M 4,2 H 10.5 L 13.5,5 V 14 Q 13.5,15 12.5,15 H 4 Q 3,15 3,14 V 3 Q 3,2 4,2 Z M 10.2,2.2 V 5.2 H 13.2 M 6,10.2 L 7.8,11.9 L 11.2,8.5";
    const string ShieldGlyph = "M 8,1.5 L 13.5,3.7 V 8.1 C 13.5,11.4 11.1,13.7 8,14.7 C 4.9,13.7 2.5,11.4 2.5,8.1 V 3.7 Z";

    static readonly Brush InactiveTileBrush = FrozenBrush(0xE2, 0xDF, 0xD7);
    static readonly Brush InactiveGlyphBrush = FrozenBrush(0x5C, 0x58, 0x50);
    static readonly Brush PreviewSurfaceBrush = FrozenBrush(0xF5, 0xF3, 0xEE);

    readonly Func<int> currentWordCount;
    readonly Func<Window, string> chooseExportPath;
    readonly Func<Window, string> chooseImportPath;
    readonly Action<string> exportProfile;
    readonly Func<ProfileBackup, (bool Saved, int Added)> mergeWords;
    readonly Func<ProfileBackup, bool> stageSettings;

    readonly TextBlock savedWordsText = new()
    {
        FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.PrimaryText
    };
    readonly Border openIconTile;
    readonly System.Windows.Shapes.Path openIconPath;
    readonly StackPanel previewSection;
    readonly TextBlock selectedFileText = new()
    {
        FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.PrimaryText,
        VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0),
        TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 210
    };
    readonly TextBlock selectedWordsText = new()
    {
        FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.PrimaryText
    };
    readonly Border errorCard;
    readonly TextBlock errorText = new()
    {
        FontSize = 12, Foreground = SoftKeyPopupDesign.ErrorText, TextWrapping = TextWrapping.Wrap
    };
    readonly TextBlock status = new()
    {
        Text = "Redo att spara eller läsa in", FontSize = 11.5, Foreground = SoftKeyPopupDesign.SecondaryText,
        TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0)
    };
    readonly Button exportButton;
    readonly Button browseButton;
    readonly Button importWordsButton;
    readonly Button importSettingsButton;
    readonly Button closeButton = SoftKeyButtonDesign.Action("Stäng");

    ProfileBackup selected;

    public ProfileBackupWindow(
        Func<int> currentWordCount,
        Func<Window, string> chooseExportPath,
        Func<Window, string> chooseImportPath,
        Action<string> exportProfile,
        Func<ProfileBackup, (bool Saved, int Added)> mergeWords,
        Func<ProfileBackup, bool> stageSettings)
    {
        this.currentWordCount = currentWordCount;
        this.chooseExportPath = chooseExportPath;
        this.chooseImportPath = chooseImportPath;
        this.exportProfile = exportProfile;
        this.mergeWords = mergeWords;
        this.stageSettings = stageSettings;

        Title = "Säkerhetskopia";
        ShowInTaskbar = false;
        ShowActivated = false;
        SourceInitialized += (_, _) => Native.NoActivate(new WindowInteropHelper(this).Handle);
        AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
        AutomationProperties.SetLiveSetting(errorText, AutomationLiveSetting.Polite);

        var savedWordsBadge = CreatePill(savedWordsText);
        var overviewCard = BuildOverviewCard(savedWordsBadge);

        exportButton = SoftKeyButtonDesign.Action("Spara kopia…", primary: true);
        exportButton.Width = 108;
        exportButton.Height = 32;
        exportButton.FontWeight = FontWeights.SemiBold;
        exportButton.Margin = new Thickness(12, 0, 0, 0);
        exportButton.VerticalAlignment = VerticalAlignment.Center;
        exportButton.Focusable = false;
        AutomationProperties.SetName(exportButton, "Spara säkerhetskopia");

        var saveCard = BuildActionCard(
            CreateTile(38, 8, SoftKeyPopupDesign.ActionSurface, CreateGlyph(SaveGlyph, 20, SoftKeyPopupDesign.Accent, 1.6)),
            "Spara säkerhetskopia",
            "Skapar en fil med din ordlista och dina skrivbordsinställningar.",
            exportButton,
            new Thickness(0, 0, 0, 14));

        openIconPath = CreateGlyph(FolderGlyph, 20, InactiveGlyphBrush, 1.6);
        openIconTile = CreateTile(38, 8, InactiveTileBrush, openIconPath);

        browseButton = SoftKeyButtonDesign.Action("Välj fil…");
        browseButton.Width = 108;
        browseButton.Height = 32;
        browseButton.Margin = new Thickness(12, 0, 0, 0);
        browseButton.VerticalAlignment = VerticalAlignment.Center;
        browseButton.Focusable = false;
        AutomationProperties.SetName(browseButton, "Öppna säkerhetskopia");

        importWordsButton = CreateFullWidthRestoreButton("Lägg till ord från filen", accentedOutline: true);
        importWordsButton.Margin = new Thickness(0, 0, 0, 7);
        importSettingsButton = CreateFullWidthRestoreButton("Läs in inställningar vid nästa start", accentedOutline: false);
        importSettingsButton.Margin = new Thickness(0);

        previewSection = BuildPreviewSection();
        var restoreCard = BuildRestoreCard(openIconTile, browseButton, previewSection);

        errorCard = new Border
        {
            Background = SoftKeyPopupDesign.ErrorSurface,
            BorderBrush = SoftKeyPopupDesign.ErrorBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 8.5, 12, 8.5),
            Margin = new Thickness(0, 11, 0, 0),
            Visibility = Visibility.Collapsed,
            Child = errorText
        };

        var privacyStrip = BuildPrivacyStrip();
        var contentStack = new StackPanel
        {
            Children =
            {
                overviewCard,
                SoftKeySettingsDesign.Heading("Spara till fil"),
                saveCard,
                SoftKeySettingsDesign.Heading("Återställ från fil"),
                restoreCard,
                errorCard,
                privacyStrip
            }
        };

        closeButton.IsCancel = true;
        closeButton.Focusable = false;
        closeButton.Margin = new Thickness(0);
        closeButton.Click += (_, _) => Close();
        DockPanel.SetDock(closeButton, Dock.Right);
        var footer = new DockPanel { Children = { closeButton, status } };

        var scroll = new ScrollViewer { Content = contentStack, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var panel = SoftKeyPopupDesign.Sections(SoftKeySettingsDesign.Width, scroll, footer);
        Content = SoftKeyPopupDesign.Frame(Title, panel, Close, DragMove);
        SoftKeySettingsDesign.FitDialog(this, panel, scroll, 132, closeButton);
        SoftKeyPopupDesign.KeepResizeInWorkArea(this);

        exportButton.Click += (_, _) =>
        {
            string path = this.chooseExportPath?.Invoke(this);
            if (!string.IsNullOrEmpty(path)) ExportToPath(path);
        };
        browseButton.Click += (_, _) =>
        {
            string path = this.chooseImportPath?.Invoke(this);
            if (!string.IsNullOrEmpty(path)) LoadFromPath(path);
        };
        importWordsButton.Click += (_, _) => ImportSelectedWords();
        importSettingsButton.Click += (_, _) => StageSelectedSettings();

        RefreshSavedWordsBadge();
    }

    internal void ExportToPath(string path)
    {
        try
        {
            exportProfile(path);
            ShowSuccess("Säkerhetskopian har sparats.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowFailure("Säkerhetskopian kunde inte sparas.");
        }
    }

    internal void LoadFromPath(string path)
    {
        selected = null;
        previewSection.Visibility = Visibility.Collapsed;
        SetOpenIconActive(false);
        try
        {
            selected = ProfileBackup.Read(path);
            selectedFileText.Text = Path.GetFileName(path);
            selectedFileText.ToolTip = path;
            selectedWordsText.Text = $"{selected.Words.Count:N0} ord";
            SetOpenIconActive(true);
            previewSection.Visibility = Visibility.Visible;
            ClearError();
            status.Foreground = SoftKeyPopupDesign.SecondaryText;
            status.FontWeight = FontWeights.Normal;
            status.Text = "Välj vad som ska läsas in från filen.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            ShowFailure("Filen kunde inte läsas som en SoftKey-säkerhetskopia.");
        }
    }

    internal void ImportSelectedWords()
    {
        if (selected == null) return;
        var (saved, added) = mergeWords(selected);
        if (saved)
        {
            RefreshSavedWordsBadge();
            ShowSuccess($"{added:N0} ord lades till. Ord som redan fanns behölls.");
        }
        else
        {
            ShowFailure("Ordlistan kunde inte sparas.");
        }
    }

    internal void StageSelectedSettings()
    {
        if (selected == null) return;
        if (stageSettings(selected))
            ShowSuccess("Inställningarna läses in nästa gång du öppnar SoftKey.");
        else
            ShowFailure("Inställningarna kunde inte sparas för nästa start.");
    }

    void RefreshSavedWordsBadge()
    {
        int count = Math.Max(0, currentWordCount?.Invoke() ?? 0);
        savedWordsText.Text = count == 1 ? "1 sparat ord" : $"{count:N0} sparade ord";
    }

    void SetOpenIconActive(bool active)
    {
        openIconTile.Background = active ? SoftKeyPopupDesign.ActionSurface : InactiveTileBrush;
        openIconPath.Stroke = active ? SoftKeyPopupDesign.Accent : InactiveGlyphBrush;
    }

    void ClearError()
    {
        errorText.Text = "";
        errorCard.Visibility = Visibility.Collapsed;
    }

    void ShowSuccess(string message)
    {
        ClearError();
        status.Foreground = SoftKeyPopupDesign.ActionText;
        status.FontWeight = FontWeights.Medium;
        status.Text = message;
    }

    void ShowFailure(string message)
    {
        errorText.Text = message;
        errorCard.Visibility = Visibility.Visible;
        status.Foreground = SoftKeyPopupDesign.ErrorText;
        status.FontWeight = FontWeights.Medium;
        status.Text = message;
    }

    StackPanel BuildPreviewSection()
    {
        var fileIcon = CreateGlyph(FileCheckGlyph, 15, SoftKeyPopupDesign.Accent, 1.45);
        fileIcon.Margin = new Thickness(0, 0, 6, 0);

        var wordsPill = CreatePill(selectedWordsText, new Thickness(0, 1, 6, 1));
        var settingsPill = CreatePill(new TextBlock
        {
            Text = "Skrivbordsinställningar", FontSize = 11, FontWeight = FontWeights.Medium,
            Foreground = SoftKeyPopupDesign.SecondaryText
        }, new Thickness(0, 1, 0, 1));

        var fileHeader = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 10),
            Children = { fileIcon, selectedFileText, wordsPill, settingsPill }
        };

        var subPanel = new Border
        {
            Background = PreviewSurfaceBrush,
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 10, 12, 11),
            Child = new StackPanel
            {
                Children = { fileHeader, importWordsButton, importSettingsButton }
            }
        };

        return new StackPanel
        {
            Visibility = Visibility.Collapsed,
            Children =
            {
                SoftKeyPopupDesign.Separator(new Thickness(0, 12, 0, 11)),
                subPanel
            }
        };
    }

    static Border BuildOverviewCard(Border countBadge)
    {
        var iconTile = CreateTile(42, 9, SoftKeyPopupDesign.ActionSurface,
            CreateGlyph(OverviewTrayGlyph, 20, SoftKeyPopupDesign.Accent, 1.6));
        iconTile.Margin = new Thickness(0, 0, 13, 0);
        DockPanel.SetDock(iconTile, Dock.Left);

        var titleRow = new WrapPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        titleRow.Children.Add(new TextBlock
        {
            Text = "Flytta eller spara din profil",
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.PrimaryText,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        });
        titleRow.Children.Add(countBadge);

        var text = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                titleRow,
                new TextBlock
                {
                    Text = "Spara din ordlista och dina skrivbordsinställningar till en fil, eller läs in en kopia på en ny dator.",
                    FontSize = 12,
                    Foreground = SoftKeyPopupDesign.SecondaryText,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 3, 0, 0)
                }
            }
        };
        return new Border
        {
            Background = SoftKeyPopupDesign.CardSurface,
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(SoftKeyPopupDesign.CardCornerRadius),
            Padding = new Thickness(13, 12, 14, 12),
            Margin = new Thickness(0, 0, 0, 14),
            Child = new DockPanel { Children = { iconTile, text } }
        };
    }

    static Border BuildActionCard(Border iconTile, string heading, string detail, Button action, Thickness margin)
    {
        iconTile.Margin = new Thickness(0, 0, 13, 0);
        DockPanel.SetDock(iconTile, Dock.Left);
        DockPanel.SetDock(action, Dock.Right);

        var text = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock { Text = heading, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.PrimaryText, TextWrapping = TextWrapping.Wrap },
                new TextBlock { Text = detail, FontSize = 12, Foreground = SoftKeyPopupDesign.SecondaryText, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2.5, 0, 0) }
            }
        };
        return new Border
        {
            Background = SoftKeyPopupDesign.CardSurface,
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(SoftKeyPopupDesign.CardCornerRadius),
            Padding = new Thickness(13, 11, 14, 11),
            Margin = margin,
            Child = new DockPanel { Children = { iconTile, action, text } }
        };
    }

    static Border BuildRestoreCard(Border iconTile, Button action, UIElement preview)
    {
        iconTile.Margin = new Thickness(0, 0, 13, 0);
        DockPanel.SetDock(iconTile, Dock.Left);
        DockPanel.SetDock(action, Dock.Right);

        var text = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock { Text = "Öppna säkerhetskopia", FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.PrimaryText, TextWrapping = TextWrapping.Wrap },
                new TextBlock { Text = "Granska en sparad fil innan du väljer vad som ska läsas in.", FontSize = 12, Foreground = SoftKeyPopupDesign.SecondaryText, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2.5, 0, 0) }
            }
        };
        var topRow = new DockPanel { Children = { iconTile, action, text } };
        return new Border
        {
            Background = SoftKeyPopupDesign.CardSurface,
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(SoftKeyPopupDesign.CardCornerRadius),
            Padding = new Thickness(13, 11, 14, 12),
            Child = new StackPanel { Children = { topRow, preview } }
        };
    }

    static Border BuildPrivacyStrip()
    {
        var shield = CreateGlyph(ShieldGlyph, 16, SoftKeyPopupDesign.Accent, 1.45);
        shield.Margin = new Thickness(0, 0, 9, 0);
        DockPanel.SetDock(shield, Dock.Left);

        var note = new TextBlock
        {
            Text = "Sparade lösenord, e-postadresser och telefonnummer är skyddade lokalt och ingår inte i filen.",
            FontSize = 11.5,
            Foreground = SoftKeyPopupDesign.SecondaryText,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        };
        return new Border
        {
            Background = SoftKeyKeyDesign.ModifierFace,
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 8.5, 12, 8.5),
            Margin = new Thickness(0, 11, 0, 0),
            Child = new DockPanel { Children = { shield, note } }
        };
    }

    static Button CreateFullWidthRestoreButton(string text, bool accentedOutline)
    {
        var button = SoftKeyButtonDesign.Action(text);
        button.Width = double.NaN;
        button.HorizontalAlignment = HorizontalAlignment.Stretch;
        button.Height = 34;
        button.Padding = new Thickness(12, 4, 12, 4);
        button.Focusable = false;
        if (accentedOutline)
        {
            button.FontWeight = FontWeights.Medium;
            button.Foreground = SoftKeyPopupDesign.ActionText;
            button.BorderBrush = SoftKeyPopupDesign.ActionBorder;
            button.MouseLeave += (_, _) =>
                SoftKeyHoverTransition.Apply(button, Control.BorderBrushProperty, SoftKeyPopupDesign.ActionBorder);
        }
        return button;
    }

    static Border CreatePill(UIElement child, Thickness? margin = null) => new()
    {
        Background = SoftKeyPopupDesign.DialogFooter,
        BorderBrush = SoftKeyPopupDesign.CardBorder,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(10),
        Padding = new Thickness(8, 1.5, 8, 2),
        Margin = margin ?? new Thickness(0),
        VerticalAlignment = VerticalAlignment.Center,
        Child = child
    };

    static Border CreateTile(double size, double radius, Brush background, UIElement icon) => new()
    {
        Width = size,
        Height = size,
        CornerRadius = new CornerRadius(radius),
        Background = background,
        VerticalAlignment = VerticalAlignment.Center,
        IsHitTestVisible = false,
        Child = icon
    };

    static System.Windows.Shapes.Path CreateGlyph(string outline, double size, Brush stroke, double thickness) => new()
    {
        Data = Geometry.Parse(outline),
        Stroke = stroke,
        StrokeThickness = thickness,
        Width = size,
        Height = size,
        Stretch = Stretch.Uniform,
        StrokeLineJoin = PenLineJoin.Round,
        StrokeStartLineCap = PenLineCap.Round,
        StrokeEndLineCap = PenLineCap.Round,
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
}
