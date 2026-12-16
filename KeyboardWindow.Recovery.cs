using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Threading;

partial class KeyboardWindow
{
    const string ReviewedBoot = "recovery-reviewed.json";
    const string LastRun = "run.json";
    readonly object runLock = new();
    long estimatedBoot;
    RecoveryPoints recoveryPoints;
    RecoveryWindow recoveryWindow;
    DispatcherTimer recoveryTimer;
    Task pendingRecovery;
    WindowsStart windowsStart;
    long recoveryBoot;
    bool recoveryPending, restorePending, pointSaveFailed, incompleteStartupCopy, recoveryStopped;
    string RecoveryNotice => recoveryPending
        ? (windowsStart == WindowsStart.Interrupted ? "Oväntad omstart" : "Avbruten körning") + " · Arkiv → Återställning"
        : restorePending ? "Återställning pågår eller är avbruten · Arkiv → Säkerhetskopia"
        : pointSaveFailed ? "Kunde inte spara återställningspunkt · Arkiv → Återställning" : null;

    void RefreshRecoveryStatus()
    {
        RefreshStatusText();
        recoveryWindow?.RefreshStatus(BuildRecoveryStatus());
    }

    // Called only by the desktop entry point after the visible keyboard has reported ready.
    internal void EnableRecovery(RecoveryPoints points, Func<(WindowsStart State, long Boot)> readBoot = null)
    {
        if (secureMode || recoveryTimer != null || storage == null) return;
        recoveryPoints = points;
        recoveryTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMinutes(5) };
        recoveryTimer.Tick += ScheduleRecoveryPoint;
        Closed += (_, _) =>
        {
            recoveryTimer.Stop();
            recoveryTimer.Tick -= ScheduleRecoveryPoint;
            lock (runLock)
            {
                recoveryStopped = true;
                if (estimatedBoot != 0) points.State.Save(LastRun, new WindowsRestartCheck.Run(estimatedBoot, true),
                    keepBackup: false, repairInvalid: true);
            }
        };
        recoveryTimer.Start();
        pendingRecovery = CheckWindowsStartAsync(readBoot ?? WindowsRestartCheck.Read);
    }

    async Task CheckWindowsStartAsync(Func<(WindowsStart State, long Boot)> read)
    {
        try
        {
            var boot = await Task.Run(() =>
            {
                var state = recoveryPoints.State;
                WindowsRestartCheck.Run last;
                lock (runLock)
                {
                    if (recoveryStopped) return (State: WindowsStart.Unknown, Boot: 0L, pending: false);
                    last = state.Load<WindowsRestartCheck.Run>(LastRun, null, useBackup: false);
                    estimatedBoot = WindowsRestartCheck.EstimatedBoot();
                    state.Save(LastRun, new WindowsRestartCheck.Run(estimatedBoot, false), keepBackup: false, repairInvalid: true);
                }
                var result = read();
                var signal = WindowsRestartCheck.WithPreviousRun(result.State, last, estimatedBoot);
                bool pending = signal == WindowsStart.UnfinishedSession || signal == WindowsStart.Interrupted &&
                    (result.Boot == 0 || state.Load(ReviewedBoot, 0L, useBackup: false) != result.Boot);
                return (State: signal, result.Boot, pending);
            });
            if (recoveryStopped) return;
            windowsStart = boot.State;
            recoveryBoot = boot.Boot;
            recoveryPending = boot.pending;
            RefreshRecoveryStatus();
            if (recoveryPending)
            {
                // Check the existing points before rotating anything. Never restore without selection.
                await Task.Run(() => recoveryPoints.Inspect());
                if (recoveryStopped || desktopSessionSuspended) return;
                if (driftStatusTimer != null) await RefreshDriftStatusAsync();
                return;
            }
            await SaveRecoveryPointAsync();
        }
        catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex))
        {
            if (!recoveryStopped) { pointSaveFailed = true; RefreshRecoveryStatus(); }
        }
    }

    void ScheduleRecoveryPoint(object sender, EventArgs e)
    {
        if (pendingRecovery?.IsCompleted != false && !recoveryPending)
            pendingRecovery = SaveRecoveryPointAsync();
    }

    async Task SaveRecoveryPointAsync()
    {
        if (secureMode || desktopSessionSuspended || recoveryStopped || settingsReadOnly || wordsReadOnly
            || profileBackupWindow != null || mainWindowActionsLocked) return;
        try
        {
            var settings = cfg.Clone();
            var dictionary = new Dictionary<string, int>(words);
            var startup = BackupStartupServiceOverride ?? (useInstalledLayout ? new StartupClient(settings) : null);
            var readEdge = BackupReadEdgeLaunchOverride;
            var result = await Task.Run(() =>
            {
                if (ReadRestoreCheckpoint(requireReadable: true) is { IsComplete: false }) return (Paused: true, Partial: false);
                StartupChoices choices = null;
                EdgeLaunchConfiguration edge = null;
                if (startup != null)
                {
                    try
                    {
                        choices = startup.Read();
                        edge = readEdge != null ? readEdge() : EdgeLaunch.ReadForBackup();
                    }
                    catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex)) { edge = null; }
                }
                var backup = ProfileBackup.Create(ProfileBackupParts.DefaultExport, settings, choices, edge, dictionary);
                recoveryPoints.Save(backup);
                return (Paused: false, Partial: startup != null && backup.Startup == null);
            });
            if (recoveryStopped) return;
            restorePending = result.Paused;
            if (!restorePending)
            {
                incompleteStartupCopy = result.Partial;
                pointSaveFailed = false;
            }
        }
        catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex)) { pointSaveFailed = true; }
        if (!recoveryStopped) RefreshRecoveryStatus();
    }

    RecoveryStatusReport BuildRecoveryStatus()
    {
        var snapshot = latestDriftSnapshot;
        bool reviewedRestart = !recoveryPending && windowsStart is WindowsStart.Interrupted or WindowsStart.UnfinishedSession;
        bool profileAlert = ProfileWarning != null;
        bool privilegeWarning = snapshot?.AutoclickAndPrivilege?.Warning == true;
        bool signInWarning = snapshot?.SignIn?.Warning == true;
        bool hasWarning = recoveryPending || restorePending || profileAlert || pointSaveFailed || incompleteStartupCopy
            || privilegeWarning || signInWarning;

        string headline = windowsStart switch
        {
            WindowsStart.Interrupted when recoveryPending => "Oväntad omstart",
            WindowsStart.UnfinishedSession when recoveryPending => "Avbruten körning upptäcktes",
            _ when profileAlert => "Profilen behöver kontrolleras",
            _ when restorePending => "Återställningen är inte klar",
            _ when pointSaveFailed => "Kunde inte spara återställningspunkt",
            _ when incompleteStartupCopy => "Startval saknas i senaste punkten",
            _ when signInWarning => "Kontrollera Windows-inloggningen",
            _ when privilegeWarning => "Kontrollera Autoklick",
            _ when reviewedRestart => "Starten har granskats",
            WindowsStart.Unknown => "SoftKey är igång",
            _ => "Allt startade som det ska"
        };

        string subtitle = windowsStart switch
        {
            _ when profileAlert => ProfileWarning,
            WindowsStart.Interrupted => "Windows startade om oväntat före denna session",
            WindowsStart.UnfinishedSession => "SoftKey avslutades inte normalt före omstarten",
            WindowsStart.Normal => "Tangentbordet svarar  ·  Profilen är inläst",
            _ => "Tangentbordet svarar  ·  Startloggen kunde inte bekräftas"
        };

        string badge = recoveryPending ? "Kontroll krävs"
            : hasWarning ? "Kontrollera"
            : reviewedRestart ? "Granskad"
            : windowsStart == WindowsStart.Normal ? "Normal start" : "Aktiv";

        string signInState = snapshot?.SignIn?.State ?? "Ej kontrollerad";
        bool signInOk = snapshot?.SignIn is { Good: true, Warning: false };

        string notice = recoveryPending
            ? "Nya återställningspunkter är pausade för att skydda tidigare kopior."
            : restorePending ? "Nya återställningspunkter är pausade. Fortsätt under Arkiv → Säkerhetskopia."
            : pointSaveFailed ? "Kunde inte spara den senaste återställningspunkten lokalt."
            : incompleteStartupCopy ? "Startvalen kunde inte tas med i den senaste punkten."
            : signInWarning ? snapshot.SignIn.Detail
            : privilegeWarning ? snapshot.AutoclickAndPrivilege.Detail : null;

        return new RecoveryStatusReport(
            hasWarning,
            headline,
            subtitle,
            badge,
            cfg.AutoClick ? "På" : "Pausat",
            cfg.AutoClick,
            privilegeWarning,
            signInState,
            signInOk,
            signInWarning,
            recoveryPending || restorePending,
            notice);
    }

    void OpenRecovery()
    {
        if (secureMode || desktopSessionSuspended || mainWindowActionsLocked || recoveryPoints == null) return;
        if (!ReleaseHeldModifiers()) return;
        var dialog = new RecoveryWindow(recoveryPoints, BuildRecoveryStatus, ReviewRecovery, DesktopCrashRecovery.OpenWindowsKeyboard,
            RecoveryWindow.OpenEaseOfAccess) { Owner = this, Topmost = cfg.AlwaysOnTop };
        recoveryWindow = dialog;
        dialog.Closed += (_, _) =>
        {
            recoveryWindow = null;
            SetMainWindowActionsAvailable(true);
            SuppressCurrentDwell();
            if (recoveryPending && dialog.Reviewed && !desktopSessionSuspended && !recoveryStopped)
            {
                recoveryPending = false;
                long boot = recoveryBoot;
                if (boot != 0) _ = Task.Run(() => recoveryPoints.State.Save(ReviewedBoot, boot, keepBackup: false, repairInvalid: true));
                RefreshStatusText();
            }
        };
        SetMainWindowActionsAvailable(false);
        try { dialog.Show(); }
        catch
        {
            recoveryWindow = null;
            SetMainWindowActionsAvailable(true);
            throw;
        }
    }

    void ReviewRecovery(ProfileBackup profile, string timeLabel)
    {
        if (desktopSessionSuspended || recoveryStopped || !IsLoaded) return;
        OpenProfileBackup();
        profileBackupWindow?.LoadRecoveryPoint(profile, timeLabel);
    }
}
