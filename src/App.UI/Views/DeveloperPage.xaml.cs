using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinPersonalization.Core;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;
using WinPersonalization.Ecosystem;

namespace WinPersonalization.App.Views;

public sealed partial class DeveloperPage : Page
{
    private IDeveloperCompanionService? _companion;
    private DeveloperCompanionService? _concreteCompanion;

    public DeveloperPage()
    {
        InitializeComponent();
        Loaded += OnPageLoaded;
        Unloaded += OnPageUnloaded;
    }

    private void OnPageLoaded(object sender, RoutedEventArgs e)
    {
        _companion = App.Services.ResolvePhaseService<IDeveloperCompanionService>();
        _concreteCompanion = _companion as DeveloperCompanionService;

        if (_companion is not null)
        {
            _companion.SessionsChanged += OnSessionsChanged;
        }
        else
        {
            ShowStatus("IDeveloperCompanionService is not registered in AppServices.", InfoBarSeverity.Warning);
        }

        var ipc = App.Services.DynamicIslandService.IpcListener;
        IpcEndpointText.Text = $@"\\.\pipe\{AppMetadata.ActivityPipeName} • {(ipc.IsListening ? "Listening" : "Stopped")} • {ipc.AcceptedMessages} message(s) accepted";

        if (string.IsNullOrWhiteSpace(GitRepoPathBox.Text))
        {
            GitRepoPathBox.Text = Environment.CurrentDirectory;
        }

        RefreshSessions();
    }

    private void OnPageUnloaded(object sender, RoutedEventArgs e)
    {
        if (_companion is not null)
        {
            _companion.SessionsChanged -= OnSessionsChanged;
        }
    }

    private void OnSessionsChanged(object? sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(RefreshSessions);

    private void RefreshSessions()
    {
        if (_companion is null)
        {
            SessionsList.ItemsSource = Array.Empty<DeveloperSessionRow>();
            NoSessionsText.Visibility = Visibility.Visible;
            return;
        }

        var rows = _companion.ActiveSessions.Select(s => new DeveloperSessionRow(
            $"{s.AgentName} — {s.RepositoryName}",
            s.StatusText,
            $"{s.State} ({s.UpdatedUtc.ToLocalTime():HH:mm:ss})")).ToList();

        SessionsList.ItemsSource = rows;
        NoSessionsText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void TrackActive_Click(object sender, RoutedEventArgs e) => SubmitAgentState(ActivityLifecycleState.Active);
    private void TrackCompleted_Click(object sender, RoutedEventArgs e) => SubmitAgentState(ActivityLifecycleState.Completed);
    private void TrackFailed_Click(object sender, RoutedEventArgs e) => SubmitAgentState(ActivityLifecycleState.Failed);

    private void SubmitAgentState(ActivityLifecycleState state)
    {
        if (_companion is null)
        {
            return;
        }

        var agent = AgentCombo.Text?.Trim();
        if (string.IsNullOrWhiteSpace(agent))
        {
            agent = (AgentCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Claude Code";
        }

        var repo = string.IsNullOrWhiteSpace(RepoNameBox.Text) ? "workspace" : RepoNameBox.Text.Trim();
        var status = string.IsNullOrWhiteSpace(AgentStatusBox.Text) ? state.ToString() : AgentStatusBox.Text.Trim();

        _companion.TrackAgentActivity(agent, repo, status, state);
        RefreshSessions();
        ShowStatus($"Published '{agent}' ({state}) to Universal Activity Engine & Dynamic Island.", InfoBarSeverity.Success);
    }

    private async void InspectGit_Click(object sender, RoutedEventArgs e)
    {
        if (_concreteCompanion is null)
        {
            ShowStatus("DeveloperCompanionService is unavailable.", InfoBarSeverity.Warning);
            return;
        }

        var result = await _concreteCompanion.InspectLocalRepositoryAsync(GitRepoPathBox.Text);
        if (!result.IsGitRepository)
        {
            GitBranchSummaryText.Text = "No Git Repository Detected";
            GitStatusDetailText.Text = result.StatusMessage;
            GitChangesList.ItemsSource = Array.Empty<string>();
            ShowStatus(result.StatusMessage, InfoBarSeverity.Informational);
            return;
        }

        GitBranchSummaryText.Text = $"{result.RepositoryName} • Branch: {result.BranchName} (↑{result.AheadCount} ↓{result.BehindCount})";
        GitStatusDetailText.Text = result.StatusMessage;
        GitChangesList.ItemsSource = result.ChangedLines;
        ShowStatus($"Inspected local repo '{result.RepositoryName}': {result.StatusMessage}.", InfoBarSeverity.Success);
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusInfoBar.Severity = severity;
        StatusInfoBar.Message = message;
        StatusInfoBar.IsOpen = true;
    }
}

public sealed record DeveloperSessionRow(string Header, string StatusText, string StateText);
