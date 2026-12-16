using System.Text.Json;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Storage.Sqlite;

public sealed class SqliteActivityAndAutomationStorage : IActivityHistoryStorage, IAutomationStorage
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private readonly SqliteDatabaseInitializer _initializer;
    private readonly IDiagnosticLogger _logger;

    public SqliteActivityAndAutomationStorage(SqliteDatabaseInitializer initializer, IDiagnosticLogger logger)
    {
        _initializer = initializer;
        _logger = logger;
    }

    public async Task AppendHistoryAsync(ActivityHistoryRecord record, CancellationToken cancellationToken = default)
    {
        await _initializer.InitializeAsync(cancellationToken).ConfigureAwait(false);

        await using var connection = _initializer.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO activity_history (activity_id, kind, source_app, title, subtitle, final_state, created_utc, ended_utc)
            VALUES ($actId, $kind, $src, $title, $sub, $state, $created, $ended);
            """;
        cmd.Parameters.AddWithValue("$actId", record.ActivityId);
        cmd.Parameters.AddWithValue("$kind", record.Kind.ToString());
        cmd.Parameters.AddWithValue("$src", record.SourceApp);
        cmd.Parameters.AddWithValue("$title", record.Title);
        cmd.Parameters.AddWithValue("$sub", record.Subtitle);
        cmd.Parameters.AddWithValue("$state", record.FinalState.ToString());
        cmd.Parameters.AddWithValue("$created", record.CreatedUtc.ToString("O"));
        cmd.Parameters.AddWithValue("$ended", record.EndedUtc.ToString("O"));
        await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<ActivityHistoryRecord>> GetRecentHistoryAsync(int limit = 50, CancellationToken cancellationToken = default)
    {
        await _initializer.InitializeAsync(cancellationToken).ConfigureAwait(false);

        await using var connection = _initializer.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT activity_id, kind, source_app, title, subtitle, final_state, created_utc, ended_utc
            FROM activity_history
            ORDER BY id DESC
            LIMIT $limit;
            """;
        cmd.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 200));

        var list = new List<ActivityHistoryRecord>();
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            _ = Enum.TryParse<ActivityKind>(reader.GetString(1), out var kind);
            _ = Enum.TryParse<ActivityLifecycleState>(reader.GetString(5), out var state);
            list.Add(new ActivityHistoryRecord(
                reader.GetString(0),
                kind,
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                state,
                DateTimeOffset.Parse(reader.GetString(6)),
                DateTimeOffset.Parse(reader.GetString(7))));
        }

        return list;
    }

    public async Task ClearHistoryAsync(CancellationToken cancellationToken = default)
    {
        await _initializer.InitializeAsync(cancellationToken).ConfigureAwait(false);
        await using var connection = _initializer.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "DELETE FROM activity_history;";
        await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<AutomationRule>> GetRulesAsync(CancellationToken cancellationToken = default)
    {
        await _initializer.InitializeAsync(cancellationToken).ConfigureAwait(false);
        await using var connection = _initializer.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT rule_json FROM automation_rules ORDER BY name ASC;";

        var list = new List<AutomationRule>();
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            try
            {
                var rule = JsonSerializer.Deserialize<AutomationRule>(reader.GetString(0), SerializerOptions);
                if (rule is not null) list.Add(rule);
            }
            catch (JsonException ex)
            {
                _logger.Warning(nameof(SqliteActivityAndAutomationStorage), $"Skipped malformed automation rule: {ex.Message}");
            }
        }

        return list;
    }

    public async Task SaveRuleAsync(AutomationRule rule, CancellationToken cancellationToken = default)
    {
        await _initializer.InitializeAsync(cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(rule.Id)) rule.Id = $"rule-{Guid.NewGuid().ToString("N")[..8]}";
        rule.UpdatedUtc = DateTimeOffset.UtcNow;

        await using var connection = _initializer.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO automation_rules (id, name, is_enabled, updated_utc, rule_json)
            VALUES ($id, $name, $enabled, $updatedUtc, $json)
            ON CONFLICT(id) DO UPDATE SET
                name = excluded.name,
                is_enabled = excluded.is_enabled,
                updated_utc = excluded.updated_utc,
                rule_json = excluded.rule_json;
            """;
        cmd.Parameters.AddWithValue("$id", rule.Id);
        cmd.Parameters.AddWithValue("$name", rule.Name);
        cmd.Parameters.AddWithValue("$enabled", rule.IsEnabled ? 1 : 0);
        cmd.Parameters.AddWithValue("$updatedUtc", rule.UpdatedUtc.ToString("O"));
        cmd.Parameters.AddWithValue("$json", JsonSerializer.Serialize(rule, SerializerOptions));
        await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> DeleteRuleAsync(string ruleId, CancellationToken cancellationToken = default)
    {
        await _initializer.InitializeAsync(cancellationToken).ConfigureAwait(false);
        await using var connection = _initializer.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "DELETE FROM automation_rules WHERE id = $id;";
        cmd.Parameters.AddWithValue("$id", ruleId);
        return await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) > 0;
    }

    public async Task RecordExecutionAsync(AutomationExecutionRecord record, CancellationToken cancellationToken = default)
    {
        await _initializer.InitializeAsync(cancellationToken).ConfigureAwait(false);
        await using var connection = _initializer.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO automation_history (execution_id, rule_id, rule_name, trigger_type, succeeded, summary, executed_utc)
            VALUES ($id, $ruleId, $ruleName, $trigger, $ok, $summary, $utc);
            """;
        cmd.Parameters.AddWithValue("$id", record.ExecutionId);
        cmd.Parameters.AddWithValue("$ruleId", record.RuleId);
        cmd.Parameters.AddWithValue("$ruleName", record.RuleName);
        cmd.Parameters.AddWithValue("$trigger", record.Trigger.ToString());
        cmd.Parameters.AddWithValue("$ok", record.Succeeded ? 1 : 0);
        cmd.Parameters.AddWithValue("$summary", record.Summary);
        cmd.Parameters.AddWithValue("$utc", record.ExecutedAtUtc.ToString("O"));
        await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<AutomationExecutionRecord>> GetRecentExecutionsAsync(int limit = 30, CancellationToken cancellationToken = default)
    {
        await _initializer.InitializeAsync(cancellationToken).ConfigureAwait(false);
        await using var connection = _initializer.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT execution_id, rule_id, rule_name, trigger_type, succeeded, summary, executed_utc
            FROM automation_history
            ORDER BY executed_utc DESC
            LIMIT $limit;
            """;
        cmd.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 100));

        var list = new List<AutomationExecutionRecord>();
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            _ = Enum.TryParse<AutomationTriggerType>(reader.GetString(3), out var trigger);
            list.Add(new AutomationExecutionRecord(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                trigger,
                reader.GetInt32(4) != 0,
                reader.GetString(5),
                DateTimeOffset.Parse(reader.GetString(6))));
        }

        return list;
    }
}
