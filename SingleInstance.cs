using System;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;

// One input engine per Windows user and interactive session, including different app copies.
sealed class SingleInstance : IDisposable
{
    readonly Mutex mutex;
    public bool IsOwner { get; }
    public static readonly uint RestoreMessage = RegisterWindowMessage("SoftKey.Restore.66C34CA3-5047-48B9-A866-EFC27DE50418");

    public SingleInstance(string name = null, int waitMilliseconds = 0)
    {
        if (name == null)
        {
            using var identity = WindowsIdentity.GetCurrent();
            name = @"Local\SoftKey.66C34CA3-5047-48B9-A866-EFC27DE50418." + identity.User.Value;
        }
        mutex = new Mutex(false, name);
        try { IsOwner = mutex.WaitOne(waitMilliseconds); }
        catch (AbandonedMutexException) { IsOwner = true; }
    }

    SingleInstance(Mutex mutex, int waitMilliseconds)
    {
        this.mutex = mutex;
        try { IsOwner = mutex.WaitOne(waitMilliseconds); }
        catch (AbandonedMutexException) { IsOwner = true; }
    }

    public static SingleInstance SystemOnly(string name, int waitMilliseconds = 0)
    {
        var security = new MutexSecurity();
        security.AddAccessRule(new MutexAccessRule(
            new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
            MutexRights.FullControl, AccessControlType.Allow));
        var created = MutexAcl.Create(false, name, out _, security);
        try { return new SingleInstance(created, waitMilliseconds); }
        catch { created.Dispose(); throw; }
    }

    public static SingleInstance UserAndAdmins(string name, string sid, int waitMilliseconds = 0)
    {
        var security = new MutexSecurity();
        security.AddAccessRule(new MutexAccessRule(
            new SecurityIdentifier(sid),
            MutexRights.FullControl, AccessControlType.Allow));
        security.AddAccessRule(new MutexAccessRule(
            new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null),
            MutexRights.FullControl, AccessControlType.Allow));
        security.AddAccessRule(new MutexAccessRule(
            new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
            MutexRights.FullControl, AccessControlType.Allow));
        var created = MutexAcl.Create(false, name, out _, security);
        try { return new SingleInstance(created, waitMilliseconds); }
        catch { created.Dispose(); throw; }
    }

    public static void NotifyExisting()
    {
        if (RestoreMessage != 0) PostMessage(new IntPtr(0xFFFF), RestoreMessage, IntPtr.Zero, IntPtr.Zero);
    }

    public void Dispose()
    {
        if (IsOwner) mutex.ReleaseMutex();
        mutex.Dispose();
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessage(string name);
    [DllImport("user32.dll", EntryPoint = "PostMessageW")] static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
}
