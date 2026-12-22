# Avora — Windows Desktop Personalization & Dynamic Island Ecosystem

An offline-first, privacy-first, modular Windows 11 desktop experience platform built with **C#**, **.NET 8**, **WinUI 3 (Windows App SDK 1.7)**, **WASAPI / WinRT / Win32**, **SQLite (`v3`)**, and **versioned JSON configurations**.

---

## Core Architecture: Three Foundational Engines

1. **Universal Activity Engine (`Engine.Activity`)**: Single event-driven desktop activity hub supporting Media, Downloads, File Transfers, Notifications, Meetings, Installs, Coding Agents, Builds, Tests, Deployments, Bluetooth, and Gaming—feeding Dynamic Island 2.0, Activity Hub, and SQLite history simultaneously, plus offline user-scoped Named-Pipe IPC (`\\.\pipe\WinPersonalization.ActivityHub`).
2. **Universal Theme Engine & Component Composer (`Engine.Theme`)**: Structured `v1.0.0` JSON themes, 50-step Undo/Redo visual editor, live desktop preview with Real vs Simulated API tags, and `ThemeComponentComposer` interoperability across independent theme components.
3. **Desktop Automation Engine (`Engine.Automation`)**: Local trigger-condition-action automation rules persisted in SQLite with execution history and explicit safety guardrails.

---

