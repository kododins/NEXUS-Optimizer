// NEXUS Optimizer - Dashboard ViewModel
// MIT License

using NexusOptimizer.Core.Models;
using NexusOptimizer.Services;
using NexusOptimizer.SystemMonitor;
using System.Windows.Threading;

namespace NexusOptimizer.UI.ViewModels;

public sealed class DashboardViewModel : ViewModelBase, IDisposable
{
    private readonly SystemMonitorService _monitor;
    private readonly LoggingService _log;
    private readonly DispatcherTimer _refreshTimer;
    private bool _disposed;
    private bool _isRefreshing;

    private double _cpuUsage;
    private double _ramUsage;
    private double _diskUsage;
    private string _cpuModel = "Loading...";
    private string _gpuModel = "Loading...";
    private string _windowsVersion = "Loading...";
    private string _uptime = "--";
    private string _architecture = "--";
    private string _ramDisplay = "--";
    private string _diskDisplay = "--";
    private string _statusText = "Starting...";
    private bool _isLoading = true;

    public DashboardViewModel(SystemMonitorService monitor, LoggingService log)
    {
        _monitor = monitor;
        _log = log;

        _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _refreshTimer.Tick += RefreshTimer_Tick;
        StartMonitoring();
    }

    private void RefreshTimer_Tick(object? sender, EventArgs e)
    {
        // Prevent overlapping refreshes — the timer fires on the UI thread.
        if (_isRefreshing) return;
        _isRefreshing = true;
        _ = RefreshAsync(notifyError: true);
    }

    private async Task RefreshAsync(bool notifyError = false)
    {
        if (_disposed) return;

        try
        {
            var info = await _monitor.GetSystemInfoAsync();
            if (_disposed) return;

            UpdateFromInfo(info);
            IsLoading = false;
            StatusText = $"Last updated: {DateTime.Now:HH:mm:ss}";
        }
        catch (Exception ex)
        {
            if (_disposed) return;

            StatusText = $"Error: {ex.Message}";
            if (notifyError)
                _log.LogException("Dashboard", "System monitor refresh failed.", ex);
        }
        finally
        {
            _isRefreshing = false;
        }
    }

    private void UpdateFromInfo(SystemInfo info)
    {
        CpuUsage    = info.CpuUsagePercent;
        RamUsage    = info.RamUsagePercent;
        DiskUsage   = info.DiskUsagePercent;
        CpuModel    = info.CpuModel;
        GpuModel    = info.GpuModel;
        WindowsVersion = info.WindowsVersion;
        Uptime      = info.UptimeDisplay;
        Architecture = info.Architecture;
        RamDisplay  = info.RamUsageDisplay;
        DiskDisplay = info.DiskUsageDisplay;
        // Notify computed strings
        OnPropertyChanged(nameof(CpuUsageText));
        OnPropertyChanged(nameof(RamUsageText));
        OnPropertyChanged(nameof(DiskUsageText));
    }

    public void StartMonitoring()
    {
        if (_disposed || _refreshTimer.IsEnabled) return;

        _refreshTimer.Start();
        // Immediate first refresh; errors are swallowed so startup never blocks.
        _ = RefreshAsync(notifyError: false);
    }

    public double CpuUsage    { get => _cpuUsage;    set => SetField(ref _cpuUsage, value); }
    public double RamUsage    { get => _ramUsage;    set => SetField(ref _ramUsage, value); }
    public double DiskUsage   { get => _diskUsage;   set => SetField(ref _diskUsage, value); }
    public string CpuModel    { get => _cpuModel;    set => SetField(ref _cpuModel, value); }
    public string GpuModel    { get => _gpuModel;    set => SetField(ref _gpuModel, value); }
    public string WindowsVersion { get => _windowsVersion; set => SetField(ref _windowsVersion, value); }
    public string Uptime      { get => _uptime;      set => SetField(ref _uptime, value); }
    public string Architecture { get => _architecture; set => SetField(ref _architecture, value); }
    public string RamDisplay  { get => _ramDisplay;  set => SetField(ref _ramDisplay, value); }
    public string DiskDisplay { get => _diskDisplay; set => SetField(ref _diskDisplay, value); }
    public string StatusText  { get => _statusText;  set => SetField(ref _statusText, value); }
    public bool IsLoading     { get => _isLoading;   set => SetField(ref _isLoading, value); }

    public string CpuUsageText   => $"{CpuUsage:F1}%";
    public string RamUsageText   => $"{RamUsage:F1}%";
    public string DiskUsageText  => $"{DiskUsage:F1}%";

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _refreshTimer.Stop();
        _monitor.Dispose();
    }
}