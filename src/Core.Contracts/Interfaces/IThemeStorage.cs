using WinPersonalization.Core.Models;

namespace WinPersonalization.Core.Interfaces;

/// <summary>
/// Module 7: Theme Storage — SQLite persistence for themes, profiles, and rollback snapshots.
/// </summary>
public interface IThemeStorage
{
    Task InitializeAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ThemeManifest>> GetThemesAsync(CancellationToken cancellationToken = default);
    Task<ThemeManifest?> GetThemeByIdAsync(string themeId, CancellationToken cancellationToken = default);
    Task SaveThemeAsync(ThemeManifest theme, CancellationToken cancellationToken = default);
    Task<bool> DeleteThemeAsync(string themeId, CancellationToken cancellationToken = default);
    Task SaveRollbackSnapshotAsync(RollbackSnapshot snapshot, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RollbackSnapshot>> GetRollbackSnapshotsAsync(int limit = 15, CancellationToken cancellationToken = default);
    Task RecordAuditEntryAsync(string category, string message, CancellationToken cancellationToken = default);
    Task<(int ThemeCount, int SnapshotCount, int SchemaVersion)> GetDatabaseDiagnosticsAsync(CancellationToken cancellationToken = default);
}
