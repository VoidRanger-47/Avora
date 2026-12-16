using System.Text.Json;
using System.Text.RegularExpressions;
using WinPersonalization.Core;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Customization;

/// <summary>
/// Validates, exports, and imports declarative versioned ThemeManifest JSON files
/// with zero code execution and strict schema/range/safety verification.
/// </summary>
public sealed partial class ThemeArchiveService : IThemeArchiveService
{
    private const int MaxJsonLengthBytes = 512 * 1024;

    private static readonly string[] ForbiddenContentMarkers =
    [
        "javascript:",
        "vbscript:",
        "<script",
        "data:text/html",
        "powershell",
        "cmd.exe",
        "mshta",
        "wscript",
        "cscript",
        "rundll32"
    ];

    private static readonly JsonSerializerOptions ExportOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private static readonly JsonSerializerOptions ImportOptions = new()
    {
        MaxDepth = 16,
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = false,
        ReadCommentHandling = JsonCommentHandling.Disallow
    };

    private readonly IDiagnosticLogger? _logger;

    public ThemeArchiveService(IDiagnosticLogger? logger = null)
    {
        _logger = logger;
    }

    public string ExportThemeJson(ThemeManifest theme)
    {
        ArgumentNullException.ThrowIfNull(theme);

        var copy = theme.Clone();
        if (string.IsNullOrWhiteSpace(copy.SchemaVersion))
        {
            copy.SchemaVersion = AppMetadata.ThemeSchemaVersion;
        }

        if (string.IsNullOrWhiteSpace(copy.Id))
        {
            copy.Id = $"theme-{Guid.NewGuid().ToString("N")[..8]}";
        }

        var json = JsonSerializer.Serialize(copy, ExportOptions);
        _logger?.Info(nameof(ThemeArchiveService), $"Exported theme '{copy.Name}' ({copy.Id}) to declarative JSON.");
        return json;
    }

