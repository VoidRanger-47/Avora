using System.Text.Json.Serialization;

namespace WinPersonalization.Core.Models;

/// <summary>
/// Options controlling safe, reversible user-scoped Windows OS appearance application.
/// </summary>
public sealed class WindowsApplyOptions
{
    public bool ApplyAppsThemeMode { get; set; } = true;
    public bool ApplySystemThemeMode { get; set; } = true;
    public bool ApplyWallpaper { get; set; } = true;
    public bool ApplyCursorScheme { get; set; }
    public string CursorSchemeName { get; set; } = "System Default";
    public bool CreateRollbackSnapshot { get; set; } = true;
}

/// <summary>
/// Exact user-scoped Windows appearance snapshot captured before OS writes for lossless rollback.
/// </summary>
public sealed class WindowsOsRollbackState
{
    public bool AppsUseLightTheme { get; set; }
    public bool SystemUsesLightTheme { get; set; }
    public string CursorSchemeName { get; set; } = "Windows Default";
    public Dictionary<string, string> CursorRegistryValues { get; set; } = [];
    public string? WallpaperPath { get; set; }
    public string WallpaperStyle { get; set; } = "10";
    public string TileWallpaper { get; set; } = "0";
    public DateTimeOffset CapturedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed record WindowsPersonalizationApplyResult(
    bool Succeeded,
    string? RollbackSnapshotId,
    string Summary,
    IReadOnlyList<string> AppliedChanges,
    IReadOnlyList<string> Warnings);

public sealed record FpsTelemetryReading(
    double Fps,
    double? FrameTimeMs,
    double? OnePercentLowFps,
    string SourceLabel,
    DateTimeOffset CapturedUtc);

public sealed record LanCompanionStatus(
    bool IsListening,
    int Port,
    int ActiveAuthenticatedClients,
    string LastEventMessage);

public sealed class ReleaseManifestDto
{
    public string SchemaVersion { get; set; } = "1.0.0";
    public string Version { get; set; } = string.Empty;
    public string ReleaseDateUtc { get; set; } = string.Empty;
    public string AssetFileName { get; set; } = string.Empty;
    public string Sha256 { get; set; } = string.Empty;
    public string ReleaseNotes { get; set; } = string.Empty;
    public string? MinWindowsBuild { get; set; }
}

public sealed record UpdateCheckResult(
    bool IsUpdateAvailable,
    bool IsPackageVerified,
    string CurrentVersion,
    string LatestVersion,
    string Summary,
    ReleaseManifestDto? Manifest);

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum HotkeyAction
{
    OpenCommandPalette,
    ToggleDynamicIsland,
    ToggleTopShellBars,
    TerminateAllAvora
}

public sealed record GlobalHotkeyBinding(
    int Id,
    HotkeyAction Action,
    uint Modifiers,
    uint VirtualKey,
    string DisplayShortcut,
    bool IsRegistered);
