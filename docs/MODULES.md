# Module Inventory & Boundaries

| Module | Assembly / Path | Status | Core Interfaces |
|---|---|---|---|
| **Universal Activity Engine** | `src/Engine.Activity` | Implemented (Phase 1) | `IUniversalActivityEngine`, `IDeveloperActivityBridge` |
| **Universal Theme Engine** | `src/Engine.Theme` | Implemented (Phase 1) | `IThemeEngine`, `ICustomizationEngine` |
| **Desktop Automation Engine** | `src/Engine.Automation` | Foundation Implemented (Phase 1) | `IAutomationEngine` |
| **Dynamic Island 2.0 Engine** | `src/Engine.DynamicIsland` | Implemented (Phase 1) | `IDynamicIslandService` |
| **Storage & SQLite (`v3`)** | `src/Infrastructure.Storage` | Implemented (Phase 1) | `IThemeStorage`, `IDynamicIslandPresetStorage`, `IActivityHistoryStorage`, `IAutomationStorage`, `ISettingsStore` |
| **Windows Platform Layer** | `src/Platform.Windows` | Implemented (Phase 1) | `IWindowsIntegrationLayer`, `IMediaSessionProvider`, `IAudioMeterProvider`, `IAudioSessionMixerProvider`, `IBluetoothCompanionProvider`, `IPrivacySensorMonitor`, `ISharedSystemMonitorService`, `IClipboardMonitorService`, `IDownloadWatcherService`, `IFullscreenStateMonitor`, `IShortcutExecutor`, `ILocalActivityIpcListener` |
| **WinUI 3 Shell & Island UI** | `src/App.UI` | Implemented (Phase 1) | `INavigationService`, `IAppAppearanceService`, `IFileDropZoneService` |
| **Widgets / Wallpapers / Dynamic Themes** | `src/Engine.Customization` | Implemented (Phase 3) | `IWidgetHostManager`, `IWallpaperEngine`, `IDynamicThemeScheduler`, `IThemeArchiveService` |
| **Productivity Suite / Dock / Palette** | `src/Engine.Productivity` | Implemented (Phase 2) | `ICommandPaletteService`, `IQuickNotesService`, `IWorkspaceManager`, `IAppDockService` |
| **Desktop Modes / Window Layouts / Snapshots** | `src/Engine.Modes` | Implemented (Phase 4) | `IDesktopModeEngine`, `IWindowLayoutManager`, `IDesktopSnapshotService` |
| **Gaming & Developer Ecosystem** | `src/Engine.Ecosystem` | Implemented (Phase 5) | `IGameDetectionService`, `IDeveloperCompanionService` |
| **Devices / Marketplace / Declarative Plugins / LAN / Updater** | `src/Engine.Extensions` | Implemented (Phases 6–7) | `IPairedDeviceManager`, `ISmartDeviceHub`, `IThemeMarketplace`, `ILocalPluginManager`, `IPluginHost`, `ILanCompanionTransport`, `ILocalUpdateService` |
| **OS Personalization Apply/Rollback, Notifications, FPS & Hotkeys** | `src/Platform.Windows` | Implemented (Phase 7) | `IWindowsOsApplyAdapter`, `IWindowsPersonalizationService`, `IOsNotificationFeedProvider` (`UserNotificationListener`), `IFpsTelemetryProvider` (`PresentMon`), `IGlobalHotkeyService` |
