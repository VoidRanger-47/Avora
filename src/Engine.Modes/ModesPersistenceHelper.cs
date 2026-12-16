using System.Text.Json;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Modes;

internal static class ModesPersistenceHelper
{
    internal static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    internal static async Task<T?> ReadJsonOrDefaultAsync<T>(
        string filePath,
        IDiagnosticLogger? logger,
        string source,
        CancellationToken cancellationToken)
    {
        if (!File.Exists(filePath))
        {
            return default;
        }

        try
        {
            var json = await File.ReadAllTextAsync(filePath, cancellationToken).ConfigureAwait(false);
            var parsed = JsonSerializer.Deserialize<T>(json, SerializerOptions);
            if (parsed is not null)
            {
                return parsed;
            }
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            logger?.Warning(source, $"Primary JSON file '{Path.GetFileName(filePath)}' unreadable ({ex.Message}); attempting backup recovery.");
            var backupPath = filePath + ".bak";
            if (File.Exists(backupPath))
            {
                try
                {
                    var backupJson = await File.ReadAllTextAsync(backupPath, cancellationToken).ConfigureAwait(false);
                    return JsonSerializer.Deserialize<T>(backupJson, SerializerOptions);
                }
                catch (Exception backupEx)
                {
                    logger?.Error(source, $"Backup JSON recovery failed for '{Path.GetFileName(filePath)}'.", backupEx);
                }
            }
        }

        return default;
    }

    internal static async Task WriteJsonAtomicallyAsync<T>(
        string filePath,
        T value,
        CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempPath = filePath + ".tmp";
        var backupPath = filePath + ".bak";
        var json = JsonSerializer.Serialize(value, SerializerOptions);

        await File.WriteAllTextAsync(tempPath, json, cancellationToken).ConfigureAwait(false);
        if (File.Exists(filePath))
        {
            File.Copy(filePath, backupPath, overwrite: true);
        }

        File.Move(tempPath, filePath, overwrite: true);
    }

    internal static string NormalizeProcessName(string? processName)
    {
        if (string.IsNullOrWhiteSpace(processName))
        {
            return string.Empty;
        }

        var fileName = Path.GetFileName(processName.Trim());
        if (fileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            fileName = fileName[..^4];
        }

        return fileName.Trim().ToLowerInvariant();
    }

    internal static DesktopModeProfile CloneMode(DesktopModeProfile source) => new()
    {
        Id = source.Id,
        Name = source.Name,
        Description = source.Description,
        Kind = source.Kind,
        IsBuiltIn = source.IsBuiltIn,
        ThemeId = source.ThemeId,
        IslandPresetId = source.IslandPresetId,
        EnableFocusSuppression = source.EnableFocusSuppression,
        ReduceAnimations = source.ReduceAnimations,
        EnableDock = source.EnableDock,
        ActiveWidgetIds = [.. source.ActiveWidgetIds],
        AutoSwitchProcessTriggers = [.. source.AutoSwitchProcessTriggers],
        ScheduledStartLocal = source.ScheduledStartLocal
    };

    internal static WindowLayoutPreset ClonePreset(WindowLayoutPreset source) => new()
    {
        Id = source.Id,
        Name = source.Name,
        Description = source.Description,
        Slots = source.Slots.Select(s => new WindowLayoutSlot
        {
            ProcessName = s.ProcessName,
            MonitorIndex = s.MonitorIndex,
            NormalizedX = s.NormalizedX,
            NormalizedY = s.NormalizedY,
            NormalizedWidth = s.NormalizedWidth,
            NormalizedHeight = s.NormalizedHeight
        }).ToList()
    };

    internal static DesktopSnapshotBundle CloneSnapshot(DesktopSnapshotBundle source) => new()
    {
        SnapshotId = source.SnapshotId,
        Name = source.Name,
        CreatedUtc = source.CreatedUtc,
        ActiveThemeId = source.ActiveThemeId,
        ActiveIslandPresetId = source.ActiveIslandPresetId,
        ActiveDesktopModeId = source.ActiveDesktopModeId,
        ConfigJson = source.ConfigJson
    };
}
