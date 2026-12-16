using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Productivity;

public sealed class WorkspaceManagerService : IWorkspaceManager
{
    private readonly ProductivityStorage _storage;
    private readonly IThemeEngine? _themeEngine;
    private readonly IShortcutExecutor? _shortcutExecutor;
    private readonly IActivityManager? _activityManager;
    private readonly IDesktopModeEngine? _desktopModeEngine;
    private readonly IDiagnosticLogger? _logger;
    private readonly SemaphoreSlim _mutationGate = new(1, 1);
    private readonly object _sync = new();
    private List<WorkspaceDefinition> _workspaces = [];

    public WorkspaceManagerService(
        ProductivityStorage storage,
        IThemeEngine? themeEngine = null,
        IShortcutExecutor? shortcutExecutor = null,
        IActivityManager? activityManager = null,
        IDesktopModeEngine? desktopModeEngine = null,
        IDiagnosticLogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(storage);
        _storage = storage;
        _themeEngine = themeEngine;
        _shortcutExecutor = shortcutExecutor;
        _activityManager = activityManager;
        _desktopModeEngine = desktopModeEngine;
        _logger = logger;
    }

    public IReadOnlyList<WorkspaceDefinition> Workspaces
    {
        get
        {
            lock (_sync)
            {
                return _workspaces.Select(CloneWorkspace).ToList();
            }
        }
    }

    public string? ActiveWorkspaceId { get; private set; }

    public event EventHandler? WorkspacesChanged;

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        await _mutationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var loaded = await _storage.LoadWorkspacesAsync(cancellationToken).ConfigureAwait(false);
            var normalized = loaded
                .Select(NormalizeWorkspace)
                .OrderByDescending(w => w.UpdatedUtc)
                .ToList();

            lock (_sync)
            {
                _workspaces = normalized;
            }

