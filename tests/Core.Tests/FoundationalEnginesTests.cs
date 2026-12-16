using WinPersonalization.Activity;
using WinPersonalization.Automation;
using WinPersonalization.Core.Models;
using WinPersonalization.DynamicIsland;
using WinPersonalization.Engine;
using WinPersonalization.Storage.Configuration;
using WinPersonalization.Storage.Logging;
using WinPersonalization.Storage.Seeds;
using WinPersonalization.Storage.Sqlite;
using Xunit;

namespace Core.Tests;

public sealed class FoundationalEnginesTests : IDisposable
{
    private readonly string _tempDir;
    private readonly FileDiagnosticLogger _logger;

    public FoundationalEnginesTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"wp-eco-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        _logger = new FileDiagnosticLogger(Path.Combine(_tempDir, "logs"));
    }

    [Fact]
    public async Task UniversalActivityEngine_CompletesAndArchivesToSqliteHistory()
    {
        var dbInit = new SqliteDatabaseInitializer(Path.Combine(_tempDir, "eco.db"), _logger);
        var storage = new SqliteActivityAndAutomationStorage(dbInit, _logger);
        using var engine = new UniversalActivityEngine(_logger, storage);

        engine.PublishOrUpdate(new IslandActivity
        {
            Id = "agent-run-1",
            SourceApp = "ClaudeCode",
            Kind = ActivityKind.CodingAgent,
            Priority = ActivityPriority.High,
            Title = "Running Build & Tests",
            Progress = 0.5
        });

        engine.CompleteActivity("agent-run-1", true, "All tests green");
        var history = await engine.GetHistoryAsync();
        for (var attempt = 0; attempt < 20 && !history.Any(h => h.ActivityId == "agent-run-1" && h.FinalState == ActivityLifecycleState.Completed); attempt++)
        {
            await Task.Delay(75);
            history = await engine.GetHistoryAsync();
        }

        Assert.Contains(history, h => h.ActivityId == "agent-run-1" && h.FinalState == ActivityLifecycleState.Completed);
    }

    [Fact]
    public void ThemeComponentComposer_MixesIndependentComponentsAndChecksContrast()
    {
        var themes = BuiltInThemes.CreateAll();
        var darkTheme = themes.First(t => t.Id == "obsidian-linear");
        var studioTheme = themes.First(t => t.Id == "studio-nocturne");
        var lightTheme = themes.First(t => t.Id == "daylight-paper");

        var composer = new ThemeComponentComposer();
        var composed = composer.ComposeProfileTheme(darkTheme, new Dictionary<ThemeComponentFlags, ThemeManifest>
        {
            [ThemeComponentFlags.Colors] = lightTheme,
            [ThemeComponentFlags.Typography] = studioTheme,
            [ThemeComponentFlags.WindowAppearance] = darkTheme
        });

        Assert.Equal(lightTheme.Colors.Accent, composed.Colors.Accent);
        Assert.Equal(studioTheme.Typography.FontFamily, composed.Typography.FontFamily);
        Assert.True(composer.EvaluateDependencies(composed).IsCompatible);

        // Low-contrast check
        composed.Colors.Surface = "#FFFFFF";
        composed.Colors.Text = "#F5F5F5";
        Assert.False(composer.EvaluateDependencies(composed).IsCompatible);
    }

    [Fact]
    public async Task AutomationEngine_EvaluatesRuleAndRecordsExecutionHistory()
    {
        var dbInit = new SqliteDatabaseInitializer(Path.Combine(_tempDir, "auto.db"), _logger);
        var autoStorage = new SqliteActivityAndAutomationStorage(dbInit, _logger);
        var themeStorage = new SqliteThemeStorage(dbInit, _logger);
        var settingsStore = new JsonSettingsStore(_tempDir, _logger);
        var themeEngine = new ThemeEngineService(themeStorage, settingsStore, _logger);
        await themeEngine.InitializeAsync();

        using var activityEngine = new UniversalActivityEngine(_logger, autoStorage);
        var automation = new AutomationEngineService(autoStorage, activityEngine, themeEngine, _logger);
        await automation.InitializeAsync();

        var executed = await automation.EvaluateTriggerAsync(
            AutomationTriggerType.ActivityCompleted,
            contextActivity: new IslandActivity { Kind = ActivityKind.Build, Title = "Build" });

        Assert.Single(executed);
        Assert.True(executed[0].Succeeded);
        Assert.Contains(activityEngine.ActiveActivities, a => a.SourceApp == "Automation");

        var history = await automation.GetExecutionHistoryAsync();
        Assert.Single(history);
    }

    [Fact]
    public void FileDropZoneService_StagesRemovesAndClearsFiles()
    {
        var sampleFile = Path.Combine(_tempDir, "sample.txt");
        File.WriteAllText(sampleFile, "hello drop zone");

        using var dropZone = new FileDropZoneService();
        dropZone.AddPaths([sampleFile]);

        Assert.Single(dropZone.Items);
        Assert.Equal("sample.txt", dropZone.Items[0].FileName);

        dropZone.Remove(dropZone.Items[0].Id);
        Assert.Empty(dropZone.Items);

        dropZone.AddPaths([sampleFile]);
        dropZone.Clear();
        Assert.Empty(dropZone.Items);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
