using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using WinPersonalization.Core;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Extensions;

/// <summary>
/// Offline-first local theme catalog combining verified built-in packages and validated
/// user-imported declarative theme JSON manifests. Performs zero fake cloud downloads.
/// </summary>
public sealed partial class LocalMarketplaceService : IThemeMarketplace
{
    private const int MaxThemeJsonBytes = 131_072;

    private static readonly string[] ForbiddenJsonMembers =
        ["$type", "assembly", "executable", "script", "command", "powershell", "eval"];

    private static readonly string[] ForbiddenTextSchemes =
        ["javascript:", "vbscript:", "powershell:", "cmd:", "mshta:"];

    private static readonly HashSet<string> SafeMediaExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".webp", ".bmp", ".mp4", ".webm"
    };

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly IThemeStorage? _themeStorage;
    private readonly IDiagnosticLogger? _logger;
    private readonly List<ThemeManifest> _importedThemes = [];

    public LocalMarketplaceService(
        IThemeStorage? themeStorage = null,
        IDiagnosticLogger? logger = null,
        string? catalogDirectoryPath = null)
    {
        _themeStorage = themeStorage;
        _logger = logger;
        CatalogDirectoryPath = string.IsNullOrWhiteSpace(catalogDirectoryPath)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                AppMetadata.LocalDataFolderName,
                "marketplace")
            : catalogDirectoryPath;
        ImportedCatalogFilePath = Path.Combine(CatalogDirectoryPath, "imported-packages.json");
        Directory.CreateDirectory(CatalogDirectoryPath);
    }

    public string CatalogDirectoryPath { get; }
    public string ImportedCatalogFilePath { get; }

    public bool IsCloudSyncConfigured => false;

    public async Task<IReadOnlyList<MarketplaceListingSummary>> SearchLocalCatalogAsync(
        string? query,
        string? category,
        CancellationToken cancellationToken = default)
    {
        var entries = await BuildUnifiedCatalogAsync(cancellationToken).ConfigureAwait(false);
        var normalizedQuery = query?.Trim();
        var normalizedCategory = category?.Trim();

        IEnumerable<MarketplaceListingSummary> filtered = entries;

        if (!string.IsNullOrWhiteSpace(normalizedCategory) &&
            !string.Equals(normalizedCategory, "All", StringComparison.OrdinalIgnoreCase))
        {
            filtered = filtered.Where(item =>
                string.Equals(item.Category, normalizedCategory, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(normalizedQuery))
        {
            filtered = filtered.Where(item =>
                item.PackageId.Contains(normalizedQuery, StringComparison.OrdinalIgnoreCase)
                || item.Name.Contains(normalizedQuery, StringComparison.OrdinalIgnoreCase)
                || item.Creator.Contains(normalizedQuery, StringComparison.OrdinalIgnoreCase)
                || item.Category.Contains(normalizedQuery, StringComparison.OrdinalIgnoreCase)
                || item.Description.Contains(normalizedQuery, StringComparison.OrdinalIgnoreCase));
        }

        return filtered
            .OrderByDescending(e => e.IsVerifiedSafePackage)
            .ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<(bool Success, ThemeManifest? Theme, string Message)> ImportLocalThemeJsonAsync(
        string jsonManifest,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(jsonManifest))
        {
            return (false, null, "Theme JSON manifest cannot be empty.");
        }

        if (jsonManifest.Length > MaxThemeJsonBytes)
        {
            return (false, null, $"Theme JSON exceeds maximum size ({MaxThemeJsonBytes} bytes).");
        }

        ThemeManifest? theme;
        try
        {
            using var doc = JsonDocument.Parse(jsonManifest);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return (false, null, "Theme manifest root must be a JSON object.");
            }

            if (ContainsForbiddenMember(doc.RootElement, out var offending))
            {
                return (false, null, $"Rejected unsafe theme field '{offending}'. Theme packages must be strictly declarative.");
            }

            theme = JsonSerializer.Deserialize<ThemeManifest>(jsonManifest, SerializerOptions);
        }
        catch (JsonException ex)
        {
            return (false, null, $"Invalid theme JSON syntax: {ex.Message}");
        }

        if (theme is null)
        {
            return (false, null, "Could not deserialize ThemeManifest.");
        }

        var (isValid, validationError) = ValidateDeclarativeTheme(theme);
        if (!isValid)
        {
            return (false, null, validationError);
        }

        theme.IsBuiltIn = false;
        if (string.IsNullOrWhiteSpace(theme.Id))
        {
            theme.Id = $"local-{Guid.NewGuid().ToString("N")[..8]}";
        }
        else
        {
            theme.Id = theme.Id.Trim();
        }

        theme.Name = theme.Name.Trim();
        theme.Author = string.IsNullOrWhiteSpace(theme.Author) ? "Local User" : theme.Author.Trim();
        theme.Category = string.IsNullOrWhiteSpace(theme.Category) ? "Custom" : theme.Category.Trim();
        theme.Version = string.IsNullOrWhiteSpace(theme.Version) ? "1.0.0" : theme.Version.Trim();
        theme.ModifiedUtc = DateTimeOffset.UtcNow;

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await EnsureImportedLoadedUnlockedAsync(cancellationToken).ConfigureAwait(false);
            lock (_importedThemes)
            {
                var idx = _importedThemes.FindIndex(t => string.Equals(t.Id, theme.Id, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0)
                {
                    _importedThemes[idx] = theme.Clone();
                }
                else
                {
                    _importedThemes.Add(theme.Clone());
                }
            }

            await PersistImportedAtomicallyUnlockedAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }

        if (_themeStorage is not null)
        {
            await _themeStorage.SaveThemeAsync(theme.Clone(), cancellationToken).ConfigureAwait(false);
        }

        _logger?.Info(nameof(LocalMarketplaceService), $"Imported declarative theme package '{theme.Name}' ({theme.Id} v{theme.Version}).");
        return (true, theme.Clone(), $"Imported local theme '{theme.Name}' ({theme.Id}).");
    }

    public async Task<ThemeManifest?> GetCatalogThemeManifestAsync(string packageId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(packageId))
        {
            return null;
        }

        if (_themeStorage is not null)
        {
            var stored = await _themeStorage.GetThemeByIdAsync(packageId, cancellationToken).ConfigureAwait(false);
            if (stored is not null)
            {
                return stored;
            }
        }

        await EnsureImportedLoadedAsync(cancellationToken).ConfigureAwait(false);
        lock (_importedThemes)
        {
            var imported = _importedThemes.FirstOrDefault(t => string.Equals(t.Id, packageId, StringComparison.OrdinalIgnoreCase));
            if (imported is not null)
            {
                return imported.Clone();
            }
        }

        return CreateVerifiedBuiltinCatalogThemes()
            .FirstOrDefault(t => string.Equals(t.Id, packageId, StringComparison.OrdinalIgnoreCase))
            ?.Clone();
    }

    private async Task<List<MarketplaceListingSummary>> BuildUnifiedCatalogAsync(CancellationToken cancellationToken)
    {
        var map = new Dictionary<string, MarketplaceListingSummary>(StringComparer.OrdinalIgnoreCase);

        foreach (var builtIn in CreateVerifiedBuiltinCatalogThemes())
        {
            map[builtIn.Id] = ToSummary(builtIn, isVerifiedSafePackage: true);
        }

        if (_themeStorage is not null)
        {
            var storedThemes = await _themeStorage.GetThemesAsync(cancellationToken).ConfigureAwait(false);
            foreach (var stored in storedThemes)
            {
                var verified = stored.IsBuiltIn && map.ContainsKey(stored.Id);
                map[stored.Id] = ToSummary(stored, isVerifiedSafePackage: verified || ValidateDeclarativeTheme(stored).IsValid);
            }
        }

        await EnsureImportedLoadedAsync(cancellationToken).ConfigureAwait(false);
        lock (_importedThemes)
        {
            foreach (var imported in _importedThemes)
            {
                map[imported.Id] = ToSummary(imported, isVerifiedSafePackage: ValidateDeclarativeTheme(imported).IsValid);
            }
        }

        return map.Values.ToList();
    }

    private async Task EnsureImportedLoadedAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await EnsureImportedLoadedUnlockedAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task EnsureImportedLoadedUnlockedAsync(CancellationToken cancellationToken)
    {
        lock (_importedThemes)
        {
            if (_importedThemes.Count > 0 || !File.Exists(ImportedCatalogFilePath))
            {
                return;
            }
        }

        try
        {
            var json = await File.ReadAllTextAsync(ImportedCatalogFilePath, cancellationToken).ConfigureAwait(false);
            var parsed = JsonSerializer.Deserialize<List<ThemeManifest>>(json, SerializerOptions) ?? [];
            lock (_importedThemes)
            {
                if (_importedThemes.Count == 0)
                {
                    foreach (var theme in parsed)
                    {
                        if (ValidateDeclarativeTheme(theme).IsValid)
                        {
                            _importedThemes.Add(theme);
                        }
                    }
                }
            }
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            _logger?.Warning(nameof(LocalMarketplaceService), $"Failed reading imported marketplace themes: {ex.Message}");
        }
    }

    private async Task PersistImportedAtomicallyUnlockedAsync(CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(CatalogDirectoryPath);
        List<ThemeManifest> snapshot;
        lock (_importedThemes)
        {
            snapshot = _importedThemes.Select(t => t.Clone()).ToList();
        }

        var tempPath = ImportedCatalogFilePath + ".tmp";
        var backupPath = ImportedCatalogFilePath + ".bak";
        var json = JsonSerializer.Serialize(snapshot, SerializerOptions);

        await File.WriteAllTextAsync(tempPath, json, cancellationToken).ConfigureAwait(false);
        if (File.Exists(ImportedCatalogFilePath))
        {
            File.Copy(ImportedCatalogFilePath, backupPath, overwrite: true);
        }

        File.Move(tempPath, ImportedCatalogFilePath, overwrite: true);
    }

    private static MarketplaceListingSummary ToSummary(ThemeManifest theme, bool isVerifiedSafePackage) =>
        new(
            theme.Id,
            theme.Name,
            string.IsNullOrWhiteSpace(theme.Author) ? "Local User" : theme.Author,
            string.IsNullOrWhiteSpace(theme.Version) ? "1.0.0" : theme.Version,
            string.IsNullOrWhiteSpace(theme.Category) ? "Custom" : theme.Category,
            theme.Description,
            isVerifiedSafePackage);

    public static (bool IsValid, string Message) ValidateDeclarativeTheme(ThemeManifest theme)
    {
        if (string.IsNullOrWhiteSpace(theme.SchemaVersion) || !theme.SchemaVersion.StartsWith("1.", StringComparison.Ordinal))
        {
            return (false, $"Unsupported Theme SchemaVersion '{theme.SchemaVersion}'. Expected 1.x.");
        }

        if (!string.IsNullOrWhiteSpace(theme.Id) &&
            (theme.Id.Contains("..", StringComparison.Ordinal) || !SafeIdRegex().IsMatch(theme.Id)))
        {
            return (false, "Theme Id must be 2–64 alphanumeric, dot, underscore, or hyphen characters.");
        }

        if (string.IsNullOrWhiteSpace(theme.Name) || theme.Name.Length > 80 || ContainsUnsafeText(theme.Name))
        {
            return (false, "Theme Name is required (<= 80 safe characters).");
        }

        if (ContainsUnsafeText(theme.Description) || ContainsUnsafeText(theme.Author))
        {
            return (false, "Theme metadata contains forbidden script or control sequences.");
        }

        if (!string.IsNullOrWhiteSpace(theme.Version) && !SemVerRegex().IsMatch(theme.Version))
        {
            return (false, $"Invalid theme version '{theme.Version}'. Expected SemVer (e.g., 1.0.0).");
        }

        if (!IsValidHex(theme.Colors.Primary) ||
            !IsValidHex(theme.Colors.Secondary) ||
            !IsValidHex(theme.Colors.Accent) ||
            !IsValidHex(theme.Colors.Background) ||
            !IsValidHex(theme.Colors.Surface) ||
            !IsValidHex(theme.Colors.Text) ||
            !IsValidHex(theme.WindowAppearance.BorderColor) ||
            !IsValidHex(theme.Wallpaper.PrimaryColor) ||
            !IsValidHex(theme.Wallpaper.SecondaryColor))
        {
            return (false, "One or more theme colors are invalid #RGB, #RRGGBB, or #AARRGGBB values.");
        }

        if (theme.WindowAppearance.CornerRadius is < 0 or > 24)
        {
            return (false, "WindowAppearance.CornerRadius must be between 0 and 24.");
        }

        if (theme.WindowAppearance.Transparency.WindowOpacity is < 0.2 or > 1.0)
        {
            return (false, "Transparency.WindowOpacity must be between 0.2 and 1.0.");
        }

        if (theme.Typography.BaseFontSize is < 10 or > 24)
        {
            return (false, "Typography.BaseFontSize must be between 10 and 24.");
        }

        if (!string.IsNullOrWhiteSpace(theme.Wallpaper.AssetPath))
        {
            var assetPath = theme.Wallpaper.AssetPath.Trim();
            if (assetPath.Contains("..", StringComparison.Ordinal) || ContainsUnsafeText(assetPath))
            {
                return (false, "Wallpaper.AssetPath contains unsafe path traversal or script scheme.");
            }

            var ext = Path.GetExtension(assetPath);
            if (!string.IsNullOrEmpty(ext) && !SafeMediaExtensions.Contains(ext))
            {
                return (false, $"Unsupported wallpaper asset extension '{ext}'. Only declarative image/video media files are allowed.");
            }
        }

        return (true, "Valid declarative theme package.");
    }

    private static bool ContainsForbiddenMember(JsonElement element, out string offendingKey)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var prop in element.EnumerateObject())
                {
                    if (ForbiddenJsonMembers.Any(f => string.Equals(prop.Name, f, StringComparison.OrdinalIgnoreCase)))
                    {
                        offendingKey = prop.Name;
                        return true;
                    }

                    if (ContainsForbiddenMember(prop.Value, out offendingKey))
                    {
                        return true;
                    }
                }
                break;

            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    if (ContainsForbiddenMember(item, out offendingKey))
                    {
                        return true;
                    }
                }
                break;
        }

        offendingKey = string.Empty;
        return false;
    }

    private static bool ContainsUnsafeText(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return false;
        }

        return ForbiddenTextSchemes.Any(s => value.Contains(s, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsValidHex(string? hex) =>
        !string.IsNullOrWhiteSpace(hex) && HexColorRegex().IsMatch(hex);

    private static IReadOnlyList<ThemeManifest> CreateVerifiedBuiltinCatalogThemes() =>
    [
        new ThemeManifest
        {
            Id = "obsidian-linear",
            Name = "Obsidian Linear",
            Description = "Minimalist charcoal shell with crisp cobalt accents, subtle surface hairlines, and balanced Mica contrast.",
            Author = "Built-in Starter",
            Version = "1.0.0",
            Category = "Minimal",
            IsBuiltIn = true,
            PreferredMode = ThemeModePreference.Dark
        },
        new ThemeManifest
        {
            Id = "nordic-slate",
            Name = "Nordic Slate",
            Description = "Cool polar slate tones with desaturated glacier blue accents designed for long coding sessions.",
            Author = "Built-in Starter",
            Version = "1.0.0",
            Category = "Productivity",
            IsBuiltIn = true,
            PreferredMode = ThemeModePreference.Dark,
            Colors = new ThemeColorPalette
            {
                Primary = "#1D2630",
                Secondary = "#283543",
                Accent = "#56B6C2",
                Background = "#10161D",
                Surface = "#18212B",
                Text = "#EDF2F7"
            }
        },
        new ThemeManifest
        {
            Id = "studio-nocturne",
            Name = "Studio Nocturne",
            Description = "Warm graphite workstation theme inspired by mastering suites, featuring muted amber highlights.",
            Author = "Built-in Starter",
            Version = "1.0.0",
            Category = "Creative",
            IsBuiltIn = true,
            PreferredMode = ThemeModePreference.Dark,
            Colors = new ThemeColorPalette
            {
                Primary = "#23211E",
                Secondary = "#302C27",
                Accent = "#E2A43B",
                Background = "#131210",
                Surface = "#1C1A17",
                Text = "#F5F2EC"
            }
        },
        new ThemeManifest
        {
            Id = "daylight-paper",
            Name = "Daylight Paper",
            Description = "High-clarity daylight workspace with neutral alabaster cards, clean typography, and crisp azure focus.",
            Author = "Built-in Starter",
            Version = "1.0.0",
            Category = "Light",
            IsBuiltIn = true,
            PreferredMode = ThemeModePreference.Light,
            Colors = new ThemeColorPalette
            {
                Primary = "#E9ECF2",
                Secondary = "#DCE1EB",
                Accent = "#3B6EF5",
                Background = "#F3F5F8",
                Surface = "#FFFFFF",
                Text = "#14161A"
            }
        }
    ];

    [GeneratedRegex(@"^[a-zA-Z0-9._-]{2,64}$")]
    private static partial Regex SafeIdRegex();

    [GeneratedRegex(@"^\d+\.\d+\.\d+(-[a-zA-Z0-9.-]{1,32})?$")]
    private static partial Regex SemVerRegex();

    [GeneratedRegex(@"^#([0-9A-Fa-f]{3}|[0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})$")]
    private static partial Regex HexColorRegex();
}
