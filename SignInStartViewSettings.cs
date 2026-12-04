using System;
using System.IO;
using System.Security;
using Microsoft.Win32;

enum SignInStartView { Alphabetic, Pin }

static class SignInStartViewSettings
{
    internal const string RegistryPath = @"SOFTWARE\SoftKey";
    internal const string RegistryValue = "SignInStartView";

    internal static SignInStartView? Decode(object value)
        => value is int code && Enum.IsDefined((SignInStartView)code) ? (SignInStartView)code : null;

    public static SignInStartView ReadInstalled()
    {
        try
        {
            using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = machine.OpenSubKey(RegistryPath);
            return Decode(key?.GetValue(RegistryValue)) ?? SignInStartView.Alphabetic;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            return SignInStartView.Alphabetic;
        }
    }
}
