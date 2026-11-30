// NEXUS Optimizer - CleanerItem model
// MIT License

using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace NexusOptimizer.Core.Models;

/// <summary>Represents a category of temporary files found during scan.</summary>
public sealed class CleanerItem : INotifyPropertyChanged
{
    private long _sizeBytes;
    private int _fileCount;
    private bool _isSelected = true;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Category { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string Path { get; init; } = string.Empty;
    public bool IsSafeToDelete { get; init; } = true;
    public CleanerItemType ItemType { get; init; }

    /// <summary>File pattern used during scan; cleanup deletes only matching files.</summary>
    public string FilePattern { get; init; } = "*";

    public long SizeBytes
    {
        get => _sizeBytes;
        set
        {
            if (_sizeBytes == value) return;
            _sizeBytes = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SizeDisplay));
        }
    }

    public int FileCount
    {
        get => _fileCount;
        set
        {
            if (_fileCount == value) return;
            _fileCount = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(FileCountDisplay));
        }
    }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value) return;
            _isSelected = value;
            OnPropertyChanged();
        }
    }

    public string SizeDisplay => FormatBytes(SizeBytes);
    public string FileCountDisplay => $"{FileCount:N0} file{(FileCount == 1 ? "" : "s")}";

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    private static string FormatBytes(long bytes)
    {
        const double gb = 1024.0 * 1024 * 1024;
        const double mb = 1024.0 * 1024;
        const double kb = 1024.0;
        return bytes >= (long)gb ? $"{bytes / gb:F2} GB"
             : bytes >= (long)mb ? $"{bytes / mb:F1} MB"
             : bytes >= (long)kb ? $"{bytes / kb:F0} KB"
             : $"{bytes} B";
    }
}

public enum CleanerItemType
{
    UserTemp,
    WindowsTemp,
    RecycleBin,
    BrowserCache,
    SystemLogs,
    ThumbnailCache
}
