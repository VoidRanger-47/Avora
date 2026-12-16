using System.Text.Json;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Modes;

/// <summary>
/// Phase 4 Desktop Snapshot Service — captures full DesktopSnapshotBundle JSON
/// (active theme, Dynamic Island preset, desktop mode, and AppSettings) and restores snapshot state safely.
/// </summary>
public sealed class DesktopSnapshotService : IDesktopSnapshotService
{
    private const string StorageFileName = "desktop-snapshots.json";
    private const int DefaultMaxSnapshots = 30;

    private readonly string _storageFilePath;
    private readonly ISettingsStore? _settingsStore;
    private readonly IThemeEngine? _themeEngine;
    private readonly IDynamicIslandService? _dynamicIslandService;
    private readonly IDesktopModeEngine? _desktopModeEngine;
    private readonly IDiagnosticLogger? _logger;
    private readonly Func<string, CancellationToken, Task>? _applyIslandPresetCallback;

    private readonly SemaphoreSlim _gate = new(1, 1);

    public DesktopSnapshotService(
        string storageDirectoryPath,
        ISettingsStore? settingsStore = null,
        IThemeEngine? themeEngine = null,
        IDynamicIslandService? dynamicIslandService = null,
        IDesktopModeEngine? desktopModeEngine = null,
        IDiagnosticLogger? logger = null,
        Func<string, CancellationToken, Task>? applyIslandPresetCallback = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storageDirectoryPath);
        Directory.CreateDirectory(storageDirectoryPath);
        _storageFilePath = Path.Combine(storageDirectoryPath, StorageFileName);

