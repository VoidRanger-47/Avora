using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Productivity;

public sealed class CommandPaletteService : ICommandPaletteService
{
    private const int MaxRecentQueries = 12;

    private static readonly IReadOnlyList<CommandPaletteEntry> BuiltInCommands =
    [
        new("app:notepad", "Notepad", "Windows App • notepad.exe", CommandItemCategory.Application, "\uE70F", "notepad.exe"),
        new("app:calc", "Calculator", "Windows App • calc.exe", CommandItemCategory.Application, "\uE8EF", "calc.exe"),
        new("app:terminal", "Windows Terminal", "Windows App • wt.exe", CommandItemCategory.Application, "\uE756", "wt.exe"),
        new("app:explorer", "File Explorer", "Windows App • explorer.exe", CommandItemCategory.Application, "\uE8B7", "explorer.exe"),
        new("app:paint", "Paint", "Windows App • mspaint.exe", CommandItemCategory.Application, "\uE790", "mspaint.exe"),

        new("sys:personalization", "Windows Personalization Settings", "System Settings • ms-settings:personalization", CommandItemCategory.SystemSetting, "\uE771", "ms-settings:personalization"),
        new("sys:display", "Windows Display Settings", "System Settings • ms-settings:display", CommandItemCategory.SystemSetting, "\uE7F4", "ms-settings:display"),
        new("sys:sound", "Windows Sound Settings", "System Settings • ms-settings:sound", CommandItemCategory.SystemSetting, "\uE767", "ms-settings:sound"),
        new("sys:bluetooth", "Windows Bluetooth & Devices", "System Settings • ms-settings:bluetooth", CommandItemCategory.SystemSetting, "\uE702", "ms-settings:bluetooth"),

        new("action:toggle-focus", "Toggle Focus Mode", "Studio Action • Suppress ambient activities", CommandItemCategory.Action, "\uE708", "action:toggle-focus"),
        new("action:screenshot", "Screenshot Snip", "Studio Action • Open Windows screen capture", CommandItemCategory.Action, "\uE722", "action:screenshot"),
        new("action:clear-clipboard", "Clear Clipboard History", "Studio Action • Clear in-memory snippets", CommandItemCategory.Action, "\uE74D", "action:clear-clipboard"),

        new("nav:Home", "Go to Home", "Navigation • Studio Overview", CommandItemCategory.Action, "\uE80F", "nav:Home"),
        new("nav:DynamicIsland", "Go to Dynamic Island Studio", "Navigation • Configure floating pill", CommandItemCategory.Action, "\uE9D9", "nav:DynamicIsland"),
        new("nav:ActivityHub", "Go to Activity Hub", "Navigation • Live activity stream & history", CommandItemCategory.Action, "\uEA8F", "nav:ActivityHub"),
        new("nav:ThemeStudio", "Go to Theme Studio", "Navigation • Edit colors & surfaces", CommandItemCategory.Action, "\uE70F", "nav:ThemeStudio"),
        new("nav:MyThemes", "Go to My Themes", "Navigation • Browse stored themes", CommandItemCategory.Action, "\uE790", "nav:MyThemes"),
        new("nav:Automation", "Go to Automation", "Navigation • Manage desktop rules", CommandItemCategory.Action, "\uE945", "nav:Automation"),
        new("nav:Settings", "Go to Settings", "Navigation • Application preferences", CommandItemCategory.Action, "\uE713", "nav:Settings")
    ];

    private readonly IThemeEngine? _themeEngine;
    private readonly IActivityManager? _activityManager;
    private readonly IClipboardMonitorService? _clipboardMonitor;
    private readonly IQuickNotesService? _quickNotes;
    private readonly IWorkspaceManager? _workspaceManager;
    private readonly IAppDockService? _appDock;
    private readonly IShortcutExecutor? _shortcutExecutor;
    private readonly IDynamicIslandPresetStorage? _presetStorage;
    private readonly IDiagnosticLogger? _logger;
    private readonly Func<string, bool>? _navigateAction;
    private readonly Action<string>? _copyTextToClipboardAction;

    private readonly object _sync = new();
    private readonly List<string> _recentQueries = [];
    private IReadOnlyList<ThemeManifest>? _cachedThemes;
    private IReadOnlyList<CustomShortcutItem>? _cachedShortcuts;

