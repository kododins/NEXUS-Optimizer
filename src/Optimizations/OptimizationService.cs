// NEXUS Optimizer - Optimization Service
// MIT License
// Every optimization clearly explains what it does, what it changes,
// possible side effects, and how to reverse it.

using NexusOptimizer.Core.Models;
using NexusOptimizer.Services;
using System.Diagnostics;
using System.IO;

namespace NexusOptimizer.Optimizations;

/// <summary>
/// Implements safe, documented Windows optimizations.
/// NO disabling of Defender, Firewall, Windows Update, or critical services.
/// </summary>
public sealed class OptimizationService
{
    private readonly LoggingService _log;

    public OptimizationService(LoggingService? log = null)
    {
        _log = log ?? LoggingService.Instance;
    }

    /// <summary>Returns all available optimization actions with full documentation.</summary>
    public List<OptimizationAction> GetAvailableOptimizations() =>
    [
        new OptimizationAction
        {
            Id = "flush-dns",
            Name = "Flush DNS Cache",
            Description = "Clears the Windows DNS resolver cache.",
            WhatItDoes = "Runs 'ipconfig /flushdns' to remove cached DNS entries.",
            WhatItChanges = "Removes all entries from the local DNS resolver cache.",
            SideEffects = "Your browser and apps will re-query DNS on the next network request, " +
                          "which may cause a brief delay on first connection after flushing.",
            HowToReverse = "No action needed — the cache automatically repopulates as you browse.",
            Category = OptimizationCategory.Network,
            RequiresElevation = true, // ipconfig /flushdns requires an elevated token on modern Windows
            IsDestructive = false
        },
        new OptimizationAction
        {
            Id = "power-high",
            Name = "Set High Performance Power Plan",
            Description = "Switches Windows to the High Performance power plan.",
            WhatItDoes = "Runs 'powercfg /setactive SCHEME_MIN' to activate the built-in high-performance plan.",
            WhatItChanges = "CPU and devices will run at higher performance states, reducing throttling.",
            SideEffects = "Increases power consumption and may reduce battery life on laptops.",
            HowToReverse = "Open Settings → System → Power & Sleep → Additional power settings, then select Balanced.",
            Category = OptimizationCategory.PowerPlan,
            RequiresElevation = true,
            IsDestructive = false
        },
        new OptimizationAction
        {
            Id = "power-balanced",
            Name = "Set Balanced Power Plan",
            Description = "Switches Windows to the Balanced (default) power plan.",
            WhatItDoes = "Runs 'powercfg /setactive SCHEME_BALANCED' to restore the balanced plan.",
            WhatItChanges = "CPU scales between performance and power saving automatically.",
            SideEffects = "None — this is the Windows default.",
            HowToReverse = "Open Settings → System → Power & Sleep → Additional power settings.",
            Category = OptimizationCategory.PowerPlan,
            RequiresElevation = true,
            IsDestructive = false
        },
        new OptimizationAction
        {
            Id = "disk-cleanup",
            Name = "Run Disk Cleanup",
            Description = "Opens the built-in Windows Disk Cleanup tool.",
            WhatItDoes = "Launches 'cleanmgr.exe' — the official Microsoft disk cleanup utility.",
            WhatItChanges = "You choose which categories to delete inside the tool.",
            SideEffects = "None — you retain full control inside the Disk Cleanup window.",
            HowToReverse = "Files deleted by Disk Cleanup cannot be recovered unless backed up.",
            Category = OptimizationCategory.Storage,
            RequiresElevation = false,
            IsDestructive = false
        },
        new OptimizationAction
        {
            Id = "storage-sense",
            Name = "Open Storage Sense Settings",
            Description = "Opens Windows Storage Sense settings to review and run cleanup.",
            WhatItDoes = "Opens the Storage Sense settings page (ms-settings:storagesense).",
            WhatItChanges = "Nothing automatically — Windows removes files only after you confirm cleanup in Settings.",
            SideEffects = "Files deleted by Storage Sense cannot be recovered.",
            HowToReverse = "Items permanently deleted by Storage Sense cannot be recovered.",
            Category = OptimizationCategory.Storage,
            RequiresElevation = false,
            IsDestructive = false
        },
        new OptimizationAction
        {
            Id = "maintenance",
            Name = "Run Windows Maintenance",
            Description = "Triggers automatic Windows maintenance tasks.",
            WhatItDoes = "Runs 'MSchedExe.exe Start' to invoke the Windows maintenance scheduler.",
            WhatItChanges = "Schedules background maintenance like disk defrag and security scans.",
            SideEffects = "Maintenance tasks run in the background and may use CPU/disk briefly.",
            HowToReverse = "Maintenance stops automatically when complete — no action needed.",
            Category = OptimizationCategory.Maintenance,
            RequiresElevation = true,
            IsDestructive = false
        }
    ];

