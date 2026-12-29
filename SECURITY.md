# Security Policy

Thank you for helping keep **Avora** and its users safe.

## Supported Versions

| Version | Supported |
| --- | --- |
| `1.x` (latest `main` branch / current release) | :white_check_mark: Yes |
| Older snapshots / pre-release builds | :x: No |

## Reporting a Vulnerability

Please **do not** open a public GitHub issue for suspected security vulnerabilities, injection risks, privilege escalation, or privacy leaks.

Report vulnerabilities privately using either method:

1. **GitHub Private Vulnerability Reporting (preferred):**
   [Submit a private security advisory](https://github.com/VoidRanger-47/Avora/security/advisories/new)
2. **Direct email:**
   `abhinavkv047@gmail.com` with subject `[SECURITY] Avora — <short summary>`

Please include:
- A clear description of the issue and potential impact
- Steps to reproduce (and Windows version / Avora commit or build)
- Any proof-of-concept or relevant logs (with personal tokens/paths redacted)

We aim to acknowledge reports within **72 hours** and coordinate a fix before public disclosure.

---

## Security & Privacy Architecture

Avora is engineered to be **local-first, least-privilege, and non-invasive**:

- **Zero Backend, Accounts, or Telemetry:** All settings, themes, wallpapers, tasks, and rules stay locally under `%LOCALAPPDATA%\AvoraIslandLite\` and `%LOCALAPPDATA%\WinPersonalizationPlaceholder\`.
- **Zero Arbitrary Code Execution:**
  - Theme manifests, dynamic island presets, and plugin manifests are validated declarative JSON (`System.Text.Json`) — never executed scripts or dynamically loaded assemblies.
  - `QuickCalculatorEngine` uses a deterministic recursive-descent parser (no `eval` or `DataTable`).
  - `ActivityPayloadValidator` rejects `javascript:`, `vbscript:`, `powershell:`, `cmd:`, and `mshta:` schemes and enforces size/count limits.
- **No Shell DLL Injection:** Window animations use documented out-of-context Win32 hooks (`SetWinEventHook`). Avora never injects DLLs into `explorer.exe` or patches system binaries (`uxtheme.dll`, etc.).
- **Safe Taskbar & Exit Controls:**
  - Optional native taskbar hiding uses `ShowWindow` / `SHAppBarMessage` and automatically restores on disable, exit, crash, uninstall, or **`Ctrl+Alt+Shift+T`**.
  - Closing Studio hides Avora to the System Tray (`Shell_NotifyIconW`); pressing **`Ctrl+Alt+Shift+Q`** cleanly restores taskbars/animations and terminates all Avora processes (`Avora`, `AvoraIsland`, `AvoraIslandLite`).
- **Scoped Local IPC:** The Named-Pipe server (`WinPersonalization.ActivityHub`) binds exclusively to the current Windows user session (`PipeOptions.CurrentUserOnly`) with a 16 KB message cap and strict schema validation.
- **Clipboard & File Tray Safety:** Clipboard history stays strictly in memory (cleared at midnight / on exit; never transmitted). File Tray stores path references only and never copies or uploads files.
- **Safe Launcher & Verified Updates:** Action execution allows only `https://`, `http://`, `ms-settings:`, `ms-screenclip:`, existing files/folders, and explicit allowlisted Windows apps (no `cmd.exe` shell execution). Local release packages include SHA-256 verification via `LocalUpdateVerifier` and `release-manifest.json`.
- **External Donations Only:** Support links open allowlisted external HTTPS pages (GitHub Sponsors, Ko-fi, Buy Me a Coffee) in your default browser. Avora never collects, stores, or processes payment data.

---

## Optional Public Network Requests

Avora only contacts external public HTTPS endpoints for live utility features that require them (all optional and controllable locally):

| Feature | Endpoint | Data Sent | How to Disable |
| --- | --- | --- | --- |
| Weather & Solar Arc | `https://wttr.in/?format=j1` | Standard HTTPS request (no account/device ID); `wttr.in` infers approximate city by IP. | Right-click Island → uncheck **Weather on pill** |
| Air Quality (24h PM2.5) | `https://air-quality-api.open-meteo.com/v1/air-quality` | Coordinates rounded to `0.1°` (~11 km). | Right-click Island → uncheck **Air quality (Open-Meteo)** |
| Synced Lyrics | `https://lrclib.net/api/search` | Currently playing track title & artist (only while media plays). | Clear cache via right-click → **Clear lyrics cache** |

Avora never uploads passwords, contacts, browser history, screenshots, files, clipboard entries, or microphone audio.

See also: [docs/SECURITY.md](docs/SECURITY.md) &middot; [docs/PRIVACY_POLICY.md](docs/PRIVACY_POLICY.md)
