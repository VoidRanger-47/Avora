# Development Roadmap (Phases 0–9)

## Status Legend
- **Completed:** Implemented, integrated, tested, and verified in this repository.
- **In Progress / Foundation:** Contracts and core foundation in place; full user-facing workflows expanding per phase.
- **Planned:** Scheduled for upcoming incremental phase.

---

## Phase 0 — Repository Analysis & Unified Architecture (**Completed**)
- Inspected existing directory layout, dependencies, Windows API boundaries, and performance bottlenecks.
- Designed the Three-Foundational-Engines architecture (`Engine.Activity`, `Engine.Theme`, `Engine.Automation`).

## Phase 1 — Core Application, Universal Activity Engine & Dynamic Island 2.0 (**Completed / Active**)
- WinUI 3 shell with custom title bar, live `Mica` / `Mica Alt` / `Acrylic` / `Solid` backdrops, dark/light themes, accessibility preferences.
- **Universal Activity Engine (`Engine.Activity`)**: Unified event bus across 13 activity types (Media, Downloads, File Transfers, Notifications, Meetings, Installs, Coding Agents, Builds, Tests, Deployments, Bluetooth, Gaming, Custom) + SQLite `activity_history` + Named-Pipe IPC (`WinPersonalization.ActivityHub`).
- **Dynamic Island 2.0**: Transparent borderless floating window with Compact/Expanded morphing, SMTC Media + WASAPI Visualizer, Per-App Volume Mixer (`ISimpleAudioVolume`), Bluetooth Companion & battery probe, Drag-and-Drop File Drop Zone, Mic/Cam Privacy indicator, Timer/Stopwatch, Calculator, Clipboard History, Screenshot & Custom Shortcuts.
- **Unified Theme Engine & Component Composer**: `ThemeManifest v1.0.0`, 50-step Undo/Redo Studio, and `ThemeComponentComposer` mix-and-match across themes.
- **Automation Engine Foundation**: Trigger-condition-action evaluator + SQLite `automation_rules` & execution history.

## Phase 2 — Productivity System (**Completed**)
- Universal Command Palette search & command execution, Rich Clipboard & Search, Floating Quick Notes (`QuickNotesService`), Workspace Manager, and customizable Floating Application Dock (`AppDockWindow`).

## Phase 3 — Complete Customization (**Completed**)
- Dynamic time/battery theme rules (`DynamicThemeScheduler`), Standalone Floating Desktop Widgets (`DesktopWidgetWindow`), Static/Solid Wallpaper switching + playlists via Win32 `SystemParametersInfoW` (`WindowsWallpaperService`), and validated `.json` theme import/export (`ThemeArchiveService`). Note: Video/Shader wallpapers remain explicitly gated until a dedicated composition renderer is added.

## Phase 4 — Desktop Modes & Layout Studio (**Completed**)
- Productivity, Gaming, Developer, Minimal, Creative, Entertainment, Night modes + unlimited custom modes + automatic process/time evaluation (`DesktopModeEngine`).
- Safe non-shell Win32 Window Layout tiling (`WindowLayoutManager`) and full JSON Snapshot backup/restore (`DesktopSnapshotService`).

## Phase 5 — Gaming & Developer Ecosystem (**Completed**)
- Non-injecting foreground game profile matching & automatic exit rollback (`GameDetectionService`), lightweight Floating Telemetry HUD (`GamingHudWindow`, explicitly noting optional DXGI/ETW requirement for FPS and firmware/vendor SDKs for thermals), Coding-Agent Session Tracker (`DeveloperCompanionService`), and offline read-only local Git repository inspector.

## Phase 6 — Connected Devices, Local Marketplace & Declarative Plugins (**Completed**)
- Explicit-pairing local LAN Device Registry with SHA-256 fingerprints (`PairedDeviceManager`), local Smart Device Hub (`SmartDeviceHub`), offline local Theme Catalog (`LocalMarketplaceService`), and least-privilege JSON Plugin Manifest Registry (`LocalPluginManager`). Note: Live remote Android transport and online cloud catalogs require external companion/cloud endpoints not bundled by default.

## Phase 7 — Release Engineering, Safe OS Integration, Native Adapters & Packaging (**Completed**)
- **Snapshot-Backed Windows Apply & Startup (`Platform.Windows`, `ThemeStudio`, `MyThemes`, `Settings`):** Reversible `HKCU\...\Themes\Personalize` Light/Dark apply, `HKCU\Control Panel\Cursors` scheme switching, wallpaper application with lossless SQLite `rollback_snapshots` restore (`Rollback OS` / `Restore Windows Defaults`), and per-user `HKCU\...\Run` startup registration.
- **Optional Native & LAN Companion Adapters:** Unpackaged-safe `WindowsUserNotificationAdapter` (`GetCurrentPackageFullName` check avoiding `0x80073D54` + Sparse MSIX `packaging/Package.appxmanifest` template), out-of-process `PresentMonFpsProvider` CSV/ETW FPS adapter (`GamingPage` & `GamingHudWindow`), and opt-in `LanCompanionServer` (`HMAC-SHA256` challenge auth bound to `PairedDeviceManager` fingerprints).
- **Accessibility, Global Hotkeys & Top Shell Controls:** Runtime UIA `AutomationProperties` audit (`AUDIT_ACCESSIBILITY`), reduced motion & high-contrast focus enforcement, Studio text scaling slider, `24-hour clock` preference, and `GlobalHotkeyService` (`Alt+Space` Command Palette, `Ctrl+Alt+I` Dynamic Island, `Ctrl+Alt+B` Top Shell bars).
- **Packaging, Installer & Release Verification:** Self-contained Release packaging (`scripts/build-release.ps1` producing `WinPersonalization-win-x64.zip` + SHA-256 `release-manifest.json`), offline `LocalUpdateVerifier`, user-scoped `install-local.ps1` / `uninstall-local.ps1` / `register-sparse-package.ps1`, and `Phase7.Tests` (`7/7` passing with latency benchmarks).
