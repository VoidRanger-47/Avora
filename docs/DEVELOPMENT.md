# Development Guide

> **Temporary Placeholder Notice:** Assemblies, namespaces, and local storage currently use `WinPersonalization.*` / `WinPersonalizationPlaceholder` (`AppMetadata`) until a permanent product name is chosen.

## 1. Prerequisites & Toolchain

- **OS:** Windows 10 (build `19041+`) or Windows 11 (build `22000+` recommended for Mica and DWM window corner attributes)
- **SDK:** `.NET 8 SDK` (`8.0.x`; verified locally with `8.0.428`)
- **UI Platform:** Windows App SDK `1.7.260224002` & Windows SDK BuildTools `10.0.26100.1742`
- **Shared Compiler Settings (`Directory.Build.props`):**
  - `LangVersion`: `12.0`
  - `Nullable`: `enable`
  - `ImplicitUsings`: `enable`
  - `Deterministic`: `true`

---

## 2. Solution & Assembly Topology

Core engines and storage target pure `net8.0` so they remain testable without WinUI or Win32 host dependencies:

| Project | Target Framework | Responsibility |
|---|---|---|
| `src/Core.Contracts` | `net8.0` | Interfaces, models, enums, and `AppMetadata` constants |
| `src/Engine.Activity` | `net8.0` | `UniversalActivityEngine`, `ActivityBridgeService`, `ActivityPayloadValidator` |
| `src/Engine.Theme` | `net8.0` | `ThemeEngineService`, `ThemeComponentComposer`, `PreviewHistoryStack`, `CapabilityCatalog` |
| `src/Engine.Automation` | `net8.0` | `AutomationEngineService` trigger-condition-action evaluator |
| `src/Engine.DynamicIsland` | `net8.0` | `TimerStopwatchEngine`, `QuickCalculatorEngine`, `FocusModeEngine`, `FileDropZoneService`, `IslandThemeMapper` |
| `src/Engine.Extensions` | `net8.0` | `PairedDeviceManager`, `SmartDeviceHub`, `LocalPluginManager`, `LocalMarketplaceService` |
| `src/Infrastructure.Storage` | `net8.0` | SQLite v3 (`Microsoft.Data.Sqlite`), `JsonSettingsStore`, `FileDiagnosticLogger`, built-in seeds |
| `src/Platform.Windows` | `net8.0-windows10.0.19041.0` | WinRT/Win32/WASAPI/COM/Bluetooth/PDH/IPC providers |
| `src/App.UI` | `net8.0-windows10.0.19041.0` | Unpackaged self-contained WinUI 3 shell, floating `DynamicIslandWindow`, `AppServices`, Views & ViewModels |
| `tests/Core.Tests` | `net8.0` | xUnit tests for activity, theme, automation, Dynamic Island, and SQLite/JSON persistence |
| `tests/Phase6.Tests` | `net8.0` | xUnit tests for device pairing, smart device hub, plugin validation, and local marketplace |

---

## 3. Build, Restore & Test Commands

### Offline NuGet Restore (when packages are cached locally)

```powershell
dotnet restore src/Engine.Extensions/Engine.Extensions.csproj --source C:\Users\kbven\.nuget\packages
dotnet restore tests/Phase6.Tests/Phase6.Tests.csproj --source C:\Users\kbven\.nuget\packages
```

### Run Unit Tests

```powershell
dotnet test tests/Core.Tests/Core.Tests.csproj --no-restore
dotnet test tests/Phase6.Tests/Phase6.Tests.csproj --no-restore
```

### Build & Launch the WinUI 3 Application

```powershell
# Build unpackaged self-contained x64 binary
dotnet build src/App.UI/App.UI.csproj -c Debug -r win-x64 --no-restore

# Launch main Studio window
dotnet run --project src/App.UI/App.UI.csproj -c Debug -r win-x64

# Launch with floating Dynamic Island shown immediately
dotnet run --project src/App.UI/App.UI.csproj -c Debug -r win-x64 -- --show-island
```

---

## 4. Service Registration & Persistence Conventions

- **Service Composition (`src/App.UI/AppServices.cs`):**
  - Core engines are exposed as properties on `AppServices` (`ActivityEngine`, `ThemeEngine`, `ThemeComposer`, `AutomationEngine`, `DynamicIslandService`).
  - Phase services are registered via `RegisterPhaseService<T>(instance)` and resolved in WinUI pages via `App.Services.ResolvePhaseService<T>()`.
- **Atomic JSON Persistence:**
  - Settings (`config.json`), paired devices (`devices/paired-devices.json`), smart devices (`devices/smart-devices.json`), plugins (`plugins/installed-plugins.json`), and imported marketplace themes (`marketplace/imported-packages.json`) write to a `.tmp` file, back up the prior file to `.bak`, and atomically `File.Move(..., overwrite: true)` under a `SemaphoreSlim`.
- **SQLite WAL Persistence (`workspace.db`):**
  - Uses `PRAGMA journal_mode=WAL; PRAGMA foreign_keys=ON;` with schema version `3` (`AppMetadata.DatabaseSchemaVersion`).
