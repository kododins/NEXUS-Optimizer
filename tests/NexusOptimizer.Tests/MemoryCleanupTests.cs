using System.Collections.Concurrent;
using NexusOptimizer.Core.Models;
using NexusOptimizer.Services;
using NexusOptimizer.SystemMonitor;

namespace NexusOptimizer.Tests;

public sealed class MemoryCleanupTests
{
    [Fact]
    public async Task TrimCurrentProcessAsync_ReportsSuccessfulTrimAndMeasuredDifferences()
    {
        var statistics = new FakeMemoryStatisticsProvider(
            Snapshot(used: 600, available: 400, cached: 300),
            Snapshot(used: 550, available: 450, cached: 250));
        var trimmer = new FakeWorkingSetTrimmer(succeeded: true);
        var logger = new FakeMemoryCleanupLogger();
        var service = new MemoryCleanupService(statistics, trimmer, logger);

        var result = await service.TrimCurrentProcessAsync();

        Assert.Equal(MemoryCleanupOutcome.Succeeded, result.Outcome);
        Assert.Equal(-50, result.UsedMemoryDeltaBytes);
        Assert.Equal(50, result.AvailableMemoryDeltaBytes);
        Assert.Equal(-50, result.CachedMemoryDeltaBytes);
        Assert.Equal(2, statistics.SnapshotCount);
        Assert.Equal(1, trimmer.CallCount);
        var log = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Success, log.Level);
        Assert.Contains(result.Timestamp.ToString("O"), log.Detail);
        Assert.Contains("Used RAM change (after - before)", log.Detail);
    }

    [Fact]
    public async Task TrimCurrentProcessAsync_ReportsPartialSuccessWhenMeasurementsAreUnavailable()
    {
        var statistics = new FakeMemoryStatisticsProvider(
            Snapshot(used: 600, available: 400, cached: null),
            Snapshot(used: 550, available: 450, cached: null));
        var logger = new FakeMemoryCleanupLogger();
        var service = new MemoryCleanupService(
            statistics,
            new FakeWorkingSetTrimmer(succeeded: true),
            logger);

        var result = await service.TrimCurrentProcessAsync();

        Assert.Equal(MemoryCleanupOutcome.PartialSuccess, result.Outcome);
        Assert.Equal(-50, result.UsedMemoryDeltaBytes);
        Assert.Equal(50, result.AvailableMemoryDeltaBytes);
        Assert.Null(result.CachedMemoryDeltaBytes);
        Assert.Equal(LogLevel.Warning, Assert.Single(logger.Entries).Level);
    }

    [Fact]
    public async Task TrimCurrentProcessAsync_ReportsFailureAndStillCapturesAfterMeasurements()
    {
        var statistics = new FakeMemoryStatisticsProvider(
            Snapshot(used: 600, available: 400, cached: 300),
            Snapshot(used: 610, available: 390, cached: 310));
        var logger = new FakeMemoryCleanupLogger();
        var service = new MemoryCleanupService(
            statistics,
            new FakeWorkingSetTrimmer(succeeded: false, error: "Access denied."),
            logger);

        var result = await service.TrimCurrentProcessAsync();

        Assert.Equal(MemoryCleanupOutcome.Failed, result.Outcome);
        Assert.Contains("Access denied", result.Message);
        Assert.NotNull(result.After);
        Assert.Equal(10, result.UsedMemoryDeltaBytes);
        Assert.Equal(LogLevel.Error, Assert.Single(logger.Entries).Level);
    }

    [Fact]
    public async Task TrimCurrentProcessAsync_ReportsUnavailableWithoutCallingTheTrimmer()
    {
        var statistics = new FakeMemoryStatisticsProvider();
        var trimmer = new FakeWorkingSetTrimmer(isAvailable: false, succeeded: true);
        var logger = new FakeMemoryCleanupLogger();
        var service = new MemoryCleanupService(statistics, trimmer, logger);

        var result = await service.TrimCurrentProcessAsync();

        Assert.Equal(MemoryCleanupOutcome.Unavailable, result.Outcome);
        Assert.Null(result.Before);
        Assert.Null(result.After);
        Assert.Equal(0, statistics.SnapshotCount);
        Assert.Equal(0, trimmer.CallCount);
        Assert.Equal(LogLevel.Warning, Assert.Single(logger.Entries).Level);
    }

    [Fact]
    public async Task TrimCurrentProcessAsync_ConvertsTrimmerExceptionsIntoLoggedFailures()
    {
        var statistics = new FakeMemoryStatisticsProvider(
            Snapshot(used: 600, available: 400, cached: 300),
            Snapshot(used: 600, available: 400, cached: 300));
        var logger = new FakeMemoryCleanupLogger();
        var service = new MemoryCleanupService(
            statistics,
            new FakeWorkingSetTrimmer(exception: new InvalidOperationException("Native call failed.")),
            logger);

        var result = await service.TrimCurrentProcessAsync();

        Assert.Equal(MemoryCleanupOutcome.Failed, result.Outcome);
        Assert.Contains("Native call failed", result.Message);
        Assert.Equal(LogLevel.Error, Assert.Single(logger.Entries).Level);
    }

    [Fact]
    public async Task TrimCurrentProcessAsync_DoesNotBlockTheCallingThreadDuringTrim()
    {
        using var trimGate = new ManualResetEventSlim();
        var statistics = new FakeMemoryStatisticsProvider(
            Snapshot(used: 600, available: 400, cached: 300),
            Snapshot(used: 550, available: 450, cached: 250));
        var service = new MemoryCleanupService(
            statistics,
            new FakeWorkingSetTrimmer(succeeded: true, gate: trimGate),
            new FakeMemoryCleanupLogger());

        var operation = service.TrimCurrentProcessAsync();
        try
        {
            Assert.False(operation.IsCompleted);
        }
        finally
        {
            trimGate.Set();
        }

        Assert.Equal(MemoryCleanupOutcome.Succeeded, (await operation).Outcome);
    }

    [Fact]
    public void CalculateDifference_HandlesSignedMissingAndOutOfRangeMeasurements()
    {
        Assert.Equal(25, MemoryCleanupResult.CalculateDifference(100, 125));
        Assert.Equal(-25, MemoryCleanupResult.CalculateDifference(125, 100));
        Assert.Null(MemoryCleanupResult.CalculateDifference(null, 100));
        Assert.Null(MemoryCleanupResult.CalculateDifference(0, ulong.MaxValue));
        Assert.Equal(long.MinValue, MemoryCleanupResult.CalculateDifference(1UL << 63, 0));
    }

    private static MemoryCleanupSnapshot Snapshot(ulong used, ulong available, ulong? cached)
    {
        var total = used + available;
        var physical = new PhysicalMemoryInfo(
            total,
            used,
            available,
            (double)used / total * 100.0);
        return new MemoryCleanupSnapshot(physical, cached);
    }

    private sealed class FakeMemoryStatisticsProvider(params MemoryCleanupSnapshot[] snapshots)
        : IMemoryStatisticsProvider
    {
        private readonly Queue<MemoryCleanupSnapshot> _snapshots = new(snapshots);
        private MemoryCleanupSnapshot? _current;

        public int SnapshotCount { get; private set; }

        public Task<PhysicalMemoryInfo?> GetPhysicalMemoryInfoAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            SnapshotCount++;
            if (_snapshots.Count == 0)
                throw new InvalidOperationException("No fake memory snapshot remains.");

            _current = _snapshots.Dequeue();
            return Task.FromResult(_current.PhysicalMemory);
        }

        public Task<ulong?> GetCachedMemoryBytesAsync(
            ulong totalPhysicalBytes,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(_current?.CachedMemoryBytes);
        }
    }

    private sealed class FakeWorkingSetTrimmer(
        bool isAvailable = true,
        bool succeeded = false,
        string? error = null,
        Exception? exception = null,
        ManualResetEventSlim? gate = null) : ICurrentProcessWorkingSetTrimmer
    {
        public bool IsAvailable { get; } = isAvailable;
        public int CallCount { get; private set; }

        public bool TryTrim(out string? trimError)
        {
            CallCount++;
            if (gate is not null && !gate.Wait(TimeSpan.FromSeconds(5)))
                throw new TimeoutException("Timed out waiting for the test to release the trim operation.");
            if (exception is not null)
                throw exception;

            trimError = error;
            return succeeded;
        }
    }

    private sealed class FakeMemoryCleanupLogger : IMemoryCleanupLogger
    {
        public ConcurrentQueue<LogEntry> Entries { get; } = new();

        public void Log(LogLevel level, string category, string message, string? detail = null) =>
            Entries.Enqueue(new LogEntry
            {
                Level = level,
                Category = category,
                Message = message,
                Detail = detail
            });
    }
}
