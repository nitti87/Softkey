using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;

sealed record ProfileLiveSummary(
    string AutoclickDetail,
    string KeyboardDetail,
    string StartupDetail,
    int WordCount,
    int SavedTextCount);

sealed class ProfileBackupWindow : Window
{
    // Identiska ikoner för de fem delarna i både "Spara kopia" och "Återställ kopia".
    const string AutoclickGlyph = "M 10,2.5 V 5.5 M 10,14.5 V 17.5 M 2.5,10 H 5.5 M 14.5,10 H 17.5 M 14.5,10 A 4.5,4.5 0 1 1 5.5,10 A 4.5,4.5 0 1 1 14.5,10 M 10,8.6 A 1.4,1.4 0 1 1 9.99,8.6";
    const string KeyboardGlyph = "M 3.2,5.5 H 16.8 Q 18,5.5 18,6.7 V 13.3 Q 18,14.5 16.8,14.5 H 3.2 Q 2,14.5 2,13.3 V 6.7 Q 2,5.5 3.2,5.5 Z M 4.6,8.2 H 6 M 7.6,8.2 H 9 M 10.6,8.2 H 12 M 13.6,8.2 H 15.4 M 4.6,10.4 H 6.2 M 7.8,10.4 H 9.4 M 11,10.4 H 12.6 M 14.2,10.4 H 15.4 M 6.2,12.5 H 13.8";
    const string StartupEdgeGlyph = "M 10.5,5 H 4.5 Q 3,5 3,6.5 V 13.5 Q 3,15 4.5,15 H 15.5 Q 17,15 17,13.5 V 10.5 M 1.8,17.2 H 18.2 M 17.1,5.5 A 2.3,2.3 0 1 1 12.5,5.5 A 2.3,2.3 0 1 1 17.1,5.5 M 14.8,2.1 V 3.2 M 14.8,7.8 V 8.9 M 11.4,5.5 H 12.5 M 17.1,5.5 H 18.2";
    const string WordListGlyph = "M 10,5.2 Q 7.2,3.8 3,4.5 V 15.5 Q 7.2,14.8 10,16.2 Q 12.8,14.8 17,15.5 V 4.5 Q 12.8,3.8 10,5.2 Z M 10,5.2 V 16.2 M 5.2,7.8 H 8.2 M 5.2,10.4 H 8.2 M 11.8,7.8 H 14.8 M 11.8,10.4 H 14.8";
    const string SecretsGlyph = SoftKeySettingsDesign.LockGlyph;
    const string FileCheckGlyph = "M 5.5,2.5 H 12.2 L 15.8,6.1 V 16 Q 15.8,17.5 14.3,17.5 H 5.5 Q 4,17.5 4,16 V 4 Q 4,2.5 5.5,2.5 Z M 12,2.7 V 6.3 H 15.6 M 7.2,11.6 L 9.2,13.6 L 13,9.6";
    const string FolderGlyph = "M 3,6.5 Q 3,5 4.5,5 H 8.2 L 9.8,6.8 H 15.5 Q 17,6.8 17,8.3 V 14.5 Q 17,16 15.5,16 H 4.5 Q 3,16 3,14.5 Z";

    static readonly (ProfileBackupParts Part, string Title, string Glyph)[] CategoryDefinitions =
    [
        (ProfileBackupParts.Autoclick, "Autoklick och rörelsefilter", AutoclickGlyph),
        (ProfileBackupParts.KeyboardAndDragKey, "Tangentbord och DragKey", KeyboardGlyph),
        (ProfileBackupParts.StartupAndEdge, "Startup och kantstart", StartupEdgeGlyph),
        (ProfileBackupParts.Words, "Personlig ordlista", WordListGlyph),
        (ProfileBackupParts.SavedTexts, "Lösenord, e-post och telefonnummer", SecretsGlyph)
    ];

    static readonly Brush InactiveTileBrush = FrozenBrush(0xE2, 0xDF, 0xD7);
    static readonly Brush InactiveGlyphBrush = FrozenBrush(0x5C, 0x58, 0x50);
    static readonly Brush SubPanelSurfaceBrush = FrozenBrush(0xF5, 0xF3, 0xEE);
    static readonly ControlTemplate SquareCardCheckTemplate = CreateSquareCardCheckTemplate();

    sealed class CategoryRow
    {
        public ProfileBackupParts Part;
        public CheckBox Check;
        public TextBlock Detail;
        public Border Badge;
        public TextBlock BadgeText;
    }

    readonly Func<ProfileLiveSummary> readSummary;
    readonly Func<Window, string> chooseExportPath;
    readonly Func<Window, string> chooseImportPath;
    readonly Action<string, ProfileBackupParts, SecureString> exportProfile;
    readonly Func<ProfileBackup, ProfileBackupParts, SecureString, ProfileRestoreProgressWindow, Task<string>> applyRestoreAsync;
    readonly Func<Window, ProfileBackupParts, Task<string>> authorizeExportAsync;
    readonly Action revokeExportAuthorization;

    readonly TabControl tabs = SoftKeyTabDesign.Headers("Spara kopia", "Återställ kopia");
    readonly Dictionary<ProfileBackupParts, CategoryRow> exportRows = new();
    readonly Dictionary<ProfileBackupParts, CategoryRow> restoreRows = new();

