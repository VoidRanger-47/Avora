using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Automation;

/// <summary>
/// Foundational Engine 3: Desktop Automation Engine evaluating trigger -> condition -> safe action rules.
/// </summary>
public sealed class AutomationEngineService : IAutomationEngine
{
    private readonly IAutomationStorage _storage;
    private readonly IUniversalActivityEngine _activityEngine;
    private readonly IThemeEngine _themeEngine;
    private readonly IDiagnosticLogger _logger;
    private readonly Func<bool, Task>? _toggleIslandCallback;

    public AutomationEngineService(
        IAutomationStorage storage,
        IUniversalActivityEngine activityEngine,
        IThemeEngine themeEngine,
        IDiagnosticLogger logger,
        Func<bool, Task>? toggleIslandCallback = null)
    {
        _storage = storage;
        _activityEngine = activityEngine;
        _themeEngine = themeEngine;
        _logger = logger;
        _toggleIslandCallback = toggleIslandCallback;
    }

    public Task InitializeAsync(CancellationToken cancellationToken = default) =>
        _storage.GetRulesAsync(cancellationToken);

    public Task<IReadOnlyList<AutomationRule>> GetRulesAsync(CancellationToken cancellationToken = default) =>
        _storage.GetRulesAsync(cancellationToken);

    public Task SaveRuleAsync(AutomationRule rule, CancellationToken cancellationToken = default) =>
        _storage.SaveRuleAsync(rule, cancellationToken);

    public Task<bool> DeleteRuleAsync(string ruleId, CancellationToken cancellationToken = default) =>
        _storage.DeleteRuleAsync(ruleId, cancellationToken);

    public Task<IReadOnlyList<AutomationExecutionRecord>> GetExecutionHistoryAsync(int limit = 30, CancellationToken cancellationToken = default) =>
        _storage.GetRecentExecutionsAsync(limit, cancellationToken);

    public async Task<IReadOnlyList<AutomationExecutionRecord>> EvaluateTriggerAsync(
        AutomationTriggerType trigger,
        string? triggerValue = null,
        IslandActivity? contextActivity = null,
        int? currentBatteryPercent = null,
        CancellationToken cancellationToken = default)
    {
        var rules = await _storage.GetRulesAsync(cancellationToken).ConfigureAwait(false);
        var executed = new List<AutomationExecutionRecord>();

        foreach (var rule in rules.Where(r => r.IsEnabled && r.Trigger == trigger))
        {
            if (!MatchesFilter(rule.TriggerFilterValue, triggerValue))
            {
                continue;
            }

            if (!MatchesConditions(rule.Condition, contextActivity, currentBatteryPercent))
            {
                continue;
            }

            var (ok, summary) = await ExecuteActionSafelyAsync(rule, cancellationToken).ConfigureAwait(false);
            var record = new AutomationExecutionRecord(
                Guid.NewGuid().ToString("N")[..10],
                rule.Id,
                rule.Name,
                trigger,
                ok,
                summary,
                DateTimeOffset.UtcNow);

            await _storage.RecordExecutionAsync(record, cancellationToken).ConfigureAwait(false);
            executed.Add(record);
        }

        return executed;
    }

    private static bool MatchesFilter(string? filter, string? actual)
    {
        if (string.IsNullOrWhiteSpace(filter))
        {
            return true;
        }

        return !string.IsNullOrWhiteSpace(actual) &&
               actual.Contains(filter.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private bool MatchesConditions(AutomationCondition cond, IslandActivity? contextActivity, int? batteryPercent)
    {
        if (cond.RequireFocusModeOff && _activityEngine.IsFocusModeActive)
        {
            return false;
        }

        if (cond.MaxBatteryPercent is int maxBat && batteryPercent is int actualBat && actualBat > maxBat)
        {
            return false;
        }

        if (cond.RequiredActivityKind is ActivityKind reqKind && contextActivity?.Kind != reqKind)
        {
            return false;
        }

        return true;
    }

    private async Task<(bool Ok, string Summary)> ExecuteActionSafelyAsync(AutomationRule rule, CancellationToken cancellationToken)
    {
        try
        {
            switch (rule.Action)
            {
                case AutomationActionType.PublishActivityNotification:
                    _activityEngine.PublishOrUpdate(new IslandActivity
                    {
                        Id = $"auto-{rule.Id}-{DateTime.UtcNow.Ticks % 10000}",
                        SourceApp = "Automation",
                        SourceModule = IslandModuleId.WindowsNotifications,
                        Kind = ActivityKind.Notification,
                        Priority = ActivityPriority.High,
                        Title = rule.Name,
                        Subtitle = string.IsNullOrWhiteSpace(rule.ActionParameter) ? "Automation rule triggered" : rule.ActionParameter!,
                        IconGlyph = "\uE945",
                        IsTransient = true
                    });
                    return (true, $"Published automation notification for '{rule.Name}'.");

                case AutomationActionType.SetFocusMode:
                    var enableFocus = !string.Equals(rule.ActionParameter, "off", StringComparison.OrdinalIgnoreCase);
                    _activityEngine.SetFocusMode(enableFocus);
                    return (true, $"Focus Mode set to {(enableFocus ? "ON" : "OFF")}.");

                case AutomationActionType.ToggleDynamicIsland:
                    if (_toggleIslandCallback is null)
                    {
                        return (false, "Dynamic Island UI callback unavailable in headless mode.");
                    }

                    var show = !string.Equals(rule.ActionParameter, "hide", StringComparison.OrdinalIgnoreCase);
                    await _toggleIslandCallback(show).ConfigureAwait(false);
                    return (true, $"Dynamic Island set to {(show ? "Shown" : "Hidden")}.");

                case AutomationActionType.ApplyTheme:
                    if (string.IsNullOrWhiteSpace(rule.ActionParameter))
                    {
                        return (false, "ApplyTheme rule requires target theme ID.");
                    }

                    await _themeEngine.SetActiveThemeAsync(rule.ActionParameter.Trim(), cancellationToken).ConfigureAwait(false);
                    return (true, $"Activated theme '{rule.ActionParameter.Trim()}'.");

                default:
                    return (false, $"Unsupported automation action: {rule.Action}");
            }
        }
        catch (Exception ex)
        {
            _logger.Warning(nameof(AutomationEngineService), $"Rule '{rule.Name}' failed: {ex.Message}");
            return (false, ex.Message);
        }
    }
}
