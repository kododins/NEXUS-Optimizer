// NEXUS Optimizer - Application composition root
// MIT License

using Microsoft.Extensions.DependencyInjection;
using NexusOptimizer.Cleaner;
using NexusOptimizer.Optimizations;
using NexusOptimizer.Services;
using NexusOptimizer.SystemMonitor;
using NexusOptimizer.UI.ViewModels;
using NexusOptimizer.UI.Views;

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

        services.AddSingleton<SystemMonitorService>();
        services.AddSingleton<CleanerService>();
        services.AddSingleton<OptimizationService>();
        services.AddSingleton<SystemToolsService>();

        services.AddSingleton<DashboardViewModel>();
        services.AddSingleton<CleanerViewModel>();
        services.AddSingleton<OptimizationsViewModel>();
        services.AddSingleton<SystemToolsViewModel>();
        services.AddSingleton<LogsViewModel>();
        services.AddSingleton<MainViewModel>();

        services.AddSingleton<MainWindow>(sp => new MainWindow
        {
            DataContext = sp.GetRequiredService<MainViewModel>()
        });

        return services;
    }
}
