// NEXUS Optimizer - Optimizations ViewModel
// MIT License

using NexusOptimizer.Core.Helpers;
using NexusOptimizer.Core.Models;
using NexusOptimizer.Optimizations;
using NexusOptimizer.Services;
using System.Collections.ObjectModel;
using System.Windows.Input;

namespace NexusOptimizer.UI.ViewModels;

public sealed class OptimizationsViewModel : ViewModelBase
{
    private readonly OptimizationService _service;
    private readonly LoggingService _log;

    private OptimizationAction? _selectedAction;
    private bool _isRunning;
    private string _statusText = "Select an optimization to view details.";

    public ObservableCollection<OptimizationAction> Actions { get; } = [];

    public ICommand RunSelectedCommand { get; }
    public ICommand SelectActionCommand { get; }

    public OptimizationAction? SelectedAction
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

    public string StatusText
    {
        get => _statusText;
        set => SetField(ref _statusText, value);
    }

    public OptimizationsViewModel(OptimizationService service, LoggingService log)
    {
        _service = service;
        _log = log;

        foreach (var action in _service.GetAvailableOptimizations())
            Actions.Add(action);

        RunSelectedCommand  = new AsyncRelayCommand(RunSelectedAsync, () => SelectedAction is not null && !IsRunning);
        SelectActionCommand = new RelayCommand<OptimizationAction?>(a => SelectedAction = a);
    }

    private async Task RunSelectedAsync()
    {
        if (SelectedAction is null) return;

        // Confirm destructive actions
        if (SelectedAction.IsDestructive)
        {
            var confirm = System.Windows.MessageBox.Show(
                $"This action is marked as potentially destructive:\n\n{SelectedAction.WhatItChanges}\n\n" +
                $"Side effects: {SelectedAction.SideEffects}\n\nProceed?",
                $"Confirm: {SelectedAction.Name}",
                System.Windows.MessageBoxButton.YesNo,
                System.Windows.MessageBoxImage.Warning);
            if (confirm != System.Windows.MessageBoxResult.Yes) return;
        }

        IsRunning = true;
        try
        {
            // Actions that need Administrator rights are handed to an elevated instance.
            if (SelectedAction.RequiresElevation && !ElevationService.IsElevated)
            {
                StatusText = $"Requesting administrator privileges for {SelectedAction.Name}...";
                var elevated = await ElevationService.RunElevatedActionAsync(SelectedAction.Id);

                SelectedAction.Status = elevated.Success
                    ? OptimizationStatus.Success
                    : OptimizationStatus.Failed;
                SelectedAction.StatusMessage = elevated.Message;

                StatusText = elevated.Success
                    ? $"✓ {SelectedAction.Name} completed successfully (elevated)."
                    : $"✗ {SelectedAction.Name} failed: {elevated.Message}";
                IsRunning = false;
                return;
            }

            StatusText = $"Running: {SelectedAction.Name}...";

            var progress = new Progress<string>(msg =>
            {
                // Ignore progress callbacks that arrive after the action finished
                // (Progress<T> posts asynchronously and can otherwise overwrite the result).
                if (IsRunning) StatusText = msg;
            });
            bool result = await _service.ExecuteAsync(SelectedAction, progress);

            StatusText = result
                ? $"✓ {SelectedAction.Name} completed successfully."
                : $"✗ {SelectedAction.Name} failed: {SelectedAction.StatusMessage}";
        }
        catch (Exception ex)
        {
            SelectedAction.Status = OptimizationStatus.Failed;
            SelectedAction.StatusMessage = ex.Message;
            StatusText = $"✗ {SelectedAction.Name} failed: {ex.Message}";
            _log.LogException("Optimization", $"{SelectedAction.Name} failed.", ex);
        }
        finally
        {
            IsRunning = false;
        }
    }
}
