using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Activity;

/// <summary>
/// Foundational Engine 1: Centralized event-driven Universal Desktop Activity Engine.
/// Receives events from Windows APIs, Coding Agents, Builds, Media, and Plugins,
/// and routes prioritized state simultaneously to Dynamic Island, Activity Hub, and Widgets.
/// </summary>
public sealed class UniversalActivityEngine : IUniversalActivityEngine
{
    private readonly object _sync = new();
    private readonly Dictionary<string, IslandActivity> _activities = new(StringComparer.OrdinalIgnoreCase);
    private readonly IActivityHistoryStorage? _historyStorage;
    private readonly IDiagnosticLogger _logger;
    private readonly Timer _expiryTimer;

    private DynamicIslandConfig _config = new();
    private bool _isFocusModeActive;
    private bool _isSuppressed;

    public UniversalActivityEngine(IDiagnosticLogger logger, IActivityHistoryStorage? historyStorage = null)
    {
        _logger = logger;
        _historyStorage = historyStorage;
        _expiryTimer = new Timer(_ => PruneExpired(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    public event EventHandler? ActivitiesChanged;
    public event EventHandler<IslandActivity>? ActivityPublished;
    public event EventHandler<ActivityHistoryRecord>? ActivityArchived;

    public bool IsFocusModeActive
    {
        get { lock (_sync) { return _isFocusModeActive; } }
    }

    public bool IsSuppressedByEnvironment
    {
        get { lock (_sync) { return _isSuppressed; } }
    }

    public IslandActivity? PrimaryActivity
    {
        get { lock (_sync) { return GetOrderedVisibleActivitiesLocked().FirstOrDefault(); } }
    }

    public IReadOnlyList<IslandActivity> ActiveActivities
    {
        get { lock (_sync) { return GetOrderedVisibleActivitiesLocked(); } }
    }

    public void ConfigureRules(DynamicIslandConfig config)
    {
        lock (_sync)
        {
            _config = config;
            RescheduleExpiryLocked();
        }

        ActivitiesChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetFocusMode(bool isActive)
    {
        lock (_sync)
        {
            if (_isFocusModeActive == isActive)
            {
                return;
            }

            _isFocusModeActive = isActive;
        }

        ActivitiesChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetEnvironmentalSuppression(bool suppressed, string? reason = null)
    {
        lock (_sync)
        {
            if (_isSuppressed == suppressed)
            {
                return;
            }

            _isSuppressed = suppressed;
            if (!string.IsNullOrWhiteSpace(reason))
            {
                _logger.Info(nameof(UniversalActivityEngine), $"Suppression={(suppressed ? "ON" : "OFF")}: {reason}");
            }
        }

        ActivitiesChanged?.Invoke(this, EventArgs.Empty);
    }

    public void PublishOrUpdate(IslandActivity activity)
    {
        ArgumentNullException.ThrowIfNull(activity);
        var isNewOrUpdated = false;

        lock (_sync)
        {
            if (!IsModuleEnabledLocked(activity.SourceModule))
            {
                return;
            }

            if (activity.IsTransient && activity.ExpiresUtc is null && _config.DefaultNotificationSeconds > 0)
            {
                activity.ExpiresUtc = DateTimeOffset.UtcNow.AddSeconds(_config.DefaultNotificationSeconds);
            }

            if (activity.Kind == ActivityKind.Notification &&
                !string.IsNullOrWhiteSpace(activity.GroupKey) &&
                _activities.Values.FirstOrDefault(a =>
                    a.Kind == ActivityKind.Notification &&
                    string.Equals(a.GroupKey, activity.GroupKey, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(a.SourceApp, activity.SourceApp, StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(a.Id, activity.Id, StringComparison.OrdinalIgnoreCase)) is { } existingGroup)
            {
                existingGroup.GroupCount++;
                existingGroup.Title = activity.Title;
                existingGroup.Subtitle = $"{existingGroup.GroupCount} notifications • {activity.Subtitle}";
                existingGroup.CreatedUtc = DateTimeOffset.UtcNow;
                existingGroup.ExpiresUtc = activity.ExpiresUtc;
                RescheduleExpiryLocked();
                isNewOrUpdated = true;
            }
            else
            {
                _activities[activity.Id] = activity;
                RescheduleExpiryLocked();
                isNewOrUpdated = true;
            }
        }

        if (isNewOrUpdated)
        {
            ActivityPublished?.Invoke(this, activity);
            ActivitiesChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void CompleteActivity(string activityId, bool succeeded = true, string? completionSummary = null)
    {
        ActivityHistoryRecord? archive = null;
        lock (_sync)
        {
            if (_activities.TryGetValue(activityId, out var existing))
            {
                existing.State = succeeded ? ActivityLifecycleState.Completed : ActivityLifecycleState.Failed;
                existing.Progress = succeeded ? 1.0 : existing.Progress;
                if (!string.IsNullOrWhiteSpace(completionSummary))
                {
                    existing.Subtitle = completionSummary;
                }

                existing.IsTransient = true;
                existing.ExpiresUtc = DateTimeOffset.UtcNow.AddSeconds(Math.Max(4, _config.DefaultNotificationSeconds));
                archive = ToHistoryRecord(existing, existing.State);
                RescheduleExpiryLocked();
            }
        }

        if (archive is not null)
        {
            ArchiveInBackground(archive);
            ActivitiesChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void Dismiss(string activityId)
    {
        ActivityHistoryRecord? archive = null;
        lock (_sync)
        {
            if (_activities.Remove(activityId, out var removed))
            {
                if (removed.Kind != ActivityKind.Music)
                {
                    archive = ToHistoryRecord(removed, ActivityLifecycleState.Dismissed);
                }

                RescheduleExpiryLocked();
            }
        }

        if (archive is not null)
        {
            ArchiveInBackground(archive);
        }

        if (archive is not null || _activities.Count >= 0)
        {
            ActivitiesChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void ClearModuleActivities(IslandModuleId moduleId)
    {
        var anyRemoved = false;
        lock (_sync)
        {
            var ids = _activities.Values
                .Where(a => a.SourceModule == moduleId)
                .Select(a => a.Id)
                .ToList();

            foreach (var id in ids)
            {
                anyRemoved |= _activities.Remove(id);
            }

            if (anyRemoved)
            {
                RescheduleExpiryLocked();
            }
        }

        if (anyRemoved)
        {
            ActivitiesChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public async Task<IReadOnlyList<ActivityHistoryRecord>> GetHistoryAsync(int limit = 50, CancellationToken cancellationToken = default)
    {
        if (_historyStorage is null)
        {
            return [];
        }

        return await _historyStorage.GetRecentHistoryAsync(limit, cancellationToken).ConfigureAwait(false);
    }

    public async Task ClearHistoryAsync(CancellationToken cancellationToken = default)
    {
        if (_historyStorage is not null)
        {
            await _historyStorage.ClearHistoryAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private List<IslandActivity> GetOrderedVisibleActivitiesLocked()
    {
        var now = DateTimeOffset.UtcNow;
        var expired = _activities.Values
            .Where(a => a.ExpiresUtc is not null && a.ExpiresUtc <= now)
            .ToList();

        foreach (var item in expired)
        {
            _activities.Remove(item.Id);
            if (item.State == ActivityLifecycleState.Active && item.Kind != ActivityKind.Music)
            {
                ArchiveInBackground(ToHistoryRecord(item, ActivityLifecycleState.Completed));
            }
        }

        IEnumerable<IslandActivity> query = _activities.Values
            .Where(a => IsModuleEnabledLocked(a.SourceModule));

        if (_isFocusModeActive)
        {
            query = query.Where(a =>
                a.Priority == ActivityPriority.Critical ||
                a.Kind is ActivityKind.Focus or ActivityKind.Timer or ActivityKind.PrivacyIndicator);
        }

        return query
            .OrderByDescending(a => (int)a.Priority)
            .ThenByDescending(a => GetModuleWeightLocked(a.SourceModule))
            .ThenByDescending(a => a.CreatedUtc)
            .ToList();
    }

    private bool IsModuleEnabledLocked(IslandModuleId moduleId)
    {
        var pref = _config.Modules.FirstOrDefault(m => m.ModuleId == moduleId);
        return pref?.IsEnabled ?? true;
    }

    private int GetModuleWeightLocked(IslandModuleId moduleId)
    {
        var pref = _config.Modules.FirstOrDefault(m => m.ModuleId == moduleId);
        return pref?.PriorityWeight ?? 30;
    }

    private void RescheduleExpiryLocked()
    {
        var nextExpiry = _activities.Values
            .Where(a => a.ExpiresUtc is not null)
            .Select(a => a.ExpiresUtc!.Value)
            .OrderBy(t => t)
            .FirstOrDefault();

        if (nextExpiry == default)
        {
            _expiryTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            return;
        }

        var delay = nextExpiry - DateTimeOffset.UtcNow;
        if (delay < TimeSpan.FromMilliseconds(50))
        {
            delay = TimeSpan.FromMilliseconds(50);
        }

        _expiryTimer.Change(delay, Timeout.InfiniteTimeSpan);
    }

    private void PruneExpired()
    {
        var archives = new List<ActivityHistoryRecord>();
        var changed = false;

        lock (_sync)
        {
            var now = DateTimeOffset.UtcNow;
            var expired = _activities.Values
                .Where(a => a.ExpiresUtc is not null && a.ExpiresUtc <= now)
                .ToList();

            changed = expired.Count > 0;
            foreach (var item in expired)
            {
                _activities.Remove(item.Id);
                if (item.State == ActivityLifecycleState.Active && item.Kind != ActivityKind.Music)
                {
                    archives.Add(ToHistoryRecord(item, ActivityLifecycleState.Completed));
                }
            }

            RescheduleExpiryLocked();
        }

        foreach (var rec in archives)
        {
            ArchiveInBackground(rec);
        }

        if (changed)
        {
            ActivitiesChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void ArchiveInBackground(ActivityHistoryRecord record)
    {
        ActivityArchived?.Invoke(this, record);
        if (_historyStorage is null)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await _historyStorage.AppendHistoryAsync(record).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.Warning(nameof(UniversalActivityEngine), $"Failed archiving activity history: {ex.Message}");
            }
        });
    }

    private static ActivityHistoryRecord ToHistoryRecord(IslandActivity act, ActivityLifecycleState state) =>
        new(act.Id, act.Kind, act.SourceApp, act.Title, act.Subtitle, state, act.CreatedUtc, DateTimeOffset.UtcNow);

    public void Dispose() => _expiryTimer.Dispose();
}