        _settingsStore = settingsStore;
        _themeEngine = themeEngine;
        _dynamicIslandService = dynamicIslandService;
        _desktopModeEngine = desktopModeEngine;
        _logger = logger;
        _applyIslandPresetCallback = applyIslandPresetCallback;
    }

    public async Task<IReadOnlyList<DesktopSnapshotBundle>> GetSnapshotsAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var list = await ReadSnapshotsUnsafeAsync(cancellationToken).ConfigureAwait(false);
            return list
                .OrderByDescending(s => s.CreatedUtc)
                .Select(ModesPersistenceHelper.CloneSnapshot)
                .ToList();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<DesktopSnapshotBundle> CreateSnapshotAsync(string name, CancellationToken cancellationToken = default)
    {
        var settings = _settingsStore is not null
            ? await _settingsStore.LoadAsync(cancellationToken).ConfigureAwait(false)
            : new AppSettings();

        var activeThemeId = !string.IsNullOrWhiteSpace(_themeEngine?.ActiveTheme.Id)
            ? _themeEngine.ActiveTheme.Id
            : settings.Personalization.ActiveThemeId;

        var activeIslandPresetId = !string.IsNullOrWhiteSpace(_dynamicIslandService?.ActivePreset.Id)
            ? _dynamicIslandService.ActivePreset.Id
            : settings.DynamicIsland.ActivePresetId;

        var activeModeId = _desktopModeEngine?.ActiveMode?.Id;

        settings.Personalization.ActiveThemeId = activeThemeId;
        settings.DynamicIsland.ActivePresetId = activeIslandPresetId;

        var configJson = JsonSerializer.Serialize(settings, ModesPersistenceHelper.SerializerOptions);
        var bundle = new DesktopSnapshotBundle
        {
            SnapshotId = $"snap-{Guid.NewGuid().ToString("N")[..8]}",
            Name = string.IsNullOrWhiteSpace(name)
                ? $"Snapshot {DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss}"
                : name.Trim(),
            CreatedUtc = DateTimeOffset.UtcNow,
            ActiveThemeId = activeThemeId,
            ActiveIslandPresetId = activeIslandPresetId,
            ActiveDesktopModeId = activeModeId,
            ConfigJson = configJson
        };

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var list = await ReadSnapshotsUnsafeAsync(cancellationToken).ConfigureAwait(false);
            list.Insert(0, ModesPersistenceHelper.CloneSnapshot(bundle));

            var maxKeep = Math.Clamp(settings.Backup.MaxRollbackSnapshots, DefaultMaxSnapshots, 100);
            if (list.Count > maxKeep)
            {
                list = list.OrderByDescending(s => s.CreatedUtc).Take(maxKeep).ToList();
            }

            await ModesPersistenceHelper.WriteJsonAtomicallyAsync(_storageFilePath, list, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }

        _logger?.Info(nameof(DesktopSnapshotService), $"Captured desktop snapshot '{bundle.Name}' ({bundle.SnapshotId}).");
        return ModesPersistenceHelper.CloneSnapshot(bundle);
    }

    public async Task<(bool Success, string Message)> RestoreSnapshotAsync(string snapshotId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(snapshotId))
        {
            return (false, "Snapshot ID is required.");
        }

        DesktopSnapshotBundle? target;
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var list = await ReadSnapshotsUnsafeAsync(cancellationToken).ConfigureAwait(false);
            target = list.FirstOrDefault(s => string.Equals(s.SnapshotId, snapshotId, StringComparison.OrdinalIgnoreCase));
            target = target is null ? null : ModesPersistenceHelper.CloneSnapshot(target);
        }
        finally
        {
            _gate.Release();
        }

        if (target is null)
        {
            return (false, $"Snapshot '{snapshotId}' was not found.");
        }

        AppSettings? restoredSettings;
        try
        {
            restoredSettings = JsonSerializer.Deserialize<AppSettings>(target.ConfigJson, ModesPersistenceHelper.SerializerOptions);
        }
        catch (JsonException ex)
        {
            _logger?.Error(nameof(DesktopSnapshotService), $"Snapshot '{target.SnapshotId}' contains invalid ConfigJson.", ex);
            return (false, $"Snapshot '{target.Name}' configuration JSON is invalid.");
        }

        if (restoredSettings is null)
        {
            return (false, $"Snapshot '{target.Name}' configuration JSON is empty.");
        }

        var notes = new List<string>();

        // 1. Restore Desktop Mode first (so explicit theme/island/settings below remain exact)
        if (_desktopModeEngine is not null)
        {
            if (!string.IsNullOrWhiteSpace(target.ActiveDesktopModeId))
            {
                var (modeOk, _) = await _desktopModeEngine.ActivateModeAsync(target.ActiveDesktopModeId, cancellationToken).ConfigureAwait(false);
                notes.Add(modeOk
                    ? $"mode '{target.ActiveDesktopModeId}'"
                    : $"mode '{target.ActiveDesktopModeId}' missing");
            }
            else if (_desktopModeEngine is DesktopModeEngine concreteModeEngine)
            {
                await concreteModeEngine.ClearActiveModeAsync(cancellationToken).ConfigureAwait(false);
                notes.Add("mode cleared");
            }
        }

        // 2. Restore exact AppSettings snapshot
        if (!string.IsNullOrWhiteSpace(target.ActiveThemeId))
        {
            restoredSettings.Personalization.ActiveThemeId = target.ActiveThemeId;
        }

        if (!string.IsNullOrWhiteSpace(target.ActiveIslandPresetId))
        {
            restoredSettings.DynamicIsland.ActivePresetId = target.ActiveIslandPresetId;
        }

        if (_settingsStore is not null)
        {
            await _settingsStore.SaveAsync(restoredSettings, cancellationToken).ConfigureAwait(false);
            notes.Add("settings restored");
        }

        // 3. Restore exact Theme
        if (_themeEngine is not null && !string.IsNullOrWhiteSpace(target.ActiveThemeId))
        {
            try
            {
                await _themeEngine.SetActiveThemeAsync(target.ActiveThemeId, cancellationToken).ConfigureAwait(false);
                notes.Add($"theme '{target.ActiveThemeId}'");
            }
            catch (Exception ex) when (ex is KeyNotFoundException or InvalidOperationException)
            {
                _logger?.Warning(nameof(DesktopSnapshotService), $"Snapshot theme '{target.ActiveThemeId}' unavailable: {ex.Message}");
                notes.Add($"theme '{target.ActiveThemeId}' unavailable");
            }
        }

        // 4. Restore exact Dynamic Island Preset
        if (!string.IsNullOrWhiteSpace(target.ActiveIslandPresetId))
        {
            if (_applyIslandPresetCallback is not null)
            {
                await _applyIslandPresetCallback(target.ActiveIslandPresetId, cancellationToken).ConfigureAwait(false);
                notes.Add($"island '{target.ActiveIslandPresetId}'");
            }
            else if (_dynamicIslandService is not null)
            {
                var presets = await _dynamicIslandService.GetPresetsAsync(cancellationToken).ConfigureAwait(false);
                var preset = presets.FirstOrDefault(p => string.Equals(p.Id, target.ActiveIslandPresetId, StringComparison.OrdinalIgnoreCase));
                if (preset is not null)
                {
                    await _dynamicIslandService.ApplyAndSavePresetAsync(preset.Clone(), cancellationToken).ConfigureAwait(false);
                    notes.Add($"island '{preset.Name}'");
                }
                else
                {
                    notes.Add($"island '{target.ActiveIslandPresetId}' unavailable");
                }
            }
        }

        var message = $"Restored snapshot '{target.Name}' ({string.Join(", ", notes)}).";
        _logger?.Info(nameof(DesktopSnapshotService), message);
        return (true, message);
    }

    public async Task<bool> DeleteSnapshotAsync(string snapshotId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(snapshotId))
        {
            return false;
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var list = await ReadSnapshotsUnsafeAsync(cancellationToken).ConfigureAwait(false);
            var removed = list.RemoveAll(s => string.Equals(s.SnapshotId, snapshotId, StringComparison.OrdinalIgnoreCase));
            if (removed == 0)
            {
                return false;
            }

            await ModesPersistenceHelper.WriteJsonAtomicallyAsync(_storageFilePath, list, cancellationToken).ConfigureAwait(false);
            return true;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<List<DesktopSnapshotBundle>> ReadSnapshotsUnsafeAsync(CancellationToken cancellationToken)
    {
        var loaded = await ModesPersistenceHelper
            .ReadJsonOrDefaultAsync<List<DesktopSnapshotBundle>>(_storageFilePath, _logger, nameof(DesktopSnapshotService), cancellationToken)
            .ConfigureAwait(false);
        return loaded ?? [];
    }
}
