# WinUI 3 & Windows 11 Customization API Research

This document captures verified platform capabilities, official Windows API constraints, and the engineering boundary between native Windows customization and simulated/optional features.

---

## 1. WinUI 3 & Windows App SDK Capabilities (UI Layer)

Targeting **Windows App SDK 1.7** (`net8.0-windows10.0.19041.0`) with unpackaged self-contained deployment (`<WindowsPackageType>None</WindowsPackageType>`, `<WindowsAppSDKSelfContained>true</WindowsAppSDKSelfContained>`):

| Capability | API / Mechanism | Notes & Gotchas |
|---|---|---|
| **System Backdrops** | `MicaBackdrop` (`Base`, `BaseAlt`), `DesktopAcrylicBackdrop` | Assigned via `Window.SystemBackdrop`. Root XAML surfaces must remain transparent (`Background="Transparent"`) so wallpaper sampling shows through. Guarded via `MicaController.IsSupported()` / `DesktopAcrylicController.IsSupported()`. |
| **Custom Title Bar** | `Window.ExtendsContentIntoTitleBar = true`, `SetTitleBar(element)`, `AppWindow.TitleBar` | Caption button colors (Min/Max/Close) **do not** automatically switch when `RequestedTheme` toggles dynamically; `AppAppearanceService` updates `ButtonForegroundColor`, `ButtonHoverBackgroundColor`, etc. explicitly. Respect `AppWindow.TitleBar.RightInset` so custom header pills never overlap caption buttons. |
| **Shell Navigation** | `NavigationView` + `Frame` | Supports `Left` collapsible pane (`Compact` / `Expanded` / `Minimal`), adaptive thresholds, footer items, and smooth page transitions (`SuppressNavigationTransitionInfo` / `EntranceNavigationTransitionInfo`). |
| **Off-Thread Animations** | `Microsoft.UI.Composition` | Compositor expressions and implicit animations run in `dwm.exe` / compositor thread, keeping UI idle CPU minimal on mid-range hardware. |
| **Runtime Light/Dark Switch** | `FrameworkElement.RequestedTheme` on root shell element | Combined with `ResourceDictionary.ThemeDictionaries` (`Dark` / `Light`) and `AppWindow.TitleBar` sync for instant zero-restart theme switching. |
| **Unpackaged Distribution** | Self-contained `win-x64` output | Bundles Windows App Runtime DLLs locally; eliminates MSIX sideloading friction and manual `Bootstrap.Initialize` calls. |

---

## 2. Windows 11 Customization API Support Matrix

Every desktop personalization capability falls into one of three strict tiers:

### Tier 1 — Official Public Windows APIs (Safe, Supported, Reversible)

| Feature | API / Interface | Capabilities & Limitations |
|---|---|---|
| **Desktop Wallpaper** | `IDesktopWallpaper` COM (`shobjidl_core.h`) & `SystemParametersInfoW(SPI_SETDESKWALLPAPER)` | Multi-monitor aware (`SetWallpaper(monitorID, path)`), supports position modes (`Fill`, `Fit`, `Stretch`, `Tile`, `Center`, `Span`) and slideshow playlists. Official read/write support. Note: on Windows 11, monitoring external wallpaper changes reliably requires watching `HKCU\Control Panel\Desktop\Wallpaper`. |
| **Read Windows Accent & Theme** | `Windows.UI.ViewManagement.UISettings` | Officially reads live `UIColorType.Accent`, `AccentLight1..3`, `AccentDark1..3`, `Background`, `Foreground`, and subscribes to `ColorValuesChanged` events. Read-only. |
| **Per-App Window Chrome** | `DwmSetWindowAttribute` (`dwmapi.dll`) | Supports `DWMWA_USE_IMMERSIVE_DARK_MODE` (20), `DWMWA_WINDOW_CORNER_PREFERENCE` (33), `DWMWA_BORDER_COLOR` (34), `DWMWA_CAPTION_COLOR` (35), `DWMWA_TEXT_COLOR` (36), `DWMWA_SYSTEMBACKDROP_TYPE` (38). **Strictly per-HWND**: affects only windows owned by this application, NOT third-party Windows apps globally. |
| **Mouse Cursors (Session + Scheme)** | `SetSystemCursor`, `SystemParametersInfoW(SPI_SETCURSORS)` | Official API to apply `.cur`/`.ani` cursor resources. `SetSystemCursor` is session-only; persistent scheme switching writes cursor paths under `HKCU\Control Panel\Cursors` and broadcasts `SPI_SETCURSORS` with `SPIF_UPDATEINIFILE \| SPIF_SENDCHANGE`. |
| **Folder Custom Icons** | `SHGetSetFolderCustomSettings` (`shell32.dll`) + `SHChangeNotify(SHCNE_UPDATEDIR)` | Official API to set custom folder icons (`desktop.ini` + folder attributes). Requires `SHChangeNotify` so Explorer flushes its icon cache. Folder background images are deprecated in Windows 11. |
| **Desktop Widgets** | WinUI 3 borderless / tool-window surface (`AppWindow`, `OverlappedPresenter`, `IsAlwaysOnTop`, `IsShownInSwitchers = false`) + Win32 `WS_EX_TOOLWINDOW` / desktop parenting | Applications can render custom hardware-accelerated widgets cleanly without modifying Windows system files. Resource budget controlled via composition + pause-on-fullscreen. |
| **Animated / Video Wallpapers** | WinUI `SwapChainPanel` / DirectComposition / MediaFoundation worker window behind desktop icons (`WorkerW` integration) | Standard ecosystem pattern (used by Wallpaper Engine / Lively). Requires careful multi-monitor DPI handling and automatic pause when fullscreen apps/games run or on battery. *(Note: `WorkerW` hierarchy changed slightly across Windows 11 24H2/26H2 updates — requires defensive window-tree probing and fallback).* |

