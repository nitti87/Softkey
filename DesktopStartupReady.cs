using System;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;

static class DesktopStartupReady
{
    static string Name(string sid, bool loginBroker) =>
        (loginBroker ? @"Local\SoftKey.LoginBrokerReady.v1." : @"Local\SoftKey.DesktopReady.v1.") + sid;

    public static EventWaitHandle Create(string sid, bool loginBroker = false)
    {
        try
        {
            string name = Name(sid, loginBroker);
            bool created;
            EventWaitHandle ready;
            if (loginBroker)
            {
                var access = new EventWaitHandleSecurity();
                access.AddAccessRule(new EventWaitHandleAccessRule(new SecurityIdentifier(sid),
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
    {
        try
        {
            if (!EventWaitHandleAcl.TryOpenExisting(Name(sid, loginBroker), EventWaitHandleRights.Synchronize, out var ready)) return false;
            using (ready) return ready.WaitOne(0);
        }
        catch (UnauthorizedAccessException) { return false; }
    }
}
