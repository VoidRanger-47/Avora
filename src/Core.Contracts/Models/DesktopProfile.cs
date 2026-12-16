namespace WinPersonalization.Core.Models;

[Flags]
public enum ThemeComponentFlags
{
    None = 0,
    Colors = 1 << 0,
    Typography = 1 << 1,
    WindowAppearance = 1 << 2,
    Wallpaper = 1 << 3,
    Icons = 1 << 4,
    Cursors = 1 << 5,
    Widgets = 1 << 6,
    Animations = 1 << 7,
    All = Colors | Typography | WindowAppearance | Wallpaper | Icons | Cursors | Widgets | Animations
}

public sealed class DesktopProfile
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string BaseThemeId { get; set; } = string.Empty;
    public ThemeComponentFlags ActiveComponents { get; set; } = ThemeComponentFlags.All;
    public DateTimeOffset UpdatedUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class RollbackSnapshot
{
    public string SnapshotId { get; set; } = Guid.NewGuid().ToString("N");
    public string Reason { get; set; } = string.Empty;
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
    public string SerializedStateJson { get; set; } = "{}";
}

public sealed record ThemeValidationResult(bool IsValid, IReadOnlyList<string> Errors, IReadOnlyList<string> Warnings);

public sealed record ComponentDependencyResult(bool IsCompatible, IReadOnlyList<string> Notes);
