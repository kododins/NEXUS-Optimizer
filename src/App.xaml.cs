// NEXUS Optimizer - App.xaml.cs
// MIT License

using Microsoft.Extensions.DependencyInjection;
using NexusOptimizer.Core.Composition;
using NexusOptimizer.Services;
using NexusOptimizer.UI.Views;
using NexusOptimizer.UI.Themes;
using NexusOptimizer.UI.Services;
using NexusOptimizer.UI.Localization;
using System.IO;
using System.Linq;
using System.Globalization;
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

        SplashWindow? splash = null;

        try
        {
            // The splash appears immediately while services are composed.
            splash = new SplashWindow();
            splash.Show();
            var intro = splash.PlayIntroAsync();

            var services = new ServiceCollection();
            services.AddNexusOptimizer();
            _serviceProvider = services.BuildServiceProvider(new ServiceProviderOptions
            {
                ValidateOnBuild = true,
                ValidateScopes = true
            });

            _serviceProvider.GetRequiredService<ILocalizationService>().Initialize();
            _serviceProvider.GetRequiredService<IThemeManager>().Initialize();
            var mainWindow = _serviceProvider.GetRequiredService<MainWindow>();
            MainWindow = mainWindow;

            await intro;

            // If the splash was closed by the user or the OS while starting,
            // do not try to reveal the main window during shutdown.
            if (Dispatcher.HasShutdownStarted ||
                splash is null ||
                !splash.IsVisible)
            {
                return;
            }

            // Hand the logo reveal over to the main shell without a gap.
            mainWindow.PrepareIntro();
            mainWindow.Show();
            mainWindow.Activate();

            await Task.WhenAll(mainWindow.PlayIntroAsync(), splash.PlayExitAsync());
            if (splash.IsVisible)
                splash.Close();
            splash = null;
            mainWindow.Focus();
        }
        catch (Exception ex)
        {
            try { splash?.Close(); } catch { /* ignore transition cleanup */ }
            LoggingService.Instance.LogException("Application", "Startup failed.", ex);
            ThemedMessageDialog.Show(
                FormatLocalized(
                    "App.Dialog.StartupError",
                    "NEXUS Optimizer could not start:{0}{0}{1}",
                    Environment.NewLine,
                    ex.Message),
                GetLocalizedText("App.Dialog.Title.StartupError", "NEXUS Optimizer - Startup Error"),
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

            ThemedMessageDialog.Show(
                FormatLocalized(
                    "App.Dialog.UnexpectedError",
                    "An unexpected error occurred:{0}{0}{1}{0}{0}The application will continue running.",
                    Environment.NewLine,
                    ex.Exception.Message),
                GetLocalizedText("App.Dialog.Title.Error", "NEXUS Optimizer - Error"),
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

    private string GetLocalizedText(string key, string fallback) =>
        TryFindResource(key) as string ?? fallback;

    private string FormatLocalized(string key, string fallback, params object?[] arguments) =>
        string.Format(
            CultureInfo.CurrentCulture,
            GetLocalizedText(key, fallback),
            arguments);

    private async Task RunElevatedActionAsync(string actionId, string resultPath)
    {
        // Reject unsafe result paths before running any elevated action.
        if (!IsSafeResultPath(resultPath))
        {
            Shutdown(1);
            return;
        }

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

        // Only write to the validated temp file created by the parent process.
        await TryWriteResultAsync(resultPath, payload);

        Shutdown(exitCode);
    }

    /// <summary>
    /// Accepts only a not-yet-existing result file named
    /// nexus-elevated-&lt;32 hex chars&gt;.txt that sits directly in a temp
    /// directory (the caller's temp root or a per-user AppData\Local\Temp).
    /// </summary>
    private static bool IsSafeResultPath(string resultPath)
    {
        try
        {
            var fullPath = Path.GetFullPath(resultPath);
            var fileName = Path.GetFileName(fullPath);
            const string prefix = "nexus-elevated-";
            if (!fileName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
                !fileName.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
                return false;

            var token = fileName.Substring(prefix.Length, fileName.Length - prefix.Length - 4);
            if (token.Length != 32 || !token.All(Uri.IsHexDigit))
                return false;

            var directory = Path.GetDirectoryName(fullPath)?
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (string.IsNullOrEmpty(directory))
                return false;

            // Accept the current temp root, or another user's per-user temp
            // directory when UAC elevates with different credentials.
            var tempRoot = Path.GetFullPath(Path.GetTempPath())
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var parts = directory.Split(
                [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
                StringSplitOptions.RemoveEmptyEntries);
            var isUserTemp = parts.Length >= 3 &&
                parts[^1].Equals("Temp", StringComparison.OrdinalIgnoreCase) &&
                parts[^2].Equals("Local", StringComparison.OrdinalIgnoreCase) &&
                parts[^3].Equals("AppData", StringComparison.OrdinalIgnoreCase);

            if (!string.Equals(directory, tempRoot, StringComparison.OrdinalIgnoreCase) && !isUserTemp)
                return false;

            // CreateNew below also protects against a pre-created link/file.
            return !File.Exists(fullPath) && !Directory.Exists(fullPath);
        }
        catch
        {
            return false;
        }
    }

    private static async Task<bool> TryWriteResultAsync(string resultPath, string payload)
    {
        if (!IsSafeResultPath(resultPath))
            return false;

        try
        {
            await using var stream = new FileStream(
                resultPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                4096,
                FileOptions.Asynchronous);
            await using var writer = new StreamWriter(stream);
            await writer.WriteAsync(payload);
            return true;
        }
        catch
        {
            return false;
        }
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
