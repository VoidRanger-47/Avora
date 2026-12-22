# User Guide

Welcome to **Personalization Studio [Placeholder]** — an offline-first, privacy-first Windows desktop personalization and productivity companion.

---

## 1. Main Shell & Navigation

The left navigation rail adapts cleanly between expanded, compact icon-only, and overlay modes:

- **Home:** Displays your active theme inside the live `DesktopPreviewControl`, quick Dark / Light / Follow Windows shell toggles, accent tint preview swatches, Dynamic Island launch toggle, and real-time read-only Windows environment detection (OS build, system light/dark mode, accent hex, wallpaper path).
- **Dynamic Island:** Configures the floating non-activating desktop capsule (`TopCenter`, `TopLeft`, `TopRight`, `BottomCenter`, `Custom`), multi-monitor placement, compact/expanded dimensions, theme synchronization, module enablement, custom shortcuts, and test activity publishers.
- **Activity Hub:** Displays live prioritized desktop activities alongside SQLite-persisted `activity_history` and the status of the offline Named-Pipe IPC listener (`\\.\pipe\WinPersonalization.ActivityHub`).
- **Theme Studio:** Interactive editor for colors, typography, window backdrop/corner radius/opacity, wallpaper style, and widget appearance with **50-step Undo/Redo**, schema `v1.0.0` validation, and snapshot-backed **Apply to Windows** / **Rollback OS**.
- **My Themes:** Browse SQLite-stored themes (`Obsidian Linear`, `Forest Amber`, `Studio Nocturne`, `Ivory Botanical`, and custom copies), preview layouts, apply to Windows with rollback protection, duplicate themes, and inspect raw `v1.0.0` JSON manifests.
- **Component Composer:** Mix and match colors, typography, window appearance, wallpaper tones, widget styles, and Dynamic Island presets across different themes with real-time surface/text contrast checking.
- **Automation:** Build safe trigger-condition-action rules persisted in SQLite (`ActivityCompleted`, `ActivityStarted`, `FocusModeEnabled`, `BatteryLow`, `Manual`) with execution audit history.
- **Device Hub:** Inspect live connected Windows Bluetooth peripherals, register local LAN paired devices with SHA-256 fingerprints and per-device permission toggles, start/stop the opt-in HMAC-SHA256 **LAN Companion Listener** (default port `45843`), and manage local smart device states.
- **Extensions & Plugins:** Validate and install declarative plugin JSON manifests, review scoped `PluginPermissions` badges, and enable, disable, or uninstall plugins.
- **Marketplace:** Search and filter the offline-first local catalog of verified built-in and user-imported theme packages, preview or apply themes, and validate/import local `v1.0.0` theme JSON manifests.
- **Settings:** Configure app theme, `Mica` / `Mica Alt` / `Acrylic` / `Solid` window backdrop, per-user Windows Startup (`HKCU\...\Run`), Top Shell floating bars, 24-hour clock format, reduced motion, high-contrast focus borders, Studio text scaling, read-only OS inspection, Named-Pipe IPC toggle, OS rollback / Windows default restoration, local SHA-256 update manifest verification, and configuration snapshot export.

---

## 2. Using Top Shell Bars & Dynamic Island 2.0

Click **Island: Off/On** in the title bar or **Show Dynamic Island** on **Home** (or launch with `--show-island`) to display the floating **Top-Left Capsule**, **Top-Center Dynamic Island**, and **Top-Right System Capsule**:

