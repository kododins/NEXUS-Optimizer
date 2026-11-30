// NEXUS Optimizer - System Tools ViewModel
// MIT License

using NexusOptimizer.Core.Helpers;
using NexusOptimizer.Services;
using System.Collections.ObjectModel;
using System.Windows.Input;

namespace NexusOptimizer.UI.ViewModels;

public record SystemTool(string Name, string Icon, string Description, bool RequiresElevation = false);

public sealed class SystemToolsViewModel : ViewModelBase
{
    private readonly SystemToolsService _tools;
    private readonly LoggingService _log;

    private string _statusText = string.Empty;
    private bool _isBusy;

    public ObservableCollection<SystemTool> Tools { get; } =
    [
        new("Task Manager",    "\uE9D2", "View and manage running processes and performance.", false),
        new("Device Manager",  "\uE772", "Manage hardware devices and drivers.", false),
        new("Disk Cleanup",    "\uE7B8", "Open Windows Disk Cleanup utility.", false),
        new("Windows Update",  "\uE895", "Open Windows Update settings.", false),
        new("Network Settings","\uE774", "Open Network & Internet settings.", false),
        new("Event Viewer",    "\uE9D5", "View Windows system event logs.", false),
        new("Services",        "\uE9F5", "Manage Windows background services.", false),
    ];

    public ICommand LaunchToolCommand { get; }
    public ICommand RunSfcCommand     { get; }
    public ICommand RunDismCommand    { get; }

    public string StatusText { get => _statusText; set => SetField(ref _statusText, value); }
    public bool IsBusy       { get => _isBusy;     set => SetField(ref _isBusy, value); }

    public SystemToolsViewModel(SystemToolsService tools, LoggingService log)
    {
        _tools = tools;
        _log = log;

        LaunchToolCommand = new AsyncRelayCommand<string?>(LaunchAsync, _ => !IsBusy);
        RunSfcCommand     = new AsyncRelayCommand(RunSfcAsync, () => !IsBusy);
        RunDismCommand    = new AsyncRelayCommand(RunDismAsync, () => !IsBusy);
    }

    private async Task LaunchAsync(string? toolName)
    {
        if (toolName is null) return;

        IsBusy = true;
        try
        {
            var result = await _tools.LaunchToolAsync(toolName);
            StatusText = result.Message;
        }
        catch (Exception ex)
        {
            StatusText = $"Error: {ex.Message}";
            _log.LogException("SystemTools", $"Failed to launch {toolName}.", ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task RunSfcAsync()
    {
        IsBusy = true;
        StatusText = "Requesting elevation for SFC /scannow...";
        try
        {
            var result = await _tools.RunSfcAsync(new Progress<string>(m => StatusText = m));
            StatusText = result.Message;
        }
        catch (Exception ex)
        {
            StatusText = $"Error: {ex.Message}";
            _log.LogException("SystemTools", "SFC failed.", ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task RunDismAsync()
    {
        IsBusy = true;
        StatusText = "Requesting elevation for DISM CheckHealth...";
        try
        {
            var result = await _tools.RunDismAsync(new Progress<string>(m => StatusText = m));
            StatusText = result.Message;
        }
        catch (Exception ex)
        {
            StatusText = $"Error: {ex.Message}";
            _log.LogException("SystemTools", "DISM failed.", ex);
        }
        finally
        {
            IsBusy = false;
        }
    }
}
