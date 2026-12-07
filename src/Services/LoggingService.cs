// NEXUS Optimizer - Logging Service
// MIT License

using NexusOptimizer.Core.Models;
using System.Collections.ObjectModel;
using System.IO;

namespace NexusOptimizer.Services;

/// <summary>
/// Thread-safe logging service. All modifications are performed on the system change log
/// and persisted to a dated log file. No telemetry, no remote calls.
/// </summary>
public sealed class LoggingService : IMemoryCleanupLogger
{
    private static readonly Lazy<LoggingService> _instance =
        new(() => new LoggingService(), LazyThreadSafetyMode.ExecutionAndPublication);

    public static LoggingService Instance => _instance.Value;

    private readonly object _entriesLock = new();
    private readonly object _fileLock = new();
    private readonly string _logDirectory;
    private readonly string _logFilePath;

    private LoggingService()
    {
        _logDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "NexusOptimizer", "Logs");
        Directory.CreateDirectory(_logDirectory);
        _logFilePath = Path.Combine(_logDirectory, $"nexus_{DateTime.Now:yyyyMMdd}.log");
        Log(LogLevel.Info, "Application", "NEXUS Optimizer started.");
    }

    public ObservableCollection<LogEntry> Entries { get; } = [];

    public void Log(LogLevel level, string category, string message, string? detail = null)
    {
        var entry = new LogEntry
        {
            Level = level,
            Category = category,
            Message = message,
            Detail = detail
        };

        // ObservableCollection must be updated on the UI thread when a WPF app exists.
        // BeginInvoke avoids blocking a background caller (and avoids lock-order deadlocks).
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            AddEntry(entry);
        }
        else
        {
            try
            {
                dispatcher.BeginInvoke(new Action(() => AddEntry(entry)));
            }
            catch
            {
                // The application is shutting down; the file log below still records the entry.
            }
        }

        // Persist to file without blocking the caller.
        _ = Task.Run(() => PersistEntry(entry));
    }

    public void LogException(string category, string message, Exception exception)
        => Log(LogLevel.Error, category, message, exception.ToString());

    private void AddEntry(LogEntry entry)
    {
        lock (_entriesLock)
        {
            Entries.Add(entry);
        }
    }

    private void PersistEntry(LogEntry entry)
    {
        try
        {
            var line = $"[{entry.TimestampDisplay}] [{entry.LevelDisplay,-7}] [{entry.Category}] {entry.Message}";
            if (entry.Detail is not null)
                line += $" | Detail: {entry.Detail}";

            // Serialize appends so concurrent log calls cannot corrupt or lose a line.
            lock (_fileLock)
            {
                File.AppendAllText(_logFilePath, line + Environment.NewLine);
            }
        }
        catch { /* Never crash on logging */ }
    }

    public string GetLogDirectory() => _logDirectory;
}
