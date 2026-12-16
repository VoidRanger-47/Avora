using WinPersonalization.Core.Models;

namespace WinPersonalization.Core.Interfaces;

/// <summary>
/// Atomic JSON configuration store for application settings and backup/restore operations.
/// </summary>
public interface ISettingsStore
{
    string SettingsDirectoryPath { get; }
    string SettingsFilePath { get; }

    Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default);
    Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default);
    Task<AppSettings> ResetToDefaultsAsync(CancellationToken cancellationToken = default);
    Task ExportConfigurationAsync(string destinationFilePath, CancellationToken cancellationToken = default);
}
