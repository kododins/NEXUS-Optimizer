// NEXUS Optimizer - Dependency injection / composition tests
// MIT License

using Microsoft.Extensions.DependencyInjection;
using NexusOptimizer.Cleaner;
using NexusOptimizer.Core.Composition;
using NexusOptimizer.Optimizations;
using NexusOptimizer.Services;
using NexusOptimizer.SystemMonitor;
using NexusOptimizer.UI.Services;
using NexusOptimizer.UI.Themes;
using NexusOptimizer.UI.ViewModels;
using System.Runtime.ExceptionServices;

namespace NexusOptimizer.Tests;

public sealed class CompositionTests
{
    [Fact]
    public void AddNexusOptimizer_RegistersCoreServicesAsSingletons()
    {
        using var provider = new ServiceCollection()
            .AddNexusOptimizer()
            .BuildServiceProvider(new ServiceProviderOptions
            {
                ValidateOnBuild = true,
                ValidateScopes = true
            });

        Assert.Same(LoggingService.Instance, provider.GetRequiredService<LoggingService>());
        Assert.Same(provider.GetRequiredService<CleanerService>(), provider.GetRequiredService<CleanerService>());
        Assert.Same(provider.GetRequiredService<OptimizationService>(), provider.GetRequiredService<OptimizationService>());
        Assert.Same(provider.GetRequiredService<SystemToolsService>(), provider.GetRequiredService<SystemToolsService>());
        Assert.Same(LoggingService.Instance, provider.GetRequiredService<IMemoryCleanupLogger>());
        Assert.Same(provider.GetRequiredService<SystemMonitorService>(), provider.GetRequiredService<IMemoryStatisticsProvider>());
        Assert.IsType<MemoryCleanupService>(provider.GetRequiredService<IMemoryCleanupService>());
        Assert.IsType<WindowsCurrentProcessWorkingSetTrimmer>(
            provider.GetRequiredService<ICurrentProcessWorkingSetTrimmer>());
        Assert.IsType<MemoryMonitoringSettingsStore>(
            provider.GetRequiredService<IMemoryMonitoringSettingsStore>());
        Assert.IsType<WpfMemoryAlertNotifier>(provider.GetRequiredService<IMemoryAlertNotifier>());
        Assert.IsType<ThemeManager>(provider.GetRequiredService<IThemeManager>());
        Assert.IsType<WindowsSystemThemePreferenceProvider>(
            provider.GetRequiredService<ISystemThemePreferenceProvider>());
    }

    [Fact]
    public void AddNexusOptimizer_MissingLoggingRegistration_FailsValidation()
    {
        var services = new ServiceCollection();
        services.AddNexusOptimizer();

        var loggingDescriptor = services.First(d => d.ServiceType == typeof(LoggingService));
        services.Remove(loggingDescriptor);

        var exception = Assert.Throws<AggregateException>(() =>
            services.BuildServiceProvider(new ServiceProviderOptions
            {
                ValidateOnBuild = true,
                ValidateScopes = true
            }));

        Assert.Contains("LoggingService", exception.ToString());
    }

    [Fact]
    public void CompositionRoot_ResolvesMainViewModelAndNavigates()
    {
        RunOnSta(() =>
        {
            using var provider = new ServiceCollection()
                .AddNexusOptimizer()
                .BuildServiceProvider(new ServiceProviderOptions
                {
                    ValidateOnBuild = true,
                    ValidateScopes = true
                });

            var viewModel = provider.GetRequiredService<MainViewModel>();

            Assert.Same(viewModel.DashboardVM, viewModel.CurrentPageViewModel);
            Assert.True(viewModel.IsDashboard);

            viewModel.NavigateCommand.Execute(NavigationPage.Cleaner);
            Assert.Equal(NavigationPage.Cleaner, viewModel.CurrentPage);
            Assert.True(viewModel.IsCleaner);
            Assert.Same(viewModel.CleanerVM, viewModel.CurrentPageViewModel);

            viewModel.NavigateCommand.Execute(NavigationPage.Optimizations);
            Assert.Equal(NavigationPage.Optimizations, viewModel.CurrentPage);
            Assert.True(viewModel.IsOptimizations);
            Assert.Same(viewModel.OptimizationsVM, viewModel.CurrentPageViewModel);

            viewModel.NavigateCommand.Execute(NavigationPage.SystemTools);
            Assert.Equal(NavigationPage.SystemTools, viewModel.CurrentPage);
            Assert.True(viewModel.IsSystemTools);
            Assert.Same(viewModel.SystemToolsVM, viewModel.CurrentPageViewModel);

            viewModel.NavigateCommand.Execute(NavigationPage.Logs);
            Assert.Equal(NavigationPage.Logs, viewModel.CurrentPage);
            Assert.True(viewModel.IsLogs);
            Assert.Same(viewModel.LogsVM, viewModel.CurrentPageViewModel);

            viewModel.NavigateCommand.Execute(NavigationPage.MemoryManager);
            Assert.Equal(NavigationPage.MemoryManager, viewModel.CurrentPage);
            Assert.True(viewModel.IsMemoryManager);
            Assert.Same(viewModel.MemoryManagerVM, viewModel.CurrentPageViewModel);
            Assert.True(viewModel.MemoryManagerVM.IsMonitoring);

            viewModel.NavigateCommand.Execute(NavigationPage.Cleaner);
            Assert.False(viewModel.MemoryManagerVM.IsMonitoring);

            viewModel.NavigateCommand.Execute(NavigationPage.Settings);
            Assert.Equal(NavigationPage.Settings, viewModel.CurrentPage);
            Assert.True(viewModel.IsSettings);
            Assert.Same(viewModel.SettingsVM, viewModel.CurrentPageViewModel);
        });
    }

    [Fact]
    public void MemoryManagerViewModel_StopsMonitoringWhenDisposed()
    {
        RunOnSta(() =>
        {
            var provider = new ServiceCollection()
                .AddNexusOptimizer()
                .BuildServiceProvider();
            var viewModel = provider.GetRequiredService<MemoryManagerViewModel>();

            viewModel.StartMonitoring();
            Assert.True(viewModel.IsMonitoring);

            provider.Dispose();

            Assert.False(viewModel.IsMonitoring);
        });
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
}
