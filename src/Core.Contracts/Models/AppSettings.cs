using System.Text.Json.Serialization;

namespace WinPersonalization.Core.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AppThemeMode
{
    System,
    Dark,
    Light
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AppBackdropKind
{
    Mica,
    MicaAlt,
    Acrylic,
    Solid
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AnimationQualityLevel
{
    Standard,
    Reduced,
    Minimal
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ShellStylePreset
{
    ForestAmber,
    WabiSabi,
    Matte,
    Glass,
    Windows11,
    Neo,
    Nothing,
    Arcade,
    Material,
    Minecraft
}

/// <summary>
/// Persisted application configuration stored atomically in config.json.
/// </summary>
public sealed class AppSettings
{
    public string ConfigVersion { get; set; } = "1.0.0";
    public DateTimeOffset LastModifiedUtc { get; set; } = DateTimeOffset.UtcNow;

    public GeneralSettings General { get; set; } = new();
    public PersonalizationSettings Personalization { get; set; } = new();
    public PerformanceSettings Performance { get; set; } = new();
    public IntegrationSettings Integrations { get; set; } = new();
    public BackupSettings Backup { get; set; } = new();
    public DynamicIslandAppSettings DynamicIsland { get; set; } = new();
    public DesktopShellSettings DesktopShell { get; set; } = new();
    public AccessibilitySettings Accessibility { get; set; } = new();
}

public sealed class GeneralSettings
{
    public bool LaunchOnStartup { get; set; }
    public bool StartupHighPriority { get; set; }
    public string LanguageCode { get; set; } = "en-US";
    public AppThemeMode ApplicationTheme { get; set; } = AppThemeMode.Dark;
    public AppBackdropKind WindowBackdrop { get; set; } = AppBackdropKind.Mica;
    public bool EnableNotifications { get; set; } = true;
}

public sealed class PersonalizationSettings
{
    public string ActiveThemeId { get; set; } = "obsidian-linear";
    public string DefaultThemeId { get; set; } = "obsidian-linear";
    public bool CreateRollbackBeforeApply { get; set; } = true;
    public bool ConfirmBeforeSystemChanges { get; set; } = true;
    public bool ShowCapabilityBadgesInPreview { get; set; } = true;
    public bool AnimatePreviewTransitions { get; set; } = true;
}

public sealed class PerformanceSettings
{
    public AnimationQualityLevel AnimationQuality { get; set; } = AnimationQualityLevel.Standard;
    public bool PauseAnimatedWallpapersOnBattery { get; set; } = true;
    public bool PauseAnimatedWallpapersWhenFullscreen { get; set; } = true;
    public bool MinimizeBackgroundActivity { get; set; } = true;
    public int TelemetryRefreshIntervalSeconds { get; set; } = 5;
}

public sealed class IntegrationSettings
{
    public bool EnableReadOnlyOsInspection { get; set; } = true;
    public bool EnableLocalActivityPipe { get; set; } = true;
    public bool AllowRegistryBackedThemeApply { get; set; }
    public bool AllowExperimentalShellPlugins { get; set; }
    public bool RequireSignedPlugins { get; set; } = true;
}

public sealed class BackupSettings
{
    public bool AutoBackupBeforeThemeApply { get; set; } = true;
    public int MaxRollbackSnapshots { get; set; } = 15;
    public DateTimeOffset? LastConfigExportUtc { get; set; }
}

public sealed class DynamicIslandAppSettings
{
    public bool Enabled { get; set; } = true;
    public bool ShowOnAppLaunch { get; set; } = true;
    public string ActivePresetId { get; set; } = "fluent-dark-pill";
    public int DropZoneExpirationMinutes { get; set; } = 30;
}

public sealed class AccessibilitySettings
{
    public bool ReduceMotion { get; set; }
    public bool HighContrastFocusBorders { get; set; }
    public double TextScaleFactor { get; set; } = 1.0;
}

public sealed class DesktopShellSettings
{
    public bool EnableTopShellBars { get; set; } = true;
    public bool EnableLeftModule { get; set; } = true;
    public bool EnableRightModule { get; set; } = true;
    public double OrbGaugeThickness { get; set; } = 2.6;
    public string LeftOrbDefaultMode { get; set; } = "Vitals";
    public bool LeftOrbShowCpuArc { get; set; } = true;
    public bool LeftOrbShowTimerOrRamArc { get; set; } = true;
    public bool LeftOrbShowStatusDot { get; set; } = true;
    public List<string> LeftOrbEnabledModes { get; set; } = ["Vitals", "Timer", "AI", "Snap"];
    public string LeftOrbClickAction { get; set; } = "Default";
    public string LeftOrbRightClickAction { get; set; } = "Default";
    public string RightOrbDefaultMode { get; set; } = "Sliders";
    public bool RightOrbShowBatteryArc { get; set; } = true;
    public bool RightOrbShowSignalArc { get; set; } = true;
    public bool RightOrbShowStatusDot { get; set; } = true;
    public List<string> RightOrbEnabledModes { get; set; } = ["Sliders", "Wifi", "Volume", "Battery", "Focus"];
    public string RightOrbClickAction { get; set; } = "Overview";
    public string RightOrbRightClickAction { get; set; } = "Notifications";
    public bool EnableBottomDockOnLaunch { get; set; } = false;
    public bool ShowOnAppLaunch { get; set; } = true;
    public bool ShowWorkspacesOnLeftBar { get; set; } = true;
    public bool Use24HourClock { get; set; }
    public ShellStylePreset StylePreset { get; set; } = ShellStylePreset.ForestAmber;
    public string WeatherCityLabel { get; set; } = "Local Workstation";
    public string WeatherConditionLabel { get; set; } = "Clear";
    public string WeatherTempLabel { get; set; } = "26°";
    public bool EnableLockKeyOsd { get; set; } = true;
    public bool EnableVolumeBrightnessOsd { get; set; } = true;
    public bool EnableScreenshotOsd { get; set; } = true;
    public bool EnableScreenRecordingOsd { get; set; } = true;
    public bool EnableAdminPromptsOsd { get; set; } = true;
    public bool EnableUpdatesOsd { get; set; } = true;
    public bool EnableAltTabSwitcher { get; set; } = true;
    public bool EnableClipboardHotkey { get; set; } = true;
    public bool EnableWallpaperChangerHotkey { get; set; } = true;
    public bool EnableGameModeQuiet { get; set; } = true;
    public Dictionary<string, string> CustomShortcutBindings { get; set; } = new()
    {
        ["Search"] = "Win+S",
        ["Clipboard history"] = "Win+V",
        ["Notifications"] = "Win+N",
        ["Dashboard"] = "Win+A",
        ["Calendar & clock"] = "Win+C"
    };
    public List<ShellTaskItem> Tasks { get; set; } = [];
}

public sealed class ShellTaskItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Title { get; set; } = string.Empty;
    public bool IsCompleted { get; set; }
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
}