- **Global Hotkeys:** `Alt+Space` opens the Command Palette, `Ctrl+Alt+I` toggles Dynamic Island, and `Ctrl+Alt+B` toggles the Top Shell bars (configurable fallbacks apply if another app claims a shortcut).
- **Top-Left Capsule:** Power Menu (`Lock`, `Sleep`, two-click `Sign Out` / `Restart`), Searchable Installed Apps & Calculator (`"Search or type a sum"`), Clipboard History, Virtual Desktop Switcher (`1 | 2 | 3`), and Tasks & Pomodoro Timer (`Focus 25m` / `Break 5m` / `Long 15m`).
- **Top-Right Capsule:** Dark/Light Theme toggle (preserving active Look Style), Bluetooth Devices, Wi-Fi Status, Battery & Power Plan (`Quiet` / `Balanced` / `Performance`), WASAPI Per-App Volume Mixer, Interactive Clock & Calendar, Notification Center Drawer (with count badge & Clear), and **3-Column Bento Overview** (Flip Clock, Weather Card, Dual Vertical Volume/Brightness Pill Sliders, Waveform Media Player, Links Row, Quick Actions for `Look style` / `Recycle bin` / `Clean memory` / `Night light` / `Temp size` / `App updates`, Segmented LED `CPU`/`RAM`/`DISK`, and `UP NEXT`).
- **Floating Bottom App Dock (`FloatingDock/AppDockWindow`):** Theme-synced desktop dock featuring quick `[Apps Grid]` & `[Search]` launcher tiles, hairline separator, running-app indicator pips, right-click position switching, and anchored **`"Search or type a sum"`** Start Launcher with inline `QuickCalculatorEngine` expression copy, alphabetical `# / A–Z` installed app groups, and bottom `[User | Files | Settings | Shortcuts | Power]` footer strip.
- **Look & Visual Style Presets:** Switch across `Warm Stone` (Light/Dark), `Matte`, `Glass` (Dark/Light), `Windows 11`, `Neo`, `Monochrome`, and `Forest Amber` from **Dynamic Island Studio**, **Theme Studio**, or the Bento Overview wallpaper picker—with optional offline 24-bit procedural BMP wallpaper generation.
- **Visual Keyboard Shortcuts Studio (`Productivity` & `Shortcuts` popup):** Interactive 5-row **Holding Win** ANSI QWERTY keymap highlighting bound keys, supporting click/keypress hotkey rebinding and toggles for `Alt+Tab switcher`, `Clipboard history`, `Wallpaper changer`, and `Game mode`.
- **Dynamic Island Compact & Expanded Mode:** Shows status orb/clock, Mic privacy + `winget` **Updates** badge (opening interactive selective/all winget update list), or the highest-priority active event (including Lock Key & Volume OSD transitions) without stealing keyboard focus (`WS_EX_NOACTIVATE`). Expanded `MediaCard` renders a smooth Bezier organic waveform scrubber alongside **Fullscreen** and **Synced Lyrics** actions. Clicking outside any popup or expanded Island automatically collapses/closes it.

---

## 3. Connected Devices & Permissions (`Device Hub`)

1. **Live Bluetooth:** Displays Classic and BLE peripherals currently connected to Windows along with battery percentages where exposed by your Bluetooth driver.
2. **Local Device Pairing:**
   - Enter a device name (e.g., `Pixel 9`), platform (`Android`, `Windows`, `Linux`, `Tablet`), and local LAN endpoint (e.g., `192.168.1.42:8443`).
   - Pairing generates a `SHA256:...` pairing fingerprint and saves the descriptor locally under `%LocalAppData%\WinPersonalizationPlaceholder\devices\`.
   - All sync permissions (**Clipboard Sync**, **File Transfer**, **Notifications**) start **disabled** by default. Toggle only the capabilities you explicitly approve, or click **Revoke** at any time to remove the device.
   - *Important:* Live remote Android client transport requires the companion app active on your local LAN; the desktop hub never runs silent cloud relays.
3. **Smart Device Hub:** Register local smart device entries (`Light`, `Plug`, `Sensor`, `Display`) backed by the local provider adapter registry, toggle their state, or remove them.

---

## 4. Managing Plugins & Local Themes

- **Plugins (`Extensions & Plugins`):** Paste a `PluginPackageManifest` JSON document (or load a sample), click **Validate Only** to check SemVer and permission boundaries, then **Install Local Manifest**. Installed plugins begin **Disabled** so you can inspect each `PluginPermissions` badge before toggling **Enabled**.
- **Marketplace (`Local Theme Marketplace`):** Filter local catalog items by search text or category (`Minimal`, `Productivity`, `Creative`, `Light`, `Custom`), preview or apply themes, or paste a `v1.0.0` `ThemeManifest` JSON document to validate and import it directly into local SQLite storage.
