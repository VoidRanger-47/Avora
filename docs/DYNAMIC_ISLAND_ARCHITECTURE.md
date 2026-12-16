# Windows Dynamic Island & Smart Desktop Experience

## 1. Overview

The Dynamic Island subsystem is a first-class modular desktop experience tightly integrated with the application's Theme Engine, SQLite storage, and Windows Integration Layer. Rather than running a separate background daemon process, it runs inside the same lightweight process using an event-driven architecture and an isolated, transparent, non-activating WinUI 3 floating window.

---

## 2. Floating Window Architecture (`DynamicIslandWindow`)

| Mechanism | Implementation | Behavior |
|---|---|---|
| **Borderless Chrome** | `OverlappedPresenter.SetBorderAndTitleBar(false, false)` + `IsAlwaysOnTop = true` + `IsShownInSwitchers = false` | Removes title bar/borders and keeps the island hidden from `Alt+Tab`. |
| **True Transparency** | `DwmExtendFrameIntoClientArea(hwnd, MARGINS(-1))` + `CompositionColorBrush(0,0,0,0)` on `ICompositionSupportsSystemBackdrop` + `DWMWA_BORDER_COLOR = DWMWA_COLOR_NONE` | Renders a clean capsule pill floating directly over the desktop without opaque window frame rectangles. |
| **Non-Intrusive Focus** | `WS_EX_TOOLWINDOW \| WS_EX_NOACTIVATE` extended window styles | Displaying, updating, or dismissing activities never steals keyboard focus from games, terminals, or editors. |
| **Multi-Monitor & DPI** | `Microsoft.UI.Windowing.DisplayArea.FindAll()` (`WorkArea`) + `XamlRoot.RasterizationScale` | Positions cleanly on the user's chosen monitor (`Primary`, `Monitor 1..N`) with anchor offsets (`TopCenter`, `TopLeft`, `TopRight`, `BottomCenter`, `Custom`). |
| **Fullscreen / Game Respect** | `SHQueryUserNotificationState` (`QUNS_RUNNING_D3D_FULL_SCREEN`, `QUNS_BUSY`, `QUNS_PRESENTATION_MODE`) + foreground process check | Automatically hides the island during exclusive fullscreen games, presentations, or user-excluded executables. |

---

## 3. Built-In 20 Modules: Capability & API Truthfulness Matrix

