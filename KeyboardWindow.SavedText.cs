using System;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows.Threading;

partial class KeyboardWindow
{
    SavedTextStore savedTextStore;
    readonly DesktopWordFieldReader savedTextFieldReader = new();

    bool openingWordList;
    async void OpenWordList()
    {
        if (secureMode || desktopSessionSuspended) return;
        if (wordListWin != null) { wordListWin.Activate(); return; }
        if (mainWindowActionsLocked || openingWordList || !ReleaseHeldModifiers()) return;
        var previous = Native.ForegroundWindow;
        var target = Native.InputTarget();
        DesktopWordField field;
        openingWordList = true;
        try { field = await savedTextFieldReader.ReadInsertionFieldAsync(); }
        finally { openingWordList = false; }
        if (!IsLoaded || desktopSessionSuspended || mainWindowActionsLocked || wordListWin != null) return;
        // Word management is still available if the original insertion target disappeared.
        if (Native.ForegroundWindow != previous || Native.InputTarget() != target)
        {
            previous = Native.ForegroundWindow;
            field = null;
        }
        bool hasTarget = field is { CanInsertText: true } && target.Focus != IntPtr.Zero && !Native.OwnsWindow(target.Focus);
        var editor = new TabbedWordListWindow(() => words.Keys, AddWord, RemoveWord, RenameWord,
            savedTextStore, hasTarget, field?.IsPassword == true,
            entry => UseSavedText(entry, previous, target, field), cfg.SpecificSuggestionsEnabled, SaveSpecificSuggestionsEnabled)
            { Owner = this, Topmost = cfg.AlwaysOnTop, ShowInTaskbar = false };
        wordListWin = editor;
        ((System.Windows.UIElement)editor.Content).IsEnabledChanged += (_, _) => RefreshDialogKeys();
        editor.InputAvailabilityChanged += () =>
        {
            RefreshDialogKeys();
            SuppressCurrentDwell();
        };
        editor.Closed += (_, _) =>
        {
            ReleaseHeldModifiers();
            wordListWin = null;
            SetMainWindowActionsAvailable(true);
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => Native.RestoreForegroundWindow(previous)));
        };
        SetMainWindowActionsAvailable(false);
        try { editor.Show(); }
        catch { wordListWin = null; SetMainWindowActionsAvailable(true); throw; }
    }

    bool SaveSpecificSuggestionsEnabled(bool enabled)
    {
        if (secureMode || desktopSessionSuspended) return false;
        bool previous = cfg.SpecificSuggestionsEnabled;
        cfg.SpecificSuggestionsEnabled = enabled;
        if (!SaveSettings())
        {
            cfg.SpecificSuggestionsEnabled = previous;
            return false;
        }
        if (!enabled)
        {
            emailInsertion?.Cancel();
            passwordVerification?.Cancel();
            passwordPicker?.Close();
            phoneNumberWindow?.Close();
            completedEmail = default;
            completedPasswordField = null;
        }
        PauseFocusedSuggestions();
        SuppressCurrentDwell();
        return true;
    }

    async Task<string> UseSavedText(SavedTextEntry entry, IntPtr previous, (IntPtr Active, IntPtr Focus) target,
        DesktopWordField field)
    {
        const string targetChanged = "Välj fältet i programmet och öppna ordlistan igen.";
        var editor = wordListWin;
        if (secureMode || !cfg.SpecificSuggestionsEnabled || desktopSessionSuspended || editor is not { IsVisible: true, IsSpecific: true }
            || field is not { CanInsertText: true } || !SavedTextStore.IsSpecificKind(entry.Kind) || target.Focus == IntPtr.Zero
            || Native.OwnsWindow(target.Focus) || (entry.Kind == SavedTextKind.Password && field?.IsPassword != true))
            return targetChanged;
        if (!ReleaseHeldModifiers() || Native.ModifierDown) return "Släpp de aktiva tangenterna och försök igen.";
        if (entry.Kind == SavedTextKind.Password)
        {
            var result = await VerifySavedPasswords(editor);
            if (!cfg.SpecificSuggestionsEnabled || desktopSessionSuspended || wordListWin != editor || !editor.IsSpecific) return targetChanged;
            if (result == WindowsHelloResult.Cancelled) return "Verifieringen avbröts.";
            if (!result.AllowsPasswordUse()) return result.FailureMessage();
        }
        if (!Native.RestoreForegroundWindow(previous)) return targetChanged;

        await Dispatcher.Yield(DispatcherPriority.Background);
        if (desktopSessionSuspended || Native.InputTarget() != target
            || await savedTextFieldReader.ReadInsertionFieldAsync() != field
            || !cfg.SpecificSuggestionsEnabled || desktopSessionSuspended || wordListWin != editor
            || !editor.IsVisible || !editor.IsSpecific || Native.InputTarget() != target || Native.ModifierDown || !Native.CanSendInput())
            return targetChanged;

        return InsertSavedText(entry, target);
    }

    string InsertSavedText(SavedTextEntry entry, (IntPtr Active, IntPtr Focus) target)
    {
        var value = SavedTextStore.Open(entry);
        if (value == null) return "Kunde inte öppna förslaget.";
        try
        {
            if (!Native.InsertSavedText(value, target)) return "Windows kunde inte fylla i förslaget.";
            ShowStatusMessage(null);
            ClearWordBuffer();
            return null;
        }
        finally { CryptographicOperations.ZeroMemory(value); }
    }
}
