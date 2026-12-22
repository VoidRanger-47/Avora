using WinPersonalization.App.Services;
using WinPersonalization.Core.Interfaces;

namespace WinPersonalization.App.ViewModels;

public sealed class MainShellViewModel : ObservableBase
{
    private readonly IThemeEngine _themeEngine;
    private readonly ISettingsStore _settingsStore;
    private readonly IWindowsIntegrationLayer _windowsIntegration;
    private readonly IAppAppearanceService _appearanceService;
    private readonly NavigationService _navigationService;
    private readonly DynamicIslandService _dynamicIslandService;
    private readonly IAutomationEngine _automationEngine;
    private readonly IDiagnosticLogger _logger;

    private bool _isInitialized;

    public MainShellViewModel(
        IThemeEngine themeEngine,
        ISettingsStore settingsStore,
        IWindowsIntegrationLayer windowsIntegration,
        IAppAppearanceService appearanceService,
        NavigationService navigationService,
        DynamicIslandService dynamicIslandService,
        IAutomationEngine automationEngine,
        IDiagnosticLogger logger)
    {
        _themeEngine = themeEngine;
        _settingsStore = settingsStore;
        _windowsIntegration = windowsIntegration;
        _appearanceService = appearanceService;
        _navigationService = navigationService;
        _dynamicIslandService = dynamicIslandService;
        _automationEngine = automationEngine;
        _logger = logger;
    }

    public bool IsInitialized
    {
        get => _isInitialized;
        private set => SetProperty(ref _isInitialized, value);
    }

    public async Task InitializeAsync()
    {
        if (_isInitialized) return;

        try
        {
            var settings = await _settingsStore.LoadAsync();
            var launchHighPriority = settings.General.StartupHighPriority ||
                                     Environment.GetCommandLineArgs().Any(a => string.Equals(a, "--high-priority", StringComparison.OrdinalIgnoreCase));
            if (launchHighPriority)
            {
                try
                {
                    System.Diagnostics.Process.GetCurrentProcess().PriorityClass = System.Diagnostics.ProcessPriorityClass.High;
                    _logger.Info(nameof(MainShellViewModel), "Applied High process priority for Avora startup.");
                }
                catch (Exception ex)
                {
                    _logger.Warning(nameof(MainShellViewModel), $"Could not raise process priority to High: {ex.Message}");
                }
            }
            _appearanceService.ApplyAppearance(settings.General.ApplicationTheme, settings.General.WindowBackdrop);
            await _themeEngine.InitializeAsync();
            var initialPreset = FloatingShell.ShellThemePalette.DetectPreset(_themeEngine.ActiveTheme);
            var initialBackdrop = initialPreset switch
            {
                Core.Models.ShellStylePreset.Glass => Core.Models.AppBackdropKind.Acrylic,
                Core.Models.ShellStylePreset.Windows11 => Core.Models.AppBackdropKind.Mica,
                _ => Core.Models.AppBackdropKind.Solid
            };
            _appearanceService.ApplyAppearance(settings.General.ApplicationTheme, initialBackdrop);
            _appearanceService.ApplyStyleTokens(initialPreset);
            await _automationEngine.InitializeAsync();
            await _dynamicIslandService.InitializeAsync();
            await App.Services.InitializePhaseServicesAsync();
            if (App.Services.ForceShowIslandOnLaunch && !_dynamicIslandService.IsIslandVisible)
            {
                await _dynamicIslandService.SetIslandVisibleAsync(true);
            }

            if (App.Services.DesktopShell is not null)
            {
                await App.Services.DesktopShell.InitializeAsync(forceShow: App.Services.ForceShowIslandOnLaunch);
            }

            _ = await _windowsIntegration.ReadEnvironmentAsync();
            IsInitialized = true;
        }
        catch (Exception ex)
        {
            _logger.Error(nameof(MainShellViewModel), "Failed during shell initialization.", ex);
        }
    }
}
