using System.ComponentModel;
using System.Runtime.InteropServices;

namespace NexusOptimizer.SystemMonitor;

public sealed class WindowsCurrentProcessWorkingSetTrimmer : ICurrentProcessWorkingSetTrimmer
{
    public bool IsAvailable => OperatingSystem.IsWindows();

    public bool TryTrim(out string? error)
    {
        if (!IsAvailable)
        {
            error = "Windows working-set trimming is unavailable on this operating system.";
            return false;
        }

        if (EmptyWorkingSet(GetCurrentProcess()))
        {
            error = null;
            return true;
        }

        error = new Win32Exception(Marshal.GetLastWin32Error()).Message;
        return false;
    }

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();

    [DllImport("psapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EmptyWorkingSet(IntPtr process);
}
