// NEXUS Optimizer - System Monitor Service
// MIT License
// All data comes from actual OS counters — no fake or simulated values.

using NexusOptimizer.Core.Models;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;

namespace NexusOptimizer.SystemMonitor;

/// <summary>
/// Provides real-time system metrics using Windows APIs and WMI.
/// </summary>
public sealed class SystemMonitorService : IMemoryStatisticsProvider, IDisposable
{
    private static readonly string[] CachedMemoryCounterNames =
    [
        "Cache Bytes",
        "Modified Page List Bytes",
        "Standby Cache Reserve Bytes",
        "Standby Cache Normal Priority Bytes"
    ];

    private readonly object _cachedMemoryLock = new();
    private PerformanceCounterWrapper? _cpuCounter;
    private System.Diagnostics.PerformanceCounter[]? _cachedMemoryCounters;
    private bool _disposed;

    // Native API for memory status
    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    // Cached static info (rarely changes)
    private string? _cpuModel;
    private string? _gpuModel;
    private string? _windowsVersion;
    private string? _architecture;

    public SystemMonitorService()
    {
        try
        {
            _cpuCounter = new PerformanceCounterWrapper();
            // Throw-away first read (always returns 0 for perf counters)
            _cpuCounter.NextValue();
        }
        catch
        {
            // Will fall back to 0 if performance counter fails to initialize
            _cpuCounter = null;
        }
    }

    /// <summary>Collects a fresh snapshot of system metrics.</summary>
    public async Task<SystemInfo> GetSystemInfoAsync()
    {
        var memTask = Task.Run(GetMemoryStatus);
        var diskTask = Task.Run(GetDiskUsage);
        var staticTask = Task.Run(GetStaticInfo);
        double cpu = await GetCpuUsageAsync();
        var mem = await memTask;
        var (diskPct, totalDisk, freeDisk) = await diskTask;
        var (cpuModel, gpuModel, winVer, arch) = await staticTask;

        return new SystemInfo
        {
            CpuUsagePercent  = cpu,
            RamUsagePercent  = mem.dwMemoryLoad,
            TotalRamBytes    = mem.ullTotalPhys,
            AvailableRamBytes = mem.ullAvailPhys,
            DiskUsagePercent = diskPct,
            TotalDiskBytes   = totalDisk,
            FreeDiskBytes    = freeDisk,
            CpuModel         = cpuModel,
            GpuModel         = gpuModel,
            WindowsVersion   = winVer,
            Uptime           = GetUptime(),
            Architecture     = arch
        };
    }

