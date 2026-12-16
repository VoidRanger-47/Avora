using WinPersonalization.Activity;
using WinPersonalization.Core.Models;
using WinPersonalization.DynamicIsland;
using WinPersonalization.Storage.Logging;
using WinPersonalization.Storage.Seeds;
using WinPersonalization.Storage.Sqlite;
using Xunit;

namespace Core.Tests;

public sealed class DynamicIslandEngineTests : IDisposable
{
    private readonly string _tempDir;
    private readonly FileDiagnosticLogger _logger;
    private readonly UniversalActivityEngine _activityManager;

    public DynamicIslandEngineTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"wp-island-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        _logger = new FileDiagnosticLogger(Path.Combine(_tempDir, "logs"));
        _activityManager = new UniversalActivityEngine(_logger);
    }

    [Fact]
    public void ActivityManager_PrioritizesSimultaneousEventsAndGroupsNotifications()
    {
        _activityManager.PublishOrUpdate(new IslandActivity
        {
            Id = "music-1",
            SourceModule = IslandModuleId.MusicPlayer,
            Kind = ActivityKind.Music,
            Priority = ActivityPriority.Media,
            Title = "Playing Track"
        });

        _activityManager.PublishOrUpdate(new IslandActivity
        {
            Id = "dl-1",
            SourceModule = IslandModuleId.DownloadProgress,
            Kind = ActivityKind.Download,
            Priority = ActivityPriority.BackgroundProgress,
            Title = "Downloading Archive",
            Progress = 0.5
        });

        Assert.Equal("dl-1", _activityManager.PrimaryActivity?.Id);
        Assert.Equal(2, _activityManager.ActiveActivities.Count);

        // Two notifications from same app/group collapse cleanly into one grouped item
        _activityManager.PublishOrUpdate(new IslandActivity
        {
            Id = "n-1",
            GroupKey = "mail",
            SourceApp = "Mail",
            SourceModule = IslandModuleId.WindowsNotifications,
            Kind = ActivityKind.Notification,
            Priority = ActivityPriority.High,
            Title = "New Email",
            Subtitle = "Alice",
            IsTransient = true
        });

        _activityManager.PublishOrUpdate(new IslandActivity
        {
            Id = "n-2",
            GroupKey = "mail",
            SourceApp = "Mail",
            SourceModule = IslandModuleId.WindowsNotifications,
            Kind = ActivityKind.Notification,
            Priority = ActivityPriority.High,
            Title = "Meeting Reminder",
            Subtitle = "Bob",
            IsTransient = true
        });

        Assert.Equal(3, _activityManager.ActiveActivities.Count);
        Assert.Equal(2, _activityManager.PrimaryActivity?.GroupCount);
    }

    [Fact]
    public void FocusMode_SuppressesNotificationsWhilePreservingTimerAndPrivacy()
    {
        var focus = new FocusModeEngine(_activityManager);
        _activityManager.PublishOrUpdate(new IslandActivity
        {
            Id = "notif-1",
            SourceModule = IslandModuleId.WindowsNotifications,
            Kind = ActivityKind.Notification,
            Priority = ActivityPriority.High,
            Title = "Chat Message"
        });
        _activityManager.PublishOrUpdate(new IslandActivity
        {
            Id = "priv-1",
            SourceModule = IslandModuleId.MicCameraPrivacy,
            Kind = ActivityKind.PrivacyIndicator,
            Priority = ActivityPriority.Critical,
            Title = "Microphone Active"
        });

        focus.SetEnabled(true);
        var visible = _activityManager.ActiveActivities;

        Assert.DoesNotContain(visible, a => a.Id == "notif-1");
        Assert.Contains(visible, a => a.Id == "priv-1");
        Assert.Contains(visible, a => a.Kind == ActivityKind.Focus);
    }

    [Fact]
    public void DeveloperActivityBridge_RejectsScriptPayloadsAndAcceptsValidJson()
    {
        var bridge = new ActivityBridgeService(_activityManager, _logger);

        var (okBad, _) = bridge.SubmitExternalActivityJson("""
            {
              "schemaVersion": "1.0.0",
              "publisherId": "com.bad.app",
              "activityId": "bad-1",
              "title": "javascript:alert(1)"
            }
            """);
        Assert.False(okBad);

        var (okGood, _) = bridge.SubmitExternalActivityJson("""
            {
              "schemaVersion": "1.0.0",
              "publisherId": "com.good.app",
              "activityId": "dl-1",
              "kind": "Download",
              "priority": "BackgroundProgress",
              "title": "Downloading Pack",
              "progress": 0.42
            }
            """);
        Assert.True(okGood);
        Assert.Equal("Downloading Pack", _activityManager.PrimaryActivity?.Title);
    }

    [Fact]
    public void QuickCalculatorAndThemeMapper_WorkSafelyAndSyncThemeColors()
    {
        var (ok, val, display) = QuickCalculatorEngine.Evaluate("(12 + 8) * 2.5 - 5");
        Assert.True(ok);
        Assert.Equal(45, val);
        Assert.Equal("45", display);

        var (divZero, _, _) = QuickCalculatorEngine.Evaluate("10 / 0");
        Assert.False(divZero);

        var theme = BuiltInThemes.CreateAll().First(t => t.Id == "daylight-paper");
        var cfg = new DynamicIslandConfig { FollowActiveTheme = true, VisualStyle = IslandVisualStyle.ThemeMatched };
        var mapped = IslandThemeMapper.ResolveEffectiveConfig(cfg, theme);

        Assert.Equal(theme.Colors.Accent, mapped.AccentHex);
        Assert.Equal(theme.Colors.Surface, mapped.BackgroundHex);
    }

    [Fact]
    public async Task SqliteDynamicIslandStorage_SeedsPresetsAndPersistsShortcuts()
    {
        var dbInit = new SqliteDatabaseInitializer(Path.Combine(_tempDir, "island.db"), _logger);
        var storage = new SqliteDynamicIslandStorage(dbInit, _logger);

        var presets = await storage.GetPresetsAsync();
        Assert.True(presets.Count >= 3);

        var custom = new DynamicIslandPreset
        {
            Id = "test-preset",
            Name = "Test Preset",
            IsBuiltIn = false
        };
        await storage.SavePresetAsync(custom);
        Assert.Contains(await storage.GetPresetsAsync(), p => p.Id == "test-preset");
        Assert.False(await storage.DeletePresetAsync("fluent-dark-pill"));
        Assert.True(await storage.DeletePresetAsync("test-preset"));

        await storage.SaveCustomShortcutAsync(new CustomShortcutItem { Id = "sc-1", Label = "Docs", Target = "https://example.com" });
        Assert.Contains(await storage.GetCustomShortcutsAsync(), s => s.Id == "sc-1");
        Assert.True(await storage.DeleteCustomShortcutAsync("sc-1"));
    }

    public void Dispose()
    {
        _activityManager.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
