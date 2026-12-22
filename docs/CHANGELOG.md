# Changelog

All notable implemented changes in **Personalization Studio [Placeholder]** are documented in this file based on verified repository modules and tests.

---

## [0.8.1] — Apple iOS Liquid Glass Design System Upgrade

### Changed
- **iOS Liquid Glass Palettes & Prismatic Refraction (`ShellThemePalette`, `BuiltInThemes`):**
  - Upgraded `look-glass-dark` (**iOS Liquid Glass Dark**) and `look-glass-light` (**iOS Liquid Glass Light**) with sapphire/ice acrylic translucency, `1.4px` border geometry, and `20px` rounded capsules (`BuiltInThemes`).
  - Added `ShellThemePalette.BuildLiquidGlass(bool)` providing diagonal 3-stop frosted `LinearGradientBrush` fills (`SurfaceBrush`, `CardBrush`) paired with 135-degree crystalline specular edge refraction rims (`BorderBrush`) and iOS Blue (`#007AFF` / `#32ADE6`) + iOS Mint (`#34C759` / `#30D158`) highlights.
- **Floating Shell, Preview & Procedural Wallpapers (`DynamicIslandWindow`, `AppDockWindow`, `LyricsOverlayWindow`, `DesktopPreviewControl`, `ProceduralWallpaperGenerator`, `ShellPopupWindow`):**
  - Propagated `SurfaceBrush`, `CardBrush`, and `BorderBrush` across `DynamicIslandWindow` (capsule & expanded sub-cards), `AppDockWindow`, `LyricsOverlayWindow`, `ShellPopupWindow.CreateStyledCard`, and `DesktopPreviewControl` simulated window/widget/taskbar cards.
  - Upgraded `ShellStylePreset.Glass` procedural BMP generator to render multi-ribbon caustic wave backdrops (`liquid-glass-light` / `liquid-glass-dark`) and updated Look Style button labels to **Liquid Glass**.
- **Studio Window Token Synchronization (`AppAppearanceService`, `DesktopShellController`, `MainShellViewModel`, `MainWindow`):**
  - Added `IAppAppearanceService.ApplyStyleTokens(ShellStylePreset)` updating `DesignTokens` `ThemeDictionaries` (`Dark` / `Light`), global Fluent accent brushes, solid backdrop fallbacks, and titlebar caption colors dynamically when switching to or from `ShellStylePreset.Glass`.
  - Added `--light-mode`, `--dark-mode`, and `--apply-wallpaper` startup flags paired with `--look-style` in `MainWindow`.
- **Verification:**
  - All 7 Release test suites passed (`82/82` total: `17+6+17+7+5+17+13`), Release `App.UI` built with `0 warnings, 0 errors`, `--audit-pages --show-island` logged `AUDIT_PAGES_OK visited=17 islandVisible=True`, and live working set measured `13.21 MB` (expanded island) to `20.27 MB` (Bento Overview open) across Light and Dark Liquid Glass screenshots.

---

## [0.8.0] — Desktop Shell 2.0, Look Styles, Floating Bottom Dock & Visual Shortcuts Studio

### Added
- **7 Unified Look Styles & Procedural Wallpapers (`BuiltInThemes`, `ProceduralWallpaperGenerator`, `ShellThemePalette`):**
  - Added built-in theme presets covering `Warm Stone` (Light/Dark), `Matte`, `Glass` (Dark/Light), `Monochrome`, `Neo`, `Windows 11`, plus existing `Forest Amber` / `Ivory Botanical`.
  - Added offline 24-bit `1280x720` BMP generator (`ProceduralWallpaperGenerator.EnsureStyleWallpaperGenerated`) producing waves, satin arcs, planetary horizon rims, dot matrices, and tonal glow backdrops with zero third-party imaging packages.
- **Bento Overview & Windows System Controls (`BentoOverviewBuilder`, `MasterAudioAndBrightnessService`, `SystemMaintenanceActions`, `WingetUpdateProbeService`):**
  - Upgraded `ShellPopupKind.Overview` to a 3-column Bento dashboard (Profile & App Shortcuts rail; Flip Clock, Weather Card, Dual Vertical WASAPI Volume / DDC-CI Brightness Pill Sliders, Organic Waveform Media Card, Links Row; 2x3 Quick Actions Grid for Look Style / Recycle Bin / Clean Memory / Night Light / Temp Size / App Updates, Segmented LED Telemetry `CPU`/`RAM`/`DISK`, and `UP NEXT`).
  - Added real `winget list --upgrade-available` probe (`WingetUpdateProbeService`) powering the Dynamic Island **Updates** badge and `ShellPopupKind.Updates` selective package update drawer.
- **Dynamic Island 2.0 & OSD Enhancements (`DynamicIslandWindow`, `WaveformPathHelper`, `LockKeysAndOsdMonitor`):**
  - Compact pill supports Mic privacy + Updates badge triggers; Expanded `MediaCard` uses `WaveformPathHelper` Bezier filled waveform scrubber alongside `[Fullscreen]` and `[Lyrics]` buttons.
  - Added `IslandModuleId` modules for `Updates`, `Reminders`, `ScreenRecording`, `AdminPrompts`, `LockKeys`, `VolumeBrightnessOsd`, and `Screenshots`.
