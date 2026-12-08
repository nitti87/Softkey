using System;
using System.IO;
using System.Security;
using Microsoft.Win32;

readonly record struct SecondaryKeyLegendsSettings(bool Enabled, bool ShowAltGr, bool SlateAltGrColor, bool HighContrast)
{
    const string RegistryPath = @"SOFTWARE\SoftKey";
    const string RegistryValue = "SecondaryKeyLegends";
    const int PresentFlag = 0x100;
    const int EnabledFlag = 0x01;
    const int ShowAltGrFlag = 0x02;
    const int SlateAltGrColorFlag = 0x04;
    const int HighContrastFlag = 0x08;
    const int KnownMask = PresentFlag | EnabledFlag | ShowAltGrFlag | SlateAltGrColorFlag | HighContrastFlag;

    public static SecondaryKeyLegendsSettings Default => new(true, true, true, false);

    public static SecondaryKeyLegendsSettings From(Settings settings) =>
        new(settings.SecondaryKeyLegendsEnabled, settings.SecondaryAltGrLegendsEnabled,
            settings.SecondaryAltGrSlateColor, settings.SecondaryKeyLegendsHighContrast);

    public void ApplyTo(Settings settings)
    {
        settings.SecondaryKeyLegendsEnabled = Enabled;
        settings.SecondaryAltGrLegendsEnabled = ShowAltGr;
        settings.SecondaryAltGrSlateColor = SlateAltGrColor;
        settings.SecondaryKeyLegendsHighContrast = HighContrast;
    }

    internal int Encode() => PresentFlag
        | (Enabled ? EnabledFlag : 0)
        | (ShowAltGr ? ShowAltGrFlag : 0)
        | (SlateAltGrColor ? SlateAltGrColorFlag : 0)
        | (HighContrast ? HighContrastFlag : 0);

    internal static SecondaryKeyLegendsSettings? Decode(object value)
    {
        if (value is not int bits || (bits & PresentFlag) == 0 || (bits & ~KnownMask) != 0)
            return null;

        return new SecondaryKeyLegendsSettings(
            (bits & EnabledFlag) != 0,
            (bits & ShowAltGrFlag) != 0,
            (bits & SlateAltGrColorFlag) != 0,
            (bits & HighContrastFlag) != 0);
    }

    public static SecondaryKeyLegendsSettings? ReadInstalled()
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
