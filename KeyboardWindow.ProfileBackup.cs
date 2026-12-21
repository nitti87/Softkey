using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Security;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;

sealed record ProfileSignInRestoreStep(ProfileBackupParts Part, string Label, Func<Task> ApplyAsync, bool Confirmed = false);
sealed record ProfileRestoreSignInRequest(ProfileBackupParts Part, string Label, StartupRequest Request, bool Confirmed = false);
sealed record ProfileRestoreCheckpoint(string Fingerprint, ProfileBackupParts Selected, ProfileBackupParts Completed,
    ProfileBackupParts Active, ProfileRestoreSignInRequest[] SignIn, int AddedWords = 0, int RestoredSecrets = 0)
{
    public bool IsComplete => Completed == Selected && Active == ProfileBackupParts.None && SignIn.All(step => step.Confirmed);

    public string Describe()
    {
        static string Parts(ProfileBackupParts selected)
        {
            var labels = new List<string>();
            if (selected.HasFlag(ProfileBackupParts.Autoclick)) labels.Add("Autoklick");
            if (selected.HasFlag(ProfileBackupParts.KeyboardAndDragKey)) labels.Add("Tangentbord och DragKey");
            if (selected.HasFlag(ProfileBackupParts.StartupAndEdge)) labels.Add("Startup och Kantstart");
            if (selected.HasFlag(ProfileBackupParts.Words)) labels.Add("Ordlista");
            if (selected.HasFlag(ProfileBackupParts.SavedTexts)) labels.Add("Sparade poster");
            return string.Join(", ", labels);
        }

        var lines = new List<string>();
        if (Completed != ProfileBackupParts.None) lines.Add($"Sparat på skrivbordet – {Parts(Completed)}.");
        if (Active != ProfileBackupParts.None) lines.Add($"Saknar bekräftelse – {Parts(Active)}.");
        var waiting = Selected & ~(Completed | Active);
        if (waiting != ProfileBackupParts.None) lines.Add($"Återstår – {Parts(waiting)}.");
        var signIn = SignIn.Where(step => !step.Confirmed).Select(step => step.Label).ToArray();
        if (signIn.Length > 0) lines.Add($"Återstår på inloggningsskärmen – {string.Join(", ", signIn)}.");
        lines.Add("Välj samma säkerhetskopia och samma delar för att fortsätta.");
        return string.Join("\n", lines);
    }
}

sealed record ProfileRestoreResult(string Summary, IReadOnlyList<ProfileSignInRestoreStep> SignInSteps,
    Action<int> RecordSignInConfirmation = null)
{
    public ProfileBackupParts PendingSignInParts => SignInSteps.Where(step => !step.Confirmed)
        .Aggregate(ProfileBackupParts.None, (parts, step) => parts | step.Part);
    public bool HasPendingSignIn => PendingSignInParts != ProfileBackupParts.None;

    public async Task<ProfileRestoreResult> VerifySignInAsync()
    {
        var result = new List<ProfileSignInRestoreStep>(SignInSteps.Count);
        for (int i = 0; i < SignInSteps.Count; i++)
        {
            var step = SignInSteps[i];
            if (step.Confirmed) { result.Add(step); continue; }
            try
            {
                await step.ApplyAsync();
                RecordSignInConfirmation?.Invoke(i);
                result.Add(step with { Confirmed = true });
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException
                or Win32Exception or SecurityException or CryptographicException or JsonException or OperationCanceledException)
            {
                result.Add(step);
            }
        }
        return this with { SignInSteps = result };
    }
}

partial class KeyboardWindow
{
    const string ProfileBackupFilter = "SoftKey-säkerhetskopia (*.softkey-profile.json)|*.softkey-profile.json";
    const string RestoreCheckpointFile = "profile-restore-status.json";
    ProfileBackupWindow profileBackupWindow;
    bool profileFilePickerOpen;
    bool exportSecretsAuthorized;

