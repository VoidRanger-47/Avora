using System.Text.Json;
using System.Text.Json.Serialization;

namespace WinPersonalization.Core.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum IslandVisualStyle
{
    FluentPill,
    GlassCapsule,
    CompactBar,
    ThemeMatched,
    BloomNotch
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum IslandAnchorPosition
{
    TopCenter,
    TopLeft,
    TopRight,
    BottomCenter,
    Custom
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum IslandSlotPosition
{
    Left,
    Center,
    Right,
    Hidden
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum IslandExpansionSpeed
{
    Fast,
    Balanced,
    Smooth,
    ReducedMotion
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum IslandModuleId
{
    MusicPlayer,
    WindowsNotifications,
    DownloadProgress,
    FileTransferProgress,
    AppInstallProgress,
    CpuMonitor,
    GpuMonitor,
    RamMonitor,
    TemperatureMonitor,
    BatteryMonitor,
    NetworkSpeedMonitor,
    ClipboardHistory,
    ScreenshotShortcut,
    TimerAndStopwatch,
    Calculator,
    MicCameraPrivacy,
    FocusMode,
    QuickAppLauncher,
    AudioVisualizer,
    CustomShortcuts,
    Updates,
    Reminders,
    ScreenRecording,
    AdminPrompts,
    LockKeys,
    VolumeBrightnessOsd,
    Screenshots
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ActivityPriority
{
    Ambient = 0,
    Media = 1,
    BackgroundProgress = 2,
    High = 3,
    Critical = 4
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ActivityKind
{
    Music,
    Notification,
    Download,
    FileTransfer,
    Meeting,
    Installation,
    CodingAgent,
    Build,
    TestExecution,
    Deployment,
    Bluetooth,
    Gaming,
    Timer,
    Focus,
    PrivacyIndicator,
    SystemAlert,
    CustomExternal
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ActivityLifecycleState
{
    Active,
    Paused,
    Completed,
    Failed,
    Dismissed
}

public sealed class DynamicIslandPreset
{
    public string SchemaVersion { get; set; } = "1.0.0";
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = "Fluent Dark Pill";
    public string Description { get; set; } = string.Empty;
    public string Author { get; set; } = "Local User";
    public bool IsBuiltIn { get; set; }
    public DateTimeOffset ModifiedUtc { get; set; } = DateTimeOffset.UtcNow;
    public DynamicIslandConfig Config { get; set; } = new();

    public DynamicIslandPreset Clone()
    {
        var json = JsonSerializer.Serialize(this);
        return JsonSerializer.Deserialize<DynamicIslandPreset>(json)
            ?? throw new InvalidOperationException("Failed to clone DynamicIslandPreset.");
    }
}

public sealed class DynamicIslandConfig
{
    public bool FollowActiveTheme { get; set; } = true;
    public IslandVisualStyle VisualStyle { get; set; } = IslandVisualStyle.FluentPill;

    // Dimensions & Geometry
    public double CompactWidth { get; set; } = 178;
    public double CompactHeight { get; set; } = 30;
    public double ExpandedWidth { get; set; } = 392;
    public double ExpandedHeight { get; set; } = 222;
    public double CornerRadius { get; set; } = 17;

    // Positioning & Monitors
    public IslandAnchorPosition Anchor { get; set; } = IslandAnchorPosition.TopCenter;
    public int MonitorIndex { get; set; } = 0; // 0 = Primary
    public double OffsetX { get; set; } = 0;
    public double OffsetY { get; set; } = 12;

    // Appearance & Typography
    public string BackgroundHex { get; set; } = "#060608";
    public string BorderHex { get; set; } = "#2E2E36";
    public string AccentHex { get; set; } = "#D71920";
    public string TextHex { get; set; } = "#F6F6F8";
    public string SecondaryTextHex { get; set; } = "#A4A4AE";
    public string IconHex { get; set; } = "#F6F6F8";
    public double Opacity { get; set; } = 0.94;
    public double BlurStrength { get; set; } = 0.65;
    public bool ShadowEnabled { get; set; } = true;
    public double ShadowOpacity { get; set; } = 0.42;
    public string FontFamily { get; set; } = "Segoe UI Variable Text";
    public double FontSize { get; set; } = 13;

    // Compact Icon & Element Placement
    public IslandSlotPosition OrbSlot { get; set; } = IslandSlotPosition.Left;
    public IslandSlotPosition ArtGlyphSlot { get; set; } = IslandSlotPosition.Left;
    public IslandSlotPosition TitleClockSlot { get; set; } = IslandSlotPosition.Center;
    public IslandSlotPosition DateBadgeSlot { get; set; } = IslandSlotPosition.Right;
    public IslandSlotPosition VisualizerSlot { get; set; } = IslandSlotPosition.Right;
    public bool ExpandedTabBarTop { get; set; }

    // Behavior & Reliability
    public bool AlwaysOnTop { get; set; } = true;
    public bool PinExpanded { get; set; }
    public bool ShowLyricsInCompact { get; set; }
    public bool ShowWeatherInCompact { get; set; }
    public string ClockCharacter { get; set; } = "Minimal";
    public bool ReactToClock { get; set; } = true;
    public int LyricsSyncOffsetMs { get; set; }
    public bool AutoHideWhenIdle { get; set; }
    public bool ExpandOnHover { get; set; } = true;
    public int AutoCollapseSeconds { get; set; } = 8;
    public int DefaultNotificationSeconds { get; set; } = 6;
    public bool ExpandOnHighPriority { get; set; } = true;
    public bool SuppressInFullscreen { get; set; } = true;
    public bool PrivacyRedactInNotifications { get; set; }
    public IslandExpansionSpeed ExpansionSpeed { get; set; } = IslandExpansionSpeed.Balanced;
    public List<string> ExcludedProcessNames { get; set; } = [];

    // Module toggles & per-module priorities
    public List<IslandModulePreference> Modules { get; set; } = CreateDefaultModulePreferences();

    public static List<IslandModulePreference> CreateDefaultModulePreferences() =>
        Enum.GetValues<IslandModuleId>().Select(id => new IslandModulePreference
        {
            ModuleId = id,
            DisplayName = GetDefaultDisplayName(id),
            IsEnabled = true,
            ShowInCompactMode = id is IslandModuleId.MusicPlayer
                                    or IslandModuleId.MicCameraPrivacy
                                    or IslandModuleId.TimerAndStopwatch
                                    or IslandModuleId.DownloadProgress
                                    or IslandModuleId.FocusMode
                                    or IslandModuleId.Updates
                                    or IslandModuleId.LockKeys
                                    or IslandModuleId.VolumeBrightnessOsd
                                    or IslandModuleId.Screenshots,
            PriorityWeight = id switch
            {
                IslandModuleId.MicCameraPrivacy => 100,
                IslandModuleId.WindowsNotifications => 85,
                IslandModuleId.TimerAndStopwatch => 80,
                IslandModuleId.DownloadProgress or IslandModuleId.FileTransferProgress or IslandModuleId.AppInstallProgress => 70,
                IslandModuleId.MusicPlayer => 50,
                _ => 30
            }
        }).ToList();

    private static string GetDefaultDisplayName(IslandModuleId id) => id switch
    {
        IslandModuleId.MusicPlayer => "Music Player (SMTC)",
        IslandModuleId.WindowsNotifications => "Notifications Feed",
        IslandModuleId.DownloadProgress => "Download Monitor",
        IslandModuleId.FileTransferProgress => "File Transfer Progress",
        IslandModuleId.AppInstallProgress => "App Install Progress",
        IslandModuleId.CpuMonitor => "CPU Usage",
        IslandModuleId.GpuMonitor => "GPU Usage",
        IslandModuleId.RamMonitor => "RAM Usage",
        IslandModuleId.TemperatureMonitor => "Temperature Probe",
        IslandModuleId.BatteryMonitor => "Battery & Power",
        IslandModuleId.NetworkSpeedMonitor => "Network Speed",
        IslandModuleId.ClipboardHistory => "Clipboard History",
        IslandModuleId.ScreenshotShortcut => "Screenshot Shortcut",
        IslandModuleId.TimerAndStopwatch => "Timer & Stopwatch",
        IslandModuleId.Calculator => "Quick Calculator",
        IslandModuleId.MicCameraPrivacy => "Mic & Camera Privacy",
        IslandModuleId.FocusMode => "Focus Mode",
        IslandModuleId.QuickAppLauncher => "Quick App Launcher",
        IslandModuleId.AudioVisualizer => "Audio Visualizer (WASAPI)",
        IslandModuleId.CustomShortcuts => "Custom Shortcuts",
        IslandModuleId.Updates => "Updates",
        IslandModuleId.Reminders => "Reminders",
        IslandModuleId.ScreenRecording => "Screen Recording",
        IslandModuleId.AdminPrompts => "Admin Prompts",
        IslandModuleId.LockKeys => "Lock Keys (Caps/Num)",
        IslandModuleId.VolumeBrightnessOsd => "Volume & Brightness",
        IslandModuleId.Screenshots => "Screenshots",
        _ => id.ToString()
    };

    public void EnsureAllModulesPresent()
    {
        var existing = Modules.Select(m => m.ModuleId).ToHashSet();
        foreach (var def in CreateDefaultModulePreferences())
        {
            if (existing.Add(def.ModuleId))
            {
                Modules.Add(def);
            }
        }
    }
}

public sealed class IslandModulePreference
{
    public IslandModuleId ModuleId { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public bool IsEnabled { get; set; } = true;
    public bool ShowInCompactMode { get; set; }
    public int PriorityWeight { get; set; } = 50;
}

public sealed class IslandActivity
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12];
    public string GroupKey { get; set; } = "default";
    public string SourceApp { get; set; } = "System";
    public IslandModuleId SourceModule { get; set; }
    public ActivityKind Kind { get; set; }
    public ActivityPriority Priority { get; set; } = ActivityPriority.Media;
    public string Title { get; set; } = string.Empty;
    public string Subtitle { get; set; } = string.Empty;
    public string IconGlyph { get; set; } = "\uE946";
    public string? AccentHex { get; set; }
    public double? Progress { get; set; }
    public bool IsIndeterminate { get; set; }
    public bool AutoExpand { get; set; }
    public bool IsTransient { get; set; }
    public int GroupCount { get; set; } = 1;
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ExpiresUtc { get; set; }
    public ActivityLifecycleState State { get; set; } = ActivityLifecycleState.Active;
    public Dictionary<string, string> Metadata { get; set; } = [];
    public List<ActivityActionDescriptor> Actions { get; set; } = [];
}

public sealed record ActivityHistoryRecord(
    string ActivityId,
    ActivityKind Kind,
    string SourceApp,
    string Title,
    string Subtitle,
    ActivityLifecycleState FinalState,
    DateTimeOffset CreatedUtc,
    DateTimeOffset EndedUtc);

public sealed record AudioSessionAppInfo(
    string SessionId,
    uint ProcessId,
    string ProcessName,
    string DisplayName,
    float Volume,
    bool IsMuted,
    bool IsSystemSounds);

public sealed record BluetoothDeviceSummary(
    string DeviceId,
    string Name,
    bool IsConnected,
    int? BatteryPercent,
    string TransportKind);

public sealed class DropZoneFileItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public string FileName { get; set; } = string.Empty;
    public string FullPath { get; set; } = string.Empty;
    public bool IsDirectory { get; set; }
    public long SizeBytes { get; set; }
    public DateTimeOffset AddedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ExpiresAtUtc { get; set; }
}

public sealed class ActivityActionDescriptor
{
    public string ActionId { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string ActionType { get; set; } = "Dismiss";
}

public sealed class DeveloperActivityPayload
{
    public string SchemaVersion { get; set; } = "1.0.0";
    public string PublisherId { get; set; } = string.Empty;
    public string PublisherName { get; set; } = string.Empty;
    public string ActivityId { get; set; } = string.Empty;
    public ActivityKind Kind { get; set; } = ActivityKind.CustomExternal;
    public ActivityPriority Priority { get; set; } = ActivityPriority.BackgroundProgress;
    public string Title { get; set; } = string.Empty;
    public string Subtitle { get; set; } = string.Empty;
    public string IconGlyph { get; set; } = "\uE896";
    public string? AccentHex { get; set; }
    public double? Progress { get; set; }
    public bool IsIndeterminate { get; set; }
    public int DurationSeconds { get; set; }
    public bool AutoExpand { get; set; }
    public List<ActivityActionDescriptor> Actions { get; set; } = [];
}

public sealed record MediaSessionSnapshot(
    bool HasActiveSession,
    bool IsPlaying,
    string SourceAppId,
    string Title,
    string Artist,
    string AlbumTitle,
    TimeSpan Position,
    TimeSpan Duration,
    byte[]? ThumbnailBytes);

public sealed record SystemTelemetrySnapshot(
    double CpuPercent,
    double RamPercent,
    double RamUsedGb,
    double RamTotalGb,
    double? GpuPercent,
    double? TemperatureCelsius,
    string TemperatureStatusNote,
    int? BatteryPercent,
    bool IsOnAcPower,
    bool IsBatterySaverOn,
    double NetworkDownloadKbps,
    double NetworkUploadKbps,
    DateTimeOffset CapturedAtUtc);

public sealed record PrivacyStatusSnapshot(
    bool IsMicrophoneActive,
    string? MicrophoneAppName,
    bool IsCameraActive,
    string? CameraAppName);

public sealed record ClipboardHistoryEntry(
    string Id,
    string PreviewText,
    string FullText,
    DateTimeOffset CapturedAtUtc);

public sealed class CustomShortcutItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public string Label { get; set; } = string.Empty;
    public string Target { get; set; } = string.Empty;
    public string Arguments { get; set; } = string.Empty;
    public string IconGlyph { get; set; } = "\uE71B";
}

public sealed record ModuleHealthInfo(
    IslandModuleId ModuleId,
    string Name,
    bool IsEnabled,
    bool IsHealthy,
    string StatusNote);
