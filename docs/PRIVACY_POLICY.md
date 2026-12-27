# Privacy Policy for Avora

**Effective Date:** December 27, 2026  
**Publisher:** VoidRanger-47  
**Contact:** abhinavkv047@gmail.com  
**Repository:** https://github.com/VoidRanger-47/Avora

Avora is a Windows desktop customization studio and lightweight floating top-pill utility (`Avora.exe` and `AvoraIsland.exe`). We do **not** run developer-operated analytics servers, advertising SDKs, account logins, or telemetry collection.

## 1. Data Stored Locally on Your Device

All settings and user-created items remain solely on your PC under `%LOCALAPPDATA%\AvoraIslandLite\` and `%LOCALAPPDATA%\WinPersonalizationPlaceholder\`:

- **Preferences (`settings.ini`):** Theme, studio look, dock theme, taskbar toggle, clock format, cached approximate latitude/longitude rounded to `0.1°`, and display scale.
- **Tasks & File Tray:** Only file path references you explicitly drag onto the pill (Avora never copies, uploads, or modifies your dropped files).
- **Clipboard History (In-Memory Only):** Recent copied text items are kept solely in RAM to let you re-copy them and are automatically cleared at midnight or when Avora exits. Avora never transmits clipboard contents anywhere.
- **Recent Downloads List:** Reads filenames and sizes locally from your `Downloads` folder to show transfer status. Nothing is uploaded.
- **Lyrics Cache (`lyrics/`):** Optional local cache of synced `.lrc` lyric files for tracks you play; clearable anytime via right-click → **Clear lyrics cache** or the **Clr Cache** Quick Action.
- **Hardware & System Status:** CPU, RAM, disk, battery, network throughput, paired Bluetooth device list, and Windows camera/microphone active consent-store flags are read strictly locally for display.

## 2. Optional Third-Party Network Services

Avora only contacts external public APIs for features that require live data. You can disable these individually from the island's right-click menu:

| Feature | External Endpoint | Data Sent | How to Disable |
| --- | --- | --- | --- |
| **Weather & Solar Arc** | `https://wttr.in/?format=j1` | Standard HTTPS request (no account or device ID); `wttr.in` estimates approximate location from your IP address. | Right-click island → uncheck **Weather on pill**. |
| **Air Quality (24h PM2.5)** | `https://air-quality-api.open-meteo.com/v1/air-quality` | Approximate latitude & longitude rounded to `0.1°` (~11 km). | Right-click island → uncheck **Air quality (Open-Meteo)**. |
| **Synced Lyrics** | `https://lrclib.net/api/search` | Currently playing track title and artist name (only when a media title is detected). | Right-click island → **Clear lyrics cache**; disable playback title detection by closing the island or leaving no media active. |

Avora does **not** send passwords, contacts, browser history, screenshots, files, clipboard entries, or microphone audio to any server.

## 3. System Shell Integration

- If you explicitly opt in to **Custom Taskbar** with **Remove Real Taskbar** enabled, Avora temporarily hides the Windows taskbar (`Shell_TrayWnd` / `Shell_SecondaryTrayWnd`) using `ShowWindow` and `SHAppBarMessage`.
- Avora automatically restores the Windows taskbar when you turn off Custom Taskbar, close Avora, press **`Ctrl+Alt+Shift+T`**, run `AvoraIsland.exe --restore-taskbar`, or uninstall Avora.
- Avora uses Windows' documented out-of-context accessibility event hook (`SetWinEventHook`) strictly for minimize/restore visual animations. It does not inject code into `explorer.exe` or any other system process.

## 4. Children's Privacy & Data Retention

Avora does not knowingly collect personal information from children or anyone else. Because all app data stays locally on your device, uninstalling Avora or deleting `%LOCALAPPDATA%\AvoraIslandLite` removes it completely.

## 5. Changes & Contact

If we update this Privacy Policy, we will revise the Effective Date above. Questions or privacy requests can be sent to **abhinavkv047@gmail.com**.
