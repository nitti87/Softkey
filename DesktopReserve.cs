using System;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Threading;

static class DesktopReserve
{
    internal const string SafeArgument = "--safe-mode";
    internal const string ProbeArgument = "--verify-safe-desktop";
    internal const string PrepareArgument = "--prepare-desktop-reserve";
    internal const string RepairArgument = "--repair-desktop";
    internal const string RescueArgument = "--rescue-desktop";

    static string MainDirectory => SoftKeyUpdateInstaller.ExpectedMainDirectory();
    static DesktopReserveStore Store(string root) => new(root, StartupTrust.ProtectedDirectory, StartupTrust.Verify);
    static bool Same(string a, string b) => string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(a)),
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(b)), StringComparison.OrdinalIgnoreCase);

    internal static int Prepare()
    {
        if (!Same(AppContext.BaseDirectory, MainDirectory) || !SoftKeyUpdateInstaller.IsAdministrator()) return 3;
        PublishInstalled(MainDirectory);
        return 0;
    }

    // Called by the signed installer while it holds the installation lock.
    internal static void SeedMissing(string main)
    {
        if (!Store(main).HasCatalog) PublishInstalled(main);
    }

    internal static void PublishInstalled(string main)
    {
        if (!Same(main, MainDirectory) || !SoftKeyUpdateInstaller.IsAdministrator()
            || !File.Exists(Path.Combine(main, ".install.lock")) || SoftKeyUpdateRecovery.IsPending(main))
            throw new InvalidOperationException("Reservversionen kräver en slutförd installation.");
        new StartupInstallation(main, main).Validate(false, true);
        Store(main).Publish(path => SoftKeyUpdateInstaller.RunStartupProbe(
            Path.Combine(path, "SoftKey.exe"), new[] { ProbeArgument }, 0));
    }

    internal static int RepairInstalled()
    {
        if (!SoftKeyUpdateInstaller.IsAdministrator()) return 3;
        string main = MainDirectory;
        StartupTrust.ProtectedDirectory(main);
        using var installationLock = SoftKeyUpdateInstaller.AcquireInstallLock(main);
        if (SoftKeyUpdateRecovery.IsPending(main)) return 4;
        var store = Store(main);
        if (!Same(store.Verified(store.Read().Current), AppContext.BaseDirectory)) return 3;
        store.Repair();
        new StartupInstallation(main, main).Validate(false, true);
        LogonDiagnostics.Record("desktop-repair-complete");
        return 0;
    }

    internal static int ManualRescue()
    {
        if (SoftKeyUpdateInstaller.IsAdministrator()) return 3;
        using var identity = WindowsIdentity.GetCurrent();
        return TryStart(identity.User.Value) ? 0 : 1;
    }

    static bool Free()
    {
        using var existing = new SingleInstance();
        return existing.IsOwner;
    }

    static bool Available(string main, CancellationToken token) => !token.IsCancellationRequested
        && StartupLauncher.IsUnlockedDesktop() && !File.Exists(Path.Combine(main, ".install.lock"))
        && !SoftKeyUpdateRecovery.IsPending(main);

    // Reuse the normal launch mutex. Do not terminate an unresponsive or deliberately hidden keyboard.
    internal static bool TryStart(string sid, CancellationToken token = default)
    {
        try
        {
            string main = MainDirectory;
            if (!Available(main, token)) return false;
            var store = Store(main);
            if (!Same(AppContext.BaseDirectory, main)
                && !Same(AppContext.BaseDirectory, store.Verified(store.Read().Current))) return false;
            using var launch = new SingleInstance(StartupLauncher.LaunchMutex(sid), waitMilliseconds: 1500);
            if (!launch.IsOwner || !Available(main, token) || !Free()) return DesktopStartupReady.IsSet(sid);

            DesktopReserveStore.Catalog catalog = null;
            try { catalog = store.Read(); }
            catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex)) { }
            bool Start(string root)
            {
                var installation = new StartupInstallation(root, root);
                installation.Validate(false, true);
                if (!Available(main, token) || !Free()) return false;
                if (!StartupLauncher.LaunchWithoutExplorer(installation, SafeArgument)
                    && !StartupLauncher.LaunchFromExplorer(installation, SafeArgument)) return false;
                var clock = Stopwatch.StartNew();
                bool appeared = false;
                while (clock.ElapsedMilliseconds < 12000)
                {
                    if (DesktopStartupReady.IsSet(sid)) return true;
                    if (!Available(main, token)) return false;
                    if (!Free()) appeared = true;
                    else if (appeared) break;
                    Thread.Sleep(100);
                }
                return false;
            }

            bool started = TryCandidates(store, catalog, main, () => Available(main, token) && Free(), Start, copy =>
            {
                // Ready dismisses Kantstart and cancels its launch token. Recheck the live desktop.
                if (Available(main, CancellationToken.None) && DesktopStartupReady.IsSet(sid))
                    RequestRepair(store, copy);
            });
            return started || DesktopStartupReady.IsSet(sid);
        }
        catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex))
        {
            Trace.TraceWarning("SoftKey rescue failed ({0}).", ex.GetType().Name);
            return false;
        }
    }

    internal static bool TryCandidates(DesktopReserveStore store, DesktopReserveStore.Catalog catalog,
        string main, Func<bool> available, Func<string, bool> start, Action<DesktopReserveStore.Generation> repair)
    {
        bool Try(Func<string> getPath)
        {
            try { return available() && start(getPath()); }
            catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex))
            {
                Trace.TraceWarning("SoftKey reserve unavailable ({0}).", ex.GetType().Name);
                return false;
            }
        }

        bool current = catalog != null && store.IsCurrent(catalog.Current);
        bool damaged = false;
        if (current)
        {
            try { damaged = store.Damaged(catalog.Current).Count > 0; }
            catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex)) { damaged = true; }
        }
        if (!damaged && Try(() => main)) return true;
        if (catalog == null) return false;
        // A stale generation can still run in isolation but must never repair a newer install.
        if ((damaged || !current) && Try(() => store.Verified(catalog.Current)))
        {
            if (damaged) repair(catalog.Current);
            return true;
        }
        return catalog.Previous != null && Try(() => store.Verified(catalog.Previous));
    }

    static void RequestRepair(DesktopReserveStore store, DesktopReserveStore.Generation copy)
    {
        try
        {
            string root = store.Verified(copy);
            using var repair = Process.Start(new ProcessStartInfo(Path.Combine(root, "SoftKey.Startup.exe"))
            {
                Arguments = RepairArgument, WorkingDirectory = root, UseShellExecute = true, Verb = "runas"
            });
        }
        catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex))
        {
            LogonDiagnostics.Record("desktop-repair-deferred");
        }
    }
}
