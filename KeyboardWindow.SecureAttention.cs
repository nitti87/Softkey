using System;
using System.Linq;

partial class KeyboardWindow
{
    Func<bool, SecureAttentionResult> secureAttentionInput = SecureAttention.Request;
    Func<bool> lockWorkstation = Native.LockDesktop;
    Func<bool> openTaskManager = SystemShortcuts.OpenTaskManager;

    void RequestSecureAttention()
    {
        if (desktopSessionSuspended || startupWin != null || !inputDesktopActive()) return;
        CloseMenu(); ClearWordBuffer();
        if (!CancelMouseAction() || !ReleaseHeldModifiers()) return;
        var result = secureAttentionInput(secureMode);
        ShowStatusMessage(result switch
        {
            SecureAttentionResult.Requested => null,
            SecureAttentionResult.MissingUIAccess => "Ctrl + Alt + Delete kräver den installerade hjälpmedelsversionen av SoftKey.",
            SecureAttentionResult.UacDisabled => "Windows användarkontokontroll måste vara på för Ctrl + Alt + Delete.",
            SecureAttentionResult.PolicyBlocked => "Windows-inställningen för Ctrl + Alt + Delete tillåter inte hjälpmedelsappar.",
            SecureAttentionResult.InactiveDesktop or SecureAttentionResult.WrongSession => "Ctrl + Alt + Delete kan inte skickas från den här skärmen just nu.",
            _ => "Windows kunde inte ta emot begäran om Ctrl + Alt + Delete."
        });
        SuppressCurrentDwell();
    }

    void ExecuteSystemShortcut(KeyDef key, SystemShortcut shortcut)
    {
        if (secureMode || desktopSessionSuspended || startupWin != null || !inputDesktopActive()) return;
        FlashKey(key);
        KeepSoftKeyOnTop();
        CloseMenu();
        ClearWordBuffer();
        if (shortcut == SystemShortcut.LockWorkstation && lockWorkstation == Native.LockDesktop && held.Any(SystemShortcuts.IsWin))
            Native.MaskWinKey();
        if (!CancelMouseAction() || !ReleaseHeldModifiers()) return;
        bool ok = shortcut switch
        {
            SystemShortcut.LockWorkstation => lockWorkstation(),
            SystemShortcut.TaskManager => openTaskManager(),
            _ => false
        };
        ShowStatusMessage(ok ? null : shortcut switch
        {
            SystemShortcut.LockWorkstation => "Windows kunde inte låsa skärmen.",
            SystemShortcut.TaskManager => "Windows kunde inte öppna Aktivitetshanteraren.",
            _ => "Windows kunde inte utföra kortkommandot."
        });
        SuppressCurrentDwell();
    }
}
