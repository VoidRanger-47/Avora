namespace WinPersonalization.Core.Models;

/// <summary>
/// Read-only snapshot of the current Windows environment inspected via safe official APIs.
/// </summary>
public sealed record WindowsEnvironmentSnapshot(
    string OsDisplayName,
    int BuildNumber,
    string DisplayVersion,
    bool AppsUseLightTheme,
    bool SystemUsesLightTheme,
    string SystemAccentHex,
    string? CurrentWallpaperPath,
    bool IsProcessElevated,
    bool IsMicaSupported,
    bool IsAcrylicSupported,
    DateTimeOffset CapturedAtUtc);
