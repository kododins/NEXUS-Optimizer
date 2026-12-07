using NexusOptimizer.Core.Models;

namespace NexusOptimizer.Services;

public interface IMemoryCleanupLogger
{
    void Log(LogLevel level, string category, string message, string? detail = null);
}
