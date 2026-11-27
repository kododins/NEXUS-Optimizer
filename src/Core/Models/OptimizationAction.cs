// NEXUS Optimizer - OptimizationAction model
// MIT License

using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace NexusOptimizer.Core.Models;

/// <summary>Describes a single optimization that can be applied.</summary>
public sealed class OptimizationAction : INotifyPropertyChanged
{
    private bool _isAvailable = true;
    private OptimizationStatus _status = OptimizationStatus.Ready;
    private string _statusMessage = string.Empty;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Id { get; init; } = Guid.NewGuid().ToString();
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string WhatItDoes { get; init; } = string.Empty;
    public string WhatItChanges { get; init; } = string.Empty;
    public string SideEffects { get; init; } = string.Empty;
    public string HowToReverse { get; init; } = string.Empty;
    public OptimizationCategory Category { get; init; }
    public bool RequiresElevation { get; init; }
    public bool IsDestructive { get; init; }

    public bool IsAvailable
    {
        get => _isAvailable;
        set
        {
            if (_isAvailable == value) return;
            _isAvailable = value;
            OnPropertyChanged();
        }
    }

    public OptimizationStatus Status
    {
        get => _status;
        set
        {
            if (_status == value) return;
            _status = value;
            OnPropertyChanged();
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set
        {
            if (_statusMessage == value) return;
            _statusMessage = value;
            OnPropertyChanged();
        }
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public enum OptimizationCategory
{
    Network,
    PowerPlan,
    Startup,
    Storage,
    Maintenance
}

public enum OptimizationStatus
{
    Ready,
    Running,
    Success,
    Failed,
    Skipped
}
