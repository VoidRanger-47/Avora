using System.Collections.ObjectModel;
using WinPersonalization.App.Services;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.App.ViewModels;

public sealed class HomeViewModel : ObservableBase
{
    private readonly IThemeEngine _themeEngine;
    private readonly ISettingsStore _settingsStore;
    private readonly IWindowsIntegrationLayer _windowsIntegration;
    private readonly IAppAppearanceService _appearanceService;
    private readonly NavigationService _navigationService;
    private readonly IDiagnosticLogger _logger;

    private ThemeManifest _activeTheme = new();
    private WindowsEnvironmentSnapshot? _environment;
    private AppThemeMode _shellThemeMode = AppThemeMode.Dark;
    private bool _showCapabilityBadges = true;
    private string _statusMessage = string.Empty;

    public HomeViewModel(
        IThemeEngine themeEngine,
        ISettingsStore settingsStore,
        IWindowsIntegrationLayer windowsIntegration,
        IAppAppearanceService appearanceService,
        NavigationService navigationService,
        IDiagnosticLogger logger)
    {
        _themeEngine = themeEngine;
        _settingsStore = settingsStore;
        _windowsIntegration = windowsIntegration;
        _appearanceService = appearanceService;
        _navigationService = navigationService;
        _logger = logger;
    }

    public ObservableCollection<ThemeManifest> StarterThemes { get; } = [];

    public ThemeManifest ActiveTheme
    {
        get => _activeTheme;
        private set => SetProperty(ref _activeTheme, value);
    }

    public WindowsEnvironmentSnapshot? Environment
    {
        get => _environment;
        private set => SetProperty(ref _environment, value);
    }

    public AppThemeMode ShellThemeMode
    {
        get => _shellThemeMode;
        private set => SetProperty(ref _shellThemeMode, value);
    }

    public bool ShowCapabilityBadges
    {
        get => _showCapabilityBadges;
        set
        {
            if (SetProperty(ref _showCapabilityBadges, value))
            {
                _ = PersistPreviewBadgePreferenceAsync(value);
            }
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public async Task LoadAsync()
    {
        try
        {
            var settings = await _settingsStore.LoadAsync();
            _shellThemeMode = settings.General.ApplicationTheme;
            OnPropertyChanged(nameof(ShellThemeMode));

            _showCapabilityBadges = settings.Personalization.ShowCapabilityBadgesInPreview;
            OnPropertyChanged(nameof(ShowCapabilityBadges));

            ActiveTheme = _themeEngine.ActiveTheme.Clone();

            var themes = await _themeEngine.GetAllThemesAsync();
            StarterThemes.Clear();
            foreach (var theme in themes)
            {
                StarterThemes.Add(theme);
            }

            Environment = await _windowsIntegration.ReadEnvironmentAsync();
            StatusMessage = $"Loaded {StarterThemes.Count} themes from SQLite workspace.";
        }
        catch (Exception ex)
        {
            _logger.Error(nameof(HomeViewModel), "Failed loading Home dashboard.", ex);
            StatusMessage = "Could not load environment snapshot.";
        }
    }

    public async Task ActivateThemeAsync(string themeId)
    {
        await _themeEngine.SetActiveThemeAsync(themeId);
        ActiveTheme = _themeEngine.ActiveTheme.Clone();
        StatusMessage = $"Previewing '{ActiveTheme.Name}' as active workspace theme.";
    }

    public async Task SetShellThemeModeAsync(AppThemeMode mode)
    {
        var settings = await _settingsStore.LoadAsync();
        settings.General.ApplicationTheme = mode;
        await _settingsStore.SaveAsync(settings);

        ShellThemeMode = mode;
        _appearanceService.ApplyAppearance(mode, settings.General.WindowBackdrop);
        StatusMessage = $"Application appearance set to {mode}.";
    }

    public void PreviewAccentOverride(string accentHex)
    {
        _themeEngine.LoadIntoPreview(ActiveTheme, recordHistory: false);
        _themeEngine.UpdatePreview(t => t.Colors.Accent = accentHex);
        ActiveTheme = _themeEngine.PreviewTheme.Clone();
        StatusMessage = $"Quick-previewing accent {accentHex}. Open Theme Studio to refine or save.";
    }

    public void OpenInThemeStudio()
    {
        _themeEngine.LoadIntoPreview(ActiveTheme, recordHistory: false);
        _navigationService.NavigateTo("ThemeStudio");
    }

    public void OpenSettings() => _navigationService.NavigateTo("Settings");

    private async Task PersistPreviewBadgePreferenceAsync(bool show)
    {
        try
        {
            var settings = await _settingsStore.LoadAsync();
            settings.Personalization.ShowCapabilityBadgesInPreview = show;
            await _settingsStore.SaveAsync(settings);
        }
        catch (Exception ex)
        {
            _logger.Warning(nameof(HomeViewModel), $"Could not persist preview badge flag: {ex.Message}");
        }
    }
}
