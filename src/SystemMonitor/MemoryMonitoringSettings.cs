using System.Text.Json;
using System.IO;
using NexusOptimizer.Core.Models;
using NexusOptimizer.Services;

namespace NexusOptimizer.SystemMonitor;

public sealed record MemoryMonitoringSettings
{
    public bool IsEnabled { get; init; }
    public int IntervalSeconds { get; init; } = 5;
    public int WarningThresholdPercent { get; init; } = 80;
    public int CriticalThresholdPercent { get; init; } = 95;
    public ThemeMode SelectedThemeMode { get; init; } = ThemeMode.System;
    public LocalizationLanguage SelectedLanguage { get; init; } = LocalizationLanguage.English;

    public static MemoryMonitoringSettings Default { get; } = new();

    public static MemoryMonitoringSettings Normalize(MemoryMonitoringSettings settings)
    {
        int intervalSeconds = settings.IntervalSeconds is 2 or 5 or 10 or 15 or 30 or 60
            ? settings.IntervalSeconds
            : Default.IntervalSeconds;
        int warningThreshold = Math.Clamp(settings.WarningThresholdPercent, 50, 99);
        int criticalThreshold = Math.Clamp(
            settings.CriticalThresholdPercent,
            warningThreshold + 1,
            100);

        return settings with
        {
            IntervalSeconds = intervalSeconds,
            WarningThresholdPercent = warningThreshold,
            CriticalThresholdPercent = criticalThreshold,
            SelectedThemeMode = Enum.IsDefined(settings.SelectedThemeMode)
                ? settings.SelectedThemeMode
                : ThemeMode.System,
            SelectedLanguage = Enum.IsDefined(settings.SelectedLanguage)
                ? settings.SelectedLanguage
                : LocalizationLanguage.English
        };
    }
}

public interface IMemoryMonitoringSettingsStore
{
    MemoryMonitoringSettings Load();
    void Save(MemoryMonitoringSettings settings);
}

public sealed class MemoryMonitoringSettingsStore : IMemoryMonitoringSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly object _sync = new();
    private readonly string _filePath;
    private readonly IMemoryCleanupLogger _logger;

    public MemoryMonitoringSettingsStore(string filePath, IMemoryCleanupLogger logger)
    {
        _filePath = Path.GetFullPath(filePath);
        _logger = logger;
    }

    public MemoryMonitoringSettings Load()
    {
        lock (_sync)
        {
            if (!File.Exists(_filePath))
                return MemoryMonitoringSettings.Default;

            try
            {
                var json = File.ReadAllText(_filePath);
                var loaded = JsonSerializer.Deserialize<MemoryMonitoringSettings>(json);
                if (loaded is null)
                {
                    _logger.Log(
                        LogLevel.Warning,
                        "Memory Monitor",
                        "Saved monitoring settings were empty; defaults are being used.");
                    return MemoryMonitoringSettings.Default;
                }

                var normalized = MemoryMonitoringSettings.Normalize(loaded);
                if (normalized != loaded)
                {
                    _logger.Log(
                        LogLevel.Warning,
                        "Memory Monitor",
                        "Saved monitoring settings contained invalid values and were normalized.");
                }

                return normalized;
            }
            catch (Exception ex)
            {
                _logger.Log(
                    LogLevel.Error,
                    "Memory Monitor",
                    "Monitoring settings could not be loaded; defaults are being used.",
                    ex.ToString());
                return MemoryMonitoringSettings.Default;
            }
        }
    }

    public void Save(MemoryMonitoringSettings settings)
    {
        var normalized = MemoryMonitoringSettings.Normalize(settings);
        var temporaryPath = $"{_filePath}.{Guid.NewGuid():N}.tmp";

        lock (_sync)
        {
            try
            {
                var directory = Path.GetDirectoryName(_filePath)
                    ?? throw new InvalidOperationException("The settings file path has no parent directory.");
                Directory.CreateDirectory(directory);
                File.WriteAllText(temporaryPath, JsonSerializer.Serialize(normalized, JsonOptions));
                File.Move(temporaryPath, _filePath, overwrite: true);
            }
            finally
            {
                if (File.Exists(temporaryPath))
                    File.Delete(temporaryPath);
            }
        }
    }
}

public enum MemoryAlertSeverity
{
    Warning,
    Critical
}

public sealed record MemoryThresholdAlert(
    MemoryAlertSeverity Severity,
    double UsagePercent,
    ulong AvailableMemoryBytes,
    int ThresholdPercent,
    DateTimeOffset Timestamp);

public interface IMemoryAlertNotifier
{
    void Notify(MemoryThresholdAlert alert);
}

public sealed class MemoryThresholdAlertEvaluator
{
    private bool _warningArmed = true;
    private bool _criticalArmed = true;

    public MemoryAlertSeverity? Evaluate(
        double usagePercent,
        int warningThresholdPercent,
        int criticalThresholdPercent)
    {
        if (!double.IsFinite(usagePercent) ||
            usagePercent is < 0 or > 100 ||
            warningThresholdPercent is < 1 or > 99 ||
            criticalThresholdPercent <= warningThresholdPercent ||
            criticalThresholdPercent > 100)
        {
            return null;
        }

        if (usagePercent < warningThresholdPercent)
            _warningArmed = true;
        if (usagePercent < criticalThresholdPercent)
            _criticalArmed = true;

        if (usagePercent >= criticalThresholdPercent)
        {
            if (!_criticalArmed)
                return null;

            _criticalArmed = false;
            _warningArmed = false;
            return MemoryAlertSeverity.Critical;
        }

        if (usagePercent >= warningThresholdPercent && _warningArmed)
        {
            _warningArmed = false;
            return MemoryAlertSeverity.Warning;
        }

        return null;
    }

    public void Reset()
    {
        _warningArmed = true;
        _criticalArmed = true;
    }
}
