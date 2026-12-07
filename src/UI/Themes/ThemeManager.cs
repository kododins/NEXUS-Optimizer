using Microsoft.Win32;
using NexusOptimizer.Core.Models;
using NexusOptimizer.Services;
using NexusOptimizer.SystemMonitor;
using System.Windows;

namespace NexusOptimizer.UI.Themes;

public interface ISystemThemePreferenceProvider : IDisposable
{
    bool IsDarkMode { get; }
    event EventHandler? PreferenceChanged;
}

public interface IThemeResourceHost
{
    void Apply(ThemeMode theme);
}

public interface IThemeManager
{
    ThemeMode SelectedMode { get; }
    ThemeMode EffectiveMode { get; }
    void Initialize();
    void SetMode(ThemeMode mode);
}

public sealed class ThemeManager : IThemeManager, IDisposable
{
    private readonly IMemoryMonitoringSettingsStore _settingsStore;
    private readonly ISystemThemePreferenceProvider _systemPreference;
    private readonly IThemeResourceHost _resourceHost;
    private readonly IMemoryCleanupLogger _logger;
    private bool _initialized;
    private bool _disposed;

    public ThemeManager(
        IMemoryMonitoringSettingsStore settingsStore,
        ISystemThemePreferenceProvider systemPreference,
        IThemeResourceHost resourceHost,
        IMemoryCleanupLogger logger)
    {
        _settingsStore = settingsStore;
        _systemPreference = systemPreference;
        _resourceHost = resourceHost;
        _logger = logger;
    }

    public ThemeMode SelectedMode { get; private set; } = ThemeMode.System;

    public ThemeMode EffectiveMode { get; private set; } = ThemeMode.Light;

    public void Initialize()
    {
        if (_initialized)
            return;

        SelectedMode = _settingsStore.Load().SelectedThemeMode;
        _systemPreference.PreferenceChanged += SystemPreferenceChanged;
        _initialized = true;
        ApplyEffectiveTheme();
    }

    public void SetMode(ThemeMode mode)
    {
        if (!_initialized)
            throw new InvalidOperationException("The theme manager must be initialized before changing themes.");
        if (!Enum.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(mode));
        if (SelectedMode == mode)
            return;

        var settings = _settingsStore.Load();
        _settingsStore.Save(settings with { SelectedThemeMode = mode });
        SelectedMode = mode;
        ApplyEffectiveTheme();
    }

    private void SystemPreferenceChanged(object? sender, EventArgs e)
    {
        if (_disposed || SelectedMode != ThemeMode.System)
            return;

        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            ApplyEffectiveTheme();
            return;
        }

        try
        {
            dispatcher.BeginInvoke(new Action(ApplyEffectiveTheme));
        }
        catch (InvalidOperationException ex)
        {
            _logger.Log(
                LogLevel.Warning,
                "Theme",
                "A Windows theme preference change could not be applied.",
                ex.Message);
        }
    }

    private void ApplyEffectiveTheme()
    {
        EffectiveMode = SelectedMode switch
        {
            ThemeMode.Light => ThemeMode.Light,
            ThemeMode.Dark => ThemeMode.Dark,
            _ => _systemPreference.IsDarkMode ? ThemeMode.Dark : ThemeMode.Light
        };
        _resourceHost.Apply(EffectiveMode);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _systemPreference.PreferenceChanged -= SystemPreferenceChanged;
    }
}

public sealed class WpfThemeResourceHost : IThemeResourceHost
{
    private const string LightDictionaryPath = "/NexusOptimizer;component/UI/Themes/Light.xaml";
    private const string DarkDictionaryPath = "/NexusOptimizer;component/UI/Themes/Dark.xaml";
    private readonly ResourceDictionary _applicationResources;

    public WpfThemeResourceHost(ResourceDictionary applicationResources)
    {
        _applicationResources = applicationResources;
    }

    public void Apply(ThemeMode theme)
    {
        var source = theme switch
        {
            ThemeMode.Light => LightDictionaryPath,
            ThemeMode.Dark => DarkDictionaryPath,
            _ => throw new ArgumentOutOfRangeException(nameof(theme), "Only resolved themes can be applied.")
        };
        var dictionaries = _applicationResources.MergedDictionaries;
        int insertionIndex = dictionaries.Count;

        for (int i = dictionaries.Count - 1; i >= 0; i--)
        {
            if (!IsThemeDictionary(dictionaries[i]))
                continue;

            insertionIndex = Math.Min(insertionIndex, i);
            dictionaries.RemoveAt(i);
        }

        insertionIndex = Math.Clamp(insertionIndex, 0, dictionaries.Count);
        dictionaries.Insert(insertionIndex, new ResourceDictionary
        {
            Source = new Uri(source, UriKind.Relative)
        });
    }

    private static bool IsThemeDictionary(ResourceDictionary dictionary)
    {
        var source = dictionary.Source?.OriginalString?.Replace('\\', '/');
        return source is not null &&
               (source.StartsWith("UI/Themes/Light.xaml", StringComparison.OrdinalIgnoreCase) ||
                source.StartsWith("UI/Themes/Dark.xaml", StringComparison.OrdinalIgnoreCase) ||
                source.Contains("/UI/Themes/Light.xaml", StringComparison.OrdinalIgnoreCase) ||
                source.Contains("/UI/Themes/Dark.xaml", StringComparison.OrdinalIgnoreCase));
    }
}

public sealed class WindowsSystemThemePreferenceProvider : ISystemThemePreferenceProvider
{
    private const string PersonalizationKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private bool _disposed;

    public WindowsSystemThemePreferenceProvider()
    {
        if (OperatingSystem.IsWindows())
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
    }

    public event EventHandler? PreferenceChanged;

    public bool IsDarkMode
    {
        get
        {
            if (!OperatingSystem.IsWindows())
                return false;

            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(PersonalizationKey, writable: false);
                return key?.GetValue("AppsUseLightTheme") is int useLightTheme && useLightTheme == 0;
            }
            catch
            {
                return false;
            }
        }
    }

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (!_disposed)
            PreferenceChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        if (OperatingSystem.IsWindows())
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
    }
}
