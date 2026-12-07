using NexusOptimizer.Core.Models;
using NexusOptimizer.Core.Helpers;
using NexusOptimizer.Services;
using NexusOptimizer.SystemMonitor;
using NexusOptimizer.UI.Localization;
using NexusOptimizer.UI.Services;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace NexusOptimizer.UI.ViewModels;

public sealed class MemoryManagerViewModel : ViewModelBase, IDisposable
{
    private const int MaxSamples = 40;
    private const double ChartHeight = 82;
    private const int LivePageRefreshIntervalSeconds = 2;

    private readonly IMemoryStatisticsProvider _monitor;
    private readonly LoggingService _log;
    private readonly IMemoryCleanupService _memoryCleanup;
    private readonly IMemoryMonitoringSettingsStore _settingsStore;
    private readonly IMemoryAlertNotifier _alertNotifier;
    private readonly ILocalizationService _localization;
    private readonly MemoryThresholdAlertEvaluator _alertEvaluator = new();
    private readonly DispatcherTimer _refreshTimer;
    private CancellationTokenSource? _refreshCancellation;
    private CancellationTokenSource? _cleanupCancellation;
    private bool _isRefreshing;
    private bool _isDisposed;
    private bool _isMonitoring;
    private bool _isCleaning;
    private bool _isPageActive;
    private bool _isAutomaticMonitoringEnabled;
    private int _monitoringIntervalSeconds = MemoryMonitoringSettings.Default.IntervalSeconds;
    private int _warningThresholdPercent = MemoryMonitoringSettings.Default.WarningThresholdPercent;
    private int _criticalThresholdPercent = MemoryMonitoringSettings.Default.CriticalThresholdPercent;
    private string _totalMemoryText = string.Empty;
    private string _usedMemoryText = string.Empty;
    private string _availableMemoryText = string.Empty;
    private string _cachedMemoryText = string.Empty;
    private string _cachedMemoryStatusText = string.Empty;
    private string _usagePercentText = string.Empty;
    private string _statusText = string.Empty;
    private string _latestAlertText = string.Empty;
    private string _latestAlertTimestampText = string.Empty;
    private string _settingsPersistenceStatusText = string.Empty;
    private string _cleanupProgressText = string.Empty;
    private string? _statusKey = "Memory.Status.WaitingFirst";
    private object?[] _statusArguments = [];
    private string? _settingsPersistenceStatusKey = "Memory.Status.SettingsStored";
    private object?[] _settingsPersistenceArguments = [];
    private string? _cleanupProgressKey;
    private object?[] _cleanupProgressArguments = [];
    private MemoryThresholdAlert? _latestAlert;
    private MemoryCleanupResult? _lastCleanupResult;
    private string? _cleanupErrorDetail;
    private PhysicalMemoryInfo? _lastMemory;
    private ulong? _cachedMemoryBytes;
    private bool _hasMemoryRead;
    private bool _hasCachedMemoryRead;
    private bool _hasLoggedCachedMemoryError;

    public MemoryManagerViewModel(
        IMemoryStatisticsProvider monitor,
        LoggingService log,
        IMemoryCleanupService memoryCleanup,
        IMemoryMonitoringSettingsStore settingsStore,
        IMemoryAlertNotifier alertNotifier,
        ILocalizationService localization)
    {
        _monitor = monitor;
        _log = log;
        _memoryCleanup = memoryCleanup;
        _settingsStore = settingsStore;
        _alertNotifier = alertNotifier;
        _localization = localization;
        _localization.LanguageChanged += Localization_LanguageChanged;

        TotalMemoryText = UsedMemoryText = AvailableMemoryText = CachedMemoryText =
            _localization.GetString("Memory.Status.WaitingReading");
        CachedMemoryStatusText = _localization.GetString("Memory.Status.WaitingFirst");
        UsagePercentText = _localization.GetString("Memory.Status.Waiting");
        StatusText = _localization.GetString("Memory.Status.WaitingFirst");
        LatestAlertText = _localization.GetString("Memory.Status.AlertNone");
        LatestAlertTimestampText = _localization.GetString("Memory.Status.AlertTimestampNone");
        SettingsPersistenceStatusText = _localization.GetString("Memory.Status.SettingsStored");

        _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _refreshTimer.Tick += RefreshTimer_Tick;
        ManualCleanupCommand = new AsyncRelayCommand(
            ManualCleanupAsync,
            () => !_isDisposed && !IsCleaning);

        var settings = MemoryMonitoringSettings.Normalize(_settingsStore.Load());
        _isAutomaticMonitoringEnabled = settings.IsEnabled;
        _monitoringIntervalSeconds = settings.IntervalSeconds;
        _warningThresholdPercent = settings.WarningThresholdPercent;
        _criticalThresholdPercent = settings.CriticalThresholdPercent;
        if (_isAutomaticMonitoringEnabled)
            UpdateMonitoringLifecycle();
    }

