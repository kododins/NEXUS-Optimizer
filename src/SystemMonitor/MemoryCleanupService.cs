using NexusOptimizer.Core.Models;
using NexusOptimizer.Services;

namespace NexusOptimizer.SystemMonitor;

public interface IMemoryStatisticsProvider
{
    Task<PhysicalMemoryInfo?> GetPhysicalMemoryInfoAsync(CancellationToken cancellationToken = default);

    Task<ulong?> GetCachedMemoryBytesAsync(
        ulong totalPhysicalBytes,
        CancellationToken cancellationToken = default);
}

public interface ICurrentProcessWorkingSetTrimmer
{
    bool IsAvailable { get; }
    bool TryTrim(out string? error);
}

public interface IMemoryCleanupService
{
    Task<MemoryCleanupResult> TrimCurrentProcessAsync(CancellationToken cancellationToken = default);
}

public enum MemoryCleanupOutcome
{
    Succeeded,
    PartialSuccess,
    Failed,
    Unavailable,
    Cancelled
}

public sealed record MemoryCleanupSnapshot(
    PhysicalMemoryInfo? PhysicalMemory,
    ulong? CachedMemoryBytes);

public sealed record MemoryCleanupResult(
    DateTimeOffset Timestamp,
    MemoryCleanupOutcome Outcome,
    MemoryCleanupSnapshot? Before,
    MemoryCleanupSnapshot? After,
    string Message)
{
    public long? UsedMemoryDeltaBytes => CalculateDifference(
        Before?.PhysicalMemory?.UsedBytes,
        After?.PhysicalMemory?.UsedBytes);

    public long? AvailableMemoryDeltaBytes => CalculateDifference(
        Before?.PhysicalMemory?.AvailableBytes,
        After?.PhysicalMemory?.AvailableBytes);

    public long? CachedMemoryDeltaBytes => CalculateDifference(
        Before?.CachedMemoryBytes,
        After?.CachedMemoryBytes);

    public static long? CalculateDifference(ulong? before, ulong? after)
    {
        if (before is null || after is null)
            return null;

        var difference = (decimal)after.Value - before.Value;
        if (difference < long.MinValue || difference > long.MaxValue)
            return null;

        return (long)difference;
    }
}

public sealed class MemoryCleanupService : IMemoryCleanupService
{
    private const string LogCategory = "Memory Manager";

    private readonly IMemoryStatisticsProvider _statistics;
    private readonly ICurrentProcessWorkingSetTrimmer _trimmer;
    private readonly IMemoryCleanupLogger _logger;

    public MemoryCleanupService(
        IMemoryStatisticsProvider statistics,
        ICurrentProcessWorkingSetTrimmer trimmer,
        IMemoryCleanupLogger logger)
    {
        _statistics = statistics;
        _trimmer = trimmer;
        _logger = logger;
    }

