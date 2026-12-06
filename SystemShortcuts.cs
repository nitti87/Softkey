using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;

enum SystemShortcut
{
    None,
    LockWorkstation,
    TaskManager
}

// Handles Windows system shortcuts that SendInput blocks or can drop (Win+L, Ctrl+Shift+Esc).
static class SystemShortcuts
{
    internal static bool IsWin(KeyDef key) => key.Mod && key.Ext && (key.Scan == 0x5B || key.Scan == 0x5C);
    static bool IsControl(KeyDef key) => key.Mod && key.Scan == 0x1D;
    static bool IsShift(KeyDef key) => key.Mod && !key.Ext && (key.Scan == 0x2A || key.Scan == 0x36);

    internal static SystemShortcut Match(KeyDef key, IEnumerable<KeyDef> held)
    {
        if (key == null || held == null) return SystemShortcut.None;

        if (!key.Ext && key.Scan == 0x26)
        {
            bool hasWin = false;
            foreach (var mod in held)
            {
                if (IsWin(mod)) hasWin = true;
                else return SystemShortcut.None;
            }
            return hasWin ? SystemShortcut.LockWorkstation : SystemShortcut.None;
        }

        if (!key.Ext && key.Scan == 0x01)
        {
            bool hasControl = false;
            bool hasShift = false;
            foreach (var mod in held)
            {
                if (IsControl(mod)) hasControl = true;
                else if (IsShift(mod)) hasShift = true;
                else return SystemShortcut.None;
            }
            return hasControl && hasShift ? SystemShortcut.TaskManager : SystemShortcut.None;
        }

        return SystemShortcut.None;
    }

    internal static bool OpenTaskManager()
    {
        try
        {
            string path = Path.Combine(Environment.SystemDirectory, "Taskmgr.exe");
            using var process = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            return process != null;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