### Tier 2 — Documented Windows Registry / Shell Conventions (User Scope `HKCU`, Reversible)

| Feature | Mechanism | Capabilities & Limitations |
|---|---|---|
| **Windows Dark / Light Mode** | `HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize` (`AppsUseLightTheme`, `SystemUsesLightTheme`) + `SendMessageTimeout(HWND_BROADCAST, WM_SETTINGCHANGE, "ImmersiveColorSet")` | Standard user-scoped (`HKCU`) setting without admin rights. Switches all theme-aware apps, taskbar, and Start menu between light and dark. Fully reversible via saved snapshot. |
| **System Accent Color** | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Accent` & `HKCU\Software\Microsoft\Windows\DWM` (`AccentColor`, `ColorPrevalence`) + `WM_SETTINGCHANGE` / `DwmSetParameters` / palette sync | Microsoft provides no direct Win32 `SetAccentColor` function. Writing `HKCU` user keys + broadcasting color/theme change updates Windows 11 shell accents, though some elements require DWM palette refresh or Explorer re-read. Must be backed up before mutation. |
| **Shell Desktop Icons (This PC, Recycle Bin, User Files)** | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\CLSID\{...}\DefaultIcon` + `SHChangeNotify(SHCNE_ASSOCCHANGED)` | Safe user-scoped (`HKCU`) override for built-in desktop icons. Does **not** modify `shell32.dll` or `imageres.dll`. |
| **Application Startup** | `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` (unpackaged) or Windows Task Scheduler user task | Standard per-user autostart without elevation. |

### Tier 3 — Unsupported / Requires Optional External Integration (Never Faked)

| Feature | Why Official APIs Cannot Do This Safely | Architecture Strategy |
|---|---|---|
| **Taskbar Position, Size, Layout, XAML Styling** | Windows 11 moved the Taskbar and System Tray to XAML Islands inside `explorer.exe`. Microsoft exposes **zero** public APIs to restyle, reposition, ungroup, or alter taskbar geometry. | Clearly labeled **Simulated in Preview**. Future optional integration via an explicit, opt-in **Plugin Adapter** targeting user-installed external engines (e.g., Windhawk mod bridge) — never bundled DLL injection in core. |
| **Start Menu Layout & Skinning** | Hosted inside `StartMenuExperienceHost.exe` using closed WinUI/XAML trees with no customization APIs. | Clearly labeled **Simulated in Preview**. Optional external plugin integration only. |
| **File Explorer Toolbar / Ribbon Styling** | Windows 11 File Explorer uses modern WinUI command bars with no theming/skinning API. | Clearly labeled **Simulated in Preview**. |
| **Global System-Wide Typography & Window Borders/Corners** | Microsoft removed classic Window Metrics font/border customization for modern XAML apps; `DwmSetWindowAttribute` is strictly per-HWND; `NONCLIENTMETRICS` affects only legacy Win32 GDI titlebars/menus and breaks DPI scaling if abused. | Typography, window corner radius, and custom border overrides apply inside this application and its widgets (`Real`), and are **Simulated** for third-party OS windows. |
| **Third-Party `.msstyles` Visual Styles** | `uxtheme.dll` enforces Microsoft digital signatures on `.msstyles` files and leaves modern XAML controls unskinned. Patching system files violates security & stability principles. | **Out of core scope** (never patch `uxtheme.dll` or system binaries). |
