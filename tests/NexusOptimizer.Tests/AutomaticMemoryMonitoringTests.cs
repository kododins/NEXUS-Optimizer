using System.Runtime.ExceptionServices;
using System.IO;
using System.Globalization;
using System.Windows;
using NexusOptimizer.Core.Models;
using NexusOptimizer.Services;
using NexusOptimizer.SystemMonitor;
using NexusOptimizer.UI.ViewModels;
using NexusOptimizer.UI.Localization;

namespace NexusOptimizer.Tests;

public sealed class AutomaticMemoryMonitoringTests
{
    [Fact]
    public void AlertEvaluator_NotifiesOnWarningCrossingAndAgainAfterRecovery()
    {
        var evaluator = new MemoryThresholdAlertEvaluator();

        Assert.Null(evaluator.Evaluate(79.9, 80, 95));
        Assert.Equal(MemoryAlertSeverity.Warning, evaluator.Evaluate(80, 80, 95));
        Assert.Null(evaluator.Evaluate(90, 80, 95));
        Assert.Null(evaluator.Evaluate(79, 80, 95));
        Assert.Equal(MemoryAlertSeverity.Warning, evaluator.Evaluate(82, 80, 95));
    }

    [Fact]
    public void AlertEvaluator_TracksCriticalCrossingsSeparatelyFromWarning()
    {
        var evaluator = new MemoryThresholdAlertEvaluator();

        Assert.Equal(MemoryAlertSeverity.Warning, evaluator.Evaluate(85, 80, 95));
        Assert.Equal(MemoryAlertSeverity.Critical, evaluator.Evaluate(96, 80, 95));
        Assert.Null(evaluator.Evaluate(99, 80, 95));
        Assert.Null(evaluator.Evaluate(94, 80, 95));
        Assert.Equal(MemoryAlertSeverity.Critical, evaluator.Evaluate(97, 80, 95));
        Assert.Null(evaluator.Evaluate(90, 80, 95));
        Assert.Null(evaluator.Evaluate(79, 80, 95));
        Assert.Equal(MemoryAlertSeverity.Warning, evaluator.Evaluate(80, 80, 95));
    }

    [Fact]
    public void AlertEvaluator_IgnoresInvalidMeasurementsAndThresholds()
    {
        var evaluator = new MemoryThresholdAlertEvaluator();

        Assert.Null(evaluator.Evaluate(double.NaN, 80, 95));
        Assert.Null(evaluator.Evaluate(101, 80, 95));
        Assert.Null(evaluator.Evaluate(90, 95, 80));
        Assert.Equal(MemoryAlertSeverity.Warning, evaluator.Evaluate(81, 80, 95));
    }

