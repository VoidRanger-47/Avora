using WinPersonalization.Core.Models;

namespace WinPersonalization.Core.Interfaces;

/// <summary>
/// Foundational Engine 1: Universal Desktop Activity Engine.
/// Single event-driven hub feeding Dynamic Island, Activity Hub, Notification Center, and future Widgets.
/// </summary>
public interface IUniversalActivityEngine : IActivityManager
{
    event EventHandler<IslandActivity>? ActivityPublished;
    event EventHandler<ActivityHistoryRecord>? ActivityArchived;

    void CompleteActivity(string activityId, bool succeeded = true, string? completionSummary = null);
    Task<IReadOnlyList<ActivityHistoryRecord>> GetHistoryAsync(int limit = 50, CancellationToken cancellationToken = default);
    Task ClearHistoryAsync(CancellationToken cancellationToken = default);
}

public interface IActivityHistoryStorage
{
    Task AppendHistoryAsync(ActivityHistoryRecord record, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ActivityHistoryRecord>> GetRecentHistoryAsync(int limit = 50, CancellationToken cancellationToken = default);
    Task ClearHistoryAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Foundational Engine 3: Desktop Automation Engine.
/// </summary>
public interface IAutomationEngine
{
    Task InitializeAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AutomationRule>> GetRulesAsync(CancellationToken cancellationToken = default);
    Task SaveRuleAsync(AutomationRule rule, CancellationToken cancellationToken = default);
    Task<bool> DeleteRuleAsync(string ruleId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AutomationExecutionRecord>> GetExecutionHistoryAsync(int limit = 30, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AutomationExecutionRecord>> EvaluateTriggerAsync(
        AutomationTriggerType trigger,
        string? triggerValue = null,
        IslandActivity? contextActivity = null,
        int? currentBatteryPercent = null,
        CancellationToken cancellationToken = default);
}

public interface IAutomationStorage
{
    Task<IReadOnlyList<AutomationRule>> GetRulesAsync(CancellationToken cancellationToken = default);
    Task SaveRuleAsync(AutomationRule rule, CancellationToken cancellationToken = default);
    Task<bool> DeleteRuleAsync(string ruleId, CancellationToken cancellationToken = default);
    Task RecordExecutionAsync(AutomationExecutionRecord record, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AutomationExecutionRecord>> GetRecentExecutionsAsync(int limit = 30, CancellationToken cancellationToken = default);
}

public interface IAudioSessionMixerProvider
{
    string GetDefaultOutputDeviceName();
    IReadOnlyList<AudioSessionAppInfo> GetActiveSessions();
    bool SetSessionVolume(uint processId, string sessionId, float level);
    bool SetSessionMute(uint processId, string sessionId, bool mute);
}

public interface IBluetoothCompanionProvider
{
    Task<IReadOnlyList<BluetoothDeviceSummary>> GetConnectedDevicesAsync(CancellationToken cancellationToken = default);
}

public interface IFileDropZoneService : IDisposable
{
    int ExpirationMinutes { get; set; }
    IReadOnlyList<DropZoneFileItem> Items { get; }
    event EventHandler? ItemsChanged;
    void AddPaths(IEnumerable<string> paths);
    void Remove(string itemId);
    void Clear();
}

public interface ISharedSystemMonitorService : IDisposable
{
    SystemTelemetrySnapshot LatestSnapshot { get; }
    int SubscriberCount { get; }
    event EventHandler<SystemTelemetrySnapshot>? SnapshotUpdated;
    IDisposable AcquireSubscription();
}

public interface ILocalActivityIpcListener : IDisposable
{
    string PipeName { get; }
    bool IsListening { get; }
    long AcceptedMessages { get; }
    void Start();
}
