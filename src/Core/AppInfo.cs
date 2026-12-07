// NEXUS Optimizer - Product branding helpers
// MIT License

using System.Reflection;

namespace NexusOptimizer.Core;

/// <summary>
/// Keeps the visible product name and version in sync with assembly metadata.
/// </summary>
public static class AppInfo
{
    public const string ProductName = "NEXUS Optimizer";

    /// <summary>"1.2.0-beta" for metadata that carries a prerelease suffix.</summary>
    public static string Version { get; } = ReadVersion();

    /// <summary>
    /// "1.2.0-beta" displays as "V1.2 Beta"; stable versions display as "v" plus
    /// their full numeric version.
    /// </summary>
    public static string DisplayVersion { get; } = FormatDisplayVersion(Version);

    /// <summary>"V1.2 BETA" for compact sidebar and status badges.</summary>
    public static string VersionBadge { get; } = FormatBadge(Version);

    private static string ReadVersion()
    {
        var informational = typeof(AppInfo).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion;

        return string.IsNullOrWhiteSpace(informational)
            ? "1.2.0-beta"
            : informational.Split('+')[0];
    }

    private static string FormatDisplayVersion(string version)
    {
        var numeric = version.Split('-')[0];
        var isBeta = version.Contains("-beta", StringComparison.OrdinalIgnoreCase);
        if (!isBeta)
            return $"v{numeric}";

        var shortVersion = string.Join(".", numeric.Split('.').Take(2));
        return $"V{shortVersion} Beta";
    }

    private static string FormatBadge(string version)
    {
        var numeric = version.Split('-')[0];
        var isBeta = version.Contains("-beta", StringComparison.OrdinalIgnoreCase);
        var shortVersion = string.Join(".", numeric.Split('.').Take(2));
        return isBeta ? $"V{shortVersion} BETA" : $"V{shortVersion}";
    }
}
