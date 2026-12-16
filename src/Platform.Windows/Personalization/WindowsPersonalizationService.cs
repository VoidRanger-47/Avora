using System.Globalization;
using System.Text.Json;
using WinPersonalization.Core;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Platform.Personalization;

/// <summary>
/// Orchestrates snapshot-protected Windows OS personalization (Dark/Light mode, static/solid wallpaper,
/// reversible cursor schemes, and HKCU startup Run registration) using SQLite rollback snapshots.
/// </summary>
public sealed class WindowsPersonalizationService : IWindowsPersonalizationService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private readonly IWindowsOsApplyAdapter _adapter;
    private readonly IThemeStorage _themeStorage;
    private readonly IWallpaperEngine? _wallpaperEngine;
    private readonly IDiagnosticLogger? _logger;

    public WindowsPersonalizationService(
        IWindowsOsApplyAdapter adapter,
        IThemeStorage themeStorage,
        IWallpaperEngine? wallpaperEngine = null,
        IDiagnosticLogger? logger = null)
    {
        _adapter = adapter ?? throw new ArgumentNullException(nameof(adapter));
        _themeStorage = themeStorage ?? throw new ArgumentNullException(nameof(themeStorage));
        _wallpaperEngine = wallpaperEngine;
        _logger = logger;
    }

    public async Task<WindowsOsRollbackState> CaptureSnapshotAsync(string reason, CancellationToken cancellationToken = default)
    {
        var state = _adapter.ReadCurrentOsState();
        var snapshot = new RollbackSnapshot
        {
            SnapshotId = $"os-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..6]}",
            Reason = string.IsNullOrWhiteSpace(reason) ? "Manual OS Snapshot" : reason.Trim(),
            CreatedUtc = DateTimeOffset.UtcNow,
            SerializedStateJson = JsonSerializer.Serialize(state, JsonOptions)
        };

        await _themeStorage.SaveRollbackSnapshotAsync(snapshot, cancellationToken).ConfigureAwait(false);
        await _themeStorage.RecordAuditEntryAsync("WindowsOS", $"Captured rollback snapshot '{snapshot.SnapshotId}': {snapshot.Reason}", cancellationToken).ConfigureAwait(false);
        return state;
    }

    public async Task<WindowsPersonalizationApplyResult> ApplyThemeToWindowsAsync(
        ThemeManifest theme,
        WindowsApplyOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(theme);
        ArgumentNullException.ThrowIfNull(options);

        var applied = new List<string>();
        var warnings = new List<string>();
        string? snapshotId = null;

        if (options.CreateRollbackSnapshot)
        {
            var before = _adapter.ReadCurrentOsState();
            snapshotId = $"os-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..6]}";
            var snap = new RollbackSnapshot
            {
                SnapshotId = snapshotId,
                Reason = $"Before applying '{theme.Name}' ({theme.Id})",
                CreatedUtc = DateTimeOffset.UtcNow,
                SerializedStateJson = JsonSerializer.Serialize(before, JsonOptions)
            };
            await _themeStorage.SaveRollbackSnapshotAsync(snap, cancellationToken).ConfigureAwait(false);
        }

        if (options.ApplyAppsThemeMode || options.ApplySystemThemeMode)
        {
            var isLightTheme = IsLightHexColor(theme.Colors.Background);
            var current = _adapter.ReadCurrentOsState();
            var appsLight = options.ApplyAppsThemeMode ? isLightTheme : current.AppsUseLightTheme;
            var sysLight = options.ApplySystemThemeMode ? isLightTheme : current.SystemUsesLightTheme;

            _adapter.SetPersonalizeTheme(appsLight, sysLight);
            applied.Add($"Windows Personalize: Apps={(appsLight ? "Light" : "Dark")}, System={(sysLight ? "Light" : "Dark")}");
        }

        if (options.ApplyWallpaper)
        {
            if (_wallpaperEngine is not null)
            {
                if (theme.Wallpaper.Kind == WallpaperKind.StaticImage && !string.IsNullOrWhiteSpace(theme.Wallpaper.AssetPath) && File.Exists(theme.Wallpaper.AssetPath))
                {
                    await _wallpaperEngine.ApplyWallpaperAsync(theme.Wallpaper, cancellationToken).ConfigureAwait(false);
                    applied.Add($"Desktop Wallpaper image applied ({Path.GetFileName(theme.Wallpaper.AssetPath)})");
                }
                else
                {
                    var solidWall = new WallpaperSettings
                    {
                        Kind = WallpaperKind.Solid,
                        PrimaryColor = theme.Wallpaper.PrimaryColor,
                        SecondaryColor = theme.Wallpaper.SecondaryColor,
                        AccentGlowColor = theme.Wallpaper.AccentGlowColor,
                        FitMode = theme.Wallpaper.FitMode
                    };
                    await _wallpaperEngine.ApplyWallpaperAsync(solidWall, cancellationToken).ConfigureAwait(false);
                    applied.Add($"Desktop Wallpaper fill set to {theme.Wallpaper.PrimaryColor}");
                }
            }
            else
            {
                warnings.Add("Wallpaper engine unavailable; skipped desktop wallpaper write.");
            }
        }

        if (options.ApplyCursorScheme && !string.IsNullOrWhiteSpace(options.CursorSchemeName))
        {
            _adapter.SetCursorScheme(options.CursorSchemeName);
            applied.Add($"Mouse cursor scheme: {options.CursorSchemeName}");
        }

        if (!string.IsNullOrWhiteSpace(theme.Colors.Accent))
        {
            warnings.Add("Taskbar/Start XAML restyling and undocumented global accent palette mutation remain scoped to in-app preview.");
        }

        var summary = applied.Count > 0
            ? $"Applied {applied.Count} Windows OS setting(s) for '{theme.Name}'{(snapshotId is not null ? $" (rollback {snapshotId} saved)" : string.Empty)}."
            : $"No OS mutations requested for '{theme.Name}'.";

        await _themeStorage.RecordAuditEntryAsync("WindowsOS", summary, cancellationToken).ConfigureAwait(false);
        _logger?.Info(nameof(WindowsPersonalizationService), summary);

        return new WindowsPersonalizationApplyResult(true, snapshotId, summary, applied, warnings);
    }

    public async Task<WindowsPersonalizationApplyResult> RollbackLastSnapshotAsync(CancellationToken cancellationToken = default)
    {
        var snapshots = await _themeStorage.GetRollbackSnapshotsAsync(limit: 15, cancellationToken).ConfigureAwait(false);
        foreach (var snap in snapshots)
        {
            WindowsOsRollbackState? state = null;
            try
            {
                state = JsonSerializer.Deserialize<WindowsOsRollbackState>(snap.SerializedStateJson, JsonOptions);
            }
            catch
            {
            }

            if (state is null)
            {
                continue;
            }

            _adapter.SetPersonalizeTheme(state.AppsUseLightTheme, state.SystemUsesLightTheme);
            _adapter.SetCursorScheme(state.CursorSchemeName, state.CursorRegistryValues);
            _adapter.RestoreWallpaperState(state.WallpaperPath, state.WallpaperStyle, state.TileWallpaper);

            var restored = new List<string>
            {
                $"Apps={(state.AppsUseLightTheme ? "Light" : "Dark")}, System={(state.SystemUsesLightTheme ? "Light" : "Dark")}",
                $"Cursor scheme restored: {state.CursorSchemeName}",
                $"Wallpaper restored: {(string.IsNullOrWhiteSpace(state.WallpaperPath) ? "Solid background" : Path.GetFileName(state.WallpaperPath))}"
            };

            var summary = $"Rolled back Windows appearance to snapshot '{snap.SnapshotId}' ({snap.Reason}).";
            await _themeStorage.RecordAuditEntryAsync("WindowsOS", summary, cancellationToken).ConfigureAwait(false);
            _logger?.Info(nameof(WindowsPersonalizationService), summary);
            return new WindowsPersonalizationApplyResult(true, snap.SnapshotId, summary, restored, []);
        }

        return new WindowsPersonalizationApplyResult(
            false,
            null,
            "No Windows OS rollback snapshot found yet. Apply a theme to Windows first to create one.",
            [],
            []);
    }

    public async Task<WindowsPersonalizationApplyResult> RestoreWindowsDefaultsAsync(CancellationToken cancellationToken = default)
    {
        await CaptureSnapshotAsync("Before Restore Windows Defaults", cancellationToken).ConfigureAwait(false);

        _adapter.SetPersonalizeTheme(appsUseLightTheme: false, systemUsesLightTheme: false);
        _adapter.SetCursorScheme("Windows Default Light");

        var applied = new List<string>
        {
            "Windows Personalize reset to Dark (Apps=Dark, System=Dark)",
            "Mouse cursor scheme reset to Windows Default Light"
        };

        const string summary = "Restored standard Windows theme & Aero cursor defaults (previous state saved as rollback snapshot).";
        await _themeStorage.RecordAuditEntryAsync("WindowsOS", summary, cancellationToken).ConfigureAwait(false);
        _logger?.Info(nameof(WindowsPersonalizationService), summary);

        return new WindowsPersonalizationApplyResult(true, null, summary, applied, []);
    }

    public IReadOnlyList<string> GetAvailableCursorSchemes() => _adapter.GetAvailableCursorSchemes();

    public bool IsStartupEnabled() => _adapter.ReadStartupRunEntry(AppMetadata.StartupRunValueName);

    public bool SetStartupEnabled(bool enabled, string executablePath, string launchArguments = "--show-island")
    {
        if (!enabled)
        {
            var cleared = _adapter.WriteStartupRunEntry(AppMetadata.StartupRunValueName, null);
            _logger?.Info(nameof(WindowsPersonalizationService), cleared ? "Removed Windows startup Run entry." : "Failed to remove Windows startup Run entry.");
            return cleared;
        }

        if (string.IsNullOrWhiteSpace(executablePath))
        {
            return false;
        }

        var args = string.IsNullOrWhiteSpace(launchArguments) ? string.Empty : $" {launchArguments.Trim()}";
        var commandLine = $"\"{executablePath.Trim()}\"{args}";
        var ok = _adapter.WriteStartupRunEntry(AppMetadata.StartupRunValueName, commandLine);
        _logger?.Info(nameof(WindowsPersonalizationService), ok ? $"Registered HKCU Run startup command: {commandLine}" : "Failed to register HKCU Run startup command.");
        return ok;
    }

    internal static bool IsLightHexColor(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex))
        {
            return false;
        }

        var span = hex.AsSpan().Trim();
        if (span.StartsWith("#"))
        {
            span = span[1..];
        }

        if (span.Length == 8)
        {
            span = span[2..];
        }

        if (span.Length != 6)
        {
            return false;
        }

        if (!byte.TryParse(span[..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var r) ||
            !byte.TryParse(span.Slice(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var g) ||
            !byte.TryParse(span.Slice(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var b))
        {
            return false;
        }

        var luminance = ((0.2126 * r) + (0.7152 * g) + (0.0722 * b)) / 255.0;
        return luminance >= 0.55;
    }
}