    // Testbara anslutningar för Startup och Kantstart så att isolerade tester inte rör Windows-registret.
    internal ISoftKeyStartupService BackupStartupServiceOverride { get; set; }
    internal Func<EdgeLaunchConfiguration> BackupReadEdgeLaunchOverride { get; set; }
    internal Func<EdgeLaunchConfiguration, bool> BackupApplyEdgeLaunchOverride { get; set; }
    internal Func<StartupRequest, Task> BackupApplySignInOverride { get; set; }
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
            revokeExportAuthorization: () => exportSecretsAuthorized = false,
            interruptedRestore: ReadRestoreCheckpoint() is { IsComplete: false } interrupted ? interrupted.Describe() : null)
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
            if (recoveryPoints != null && !recoveryStopped) RefreshRecoveryStatus();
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
        string keyboardDetail = cfg.EmojiKeyEnabled
            ? "Utseende, storlek, emojis, fönsterplacering, menyrad och DragKey-knappar."
            : "Utseende, storlek, fönsterplacering, menyrad och DragKey-knappar.";

        string startupDetail = "Automatisk start, inloggning och kantstart med plats, storlek, tid och ljud.";
        try
        {
            var edge = ReadBackupEdgeConfiguration();
            if (edge.Enabled)
                startupDetail = $"Automatisk start, inloggning och kantstart ({edge.Settings.SizePercent} %, ljud {(edge.Settings.PlayStartupSound ? "på" : "av")}).";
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
        return useInstalledLayout ? EdgeLaunch.ReadForBackup() : new EdgeLaunchConfiguration(false, EdgeLaunchSettings.Default);
    }

    bool ApplyBackupEdgeConfiguration(EdgeLaunchConfiguration desired)
    {
        if (BackupApplyEdgeLaunchOverride != null) return BackupApplyEdgeLaunchOverride(desired);
        return !useInstalledLayout || EdgeLaunch.ApplyConfiguration(desired);
    }

    string UnavailableProfileParts(ProfileBackupParts parts)
    {
        if (wordsReadOnly && parts.HasFlag(ProfileBackupParts.Words)) return ProfileWarning;
        if (settingsReadOnly && (parts & (ProfileBackupParts.Autoclick | ProfileBackupParts.KeyboardAndDragKey)) != 0)
            return ProfileWarning;
        return null;
    }

    async Task<string> AuthorizeSecretExportAsync(Window owner, ProfileBackupParts parts)
    {
        exportSecretsAuthorized = false;
        if (UnavailableProfileParts(parts) is string warning) return warning;
        if (!parts.HasFlag(ProfileBackupParts.SavedTexts)) return null;
        if (secureMode || desktopSessionSuspended) return "Säkerhetskopian kan bara sparas på det vanliga skrivbordet.";
        bool hasPasswords = savedTextStore?.Read().Any(entry => entry.Kind == SavedTextKind.Password) == true;
        if (!hasPasswords) return null;
        var result = await VerifySavedPasswords(owner);
        if (desktopSessionSuspended || profileBackupWindow != owner || !owner.IsVisible)
            return "Säkerhetskopieringen avbröts.";
        if (result == WindowsHelloResult.Cancelled) return "Verifieringen avbröts.";
        if (!result.AllowsPasswordUse()) return result.FailureMessage();
        exportSecretsAuthorized = true;
        return null;
    }

    async Task ExportProfileWithSelection(string path, ProfileBackupParts parts, SecureString password)
    {
        bool authorized = exportSecretsAuthorized;
        exportSecretsAuthorized = false;
        if (UnavailableProfileParts(parts) is string warning) throw new InvalidDataException(warning);
        CaptureWindowPositions();

        StartupChoices startupChoices = new(false, false, false);
        EdgeLaunchConfiguration edgeConfig = new(false, EdgeLaunchSettings.Default);
        if (parts.HasFlag(ProfileBackupParts.StartupAndEdge))
        {
            var service = ResolveBackupStartupService();
            try
            {
                if (service != null) startupChoices = service.Read();
                edgeConfig = ReadBackupEdgeConfiguration();
                if (startupChoices == null || edgeConfig?.Settings == null) throw new InvalidOperationException();
            }
            catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex))
            {
                throw new InvalidDataException("Startup och Kantstart kunde inte läsas. Säkerhetskopian har inte sparats.", ex);
            }
        }

        List<PlainSavedTextItem> plainSecrets = null;
        try
        {
            if (parts.HasFlag(ProfileBackupParts.SavedTexts))
            {
                plainSecrets = new List<PlainSavedTextItem>();
                if (savedTextStore == null) throw new InvalidDataException("Sparade poster kunde inte läsas.");
                var entries = savedTextStore.ReadForExport();
                if (!authorized && entries.Any(entry => entry.Kind == SavedTextKind.Password))
                    throw new UnauthorizedAccessException("Verifiera med Windows Hello innan sparade lösenord exporteras.");
                foreach (var entry in entries)
                {
                    byte[] decrypted = SavedTextStore.Open(entry);
                    if (decrypted == null || decrypted.Length == 0)
                        throw new InvalidDataException($"En post i {entry.KindLabel} kunde inte öppnas. Säkerhetskopian har inte sparats.");
                    plainSecrets.Add(new PlainSavedTextItem(entry.Id, entry.Name, entry.Kind, decrypted));
                }
            }

            if (password == null) throw new InvalidDataException("Ange kopians lösenord.");
            var settingsSnapshot = cfg.Clone();
            var wordSnapshot = parts.HasFlag(ProfileBackupParts.Words) ? new Dictionary<string, int>(words) : null;
            await Task.Run(() =>
            {
                var backup = ProfileBackup.Create(parts, settingsSnapshot, startupChoices, edgeConfig, wordSnapshot, plainSecrets, password);
                backup.Write(path, password);
            });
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

    async Task<ProfileRestoreResult> ApplyProfileBackupLiveAsync(
        ProfileBackup backup,
        ProfileBackupParts selectedParts,
        SecureString password,
        ProfileRestoreProgressWindow cover)
    {
        // Validate the password and protect all entries before applying any changes.
        if (UnavailableProfileParts(selectedParts) is string warning) throw new InvalidOperationException(warning);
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

        var selected = steps.Aggregate(ProfileBackupParts.None, (parts, part) => parts | part);
        string fingerprint = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(backup)));
        var previous = ReadRestoreCheckpoint();
        var checkpoint = previous is { IsComplete: false } && previous.Selected == selected && previous.Fingerprint == fingerprint
            ? previous : new ProfileRestoreCheckpoint(fingerprint, selected, ProfileBackupParts.None, ProfileBackupParts.None, []);
        var completed = checkpoint.Completed;
        var signInRequests = checkpoint.SignIn.ToList();
        bool syncSignIn = BackupApplySignInOverride != null || (useInstalledLayout && BackupStartupServiceOverride == null);
        int currentStep = 0, addedWords = checkpoint.AddedWords, restoredSecrets = checkpoint.RestoredSecrets;

        void Record(ProfileRestoreCheckpoint next)
        {
            if (!storage.Save(RestoreCheckpointFile, next, keepBackup: false, repairInvalid: true))
                throw new InvalidOperationException("Kunde inte spara återställningens läge. Försök igen.");
            checkpoint = next;
            restorePending = !next.IsComplete;
        }

        async Task PauseStepAsync()
        {
            await Dispatcher.Yield(DispatcherPriority.Background);
            if (BackupStepVisualDelayMs > 0) await Task.Delay(BackupStepVisualDelayMs);
        }

        foreach (var part in steps)
        {
            currentStep++;
            if (completed.HasFlag(part)) continue;
            Record(checkpoint with { Active = part });
            switch (part)
            {
                case ProfileBackupParts.Autoclick:
                    cover?.ReportStep(currentStep, steps.Count, part, completed,
                        $"Tillämpar autoklick ({backup.Autoclick.DwellMs} ms, {backup.Autoclick.JitterPx} px) och rörelsefilter…");
                    await PauseStepAsync();
                    backup.Autoclick.ApplyTo(cfg);
                    ApplyAutoclickSettings();
                    RefreshDragKey();
                    if (!WriteCurrentSettings())
                        throw new InvalidOperationException("Kunde inte spara autoklicksinställningarna.");
                    if (syncSignIn)
                        QueueSignInStep(part, "Autoklick",
                            new StartupRequest { AutoclickTiming = AutoclickTimingSettings.From(cfg) });
                    break;

                case ProfileBackupParts.KeyboardAndDragKey:
                    cover?.ReportStep(currentStep, steps.Count, part, completed,
                        "Uppdaterar tangentbordets layout, storlek, placering och DragKey…");
                    await PauseStepAsync();
                    ApplyRestoredKeyboardAndDragKeyLive(backup.Keyboard);
                    if (!WriteCurrentSettings())
                        throw new InvalidOperationException("Kunde inte spara tangentbordsinställningarna.");
                    if (syncSignIn)
                    {
                        var signInTheme = SignInThemeSettings.From(ThemeChoice.From(cfg));
                        QueueSignInStep(part, "DragKeys storlek", new StartupRequest { SmallDragKeyIcons = cfg.SmallDragKeyIcons });
                        if (cfg.ShareKeyboardLayoutAtSignIn || cfg.ShareSecondaryKeyLegendsAtSignIn)
                            QueueSignInStep(part, "Tangentbordets layout, storlek, hörntecken och tema", new StartupRequest
                            {
                                KeyboardLayout = cfg.ShareKeyboardLayoutAtSignIn ? KeyboardLayoutSettings.From(cfg) : null,
                                KeyboardArea = cfg.ShareKeyboardLayoutAtSignIn ? CurrentKeyboardArea() : null,
                                SecondaryKeyLegends = cfg.ShareSecondaryKeyLegendsAtSignIn ? SecondaryKeyLegendsSettings.From(cfg) : null,
                                Theme = signInTheme
                            });
                        else
                            QueueSignInStep(part, "Tema", new StartupRequest { Theme = signInTheme });
                    }
                    break;

                case ProfileBackupParts.StartupAndEdge:
                    var startupService = ResolveBackupStartupService();
                    bool choicesNeedApply = startupService != null && !backup.Startup.Choices.Matches(startupService.Read());
                    cover?.ReportStep(currentStep, steps.Count, part, completed,
                        "Verkställer Windows-startval och kantstart…",
                        showWindowsHint: choicesNeedApply && BackupStartupServiceOverride == null);
                    await PauseStepAsync();
                    if (choicesNeedApply)
                    {
                        int startupStep = currentStep;
                        var progress = new Progress<StartupProgress>(p =>
                        {
                            if (startupStep == currentStep && !completed.HasFlag(part) && cover?.IsVisible == true
                                && !string.IsNullOrWhiteSpace(p.Message))
                                cover.ReportStep(currentStep, steps.Count, part, completed, p.Message, showWindowsHint: BackupStartupServiceOverride == null);
                        });
                        var actual = await startupService.ApplyAsync(backup.Startup.Choices, progress);
                        if (!backup.Startup.Choices.Matches(actual))
                            throw new InvalidOperationException("Windows kunde inte bekräfta startinställningarna.");
                    }
                    if (!ApplyBackupEdgeConfiguration(backup.Startup.EdgeLaunch))
                        throw new InvalidOperationException(choicesNeedApply
                            ? "Windows-startvalen sparades men Kantstarten kunde inte återställas."
                            : "Kantstarten kunde inte återställas.");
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
            Record(checkpoint with { Completed = completed, Active = ProfileBackupParts.None,
                SignIn = signInRequests.ToArray(), AddedWords = addedWords, RestoredSecrets = restoredSecrets });
        }

        var signInSteps = signInRequests.Select(step => new ProfileSignInRestoreStep(step.Part, step.Label,
            () => BackupApplySignInOverride?.Invoke(step.Request) ?? ApplyBackupSignInAsync(step.Request), step.Confirmed)).ToArray();
        var result = new ProfileRestoreResult(BuildRestoreSummary(steps.Count, completed, addedWords, restoredSecrets), signInSteps,
            confirmed =>
            {
                var requests = checkpoint.SignIn.ToArray();
                requests[confirmed] = requests[confirmed] with { Confirmed = true };
                Record(checkpoint with { SignIn = requests });
            });
        if (result.HasPendingSignIn)
        {
            cover?.ReportSignIn(completed);
            await Dispatcher.Yield(DispatcherPriority.Background);
            result = await result.VerifySignInAsync();
        }
        cover?.ReportCompleted(steps.Count, completed, result);
        if (BackupStepVisualDelayMs > 0) await Task.Delay(BackupStepVisualDelayMs);
        return result;

        void QueueSignInStep(ProfileBackupParts part, string label, StartupRequest request) =>
            signInRequests.Add(new(part, label, request));
    }

    ProfileRestoreCheckpoint ReadRestoreCheckpoint(bool requireReadable = false)
    {
        if (storage == null) return null;
        var result = storage.ReadCurrent<ProfileRestoreCheckpoint>(RestoreCheckpointFile, out var checkpoint);
        if (result == JsonFileStorage.ReadResult.Missing) return null;
        if (result == JsonFileStorage.ReadResult.Valid && checkpoint is { Fingerprint.Length: 64, SignIn: not null }
            && checkpoint.SignIn.All(step => step?.Request != null)) return checkpoint;
        // Automatic rotation must not replace good copies with a possibly half-restored profile.
        if (requireReadable) throw new InvalidDataException("Återställningens läge kunde inte läsas.");
        return null;
    }

    static Task ApplyBackupSignInAsync(StartupRequest request)
    {
        if (request.AutoclickTiming is { } timing) return StartupClient.ApplyAutoclickTimingAsync(timing);
        if (request.SmallDragKeyIcons is { } small) return StartupClient.ApplyDragKeySizeAsync(small);
        return StartupClient.ApplyKeyboardPreferencesAsync(request.KeyboardLayout, request.KeyboardArea, request.SecondaryKeyLegends, request.Theme);
    }

    void ApplyRestoredKeyboardAndDragKeyLive(KeyboardBackupSection kb)
    {
        bool wasTracking = positionTrackingReady;
        positionTrackingReady = false;
        try
        {
            kb.ApplyTo(cfg);
            SoftKeyTheme.Apply(ThemeChoice.From(cfg));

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
            ApplyWordSuggestionPlacement(resizeWindow: false);
            ApplyEmojiKeyVisuals(resizeWindow: false);
            ApplySecondaryKeyLegendsVisuals();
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
