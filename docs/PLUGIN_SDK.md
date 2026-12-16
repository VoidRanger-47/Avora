# Extension & Plugin SDK Specification (`v1.0.0`)

## 1. Design & Security Philosophy

The extension model is strictly **declarative and least-privilege**:

- **Zero Arbitrary Code Execution:** Plugin manifests (`PluginPackageManifest`) are pure JSON data files parsed via `System.Text.Json`. Plugins cannot bundle DLL paths, reflection `$type` annotations, shell commands, or executable scripts.
- **Fail-Closed Defaults:** Installing a manifest via `ILocalPluginManager.InstallLocalManifestAsync` always resets `IsEnabled = false` and `IsVerifiedLocalPackage = false` regardless of JSON payload values. Users must explicitly review permission badges and enable the plugin.
- **Scoped Capability Enforcement:** Runtime components query `IPluginHost.HasPermission(pluginId, permission)` before granting access to any subsystem.

---

## 2. `PluginPackageManifest` JSON Schema

```json
{
  "schemaVersion": "1.0.0",
  "pluginId": "com.example.focus-pomodoro-card",
  "name": "Focus Pomodoro Widget",
  "version": "1.0.0",
  "author": "Extension Author",
  "description": "Declarative focus timer widget configuration.",
  "minAppVersion": "0.1.0",
  "requestedPermissions": "ReadSystemState, ProvideDesktopWidget"
}
```

### Field Reference & Validation Rules (`LocalPluginManager`)

| Field | Required | Rules |
|---|---|---|
| `schemaVersion` | Yes | Strict `MAJOR.MINOR.PATCH` SemVer starting with `1.` (e.g., `1.0.0`). |
| `pluginId` | Yes | `3–64` characters matching `^[a-zA-Z0-9]+([._-][a-zA-Z0-9]+)*$`. Path traversal (`..`, `/`, `\`) is rejected. |
| `name` | Yes | `2–80` characters; forbidden script schemes (`javascript:`, `vbscript:`, `powershell:`, `cmd:`, `mshta:`) and control chars rejected. |
| `version` | Yes | SemVer with optional pre-release suffix (`^\d+\.\d+\.\d+(-[a-zA-Z0-9.-]{1,32})?$`). |
| `author` | Yes | `1–80` safe characters. |
| `description` | No | Maximum `400` safe characters. |
| `minAppVersion` | Yes | Valid SemVer (`<= 1.0.0` for current host compatibility). |
| `requestedPermissions` | Yes | Defined `PluginPermissions` flag enum (string flags or integer bitmask). Undefined bits are rejected. |

**Forbidden JSON Property Names:** Any object containing `$type`, `assembly`, `assemblyPath`, `dll`, `executable`, `entryPoint`, `script`, `command`, `powershell`, or `eval` (case-insensitive) at any depth is immediately rejected. Maximum manifest payload size is `65,536` bytes.

---

## 3. Permission Flags (`PluginPermissions`)

```csharp
[Flags]
public enum PluginPermissions
{
    None = 0,
    ReadSystemState = 1 << 0,
    ProvideThemeComponents = 1 << 1,
    ProvideDesktopWidget = 1 << 2,
    ProvideWallpaperRenderer = 1 << 3,
    OptionalWindowsIntegration = 1 << 4
}
```

| Flag | Bit | Scope & Boundary |
|---|---|---|
| `None` | `0` | Metadata-only package; zero host capability access. |
| `ReadSystemState` | `1` | Read-only access to shared telemetry snapshots / active theme metadata. |
| `ProvideThemeComponents` | `2` | Contribute declarative color, typography, or layout component presets. |
| `ProvideDesktopWidget` | `4` | Declare a sandboxed widget descriptor for the widget surface. |
| `ProvideWallpaperRenderer` | `8` | Declare static/media wallpaper package parameters. |
| `OptionalWindowsIntegration` | `16` | **Restricted:** Blocked by default least-privilege policy unless `IntegrationSettings.AllowExperimentalShellPlugins` (or explicit host opt-in) is enabled. |

---

## 4. Core Interfaces (`Core.Contracts` & `Engine.Extensions`)

### `ILocalPluginManager`

- `IReadOnlyList<PluginPackageManifest> InstalledPlugins { get; }`
- `Task LoadAsync(CancellationToken cancellationToken = default)`
- `(bool IsValid, string Message) ValidateManifest(PluginPackageManifest manifest)`
- `Task<(bool Success, string Message)> InstallLocalManifestAsync(string jsonManifest, CancellationToken cancellationToken = default)`
- `Task SetPluginEnabledAsync(string pluginId, bool enabled, CancellationToken cancellationToken = default)`
- `Task<bool> UninstallPluginAsync(string pluginId, CancellationToken cancellationToken = default)`

### `IPluginHost`

- `IReadOnlyList<PluginDescriptor> GetDiscoveredPlugins()`
- `bool HasPermission(string pluginId, PluginPermissions permission)` — returns `true` only when the plugin is installed, `IsEnabled == true`, `permission != None`, and `(RequestedPermissions & permission) == permission`.

---

## 5. Streaming Live Activities from External Tools

External developer tools, build scripts, and coding agents do not need to install a plugin manifest to show live progress in Dynamic Island and Activity Hub. Connect to the user-scoped Named Pipe `\\.\pipe\WinPersonalization.ActivityHub` and send single-line JSON matching `DeveloperActivityPayload` as documented in [DEVELOPER_ACTIVITY_API.md](DEVELOPER_ACTIVITY_API.md).
