using System;
using System.IO;
using System.Security;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32;

// Protected sign-in theme snapshot written under HKLM so SYSTEM/logon can apply the
// user's resolved light/dark choice, accent, contrast and feedback without reading HKCU.
readonly record struct SignInThemeSettings(bool Dark, ThemeAccent Accent, KeyContrast Contrast, KeyFeedback Feedback, bool FollowWindows = false)
{
    internal const string RegistryPath = @"SOFTWARE\SoftKey";
    internal const string RegistryValue = "Theme";
    internal const string LiveRegistryPath = RegistryPath + @"\LiveTheme";
    internal const string LiveDarkValue = "Dark";
    const int PresentFlag = 0x1000;
    const int DarkFlag = 0x0001;
    const int AccentShift = 1;
    const int AccentMask = 0x000E;
    const int ContrastShift = 4;
    const int ContrastMask = 0x0030;
    const int FeedbackShift = 6;
    const int FeedbackMask = 0x00C0;
    const int FollowWindowsFlag = 0x0100;
    const int KnownMask = PresentFlag | DarkFlag | AccentMask | ContrastMask | FeedbackMask | FollowWindowsFlag;
    static readonly bool ProcessIsSystem = CheckIsSystem();

    static bool CheckIsSystem()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            return identity.IsSystem;
        }
        catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or IOException)
        {
            return true;
        }
    }

    public static SignInThemeSettings Default => new(false, ThemeAccent.Slate, KeyContrast.Standard, KeyFeedback.Standard);

    public void ApplyTo(Settings settings)
    {
        settings.DarkTheme = Dark;
        settings.Appearance = new ThemeOptions(false, Accent, Contrast, Feedback).Validated();
    }

    internal bool IsValid => Enum.IsDefined(Accent) && Enum.IsDefined(Contrast) && Enum.IsDefined(Feedback);

    internal int Encode() => PresentFlag
        | (Dark ? DarkFlag : 0)
        | (((int)Accent << AccentShift) & AccentMask)
        | (((int)Contrast << ContrastShift) & ContrastMask)
        | (((int)Feedback << FeedbackShift) & FeedbackMask)
        | (FollowWindows ? FollowWindowsFlag : 0);

    internal static SignInThemeSettings? Decode(object value)
    {
        if (value is not int bits || (bits & PresentFlag) == 0 || (bits & ~KnownMask) != 0)
            return null;
        var accent = (ThemeAccent)((bits & AccentMask) >> AccentShift);
        var contrast = (KeyContrast)((bits & ContrastMask) >> ContrastShift);
        var feedback = (KeyFeedback)((bits & FeedbackMask) >> FeedbackShift);
        if (!Enum.IsDefined(accent) || !Enum.IsDefined(contrast) || !Enum.IsDefined(feedback))
            return null;
        return new SignInThemeSettings((bits & DarkFlag) != 0, accent, contrast, feedback, (bits & FollowWindowsFlag) != 0);
    }

    internal static bool? ReadWindowsAppsDark()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key?.GetValue("AppsUseLightTheme") is int light && light is 0 or 1)
                return light == 0;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or SecurityException) { }
        return null;
    }

    internal static bool? ReadLiveDark()
    {
        try
        {
            using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = machine.OpenSubKey(LiveRegistryPath);
            if (key?.GetValue(LiveDarkValue, null, RegistryValueOptions.DoNotExpandEnvironmentNames) is int n && n is 0 or 1)
                return n == 1;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException) { }
        return null;
    }

    internal static bool TryWriteLiveDark(bool dark)
    {
        try
        {
            using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = machine.OpenSubKey(LiveRegistryPath, RegistryKeyPermissionCheck.ReadWriteSubTree,
                RegistryRights.QueryValues | RegistryRights.SetValue);
            if (key == null) return false;
            int desired = dark ? 1 : 0;
            if (key.GetValue(LiveDarkValue, null, RegistryValueOptions.DoNotExpandEnvironmentNames) is int current && current == desired)
                return true;
            key.SetValue(LiveDarkValue, desired, RegistryValueKind.DWord);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException) { return false; }
    }

    internal static bool SyncLiveDarkIfFollowing(bool dark) =>
        ReadInstalled() is { FollowWindows: true } && TryWriteLiveDark(dark);

    internal SignInThemeSettings ResolveLive() =>
        ResolveLive(ProcessIsSystem ? null : ReadWindowsAppsDark(), ReadLiveDark());

    internal SignInThemeSettings ResolveLive(bool? userWindowsDark, bool? liveDark) =>
        !FollowWindows ? this : this with { Dark = userWindowsDark ?? liveDark ?? Dark };

    public static SignInThemeSettings? ReadInstalled()
    {
        try
        {
            using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = machine.OpenSubKey(RegistryPath);
            return Decode(key?.GetValue(RegistryValue, null, RegistryValueOptions.DoNotExpandEnvironmentNames));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException) { return null; }
    }

    public static SignInThemeSettings? ReadEffectiveInstalled() =>
        ReadInstalled() is { } installed ? installed.ResolveLive() : null;

    internal bool IsSyncedWith(SignInThemeSettings? installed, bool? liveDark)
    {
        if (installed is not { } current) return false;
        if (!FollowWindows) return current == this;
        return current.FollowWindows && current.Accent == Accent && current.Contrast == Contrast
            && current.Feedback == Feedback && liveDark == Dark;
    }

    public void WriteInstalled(IStartupStore store)
    {
        store.Write(StartupHive.Machine, RegistryPath, RegistryValue, new(Encode(), RegistryValueKind.DWord));
        if (FollowWindows) store.SyncLiveTheme(Dark);
    }

    internal static void EnsureLiveThemeKey(RegistryKey machine64, string userSid, bool dark)
    {
        var user = new SecurityIdentifier(userSid);
        using var key = machine64.CreateSubKey(LiveRegistryPath);
        var security = new RegistrySecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        security.AddAccessRule(new RegistryAccessRule(
            new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
            RegistryRights.FullControl, AccessControlType.Allow));
        security.AddAccessRule(new RegistryAccessRule(
            new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null),
            RegistryRights.FullControl, AccessControlType.Allow));
        if (!user.IsWellKnown(WellKnownSidType.LocalSystemSid))
            security.AddAccessRule(new RegistryAccessRule(
                user, RegistryRights.ReadKey | RegistryRights.SetValue, AccessControlType.Allow));
        key.SetAccessControl(security);
        key.SetValue(LiveDarkValue, dark ? 1 : 0, RegistryValueKind.DWord);
    }
}
