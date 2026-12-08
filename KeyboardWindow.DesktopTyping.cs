using System;
using System.Collections.Generic;
using System.Net.Mail;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

partial class KeyboardWindow
{
    readonly DesktopWordFieldReader desktopWordFieldReader = new();
    Func<DesktopWordField> readDesktopWordField;
    Func<(IntPtr Active, IntPtr Focus), Task<(DesktopWordField Field, string EmailPrefix)>> beginDesktopWordFieldRead;
    Func<(IntPtr Active, IntPtr Focus), Task<(DesktopWordField Field, string EmailPrefix)>> beginDisplayedWordFieldRead;
    Func<(IntPtr Active, IntPtr Focus)> readDesktopTypingTarget = Native.InputTarget;
    Func<IntPtr, bool> isScreenClippingWindow = Native.IsScreenClippingWindow;
    const uint EventObjectFocus = 0x8005;
    const uint EventObjectValueChange = 0x800E;
    static readonly TimeSpan InitialTypingCheckDelay = TimeSpan.FromMilliseconds(120);
    static readonly TimeSpan CoalescedTypingCheckDelay = TimeSpan.FromMilliseconds(35);
    static readonly TimeSpan FallbackTypingPollInterval = TimeSpan.FromMilliseconds(250);

    readonly DesktopWordFieldReader displayedWordFieldReader = new();
    DispatcherTimer desktopTypingTimer;
    DispatcherTimer desktopLabelTimer;
    IntPtr typingForegroundHook, typingFocusHook, typingValueHook;
    WinEventProc typingEventProc;
    bool typingTimerCompletedOneShot;
    bool typingCheckQueuedWhileBusy;
    bool checkingDisplayedWord;
    CancellationTokenSource emailInsertion;
    int focusVersion, typingFocusEventVersion;
    DesktopWordField focusedSuggestionField;
    string[] emailSuggestions = Array.Empty<string>();
    string emailPrefix = "";
    (DesktopWordField Field, string Address) completedEmail;

    bool ShowingEmailSuggestions => cfg.SpecificSuggestionsEnabled && focusedSuggestionField?.Kind == DesktopInputKind.Email;
    bool TypingEventsSuppressed => desktopTypingTimer != null && !desktopTypingTimer.IsEnabled && !typingTimerCompletedOneShot;

    void StartDesktopTypingTracking()
    {
        typingEventProc ??= OnDesktopTypingWinEvent;
        const uint hookFlags = WinEventOutOfContext | WinEventSkipOwnProcess;
        if (typingForegroundHook == IntPtr.Zero)
            typingForegroundHook = SetWinEventHook(EventSystemForeground, EventSystemForeground,
                IntPtr.Zero, typingEventProc, 0, 0, hookFlags);
        if (typingFocusHook == IntPtr.Zero)
            typingFocusHook = SetWinEventHook(EventObjectFocus, EventObjectFocus,
                IntPtr.Zero, typingEventProc, 0, 0, hookFlags);
        if (typingValueHook == IntPtr.Zero)
            typingValueHook = SetWinEventHook(EventObjectValueChange, EventObjectValueChange,
                IntPtr.Zero, typingEventProc, 0, 0, hookFlags);

        bool eventDriven = typingForegroundHook != IntPtr.Zero && typingFocusHook != IntPtr.Zero;
        typingTimerCompletedOneShot = false;
        typingCheckQueuedWhileBusy = false;
        desktopTypingTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = eventDriven ? InitialTypingCheckDelay : FallbackTypingPollInterval
        };
        desktopTypingTimer.Tick += PollDesktopTyping;
        desktopTypingTimer.Start();

        desktopLabelTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(500)
        };
        desktopLabelTimer.Tick += (_, _) =>
        {
            if (inputRecoveryPending || desktopSessionSuspended || !IsVisible) return;
            SyncCapsLock();
            RefreshKeyboardLabels();
        };
        desktopLabelTimer.Start();
    }

    void StopDesktopTypingTracking()
    {
        desktopTypingTimer?.Stop();
        desktopLabelTimer?.Stop();
        pendingWordKeys = null;
        typingCheckQueuedWhileBusy = false;
        if (typingForegroundHook != IntPtr.Zero) UnhookWinEvent(typingForegroundHook);
        if (typingFocusHook != IntPtr.Zero) UnhookWinEvent(typingFocusHook);
        if (typingValueHook != IntPtr.Zero) UnhookWinEvent(typingValueHook);
        typingForegroundHook = typingFocusHook = typingValueHook = IntPtr.Zero;
    }

    void OnDesktopTypingWinEvent(IntPtr hook, uint eventType, IntPtr window, int objectId,
        int childId, uint eventThread, uint eventTime)
    {
        try
        {
            if (desktopSessionSuspended || inputRecoveryPending || Dispatcher.HasShutdownStarted || !IsVisible) return;
            if (eventType == EventObjectValueChange)
            {
                if ((!ShowingEmailSuggestions && completedEmail.Address == null)
                    || focusedSuggestionField is not { } field
                    || window == IntPtr.Zero
                    || (window != field.Focus && window != field.Active))
                    return;
            }
            else typingFocusEventVersion++;
            ScheduleDesktopTypingCheck();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.WriteLine($"Typing event callback failed: {ex.GetType().Name}");
        }
    }

    void ScheduleDesktopTypingCheck(int delayMs = 35)
    {
        if (desktopTypingTimer == null || TypingEventsSuppressed || desktopSessionSuspended || Dispatcher.HasShutdownStarted)
            return;
        if (checkingDisplayedWord)
        {
            typingCheckQueuedWhileBusy = true;
            return;
        }
        desktopTypingTimer.Stop();
        desktopTypingTimer.Interval = delayMs == 35 ? CoalescedTypingCheckDelay : TimeSpan.FromMilliseconds(delayMs);
        desktopTypingTimer.Start();
    }

    async void PollDesktopTyping(object sender, EventArgs e)
    {
        bool eventDriven = typingForegroundHook != IntPtr.Zero && typingFocusHook != IntPtr.Zero;
        if (eventDriven && sender != null)
        {
            typingTimerCompletedOneShot = true;
            desktopTypingTimer.Stop();
        }
        if (inputRecoveryPending || desktopSessionSuspended || !IsVisible) return;
        SyncCapsLock();
        RefreshKeyboardLabels();
        if (checkingDisplayedWord || mainWindowActionsLocked) return;
        var target = readDesktopTypingTarget();
        // Settings and screen clipping can temporarily take foreground without editing the text.
        if (Native.OwnsWindow(target.Active) || (currentWord.Length > 0 && target != wordTarget
            && (target.Active == IntPtr.Zero || isScreenClippingWindow(target.Active))))
        {
            if (focusedSuggestionField != null || pendingWordKeys != null) PauseFocusedSuggestions();
            return;
        }
        if (currentWord.Length > 0 && target != wordTarget) ClearWordBuffer();
        if (completedPasswordField is { } completed && target != (completed.Active, completed.Focus))
            completedPasswordField = null;
        if (focusedSuggestionField is { } field && target != (field.Active, field.Focus)) SetFocusedSuggestionField(null);
        int version = focusVersion, eventVersion = typingFocusEventVersion;
        var check = beginDisplayedWordFieldRead(target);
        if (check == null) return;
        checkingDisplayedWord = true;
        try
        {
            // Let the next focus check run even if an accessibility provider is slow.
            using var delayCancel = new CancellationTokenSource();
            await Task.WhenAny(check, Task.Delay(160, delayCancel.Token));
            delayCancel.Cancel();
        }
        finally
        {
            checkingDisplayedWord = false;
            if (typingCheckQueuedWhileBusy && eventDriven && !TypingEventsSuppressed && !desktopSessionSuspended)
            {
                typingCheckQueuedWhileBusy = false;
                ScheduleDesktopTypingCheck();
            }
            else typingCheckQueuedWhileBusy = false;
        }
        try
        {
            var actual = await check;
            if (Dispatcher.HasShutdownStarted || !IsVisible || inputRecoveryPending || desktopSessionSuspended || mainWindowActionsLocked)
                return;
            if (eventVersion != typingFocusEventVersion || (version != focusVersion && focusedSuggestionField == null))
            {
                // A fresh read may have been skipped while the same provider was busy.
                ScheduleDesktopTypingCheck();
                return;
            }
            if (version == focusVersion && readDesktopTypingTarget() == target)
                SetFocusedSuggestionField(actual.Field, actual.EmailPrefix);
        }
        catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex))
        {
            System.Diagnostics.Trace.TraceWarning("SoftKey desktop typing poll skipped ({0}).", ex.GetType().Name);
        }
    }

    void ClearFocusedSuggestions()
    {
        pendingWordKeys = null;
        focusVersion++;
        SetFocusedSuggestionField(null);
    }

    void PauseFocusedSuggestions()
    {
        // A pending batch can contain letters that were sent but never verified for this word.
        if (pendingWordKeys != null) ClearWordBuffer();
        focusVersion++;
        ApplySuggestionTarget(null, null);
    }

    void SetFocusedSuggestionField(DesktopWordField field, string prefix = null)
    {
        if (completedEmail.Address != null && completedEmail.Field == field
            && prefix != null && prefix != completedEmail.Address)
            completedEmail = default;
        bool wordChanged = wordField != null && wordField != field;
        if (wordChanged)
        {
            currentWord = "";
            wordField = null;
            wordTarget = default;
        }
        if (focusedSuggestionField != field)
        {
            focusVersion++;
            ApplySuggestionTarget(field, prefix);
            return;
        }
        bool emailChanged = ShowingEmailSuggestions && prefix != null && emailPrefix != prefix;
        if (emailChanged) emailPrefix = prefix;
        if (wordChanged || emailChanged) RefreshWordFeedback();
    }

    void ApplySuggestionTarget(DesktopWordField field, string prefix)
    {
        if (field != null && field != completedPasswordField) completedPasswordField = null;
        focusedSuggestionField = field;
        emailPrefix = ShowingEmailSuggestions ? prefix ?? "" : "";
        emailSuggestions = ShowingEmailSuggestions ? ReadEmailSuggestions() : Array.Empty<string>();
        RefreshWordFeedback();
    }

    string[] ReadEmailSuggestions()
    {
        var addresses = new List<string>(sugg.Length);
        foreach (var entry in savedTextStore.Read())
        {
            if (entry.Kind != SavedTextKind.Email) continue;
            var bytes = SavedTextStore.Open(entry);
            if (bytes == null) continue;
            try
            {
                string address = Encoding.Unicode.GetString(bytes);
                if (MailAddress.TryCreate(address, out var parsed) && parsed.Address == address && !addresses.Contains(address))
                    addresses.Add(address);
            }
            finally { CryptographicOperations.ZeroMemory(bytes); }
        }
        return addresses.ToArray();
    }

    async void PickEmail(int index)
    {
        if (inputRecoveryPending || !ShowingEmailSuggestions || emailInsertion != null || focusedSuggestionField is not { Kind: DesktopInputKind.Email } target
            || sugg[index].DataContext is not string address) return;
        if (lockedModifiers.Count > 0)
        {
            ShowStatusMessage("Lås upp aktiva tangenter för att välja en e-postadress");
            return;
        }
        if (!ReleaseOneShotModifiers()) return;
        using var insertion = new CancellationTokenSource();
        emailInsertion = insertion;
        try
        {
            bool sent = await DesktopWordFieldReader.WriteEmail(target, address, insertion.Token);
            if (insertion.IsCancellationRequested || !IsVisible || mainWindowActionsLocked || desktopSessionSuspended) return;
            if (sent)
            {
                completedEmail = (target, address);
                // Ignore a focus sample that started before the address was filled in.
                focusVersion++;
            }
            if (focusedSuggestionField != target || !ReportInputResult(sent)) return;
            emailPrefix = address;
            RefreshWordFeedback();
        }
        catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex))
        {
            System.Diagnostics.Trace.TraceWarning("SoftKey email insertion failed ({0}).", ex.GetType().Name);
            if (IsVisible && !desktopSessionSuspended) ReportInputResult(false);
        }
        finally { emailInsertion = null; }
    }
}
