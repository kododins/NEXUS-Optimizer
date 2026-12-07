using NexusOptimizer.Cleaner;
using NexusOptimizer.Core.Helpers;
using NexusOptimizer.Core.Models;
using NexusOptimizer.Services;
using NexusOptimizer.UI.Localization;
using NexusOptimizer.UI.Services;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;

namespace NexusOptimizer.UI.ViewModels;

public sealed class CleanerViewModel : ViewModelBase, IDisposable
{
    private readonly CleanerService _cleaner;
    private readonly LoggingService _log;
    private readonly ILocalizationService _localization;

    private bool _isScanning;
    private bool _isCleaning;
    private bool _hasScanResults;
    private bool _hasCleaningErrors;
    private string _statusText = string.Empty;
    private string? _statusKey = "Cleaner.Status.PromptScan";
    private object?[] _statusArguments = [];
    private string _totalSizeText = "0 B";
    private string _progressText = string.Empty;
    private string? _progressKey;
    private object?[] _progressArguments = [];
    private bool _disposed;

    public ObservableCollection<CleanerItemOption> ScanResults { get; } = [];
    public ObservableCollection<string> CleaningHistory { get; } = [];
    public ObservableCollection<string> CleaningErrors { get; } = [];

    public ICommand ScanCommand { get; }
    public ICommand CleanCommand { get; }
    public ICommand SelectAllCommand { get; }
    public ICommand SelectNoneCommand { get; }

    public bool IsScanning
    {
        get => _isScanning;
        set { SetField(ref _isScanning, value); UpdateCommands(); }
    }

    public bool IsCleaning
    {
        get => _isCleaning;
        set { SetField(ref _isCleaning, value); UpdateCommands(); }
    }

    public bool HasScanResults { get => _hasScanResults; set => SetField(ref _hasScanResults, value); }
    public bool HasCleaningErrors { get => _hasCleaningErrors; set => SetField(ref _hasCleaningErrors, value); }
    public string StatusText { get => _statusText; private set => SetField(ref _statusText, value); }
    public string TotalSizeText { get => _totalSizeText; private set => SetField(ref _totalSizeText, value); }
    public string ProgressText { get => _progressText; private set => SetField(ref _progressText, value); }

    public CleanerViewModel(
        CleanerService cleaner,
        LoggingService log,
        ILocalizationService localization)
    {
        _cleaner = cleaner;
        _log = log;
        _localization = localization;
        StatusText = _localization.GetString(_statusKey);
        _localization.LanguageChanged += Localization_LanguageChanged;

        ScanCommand = new AsyncRelayCommand(ScanAsync, () => !IsScanning && !IsCleaning);
        CleanCommand = new AsyncRelayCommand(CleanAsync, () => HasScanResults && !IsScanning && !IsCleaning);
        SelectAllCommand = new RelayCommand(_ => SetAllSelected(true));
        SelectNoneCommand = new RelayCommand(_ => SetAllSelected(false));
    }

    private async Task ScanAsync()
    {
        foreach (var item in ScanResults)
            item.Dispose();
        IsScanning = true;
        ScanResults.Clear();
        HasScanResults = false;
        SetStatus("Cleaner.Status.Scanning");
        TotalSizeText = "0 B";

        var progress = new Progress<string>(SetScanProgress);
        try
        {
            var results = await _cleaner.ScanAsync(progress);
            foreach (var item in results)
            {
                item.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(CleanerItem.IsSelected))
                        UpdateTotalSize();
                };
                ScanResults.Add(new CleanerItemOption(item, _localization));
            }

