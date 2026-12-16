# System Architecture (Phase 0 & Three Foundational Engines)

> **Placeholder Naming:** All assemblies and namespaces use `WinPersonalization.*` temporarily until a final product name is chosen.

## 1. Repository Analysis Summary

### Existing Reusable Assets Inspected
- **Persistence:** `JsonSettingsStore` (atomic temp-swap + `.bak` recovery) and `SqliteDatabaseInitializer` / `SqliteThemeStorage` / `SqliteDynamicIslandStorage`.
- **WinUI 3 Shell:** Unpackaged self-contained Windows App SDK 1.7 shell (`MicaBackdrop`, custom `AppWindow.TitleBar`, `NavigationView`, `DesignTokens.xaml` light/dark dictionaries).
- **Dynamic Island Window:** Borderless transparent WinUI 3 floating capsule (`TransparentIslandBackdrop`, `DwmExtendFrameIntoClientArea`, `WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE`, multi-monitor `DisplayArea.WorkArea`).
- **Windows Providers:** SMTC media session, WASAPI peak meter, ConsentStore privacy watcher, Downloads `FileSystemWatcher`, `SHQueryUserNotificationState` fullscreen detector.

### Bottlenecks & Architectural Limitations Identified
1. **Isolated Activity Manager:** `ActivityManager` previously lived inside `Engine.DynamicIsland`, preventing Activity Hub, Notification Center, and future Widgets from consuming one unified event stream.
2. **Missing Automation Pillar:** No centralized `AutomationEngine` existed to coordinate triggers, conditions, and actions across themes, modes, and activities.
3. **Component Composition Unused:** `ICustomizationEngine` had no implementation to mix colors, typography, window geometry, and Dynamic Island presets across themes.
4. **PDH Query Churn & Duplicate Sampling Risk:** Telemetry sampled PDH queries per tick instead of reusing persistent query handles inside a shared subscriber-counted monitor.
5. **Dynamic Island 2.0 Gaps:** Missing per-app WASAPI volume mixer, Bluetooth companion battery reader, drag-and-drop File Drop Zone, Activity History, and offline Named-Pipe IPC for coding agents/builds.

---

## 2. Three-Foundational-Engines Architecture

```text
           WINDOWS APIs (SMTC, WASAPI, Bluetooth, ConsentStore, Win32)
           LOCAL IPC (Named Pipe \\.\pipe\WinPersonalization.ActivityHub)
                                      │
         ┌────────────────────────────┼────────────────────────────┐
         ▼                            ▼                            ▼
┌─────────────────────┐    ┌─────────────────────┐    ┌─────────────────────┐
│  UNIVERSAL ACTIVITY │◄──►│   DESKTOP AUTOMATION│◄──►│   UNIVERSAL THEME   │
│       ENGINE        │    │       ENGINE        │    │       ENGINE        │
│ (Engine.Activity)   │    │ (Engine.Automation) │    │   (Engine.Theme)    │
└─────────┬───────────┘    └──────────┬──────────┘    └──────────┬──────────┘
          │                           │                          │
          └───────────────┬───────────┴──────────────┬───────────┘
                          ▼                          ▼
              ┌───────────────────────┐  ┌───────────────────────┐
              │    DYNAMIC ISLAND     │  │  ACTIVITY HUB / UI    │
              │  (Engine.DynamicIsland│  │  (Theme Studio,       │
              │  + Floating Window)   │  │   Mixer, Composer)    │
              └───────────────────────┘  └───────────────────────┘
```

### Assembly Modularity (`src/`)
| Project | Target | Responsibility |
|---|---|---|
| `Core.Contracts` | `net8.0` | All module interfaces, DTOs, schemas, capabilities |
| `Engine.Activity` | `net8.0` | Universal Activity Bus, prioritization, grouping, filtering, rules, history |
| `Engine.Theme` | `net8.0` | Theme validation, Undo/Redo stack, `ThemeComponentComposer` interoperability |
| `Engine.Automation` | `net8.0` | Trigger-condition-action automation engine + execution audit log |
| `Engine.DynamicIsland` | `net8.0` | Dynamic Island state, Timer/Stopwatch, Calculator, Focus coordinator, Theme mapper |
| `Infrastructure.Storage` | `net8.0` | SQLite (`v3` schema) + atomic JSON settings + diagnostic file logger |
| `Platform.Windows` | `net8.0-windows10.0.19041.0` | SMTC, WASAPI meter + per-app mixer, Bluetooth, ConsentStore, Telemetry Hub, Named-Pipe IPC |
| `App.UI` | `net8.0-windows10.0.19041.0` | WinUI 3 main shell, floating `DynamicIslandWindow`, Studio & Hub views |

---

## 3. Core Decisions & Trade-Offs

1. **Single Process + Isolated Transparent Window vs Multi-Process Daemons:** Keeping Dynamic Island inside the main WinUI 3 process (with optional background suspension when idle) eliminates IPC serialization latency, cuts duplicate memory overhead (~100 MB saved per avoided .NET host), and maintains strict UI-thread isolation via `DispatcherQueue`.
2. **Named Pipe IPC (`\\.\pipe\WinPersonalization.ActivityHub`) vs Local HTTP Server:** Named pipes require zero open TCP ports, inherit Windows user-session ACL security (`PipeDirection.In`, `CurrentUserOnly`), work 100% offline, and allow Claude Code / Codex / MSBuild hooks to stream events directly.
3. **Honest API Boundaries:** Unpackaged execution cannot call `UserNotificationListener` (`0x80073D54`) or read undocumented GPU vendor thermals without vendor SDKs. Both limitations are surfaced explicitly in the UI and documented with Sparse MSIX / SDK upgrade paths.
