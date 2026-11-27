// NEXUS Optimizer - Cleaner ViewModel
// MIT License

using NexusOptimizer.Cleaner;
using NexusOptimizer.Core.Helpers;
using NexusOptimizer.Core.Models;
using NexusOptimizer.Services;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;

namespace NexusOptimizer.UI.ViewModels;

public sealed class CleanerViewModel : ViewModelBase
{
    private readonly CleanerService _cleaner;
    private readonly LoggingService _log;

    private bool _isScanning;
    private bool _isCleaning;
    private bool _hasScanResults;
    private bool _hasCleaningErrors;
    private string _statusText = "Click 'Scan' to find temporary files.";
    private string _totalSizeText = "0 B";
    private string _progressText = string.Empty;

    public ObservableCollection<CleanerItem> ScanResults { get; } = [];
    public ObservableCollection<string> CleaningHistory { get; } = [];
    public ObservableCollection<string> CleaningErrors { get; } = [];

    public ICommand ScanCommand { get; }
    public ICommand CleanCommand { get; }
    public ICommand SelectAllCommand { get; }
    public ICommand SelectNoneCommand { get; }

    public bool IsScanning  { get => _isScanning;  set { SetField(ref _isScanning, value); UpdateCommands(); } }
    public bool IsCleaning  { get => _isCleaning;  set { SetField(ref _isCleaning, value); UpdateCommands(); } }
    public bool HasScanResults { get => _hasScanResults; set => SetField(ref _hasScanResults, value); }
    public bool HasCleaningErrors { get => _hasCleaningErrors; set => SetField(ref _hasCleaningErrors, value); }
    public string StatusText { get => _statusText; set => SetField(ref _statusText, value); }
    public string TotalSizeText { get => _totalSizeText; set => SetField(ref _totalSizeText, value); }
    public string ProgressText { get => _progressText; set => SetField(ref _progressText, value); }

    public CleanerViewModel(CleanerService cleaner, LoggingService log)
    {
        _cleaner = cleaner;
        _log = log;

        ScanCommand     = new AsyncRelayCommand(ScanAsync, () => !IsScanning && !IsCleaning);
        CleanCommand    = new AsyncRelayCommand(CleanAsync, () => HasScanResults && !IsScanning && !IsCleaning);
        SelectAllCommand  = new RelayCommand(_ => SetAllSelected(true));
        SelectNoneCommand = new RelayCommand(_ => SetAllSelected(false));
    }

    private async Task ScanAsync()
    {
        IsScanning = true;
        ScanResults.Clear();
        HasScanResults = false;
        StatusText = "Scanning...";
        TotalSizeText = "0 B";

        var progress = new Progress<string>(msg => ProgressText = msg);
        try
        {
            var results = await _cleaner.ScanAsync(progress);
            foreach (var item in results)
            {
                // Keep the "Selected:" total in sync when a checkbox is toggled.
                item.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(CleanerItem.IsSelected))
                        UpdateTotalSize();
                };
                ScanResults.Add(item);
            }

            UpdateTotalSize();
            HasScanResults = ScanResults.Count > 0;
            StatusText = HasScanResults
                ? $"Found {ScanResults.Count} categories. Total: {TotalSizeText}"
                : "No temporary files found.";
            _log.Log(LogLevel.Info, "Cleaner", $"Scan complete. {ScanResults.Count} categories found.");
        }
        catch (Exception ex)
        {
            StatusText = $"Scan error: {ex.Message}";
            _log.Log(LogLevel.Error, "Cleaner", "Scan failed.", ex.Message);
        }
        finally
        {
            IsScanning = false;
            ProgressText = string.Empty;
        }
    }

    private async Task CleanAsync()
    {
        var selected = ScanResults.Where(r => r.IsSelected).ToList();
        if (selected.Count == 0)
        {
            StatusText = "No items selected.";
            return;
        }

        // Check for destructive items
        bool hasRecycleBin = selected.Any(s => s.ItemType == CleanerItemType.RecycleBin);
        if (hasRecycleBin)
        {
            var confirm = MessageBox.Show(
                "This will permanently empty your Recycle Bin.\n\nFiles in the Recycle Bin cannot be recovered after this operation.\n\nAre you sure?",
                "Confirm: Empty Recycle Bin",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (confirm != MessageBoxResult.Yes)
            {
                selected = selected.Where(s => s.ItemType != CleanerItemType.RecycleBin).ToList();
                if (selected.Count == 0) return;
            }
        }

        IsCleaning = true;
        StatusText = "Cleaning...";
        CleaningErrors.Clear();
        HasCleaningErrors = false;

        var progress = new Progress<string>(msg => ProgressText = msg);
        try
        {
            var (bytesFreed, filesDeleted, errors) = await _cleaner.CleanAsync(selected, progress);
            var msg = $"Cleaned {filesDeleted:N0} files, freed {FormatBytes(bytesFreed)}.";
            if (errors.Count > 0) msg += $" ({errors.Count} skipped.)";
            CleaningHistory.Insert(0, $"[{DateTime.Now:HH:mm:ss}] {msg}");
            if (CleaningHistory.Count > 100) CleaningHistory.RemoveAt(CleaningHistory.Count - 1);

            // Show which individual files could not be removed (locked / access denied).
            const int maxDisplayedErrors = 200;
            foreach (var error in errors.Take(maxDisplayedErrors))
                CleaningErrors.Add(error);
            if (errors.Count > maxDisplayedErrors)
                CleaningErrors.Add($"… and {errors.Count - maxDisplayedErrors:N0} more.");
            HasCleaningErrors = CleaningErrors.Count > 0;

            // Rescan so the list and totals reflect what actually remains.
            await ScanAsync();
            if (!StatusText.StartsWith("Scan error", StringComparison.Ordinal))
            {
                StatusText = HasScanResults
                    ? $"{msg} Remaining: {TotalSizeText}."
                    : $"{msg} No temporary files remain.";
            }
        }
        catch (Exception ex)
        {
            StatusText = $"Clean error: {ex.Message}";
            _log.Log(LogLevel.Error, "Cleaner", "Clean failed.", ex.Message);
        }
        finally
        {
            IsCleaning = false;
            ProgressText = string.Empty;
        }
    }

    private void SetAllSelected(bool value)
    {
        foreach (var item in ScanResults) item.IsSelected = value;
        UpdateTotalSize();
    }

    private void UpdateTotalSize()
    {
        long total = ScanResults.Where(r => r.IsSelected).Sum(r => r.SizeBytes);
        TotalSizeText = FormatBytes(total);
        OnPropertyChanged(nameof(TotalSizeText));
    }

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

    private void UpdateCommands()
    {
        System.Windows.Input.CommandManager.InvalidateRequerySuggested();
    }
}
