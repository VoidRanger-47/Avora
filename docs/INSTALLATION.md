# Installation & Environment Guide

## 1. System Requirements

- **Operating System:**
  - **Recommended:** Windows 11 (Build `22000` or newer) for native `Mica` / `Mica Alt` backdrops and `DwmSetWindowAttribute` rounded corners.
  - **Minimum Supported:** Windows 10 version 2004 (Build `19041`, `TargetPlatformMinVersion 10.0.17763.0`). Mica gracefully falls back to solid/acrylic surfaces on Windows 10.
- **Architecture:** `x64` (`win-x64`) or `ARM64` (`win-arm64`).
- **Privileges:** Standard user account only. Administrator elevation is **never** required or requested.

---

## 2. Packaging Model (Unpackaged Self-Contained)

`src/App.UI/App.UI.csproj` builds as an **unpackaged, self-contained Windows App SDK 1.7** executable:

- `<WindowsPackageType>None</WindowsPackageType>`
- `<WindowsAppSDKSelfContained>true</WindowsAppSDKSelfContained>`

This bundles the Windows App Runtime locally with the application binaries, removing MSIX sideloading certificates and manual `Bootstrap.Initialize` steps during development.

### Building a Release Package & Local Install

```powershell
# Build Release, run all unit tests (Core.Tests .. Phase7.Tests), zip binaries, and generate SHA-256 release-manifest.json
powershell -ExecutionPolicy Bypass -File scripts\build-release.ps1

# Install into %LocalAppData%\Programs\WinPersonalizationPlaceholder\ + Start Menu shortcut (zero admin required)
powershell -ExecutionPolicy Bypass -File scripts\install-local.ps1 -ShowIslandOnLaunch
```

Or build directly in Debug/Release from source:

```powershell
# From repository root
dotnet build src/App.UI/App.UI.csproj -c Release -r win-x64
```

Output binaries are placed under:
`src/App.UI/bin/Release/net8.0-windows10.0.19041.0/win-x64/` (or `artifacts/release/win-x64/` via `build-release.ps1`).

Launch directly via `WinPersonalization.App.exe` (append `--show-island` to display the 3-pill Top Shell + Dynamic Island on startup, or `--expand-island` to launch expanded).

### Optional: Sparse MSIX Package Identity (`UserNotificationListener`)

To enable Windows OS toast forwarding via `UserNotificationListener` without sandboxing user files, inspect `packaging/Package.appxmanifest` and register Sparse MSIX identity (requires Windows Developer Mode or a trusted sparse MSIX signature):

```powershell
powershell -ExecutionPolicy Bypass -File scripts\register-sparse-package.ps1
```

---

## 3. Local Data & Storage Locations

All user state stays strictly offline under `%LocalAppData%\WinPersonalizationPlaceholder\`:

| Path | Contents |
|---|---|
| `config.json` (+ `.bak`) | Application appearance, backdrop, performance, accessibility, and integration settings |
| `workspace.db` | SQLite database (`themes`, `profiles`, `rollback_snapshots`, `audit_log`, `island_presets`, `custom_shortcuts`, `activity_history`, `automation_rules`, `automation_history`) |
| `logs/app-YYYYMMDD.log` | Daily structured diagnostic logs |
| `devices/paired-devices.json` | Local LAN paired device registry with SHA-256 pairing fingerprints and per-device permission flags |
| `devices/smart-devices.json` | Local smart device registry and adapter state |
| `plugins/installed-plugins.json` | Validated declarative `PluginPackageManifest` entries and enablement flags |
| `marketplace/imported-packages.json` | User-imported declarative `ThemeManifest` packages |

---

## 4. Platform Capability Notes (Unpackaged vs. Package Identity)

- **Works Unpackaged:** SMTC media playback controls, WASAPI audio peak meter & per-app volume mixer, Bluetooth Classic/BLE connected peripheral enumeration, ConsentStore Mic/Camera privacy indicator, Downloads `FileSystemWatcher`, Win32 CPU/RAM/Battery/Network telemetry, PDH GPU counter (driver-dependent), Named-Pipe IPC (`\\.\pipe\WinPersonalization.ActivityHub`), and local JSON/SQLite storage.
- **Requires Sparse MSIX / Package Identity:** Windows OS-wide `UserNotificationListener` returns `0x80073D54` when running without package identity. The app surfaces this status honestly and processes in-app and Named-Pipe `DeveloperActivityPayload` notifications regardless.
- **Hardware/Driver Dependent:** Bluetooth Classic battery percentage depends on vendor drivers; ACPI thermal readings depend on motherboard/firmware `MSAcpi_ThermalZoneTemperature`.

---

## 5. Uninstallation

Run the uninstaller script (removes installed binaries, clears per-user `HKCU\...\Run` entry, removes the Start Menu shortcut, and optionally removes `%LocalAppData%\WinPersonalizationPlaceholder\` with `-PurgeUserData`):

```powershell
powershell -ExecutionPolicy Bypass -File scripts\uninstall-local.ps1
# Or remove user settings, themes, and SQLite databases too:
powershell -ExecutionPolicy Bypass -File scripts\uninstall-local.ps1 -PurgeUserData
```

Manual uninstallation is equally clean because the application never modifies system binaries or `HKLM` keys:
1. Close `WinPersonalization.App.exe`.
2. Delete the build/install folder (`%LocalAppData%\Programs\WinPersonalizationPlaceholder\`).
3. Optionally remove `%LocalAppData%\WinPersonalizationPlaceholder\` to delete all local settings, themes, paired devices, plugins, and SQLite databases.
