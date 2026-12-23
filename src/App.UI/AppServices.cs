using Microsoft.UI.Dispatching;
using Windows.ApplicationModel.DataTransfer;
using WinPersonalization.Activity;
using WinPersonalization.App.FloatingDock;
using WinPersonalization.App.FloatingHud;
using WinPersonalization.App.FloatingWidgets;
using WinPersonalization.App.Services;
using WinPersonalization.App.ViewModels;
using WinPersonalization.App.Views;
using WinPersonalization.Automation;
using WinPersonalization.Core;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;
using WinPersonalization.Customization;
using WinPersonalization.DynamicIsland;
using WinPersonalization.Ecosystem;
using WinPersonalization.Engine;
using WinPersonalization.Extensions;
using WinPersonalization.Modes;
using WinPersonalization.Platform;
using WinPersonalization.Platform.Audio;
using WinPersonalization.Platform.Clipboard;
using WinPersonalization.Platform.Devices;
using WinPersonalization.Platform.Downloads;
using WinPersonalization.Platform.Hotkeys;
using WinPersonalization.Platform.Ipc;
using WinPersonalization.Platform.Media;
using WinPersonalization.Platform.Notifications;
using WinPersonalization.Platform.Personalization;
using WinPersonalization.Platform.Privacy;
using WinPersonalization.Platform.Telemetry;
using WinPersonalization.Platform.Windowing;
using WinPersonalization.Productivity;
using WinPersonalization.Storage.Configuration;
using WinPersonalization.Storage.Logging;
using WinPersonalization.Storage.Sqlite;

namespace WinPersonalization.App;

public sealed class AppServices
{
    private readonly Dictionary<Type, object> _dynamicServices = [];

    public AppServices()
    {
        var baseDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            AppMetadata.LocalDataFolderName);

        Logger = new FileDiagnosticLogger(Path.Combine(baseDir, "logs"));
        SettingsStore = new JsonSettingsStore(baseDir, Logger);

        var dbInitializer = new SqliteDatabaseInitializer(Path.Combine(baseDir, AppMetadata.DatabaseFileName), Logger);
        ThemeStorage = new SqliteThemeStorage(dbInitializer, Logger);
        DynamicIslandStorage = new SqliteDynamicIslandStorage(dbInitializer, Logger);
        var activityAndAutomationStorage = new SqliteActivityAndAutomationStorage(dbInitializer, Logger);
        ActivityHistoryStorage = activityAndAutomationStorage;
        AutomationStorage = activityAndAutomationStorage;

        // Foundational Engine 1: Universal Activity Engine
        ActivityEngine = new UniversalActivityEngine(Logger, ActivityHistoryStorage);
        DeveloperBridge = new ActivityBridgeService(ActivityEngine, Logger);

        // Foundational Engine 2: Universal Theme Engine + Component Composer
        ThemeEngine = new ThemeEngineService(ThemeStorage, SettingsStore, Logger);
        ThemeComposer = new ThemeComponentComposer();

        WindowsIntegration = new WindowsIntegrationService(Logger);

        var ipcListener = new NamedPipeActivityListener(DeveloperBridge, Logger);
        var sharedMonitor = new SharedSystemMonitorService(new WindowsSystemTelemetryProvider());

        DynamicIslandService = new DynamicIslandService(
            ThemeEngine,
            SettingsStore,
            DynamicIslandStorage,
            ActivityEngine,
            new WindowsMediaSessionProvider(Logger),
            new WasapiAudioMeterProvider(),
            new WasapiSessionMixerProvider(Logger),
            new BluetoothCompanionProvider(Logger),
            new FileDropZoneService(),
            new PrivacySensorMonitor(Logger),
            sharedMonitor,
            new ClipboardMonitorService(),
            new DownloadWatcherService(Logger),
            new FullscreenStateMonitor(),
            new WindowsActionExecutor(),
            ipcListener,
            Logger);

        // Foundational Engine 3: Desktop Automation Engine
        AutomationEngine = new AutomationEngineService(
            AutomationStorage,
            ActivityEngine,
            ThemeEngine,
            Logger,
            visible => DynamicIslandService.SetIslandVisibleAsync(visible));

