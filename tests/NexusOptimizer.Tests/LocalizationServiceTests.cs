using System.Runtime.ExceptionServices;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using NexusOptimizer.Core.Models;
using NexusOptimizer.Services;
using NexusOptimizer.SystemMonitor;
using NexusOptimizer.UI.Localization;
using NexusOptimizer.UI.Themes;
using NexusOptimizer.Optimizations;

namespace NexusOptimizer.Tests;

public sealed class LocalizationServiceTests
{
    [Fact]
    public void Initialize_LoadsPersistedLanguageAndIsIdempotent()
    {
        var host = new FakeLocalizationResourceHost();
        var service = CreateService(
            new MemoryMonitoringSettings { SelectedLanguage = LocalizationLanguage.Turkish },
            host);

        service.Initialize();
        service.Initialize();

        Assert.Equal(LocalizationLanguage.Turkish, service.CurrentLanguage);
        Assert.Equal([LocalizationLanguage.Turkish], host.AppliedLanguages);
    }

    [Fact]
    public void SetLanguage_PersistsSelectionAndPreservesOtherSettings()
    {
        var initial = new MemoryMonitoringSettings
        {
            IsEnabled = true,
            IntervalSeconds = 15,
            WarningThresholdPercent = 75,
            CriticalThresholdPercent = 92,
            SelectedThemeMode = ThemeMode.Dark
        };
        var store = new FakeSettingsStore(initial);
        var service = new LocalizationService(
            store,
            new FakeLocalizationResourceHost(),
            new FakeLogger());
        service.Initialize();

        service.SetLanguage(LocalizationLanguage.Turkish);

        Assert.Equal(LocalizationLanguage.Turkish, store.Settings.SelectedLanguage);
        Assert.Equal(ThemeMode.Dark, store.Settings.SelectedThemeMode);
        Assert.True(store.Settings.IsEnabled);
        Assert.Equal(15, store.Settings.IntervalSeconds);
        Assert.Equal(75, store.Settings.WarningThresholdPercent);
        Assert.Equal(92, store.Settings.CriticalThresholdPercent);
    }

    [Fact]
    public void GetString_FallsBackToEnglishThenToTheKey()
    {
        var host = new FakeLocalizationResourceHost();
        host.English["Fallback"] = "English fallback";
        host.Turkish["OnlyTurkish"] = "Türkçe";
        var logger = new FakeLogger();
        var service = new LocalizationService(
            new FakeSettingsStore(new MemoryMonitoringSettings
            {
                SelectedLanguage = LocalizationLanguage.Turkish
            }),
            host,
            logger);
        service.Initialize();

        Assert.Equal("English fallback", service.GetString("Fallback"));
        Assert.Equal("Türkçe", service.GetString("OnlyTurkish"));
        Assert.Equal("Missing.Key", service.GetString("Missing.Key"));
        Assert.Single(logger.Messages);
    }

    [Fact]
    public void WpfResourceHost_ReplacesLocalizationDictionariesAndPreservesThemeDictionaries()
    {
        RunOnSta(() =>
        {
            var resources = new ResourceDictionary();
            var theme = new ResourceDictionary
            {
                Source = new Uri("/NexusOptimizer;component/UI/Themes/Light.xaml", UriKind.Relative)
            };
            resources.MergedDictionaries.Add(theme);
            resources.MergedDictionaries.Add(LocalizationDictionary("English.xaml"));
            resources.MergedDictionaries.Add(LocalizationDictionary("Turkish.xaml"));
            var host = new WpfLocalizationResourceHost(resources);

            host.Apply(LocalizationLanguage.Turkish);
            Assert.Single(resources.MergedDictionaries, IsLocalizationDictionary);
            Assert.Same(theme, resources.MergedDictionaries.Single(IsThemeDictionary));
            Assert.Equal("Dil", host.GetString(LocalizationKeys.LanguageTitle));
            Assert.Equal(
                "Dil değiştirilemedi: {0}",
                host.GetString(LocalizationKeys.LanguageChangeFailed));
            resources.MergedDictionaries
                .Single(IsLocalizationDictionary)
                .MergedDictionaries[0]["Localization.Test.EnglishFallback"] = "English fallback";
            Assert.Equal("English fallback", host.GetString("Localization.Test.EnglishFallback"));

            host.Apply(LocalizationLanguage.English);
            Assert.Single(resources.MergedDictionaries, IsLocalizationDictionary);
            Assert.Same(theme, resources.MergedDictionaries.Single(IsThemeDictionary));
            Assert.Equal("Language", host.GetString(LocalizationKeys.LanguageTitle));
        });
    }