    public ObservableCollection<MemoryUsageSample> MemoryHistory { get; } = [];

    public ICommand ManualCleanupCommand { get; }

    public bool HasMemorySamples => MemoryHistory.Count > 0;

    public IReadOnlyList<int> MonitoringIntervalOptions { get; } = [2, 5, 10, 15, 30, 60];

    public bool IsMonitoring
    {
        get => _isMonitoring;
        private set
        {
            if (SetField(ref _isMonitoring, value))
                OnPropertyChanged(nameof(MonitoringStatusText));
        }
    }

    public string MonitoringStatusText => IsMonitoring
        ? IsAutomaticMonitoringEnabled
            ? _localization.Format("Memory.Status.AutoEnabled", MonitoringIntervalSeconds)
            : _localization.GetString("Memory.Status.LiveNoAlerts")
        : _localization.GetString("Memory.Status.MonitoringDisabled");

    public bool IsAutomaticMonitoringEnabled
    {
        get => _isAutomaticMonitoringEnabled;
        set
        {
            if (!SetField(ref _isAutomaticMonitoringEnabled, value))
                return;

            if (value)
                _alertEvaluator.Reset();
            SaveMonitoringSettings();
            UpdateMonitoringLifecycle();
            OnPropertyChanged(nameof(MonitoringStatusText));
            if (value && _refreshTimer.IsEnabled)
                _ = RefreshAsync();
        }
    }

    public int MonitoringIntervalSeconds
    {
        get => _monitoringIntervalSeconds;
        set
        {
            if (!MonitoringIntervalOptions.Contains(value) ||
                !SetField(ref _monitoringIntervalSeconds, value))
            {
                return;
            }

            SaveMonitoringSettings();
            UpdateMonitoringLifecycle();
            OnPropertyChanged(nameof(MonitoringStatusText));
        }
    }

    public int WarningThresholdPercent
    {
        get => _warningThresholdPercent;
        set
        {
            var warning = Math.Clamp(value, 50, 99);
            var critical = _criticalThresholdPercent;
            if (warning >= critical)
                critical = warning + 1;
            UpdateThresholds(warning, critical);
        }
    }

    public int CriticalThresholdPercent
    {
        get => _criticalThresholdPercent;
        set => UpdateThresholds(_warningThresholdPercent, Math.Clamp(value, _warningThresholdPercent + 1, 100));
    }

    public int MinimumCriticalThresholdPercent => WarningThresholdPercent + 1;

    public string WarningThresholdText =>
        _localization.Format("Memory.Monitoring.WarningAt", WarningThresholdPercent);

    public string CriticalThresholdText =>
        _localization.Format("Memory.Monitoring.CriticalAt", CriticalThresholdPercent);

    public string LatestAlertText
    {
        get => _latestAlertText;
        private set => SetField(ref _latestAlertText, value);
    }

    public string LatestAlertTimestampText
    {
        get => _latestAlertTimestampText;
        private set => SetField(ref _latestAlertTimestampText, value);
    }

    public string SettingsPersistenceStatusText
    {
        get => _settingsPersistenceStatusText;
        private set => SetField(ref _settingsPersistenceStatusText, value);
    }

    public string CleanupProgressText
    {
        get => _cleanupProgressText;
        private set => SetField(ref _cleanupProgressText, value);
    }

    public string CleanupResultText => _lastCleanupResult is null
        ? _cleanupErrorDetail is null
            ? _localization.GetString("Memory.Cleanup.NoneRun")
            : _localization.Format("Memory.Cleanup.Progress.Failed", _cleanupErrorDetail)
        : FormatCleanupResult(_lastCleanupResult);

    public string TotalMemoryText
    {
        get => _totalMemoryText;
        private set => SetField(ref _totalMemoryText, value);
    }

    public string UsedMemoryText
    {
        get => _usedMemoryText;
        private set => SetField(ref _usedMemoryText, value);
    }

