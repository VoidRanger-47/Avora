using WinPersonalization.Core.Models;

namespace WinPersonalization.Core.Interfaces;

public interface IActivityManager : IDisposable
{
    IslandActivity? PrimaryActivity { get; }
    IReadOnlyList<IslandActivity> ActiveActivities { get; }
    bool IsFocusModeActive { get; }
    bool IsSuppressedByEnvironment { get; }

    event EventHandler? ActivitiesChanged;

    void ConfigureRules(DynamicIslandConfig config);
    void SetFocusMode(bool isActive);
    void SetEnvironmentalSuppression(bool suppressed, string? reason = null);
    void PublishOrUpdate(IslandActivity activity);
    void Dismiss(string activityId);
    void ClearModuleActivities(IslandModuleId moduleId);
}

public interface IDeveloperActivityBridge
{
    (bool Accepted, string Message) SubmitExternalActivity(DeveloperActivityPayload payload);
    (bool Accepted, string Message) SubmitExternalActivityJson(string rawJson);
}

public interface IDynamicIslandPresetStorage
{
    Task<IReadOnlyList<DynamicIslandPreset>> GetPresetsAsync(CancellationToken cancellationToken = default);
    Task SavePresetAsync(DynamicIslandPreset preset, CancellationToken cancellationToken = default);
    Task<bool> DeletePresetAsync(string presetId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CustomShortcutItem>> GetCustomShortcutsAsync(CancellationToken cancellationToken = default);
    Task SaveCustomShortcutAsync(CustomShortcutItem shortcut, CancellationToken cancellationToken = default);
    Task<bool> DeleteCustomShortcutAsync(string shortcutId, CancellationToken cancellationToken = default);
}

public interface IDynamicIslandService
{
    bool IsIslandVisible { get; }
    bool IsExpanded { get; }
    DynamicIslandPreset ActivePreset { get; }
    DynamicIslandPreset PreviewPreset { get; }

    event EventHandler<DynamicIslandPreset>? PreviewPresetChanged;
    event EventHandler<bool>? VisibilityChanged;

    Task InitializeAsync(CancellationToken cancellationToken = default);
    Task SetIslandVisibleAsync(bool visible);
    void ToggleExpanded(bool? expand = null);
    void UpdatePreviewConfig(Action<DynamicIslandConfig> mutator);
    Task ApplyAndSavePresetAsync(DynamicIslandPreset preset, CancellationToken cancellationToken = default);
    void LoadPresetIntoPreview(DynamicIslandPreset preset);
    Task<IReadOnlyList<DynamicIslandPreset>> GetPresetsAsync(CancellationToken cancellationToken = default);
    IReadOnlyList<ModuleHealthInfo> GetModuleHealth();
}

public interface IMediaSessionProvider : IDisposable
{
    MediaSessionSnapshot Current { get; }
    event EventHandler<MediaSessionSnapshot>? MediaChanged;
    Task InitializeAsync(CancellationToken cancellationToken = default);
    Task TogglePlayPauseAsync();
    Task NextTrackAsync();
    Task PreviousTrackAsync();
    Task SeekToAsync(TimeSpan position);
}

public interface IAudioMeterProvider : IDisposable
{
    float GetCurrentPeakLevel();
}

public interface IPrivacySensorMonitor : IDisposable
{
    PrivacyStatusSnapshot Current { get; }
    event EventHandler<PrivacyStatusSnapshot>? PrivacyStatusChanged;
    void Start();
}

public interface ISystemTelemetryProvider
{
    SystemTelemetrySnapshot Sample();
}

public interface IClipboardMonitorService : IDisposable
{
    bool IsPaused { get; set; }
    IReadOnlyList<ClipboardHistoryEntry> History { get; }
    event EventHandler? HistoryChanged;
    void Start();
    void RecordTextSnippet(string text);
    void ClearHistory();
}

public interface IDownloadWatcherService : IDisposable
{
    event EventHandler<IslandActivity>? DownloadDetected;
    event EventHandler<string>? DownloadFinishedOrRemoved;
    void Start();
}

public interface IFullscreenStateMonitor
{
    (bool ShouldSuppress, string? ForegroundProcessName) EvaluateSuppression(DynamicIslandConfig config);
}

public interface IShortcutExecutor
{
    bool TriggerScreenshotOverlay();
    (bool Success, string Message) ExecuteTarget(string target, string? arguments = null);
}

public interface IIslandMonitorTopology
{
    IReadOnlyList<string> GetMonitorLabels();
}
