using NexusOptimizer.Core.Helpers;
using NexusOptimizer.Core.Models;
using NexusOptimizer.Optimizations;
using NexusOptimizer.Services;
using NexusOptimizer.UI.Localization;
using NexusOptimizer.UI.Services;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Input;

namespace NexusOptimizer.UI.ViewModels;

public sealed class LocalizedOptimizationAction : ViewModelBase, IDisposable
{
    private readonly ILocalizationService _localization;
    private readonly string _keyPrefix;
    private bool _disposed;

    public LocalizedOptimizationAction(OptimizationAction action, ILocalizationService localization)
    {
        Action = action;
        _localization = localization;
        _keyPrefix = $"Optimizations.Action.{action.Id}";
        Action.PropertyChanged += Action_PropertyChanged;
        _localization.LanguageChanged += Localization_LanguageChanged;
    }

    public OptimizationAction Action { get; }
    public string Name => _localization.GetString($"{_keyPrefix}.Name");
    public string Description => _localization.GetString($"{_keyPrefix}.Description");
    public string WhatItDoes => _localization.GetString($"{_keyPrefix}.WhatItDoes");
    public string WhatItChanges => _localization.GetString($"{_keyPrefix}.WhatItChanges");
    public string SideEffects => _localization.GetString($"{_keyPrefix}.SideEffects");
    public string HowToReverse => _localization.GetString($"{_keyPrefix}.HowToReverse");
    public bool RequiresElevation => Action.RequiresElevation;
    public bool IsDestructive => Action.IsDestructive;
    public OptimizationStatus Status => Action.Status;

    private void Action_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(OptimizationAction.Status))
            OnPropertyChanged(nameof(Status));
    }

    private void Localization_LanguageChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Description));
        OnPropertyChanged(nameof(WhatItDoes));
        OnPropertyChanged(nameof(WhatItChanges));
        OnPropertyChanged(nameof(SideEffects));
        OnPropertyChanged(nameof(HowToReverse));
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        Action.PropertyChanged -= Action_PropertyChanged;
        _localization.LanguageChanged -= Localization_LanguageChanged;
    }
}

public sealed class OptimizationsViewModel : ViewModelBase, IDisposable
{
    private readonly OptimizationService _service;
    private readonly LoggingService _log;
    private readonly ILocalizationService _localization;

    private LocalizedOptimizationAction? _selectedAction;
    private bool _isRunning;
    private string _statusText = string.Empty;
    private string? _statusKey = "Optimizations.Status.SelectPrompt";
    private object?[] _statusArguments = [];
    private bool _disposed;

    public ObservableCollection<LocalizedOptimizationAction> Actions { get; } = [];

    public ICommand RunSelectedCommand { get; }
    public ICommand SelectActionCommand { get; }

    public LocalizedOptimizationAction? SelectedAction
    {
        get => _selectedAction;
        set
        {
            if (SetField(ref _selectedAction, value))
                System.Windows.Input.CommandManager.InvalidateRequerySuggested();
        }
    }

    public bool IsRunning
    {
        get => _isRunning;
        set { SetField(ref _isRunning, value); System.Windows.Input.CommandManager.InvalidateRequerySuggested(); }
    }

    public string StatusText { get => _statusText; private set => SetField(ref _statusText, value); }

    public OptimizationsViewModel(
        OptimizationService service,
        LoggingService log,
        ILocalizationService localization)
    {
        _service = service;
        _log = log;
        _localization = localization;
        _localization.LanguageChanged += Localization_LanguageChanged;

        foreach (var action in _service.GetAvailableOptimizations())
            Actions.Add(new LocalizedOptimizationAction(action, localization));

        StatusText = _localization.GetString(_statusKey);
        RunSelectedCommand = new AsyncRelayCommand(
            RunSelectedAsync,
            () => SelectedAction is not null && !IsRunning);
        SelectActionCommand = new RelayCommand<LocalizedOptimizationAction?>(
            action => SelectedAction = action);
    }

    private async Task RunSelectedAsync()
    {
        if (SelectedAction is null)
            return;

        var displayAction = SelectedAction;
        var action = displayAction.Action;
        if (action.IsDestructive)
        {
            var confirm = ThemedMessageDialog.Show(
                _localization.Format(
                    "Optimizations.Dialog.Destructive",
                    Environment.NewLine,
                    displayAction.WhatItChanges,
                    displayAction.SideEffects),
                _localization.Format("Optimizations.Dialog.Title.Confirm", displayAction.Name),
                System.Windows.MessageBoxButton.YesNo,
                System.Windows.MessageBoxImage.Warning);
            if (confirm != System.Windows.MessageBoxResult.Yes)
                return;
        }

        IsRunning = true;
        try
        {
            if (action.RequiresElevation && !ElevationService.IsElevated)
            {
                SetStatus("Optimizations.Status.RequestingAdmin", displayAction.Name);
                var elevated = await ElevationService.RunElevatedActionAsync(action.Id);

                action.Status = elevated.Success
                    ? OptimizationStatus.Success
                    : OptimizationStatus.Failed;
                action.StatusMessage = elevated.Message;

                if (elevated.Success)
                    SetStatus("Optimizations.Status.SuccessElevated", displayAction.Name);
                else
                    SetStatus("Optimizations.Status.FailedAction", displayAction.Name, elevated.Message);
                return;
            }

            SetStatus("Optimizations.Status.RunningAction", displayAction.Name);
            var progress = new Progress<string>(_ =>
            {
                if (IsRunning)
                    SetStatus("Optimizations.Status.RunningAction", displayAction.Name);
            });
            bool result = await _service.ExecuteAsync(action, progress);

            if (result)
                SetStatus("Optimizations.Status.SuccessAction", displayAction.Name);
            else
                SetStatus(
                    "Optimizations.Status.FailedAction",
                    displayAction.Name,
                    _localization.GetString("Optimizations.Status.OperationFailed"));
        }
        catch (Exception ex)
        {
            action.Status = OptimizationStatus.Failed;
            action.StatusMessage = ex.Message;
            SetStatus("Optimizations.Status.Error", displayAction.Name, ex.Message);
            _log.LogException("Optimization", $"{action.Name} failed.", ex);
        }
        finally
        {
            IsRunning = false;
        }
    }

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

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _localization.LanguageChanged -= Localization_LanguageChanged;
        foreach (var action in Actions)
            action.Dispose();
    }
}
