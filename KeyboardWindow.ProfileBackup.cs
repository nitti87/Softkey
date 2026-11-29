using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;

partial class KeyboardWindow
{
    const string ProfileBackupFilter = "SoftKey-säkerhetskopia (*.softkey-profile.json)|*.softkey-profile.json";
    ProfileBackupWindow profileBackupWindow;
    bool profileFilePickerOpen;

    void OpenProfileBackup()
    {
        if (secureMode || desktopSessionSuspended) return;
        if (profileBackupWindow != null)
        {
            var handle = new WindowInteropHelper(profileBackupWindow).Handle;
            if (cfg.AlwaysOnTop) Native.KeepOnTop(handle);
            else Native.RaiseWithoutActivation(handle);
            return;
        }
        IntPtr previous = Native.ForegroundWindow;
        ClearWordBuffer();
        if (!ReleaseHeldModifiers()) return;

        var window = new ProfileBackupWindow(
            currentWordCount: () => words.Count,
            chooseExportPath: owner =>
            {
                var picker = new SaveFileDialog
                {
                    Filter = ProfileBackupFilter,
                    DefaultExt = ProfileBackup.Extension,
                    FileName = "SoftKey" + ProfileBackup.Extension,
                    OverwritePrompt = true
                };
                return ChooseProfileFile(picker, owner) ? picker.FileName : null;
            },
            chooseImportPath: owner =>
            {
                var picker = new OpenFileDialog { Filter = ProfileBackupFilter, CheckFileExists = true };
                return ChooseProfileFile(picker, owner) ? picker.FileName : null;
            },
            exportProfile: path =>
            {
                CaptureWindowPositions();
                new ProfileBackup(1, cfg, words).Write(path);
            },
            mergeWords: backup =>
            {
                var merged = backup.MergeWords(words);
                int added = merged.Count - words.Count;
                return (UpdateWordList(merged), added);
            },
            stageSettings: backup => backup.StageSettings(storage, cfg))
        {
            Owner = this,
            Topmost = cfg.AlwaysOnTop
        };

        profileBackupWindow = window;
        window.Closed += (_, _) =>
        {
            profileBackupWindow = null;
            SetMainWindowActionsAvailable(true);
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => Native.RestoreForegroundWindow(previous)));
        };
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
}
