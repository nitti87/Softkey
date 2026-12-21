using System;
using System.IO;
using System.Security;
using Microsoft.Win32;

// Protected sign-in theme snapshot written under HKLM so SYSTEM/logon can apply the
// user's resolved light/dark choice, accent, contrast and feedback without reading HKCU.
readonly record struct SignInThemeSettings(bool Dark, ThemeAccent Accent, KeyContrast Contrast, KeyFeedback Feedback)
{
    internal const string RegistryPath = @"SOFTWARE\SoftKey";
    internal const string RegistryValue = "Theme";
    const int PresentFlag = 0x1000;
    const int DarkFlag = 0x0001;
    const int AccentShift = 1;
    const int AccentMask = 0x000E;
    const int ContrastShift = 4;
    const int ContrastMask = 0x0030;
    const int FeedbackShift = 6;
    const int FeedbackMask = 0x00C0;
    const int KnownMask = PresentFlag | DarkFlag | AccentMask | ContrastMask | FeedbackMask;

    public static SignInThemeSettings Default => new(false, ThemeAccent.Slate, KeyContrast.Standard, KeyFeedback.Standard);

    public static SignInThemeSettings From(ThemeChoice choice)
    {
        var resolved = choice.Resolve();
        var options = resolved.Options.Validated();
        return new(resolved.Dark, options.Accent, options.Contrast, options.Feedback);
    }

    public ThemeChoice ToThemeChoice() => new(Dark, new ThemeOptions(false, Accent, Contrast, Feedback).Validated());

    public void ApplyTo(Settings settings)
    {
        settings.DarkTheme = Dark;
        settings.Appearance = new ThemeOptions(false, Accent, Contrast, Feedback).Validated();
    }

    internal int Encode() => PresentFlag
        | (Dark ? DarkFlag : 0)
        | (((int)Accent << AccentShift) & AccentMask)
        | (((int)Contrast << ContrastShift) & ContrastMask)
        | (((int)Feedback << FeedbackShift) & FeedbackMask);

    internal static SignInThemeSettings? Decode(object value)
    {
        if (value is not int bits || (bits & PresentFlag) == 0 || (bits & ~KnownMask) != 0)
            return null;
        var accent = (ThemeAccent)((bits & AccentMask) >> AccentShift);
        var contrast = (KeyContrast)((bits & ContrastMask) >> ContrastShift);
        var feedback = (KeyFeedback)((bits & FeedbackMask) >> FeedbackShift);
        if (!Enum.IsDefined(accent) || !Enum.IsDefined(contrast) || !Enum.IsDefined(feedback))
            return null;
        return new SignInThemeSettings((bits & DarkFlag) != 0, accent, contrast, feedback);
    }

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

    public void WriteInstalled(IStartupStore store) =>
        store.Write(StartupHive.Machine, RegistryPath, RegistryValue, new(Encode(), RegistryValueKind.DWord));
}
