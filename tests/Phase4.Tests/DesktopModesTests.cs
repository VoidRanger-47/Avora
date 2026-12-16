using System.Text.Json;
using Microsoft.Data.Sqlite;
using WinPersonalization.Activity;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;
using WinPersonalization.Engine;
using WinPersonalization.Modes;
using WinPersonalization.Storage.Configuration;
using WinPersonalization.Storage.Logging;
using WinPersonalization.Storage.Sqlite;
using Xunit;

namespace Phase4.Tests;

public sealed class DesktopModesTests : IDisposable
{
    private readonly string _tempDir;
    private readonly FileDiagnosticLogger _logger;

    public DesktopModesTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"wp-phase4-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        _logger = new FileDiagnosticLogger(Path.Combine(_tempDir, "logs"));
    }

    [Fact]
    public async Task DesktopModeEngine_SeedsAllSevenBuiltInModesAndPersistsJson()
    {
        var engine = new DesktopModeEngine(_tempDir, logger: _logger);
        await engine.LoadAsync();

        var modes = engine.Modes;
        Assert.Equal(7, modes.Count);

        var expectedKinds = new[]
        {
            BuiltInDesktopModeKind.Productivity,
            BuiltInDesktopModeKind.Gaming,
            BuiltInDesktopModeKind.Developer,
            BuiltInDesktopModeKind.Minimal,
            BuiltInDesktopModeKind.Creative,
            BuiltInDesktopModeKind.Entertainment,
            BuiltInDesktopModeKind.Night
        };

        foreach (var kind in expectedKinds)
        {
            Assert.Contains(modes, m => m.Kind == kind && m.IsBuiltIn);
        }

        Assert.True(File.Exists(Path.Combine(_tempDir, "desktop-modes.json")));
    }

    [Fact]
    public async Task DesktopModeEngine_CustomModeCreateDuplicateDelete_PersistsAcrossReload()
    {
        var engine = new DesktopModeEngine(_tempDir, logger: _logger);
        await engine.LoadAsync();

        // Built-in modes cannot be deleted
        Assert.False(await engine.DeleteModeAsync("mode-gaming"));

        // Create custom mode
        var custom = new DesktopModeProfile
        {
            Id = "custom-research",
            Name = "Deep Research",
            Description = "Calm reading profile",
            Kind = BuiltInDesktopModeKind.Custom,
            ThemeId = "nordic-slate",
            IslandPresetId = "minimal-glass-capsule",
            EnableFocusSuppression = true,
            ReduceAnimations = true,
            EnableDock = false,
            AutoSwitchProcessTriggers = ["zotero.exe", "obsidian.exe"]
        };
        await engine.SaveModeAsync(custom);

        // Duplicate built-in mode
        var duplicated = await engine.DuplicateModeAsync("mode-developer", "Dev Custom Copy");
        Assert.NotNull(duplicated);
        Assert.False(duplicated.IsBuiltIn);
        Assert.Equal("Dev Custom Copy", duplicated.Name);
        Assert.Equal("nordic-slate", duplicated.ThemeId);

        // Reload in fresh engine instance
        var reloaded = new DesktopModeEngine(_tempDir, logger: _logger);
        await reloaded.LoadAsync();
        Assert.Equal(9, reloaded.Modes.Count);
        Assert.Contains(reloaded.Modes, m => m.Id == "custom-research" && m.AutoSwitchProcessTriggers.Contains("obsidian.exe"));
        Assert.Contains(reloaded.Modes, m => m.Id == duplicated.Id && m.Name == "Dev Custom Copy");

        // Delete custom mode
        Assert.True(await reloaded.DeleteModeAsync("custom-research"));
        Assert.DoesNotContain(reloaded.Modes, m => m.Id == "custom-research");

        // Confirm deletion persisted
        var afterDelete = new DesktopModeEngine(_tempDir, logger: _logger);
        await afterDelete.LoadAsync();
        Assert.Equal(8, afterDelete.Modes.Count);
        Assert.DoesNotContain(afterDelete.Modes, m => m.Id == "custom-research");
    }

    [Fact]
    public async Task DesktopModeEngine_ActivateMode_CoordinatesThemeIslandFocusAndSettings()
    {
        var dbInit = new SqliteDatabaseInitializer(Path.Combine(_tempDir, "modes.db"), _logger);
        var themeStorage = new SqliteThemeStorage(dbInit, _logger);
        var settingsStore = new JsonSettingsStore(_tempDir, _logger);
        var themeEngine = new ThemeEngineService(themeStorage, settingsStore, _logger);
        await themeEngine.InitializeAsync();

        var activityStorage = new SqliteActivityAndAutomationStorage(dbInit, _logger);
        using var activityEngine = new UniversalActivityEngine(_logger, activityStorage);

        var appliedIslandPresets = new List<string>();
        var postApplyModes = new List<string>();

        var engine = new DesktopModeEngine(
            _tempDir,
            themeEngine: themeEngine,
            activityManager: activityEngine,
            settingsStore: settingsStore,
            logger: _logger,
            applyIslandPresetCallback: (presetId, _) =>
            {
                appliedIslandPresets.Add(presetId);
                return Task.CompletedTask;
            },
            modePostApplyCallback: profile => postApplyModes.Add(profile.Id));

        await engine.LoadAsync();

        DesktopModeProfile? eventMode = null;
        engine.ActiveModeChanged += (_, m) => eventMode = m;

        // Activate Gaming mode
        var (ok, message) = await engine.ActivateModeAsync("mode-gaming");
        Assert.True(ok, message);
        Assert.NotNull(engine.ActiveMode);
        Assert.Equal("mode-gaming", engine.ActiveMode!.Id);
        Assert.Equal("mode-gaming", eventMode?.Id);
        Assert.Equal("obsidian-linear", themeEngine.ActiveTheme.Id);
        Assert.Single(appliedIslandPresets, "minimal-glass-capsule");
        Assert.True(activityEngine.IsFocusModeActive);
        Assert.Contains(activityEngine.ActiveActivities, a => a.Id == DesktopModeEngine.FocusActivityId);
        Assert.Contains("mode-gaming", postApplyModes);

        var settingsAfterGaming = await settingsStore.LoadAsync();
        Assert.True(settingsAfterGaming.Accessibility.ReduceMotion);
        Assert.Equal(AnimationQualityLevel.Reduced, settingsAfterGaming.Performance.AnimationQuality);

        // Activate Creative mode (focus OFF, studio-nocturne, reduce animations OFF)
        var (okCreative, _) = await engine.ActivateModeAsync("mode-creative");
        Assert.True(okCreative);
        Assert.Equal("studio-nocturne", themeEngine.ActiveTheme.Id);
        Assert.False(activityEngine.IsFocusModeActive);
        Assert.DoesNotContain(activityEngine.ActiveActivities, a => a.Id == DesktopModeEngine.FocusActivityId);

        var settingsAfterCreative = await settingsStore.LoadAsync();
        Assert.False(settingsAfterCreative.Accessibility.ReduceMotion);
        Assert.Equal(AnimationQualityLevel.Standard, settingsAfterCreative.Performance.AnimationQuality);

        // Active mode survives reload
        var freshEngine = new DesktopModeEngine(_tempDir, logger: _logger);
        await freshEngine.LoadAsync();
        Assert.Equal("mode-creative", freshEngine.ActiveMode?.Id);
    }

    [Fact]
    public async Task DesktopModeEngine_EvaluateAutomaticMode_MatchesProcessAndTimeTriggers()
    {
        var engine = new DesktopModeEngine(_tempDir, logger: _logger);
        await engine.LoadAsync();

        // Process triggers (with/without .exe, case-insensitive)
        var devMatch = engine.EvaluateAutomaticMode("Code.exe", new DateTimeOffset(2026, 12, 9, 14, 0, 0, TimeSpan.Zero));
        Assert.NotNull(devMatch);
        Assert.Equal(BuiltInDesktopModeKind.Developer, devMatch!.Kind);

        var gamingMatch = engine.EvaluateAutomaticMode("ELDENRING", new DateTimeOffset(2026, 12, 9, 14, 0, 0, TimeSpan.Zero));
        Assert.NotNull(gamingMatch);
        Assert.Equal(BuiltInDesktopModeKind.Gaming, gamingMatch!.Kind);

        // Daytime with unknown process -> no match (Night is 22:00)
        var daytimeNone = engine.EvaluateAutomaticMode("notepad.exe", new DateTimeOffset(2026, 12, 9, 14, 0, 0, TimeSpan.Zero));
        Assert.Null(daytimeNone);

        // Late evening -> Night mode triggers automatically
        var nightMatch = engine.EvaluateAutomaticMode(null, new DateTimeOffset(2026, 12, 9, 22, 30, 0, TimeSpan.Zero));
        Assert.NotNull(nightMatch);
        Assert.Equal(BuiltInDesktopModeKind.Night, nightMatch!.Kind);

        // Process trigger wins over time trigger even at night
        var devAtNight = engine.EvaluateAutomaticMode("devenv.exe", new DateTimeOffset(2026, 12, 9, 23, 0, 0, TimeSpan.Zero));
        Assert.NotNull(devAtNight);
        Assert.Equal(BuiltInDesktopModeKind.Developer, devAtNight!.Kind);

        // Custom scheduled mode takes effect during its window
        await engine.SaveModeAsync(new DesktopModeProfile
        {
            Id = "custom-afternoon",
            Name = "Afternoon Focus",
            ThemeId = "nordic-slate",
            ScheduledStartLocal = new TimeSpan(14, 0, 0)
        });

        var customScheduleMatch = engine.EvaluateAutomaticMode(null, new DateTimeOffset(2026, 12, 9, 14, 20, 0, TimeSpan.Zero));
        Assert.NotNull(customScheduleMatch);
        Assert.Equal("custom-afternoon", customScheduleMatch!.Id);
    }

    [Fact]
    public async Task WindowLayoutManager_SeedsPresetsAndSafelyRepositionsOnlyEligibleUserWindows()
    {
        var adapter = new FakeWindowPlatformAdapter(
            monitors:
            [
                new MonitorWorkArea(0, true, 0, 0, 1920, 1032),
                new MonitorWorkArea(1, false, 1920, 0, 1920, 1080)
            ],
            windows:
            [
                // Shell & invalid windows that MUST NEVER be touched
                new DesktopWindowInfo(new IntPtr(101), "explorer.exe", "Shell_TrayWnd", "Taskbar", 0, true, false, false, false, false, false, 1001),
                new DesktopWindowInfo(new IntPtr(102), "explorer.exe", "Progman", "Program Manager", 0, true, false, false, false, false, false, 1001),
                new DesktopWindowInfo(new IntPtr(103), "code.exe", "Chrome_WidgetWin_1", "Minimized VS Code", 0, true, true, false, false, false, false, 2001),
                new DesktopWindowInfo(new IntPtr(104), "wt.exe", "CASCADIA_HOSTING_WINDOW_CLASS", "Cloaked Terminal", 0, true, false, false, false, false, true, 2002),
                new DesktopWindowInfo(new IntPtr(105), "WinPersonalization.App.exe", "WinUIDesktopWin32WindowClass", "Dynamic Island", 0, true, false, false, true, false, false, 2003),
                // Eligible visible non-minimized user windows
                new DesktopWindowInfo(new IntPtr(201), "code.exe", "Chrome_WidgetWin_1", "os_uiux - Visual Studio Code", 0, true, false, true, false, false, false, 3001),
                new DesktopWindowInfo(new IntPtr(202), "wt.exe", "CASCADIA_HOSTING_WINDOW_CLASS", "PowerShell", 0, true, false, false, false, false, false, 3002),
                new DesktopWindowInfo(new IntPtr(203), "notepad.exe", "Notepad", "Notes.txt", 0, true, false, false, false, false, false, 3003)
            ]);

        var manager = new WindowLayoutManager(_tempDir, _logger, adapter);
        await manager.LoadAsync();

        Assert.Contains(manager.Presets, p => p.Name == "50/50 Split");
        Assert.Contains(manager.Presets, p => p.Name == "Focus Center + Side");
        Assert.Contains(manager.Presets, p => p.Name == "Dev IDE + Terminal");
        Assert.False(await manager.DeletePresetAsync("layout-split-50-50"));

        // Apply Dev IDE + Terminal preset
        var (movedCount, message) = await manager.ApplyLayoutAsync("layout-dev-ide-terminal");
        Assert.Equal(2, movedCount);
        Assert.Contains("repositioned 2", message, StringComparison.OrdinalIgnoreCase);

        // Verify shell & minimized windows were untouched
        Assert.DoesNotContain(adapter.Moves, m => m.Handle == new IntPtr(101));
        Assert.DoesNotContain(adapter.Moves, m => m.Handle == new IntPtr(102));
        Assert.DoesNotContain(adapter.Moves, m => m.Handle == new IntPtr(103));
        Assert.DoesNotContain(adapter.Moves, m => m.Handle == new IntPtr(104));
        Assert.DoesNotContain(adapter.Moves, m => m.Handle == new IntPtr(105));

        // Verify exact work-area pixel math (65% / 35% of 1920x1032)
        var codeMove = Assert.Single(adapter.Moves, m => m.Handle == new IntPtr(201));
        Assert.Equal((0, 0, 1248, 1032), (codeMove.X, codeMove.Y, codeMove.Width, codeMove.Height));

        var wtMove = Assert.Single(adapter.Moves, m => m.Handle == new IntPtr(202));
        Assert.Equal((1248, 0, 672, 1032), (wtMove.X, wtMove.Y, wtMove.Width, wtMove.Height));

        // Save and delete custom layout preset
        var customLayout = new WindowLayoutPreset
        {
            Id = "custom-mon2-split",
            Name = "Second Monitor Split",
            Slots =
            [
                new WindowLayoutSlot { ProcessName = "notepad.exe", MonitorIndex = 1, NormalizedX = 0.0, NormalizedY = 0.0, NormalizedWidth = 0.5, NormalizedHeight = 1.0 }
            ]
        };
        await manager.SavePresetAsync(customLayout);
        adapter.Moves.Clear();

        var (mon2Count, _) = await manager.ApplyLayoutAsync("custom-mon2-split");
        Assert.Equal(1, mon2Count);
        var notepadMove = Assert.Single(adapter.Moves, m => m.Handle == new IntPtr(203));
        Assert.Equal((1920, 0, 960, 1080), (notepadMove.X, notepadMove.Y, notepadMove.Width, notepadMove.Height));

        Assert.True(await manager.DeletePresetAsync("custom-mon2-split"));
    }

    [Fact]
    public void Win32WindowPlatformAdapter_EnumeratesMonitorsSafelyWithoutShellContamination()
    {
        var adapter = new Win32WindowPlatformAdapter();
        var monitors = adapter.GetMonitors();
        Assert.NotEmpty(monitors);
        Assert.All(monitors, m =>
        {
            Assert.True(m.WorkWidth >= 120);
            Assert.True(m.WorkHeight >= 80);
        });

        var currentPid = (uint)Environment.ProcessId;
        var eligible = adapter.EnumerateWindows()
            .Where(w => WindowLayoutManager.IsEligibleUserWindow(w, currentPid))
            .ToList();

        Assert.DoesNotContain(eligible, w => string.Equals(w.ClassName, "Shell_TrayWnd", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(eligible, w => string.Equals(w.ClassName, "Progman", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(eligible, w => w.IsMinimized || w.IsCloaked || w.IsToolWindow);
    }

    [Fact]
    public async Task DesktopSnapshotService_CreateAndRestoreSnapshot_RestoresThemeIslandModeAndSettings()
    {
        var dbInit = new SqliteDatabaseInitializer(Path.Combine(_tempDir, "snap.db"), _logger);
        var themeStorage = new SqliteThemeStorage(dbInit, _logger);
        var settingsStore = new JsonSettingsStore(_tempDir, _logger);
        var themeEngine = new ThemeEngineService(themeStorage, settingsStore, _logger);
        await themeEngine.InitializeAsync();

        var activityStorage = new SqliteActivityAndAutomationStorage(dbInit, _logger);
        using var activityEngine = new UniversalActivityEngine(_logger, activityStorage);

        var currentIslandPresetId = "fluent-dark-pill";
        Task ApplyIslandAsync(string presetId, CancellationToken _)
        {
            currentIslandPresetId = presetId;
            return Task.CompletedTask;
        }

        var modeEngine = new DesktopModeEngine(
            _tempDir,
            themeEngine: themeEngine,
            activityManager: activityEngine,
            settingsStore: settingsStore,
            logger: _logger,
            applyIslandPresetCallback: ApplyIslandAsync);
        await modeEngine.LoadAsync();

        var snapshotService = new DesktopSnapshotService(
            _tempDir,
            settingsStore: settingsStore,
            themeEngine: themeEngine,
            desktopModeEngine: modeEngine,
            logger: _logger,
            applyIslandPresetCallback: ApplyIslandAsync);

        // Configure initial baseline via Developer mode + custom backdrop settings
        var (okDev, _) = await modeEngine.ActivateModeAsync("mode-developer");
        Assert.True(okDev);

        var settings = await settingsStore.LoadAsync();
        settings.General.WindowBackdrop = AppBackdropKind.Acrylic;
        settings.Accessibility.HighContrastFocusBorders = true;
        settings.DynamicIsland.ActivePresetId = "theme-synced-bar";
        await settingsStore.SaveAsync(settings);

        var devSnapshot = await snapshotService.CreateSnapshotAsync("Dev Baseline");
        Assert.Equal("nordic-slate", devSnapshot.ActiveThemeId);
        Assert.Equal("theme-synced-bar", devSnapshot.ActiveIslandPresetId);
        Assert.Equal("mode-developer", devSnapshot.ActiveDesktopModeId);

        var parsedConfig = JsonSerializer.Deserialize<AppSettings>(devSnapshot.ConfigJson, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });
        Assert.NotNull(parsedConfig);
        Assert.Equal(AppBackdropKind.Acrylic, parsedConfig!.General.WindowBackdrop);
        Assert.True(parsedConfig.Accessibility.HighContrastFocusBorders);

        // Mutate state completely (switch to Gaming mode + Solid backdrop + clear focus border)
        await modeEngine.ActivateModeAsync("mode-gaming");
        var mutatedSettings = await settingsStore.LoadAsync();
        mutatedSettings.General.WindowBackdrop = AppBackdropKind.Solid;
        mutatedSettings.Accessibility.HighContrastFocusBorders = false;
        await settingsStore.SaveAsync(mutatedSettings);

        Assert.Equal("obsidian-linear", themeEngine.ActiveTheme.Id);
        Assert.Equal("minimal-glass-capsule", currentIslandPresetId);
        Assert.Equal("mode-gaming", modeEngine.ActiveMode?.Id);

        // Restore Dev Baseline snapshot
        var (restoredOk, restoreMsg) = await snapshotService.RestoreSnapshotAsync(devSnapshot.SnapshotId);
        Assert.True(restoredOk, restoreMsg);

        Assert.Equal("nordic-slate", themeEngine.ActiveTheme.Id);
        Assert.Equal("theme-synced-bar", currentIslandPresetId);
        Assert.Equal("mode-developer", modeEngine.ActiveMode?.Id);
        Assert.False(activityEngine.IsFocusModeActive);

        var restoredSettings = await settingsStore.LoadAsync();
        Assert.Equal(AppBackdropKind.Acrylic, restoredSettings.General.WindowBackdrop);
        Assert.True(restoredSettings.Accessibility.HighContrastFocusBorders);

        // Verify snapshots list persists across fresh instance
        var freshSnapshotService = new DesktopSnapshotService(_tempDir);
        var snapshots = await freshSnapshotService.GetSnapshotsAsync();
        Assert.Contains(snapshots, s => s.SnapshotId == devSnapshot.SnapshotId && s.Name == "Dev Baseline");
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(_tempDir, recursive: true);
        }
        catch
        {
            // Ignore temp cleanup races
        }
    }

    private sealed class FakeWindowPlatformAdapter : IWindowPlatformAdapter
    {
        private readonly IReadOnlyList<MonitorWorkArea> _monitors;
        private readonly IReadOnlyList<DesktopWindowInfo> _windows;

        public FakeWindowPlatformAdapter(IReadOnlyList<MonitorWorkArea> monitors, IReadOnlyList<DesktopWindowInfo> windows)
        {
            _monitors = monitors;
            _windows = windows;
        }

        public List<(IntPtr Handle, int X, int Y, int Width, int Height)> Moves { get; } = [];

        public IReadOnlyList<MonitorWorkArea> GetMonitors() => _monitors;

        public IReadOnlyList<DesktopWindowInfo> EnumerateWindows() => _windows;

        public bool RepositionWindow(DesktopWindowInfo window, int x, int y, int width, int height)
        {
            Moves.Add((window.Handle, x, y, width, height));
            return true;
        }
    }
}