| # | Module | Underlying Windows Mechanism | Scope / Limitation |
|---|---|---|---|
| 1 | **Music Player Integration** | `GlobalSystemMediaTransportControlsSessionManager` (WinRT) | **Official API (Real).** Reads title, artist, album art, timeline, and invokes Play/Pause/Next/Prev. Volume depends on endpoint master volume. |
| 2 | **Windows Notification Integration** | `UserNotificationListener` (when Package Identity present) + internal/Developer API `IActivityManager` feed | **Identity-Gated on Win 11.** OS-wide `UserNotificationListener` requires MSIX/Sparse Package identity (`0x80073D54` when unpackaged). Unpackaged builds clearly show this status and process app/Developer API notifications with grouping, privacy redaction, and dismissal. |
| 3 | **Download Progress Monitoring** | `IActivityManager` live activity stream + event-driven `FileSystemWatcher` on user `Downloads` (`*.crdownload`, `*.part`, `*.tmp`) | **Real Event-Driven.** Detects active browser temp downloads without polling; exact byte percentage requires browser extension / Developer API publisher. |
| 4 | **File Transfer Progress** | `IActivityManager` progress stream | **API-Backed.** Windows `IFileOperation` inside `explorer.exe` exposes no public external progress hook; app-initiated or third-party transfers publish exact progress via API. |
| 5 | **App Installation Progress** | `IActivityManager` progress stream | **API-Backed.** Tracks installer/package managers publishing via the Developer Activity API. |
| 6 | **CPU Monitoring** | `kernel32!GetSystemTimes` idle/kernel/user delta | **Official Win32 API (Real).** Evaluated on demand only while telemetry panel/compact metric is active. |
| 7 | **GPU Monitoring** | Windows PDH GPU Engine counter (`pdh.dll`) when supported by WDDM driver | **Best-Effort OS Counter.** Gracefully reports `N/A` if counter category is unavailable on the current adapter/session. |
| 8 | **RAM Monitoring** | `kernel32!GlobalMemoryStatusEx` | **Official Win32 API (Real).** Reports physical memory percent and GB used/total. |
| 9 | **Temperature Monitoring** | WMI `MSAcpi_ThermalZoneTemperature` probe | **Hardware/Firmware-Gated.** Windows lacks a unified Win32 CPU/GPU temperature API (GPU temps require vendor SDKs like NVAPI/ADLX). Reports real ACPI reading when firmware exposes it, or `Unsupported by firmware` honestly. |
| 10 | **Battery Monitoring** | `kernel32!GetSystemPowerStatus` | **Official Win32 API (Real).** Reports percentage, AC/Battery status, and Battery Saver flag. |
| 11 | **Network Speed Monitoring** | `NetworkInterface.GetAllNetworkInterfaces()` `IPv4InterfaceStatistics` delta | **Official .NET/Win32 API (Real).** Computes live Upload and Download throughput (KB/s, MB/s). |
| 12 | **Clipboard History** | `Clipboard.ContentChanged` / Win32 clipboard sequence listener | **Official API (Real).** Stores recent text items in memory with an instant privacy pause toggle; never persists secrets to disk by default. |
| 13 | **Screenshot Shortcuts** | Launches native `ms-screenclip:` Snipping Tool capture URI | **Official Windows Shell URI (Real).** Zero custom hook needed. |
| 14 | **Timer & Stopwatch** | High-precision `Stopwatch` + countdown state machine | **Native In-Process (Real).** Publishes live remaining time to `ActivityManager`. |
| 15 | **Calculator** | Safe recursive-descent math parser (`QuickCalculatorEngine`) | **Native In-Process (Real).** Evaluates expressions safely without dynamic code execution. |
| 16 | **Mic & Camera Privacy Indicators** | `HKCU\...\CapabilityAccessManager\ConsentStore\{microphone,webcam}` (`LastUsedTimeStop == 0`) + `RegNotifyChangeKeyValue` | **Documented Windows Store (Real).** Event-driven registry notification identifies active mic/camera usage and app name. |
| 17 | **Focus Mode** | `FocusModeEngine` + `ActivityManager` suppression policy | **Native Policy Engine (Real).** Suppresses non-critical notifications while keeping Focus Timer and Privacy indicators active. |
| 18 | **Quick App Launcher** | Safe allowlisted process/URI launcher | **Official Shell/Process API (Real).** |
| 19 | **Audio Visualizer** | WASAPI `IMMDeviceEnumerator` -> `IAudioMeterInformation::GetPeakValue` | **Official COM/WASAPI (Real).** Drives real-time equalizer bars only while audio is actively playing (`0` idle CPU when silent/paused). |
| 20 | **Custom User Shortcuts** | SQLite-persisted `CustomShortcutItem` definitions | **Native Persisted Data (Real).** Validated file paths, folders, or `https://` URIs. |

---

## 4. Intelligent Activity Prioritization

`ActivityManager` enforces **one active Dynamic Island at a time** (never overlapping windows):
1. **Priority Ranks:** `Critical` (Privacy Mic/Cam, Timer Alert) > `High` (Priority Notification) > `BackgroundProgress` (Downloads, Transfers, Installs) > `Media` (Now Playing) > `Ambient` (Telemetry / Idle).
2. **Simultaneous Events:** Secondary active events appear as compact switcher chips inside the pill/expanded header so the user can flip between e.g. Music and an active Download without losing either.
3. **Zero Idle Polling:** Telemetry and WASAPI visualizer timers automatically suspend whenever the island is hidden, collapsed without active metrics, or suppressed by fullscreen mode.
