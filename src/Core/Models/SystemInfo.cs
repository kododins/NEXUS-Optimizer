// NEXUS Optimizer - SystemInfo model
// MIT License

namespace NexusOptimizer.Core.Models;

/// <summary>Snapshot of real-time system metrics.</summary>
public sealed class SystemInfo
{
    public double CpuUsagePercent { get; init; }
    public double RamUsagePercent { get; init; }
    public ulong TotalRamBytes { get; init; }
    public ulong AvailableRamBytes { get; init; }
    public double DiskUsagePercent { get; init; }
    public ulong TotalDiskBytes { get; init; }
    public ulong FreeDiskBytes { get; init; }
    public string CpuModel { get; init; } = string.Empty;
    public string GpuModel { get; init; } = string.Empty;
    public string WindowsVersion { get; init; } = string.Empty;
    public TimeSpan Uptime { get; init; }
    public string Architecture { get; init; } = string.Empty;

    // Computed display helpers
    public string RamUsageDisplay =>
        $"{FormatBytes(TotalRamBytes - AvailableRamBytes)} / {FormatBytes(TotalRamBytes)}";
    public string DiskUsageDisplay =>
        $"{FormatBytes(TotalDiskBytes - FreeDiskBytes)} / {FormatBytes(TotalDiskBytes)}";
    public string UptimeDisplay =>
        $"{(int)Uptime.TotalHours}h {Uptime.Minutes}m {Uptime.Seconds}s";

    private static string FormatBytes(ulong bytes)
    {
        const double gb = 1024.0 * 1024 * 1024;
        const double mb = 1024.0 * 1024;
        return bytes >= (ulong)gb
            ? $"{bytes / gb:F1} GB"
            : $"{bytes / mb:F0} MB";
    }
}

public sealed record PhysicalMemoryInfo(
    ulong TotalBytes,
    ulong UsedBytes,
    ulong AvailableBytes,
    double UsagePercent);
