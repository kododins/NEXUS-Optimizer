using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Media;
using NexusOptimizer.Core.Models;
using NexusOptimizer.Services;
using NexusOptimizer.SystemMonitor;
using NexusOptimizer.UI.Themes;

namespace NexusOptimizer.Tests;

public sealed class ThemeManagerTests
{
    [Fact]
    public void Initialize_AppliesPersistedThemeMode()
    {
        var settings = new FakeSettingsStore(new MemoryMonitoringSettings
        {
            SelectedThemeMode = ThemeMode.Dark
        });
        var system = new FakeSystemThemePreferenceProvider();
        var host = new FakeThemeResourceHost();
        using var manager = CreateManager(settings, system, host);

        manager.Initialize();

        Assert.Equal(ThemeMode.Dark, manager.SelectedMode);
        Assert.Equal(ThemeMode.Dark, manager.EffectiveMode);
        Assert.Equal([ThemeMode.Dark], host.AppliedThemes);
    }

    [Fact]
    public void SetMode_PersistsSelectionAndPreservesMemoryMonitoringSettings()
    {
        var initial = new MemoryMonitoringSettings
        {
            IsEnabled = true,
            IntervalSeconds = 15,
            WarningThresholdPercent = 75,
            CriticalThresholdPercent = 92
        };
        var settings = new FakeSettingsStore(initial);
        var host = new FakeThemeResourceHost();
        using var manager = CreateManager(settings, new FakeSystemThemePreferenceProvider(), host);
        manager.Initialize();

        manager.SetMode(ThemeMode.Dark);

        Assert.Equal(ThemeMode.Dark, settings.Settings.SelectedThemeMode);
        Assert.Equal(initial.IsEnabled, settings.Settings.IsEnabled);
        Assert.Equal(initial.IntervalSeconds, settings.Settings.IntervalSeconds);
        Assert.Equal(initial.WarningThresholdPercent, settings.Settings.WarningThresholdPercent);
        Assert.Equal(initial.CriticalThresholdPercent, settings.Settings.CriticalThresholdPercent);
        Assert.Equal(ThemeMode.Dark, host.AppliedThemes[^1]);
    }

    [Fact]
    public void SystemMode_FollowsWindowsPreferenceUntilAnExplicitModeIsSelected()
    {
        var system = new FakeSystemThemePreferenceProvider();
        var host = new FakeThemeResourceHost();
        using var manager = CreateManager(
            new FakeSettingsStore(MemoryMonitoringSettings.Default),
            system,
            host);
        manager.Initialize();
        Assert.Equal(ThemeMode.Light, manager.EffectiveMode);

        system.IsDarkMode = true;
        system.RaisePreferenceChanged();
        Assert.Equal(ThemeMode.Dark, manager.EffectiveMode);

        manager.SetMode(ThemeMode.Light);
        system.IsDarkMode = true;
        system.RaisePreferenceChanged();
        Assert.Equal(ThemeMode.Light, manager.EffectiveMode);

        manager.SetMode(ThemeMode.System);
        Assert.Equal(ThemeMode.Dark, manager.EffectiveMode);
    }

    [Fact]
    public void WpfResourceHost_ReplacesThemeDictionariesWithoutAccumulatingThem()
    {
        RunOnSta(() =>
        {
            var resources = new ResourceDictionary();
            resources.MergedDictionaries.Add(ThemeDictionary("Light.xaml"));
            resources.MergedDictionaries.Add(ThemeDictionary("Dark.xaml"));
            resources.MergedDictionaries.Add(new ResourceDictionary());
            var host = new WpfThemeResourceHost(resources);

            host.Apply(ThemeMode.Dark);
            Assert.Single(resources.MergedDictionaries, IsThemeDictionary);
            var dark = resources.MergedDictionaries.Single(IsThemeDictionary);
            Assert.EndsWith("Dark.xaml", ThemeSource(dark));
            Assert.Equal(
                Color.FromArgb(0xFF, 0x1E, 0x23, 0x1F),
                Assert.IsType<SolidColorBrush>(dark["BackgroundDark"]).Color);

            host.Apply(ThemeMode.Light);
            Assert.Single(resources.MergedDictionaries, IsThemeDictionary);
            var light = resources.MergedDictionaries.Single(IsThemeDictionary);
            Assert.EndsWith("Light.xaml", ThemeSource(light));
            Assert.Equal(
                Color.FromArgb(0xFF, 0xF7, 0xF2, 0xE9),
                Assert.IsType<SolidColorBrush>(light["BackgroundDark"]).Color);
        });
    }

    [Fact]
    public void LightPalette_PreservesPremiumWarmCreamSurfaceColors()
    {
        RunOnSta(() =>
        {
            var light = ThemeDictionary("Light.xaml");

            Assert.Equal(
                Color.FromArgb(0xFF, 0xF7, 0xF2, 0xE9),
                Assert.IsType<SolidColorBrush>(light["BackgroundDark"]).Color);
            Assert.Equal(
                Color.FromArgb(0xFF, 0x3E, 0x38, 0x2F),
                Assert.IsType<SolidColorBrush>(light["TextPrimary"]).Color);
            Assert.Equal(
                Color.FromArgb(0xFF, 0xFF, 0xFA, 0xF1),
                Assert.IsType<SolidColorBrush>(light["InputFocusBackground"]).Color);
        });
    }

