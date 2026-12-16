# Security & Privacy Guarantees

1. **Offline-First & Local-First:** All themes, presets, shortcuts, activity history, and automation rules reside locally in `%LocalAppData%\WinPersonalizationPlaceholder\` (`config.json` + `workspace.db`). Zero network telemetry or cloud uploads occur.
2. **Clipboard Privacy:** Clipboard history is stored strictly in-memory with a one-click pause toggle and Clear action. Excluded-process enforcement prevents reading during sensitive workflows when enabled.
3. **Zero Arbitrary Code Execution:**
   - Theme manifests and Dynamic Island presets are pure declarative `System.Text.Json` DTOs.
   - `QuickCalculatorEngine` uses a deterministic recursive-descent math parser (never `eval` or `DataTable`).
   - `ActivityPayloadValidator` rejects `javascript:`, `vbscript:`, `powershell:`, `cmd:`, and `mshta:` strings and caps string lengths and action counts.
4. **Scoped Local IPC:** The Named-Pipe server (`WinPersonalization.ActivityHub`) binds exclusively to the current Windows user session (`PipeOptions.CurrentUserOnly`) with a 16 KB message limit and strict JSON schema validation—never opening a listening network socket.
5. **Reversibility & Safe Launcher:** `WindowsActionExecutor` permits only `https://`, `http://`, `ms-settings:`, `ms-screenclip:`, existing files/folders, and explicit allowlisted Windows apps—never `cmd.exe` shell execution.
6. **Least-Privilege Plugins (Phase 7/8):** Future extensions require explicit `PluginPermissions` grants and cannot access unrestricted system APIs.
