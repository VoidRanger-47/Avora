using System.Text.Json;
using Microsoft.Data.Sqlite;
using SQLitePCL;
using WinPersonalization.Core;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Storage.Seeds;

namespace WinPersonalization.Storage.Sqlite;

public sealed class SqliteDatabaseInitializer
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly string _connectionString;
    private readonly IDiagnosticLogger _logger;
    private bool _initialized;

    public SqliteDatabaseInitializer(string databaseFilePath, IDiagnosticLogger logger)
    {
        DatabaseFilePath = databaseFilePath;
        _logger = logger;
        var directory = Path.GetDirectoryName(databaseFilePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databaseFilePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared
        }.ToString();
    }

    public string DatabaseFilePath { get; }

    public SqliteConnection CreateConnection() => new(_connectionString);

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (_initialized)
        {
            return;
        }

        Batteries_V2.Init();

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var pragma = connection.CreateCommand();
        pragma.CommandText = """
            PRAGMA journal_mode=WAL;
            PRAGMA foreign_keys=ON;
            PRAGMA cache_size=-1024;
            PRAGMA temp_store=FILE;
            PRAGMA mmap_size=0;
            """;
        await pragma.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);

        await using var createTables = connection.CreateCommand();
        createTables.CommandText = """
            CREATE TABLE IF NOT EXISTS schema_migrations (
                version INTEGER PRIMARY KEY,
                applied_utc TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS themes (
                id TEXT PRIMARY KEY,
                name TEXT NOT NULL,
                author TEXT NOT NULL,
                category TEXT NOT NULL,
                schema_version TEXT NOT NULL,
                is_built_in INTEGER NOT NULL DEFAULT 0,
                updated_utc TEXT NOT NULL,
                manifest_json TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS profiles (
                id TEXT PRIMARY KEY,
                name TEXT NOT NULL,
                description TEXT NOT NULL,
                base_theme_id TEXT NOT NULL,
                active_components INTEGER NOT NULL,
                updated_utc TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS rollback_snapshots (
                snapshot_id TEXT PRIMARY KEY,
                reason TEXT NOT NULL,
                created_utc TEXT NOT NULL,
                serialized_state_json TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS audit_log (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                created_utc TEXT NOT NULL,
                category TEXT NOT NULL,
                message TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS island_presets (
                id TEXT PRIMARY KEY,
                name TEXT NOT NULL,
                author TEXT NOT NULL,
                schema_version TEXT NOT NULL,
                is_built_in INTEGER NOT NULL DEFAULT 0,
                updated_utc TEXT NOT NULL,
                preset_json TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS custom_shortcuts (
                id TEXT PRIMARY KEY,
                label TEXT NOT NULL,
                target TEXT NOT NULL,
                arguments TEXT NOT NULL,
                icon_glyph TEXT NOT NULL,
                sort_order INTEGER NOT NULL DEFAULT 0
            );

            CREATE TABLE IF NOT EXISTS activity_history (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                activity_id TEXT NOT NULL,
                kind TEXT NOT NULL,
                source_app TEXT NOT NULL,
                title TEXT NOT NULL,
                subtitle TEXT NOT NULL,
                final_state TEXT NOT NULL,
                created_utc TEXT NOT NULL,
                ended_utc TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS automation_rules (
                id TEXT PRIMARY KEY,
                name TEXT NOT NULL,
                is_enabled INTEGER NOT NULL DEFAULT 0,
                updated_utc TEXT NOT NULL,
                rule_json TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS automation_history (
                execution_id TEXT PRIMARY KEY,
                rule_id TEXT NOT NULL,
                rule_name TEXT NOT NULL,
                trigger_type TEXT NOT NULL,
                succeeded INTEGER NOT NULL,
                summary TEXT NOT NULL,
                executed_utc TEXT NOT NULL
            );
            """;
        await createTables.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);

        await EnsureSchemaVersionAsync(connection, cancellationToken).ConfigureAwait(false);
        await SeedBuiltInThemesAsync(connection, cancellationToken).ConfigureAwait(false);
        await SeedBuiltInIslandPresetsAsync(connection, cancellationToken).ConfigureAwait(false);
        await SeedDefaultAutomationRulesAsync(connection, cancellationToken).ConfigureAwait(false);

        _initialized = true;
        _logger.Info(nameof(SqliteDatabaseInitializer), $"SQLite database ready at {DatabaseFilePath}");
    }

    private static async Task EnsureSchemaVersionAsync(SqliteConnection connection, CancellationToken cancellationToken)
    {
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            INSERT OR IGNORE INTO schema_migrations (version, applied_utc)
            VALUES ($version, $appliedUtc);
            """;
        cmd.Parameters.AddWithValue("$version", AppMetadata.DatabaseSchemaVersion);
        cmd.Parameters.AddWithValue("$appliedUtc", DateTimeOffset.UtcNow.ToString("O"));
        await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task SeedBuiltInThemesAsync(SqliteConnection connection, CancellationToken cancellationToken)
    {
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        foreach (var theme in BuiltInThemes.CreateAll())
        {
            await using var cmd = connection.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = """
                INSERT INTO themes (id, name, author, category, schema_version, is_built_in, updated_utc, manifest_json)
                VALUES ($id, $name, $author, $category, $schemaVersion, $isBuiltIn, $updatedUtc, $manifestJson)
                ON CONFLICT(id) DO UPDATE SET
                    name = excluded.name,
                    category = excluded.category,
                    manifest_json = excluded.manifest_json
                WHERE themes.is_built_in = 1;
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
        }

        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task SeedBuiltInIslandPresetsAsync(SqliteConnection connection, CancellationToken cancellationToken)
    {
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        foreach (var preset in BuiltInIslandPresets.CreateAll())
        {
            await using var cmd = connection.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = """
                INSERT INTO island_presets (id, name, author, schema_version, is_built_in, updated_utc, preset_json)
                VALUES ($id, $name, $author, $schemaVersion, $isBuiltIn, $updatedUtc, $presetJson)
                ON CONFLICT(id) DO UPDATE SET
                    name = excluded.name,
                    preset_json = excluded.preset_json
                WHERE island_presets.is_built_in = 1;
                """;
            cmd.Parameters.AddWithValue("$id", preset.Id);
            cmd.Parameters.AddWithValue("$name", preset.Name);
            cmd.Parameters.AddWithValue("$author", preset.Author);
            cmd.Parameters.AddWithValue("$schemaVersion", preset.SchemaVersion);
            cmd.Parameters.AddWithValue("$isBuiltIn", preset.IsBuiltIn ? 1 : 0);
            cmd.Parameters.AddWithValue("$updatedUtc", preset.ModifiedUtc.ToString("O"));
            cmd.Parameters.AddWithValue("$presetJson", JsonSerializer.Serialize(preset, SerializerOptions));
            await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        await using var countCmd = connection.CreateCommand();
        countCmd.Transaction = transaction;
        countCmd.CommandText = "SELECT COUNT(*) FROM custom_shortcuts;";
        var existingShortcuts = Convert.ToInt32(await countCmd.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false));
        if (existingShortcuts == 0)
        {
            var sort = 0;
            foreach (var shortcut in BuiltInIslandPresets.CreateDefaultShortcuts())
            {
                await using var scCmd = connection.CreateCommand();
                scCmd.Transaction = transaction;
                scCmd.CommandText = """
                    INSERT OR IGNORE INTO custom_shortcuts (id, label, target, arguments, icon_glyph, sort_order)
                    VALUES ($id, $label, $target, $arguments, $iconGlyph, $sortOrder);
                    """;
                scCmd.Parameters.AddWithValue("$id", shortcut.Id);
                scCmd.Parameters.AddWithValue("$label", shortcut.Label);
                scCmd.Parameters.AddWithValue("$target", shortcut.Target);
                scCmd.Parameters.AddWithValue("$arguments", shortcut.Arguments);
                scCmd.Parameters.AddWithValue("$iconGlyph", shortcut.IconGlyph);
                scCmd.Parameters.AddWithValue("$sortOrder", sort++);
                await scCmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }
        }

        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task SeedDefaultAutomationRulesAsync(SqliteConnection connection, CancellationToken cancellationToken)
    {
        await using var countCmd = connection.CreateCommand();
        countCmd.CommandText = "SELECT COUNT(*) FROM automation_rules;";
        var existing = Convert.ToInt32(await countCmd.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false));
        if (existing > 0) return;

        var starterRules = new[]
        {
            new WinPersonalization.Core.Models.AutomationRule
            {
                Id = "rule-build-notify",
                Name = "Build Completion Notification",
                Description = "Publishes a confirmation notice when a tracked build finishes.",
                IsEnabled = true,
                Trigger = WinPersonalization.Core.Models.AutomationTriggerType.ActivityCompleted,
                Condition = new WinPersonalization.Core.Models.AutomationCondition
                {
                    RequiredActivityKind = WinPersonalization.Core.Models.ActivityKind.Build
                },
                Action = WinPersonalization.Core.Models.AutomationActionType.PublishActivityNotification,
                ActionParameter = "Build task completed"
            },
            new WinPersonalization.Core.Models.AutomationRule
            {
                Id = "rule-focus-island",
                Name = "Show Island When Focus Starts",
                Description = "Ensures Dynamic Island appears when Focus Mode is activated.",
                IsEnabled = false,
                Trigger = WinPersonalization.Core.Models.AutomationTriggerType.FocusModeEnabled,
                Action = WinPersonalization.Core.Models.AutomationActionType.ToggleDynamicIsland,
                ActionParameter = "show"
            }
        };

        foreach (var rule in starterRules)
        {
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                INSERT OR IGNORE INTO automation_rules (id, name, is_enabled, updated_utc, rule_json)
                VALUES ($id, $name, $enabled, $updatedUtc, $json);
                """;
            cmd.Parameters.AddWithValue("$id", rule.Id);
            cmd.Parameters.AddWithValue("$name", rule.Name);
            cmd.Parameters.AddWithValue("$enabled", rule.IsEnabled ? 1 : 0);
            cmd.Parameters.AddWithValue("$updatedUtc", rule.UpdatedUtc.ToString("O"));
            cmd.Parameters.AddWithValue("$json", JsonSerializer.Serialize(rule, SerializerOptions));
            await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
