using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;
using WinPersonalization.Core;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Customization;

/// <summary>
/// Platform abstraction around official Win32 desktop wallpaper APIs
/// so unit tests can exercise validation, playlist, and rollback behavior without mutating host desktop wallpaper.
/// </summary>
public interface IWallpaperPlatformAdapter
{
    string? GetCurrentWallpaperPath();
    (string WallpaperStyle, string TileWallpaper) GetCurrentDesktopFitStyle();
    void SetStaticWallpaper(string fullImagePath, string fitMode);
    void ClearToSolidColor(string? backgroundHexColor);
}

public sealed class Win32WallpaperPlatformAdapter : IWallpaperPlatformAdapter
{
    private const uint SPI_SETDESKWALLPAPER = 0x0014;
    private const uint SPI_GETDESKWALLPAPER = 0x0073;
    private const uint SPIF_UPDATEINIFILE = 0x01;
    private const uint SPIF_SENDCHANGE = 0x02;
    private const string DesktopSubKey = @"Control Panel\Desktop";
    private const string ColorsSubKey = @"Control Panel\Colors";

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SystemParametersInfoW(uint uiAction, uint uiParam, string pvParam, uint fWinIni);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SystemParametersInfoW(uint uiAction, uint uiParam, StringBuilder pvParam, uint fWinIni);

