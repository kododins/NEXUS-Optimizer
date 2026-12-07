using NexusOptimizer.Core.Models;
using NexusOptimizer.Services;
using NexusOptimizer.UI.Localization;
using NexusOptimizer.UI.Themes;

namespace NexusOptimizer.UI.ViewModels;

public sealed class SettingsViewModel : ViewModelBase, IDisposable
{
    private readonly IThemeManager _themeManager;
    private readonly ILocalizationService _localizationService;
    private readonly LoggingService _logger;
    private IReadOnlyList<ThemeModeOption> _themeModeOptions = [];
    private ThemeMode _selectedThemeMode;
    private ThemeModeOption _selectedThemeOption = null!;
    private LanguageOption _selectedLanguageOption = null!;
    private string? _themeStatusKey = "Settings.Theme.Status.Saved";
    private object?[] _themeStatusArguments = [];
    private string? _languageStatusKey;
    private object?[] _languageStatusArguments = [];
    private bool _disposed;

    public SettingsViewModel(
        IThemeManager themeManager,
        ILocalizationService localizationService,
        LoggingService logger)
    {
        _themeManager = themeManager;
        _localizationService = localizationService;
        _logger = logger;
        _selectedThemeMode = themeManager.SelectedMode;
        _selectedLanguageOption = LanguageOptions.Single(
            option => option.Language == localizationService.CurrentLanguage);
        _themeModeOptions = CreateThemeModeOptions();
        _selectedThemeOption = GetThemeOption(_selectedThemeMode);
        _localizationService.LanguageChanged += LocalizationService_LanguageChanged;
    }

    public IReadOnlyList<ThemeModeOption> ThemeModeOptions => _themeModeOptions;

    public IReadOnlyList<LanguageOption> LanguageOptions { get; } =
    [
        new(LocalizationLanguage.English, "English"),
        new(LocalizationLanguage.Turkish, "Türkçe")
    ];

    public ThemeMode SelectedThemeMode
    {
        get => _selectedThemeMode;
        set
        {
            if (!Enum.IsDefined(value) || value == _selectedThemeMode)
                return;

            try
            {
                _themeManager.SetMode(value);
                _selectedThemeMode = value;
                _selectedThemeOption = GetThemeOption(value);
                OnPropertyChanged();
                OnPropertyChanged(nameof(SelectedThemeOption));
                _themeStatusKey = "Settings.Theme.Status.Changed";
                _themeStatusArguments = [_selectedThemeOption.DisplayName];
                OnPropertyChanged(nameof(ThemeStatusText));
                OnPropertyChanged(nameof(ThemeDescription));
            }
            catch (Exception ex)
            {
                _themeStatusKey = "Settings.Theme.Status.Failed";
                _themeStatusArguments = [ex.Message];
                OnPropertyChanged(nameof(ThemeStatusText));
                _logger.LogException("Theme", "Theme selection could not be applied or saved.", ex);
            }
        }
    }

    public ThemeModeOption SelectedThemeOption
    {
        get => _selectedThemeOption;
        set
        {
            if (value is not null && value.Mode != SelectedThemeMode)
                SelectedThemeMode = value.Mode;
        }
    }

    public LanguageOption SelectedLanguageOption
    {
        get => _selectedLanguageOption;
        set
        {
            if (value is null || value == _selectedLanguageOption)
                return;

            try
            {
                _localizationService.SetLanguage(value.Language);
                _selectedLanguageOption = value;
                OnPropertyChanged();
                _languageStatusKey = LocalizationKeys.LanguageChanged;
                _languageStatusArguments = [value.DisplayName];
                OnPropertyChanged(nameof(LanguageStatusText));
            }
            catch (Exception ex)
            {
                _languageStatusKey = LocalizationKeys.LanguageChangeFailed;
                _languageStatusArguments = [ex.Message];
                OnPropertyChanged(nameof(LanguageStatusText));
                _logger.LogException("Localization", "Language selection could not be applied or saved.", ex);
            }
        }
    }

    public string ThemeDescription => _localizationService.GetString(SelectedThemeMode switch
    {
        ThemeMode.Light => "Settings.Theme.LightDescription",
        ThemeMode.Dark => "Settings.Theme.DarkDescription",
        _ => "Settings.Theme.SystemDescription"
    });

    public string ThemeStatusText => FormatStatus(_themeStatusKey, _themeStatusArguments);

    public string LanguageStatusText => FormatStatus(_languageStatusKey, _languageStatusArguments);

    private IReadOnlyList<ThemeModeOption> CreateThemeModeOptions() =>
    [
        new(ThemeMode.Light, _localizationService.GetString("Settings.Theme.Light")),
        new(ThemeMode.Dark, _localizationService.GetString("Settings.Theme.Dark")),
        new(ThemeMode.System, _localizationService.GetString("Settings.Theme.System"))
    ];

    private ThemeModeOption GetThemeOption(ThemeMode mode) =>
        _themeModeOptions.Single(option => option.Mode == mode);

    private string FormatStatus(string? key, object?[] arguments) =>
        string.IsNullOrEmpty(key)
            ? string.Empty
            : _localizationService.Format(key, arguments);

    private void LocalizationService_LanguageChanged(object? sender, EventArgs e)
    {
        _themeModeOptions = CreateThemeModeOptions();
        _selectedThemeOption = GetThemeOption(_selectedThemeMode);
        OnPropertyChanged(nameof(ThemeModeOptions));
        OnPropertyChanged(nameof(SelectedThemeOption));
        OnPropertyChanged(nameof(ThemeDescription));
        OnPropertyChanged(nameof(ThemeStatusText));
        OnPropertyChanged(nameof(LanguageStatusText));
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _localizationService.LanguageChanged -= LocalizationService_LanguageChanged;
    }
}

public sealed record ThemeModeOption(ThemeMode Mode, string DisplayName);

public sealed record LanguageOption(LocalizationLanguage Language, string DisplayName);
