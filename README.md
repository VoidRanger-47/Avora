<div align="center">
  <img src="docs/assets/avora-logo.png" width="96" height="96" alt="Avora logo">
  <h1>Avora</h1>
  <p><strong>Windows, reshaped into focus.</strong></p>
  <p>A lightweight native Dynamic Island, frame-synced companion orbs, 16 custom taskbar themes, 144Hz Fluid Funnel minimize &amp; maximize, Kinetic lyrics, 8 Studio Looks, 8 classic Minimal themes, and curated 4K + theme wallpapers — all in one local-first <code>Avora.exe</code>.</p>

  <p>
    <img src="https://img.shields.io/badge/Windows-10%20%26%2011%20(x64)-0f766e?style=flat-square" alt="Windows 10 & 11 x64">
    <img src="https://img.shields.io/badge/.NET-8%20%2F%20WinUI%203-4f46e5?style=flat-square" alt=".NET 8 / WinUI 3">
    <img src="https://img.shields.io/badge/Idle%20Island%20RAM-%3C%2060%20MB-0f766e?style=flat-square" alt="Under 60 MB Idle RAM">
    <img src="https://img.shields.io/badge/Privacy-Local--First-0f172a?style=flat-square" alt="Local-First Privacy">
  </p>

  <p>
    <a href="https://avora.voidranger.workers.dev/">Website</a> &middot;
    <a href="#visual-showcase">Visual Proof</a> &middot;
    <a href="#features">Features</a> &middot;
    <a href="#keyboard-shortcuts">Shortcuts</a> &middot;
    <a href="SECURITY.md">Security</a> &middot;
    <a href="docs/PRIVACY_POLICY.md">Privacy</a> &middot;
    <a href="#build-test--run">Build &amp; Run</a>
  </p>

  <br>
  <img src="website/assets/part-compact.png" width="420" alt="Avora compact Dynamic Island pill with frame-synced left and right companion orbs">
</div>

---

## Visual Showcase

### 8 Studio Looks (Dash View)
Every Studio Look carries its own corner geometry, typography, accent palette, and live audio visualizer.

| Material | Arcade |
| :---: | :---: |
| ![Avora Material Look](website/assets/look-material.png) | ![Avora Arcade Look](website/assets/look-arcade.png) |

| Mica Quiet | Neo |
| :---: | :---: |
| ![Avora Mica Quiet Look](website/assets/look-mica.png) | ![Avora Neo Look](website/assets/look-neo.png) |

| Monochrome | Matte |
| :---: | :---: |
| ![Avora Monochrome Look](website/assets/look-mono.png) | ![Avora Matte Look](website/assets/look-matte.png) |

| Liquid Glass | Minecraft |
| :---: | :---: |
| ![Avora Liquid Glass Look](website/assets/look-glass.png) | ![Avora Minecraft Look](website/assets/look-minecraft.png) |

### Core Modules & Desktop Surfaces

| Compact Orbs & Minimal (`Nord`) — Dash | Liquid Glass Look — Dynamic Island |
| :---: | :---: |
| ![Avora Compact Orbs and Nord Dash](website/assets/store-10-compact-and-nord.jpg) | ![Avora Liquid Glass Look](website/assets/store-01-liquid-glass.jpg) |

| Volume & Display Brightness Mixer | Air Quality (24h PM2.5) |
| :---: | :---: |
| ![Avora Mixer Tab](website/assets/store-09-mixer.jpg) | ![Avora Air Quality Tab](website/assets/part-aqi.png) |

| Tasks & 25m Focus Timer | Full-Screen Kinetic Lyrics |
| :---: | :---: |
| ![Avora Tasks Tab](website/assets/part-tasks.png) | ![Avora Kinetic Lyrics Overlay](website/assets/store-07-kinetic-lyrics.jpg) |

### Fluid Funnel, Avora Hub & Avora Studio