    public string AvailableMemoryText
    {
        get => _availableMemoryText;
        private set => SetField(ref _availableMemoryText, value);
    }

    public string CachedMemoryText
    {
        get => _cachedMemoryText;
        private set => SetField(ref _cachedMemoryText, value);
    }

    public string CachedMemoryStatusText
    {
        get => _cachedMemoryStatusText;
        private set => SetField(ref _cachedMemoryStatusText, value);
    }

    public string UsagePercentText
    {
        get => _usagePercentText;
        private set => SetField(ref _usagePercentText, value);
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetField(ref _statusText, value);
    }

    public bool IsCleaning
    {
        get => _isCleaning;
        private set
        {
            if (SetField(ref _isCleaning, value))
                CommandManager.InvalidateRequerySuggested();
        }
    }

    public void StartMonitoring()
    {
        _isPageActive = true;
        UpdateMonitoringLifecycle();
    }

    public void StopMonitoring()
    {
        _isPageActive = false;
        UpdateMonitoringLifecycle();
    }

    private void UpdateMonitoringLifecycle()
    {
        OnPropertyChanged(nameof(MonitoringStatusText));
        var shouldMonitor = !_isDisposed && (_isPageActive || IsAutomaticMonitoringEnabled);
        if (!shouldMonitor)
        {
            _refreshTimer.Stop();
            IsMonitoring = false;
            _refreshCancellation?.Cancel();
            if (!_isDisposed)
                SetStatus("Memory.Status.MonitoringStopped");
            return;
        }

        var intervalSeconds = IsAutomaticMonitoringEnabled
            ? MonitoringIntervalSeconds
            : LivePageRefreshIntervalSeconds;
        _refreshTimer.Interval = TimeSpan.FromSeconds(intervalSeconds);
        if (_refreshTimer.IsEnabled)
            return;

        IsMonitoring = true;
        SetStatus("Memory.Status.Reading");
        _refreshTimer.Start();
        _ = RefreshAsync();
    }

    private void UpdateThresholds(int warningThreshold, int criticalThreshold)
    {
        warningThreshold = Math.Clamp(warningThreshold, 50, 99);
        criticalThreshold = Math.Clamp(criticalThreshold, warningThreshold + 1, 100);

        bool warningChanged = SetField(ref _warningThresholdPercent, warningThreshold, nameof(WarningThresholdPercent));
        bool criticalChanged = SetField(ref _criticalThresholdPercent, criticalThreshold, nameof(CriticalThresholdPercent));
        if (!warningChanged && !criticalChanged)
            return;

        _alertEvaluator.Reset();
        OnPropertyChanged(nameof(MinimumCriticalThresholdPercent));
        OnPropertyChanged(nameof(WarningThresholdText));
        OnPropertyChanged(nameof(CriticalThresholdText));
        SaveMonitoringSettings();
    }

    private void SaveMonitoringSettings()
    {
        try
        {
            var settings = _settingsStore.Load();
            _settingsStore.Save(settings with
            {
                IsEnabled = IsAutomaticMonitoringEnabled,
                IntervalSeconds = MonitoringIntervalSeconds,
                WarningThresholdPercent = WarningThresholdPercent,
                CriticalThresholdPercent = CriticalThresholdPercent
            });
            SetSettingsPersistenceStatus("Memory.Status.SettingsSaved");
        }
        catch (Exception ex)
        {
            SetSettingsPersistenceStatus("Memory.Status.SettingsSaveFailed", ex.Message);
            _log.LogException("Memory Monitor", "Monitoring settings could not be saved.", ex);
        }
    }