    [Fact]
    public void LightTextColors_MeetWcagAaAcrossThemeSurfaces()
    {
        RunOnSta(() =>
        {
            var light = ThemeDictionary("Light.xaml");
            string[] foregroundKeys =
            [
                "TextPrimary",
                "TextSecondary",
                "TextMuted",
                "AccentPurpleDim",
                "SageText",
                "SuccessBrush",
                "WarningBrush",
                "ErrorBrush",
                "InfoBrush"
            ];
            string[] surfaceKeys =
            [
                "BackgroundDeep",
                "BackgroundDark",
                "BackgroundCard",
                "BackgroundSidebar",
                "BackgroundElevated",
                "SurfaceMuted",
                "SurfaceSage",
                "SurfaceSageStrong",
                "SurfaceSand",
                "SurfaceRose",
                "SurfaceTaupe",
                "InputFocusBackground"
            ];

            foreach (var foregroundKey in foregroundKeys)
            foreach (var surfaceKey in surfaceKeys)
            {
                var foreground = ColorFor(light, foregroundKey);
                var surface = ColorFor(light, surfaceKey);
                var ratio = ContrastRatio(foreground, surface);

                Assert.True(
                    ratio >= 4.5,
                    $"{foregroundKey} on {surfaceKey} has {ratio:F2}:1 contrast.");
            }
        });
    }

    [Fact]
    public void DarkPalette_ProvidesLayeredSurfacesAndReadableText()
    {
        RunOnSta(() =>
        {
            var dark = ThemeDictionary("Dark.xaml");

            Assert.Equal(
                Color.FromArgb(0xFF, 0x17, 0x1A, 0x18),
                Assert.IsType<SolidColorBrush>(dark["BackgroundDeep"]).Color);
            Assert.Equal(
                Color.FromArgb(0xFF, 0x20, 0x26, 0x22),
                Assert.IsType<SolidColorBrush>(dark["BackgroundSidebar"]).Color);
            Assert.Equal(
                Color.FromArgb(0xFF, 0x27, 0x2D, 0x28),
                Assert.IsType<SolidColorBrush>(dark["BackgroundCard"]).Color);
            Assert.Equal(
                Color.FromArgb(0xFF, 0xF3, 0xEF, 0xE6),
                Assert.IsType<SolidColorBrush>(dark["TextPrimary"]).Color);
            Assert.Equal(
                Color.FromArgb(0xFF, 0x36, 0x3D, 0x37),
                Assert.IsType<SolidColorBrush>(dark["InputFocusBackground"]).Color);
            Assert.Equal(
                Assert.IsType<SolidColorBrush>(dark["Sage"]).Color,
                Assert.IsType<SolidColorBrush>(dark["SageText"]).Color);
        });
    }

    private static Color ColorFor(ResourceDictionary dictionary, string key) =>
        Assert.IsType<SolidColorBrush>(dictionary[key]).Color;

    private static double ContrastRatio(Color first, Color second)
    {
        var firstLuminance = RelativeLuminance(first);
        var secondLuminance = RelativeLuminance(second);
        var lighter = Math.Max(firstLuminance, secondLuminance);
        var darker = Math.Min(firstLuminance, secondLuminance);
        return (lighter + 0.05) / (darker + 0.05);
    }

    private static double RelativeLuminance(Color color)
    {
        static double Linearize(byte channel)
        {
            var srgb = channel / 255d;
            return srgb <= 0.04045
                ? srgb / 12.92
                : Math.Pow((srgb + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Linearize(color.R)
            + 0.7152 * Linearize(color.G)
            + 0.0722 * Linearize(color.B);
    }

    private static ThemeManager CreateManager(
        FakeSettingsStore settings,
        FakeSystemThemePreferenceProvider system,
        FakeThemeResourceHost host) =>
        new(settings, system, host, new FakeLogger());

    private static ResourceDictionary ThemeDictionary(string name) =>
        new()
        {
            Source = new Uri($"/NexusOptimizer;component/UI/Themes/{name}", UriKind.Relative)
        };

    private static bool IsThemeDictionary(ResourceDictionary dictionary) =>
        ThemeSource(dictionary).Contains("/UI/Themes/", StringComparison.OrdinalIgnoreCase);

    private static string ThemeSource(ResourceDictionary dictionary) =>
        dictionary.Source?.OriginalString ?? string.Empty;

    private static void RunOnSta(Action action)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                error = ex;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (error is not null)
            ExceptionDispatchInfo.Capture(error).Throw();
    }

    private sealed class FakeSettingsStore(MemoryMonitoringSettings settings)
        : IMemoryMonitoringSettingsStore
    {
        public MemoryMonitoringSettings Settings { get; private set; } = settings;

        public MemoryMonitoringSettings Load() => Settings;

        public void Save(MemoryMonitoringSettings savedSettings) => Settings = savedSettings;
    }

    private sealed class FakeSystemThemePreferenceProvider : ISystemThemePreferenceProvider
    {
        public bool IsDarkMode { get; set; }

        public event EventHandler? PreferenceChanged;

        public void RaisePreferenceChanged() => PreferenceChanged?.Invoke(this, EventArgs.Empty);

        public void Dispose() { }
    }

    private sealed class FakeThemeResourceHost : IThemeResourceHost
    {
        public List<ThemeMode> AppliedThemes { get; } = [];

        public void Apply(ThemeMode theme) => AppliedThemes.Add(theme);
    }

    private sealed class FakeLogger : IMemoryCleanupLogger
    {
        public void Log(LogLevel level, string category, string message, string? detail = null) { }
    }
}
