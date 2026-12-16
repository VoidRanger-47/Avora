using System.Text.Json;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Storage.Sqlite;

public sealed class SqliteDynamicIslandStorage : IDynamicIslandPresetStorage
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private readonly SqliteDatabaseInitializer _initializer;
    private readonly IDiagnosticLogger _logger;

    public SqliteDynamicIslandStorage(SqliteDatabaseInitializer initializer, IDiagnosticLogger logger)
    {
        _initializer = initializer;
        _logger = logger;
    }

    public async Task<IReadOnlyList<DynamicIslandPreset>> GetPresetsAsync(CancellationToken cancellationToken = default)
    {
        await _initializer.InitializeAsync(cancellationToken).ConfigureAwait(false);

        await using var connection = _initializer.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT preset_json FROM island_presets ORDER BY is_built_in DESC, name ASC;";

        var list = new List<DynamicIslandPreset>();
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            try
            {
                var preset = JsonSerializer.Deserialize<DynamicIslandPreset>(reader.GetString(0), SerializerOptions);
                if (preset is not null)
                {
                    list.Add(preset);
                }
            }
            catch (JsonException ex)
            {
                _logger.Warning(nameof(SqliteDynamicIslandStorage), $"Skipped malformed island preset: {ex.Message}");
            }
        }

        return list;
    }

    public async Task SavePresetAsync(DynamicIslandPreset preset, CancellationToken cancellationToken = default)
    {
        await _initializer.InitializeAsync(cancellationToken).ConfigureAwait(false);

        if (string.IsNullOrWhiteSpace(preset.Id))
        {
            preset.Id = $"island-{Guid.NewGuid().ToString("N")[..8]}";
        }

        preset.ModifiedUtc = DateTimeOffset.UtcNow;

        await using var connection = _initializer.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO island_presets (id, name, author, schema_version, is_built_in, updated_utc, preset_json)
            VALUES ($id, $name, $author, $schemaVersion, $isBuiltIn, $updatedUtc, $presetJson)
            ON CONFLICT(id) DO UPDATE SET
                name = excluded.name,
                author = excluded.author,
                schema_version = excluded.schema_version,
                updated_utc = excluded.updated_utc,
                preset_json = excluded.preset_json;
            """;
        cmd.Parameters.AddWithValue("$id", preset.Id);
        cmd.Parameters.AddWithValue("$name", preset.Name);
        cmd.Parameters.AddWithValue("$author", preset.Author);
        cmd.Parameters.AddWithValue("$schemaVersion", preset.SchemaVersion);
        cmd.Parameters.AddWithValue("$isBuiltIn", preset.IsBuiltIn ? 1 : 0);
        cmd.Parameters.AddWithValue("$updatedUtc", preset.ModifiedUtc.ToString("O"));
        cmd.Parameters.AddWithValue("$presetJson", JsonSerializer.Serialize(preset, SerializerOptions));

        await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        _logger.Info(nameof(SqliteDynamicIslandStorage), $"Saved Dynamic Island preset '{preset.Name}' ({preset.Id}).");
    }

    public async Task<bool> DeletePresetAsync(string presetId, CancellationToken cancellationToken = default)
    {
        await _initializer.InitializeAsync(cancellationToken).ConfigureAwait(false);

        await using var connection = _initializer.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "DELETE FROM island_presets WHERE id = $id AND is_built_in = 0;";
        cmd.Parameters.AddWithValue("$id", presetId);

        return await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) > 0;
    }

    public async Task<IReadOnlyList<CustomShortcutItem>> GetCustomShortcutsAsync(CancellationToken cancellationToken = default)
    {
        await _initializer.InitializeAsync(cancellationToken).ConfigureAwait(false);

        await using var connection = _initializer.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT id, label, target, arguments, icon_glyph FROM custom_shortcuts ORDER BY sort_order ASC, label ASC;";

        var list = new List<CustomShortcutItem>();
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            list.Add(new CustomShortcutItem
            {
                Id = reader.GetString(0),
                Label = reader.GetString(1),
                Target = reader.GetString(2),
                Arguments = reader.GetString(3),
                IconGlyph = reader.GetString(4)
            });
        }

        return list;
    }

    public async Task SaveCustomShortcutAsync(CustomShortcutItem shortcut, CancellationToken cancellationToken = default)
    {
        await _initializer.InitializeAsync(cancellationToken).ConfigureAwait(false);

        if (string.IsNullOrWhiteSpace(shortcut.Id))
        {
            shortcut.Id = $"sc-{Guid.NewGuid().ToString("N")[..8]}";
        }

        await using var connection = _initializer.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO custom_shortcuts (id, label, target, arguments, icon_glyph, sort_order)
            VALUES ($id, $label, $target, $arguments, $iconGlyph, 100)
            ON CONFLICT(id) DO UPDATE SET
                label = excluded.label,
                target = excluded.target,
                arguments = excluded.arguments,
                icon_glyph = excluded.icon_glyph;
            """;
        cmd.Parameters.AddWithValue("$id", shortcut.Id);
        cmd.Parameters.AddWithValue("$label", shortcut.Label);
        cmd.Parameters.AddWithValue("$target", shortcut.Target);
        cmd.Parameters.AddWithValue("$arguments", shortcut.Arguments);
        cmd.Parameters.AddWithValue("$iconGlyph", shortcut.IconGlyph);

        await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> DeleteCustomShortcutAsync(string shortcutId, CancellationToken cancellationToken = default)
    {
        await _initializer.InitializeAsync(cancellationToken).ConfigureAwait(false);

        await using var connection = _initializer.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "DELETE FROM custom_shortcuts WHERE id = $id;";
        cmd.Parameters.AddWithValue("$id", shortcutId);

        return await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) > 0;
    }
}
