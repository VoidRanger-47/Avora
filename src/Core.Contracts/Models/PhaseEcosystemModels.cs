using System.Text.Json.Serialization;
using WinPersonalization.Core.Interfaces;

namespace WinPersonalization.Core.Models;

// ─── Phase 2: Productivity System ───────────────────────────────────────────────────────────

public enum CommandItemCategory
{
    Application,
    Theme,
    DesktopMode,
    Action,
    Clipboard,
    Note,
    Activity,
    SystemSetting,
    FileOrFolder
}

public sealed record CommandPaletteEntry(
    string Id,
    string Title,
    string Subtitle,
    CommandItemCategory Category,
    string IconGlyph,
    string? ExecutionTarget = null);

public sealed class QuickNoteItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public string Title { get; set; } = "Quick Note";
    public string Content { get; set; } = string.Empty;
    public string Category { get; set; } = "General";
    public string AccentHex { get; set; } = "#A55704";
    public bool IsPinned { get; set; }
    public bool AlwaysOnTop { get; set; }
    public DateTimeOffset? ReminderUtc { get; set; }
    public DateTimeOffset UpdatedUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class PinnedDockApp
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public string Label { get; set; } = string.Empty;
    public string Target { get; set; } = string.Empty;
    public string IconGlyph { get; set; } = "\uE737";
    public int Order { get; set; }
}

public sealed class DockConfiguration
{
    public bool IsEnabled { get; set; }
    public IslandAnchorPosition Position { get; set; } = IslandAnchorPosition.BottomCenter;
    public int MonitorIndex { get; set; }
    public double IconSize { get; set; } = 36;
    public double Opacity { get; set; } = 0.90;
    public bool ShowRunningIndicators { get; set; } = true;
    public List<PinnedDockApp> PinnedApps { get; set; } = [];
}

public sealed class WorkspaceDefinition
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public string Name { get; set; } = "Workspace";
    public string Description { get; set; } = string.Empty;
    public string ThemeId { get; set; } = "obsidian-linear";
    public string? DesktopModeId { get; set; }
    public List<string> LaunchTargets { get; set; } = [];
    public List<string> FolderPaths { get; set; } = [];
    public List<string> ActiveWidgetIds { get; set; } = [];
    public DateTimeOffset UpdatedUtc { get; set; } = DateTimeOffset.UtcNow;
}

// ─── Phase 3: Widgets, Wallpapers & Dynamic Themes ──────────────────────────────────────────

public enum BuiltInWidgetType
{
    Clock,
    Calendar,
    Weather,
    SystemMonitor,
    CpuMonitor,
    GpuMonitor,
    RamMonitor,
    NetworkMonitor,
    MediaPlayer,
    QuickNotes,
    Clipboard,
    Battery,
    Downloads,
    DeveloperStatus,
    GamingStats
}

public sealed class DesktopWidgetConfig
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public BuiltInWidgetType WidgetType { get; set; } = BuiltInWidgetType.Clock;
    public string Title { get; set; } = "Clock";
    public bool IsEnabled { get; set; } = true;
    public double X { get; set; } = 40;
    public double Y { get; set; } = 40;
    public double Width { get; set; } = 240;
    public double Height { get; set; } = 130;
    public double Opacity { get; set; } = 0.90;
    public double CornerRadius { get; set; } = 12;
    public bool AlwaysOnTop { get; set; }
    public bool FollowActiveTheme { get; set; } = true;
    public string CustomBackgroundHex { get; set; } = "#0D2D23";
    public string CustomAccentHex { get; set; } = "#A55704";
}

public sealed class WallpaperPlaylistItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public string Name { get; set; } = string.Empty;
    public WallpaperKind Kind { get; set; } = WallpaperKind.StaticImage;
    public string FilePath { get; set; } = string.Empty;
    public int MonitorIndex { get; set; } = -1; // -1 = all monitors
    public string FitMode { get; set; } = "Fill";
}

public sealed class DynamicThemeRule
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public string Name { get; set; } = string.Empty;
    public bool IsEnabled { get; set; } = true;
    public TimeSpan? StartTimeLocal { get; set; }
    public TimeSpan? EndTimeLocal { get; set; }
    public bool TriggerOnBatterySaver { get; set; }
    public string TargetThemeId { get; set; } = "obsidian-linear";
}

