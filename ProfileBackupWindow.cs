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
    const string KeyGlyph = "M 9.4,10 A 3.2,3.2 0 1 1 3.0,10 A 3.2,3.2 0 1 1 9.4,10 M 9.4,10 H 17.4 M 14.0,10 V 13.0 M 16.8,10 V 13.6";
    const string EyeGlyph = "M 2.5,10 C 4.5,6.4 7.1,4.8 10,4.8 C 12.9,4.8 15.5,6.4 17.5,10 C 15.5,13.6 12.9,15.2 10,15.2 C 7.1,15.2 4.5,13.6 2.5,10 Z M 12,10 A 2,2 0 1 1 8,10 A 2,2 0 1 1 12,10";
    const string EyeOffGlyph = "M 2.5,10 C 4.5,6.4 7.1,4.8 10,4.8 C 12.9,4.8 15.5,6.4 17.5,10 C 15.5,13.6 12.9,15.2 10,15.2 C 7.1,15.2 4.5,13.6 2.5,10 Z M 12,10 A 2,2 0 1 1 8,10 A 2,2 0 1 1 12,10 M 3.6,4.2 L 16.4,15.8";
    const string SmallCheckGlyph = "M 4,8.5 L 6.8,11.3 L 12.5,5.2";
    const string SmallDotGlyph = "M 10,7 A 3,3 0 1 1 9.99,7";
    const string SmallCrossGlyph = "M 5.5,5.5 L 14.5,14.5 M 14.5,5.5 L 5.5,14.5";
    const string FileCheckGlyph = "M 5.5,2.5 H 12.2 L 15.8,6.1 V 16 Q 15.8,17.5 14.3,17.5 H 5.5 Q 4,17.5 4,16 V 4 Q 4,2.5 5.5,2.5 Z M 12,2.7 V 6.3 H 15.6 M 7.2,11.6 L 9.2,13.6 L 13,9.6";
    const string FolderGlyph = "M 3,6.5 Q 3,5 4.5,5 H 8.2 L 9.8,6.8 H 15.5 Q 17,6.8 17,8.3 V 14.5 Q 17,16 15.5,16 H 4.5 Q 3,16 3,14.5 Z";
    const string ShieldLockGlyph = "M 10,2.2 L 3.8,4.9 V 9.7 C 3.8,13.8 6.4,17.4 10,18.6 C 13.6,17.4 16.2,13.8 16.2,9.7 V 4.9 Z M 7.7,9.5 H 12.3 Q 13,9.5 13,10.2 V 12.8 Q 13,13.5 12.3,13.5 H 7.7 Q 7,13.5 7,12.8 V 10.2 Q 7,9.5 7.7,9.5 Z M 8.6,9.5 V 8.3 A 1.4,1.4 0 0 1 11.4,8.3 V 9.5";
    const string ShieldCheckGlyph = "M 10,2.2 L 3.8,4.9 V 9.7 C 3.8,13.8 6.4,17.4 10,18.6 C 13.6,17.4 16.2,13.8 16.2,9.7 V 4.9 Z M 7.3,10.3 L 9.2,12.2 L 13,8.2";
    const string DragKeySizeGlyph = "M 3,4.2 H 17 Q 18,4.2 18,5.2 V 14.8 Q 18,15.8 17,15.8 H 3 Q 2,15.8 2,14.8 V 5.2 Q 2,4.2 3,4.2 Z M 8.5,11.5 L 13,7 M 10.5,7 H 13 V 9.5 M 6.8,13 H 10";

    static readonly (ProfileBackupParts Part, string Title, string Glyph)[] CategoryDefinitions =
    [
        (ProfileBackupParts.Autoclick, "Autoklick och rörelsefilter", AutoclickGlyph),
        (ProfileBackupParts.KeyboardAndDragKey, "Tangentbord och DragKey", KeyboardGlyph),
        (ProfileBackupParts.StartupAndEdge, "Startup och kantstart", StartupEdgeGlyph),
        (ProfileBackupParts.Words, "Personlig ordlista", WordListGlyph),
        (ProfileBackupParts.SavedTexts, "Lösenord, e-post och telefonnummer", SecretsGlyph)
    ];

    static readonly Brush InactiveTileBrush = SoftKeyKeyDesign.ModifierFace;
    static readonly Brush InactiveGlyphBrush = SoftKeyPopupDesign.SecondaryText;
    static readonly Brush SubPanelSurfaceBrush = SoftKeyKeyDesign.WindowSurface;
    static readonly Brush SoftDividerBrush = FrozenBrush(0xE6, 0xE3, 0xDC);
    static readonly Brush MutedTextBrush = SoftKeyPopupDesign.SecondaryText;
    static readonly Brush PlaceholderTextBrush = FrozenBrush(0x5B, 0x68, 0x70);
    static readonly Brush ValidChipBg = SoftKeyPopupDesign.SuccessSurface;
    static readonly Brush ValidChipBorder = SoftKeyPopupDesign.SuccessBorder;
    static readonly Brush ValidChipText = SoftKeyPopupDesign.SuccessText;
    static readonly Brush IdleChipBg = SoftKeyKeyDesign.ModifierFace;
    static readonly Brush IdleChipBorder = SoftKeyPopupDesign.CardBorder;
    static readonly Brush IdleChipText = SoftKeyPopupDesign.SecondaryText;
    static readonly Brush SignInPendingBorder = FrozenBrush(0xD9, 0xB6, 0xAC);
    static readonly Brush SignInRowBg = FrozenBrush(0xF6, 0xF4, 0xEF);
    static readonly Brush SignInRowBorder = FrozenBrush(0xE8, 0xE4, 0xDC);
    static readonly Brush SignInDividerBrush = FrozenBrush(0xEB, 0xE7, 0xDF);
    static readonly ControlTemplate SquareCardCheckTemplate = CreateSquareCardCheckTemplate(frameless: false);
    static readonly ControlTemplate ExpandedCardHeaderTemplate = CreateSquareCardCheckTemplate(frameless: true);
    static readonly ControlTemplate InlineToggleTemplate = CreateInlineToggleTemplate();

    sealed class CategoryRow
    {
        public ProfileBackupParts Part;
        public CheckBox Check;
        public TextBlock Detail;
        public Border Badge;
        public TextBlock BadgeText;
    }

    sealed class StatusChip
    {
        public Border Card;
        public System.Windows.Shapes.Path Icon;
        public TextBlock Label;
    }

    sealed class PasswordFieldShell
    {
        public Border Shell;
        public PasswordBox SecretBox;
        public TextBox PlainBox;
        public TextBlock Placeholder;
        public System.Windows.Shapes.Path LeftIcon;
        public Button RevealButton;
        public System.Windows.Shapes.Path RevealIcon;
        public TextBlock RevealLabel;
        public bool Revealed;
        public bool Syncing;
        public Control ActiveControl => Revealed ? PlainBox : SecretBox;

        public void SetRevealed(bool value)
        {
            if (Revealed == value) return;
            Syncing = true;
            try
            {
                if (value) PlainBox.Text = SecretBox.Password;
                else
                {
                    SecretBox.Password = PlainBox.Text;
                    PlainBox.Clear();
                }
                Revealed = value;
                SecretBox.Visibility = value ? Visibility.Collapsed : Visibility.Visible;
                PlainBox.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
                if (value) PlainBox.CaretIndex = PlainBox.Text.Length;
                using var secret = SecretBox.SecurePassword;
                Placeholder.Visibility = (value ? PlainBox.Text.Length : secret.Length) == 0
                    ? Visibility.Visible : Visibility.Collapsed;
                if (RevealIcon != null)
                    RevealIcon.Data = Geometry.Parse(value ? EyeOffGlyph : EyeGlyph);
                if (RevealLabel != null)
                    RevealLabel.Text = value ? "Dölj" : "Visa";
                if (RevealButton != null)
                {
                    string action = value ? "Dölj lösenord" : "Visa lösenord";
                    AutomationProperties.SetName(RevealButton, action);
                    RevealButton.ToolTip = action;
                }
            }
            finally { Syncing = false; }
        }

        public void SetFocusedVisual(bool active)
        {
            Shell.BorderBrush = active ? SoftKeyPopupDesign.Accent : SoftKeyPopupDesign.CardBorder;
            Shell.BorderThickness = new Thickness(active ? 1.5 : 1);
            LeftIcon.Stroke = active ? SoftKeyPopupDesign.Accent : InactiveGlyphBrush;
        }

        public void Clear()
        {
            SetRevealed(false);
            Syncing = true;
            try
            {
                SecretBox.Clear();
                PlainBox.Clear();
                Placeholder.Visibility = Visibility.Visible;
            }
            finally { Syncing = false; }
            SetRevealed(false);
        }
    }

    readonly Func<ProfileLiveSummary> readSummary;
    readonly Func<Window, string> chooseExportPath;
    readonly Func<Window, string> chooseImportPath;
    readonly Func<string, ProfileBackupParts, SecureString, Task> exportProfile;
    readonly Func<ProfileBackup, ProfileBackupParts, SecureString, ProfileRestoreProgressWindow, Task<ProfileRestoreResult>> applyRestoreAsync;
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

    readonly Border exportSecretsCard;
    readonly Border exportPasswordPanel;
    readonly PasswordFieldShell exportPasswordField;
    readonly PasswordFieldShell exportConfirmField;
    readonly PasswordBox exportPasswordBox;
    readonly PasswordBox exportConfirmBox;
    readonly Button exportRevealButton;
    readonly StatusChip exportLengthChip;
    readonly StatusChip exportMatchChip;
    readonly Border restoreSecretsCard;
    readonly Border restorePasswordPanel;
    readonly PasswordFieldShell restorePasswordField;
    readonly PasswordBox restorePasswordBox;
    readonly Button restoreRevealButton;
    PasswordFieldShell activePasswordField;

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
    readonly Button retrySignIn = SoftKeyButtonDesign.Action("Försök igen", primary: true);
    readonly StackPanel signInResults = new();
    readonly TextBlock signInResultSummary = new()
    {
        FontSize = 12, TextWrapping = TextWrapping.Wrap, Foreground = SoftKeyPopupDesign.SecondaryText,
        Margin = new Thickness(0, 2, 0, 0)
    };
    Border signInResultCard;
    Border signInHeaderTile;
    System.Windows.Shapes.Path signInHeaderIcon;
    Border signInHeaderPill;
    System.Windows.Shapes.Path signInHeaderPillCheck;
    TextBlock signInHeaderPillText;
    Border signInCardFooter;

    ProfileBackup selected;
    ProfileRestoreResult restoreResult;
    readonly string interruptedRestore;
    Border interruptedRestoreCard;
    ProfileRestoreProgressWindow activeCover;
    bool busy;

    public event Action InputAvailabilityChanged;
    public bool CanType => IsVisible && !busy && activePasswordField?.ActiveControl is { IsVisible: true };
    internal ProfileRestoreProgressWindow ActiveCover => activeCover;
    internal bool IsRestoring => busy;

    public ProfileBackupWindow(
        Func<ProfileLiveSummary> readSummary,
        Func<Window, string> chooseExportPath,
        Func<Window, string> chooseImportPath,
        Func<string, ProfileBackupParts, SecureString, Task> exportProfile,
        Func<ProfileBackup, ProfileBackupParts, SecureString, ProfileRestoreProgressWindow, Task<ProfileRestoreResult>> applyRestoreAsync,
        Func<Window, ProfileBackupParts, Task<string>> authorizeExportAsync = null,
        Action revokeExportAuthorization = null,
        string interruptedRestore = null)
    {
        this.readSummary = readSummary;
        this.chooseExportPath = chooseExportPath;
        this.chooseImportPath = chooseImportPath;
        this.exportProfile = exportProfile;
        this.applyRestoreAsync = applyRestoreAsync;
        this.authorizeExportAsync = authorizeExportAsync;
        this.revokeExportAuthorization = revokeExportAuthorization;
        this.interruptedRestore = interruptedRestore;

        Title = "Säkerhetskopia";
        ShowInTaskbar = false;
        ShowActivated = false;
        AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
        AutomationProperties.SetLiveSetting(errorText, AutomationLiveSetting.Polite);

        exportPasswordField = CreatePasswordField("Lösenord för kopian", "Lösenord",
            KeyGlyph, withRevealToggle: true, OnExportPasswordChanged);
        exportConfirmField = CreatePasswordField("Bekräfta lösenord", "Bekräfta lösenord",
            SecretsGlyph, withRevealToggle: false, OnExportPasswordChanged);
        restorePasswordField = CreatePasswordField("Kopians lösenord", "Ange kopians lösenord",
            KeyGlyph, withRevealToggle: true, null);
        exportPasswordBox = exportPasswordField.SecretBox;
        exportConfirmBox = exportConfirmField.SecretBox;
        restorePasswordBox = restorePasswordField.SecretBox;
        exportRevealButton = exportPasswordField.RevealButton;
        restoreRevealButton = restorePasswordField.RevealButton;
        exportRevealButton.Click += (_, _) =>
        {
            if (busy) return;
            bool next = !exportPasswordField.Revealed;
            exportPasswordField.SetRevealed(next);
            exportConfirmField.SetRevealed(next);
            RefreshPasswordFieldVisuals();
            FocusPasswordInput();
        };
        restoreRevealButton.Click += (_, _) =>
        {
            if (busy) return;
            restorePasswordField.SetRevealed(!restorePasswordField.Revealed);
            RefreshPasswordFieldVisuals();
            FocusPasswordInput();
        };
        exportLengthChip = CreateStatusChip($"Minst {EncryptedSavedTextsPayload.MinPasswordLength} tecken");
        exportMatchChip = CreateStatusChip("Bekräftelse saknas");

        // Flik 1: Spara kopia
        var exportPage = BuildExportPage(out exportSecretsCard, out exportPasswordPanel);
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

        var restorePage = BuildRestorePage(out restoreSecretsCard, out restorePasswordPanel);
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
        exportActionButton.FontWeight = FontWeights.SemiBold;
        exportActionButton.Focusable = false;

        restoreActionButton.Width = 118;
        restoreActionButton.FontWeight = FontWeights.SemiBold;
        restoreActionButton.Focusable = false;
        restoreActionButton.Visibility = Visibility.Collapsed;

        closeButton.IsCancel = true;
        closeButton.Focusable = false;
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
        Content = SoftKeyPopupDesign.Frame(Title, panel, () => { if (!busy) Close(); }, () => { if (!busy) DragMove(); },
            SoftKeyPopupDesign.TitleIcon(KeyboardWindow.BackupMenuIcon));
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
            exportPasswordField.SetRevealed(false);
            exportConfirmField.SetRevealed(false);
            restorePasswordField.SetRevealed(false);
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
                if (!string.IsNullOrEmpty(path)) await ExportToPath(path, parts);
            }
            finally
            {
                revokeExportAuthorization?.Invoke();
            }
        };
        restoreActionButton.Click += async (_, _) => await RestoreSelectedAsync();
        retrySignIn.Click += async (_, _) => await RetrySignInAsync();

        RefreshCurrentSummaries();
        RefreshRestoreRowsFromSelected();
        OnExportPasswordChanged();
        OnExportSelectionChanged();
        OnRestoreSelectionChanged();
        RefreshFooterAndCounts();
        if (interruptedRestore != null) tabs.SelectedIndex = 1;
    }

    public bool FocusPasswordInput() =>
        CanType && (activePasswordField.ActiveControl.IsKeyboardFocusWithin || (Activate() && activePasswordField.ActiveControl.Focus()));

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
                if (selected.AvailableParts.HasFlag(part) && row.Check.IsChecked == true) parts |= part;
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
        if (exportPasswordField.Revealed) exportPasswordField.PlainBox.Text = password ?? "";
        if (exportConfirmField.Revealed) exportConfirmField.PlainBox.Text = confirmation ?? "";
        OnExportPasswordChanged();
    }

    internal void SetRestorePassword(string password)
    {
        restorePasswordBox.Password = password ?? "";
        if (restorePasswordField.Revealed) restorePasswordField.PlainBox.Text = password ?? "";
    }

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
        if (!ValidateExportPassword(out string err))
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
            return await ExportToPath(path, parts);
        }
        finally
        {
            revokeExportAuthorization?.Invoke();
        }
    }

    internal async Task<bool> ExportToPath(string path, ProfileBackupParts? partsOverride = null, string passwordOverride = null)
    {
        var parts = partsOverride ?? SelectedExportParts;
        if (parts == ProfileBackupParts.None)
        {
            ShowFailure("Markera minst en del att säkerhetskopiera.");
            return false;
        }
        if (passwordOverride == null && !ValidateExportPassword(out string err))
        {
            ShowFailure(err);
            return false;
        }
        using var secret = passwordOverride != null ? ToSecureString(passwordOverride) : exportPasswordBox.SecurePassword;
        try
        {
            SetBusy(true);
            try { await exportProfile(path, parts, secret); }
            finally { SetBusy(false); }
            if (passwordOverride == null)
            {
                exportPasswordField.Clear();
                exportConfirmField.Clear();
                OnExportPasswordChanged();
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
        catch (InvalidDataException ex)
        {
            ShowFailure(ex.Message);
            return false;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or CryptographicException)
        {
            ShowFailure("Säkerhetskopian kunde inte sparas.");
            return false;
        }
    }

    internal void LoadFromPath(string path)
        => LoadSelection(() => ProfileBackup.Read(path), Path.GetFileName(path), path);

    internal void LoadRecoveryPoint(ProfileBackup profile, string timeLabel)
    {
        LoadSelection(() => profile, $"Återställningspunkt · {timeLabel}", null);
        // A desktop recovery should not change Windows startup unless explicitly requested.
        SetRestoreChecked(ProfileBackupParts.StartupAndEdge, false);
    }

    void LoadSelection(Func<ProfileBackup> read, string label, string path)
    {
        restorePasswordField.Clear();
        selected = null;
        selectedFileText.ToolTip = null;
        selectedFileText.TextWrapping = path == null ? TextWrapping.Wrap : TextWrapping.NoWrap;
        restoreResult = null;
        RenderSignInResult();
        tabs.SelectedIndex = 1;
        try
        {
            selected = read();
            selectedFileText.Text = label;
            selectedFileText.ToolTip = path;
            int availableCount = CountFlags(selected.AvailableParts);
            selectedFileSubtitle.Text = selected.IsLocked ? $"Krypterad kopia · {availableCount} delar" : $"Innehåller {availableCount} av {CategoryDefinitions.Length} delar · Kontrollerad fil";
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
        bool needsPassword = selected.IsLocked || parts.HasFlag(ProfileBackupParts.SavedTexts);
        if (needsPassword)
        {
            using var currentSecret = restorePasswordBox.SecurePassword;
            if (currentSecret.Length == 0)
            {
                ShowFailure("Ange kopians lösenord för att återställa valda delar.");
                SetActivePasswordField(restorePasswordField);
                FocusPasswordInput();
                return false;
            }
        }

        SetBusy(true);
        ClearError();
        restoreResult = null;
        RenderSignInResult();
        var cover = new ProfileRestoreProgressWindow(this, parts);
        activeCover = cover;
        using var restoreSecret = needsPassword ? restorePasswordBox.SecurePassword : null;
        try
        {
            cover.Show();
            await Dispatcher.Yield(DispatcherPriority.Background);
            var source = selected;
            var verified = source.IsLocked ? await Task.Run(() => source.Unlock(restoreSecret)) : source;
            restoreResult = await applyRestoreAsync(verified, parts, restoreSecret, cover);
        }
        catch (JsonException)
        {
            ShowFailure("Kopian kunde inte läsas.");
        }
        catch (CryptographicException)
        {
            ShowFailure("Fel lösenord eller skadad säkerhetskopia. Kontrollera lösenordet och filen.");
        }
        catch (OperationCanceledException)
        {
            ShowFailure("Återställningen avbröts. Kontrollera startvalen i Windows innan du försöker igen.");
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or SecurityException)
        {
            ShowFailure("Windows kunde inte bekräfta ändringen. Kontrollera startvalen och försök igen.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or InvalidDataException)
        {
            ShowFailure(string.IsNullOrWhiteSpace(ex.Message) ? "Återställningen kunde inte slutföras." : ex.Message);
        }
        finally
        {
            try { await cover.FinishAsync(); }
            finally
            {
                activeCover = null;
                SetBusy(false);
            }
        }

        if (restoreResult != null)
        {
            restorePasswordField.Clear();
            RefreshCurrentSummaries();
            ShowRestoreResult();
        }
        return restoreResult is { HasPendingSignIn: false };
    }

    internal async Task<bool> RetrySignInAsync()
    {
        if (busy || restoreResult is not { HasPendingSignIn: true }) return false;
        SetBusy(true);
        ClearError();
        signInResultSummary.Text = "Bekräfta i Windows om du får frågan.";
        status.Text = "Kontrollerar Windows-inloggningen…";
        try { restoreResult = await restoreResult.VerifySignInAsync(); }
        finally { SetBusy(false); }
        ShowRestoreResult();
        return !restoreResult.HasPendingSignIn;
    }

    void ShowRestoreResult()
    {
        RenderSignInResult();
        if (restoreResult.HasPendingSignIn)
        {
            status.Foreground = SoftKeyPopupDesign.ErrorText;
            status.FontWeight = FontWeights.Medium;
            status.Text = "Skrivbordet är återställt. Inloggningen behöver bekräftas.";
            signInResultCard.BringIntoView();
        }
        else
        {
            if (interruptedRestoreCard != null) interruptedRestoreCard.Visibility = Visibility.Collapsed;
            ShowSuccess(restoreResult.Summary);
        }
    }

    void RenderSignInResult()
    {
        signInResultCard.Visibility = restoreResult is { SignInSteps.Count: > 0 } ? Visibility.Visible : Visibility.Collapsed;
        signInResults.Children.Clear();
        if (signInResultCard.Visibility == Visibility.Collapsed) return;

        int pendingCount = restoreResult.SignInSteps.Count(step => !step.Confirmed);
        bool pending = pendingCount > 0;
        signInResultCard.BorderBrush = pending ? SignInPendingBorder : SoftKeyPopupDesign.CardBorder;
        signInHeaderTile.Background = pending ? SoftKeyPopupDesign.ErrorSurface : ValidChipBg;
        signInHeaderIcon.Data = Geometry.Parse(pending ? ShieldLockGlyph : ShieldCheckGlyph);
        signInHeaderIcon.Stroke = pending ? SoftKeyPopupDesign.ErrorText : ValidChipText;

        signInHeaderPill.Background = pending ? SoftKeyPopupDesign.ErrorSurface : ValidChipBg;
        signInHeaderPill.BorderBrush = pending ? SoftKeyPopupDesign.ErrorBorder : ValidChipBorder;
        signInHeaderPillCheck.Visibility = pending ? Visibility.Collapsed : Visibility.Visible;
        signInHeaderPillText.Text = pending ? $"{pendingCount} kvar" : "Klar";
        signInHeaderPillText.Foreground = pending ? SoftKeyPopupDesign.ErrorText : ValidChipText;

        signInResultSummary.Text = pending
            ? "Skrivbordet är återställt. Bekräfta delarna nedan."
            : "Alla valda inloggningsinställningar är bekräftade av Windows.";
        signInCardFooter.Visibility = retrySignIn.Visibility = pending ? Visibility.Visible : Visibility.Collapsed;

        int count = restoreResult.SignInSteps.Count;
        for (int i = 0; i < count; i++)
        {
            var step = restoreResult.SignInSteps[i];
            string glyph = step.Part == ProfileBackupParts.Autoclick
                ? AutoclickGlyph
                : step.Label.Contains("DragKey", StringComparison.OrdinalIgnoreCase)
                    ? DragKeySizeGlyph
                    : KeyboardGlyph;

            var rowIcon = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(glyph), Stroke = SoftKeyPopupDesign.Accent, StrokeThickness = 1.55,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round, Width = 16, Height = 16, Stretch = Stretch.Uniform,
                VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false
            };
            DockPanel.SetDock(rowIcon, Dock.Left);

            var statusLabel = new TextBlock
            {
                Text = step.Confirmed ? "Bekräftad" : "Ej bekräftad",
                FontSize = 11.5, FontWeight = FontWeights.SemiBold,
                Foreground = step.Confirmed ? ValidChipText : SoftKeyPopupDesign.ErrorText,
                VerticalAlignment = VerticalAlignment.Center
            };
            UIElement pillContent = statusLabel;
            if (step.Confirmed)
            {
                var checkIcon = new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse(SmallCheckGlyph), Stroke = ValidChipText, StrokeThickness = 1.8,
                    StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                    StrokeLineJoin = PenLineJoin.Round, Width = 10, Height = 10, Stretch = Stretch.Uniform,
                    VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0),
                    IsHitTestVisible = false
                };
                pillContent = new StackPanel
                {
                    Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center,
                    Children = { checkIcon, statusLabel }
                };
            }
            var statusPill = new Border
            {
                Background = step.Confirmed ? ValidChipBg : SoftKeyPopupDesign.ErrorSurface,
                BorderBrush = step.Confirmed ? ValidChipBorder : SoftKeyPopupDesign.ErrorBorder,
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10),
                Padding = new Thickness(9, 2.5, 9, 2.5), VerticalAlignment = VerticalAlignment.Center,
                Child = pillContent
            };
            DockPanel.SetDock(statusPill, Dock.Right);

            var labelText = new TextBlock
            {
                Text = step.Label, FontSize = 12.5, FontWeight = FontWeights.Medium,
                Foreground = SoftKeyPopupDesign.PrimaryText, VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(10, 0, 10, 0)
            };

            signInResults.Children.Add(new Border
            {
                Background = SignInRowBg, BorderBrush = SignInRowBorder, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9), Padding = new Thickness(12, 9, 12, 9), MinHeight = 42,
                Margin = new Thickness(0, 0, 0, i < count - 1 ? 7 : 0),
                Child = new DockPanel { Children = { rowIcon, statusPill, labelText } }
            });
        }
    }

    StackPanel BuildExportPage(out Border secretsCard, out Border passwordPanel)
    {
        var header = new DockPanel { Margin = new Thickness(2, 0, 0, 8) };
        var pill = CreatePill(exportCountPillText, new Thickness(8, 0, 0, 0));
        DockPanel.SetDock(pill, Dock.Right);
        header.Children.Add(pill);
        header.Children.Add(new TextBlock
        {
            Text = "Innehåll",
            FontSize = 13.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center
        });

        secretsCard = null;
        passwordPanel = BuildExportPasswordPanel();
        var stack = new StackPanel { Children = { header } };
        foreach (var (part, title, glyph) in CategoryDefinitions)
        {
            bool defaultChecked = ProfileBackupParts.DefaultExport.HasFlag(part);
            bool isSecrets = part == ProfileBackupParts.SavedTexts;
            var row = CreateCategoryRow(part, title, glyph, defaultChecked, frameless: isSecrets);
            row.Check.Checked += (_, _) => OnExportSelectionChanged();
            row.Check.Unchecked += (_, _) => OnExportSelectionChanged();
            exportRows.Add(part, row);
            if (isSecrets)
            {
                secretsCard = WrapSecretsCard(row.Check, defaultChecked);
                stack.Children.Add(secretsCard);
            }
            else stack.Children.Add(row.Check);
        }
        passwordPanel.CornerRadius = new CornerRadius(SoftKeyPopupDesign.CardCornerRadius);
        passwordPanel.BorderThickness = new Thickness(1);
        stack.Children.Add(passwordPanel);
        return stack;
    }

    StackPanel BuildRestorePage(out Border secretsCard, out Border passwordPanel)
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

        secretsCard = null;
        passwordPanel = BuildRestorePasswordPanel();
        retrySignIn.MinWidth = 112;
        retrySignIn.Width = double.NaN;
        retrySignIn.Padding = new Thickness(16, 3, 16, 3);
        retrySignIn.Margin = new Thickness(0);
        AutomationProperties.SetLiveSetting(signInResultSummary, AutomationLiveSetting.Polite);

        signInHeaderIcon = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse(ShieldLockGlyph), Stroke = SoftKeyPopupDesign.ErrorText, StrokeThickness = 1.65,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round, Width = 18, Height = 18, Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };
        signInHeaderTile = new Border
        {
            Width = 40, Height = 40, CornerRadius = new CornerRadius(10),
            Background = SoftKeyPopupDesign.ErrorSurface, Margin = new Thickness(0, 0, 12, 0),
            VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false, Child = signInHeaderIcon
        };
        DockPanel.SetDock(signInHeaderTile, Dock.Left);

        signInHeaderPillCheck = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse(SmallCheckGlyph), Stroke = ValidChipText, StrokeThickness = 1.8,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round, Width = 10, Height = 10, Stretch = Stretch.Uniform,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0),
            Visibility = Visibility.Collapsed, IsHitTestVisible = false
        };
        signInHeaderPillText = new TextBlock
        {
            FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.ErrorText,
            VerticalAlignment = VerticalAlignment.Center
        };
        signInHeaderPill = new Border
        {
            CornerRadius = new CornerRadius(11), BorderThickness = new Thickness(1),
            Padding = new Thickness(9, 3, 9, 3), VerticalAlignment = VerticalAlignment.Top,
            Background = SoftKeyPopupDesign.ErrorSurface, BorderBrush = SoftKeyPopupDesign.ErrorBorder,
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center,
                Children = { signInHeaderPillCheck, signInHeaderPillText }
            }
        };
        DockPanel.SetDock(signInHeaderPill, Dock.Right);

        var signInHeaderRow = new DockPanel
        {
            Margin = new Thickness(0, 0, 0, 14),
            Children =
            {
                signInHeaderTile,
                signInHeaderPill,
                new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0),
                    Children =
                    {
                        new TextBlock
                        {
                            Text = "Windows-inloggning", FontSize = 14, FontWeight = FontWeights.SemiBold,
                            Foreground = SoftKeyPopupDesign.PrimaryText
                        },
                        signInResultSummary
                    }
                }
            }
        };

        DockPanel.SetDock(retrySignIn, Dock.Right);
        signInCardFooter = new Border
        {
            BorderBrush = SignInDividerBrush, BorderThickness = new Thickness(0, 1, 0, 0),
            Margin = new Thickness(0, 14, 0, 0), Padding = new Thickness(0, 12, 0, 0),
            Child = new DockPanel
            {
                Children =
                {
                    retrySignIn,
                    new TextBlock
                    {
                        Text = "Provar bara de delar som saknar bekräftelse.",
                        FontSize = 11.5, Foreground = MutedTextBrush,
                        VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(0, 0, 10, 0)
                    }
                }
            }
        };

        signInResultCard = new Border
        {
            Background = SoftKeyPopupDesign.CardSurface, BorderBrush = SignInPendingBorder,
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12),
            Padding = new Thickness(16, 15, 16, 15), Margin = new Thickness(0, 0, 0, 12),
            Visibility = Visibility.Collapsed,
            Child = new StackPanel { Children = { signInHeaderRow, signInResults, signInCardFooter } }
        };
        var stack = new StackPanel();
        if (interruptedRestore != null)
        {
            interruptedRestoreCard = new Border
            {
                Background = SoftKeyPopupDesign.CardSurface, BorderBrush = SignInPendingBorder,
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12),
                Padding = new Thickness(16, 12, 16, 12), Margin = new Thickness(0, 0, 0, 12),
                Child = new StackPanel
                {
                    Children =
                    {
                        new TextBlock { Text = "Påbörjad återställning", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 5) },
                        new TextBlock { Text = interruptedRestore, Foreground = MutedTextBrush, TextWrapping = TextWrapping.Wrap }
                    }
                }
            };
            stack.Children.Add(interruptedRestoreCard);
        }
        stack.Children.Add(fileCard);
        stack.Children.Add(signInResultCard);
        stack.Children.Add(header);
        foreach (var (part, title, glyph) in CategoryDefinitions)
        {
            bool isSecrets = part == ProfileBackupParts.SavedTexts;
            var row = CreateCategoryRow(part, title, glyph, defaultChecked: false, frameless: isSecrets);
            row.Check.Checked += (_, _) => OnRestoreSelectionChanged();
            row.Check.Unchecked += (_, _) => OnRestoreSelectionChanged();
            restoreRows.Add(part, row);
            if (isSecrets)
            {
                secretsCard = WrapSecretsCard(row.Check, expanded: false);
                stack.Children.Add(secretsCard);
            }
            else stack.Children.Add(row.Check);
        }
        passwordPanel.CornerRadius = new CornerRadius(SoftKeyPopupDesign.CardCornerRadius);
        passwordPanel.BorderThickness = new Thickness(1);
        stack.Children.Add(passwordPanel);
        return stack;
    }

    static Border WrapSecretsCard(CheckBox headerCheck, bool expanded)
    {
        headerCheck.Margin = new Thickness(0);
        var card = new Border
        {
            Background = SoftKeyPopupDesign.CardSurface,
            BorderBrush = expanded ? SoftKeyPopupDesign.ActionBorder : SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(SoftKeyPopupDesign.CardCornerRadius),
            Margin = new Thickness(0, 0, 0, 7),
            ClipToBounds = true,
            SnapsToDevicePixels = true,
            Child = headerCheck
        };
        headerCheck.MouseEnter += (_, _) =>
        {
            if (headerCheck.IsEnabled)
                SoftKeyHoverTransition.Apply(card, Border.BorderBrushProperty, SoftKeyPopupDesign.CardHoverBorder);
        };
        headerCheck.MouseLeave += (_, _) =>
        {
            Brush target = headerCheck.IsEnabled && headerCheck.IsChecked == true
                ? SoftKeyPopupDesign.ActionBorder : SoftKeyPopupDesign.CardBorder;
            SoftKeyHoverTransition.Apply(card, Border.BorderBrushProperty, target);
        };
        return card;
    }

    Border BuildExportPasswordPanel()
    {
        var chips = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 8, 0, 5),
            Children =
            {
                exportLengthChip.Card,
                new FrameworkElement { Width = 8 },
                exportMatchChip.Card
            }
        };

        var content = new StackPanel();
        content.Children.Add(SoftKeySettingsDesign.Heading("Skydda kopian"));
        exportPasswordField.Shell.Margin = new Thickness(0, 0, 0, 8);
        content.Children.Add(exportPasswordField.Shell);
        content.Children.Add(exportConfirmField.Shell);
        content.Children.Add(chips);
        content.Children.Add(new TextBlock
        {
            Text = "Spara lösenordet. Du behöver det för att återställa kopian.",
            FontSize = 11.5,
            Foreground = MutedTextBrush,
            TextWrapping = TextWrapping.Wrap
        });

        return new Border
        {
            Background = SubPanelSurfaceBrush,
            BorderBrush = SoftDividerBrush,
            BorderThickness = new Thickness(0, 1, 0, 0),
            CornerRadius = new CornerRadius(0, 0, 9, 9),
            Padding = new Thickness(14, 12, 14, 12),
            Visibility = Visibility.Collapsed,
            Child = content
        };
    }

    Border BuildRestorePasswordPanel()
    {
        return new Border
        {
            Background = SubPanelSurfaceBrush,
            BorderBrush = SoftDividerBrush,
            BorderThickness = new Thickness(0, 1, 0, 0),
            CornerRadius = new CornerRadius(0, 0, 9, 9),
            Padding = new Thickness(14, 11, 14, 12),
            Visibility = Visibility.Collapsed,
            Child = BuildLabeledPasswordRow("Kopians lösenord", restorePasswordField, marginBottom: 0)
        };
    }

    static UIElement BuildLabeledPasswordRow(string label, PasswordFieldShell field, double marginBottom)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 0, 0, marginBottom) };
        panel.Children.Add(new TextBlock
        {
            Text = label,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.PrimaryText,
            Margin = new Thickness(1, 0, 0, 5)
        });
        panel.Children.Add(field.Shell);
        return panel;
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
            ? $"{secretCountLabel}."
            : "Ta med sparade uppgifter i kopian.";
        secretRow.BadgeText.Text = "Valfritt";
        secretRow.Badge.Visibility = Visibility.Visible;
    }

    void RefreshRestoreRowsFromSelected()
    {
        var available = selected?.AvailableParts ?? ProfileBackupParts.None;
        foreach (var (part, row) in restoreRows)
        {
            bool hasPart = selected != null && available.HasFlag(part);
            row.Check.IsEnabled = hasPart && !busy;
            row.Check.IsChecked = hasPart;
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

            if (selected.IsLocked)
            {
                row.Detail.Text = "Krypterad i kopian.";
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
                        DragKeyPlacement.Bottom => "Dockad nedanför",
                        DragKeyPlacement.Floating => "Fristående DragKey",
                        _ => "Toppdockad"
                    };
                    row.Detail.Text = $"Text {kb.KeyFontSizePercent} % · {dock} (tillämpas direkt på tangentbordet)";
                    break;
                case ProfileBackupParts.StartupAndEdge when selected.Startup is { } st:
                    int startCount = (st.Choices.Login ? 1 : 0) + (st.Choices.Automatic ? 1 : 0) + (st.Choices.AfterUnlock ? 1 : 0);
                    string edgeText = st.EdgeLaunch.Enabled
                        ? $"Kantstart {st.EdgeLaunch.Settings.SizePercent} %, ljud {(st.EdgeLaunch.Settings.PlayStartupSound ? "på" : "av")}"
                        : "Kantstart av";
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
        OnRestoreSelectionChanged();
    }

    void OnExportSelectionChanged()
    {
        bool expanded = SelectedExportParts != ProfileBackupParts.None;
        if (exportPasswordPanel != null)
            exportPasswordPanel.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
        if (exportSecretsCard != null)
            exportSecretsCard.BorderBrush = SelectedExportParts.HasFlag(ProfileBackupParts.SavedTexts) ? SoftKeyPopupDesign.ActionBorder : SoftKeyPopupDesign.CardBorder;
        UpdatePasswordFocusState();
        RefreshFooterAndCounts();
    }

    void OnRestoreSelectionChanged()
    {
        bool showUnlock = selected?.IsLocked == true || selected?.EncryptedSavedTexts != null
            && restoreRows[ProfileBackupParts.SavedTexts].Check.IsEnabled
            && restoreRows[ProfileBackupParts.SavedTexts].Check.IsChecked == true;
        if (restorePasswordPanel != null)
            restorePasswordPanel.Visibility = showUnlock ? Visibility.Visible : Visibility.Collapsed;
        if (restoreSecretsCard != null)
        {
            bool highlighted = restoreRows[ProfileBackupParts.SavedTexts].Check.IsEnabled
                && restoreRows[ProfileBackupParts.SavedTexts].Check.IsChecked == true;
            restoreSecretsCard.BorderBrush = highlighted ? SoftKeyPopupDesign.ActionBorder : SoftKeyPopupDesign.CardBorder;
        }
        UpdatePasswordFocusState();
        RefreshFooterAndCounts();
    }

    void OnExportPasswordChanged()
    {
        if (exportLengthChip == null || exportMatchChip == null) return;
        using var first = exportPasswordBox.SecurePassword;
        using var second = exportConfirmBox.SecurePassword;
        bool longEnough = first.Length >= EncryptedSavedTextsPayload.MinPasswordLength;
        ApplyChipState(exportLengthChip, longEnough ? ValidChipBg : IdleChipBg,
            longEnough ? ValidChipBorder : IdleChipBorder,
            longEnough ? ValidChipText : IdleChipText,
            longEnough ? SmallCheckGlyph : SmallDotGlyph,
            $"Minst {EncryptedSavedTextsPayload.MinPasswordLength} tecken");

        if (second.Length == 0)
        {
            ApplyChipState(exportMatchChip, IdleChipBg, IdleChipBorder, IdleChipText, SmallDotGlyph, "Bekräftelse saknas");
        }
        else if (SecurePasswordsEqual(first, second))
        {
            ApplyChipState(exportMatchChip, ValidChipBg, ValidChipBorder, ValidChipText, SmallCheckGlyph, "Lösenorden matchar");
        }
        else
        {
            ApplyChipState(exportMatchChip, SoftKeyPopupDesign.ErrorSurface, SoftKeyPopupDesign.ErrorBorder,
                SoftKeyPopupDesign.ErrorText, SmallCrossGlyph, "Lösenorden matchar inte");
        }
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
        retrySignIn.IsEnabled = !busy;
        retrySignIn.Opacity = busy ? 0.55 : 1.0;

        if (!busy && errorCard.Visibility != Visibility.Visible)
        {
            status.Foreground = SoftKeyPopupDesign.SecondaryText;
            status.FontWeight = FontWeights.Normal;
            status.Text = tabs.SelectedIndex == 0
                ? (exportCount > 0 ? "Hela kopian skyddas med lösenord" : "Markera minst en del")
                : (selected == null ? "Välj en säkerhetskopia att läsa in"
                    : restoreCount > 0 ? "Redo att återställa valda delar direkt" : "Markera minst en del");
        }
    }

    bool ValidateExportPassword(out string message)
    {
        message = null;
        using var first = exportPasswordBox.SecurePassword;
        if (first.Length < EncryptedSavedTextsPayload.MinPasswordLength)
        {
            message = $"Ange ett lösenord med minst {EncryptedSavedTextsPayload.MinPasswordLength} tecken för att kryptera hela kopian.";
            SetActivePasswordField(exportPasswordField);
            FocusPasswordInput();
            return false;
        }
        using var second = exportConfirmBox.SecurePassword;
        if (!SecurePasswordsEqual(first, second))
        {
            message = "Lösenorden stämmer inte överens.";
            SetActivePasswordField(exportConfirmField);
            FocusPasswordInput();
            return false;
        }
        return true;
    }

    void ClearPasswords()
    {
        exportPasswordField.Clear();
        exportConfirmField.Clear();
        restorePasswordField.Clear();
        OnExportPasswordChanged();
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

    void SetActivePasswordField(PasswordFieldShell field)
    {
        activePasswordField = field;
        RefreshPasswordFieldVisuals();
        InputAvailabilityChanged?.Invoke();
    }

    void RefreshPasswordFieldVisuals()
    {
        exportPasswordField?.SetFocusedVisual(activePasswordField == exportPasswordField);
        exportConfirmField?.SetFocusedVisual(activePasswordField == exportConfirmField);
        restorePasswordField?.SetFocusedVisual(activePasswordField == restorePasswordField);
    }

    void UpdatePasswordFocusState()
    {
        if (tabs.SelectedIndex == 0 && exportPasswordPanel?.Visibility == Visibility.Visible)
        {
            if (activePasswordField != exportPasswordField && activePasswordField != exportConfirmField)
                activePasswordField = exportPasswordField;
        }
        else if (tabs.SelectedIndex == 1 && restorePasswordPanel?.Visibility == Visibility.Visible)
        {
            activePasswordField = restorePasswordField;
        }
        else
        {
            activePasswordField = null;
        }
        RefreshPasswordFieldVisuals();
        InputAvailabilityChanged?.Invoke();
    }

    void SetBusy(bool value)
    {
        busy = value;
        tabs.IsEnabled = browseButton.IsEnabled = closeButton.IsEnabled = !value;
        closeButton.Opacity = value ? 0.55 : 1.0;
        exportRevealButton.IsEnabled = restoreRevealButton.IsEnabled = !value;
        exportPasswordBox.IsEnabled = exportConfirmBox.IsEnabled = restorePasswordBox.IsEnabled = !value;
        exportPasswordField.PlainBox.IsEnabled = exportConfirmField.PlainBox.IsEnabled = restorePasswordField.PlainBox.IsEnabled = !value;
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
        status.Visibility = Visibility.Visible;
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
        status.Visibility = Visibility.Collapsed;
        status.Text = "";
        errorText.Text = message;
        errorCard.Visibility = Visibility.Visible;
        errorCard.BringIntoView();
    }

    static CategoryRow CreateCategoryRow(ProfileBackupParts part, string title, string glyphOutline, bool defaultChecked, bool frameless = false)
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
            Template = frameless ? ExpandedCardHeaderTemplate : SquareCardCheckTemplate,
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

    PasswordFieldShell CreatePasswordField(string accessibleName, string placeholderText, string leftGlyphData,
        bool withRevealToggle, Action onChanged)
    {
        var secret = new PasswordBox
        {
            MaxLength = 256,
            FontSize = 13,
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent,
            Foreground = SoftKeyPopupDesign.PrimaryText,
            CaretBrush = SoftKeyPopupDesign.PrimaryText,
            VerticalContentAlignment = VerticalAlignment.Center,
            Padding = new Thickness(0, 0, 4, 0)
        };
        var plain = new TextBox
        {
            IsUndoEnabled = false,
            MaxLength = 256,
            FontSize = 13,
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent,
            Foreground = SoftKeyPopupDesign.PrimaryText,
            CaretBrush = SoftKeyPopupDesign.PrimaryText,
            VerticalContentAlignment = VerticalAlignment.Center,
            Padding = new Thickness(0, 0, 4, 0),
            Visibility = Visibility.Collapsed
        };
        AutomationProperties.SetName(secret, accessibleName);
        AutomationProperties.SetName(plain, accessibleName);

        var placeholder = new TextBlock
        {
            Text = placeholderText,
            FontSize = 12,
            Foreground = PlaceholderTextBrush,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };
        var leftIcon = CreateGlyph(leftGlyphData, 16, InactiveGlyphBrush, 1.55);
        leftIcon.Margin = new Thickness(12, 0, 9, 0);
        leftIcon.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(leftIcon, Dock.Left);

        Button revealButton = null;
        System.Windows.Shapes.Path revealIcon = null;
        TextBlock revealLabel = null;
        var inner = new DockPanel();
        inner.Children.Add(leftIcon);

        if (withRevealToggle)
        {
            revealIcon = CreateGlyph(EyeGlyph, 14, SoftKeyPopupDesign.SecondaryText, 1.45);
            revealLabel = new TextBlock
            {
                Text = "Visa",
                FontSize = 11,
                FontWeight = FontWeights.Medium,
                Foreground = SoftKeyPopupDesign.SecondaryText,
                Margin = new Thickness(5, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            revealButton = new Button
            {
                Background = SubPanelSurfaceBrush,
                BorderBrush = SoftKeyPopupDesign.CardBorder,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(9, 4, 9, 4),
                Margin = new Thickness(8, 5, 6, 5),
                Focusable = false,
                ToolTip = "Visa lösenord",
                Template = InlineToggleTemplate,
                Content = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Children = { revealIcon, revealLabel }
                }
            };
            AutomationProperties.SetName(revealButton, "Visa lösenord");
            revealButton.MouseEnter += (_, _) =>
            {
                if (!revealButton.IsEnabled) return;
                SoftKeyHoverTransition.Apply(revealButton, Control.BackgroundProperty, SoftKeyPopupDesign.ActionSurface);
                SoftKeyHoverTransition.Apply(revealButton, Control.BorderBrushProperty, SoftKeyPopupDesign.ActionBorder);
            };
            revealButton.MouseLeave += (_, _) =>
            {
                SoftKeyHoverTransition.Apply(revealButton, Control.BackgroundProperty, SubPanelSurfaceBrush);
                SoftKeyHoverTransition.Apply(revealButton, Control.BorderBrushProperty, SoftKeyPopupDesign.CardBorder);
            };
            DockPanel.SetDock(revealButton, Dock.Right);
            inner.Children.Add(revealButton);
        }

        var inputHost = new Grid { Margin = new Thickness(0, 0, withRevealToggle ? 0 : 10, 0) };
        inputHost.Children.Add(placeholder);
        inputHost.Children.Add(secret);
        inputHost.Children.Add(plain);
        inner.Children.Add(inputHost);

        var shell = new Border
        {
            Height = 38,
            Background = SoftKeyPopupDesign.CardSurface,
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            SnapsToDevicePixels = true,
            Child = inner
        };

        var field = new PasswordFieldShell
        {
            Shell = shell,
            SecretBox = secret,
            PlainBox = plain,
            Placeholder = placeholder,
            LeftIcon = leftIcon,
            RevealButton = revealButton,
            RevealIcon = revealIcon,
            RevealLabel = revealLabel
        };

        void FocusSelf()
        {
            SetActivePasswordField(field);
            field.ActiveControl.Focus();
        }
        shell.MouseLeftButtonDown += (_, e) =>
        {
            if (revealButton != null && (e.OriginalSource == revealButton
                || (e.OriginalSource is DependencyObject dep && IsDescendantOf(dep, revealButton))))
                return;
            FocusSelf();
        };
        secret.GotKeyboardFocus += (_, _) => SetActivePasswordField(field);
        plain.GotKeyboardFocus += (_, _) => SetActivePasswordField(field);
        secret.PreviewMouseLeftButtonDown += (_, _) => SetActivePasswordField(field);
        plain.PreviewMouseLeftButtonDown += (_, _) => SetActivePasswordField(field);

        secret.PasswordChanged += (_, _) =>
        {
            if (field.Syncing) return;
            field.Syncing = true;
            try
            {
                if (field.Revealed && plain.Text != secret.Password) plain.Text = secret.Password;
                using var current = secret.SecurePassword;
                placeholder.Visibility = current.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            finally { field.Syncing = false; }
            onChanged?.Invoke();
        };
        plain.TextChanged += (_, _) =>
        {
            if (field.Syncing) return;
            field.Syncing = true;
            try
            {
                if (secret.Password != plain.Text) secret.Password = plain.Text;
                placeholder.Visibility = plain.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            finally { field.Syncing = false; }
            onChanged?.Invoke();
        };

        return field;
    }

    static bool IsDescendantOf(DependencyObject node, DependencyObject ancestor)
    {
        for (var current = node; current != null; current = VisualTreeHelper.GetParent(current))
            if (current == ancestor) return true;
        return false;
    }

    static StatusChip CreateStatusChip(string text)
    {
        var icon = CreateGlyph(SmallDotGlyph, 12, IdleChipText, 1.8);
        var label = new TextBlock
        {
            Text = text,
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = IdleChipText,
            Margin = new Thickness(5, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        var card = new Border
        {
            Background = IdleChipBg,
            BorderBrush = IdleChipBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8, 3, 9, 3),
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children = { icon, label }
            }
        };
        return new StatusChip { Card = card, Icon = icon, Label = label };
    }

    static void ApplyChipState(StatusChip chip, Brush bg, Brush border, Brush fg, string glyphData, string text)
    {
        chip.Card.Background = bg;
        chip.Card.BorderBrush = border;
        chip.Icon.Data = Geometry.Parse(glyphData);
        chip.Icon.Stroke = fg;
        chip.Label.Foreground = fg;
        chip.Label.Text = text;
    }

    static ControlTemplate CreateInlineToggleTemplate()
    {
        var template = new ControlTemplate(typeof(Button));
        Binding TemplateBinding(string path) => new(path)
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
        };
        var root = new FrameworkElementFactory(typeof(Border));
        root.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
        root.SetValue(UIElement.SnapsToDevicePixelsProperty, true);
        root.SetBinding(Border.BackgroundProperty, TemplateBinding("Background"));
        root.SetBinding(Border.BorderBrushProperty, TemplateBinding("BorderBrush"));
        root.SetBinding(Border.BorderThicknessProperty, TemplateBinding("BorderThickness"));
        root.SetBinding(Border.PaddingProperty, TemplateBinding("Padding"));
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        content.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        content.SetBinding(ContentPresenter.ContentProperty, TemplateBinding("Content"));
        root.AppendChild(content);
        template.VisualTree = root;
        return template;
    }

    static ControlTemplate CreateSquareCardCheckTemplate(bool frameless)
    {
        var template = new ControlTemplate(typeof(CheckBox));
        Binding TemplateBinding(string path) => new(path)
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
        };

        var root = new FrameworkElementFactory(typeof(Border), "CardRoot");
        root.SetValue(SoftKeyHoverTransition.BackgroundProperty, SoftKeyPopupDesign.CardSurface);
        root.SetValue(SoftKeyHoverTransition.BorderBrushProperty, frameless ? Brushes.Transparent : SoftKeyPopupDesign.CardBorder);
        root.SetValue(Border.BorderThicknessProperty, new Thickness(frameless ? 0 : 1));
        root.SetValue(Border.CornerRadiusProperty, new CornerRadius(frameless ? SoftKeyPopupDesign.CardCornerRadius - 1 : SoftKeyPopupDesign.CardCornerRadius));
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
