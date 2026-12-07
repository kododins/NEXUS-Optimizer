using NexusOptimizer.SystemMonitor;

namespace NexusOptimizer.Tests;

public sealed class MemoryMonitoringTests
{
    [Fact]
    public void CachedMemoryCalculator_SumsTaskManagerCacheCounters()
    {
        var counters = new CachedMemoryCounterValues(
            CacheBytes: 100,
            ModifiedPageListBytes: 20,
            StandbyCacheReserveBytes: 5,
            StandbyCacheNormalPriorityBytes: 10,
            StandbyCacheCoreOrCodeBytes: 15);

        Assert.Equal((ulong)150, CachedMemoryCalculator.Calculate(counters, totalPhysicalBytes: 1_000));
    }

    [Fact]
    public void CachedMemoryCalculator_ReturnsUnavailableForMissingOrNegativeCounters()
    {
        var missingCounter = new CachedMemoryCounterValues(1, 2, 3, 4, null);
        var negativeCounter = new CachedMemoryCounterValues(1, 2, 3, 4, -1);

        Assert.Null(CachedMemoryCalculator.Calculate(missingCounter, totalPhysicalBytes: 1_000));
        Assert.Null(CachedMemoryCalculator.Calculate(negativeCounter, totalPhysicalBytes: 1_000));
    }

    [Fact]
    public void CachedMemoryCalculator_RejectsZeroCapacityExcessAndOverflow()
    {
        var largerThanPhysical = new CachedMemoryCounterValues(8, 1, 1, 1, 1);
        var overflowing = new CachedMemoryCounterValues(
            long.MaxValue,
            long.MaxValue,
            long.MaxValue,
            long.MaxValue,
            long.MaxValue);
        var empty = new CachedMemoryCounterValues(0, 0, 0, 0, 0);

        Assert.Null(CachedMemoryCalculator.Calculate(empty, totalPhysicalBytes: 0));
        Assert.Null(CachedMemoryCalculator.Calculate(largerThanPhysical, totalPhysicalBytes: 10));
        Assert.Null(CachedMemoryCalculator.Calculate(overflowing, totalPhysicalBytes: ulong.MaxValue));
        Assert.Equal((ulong)0, CachedMemoryCalculator.Calculate(empty, totalPhysicalBytes: 1));
    }

    [Fact]
    public async Task GetPhysicalMemoryInfoAsync_ReturnsConsistentPhysicalMemoryValues()
    {
        using var monitor = new SystemMonitorService();

        var memory = await monitor.GetPhysicalMemoryInfoAsync();

        Assert.NotNull(memory);
        Assert.True(memory.TotalBytes > 0);
        Assert.Equal(memory.TotalBytes, memory.UsedBytes + memory.AvailableBytes);
        Assert.InRange(memory.UsagePercent, 0, 100);
        Assert.Equal(
            (double)memory.UsedBytes / memory.TotalBytes * 100.0,
            memory.UsagePercent,
            precision: 10);
    }
}
