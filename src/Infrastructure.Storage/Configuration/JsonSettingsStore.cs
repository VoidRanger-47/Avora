using System.Text.Json;
using WinPersonalization.Core;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Storage.Configuration;

public sealed class JsonSettingsStore : ISettingsStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly IDiagnosticLogger _logger;

    public JsonSettingsStore(string settingsDirectoryPath, IDiagnosticLogger logger)
    {
        SettingsDirectoryPath = settingsDirectoryPath;
        SettingsFilePath = Path.Combine(settingsDirectoryPath, AppMetadata.ConfigFileName);
        _logger = logger;
        Directory.CreateDirectory(SettingsDirectoryPath);
    }

    public string SettingsDirectoryPath { get; }
    public string SettingsFilePath { get; }

    public async Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!File.Exists(SettingsFilePath))
            {
                var defaults = CreateDefaultSettings();
                await WriteAtomicallyAsync(defaults, cancellationToken).ConfigureAwait(false);
                return defaults;
            }

            try
            {
                var json = await File.ReadAllTextAsync(SettingsFilePath, cancellationToken).ConfigureAwait(false);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json, SerializerOptions);
                if (loaded is not null)
                {
                    return NormalizeSettings(loaded);
                }
            }
            catch (Exception ex) when (ex is JsonException or IOException)
            {
                _logger.Warning(nameof(JsonSettingsStore), $"Primary config unreadable ({ex.Message}); attempting backup recovery.");
                var backupPath = SettingsFilePath + ".bak";
                if (File.Exists(backupPath))
                {
                    try
                    {
                        var backupJson = await File.ReadAllTextAsync(backupPath, cancellationToken).ConfigureAwait(false);
                        var recovered = JsonSerializer.Deserialize<AppSettings>(backupJson, SerializerOptions);
                        if (recovered is not null)
                        {
                            return NormalizeSettings(recovered);
                        }
                    }
                    catch (Exception backupEx)
                    {
                        _logger.Error(nameof(JsonSettingsStore), "Backup config recovery failed.", backupEx);
                    }
                }
            }

            var fallback = CreateDefaultSettings();
            await WriteAtomicallyAsync(fallback, cancellationToken).ConfigureAwait(false);
            return fallback;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var normalized = NormalizeSettings(settings);
            normalized.LastModifiedUtc = DateTimeOffset.UtcNow;
            await WriteAtomicallyAsync(normalized, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<AppSettings> ResetToDefaultsAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var defaults = CreateDefaultSettings();
            await WriteAtomicallyAsync(defaults, cancellationToken).ConfigureAwait(false);
            _logger.Info(nameof(JsonSettingsStore), "Application configuration reset to factory defaults.");
            return defaults;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task ExportConfigurationAsync(string destinationFilePath, CancellationToken cancellationToken = default)
    {
        var current = await LoadAsync(cancellationToken).ConfigureAwait(false);
        var directory = Path.GetDirectoryName(destinationFilePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(current, SerializerOptions);
        await File.WriteAllTextAsync(destinationFilePath, json, cancellationToken).ConfigureAwait(false);

        current.Backup.LastConfigExportUtc = DateTimeOffset.UtcNow;
        await SaveAsync(current, cancellationToken).ConfigureAwait(false);
        _logger.Info(nameof(JsonSettingsStore), $"Exported configuration snapshot to {destinationFilePath}");
    }

    private async Task WriteAtomicallyAsync(AppSettings settings, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(SettingsDirectoryPath);
        var tempPath = SettingsFilePath + ".tmp";
        var backupPath = SettingsFilePath + ".bak";
        var json = JsonSerializer.Serialize(settings, SerializerOptions);

        await File.WriteAllTextAsync(tempPath, json, cancellationToken).ConfigureAwait(false);

        if (File.Exists(SettingsFilePath))
        {
            File.Copy(SettingsFilePath, backupPath, overwrite: true);
        }

        File.Move(tempPath, SettingsFilePath, overwrite: true);
    }

    private static AppSettings CreateDefaultSettings() => new();

    private static AppSettings NormalizeSettings(AppSettings settings)
    {
        settings.General ??= new GeneralSettings();
        settings.Personalization ??= new PersonalizationSettings();
        settings.Performance ??= new PerformanceSettings();
        settings.Integrations ??= new IntegrationSettings();
        settings.Backup ??= new BackupSettings();
        settings.DynamicIsland ??= new DynamicIslandAppSettings();
        settings.Performance.TelemetryRefreshIntervalSeconds = Math.Clamp(settings.Performance.TelemetryRefreshIntervalSeconds, 2, 60);
        settings.Backup.MaxRollbackSnapshots = Math.Clamp(settings.Backup.MaxRollbackSnapshots, 3, 50);
        return settings;
    }
}
