using System;
using System.Collections.Generic;
using System.Linq;
using System.Security;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;

partial class KeyboardWindow
{
    const string ProfileBackupFilter = "SoftKey-säkerhetskopia (*.softkey-profile.json)|*.softkey-profile.json";
    ProfileBackupWindow profileBackupWindow;
    bool profileFilePickerOpen;
    bool exportSecretsAuthorized;

    // Testbara anslutningar för Startup och Kantstart så att isolerade tester inte rör Windows-registret.
    internal ISoftKeyStartupService BackupStartupServiceOverride { get; set; }
    internal Func<EdgeLaunchConfiguration> BackupReadEdgeLaunchOverride { get; set; }
    internal Func<EdgeLaunchConfiguration, bool> BackupApplyEdgeLaunchOverride { get; set; }
    internal int BackupStepVisualDelayMs { get; set; } = 120;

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
            readSummary: ReadCurrentBackupSummary,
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
            exportProfile: ExportProfileWithSelection,
            applyRestoreAsync: ApplyProfileBackupLiveAsync,
            authorizeExportAsync: AuthorizeSecretExportAsync,
            revokeExportAuthorization: () => exportSecretsAuthorized = false)
        {
            Owner = this,
            Topmost = cfg.AlwaysOnTop
        };

        profileBackupWindow = window;
        window.InputAvailabilityChanged += RefreshDialogKeys;
        window.Closed += (_, _) =>
        {
            exportSecretsAuthorized = false;
            window.InputAvailabilityChanged -= RefreshDialogKeys;
            profileBackupWindow = null;
            SetMainWindowActionsAvailable(true);
            SuppressCurrentDwell();
            if (!desktopSessionSuspended)
                Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => Native.RestoreForegroundWindow(previous)));
        };
        SetMainWindowActionsAvailable(false);
        try { window.Show(); }
        catch
        {
            window.InputAvailabilityChanged -= RefreshDialogKeys;
            profileBackupWindow = null;
            SetMainWindowActionsAvailable(true);
            throw;
        }
    }

    ProfileLiveSummary ReadCurrentBackupSummary()
    {
        string filter = cfg.MotionFilter == DwellMotionFilter.Off ? "rörelsefilter av" : "rörelsefilter på";
        string autoclickDetail = $"Viloklickstid ({cfg.DwellMs} ms), tolerans ({cfg.JitterPx} px), upprepning och {filter}.";
        string keyboardDetail = "Utseende, storlek, fönsterplacering, menyrad och DragKey-knappar.";

        string startupDetail = "Automatisk start, inloggningsskärm samt kantstartens plats och storlek.";
        try
        {
            var edge = ReadBackupEdgeConfiguration();
            if (edge.Enabled)
                startupDetail = $"Automatisk start, inloggningsskärm samt aktiv kantstart ({edge.Settings.SizePercent} %).";
        }
        catch { }

        int secretCount = savedTextStore?.Read().Length ?? 0;
        return new ProfileLiveSummary(autoclickDetail, keyboardDetail, startupDetail, words.Count, secretCount);
    }

    ISoftKeyStartupService ResolveBackupStartupService() =>
        BackupStartupServiceOverride ?? (useInstalledLayout ? new StartupClient(cfg) : null);

    EdgeLaunchConfiguration ReadBackupEdgeConfiguration()
    {
        if (BackupReadEdgeLaunchOverride != null) return BackupReadEdgeLaunchOverride();
        return useInstalledLayout ? EdgeLaunch.ReadConfiguration() : new EdgeLaunchConfiguration(false, EdgeLaunchSettings.Default);
    }

    bool ApplyBackupEdgeConfiguration(EdgeLaunchConfiguration desired)
    {
        if (BackupApplyEdgeLaunchOverride != null) return BackupApplyEdgeLaunchOverride(desired);
        return !useInstalledLayout || EdgeLaunch.ApplyConfiguration(desired);
    }

    async Task<string> AuthorizeSecretExportAsync(Window owner, ProfileBackupParts parts)
    {
        exportSecretsAuthorized = false;
        if (!parts.HasFlag(ProfileBackupParts.SavedTexts)) return null;
        if (secureMode || desktopSessionSuspended) return "Säkerhetskopian kan bara sparas på det vanliga skrivbordet.";
        bool hasPasswords = savedTextStore?.Read().Any(entry => entry.Kind == SavedTextKind.Password) == true;
        if (!hasPasswords) return null;
        var result = await VerifySavedPasswords(owner);
        if (desktopSessionSuspended || profileBackupWindow != owner || !owner.IsVisible)
            return "Säkerhetskopieringen avbröts.";
        if (result == WindowsHelloResult.Cancelled) return "Verifieringen avbröts.";
        if (!result.AllowsPasswordUse()) return "Windows Hello kunde inte verifiera dig. Försök igen.";
        exportSecretsAuthorized = true;
        return null;
    }

    void ExportProfileWithSelection(string path, ProfileBackupParts parts, SecureString password)
    {
        bool authorized = exportSecretsAuthorized;
        exportSecretsAuthorized = false;
        CaptureWindowPositions();

        StartupChoices startupChoices = new(false, false, false);
        EdgeLaunchConfiguration edgeConfig = new(false, EdgeLaunchSettings.Default);
        if (parts.HasFlag(ProfileBackupParts.StartupAndEdge))
        {
            var service = ResolveBackupStartupService();
            if (service != null)
            {
                try { startupChoices = service.Read(); }
                catch { startupChoices = new(false, false, false); }
            }
            edgeConfig = ReadBackupEdgeConfiguration();
        }

        List<PlainSavedTextItem> plainSecrets = null;
        try
        {
            if (parts.HasFlag(ProfileBackupParts.SavedTexts))
            {
                plainSecrets = new List<PlainSavedTextItem>();
                if (savedTextStore != null)
                {
                    var entries = savedTextStore.Read();
                    if (!authorized && entries.Any(entry => entry.Kind == SavedTextKind.Password))
                        throw new UnauthorizedAccessException("Verifiera med Windows Hello innan sparade lösenord exporteras.");
                    foreach (var entry in entries)
                    {
                        byte[] decrypted = SavedTextStore.Open(entry);
                        if (decrypted is { Length: > 0 })
                            plainSecrets.Add(new PlainSavedTextItem(entry.Id, entry.Name, entry.Kind, decrypted));
                    }
                }
            }

            var backup = ProfileBackup.Create(parts, cfg, startupChoices, edgeConfig, words, plainSecrets, password);
            backup.Write(path);
        }
        finally
        {
            if (plainSecrets != null)
            {
                foreach (var item in plainSecrets)
                    if (item?.Value != null)
                        CryptographicOperations.ZeroMemory(item.Value);
            }
        }
    }

    async Task<string> ApplyProfileBackupLiveAsync(
        ProfileBackup backup,
        ProfileBackupParts selectedParts,
        SecureString password,
        ProfileRestoreProgressWindow cover)
    {
        // Validate the password and protect all entries before applying any changes.
        SavedTextEntry[] preparedSecrets = null;
        if (selectedParts.HasFlag(ProfileBackupParts.SavedTexts) && backup.EncryptedSavedTexts != null)
        {
            using var passwordCopy = password?.Copy();
            passwordCopy?.MakeReadOnly();
            preparedSecrets = await Task.Run(() => SavedTextStore.PrepareRestore(backup.EncryptedSavedTexts, passwordCopy));
        }

        var steps = new List<ProfileBackupParts>();
        if (selectedParts.HasFlag(ProfileBackupParts.Autoclick) && backup.Autoclick != null)
            steps.Add(ProfileBackupParts.Autoclick);
        if (selectedParts.HasFlag(ProfileBackupParts.KeyboardAndDragKey) && backup.Keyboard != null)
            steps.Add(ProfileBackupParts.KeyboardAndDragKey);
        if (selectedParts.HasFlag(ProfileBackupParts.StartupAndEdge) && backup.Startup != null)
            steps.Add(ProfileBackupParts.StartupAndEdge);
        if (selectedParts.HasFlag(ProfileBackupParts.Words) && backup.Words != null)
            steps.Add(ProfileBackupParts.Words);
        if (preparedSecrets != null)
            steps.Add(ProfileBackupParts.SavedTexts);

        if (steps.Count == 0)
            throw new InvalidOperationException("Inga valda delar kunde läsas in från filen.");

        var completed = ProfileBackupParts.None;
        int currentStep = 0;
        int addedWords = 0;
        int restoredSecrets = 0;

        async Task PauseStepAsync()
        {
            await Dispatcher.Yield(DispatcherPriority.Background);
            if (BackupStepVisualDelayMs > 0) await Task.Delay(BackupStepVisualDelayMs);
        }

        foreach (var part in steps)
        {
            currentStep++;
            switch (part)
            {
                case ProfileBackupParts.Autoclick:
                    bool syncSignInTiming = useInstalledLayout && BackupStartupServiceOverride == null;
                    cover?.ReportStep(currentStep, steps.Count, part, completed,
                        $"Tillämpar autoklick ({backup.Autoclick.DwellMs} ms, {backup.Autoclick.JitterPx} px) och rörelsefilter…",
                        showWindowsHint: syncSignInTiming);
                    await PauseStepAsync();
                    backup.Autoclick.ApplyTo(cfg);
                    ApplyAutoclickSettings();
                    RefreshDragKey();
                    if (!storage.Save("settings.json", cfg))
                        throw new InvalidOperationException("Kunde inte spara autoklicksinställningarna.");
                    if (syncSignInTiming)
                    {
                        try { await StartupClient.ApplyAutoclickTimingAsync(AutoclickTimingSettings.From(cfg)); }
                        catch { }
                    }
                    break;

                case ProfileBackupParts.KeyboardAndDragKey:
                    bool syncSignInLayout = useInstalledLayout && BackupStartupServiceOverride == null && backup.Keyboard.ShareKeyboardLayoutAtSignIn;
                    cover?.ReportStep(currentStep, steps.Count, part, completed,
                        "Uppdaterar tangentbordets layout, storlek, placering och DragKey…",
                        showWindowsHint: syncSignInLayout);
                    await PauseStepAsync();
                    ApplyRestoredKeyboardAndDragKeyLive(backup.Keyboard);
                    if (!storage.Save("settings.json", cfg))
                        throw new InvalidOperationException("Kunde inte spara tangentbordsinställningarna.");
                    if (useInstalledLayout && BackupStartupServiceOverride == null)
                    {
                        try { await StartupClient.ApplyDragKeySizeAsync(cfg.SmallDragKeyIcons); } catch { }
                        if (cfg.ShareKeyboardLayoutAtSignIn)
                        {
                            try { await StartupClient.ApplyKeyboardLayoutAsync(KeyboardLayoutSettings.From(cfg), CurrentKeyboardArea()); } catch { }
                        }
                    }
                    break;

                case ProfileBackupParts.StartupAndEdge:
                    var startupService = ResolveBackupStartupService();
                    bool choicesNeedApply = startupService != null && startupService.Read() != backup.Startup.Choices;
                    cover?.ReportStep(currentStep, steps.Count, part, completed,
                        "Verkställer Windows-startval och kantstart…",
                        showWindowsHint: choicesNeedApply && BackupStartupServiceOverride == null);
                    await PauseStepAsync();
                    if (!ApplyBackupEdgeConfiguration(backup.Startup.EdgeLaunch))
                        throw new InvalidOperationException("Kantstarten kunde inte återställas.");
                    if (choicesNeedApply)
                    {
                        var progress = new Progress<StartupProgress>(p =>
                        {
                            if (!string.IsNullOrWhiteSpace(p.Message))
                                cover?.ReportStep(currentStep, steps.Count, part, completed, p.Message, showWindowsHint: BackupStartupServiceOverride == null);
                        });
                        var actual = await startupService.ApplyAsync(backup.Startup.Choices, progress);
                        if (actual != backup.Startup.Choices)
                            throw new InvalidOperationException("Windows kunde inte bekräfta startinställningarna.");
                    }
                    break;

                case ProfileBackupParts.Words:
                    cover?.ReportStep(currentStep, steps.Count, part, completed,
                        $"Läser in och slår ihop ordlistan ({backup.Words.Count:N0} ord i filen)…");
                    await PauseStepAsync();
                    var merged = backup.MergeWords(words);
                    addedWords = merged.Count - words.Count;
                    if (!UpdateWordList(merged))
                        throw new InvalidOperationException("Ordlistan kunde inte sparas.");
                    break;

                case ProfileBackupParts.SavedTexts:
                    cover?.ReportStep(currentStep, steps.Count, part, completed,
                        $"Sparar krypterade lösenord, e-post och telefonnummer ({preparedSecrets.Length} poster)…");
                    await PauseStepAsync();
                    if (savedTextStore == null || !await Task.Run(() => savedTextStore.Restore(preparedSecrets)))
                        throw new InvalidOperationException("Kunde inte spara de krypterade posterna lokalt.");
                    restoredSecrets = preparedSecrets.Length;
                    RefreshWordFeedback();
                    break;
            }
            completed |= part;
        }

        string summary = BuildRestoreSummary(steps.Count, completed, addedWords, restoredSecrets);
        cover?.ReportCompleted(steps.Count, completed, summary);
        if (BackupStepVisualDelayMs > 0) await Task.Delay(BackupStepVisualDelayMs);
        return summary;
    }

    void ApplyRestoredKeyboardAndDragKeyLive(KeyboardBackupSection kb)
    {
        bool wasTracking = positionTrackingReady;
        positionTrackingReady = false;
        try
        {
            kb.ApplyTo(cfg);

            Topmost = cfg.AlwaysOnTop;
            var mainHandle = new WindowInteropHelper(this).Handle;
            if (mainHandle != IntPtr.Zero) Native.SetTopmost(mainHandle, cfg.AlwaysOnTop);
            if (dragKeyWin != null)
            {
                dragKeyWin.Topmost = cfg.AlwaysOnTop;
                var dkHandle = new WindowInteropHelper(dragKeyWin).Handle;
                if (dkHandle != IntPtr.Zero) Native.SetTopmost(dkHandle, cfg.AlwaysOnTop);
            }
            if (profileBackupWindow != null)
            {
                profileBackupWindow.Topmost = cfg.AlwaysOnTop;
                var pbHandle = new WindowInteropHelper(profileBackupWindow).Handle;
                if (pbHandle != IntPtr.Zero) Native.SetTopmost(pbHandle, cfg.AlwaysOnTop);
            }
            if (cfg.AlwaysOnTop) StartTopmostEnforcement();
            else StopTopmostEnforcement();

            if (!TrySetDesktopHeader(cfg.HideKeyboardTitleBar, cfg.MenuAboveDragKey))
                ApplyDesktopMenuLayout(!cfg.HideKeyboardTitleBar);

            UpdateKeyboardMinimumSize();
            ApplyKeyboardSpacing();

            hasFloatingDragKeyPosition = false;
            ApplyDragKeyButtons();
            UpdateDragKeyPresentation();

            var workArea = SystemParameters.WorkArea;
            Width = Math.Clamp(cfg.WindowWidth + DockWidth(cfg.DragKeyPlacement), MinWidth, Math.Max(MinWidth, workArea.Width));
            Height = Math.Clamp(cfg.WindowHeight + DockHeight(cfg.DragKeyPlacement) - hiddenHeaderHeight, MinHeight, Math.Max(MinHeight, workArea.Height));
            RestoreDragKeyResizeReference();
            UpdateLayout();
            RefreshDragKeyScale();
            if (keyboardKeyGrid?.ActualHeight > 0 && keyboardKeyGrid.ActualWidth > 0)
                ScaleText(keyboardKeyGrid);

            RestoreKeyboardPosition();
            RememberDesktopKeyboardArea();
            RefreshDragKey();
            RefreshWordFeedback();
            KeepDragKeyAboveKeyboard();
            profileBackupWindow?.ActiveCover?.PositionCover();
        }
        finally
        {
            positionTrackingReady = wasTracking;
        }
    }

    static string BuildRestoreSummary(int count, ProfileBackupParts completed, int addedWords, int restoredSecrets)
    {
        var details = new List<string>();
        if (completed.HasFlag(ProfileBackupParts.Words))
            details.Add($"{addedWords:N0} nya ord");
        if (completed.HasFlag(ProfileBackupParts.SavedTexts))
            details.Add($"{restoredSecrets} sparade poster");
        string suffix = details.Count > 0 ? $" ({string.Join(", ", details)})" : "";
        return count == 1
            ? $"1 vald del återställdes direkt{suffix}."
            : $"{count} valda delar återställdes direkt{suffix}.";
    }

    bool ChooseProfileFile(FileDialog picker, Window owner)
    {
        profileFilePickerOpen = true;
        try { return picker.ShowDialog(owner) == true; }
        finally { profileFilePickerOpen = false; }
    }
}
