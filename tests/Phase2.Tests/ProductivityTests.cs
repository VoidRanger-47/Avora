using WinPersonalization.Activity;
using WinPersonalization.Core;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;
using WinPersonalization.Engine;
using WinPersonalization.Productivity;
using WinPersonalization.Storage.Configuration;
using WinPersonalization.Storage.Logging;
using WinPersonalization.Storage.Sqlite;
using Xunit;

namespace Phase2.Tests;

public sealed class ProductivityTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _productivityDir;
    private readonly FileDiagnosticLogger _logger;
    private readonly ProductivityStorage _storage;

    public ProductivityTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"wp-phase2-{Guid.NewGuid():N}");
        _productivityDir = Path.Combine(_tempDir, "productivity");
        Directory.CreateDirectory(_tempDir);
        _logger = new FileDiagnosticLogger(Path.Combine(_tempDir, "logs"));
        _storage = new ProductivityStorage(_productivityDir, _logger);
    }

    [Fact]
    public void ProductivityStorage_DefaultDirectoryTargetsWinPersonalizationPlaceholderProductivity()
    {
        var defaultPath = ProductivityStorage.GetDefaultDataDirectory();
        var expectedSuffix = Path.Combine(AppMetadata.LocalDataFolderName, "productivity");
        Assert.EndsWith(expectedSuffix, defaultPath, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ProductivityStorage_PersistsJsonAndRecoversFromBackup()
    {
        var notes = new List<QuickNoteItem>
        {
            new() { Id = "n1", Title = "First", Content = "Version 1" }
        };
        await _storage.SaveNotesAsync(notes);

        // Save a second revision so .bak holds Version 1 and primary holds Version 2.
        notes[0].Content = "Version 2";
        await _storage.SaveNotesAsync(notes);

        Assert.True(File.Exists(_storage.NotesFilePath));
        Assert.True(File.Exists(_storage.NotesFilePath + ".bak"));

        // Corrupt primary JSON file.
        await File.WriteAllTextAsync(_storage.NotesFilePath, "{corrupt json!!");

        var recovered = await _storage.LoadNotesAsync();
        Assert.Single(recovered);
        Assert.Equal("Version 1", recovered[0].Content);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            _storage.SaveJsonAsync("../escape.json", new { ok = true }));
    }

    [Fact]
    public async Task QuickNotesService_SupportsCreatePinSearchDeleteAndReload()
    {
        var service = new QuickNotesService(_storage, _logger);
        var eventCount = 0;
        service.NotesChanged += (_, _) => eventCount++;

        var noteA = await service.SaveNoteAsync(new QuickNoteItem
        {
            Title = "Sprint Goals",
            Content = "Finish Phase 2 productivity engine",
            Category = "Work",
            IsPinned = false
        });

        await Task.Delay(15);

        var noteB = await service.SaveNoteAsync(new QuickNoteItem
        {
            Title = "Grocery List",
            Content = "Coffee beans and oat milk",
            Category = "Personal",
            IsPinned = true
        });

        // Empty title derives from content
        var noteC = await service.SaveNoteAsync(new QuickNoteItem
        {
            Title = "   ",
            Content = "Derived line title\nMore details here",
            Category = "Code"
        });

        Assert.Equal("Derived line title", noteC.Title);
        Assert.Equal(3, service.Notes.Count);
        // Pinned note comes first
        Assert.Equal(noteB.Id, service.Notes[0].Id);
        Assert.True(eventCount >= 3);

        // Search across title, content, and category
        var sprintMatches = service.Search("productivity engine");
        Assert.Single(sprintMatches);
        Assert.Equal(noteA.Id, sprintMatches[0].Id);

        var codeMatches = service.Search("Code");
        Assert.Single(codeMatches);
        Assert.Equal(noteC.Id, codeMatches[0].Id);

        // Reload in a fresh service instance to verify JSON persistence
        var reloaded = new QuickNotesService(_storage, _logger);
        await reloaded.LoadAsync();
        Assert.Equal(3, reloaded.Notes.Count);
        Assert.Equal(noteB.Id, reloaded.Notes[0].Id);

        // Delete
        Assert.True(await reloaded.DeleteNoteAsync(noteA.Id));
        Assert.False(await reloaded.DeleteNoteAsync("does-not-exist"));
        Assert.Equal(2, reloaded.Notes.Count);
    }

    [Fact]
    public async Task AppDockService_PersistsConfigurationClampsBoundsAndManagesPinnedApps()
    {
        var dock = new AppDockService(_storage, _logger);
        var changedCount = 0;
        dock.ConfigChanged += (_, _) => changedCount++;

        await dock.LoadAsync();
        Assert.False(dock.Config.IsEnabled);
        Assert.Equal(IslandAnchorPosition.BottomCenter, dock.Config.Position);

        await dock.UpdateConfigAsync(c =>
        {
            c.IsEnabled = true;
            c.Position = IslandAnchorPosition.TopRight;
            c.IconSize = 120; // should clamp to 64
            c.Opacity = 0.05; // should clamp to 0.35
            c.ShowRunningIndicators = false;
        });

        Assert.True(dock.Config.IsEnabled);
        Assert.Equal(IslandAnchorPosition.TopRight, dock.Config.Position);
        Assert.Equal(64, dock.Config.IconSize);
        Assert.Equal(0.35, dock.Config.Opacity);
        Assert.False(dock.Config.ShowRunningIndicators);

        await dock.AddPinnedAppAsync(new PinnedDockApp
        {
            Id = "app-wt",
            Label = "Terminal",
            Target = "wt.exe",
            IconGlyph = "\uE756"
        });
        await dock.AddPinnedAppAsync(new PinnedDockApp
        {
            Id = "app-note",
            Label = "Notepad",
            Target = "notepad.exe",
            IconGlyph = "\uE70F"
        });

        Assert.Equal(2, dock.Config.PinnedApps.Count);
        Assert.Equal(2, dock.Config.PinnedApps.Count(a => !string.IsNullOrWhiteSpace(a.Id)));

        var reloaded = new AppDockService(_storage, _logger);
        await reloaded.LoadAsync();
        Assert.True(reloaded.Config.IsEnabled);
        Assert.Equal(IslandAnchorPosition.TopRight, reloaded.Config.Position);
        Assert.Equal(2, reloaded.Config.PinnedApps.Count);
        Assert.Equal("Terminal", reloaded.Config.PinnedApps[0].Label);

        Assert.True(await reloaded.RemovePinnedAppAsync("app-wt"));
        Assert.False(await reloaded.RemovePinnedAppAsync("missing"));
        Assert.Single(reloaded.Config.PinnedApps);
        Assert.True(changedCount >= 3);
    }

    [Fact]
    public async Task WorkspaceManagerService_SavesActivatesThemeTargetsAndDeletesWorkspaces()
    {
        var (themeEngine, activityEngine) = await CreateThemeAndActivityEnginesAsync();
        using var _ = activityEngine;
        var executor = new FakeShortcutExecutor();

        var manager = new WorkspaceManagerService(_storage, themeEngine, executor, activityEngine, logger: _logger);
        var workspace = new WorkspaceDefinition
        {
            Id = "ws-dev",
            Name = "Deep Focus Dev",
            Description = "Light editorial theme + terminal + docs",
            ThemeId = "daylight-paper",
            LaunchTargets = ["wt.exe", "notepad.exe", "wt.exe"],
            FolderPaths = [_tempDir]
        };

        await manager.SaveWorkspaceAsync(workspace);
        Assert.Single(manager.Workspaces);
        // Deduplicated targets
        Assert.Equal(2, manager.Workspaces[0].LaunchTargets.Count);

        var (ok, summary) = await manager.ActivateWorkspaceAsync("ws-dev");
        Assert.True(ok);
        Assert.Contains("Deep Focus Dev", summary);
        Assert.Equal("daylight-paper", themeEngine.ActiveTheme.Id);
        Assert.Equal("ws-dev", manager.ActiveWorkspaceId);
        Assert.Equal(["wt.exe", "notepad.exe", _tempDir], executor.ExecutedTargets);
        Assert.Contains(activityEngine.ActiveActivities, a => a.SourceApp == "Workspaces");

        var (missingOk, _) = await manager.ActivateWorkspaceAsync("non-existent");
        Assert.False(missingOk);

        // Reload and delete
        var reloaded = new WorkspaceManagerService(_storage, themeEngine, executor, activityEngine, logger: _logger);
        await reloaded.LoadAsync();
        Assert.Single(reloaded.Workspaces);
        Assert.True(await reloaded.DeleteWorkspaceAsync("ws-dev"));
        Assert.Empty(reloaded.Workspaces);
    }

    [Fact]
    public async Task CommandPaletteService_SearchesAllSourcesTracksRecentQueriesAndExecutesCommands()
    {
        var (themeEngine, activityEngine) = await CreateThemeAndActivityEnginesAsync();
        using var _ = activityEngine;
        var executor = new FakeShortcutExecutor();
        var clipboard = new FakeClipboardMonitor();
        clipboard.RecordTextSnippet("dotnet test tests/Phase2.Tests/Phase2.Tests.csproj");

        var notes = new QuickNotesService(_storage, _logger);
        var savedNote = await notes.SaveNoteAsync(new QuickNoteItem
        {
            Title = "Architecture Checklist",
            Content = "Verify Phase 2 services",
            Category = "Design"
        });

        var dock = new AppDockService(_storage, _logger);
        await dock.AddPinnedAppAsync(new PinnedDockApp
        {
            Id = "custom-paint",
            Label = "Studio Paint",
            Target = "mspaint.exe"
        });

        var workspaces = new WorkspaceManagerService(_storage, themeEngine, executor, activityEngine, logger: _logger);
        await workspaces.SaveWorkspaceAsync(new WorkspaceDefinition
        {
            Id = "ws-focus",
            Name = "Morning Review",
            ThemeId = "daylight-paper",
            LaunchTargets = ["calc.exe"]
        });

        activityEngine.PublishOrUpdate(new IslandActivity
        {
            Id = "build-42",
            SourceApp = "MSBuild",
            Kind = ActivityKind.Build,
            Title = "Compiling Phase 2 Solution",
            Subtitle = "0 errors"
        });

        string? copiedBack = null;
        string? navigatedTo = null;
        var palette = new CommandPaletteService(
            themeEngine: themeEngine,
            activityManager: activityEngine,
            clipboardMonitor: clipboard,
            quickNotes: notes,
            workspaceManager: workspaces,
            appDock: dock,
            shortcutExecutor: executor,
            logger: _logger,
            navigateAction: tag => { navigatedTo = tag; return true; },
            copyTextToClipboardAction: txt => copiedBack = txt);

        await palette.RefreshAsync();

        // 1. Search Apps
        var notepadMatches = palette.Search("notepad");
        Assert.Contains(notepadMatches, e => e.Category == CommandItemCategory.Application && e.ExecutionTarget == "notepad.exe");

        // 2. Search Themes & Execute Theme
        var themeMatches = palette.Search("Daylight");
        var daylightEntry = Assert.Single(themeMatches, e => e.Category == CommandItemCategory.Theme && e.ExecutionTarget == "daylight-paper");
        var (themeOk, _) = await palette.ExecuteCommandAsync(daylightEntry);
        Assert.True(themeOk);
        Assert.Equal("daylight-paper", themeEngine.ActiveTheme.Id);

        // 3. Search Clipboard & Execute
        var clipMatches = palette.Search("Phase2.Tests.csproj");
        var clipEntry = Assert.Single(clipMatches, e => e.Category == CommandItemCategory.Clipboard);
        var (clipOk, _) = await palette.ExecuteCommandAsync(clipEntry);
        Assert.True(clipOk);
        Assert.Equal("dotnet test tests/Phase2.Tests/Phase2.Tests.csproj", copiedBack);

        // 4. Search Quick Notes & Execute
        QuickNoteItem? activatedNote = null;
        palette.NoteActivated += (_, n) => activatedNote = n;
        var noteMatches = palette.Search("Architecture Checklist");
        var noteEntry = Assert.Single(noteMatches, e => e.Category == CommandItemCategory.Note);
        var (noteOk, _) = await palette.ExecuteCommandAsync(noteEntry);
        Assert.True(noteOk);
        Assert.NotNull(activatedNote);
        Assert.Equal(savedNote.Id, activatedNote!.Id);

        // 5. Search Activities & Execute
        IslandActivity? activatedActivity = null;
        palette.ActivityActivated += (_, a) => activatedActivity = a;
        var actMatches = palette.Search("Compiling Phase 2");
        var actEntry = Assert.Single(actMatches, e => e.Category == CommandItemCategory.Activity);
        var (actOk, _) = await palette.ExecuteCommandAsync(actEntry);
        Assert.True(actOk);
        Assert.Equal("build-42", activatedActivity?.Id);
        Assert.Equal("ActivityHub", navigatedTo);

        // 6. Execute Application command
        var appEntry = notepadMatches.First(e => e.ExecutionTarget == "notepad.exe");
        var (appOk, _) = await palette.ExecuteCommandAsync(appEntry);
        Assert.True(appOk);
        Assert.Contains("notepad.exe", executor.ExecutedTargets);

        // 7. Execute Workspace command
        var wsMatches = palette.Search("Morning Review");
        var wsEntry = Assert.Single(wsMatches, e => e.Category == CommandItemCategory.DesktopMode);
        var (wsOk, _) = await palette.ExecuteCommandAsync(wsEntry);
        Assert.True(wsOk);
        Assert.Contains("calc.exe", executor.ExecutedTargets);

        // 8. Execute Action commands
        var focusEntry = palette.Search("Toggle Focus Mode").First(e => e.ExecutionTarget == "action:toggle-focus");
        Assert.False(activityEngine.IsFocusModeActive);
        Assert.True((await palette.ExecuteCommandAsync(focusEntry)).Success);
        Assert.True(activityEngine.IsFocusModeActive);

        var snipEntry = palette.Search("Screenshot Snip").First(e => e.ExecutionTarget == "action:screenshot");
        Assert.True((await palette.ExecuteCommandAsync(snipEntry)).Success);
        Assert.True(executor.ScreenshotTriggered);

        // 9. Verify RecentQueries tracking (most recent first, unique)
        Assert.Equal("Screenshot Snip", palette.RecentQueries[0]);
        Assert.Contains("notepad", palette.RecentQueries);
    }

    private async Task<(ThemeEngineService ThemeEngine, UniversalActivityEngine ActivityEngine)> CreateThemeAndActivityEnginesAsync()
    {
        var dbInit = new SqliteDatabaseInitializer(Path.Combine(_tempDir, $"p2-{Guid.NewGuid():N}.db"), _logger);
        var themeStorage = new SqliteThemeStorage(dbInit, _logger);
        var settingsStore = new JsonSettingsStore(_tempDir, _logger);
        var themeEngine = new ThemeEngineService(themeStorage, settingsStore, _logger);
        await themeEngine.InitializeAsync();

        var activityStorage = new SqliteActivityAndAutomationStorage(dbInit, _logger);
        var activityEngine = new UniversalActivityEngine(_logger, activityStorage);
        return (themeEngine, activityEngine);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }

    private sealed class FakeShortcutExecutor : IShortcutExecutor
    {
        public List<string> ExecutedTargets { get; } = [];
        public bool ScreenshotTriggered { get; private set; }

        public bool TriggerScreenshotOverlay()
        {
            ScreenshotTriggered = true;
            return true;
        }

        public (bool Success, string Message) ExecuteTarget(string target, string? arguments = null)
        {
            ExecutedTargets.Add(target);
            return (true, $"Executed {target}");
        }
    }

    private sealed class FakeClipboardMonitor : IClipboardMonitorService
    {
        private readonly List<ClipboardHistoryEntry> _entries = [];

        public bool IsPaused { get; set; }
        public IReadOnlyList<ClipboardHistoryEntry> History => _entries.ToList();
        public event EventHandler? HistoryChanged;

        public void Start() { }

        public void RecordTextSnippet(string text)
        {
            _entries.RemoveAll(e => e.FullText == text);
            _entries.Insert(0, new ClipboardHistoryEntry(Guid.NewGuid().ToString("N")[..8], text, text, DateTimeOffset.UtcNow));
            HistoryChanged?.Invoke(this, EventArgs.Empty);
        }

        public void ClearHistory()
        {
            _entries.Clear();
            HistoryChanged?.Invoke(this, EventArgs.Empty);
        }

        public void Dispose() { }
    }
}