- **Floating Bottom Dock, `"Search or type a sum"` Launcher & Visual Keymap (`AppDockWindow`, `ShellPopupWindow`, `VisualKeymapControl`):**
  - Added persistent Start/Apps Grid & Search buttons + tinted tiles + active process pips on `AppDockWindow`, launching above-dock `"Search or type a sum"` app search (`WindowsSystemShellActions`) and inline `QuickCalculatorEngine` expression evaluation/copy.
  - Added interactive 5-row ANSI QWERTY `VisualKeymapControl` (`Holding Win`) with click/keypress hotkey rebinding and toggles persisted in `AppSettings.DesktopShell`, embedded in `ProductivityPage` and `ShellPopupKind.Shortcuts`.
- **Low-RAM Runtime & Resource Optimizations (`ProcessMemoryOptimizer`, `ShellThemePalette`, `NavigationService`, `AppServices`, `TopRightBarWindow`, `ProceduralWallpaperGenerator`, `SqliteDatabaseInitializer`):**
  - Configured Workstation GC with `RetainVMGarbageCollection=false`, added synchronous LOH-compacting GC + `EmptyWorkingSet` trimming on startup settle, minimize, and heavy popup close (plus manual **Trim RAM Now** in Settings), deferred `GamingHudWindow` & `winget` subprocess launch to on-demand, cached `ResolvedShellPalette` brushes, stopped idle `TopRightBarWindow` PDH polling, diff-checked `AppDockWindow` running indicators, cleared hidden popup/nav visual trees, capped SQLite cache (`cache_size=-1024`), and streamed 24-bit BMP wallpaper generation (~3.8 KB row buffer). Measured Release `--show-island` Working Set dropped from **186.37 MB** to **16.07 MB** (`20.25 MB` steady idle).
- **Tests (`tests/Phase7.Tests`, `tests/Core.Tests`):**
  - Added coverage for Look theme manifest validation (`12` built-in themes), 24-bit BMP procedural wallpaper generation, winget output parsing & injection guards, Dynamic Island module preservation, safe calculator evaluation, and `ProcessMemoryOptimizer` (`82/82` passing across all 7 suites).

---

## [0.7.0] — Phase 7: Safe OS Apply/Rollback, Optional Adapters, Accessibility, Global Hotkeys & Release Packaging

### Added
- **`src/Platform.Windows` (`net8.0-windows10.0.19041.0`):**
  - `Win32WindowsOsApplyAdapter` & `WindowsPersonalizationService` (`IWindowsPersonalizationService`): Snapshot-backed user-scoped Windows Dark/Light switch (`HKCU\...\Personalize` + `WM_SETTINGCHANGE`), reversible cursor schemes (`SPI_SETCURSORS`), wallpaper rollback, `Restore Windows Defaults`, and real `HKCU\...\Run` startup toggle.
  - `WindowsUserNotificationAdapter` (`IOsNotificationFeedProvider`): Safe `GetCurrentPackageFullName` guard preventing `0x80073D54` unpackaged errors while forwarding Windows toasts when Sparse MSIX identity is registered.
  - `PresentMonFpsProvider` (`IFpsTelemetryProvider`): Out-of-process PresentMon ETW/CSV FPS reader integrated with `GameDetectionService` and `GamingPage` without game injection.
  - `GlobalHotkeyService` (`IGlobalHotkeyService`): Win32 `RegisterHotKey` + `WM_HOTKEY` bindings (`Alt+Space`, `Ctrl+Alt+I`, `Ctrl+Alt+B`).
- **`src/Engine.Extensions` (`net8.0`):**
  - `LanCompanionServer` (`ILanCompanionTransport`): Opt-in TCP companion listener using `HMAC-SHA256` challenge-response tied to `PairedDeviceManager` fingerprints and per-device clipboard/notification consent flags.
  - `LocalUpdateVerifier` (`ILocalUpdateService`): Offline-first SemVer evaluator and SHA-256 release package verifier.
- **Accessibility, UI & Packaging (`src/App.UI`, `packaging/`, `scripts/`):**
  - `AccessibilityAuditHelper`: Enforces `ReduceMotion`, `HighContrastFocusBorders`, `TextScaleFactor`, and `AutomationProperties.Name` auditing.
  - Wired **Apply to Windows** / **Rollback OS** into `ThemeStudioPage` and `MyThemesPage`, real **Startup Run** / **24-Hour Clock** / **Top Shell Bars** / **Text Scale** / **Update Verifier** / **OS Rollback & Defaults** into `SettingsPage`, **Opt-in LAN Listener** into `DeviceHubPage`, and **PresentMon Stream** into `GamingPage`.
  - Added `packaging/Package.appxmanifest`, `scripts/build-release.ps1`, `scripts/install-local.ps1`, `scripts/uninstall-local.ps1`, and `scripts/register-sparse-package.ps1`.