// ─── Phase 4: Desktop Modes, Window Layouts & Snapshots ─────────────────────────────────────

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum BuiltInDesktopModeKind
{
    Productivity,
    Gaming,
    Developer,
    Minimal,
    Creative,
    Entertainment,
    Night,
    Custom
}

public sealed class DesktopModeProfile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public BuiltInDesktopModeKind Kind { get; set; } = BuiltInDesktopModeKind.Custom;
    public bool IsBuiltIn { get; set; }
    public string ThemeId { get; set; } = "obsidian-linear";
    public string IslandPresetId { get; set; } = "fluent-dark-pill";
    public bool EnableFocusSuppression { get; set; }
    public bool ReduceAnimations { get; set; }
    public bool EnableDock { get; set; }
    public List<string> ActiveWidgetIds { get; set; } = [];
    public List<string> AutoSwitchProcessTriggers { get; set; } = [];
    public TimeSpan? ScheduledStartLocal { get; set; }
}

public sealed class WindowLayoutSlot
{
    public string ProcessName { get; set; } = string.Empty;
    public int MonitorIndex { get; set; }
    public double NormalizedX { get; set; }
    public double NormalizedY { get; set; }
    public double NormalizedWidth { get; set; } = 0.5;
    public double NormalizedHeight { get; set; } = 1.0;
}

public sealed class WindowLayoutPreset
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public string Name { get; set; } = "Split 50/50";
    public string Description { get; set; } = string.Empty;
    public List<WindowLayoutSlot> Slots { get; set; } = [];
}

public sealed class DesktopSnapshotBundle
{
    public string SnapshotId { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public string Name { get; set; } = string.Empty;
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
    public string ActiveThemeId { get; set; } = string.Empty;
    public string ActiveIslandPresetId { get; set; } = string.Empty;
    public string? ActiveDesktopModeId { get; set; }
    public string ConfigJson { get; set; } = "{}";
}

// ─── Phase 5: Gaming & Developer Ecosystem ──────────────────────────────────────────────────

public sealed class GameProfile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public string GameName { get; set; } = string.Empty;
    public string ProcessName { get; set; } = string.Empty;
    public string ThemeId { get; set; } = "obsidian-linear";
    public string IslandPresetId { get; set; } = "minimal-glass-capsule";
    public bool EnableGamingHud { get; set; } = true;
    public bool SuppressNotifications { get; set; } = true;
    public bool ReduceAnimations { get; set; } = true;
}

public sealed record GamingHudState(
    bool IsGameSessionActive,
    string? ActiveGameName,
    double CpuPercent,
    double? GpuPercent,
    double RamPercent,
    double? TemperatureCelsius,
    string TemperatureNote,
    double NetworkDownKbps,
    string FpsCapabilityNote);

public sealed record DeveloperAgentSession(
    string SessionId,
    string AgentName,
    string RepositoryName,
    string StatusText,
    ActivityLifecycleState State,
    DateTimeOffset UpdatedUtc);

// ─── Phase 6: Connected Devices & Plugin SDK ────────────────────────────────────────────────

public sealed class PairedDeviceDescriptor
{
    public string DeviceId { get; set; } = Guid.NewGuid().ToString("N")[..12];
    public string DeviceName { get; set; } = string.Empty;
    public string Platform { get; set; } = "Android";
    public string LocalEndpoint { get; set; } = string.Empty;
    public string PairingFingerprint { get; set; } = string.Empty;
    public bool IsConnected { get; set; }
    public int? BatteryPercent { get; set; }
    public bool AllowClipboardSync { get; set; }
    public bool AllowFileTransfer { get; set; } = true;
    public bool AllowNotificationMirror { get; set; }
    public DateTimeOffset PairedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class SmartHomeDeviceItem
{
    public string DeviceId { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = "Light"; // Light, Plug, Sensor, Display
    public string Provider { get; set; } = "Local Adapter";
    public bool IsOn { get; set; }
    public string StatusSummary { get; set; } = "Configured";
}

public sealed class PluginPackageManifest
{
    public string SchemaVersion { get; set; } = "1.0.0";
    public string PluginId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Version { get; set; } = "1.0.0";
    public string Author { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string MinAppVersion { get; set; } = "0.1.0";
    public PluginPermissions RequestedPermissions { get; set; }
    public bool IsEnabled { get; set; }
    public bool IsVerifiedLocalPackage { get; set; }
}