    public string? GetCurrentWallpaperPath()
    {
        var buffer = new StringBuilder(520);
        if (SystemParametersInfoW(SPI_GETDESKWALLPAPER, (uint)buffer.Capacity, buffer, 0))
        {
            var path = buffer.ToString().Trim();
            if (!string.IsNullOrWhiteSpace(path))
            {
                return path;
            }
        }

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(DesktopSubKey, writable: false);
            var regPath = key?.GetValue("Wallpaper") as string;
            return string.IsNullOrWhiteSpace(regPath) ? null : regPath;
        }
        catch
        {
            return null;
        }
    }

    public (string WallpaperStyle, string TileWallpaper) GetCurrentDesktopFitStyle()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(DesktopSubKey, writable: false);
            var style = key?.GetValue("WallpaperStyle")?.ToString() ?? "10";
            var tile = key?.GetValue("TileWallpaper")?.ToString() ?? "0";
            return (style, tile);
        }
        catch
        {
            return ("10", "0");
        }
    }

    public void SetStaticWallpaper(string fullImagePath, string fitMode)
    {
        var (style, tile) = MapFitModeToRegistry(fitMode);
        ApplyDesktopStyleRegistry(style, tile);

        if (!SystemParametersInfoW(
                SPI_SETDESKWALLPAPER,
                0,
                fullImagePath,
                SPIF_UPDATEINIFILE | SPIF_SENDCHANGE))
        {
            var err = Marshal.GetLastWin32Error();
            var msg = err != 0 ? new Win32Exception(err).Message : "Unknown Win32 error";
            throw new InvalidOperationException($"SystemParametersInfoW(SPI_SETDESKWALLPAPER) failed ({err}): {msg}");
        }
    }

    public void ClearToSolidColor(string? backgroundHexColor)
    {
        if (!string.IsNullOrWhiteSpace(backgroundHexColor) && TryParseRgbString(backgroundHexColor, out var rgb))
        {
            using var colorsKey = Registry.CurrentUser.CreateSubKey(ColorsSubKey, writable: true);
            colorsKey?.SetValue("Background", rgb, RegistryValueKind.String);
        }

        if (!SystemParametersInfoW(
                SPI_SETDESKWALLPAPER,
                0,
                string.Empty,
                SPIF_UPDATEINIFILE | SPIF_SENDCHANGE))
        {
            var err = Marshal.GetLastWin32Error();
            var msg = err != 0 ? new Win32Exception(err).Message : "Unknown Win32 error";
            throw new InvalidOperationException($"SystemParametersInfoW(SPI_SETDESKWALLPAPER, solid) failed ({err}): {msg}");
        }
    }

    internal static (string WallpaperStyle, string TileWallpaper) MapFitModeToRegistry(string fitMode) =>
        fitMode.Trim().ToLowerInvariant() switch
        {
            "fit" => ("6", "0"),
            "stretch" => ("2", "0"),
            "tile" => ("0", "1"),
            "center" => ("0", "0"),
            "span" => ("22", "0"),
            _ => ("10", "0") // Fill
        };

    internal static string MapRegistryToFitMode(string style, string tile) =>
        (style, tile) switch
        {
            ("6", "0") => "Fit",
            ("2", "0") => "Stretch",
            ("0", "1") => "Tile",
            ("0", "0") => "Center",
            ("22", "0") => "Span",
            _ => "Fill"
        };

    private static void ApplyDesktopStyleRegistry(string style, string tile)
    {
        using var desktopKey = Registry.CurrentUser.CreateSubKey(DesktopSubKey, writable: true);
        desktopKey?.SetValue("WallpaperStyle", style, RegistryValueKind.String);
        desktopKey?.SetValue("TileWallpaper", tile, RegistryValueKind.String);
    }

    private static bool TryParseRgbString(string hex, out string rgb)
    {
        rgb = "15 17 21";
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

        if (byte.TryParse(span[..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var r) &&
            byte.TryParse(span[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var g) &&
            byte.TryParse(span[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var b))
        {
            rgb = $"{r} {g} {b}";
            return true;
        }

        return false;
    }
}

/// <summary>
/// Phase 3 Desktop Wallpaper Service implementing IWallpaperEngine via official Win32 SystemParametersInfoW,
/// playlist & fit-mode JSON persistence, clean validation, and rollback snapshot hooks.
/// </summary>
public sealed class WindowsWallpaperService : IWallpaperEngine
{
    private static readonly HashSet<string> SupportedImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".bmp", ".dib", ".gif", ".tif", ".tiff", ".wdp"
    };

    private static readonly HashSet<string> SupportedFitModes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Fill", "Fit", "Stretch", "Tile", "Center", "Span"
    };

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly object _sync = new();
    private readonly IThemeStorage? _themeStorage;
    private readonly IDiagnosticLogger? _logger;
    private readonly IWallpaperPlatformAdapter _platformAdapter;
    private readonly Func<RollbackSnapshot, CancellationToken, Task>? _rollbackHook;

    private List<WallpaperPlaylistItem> _playlist = [];
    private WallpaperStateSnapshot _state = new();

    public WindowsWallpaperService(
        string? customizationDirectoryPath = null,
        IThemeStorage? themeStorage = null,
        IDiagnosticLogger? logger = null,
        IWallpaperPlatformAdapter? platformAdapter = null,
        Func<RollbackSnapshot, CancellationToken, Task>? rollbackHook = null)
    {
        var baseDir = string.IsNullOrWhiteSpace(customizationDirectoryPath)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                AppMetadata.LocalDataFolderName,
                "customization")
            : customizationDirectoryPath;

        CustomizationDirectoryPath = baseDir;
        PlaylistFilePath = Path.Combine(baseDir, "wallpaper-playlist.json");
        StateFilePath = Path.Combine(baseDir, "wallpaper-state.json");
        _themeStorage = themeStorage;
        _logger = logger;
        _platformAdapter = platformAdapter ?? new Win32WallpaperPlatformAdapter();
        _rollbackHook = rollbackHook;
    }

    public string CustomizationDirectoryPath { get; }
    public string PlaylistFilePath { get; }
    public string StateFilePath { get; }

    public bool IsAnimatedEngineAvailable => false;
    public bool IsPlaybackPaused { get; private set; }

    public string CurrentFitMode
    {
        get { lock (_sync) { return _state.CurrentFitMode; } }
    }

    public string? LastAppliedWallpaperPath
    {
        get { lock (_sync) { return _state.LastAppliedWallpaperPath; } }
    }

    public RollbackSnapshot? LastRollbackSnapshot { get; private set; }

    public IReadOnlyList<WallpaperPlaylistItem> Playlist
    {
        get
        {
            lock (_sync)
            {
                return _playlist.Select(ClonePlaylistItem).ToList();
            }
        }
    }

    public event EventHandler<RollbackSnapshot>? RollbackSnapshotCaptured;

    public string? GetCurrentWallpaperPath() => _platformAdapter.GetCurrentWallpaperPath();

    public async Task ApplyWallpaperAsync(WallpaperSettings settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        cancellationToken.ThrowIfCancellationRequested();

        var fitMode = NormalizeFitMode(settings.FitMode);

        switch (settings.Kind)
        {
            case WallpaperKind.AnimatedShader:
            case WallpaperKind.Video:
                throw new NotSupportedException(
                    $"Wallpaper kind '{settings.Kind}' requires the Phase 5 animated wallpaper compositor; Phase 3 supports StaticImage and Solid wallpapers.");

            case WallpaperKind.Gradient:
                throw new NotSupportedException(
                    "Gradient wallpapers render in Studio preview; choose a StaticImage file path (or Solid color) to apply to the Windows desktop.");

            case WallpaperKind.StaticImage:
                await ApplyStaticImageInternalAsync(settings.AssetPath, fitMode, cancellationToken).ConfigureAwait(false);
                break;

            case WallpaperKind.Solid:
                await ApplySolidInternalAsync(settings.PrimaryColor, fitMode, cancellationToken).ConfigureAwait(false);
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(settings), $"Unsupported wallpaper kind '{settings.Kind}'.");
        }
    }

    public Task PausePlaybackAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IsPlaybackPaused = true;
        return Task.CompletedTask;
    }

    public Task ResumePlaybackAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IsPlaybackPaused = false;
        return Task.CompletedTask;
    }

    public async Task LoadPlaylistAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            Directory.CreateDirectory(CustomizationDirectoryPath);

            if (File.Exists(PlaylistFilePath))
            {
                try
                {
                    var json = await File.ReadAllTextAsync(PlaylistFilePath, cancellationToken).ConfigureAwait(false);
                    var items = JsonSerializer.Deserialize<List<WallpaperPlaylistItem>>(json, SerializerOptions) ?? [];
                    lock (_sync)
                    {
                        _playlist = items.Select(NormalizePlaylistItem).ToList();
                    }
                }
                catch (Exception ex) when (ex is JsonException or IOException)
                {
                    _logger?.Warning(nameof(WindowsWallpaperService), $"Failed reading wallpaper playlist: {ex.Message}");
                }
            }

            if (File.Exists(StateFilePath))
            {
                try
                {
                    var stateJson = await File.ReadAllTextAsync(StateFilePath, cancellationToken).ConfigureAwait(false);
                    var loadedState = JsonSerializer.Deserialize<WallpaperStateSnapshot>(stateJson, SerializerOptions);
                    if (loadedState is not null)
                    {
                        loadedState.CurrentFitMode = NormalizeFitMode(loadedState.CurrentFitMode);
                        lock (_sync)
                        {
                            _state = loadedState;
                        }
                    }
                }
                catch (Exception ex) when (ex is JsonException or IOException)
                {
                    _logger?.Warning(nameof(WindowsWallpaperService), $"Failed reading wallpaper state: {ex.Message}");
                }
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SavePlaylistItemAsync(WallpaperPlaylistItem item, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var normalized = NormalizePlaylistItem(item);
            List<WallpaperPlaylistItem> snapshot;
            lock (_sync)
            {
                var idx = _playlist.FindIndex(p => string.Equals(p.Id, normalized.Id, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0)
                {
                    _playlist[idx] = normalized;
                }
                else
                {
                    _playlist.Add(normalized);
                }

                snapshot = _playlist.Select(ClonePlaylistItem).ToList();
            }

            await WriteJsonAtomicallyAsync(PlaylistFilePath, snapshot, cancellationToken).ConfigureAwait(false);
            _logger?.Info(nameof(WindowsWallpaperService), $"Saved playlist wallpaper '{normalized.Name}' ({normalized.Id}).");
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> DeletePlaylistItemAsync(string itemId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(itemId))
        {
            return false;
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            bool removed;
            List<WallpaperPlaylistItem> snapshot;
            lock (_sync)
            {
                var count = _playlist.RemoveAll(p => string.Equals(p.Id, itemId, StringComparison.OrdinalIgnoreCase));
                removed = count > 0;
                snapshot = _playlist.Select(ClonePlaylistItem).ToList();
            }

            if (removed)
            {
                await WriteJsonAtomicallyAsync(PlaylistFilePath, snapshot, cancellationToken).ConfigureAwait(false);
                _logger?.Info(nameof(WindowsWallpaperService), $"Removed playlist item '{itemId}'.");
            }

            return removed;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task ApplyPlaylistItemAsync(string itemId, CancellationToken cancellationToken = default)
    {
        WallpaperPlaylistItem? target;
        lock (_sync)
        {
            target = _playlist.FirstOrDefault(p => string.Equals(p.Id, itemId, StringComparison.OrdinalIgnoreCase));
        }

        if (target is null)
        {
            throw new KeyNotFoundException($"Wallpaper playlist item '{itemId}' was not found.");
        }

        await ApplyWallpaperAsync(new WallpaperSettings
        {
            Kind = target.Kind,
            AssetPath = target.FilePath,
            FitMode = target.FitMode
        }, cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> RestoreLastWallpaperAsync(CancellationToken cancellationToken = default)
    {
        WallpaperStateSnapshot stateSnapshot;
        lock (_sync)
        {
            stateSnapshot = new WallpaperStateSnapshot
            {
                CurrentFitMode = _state.CurrentFitMode,
                LastAppliedWallpaperPath = _state.LastAppliedWallpaperPath,
                PreviousWallpaperPath = _state.PreviousWallpaperPath,
                PreviousFitMode = _state.PreviousFitMode,
                LastRollbackSnapshotId = _state.LastRollbackSnapshotId,
                UpdatedUtc = _state.UpdatedUtc
            };
        }

        if (string.IsNullOrWhiteSpace(stateSnapshot.PreviousWallpaperPath) ||
            !File.Exists(stateSnapshot.PreviousWallpaperPath))
        {
            return false;
        }

        await ApplyWallpaperAsync(new WallpaperSettings
        {
            Kind = WallpaperKind.StaticImage,
            AssetPath = stateSnapshot.PreviousWallpaperPath,
            FitMode = stateSnapshot.PreviousFitMode ?? "Fill"
        }, cancellationToken).ConfigureAwait(false);

        return true;
    }

    private async Task ApplyStaticImageInternalAsync(string? rawPath, string fitMode, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(rawPath))
        {
            throw new ArgumentException("StaticImage wallpaper requires a valid local image file path.", nameof(rawPath));
        }

        var fullPath = Path.GetFullPath(rawPath.Trim());
        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException($"Wallpaper image file does not exist: '{fullPath}'.", fullPath);
        }

        var ext = Path.GetExtension(fullPath);
        if (string.IsNullOrWhiteSpace(ext) || !SupportedImageExtensions.Contains(ext))
        {
            throw new ArgumentException(
                $"Unsupported wallpaper image extension '{ext}'. Supported: {string.Join(", ", SupportedImageExtensions)}.",
                nameof(rawPath));
        }

        await CaptureAndPersistWallpaperChangeAsync(
            reason: $"Before applying wallpaper '{Path.GetFileName(fullPath)}' ({fitMode})",
            applyAction: () => _platformAdapter.SetStaticWallpaper(fullPath, fitMode),
            newWallpaperPath: fullPath,
            fitMode: fitMode,
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    private async Task ApplySolidInternalAsync(string? primaryColor, string fitMode, CancellationToken cancellationToken)
    {
        await CaptureAndPersistWallpaperChangeAsync(
            reason: $"Before applying solid desktop color ({primaryColor ?? "default"})",
            applyAction: () => _platformAdapter.ClearToSolidColor(primaryColor),
            newWallpaperPath: null,
            fitMode: fitMode,
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    private async Task CaptureAndPersistWallpaperChangeAsync(
        string reason,
        Action applyAction,
        string? newWallpaperPath,
        string fitMode,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var prevPath = _platformAdapter.GetCurrentWallpaperPath();
            var (prevStyle, prevTile) = _platformAdapter.GetCurrentDesktopFitStyle();
            var prevFitMode = Win32WallpaperPlatformAdapter.MapRegistryToFitMode(prevStyle, prevTile);

            var rollbackPayload = new
            {
                previousWallpaperPath = prevPath,
                previousWallpaperStyle = prevStyle,
                previousTileWallpaper = prevTile,
                previousFitMode = prevFitMode,
                capturedAtUtc = DateTimeOffset.UtcNow
            };

            var snapshot = new RollbackSnapshot
            {
                SnapshotId = Guid.NewGuid().ToString("N"),
                Reason = reason,
                CreatedUtc = DateTimeOffset.UtcNow,
                SerializedStateJson = JsonSerializer.Serialize(rollbackPayload, SerializerOptions)
            };

            if (_themeStorage is not null)
            {
                await _themeStorage.SaveRollbackSnapshotAsync(snapshot, cancellationToken).ConfigureAwait(false);
            }

            if (_rollbackHook is not null)
            {
                await _rollbackHook(snapshot, cancellationToken).ConfigureAwait(false);
            }

            LastRollbackSnapshot = snapshot;
            RollbackSnapshotCaptured?.Invoke(this, snapshot);

            applyAction();

            var nextState = new WallpaperStateSnapshot
            {
                CurrentFitMode = fitMode,
                LastAppliedWallpaperPath = newWallpaperPath,
                PreviousWallpaperPath = prevPath,
                PreviousFitMode = prevFitMode,
                LastRollbackSnapshotId = snapshot.SnapshotId,
                UpdatedUtc = DateTimeOffset.UtcNow
            };

            lock (_sync)
            {
                _state = nextState;
            }

            await WriteJsonAtomicallyAsync(StateFilePath, nextState, cancellationToken).ConfigureAwait(false);

            if (_themeStorage is not null)
            {
                await _themeStorage.RecordAuditEntryAsync(
                    "WallpaperEngine",
                    $"Applied desktop wallpaper '{newWallpaperPath ?? "Solid Color"}' ({fitMode}).",
                    cancellationToken).ConfigureAwait(false);
            }

            _logger?.Info(nameof(WindowsWallpaperService), $"Applied wallpaper '{newWallpaperPath ?? "Solid"}' with fit mode '{fitMode}'.");
        }
        catch (Exception ex)
        {
            _logger?.Error(nameof(WindowsWallpaperService), $"Wallpaper apply failed: {ex.Message}", ex);
            throw;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task WriteJsonAtomicallyAsync<T>(string path, T payload, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(CustomizationDirectoryPath);
        var tempPath = path + ".tmp";
        var backupPath = path + ".bak";
        var json = JsonSerializer.Serialize(payload, SerializerOptions);

        await File.WriteAllTextAsync(tempPath, json, cancellationToken).ConfigureAwait(false);
        if (File.Exists(path))
        {
            File.Copy(path, backupPath, overwrite: true);
        }

        File.Move(tempPath, path, overwrite: true);
    }

    private static string NormalizeFitMode(string? fitMode)
    {
        if (string.IsNullOrWhiteSpace(fitMode))
        {
            return "Fill";
        }

        var match = SupportedFitModes.FirstOrDefault(m => string.Equals(m, fitMode.Trim(), StringComparison.OrdinalIgnoreCase));
        return match ?? "Fill";
    }

    private static WallpaperPlaylistItem NormalizePlaylistItem(WallpaperPlaylistItem item) => new()
    {
        Id = string.IsNullOrWhiteSpace(item.Id) ? Guid.NewGuid().ToString("N")[..10] : item.Id.Trim(),
        Name = string.IsNullOrWhiteSpace(item.Name)
            ? (string.IsNullOrWhiteSpace(item.FilePath) ? "Wallpaper" : Path.GetFileNameWithoutExtension(item.FilePath))
            : item.Name.Trim(),
        Kind = item.Kind,
        FilePath = item.FilePath?.Trim() ?? string.Empty,
        MonitorIndex = item.MonitorIndex,
        FitMode = NormalizeFitMode(item.FitMode)
    };

    private static WallpaperPlaylistItem ClonePlaylistItem(WallpaperPlaylistItem item) => new()
    {
        Id = item.Id,
        Name = item.Name,
        Kind = item.Kind,
        FilePath = item.FilePath,
        MonitorIndex = item.MonitorIndex,
        FitMode = item.FitMode
    };

    private sealed class WallpaperStateSnapshot
    {
        public string CurrentFitMode { get; set; } = "Fill";
        public string? LastAppliedWallpaperPath { get; set; }
        public string? PreviousWallpaperPath { get; set; }
        public string? PreviousFitMode { get; set; }
        public string? LastRollbackSnapshotId { get; set; }
        public DateTimeOffset UpdatedUtc { get; set; } = DateTimeOffset.UtcNow;
    }
}
