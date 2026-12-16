using WinPersonalization.Core.Models;

namespace WinPersonalization.Engine;

public static class CapabilityCatalog
{
    public static IReadOnlyList<CapabilityDescriptor> GetAllCapabilities(int currentBuild = 22621)
    {
        var isWin11 = currentBuild >= 22000;
        return
        [
            new CapabilityDescriptor(
                "app-shell-theme",
                "Application Dark / Light Mode & Backdrop",
                "Application UI",
                IntegrationTier.OfficialApi,
                PhaseImplementationStatus.ImplementedPhase1,
                "WinUI 3 RequestedTheme + MicaBackdrop / DesktopAcrylicBackdrop",
                isWin11 ? "Supported natively on Windows 11." : "Mica falls back to solid/acrylic on Windows 10.",
                true),
            new CapabilityDescriptor(
                "desktop-wallpaper",
                "Static & Multi-Monitor Desktop Wallpaper",
                "Wallpaper",
                IntegrationTier.OfficialApi,
                PhaseImplementationStatus.Implemented,
                "IDesktopWallpaper COM / SystemParametersInfoW(SPI_SETDESKWALLPAPER)",
                "Supports static wallpapers, solid fill, playlists, and automatic snapshot rollback.",
                true),
            new CapabilityDescriptor(
                "mouse-cursors",
                "Mouse Cursor Schemes",
                "Cursors",
                IntegrationTier.OfficialApi,
                PhaseImplementationStatus.Implemented,
                "SystemParametersInfoW(SPI_SETCURSORS) + HKCU\\Control Panel\\Cursors",
                "Reversible per-user Windows cursor scheme switching with SQLite rollback protection.",
                true),
            new CapabilityDescriptor(
                "folder-icons",
                "Custom Folder & Desktop Shell Icons",
                "Icons",
                IntegrationTier.OfficialApi,
                PhaseImplementationStatus.PreviewOnlyPhase1,
                "SHGetSetFolderCustomSettings + HKCU CLSID DefaultIcon + SHChangeNotify",
                "User-scope only; never alters shell32.dll or imageres.dll.",
                true),
            new CapabilityDescriptor(
                "windows-dark-mode",
                "System & App Dark/Light Theme Toggle",
                "System Appearance",
                IntegrationTier.RegistryShell,
                PhaseImplementationStatus.Implemented,
                "HKCU\\...\\Themes\\Personalize + WM_SETTINGCHANGE(ImmersiveColorSet)",
                "Reversible per-user Apps & System dark/light sync backed by SQLite rollback snapshots.",
                true),
            new CapabilityDescriptor(
                "windows-accent",
                "Windows Accent Color Synchronization",
                "Colors",
                IntegrationTier.RegistryShell,
                PhaseImplementationStatus.PlannedPhase4,
                "UISettings read (Official) + HKCU DWM/Explorer\\Accent sync",
                "Windows exposes no public SetAccentColor Win32 API; reversible snapshot required.",
                true),
            new CapabilityDescriptor(
                "app-window-chrome",
                "Per-App Window Chrome (Title Bar, Border, Corners)",
                "Window Appearance",
                IntegrationTier.OfficialApi,
                PhaseImplementationStatus.ImplementedPhase1,
                "DwmSetWindowAttribute (DWMWA_CAPTION_COLOR / BORDER_COLOR / WINDOW_CORNER_PREFERENCE)",
                "Strictly per-HWND (applies to app and widgets; third-party apps simulated in preview).",
                isWin11),
            new CapabilityDescriptor(
                "desktop-widgets",
                "Floating Desktop Widgets",
                "Widgets",
                IntegrationTier.OfficialApi,
                PhaseImplementationStatus.Implemented,
                "WinUI 3 AppWindow tool surfaces + Composition rendering",
                "Standalone draggable Clock, Notes, Telemetry, Media, and Quick Actions desktop widgets.",
                true),
            new CapabilityDescriptor(
                "animated-wallpaper",
                "Animated / Video Wallpapers",
                "Wallpaper",
                IntegrationTier.OfficialApi,
                PhaseImplementationStatus.PlannedPhase7,
                "SwapChainPanel / DirectComposition desktop worker layer",
                "Explicitly gated until dedicated DirectComposition video WorkerW host is enabled.",
                true),
            new CapabilityDescriptor(
                "taskbar-start-explorer",
                "Taskbar, Start Menu & File Explorer Layout Styling",
                "Shell Extensions",
                IntegrationTier.SimulatedOnly,
                PhaseImplementationStatus.PreviewOnlyPhase1,
                "Simulated in preview (no official Windows 11 XAML shell styling API)",
                "Microsoft locks explorer.exe XAML Islands; optional user-consented plugin adapter only.",
                false),
            new CapabilityDescriptor(
                "global-typography",
                "System-Wide Font Replacement",
                "Typography",
                IntegrationTier.SimulatedOnly,
                PhaseImplementationStatus.PreviewOnlyPhase1,
                "Simulated in preview (applied to app & widgets; OS font override unsupported)",
                "Windows 11 XAML apps do not honor legacy NONCLIENTMETRICS font overrides.",
                false)
        ];
    }
}
