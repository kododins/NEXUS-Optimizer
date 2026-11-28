// NEXUS Optimizer - Main Window ViewModel
// MIT License

using NexusOptimizer.Core.Helpers;
using NexusOptimizer.Services;
using System.Reflection;
using System.Windows.Input;

namespace NexusOptimizer.UI.ViewModels;

public enum NavigationPage
{
    Dashboard,
    Cleaner,
    Optimizations,
    SystemTools,
    Logs
}

public sealed class MainViewModel : ViewModelBase
{
    private NavigationPage _currentPage = NavigationPage.Dashboard;
    private ViewModelBase? _currentPageViewModel;
    private string _statusMessage = "Ready";
    private bool _isElevated;

    public DashboardViewModel DashboardVM { get; }
    public CleanerViewModel CleanerVM { get; }
    public OptimizationsViewModel OptimizationsVM { get; }
    public SystemToolsViewModel SystemToolsVM { get; }
    public LogsViewModel LogsVM { get; }

    public MainViewModel(
        DashboardViewModel dashboardVM,
        CleanerViewModel cleanerVM,
        OptimizationsViewModel optimizationsVM,
        SystemToolsViewModel systemToolsVM,
        LogsViewModel logsVM)
    {
        DashboardVM = dashboardVM;
        CleanerVM = cleanerVM;
        OptimizationsVM = optimizationsVM;
        SystemToolsVM = systemToolsVM;
        LogsVM = logsVM;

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
                    _                            => DashboardVM
                };
                // Notify page-specific booleans
                OnPropertyChanged(nameof(IsDashboard));
                OnPropertyChanged(nameof(IsCleaner));
                OnPropertyChanged(nameof(IsOptimizations));
                OnPropertyChanged(nameof(IsSystemTools));
                OnPropertyChanged(nameof(IsLogs));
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
        set => SetField(ref _isElevated, value);
    }

    public string ElevationBadge => IsElevated ? "⚡ Administrator" : "🔒 Standard User";

    /// <summary>Version shown in the title bar, read from assembly metadata.</summary>
    public string AppVersion { get; } = GetAppVersion();

    private static string GetAppVersion()
    {
        var informational = typeof(MainViewModel).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion;

        // Strip source-link build metadata such as "1.0.0+abc123".
        var version = string.IsNullOrWhiteSpace(informational)
            ? "1.0.0"
            : informational.Split('+')[0];

        return $"v{version}";
    }

    // Navigation booleans for RadioButton IsChecked bindings
    public bool IsDashboard     => CurrentPage == NavigationPage.Dashboard;
    public bool IsCleaner       => CurrentPage == NavigationPage.Cleaner;
    public bool IsOptimizations => CurrentPage == NavigationPage.Optimizations;
    public bool IsSystemTools   => CurrentPage == NavigationPage.SystemTools;
    public bool IsLogs          => CurrentPage == NavigationPage.Logs;

    public ICommand NavigateCommand { get; }

    private void Navigate(NavigationPage page)
    {
        CurrentPage = page;
        // Start the dashboard monitor when user switches to it
        if (page == NavigationPage.Dashboard)
            DashboardVM.StartMonitoring();
    }
}