            UpdateTotalSize();
            HasScanResults = ScanResults.Count > 0;
            if (HasScanResults)
                SetStatus("Cleaner.Status.FoundCategories", ScanResults.Count, TotalSizeText);
            else
                SetStatus("Cleaner.Status.NoFiles");
            _log.Log(LogLevel.Info, "Cleaner", $"Scan complete. {ScanResults.Count} categories found.");
        }
        catch (Exception ex)
        {
            SetStatus("Cleaner.Status.ScanError", ex.Message);
            _log.Log(LogLevel.Error, "Cleaner", "Scan failed.", ex.Message);
        }
        finally
        {
            IsScanning = false;
            SetProgress(string.Empty);
        }
    }

    private async Task CleanAsync()
    {
        var selected = ScanResults.Where(item => item.IsSelected).ToList();
        if (selected.Count == 0)
        {
            SetStatus("Cleaner.Status.NoSelection");
            return;
        }

        bool hasRecycleBin = selected.Any(item => item.Item.ItemType == CleanerItemType.RecycleBin);
        if (hasRecycleBin)
        {
            var confirm = ThemedMessageDialog.Show(
                _localization.Format("Cleaner.Dialog.ConfirmRecycleBin", Environment.NewLine),
                _localization.GetString("Cleaner.Dialog.Title.ConfirmRecycleBin"),
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (confirm != MessageBoxResult.Yes)
            {
                selected = selected.Where(item => item.Item.ItemType != CleanerItemType.RecycleBin).ToList();
                if (selected.Count == 0)
                    return;
            }
        }

        IsCleaning = true;
        SetStatus("Cleaner.Status.Cleaning");
        CleaningErrors.Clear();
        HasCleaningErrors = false;

        var progress = new Progress<string>(_ => SetProgress("Cleaner.Progress.Cleaning"));
        try
        {
            var (bytesFreed, filesDeleted, errors) =
                await _cleaner.CleanAsync(selected.Select(item => item.Item).ToList(), progress);
            var formattedSize = FormatBytes(bytesFreed);
            CleaningHistory.Insert(
                0,
                $"[{DateTime.Now:HH:mm:ss}] {filesDeleted:N0} files, {formattedSize}");
            if (CleaningHistory.Count > 100)
                CleaningHistory.RemoveAt(CleaningHistory.Count - 1);

            const int maxDisplayedErrors = 200;
            foreach (var error in errors.Take(maxDisplayedErrors))
                CleaningErrors.Add(error);
            if (errors.Count > maxDisplayedErrors)
                CleaningErrors.Add(_localization.Format("Cleaner.Progress.MoreErrors", errors.Count - maxDisplayedErrors));
            HasCleaningErrors = CleaningErrors.Count > 0;

            await ScanAsync();
            if (_statusKey != "Cleaner.Status.ScanError")
            {
                if (HasScanResults)
                    SetStatus(
                        errors.Count > 0
                            ? "Cleaner.Status.CleanedSkippedRemaining"
                            : "Cleaner.Status.CleanedRemaining",
                        errors.Count > 0
                            ? [filesDeleted, formattedSize, errors.Count, TotalSizeText]
                            : [filesDeleted, formattedSize, TotalSizeText]);
                else
                    SetStatus(
                        errors.Count > 0
                            ? "Cleaner.Status.CleanedSkippedNoRemaining"
                            : "Cleaner.Status.CleanedNoRemaining",
                        errors.Count > 0
                            ? [filesDeleted, formattedSize, errors.Count]
                            : [filesDeleted, formattedSize]);
            }
        }
        catch (Exception ex)
        {
            SetStatus("Cleaner.Status.CleanError", ex.Message);
            _log.Log(LogLevel.Error, "Cleaner", "Clean failed.", ex.Message);
        }
        finally
        {
            IsCleaning = false;
            SetProgress(string.Empty);
        }
    }

    private void SetScanProgress(string message)
    {
        var key = message switch
        {
            "Scanning user temporary files..." => "Cleaner.Progress.ScanUserTemp",
            "Scanning Windows temporary files..." => "Cleaner.Progress.ScanWindowsTemp",
            "Scanning thumbnail cache..." => "Cleaner.Progress.ScanThumbnails",
            "Checking Recycle Bin..." => "Cleaner.Progress.CheckRecycleBin",
            _ => "Cleaner.Progress.Cleaning"
        };
        SetProgress(key);
    }

    private void SetAllSelected(bool value)
    {
        foreach (var item in ScanResults)
            item.IsSelected = value;
        UpdateTotalSize();
    }

    private void UpdateTotalSize()
    {
        TotalSizeText = FormatBytes(ScanResults.Where(item => item.IsSelected).Sum(item => item.Item.SizeBytes));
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

    private void SetStatus(string key, params object?[] arguments)
    {
        _statusKey = key;
        _statusArguments = arguments;
        StatusText = _localization.Format(key, arguments);
    }

    private void SetProgress(string key, params object?[] arguments)
    {
        _progressKey = string.IsNullOrEmpty(key) ? null : key;
        _progressArguments = arguments;
        ProgressText = string.IsNullOrEmpty(key) ? string.Empty : _localization.Format(key, arguments);
    }

    private void Localization_LanguageChanged(object? sender, EventArgs e)
    {
        if (_statusKey is not null)
            StatusText = _localization.Format(_statusKey, _statusArguments);
        if (_progressKey is not null)
            ProgressText = _localization.Format(_progressKey, _progressArguments);
    }

    private void UpdateCommands() => CommandManager.InvalidateRequerySuggested();

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _localization.LanguageChanged -= Localization_LanguageChanged;
        foreach (var item in ScanResults)
            item.Dispose();
    }
}

public sealed class CleanerItemOption : ViewModelBase, IDisposable
{
    private readonly ILocalizationService _localization;
    private bool _disposed;

    public CleanerItemOption(CleanerItem item, ILocalizationService localization)
    {
        Item = item;
        _localization = localization;
        Item.PropertyChanged += Item_PropertyChanged;
        _localization.LanguageChanged += Localization_LanguageChanged;
    }

    public CleanerItem Item { get; }
    public string DisplayCategory => GetItemText("Category");
    public string LocalizedDescription => GetItemText("Description");
    public bool IsSelected
    {
        get => Item.IsSelected;
        set => Item.IsSelected = value;
    }
    public string SizeDisplay => Item.SizeDisplay;
    public string FileCountDisplay => _localization.Format(
        Item.FileCount == 1 ? "Cleaner.File.One" : "Cleaner.File.Other",
        Item.FileCount);

    private string GetItemText(string field)
    {
        var key = Item.ItemType switch
        {
            CleanerItemType.UserTemp => "UserTemp",
            CleanerItemType.WindowsTemp => "WindowsTemp",
            CleanerItemType.ThumbnailCache => "ThumbnailCache",
            CleanerItemType.RecycleBin => "RecycleBin",
            _ => null
        };
        return key is null
            ? field == "Category" ? Item.Category : Item.Description
            : _localization.GetString($"Cleaner.{field}.{key}");
    }

    private void Item_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(CleanerItem.IsSelected))
            OnPropertyChanged(nameof(IsSelected));
        else if (e.PropertyName is nameof(CleanerItem.SizeDisplay))
            OnPropertyChanged(nameof(SizeDisplay));
        else if (e.PropertyName is nameof(CleanerItem.FileCount) or nameof(CleanerItem.FileCountDisplay))
            OnPropertyChanged(nameof(FileCountDisplay));
    }

    private void Localization_LanguageChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(DisplayCategory));
        OnPropertyChanged(nameof(LocalizedDescription));
        OnPropertyChanged(nameof(FileCountDisplay));
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        Item.PropertyChanged -= Item_PropertyChanged;
        _localization.LanguageChanged -= Localization_LanguageChanged;
    }
}
