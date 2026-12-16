using System.Text.Json;
using System.Text.Json.Serialization;

namespace WinPersonalization.Core.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ThemeModePreference
{
    Dark,
    Light
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum BackdropStyle
{
    Mica,
    MicaAlt,
    Acrylic,
    Solid
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum WallpaperKind
{
    Gradient,
    Solid,
    StaticImage,
    AnimatedShader,
    Video
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AnimationSpeedProfile
{
    Snappy,
    Balanced,
    Relaxed,
    Reduced
}

/// <summary>
/// Versioned JSON theme specification (v1.0.0). Declarative data only; never executable code.
/// </summary>
public sealed class ThemeManifest
{
    public string SchemaVersion { get; set; } = AppMetadata.ThemeSchemaVersion;
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = "Untitled Theme";
    public string Description { get; set; } = string.Empty;
    public string Author { get; set; } = "Local User";
    public string Version { get; set; } = "1.0.0";
    public string Category { get; set; } = "Custom";
    public bool IsBuiltIn { get; set; }
    public ThemeModePreference PreferredMode { get; set; } = ThemeModePreference.Dark;
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset ModifiedUtc { get; set; } = DateTimeOffset.UtcNow;

    public ThemeColorPalette Colors { get; set; } = new();
    public WindowAppearanceSettings WindowAppearance { get; set; } = new();
    public TypographySettings Typography { get; set; } = new();
    public WallpaperSettings Wallpaper { get; set; } = new();
    public PackReference IconPack { get; set; } = new() { PackId = "fluent-default", Name = "Windows 11 Fluent", StyleHint = "Native" };
    public PackReference CursorPack { get; set; } = new() { PackId = "windows-default", Name = "Windows Default", StyleHint = "Standard" };
    public WidgetLayoutSettings Widgets { get; set; } = new();
    public AnimationSettings Animations { get; set; } = new();
    public ThemeCompatibility Compatibility { get; set; } = new();

    public ThemeManifest Clone()
    {
        var json = JsonSerializer.Serialize(this);
        return JsonSerializer.Deserialize<ThemeManifest>(json)
            ?? throw new InvalidOperationException("Failed to clone ThemeManifest.");
    }
}

public sealed class ThemeColorPalette
{
    public string Primary { get; set; } = "#0E3126";
    public string Secondary { get; set; } = "#164435";
    public string Accent { get; set; } = "#A55704";
    public string Background { get; set; } = "#09251C";
    public string Surface { get; set; } = "#0D2D23";
    public string Text { get; set; } = "#F8EADC";
}

public sealed class WindowAppearanceSettings
{
    public double CornerRadius { get; set; } = 10;
    public double BorderThickness { get; set; } = 1;
    public string BorderColor { get; set; } = "#255846";
    public BackdropStyle BackdropStyle { get; set; } = BackdropStyle.Mica;
    public TransparencySettings Transparency { get; set; } = new();
    public ShadowSettings Shadows { get; set; } = new();
}

public sealed class TransparencySettings
{
    public double WindowOpacity { get; set; } = 0.92;
    public double TaskbarOpacity { get; set; } = 0.80;
    public double BlurIntensity { get; set; } = 0.65;
}

public sealed class ShadowSettings
{
    public bool Enabled { get; set; } = true;
    public double Elevation { get; set; } = 16;
    public double Opacity { get; set; } = 0.36;
}

public sealed class TypographySettings
{
    public string FontFamily { get; set; } = "Segoe UI Variable Text";
    public string MonoFontFamily { get; set; } = "Cascadia Mono";
    public double BaseFontSize { get; set; } = 14;
    public double HeadingScale { get; set; } = 1.35;
}

public sealed class WallpaperSettings
{
    public WallpaperKind Kind { get; set; } = WallpaperKind.Gradient;
    public string PrimaryColor { get; set; } = "#09251C";
    public string SecondaryColor { get; set; } = "#144233";
    public string AccentGlowColor { get; set; } = "#A55704";
    public string FitMode { get; set; } = "Fill";
    public string? AssetPath { get; set; }
}

public sealed class PackReference
{
    public string PackId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string StyleHint { get; set; } = string.Empty;
}

public sealed class WidgetLayoutSettings
{
    public string PresetName { get; set; } = "Minimal Status";
    public bool ShowClockWidget { get; set; } = true;
    public bool ShowSystemWidget { get; set; } = true;
    public double Opacity { get; set; } = 0.86;
    public double CornerRadius { get; set; } = 10;
}

public sealed class AnimationSettings
{
    public AnimationSpeedProfile SpeedProfile { get; set; } = AnimationSpeedProfile.Balanced;
    public bool ReduceMotion { get; set; }
}

public sealed class ThemeCompatibility
{
    public string MinAppVersion { get; set; } = "0.1.0";
    public int MinWindowsBuild { get; set; } = 19041;
}
