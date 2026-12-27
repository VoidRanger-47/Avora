# Microsoft Store Submission Guide for Avora

> **Honest Status Check:** Code, manifests, legal docs, and packaging assets are prepared for Windows App Certification Kit (WACK) & Microsoft Store policies — **however, Microsoft Store publishing requires your external Microsoft Partner Center account, reserved app identity, code signing, and WACK test run.**

## 1. Compliance Fixes Already Applied in This Repo

- **Policy 10.1.3 (Third-Party Trademarks):** Removed third-party/competitor brand names (`Windhawk`, `Drapeo`, `macOS`, `WinXP`, `WinVista`, `Windows 11`, `Spotify`) from user-facing UI labels, replacing them with original names (`Minimal Theme`, `Studio Look`, `Cupertino`, `Luna Blue`, `Aero Classic`, `Mica Quiet`, `Fluid Funnel`).
- **Policy 10.2 (Security & System Integrity):**
  - Removed `%TEMP%` file deletion from the Quick Action button (`Clr Cache` now clears only Avora's own `%LOCALAPPDATA%\AvoraIslandLite\lyrics\` cache).
  - Kept `Custom Taskbar` **off by default** (explicit opt-in) with multiple restore paths: toggle off, close/exit, `ProcessExit`/`UnhandledException`, emergency hotkey **`Ctrl+Alt+Shift+T`**, **Restore Real Taskbar** button in Avora, `AvoraIsland.exe --restore-taskbar`, and `scripts/uninstall-local.ps1`.
  - Runs at `mediumIL` (`runFullTrust`) — zero admin elevation, zero kernel drivers, zero `explorer.exe` DLL injection.
- **Policy 10.5 (Privacy Policy):** Added [PRIVACY_POLICY.md](PRIVACY_POLICY.md) disclosing all local-only data and the 3 optional third-party APIs (`wttr.in`, `open-meteo.com`, `lrclib.net`).
- **Packaging Manifest:** Updated [Package.appxmanifest](../packaging/Package.appxmanifest) to `Executable="Avora.exe"`, `Version="1.0.0.0"`, `internetClient` + `runFullTrust`, removed `AllowExternalContent`, and generated required Store logo assets (`StoreLogo.png`, `Wide310x150Logo.png`, `Square310x310Logo.png`, `SplashScreen.png`).

## 2. Steps Required in Microsoft Partner Center (External)

1. **Create / sign in to Partner Center** (<https://partner.microsoft.com/dashboard>) and reserve the app name **`Avora`**.
2. **Copy Product Identity** into `packaging/Package.appxmanifest`:
   - Replace `Identity/@Name` with your exact Partner Center package name.
   - Replace `Identity/@Publisher` with your exact `CN=<GUID>` publisher string.
3. **Host Privacy Policy URL:** Push `docs/PRIVACY_POLICY.md` to GitHub (or GitHub Pages) and paste its public HTTPS URL into **Partner Center → App properties → Privacy policy URL**.
4. **Package into `.msix` / `.msixupload`:**
   - Copy the Release build output (`src\App.UI\bin\Release\net8.0-windows10.0.19041.0\win-x64\*`, which includes both `Avora.exe` and `AvoraIsland.exe`) plus `packaging\*` into a staging folder.
   - Run `makeappx pack /d <staging> /p Avora_1.0.0.0_x64.msix` (Microsoft Store re-signs the uploaded package automatically; sign locally only for side-loading/WACK testing).
5. **Run Windows App Certification Kit (WACK):** Test the built `.msix` locally and confirm all checks pass before submitting.

## 3. Ready-to-Paste "Notes for Certification"

Paste this into Partner Center → **Submission options → Notes for certification**:

> **Avora** is a desktop customization suite (`Avora.exe` + helper `AvoraIsland.exe`) running at standard `mediumIL` integrity with zero elevation, zero kernel drivers, and zero DLL injection into Explorer or system processes.
>
> - **Optional Custom Taskbar (`Shell_TrayWnd`):** Off by default. Only when the user explicitly turns on *Custom Taskbar* (under *Dynamic Island → Custom Taskbar, Studio Looks & Fluid Funnel*), the app displays a styled floating dock and hides `Shell_TrayWnd` / `Shell_SecondaryTrayWnd` via `ShowWindow`. The native Windows taskbar is automatically restored whenever the toggle is turned off, when the app closes or crashes, on uninstall, via the **Restore Real Taskbar** button, via **`Ctrl+Alt+Shift+T`**, or via `AvoraIsland.exe --restore-taskbar`.
> - **Window Minimize Animation:** Uses Windows' documented out-of-context accessibility hook (`SetWinEventHook` for `EVENT_SYSTEM_MINIMIZESTART` / `EVENT_SYSTEM_MINIMIZEEND`) strictly for visual minimize/restore transitions.
> - **Network Access (`internetClient`):** Optional public HTTPS calls to `wttr.in` (weather), `air-quality-api.open-meteo.com` (air quality using `0.1°`-rounded coordinates), and `lrclib.net` (synced lyrics by track title/artist). No developer backend, accounts, ads, or analytics exist. All data stays local; see Privacy Policy URL.
> - **Voluntary Support Links (Policy 10.8):** The *Support* page links strictly to external HTTPS creator donation pages (`github.com`, `ko-fi.com`, `buymeacoffee.com` — allowlisted). Donations are completely optional and never unlock app features, content, or subscriptions. Before publishing, verify your live creator handles on GitHub Sponsors, Ko-fi, and Buy Me a Coffee (or remove any account you haven't created yet).
