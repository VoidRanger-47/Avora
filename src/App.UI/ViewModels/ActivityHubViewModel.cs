using System.Collections.ObjectModel;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.App.ViewModels;

public sealed class ActivityHubViewModel : ObservableBase
{
    private readonly IUniversalActivityEngine _activityEngine;
    private readonly IDeveloperActivityBridge _bridge;
    private readonly ILocalActivityIpcListener _ipcListener;
    private string _statusMessage = string.Empty;

    public ActivityHubViewModel(
        IUniversalActivityEngine activityEngine,
        IDeveloperActivityBridge bridge,
        ILocalActivityIpcListener ipcListener)
    {
        _activityEngine = activityEngine;
        _bridge = bridge;
        _ipcListener = ipcListener;
    }

    public ObservableCollection<IslandActivity> LiveActivities { get; } = [];
    public ObservableCollection<ActivityHistoryRecord> History { get; } = [];

    public string PipeStatusText => _ipcListener.IsListening
        ? $"Listening: \\\\.\\pipe\\{_ipcListener.PipeName} ({_ipcListener.AcceptedMessages} received)"
        : $"Pipe inactive (\\\\.\\pipe\\{_ipcListener.PipeName})";

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public async Task RefreshAsync()
    {
        LiveActivities.Clear();
        foreach (var item in _activityEngine.ActiveActivities)
        {
            LiveActivities.Add(item);
        }

        var hist = await _activityEngine.GetHistoryAsync(40);
        History.Clear();
        foreach (var h in hist)
        {
            History.Add(h);
        }

        OnPropertyChanged(nameof(PipeStatusText));
    }

    public void PublishSample(ActivityKind kind)
    {
        var payload = kind switch
        {
            ActivityKind.CodingAgent => new DeveloperActivityPayload
            {
                PublisherId = "agent.claude.code",
                PublisherName = "Coding Agent",
                ActivityId = "agent-task",
                Kind = ActivityKind.CodingAgent,
                Priority = ActivityPriority.High,
                Title = "Coding Agent: Refactoring Tests",
                Subtitle = "Executing dotnet test across 3 modules",
                IsIndeterminate = true,
                DurationSeconds = 12
            },
            ActivityKind.Build => new DeveloperActivityPayload
            {
                PublisherId = "build.msbuild",
                PublisherName = "MSBuild",
                ActivityId = "build-solution",
                Kind = ActivityKind.Build,
                Priority = ActivityPriority.BackgroundProgress,
                Title = "Building WinPersonalization.sln",
                Subtitle = "Compiling App.UI (x64)",
                Progress = 0.72,
                DurationSeconds = 10
            },
            ActivityKind.TestExecution => new DeveloperActivityPayload
            {
                PublisherId = "test.xunit",
                PublisherName = "xUnit Runner",
                ActivityId = "test-suite",
                Kind = ActivityKind.TestExecution,
                Priority = ActivityPriority.High,
                Title = "Running Unit Tests (18/20)",
                Subtitle = "All completed assertions passing",
                Progress = 0.90,
                DurationSeconds = 9
            },
            ActivityKind.Meeting => new DeveloperActivityPayload
            {
                PublisherId = "calendar.local",
                PublisherName = "Calendar",
                ActivityId = "meeting-standup",
                Kind = ActivityKind.Meeting,
                Priority = ActivityPriority.High,
                Title = "Architecture Sync in 5m",
                Subtitle = "Local reminder • User-configured",
                DurationSeconds = 15
            },
            _ => new DeveloperActivityPayload
            {
                PublisherId = "deploy.cli",
                PublisherName = "Deployment",
                ActivityId = "deploy-stage",
                Kind = ActivityKind.Deployment,
                Priority = ActivityPriority.High,
                Title = "Packaging Unpackaged Release",
                Subtitle = "Generating win-x64 publish output",
                Progress = 0.55,
                DurationSeconds = 10
            }
        };

        var (_, msg) = _bridge.SubmitExternalActivity(payload);
        StatusMessage = msg;
    }

    public void DismissActivity(string activityId)
    {
        _activityEngine.Dismiss(activityId);
        StatusMessage = $"Dismissed '{activityId}'.";
    }

    public void CompleteActivity(string activityId)
    {
        _activityEngine.CompleteActivity(activityId, true, "Completed from Activity Hub");
        StatusMessage = $"Marked '{activityId}' complete.";
    }

    public async Task ClearHistoryAsync()
    {
        await _activityEngine.ClearHistoryAsync();
        await RefreshAsync();
        StatusMessage = "Cleared SQLite activity history.";
    }
}
