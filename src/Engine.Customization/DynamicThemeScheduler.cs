using System.Text.Json;
using WinPersonalization.Core;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Customization;

/// <summary>
/// Persists and evaluates time-of-day and battery-saver automatic theme rules
/// under %LocalAppData%\WinPersonalizationPlaceholder\customization\.
/// </summary>
public sealed class DynamicThemeScheduler : IDynamicThemeScheduler
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly object _sync = new();
    private readonly IDiagnosticLogger? _logger;
    private List<DynamicThemeRule> _rules = [];

    public DynamicThemeScheduler(string? customizationDirectoryPath = null, IDiagnosticLogger? logger = null)
    {
        var baseDir = string.IsNullOrWhiteSpace(customizationDirectoryPath)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                AppMetadata.LocalDataFolderName,
                "customization")
            : customizationDirectoryPath;

        CustomizationDirectoryPath = baseDir;
        RulesFilePath = Path.Combine(baseDir, "dynamic-theme-rules.json");
        _logger = logger;
    }

    public string CustomizationDirectoryPath { get; }
    public string RulesFilePath { get; }

    public IReadOnlyList<DynamicThemeRule> Rules
    {
        get
        {
            lock (_sync)
            {
                return _rules.Select(CloneRule).ToList();
            }
        }
    }

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            Directory.CreateDirectory(CustomizationDirectoryPath);

            if (!File.Exists(RulesFilePath))
            {
                await WriteAtomicallyAsync([], cancellationToken).ConfigureAwait(false);
                lock (_sync)
                {
                    _rules = [];
                }
                return;
            }

            var loaded = await TryReadRulesAsync(RulesFilePath, cancellationToken).ConfigureAwait(false);
            if (loaded is null && File.Exists(RulesFilePath + ".bak"))
            {
                _logger?.Warning(nameof(DynamicThemeScheduler), "Primary dynamic theme rules file unreadable; recovering from backup.");
                loaded = await TryReadRulesAsync(RulesFilePath + ".bak", cancellationToken).ConfigureAwait(false);
            }

            var normalized = (loaded ?? []).Select(NormalizeRule).ToList();
            lock (_sync)
            {
                _rules = normalized;
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveRuleAsync(DynamicThemeRule rule, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rule);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var normalized = NormalizeRule(rule);
            List<DynamicThemeRule> snapshot;
            lock (_sync)
            {
                var idx = _rules.FindIndex(r => string.Equals(r.Id, normalized.Id, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0)
                {
                    _rules[idx] = normalized;
                }
                else
                {
                    _rules.Add(normalized);
                }

                snapshot = _rules.Select(CloneRule).ToList();
            }

            await WriteAtomicallyAsync(snapshot, cancellationToken).ConfigureAwait(false);
            _logger?.Info(nameof(DynamicThemeScheduler), $"Saved dynamic theme rule '{normalized.Name}' ({normalized.Id}).");
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> DeleteRuleAsync(string ruleId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(ruleId))
        {
            return false;
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            bool removed;
            List<DynamicThemeRule> snapshot;
            lock (_sync)
            {
                var count = _rules.RemoveAll(r => string.Equals(r.Id, ruleId, StringComparison.OrdinalIgnoreCase));
                removed = count > 0;
                snapshot = _rules.Select(CloneRule).ToList();
            }

            if (removed)
            {
                await WriteAtomicallyAsync(snapshot, cancellationToken).ConfigureAwait(false);
                _logger?.Info(nameof(DynamicThemeScheduler), $"Deleted dynamic theme rule '{ruleId}'.");
            }

            return removed;
        }
        finally
        {
            _gate.Release();
        }
    }

    public string? EvaluateRecommendedThemeId(DateTimeOffset nowLocal, bool isBatterySaverOn)
    {
        List<DynamicThemeRule> snapshot;
        lock (_sync)
        {
            snapshot = _rules.Select(CloneRule).ToList();
        }

        var localTime = nowLocal.TimeOfDay;

        // Battery-saver rules take precedence when battery saver is active.
        if (isBatterySaverOn)
        {
            foreach (var rule in snapshot)
            {
                if (!rule.IsEnabled || !rule.TriggerOnBatterySaver || string.IsNullOrWhiteSpace(rule.TargetThemeId))
                {
                    continue;
                }

                if (rule.StartTimeLocal is null && rule.EndTimeLocal is null)
                {
                    return rule.TargetThemeId;
                }

                if (MatchesTimeWindow(localTime, rule.StartTimeLocal, rule.EndTimeLocal))
                {
                    return rule.TargetThemeId;
                }
            }
        }

        // Standard time-of-day rules.
        foreach (var rule in snapshot)
        {
            if (!rule.IsEnabled || rule.TriggerOnBatterySaver || string.IsNullOrWhiteSpace(rule.TargetThemeId))
            {
                continue;
            }

            if (rule.StartTimeLocal is null && rule.EndTimeLocal is null)
            {
                continue;
            }

            if (MatchesTimeWindow(localTime, rule.StartTimeLocal, rule.EndTimeLocal))
            {
                return rule.TargetThemeId;
            }
        }

        return null;
    }

    public static IReadOnlyList<DynamicThemeRule> CreateDefaultSuggestedRules() =>
    [
        new DynamicThemeRule
        {
            Id = "rule-daylight",
            Name = "Daytime Clarity",
            IsEnabled = false,
            StartTimeLocal = new TimeSpan(7, 0, 0),
            EndTimeLocal = new TimeSpan(19, 0, 0),
            TriggerOnBatterySaver = false,
            TargetThemeId = "daylight-paper"
        },
        new DynamicThemeRule
        {
            Id = "rule-night",
            Name = "Evening Obsidian",
            IsEnabled = false,
            StartTimeLocal = new TimeSpan(19, 0, 0),
            EndTimeLocal = new TimeSpan(7, 0, 0),
            TriggerOnBatterySaver = false,
            TargetThemeId = "obsidian-linear"
        },
        new DynamicThemeRule
        {
            Id = "rule-battery-saver",
            Name = "Battery Saver Dark",
            IsEnabled = false,
            StartTimeLocal = null,
            EndTimeLocal = null,
            TriggerOnBatterySaver = true,
            TargetThemeId = "obsidian-linear"
        }
    ];

    private static bool MatchesTimeWindow(TimeSpan current, TimeSpan? startOpt, TimeSpan? endOpt)
    {
        if (startOpt is TimeSpan start && endOpt is TimeSpan end)
        {
            if (start == end)
            {
                return false;
            }

            return start < end
                ? current >= start && current < end
                : current >= start || current < end;
        }

        if (startOpt is TimeSpan s)
        {
            return current >= s;
        }

        if (endOpt is TimeSpan e)
        {
            return current < e;
        }

        return false;
    }

    private async Task<List<DynamicThemeRule>?> TryReadRulesAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            var json = await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
            return JsonSerializer.Deserialize<List<DynamicThemeRule>>(json, SerializerOptions);
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            _logger?.Warning(nameof(DynamicThemeScheduler), $"Failed reading rules from '{path}': {ex.Message}");
            return null;
        }
    }

    private async Task WriteAtomicallyAsync(List<DynamicThemeRule> rules, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(CustomizationDirectoryPath);
        var tempPath = RulesFilePath + ".tmp";
        var backupPath = RulesFilePath + ".bak";
        var json = JsonSerializer.Serialize(rules, SerializerOptions);

        await File.WriteAllTextAsync(tempPath, json, cancellationToken).ConfigureAwait(false);
        if (File.Exists(RulesFilePath))
        {
            File.Copy(RulesFilePath, backupPath, overwrite: true);
        }

        File.Move(tempPath, RulesFilePath, overwrite: true);
    }

    private static DynamicThemeRule NormalizeRule(DynamicThemeRule rule)
    {
        var id = string.IsNullOrWhiteSpace(rule.Id)
            ? Guid.NewGuid().ToString("N")[..10]
            : rule.Id.Trim();

        var name = string.IsNullOrWhiteSpace(rule.Name)
            ? (rule.TriggerOnBatterySaver ? "Battery Saver Rule" : "Scheduled Theme Rule")
            : rule.Name.Trim();

        return new DynamicThemeRule
        {
            Id = id,
            Name = name,
            IsEnabled = rule.IsEnabled,
            StartTimeLocal = NormalizeTimeOfDay(rule.StartTimeLocal),
            EndTimeLocal = NormalizeTimeOfDay(rule.EndTimeLocal),
            TriggerOnBatterySaver = rule.TriggerOnBatterySaver,
            TargetThemeId = string.IsNullOrWhiteSpace(rule.TargetThemeId) ? "obsidian-linear" : rule.TargetThemeId.Trim()
        };
    }

    private static TimeSpan? NormalizeTimeOfDay(TimeSpan? value)
    {
        if (value is null)
        {
            return null;
        }

        var v = value.Value;
        if (v < TimeSpan.Zero || v >= TimeSpan.FromDays(1))
        {
            var ticks = ((v.Ticks % TimeSpan.TicksPerDay) + TimeSpan.TicksPerDay) % TimeSpan.TicksPerDay;
            return TimeSpan.FromTicks(ticks);
        }

        return v;
    }

    private static DynamicThemeRule CloneRule(DynamicThemeRule r) => new()
    {
        Id = r.Id,
        Name = r.Name,
        IsEnabled = r.IsEnabled,
        StartTimeLocal = r.StartTimeLocal,
        EndTimeLocal = r.EndTimeLocal,
        TriggerOnBatterySaver = r.TriggerOnBatterySaver,
        TargetThemeId = r.TargetThemeId
    };
}