| Fluid Funnel Minimize | Avora Hub (`Arcade`) |
| :---: | :---: |
| ![Fluid Funnel Minimize Animation](website/assets/fluid-funnel-v2.jpg) | ![Avora Hub Arcade](website/assets/store-03-avora-hub.jpg) |

| Avora Studio — Home (`Arcade Pop`) | Avora Studio — `Minecraft Daylight` |
| :---: | :---: |
| ![Avora Studio Home](website/assets/store-02-studio-home.jpg) | ![Avora Studio Minecraft Daylight](website/assets/store-06-minecraft-daylight.jpg) |

| Wallpaper Studio — 12 Classic 4K + 15 Theme Wallpapers | Minecraft Look — Voxel Dynamic Island |
| :---: | :---: |
| ![Avora 4K Wallpaper Studio](website/assets/store-04-wallpapers.jpg) | ![Avora Minecraft Look](website/assets/store-05-minecraft-look.jpg) |

---

## Features

- **Dynamic Island (`Dash` default landing tab) & 15 Live Tabs:** `Dash`, `Media`, `Lyrics`, `Vitals`, `Weather`, `Sky`, `AQI`, `Calendar`, `Tasks`, `Mixer`, `Taskbar`, `Files`, `Clip`, `BT`, and `Transfers`. Click anywhere outside to retract cleanly.
- **Frame-Synced Companion Orbs:** Left & right circular orbs lock to the pill's spring motion on every frame and can be toggled individually or combined inside Studio.
- **Auto-hide Near Top Edge:** Opt-in **Auto-hide Top** toggle (in **Island Studio** and the Island right-click menu) tucks the Island & orbs away while you use browsers or other apps and brings them back when hovering near the top edge.
- **Interactive Volume & Laptop Brightness:** Click, drag, or scroll directly on the **Dash** vertical sliders and **Mixer** horizontal sliders (with CoreAudio output + DDC/CI / WMI `WmiSetBrightness` fallback).
- **8 Studio Looks & 8 Classic Minimal Themes:** Switch between `Material`, `Arcade`, `Mica Quiet`, `Neo`, `Monochrome`, `Matte`, `Liquid Glass`, and `Minecraft` (Overworld & Daylight), or classic flat Minimal themes (`Obsidian`, `Graphite`, `Slate`, `Nord`, `Evergreen`, `Espresso`, `Plum`, `Porcelain`).
- **16 Custom Taskbar Themes & Fluid Funnel Motion:** Re-skin your dock (including `DockLike`, `Liquid Glass`, `Rosé Pine`, and `Minecraft` hotbar) with optional native taskbar hiding (auto-restored on exit, crash, uninstall, or `Ctrl+Alt+Shift+T`), plus 144Hz+ V-Sync minimize/restore and smooth maximize animations.
- **Classic 4K & Built-In Theme Wallpapers:** 12 bundled classic minimal `3840×2160` PNG wallpapers (`Abstract Silk`, `Alpine & Nature`, `Architectural`, `Minimal Dark`, `Minimal Light`) plus all 15 built-in `1920×1080` matching theme wallpapers (`Minecraft Overworld/Daylight`, `Arcade Pop`, `Dot Matrix Noir`, `iOS Liquid Glass`, `Warm Stone`, `Matte Obsidian`, `Neo Lavender`, `Material Sage/Meadow`, `Windows 11 Fluent`, `Forest Amber`, `Ivory Botanical`).
- **System Tray Persistence (Like Discord / WhatsApp):** Closing the **Avora Studio** window hides it to Windows **Hidden Icons** so the Dynamic Island stays active. Click the tray icon to reopen Studio, or press **`Ctrl+Alt+Shift+Q`** anytime to cleanly terminate all Avora programs.

---

## Keyboard Shortcuts & Gestures

