using WinPersonalization.Core.Models;
using WinPersonalization.Storage.Logging;
using WinPersonalization.Storage.Seeds;
using WinPersonalization.Storage.Sqlite;
using Xunit;

namespace Core.Tests;

public sealed class SqliteThemeStorageTests : IDisposable
{
    private readonly string _tempDir;
    private readonly SqliteThemeStorage _storage;

    public SqliteThemeStorageTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"wp-sql-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        var logger = new FileDiagnosticLogger(Path.Combine(_tempDir, "logs"));
        var initializer = new SqliteDatabaseInitializer(Path.Combine(_tempDir, "workspace.db"), logger);
        _storage = new SqliteThemeStorage(initializer, logger);
    }

    [Fact]
    public async Task SaveAndDeleteCustomTheme_PreservesBuiltInProtection()
    {
        await _storage.InitializeAsync();
        var custom = new ThemeManifest
        {
            Id = "custom-unit-test",
            Name = "Unit Test Theme",
            IsBuiltIn = false
        };

        await _storage.SaveThemeAsync(custom);
        var fetched = await _storage.GetThemeByIdAsync("custom-unit-test");
        Assert.NotNull(fetched);
        Assert.Equal("Unit Test Theme", fetched.Name);

        Assert.False(await _storage.DeleteThemeAsync("obsidian-linear"));
        Assert.True(await _storage.DeleteThemeAsync("custom-unit-test"));
        Assert.Null(await _storage.GetThemeByIdAsync("custom-unit-test"));
    }

    [Fact]
    public async Task RollbackSnapshotsAndDiagnostics_ArePersisted()
    {
        await _storage.InitializeAsync();
        await _storage.SaveRollbackSnapshotAsync(new RollbackSnapshot
        {
            Reason = "Pre-apply safety point",
            SerializedStateJson = "{\"mode\":\"dark\"}"
        });

        var snapshots = await _storage.GetRollbackSnapshotsAsync();
        var diag = await _storage.GetDatabaseDiagnosticsAsync();

        Assert.Single(snapshots);
        Assert.Equal(BuiltInThemes.CreateAll().Count, diag.ThemeCount);
        Assert.Equal(1, diag.SnapshotCount);
        Assert.Equal(3, diag.SchemaVersion);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