    public CommandPaletteService(
        IThemeEngine? themeEngine = null,
        IActivityManager? activityManager = null,
        IClipboardMonitorService? clipboardMonitor = null,
        IQuickNotesService? quickNotes = null,
        IWorkspaceManager? workspaceManager = null,
        IAppDockService? appDock = null,
        IShortcutExecutor? shortcutExecutor = null,
        IDynamicIslandPresetStorage? presetStorage = null,
        IDiagnosticLogger? logger = null,
        Func<string, bool>? navigateAction = null,
        Action<string>? copyTextToClipboardAction = null)
    {
        _themeEngine = themeEngine;
        _activityManager = activityManager;
        _clipboardMonitor = clipboardMonitor;
        _quickNotes = quickNotes;
        _workspaceManager = workspaceManager;
        _appDock = appDock;
        _shortcutExecutor = shortcutExecutor;
        _presetStorage = presetStorage;
        _logger = logger;
        _navigateAction = navigateAction;
        _copyTextToClipboardAction = copyTextToClipboardAction;

        if (_themeEngine is not null)
        {
            _themeEngine.ActiveThemeChanged += (_, _) => _cachedThemes = null;
        }
    }

    public IReadOnlyList<string> RecentQueries
    {
        get
        {
            lock (_sync)
            {
                return _recentQueries.ToList();
            }
        }
    }

    public event EventHandler<QuickNoteItem>? NoteActivated;
    public event EventHandler<IslandActivity>? ActivityActivated;

    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        if (_themeEngine is not null)
        {
            try
            {
                _cachedThemes = await _themeEngine.GetAllThemesAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger?.Warning(nameof(CommandPaletteService), $"Failed refreshing themes index: {ex.Message}");
            }
        }