    public async Task<MemoryCleanupResult> TrimCurrentProcessAsync(
        CancellationToken cancellationToken = default)
    {
        var timestamp = DateTimeOffset.Now;
        MemoryCleanupSnapshot? before = null;
        MemoryCleanupSnapshot? after = null;

        if (!_trimmer.IsAvailable)
        {
            var unavailable = new MemoryCleanupResult(
                timestamp,
                MemoryCleanupOutcome.Unavailable,
                null,
                null,
                "Current-process working-set trimming is not supported on this system.");
            LogResult(unavailable);
            return unavailable;
        }

        try
        {
            before = await CaptureSnapshotAsync(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            var (trimmed, error) = await Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                var succeeded = _trimmer.TryTrim(out var trimError);
                return (succeeded, trimError);
            });

            after = await CaptureSnapshotAsync(CancellationToken.None);
            var outcome = !trimmed
                ? MemoryCleanupOutcome.Failed
                : HasCompleteMeasurements(before, after)
                    ? MemoryCleanupOutcome.Succeeded
                    : MemoryCleanupOutcome.PartialSuccess;
            var message = !trimmed
                ? $"Windows could not trim this app's working set: {error ?? "the operation failed"}."
                : outcome == MemoryCleanupOutcome.Succeeded
                    ? "Windows attempted to trim this app's working set. Measured changes are not guaranteed to be permanent."
                    : "Windows attempted to trim this app's working set, but some memory measurements are unavailable.";

            var result = new MemoryCleanupResult(timestamp, outcome, before, after, message);
            LogResult(result);
            return result;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            var cancelled = new MemoryCleanupResult(
                timestamp,
                MemoryCleanupOutcome.Cancelled,
                before,
                after,
                "The memory operation was cancelled before the trim was run.");
            LogResult(cancelled);
            throw;
        }
        catch (Exception ex)
        {
            after ??= await CaptureSnapshotAsync(CancellationToken.None);
            var failed = new MemoryCleanupResult(
                timestamp,
                MemoryCleanupOutcome.Failed,
                before,
                after,
                $"The memory operation failed: {ex.Message}");
            LogResult(failed, ex.ToString());
            return failed;
        }
    }

    private async Task<MemoryCleanupSnapshot> CaptureSnapshotAsync(CancellationToken cancellationToken)
    {
        PhysicalMemoryInfo? physicalMemory;
        try
        {
            physicalMemory = await _statistics.GetPhysicalMemoryInfoAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.Log(
                LogLevel.Warning,
                LogCategory,
                "Physical memory measurement failed.",
                ex.ToString());
            physicalMemory = null;
        }

        ulong? cachedMemory = null;
        if (physicalMemory is not null)
        {
            try
            {
                cachedMemory = await _statistics.GetCachedMemoryBytesAsync(
                    physicalMemory.TotalBytes,
                    cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.Log(
                    LogLevel.Warning,
                    LogCategory,
                    "Cached memory measurement failed.",
                    ex.ToString());
            }
        }

        return new MemoryCleanupSnapshot(physicalMemory, cachedMemory);
    }

    private static bool HasCompleteMeasurements(
        MemoryCleanupSnapshot? before,
        MemoryCleanupSnapshot? after) =>
        before?.PhysicalMemory is not null &&
        before.CachedMemoryBytes is not null &&
        after?.PhysicalMemory is not null &&
        after.CachedMemoryBytes is not null;

    private void LogResult(MemoryCleanupResult result, string? errorDetail = null)
    {
        var level = result.Outcome switch
        {
            MemoryCleanupOutcome.Succeeded => LogLevel.Success,
            MemoryCleanupOutcome.Failed => LogLevel.Error,
            MemoryCleanupOutcome.PartialSuccess or
                MemoryCleanupOutcome.Unavailable or
                MemoryCleanupOutcome.Cancelled => LogLevel.Warning,
            _ => LogLevel.Warning
        };

        var lines = new[]
        {
            $"Timestamp: {result.Timestamp:O}",
            FormatSnapshot("Before", result.Before),
            FormatSnapshot("After", result.After),
            $"Used RAM change (after - before): {FormatDelta(result.UsedMemoryDeltaBytes)}",
            $"Available RAM change (after - before): {FormatDelta(result.AvailableMemoryDeltaBytes)}",
            $"Cached RAM change (after - before): {FormatDelta(result.CachedMemoryDeltaBytes)}",
            errorDetail ?? string.Empty
        };
        var detail = string.Join(Environment.NewLine, lines);

        _logger.Log(
            level,
            LogCategory,
            $"Manual working-set trim: {result.Outcome}.",
            $"{detail}{Environment.NewLine}{result.Message}");
    }

    private static string FormatSnapshot(string label, MemoryCleanupSnapshot? snapshot)
    {
        var physical = snapshot?.PhysicalMemory;
        return $"{label} - Used RAM: {FormatBytes(physical?.UsedBytes)}, " +
               $"Available RAM: {FormatBytes(physical?.AvailableBytes)}, " +
               $"Cached RAM: {FormatBytes(snapshot?.CachedMemoryBytes)}";
    }

    private static string FormatBytes(ulong? bytes) =>
        bytes is null ? "Unavailable" : $"{bytes.Value / (1024d * 1024 * 1024):F2} GB";

    private static string FormatDelta(long? bytes) =>
        bytes is null
            ? "Unavailable"
            : $"{bytes.Value / (1024d * 1024 * 1024):+0.00;-0.00;0.00} GB";
}
