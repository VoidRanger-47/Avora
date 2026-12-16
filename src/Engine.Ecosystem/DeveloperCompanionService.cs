using System.Diagnostics;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;
using ActivityKind = WinPersonalization.Core.Models.ActivityKind;

namespace WinPersonalization.Ecosystem;

/// <summary>
/// Developer Companion tracking coding agents (Claude Code, Codex, IDE builds) through the
/// Universal Activity Engine, plus an explicit read-only local Git repository inspector.
/// </summary>
public sealed class DeveloperCompanionService : IDeveloperCompanionService
{
    private const int MaxTrackedSessions = 50;

    private readonly IActivityManager? _activityManager;
    private readonly IDiagnosticLogger? _logger;
    private readonly object _sync = new();
    private readonly List<DeveloperAgentSession> _sessions = [];

    public DeveloperCompanionService(
        IActivityManager? activityManager = null,
        IDiagnosticLogger? logger = null)
    {
        _activityManager = activityManager;
        _logger = logger;
    }

    public IReadOnlyList<DeveloperAgentSession> ActiveSessions
    {
        get
        {
            lock (_sync)
            {
                return _sessions.OrderByDescending(s => s.UpdatedUtc).ToList();
            }
        }
    }

    public event EventHandler? SessionsChanged;

    public void TrackAgentActivity(
        string agentName,
        string repositoryName,
        string statusText,
        ActivityLifecycleState state)
    {
        var cleanAgent = string.IsNullOrWhiteSpace(agentName) ? "Coding Agent" : agentName.Trim();
        var cleanRepo = string.IsNullOrWhiteSpace(repositoryName) ? "workspace" : repositoryName.Trim();
        var cleanStatus = string.IsNullOrWhiteSpace(statusText) ? state.ToString() : statusText.Trim();
        var sessionId = BuildSessionKey(cleanAgent, cleanRepo);
        var now = DateTimeOffset.UtcNow;

        var session = new DeveloperAgentSession(
            sessionId,
            cleanAgent,
            cleanRepo,
            cleanStatus,
            state,
            now);

        lock (_sync)
        {
            var idx = _sessions.FindIndex(s => string.Equals(s.SessionId, sessionId, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0)
            {
                _sessions[idx] = session;
            }
            else
            {
                _sessions.Add(session);
                if (_sessions.Count > MaxTrackedSessions)
                {
                    var oldest = _sessions.OrderBy(s => s.UpdatedUtc).First();
                    _sessions.Remove(oldest);
                }
            }
        }

        SyncToActivityEngine(session);
        SessionsChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task<GitRepositoryStatus> InspectLocalRepositoryAsync(
        string? directoryPath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(directoryPath))
        {
            return GitRepositoryStatus.Unavailable("Enter a local repository folder path to inspect.");
        }

        var fullPath = directoryPath.Trim();
        if (!Directory.Exists(fullPath))
        {
            return GitRepositoryStatus.Unavailable($"Folder not found: {fullPath}");
        }

        if (!Directory.Exists(Path.Combine(fullPath, ".git")) &&
            !File.Exists(Path.Combine(fullPath, ".git")))
        {
            return GitRepositoryStatus.Unavailable($"No .git metadata detected in '{Path.GetFileName(fullPath)}'.");
        }

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "git",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            psi.ArgumentList.Add("-C");
            psi.ArgumentList.Add(fullPath);
            psi.ArgumentList.Add("status");
            psi.ArgumentList.Add("--short");
            psi.ArgumentList.Add("--branch");
            psi.ArgumentList.Add("--porcelain=v1");

            using var process = Process.Start(psi);
            if (process is null)
            {
                return GitRepositoryStatus.Unavailable("Failed to launch read-only git status check.");
            }

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(4));

            var outputTask = process.StandardOutput.ReadToEndAsync(timeoutCts.Token);
            var errorTask = process.StandardError.ReadToEndAsync(timeoutCts.Token);
            await process.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);

            var stdout = await outputTask.ConfigureAwait(false);
            var stderr = await errorTask.ConfigureAwait(false);

            if (process.ExitCode != 0)
            {
                return GitRepositoryStatus.Unavailable(string.IsNullOrWhiteSpace(stderr) ? "git status exited with an error." : stderr.Trim());
            }

