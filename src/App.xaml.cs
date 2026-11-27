// NEXUS Optimizer - App.xaml.cs
// MIT License

using Microsoft.Extensions.DependencyInjection;
using NexusOptimizer.Core.Composition;
using NexusOptimizer.Services;
using NexusOptimizer.UI.Views;
using System.IO;
using System.Linq;
using System.Windows;

namespace NexusOptimizer;

public partial class App : Application
{
    private ServiceProvider? _serviceProvider;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Elevated helper mode (launched with UAC):
        //   NexusOptimizer.exe --elevated-action <actionId> --result <resultFile>
        if (TryGetArg(e.Args, "--elevated-action", out var actionId) &&
            TryGetArg(e.Args, "--result", out var resultPath))
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            await RunElevatedActionAsync(actionId, resultPath);
            return;
        }

        RegisterGlobalExceptionHandlers();

        try
        {
            var services = new ServiceCollection();
            services.AddNexusOptimizer();
            _serviceProvider = services.BuildServiceProvider(new ServiceProviderOptions
            {
                ValidateOnBuild = true,
                ValidateScopes = true
            });

            var mainWindow = _serviceProvider.GetRequiredService<MainWindow>();
            MainWindow = mainWindow;
            mainWindow.Show();
        }
        catch (Exception ex)
        {
            LoggingService.Instance.LogException("Application", "Startup failed.", ex);
            MessageBox.Show(
                $"NEXUS Optimizer could not start:\n\n{ex.Message}",
                "NEXUS Optimizer — Startup Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _serviceProvider?.Dispose();
        _serviceProvider = null;
        base.OnExit(e);
    }

    private void RegisterGlobalExceptionHandlers()
    {
        DispatcherUnhandledException += (_, ex) =>
        {
            LoggingService.Instance.LogException(
                "Application",
                "Unhandled UI exception.",
                ex.Exception);

            MessageBox.Show(
                $"An unexpected error occurred:\n\n{ex.Exception.Message}\n\nThe application will continue running.",
                "NEXUS Optimizer — Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            ex.Handled = true;
        };

        AppDomain.CurrentDomain.UnhandledException += (_, ex) =>
        {
            if (ex.ExceptionObject is Exception exception)
                LoggingService.Instance.LogException("Application", "Fatal unhandled exception.", exception);
        };

        TaskScheduler.UnobservedTaskException += (_, ex) =>
        {
            LoggingService.Instance.LogException("Application", "Unobserved task exception.", ex.Exception);
            ex.SetObserved();
        };
    }

    private async Task RunElevatedActionAsync(string actionId, string resultPath)
    {
        int exitCode = 1;
        string payload;

        try
        {
            var service = new Optimizations.OptimizationService();
            var action = service.GetAvailableOptimizations()
                                .FirstOrDefault(a => a.Id == actionId);

            bool ok = action is not null && await service.ExecuteAsync(action);
            payload = ok
                ? "SUCCESS"
                : "FAILED|" + (action?.StatusMessage ?? $"Unknown action '{actionId}'.");
            exitCode = ok ? 0 : 1;
        }
        catch (Exception ex)
        {
            payload = "FAILED|" + ex.Message;
            LoggingService.Instance.LogException("Elevation", "Elevated action failed.", ex);
        }

        try { await File.WriteAllTextAsync(resultPath, payload); }
        catch { /* parent reports missing result */ }

        Shutdown(exitCode);
    }

    private static bool TryGetArg(string[] args, string name, out string value)
    {
        value = string.Empty;
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
            {
                value = args[i + 1];
                return true;
            }
        }
        return false;
    }
}
