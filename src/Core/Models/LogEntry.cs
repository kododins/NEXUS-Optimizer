// NEXUS Optimizer - LogEntry model
// MIT License

namespace NexusOptimizer.Core.Models;

/// <summary>Represents a single entry in the application audit log.</summary>
public sealed class LogEntry
{
    public DateTime Timestamp { get; init; } = DateTime.Now;
    public LogLevel Level { get; init; }
    public string Category { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
    public string? Detail { get; init; }

    public string TimestampDisplay => Timestamp.ToString("yyyy-MM-dd HH:mm:ss");
    public string LevelDisplay => Level.ToString().ToUpperInvariant();
}

public enum LogLevel
{
    Info,
    Success,
    Warning,
    Error
}
