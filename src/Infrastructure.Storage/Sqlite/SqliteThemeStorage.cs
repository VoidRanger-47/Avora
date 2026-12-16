using System.Text.Json;
using Microsoft.Data.Sqlite;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Storage.Sqlite;

public sealed class SqliteThemeStorage : IThemeStorage
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private readonly SqliteDatabaseInitializer _initializer;
    private readonly IDiagnosticLogger _logger;

    public SqliteThemeStorage(SqliteDatabaseInitializer initializer, IDiagnosticLogger logger)
    {
        _initializer = initializer;
        _logger = logger;
    }

    public Task InitializeAsync(CancellationToken cancellationToken = default) =>
        _initializer.InitializeAsync(cancellationToken);

    public async Task<IReadOnlyList<ThemeManifest>> GetThemesAsync(CancellationToken cancellationToken = default)
    {
        await _initializer.InitializeAsync(cancellationToken).ConfigureAwait(false);

        await using var connection = _initializer.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT manifest_json
            FROM themes
            ORDER BY is_built_in DESC, name ASC;
            """;

        var list = new List<ThemeManifest>();
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            var json = reader.GetString(0);
            try
            {
                var theme = JsonSerializer.Deserialize<ThemeManifest>(json, SerializerOptions);
                if (theme is not null)
                {
                    list.Add(theme);
                }
            }
            catch (JsonException ex)
            {
                _logger.Warning(nameof(SqliteThemeStorage), $"Skipped malformed theme manifest: {ex.Message}");
            }
        }

        return list;
    }

    public async Task<ThemeManifest?> GetThemeByIdAsync(string themeId, CancellationToken cancellationToken = default)
    {
        await _initializer.InitializeAsync(cancellationToken).ConfigureAwait(false);

        await using var connection = _initializer.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT manifest_json FROM themes WHERE id = $id LIMIT 1;";
        cmd.Parameters.AddWithValue("$id", themeId);

        var result = await cmd.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) as string;
        return string.IsNullOrWhiteSpace(result)
            ? null
            : JsonSerializer.Deserialize<ThemeManifest>(result, SerializerOptions);
    }

    public async Task SaveThemeAsync(ThemeManifest theme, CancellationToken cancellationToken = default)
    {
        await _initializer.InitializeAsync(cancellationToken).ConfigureAwait(false);

        if (string.IsNullOrWhiteSpace(theme.Id))
        {
            theme.Id = Guid.NewGuid().ToString("N")[..12];
        }

        theme.ModifiedUtc = DateTimeOffset.UtcNow;

        await using var connection = _initializer.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO themes (id, name, author, category, schema_version, is_built_in, updated_utc, manifest_json)
            VALUES ($id, $name, $author, $category, $schemaVersion, $isBuiltIn, $updatedUtc, $manifestJson)
            ON CONFLICT(id) DO UPDATE SET
                name = excluded.name,
                author = excluded.author,
                category = excluded.category,
                schema_version = excluded.schema_version,
                updated_utc = excluded.updated_utc,
                manifest_json = excluded.manifest_json;
            """;
        cmd.Parameters.AddWithValue("$id", theme.Id);
        cmd.Parameters.AddWithValue("$name", theme.Name);
        cmd.Parameters.AddWithValue("$author", theme.Author);
        cmd.Parameters.AddWithValue("$category", theme.Category);
        cmd.Parameters.AddWithValue("$schemaVersion", theme.SchemaVersion);
        cmd.Parameters.AddWithValue("$isBuiltIn", theme.IsBuiltIn ? 1 : 0);
        cmd.Parameters.AddWithValue("$updatedUtc", theme.ModifiedUtc.ToString("O"));
        cmd.Parameters.AddWithValue("$manifestJson", JsonSerializer.Serialize(theme, SerializerOptions));

        await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        _logger.Info(nameof(SqliteThemeStorage), $"Saved theme '{theme.Name}' ({theme.Id}).");
    }

    public async Task<bool> DeleteThemeAsync(string themeId, CancellationToken cancellationToken = default)
    {
        await _initializer.InitializeAsync(cancellationToken).ConfigureAwait(false);

        await using var connection = _initializer.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "DELETE FROM themes WHERE id = $id AND is_built_in = 0;";
        cmd.Parameters.AddWithValue("$id", themeId);

        var rows = await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        return rows > 0;
    }

    public async Task SaveRollbackSnapshotAsync(RollbackSnapshot snapshot, CancellationToken cancellationToken = default)
    {
        await _initializer.InitializeAsync(cancellationToken).ConfigureAwait(false);

        await using var connection = _initializer.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO rollback_snapshots (snapshot_id, reason, created_utc, serialized_state_json)
            VALUES ($id, $reason, $createdUtc, $json);
            """;
        cmd.Parameters.AddWithValue("$id", snapshot.SnapshotId);
        cmd.Parameters.AddWithValue("$reason", snapshot.Reason);
        cmd.Parameters.AddWithValue("$createdUtc", snapshot.CreatedUtc.ToString("O"));
        cmd.Parameters.AddWithValue("$json", snapshot.SerializedStateJson);
        await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<RollbackSnapshot>> GetRollbackSnapshotsAsync(int limit = 15, CancellationToken cancellationToken = default)
    {
        await _initializer.InitializeAsync(cancellationToken).ConfigureAwait(false);

        await using var connection = _initializer.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT snapshot_id, reason, created_utc, serialized_state_json
            FROM rollback_snapshots
            ORDER BY created_utc DESC
            LIMIT $limit;
            """;
        cmd.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 100));

        var list = new List<RollbackSnapshot>();
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            list.Add(new RollbackSnapshot
            {
                SnapshotId = reader.GetString(0),
                Reason = reader.GetString(1),
                CreatedUtc = DateTimeOffset.Parse(reader.GetString(2)),
                SerializedStateJson = reader.GetString(3)
            });
        }

        return list;
    }

    public async Task RecordAuditEntryAsync(string category, string message, CancellationToken cancellationToken = default)
    {
        await _initializer.InitializeAsync(cancellationToken).ConfigureAwait(false);

        await using var connection = _initializer.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO audit_log (created_utc, category, message)
            VALUES ($createdUtc, $category, $message);
            """;
        cmd.Parameters.AddWithValue("$createdUtc", DateTimeOffset.UtcNow.ToString("O"));
        cmd.Parameters.AddWithValue("$category", category);
        cmd.Parameters.AddWithValue("$message", message);
        await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<(int ThemeCount, int SnapshotCount, int SchemaVersion)> GetDatabaseDiagnosticsAsync(CancellationToken cancellationToken = default)
    {
        await _initializer.InitializeAsync(cancellationToken).ConfigureAwait(false);

        await using var connection = _initializer.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        var themes = await ExecuteScalarIntAsync(connection, "SELECT COUNT(*) FROM themes;", cancellationToken).ConfigureAwait(false);
        var snapshots = await ExecuteScalarIntAsync(connection, "SELECT COUNT(*) FROM rollback_snapshots;", cancellationToken).ConfigureAwait(false);
        var schema = await ExecuteScalarIntAsync(connection, "SELECT COALESCE(MAX(version), 0) FROM schema_migrations;", cancellationToken).ConfigureAwait(false);

        return (themes, snapshots, schema);
    }

    private static async Task<int> ExecuteScalarIntAsync(SqliteConnection connection, string sql, CancellationToken cancellationToken)
    {
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        var result = await cmd.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return Convert.ToInt32(result);
    }
}