        if (_presetStorage is not null)
        {
            try
            {
                _cachedShortcuts = await _presetStorage.GetCustomShortcutsAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger?.Warning(nameof(CommandPaletteService), $"Failed refreshing shortcuts index: {ex.Message}");
            }
        }
    }

    public IReadOnlyList<CommandPaletteEntry> Search(string query, int limit = 25)
    {
        var effectiveLimit = Math.Clamp(limit, 1, 100);
        var trimmedQuery = query?.Trim() ?? string.Empty;

        if (!string.IsNullOrWhiteSpace(trimmedQuery))
        {
            RecordRecentQuery(trimmedQuery);
        }

        var catalog = BuildCatalogEntries();

        if (string.IsNullOrWhiteSpace(trimmedQuery))
        {
            return catalog
                .OrderBy(GetDefaultCategoryPriority)
                .ThenBy(e => e.Title, StringComparer.OrdinalIgnoreCase)
                .Take(effectiveLimit)
                .ToList();
        }

        var tokens = trimmedQuery.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return catalog
            .Select(entry => (Entry: entry, Score: ScoreEntry(entry, trimmedQuery, tokens)))
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .ThenBy(x => GetDefaultCategoryPriority(x.Entry))
            .ThenBy(x => x.Entry.Title, StringComparer.OrdinalIgnoreCase)
            .Take(effectiveLimit)
            .Select(x => x.Entry)
            .ToList();
    }

    public async Task<(bool Success, string Message)> ExecuteCommandAsync(CommandPaletteEntry entry, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);

        try
        {
            switch (entry.Category)
            {
                case CommandItemCategory.Theme:
                {
                    if (_themeEngine is null)
                    {
                        return (false, "Theme engine is unavailable.");
                    }

                    var themeId = entry.ExecutionTarget ?? entry.Id.Replace("theme:", string.Empty, StringComparison.OrdinalIgnoreCase);
                    await _themeEngine.SetActiveThemeAsync(themeId, cancellationToken).ConfigureAwait(false);
                    return (true, $"Applied theme '{entry.Title}'.");
                }

                case CommandItemCategory.DesktopMode:
                {
                    if (_workspaceManager is null)
                    {
                        return (false, "Workspace manager is unavailable.");
                    }

                    var wsId = entry.ExecutionTarget ?? entry.Id.Replace("workspace:", string.Empty, StringComparison.OrdinalIgnoreCase);
                    return await _workspaceManager.ActivateWorkspaceAsync(wsId, cancellationToken).ConfigureAwait(false);
                }

                case CommandItemCategory.Application:
                case CommandItemCategory.SystemSetting:
                case CommandItemCategory.FileOrFolder:
                {
                    if (_shortcutExecutor is null)
                    {
                        return (false, "Shortcut executor is unavailable in headless mode.");
                    }

                    if (string.IsNullOrWhiteSpace(entry.ExecutionTarget))
                    {
                        return (false, $"Command '{entry.Title}' has no execution target.");
                    }

                    return _shortcutExecutor.ExecuteTarget(entry.ExecutionTarget);
                }

                case CommandItemCategory.Clipboard:
                {
                    var text = entry.ExecutionTarget ?? entry.Title;
                    _copyTextToClipboardAction?.Invoke(text);
                    _clipboardMonitor?.RecordTextSnippet(text);
                    return (true, $"Restored clipboard snippet '{Truncate(text, 40)}'.");
                }

                case CommandItemCategory.Note:
                {
                    var noteId = entry.ExecutionTarget ?? entry.Id.Replace("note:", string.Empty, StringComparison.OrdinalIgnoreCase);
                    var note = _quickNotes?.Notes.FirstOrDefault(n => string.Equals(n.Id, noteId, StringComparison.OrdinalIgnoreCase));
                    if (note is null)
                    {
                        return (false, $"Quick note '{entry.Title}' was not found.");
                    }

                    NoteActivated?.Invoke(this, note);
                    return (true, $"Opened note '{note.Title}'.");
                }

                case CommandItemCategory.Activity:
                {
                    var actId = entry.ExecutionTarget ?? entry.Id.Replace("act:", string.Empty, StringComparison.OrdinalIgnoreCase);
                    var act = _activityManager?.ActiveActivities.FirstOrDefault(a => string.Equals(a.Id, actId, StringComparison.OrdinalIgnoreCase));
                    if (act is null)
                    {
                        return (false, $"Activity '{entry.Title}' is no longer active.");
                    }

                    ActivityActivated?.Invoke(this, act);
                    _navigateAction?.Invoke("ActivityHub");
                    return (true, $"Focused activity '{act.Title}'.");
                }

                case CommandItemCategory.Action:
                    return ExecuteActionCommand(entry);

                default:
                    return (false, $"Unsupported command category: {entry.Category}");
            }
        }
        catch (Exception ex)
        {
            _logger?.Warning(nameof(CommandPaletteService), $"Command '{entry.Title}' execution failed: {ex.Message}");
            return (false, ex.Message);
        }
    }

    private (bool Success, string Message) ExecuteActionCommand(CommandPaletteEntry entry)
    {
        var target = entry.ExecutionTarget ?? entry.Id;

        if (string.Equals(target, "action:toggle-focus", StringComparison.OrdinalIgnoreCase))
        {
            if (_activityManager is null)
            {
                return (false, "Activity engine is unavailable.");
            }

            var next = !_activityManager.IsFocusModeActive;
            _activityManager.SetFocusMode(next);
            return (true, $"Focus Mode {(next ? "enabled" : "disabled")}.");
        }

        if (string.Equals(target, "action:screenshot", StringComparison.OrdinalIgnoreCase))
        {
            if (_shortcutExecutor is null)
            {
                return (false, "Shortcut executor is unavailable in headless mode.");
            }

            var ok = _shortcutExecutor.TriggerScreenshotOverlay();
            return ok ? (true, "Triggered Windows screenshot snip overlay.") : (false, "Screenshot overlay could not be launched.");
        }

        if (string.Equals(target, "action:clear-clipboard", StringComparison.OrdinalIgnoreCase))
        {
            if (_clipboardMonitor is null)
            {
                return (false, "Clipboard monitor is unavailable.");
            }

            _clipboardMonitor.ClearHistory();
            return (true, "Cleared clipboard history.");
        }

        if (target.StartsWith("nav:", StringComparison.OrdinalIgnoreCase))
        {
            var tag = target[4..];
            if (_navigateAction is null)
            {
                return (false, $"Navigation handler unavailable for '{tag}'.");
            }

            var ok = _navigateAction(tag);
            return ok ? (true, $"Navigated to {tag}.") : (false, $"Page '{tag}' not registered.");
        }

        return (false, $"Unknown action target '{target}'.");
    }

    private List<CommandPaletteEntry> BuildCatalogEntries()
    {
        var entries = new List<CommandPaletteEntry>(BuiltInCommands);

        if (_appDock is not null)
        {
            foreach (var app in _appDock.Config.PinnedApps)
            {
                if (!entries.Any(e => e.Category == CommandItemCategory.Application &&
                                      string.Equals(e.ExecutionTarget, app.Target, StringComparison.OrdinalIgnoreCase)))
                {
                    entries.Add(new CommandPaletteEntry(
                        $"dock:{app.Id}",
                        app.Label,
                        $"Pinned Dock App • {app.Target}",
                        CommandItemCategory.Application,
                        string.IsNullOrWhiteSpace(app.IconGlyph) ? "\uE737" : app.IconGlyph,
                        app.Target));
                }
            }
        }

        foreach (var shortcut in GetShortcutsSnapshot())
        {
            entries.Add(new CommandPaletteEntry(
                $"shortcut:{shortcut.Id}",
                shortcut.Label,
                $"Custom Shortcut • {shortcut.Target}",
                CommandItemCategory.Application,
                string.IsNullOrWhiteSpace(shortcut.IconGlyph) ? "\uE71B" : shortcut.IconGlyph,
                shortcut.Target));
        }

        foreach (var theme in GetThemesSnapshot())
        {
            var isCurrent = _themeEngine is not null &&
                            string.Equals(theme.Id, _themeEngine.ActiveTheme.Id, StringComparison.OrdinalIgnoreCase);
            entries.Add(new CommandPaletteEntry(
                $"theme:{theme.Id}",
                theme.Name,
                isCurrent ? $"Active Theme • {theme.Category}" : $"Theme • {theme.Category} • {theme.Description}",
                CommandItemCategory.Theme,
                "\uE790",
                theme.Id));
        }

        if (_workspaceManager is not null)
        {
            foreach (var ws in _workspaceManager.Workspaces)
            {
                entries.Add(new CommandPaletteEntry(
                    $"workspace:{ws.Id}",
                    $"Activate Workspace: {ws.Name}",
                    $"Workspace • Theme {ws.ThemeId} • {ws.LaunchTargets.Count} app(s)",
                    CommandItemCategory.DesktopMode,
                    "\uE7F4",
                    ws.Id));

                foreach (var folder in ws.FolderPaths)
                {
                    entries.Add(new CommandPaletteEntry(
                        $"folder:{ws.Id}:{folder}",
                        Path.GetFileName(folder.TrimEnd('\\', '/')) is { Length: > 0 } name ? name : folder,
                        $"Workspace Folder • {folder}",
                        CommandItemCategory.FileOrFolder,
                        "\uE8B7",
                        folder));
                }
            }
        }

        if (_quickNotes is not null)
        {
            foreach (var note in _quickNotes.Notes)
            {
                var snippet = string.IsNullOrWhiteSpace(note.Content)
                    ? "Empty note"
                    : Truncate(note.Content.Replace('\r', ' ').Replace('\n', ' '), 64);
                entries.Add(new CommandPaletteEntry(
                    $"note:{note.Id}",
                    note.Title,
                    $"Note ({note.Category}){(note.IsPinned ? " ★" : "")} • {snippet}",
                    CommandItemCategory.Note,
                    "\uE70B",
                    note.Id));
            }
        }

        if (_clipboardMonitor is not null)
        {
            foreach (var clip in _clipboardMonitor.History)
            {
                entries.Add(new CommandPaletteEntry(
                    $"clip:{clip.Id}",
                    clip.PreviewText,
                    $"Clipboard • {clip.CapturedAtUtc.LocalDateTime:HH:mm:ss}",
                    CommandItemCategory.Clipboard,
                    "\uE77F",
                    clip.FullText));
            }
        }

        if (_activityManager is not null)
        {
            foreach (var act in _activityManager.ActiveActivities)
            {
                entries.Add(new CommandPaletteEntry(
                    $"act:{act.Id}",
                    act.Title,
                    $"Activity ({act.Kind}) • {act.SourceApp} • {act.Subtitle}",
                    CommandItemCategory.Activity,
                    string.IsNullOrWhiteSpace(act.IconGlyph) ? "\uEA8F" : act.IconGlyph,
                    act.Id));
            }
        }

        return entries;
    }

    private IReadOnlyList<ThemeManifest> GetThemesSnapshot()
    {
        if (_themeEngine is null)
        {
            return [];
        }

        if (_cachedThemes is { Count: > 0 } cached)
        {
            return cached;
        }

        try
        {
            var fetched = Task.Run(async () => await _themeEngine.GetAllThemesAsync().ConfigureAwait(false))
                .GetAwaiter()
                .GetResult();
            _cachedThemes = fetched;
            return fetched;
        }
        catch
        {
            return [_themeEngine.ActiveTheme];
        }
    }

    private IReadOnlyList<CustomShortcutItem> GetShortcutsSnapshot()
    {
        if (_presetStorage is null)
        {
            return [];
        }

        if (_cachedShortcuts is { Count: > 0 } cached)
        {
            return cached;
        }

        try
        {
            var fetched = Task.Run(async () => await _presetStorage.GetCustomShortcutsAsync().ConfigureAwait(false))
                .GetAwaiter()
                .GetResult();
            _cachedShortcuts = fetched;
            return fetched;
        }
        catch
        {
            return [];
        }
    }

    private void RecordRecentQuery(string query)
    {
        lock (_sync)
        {
            _recentQueries.RemoveAll(q => string.Equals(q, query, StringComparison.OrdinalIgnoreCase));
            _recentQueries.Insert(0, query);
            if (_recentQueries.Count > MaxRecentQueries)
            {
                _recentQueries.RemoveRange(MaxRecentQueries, _recentQueries.Count - MaxRecentQueries);
            }
        }
    }

    private static int ScoreEntry(CommandPaletteEntry entry, string fullQuery, string[] tokens)
    {
        if (string.Equals(entry.Title, fullQuery, StringComparison.OrdinalIgnoreCase))
        {
            return 100;
        }

        if (entry.Title.StartsWith(fullQuery, StringComparison.OrdinalIgnoreCase))
        {
            return 85;
        }

        if (entry.Title.Contains(fullQuery, StringComparison.OrdinalIgnoreCase))
        {
            return 70;
        }

        var categoryName = entry.Category.ToString();
        if (entry.Subtitle.Contains(fullQuery, StringComparison.OrdinalIgnoreCase) ||
            (entry.ExecutionTarget?.Contains(fullQuery, StringComparison.OrdinalIgnoreCase) ?? false) ||
            categoryName.Contains(fullQuery, StringComparison.OrdinalIgnoreCase))
        {
            return 45;
        }

        if (tokens.Length > 1 && tokens.All(t =>
            entry.Title.Contains(t, StringComparison.OrdinalIgnoreCase) ||
            entry.Subtitle.Contains(t, StringComparison.OrdinalIgnoreCase) ||
            (entry.ExecutionTarget?.Contains(t, StringComparison.OrdinalIgnoreCase) ?? false) ||
            categoryName.Contains(t, StringComparison.OrdinalIgnoreCase)))
        {
            return 30;
        }

        return 0;
    }

    private static int GetDefaultCategoryPriority(CommandPaletteEntry entry) => entry.Category switch
    {
        CommandItemCategory.Application => 0,
        CommandItemCategory.Theme => 1,
        CommandItemCategory.DesktopMode => 2,
        CommandItemCategory.Note => 3,
        CommandItemCategory.Activity => 4,
        CommandItemCategory.Clipboard => 5,
        CommandItemCategory.Action => 6,
        CommandItemCategory.SystemSetting => 7,
        CommandItemCategory.FileOrFolder => 8,
        _ => 9
    };

    private static string Truncate(string text, int maxLen)
    {
        var singleLine = text.Trim().Replace('\r', ' ').Replace('\n', ' ');
        return singleLine.Length <= maxLen ? singleLine : singleLine[..(maxLen - 3)] + "...";
    }
}
