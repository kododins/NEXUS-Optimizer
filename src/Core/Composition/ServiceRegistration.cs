// NEXUS Optimizer - Application composition root
// MIT License

using Microsoft.Extensions.DependencyInjection;
using NexusOptimizer.Cleaner;
using NexusOptimizer.Optimizations;
using NexusOptimizer.Services;
using NexusOptimizer.SystemMonitor;
using NexusOptimizer.UI.ViewModels;
using NexusOptimizer.UI.Services;
using NexusOptimizer.UI.Localization;
using NexusOptimizer.UI.Themes;
using NexusOptimizer.UI.Views;
using System.IO;
using System.Windows;

namespace NexusOptimizer.Core.Composition;

/// <summary>
/// Central registration point for services and view models.
/// Keeping construction here makes the dependency graph explicit and testable.
/// </summary>
public static class ServiceRegistration
{
    public static IServiceCollection AddNexusOptimizer(this IServiceCollection services)
    {
        services.AddSingleton(LoggingService.Instance);
        services.AddSingleton<IMemoryCleanupLogger>(sp => sp.GetRequiredService<LoggingService>());

        services.AddSingleton<SystemMonitorService>();
        services.AddSingleton<IMemoryStatisticsProvider>(sp => sp.GetRequiredService<SystemMonitorService>());
        services.AddSingleton<ICurrentProcessWorkingSetTrimmer, WindowsCurrentProcessWorkingSetTrimmer>();
        services.AddSingleton<IMemoryCleanupService, MemoryCleanupService>();
        services.AddSingleton<IMemoryMonitoringSettingsStore>(sp =>
            new MemoryMonitoringSettingsStore(
                Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "NexusOptimizer",
                    "memory-monitoring.json"),
                sp.GetRequiredService<IMemoryCleanupLogger>()));
        services.AddSingleton<IMemoryAlertNotifier, WpfMemoryAlertNotifier>();
        services.AddSingleton<ISystemThemePreferenceProvider, WindowsSystemThemePreferenceProvider>();
        services.AddSingleton<IThemeResourceHost>(_ =>
            new WpfThemeResourceHost(
                Application.Current?.Resources ?? new ResourceDictionary()));
        services.AddSingleton<ILocalizationResourceHost>(_ =>
            new WpfLocalizationResourceHost(
                Application.Current?.Resources ?? new ResourceDictionary()));
        services.AddSingleton<ILocalizationService, LocalizationService>();
        services.AddSingleton<IThemeManager, ThemeManager>();
        services.AddSingleton<CleanerService>();
        services.AddSingleton<OptimizationService>();
        services.AddSingleton<SystemToolsService>();

        services.AddSingleton<DashboardViewModel>();
        services.AddSingleton<CleanerViewModel>();
        services.AddSingleton<OptimizationsViewModel>();
        services.AddSingleton<SystemToolsViewModel>();
        services.AddSingleton<LogsViewModel>();
        services.AddSingleton<MemoryManagerViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<MainViewModel>();

        services.AddSingleton<MainWindow>(sp => new MainWindow
        {
            DataContext = sp.GetRequiredService<MainViewModel>()
        });

        return services;
    }
}