    /// <summary>Executes a single optimization action.</summary>
    public async Task<bool> ExecuteAsync(OptimizationAction action, IProgress<string>? progress = null)
    {
        _log.Log(LogLevel.Info, "Optimization", $"Starting: {action.Name}");
        action.Status = OptimizationStatus.Running;

        try
        {
            bool result = action.Name switch
            {
                "Flush DNS Cache" => await FlushDnsCacheAsync(progress),
                "Set High Performance Power Plan" => await SetPowerPlanAsync("SCHEME_MIN", progress),
                "Set Balanced Power Plan" => await SetPowerPlanAsync("SCHEME_BALANCED", progress),
                "Run Disk Cleanup" => await LaunchDiskCleanupAsync(progress),
                "Open Storage Sense Settings" => await RunStorageSenseAsync(progress),
                "Run Windows Maintenance" => await RunMaintenanceAsync(progress),
                _ => false
            };

            action.Status = result ? OptimizationStatus.Success : OptimizationStatus.Failed;
            action.StatusMessage = result ? "Completed successfully." : "Operation failed.";
            _log.Log(result ? LogLevel.Success : LogLevel.Error,
                "Optimization", $"{action.Name}: {action.StatusMessage}");
            return result;
        }
        catch (Exception ex)
        {
            action.Status = OptimizationStatus.Failed;
            action.StatusMessage = ex.Message;
            _log.Log(LogLevel.Error, "Optimization", $"{action.Name} failed.", ex.Message);
            return false;
        }
    }

    private static async Task<bool> FlushDnsCacheAsync(IProgress<string>? p)
    {
        p?.Report("Flushing DNS cache...");
        return await RunCommandAsync("ipconfig", "/flushdns");
    }

    private static async Task<bool> SetPowerPlanAsync(string scheme, IProgress<string>? p)
    {
        p?.Report($"Applying power plan ({scheme})...");
        return await RunCommandAsync("powercfg", $"/setactive {scheme}");
    }

    private static Task<bool> LaunchDiskCleanupAsync(IProgress<string>? p)
    {
        p?.Report("Launching Disk Cleanup...");
        try
        {
            Process.Start(new ProcessStartInfo("cleanmgr.exe") { UseShellExecute = true });
            return Task.FromResult(true);
        }
        catch { return Task.FromResult(false); }
    }

    private static Task<bool> RunStorageSenseAsync(IProgress<string>? p)
    {
        p?.Report("Opening Storage Sense settings...");
        try
        {
            Process.Start(new ProcessStartInfo("ms-settings:storagesense") { UseShellExecute = true });
            return Task.FromResult(true);
        }
        catch { return Task.FromResult(false); }
    }

    private static async Task<bool> RunMaintenanceAsync(IProgress<string>? p)
    {
        p?.Report("Triggering Windows Maintenance...");
        var sysDir = Environment.GetFolderPath(Environment.SpecialFolder.System);
        return await RunCommandAsync(
            Path.Combine(sysDir, "MSchedExe.exe"), "Start");
    }

    private static async Task<bool> RunCommandAsync(string exe, string args)
    {
        try
        {
            var psi = new ProcessStartInfo(exe, args)
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using var proc = Process.Start(psi);
            if (proc is null) return false;

            // Drain both streams concurrently. Reading only after WaitForExit can deadlock
            // once the child fills the pipe buffer (~4 KB).
            var stdout = proc.StandardOutput.ReadToEndAsync();
            var stderr = proc.StandardError.ReadToEndAsync();

            await proc.WaitForExitAsync();
            await Task.WhenAll(stdout, stderr);

            return proc.ExitCode == 0;
        }
        catch { return false; }
    }
}