        WireEngineAutomationHooks();

        AppearanceService = new AppAppearanceService();
        NavigationService = new NavigationService(new Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase)
        {
            ["Home"] = typeof(HomePage),
            ["DynamicIsland"] = typeof(DynamicIslandPage),
            ["Modules"] = typeof(ModulesPage),
            ["ActivityHub"] = typeof(ActivityHubPage),
            ["MyThemes"] = typeof(MyThemesPage),
            ["ThemeStudio"] = typeof(ThemeStudioPage),
            ["Customize"] = typeof(CustomizePage),
            ["DesktopModes"] = typeof(DesktopModesPage),
            ["Wallpapers"] = typeof(WallpapersPage),
            ["Widgets"] = typeof(WidgetsPage),
            ["Productivity"] = typeof(ProductivityPage),
            ["Gaming"] = typeof(GamingPage),
            ["Developer"] = typeof(DeveloperPage),
            ["Automation"] = typeof(AutomationPage),
            ["DeviceHub"] = typeof(DeviceHubPage),
            ["Marketplace"] = typeof(MarketplacePage),
            ["Plugins"] = typeof(PluginsPage),
            ["Settings"] = typeof(SettingsPage)
        });

        RegisterEcosystemModules(baseDir);
    }

    private DispatcherQueue? _uiDispatcher;

    public IDiagnosticLogger Logger { get; }
    public ISettingsStore SettingsStore { get; }
    public IThemeStorage ThemeStorage { get; }
    public IDynamicIslandPresetStorage DynamicIslandStorage { get; }
    public IActivityHistoryStorage ActivityHistoryStorage { get; }
    public IAutomationStorage AutomationStorage { get; }

    public IUniversalActivityEngine ActivityEngine { get; }
    public IDeveloperActivityBridge DeveloperBridge { get; }
    public IThemeEngine ThemeEngine { get; }
    public ICustomizationEngine ThemeComposer { get; }
    public IAutomationEngine AutomationEngine { get; }
    public IWindowsIntegrationLayer WindowsIntegration { get; }
    public DynamicIslandService DynamicIslandService { get; }
    public IAppAppearanceService AppearanceService { get; }
    public NavigationService NavigationService { get; }
    public DesktopShellController? DesktopShell { get; private set; }
    public GamingHudWindow? GamingHud { get; private set; }
    public bool ForceShowIslandOnLaunch { get; set; }

    public void RegisterPhaseService<T>(T service) where T : class =>
        _dynamicServices[typeof(T)] = service;

    public T? ResolvePhaseService<T>() where T : class =>
        _dynamicServices.TryGetValue(typeof(T), out var obj) ? obj as T : null;

    public void AttachFloatingControllers(DispatcherQueue uiDispatcher)
    {
        _uiDispatcher = uiDispatcher;

        if (ResolvePhaseService<IGameDetectionService>() is GameDetectionService gameDetector)
        {
            gameDetector.ActiveGameChanged += OnActiveGameChanged;
        }
    }

    public async Task InitializePhaseServicesAsync(CancellationToken cancellationToken = default)
    {
        await RunSafeInitAsync(() => ResolvePhaseService<IQuickNotesService>()?.LoadAsync(cancellationToken));
        await RunSafeInitAsync(() => ResolvePhaseService<IAppDockService>()?.LoadAsync(cancellationToken));
        await RunSafeInitAsync(() => ResolvePhaseService<IDynamicThemeScheduler>()?.LoadAsync(cancellationToken));
        await RunSafeInitAsync(() => ResolvePhaseService<IWidgetHostManager>()?.LoadAsync(cancellationToken));
        await RunSafeInitAsync(() => (ResolvePhaseService<IWallpaperEngine>() as WindowsWallpaperService)?.LoadPlaylistAsync(cancellationToken));
        await RunSafeInitAsync(() => ResolvePhaseService<IDesktopModeEngine>()?.LoadAsync(cancellationToken));
        await RunSafeInitAsync(() => ResolvePhaseService<IWindowLayoutManager>()?.LoadAsync(cancellationToken));
        await RunSafeInitAsync(() => ResolvePhaseService<IWorkspaceManager>()?.LoadAsync(cancellationToken));
        await RunSafeInitAsync(() => ResolvePhaseService<IGameDetectionService>()?.LoadAsync(cancellationToken));
        await RunSafeInitAsync(() => ResolvePhaseService<IPairedDeviceManager>()?.LoadAsync(cancellationToken));
        await RunSafeInitAsync(() => ResolvePhaseService<ISmartDeviceHub>()?.LoadAsync(cancellationToken));
        await RunSafeInitAsync(() => ResolvePhaseService<ILocalPluginManager>()?.LoadAsync(cancellationToken));
        await RunSafeInitAsync(() => ResolvePhaseService<IOsNotificationFeedProvider>()?.StartAsync(cancellationToken));
    }

    public void DisposeFloatingControllers()
    {
        if (ResolvePhaseService<IGameDetectionService>() is GameDetectionService gameDetector)
        {
            gameDetector.ActiveGameChanged -= OnActiveGameChanged;
        }

        try { ResolvePhaseService<IGlobalHotkeyService>()?.Dispose(); } catch { }
        try { ResolvePhaseService<IOsNotificationFeedProvider>()?.Dispose(); } catch { }
        try { ResolvePhaseService<ILanCompanionTransport>()?.Dispose(); } catch { }
        try { ResolvePhaseService<IFpsTelemetryProvider>()?.Dispose(); } catch { }
        try { DesktopShell?.Dispose(); } catch { }
        try { GamingHud?.Dispose(); } catch { }
        try { ResolvePhaseService<AppDockWindow>()?.Dispose(); } catch { }
        try { DesktopWidgetWindow.CloseAll(); } catch { }
        try { DynamicIslandService.Dispose(); } catch { }
    }

    private void RegisterEcosystemModules(string baseDir)
    {
        var productivityDir = Path.Combine(baseDir, "productivity");
        var customizationDir = Path.Combine(baseDir, "customization");
        var modesDir = Path.Combine(baseDir, "modes");
        var ecosystemDir = Path.Combine(baseDir, "ecosystem");
        var devicesDir = Path.Combine(baseDir, "devices");
        var marketplaceDir = Path.Combine(baseDir, "marketplace");
        var pluginsDir = Path.Combine(baseDir, "plugins");

        async Task ApplyIslandPresetByIdAsync(string presetId, CancellationToken ct)
        {
            var presets = await DynamicIslandService.GetPresetsAsync(ct).ConfigureAwait(false);
            var target = presets.FirstOrDefault(p => string.Equals(p.Id, presetId, StringComparison.OrdinalIgnoreCase));
            if (target is not null)
            {
                await DynamicIslandService.ApplyAndSavePresetAsync(target.Clone(), ct).ConfigureAwait(false);
            }
        }

        // Phase 4: Modes, Window Layouts, Snapshots
        var desktopModeEngine = new DesktopModeEngine(
            modesDir,
            ThemeEngine,
            ActivityEngine,
            DynamicIslandService,
            SettingsStore,
            Logger,
            ApplyIslandPresetByIdAsync,
            focus => ActivityEngine.SetFocusMode(focus));
        var windowLayoutManager = new WindowLayoutManager(modesDir, Logger);
        var desktopSnapshotService = new DesktopSnapshotService(
            modesDir,
            SettingsStore,
            ThemeEngine,
            DynamicIslandService,
            desktopModeEngine,
            Logger,
            ApplyIslandPresetByIdAsync);

        RegisterPhaseService<IDesktopModeEngine>(desktopModeEngine);
        RegisterPhaseService<IWindowLayoutManager>(windowLayoutManager);
        RegisterPhaseService<IDesktopSnapshotService>(desktopSnapshotService);

        // Phase 2: Productivity Suite
        var prodStorage = new ProductivityStorage(productivityDir, Logger);
        var quickNotes = new QuickNotesService(prodStorage, Logger);
        var appDock = new AppDockService(prodStorage, Logger);
        var workspaceManager = new WorkspaceManagerService(
            prodStorage,
            ThemeEngine,
            DynamicIslandService.ShortcutExecutor,
            ActivityEngine,
            desktopModeEngine,
            Logger);
        var commandPalette = new CommandPaletteService(
            ThemeEngine,
            ActivityEngine,
            DynamicIslandService.ClipboardMonitor,
            quickNotes,
            workspaceManager,
            appDock,
            DynamicIslandService.ShortcutExecutor,
            DynamicIslandStorage,
            Logger,
            pageTag =>
            {
                if (_uiDispatcher is not null)
                {
                    return _uiDispatcher.TryEnqueue(() => NavigationService.NavigateTo(pageTag));
                }

                return false;
            },
            text =>
            {
                void SetClip()
                {
                    var pkg = new DataPackage();
                    pkg.SetText(text);
                    Clipboard.SetContent(pkg);
                }

                if (_uiDispatcher is not null)
                {
                    _uiDispatcher.TryEnqueue(SetClip);
                }
            });

        RegisterPhaseService<IQuickNotesService>(quickNotes);
        RegisterPhaseService<IAppDockService>(appDock);
        RegisterPhaseService<IWorkspaceManager>(workspaceManager);
        RegisterPhaseService<ICommandPaletteService>(commandPalette);

        // Phase 3: Widgets, Wallpapers, Dynamic Themes
        var dynamicThemeScheduler = new DynamicThemeScheduler(customizationDir, Logger);
        var themeArchive = new ThemeArchiveService(Logger);
        var widgetHost = new WidgetHostManager(customizationDir, Logger);
        var wallpaperEngine = new WindowsWallpaperService(customizationDir, ThemeStorage, Logger);

        RegisterPhaseService<IDynamicThemeScheduler>(dynamicThemeScheduler);
        RegisterPhaseService<IThemeArchiveService>(themeArchive);
        RegisterPhaseService<IWidgetHostManager>(widgetHost);
        RegisterPhaseService<IWallpaperEngine>(wallpaperEngine);

        DesktopShell = new DesktopShellController(
            ThemeEngine,
            SettingsStore,
            AppearanceService,
            wallpaperEngine,
            DynamicIslandService,
            Logger);
        RegisterPhaseService<DesktopShellController>(DesktopShell);

        // Phase 5: Gaming & Developer Companion + Phase 7 Out-of-Process FPS Adapter
        var fpsProvider = new PresentMonFpsProvider(Logger);
        var gameDetection = new GameDetectionService(
            ecosystemDir,
            ThemeEngine,
            ActivityEngine,
            ApplyIslandPresetByIdAsync,
            Logger,
            fpsProvider);
        var developerCompanion = new DeveloperCompanionService(ActivityEngine, Logger);

        RegisterPhaseService<IFpsTelemetryProvider>(fpsProvider);
        RegisterPhaseService<IGameDetectionService>(gameDetection);
        RegisterPhaseService<IDeveloperCompanionService>(developerCompanion);

        // Phase 6: Connected Devices, Local Marketplace & Declarative Plugins
        var marketplace = new LocalMarketplaceService(ThemeStorage, Logger, marketplaceDir);
        var pairedDevices = new PairedDeviceManager(Logger, devicesDir);
        var smartDevices = new SmartDeviceHub(Logger, devicesDir);
        var pluginManager = new LocalPluginManager(Logger, SettingsStore, pluginsDir);

        RegisterPhaseService<IThemeMarketplace>(marketplace);
        RegisterPhaseService<IPairedDeviceManager>(pairedDevices);
        RegisterPhaseService<ISmartDeviceHub>(smartDevices);
        RegisterPhaseService<ILocalPluginManager>(pluginManager);
        RegisterPhaseService<IPluginHost>(pluginManager);

        // Phase 7: Safe OS Apply/Rollback, Optional Native Adapters, Companion Transport, Hotkeys & Updater
        var osApplyAdapter = new Win32WindowsOsApplyAdapter();
        var windowsPersonalization = new WindowsPersonalizationService(osApplyAdapter, ThemeStorage, wallpaperEngine, Logger);
        var osNotificationFeed = new WindowsUserNotificationAdapter(Logger);
        osNotificationFeed.NotificationReceived += (_, act) => ActivityEngine.PublishOrUpdate(act);

        var lanCompanion = new LanCompanionServer(
            pairedDevices,
            ActivityEngine,
            text =>
            {
                _uiDispatcher?.TryEnqueue(() =>
                {
                    var pkg = new DataPackage();
                    pkg.SetText(text);
                    Clipboard.SetContent(pkg);
                });
            },
            Logger);
        var updateVerifier = new LocalUpdateVerifier();
        var hotkeyService = new GlobalHotkeyService(Logger);

        RegisterPhaseService<IWindowsOsApplyAdapter>(osApplyAdapter);
        RegisterPhaseService<IWindowsPersonalizationService>(windowsPersonalization);
        RegisterPhaseService<IOsNotificationFeedProvider>(osNotificationFeed);
        RegisterPhaseService<ILanCompanionTransport>(lanCompanion);
        RegisterPhaseService<ILocalUpdateService>(updateVerifier);
        RegisterPhaseService<IGlobalHotkeyService>(hotkeyService);
    }

    private void OnActiveGameChanged(object? sender, GameProfile? activeGame)
    {
        _uiDispatcher?.TryEnqueue(() =>
        {
            if (activeGame?.EnableGamingHud == true)
            {
                if (GamingHud is null && ResolvePhaseService<IGameDetectionService>() is GameDetectionService detector)
                {
                    GamingHud = new GamingHudWindow(DynamicIslandService.SharedMonitor, detector, ThemeEngine);
                }

                GamingHud?.ShowHud();
            }
            else if (activeGame is null)
            {
                GamingHud?.HideHud();
            }
        });
    }

    private async Task RunSafeInitAsync(Func<Task?> loader)
    {
        try
        {
            var task = loader();
            if (task is not null)
            {
                await task.ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            Logger.Warning(nameof(AppServices), $"Phase service initialization warning: {ex.Message}");
        }
    }

    public MainShellViewModel CreateMainShellViewModel() =>
        new(ThemeEngine, SettingsStore, WindowsIntegration, AppearanceService, NavigationService, DynamicIslandService, AutomationEngine, Logger);

    public HomeViewModel CreateHomeViewModel() =>
        new(ThemeEngine, SettingsStore, WindowsIntegration, AppearanceService, NavigationService, Logger);

    public MyThemesViewModel CreateMyThemesViewModel() =>
        new(ThemeEngine, ThemeStorage, NavigationService);

    public ThemeStudioViewModel CreateThemeStudioViewModel() =>
        new(ThemeEngine, ThemeStorage, SettingsStore);

    public DynamicIslandViewModel CreateDynamicIslandViewModel() =>
        new(DynamicIslandService, DeveloperBridge, DynamicIslandStorage, SettingsStore);

    public ActivityHubViewModel CreateActivityHubViewModel() =>
        new(ActivityEngine, DeveloperBridge, DynamicIslandService.IpcListener);

    public SettingsViewModel CreateSettingsViewModel() =>
        new(SettingsStore, ThemeStorage, ThemeEngine, WindowsIntegration, AppearanceService, ActivityEngine, DynamicIslandService.SharedMonitor, Logger);

    private void WireEngineAutomationHooks()
    {
        ActivityEngine.ActivityPublished += (_, act) =>
        {
            _ = AutomationEngine.EvaluateTriggerAsync(AutomationTriggerType.ActivityStarted, act.SourceApp, act);
        };

        ActivityEngine.ActivityArchived += (_, rec) =>
        {
            if (rec.FinalState == ActivityLifecycleState.Completed)
            {
                _ = AutomationEngine.EvaluateTriggerAsync(
                    AutomationTriggerType.ActivityCompleted,
                    rec.SourceApp,
                    new IslandActivity { Id = rec.ActivityId, Kind = rec.Kind, Title = rec.Title });
            }
        };
    }
}
