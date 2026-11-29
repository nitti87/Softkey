using System;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using Microsoft.Win32;

partial class KeyboardWindow
{
    Window profileBackupWindow;
    bool profileFilePickerOpen;

    void OpenProfileBackup()
    {
        if (secureMode || desktopSessionSuspended || profileBackupWindow != null || !ReleaseHeldModifiers()) return;
        var window = new Window { Title = "Säkerhetskopia", Owner = this, Topmost = cfg.AlwaysOnTop, ShowInTaskbar = false };
        profileBackupWindow = window;
        SoftKeyPopupDesign.ConfigureWindow(window);
        window.SourceInitialized += (_, _) => Native.NoActivate(new WindowInteropHelper(window).Handle);
        var message = new TextBlock
        {
            Text = "Flytta din ordlista och dina skrivbordsinställningar. Sparade lösenord, e-postadresser och telefonnummer hanteras separat.",
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8)
        };
        var summary = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 9, 0, 7) };
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
        AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
        var export = BackupAction("Spara säkerhetskopia");
        var browse = BackupAction("Öppna säkerhetskopia");
        var importWords = BackupAction("Lägg till ord från filen");
        var importSettings = BackupAction("Läs in inställningar vid nästa start");
        var restore = new StackPanel { Visibility = Visibility.Collapsed, Children = { summary, importWords, importSettings } };
        ProfileBackup selected = null;
        var actions = new StackPanel { Children = { message, export, browse, restore, status } };
        var close = SoftKeyButtonDesign.Action("Stäng");
        close.IsCancel = true;
        close.Click += (_, _) => window.Close();
        var scroll = new ScrollViewer { Content = SoftKeySettingsDesign.Card(actions), VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var body = SoftKeyPopupDesign.Sections(SoftKeySettingsDesign.Width, scroll, SoftKeyButtonDesign.Row(close));
        window.Content = SoftKeyPopupDesign.Frame(window.Title, body, window.Close, () => window.DragMove());
        SoftKeySettingsDesign.FitDialog(window, body, scroll, 132, close);
        SoftKeyPopupDesign.KeepResizeInWorkArea(window);

        const string filter = "SoftKey-säkerhetskopia (*.softkey-profile.json)|*.softkey-profile.json";
        export.Click += (_, _) =>
        {
            var picker = new SaveFileDialog
            {
                Filter = filter, DefaultExt = ProfileBackup.Extension, FileName = "SoftKey" + ProfileBackup.Extension,
                OverwritePrompt = true
            };
            if (!ChooseProfileFile(picker, window)) return;
            try
            {
                CaptureWindowPositions();
                new ProfileBackup(1, cfg, words).Write(picker.FileName);
                status.Text = "Säkerhetskopian har sparats.";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            { status.Text = "Säkerhetskopian kunde inte sparas."; }
        };
        browse.Click += (_, _) =>
        {
            var picker = new OpenFileDialog { Filter = filter, CheckFileExists = true };
            if (!ChooseProfileFile(picker, window)) return;
            selected = null;
            restore.Visibility = Visibility.Collapsed;
            try
            {
                selected = ProfileBackup.Read(picker.FileName);
                summary.Text = $"Säkerhetskopian innehåller {selected.Words.Count:N0} ord och skrivbordsinställningar.";
                status.Text = "";
                restore.Visibility = Visibility.Visible;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
            { status.Text = "Filen kunde inte läsas som en SoftKey-säkerhetskopia."; }
        };
        importWords.Click += (_, _) =>
        {
            if (selected == null) return;
            var merged = selected.MergeWords(words);
            int added = merged.Count - words.Count;
            status.Text = UpdateWordList(merged) ? $"{added:N0} ord lades till. Ord som redan fanns behölls."
                : "Ordlistan kunde inte sparas.";
        };
        importSettings.Click += (_, _) =>
        {
            if (selected == null) return;
            status.Text = selected.StageSettings(storage, cfg) ? "Inställningarna läses in nästa gång du öppnar SoftKey."
                : "Inställningarna kunde inte sparas för nästa start.";
        };
        window.Closed += (_, _) => { profileBackupWindow = null; SetMainWindowActionsAvailable(true); };
        SetMainWindowActionsAvailable(false);
        try { window.Show(); }
        catch { profileBackupWindow = null; SetMainWindowActionsAvailable(true); throw; }
    }

    bool ChooseProfileFile(FileDialog picker, Window owner)
    {
        profileFilePickerOpen = true;
        try { return picker.ShowDialog(owner) == true; }
        finally { profileFilePickerOpen = false; }
    }

    static Button BackupAction(string label)
    {
        var button = SoftKeyButtonDesign.Action(label, contentAlignment: HorizontalAlignment.Left);
        button.Width = double.NaN;
        button.Height = 40;
        button.Padding = new Thickness(12, 4, 12, 4);
        button.Margin = new Thickness(0, 0, 0, 6);
        return button;
    }
}