    private void RefreshTimer_Tick(object? sender, EventArgs e)
    {
        _ = RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        if (_isDisposed || !IsMonitoring || _isRefreshing)
            return;

        _isRefreshing = true;
        using var cancellation = new CancellationTokenSource();
        _refreshCancellation = cancellation;

        try
        {
            var memory = await _monitor.GetPhysicalMemoryInfoAsync(cancellation.Token);
            if (_isDisposed || !IsMonitoring || cancellation.IsCancellationRequested)
                return;

            ulong? cachedMemoryBytes = null;
            if (memory is not null)
            {
                try
                {
                    cachedMemoryBytes = await _monitor.GetCachedMemoryBytesAsync(
                        memory.TotalBytes,
                        cancellation.Token);
                }
                catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    if (!_hasLoggedCachedMemoryError)
                    {
                        _log.LogException("Memory Manager", "Cached physical memory reading failed.", ex);
                        _hasLoggedCachedMemoryError = true;
                    }
                }
            }

            if (_isDisposed || !IsMonitoring || cancellation.IsCancellationRequested)
                return;

            if (memory is null)
            {
                _hasMemoryRead = true;
                _lastMemory = null;
                SetUnavailable();
            }
            else
            {
                _hasMemoryRead = true;
                _lastMemory = memory;
                TotalMemoryText = FormatBytes(memory.TotalBytes);
                UsedMemoryText = FormatBytes(memory.UsedBytes);
                AvailableMemoryText = FormatBytes(memory.AvailableBytes);
                UsagePercentText = $"{memory.UsagePercent:F1}%";
            }

            SetCachedMemory(cachedMemoryBytes);
            SetStatus("Memory.Status.LastUpdated", DateTime.Now.ToString("HH:mm:ss"));
            if (memory is not null)
            {
                AddSample(memory.UsagePercent);
                if (IsAutomaticMonitoringEnabled)
                    CheckMemoryAlert(memory);
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            if (_isDisposed || cancellation.IsCancellationRequested)
                return;

            SetUnavailable();
            _log.LogException("Memory Manager", "Physical memory reading failed.", ex);
        }
        finally
        {
            if (ReferenceEquals(_refreshCancellation, cancellation))
                _refreshCancellation = null;
            _isRefreshing = false;
        }
    }

    private void SetUnavailable()
    {
        _hasMemoryRead = true;
        _lastMemory = null;
        TotalMemoryText = UsedMemoryText = AvailableMemoryText = UsagePercentText =
            _localization.GetString(LocalizationKeys.Unavailable);
        SetStatus("Memory.Status.Unavailable");
    }

    private void SetCachedMemory(ulong? cachedMemoryBytes)
    {
        _hasCachedMemoryRead = true;
        _cachedMemoryBytes = cachedMemoryBytes;
        if (cachedMemoryBytes is null)
        {
            CachedMemoryText = _localization.GetString(LocalizationKeys.Unavailable);
            CachedMemoryStatusText = _localization.GetString("Memory.Status.CacheUnavailable");
            return;
        }

        CachedMemoryText = FormatBytes(cachedMemoryBytes.Value);
        CachedMemoryStatusText = _localization.GetString("Memory.Status.CacheDescription");
    }

    private void AddSample(double usagePercent)
    {
        var barHeight = Math.Max(2, usagePercent / 100.0 * ChartHeight);
        MemoryHistory.Add(new MemoryUsageSample(
            barHeight,
            usagePercent,
            DateTime.Now,
            FormatSampleToolTip(usagePercent, DateTime.Now)));

        if (MemoryHistory.Count > MaxSamples)
            MemoryHistory.RemoveAt(0);

        if (MemoryHistory.Count == 1)
            OnPropertyChanged(nameof(HasMemorySamples));
    }

    private void CheckMemoryAlert(PhysicalMemoryInfo memory)
    {
        var severity = _alertEvaluator.Evaluate(
            memory.UsagePercent,
            WarningThresholdPercent,
            CriticalThresholdPercent);
        if (severity is null)
            return;

        var threshold = severity == MemoryAlertSeverity.Critical
            ? CriticalThresholdPercent
            : WarningThresholdPercent;
        var alert = new MemoryThresholdAlert(
            severity.Value,
            memory.UsagePercent,
            memory.AvailableBytes,
            threshold,
            DateTimeOffset.Now);
        _latestAlert = alert;
        UpdateLatestAlertText();

        var level = severity == MemoryAlertSeverity.Critical ? LogLevel.Error : LogLevel.Warning;
        _log.Log(
            level,
            "Memory Monitor",
            $"{severity} memory usage threshold crossed.",
            $"Timestamp: {alert.Timestamp:O}; usage: {alert.UsagePercent:F1}%; " +
            $"threshold: {alert.ThresholdPercent}%; available: {FormatBytes(alert.AvailableMemoryBytes)}.");

        try
        {
            _alertNotifier.Notify(alert);
        }
        catch (Exception ex)
        {
            _log.LogException("Memory Monitor", "Memory alert notification failed.", ex);
        }
    }

    private static string FormatBytes(ulong bytes)
    {
        const double gigabyte = 1024.0 * 1024 * 1024;
        return $"{bytes / gigabyte:F1} GB";
    }