- **Tests (`tests/Phase7.Tests`):**
  - End-to-end integration tests & engine latency benchmarks (`7/7` passing; `76/76` total across all 7 suites).

---

## [Phase 6] — Connected Devices, Extension SDK, Local Marketplace & Documentation

### Added
- **`src/Engine.Extensions` (`net8.0`):**
  - `PairedDeviceManager` (`IPairedDeviceManager`): Local-first device pairing registry persisted atomically under `%LocalAppData%\WinPersonalizationPlaceholder\devices\paired-devices.json`, generating `SHA256:...` pairing fingerprints, enforcing explicit per-device `AllowClipboardSync`, `AllowFileTransfer`, and `AllowNotificationMirror` flags, supporting device revocation, and noting that live Android client transport requires the companion app over local LAN.
  - `SmartDeviceHub` (`ISmartDeviceHub`): Local smart device registry (`devices/smart-devices.json`) with `ISmartDeviceProviderAdapter` abstraction and default `LocalRegistrySmartDeviceAdapter` state management.
  - `LocalPluginManager` (`ILocalPluginManager`, `IPluginHost`): Validates `PluginPackageManifest` JSON schemas, strict SemVer versions, safe plugin IDs (blocking path traversal), and least-privilege `PluginPermissions` boundaries with zero arbitrary code execution; persists manifests under `plugins/installed-plugins.json`.
  - `LocalMarketplaceService` (`IThemeMarketplace`): Offline-first local theme catalog (`IsCloudSyncConfigured == false`) with search/category filtering and strict declarative `ThemeManifest` JSON validation and import (`marketplace/imported-packages.json` + SQLite `IThemeStorage`).
- **WinUI 3 Pages (`src/App.UI/Views/`):**
  - Replaced `DeviceHubPage`: Live Windows Bluetooth peripheral list (`IBluetoothCompanionProvider`), local pairing & explicit permission toggles/revocation, and Smart Device Hub management.
  - Replaced `PluginsPage`: Declarative plugin JSON validator/installer, `PluginPermissions` badge inspection, and enable/disable/uninstall controls.
  - Replaced `MarketplacePage`: Offline local catalog search & category filter, theme preview/apply actions, and local `v1.0.0` theme JSON manifest importer.
- **Tests (`tests/Phase6.Tests`):**
  - `PluginAndDeviceTests.cs`: Unit coverage for SHA-256 device pairing, permission updates, revocation, smart device state toggling/persistence, plugin schema/version/permission validation & code-execution rejection, and offline marketplace search/import.
- **Documentation (`docs/`):**
  - Added `DEVELOPMENT.md`, `INSTALLATION.md`, `USER_GUIDE.md`, `PLUGIN_SDK.md`, `THEME_FORMAT.md`, `CONTRIBUTING.md`, and `CHANGELOG.md`.

---

## [0.1.0-phase1] — Core Application, Foundational Engines & Dynamic Island 2.0

### Added
- **`Core.Contracts` (`net8.0`):** Shared models, enums, interfaces, and `AppMetadata` (`ThemeSchemaVersion = 1.0.0`, `DatabaseSchemaVersion = 3`, `ActivityPipeName = WinPersonalization.ActivityHub`).
- **Three Foundational Engines:**
  - `Engine.Activity`: `UniversalActivityEngine` prioritized event hub + `ActivityBridgeService` + `ActivityPayloadValidator`.
  - `Engine.Theme`: `ThemeEngineService` (50-step `PreviewHistoryStack`, `ThemeManifest` validation, `CapabilityCatalog`) and `ThemeComponentComposer`.
  - `Engine.Automation`: `AutomationEngineService` trigger-condition-action rule engine with SQLite history.
- **`Engine.DynamicIsland` (`net8.0`):** `TimerStopwatchEngine`, `QuickCalculatorEngine` (recursive-descent parser), `FocusModeEngine`, `FileDropZoneService`, and `IslandThemeMapper`.
- **`Infrastructure.Storage` (`net8.0`):** SQLite v3 WAL schema (`SqliteDatabaseInitializer`, `SqliteThemeStorage`, `SqliteDynamicIslandStorage`, `SqliteActivityAndAutomationStorage`), atomic `JsonSettingsStore`, `FileDiagnosticLogger`, and built-in starter themes/presets.
- **`Platform.Windows` (`net8.0-windows10.0.19041.0`):** SMTC media provider, WASAPI audio peak meter & per-app mixer, Windows Bluetooth Classic/BLE companion probe, ConsentStore Mic/Camera privacy watcher, Downloads `FileSystemWatcher`, Win32/PDH system telemetry, `NamedPipeActivityListener`, and `WindowsIntegrationService`.
- **`App.UI` (`net8.0-windows10.0.19041.0`):** Unpackaged WinUI 3 shell with custom title bar, `Mica`/`MicaAlt`/`Acrylic`/`Solid` backdrops, dark/light switching, floating `DynamicIslandWindow`, Studio views, and `Core.Tests` suite.
