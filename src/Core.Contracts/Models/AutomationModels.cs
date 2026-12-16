using System.Text.Json.Serialization;

namespace WinPersonalization.Core.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AutomationTriggerType
{
    Manual,
    ActivityStarted,
    ActivityCompleted,
    FocusModeEnabled,
    BatteryLow,
    ThemeActivated
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AutomationActionType
{
    PublishActivityNotification,
    SetFocusMode,
    ToggleDynamicIsland,
    ApplyTheme
}

public sealed class AutomationRule
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public string Name { get; set; } = "New Automation Rule";
    public string Description { get; set; } = string.Empty;
    public bool IsEnabled { get; set; }
    public AutomationTriggerType Trigger { get; set; } = AutomationTriggerType.Manual;
    public string? TriggerFilterValue { get; set; }
    public AutomationCondition Condition { get; set; } = new();
    public AutomationActionType Action { get; set; } = AutomationActionType.PublishActivityNotification;
    public string? ActionParameter { get; set; }
    public DateTimeOffset UpdatedUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class AutomationCondition
{
    public bool RequireFocusModeOff { get; set; }
    public int? MaxBatteryPercent { get; set; }
    public ActivityKind? RequiredActivityKind { get; set; }
}

public sealed record AutomationExecutionRecord(
    string ExecutionId,
    string RuleId,
    string RuleName,
    AutomationTriggerType Trigger,
    bool Succeeded,
    string Summary,
    DateTimeOffset ExecutedAtUtc);
