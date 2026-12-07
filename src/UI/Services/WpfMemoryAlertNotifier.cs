using NexusOptimizer.SystemMonitor;
using NexusOptimizer.UI.Localization;
using System.Windows;

namespace NexusOptimizer.UI.Services;

public sealed class WpfMemoryAlertNotifier : IMemoryAlertNotifier
{
    private readonly ILocalizationService _localization;

    public WpfMemoryAlertNotifier(ILocalizationService localization)
    {
        _localization = localization;
    }

    public void Notify(MemoryThresholdAlert alert)
    {
        var title = _localization.GetString(alert.Severity == MemoryAlertSeverity.Critical
            ? "Memory.Alert.CriticalTitle"
            : "Memory.Alert.WarningTitle");
        var message = _localization.Format(
            "Memory.Alert.Notification",
            alert.UsagePercent,
            alert.ThresholdPercent,
            FormatBytes(alert.AvailableMemoryBytes));
        var icon = alert.Severity == MemoryAlertSeverity.Critical
            ? MessageBoxImage.Error
            : MessageBoxImage.Warning;

        ThemedMessageDialog.Show(message, title, MessageBoxButton.OK, icon);
    }

    private static string FormatBytes(ulong bytes)
    {
        const double gigabyte = 1024.0 * 1024 * 1024;
        return $"{bytes / gigabyte:F1} GB";
    }
}
