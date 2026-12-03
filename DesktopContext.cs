using System;
using System.Runtime.InteropServices;

// Read desktop identities; never switch desktops or alter their security descriptors.
static class DesktopContext
{
    [ThreadStatic] static IntPtr cachedThreadDesktop;
    [ThreadStatic] static string cachedThreadDesktopName;

    public static string CurrentName
    {
        get
        {
            IntPtr handle = GetThreadDesktop(GetCurrentThreadId());
            if (handle == IntPtr.Zero) return "";
            if (handle == cachedThreadDesktop && cachedThreadDesktopName is { Length: > 0 })
                return cachedThreadDesktopName;
            string resolved = Name(handle);
            if (resolved.Length > 0)
            {
                cachedThreadDesktop = handle;
                cachedThreadDesktopName = resolved;
            }
            return resolved;
        }
    }

    public static bool IsSecure => string.Equals(CurrentName, "Winlogon", StringComparison.OrdinalIgnoreCase);

    public static bool IsCurrentInputDesktop
    {
        get
        {
            string current = CurrentName;
            if (current.Length == 0) return false;
            IntPtr input = OpenInputDesktop(0, false, 1); // DESKTOP_READOBJECTS
            if (input == IntPtr.Zero) return false;
            try
            {
                Span<char> buffer = stackalloc char[128];
                if (TryReadName(input, buffer, out var span))
                    return span.Length > 0 && span.Equals(current.AsSpan(), StringComparison.OrdinalIgnoreCase);
                string fallback = NameSlow(input);
                return fallback.Length > 0 && string.Equals(current, fallback, StringComparison.OrdinalIgnoreCase);
            }
            finally { CloseDesktop(input); }
        }
    }

    static string Name(IntPtr desktop)
    {
        if (desktop == IntPtr.Zero) return "";
        Span<char> buffer = stackalloc char[128];
        return TryReadName(desktop, buffer, out var span) ? new string(span) : NameSlow(desktop);
    }

    static bool TryReadName(IntPtr desktop, Span<char> buffer, out ReadOnlySpan<char> value)
    {
        if (GetUserObjectInformation(desktop, 2, ref MemoryMarshal.GetReference(buffer), buffer.Length * sizeof(char), out _))
        {
            int end = buffer.IndexOf('\0');
            value = end >= 0 ? buffer[..end] : buffer;
            return true;
        }
        value = default;
        return false;
    }

    static string NameSlow(IntPtr desktop)
    {
        GetUserObjectInformation(desktop, 2, ref UnsafeNullRef(), 0, out int bytesNeeded);
        if (bytesNeeded <= 0 || bytesNeeded > 4096) return "";
        char[] heap = new char[(bytesNeeded / sizeof(char)) + 2];
        if (!GetUserObjectInformation(desktop, 2, ref heap[0], heap.Length * sizeof(char), out _)) return "";
        int end = Array.IndexOf(heap, '\0');
        return new string(heap, 0, end >= 0 ? end : heap.Length);
    }

    static ref char UnsafeNullRef() => ref System.Runtime.CompilerServices.Unsafe.NullRef<char>();

    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint thread);
    [DllImport("user32.dll", SetLastError = true)] static extern IntPtr OpenInputDesktop(uint flags, bool inherit, uint access);
    [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("user32.dll", EntryPoint = "GetUserObjectInformationW", ExactSpelling = true, SetLastError = true)]
    static extern bool GetUserObjectInformation(IntPtr obj, int index, ref char value, int length, out int needed);
}