            return ParsePorcelainStatus(Path.GetFileName(fullPath.TrimEnd('\\', '/')), stdout);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or OperationCanceledException or IOException)
        {
            _logger?.Warning(nameof(DeveloperCompanionService), $"Git status check skipped: {ex.Message}");
            return GitRepositoryStatus.Unavailable($"Git CLI unavailable or timed out ({ex.Message}).");
        }
    }

    public static GitRepositoryStatus ParsePorcelainStatus(string repoName, string porcelainOutput)
    {
        var lines = (porcelainOutput ?? string.Empty)
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);

        var branch = "HEAD";
        var ahead = 0;
        var behind = 0;
        var changes = new List<string>();

        foreach (var raw in lines)
        {
            if (raw.StartsWith("## ", StringComparison.Ordinal))
            {
                var header = raw[3..].Trim();
                var dotIdx = header.IndexOf("...", StringComparison.Ordinal);
                branch = dotIdx >= 0 ? header[..dotIdx].Trim() : header.Split(' ')[0];

                var bracketStart = header.IndexOf('[');
                var bracketEnd = header.LastIndexOf(']');
                if (bracketStart >= 0 && bracketEnd > bracketStart)
                {
                    var tracking = header[(bracketStart + 1)..bracketEnd];
                    foreach (var part in tracking.Split(',', StringSplitOptions.TrimEntries))
                    {
                        if (part.StartsWith("ahead ", StringComparison.OrdinalIgnoreCase) &&
                            int.TryParse(part[6..], out var a))
                        {
                            ahead = a;
                        }
                        else if (part.StartsWith("behind ", StringComparison.OrdinalIgnoreCase) &&
                                 int.TryParse(part[7..], out var b))
                        {
                            behind = b;
                        }
                    }
                }
            }
            else
            {
                changes.Add(raw);
            }
        }

        return new GitRepositoryStatus(
            IsGitRepository: true,
            RepositoryName: string.IsNullOrWhiteSpace(repoName) ? "repository" : repoName,
            BranchName: branch,
            AheadCount: ahead,
            BehindCount: behind,
            ChangedFileCount: changes.Count,
            ChangedLines: changes.Take(25).ToList(),
            StatusMessage: changes.Count == 0 ? "Clean working tree" : $"{changes.Count} modified/untracked file(s)");
    }

    private void SyncToActivityEngine(DeveloperAgentSession session)
    {
        if (_activityManager is null)
        {
            return;
        }

        var activityId = $"dev-{session.SessionId}";
        if (session.State is ActivityLifecycleState.Completed or ActivityLifecycleState.Failed or ActivityLifecycleState.Dismissed)
        {
            if (_activityManager is IUniversalActivityEngine universal)
            {
                universal.CompleteActivity(
                    activityId,
                    succeeded: session.State == ActivityLifecycleState.Completed,
                    completionSummary: session.StatusText);
            }
            else
            {
                _activityManager.PublishOrUpdate(new IslandActivity
                {
                    Id = activityId,
                    GroupKey = "developer-agent",
                    SourceApp = session.AgentName,
                    Kind = ActivityKind.CodingAgent,
                    Priority = ActivityPriority.BackgroundProgress,
                    Title = $"{session.AgentName} • {session.RepositoryName}",
                    Subtitle = session.StatusText,
                    IconGlyph = "\uE943",
                    State = session.State,
                    ExpiresUtc = DateTimeOffset.UtcNow.AddSeconds(12)
                });
            }
            return;
        }

        _activityManager.PublishOrUpdate(new IslandActivity
        {
            Id = activityId,
            GroupKey = "developer-agent",
            SourceApp = session.AgentName,
            Kind = ActivityKind.CodingAgent,
            Priority = ActivityPriority.BackgroundProgress,
            Title = $"{session.AgentName} • {session.RepositoryName}",
            Subtitle = session.StatusText,
            IconGlyph = "\uE943",
            IsIndeterminate = session.State == ActivityLifecycleState.Active,
            State = session.State
        });
    }

    private static string BuildSessionKey(string agentName, string repositoryName)
    {
        static string Slug(string s) =>
            new(s.Trim().ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray());

        return $"{Slug(agentName)}--{Slug(repositoryName)}";
    }
}

public sealed record GitRepositoryStatus(
    bool IsGitRepository,
    string RepositoryName,
    string BranchName,
    int AheadCount,
    int BehindCount,
    int ChangedFileCount,
    IReadOnlyList<string> ChangedLines,
    string StatusMessage)
{
    public static GitRepositoryStatus Unavailable(string message) =>
        new(false, string.Empty, string.Empty, 0, 0, 0, [], message);
}
