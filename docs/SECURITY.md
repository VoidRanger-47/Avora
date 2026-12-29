# Security & Privacy Guarantees (Technical Reference)

> For vulnerability reporting, supported versions, and optional network endpoint disclosures, see the repository root [SECURITY.md](../SECURITY.md) and [PRIVACY_POLICY.md](PRIVACY_POLICY.md).

1. **Offline-First & Local-First:** All themes, presets, shortcuts, activity history, wallpapers, and automation rules reside locally under `%LocalAppData%\WinPersonalizationPlaceholder\` (`config.json` + `workspace.db`) and `%LocalAppData%\AvoraIslandLite\` (`settings.ini` + optional `lyrics/` cache). Zero telemetry or developer cloud uploads occur.
2. **Clipboard & File Tray Privacy:** Clipboard history stays strictly in memory (cleared at midnight / on exit) with pause and clear controls. The File Tray stores path references only and never copies or uploads dropped files.
3. **Zero Arbitrary Code Execution:**
   - Theme manifests and Dynamic Island presets are pure declarative `System.Text.Json` DTOs.
   - `QuickCalculatorEngine` uses a deterministic recursive-descent math parser (never `eval` or `DataTable`).
   - `ActivityPayloadValidator` rejects `javascript:`, `vbscript:`, `powershell:`, `cmd:`, and `mshta:` strings and caps string lengths and action counts.
4. **Scoped Local IPC:** The Named-Pipe server (`WinPersonalization.ActivityHub`) binds exclusively to the current Windows user session (`PipeOptions.CurrentUserOnly`) with a 16 KB message limit and strict JSON schema validation — never opening an unauthenticated network socket.
5. **Non-Invasive Shell Integration & Safe Recovery:**
   - Window animations use documented out-of-context Win32 hooks (`SetWinEventHook`) with zero DLL injection into `explorer.exe` and zero system binary patching.
   - Optional native taskbar hiding uses `ShowWindow` / `SHAppBarMessage` and restores automatically on disable, exit, crash, uninstall, or **`Ctrl+Alt+Shift+T`**.
   - Closing Studio hides `Avora.exe` to the System Tray (`Shell_NotifyIconW`); **`Ctrl+Alt+Shift+Q`** cleanly restores taskbars/animations, removes the tray icon, and terminates all Avora processes (`Avora`, `AvoraIsland`, `AvoraIslandLite`).
   - **Auto-hide Top** uses an opt-in lightweight `80 ms` cursor-position timer with zero global mouse hook (stops completely when turned off).
6. **Safe Launcher & Least-Privilege Extensions:** `WindowsActionExecutor` permits only `https://`, `http://`, `ms-settings:`, `ms-screenclip:`, existing files/folders, and explicit allowlisted Windows apps (never `cmd.exe`). Local packages and updates verify SHA-256 digests (`LocalUpdateVerifier`, `release-manifest.json`), and extensions require explicit `PluginPermissions` grants.
