// NEXUS Optimizer - Logs ViewModel
// MIT License

using NexusOptimizer.Core.Models;
using NexusOptimizer.Services;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows.Input;
using NexusOptimizer.Core.Helpers;

namespace NexusOptimizer.UI.ViewModels;

public sealed class LogsViewModel : ViewModelBase
{
    private readonly LoggingService _log;
    private string _filterText = string.Empty;

    public ObservableCollection<LogEntry> Entries => _log.Entries;

    public ICommand OpenLogFolderCommand { get; }
    public ICommand ClearFilterCommand   { get; }

    public string FilterText
    {
        get => _filterText;
        set
        {
            SetField(ref _filterText, value);
            OnPropertyChanged(nameof(FilteredEntries));
        }
    }

    public IEnumerable<LogEntry> FilteredEntries =>
        string.IsNullOrWhiteSpace(FilterText)
            ? Entries
            : Entries.Where(e =>
                e.Message.Contains(FilterText, StringComparison.OrdinalIgnoreCase) ||
                e.Category.Contains(FilterText, StringComparison.OrdinalIgnoreCase));

    public LogsViewModel(LoggingService log)
    {
        _log = log;

        OpenLogFolderCommand = new RelayCommand(_ =>
        {
            var folder = _log.GetLogDirectory();
            Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
        });
        ClearFilterCommand = new RelayCommand(_ => FilterText = string.Empty);
    }
}