    public (bool Success, ThemeManifest? Theme, string Message) ImportThemeJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return (false, null, "Theme JSON payload is empty.");
        }

        if (System.Text.Encoding.UTF8.GetByteCount(json) > MaxJsonLengthBytes)
        {
            return (false, null, $"Theme JSON exceeds maximum allowed size ({MaxJsonLengthBytes / 1024} KB).");
        }

        try
        {
            using var doc = JsonDocument.Parse(json, new JsonDocumentOptions
            {
                MaxDepth = 16,
                AllowTrailingCommas = false,
                CommentHandling = JsonCommentHandling.Disallow
            });

            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return (false, null, "Theme JSON root must be a JSON object.");
            }

            if (FindUnsafeJsonElement(doc.RootElement, out var safetyReason))
            {
                _logger?.Warning(nameof(ThemeArchiveService), $"Rejected unsafe theme JSON payload: {safetyReason}");
                return (false, null, safetyReason);
            }
        }
        catch (JsonException ex)
        {
            return (false, null, $"Malformed JSON syntax: {ex.Message}");
        }

        ThemeManifest? theme;
        try
        {
            theme = JsonSerializer.Deserialize<ThemeManifest>(json, ImportOptions);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            return (false, null, $"Invalid ThemeManifest structure: {ex.Message}");
        }

        if (theme is null)
        {
            return (false, null, "Theme JSON deserialized to null.");
        }

        NormalizeNestedObjects(theme);

        var validationErrors = ValidateImportedManifest(theme);
        if (validationErrors.Count > 0)
        {
            var summary = string.Join(" ", validationErrors);
            _logger?.Warning(nameof(ThemeArchiveService), $"Theme import validation failed: {summary}");
            return (false, null, summary);
        }

        if (string.IsNullOrWhiteSpace(theme.Id))
        {
            theme.Id = $"imported-{Guid.NewGuid().ToString("N")[..8]}";
        }

        theme.IsBuiltIn = false;
        theme.ModifiedUtc = DateTimeOffset.UtcNow;

        _logger?.Info(nameof(ThemeArchiveService), $"Validated and imported declarative theme '{theme.Name}' ({theme.Id}).");
        return (true, theme, $"Imported '{theme.Name}' (Schema v{theme.SchemaVersion}).");
    }

    private static bool FindUnsafeJsonElement(JsonElement element, out string reason)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var prop in element.EnumerateObject())
                {
                    if (string.Equals(prop.Name, "$type", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(prop.Name, "__type", StringComparison.OrdinalIgnoreCase))
                    {
                        reason = $"Rejected disallowed polymorphic metadata property '{prop.Name}'.";
                        return true;
                    }

                    if (FindUnsafeJsonElement(prop.Value, out reason))
                    {
                        return true;
                    }
                }
                break;

            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    if (FindUnsafeJsonElement(item, out reason))
                    {
                        return true;
                    }
                }
                break;

            case JsonValueKind.String:
                var text = element.GetString();
                if (!string.IsNullOrEmpty(text))
                {
                    foreach (var marker in ForbiddenContentMarkers)
                    {
                        if (text.Contains(marker, StringComparison.OrdinalIgnoreCase))
                        {
                            reason = $"Rejected potentially unsafe executable/script marker '{marker}'.";
                            return true;
                        }
                    }
                }
                break;
        }

        reason = string.Empty;
        return false;
    }

    private static void NormalizeNestedObjects(ThemeManifest theme)
    {
        theme.Colors ??= new ThemeColorPalette();
        theme.WindowAppearance ??= new WindowAppearanceSettings();
        theme.WindowAppearance.Transparency ??= new TransparencySettings();
        theme.WindowAppearance.Shadows ??= new ShadowSettings();
        theme.Typography ??= new TypographySettings();
        theme.Wallpaper ??= new WallpaperSettings();
        theme.IconPack ??= new PackReference();
        theme.CursorPack ??= new PackReference();
        theme.Widgets ??= new WidgetLayoutSettings();
        theme.Animations ??= new AnimationSettings();
        theme.Compatibility ??= new ThemeCompatibility();
    }

    private static List<string> ValidateImportedManifest(ThemeManifest theme)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(theme.SchemaVersion))
        {
            errors.Add("SchemaVersion is required.");
        }
        else if (!Version.TryParse(theme.SchemaVersion, out var schemaVer) || schemaVer.Major != 1)
        {
            errors.Add($"Unsupported SchemaVersion '{theme.SchemaVersion}'. Expected 1.x.");
        }

        if (string.IsNullOrWhiteSpace(theme.Name) || theme.Name.Trim().Length > 120)
        {
            errors.Add("Theme Name is required and must be 120 characters or fewer.");
        }

        if (!string.IsNullOrWhiteSpace(theme.Id) &&
            (theme.Id.Contains("..", StringComparison.Ordinal) ||
             theme.Id.Contains('/') ||
             theme.Id.Contains('\\') ||
             theme.Id.Any(char.IsControl)))
        {
            errors.Add("Theme Id contains invalid path or control characters.");
        }

        ValidateHex(theme.Colors.Primary, "Colors.Primary", errors);
        ValidateHex(theme.Colors.Secondary, "Colors.Secondary", errors);
        ValidateHex(theme.Colors.Accent, "Colors.Accent", errors);
        ValidateHex(theme.Colors.Background, "Colors.Background", errors);
        ValidateHex(theme.Colors.Surface, "Colors.Surface", errors);
        ValidateHex(theme.Colors.Text, "Colors.Text", errors);
        ValidateHex(theme.WindowAppearance.BorderColor, "WindowAppearance.BorderColor", errors);
        ValidateHex(theme.Wallpaper.PrimaryColor, "Wallpaper.PrimaryColor", errors);
        ValidateHex(theme.Wallpaper.SecondaryColor, "Wallpaper.SecondaryColor", errors);

        if (!string.IsNullOrWhiteSpace(theme.Wallpaper.AccentGlowColor))
        {
            ValidateHex(theme.Wallpaper.AccentGlowColor, "Wallpaper.AccentGlowColor", errors);
        }

        if (theme.WindowAppearance.CornerRadius is < 0 or > 24)
        {
            errors.Add("WindowAppearance.CornerRadius must be between 0 and 24.");
        }

        if (theme.WindowAppearance.BorderThickness is < 0 or > 8)
        {
            errors.Add("WindowAppearance.BorderThickness must be between 0 and 8.");
        }

        if (theme.WindowAppearance.Transparency.WindowOpacity is < 0.2 or > 1.0)
        {
            errors.Add("Transparency.WindowOpacity must be between 0.2 and 1.0.");
        }

        if (theme.WindowAppearance.Transparency.TaskbarOpacity is < 0.2 or > 1.0)
        {
            errors.Add("Transparency.TaskbarOpacity must be between 0.2 and 1.0.");
        }

        if (theme.WindowAppearance.Transparency.BlurIntensity is < 0.0 or > 1.0)
        {
            errors.Add("Transparency.BlurIntensity must be between 0.0 and 1.0.");
        }

        if (theme.Typography.BaseFontSize is < 10 or > 24)
        {
            errors.Add("Typography.BaseFontSize must be between 10 and 24.");
        }

        if (theme.Typography.HeadingScale is < 1.0 or > 2.5)
        {
            errors.Add("Typography.HeadingScale must be between 1.0 and 2.5.");
        }

        if (theme.Widgets.Opacity is < 0.2 or > 1.0)
        {
            errors.Add("Widgets.Opacity must be between 0.2 and 1.0.");
        }

        if (theme.Widgets.CornerRadius is < 0 or > 24)
        {
            errors.Add("Widgets.CornerRadius must be between 0 and 24.");
        }

        return errors;
    }

    private static void ValidateHex(string? hex, string fieldName, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(hex) || !HexColorRegex().IsMatch(hex))
        {
            errors.Add($"{fieldName} ('{hex}') must be a valid #RGB, #RRGGBB, or #AARRGGBB color.");
        }
    }

    [GeneratedRegex("^#([0-9A-Fa-f]{3}|[0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})$")]
    private static partial Regex HexColorRegex();
}
