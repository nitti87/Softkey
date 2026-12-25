using System;
using System.IO;
using System.Security;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32;

// Protected sign-in theme snapshot written under HKLM so SYSTEM/logon can apply the
// user's resolved light/dark choice, accent, contrast, feedback and style without reading HKCU.
readonly record struct SignInThemeSettings(bool Dark, ThemeAccent Accent, KeyContrast Contrast, KeyFeedback Feedback,
    bool FollowWindows = false, KeyboardStyle Style = KeyboardStyle.Obsidian, int? Depth3D = null, KeyFinish Finish = default, KeyDetails Details = default)
{
    internal const string RegistryPath = @"SOFTWARE\SoftKey";
    internal const string RegistryValue = "Theme";
    internal const string DetailsRegistryValue = "ThemeDetails";
    internal const string LiveRegistryPath = RegistryPath + @"\LiveTheme";
    internal const string LiveDarkValue = "Dark";
    internal const string LiveAccentValue = "Accent";
    const int PresentFlag = 0x1000;
    const int DarkFlag = 0x0001;
    const int AccentShift = 1;
    const int AccentMask = 0x000E;
    const int ContrastShift = 4;
    const int ContrastMask = 0x0030;
    const int FeedbackShift = 6;
    const int FeedbackMask = 0x00C0;
    const int FollowWindowsFlag = 0x0100;
    const int StyleShift = 9;
    const int StyleMask = 0x0600;
    const int DepthShift = 14;
    const int DepthMask = 0x3C000;
    const int FinishShift = 18;
    const int KnownMask = PresentFlag | DarkFlag | AccentMask | ContrastMask | FeedbackMask | FollowWindowsFlag | StyleMask | DepthMask | (-1 << FinishShift);

    // Keep the theme atomic in one DWORD. Two profile bits and four base-7 digits
    // (inherit, 0, 20, 40, 60, 80, 100). A legacy DWORD has all high bits clear.
    static int EncodeFinish(KeyFinish finish)
    {
        static int Digit(int? n) => n.HasValue ? 1 + n.Value / KeyFinish.Step : 0;
        int digits = ((Digit(finish.Dish) * 7 + Digit(finish.Rounding)) * 7 + Digit(finish.Shadow)) * 7 + Digit(finish.Gloss);
        return ((digits << 2) | (int)finish.Profile) << FinishShift;
    }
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

    // Keep details in a companion optional DWORD (absent or 0 = defaults) so the core Theme DWORD stays unchanged.
    internal static int EncodeDetails(KeyDetails details)
    {
        static int Tri(bool? v) => v switch { false => 1, true => 2, _ => 0 };
        return Tri(details.AccentEsc)
            | (Tri(details.HomingMarks) << 2)
            | (Tri(details.MatteTexture) << 4)
            | (details.BoldLegends ? 1 << 6 : 0)
            | (details.TopLeftLegends ? 1 << 7 : 0)
            | (details.LeftLight ? 1 << 8 : 0);
    }

    internal static KeyDetails? DecodeDetails(object value)
    {
        if (value == null) return default(KeyDetails);
        if (value is not int bits || (bits & ~0x1FF) != 0) return null;
        int a = bits & 3, h = (bits >> 2) & 3, m = (bits >> 4) & 3;
        if (a == 3 || h == 3 || m == 3) return null;
        static bool? Tri(int n) => n switch { 1 => false, 2 => true, _ => null };
        return new KeyDetails(Tri(a), Tri(h), (bits & (1 << 6)) != 0, (bits & (1 << 7)) != 0, Tri(m), (bits & (1 << 8)) != 0);
    }

    public static SignInThemeSettings Default => new(false, ThemeAccent.Slate, KeyContrast.Standard, KeyFeedback.Standard);

    public void ApplyTo(Settings settings)
    {
        settings.DarkTheme = Dark;
        settings.Appearance = new ThemeOptions(false, Accent, Contrast, Feedback, Style, Depth3D, Finish, Details).Validated();
    }

    internal bool IsValid => Enum.IsDefined(Accent) && Enum.IsDefined(Contrast) && Enum.IsDefined(Feedback) && Enum.IsDefined(Style)
        && Finish == Finish.Validated()
        && Details == Details.Validated(Style, Finish.Profile)
        && (!Depth3D.HasValue || (Depth3D.Value is >= ThemeOptions.MinDepth3D and <= ThemeOptions.MaxDepth3D
            && Depth3D.Value % ThemeOptions.Depth3DStep == 0));

    internal int Encode()
    {
        int? normDepth = ThemeOptions.NormalizeDepth3D(Depth3D);
        return PresentFlag
            | (Dark ? DarkFlag : 0)
            | (((int)Accent << AccentShift) & AccentMask)
            | (((int)Contrast << ContrastShift) & ContrastMask)
            | (((int)Feedback << FeedbackShift) & FeedbackMask)
            | (FollowWindows ? FollowWindowsFlag : 0)
            | (((int)Style << StyleShift) & StyleMask)
            | EncodeFinish(Finish.Validated())
            | (normDepth.HasValue ? (((normDepth.Value / ThemeOptions.Depth3DStep + 1) << DepthShift) & DepthMask) : 0);
    }

    internal static SignInThemeSettings? Decode(object value)
    {
        if (value is not int bits || (bits & PresentFlag) == 0 || (bits & ~KnownMask) != 0)
            return null;
        var accent = (ThemeAccent)((bits & AccentMask) >> AccentShift);
        var contrast = (KeyContrast)((bits & ContrastMask) >> ContrastShift);
        var feedback = (KeyFeedback)((bits & FeedbackMask) >> FeedbackShift);
        var style = (KeyboardStyle)((bits & StyleMask) >> StyleShift);
        int rawDepth = (bits & DepthMask) >> DepthShift;
        if (!Enum.IsDefined(accent) || !Enum.IsDefined(contrast) || !Enum.IsDefined(feedback) || !Enum.IsDefined(style) || rawDepth > 11)
            return null;
        int? depth = rawDepth == 0 ? null : ThemeOptions.NormalizeDepth3D((rawDepth - 1) * ThemeOptions.Depth3DStep);
        int packed = bits >>> FinishShift;
        int digits = packed >> 2;
        if (digits >= 7 * 7 * 7 * 7) return null;
        int? Next()
        {
            int digit = digits % 7;
            digits /= 7;
            return digit == 0 ? null : (digit - 1) * KeyFinish.Step;
        }
        var finish = new KeyFinish((KeyProfile)(packed & 3), Next(), Next(), Next(), Next());
        return new SignInThemeSettings((bits & DarkFlag) != 0, accent, contrast, feedback, (bits & FollowWindowsFlag) != 0, style, depth, finish.Validated());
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

    internal static ThemeAccent MapWindowsAccent(byte r, byte g, byte b)
    {
        double rf = r / 255.0, gf = g / 255.0, bf = b / 255.0;
        double max = Math.Max(rf, Math.Max(gf, bf));
        double min = Math.Min(rf, Math.Min(gf, bf));
        double chroma = max - min;
        if (chroma < 0.08 || (max > 0 && chroma / max < 0.14))
            return ThemeAccent.Slate;
        double hue;
        if (max == rf) hue = ((gf - bf) / chroma) % 6.0;
        else if (max == gf) hue = (bf - rf) / chroma + 2.0;
        else hue = (rf - gf) / chroma + 4.0;
        hue *= 60.0;
        if (hue < 0) hue += 360.0;
        (ThemeAccent Accent, double Hue)[] anchors =
        [
            (ThemeAccent.Copper, 28.0),
            (ThemeAccent.Petrol, 172.0),
            (ThemeAccent.Slate, 212.0),
            (ThemeAccent.Lavender, 268.0),
            (ThemeAccent.Burgundy, 342.0)
        ];
        var best = ThemeAccent.Slate;
        double bestDist = double.MaxValue;
        foreach (var (accent, anchor) in anchors)
        {
            double diff = Math.Abs(hue - anchor);
            double dist = Math.Min(diff, 360.0 - diff);
            if (dist < bestDist) { bestDist = dist; best = accent; }
        }
        return best;
    }

    internal static ThemeAccent? ReadWindowsAccent()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM");
            if (key?.GetValue("AccentColor") is int abgr)
                return MapWindowsAccent((byte)(abgr & 0xFF), (byte)((abgr >> 8) & 0xFF), (byte)((abgr >> 16) & 0xFF));
            if (key?.GetValue("ColorizationColor") is int argb)
                return MapWindowsAccent((byte)((argb >> 16) & 0xFF), (byte)((argb >> 8) & 0xFF), (byte)(argb & 0xFF));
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

    internal static ThemeAccent? ReadLiveAccent()
    {
        try
        {
            using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = machine.OpenSubKey(LiveRegistryPath);
            if (key?.GetValue(LiveAccentValue, null, RegistryValueOptions.DoNotExpandEnvironmentNames) is int n
                && Enum.IsDefined((ThemeAccent)n))
                return (ThemeAccent)n;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException) { }
        return null;
    }

    internal static bool TryWriteLiveState(bool dark, ThemeAccent accent)
    {
        if (!Enum.IsDefined(accent)) return false;
        try
        {
            using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = machine.OpenSubKey(LiveRegistryPath, RegistryKeyPermissionCheck.ReadWriteSubTree,
                RegistryRights.QueryValues | RegistryRights.SetValue);
            if (key == null) return false;
            int desiredDark = dark ? 1 : 0;
            if (key.GetValue(LiveDarkValue, null, RegistryValueOptions.DoNotExpandEnvironmentNames) is not int curDark || curDark != desiredDark)
                key.SetValue(LiveDarkValue, desiredDark, RegistryValueKind.DWord);
            int desiredAccent = (int)accent;
            if (key.GetValue(LiveAccentValue, null, RegistryValueOptions.DoNotExpandEnvironmentNames) is not int curAccent || curAccent != desiredAccent)
                key.SetValue(LiveAccentValue, desiredAccent, RegistryValueKind.DWord);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException) { return false; }
    }

    internal static bool SyncLiveStateIfFollowing(bool dark, ThemeAccent accent) =>
        ReadInstalled() is { FollowWindows: true } && TryWriteLiveState(dark, accent);

    internal SignInThemeSettings ResolveLive() =>
        ResolveLive(ProcessIsSystem ? null : ReadWindowsAppsDark(), ReadLiveDark(),
            ProcessIsSystem ? null : ReadWindowsAccent(), ReadLiveAccent());

    internal SignInThemeSettings ResolveLive(bool? userWindowsDark, bool? liveDark,
        ThemeAccent? userWindowsAccent = null, ThemeAccent? liveAccent = null) =>
        !FollowWindows ? this : this with
        {
            Dark = userWindowsDark ?? liveDark ?? Dark,
            Accent = userWindowsAccent ?? liveAccent ?? Accent
        };

    public static SignInThemeSettings? ReadInstalled()
    {
        try
        {
            using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = machine.OpenSubKey(RegistryPath);
            if (Decode(key?.GetValue(RegistryValue, null, RegistryValueOptions.DoNotExpandEnvironmentNames)) is not { } theme)
                return null;
            var details = DecodeDetails(key?.GetValue(DetailsRegistryValue, null, RegistryValueOptions.DoNotExpandEnvironmentNames))
                ?? default;
            return theme with { Details = details.Validated(theme.Style, theme.Finish.Profile) };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException) { return null; }
    }

    public static SignInThemeSettings? ReadEffectiveInstalled() =>
        ReadInstalled() is { } installed ? installed.ResolveLive() : null;

    internal bool IsSyncedWith(SignInThemeSettings? installed, bool? liveDark, ThemeAccent? liveAccent)
    {
        if (installed is not { } current) return false;
        int? currentDepth = ThemeOptions.NormalizeDepth3D(current.Depth3D);
        int? targetDepth = ThemeOptions.NormalizeDepth3D(Depth3D);
        var currentDetails = current.Details.Validated(current.Style, current.Finish.Profile);
        var targetDetails = Details.Validated(Style, Finish.Profile);
        if (!FollowWindows)
            return (current with { Depth3D = currentDepth, Details = currentDetails })
                == (this with { Depth3D = targetDepth, Details = targetDetails });
        return current.FollowWindows && current.Contrast == Contrast && current.Feedback == Feedback
            && current.Style == Style && currentDepth == targetDepth && current.Finish == Finish
            && currentDetails == targetDetails
            && liveDark == Dark && liveAccent == Accent;
    }

    public void WriteInstalled(IStartupStore store)
    {
        store.Write(StartupHive.Machine, RegistryPath, RegistryValue, new(Encode(), RegistryValueKind.DWord));
        int encodedDetails = EncodeDetails(Details.Validated(Style, Finish.Profile));
        if (encodedDetails != 0)
            store.Write(StartupHive.Machine, RegistryPath, DetailsRegistryValue, new(encodedDetails, RegistryValueKind.DWord));
        else
            store.DeleteValue(StartupHive.Machine, RegistryPath, DetailsRegistryValue);
        if (FollowWindows) store.SyncLiveTheme(Dark, Accent);
    }

    internal static void EnsureLiveThemeKey(RegistryKey machine64, string userSid, bool dark, ThemeAccent accent)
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
        key.SetValue(LiveAccentValue, (int)accent, RegistryValueKind.DWord);
    }
}
