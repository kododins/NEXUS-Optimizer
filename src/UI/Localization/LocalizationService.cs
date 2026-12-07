using NexusOptimizer.Core.Models;
using NexusOptimizer.Services;
using NexusOptimizer.SystemMonitor;
using System.Globalization;
using System.Windows;
using System.Windows.Threading;

namespace NexusOptimizer.UI.Localization;

public static class LocalizationKeys
{
    public const string LanguageTitle = "Settings.Language.Title";
    public const string LanguageDescription = "Settings.Language.Description";
    public const string LanguageChanged = "Settings.Language.Status.Changed";
    public const string LanguageChangeFailed = "Settings.Language.Status.Failed";
    public const string Ready = "Common.Status.Ready";
    public const string Loading = "Common.Status.Loading";
    public const string Unavailable = "Common.Status.Unavailable";
}

public interface ILocalizationService
{
    event EventHandler? LanguageChanged;
    LocalizationLanguage CurrentLanguage { get; }
    void Initialize();
    void SetLanguage(LocalizationLanguage language);
    string GetString(string key);
}

public interface ILocalizationResourceHost
{
    void Apply(LocalizationLanguage language);
    string? GetString(string key);
}

public static class LocalizationText
{
    public static string Format(
        this ILocalizationService localization,
        string key,
        params object?[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, localization.GetString(key), arguments);
}

public sealed class LocalizationService : ILocalizationService
{
    private readonly IMemoryMonitoringSettingsStore _settingsStore;
    private readonly ILocalizationResourceHost _resourceHost;
    private readonly IMemoryCleanupLogger _logger;
    private readonly HashSet<string> _missingKeys = new(StringComparer.Ordinal);
    private bool _initialized;
    private LocalizationLanguage _currentLanguage = LocalizationLanguage.English;

    public LocalizationService(
        IMemoryMonitoringSettingsStore settingsStore,
        ILocalizationResourceHost resourceHost,
        IMemoryCleanupLogger logger)
    {
        _settingsStore = settingsStore;
        _resourceHost = resourceHost;
        _logger = logger;
    }

    public event EventHandler? LanguageChanged;

    public LocalizationLanguage CurrentLanguage
    {
        get
        {
            EnsureInitialized();
            return _currentLanguage;
        }
    }

    public void Initialize()
    {
        if (_initialized)
            return;

        var savedLanguage = _settingsStore.Load().SelectedLanguage;
        var language = Enum.IsDefined(savedLanguage)
            ? savedLanguage
            : LocalizationLanguage.English;
        _resourceHost.Apply(language);
        _currentLanguage = language;
        _initialized = true;
    }

    public void SetLanguage(LocalizationLanguage language)
    {
        if (!Enum.IsDefined(language))
            throw new ArgumentOutOfRangeException(nameof(language), language, "Unsupported language.");

        EnsureInitialized();
        if (language == CurrentLanguage)
            return;

        var previousLanguage = CurrentLanguage;
        _resourceHost.Apply(language);
        try
        {
            var settings = _settingsStore.Load();
            _settingsStore.Save(settings with { SelectedLanguage = language });
        }
        catch
        {
            _resourceHost.Apply(previousLanguage);
            throw;
        }

        _currentLanguage = language;
        _missingKeys.Clear();
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    public string GetString(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        EnsureInitialized();

        var translation = _resourceHost.GetString(key);
        if (!string.IsNullOrWhiteSpace(translation))
            return translation;

        if (_missingKeys.Add(key))
        {
            _logger.Log(
                LogLevel.Warning,
                "Localization",
                $"Translation key '{key}' was not found for {CurrentLanguage}; its key is being displayed.");
        }

        return key;
    }

    private void EnsureInitialized()
    {
        if (!_initialized)
            Initialize();
    }
}

public sealed class WpfLocalizationResourceHost : ILocalizationResourceHost
{
    private const string LocalizationPath = "/UI/Localization/";
    private readonly ResourceDictionary _resources;
    private readonly Dispatcher? _dispatcher;

    public WpfLocalizationResourceHost(ResourceDictionary resources)
    {
        _resources = resources;
        _dispatcher = Application.Current?.Dispatcher;
    }

    public void Apply(LocalizationLanguage language)
    {
        if (!Enum.IsDefined(language))
            throw new ArgumentOutOfRangeException(nameof(language), language, "Unsupported language.");

        if (_dispatcher is not null && !_dispatcher.CheckAccess())
        {
            _dispatcher.Invoke(() => ApplyCore(language));
            return;
        }

        ApplyCore(language);
    }

    public string? GetString(string key)
    {
        if (_dispatcher is not null && !_dispatcher.CheckAccess())
            return _dispatcher.Invoke(() => GetStringCore(key));

        return GetStringCore(key);
    }

    private void ApplyCore(LocalizationLanguage language)
    {
        for (var index = _resources.MergedDictionaries.Count - 1; index >= 0; index--)
        {
            if (IsLocalizationDictionary(_resources.MergedDictionaries[index]))
                _resources.MergedDictionaries.RemoveAt(index);
        }

        var dictionary = new ResourceDictionary
        {
            Source = new Uri(
                $"/NexusOptimizer;component/UI/Localization/{language}.xaml",
                UriKind.Relative)
        };
        _resources.MergedDictionaries.Add(dictionary);
    }

    private string? GetStringCore(string key)
    {
        for (var index = _resources.MergedDictionaries.Count - 1; index >= 0; index--)
        {
            var dictionary = _resources.MergedDictionaries[index];
            if (!IsLocalizationDictionary(dictionary))
                continue;

            var value = FindString(dictionary, key);
            if (value is not null)
                return value;
        }

        return null;
    }

    private static string? FindString(ResourceDictionary dictionary, string key)
    {
        if (dictionary.Contains(key) && dictionary[key] is string value)
            return value;

        for (var index = dictionary.MergedDictionaries.Count - 1; index >= 0; index--)
        {
            var valueFromMergedDictionary = FindString(dictionary.MergedDictionaries[index], key);
            if (valueFromMergedDictionary is not null)
                return valueFromMergedDictionary;
        }

        return null;
    }

    private static bool IsLocalizationDictionary(ResourceDictionary dictionary)
    {
        var source = dictionary.Source?.OriginalString.Replace('\\', '/');
        return source?.Contains(LocalizationPath, StringComparison.OrdinalIgnoreCase) == true;
    }
}
