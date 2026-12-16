# Contributing Guidelines

Thank you for contributing to **Personalization Studio [Placeholder]**. Every change must preserve the project's architecture, API honesty, offline-first privacy, and zero-code-execution guarantees.

---

## 1. Architectural Boundaries

- **Keep `Core.Contracts` Pure:** Only interfaces, immutable records/DTOs, enums, and `AppMetadata` belong in `src/Core.Contracts`. Never add platform or UI dependencies there.
- **Keep Engines Headless (`net8.0`):** `Engine.*` assemblies (`Engine.Activity`, `Engine.Theme`, `Engine.Automation`, `Engine.DynamicIsland`, `Engine.Extensions`, etc.) must target `net8.0` with no WinUI (`Microsoft.UI.Xaml`) or Win32 P/Invoke dependencies.
- **Isolate OS Interop in `Platform.Windows`:** All Win32 P/Invoke, COM interfaces, WinRT APIs, PDH counters, and Registry access live in `src/Platform.Windows`.
- **Keep `App.UI` Thin:** Views and ViewModels resolve services through `AppServices` (or `App.Services.ResolvePhaseService<T>()`) without embedding business logic in XAML code-behind.

---

## 2. Truthfulness & Security Checklist

Before submitting any pull request, verify:

1. **API Scope Honesty:** Every desktop capability surfaced in UI or docs accurately reflects `IntegrationTier` (`OfficialApi`, `RegistryShell`, or `SimulatedOnly`). Never fake cloud sync, hardware thermal sensors, or unsupported Windows shell modifications (never patch `uxtheme.dll` or inject into `explorer.exe`).
2. **Zero Arbitrary Code Execution:** Declarative payloads (`ThemeManifest`, `PluginPackageManifest`, `DeveloperActivityPayload`, `DynamicIslandPreset`) must validate schemas strictly and reject executable/reflection/script properties.
3. **Least-Privilege Defaults:** Newly installed plugins start disabled; newly paired devices start with background sync permissions disabled; Named-Pipe IPC remains `PipeOptions.CurrentUserOnly`.
4. **Atomic Persistence:** JSON config/registry writes must use temp-file + `.bak` swap under synchronization (`SemaphoreSlim`), and SQLite updates must use parameterized queries.
5. **Zero Idle CPU Polling:** Background samplers (telemetry, WASAPI audio meters) must run only when active subscribers require them.

---

## 3. Verification Before Opening a PR

Run the unit test suites and verify the WinUI 3 app compiles cleanly:

```powershell
dotnet test tests/Core.Tests/Core.Tests.csproj --no-restore
dotnet test tests/Phase6.Tests/Phase6.Tests.csproj --no-restore
dotnet build src/App.UI/App.UI.csproj -c Debug -r win-x64 --no-restore
```

All new engine behaviors must include isolated xUnit tests using temporary directories (`Path.GetTempPath()`) and deterministic assertions without modifying user profile directories.