    [Fact]
    public void LanguageResources_AreCompleteAndEveryReferencedLocalizationKeyExists()
    {
        RunOnSta(() =>
        {
            var english = LocalizationDictionary("English.xaml");
            var turkish = LocalizationDictionary("Turkish.xaml");
            var englishKeys = english.Keys.Cast<string>().ToHashSet(StringComparer.Ordinal);
            var turkishKeys = turkish.Keys.Cast<string>().ToHashSet(StringComparer.Ordinal);

            Assert.True(englishKeys.SetEquals(turkishKeys),
                $"English-only keys: {string.Join(", ", englishKeys.Except(turkishKeys))}; " +
                $"Turkish-only keys: {string.Join(", ", turkishKeys.Except(englishKeys))}");

            var dynamicPrefixes = new HashSet<string>(StringComparer.Ordinal)
            {
                "Optimizations.Action",
                "SystemTools.Tool.TaskManager",
                "SystemTools.Tool.DeviceManager",
                "SystemTools.Tool.DiskCleanup",
                "SystemTools.Tool.WindowsUpdate",
                "SystemTools.Tool.NetworkSettings",
                "SystemTools.Tool.EventViewer",
                "SystemTools.Tool.Services"
            };
            var sourceRoot = Path.Combine(FindRepositoryRoot(), "src", "UI");
            var referencedKeys = Directory
                .EnumerateFiles(sourceRoot, "*.*", SearchOption.AllDirectories)
                .Where(path => path.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase) ||
                               path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                .SelectMany(path => Regex.Matches(
                    File.ReadAllText(path),
                    @"\b(?:App|Nav|Dashboard|Cleaner|Optimizations|Memory|SystemTools|Logs|Settings|Dialog|Common)\.[A-Za-z0-9_.-]+\b")
                    .Select(match => match.Value)
                    .Where(key => !dynamicPrefixes.Contains(key)))
                .Distinct(StringComparer.Ordinal);

            var missingKeys = referencedKeys.Except(englishKeys, StringComparer.Ordinal).ToArray();
            Assert.Empty(missingKeys);

            var generatedKeys = new OptimizationService()
                .GetAvailableOptimizations()
                .SelectMany(action => new[]
                {
                    "Name",
                    "Description",
                    "WhatItDoes",
                    "WhatItChanges",
                    "SideEffects",
                    "HowToReverse"
                }.Select(field => $"Optimizations.Action.{action.Id}.{field}"))
                .Concat(new[]
                {
                    "TaskManager",
                    "DeviceManager",
                    "DiskCleanup",
                    "WindowsUpdate",
                    "NetworkSettings",
                    "EventViewer",
                    "Services"
                }.SelectMany(tool => new[]
                {
                    $"SystemTools.Tool.{tool}.Name",
                    $"SystemTools.Tool.{tool}.Description"
                }))
                .Concat(new[]
                {
                    "UserTemp",
                    "WindowsTemp",
                    "ThumbnailCache",
                    "RecycleBin"
                }.SelectMany(itemType => new[]
                {
                    $"Cleaner.Category.{itemType}",
                    $"Cleaner.Description.{itemType}"
                }));

            Assert.All(generatedKeys, key =>
            {
                Assert.Contains(key, englishKeys);
                Assert.Contains(key, turkishKeys);
            });
        });
    }

    [Fact]
    public void SetLanguage_RaisesChangeAndFormatsDynamicMessagesInTheSelectedLanguage()
    {
        var host = new FakeLocalizationResourceHost();
        host.English["Dynamic.Message"] = "Monitoring every {0} seconds.";
        host.Turkish["Dynamic.Message"] = "Her {0} saniyede izleniyor.";
        var service = CreateService(MemoryMonitoringSettings.Default, host);
        var changeCount = 0;
        service.LanguageChanged += (_, _) => changeCount++;
        service.Initialize();

        Assert.Equal("Monitoring every 5 seconds.", service.Format("Dynamic.Message", 5));
        service.SetLanguage(LocalizationLanguage.Turkish);

        Assert.Equal("Her 5 saniyede izleniyor.", service.Format("Dynamic.Message", 5));
        Assert.Equal(1, changeCount);
    }