            _logger?.Info(nameof(WorkspaceManagerService), $"Loaded {normalized.Count} workspace definition(s).");
        }
        finally
        {
            _mutationGate.Release();
        }

        WorkspacesChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task SaveWorkspaceAsync(WorkspaceDefinition workspace, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(workspace);

        await _mutationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var saved = NormalizeWorkspace(CloneWorkspace(workspace));
            saved.UpdatedUtc = DateTimeOffset.UtcNow;

            List<WorkspaceDefinition> snapshotToPersist;
            lock (_sync)
            {
                var updated = _workspaces.ToList();
                var idx = updated.FindIndex(w => string.Equals(w.Id, saved.Id, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0)
                {
                    updated[idx] = saved;
                }
                else
                {
                    updated.Add(saved);
                }

                _workspaces = updated.OrderByDescending(w => w.UpdatedUtc).ToList();
                snapshotToPersist = _workspaces.Select(CloneWorkspace).ToList();
            }

            await _storage.SaveWorkspacesAsync(snapshotToPersist, cancellationToken).ConfigureAwait(false);
            _logger?.Info(nameof(WorkspaceManagerService), $"Saved workspace '{saved.Name}' ({saved.Id}).");
        }
        finally
        {
            _mutationGate.Release();
        }

        WorkspacesChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task<bool> DeleteWorkspaceAsync(string workspaceId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(workspaceId))
        {
            return false;
        }

        var removed = false;
        await _mutationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            List<WorkspaceDefinition>? snapshotToPersist = null;
            lock (_sync)
            {
                var updated = _workspaces
                    .Where(w => !string.Equals(w.Id, workspaceId.Trim(), StringComparison.OrdinalIgnoreCase))
                    .ToList();
                removed = updated.Count < _workspaces.Count;
                if (removed)
                {
                    _workspaces = updated;
                    snapshotToPersist = _workspaces.Select(CloneWorkspace).ToList();
                    if (string.Equals(ActiveWorkspaceId, workspaceId.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        ActiveWorkspaceId = null;
                    }
                }
            }

            if (snapshotToPersist is not null)
            {
                await _storage.SaveWorkspacesAsync(snapshotToPersist, cancellationToken).ConfigureAwait(false);
                _logger?.Info(nameof(WorkspaceManagerService), $"Deleted workspace '{workspaceId}'.");
            }
        }
        finally
        {
            _mutationGate.Release();
        }

        if (removed)
        {
            WorkspacesChanged?.Invoke(this, EventArgs.Empty);
        }

        return removed;
    }

    public async Task<(bool Success, string Summary)> ActivateWorkspaceAsync(string workspaceId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(workspaceId))
        {
            return (false, "Workspace ID cannot be empty.");
        }

        WorkspaceDefinition? target;
        lock (_sync)
        {
            target = _workspaces
                .FirstOrDefault(w => string.Equals(w.Id, workspaceId.Trim(), StringComparison.OrdinalIgnoreCase));
            target = target is null ? null : CloneWorkspace(target);
        }

        if (target is null)
        {
            return (false, $"Workspace '{workspaceId}' was not found.");
        }

        var notes = new List<string>();

        if (_themeEngine is not null && !string.IsNullOrWhiteSpace(target.ThemeId))
        {
            try
            {
                await _themeEngine.SetActiveThemeAsync(target.ThemeId, cancellationToken).ConfigureAwait(false);
                notes.Add($"theme '{target.ThemeId}'");
            }
            catch (Exception ex) when (ex is KeyNotFoundException or InvalidOperationException)
            {
                _logger?.Warning(nameof(WorkspaceManagerService), $"Theme '{target.ThemeId}' skipped during workspace activation: {ex.Message}");
                notes.Add($"theme '{target.ThemeId}' skipped ({ex.Message})");
            }
        }

        if (_desktopModeEngine is not null && !string.IsNullOrWhiteSpace(target.DesktopModeId))
        {
            var (modeOk, modeMsg) = await _desktopModeEngine.ActivateModeAsync(target.DesktopModeId, cancellationToken).ConfigureAwait(false);
            notes.Add(modeOk ? $"mode '{target.DesktopModeId}'" : $"mode skipped ({modeMsg})");
        }

        var targetsToLaunch = target.LaunchTargets
            .Concat(target.FolderPaths)
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (targetsToLaunch.Count > 0)
        {
            if (_shortcutExecutor is null)
            {
                notes.Add($"{targetsToLaunch.Count} launch target(s) skipped (headless)");
            }
            else
            {
                var launched = 0;
                var failed = 0;
                foreach (var item in targetsToLaunch)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var (ok, _) = _shortcutExecutor.ExecuteTarget(item);
                    if (ok) launched++;
                    else failed++;
                }

                notes.Add(failed > 0
                    ? $"{launched} launched, {failed} skipped"
                    : $"{launched} target(s) launched");
            }
        }

        ActiveWorkspaceId = target.Id;

        var summary = notes.Count > 0
            ? $"Activated '{target.Name}' ({string.Join(", ", notes)})."
            : $"Activated workspace '{target.Name}'.";

        _activityManager?.PublishOrUpdate(new IslandActivity
        {
            Id = $"workspace-{target.Id}",
            GroupKey = "workspace",
            SourceApp = "Workspaces",
            SourceModule = IslandModuleId.FocusMode,
            Kind = ActivityKind.Focus,
            Priority = ActivityPriority.High,
            Title = $"Workspace: {target.Name}",
            Subtitle = summary,
            IconGlyph = "\uE7F4",
            IsTransient = true
        });

        _logger?.Info(nameof(WorkspaceManagerService), summary);
        return (true, summary);
    }

    private static WorkspaceDefinition NormalizeWorkspace(WorkspaceDefinition ws)
    {
        if (string.IsNullOrWhiteSpace(ws.Id))
        {
            ws.Id = Guid.NewGuid().ToString("N")[..10];
        }

        ws.Name = string.IsNullOrWhiteSpace(ws.Name) ? "Workspace" : ws.Name.Trim();
        ws.Description = ws.Description?.Trim() ?? string.Empty;
        ws.ThemeId = string.IsNullOrWhiteSpace(ws.ThemeId) ? "obsidian-linear" : ws.ThemeId.Trim();
        ws.DesktopModeId = string.IsNullOrWhiteSpace(ws.DesktopModeId) ? null : ws.DesktopModeId.Trim();
        ws.LaunchTargets = CleanStringList(ws.LaunchTargets);
        ws.FolderPaths = CleanStringList(ws.FolderPaths);
        ws.ActiveWidgetIds = CleanStringList(ws.ActiveWidgetIds);
        return ws;
    }

    private static List<string> CleanStringList(IEnumerable<string>? items) =>
        (items ?? [])
            .Select(s => s?.Trim())
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static WorkspaceDefinition CloneWorkspace(WorkspaceDefinition source) => new()
    {
        Id = source.Id,
        Name = source.Name,
        Description = source.Description,
        ThemeId = source.ThemeId,
        DesktopModeId = source.DesktopModeId,
        LaunchTargets = source.LaunchTargets.ToList(),
        FolderPaths = source.FolderPaths.ToList(),
        ActiveWidgetIds = source.ActiveWidgetIds.ToList(),
        UpdatedUtc = source.UpdatedUtc
    };
}
