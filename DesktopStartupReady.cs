using System;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;

static class DesktopStartupReady
{
    static string Name(string sid, bool loginBroker) =>
        (loginBroker ? @"Local\SoftKey.LoginBrokerReady.v1." : @"Local\SoftKey.DesktopReady.v1.") + sid;

    // The splash can take over the edge indicator before the keyboard is ready for input.
    static string SplashName(string sid) => @"Local\SoftKey.SplashShown.v1." + sid;
    internal static EventWaitHandle CreateSplashSignal(string sid) => CreateSignal(SplashName(sid), null);
    internal static bool IsSplashShown(string sid) => SignalIsSet(SplashName(sid));

    public static EventWaitHandle Create(string sid, bool loginBroker = false)
        => CreateSignal(Name(sid, loginBroker), loginBroker ? sid : null);

    static EventWaitHandle CreateSignal(string name, string brokerSid)
    {
        try
        {
            bool created;
            EventWaitHandle ready;
            if (brokerSid != null)
            {
                var access = new EventWaitHandleSecurity();
                access.AddAccessRule(new EventWaitHandleAccessRule(new SecurityIdentifier(brokerSid),
                    EventWaitHandleRights.FullControl, AccessControlType.Allow));
                access.AddAccessRule(new EventWaitHandleAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null),
                    EventWaitHandleRights.Synchronize, AccessControlType.Allow));
                ready = EventWaitHandleAcl.Create(false, EventResetMode.ManualReset, name, out created, access);
            }
            else ready = new EventWaitHandle(false, EventResetMode.ManualReset, name, out created);
            if (!created) ready.Reset();
            return ready;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or WaitHandleCannotBeOpenedException) { return null; }
    }

    public static bool IsSet(string sid, bool loginBroker = false)
        => SignalIsSet(Name(sid, loginBroker));

    static bool SignalIsSet(string name)
    {
        try
        {
            if (!EventWaitHandleAcl.TryOpenExisting(name, EventWaitHandleRights.Synchronize, out var ready)) return false;
            using (ready) return ready.WaitOne(0);
        }
        catch (UnauthorizedAccessException) { return false; }
    }
}