| Action | Shortcut / Gesture |
| --- | --- |
| Expand / retract Dynamic Island | Click pill / click outside |
| Cycle tabs or side-orb gauges | Scroll wheel |
| Park file path in zero-copy File Tray | Drag & drop onto Island |
| Theme, Look, Taskbar & Auto-hide menu | Right-click Island |
| Hide / show Dynamic Island | `Ctrl + Alt + D` |
| Toggle microphone mute | `Ctrl + Alt + M` |
| Toggle Dynamic Island (Studio hotkey) | `Ctrl + Alt + I` |
| Toggle top shell bars | `Ctrl + Alt + B` |
| Open Command Palette | `Alt + Space` / `Ctrl + K` |
| Emergency restore native Windows taskbar | `Ctrl + Alt + Shift + T` |
| **Terminate all Avora programs cleanly** | **`Ctrl + Alt + Shift + Q`** |

---

## Security & Privacy

Avora is **local-first** with no developer backend, no accounts, no ads, and no analytics.

- **Security Policy & Vulnerability Reporting:** See [SECURITY.md](SECURITY.md) (and technical architecture guarantees in [docs/SECURITY.md](docs/SECURITY.md)).
- **Privacy Policy:** See [docs/PRIVACY_POLICY.md](docs/PRIVACY_POLICY.md) for the exact list of optional public HTTPS endpoints (`wttr.in`, `air-quality-api.open-meteo.com`, `lrclib.net`) and how to disable them.
- **No Shell DLL Injection:** Uses documented Windows APIs (`SystemParametersInfoW`, `Shell_NotifyIconW`, `RegisterHotKey`, `SetWinEventHook` out-of-context, `ShowWindow`, `SHAppBarMessage`) — never patches `explorer.exe` or system files.

---

## Architecture

- **`src/Core.Contracts`** — Pure interfaces, immutable DTOs, enums, and metadata.
- **`src/Engine.*`** — Headless `net8.0` engines: `Activity`, `Theme`, `Automation`, `DynamicIsland`, `Customization` (wallpapers/playlists), `Productivity`, `Modes`, `Ecosystem`, and `Extensions`.
- **`src/Platform.Windows`** — Isolated Win32 / COM / WinRT / CoreAudio / Hotkey interop.
- **`src/Infrastructure.Storage`** — Atomic JSON settings, SQLite (`v3`) workspace storage, and built-in theme seeds.
- **`src/AvoraIslandLite`** — Embedded lightweight GDI+ Dynamic Island, companion orbs, taskbar styler, Fluid Funnel animator, and Kinetic lyrics overlay.
- **`src/App.UI`** — WinUI 3 (`Windows App SDK 1.7`) Avora Studio shell and System Tray host (`Avora.exe`).

Additional docs: [ARCHITECTURE.md](docs/ARCHITECTURE.md) &middot; [MODULES.md](docs/MODULES.md) &middot; [USER_GUIDE.md](docs/USER_GUIDE.md) &middot; [INSTALLATION.md](docs/INSTALLATION.md) &middot; [PERFORMANCE.md](docs/PERFORMANCE.md) &middot; [CONTRIBUTING.md](docs/CONTRIBUTING.md)

---

## Build, Test & Run

Requires **Windows 10/11 (x64)** and the **.NET 8 SDK**.

```powershell
# Clone repository
git clone https://github.com/VoidRanger-47/Avora.git
cd Avora

# Run unit tests
dotnet test tests/Core.Tests/Core.Tests.csproj -c Release
dotnet test tests/Phase7.Tests/Phase7.Tests.csproj -c Release

# Build single-app Release binary (Avora.exe)
dotnet build src/App.UI/App.UI.csproj -c Release -r win-x64

# Run Avora
.\src\App.UI\bin\Release\net8.0-windows10.0.19041.0\win-x64\Avora.exe
```

Optional packaging script: `powershell -ExecutionPolicy Bypass -File scripts/build-release.ps1` (outputs self-contained Release build + SHA-256 `release-manifest.json`).

---

## Support 

Every feature in Avora stays 100% free and unlocked. Optional external support links:
[GitHub Sponsors](https://github.com/sponsors/VoidRanger-47) &middot; [Ko-fi](https://ko-fi.com/voidranger47) &middot; [Buy Me a Coffee](https://buymeacoffee.com/voidranger_47)
