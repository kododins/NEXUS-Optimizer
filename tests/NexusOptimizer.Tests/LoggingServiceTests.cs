// NEXUS Optimizer - Logging service tests
// MIT License

using NexusOptimizer.Core.Models;
using NexusOptimizer.Services;
using System.IO;

namespace NexusOptimizer.Tests;

public sealed class LoggingServiceTests
{
    [Fact]
    public void Log_AddsEntryToInMemoryCollection()
    {
        var log = LoggingService.Instance;
        var message = "test-" + Guid.NewGuid().ToString("N");

        log.Log(LogLevel.Info, "Tests", message);

        var entry = Assert.Single(log.Entries, e => e.Message == message);
        Assert.Equal(LogLevel.Info, entry.Level);
        Assert.Equal("Tests", entry.Category);
    }

    [Fact]
    public void LogException_PreservesExceptionDetail()
    {
        var log = LoggingService.Instance;
        var message = "exception-" + Guid.NewGuid().ToString("N");

        log.LogException("Tests", message, new InvalidOperationException("boom"));

        var entry = Assert.Single(log.Entries, e => e.Message == message);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.NotNull(entry.Detail);
        Assert.Contains("boom", entry.Detail);
    }

    [Fact]
    public void GetLogDirectory_Exists()
    {
        Assert.True(Directory.Exists(LoggingService.Instance.GetLogDirectory()));
    }
}
