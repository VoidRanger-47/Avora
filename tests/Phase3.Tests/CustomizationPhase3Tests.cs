using WinPersonalization.Core;
using WinPersonalization.Core.Models;
using WinPersonalization.Customization;
using WinPersonalization.Engine;
using WinPersonalization.Storage.Configuration;
using WinPersonalization.Storage.Logging;
using WinPersonalization.Storage.Seeds;
using WinPersonalization.Storage.Sqlite;
using Xunit;

namespace Phase3.Tests;

public sealed class CustomizationPhase3Tests : IDisposable
{
    private readonly string _tempDir;
    private readonly FileDiagnosticLogger _logger;

    public CustomizationPhase3Tests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"wp-phase3-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        _logger = new FileDiagnosticLogger(Path.Combine(_tempDir, "logs"));
    }

    [Fact]
    public async Task DynamicThemeScheduler_PersistsRulesAndEvaluatesDayNightAndBatterySaver()
    {
        var scheduler = new DynamicThemeScheduler(_tempDir, _logger);
        await scheduler.LoadAsync();
        Assert.Empty(scheduler.Rules);

        await scheduler.SaveRuleAsync(new DynamicThemeRule
        {
            Id = "day",
            Name = "Daylight",
            IsEnabled = true,
            StartTimeLocal = new TimeSpan(7, 0, 0),
            EndTimeLocal = new TimeSpan(19, 0, 0),
            TriggerOnBatterySaver = false,
            TargetThemeId = "daylight-paper"
        });

        await scheduler.SaveRuleAsync(new DynamicThemeRule
        {
            Id = "night",
            Name = "Night Wrap",
            IsEnabled = true,
            StartTimeLocal = new TimeSpan(19, 0, 0),
            EndTimeLocal = new TimeSpan(7, 0, 0),
            TriggerOnBatterySaver = false,
            TargetThemeId = "obsidian-linear"
        });

        await scheduler.SaveRuleAsync(new DynamicThemeRule
        {
            Id = "saver",
            Name = "Battery Saver",
            IsEnabled = true,
            StartTimeLocal = null,
            EndTimeLocal = null,
            TriggerOnBatterySaver = true,
            TargetThemeId = "studio-nocturne"
        });

        var reloaded = new DynamicThemeScheduler(_tempDir, _logger);
        await reloaded.LoadAsync();
        Assert.Equal(3, reloaded.Rules.Count);

        var noon = new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);
        var evening = new DateTimeOffset(2026, 6, 15, 22, 30, 0, TimeSpan.Zero);
        var midnightWrap = new DateTimeOffset(2026, 6, 16, 2, 15, 0, TimeSpan.Zero);
        var boundaryMorning = new DateTimeOffset(2026, 6, 15, 7, 0, 0, TimeSpan.Zero);
        var boundaryEvening = new DateTimeOffset(2026, 6, 15, 19, 0, 0, TimeSpan.Zero);

        Assert.Equal("daylight-paper", reloaded.EvaluateRecommendedThemeId(noon, isBatterySaverOn: false));
        Assert.Equal("obsidian-linear", reloaded.EvaluateRecommendedThemeId(evening, isBatterySaverOn: false));
        Assert.Equal("obsidian-linear", reloaded.EvaluateRecommendedThemeId(midnightWrap, isBatterySaverOn: false));
        Assert.Equal("daylight-paper", reloaded.EvaluateRecommendedThemeId(boundaryMorning, isBatterySaverOn: false));
        Assert.Equal("obsidian-linear", reloaded.EvaluateRecommendedThemeId(boundaryEvening, isBatterySaverOn: false));

        // Battery saver takes precedence even during daytime.
        Assert.Equal("studio-nocturne", reloaded.EvaluateRecommendedThemeId(noon, isBatterySaverOn: true));

        // Disabled rules are ignored.
        var saverRule = reloaded.Rules.Single(r => r.Id == "saver");
        saverRule.IsEnabled = false;
        await reloaded.SaveRuleAsync(saverRule);
        Assert.Equal("daylight-paper", reloaded.EvaluateRecommendedThemeId(noon, isBatterySaverOn: true));

        Assert.True(await reloaded.DeleteRuleAsync("day"));
        Assert.False(await reloaded.DeleteRuleAsync("non-existent"));
        Assert.Null(reloaded.EvaluateRecommendedThemeId(noon, isBatterySaverOn: false));
    }

    [Fact]
    public async Task DynamicThemeScheduler_DefaultsToCustomizationFolderAndRecoversFromBackup()
    {
        var defaultScheduler = new DynamicThemeScheduler();
        var expectedSuffix = Path.Combine(AppMetadata.LocalDataFolderName, "customization", "dynamic-theme-rules.json");
        Assert.EndsWith(expectedSuffix, defaultScheduler.RulesFilePath, StringComparison.OrdinalIgnoreCase);

        var scheduler = new DynamicThemeScheduler(_tempDir, _logger);
        await scheduler.SaveRuleAsync(new DynamicThemeRule
        {
            Id = "first",
            Name = "First Rule",
            TargetThemeId = "nordic-slate",
            StartTimeLocal = new TimeSpan(8, 0, 0),
            EndTimeLocal = new TimeSpan(18, 0, 0)
        });
        await scheduler.SaveRuleAsync(new DynamicThemeRule
        {
            Id = "second",
            Name = "Second Rule",
            TargetThemeId = "daylight-paper",
            StartTimeLocal = new TimeSpan(18, 0, 0),
            EndTimeLocal = new TimeSpan(23, 0, 0)
        });

        // Corrupt the primary file; backup (.bak) should recover the prior valid snapshot.
        await File.WriteAllTextAsync(scheduler.RulesFilePath, "{corrupt json");
        var recovered = new DynamicThemeScheduler(_tempDir, _logger);
        await recovered.LoadAsync();
        Assert.Contains(recovered.Rules, r => r.Id == "first");
    }

    [Fact]
    public async Task ThemeArchiveService_ExportsAndImportsValidManifestWithThemeEngineValidation()
    {
        var archive = new ThemeArchiveService(_logger);
        var dbInit = new SqliteDatabaseInitializer(Path.Combine(_tempDir, "themes.db"), _logger);
        var themeStorage = new SqliteThemeStorage(dbInit, _logger);
        var settingsStore = new JsonSettingsStore(_tempDir, _logger);
        var themeEngine = new ThemeEngineService(themeStorage, settingsStore, _logger);
        await themeEngine.InitializeAsync();

        foreach (var starter in BuiltInThemes.CreateAll())
        {
            var json = archive.ExportThemeJson(starter);
            var (success, imported, message) = archive.ImportThemeJson(json);

            Assert.True(success, message);
            Assert.NotNull(imported);
            Assert.False(imported!.IsBuiltIn);
            Assert.Equal(starter.Name, imported.Name);
            Assert.Equal(starter.Colors.Accent, imported.Colors.Accent);
            Assert.Equal(starter.Typography.FontFamily, imported.Typography.FontFamily);

            var engineCheck = themeEngine.ValidateManifest(imported);
            Assert.True(engineCheck.IsValid, string.Join("; ", engineCheck.Errors));
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-json")]
    [InlineData("[]")]
    [InlineData("""{"$type":"System.Diagnostics.Process, System","schemaVersion":"1.0.0","name":"Evil"}""")]
    [InlineData("""{"schemaVersion":"1.0.0","name":"javascript:alert(1)"}""")]
    [InlineData("""{"schemaVersion":"1.0.0","name":"XSS","description":"<script>evil()</script>"}""")]
    [InlineData("""{"schemaVersion":"2.0.0","name":"Future Theme"}""")]
    [InlineData("""{"schemaVersion":"1.0.0","name":"Bad Color","colors":{"accent":"invalid-hex"}}""")]
    [InlineData("""{"schemaVersion":"1.0.0","name":"Bad Radius","windowAppearance":{"cornerRadius":99}}""")]
    [InlineData("""{"schemaVersion":"1.0.0","id":"../../escape","name":"Traversal"}""")]
    public void ThemeArchiveService_RejectsUnsafeOrInvalidPayloads(string rawJson)
    {
        var archive = new ThemeArchiveService(_logger);
        var (success, theme, message) = archive.ImportThemeJson(rawJson);

        Assert.False(success);
        Assert.Null(theme);
        Assert.False(string.IsNullOrWhiteSpace(message));
    }

    [Fact]
    public async Task WidgetHostManager_SeedsDefaultWidgetsAndPersistsCrudChanges()
    {
        var manager = new WidgetHostManager(_tempDir, _logger);
        var eventCount = 0;
        manager.WidgetsChanged += (_, _) => eventCount++;

        await manager.LoadAsync();
        Assert.True(File.Exists(manager.WidgetsFilePath));
        Assert.True(eventCount >= 1);

        var widgets = manager.Widgets;
        Assert.Contains(widgets, w => w.WidgetType == BuiltInWidgetType.Clock);
        Assert.Contains(widgets, w => w.WidgetType == BuiltInWidgetType.SystemMonitor);
        Assert.Contains(widgets, w => w.WidgetType == BuiltInWidgetType.MediaPlayer);
        Assert.Contains(widgets, w => w.WidgetType == BuiltInWidgetType.QuickNotes);
        Assert.Contains(widgets, w => w.WidgetType == BuiltInWidgetType.Battery);

        var custom = new DesktopWidgetConfig
        {
            Id = "custom-gpu",
            WidgetType = BuiltInWidgetType.GpuMonitor,
            Title = "GPU Telemetry",
            IsEnabled = true,
            X = 120,
            Y = 240,
            Width = 300,
            Height = 160,
            Opacity = 5.0, // clamped to 1.0
            CornerRadius = 99, // clamped to 28
            AlwaysOnTop = true,
            FollowActiveTheme = false,
            CustomBackgroundHex = "#10141A",
            CustomAccentHex = "#10B981"
        };

        await manager.SaveWidgetAsync(custom);
        var reloaded = new WidgetHostManager(_tempDir, _logger);
        await reloaded.LoadAsync();

        var saved = reloaded.Widgets.FirstOrDefault(w => w.Id == "custom-gpu");
        Assert.NotNull(saved);
        Assert.Equal(1.0, saved!.Opacity);
        Assert.Equal(28, saved.CornerRadius);
        Assert.True(saved.AlwaysOnTop);
        Assert.False(saved.FollowActiveTheme);

        Assert.True(await reloaded.DeleteWidgetAsync("custom-gpu"));
        Assert.False(await reloaded.DeleteWidgetAsync("missing-id"));
        Assert.DoesNotContain(reloaded.Widgets, w => w.Id == "custom-gpu");
    }

    [Fact]
    public async Task WindowsWallpaperService_ValidatesInputsCapturesRollbackAndRestoresPrevious()
    {
        var oldImage = Path.Combine(_tempDir, "old-wall.jpg");
        var newImage = Path.Combine(_tempDir, "new-wall.png");
        var badExe = Path.Combine(_tempDir, "malware.exe");
        await File.WriteAllBytesAsync(oldImage, [1, 2, 3]);
        await File.WriteAllBytesAsync(newImage, [4, 5, 6]);
        await File.WriteAllBytesAsync(badExe, [7, 8, 9]);

        var dbInit = new SqliteDatabaseInitializer(Path.Combine(_tempDir, "wallpaper.db"), _logger);
        var themeStorage = new SqliteThemeStorage(dbInit, _logger);
        var fakeAdapter = new FakeWallpaperPlatformAdapter(oldImage, "10", "0");

        RollbackSnapshot? hookSnapshot = null;
        var service = new WindowsWallpaperService(
            _tempDir,
            themeStorage,
            _logger,
            fakeAdapter,
            (snap, _) =>
            {
                hookSnapshot = snap;
                return Task.CompletedTask;
            });

        Assert.False(service.IsAnimatedEngineAvailable);

        // Validation errors
        await Assert.ThrowsAsync<FileNotFoundException>(() => service.ApplyWallpaperAsync(new WallpaperSettings
        {
            Kind = WallpaperKind.StaticImage,
            AssetPath = Path.Combine(_tempDir, "does-not-exist.png")
        }));
        await Assert.ThrowsAsync<ArgumentException>(() => service.ApplyWallpaperAsync(new WallpaperSettings
        {
            Kind = WallpaperKind.StaticImage,
            AssetPath = badExe
        }));
        await Assert.ThrowsAsync<NotSupportedException>(() => service.ApplyWallpaperAsync(new WallpaperSettings
        {
            Kind = WallpaperKind.AnimatedShader
        }));

        // Valid static wallpaper apply
        await service.ApplyWallpaperAsync(new WallpaperSettings
        {
            Kind = WallpaperKind.StaticImage,
            AssetPath = newImage,
            FitMode = "Fit"
        });

        Assert.Equal(Path.GetFullPath(newImage), fakeAdapter.CurrentPath);
        Assert.Equal("Fit", fakeAdapter.LastFitMode);
        Assert.Equal("Fit", service.CurrentFitMode);
        Assert.NotNull(hookSnapshot);
        Assert.Contains("old-wall.jpg", hookSnapshot!.SerializedStateJson);

        var dbSnapshots = await themeStorage.GetRollbackSnapshotsAsync();
        Assert.Single(dbSnapshots);
        Assert.Equal(hookSnapshot.SnapshotId, dbSnapshots[0].SnapshotId);

        // Restore previous wallpaper
        Assert.True(await service.RestoreLastWallpaperAsync());
        Assert.Equal(Path.GetFullPath(oldImage), fakeAdapter.CurrentPath);
        Assert.Equal("Fill", fakeAdapter.LastFitMode);
    }

    [Fact]
    public async Task WindowsWallpaperService_ManagesPlaylistAndAppliesItems()
    {
        var img1 = Path.Combine(_tempDir, "morning.jpg");
        var img2 = Path.Combine(_tempDir, "dusk.png");
        await File.WriteAllBytesAsync(img1, [1]);
        await File.WriteAllBytesAsync(img2, [2]);

        var fakeAdapter = new FakeWallpaperPlatformAdapter(null, "10", "0");
        var service = new WindowsWallpaperService(_tempDir, logger: _logger, platformAdapter: fakeAdapter);
        await service.LoadPlaylistAsync();

        await service.SavePlaylistItemAsync(new WallpaperPlaylistItem
        {
            Id = "pl-1",
            Name = "Morning",
            FilePath = img1,
            FitMode = "Fill"
        });
        await service.SavePlaylistItemAsync(new WallpaperPlaylistItem
        {
            Id = "pl-2",
            Name = "Dusk",
            FilePath = img2,
            FitMode = "Center"
        });

        var reloaded = new WindowsWallpaperService(_tempDir, logger: _logger, platformAdapter: fakeAdapter);
        await reloaded.LoadPlaylistAsync();
        Assert.Equal(2, reloaded.Playlist.Count);

        await reloaded.ApplyPlaylistItemAsync("pl-2");
        Assert.Equal(Path.GetFullPath(img2), fakeAdapter.CurrentPath);
        Assert.Equal("Center", fakeAdapter.LastFitMode);

        Assert.True(await reloaded.DeletePlaylistItemAsync("pl-1"));
        Assert.False(await reloaded.DeletePlaylistItemAsync("pl-missing"));
        Assert.Single(reloaded.Playlist);
    }

    [Fact]
    public async Task WindowsWallpaperService_PauseResumeAndReadOnlyWin32QueryAreSafe()
    {
        var fakeAdapter = new FakeWallpaperPlatformAdapter(null, "10", "0");
        var service = new WindowsWallpaperService(_tempDir, logger: _logger, platformAdapter: fakeAdapter);

        await service.PausePlaybackAsync();
        Assert.True(service.IsPlaybackPaused);
        await service.ResumePlaybackAsync();
        Assert.False(service.IsPlaybackPaused);

        var win32ReadOnly = new Win32WallpaperPlatformAdapter();
        var ex = Record.Exception(() =>
        {
            _ = win32ReadOnly.GetCurrentWallpaperPath();
            _ = win32ReadOnly.GetCurrentDesktopFitStyle();
        });
        Assert.Null(ex);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }

    private sealed class FakeWallpaperPlatformAdapter : IWallpaperPlatformAdapter
    {
        private readonly string _style;
        private readonly string _tile;

        public FakeWallpaperPlatformAdapter(string? initialPath, string style, string tile)
        {
            CurrentPath = initialPath;
            _style = style;
            _tile = tile;
        }

        public string? CurrentPath { get; private set; }
        public string? LastFitMode { get; private set; }

        public string? GetCurrentWallpaperPath() => CurrentPath;

        public (string WallpaperStyle, string TileWallpaper) GetCurrentDesktopFitStyle() => (_style, _tile);

        public void SetStaticWallpaper(string fullImagePath, string fitMode)
        {
            CurrentPath = fullImagePath;
            LastFitMode = fitMode;
        }

        public void ClearToSolidColor(string? backgroundHexColor)
        {
            CurrentPath = string.Empty;
            LastFitMode = "Solid";
        }
    }
}