    private async Task ManualCleanupAsync()
    {
        if (_isDisposed)
            return;

        var confirmation = ThemedMessageDialog.Show(
            _localization.Format("Memory.Cleanup.Confirm", Environment.NewLine),
            _localization.GetString("Memory.Cleanup.ConfirmTitle"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        if (confirmation != MessageBoxResult.Yes || _isDisposed)
            return;

        var cancellation = new CancellationTokenSource();
        _cleanupCancellation = cancellation;
        IsCleaning = true;
        SetCleanupProgress("Memory.Cleanup.Progress");

        try
        {
            var result = await _memoryCleanup.TrimCurrentProcessAsync(cancellation.Token);
            if (_isDisposed)
                return;

            _lastCleanupResult = result;
            _cleanupErrorDetail = null;
            SetCleanupProgress(
                "Memory.Cleanup.Progress.Result",
                GetCleanupResultSummary(result.Outcome));
            OnPropertyChanged(nameof(CleanupResultText));
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            if (!_isDisposed)
            {
                SetCleanupProgress("Memory.Cleanup.Cancelled");
            }
        }
        catch (Exception ex)
        {
            if (!_isDisposed)
            {
                SetCleanupProgress("Memory.Cleanup.Failed");
                _lastCleanupResult = null;
                _cleanupErrorDetail = ex.Message;
                OnPropertyChanged(nameof(CleanupResultText));
                _log.LogException("Memory Manager", "Manual working-set trim failed.", ex);
            }
        }
        finally
        {
            if (ReferenceEquals(_cleanupCancellation, cancellation))
                _cleanupCancellation = null;
            cancellation.Dispose();
            if (!_isDisposed)
                IsCleaning = false;
        }
    }

    private string FormatCleanupResult(MemoryCleanupResult result)
    {
        var before = result.Before;
        var after = result.After;
        return string.Join(
            Environment.NewLine,
            new[]
            {
                GetCleanupResultSummary(result.Outcome),
                _localization.Format(
                    "Memory.Cleanup.UsedLine",
                    FormatBytes(before?.PhysicalMemory?.UsedBytes),
                    FormatBytes(after?.PhysicalMemory?.UsedBytes),
                    FormatDelta(result.UsedMemoryDeltaBytes)),
                _localization.Format(
                    "Memory.Cleanup.AvailableLine",
                    FormatBytes(before?.PhysicalMemory?.AvailableBytes),
                    FormatBytes(after?.PhysicalMemory?.AvailableBytes),
                    FormatDelta(result.AvailableMemoryDeltaBytes)),
                _localization.Format(
                    "Memory.Cleanup.CachedLine",
                    FormatBytes(before?.CachedMemoryBytes),
                    FormatBytes(after?.CachedMemoryBytes),
                    FormatDelta(result.CachedMemoryDeltaBytes)),
                _localization.GetString("Memory.Cleanup.ChangeExplanation")
            });
    }

    private string FormatBytes(ulong? bytes)
    {
        if (bytes is null)
            return _localization.GetString(LocalizationKeys.Unavailable);

        const double gigabyte = 1024.0 * 1024 * 1024;
        return $"{bytes.Value / gigabyte:F2} GB";
    }

    private string FormatDelta(long? bytes) =>
        bytes is null
            ? _localization.GetString(LocalizationKeys.Unavailable)
            : $"{bytes.Value / (1024d * 1024 * 1024):+0.00;-0.00;0.00} GB";

    private string GetCleanupResultSummary(MemoryCleanupOutcome outcome) =>
        _localization.GetString(outcome switch
        {
            MemoryCleanupOutcome.Succeeded => "Memory.Cleanup.Summary.Succeeded",
            MemoryCleanupOutcome.PartialSuccess => "Memory.Cleanup.Summary.Partial",
            MemoryCleanupOutcome.Unavailable => "Memory.Cleanup.Summary.Unavailable",
            MemoryCleanupOutcome.Cancelled => "Memory.Cleanup.Summary.Cancelled",
            _ => "Memory.Cleanup.Summary.Failed"
        });

    private string FormatSampleToolTip(double usagePercent, DateTime timestamp) =>
        _localization.Format(
            "Memory.Chart.Tooltip",
            usagePercent,
            timestamp.ToString("HH:mm:ss"));

    private void SetStatus(string key, params object?[] arguments)
    {
        _statusKey = key;
        _statusArguments = arguments;
        StatusText = _localization.Format(key, arguments);
    }

    private void SetSettingsPersistenceStatus(string key, params object?[] arguments)
    {
        _settingsPersistenceStatusKey = key;
        _settingsPersistenceArguments = arguments;
        SettingsPersistenceStatusText = _localization.Format(key, arguments);
    }

    private void SetCleanupProgress(string key, params object?[] arguments)
    {
        _cleanupProgressKey = key;
        _cleanupProgressArguments = arguments;
        CleanupProgressText = _localization.Format(key, arguments);
    }

    private void UpdateLatestAlertText()
    {
        if (_latestAlert is null)
        {
            LatestAlertText = _localization.GetString("Memory.Status.AlertNone");
            LatestAlertTimestampText = _localization.GetString("Memory.Status.AlertTimestampNone");
            return;
        }

        var severityKey = _latestAlert.Severity == MemoryAlertSeverity.Critical
            ? "Memory.Alert.Critical"
            : "Memory.Alert.Warning";
        LatestAlertText = _localization.Format(
            "Memory.Status.AlertMessage",
            _localization.GetString(severityKey),
            _latestAlert.UsagePercent,
            FormatBytes(_latestAlert.AvailableMemoryBytes));
        LatestAlertTimestampText = _latestAlert.Timestamp.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
    }

    private void Localization_LanguageChanged(object? sender, EventArgs e)
    {
        if (!_hasMemoryRead)
        {
            TotalMemoryText = UsedMemoryText = AvailableMemoryText = CachedMemoryText =
                _localization.GetString("Memory.Status.WaitingReading");
            UsagePercentText = _localization.GetString("Memory.Status.Waiting");
        }
        else if (_lastMemory is not null)
        {
            TotalMemoryText = FormatBytes(_lastMemory.TotalBytes);
            UsedMemoryText = FormatBytes(_lastMemory.UsedBytes);
            AvailableMemoryText = FormatBytes(_lastMemory.AvailableBytes);
            UsagePercentText = $"{_lastMemory.UsagePercent:F1}%";
        }
        else
        {
            TotalMemoryText = UsedMemoryText = AvailableMemoryText = UsagePercentText =
                _localization.GetString(LocalizationKeys.Unavailable);
        }

        if (!_hasCachedMemoryRead)
        {
            CachedMemoryText = _localization.GetString("Memory.Status.WaitingReading");
            CachedMemoryStatusText = _localization.GetString("Memory.Status.WaitingFirst");
        }
        else if (_cachedMemoryBytes is null)
        {
            CachedMemoryText = _localization.GetString(LocalizationKeys.Unavailable);
            CachedMemoryStatusText = _localization.GetString("Memory.Status.CacheUnavailable");
        }
        else
        {
            CachedMemoryText = FormatBytes(_cachedMemoryBytes.Value);
            CachedMemoryStatusText = _localization.GetString("Memory.Status.CacheDescription");
        }

        if (_statusKey is not null)
            StatusText = _localization.Format(_statusKey, _statusArguments);
        if (_settingsPersistenceStatusKey is not null)
            SettingsPersistenceStatusText =
                _localization.Format(_settingsPersistenceStatusKey, _settingsPersistenceArguments);
        if (_cleanupProgressKey is not null)
            CleanupProgressText = _localization.Format(_cleanupProgressKey, _cleanupProgressArguments);

        OnPropertyChanged(nameof(MonitoringStatusText));
        OnPropertyChanged(nameof(WarningThresholdText));
        OnPropertyChanged(nameof(CriticalThresholdText));
        UpdateLatestAlertText();
        OnPropertyChanged(nameof(CleanupResultText));

        for (var index = 0; index < MemoryHistory.Count; index++)
        {
            var sample = MemoryHistory[index];
            MemoryHistory[index] = sample with
            {
                ToolTip = FormatSampleToolTip(sample.UsagePercent, sample.Timestamp)
            };
        }
    }

    public void Dispose()
    {
        if (_isDisposed)
            return;

        _isDisposed = true;
        _localization.LanguageChanged -= Localization_LanguageChanged;
        _isPageActive = false;
        _refreshTimer.Stop();
        IsMonitoring = false;
        _cleanupCancellation?.Cancel();
        _refreshTimer.Tick -= RefreshTimer_Tick;
        _refreshCancellation?.Cancel();
        CommandManager.InvalidateRequerySuggested();
    }
}

public sealed record MemoryUsageSample(
    double BarHeight,
    double UsagePercent,
    DateTime Timestamp,
    string ToolTip);
