// NEXUS Optimizer - System Tools Service
// MIT License

using NexusOptimizer.Services;
using System.Diagnostics;

namespace NexusOptimizer.Services;

/// <summary>Launches built-in Windows tools and shows their status.</summary>
public sealed class SystemToolsService
{
    private readonly LoggingService _log;

    public SystemToolsService(LoggingService? log = null)
    {
        _log = log ?? LoggingService.Instance;
    }

    public record ToolResult(bool Success, string Message);

    public async Task<ToolResult> LaunchToolAsync(string toolName)
    {
        _log.Log(Core.Models.LogLevel.Info, "SystemTools", $"Launching: {toolName}");
        try
        {
            var result = toolName switch
            {
                "Task Manager" => Launch("taskmgr.exe"),
                "Device Manager" => Launch("devmgmt.msc", isShell: true),
                "Disk Cleanup" => Launch("cleanmgr.exe"),
                "Windows Update" => LaunchUri("ms-settings:windowsupdate"),
                "Network Settings" => LaunchUri("ms-settings:network"),
                "Event Viewer" => Launch("eventvwr.msc", isShell: true),
                "Services" => Launch("services.msc", isShell: true),
                "Registry Editor" => Launch("regedit.exe"),
                _ => false
            };

            if (result)
                _log.Log(Core.Models.LogLevel.Success, "SystemTools", $"{toolName} launched.");
            else
                _log.Log(Core.Models.LogLevel.Error, "SystemTools", $"Failed to launch {toolName}.");

            return new ToolResult(result, result ? $"{toolName} opened." : $"Could not open {toolName}.");
        }
        catch (Exception ex)
        {
            _log.Log(Core.Models.LogLevel.Error, "SystemTools", $"{toolName} error.", ex.Message);
            return new ToolResult(false, ex.Message);
        }
    }

    /// <summary>Runs SFC /scannow in an elevated command prompt.</summary>
    public async Task<ToolResult> RunSfcAsync(IProgress<string>? progress = null)
    {
        progress?.Report("Requesting elevation for SFC...");
        _log.Log(Core.Models.LogLevel.Info, "SystemTools", "Running SFC /scannow (requires elevation).");
        try
        {
            var psi = new ProcessStartInfo("cmd.exe", "/k sfc /scannow")
            {
                UseShellExecute = true,
                Verb = "runas"  // UAC elevation
            };
            Process.Start(psi);
            return new ToolResult(true, "SFC scan started in elevated window.");
        }
        catch (Exception ex)
        {
            return new ToolResult(false, $"SFC failed: {ex.Message}");
        }
    }

    /// <summary>Runs DISM health check in an elevated command prompt.</summary>
    public async Task<ToolResult> RunDismAsync(IProgress<string>? progress = null)
    {
        progress?.Report("Requesting elevation for DISM...");
        _log.Log(Core.Models.LogLevel.Info, "SystemTools", "Running DISM /Online /Cleanup-Image /CheckHealth.");
        try
        {
            var psi = new ProcessStartInfo("cmd.exe",
                "/k dism /Online /Cleanup-Image /CheckHealth && pause")
            {
                UseShellExecute = true,
                Verb = "runas"
            };
            Process.Start(psi);
            return new ToolResult(true, "DISM check started in elevated window.");
        }
        catch (Exception ex)
        {
            return new ToolResult(false, $"DISM failed: {ex.Message}");
        }
    }

    private static bool Launch(string exe, bool isShell = false)
    {
        try
        {
            var psi = new ProcessStartInfo(exe) { UseShellExecute = true };
            if (isShell) psi.FileName = exe;
            Process.Start(psi);
            return true;
        }
        catch { return false; }
    }

    private static bool LaunchUri(string uri)
    {
        try
        {
            Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
            return true;
        }
        catch { return false; }
    }
}
