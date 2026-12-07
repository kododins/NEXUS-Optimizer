namespace NexusOptimizer.SystemMonitor;

public readonly record struct CachedMemoryCounterValues(
    long? CacheBytes,
    long? ModifiedPageListBytes,
    long? StandbyCacheReserveBytes,
    long? StandbyCacheNormalPriorityBytes,
    long? StandbyCacheCoreOrCodeBytes);

public static class CachedMemoryCalculator
{
    // Mirrors the documented Task Manager Cached value, not physical available memory.
    public static ulong? Calculate(CachedMemoryCounterValues counters, ulong totalPhysicalBytes)
    {
        if (totalPhysicalBytes == 0)
            return null;

        ulong total = 0;
        foreach (var value in new[]
                 {
                     counters.CacheBytes,
                     counters.ModifiedPageListBytes,
                     counters.StandbyCacheReserveBytes,
                     counters.StandbyCacheNormalPriorityBytes,
                     counters.StandbyCacheCoreOrCodeBytes
                 })
        {
            if (value is not long bytes || bytes < 0)
                return null;

            try
            {
                total = checked(total + (ulong)bytes);
            }
            catch (OverflowException)
            {
                return null;
            }
        }

        return total <= totalPhysicalBytes ? total : null;
    }
}