    [Fact]
    public void SettingsStore_PersistsSettingsAcrossInstances()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"NexusMemorySettings-{Guid.NewGuid():N}");
        var filePath = Path.Combine(directory, "settings.json");
        var logger = new FakeMemoryCleanupLogger();
        try
        {
            var firstStore = new MemoryMonitoringSettingsStore(filePath, logger);
            Assert.Equal(MemoryMonitoringSettings.Default, firstStore.Load());

            var expected = new MemoryMonitoringSettings
            {
                IsEnabled = true,
                IntervalSeconds = 15,
                WarningThresholdPercent = 75,
                CriticalThresholdPercent = 92,
                SelectedThemeMode = ThemeMode.Dark,
                SelectedLanguage = LocalizationLanguage.Turkish
            };
            firstStore.Save(expected);

            var restartedStore = new MemoryMonitoringSettingsStore(filePath, logger);
            Assert.Equal(expected, restartedStore.Load());
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void SettingsStore_NormalizesInvalidValues()
    {
        var settings = MemoryMonitoringSettings.Normalize(new MemoryMonitoringSettings
        {
            IsEnabled = true,
            IntervalSeconds = 3,
            WarningThresholdPercent = 105,
            CriticalThresholdPercent = 70,
            SelectedLanguage = (LocalizationLanguage)999
        });

        Assert.Equal(5, settings.IntervalSeconds);
        Assert.Equal(99, settings.WarningThresholdPercent);
        Assert.Equal(100, settings.CriticalThresholdPercent);
        Assert.Equal(LocalizationLanguage.English, settings.SelectedLanguage);
    }

    [Fact]
    public void MemoryManagerViewModel_DisablingAutomaticMonitoringCancelsItsActiveRead()
    {
        RunOnSta(() =>
        {
            var monitor = new BlockingMemoryStatisticsProvider();
            var viewModel = CreateViewModel(
                monitor,
                new MemoryMonitoringSettings { IsEnabled = true });
            try
            {
                Assert.True(viewModel.IsMonitoring);
                Assert.Equal(1, monitor.ReadCount);

                viewModel.IsAutomaticMonitoringEnabled = false;

                Assert.False(viewModel.IsMonitoring);
                Assert.True(monitor.LastReadToken.IsCancellationRequested);
            }
            finally
            {
                viewModel.Dispose();
            }
        });
    }

    [Fact]
    public void MemoryManagerViewModel_ReusesThePageMonitorAndStopsOnDisposal()
    {
        RunOnSta(() =>
        {
            var monitor = new BlockingMemoryStatisticsProvider();
            var viewModel = CreateViewModel(monitor, MemoryMonitoringSettings.Default);
            viewModel.StartMonitoring();
            Assert.True(viewModel.IsMonitoring);
            Assert.Equal(1, monitor.ReadCount);

            viewModel.IsAutomaticMonitoringEnabled = true;
            Assert.True(viewModel.IsMonitoring);
            Assert.Equal(1, monitor.ReadCount);

            viewModel.Dispose();

            Assert.False(viewModel.IsMonitoring);
            Assert.True(monitor.LastReadToken.IsCancellationRequested);
        });
    }

    [Fact]
    public void MemoryManagerViewModel_NotifiesWithCurrentUsageAndAvailableMemory()
    {
        RunOnSta(() =>
        {
            var monitor = new FixedMemoryStatisticsProvider(
                new PhysicalMemoryInfo(1_000, 930, 70, 93));
            var notifier = new CapturingMemoryAlertNotifier();
            var viewModel = CreateViewModel(
                monitor,
                new MemoryMonitoringSettings
                {
                    IsEnabled = true,
                    WarningThresholdPercent = 80,
                    CriticalThresholdPercent = 95
                },
                notifier);
            try
            {
                var alert = Assert.Single(notifier.Alerts);
                Assert.Equal(MemoryAlertSeverity.Warning, alert.Severity);
                Assert.Equal(93, alert.UsagePercent);
                Assert.Equal((ulong)70, alert.AvailableMemoryBytes);
                Assert.Contains(
                    $"{93.0.ToString("F1", CultureInfo.CurrentCulture)}%",
                    viewModel.LatestAlertText);
                Assert.Contains("available", viewModel.LatestAlertText);
                Assert.NotEqual("No alert timestamp.", viewModel.LatestAlertTimestampText);
            }
            finally
            {
                viewModel.Dispose();
            }
        });
    }

    private static MemoryManagerViewModel CreateViewModel(
        IMemoryStatisticsProvider monitor,
        MemoryMonitoringSettings settings,
        IMemoryAlertNotifier? notifier = null)
    {
        var settingsStore = new FakeMemoryMonitoringSettingsStore(settings);
        var localization = new LocalizationService(
            settingsStore,
            new WpfLocalizationResourceHost(new ResourceDictionary()),
            new FakeMemoryCleanupLogger());
        localization.Initialize();

        return new(
            monitor,
            LoggingService.Instance,
            new NoOpMemoryCleanupService(),
            settingsStore,
            notifier ?? new FakeMemoryAlertNotifier(),
            localization);
    }

    private static void RunOnSta(Action action)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                error = ex;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (error is not null)
            ExceptionDispatchInfo.Capture(error).Throw();
    }

    private sealed class BlockingMemoryStatisticsProvider : IMemoryStatisticsProvider
    {
        public int ReadCount { get; private set; }
        public CancellationToken LastReadToken { get; private set; }

        public Task<PhysicalMemoryInfo?> GetPhysicalMemoryInfoAsync(
            CancellationToken cancellationToken = default)
        {
            ReadCount++;
            LastReadToken = cancellationToken;
            var completion = new TaskCompletionSource<PhysicalMemoryInfo?>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            cancellationToken.Register(() => completion.TrySetCanceled(cancellationToken));
            return completion.Task;
        }

        public Task<ulong?> GetCachedMemoryBytesAsync(
            ulong totalPhysicalBytes,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<ulong?>(null);
    }

    private sealed class FixedMemoryStatisticsProvider(PhysicalMemoryInfo memory)
        : IMemoryStatisticsProvider
    {
        public Task<PhysicalMemoryInfo?> GetPhysicalMemoryInfoAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult<PhysicalMemoryInfo?>(memory);
        }

        public Task<ulong?> GetCachedMemoryBytesAsync(
            ulong totalPhysicalBytes,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<ulong?>(null);
    }

    private sealed class FakeMemoryMonitoringSettingsStore(MemoryMonitoringSettings settings)
        : IMemoryMonitoringSettingsStore
    {
        public MemoryMonitoringSettings Load() => settings;
        public void Save(MemoryMonitoringSettings savedSettings) => settings = savedSettings;
    }

    private sealed class FakeMemoryAlertNotifier : IMemoryAlertNotifier
    {
        public void Notify(MemoryThresholdAlert alert) { }
    }

    private sealed class CapturingMemoryAlertNotifier : IMemoryAlertNotifier
    {
        public List<MemoryThresholdAlert> Alerts { get; } = [];
        public void Notify(MemoryThresholdAlert alert) => Alerts.Add(alert);
    }

    private sealed class NoOpMemoryCleanupService : IMemoryCleanupService
    {
        public Task<MemoryCleanupResult> TrimCurrentProcessAsync(
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("Cleanup is not part of this test.");
    }

    private sealed class FakeMemoryCleanupLogger : IMemoryCleanupLogger
    {
        public void Log(LogLevel level, string category, string message, string? detail = null) { }
    }
}