    [Fact]
    public void LocalizationAndThemeChanges_PreserveEachOthersPreferences()
    {
        var store = new FakeSettingsStore(new MemoryMonitoringSettings());
        var localization = new LocalizationService(
            store,
            new FakeLocalizationResourceHost(),
            new FakeLogger());
        localization.Initialize();
        localization.SetLanguage(LocalizationLanguage.Turkish);

        using var theme = new ThemeManager(
            store,
            new FakeSystemThemePreferenceProvider(),
            new FakeThemeResourceHost(),
            new FakeLogger());
        theme.Initialize();
        theme.SetMode(ThemeMode.Dark);

        Assert.Equal(LocalizationLanguage.Turkish, store.Settings.SelectedLanguage);
        Assert.Equal(ThemeMode.Dark, store.Settings.SelectedThemeMode);
    }

    private static LocalizationService CreateService(
        MemoryMonitoringSettings settings,
        FakeLocalizationResourceHost host) =>
        new(new FakeSettingsStore(settings), host, new FakeLogger());

    private static ResourceDictionary LocalizationDictionary(string name) =>
        new()
        {
            Source = new Uri(
                $"/NexusOptimizer;component/UI/Localization/{name}",
                UriKind.Relative)
        };

    private static bool IsLocalizationDictionary(ResourceDictionary dictionary) =>
        dictionary.Source?.OriginalString.Contains(
            "/UI/Localization/",
            StringComparison.OrdinalIgnoreCase) == true;

    private static bool IsThemeDictionary(ResourceDictionary dictionary) =>
        dictionary.Source?.OriginalString.Contains(
            "/UI/Themes/",
            StringComparison.OrdinalIgnoreCase) == true;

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

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "NexusOptimizer.sln")))
                return directory.FullName;
        }

        throw new DirectoryNotFoundException("The repository root could not be located.");
    }

    private sealed class FakeSettingsStore(MemoryMonitoringSettings settings)
        : IMemoryMonitoringSettingsStore
    {
        public MemoryMonitoringSettings Settings { get; private set; } = settings;

        public MemoryMonitoringSettings Load() => Settings;

        public void Save(MemoryMonitoringSettings savedSettings) => Settings = savedSettings;
    }

    private sealed class FakeLocalizationResourceHost : ILocalizationResourceHost
    {
        public Dictionary<string, string> English { get; } = new(StringComparer.Ordinal)
        {
            [LocalizationKeys.LanguageTitle] = "Language"
        };

        public Dictionary<string, string> Turkish { get; } = new(StringComparer.Ordinal)
        {
            [LocalizationKeys.LanguageTitle] = "Dil"
        };

        public List<LocalizationLanguage> AppliedLanguages { get; } = [];
        public LocalizationLanguage ActiveLanguage { get; private set; } = LocalizationLanguage.English;

        public void Apply(LocalizationLanguage language)
        {
            ActiveLanguage = language;
            AppliedLanguages.Add(language);
        }

        public string? GetString(string key)
        {
            var active = ActiveLanguage == LocalizationLanguage.Turkish ? Turkish : English;
            if (active.TryGetValue(key, out var value))
                return value;

            return English.GetValueOrDefault(key);
        }
    }

    private sealed class FakeSystemThemePreferenceProvider : ISystemThemePreferenceProvider
    {
        public bool IsDarkMode => false;
        public event EventHandler? PreferenceChanged
        {
            add { }
            remove { }
        }

        public void Dispose() { }
    }

    private sealed class FakeThemeResourceHost : IThemeResourceHost
    {
        public void Apply(ThemeMode theme) { }
    }

    private sealed class FakeLogger : IMemoryCleanupLogger
    {
        public List<string> Messages { get; } = [];

        public void Log(LogLevel level, string category, string message, string? detail = null)
        {
            Messages.Add(message);
        }
    }
}
