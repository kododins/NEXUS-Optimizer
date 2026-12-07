// NEXUS Optimizer - Main Window ViewModel
// MIT License

using NexusOptimizer.Core;
using NexusOptimizer.Core.Helpers;
using NexusOptimizer.Services;
using NexusOptimizer.UI.Localization;
using System.Windows.Input;

namespace NexusOptimizer.UI.ViewModels;

public enum NavigationPage
{
    Dashboard,
    Cleaner,
    Optimizations,
    SystemTools,
    Logs,
    MemoryManager,
    Settings
}

public sealed class MainViewModel : ViewModelBase, IDisposable
{
    private NavigationPage _currentPage = NavigationPage.Dashboard;
    private ViewModelBase? _currentPageViewModel;
    private string _statusMessage = string.Empty;
    private bool _isElevated;
    private readonly ILocalizationService _localization;
    private bool _disposed;

    public DashboardViewModel DashboardVM { get; }
    public CleanerViewModel CleanerVM { get; }
    public OptimizationsViewModel OptimizationsVM { get; }
    public SystemToolsViewModel SystemToolsVM { get; }
    public LogsViewModel LogsVM { get; }
    public MemoryManagerViewModel MemoryManagerVM { get; }
    public SettingsViewModel SettingsVM { get; }

    public MainViewModel(
        DashboardViewModel dashboardVM,
        CleanerViewModel cleanerVM,
        OptimizationsViewModel optimizationsVM,
        SystemToolsViewModel systemToolsVM,
        LogsViewModel logsVM,
        MemoryManagerViewModel memoryManagerVM,
        SettingsViewModel settingsVM,
        ILocalizationService localization)
    {
        DashboardVM = dashboardVM;
        CleanerVM = cleanerVM;
        OptimizationsVM = optimizationsVM;
        SystemToolsVM = systemToolsVM;
        LogsVM = logsVM;
        MemoryManagerVM = memoryManagerVM;
        SettingsVM = settingsVM;
        _localization = localization;
        _statusMessage = _localization.GetString(LocalizationKeys.Ready);
        _localization.LanguageChanged += Localization_LanguageChanged;

        _currentPageViewModel = DashboardVM;
        _isElevated = ElevationService.IsElevated;

        NavigateCommand = new RelayCommand<NavigationPage>(Navigate);
    }

    public NavigationPage CurrentPage
    {
        get => _currentPage;
        private set
        {
            if (SetField(ref _currentPage, value))
            {
                CurrentPageViewModel = value switch
                {
                    NavigationPage.Dashboard     => DashboardVM,
                    NavigationPage.Cleaner       => CleanerVM,
                    NavigationPage.Optimizations => OptimizationsVM,
                    NavigationPage.SystemTools   => SystemToolsVM,
                    NavigationPage.Logs          => LogsVM,
                    NavigationPage.MemoryManager => MemoryManagerVM,
                    NavigationPage.Settings      => SettingsVM,
                    _                            => DashboardVM
                };
                // Notify page-specific booleans
                OnPropertyChanged(nameof(IsDashboard));
                OnPropertyChanged(nameof(IsCleaner));
                OnPropertyChanged(nameof(IsOptimizations));
                OnPropertyChanged(nameof(IsSystemTools));
                OnPropertyChanged(nameof(IsLogs));
                OnPropertyChanged(nameof(IsMemoryManager));
                OnPropertyChanged(nameof(IsSettings));
            }
        }
    }

    public ViewModelBase? CurrentPageViewModel
    {
        get => _currentPageViewModel;
        private set => SetField(ref _currentPageViewModel, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetField(ref _statusMessage, value);
    }

    public bool IsElevated
    {
        get => _isElevated;
        set
        {
            if (SetField(ref _isElevated, value))
                OnPropertyChanged(nameof(ElevationBadge));
        }
    }

    public string ElevationBadge => _localization.GetString(
        IsElevated ? "App.Elevation.Administrator" : "App.Elevation.StandardUser");

    /// <summary>Version shown in the title bar, read from assembly metadata.</summary>
    public string AppVersion => AppInfo.DisplayVersion;

    /// <summary>Compact badge text, for example "V1.2 BETA".</summary>
    public string VersionBadge => AppInfo.VersionBadge;

    // Navigation booleans for RadioButton IsChecked bindings
    public bool IsDashboard     => CurrentPage == NavigationPage.Dashboard;
    public bool IsCleaner       => CurrentPage == NavigationPage.Cleaner;
    public bool IsOptimizations => CurrentPage == NavigationPage.Optimizations;
    public bool IsSystemTools   => CurrentPage == NavigationPage.SystemTools;
    public bool IsLogs          => CurrentPage == NavigationPage.Logs;
    public bool IsMemoryManager => CurrentPage == NavigationPage.MemoryManager;
    public bool IsSettings      => CurrentPage == NavigationPage.Settings;

    public ICommand NavigateCommand { get; }

    private void Navigate(NavigationPage page)
    {
        CurrentPage = page;
        if (page == NavigationPage.MemoryManager)
            MemoryManagerVM.StartMonitoring();
        else
            MemoryManagerVM.StopMonitoring();

        if (page == NavigationPage.Dashboard)
            DashboardVM.StartMonitoring();
        else
            DashboardVM.StopMonitoring();
    }

    private void Localization_LanguageChanged(object? sender, EventArgs e)
    {
        StatusMessage = _localization.GetString(LocalizationKeys.Ready);
        OnPropertyChanged(nameof(ElevationBadge));
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _localization.LanguageChanged -= Localization_LanguageChanged;
    }
}
