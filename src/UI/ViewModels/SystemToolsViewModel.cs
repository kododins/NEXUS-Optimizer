using NexusOptimizer.Core.Helpers;
using NexusOptimizer.Services;
using NexusOptimizer.UI.Localization;
using System.Collections.ObjectModel;
using System.Windows.Input;

namespace NexusOptimizer.UI.ViewModels;

public sealed class SystemToolOption : ViewModelBase
{
    private readonly ILocalizationService _localization;

    public SystemToolOption(
        string toolName,
        string localizationKey,
        string icon,
        ILocalizationService localization)
    {
        ToolName = toolName;
        LocalizationKey = localizationKey;
        Icon = icon;
        _localization = localization;
        _localization.LanguageChanged += Localization_LanguageChanged;
    }

    public string ToolName { get; }
    public string LocalizationKey { get; }
    public string Icon { get; }
    public string DisplayName => _localization.GetString($"{LocalizationKey}.Name");
    public string LocalizedDescription => _localization.GetString($"{LocalizationKey}.Description");

    private void Localization_LanguageChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(DisplayName));
        OnPropertyChanged(nameof(LocalizedDescription));
    }
}

public sealed class SystemToolsViewModel : ViewModelBase
{
    private readonly SystemToolsService _tools;
    private readonly LoggingService _log;
    private readonly ILocalizationService _localization;
    private string _statusText = string.Empty;
    private string? _statusKey = LocalizationKeys.Ready;
    private object?[] _statusArguments = [];
    private bool _isBusy;

    public ObservableCollection<SystemToolOption> Tools { get; }

    public ICommand LaunchToolCommand { get; }
    public ICommand RunSfcCommand { get; }
    public ICommand RunDismCommand { get; }

    public string StatusText { get => _statusText; private set => SetField(ref _statusText, value); }
    public bool IsBusy { get => _isBusy; set => SetField(ref _isBusy, value); }

    public SystemToolsViewModel(
        SystemToolsService tools,
        LoggingService log,
        ILocalizationService localization)
    {
        _tools = tools;
        _log = log;
        _localization = localization;
        StatusText = _localization.GetString(LocalizationKeys.Ready);
        _localization.LanguageChanged += Localization_LanguageChanged;
        Tools =
        [
            new("Task Manager", "SystemTools.Tool.TaskManager", "\uE9D2", localization),
            new("Device Manager", "SystemTools.Tool.DeviceManager", "\uE772", localization),
            new("Disk Cleanup", "SystemTools.Tool.DiskCleanup", "\uE7B8", localization),
            new("Windows Update", "SystemTools.Tool.WindowsUpdate", "\uE895", localization),
            new("Network Settings", "SystemTools.Tool.NetworkSettings", "\uE774", localization),
            new("Event Viewer", "SystemTools.Tool.EventViewer", "\uE9D5", localization),
            new("Services", "SystemTools.Tool.Services", "\uE9F5", localization)
        ];

        LaunchToolCommand = new AsyncRelayCommand<string?>(LaunchAsync, _ => !IsBusy);
        RunSfcCommand = new AsyncRelayCommand(RunSfcAsync, () => !IsBusy);
        RunDismCommand = new AsyncRelayCommand(RunDismAsync, () => !IsBusy);
    }

    private async Task LaunchAsync(string? toolName)
    {
        if (toolName is null)
            return;

        IsBusy = true;
        try
        {
            var result = await _tools.LaunchToolAsync(toolName);
            var displayName = Tools.FirstOrDefault(tool => tool.ToolName == toolName)?.DisplayName ?? toolName;
            SetStatus(result.Success ? "SystemTools.Status.Opened" : "SystemTools.Status.CouldNotOpen", displayName);
        }
        catch (Exception ex)
        {
            SetStatus("Common.Status.Error", ex.Message);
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
        SetStatus("SystemTools.Status.RequestingSfc");
        try
        {
            var result = await _tools.RunSfcAsync();
            if (result.Success)
                SetStatus("SystemTools.Status.SfcStarted");
            else
                SetStatus("SystemTools.Status.SfcFailed", GetFailureDetail(result.Message, "SFC failed: "));
        }
        catch (Exception ex)
        {
            SetStatus("SystemTools.Status.SfcFailed", ex.Message);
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
        SetStatus("SystemTools.Status.RequestingDism");
        try
        {
            var result = await _tools.RunDismAsync();
            if (result.Success)
                SetStatus("SystemTools.Status.DismStarted");
            else
                SetStatus("SystemTools.Status.DismFailed", GetFailureDetail(result.Message, "DISM failed: "));
        }
        catch (Exception ex)
        {
            SetStatus("SystemTools.Status.DismFailed", ex.Message);
            _log.LogException("SystemTools", "DISM failed.", ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static string GetFailureDetail(string message, string prefix) =>
        message.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? message[prefix.Length..]
            : message;

    private void SetStatus(string key, params object?[] arguments)
    {
        _statusKey = key;
        _statusArguments = arguments;
        StatusText = _localization.Format(key, arguments);
    }

    private void Localization_LanguageChanged(object? sender, EventArgs e)
    {
        if (_statusKey is not null)
            StatusText = _localization.Format(_statusKey, _statusArguments);
    }
}
