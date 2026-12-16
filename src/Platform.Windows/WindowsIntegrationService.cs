using System.Security.Principal;
using Microsoft.Win32;
using Windows.UI.ViewManagement;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;
using WinPersonalization.Platform.Interop;

namespace WinPersonalization.Platform;

public sealed class WindowsIntegrationService : IWindowsIntegrationLayer
{
    private const string CurrentVersionKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion";
    private const string PersonalizeKey = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string DesktopKey = @"HKEY_CURRENT_USER\Control Panel\Desktop";

    private readonly IDiagnosticLogger _logger;

    public WindowsIntegrationService(IDiagnosticLogger logger)
    {
        _logger = logger;
    }

    public Task<WindowsEnvironmentSnapshot> ReadEnvironmentAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var (_, _, build) = NativeMethods.GetAccurateOsVersion();
        var osDisplayName = build >= 22000 ? "Windows 11" : "Windows 10";
        var displayVersion = ReadRegistryString(CurrentVersionKey, "DisplayVersion") ?? "Unknown";

        var appsLight = ReadRegistryInt(PersonalizeKey, "AppsUseLightTheme", 0) != 0;
        var systemLight = ReadRegistryInt(PersonalizeKey, "SystemUsesLightTheme", 0) != 0;
        var accentHex = TryReadSystemAccentHex();
        var wallpaperPath = NativeMethods.TryGetCurrentWallpaperPath()
                            ?? ReadRegistryString(DesktopKey, "Wallpaper");

        var isElevated = IsCurrentProcessElevated();
        var isMicaSupported = build >= 22000;
        var isAcrylicSupported = build >= 17763;

        var snapshot = new WindowsEnvironmentSnapshot(
            osDisplayName,
            build,
            displayVersion,
            appsLight,
            systemLight,
            accentHex,
            wallpaperPath,
            isElevated,
            isMicaSupported,
            isAcrylicSupported,
            DateTimeOffset.UtcNow);

        return Task.FromResult(snapshot);
    }

    public IReadOnlyList<CapabilityDescriptor> GetWindowsCapabilitySupportMatrix(WindowsEnvironmentSnapshot snapshot)
    {
        var isWin11 = snapshot.BuildNumber >= 22000;
        return
        [
            new CapabilityDescriptor(
                "os-wallpaper",
                "Desktop Wallpaper (IDesktopWallpaper / SPI)",
                "Wallpaper",
                IntegrationTier.OfficialApi,
                PhaseImplementationStatus.Implemented,
                "SystemParametersInfoW(SPI_SETDESKWALLPAPER) + HKCU\\Control Panel\\Desktop",
                "Active for static image & solid wallpapers with automatic rollback snapshots.",
                true),
            new CapabilityDescriptor(
                "os-accent-read",
                "Live Windows Accent Reading",
                "Colors",
                IntegrationTier.OfficialApi,
                PhaseImplementationStatus.Implemented,
                "Windows.UI.ViewManagement.UISettings",
                $"Detected active accent {snapshot.SystemAccentHex}.",
                true),
            new CapabilityDescriptor(
                "os-accent-write",
                "Windows Accent Color Synchronization",
                "Colors",
                IntegrationTier.RegistryShell,
                PhaseImplementationStatus.PreviewOnlyPhase1,
                "HKCU\\Explorer\\Accent + HKCU\\DWM + shell broadcast",
                "Read-only accent sync; undoc DWM palette bytes are never mutated blindly.",
                true),
            new CapabilityDescriptor(
                "os-theme-mode",
                "Windows Apps & System Light/Dark Mode",
                "System Appearance",
                IntegrationTier.RegistryShell,
                PhaseImplementationStatus.Implemented,
                "HKCU\\...\\Themes\\Personalize + WM_SETTINGCHANGE(ImmersiveColorSet)",
                $"Active Apps={(snapshot.AppsUseLightTheme ? "Light" : "Dark")}, System={(snapshot.SystemUsesLightTheme ? "Light" : "Dark")} with rollback support.",
                true),
            new CapabilityDescriptor(
                "os-cursors",
                "Mouse Cursor Scheme Switching",
                "Cursors",
                IntegrationTier.OfficialApi,
                PhaseImplementationStatus.Implemented,
                "SystemParametersInfoW(SPI_SETCURSORS) + HKCU\\Control Panel\\Cursors",
                "Reversible per-user Windows cursor scheme switching with SQLite rollback protection.",
                true),
            new CapabilityDescriptor(
                "os-dwm-app",
                "DWM App Window Chrome & Backdrop",
                "Window Appearance",
                IntegrationTier.OfficialApi,
                PhaseImplementationStatus.ImplementedPhase1,
                "DwmSetWindowAttribute + AppWindow.TitleBar + MicaBackdrop",
                isWin11 ? "Mica and custom TitleBar active on Windows 11." : "Mica unavailable on Windows 10; falls back gracefully.",
                isWin11),
            new CapabilityDescriptor(
                "os-shell-chrome",
                "Taskbar, Start Menu & File Explorer Styling",
                "Shell Extensions",
                IntegrationTier.SimulatedOnly,
                PhaseImplementationStatus.PreviewOnlyPhase1,
                "No public Windows 11 API; optional plugin adapter architecture",
                "Core app never injects into explorer.exe or patches system DLLs.",
                false)
        ];
    }

    private string TryReadSystemAccentHex()
    {
        try
        {
            var uiSettings = new UISettings();
            var c = uiSettings.GetColorValue(UIColorType.Accent);
            return $"#{c.R:X2}{c.G:X2}{c.B:X2}";
        }
        catch (Exception ex)
        {
            _logger.Warning(nameof(WindowsIntegrationService), $"Could not read UISettings accent color: {ex.Message}");
            return "#5E8BFF";
        }
    }

    private static string? ReadRegistryString(string keyName, string valueName)
    {
        try
        {
            return Registry.GetValue(keyName, valueName, null) as string;
        }
        catch
        {
            return null;
        }
    }

    private static int ReadRegistryInt(string keyName, string valueName, int defaultValue)
    {
        try
        {
            var value = Registry.GetValue(keyName, valueName, defaultValue);
            return value is int intVal ? intVal : defaultValue;
        }
        catch
        {
            return defaultValue;
        }
    }

    private static bool IsCurrentProcessElevated()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }
}