    public Task<PhysicalMemoryInfo?> GetPhysicalMemoryInfoAsync(CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            var status = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
            if (!GlobalMemoryStatusEx(ref status) ||
                status.ullTotalPhys == 0 ||
                status.ullAvailPhys > status.ullTotalPhys)
            {
                return null;
            }

            var usedBytes = status.ullTotalPhys - status.ullAvailPhys;
            var usagePercent = (double)usedBytes / status.ullTotalPhys * 100.0;
            if (!double.IsFinite(usagePercent) || usagePercent is < 0 or > 100)
                return null;

            return new PhysicalMemoryInfo(
                status.ullTotalPhys,
                usedBytes,
                status.ullAvailPhys,
                usagePercent);
        }, cancellationToken);
    }

    public Task<ulong?> GetCachedMemoryBytesAsync(
        ulong totalPhysicalBytes,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(() => ReadCachedMemoryBytes(totalPhysicalBytes, cancellationToken), cancellationToken);
    }

    private ulong? ReadCachedMemoryBytes(ulong totalPhysicalBytes, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_cachedMemoryLock)
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(SystemMonitorService));

            _cachedMemoryCounters ??= CreateCachedMemoryCounters();
            var counters = _cachedMemoryCounters;
            var values = new CachedMemoryCounterValues(
                counters[0].RawValue,
                counters[1].RawValue,
                counters[2].RawValue,
                counters[3].RawValue,
                counters[4].RawValue);

            cancellationToken.ThrowIfCancellationRequested();
            return CachedMemoryCalculator.Calculate(values, totalPhysicalBytes);
        }
    }

    private static System.Diagnostics.PerformanceCounter[] CreateCachedMemoryCounters()
    {
        var counters = new List<System.Diagnostics.PerformanceCounter>(5);
        try
        {
            foreach (var counterName in CachedMemoryCounterNames)
                counters.Add(new System.Diagnostics.PerformanceCounter("Memory", counterName, readOnly: true));

            try
            {
                counters.Add(new System.Diagnostics.PerformanceCounter(
                    "Memory",
                    "Standby Cache Core Bytes",
                    readOnly: true));
            }
            catch (InvalidOperationException)
            {
                counters.Add(new System.Diagnostics.PerformanceCounter(
                    "Memory",
                    "Standby Cache Code Bytes",
                    readOnly: true));
            }

            return [.. counters];
        }
        catch
        {
            foreach (var counter in counters)
                counter.Dispose();
            throw;
        }
    }

    private async Task<double> GetCpuUsageAsync()
    {
        if (_cpuCounter is not null)
        {
            try { return await Task.Run(() => (double)_cpuCounter.NextValue()); }
            catch { }
        }
        return 0.0;
    }

    private MEMORYSTATUSEX GetMemoryStatus()
    {
        var status = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        GlobalMemoryStatusEx(ref status);
        return status;
    }

    private (double pct, ulong total, ulong free) GetDiskUsage()
    {
        try
        {
            var root = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
            var drive = new DriveInfo(root);
            ulong total = (ulong)drive.TotalSize;
            ulong free  = (ulong)drive.AvailableFreeSpace;
            double pct  = total == 0 ? 0 : (double)(total - free) / total * 100.0;
            return (pct, total, free);
        }
        catch { return (0, 0, 0); }
    }

    private async Task<(string cpu, string gpu, string win, string arch)> GetStaticInfo()
    {
        if (_cpuModel is not null)
            return (_cpuModel, _gpuModel!, _windowsVersion!, _architecture!);

        return await Task.Run(() =>
        {
            string cpu  = GetWmiValue("Win32_Processor",      "Name") ?? "Unknown CPU";
            string gpu  = GetWmiValue("Win32_VideoController", "Name") ?? "Unknown GPU";
            string win  = GetWindowsFriendlyName();
            string arch = Environment.Is64BitOperatingSystem ? "x64 (64-bit)" : "x86 (32-bit)";

            _cpuModel       = cpu;
            _gpuModel       = gpu;
            _windowsVersion = win;
            _architecture   = arch;

            return (cpu, gpu, win, arch);
        });
    }

    private static string? GetWmiValue(string wmiClass, string property)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher($"SELECT {property} FROM {wmiClass}");
            foreach (ManagementObject obj in searcher.Get())
                return obj[property]?.ToString()?.Trim();
        }
        catch { }
        return null;
    }

    private static string GetWindowsFriendlyName()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                @"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            if (key is not null)
            {
                var productName    = key.GetValue("ProductName")?.ToString() ?? "";
                var displayVersion = key.GetValue("DisplayVersion")?.ToString() ?? "";
                var osVer = $"{Environment.OSVersion.Version.Major}.{Environment.OSVersion.Version.Minor}";

                // Windows 11 keeps "Windows 10" in ProductName for compatibility;
                // build 22000 and later is Windows 11.
                if (Environment.OSVersion.Version.Build >= 22000)
                {
                    productName = string.IsNullOrEmpty(productName)
                        ? "Windows 11"
                        : productName.Replace("Windows 10", "Windows 11", StringComparison.OrdinalIgnoreCase);
                }

                return string.IsNullOrEmpty(displayVersion)
                    ? $"{productName} ({osVer})"
                    : $"{productName} {displayVersion} ({osVer})";
            }
        }
        catch { }
        return Environment.OSVersion.VersionString;
    }

    private static TimeSpan GetUptime()
    {
        try { return TimeSpan.FromMilliseconds(Environment.TickCount64); }
        catch { return TimeSpan.Zero; }
    }

    public void Dispose()
    {
        lock (_cachedMemoryLock)
        {
            if (_disposed) return;
            _disposed = true;
            if (_cachedMemoryCounters is not null)
            {
                foreach (var counter in _cachedMemoryCounters)
                    counter.Dispose();
                _cachedMemoryCounters = null;
            }
        }

        _cpuCounter?.Dispose();
    }
}

/// <summary>Thin wrapper to avoid TypeLoadException if perf counters unavailable.</summary>
internal sealed class PerformanceCounterWrapper : IDisposable
{
    private readonly System.Diagnostics.PerformanceCounter _counter;

    public PerformanceCounterWrapper()
    {
        _counter = new System.Diagnostics.PerformanceCounter("Processor", "% Processor Time", "_Total");
    }

    public float NextValue() => _counter.NextValue();
    public void Dispose()   => _counter.Dispose();
}
