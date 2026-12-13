using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Security;

enum WindowsStart { Unknown, Normal, Interrupted, UnfinishedSession }

static class WindowsRestartCheck
{
    internal sealed record Run(long EstimatedBoot, bool Closed);
    internal static long EstimatedBoot() => DateTime.UtcNow.Ticks - TimeSpan.FromMilliseconds(Environment.TickCount64).Ticks;
    internal static WindowsStart WithPreviousRun(WindowsStart signal, Run previous, long boot)
        => signal == WindowsStart.Unknown && previous is { Closed: false, EstimatedBoot: > 0 }
            && boot - previous.EstimatedBoot > TimeSpan.TicksPerMinute
            ? WindowsStart.UnfinishedSession : signal;

    // Only metadata for the current boot. Never read event messages, memory dumps or input.
    internal static WindowsStart Classify(IEnumerable<(string Provider, int Id)> newestFirst)
    {
        bool interrupted = false;
        foreach (var item in newestFirst)
        {
            if (item is ("Microsoft-Windows-Kernel-General", 12))
                return interrupted ? WindowsStart.Interrupted : WindowsStart.Normal;
            if (item is ("Microsoft-Windows-Kernel-Power", 41) or ("EventLog", 6008)) interrupted = true;
        }
        return WindowsStart.Unknown;
    }

    static IEnumerable<(string, int)> ReadEvents(Action<long> boot)
    {
        const string filter = "*[System[(Provider[@Name='Microsoft-Windows-Kernel-General'] and EventID=12)"
            + " or (Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=41)"
            + " or (Provider[@Name='EventLog'] and EventID=6008)]]";
        using var reader = new EventLogReader(new EventLogQuery("System", PathType.LogName, filter)
            { ReverseDirection = true }) { BatchSize = 4 };
        for (int i = 0; i < 16; i++)
        {
            using var entry = reader.ReadEvent(TimeSpan.FromSeconds(2));
            if (entry == null) yield break;
            if (entry.Id == 12 && entry.TimeCreated is DateTime time) boot(time.ToUniversalTime().Ticks);
            yield return (entry.ProviderName, entry.Id);
        }
    }

    internal static (WindowsStart State, long Boot) Read()
    {
        long boot = 0;
        try { return (Classify(ReadEvents(time => boot = time)), boot); }
        catch (Exception ex) when (ex is EventLogException or UnauthorizedAccessException or SecurityException
            or IOException or InvalidOperationException or PlatformNotSupportedException) { return (WindowsStart.Unknown, 0); }
    }
}