    readonly TextBlock exportCountPillText = new()
    {
        FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.PrimaryText
    };
    readonly TextBlock restoreCountPillText = new()
    {
        FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.PrimaryText
    };
    readonly Border openIconTile;
    readonly System.Windows.Shapes.Path openIconPath;
    readonly TextBlock selectedFileText = new()
    {
        Text = "Ingen säkerhetskopia vald",
        FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.PrimaryText,
        TextTrimming = TextTrimming.CharacterEllipsis
    };
    readonly TextBlock selectedFileSubtitle = new()
    {
        Text = "Välj en sparad fil för att se och bocka i vad som ska läsas in.",
        FontSize = 12, Foreground = SoftKeyPopupDesign.SecondaryText,
        TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2.5, 0, 0)
    };
    readonly TextBlock savedWordsText;
    readonly TextBlock selectedWordsText;

    readonly Border exportPasswordPanel;
    readonly PasswordBox exportPasswordBox = new() { MaxLength = 256, Height = 32, Padding = new Thickness(8, 4, 8, 4) };
    readonly PasswordBox exportConfirmBox = new() { MaxLength = 256, Height = 32, Padding = new Thickness(8, 4, 8, 4) };
    readonly Border restorePasswordPanel;
    readonly PasswordBox restorePasswordBox = new() { MaxLength = 256, Height = 32, Padding = new Thickness(8, 4, 8, 4) };
    PasswordBox activePasswordField;

    readonly Border errorCard;
    readonly TextBlock errorText = new()
    {
        FontSize = 12, Foreground = SoftKeyPopupDesign.ErrorText, TextWrapping = TextWrapping.Wrap
    };
    readonly TextBlock status = new()
    {
        Text = "4 av 5 delar valda", FontSize = 11.5, Foreground = SoftKeyPopupDesign.SecondaryText,
        TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0)
    };
    readonly Button browseButton;
    readonly Button exportActionButton = SoftKeyButtonDesign.Action("Spara kopia…", primary: true);
    readonly Button restoreActionButton = SoftKeyButtonDesign.Action("Återställ valda", primary: true);
    readonly Button closeButton = SoftKeyButtonDesign.Action("OK");

    ProfileBackup selected;
    ProfileRestoreProgressWindow activeCover;
    bool busy;

    public event Action InputAvailabilityChanged;
    public bool CanType => IsVisible && !busy && activePasswordField is { IsVisible: true };
    internal ProfileRestoreProgressWindow ActiveCover => activeCover;
    internal bool IsRestoring => busy;

    public ProfileBackupWindow(
        Func<ProfileLiveSummary> readSummary,
        Func<Window, string> chooseExportPath,
        Func<Window, string> chooseImportPath,
        Action<string, ProfileBackupParts, SecureString> exportProfile,
        Func<ProfileBackup, ProfileBackupParts, SecureString, ProfileRestoreProgressWindow, Task<string>> applyRestoreAsync,
        Func<Window, ProfileBackupParts, Task<string>> authorizeExportAsync = null,
        Action revokeExportAuthorization = null)
    {
        this.readSummary = readSummary;
        this.chooseExportPath = chooseExportPath;
        this.chooseImportPath = chooseImportPath;
        this.exportProfile = exportProfile;
        this.applyRestoreAsync = applyRestoreAsync;
        this.authorizeExportAsync = authorizeExportAsync;
        this.revokeExportAuthorization = revokeExportAuthorization;

        Title = "Säkerhetskopia";
        ShowInTaskbar = false;
        ShowActivated = false;
        AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
        AutomationProperties.SetLiveSetting(errorText, AutomationLiveSetting.Polite);

        foreach (var box in new[] { exportPasswordBox, exportConfirmBox, restorePasswordBox })
        {
            var captured = box;
            captured.GotKeyboardFocus += (_, _) => SetActivePasswordField(captured);
            captured.PreviewMouseLeftButtonDown += (_, _) => SetActivePasswordField(captured);
        }

        // Flik 1: Spara kopia
        var exportPage = BuildExportPage();
        savedWordsText = exportRows[ProfileBackupParts.Words].BadgeText;

        // Flik 2: Återställ kopia
        openIconPath = CreateGlyph(FolderGlyph, 20, InactiveGlyphBrush, 1.6);
        openIconTile = CreateTile(38, 8, InactiveTileBrush, openIconPath);
        browseButton = SoftKeyButtonDesign.Action("Välj fil…");
        browseButton.Width = 98;
        browseButton.Height = 32;
        browseButton.Margin = new Thickness(12, 0, 0, 0);
        browseButton.VerticalAlignment = VerticalAlignment.Center;
        browseButton.Focusable = false;
        AutomationProperties.SetName(browseButton, "Öppna säkerhetskopia");

        exportPasswordPanel = BuildExportPasswordPanel();
        exportPage.Children.Add(exportPasswordPanel);

        var restorePage = BuildRestorePage(out restorePasswordPanel);
        restorePage.Visibility = Visibility.Collapsed;
        selectedWordsText = restoreRows[ProfileBackupParts.Words].BadgeText;

        errorCard = new Border
        {
            Background = SoftKeyPopupDesign.ErrorSurface,
            BorderBrush = SoftKeyPopupDesign.ErrorBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 8.5, 12, 8.5),
            Margin = new Thickness(0, 10, 0, 0),
            Visibility = Visibility.Collapsed,
            Child = errorText
        };

        tabs.SelectedIndex = 0;
        tabs.Margin = new Thickness(0, 0, 0, 12);
        var pages = new Grid { Children = { exportPage, restorePage } };
        var viewport = new StackPanel { ClipToBounds = true, Children = { pages } };
        var scroll = new ScrollViewer
        {
            Content = new StackPanel { Children = { viewport, errorCard } },
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        var bodyStack = new StackPanel { Children = { tabs, scroll } };

        exportActionButton.Width = 118;
        exportActionButton.Height = 31;
        exportActionButton.FontWeight = FontWeights.SemiBold;
        exportActionButton.Focusable = false;

        restoreActionButton.Width = 118;
        restoreActionButton.Height = 31;
        restoreActionButton.FontWeight = FontWeights.SemiBold;
        restoreActionButton.Focusable = false;
        restoreActionButton.Visibility = Visibility.Collapsed;

        closeButton.IsCancel = true;
        closeButton.Focusable = false;
        closeButton.Height = 31;
        closeButton.Click += (_, _) => { if (!busy) Close(); };

        var rightButtons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children = { closeButton, exportActionButton, restoreActionButton }
        };
        closeButton.Margin = new Thickness(0, 0, 6, 0);
        exportActionButton.Margin = restoreActionButton.Margin = new Thickness(0);
        DockPanel.SetDock(rightButtons, Dock.Right);
        var footer = new DockPanel { Children = { rightButtons, status } };

        var panel = SoftKeyPopupDesign.Sections(504, bodyStack, footer);
        Content = SoftKeyPopupDesign.Frame(Title, panel, () => { if (!busy) Close(); }, () => { if (!busy) DragMove(); });
        SoftKeyPopupDesign.ConfigureWindow(this, available =>
        {
            panel.Width = Math.Min(504, Math.Max(300, available.Width - 20));
            scroll.MaxHeight = Math.Max(100, available.Height - 190);
            closeButton.Width = Math.Min(86, (panel.Width - 52) / 2);
        });
        SoftKeyPopupDesign.KeepResizeInWorkArea(this);

        Closing += (_, e) => { if (busy) e.Cancel = true; };
        Closed += (_, _) => ClearPasswords();

        tabs.SelectionChanged += (_, e) =>
        {
            if (e.Source != tabs) return;
            bool isRestoreTab = tabs.SelectedIndex == 1;
            exportPage.Visibility = isRestoreTab ? Visibility.Collapsed : Visibility.Visible;
            restorePage.Visibility = isRestoreTab ? Visibility.Visible : Visibility.Collapsed;
            exportActionButton.Visibility = isRestoreTab ? Visibility.Collapsed : Visibility.Visible;
            restoreActionButton.Visibility = isRestoreTab ? Visibility.Visible : Visibility.Collapsed;
            ClearError();
            UpdatePasswordFocusState();
            RefreshFooterAndCounts();
            scroll.ScrollToTop();
            SoftKeyTabDesign.ResizePage(viewport, pages, Math.Max(240, scroll.ViewportWidth), animate: IsLoaded);
        };

        browseButton.Click += (_, _) =>
        {
            if (busy) return;
            string path = this.chooseImportPath?.Invoke(this);
            if (!string.IsNullOrEmpty(path)) LoadFromPath(path);
        };
        exportActionButton.Click += async (_, _) =>
        {
            if (busy) return;
            var parts = SelectedExportParts;
            if (parts == ProfileBackupParts.None)
            {
                ShowFailure("Markera minst en del att säkerhetskopiera.");
                return;
            }
            if (!ValidateExportPassword(out string passwordError))
            {
                ShowFailure(passwordError);
                return;
            }
            try
            {
                if (authorizeExportAsync != null && parts.HasFlag(ProfileBackupParts.SavedTexts))
                {
                    SetBusy(true);
                    ClearError();
                    string authError;
                    try { authError = await authorizeExportAsync(this, parts); }
                    finally { SetBusy(false); }
                    if (authError != null)
                    {
                        ShowFailure(authError);
                        return;
                    }
                }
                string path = this.chooseExportPath?.Invoke(this);
                if (!string.IsNullOrEmpty(path)) ExportToPath(path, parts);
            }
            finally
            {
                revokeExportAuthorization?.Invoke();
            }
        };
        restoreActionButton.Click += async (_, _) => await RestoreSelectedAsync();

        RefreshCurrentSummaries();
        RefreshRestoreRowsFromSelected();
        RefreshFooterAndCounts();
    }

    public bool FocusPasswordInput() =>
        CanType && (activePasswordField.IsKeyboardFocusWithin || (Activate() && activePasswordField.Focus()));

    internal ProfileBackupParts SelectedExportParts
    {
        get
        {
            var parts = ProfileBackupParts.None;
            foreach (var (part, row) in exportRows)
                if (row.Check.IsChecked == true) parts |= part;
            return parts;
        }
    }

    internal ProfileBackupParts SelectedRestoreParts
    {
        get
        {
            if (selected == null) return ProfileBackupParts.None;
            var parts = ProfileBackupParts.None;
            foreach (var (part, row) in restoreRows)
                if (row.Check.IsEnabled && row.Check.IsChecked == true) parts |= part;
            return parts;
        }
    }

    internal void SetExportChecked(ProfileBackupParts part, bool isChecked) =>
        exportRows[part].Check.IsChecked = isChecked;

    internal void SetRestoreChecked(ProfileBackupParts part, bool isChecked) =>
        restoreRows[part].Check.IsChecked = isChecked;

    internal void SetExportPasswords(string password, string confirmation)
    {
        exportPasswordBox.Password = password ?? "";
        exportConfirmBox.Password = confirmation ?? "";
    }

    internal void SetRestorePassword(string password) =>
        restorePasswordBox.Password = password ?? "";

    internal void SwitchToTab(int index) => tabs.SelectedIndex = index;

    internal async Task<bool> ExportToPathAsync(string path, ProfileBackupParts? partsOverride = null)
    {
        if (busy) return false;
        var parts = partsOverride ?? SelectedExportParts;
        if (parts == ProfileBackupParts.None)
        {
            ShowFailure("Markera minst en del att säkerhetskopiera.");
            return false;
        }
        if (parts.HasFlag(ProfileBackupParts.SavedTexts) && !ValidateExportPassword(out string err))
        {
            ShowFailure(err);
            return false;
        }
        try
        {
            if (authorizeExportAsync != null && parts.HasFlag(ProfileBackupParts.SavedTexts))
            {
                SetBusy(true);
                ClearError();
                string authError;
                try { authError = await authorizeExportAsync(this, parts); }
                finally { SetBusy(false); }
                if (authError != null)
                {
                    ShowFailure(authError);
                    return false;
                }
            }
            return ExportToPath(path, parts);
        }
        finally
        {
            revokeExportAuthorization?.Invoke();
        }
    }

    internal bool ExportToPath(string path, ProfileBackupParts? partsOverride = null, string passwordOverride = null)
    {
        var parts = partsOverride ?? SelectedExportParts;
        if (parts == ProfileBackupParts.None)
        {
            ShowFailure("Markera minst en del att säkerhetskopiera.");
            return false;
        }
        if (parts.HasFlag(ProfileBackupParts.SavedTexts) && passwordOverride == null && !ValidateExportPassword(out string err))
        {
            ShowFailure(err);
            return false;
        }
        using var secret = passwordOverride != null ? ToSecureString(passwordOverride) : exportPasswordBox.SecurePassword;
        try
        {
            exportProfile(path, parts, secret);
            if (passwordOverride == null)
            {
                exportPasswordBox.Clear();
                exportConfirmBox.Clear();
            }
            ShowSuccess("Säkerhetskopian har sparats.");
            return true;
        }
        catch (ArgumentException ex)
        {
            ShowFailure(ex.Message);
            return false;
        }
        catch (UnauthorizedAccessException ex)
        {
            ShowFailure(string.IsNullOrWhiteSpace(ex.Message) ? "Säkerhetskopian kunde inte sparas." : ex.Message);
            return false;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException)
        {
            ShowFailure("Säkerhetskopian kunde inte sparas.");
            return false;
        }
    }

    internal void LoadFromPath(string path)
    {
        selected = null;
        tabs.SelectedIndex = 1;
        try
        {
            selected = ProfileBackup.Read(path);
            selectedFileText.Text = Path.GetFileName(path);
            selectedFileText.ToolTip = path;
            int availableCount = CountFlags(selected.AvailableParts);
            selectedFileSubtitle.Text = $"Innehåller {availableCount} av {CategoryDefinitions.Length} delar · Kontrollerad fil";
            openIconTile.Background = SoftKeyPopupDesign.ActionSurface;
            openIconPath.Stroke = SoftKeyPopupDesign.Accent;
            openIconPath.Data = Geometry.Parse(FileCheckGlyph);
            ClearError();
            RefreshRestoreRowsFromSelected();
            RefreshFooterAndCounts();
            status.Foreground = SoftKeyPopupDesign.SecondaryText;
            status.FontWeight = FontWeights.Normal;
            status.Text = "Redo att återställa valda delar";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            selectedFileText.Text = "Kunde inte öppna filen";
            selectedFileSubtitle.Text = "Välj en giltig SoftKey-säkerhetskopia.";
            openIconTile.Background = InactiveTileBrush;
            openIconPath.Stroke = InactiveGlyphBrush;
            openIconPath.Data = Geometry.Parse(FolderGlyph);
            RefreshRestoreRowsFromSelected();
            RefreshFooterAndCounts();
            ShowFailure("Filen kunde inte läsas som en SoftKey-säkerhetskopia.");
        }
    }

    internal async Task<bool> RestoreSelectedAsync()
    {
        if (busy || selected == null) return false;
        var parts = SelectedRestoreParts;
        if (parts == ProfileBackupParts.None)
        {
            ShowFailure("Markera minst en del att läsa in.");
            return false;
        }
        if (parts.HasFlag(ProfileBackupParts.SavedTexts))
        {
            using var currentSecret = restorePasswordBox.SecurePassword;
            if (currentSecret.Length == 0)
            {
                ShowFailure("Ange kopians lösenord för att läsa in lösenord, e-post och telefonnummer.");
                SetActivePasswordField(restorePasswordBox);
                FocusPasswordInput();
                return false;
            }
        }

        SetBusy(true);
        ClearError();
        var cover = new ProfileRestoreProgressWindow(this, parts);
        activeCover = cover;
        bool succeeded = false;
        string summaryMessage = null;
        using var restoreSecret = parts.HasFlag(ProfileBackupParts.SavedTexts) ? restorePasswordBox.SecurePassword : null;
        try
        {
            cover.Show();
            await Dispatcher.Yield(DispatcherPriority.Background);
            summaryMessage = await applyRestoreAsync(selected, parts, restoreSecret, cover);
            succeeded = true;
        }
        catch (CryptographicException)
        {
            ShowFailure("Fel lösenord för säkerhetskopian. Kontrollera lösenordet och försök igen.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or InvalidDataException)
        {
            ShowFailure(string.IsNullOrWhiteSpace(ex.Message) ? "Återställningen kunde inte slutföras." : ex.Message);
        }
        finally
        {
            if (cover != null) await cover.FinishAsync();
            activeCover = null;
            SetBusy(false);
        }

        if (succeeded)
        {
            restorePasswordBox.Clear();
            RefreshCurrentSummaries();
            ShowSuccess(string.IsNullOrWhiteSpace(summaryMessage) ? "Valda delar har återställts." : summaryMessage);
        }
        return succeeded;
    }

    StackPanel BuildExportPage()
    {
        var header = new DockPanel { Margin = new Thickness(2, 0, 0, 8) };
        var pill = CreatePill(exportCountPillText, new Thickness(8, 0, 0, 0));
        DockPanel.SetDock(pill, Dock.Right);
        header.Children.Add(pill);
        header.Children.Add(new TextBlock
        {
            Text = "Välj vad som ska säkerhetskopieras",
            FontSize = 13.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center
        });

        var stack = new StackPanel { Children = { header } };
        foreach (var (part, title, glyph) in CategoryDefinitions)
        {
            bool defaultChecked = ProfileBackupParts.DefaultExport.HasFlag(part);
            var row = CreateCategoryRow(part, title, glyph, defaultChecked);
            row.Check.Checked += (_, _) => OnExportSelectionChanged();
            row.Check.Unchecked += (_, _) => OnExportSelectionChanged();
            exportRows.Add(part, row);
            stack.Children.Add(row.Check);
        }
        return stack;
    }

    StackPanel BuildRestorePage(out Border passwordPanel)
    {
        openIconTile.Margin = new Thickness(0, 0, 12, 0);
        DockPanel.SetDock(openIconTile, Dock.Left);
        DockPanel.SetDock(browseButton, Dock.Right);
        var fileTextStack = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children = { selectedFileText, selectedFileSubtitle }
        };
        var fileCard = new Border
        {
            Background = SoftKeyPopupDesign.CardSurface,
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(SoftKeyPopupDesign.CardCornerRadius),
            Padding = new Thickness(12, 10, 13, 10),
            Margin = new Thickness(0, 0, 0, 12),
            Child = new DockPanel { Children = { openIconTile, browseButton, fileTextStack } }
        };

        var header = new DockPanel { Margin = new Thickness(2, 0, 0, 8) };
        var pill = CreatePill(restoreCountPillText, new Thickness(8, 0, 0, 0));
        DockPanel.SetDock(pill, Dock.Right);
        header.Children.Add(pill);
        header.Children.Add(new TextBlock
        {
            Text = "Välj vad som ska läsas in",
            FontSize = 13.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center
        });

        var stack = new StackPanel { Children = { fileCard, header } };
        foreach (var (part, title, glyph) in CategoryDefinitions)
        {
            var row = CreateCategoryRow(part, title, glyph, defaultChecked: false);
            row.Check.Checked += (_, _) => OnRestoreSelectionChanged();
            row.Check.Unchecked += (_, _) => OnRestoreSelectionChanged();
            restoreRows.Add(part, row);
            stack.Children.Add(row.Check);
        }

        passwordPanel = BuildRestorePasswordPanel();
        stack.Children.Add(passwordPanel);
        return stack;
    }

    Border BuildExportPasswordPanel()
    {
        AutomationProperties.SetName(exportPasswordBox, "Lösenord för kopian");
        AutomationProperties.SetName(exportConfirmBox, "Upprepa lösenord");
        var grid = new Grid { Margin = new Thickness(0, 4, 0, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var left = new StackPanel
        {
            Children =
            {
                new TextBlock { Text = $"Lösenord (minst {EncryptedSavedTextsPayload.MinPasswordLength} tecken)", FontSize = 11.5, FontWeight = FontWeights.Medium, Margin = new Thickness(0, 0, 0, 3) },
                exportPasswordBox
            }
        };
        var right = new StackPanel
        {
            Children =
            {
                new TextBlock { Text = "Upprepa lösenord", FontSize = 11.5, FontWeight = FontWeights.Medium, Margin = new Thickness(0, 0, 0, 3) },
                exportConfirmBox
            }
        };
        Grid.SetColumn(left, 0);
        Grid.SetColumn(right, 2);
        grid.Children.Add(left);
        grid.Children.Add(right);

        return new Border
        {
            Background = SubPanelSurfaceBrush,
            BorderBrush = SoftKeyPopupDesign.ActionBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(11, 8, 11, 10),
            Margin = new Thickness(0, 2, 0, 0),
            Visibility = Visibility.Collapsed,
            Child = grid
        };
    }

    Border BuildRestorePasswordPanel()
    {
        AutomationProperties.SetName(restorePasswordBox, "Kopians lösenord");
        return new Border
        {
            Background = SubPanelSurfaceBrush,
            BorderBrush = SoftKeyPopupDesign.ActionBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(11, 8, 11, 10),
            Margin = new Thickness(0, 2, 0, 0),
            Visibility = Visibility.Collapsed,
            Child = new StackPanel
            {
                Children =
                {
                    new TextBlock { Text = "Ange kopians lösenord för att låsa upp uppgifterna", FontSize = 11.5, FontWeight = FontWeights.Medium, Margin = new Thickness(0, 0, 0, 4) },
                    restorePasswordBox
                }
            }
        };
    }

    void RefreshCurrentSummaries()
    {
        var summary = readSummary?.Invoke()
            ?? new ProfileLiveSummary("Viloklickstid, tolerans och rörelsefilter.",
                "Utseende, storlek, placering och DragKey.",
                "Automatisk start, inloggning och kantstart.", 0, 0);

        exportRows[ProfileBackupParts.Autoclick].Detail.Text = summary.AutoclickDetail;
        exportRows[ProfileBackupParts.KeyboardAndDragKey].Detail.Text = summary.KeyboardDetail;
        exportRows[ProfileBackupParts.StartupAndEdge].Detail.Text = summary.StartupDetail;

        var wordRow = exportRows[ProfileBackupParts.Words];
        wordRow.Detail.Text = "Dina sparade ord och hur ofta de används.";
        wordRow.BadgeText.Text = summary.WordCount == 1 ? "1 ord" : $"{summary.WordCount:N0} ord";
        wordRow.Badge.Visibility = Visibility.Visible;

        var secretRow = exportRows[ProfileBackupParts.SavedTexts];
        string secretCountLabel = summary.SavedTextCount == 1 ? "1 sparad post" : $"{summary.SavedTextCount} sparade poster";
        secretRow.Detail.Text = summary.SavedTextCount > 0
            ? $"Skyddas med ett valfritt lösenord ({secretCountLabel})."
            : "Skyddas med ett valfritt lösenord om du väljer att ta med dem.";
        secretRow.BadgeText.Text = "Krypteras";
        secretRow.Badge.Visibility = Visibility.Visible;
    }

    void RefreshRestoreRowsFromSelected()
    {
        var available = selected?.AvailableParts ?? ProfileBackupParts.None;
        foreach (var (part, row) in restoreRows)
        {
            bool hasPart = selected != null && available.HasFlag(part);
            row.Check.IsEnabled = hasPart && !busy;
            row.Check.IsChecked = hasPart && (part != ProfileBackupParts.SavedTexts || selected?.EncryptedSavedTexts != null);
            row.Badge.Visibility = Visibility.Collapsed;

            if (selected == null)
            {
                row.Detail.Text = "Välj en säkerhetskopia ovan för att se vad filen innehåller.";
                continue;
            }
            if (!hasPart)
            {
                row.Detail.Text = "Inga uppgifter för den här delen sparades i kopian.";
                row.BadgeText.Text = "Finns ej i filen";
                row.Badge.Visibility = Visibility.Visible;
                continue;
            }

            switch (part)
            {
                case ProfileBackupParts.Autoclick when selected.Autoclick is { } ac:
                    string filterLabel = ac.MotionFilter == DwellMotionFilter.Off ? "Rörelsefilter av" : "Rörelsefilter på";
                    row.Detail.Text = $"{ac.DwellMs} ms · {ac.JitterPx} px · {filterLabel} (tillämpas direkt)";
                    break;
                case ProfileBackupParts.KeyboardAndDragKey when selected.Keyboard is { } kb:
                    string dock = kb.DragKeyPlacement switch
                    {
                        DragKeyPlacement.Left => "Vänsterdockad",
                        DragKeyPlacement.Right => "Högerdockad",
                        DragKeyPlacement.Floating => "Fristående DragKey",
                        _ => "Toppdockad"
                    };
                    row.Detail.Text = $"Text {kb.KeyFontSizePercent} % · {dock} (tillämpas direkt på tangentbordet)";
                    break;
                case ProfileBackupParts.StartupAndEdge when selected.Startup is { } st:
                    int startCount = (st.Choices.Login ? 1 : 0) + (st.Choices.Automatic ? 1 : 0) + (st.Choices.AfterUnlock ? 1 : 0);
                    string edgeText = st.EdgeLaunch.Enabled ? $"Kantstart {st.EdgeLaunch.Settings.SizePercent} %" : "Kantstart av";
                    row.Detail.Text = $"{startCount} Windows-startval · {edgeText} (verkställs direkt)";
                    break;
                case ProfileBackupParts.Words when selected.Words is { } w:
                    row.BadgeText.Text = w.Count == 1 ? "1 ord" : $"{w.Count:N0} ord";
                    row.Badge.Visibility = Visibility.Visible;
                    row.Detail.Text = "Slås ihop direkt med dina nuvarande ord utan att radera befintliga.";
                    break;
                case ProfileBackupParts.SavedTexts when selected.EncryptedSavedTexts is { } enc:
                    row.BadgeText.Text = enc.Count == 1 ? "1 krypterad post" : $"{enc.Count} krypterade poster";
                    row.Badge.Visibility = Visibility.Visible;
                    row.Detail.Text = "Låses upp med kopians lösenord och läses in direkt.";
                    break;
            }
        }
        UpdatePasswordFocusState();
    }

    void OnExportSelectionChanged()
    {
        if (exportPasswordPanel != null)
            exportPasswordPanel.Visibility = exportRows[ProfileBackupParts.SavedTexts].Check.IsChecked == true
                ? Visibility.Visible : Visibility.Collapsed;
        UpdatePasswordFocusState();
        RefreshFooterAndCounts();
    }

    void OnRestoreSelectionChanged()
    {
        if (restorePasswordPanel != null)
        {
            bool showUnlock = selected?.EncryptedSavedTexts != null
                && restoreRows[ProfileBackupParts.SavedTexts].Check.IsEnabled
                && restoreRows[ProfileBackupParts.SavedTexts].Check.IsChecked == true;
            restorePasswordPanel.Visibility = showUnlock ? Visibility.Visible : Visibility.Collapsed;
        }
        UpdatePasswordFocusState();
        RefreshFooterAndCounts();
    }

    void RefreshFooterAndCounts()
    {
        int exportCount = CountFlags(SelectedExportParts);
        exportCountPillText.Text = $"{exportCount} av {CategoryDefinitions.Length} valda";
        exportActionButton.IsEnabled = !busy && exportCount > 0;
        exportActionButton.Opacity = exportActionButton.IsEnabled ? 1.0 : 0.55;

        int restoreCount = CountFlags(SelectedRestoreParts);
        restoreCountPillText.Text = selected == null ? "Ingen fil vald" : $"{restoreCount} delar valda";
        restoreActionButton.IsEnabled = !busy && selected != null && restoreCount > 0;
        restoreActionButton.Opacity = restoreActionButton.IsEnabled ? 1.0 : 0.55;

        if (!busy && errorCard.Visibility != Visibility.Visible)
        {
            status.Foreground = SoftKeyPopupDesign.SecondaryText;
            status.FontWeight = FontWeights.Normal;
            status.Text = tabs.SelectedIndex == 0
                ? (exportCount > 0 ? "Sparar valda delar till en fil" : "Markera minst en del")
                : (selected == null ? "Välj en säkerhetskopia att läsa in"
                    : restoreCount > 0 ? "Redo att återställa valda delar direkt" : "Markera minst en del");
        }
    }

    bool ValidateExportPassword(out string message)
    {
        message = null;
        if (!SelectedExportParts.HasFlag(ProfileBackupParts.SavedTexts)) return true;
        using var first = exportPasswordBox.SecurePassword;
        if (first.Length < EncryptedSavedTextsPayload.MinPasswordLength)
        {
            message = $"Ange ett lösenord med minst {EncryptedSavedTextsPayload.MinPasswordLength} tecken för att kryptera sparade uppgifter.";
            SetActivePasswordField(exportPasswordBox);
            FocusPasswordInput();
            return false;
        }
        using var second = exportConfirmBox.SecurePassword;
        if (!SecurePasswordsEqual(first, second))
        {
            message = "Lösenorden stämmer inte överens.";
            SetActivePasswordField(exportConfirmBox);
            FocusPasswordInput();
            return false;
        }
        return true;
    }

    void ClearPasswords()
    {
        exportPasswordBox.Clear();
        exportConfirmBox.Clear();
        restorePasswordBox.Clear();
    }

    static SecureString ToSecureString(string text)
    {
        var secret = new SecureString();
        foreach (char c in text) secret.AppendChar(c);
        secret.MakeReadOnly();
        return secret;
    }

    static bool SecurePasswordsEqual(SecureString left, SecureString right)
    {
        if (left == null || right == null || left.Length != right.Length) return false;
        if (left.Length == 0) return true;
        IntPtr leftPtr = Marshal.SecureStringToGlobalAllocUnicode(left);
        IntPtr rightPtr = Marshal.SecureStringToGlobalAllocUnicode(right);
        int byteCount = left.Length * 2;
        byte[] leftBytes = new byte[byteCount];
        byte[] rightBytes = new byte[byteCount];
        try
        {
            Marshal.Copy(leftPtr, leftBytes, 0, byteCount);
            Marshal.Copy(rightPtr, rightBytes, 0, byteCount);
            return CryptographicOperations.FixedTimeEquals(leftBytes, rightBytes);
        }
        finally
        {
            Marshal.ZeroFreeGlobalAllocUnicode(leftPtr);
            Marshal.ZeroFreeGlobalAllocUnicode(rightPtr);
            CryptographicOperations.ZeroMemory(leftBytes);
            CryptographicOperations.ZeroMemory(rightBytes);
        }
    }

    void SetActivePasswordField(PasswordBox field)
    {
        activePasswordField = field;
        InputAvailabilityChanged?.Invoke();
    }

    void UpdatePasswordFocusState()
    {
        if (tabs.SelectedIndex == 0 && exportPasswordPanel?.Visibility == Visibility.Visible)
        {
            if (activePasswordField != exportPasswordBox && activePasswordField != exportConfirmBox)
                activePasswordField = exportPasswordBox;
        }
        else if (tabs.SelectedIndex == 1 && restorePasswordPanel?.Visibility == Visibility.Visible)
        {
            activePasswordField = restorePasswordBox;
        }
        else
        {
            activePasswordField = null;
        }
        InputAvailabilityChanged?.Invoke();
    }

    void SetBusy(bool value)
    {
        busy = value;
        tabs.IsEnabled = browseButton.IsEnabled = closeButton.IsEnabled = !value;
        closeButton.Opacity = value ? 0.55 : 1.0;
        foreach (var row in exportRows.Values) row.Check.IsEnabled = !value;
        var available = selected?.AvailableParts ?? ProfileBackupParts.None;
        foreach (var (part, row) in restoreRows)
            row.Check.IsEnabled = !value && selected != null && available.HasFlag(part);
        RefreshFooterAndCounts();
        InputAvailabilityChanged?.Invoke();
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

    static CategoryRow CreateCategoryRow(ProfileBackupParts part, string title, string glyphOutline, bool defaultChecked)
    {
        var badgeText = new TextBlock
        {
            FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.PrimaryText
        };
        var badge = CreatePill(badgeText, new Thickness(7, 0, 0, 0));
        badge.Visibility = Visibility.Collapsed;

        var titleWrap = new WrapPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        titleWrap.Children.Add(new TextBlock
        {
            Text = title, FontSize = 13, FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.PrimaryText, VerticalAlignment = VerticalAlignment.Center
        });
        titleWrap.Children.Add(badge);

        var detail = new TextBlock
        {
            FontSize = 11.5, Foreground = SoftKeyPopupDesign.SecondaryText,
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0)
        };

        var icon = SoftKeySettingsDesign.Icon(glyphOutline);
        icon.MinWidth = 36;
        icon.Height = 36;
        icon.Margin = new Thickness(0, 0, 11, 0);
        DockPanel.SetDock(icon, Dock.Left);

        var check = new CheckBox
        {
            IsChecked = defaultChecked,
            Template = SquareCardCheckTemplate,
            Padding = new Thickness(11, 8.5, 12, 8.5),
            Margin = new Thickness(0, 0, 0, 7),
            Focusable = false,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Content = new DockPanel
            {
                Children =
                {
                    icon,
                    new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { titleWrap, detail } }
                }
            }
        };
        AutomationProperties.SetName(check, title);

        return new CategoryRow
        {
            Part = part,
            Check = check,
            Detail = detail,
            Badge = badge,
            BadgeText = badgeText
        };
    }

    static ControlTemplate CreateSquareCardCheckTemplate()
    {
        var template = new ControlTemplate(typeof(CheckBox));
        Binding TemplateBinding(string path) => new(path)
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
        };

        var root = new FrameworkElementFactory(typeof(Border), "CardRoot");
        root.SetValue(SoftKeyHoverTransition.BackgroundProperty, SoftKeyPopupDesign.CardSurface);
        root.SetValue(SoftKeyHoverTransition.BorderBrushProperty, SoftKeyPopupDesign.CardBorder);
        root.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        root.SetValue(Border.CornerRadiusProperty, new CornerRadius(SoftKeyPopupDesign.CardCornerRadius));
        root.SetValue(UIElement.SnapsToDevicePixelsProperty, true);
        root.SetBinding(Border.PaddingProperty, TemplateBinding("Padding"));

        var row = new FrameworkElementFactory(typeof(DockPanel));

        var box = new FrameworkElementFactory(typeof(Border), "SquareBox");
        box.SetValue(DockPanel.DockProperty, Dock.Right);
        box.SetValue(FrameworkElement.WidthProperty, 20.0);
        box.SetValue(FrameworkElement.HeightProperty, 20.0);
        box.SetValue(FrameworkElement.MarginProperty, new Thickness(12, 0, 0, 0));
        box.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        box.SetValue(Border.CornerRadiusProperty, new CornerRadius(5));
        box.SetValue(Border.BorderThicknessProperty, new Thickness(1.2));
        box.SetValue(Border.BorderBrushProperty, SoftKeyPopupDesign.ControlOutline);
        box.SetValue(Border.BackgroundProperty, SoftKeyPopupDesign.CardSurface);

        var mark = new FrameworkElementFactory(typeof(System.Windows.Shapes.Path), "CheckMark");
        mark.SetValue(System.Windows.Shapes.Path.DataProperty, Geometry.Parse("M 0,4.2 L 3.4,7.6 L 10.2,0.6"));
        mark.SetValue(System.Windows.Shapes.Shape.StrokeProperty, SoftKeyPopupDesign.OnAccentText);
        mark.SetValue(System.Windows.Shapes.Shape.StrokeThicknessProperty, 2.0);
        mark.SetValue(System.Windows.Shapes.Shape.StretchProperty, Stretch.Uniform);
        mark.SetValue(System.Windows.Shapes.Shape.StrokeStartLineCapProperty, PenLineCap.Round);
        mark.SetValue(System.Windows.Shapes.Shape.StrokeEndLineCapProperty, PenLineCap.Round);
        mark.SetValue(System.Windows.Shapes.Shape.StrokeLineJoinProperty, PenLineJoin.Round);
        mark.SetValue(FrameworkElement.WidthProperty, 11.5);
        mark.SetValue(FrameworkElement.HeightProperty, 9.0);
        mark.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        mark.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        mark.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed);
        box.AppendChild(mark);
        row.AppendChild(box);

        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        presenter.SetBinding(ContentPresenter.ContentProperty, TemplateBinding("Content"));
        row.AppendChild(presenter);
        root.AppendChild(row);
        template.VisualTree = root;

        var checkedTrigger = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
        checkedTrigger.Setters.Add(new Setter(Border.BackgroundProperty, SoftKeyPopupDesign.Accent, "SquareBox"));
        checkedTrigger.Setters.Add(new Setter(Border.BorderBrushProperty, SoftKeyPopupDesign.Accent, "SquareBox"));
        checkedTrigger.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "CheckMark"));
        checkedTrigger.Setters.Add(new Setter(SoftKeyHoverTransition.BorderBrushProperty, SoftKeyPopupDesign.ActionBorder, "CardRoot"));
        template.Triggers.Add(checkedTrigger);

        var hoverTrigger = new MultiTrigger
        {
            Conditions =
            {
                new System.Windows.Condition(UIElement.IsMouseOverProperty, true),
                new System.Windows.Condition(UIElement.IsEnabledProperty, true)
            }
        };
        hoverTrigger.Setters.Add(new Setter(SoftKeyHoverTransition.BackgroundProperty, SoftKeyPopupDesign.CardHoverSurface, "CardRoot"));
        hoverTrigger.Setters.Add(new Setter(SoftKeyHoverTransition.BorderBrushProperty, SoftKeyPopupDesign.CardHoverBorder, "CardRoot"));
        template.Triggers.Add(hoverTrigger);

        var pressedTrigger = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
        pressedTrigger.Setters.Add(new Setter(SoftKeyHoverTransition.BackgroundProperty, SoftKeyPopupDesign.ActionPressed, "CardRoot"));
        template.Triggers.Add(pressedTrigger);

        var disabledTrigger = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
        disabledTrigger.Setters.Add(new Setter(UIElement.OpacityProperty, 0.54, "CardRoot"));
        template.Triggers.Add(disabledTrigger);

        return template;
    }

    static int CountFlags(ProfileBackupParts parts)
    {
        int count = 0;
        foreach (var (part, _, _) in CategoryDefinitions)
            if (parts.HasFlag(part)) count++;
        return count;
    }

    static Border CreatePill(UIElement child, Thickness margin) => new()
    {
        Background = SoftKeyPopupDesign.DialogFooter,
        BorderBrush = SoftKeyPopupDesign.CardBorder,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(10),
        Padding = new Thickness(7.5, 1.5, 7.5, 2),
        Margin = margin,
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
