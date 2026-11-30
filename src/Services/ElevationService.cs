// NEXUS Optimizer - Elevation Service
// MIT License

using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;

namespace NexusOptimizer.Services;

public sealed record ElevationResult(bool Success, string Message);

/// <summary>
/// Runs optimizations that require Administrator rights.
/// The app re-launches itself with a UAC prompt; the elevated instance performs
/// the action headlessly and reports the outcome through a temporary file.
/// </summary>
public static class ElevationService
{
    private const int ErrorCancelled = 1223; // ERROR_CANCELLED (user declined UAC)

    public static bool IsElevated
    {
        get
        {
            try
            {
                using var identity = WindowsIdentity.GetCurrent();
                var principal = new WindowsPrincipal(identity);
                return principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }
    }

    /// <summary>Requests elevation and executes one optimization action.</summary>
    public static async Task<ElevationResult> RunElevatedActionAsync(string actionId)
    {
        var resultPath = Path.Combine(Path.GetTempPath(), $"nexus-elevated-{Guid.NewGuid():N}.txt");

        try
        {
            var exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe))
                return new ElevationResult(false, "Could not locate the NEXUS executable.");

            var psi = new ProcessStartInfo(exe)
            {
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden
            };
            psi.Arguments = $"--elevated-action \"{actionId}\" --result \"{resultPath}\"";

            using var process = Process.Start(psi);
            if (process is null)
                return new ElevationResult(false, "Could not start the elevated process.");

            await process.WaitForExitAsync();

            if (!File.Exists(resultPath))
                return new ElevationResult(false, "The elevated process did not report a result.");

            var payload = await File.ReadAllTextAsync(resultPath);
            return ParseResultPayload(payload);
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == ErrorCancelled)
        {
            return new ElevationResult(false, "Elevation was cancelled.");
        }
        catch (Exception ex)
        {
            return new ElevationResult(false, ex.Message);
        }
        finally
        {
            try { File.Delete(resultPath); } catch { /* best effort */ }
        }
    }

    /// <summary>Parses the payload written by the elevated helper process.</summary>
    private static ElevationResult ParseResultPayload(string? payload)
    {
        payload = (payload ?? string.Empty).Trim();

        if (payload.StartsWith("SUCCESS", StringComparison.Ordinal))
            return new ElevationResult(true, "Completed successfully (elevated).");

        var message = payload.StartsWith("FAILED|", StringComparison.Ordinal)
            ? payload.Substring("FAILED|".Length)
            : "The elevated action failed.";
        return new ElevationResult(false, string.IsNullOrWhiteSpace(message)
            ? "The elevated action failed."
            : message);
    }
}
