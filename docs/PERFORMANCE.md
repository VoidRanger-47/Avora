# Performance Engineering & Resource Budget

## Architectural Optimizations Implemented

1. **Shared Single-Sampler Telemetry Hub (`SharedSystemMonitorService`):**
   - Replaces duplicate per-widget/per-window sampling with a single reference-counted monitor.
   - Sampling timer stops completely when active subscriber count reaches `0` (0% idle CPU polling).
2. **Persistent PDH Query Handles:**
   - `WindowsSystemTelemetryProvider` opens PDH query handles once (`GPU Engine` & `Thermal Zone Information`) and disposes them cleanly on shutdown, eliminating handle open/close overhead on every sample.
3. **Event-Driven OS Monitors:**
   - **Media:** `GlobalSystemMediaTransportControlsSessionManager` WinRT events.
   - **Privacy (Mic/Cam):** `RegNotifyChangeKeyValue` kernel wait on `ConsentStore`.
   - **Downloads:** `FileSystemWatcher` on `%USERPROFILE%\Downloads`.
   - **Activity Expiry:** Single one-shot `System.Threading.Timer` scheduled strictly to the nearest upcoming `ExpiresUtc` (`Timeout.Infinite` when no transient activities exist).
4. **Audio Visualizer Backoff:**
   - WASAPI peak-level timer (`140ms`) activates **only** when the Dynamic Island is visible, unsuppressed, and SMTC playback is actively playing.
5. **Reduced-Motion & Lightweight Mode:**
   - Honored via `PerformanceSettings.AnimationQuality` (`Standard`, `Reduced`, `Minimal`) and `AccessibilitySettings.ReduceMotion`.
6. **Low-RAM Runtime & Visual Tree Lifecycle (`ProcessMemoryOptimizer`, Workstation GC, Lazy Surfaces):**
   - `App.UI.csproj` configures Workstation GC (`ServerGarbageCollection=false`, `RetainVMGarbageCollection=false`) so released memory returns promptly to Windows.
   - `ProcessMemoryOptimizer.TrimWorkingSet` performs synchronous Gen2 GC / LOH compaction before `EmptyWorkingSet` after startup, on `MainWindow` minimize, on `DynamicIslandWindow.HideIsland`, and on closing heavy `ShellPopupWindow` overlays (or manually via **Settings -> Trim RAM Now**).
   - `TopRightBarWindow` reads battery status via zero-allocation `GetSystemPowerStatus` on its 20s clock tick instead of holding a continuous `SharedSystemMonitorService` subscription, letting background PDH polling stop cleanly at 0 idle subscribers.
   - `GamingHudWindow` initializes lazily only when an active game requests HUD overlay; `NavigationService` sets `CacheSize = 0` + clears backstack; `ShellPopupWindow.HidePopup` disposes popup visual trees and cached app lists; `AppDockWindow` diffs running-process state before rebuilding tiles; `ProceduralWallpaperGenerator` streams 24-bit BMP rows using a ~3.8 KB Gen0 row buffer instead of a ~2.76 MB LOH array; SQLite limits page cache (`PRAGMA cache_size=-1024; PRAGMA mmap_size=0;`).

## Measured Verification Metrics (Observed in Session)
- **Total Solution Unit Test Execution (`Core.Tests` .. `Phase7.Tests`):** `82/82` passed (`Core.Tests` `17/17`, `Phase2.Tests` `6/6`, `Phase3.Tests` `17/17`, `Phase4.Tests` `7/7`, `Phase5.Tests` `5/5`, `Phase6.Tests` `17/17`, `Phase7.Tests` `13/13`).
- **Event-Driven OSD Additions (`LockKeysAndOsdMonitor`, `ProceduralWallpaperGenerator`, `WingetUpdateProbeService`):**
  - `WingetUpdateProbeService` runs strictly on user demand (`Refresh` / `Updates` badge) when `MinimizeBackgroundActivity` is enabled, avoiding background `winget` subprocess spawns at startup.
  - Procedural style wallpapers (`1280x720` 24-bit BMP) cache on disk under `%LocalAppData%\WinPersonalizationPlaceholder\wallpapers\` and generate via ~3.8 KB row streaming with zero LOH allocation.
- **Accessibility & Live UI Audit (`--audit-pages --show-island`):** `AUDIT_ACCESSIBILITY labeledControls=32 reduceMotion=False`, `AUDIT_PAGES_OK visited=17 islandVisible=True` (`RELEASE_AUDIT_EXIT=0`).
- **Release Working Set (`WinPersonalization.App.exe --show-island` with Top Bars + Dynamic Island + Bottom Dock active):**
  - Before optimization: **186.37 MB Working Set** (`86.67 MB` private, `45` threads)
  - After optimization (`t=6s` active): **16.07 MB Working Set** (`81.68 MB` private, `41` threads)
  - After optimization (`t=9s` steady idle): **20.25 MB Working Set** (`79.51 MB` private, `41` threads)
- **Diagnostics Telemetry:** Live Working Set, Managed Heap, SQLite counts, and active Activity Engine count (plus **Trim RAM Now**) are exposed live on `Settings` and `Activity Hub`.