## Implemented Modules (Phases 0–7)
- **WinUI 3 Application Shell, Look Styles & Floating Dock (`App.UI`)**: Custom `AppWindow.TitleBar`, `Mica` / `Mica Alt` / `Acrylic` / `Solid` backdrops, 7 unified **Look Styles** (`Warm Stone`, `Matte`, `Glass`, `Windows 11`, `Neo`, `Monochrome`, `Forest Amber`) with offline 24-bit BMP procedural wallpaper generator, global hotkeys (`Alt+Space`, `Ctrl+Alt+I`, `Ctrl+Alt+B`), floating `TopLeftBarWindow` & `TopRightBarWindow`, **3-Column Bento Overview** (Flip Clock, Weather, WASAPI Volume & DDC/CI Brightness pill sliders, Waveform Media Card, System Quick Actions, Segmented LED Telemetry, Winget Updates drawer), anchored **`AppDockWindow`** with **`"Search or type a sum"`** Start Launcher, and interactive **`VisualKeymapControl`** QWERTY shortcut mapper.
- **Dynamic Island 2.0 (`FloatingIsland/DynamicIslandWindow`)**: Transparent borderless always-on-top capsule (`WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE`) with Compact dual-status pill (`Updates` badge + Mic privacy), Expanded organic Bezier waveform `MediaCard`, 5-tab Expanded Hub (`Now / Live`, `Audio`, `Drop`, `Vitals`, `Quick`), SMTC media + WASAPI visualizer, per-app volume mixer (`ISimpleAudioVolume`), Bluetooth companion, Lock Keys & Volume OSD monitor, drag-and-drop File Drop Zone, Timer/Stopwatch, Calculator, Clipboard History, Quick Shortcuts, and click-outside collapse.
- **Safe Windows OS Apply & Rollback (`Platform.Windows`, `Views/ThemeStudioPage`, `Views/SettingsPage`)**: Snapshot-backed user-scoped Light/Dark mode, reversible cursor schemes, static wallpaper switching, `Rollback OS` / `Restore Windows Defaults`, and `HKCU\...\Run` startup registration.
- **Productivity System (`Engine.Productivity`, `FloatingDock/AppDockWindow`, `Views/ProductivityPage`)**: Universal Command Palette search/execute, Quick Notes with autosave, Workspaces, and floating Application Dock.
- **Widgets, Wallpapers & Theme Archives (`Engine.Customization`, `FloatingWidgets/DesktopWidgetWindow`, `Views/WidgetsPage`, `Views/WallpapersPage`)**: Modular draggable desktop widgets, static/solid desktop wallpaper switching via `SystemParametersInfoW` + playlists, Dynamic Theme time/battery scheduler, and validated declarative `.json` theme import/export.
- **Desktop Modes & Layout Studio (`Engine.Modes`, `Views/DesktopModesPage`)**: 7 built-in & custom modes (Productivity, Gaming, Developer, Minimal, Creative, Entertainment, Night), Win32 user window tiling across work areas, and versioned JSON configuration snapshots with rollback.
- **Gaming & Developer Ecosystem (`Engine.Ecosystem`, `FloatingHud/GamingHudWindow`, `Views/GamingPage`, `Views/DeveloperPage`)**: Non-injecting foreground game session detector + rollback, optional floating telemetry HUD & out-of-process PresentMon CSV/ETW FPS adapter (`IFpsTelemetryProvider`), coding-agent session tracker (`Claude Code`, `Codex`, builds), and read-only local Git repository inspector.
- **Connected Devices, Local Marketplace, LAN Companion & Declarative Plugins (`Engine.Extensions`, `Views/DeviceHubPage`, `Views/MarketplacePage`, `Views/PluginsPage`)**: Explicit LAN pairing registry with SHA-256 fingerprints, opt-in HMAC-SHA256 `LanCompanionServer`, smart device hub, offline-first local package catalog, least-privilege JSON plugin manifest validator, and SHA-256 `LocalUpdateVerifier`.
- **Activity Hub & Automation Studio (`Views/ActivityHubPage`, `Views/AutomationPage`, `Views/CustomizePage`)**: Centralized live activity feed, SQLite history, component-level theme mixing, and safe rule testing.
- **Packaging & Scripts (`packaging/`, `scripts/`)**: Unpackaged self-contained Release builder (`scripts/build-release.ps1` + SHA-256 `release-manifest.json`), local user installer/uninstaller (`install-local.ps1` / `uninstall-local.ps1`), and optional Sparse MSIX identity manifest (`packaging/Package.appxmanifest` for `UserNotificationListener`).
- **Documentation (`docs/`)**: See [ARCHITECTURE.md](docs/ARCHITECTURE.md), [ROADMAP.md](docs/ROADMAP.md), [MODULES.md](docs/MODULES.md), [DYNAMIC_ISLAND_ARCHITECTURE.md](docs/DYNAMIC_ISLAND_ARCHITECTURE.md), [DEVELOPER_ACTIVITY_API.md](docs/DEVELOPER_ACTIVITY_API.md), [PLUGIN_SDK.md](docs/PLUGIN_SDK.md), [USER_GUIDE.md](docs/USER_GUIDE.md), [INSTALLATION.md](docs/INSTALLATION.md), [SECURITY.md](docs/SECURITY.md), and [PERFORMANCE.md](docs/PERFORMANCE.md).

---

## Build, Test, Package & Run

```powershell
# Run all solution unit test suites (82 tests across 7 projects)
dotnet test tests/Core.Tests/Core.Tests.csproj --no-restore
dotnet test tests/Phase2.Tests/Phase2.Tests.csproj --no-restore
dotnet test tests/Phase3.Tests/Phase3.Tests.csproj --no-restore
dotnet test tests/Phase4.Tests/Phase4.Tests.csproj --no-restore
dotnet test tests/Phase5.Tests/Phase5.Tests.csproj --no-restore
dotnet test tests/Phase6.Tests/Phase6.Tests.csproj --no-restore
dotnet test tests/Phase7.Tests/Phase7.Tests.csproj --no-restore

# Build unpackaged self-contained Release package + SHA-256 release-manifest.json
powershell -ExecutionPolicy Bypass -File scripts/build-release.ps1

# Launch app (append --show-island to show floating Top Shell + Dynamic Island on start)
dotnet run --project src/App.UI/App.UI.csproj -c Debug -r win-x64 -- --show-island
```
