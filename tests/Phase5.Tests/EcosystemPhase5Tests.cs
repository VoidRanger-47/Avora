using WinPersonalization.Activity;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;
using WinPersonalization.Ecosystem;
using WinPersonalization.Engine;
using WinPersonalization.Storage.Configuration;
using WinPersonalization.Storage.Logging;
using WinPersonalization.Storage.Sqlite;
using Xunit;

namespace WinPersonalization.Phase5.Tests;

public sealed class EcosystemPhase5Tests : IDisposable
{
    private readonly string _tempDir;
    private readonly FileDiagnosticLogger _logger;

    public EcosystemPhase5Tests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "WinPersPhase5Tests", Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(_tempDir);
        _logger = new FileDiagnosticLogger(Path.Combine(_tempDir, "logs"));
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, recursive: true);
            }
        }
        catch
        {
            // Ignore locked temp cleanup during test teardown.
        }
    }

    [Fact]
    public async Task GameProfilePersistence_SavesReloadsAndDeletesCleanly()
    {
        var ecoDir = Path.Combine(_tempDir, "eco1");
        var service = new GameDetectionService(ecoDir, logger: _logger);
        await service.LoadAsync();

        var custom = new GameProfile
        {
            Id = "game-hades2",
            GameName = "Hades II",
            ProcessName = "Hades2",
            ThemeId = "obsidian-linear",
            IslandPresetId = "minimal-glass-capsule",
            EnableGamingHud = true,
            SuppressNotifications = true,
            ReduceAnimations = true
        };

        await service.SaveProfileAsync(custom);

        var reloaded = new GameDetectionService(ecoDir, logger: _logger);
        await reloaded.LoadAsync();

        var found = reloaded.Profiles.FirstOrDefault(p => p.Id == "game-hades2");
        Assert.NotNull(found);
        Assert.Equal("Hades2.exe", found.ProcessName);
        Assert.True(found.EnableGamingHud);

        var deleted = await reloaded.DeleteProfileAsync("game-hades2");
        Assert.True(deleted);
        Assert.DoesNotContain(reloaded.Profiles, p => p.Id == "game-hades2");
    }

    [Fact]
    public async Task GameDetection_ActivatesAndRollsBackThemeAndFocusModeCleanly()
    {
        var dbInit = new SqliteDatabaseInitializer(Path.Combine(_tempDir, "game.db"), _logger);
        var themeStorage = new SqliteThemeStorage(dbInit, _logger);
        var settingsStore = new JsonSettingsStore(_tempDir, _logger);
        var themeEngine = new ThemeEngineService(themeStorage, settingsStore, _logger);
        await themeEngine.InitializeAsync();

        var allThemes = await themeEngine.GetAllThemesAsync();
        Assert.True(allThemes.Count >= 2);
        var initialThemeId = themeEngine.ActiveTheme.Id;
        var alternateThemeId = allThemes.First(t => !string.Equals(t.Id, initialThemeId, StringComparison.OrdinalIgnoreCase)).Id;

        using var activityEngine = new UniversalActivityEngine(_logger);
        var detector = new GameDetectionService(Path.Combine(_tempDir, "eco2"), themeEngine, activityEngine, logger: _logger);
        await detector.LoadAsync();

        await detector.SaveProfileAsync(new GameProfile
        {
            Id = "test-rpg",
            GameName = "Test RPG",
            ProcessName = "testrpg.exe",
            ThemeId = alternateThemeId,
            IslandPresetId = "minimal-glass-capsule",
            EnableGamingHud = true,
            SuppressNotifications = true,
            ReduceAnimations = true
        });

        GameProfile? eventPayload = null;
        detector.ActiveGameChanged += (_, game) => eventPayload = game;

        var matched = detector.EvaluateForegroundProcess(@"C:\Games\TestRpg\TESTRPG.EXE");
        Assert.NotNull(matched);
        Assert.Equal("test-rpg", matched.Id);
        Assert.NotNull(eventPayload);
        Assert.Equal("test-rpg", detector.ActiveGame?.Id);
        Assert.True(activityEngine.IsFocusModeActive);
        Assert.Contains(activityEngine.ActiveActivities, a => a.Kind == ActivityKind.Gaming);

        // Allow async ApplyThemeSafeAsync task to settle
        await WaitUntilAsync(() => string.Equals(themeEngine.ActiveTheme.Id, alternateThemeId, StringComparison.OrdinalIgnoreCase));
        Assert.Equal(alternateThemeId, themeEngine.ActiveTheme.Id);

        // Switch away from game to desktop editor -> must clear session and roll back theme & focus mode
        var exited = detector.EvaluateForegroundProcess("notepad.exe");
        Assert.Null(exited);
        Assert.Null(detector.ActiveGame);
        Assert.Null(eventPayload);
        Assert.False(activityEngine.IsFocusModeActive);
        Assert.DoesNotContain(
            activityEngine.ActiveActivities,
            a => a.Kind == ActivityKind.Gaming && a.State == ActivityLifecycleState.Active);

        await WaitUntilAsync(() => string.Equals(themeEngine.ActiveTheme.Id, initialThemeId, StringComparison.OrdinalIgnoreCase));
        Assert.Equal(initialThemeId, themeEngine.ActiveTheme.Id);
    }

    [Fact]
    public void BuildHudState_ReportsHonestUnavailabilityForFpsAndMissingThermals()
    {
        var detector = new GameDetectionService(Path.Combine(_tempDir, "eco3"), logger: _logger);
        var snapshot = new SystemTelemetrySnapshot(
            CpuPercent: 42.5,
            RamPercent: 61.2,
            RamUsedGb: 9.8,
            RamTotalGb: 16.0,
            GpuPercent: null,
            TemperatureCelsius: null,
            TemperatureStatusNote: "Unsupported by firmware / vendor SDK required",
            BatteryPercent: 85,
            IsOnAcPower: true,
            IsBatterySaverOn: false,
            NetworkDownloadKbps: 120.4,
            NetworkUploadKbps: 14.2,
            CapturedAtUtc: DateTimeOffset.UtcNow);

        var hudState = detector.BuildHudState(snapshot);

        Assert.False(hudState.IsGameSessionActive);
        Assert.Equal(42.5, hudState.CpuPercent);
        Assert.Null(hudState.GpuPercent);
        Assert.Null(hudState.TemperatureCelsius);
        Assert.Contains("Unsupported", hudState.TemperatureNote, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("DXGI", hudState.FpsCapabilityNote, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void DeveloperCompanion_TracksSessionsAndSyncsActivityEngineLifecycle()
    {
        using var activityEngine = new UniversalActivityEngine(_logger);
        var companion = new DeveloperCompanionService(activityEngine, _logger);

        companion.TrackAgentActivity("Claude Code", "os_uiux", "Running unit tests", ActivityLifecycleState.Active);

        Assert.Single(companion.ActiveSessions);
        var active = Assert.Single(activityEngine.ActiveActivities, a => a.Kind == ActivityKind.CodingAgent);
        Assert.Contains("Claude Code", active.Title, StringComparison.Ordinal);
        Assert.Equal("Running unit tests", active.Subtitle);

        companion.TrackAgentActivity("Claude Code", "os_uiux", "47 tests passed", ActivityLifecycleState.Completed);

        Assert.Equal(ActivityLifecycleState.Completed, companion.ActiveSessions[0].State);
        Assert.DoesNotContain(activityEngine.ActiveActivities, a => a.Kind == ActivityKind.CodingAgent && a.State == ActivityLifecycleState.Active);
    }

    [Fact]
    public async Task GitInspector_ParsesPorcelainStatusAndHandlesMissingFoldersGracefully()
    {
        var companion = new DeveloperCompanionService(logger: _logger);

        var missing = await companion.InspectLocalRepositoryAsync(Path.Combine(_tempDir, "does-not-exist"));
        Assert.False(missing.IsGitRepository);
        Assert.Contains("not found", missing.StatusMessage, StringComparison.OrdinalIgnoreCase);

        var plainFolder = Path.Combine(_tempDir, "plain");
        Directory.CreateDirectory(plainFolder);
        var notGit = await companion.InspectLocalRepositoryAsync(plainFolder);
        Assert.False(notGit.IsGitRepository);
        Assert.Contains(".git", notGit.StatusMessage, StringComparison.OrdinalIgnoreCase);

        const string samplePorcelain = """
            ## main...origin/main [ahead 2, behind 1]
             M src/Program.cs
            ?? src/NewFile.cs
            """;

        var parsed = DeveloperCompanionService.ParsePorcelainStatus("demo-repo", samplePorcelain);
        Assert.True(parsed.IsGitRepository);
        Assert.Equal("main", parsed.BranchName);
        Assert.Equal(2, parsed.AheadCount);
        Assert.Equal(1, parsed.BehindCount);
        Assert.Equal(2, parsed.ChangedFileCount);
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (var i = 0; i < 40; i++)
        {
            if (condition()) return;
            await Task.Delay(25);
        }
    }
}
