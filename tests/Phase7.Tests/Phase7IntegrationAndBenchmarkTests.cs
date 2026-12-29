using System.Diagnostics;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using WinPersonalization.Activity;
using WinPersonalization.Core;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;
using WinPersonalization.Customization;
using WinPersonalization.DynamicIsland;
using WinPersonalization.Ecosystem;
using WinPersonalization.Engine;
using WinPersonalization.Extensions;
using WinPersonalization.Platform.Notifications;
using WinPersonalization.Platform.Performance;
using WinPersonalization.Platform.Personalization;
using WinPersonalization.Platform.Shell;
using WinPersonalization.Platform.Telemetry;
using WinPersonalization.Storage.Configuration;
using WinPersonalization.Storage.Logging;
using WinPersonalization.Storage.Seeds;
using WinPersonalization.Storage.Sqlite;
using Xunit;
using Xunit.Abstractions;

namespace Phase7.Tests;

public sealed class Phase7IntegrationAndBenchmarkTests
{
    private readonly ITestOutputHelper _output;

    public Phase7IntegrationAndBenchmarkTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private sealed class FakeOsApplyAdapter : IWindowsOsApplyAdapter
    {
        public bool AppsLight { get; set; }
        public bool SysLight { get; set; }
        public string CursorScheme { get; set; } = "Original Custom";
        public Dictionary<string, string> Cursors { get; set; } = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Arrow"] = @"C:\Cursors\orig_arrow.cur",
            ["Hand"] = @"C:\Cursors\orig_hand.cur"
        };
        public string? WallpaperPath { get; set; } = @"C:\Wallpapers\orig.jpg";
        public string WallpaperStyle { get; set; } = "10";
        public string TileWallpaper { get; set; } = "0";
        public Dictionary<string, string> RunEntries { get; } = new(StringComparer.OrdinalIgnoreCase);

        public WindowsOsRollbackState ReadCurrentOsState() => new()
        {
            AppsUseLightTheme = AppsLight,
            SystemUsesLightTheme = SysLight,
            CursorSchemeName = CursorScheme,
            CursorRegistryValues = new Dictionary<string, string>(Cursors, StringComparer.OrdinalIgnoreCase),
            WallpaperPath = WallpaperPath,
            WallpaperStyle = WallpaperStyle,
            TileWallpaper = TileWallpaper,
            CapturedAtUtc = DateTimeOffset.UtcNow
        };

        public void SetPersonalizeTheme(bool appsUseLightTheme, bool systemUsesLightTheme)
        {
            AppsLight = appsUseLightTheme;
            SysLight = systemUsesLightTheme;
        }

        public void SetCursorScheme(string schemeName, IReadOnlyDictionary<string, string>? exactCursorMap = null)
        {
            CursorScheme = schemeName;
            if (exactCursorMap is not null)
            {
                Cursors = new Dictionary<string, string>(exactCursorMap, StringComparer.OrdinalIgnoreCase);
            }
            else
            {
                Cursors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Arrow"] = $@"%SystemRoot%\Cursors\{schemeName.Replace(' ', '_')}.cur"
                };
            }
        }

        public void RestoreWallpaperState(string? wallpaperPath, string wallpaperStyle, string tileWallpaper)
        {
            WallpaperPath = wallpaperPath;
            WallpaperStyle = wallpaperStyle;
            TileWallpaper = tileWallpaper;
        }

        public bool ReadStartupRunEntry(string valueName) =>
            RunEntries.TryGetValue(valueName, out var v) && !string.IsNullOrWhiteSpace(v);

        public bool WriteStartupRunEntry(string valueName, string? commandLine)
        {
            if (string.IsNullOrWhiteSpace(commandLine))
            {
                RunEntries.Remove(valueName);
            }
            else
            {
                RunEntries[valueName] = commandLine;
            }
            return true;
        }

        public IReadOnlyList<string> GetAvailableCursorSchemes() =>
            ["Windows Default Light", "Windows Inverted Dark", "Windows Black Contrast"];
    }

    private sealed class FakeWallpaperEngine : IWallpaperEngine
    {
        public bool IsAnimatedEngineAvailable => false;
        public WallpaperSettings? LastApplied { get; private set; }
        public FakeOsApplyAdapter Adapter { get; init; } = null!;

        public Task ApplyWallpaperAsync(WallpaperSettings settings, CancellationToken cancellationToken = default)
        {
            LastApplied = settings;
            Adapter.WallpaperPath = settings.Kind == WallpaperKind.StaticImage ? settings.AssetPath : null;
            return Task.CompletedTask;
        }

        public Task PausePlaybackAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task ResumePlaybackAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private static string CreateTempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "WinPersPhase7Tests", Guid.NewGuid().ToString("N")[..10]);
        Directory.CreateDirectory(dir);
        return dir;
    }

    [Fact]
    public async Task WindowsPersonalization_ApplyAndRollback_LosslesslyRestoresPriorState()
    {
        var dir = CreateTempDir();
        try
        {
            var logger = new FileDiagnosticLogger(Path.Combine(dir, "logs"));
            var dbInit = new SqliteDatabaseInitializer(Path.Combine(dir, "workspace.db"), logger);
            var storage = new SqliteThemeStorage(dbInit, logger);
            await storage.InitializeAsync();

            var adapter = new FakeOsApplyAdapter { AppsLight = false, SysLight = false };
            var wallpaper = new FakeWallpaperEngine { Adapter = adapter };
            var svc = new WindowsPersonalizationService(adapter, storage, wallpaper, logger);

            var lightTheme = new ThemeManifest
            {
                Id = "ivory-test",
                Name = "Ivory Botanical",
                Colors = new ThemeColorPalette
                {
                    Background = "#F8EADC",
                    Surface = "#FCF5EE",
                    Accent = "#A55704",
                    Text = "#09251C"
                },
                Wallpaper = new WallpaperSettings
                {
                    Kind = WallpaperKind.Solid,
                    PrimaryColor = "#F8EADC"
                }
            };

            var applyResult = await svc.ApplyThemeToWindowsAsync(lightTheme, new WindowsApplyOptions
            {
                ApplyAppsThemeMode = true,
                ApplySystemThemeMode = true,
                ApplyWallpaper = true,
                ApplyCursorScheme = true,
                CursorSchemeName = "Windows Inverted Dark",
                CreateRollbackSnapshot = true
            });

            Assert.True(applyResult.Succeeded);
            Assert.NotNull(applyResult.RollbackSnapshotId);
            Assert.True(adapter.AppsLight);
            Assert.True(adapter.SysLight);
            Assert.Equal("Windows Inverted Dark", adapter.CursorScheme);
            Assert.Null(adapter.WallpaperPath);

            var rollback = await svc.RollbackLastSnapshotAsync();
            Assert.True(rollback.Succeeded);
            Assert.False(adapter.AppsLight);
            Assert.False(adapter.SysLight);
            Assert.Equal("Original Custom", adapter.CursorScheme);
            Assert.Equal(@"C:\Cursors\orig_arrow.cur", adapter.Cursors["Arrow"]);
            Assert.Equal(@"C:\Wallpapers\orig.jpg", adapter.WallpaperPath);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    [Fact]
    public void WindowsPersonalization_StartupToggle_ManagesRunEntryCleanly()
    {
        var dir = CreateTempDir();
        try
        {
            var logger = new FileDiagnosticLogger(Path.Combine(dir, "logs"));
            var dbInit = new SqliteDatabaseInitializer(Path.Combine(dir, "workspace.db"), logger);
            var storage = new SqliteThemeStorage(dbInit, logger);
            var adapter = new FakeOsApplyAdapter();
            var svc = new WindowsPersonalizationService(adapter, storage, null, logger);

            Assert.False(svc.IsStartupEnabled());
            Assert.True(svc.SetStartupEnabled(true, @"C:\Program Files\Demo\WinPersonalization.App.exe", "--show-island"));
            Assert.True(svc.IsStartupEnabled());
            Assert.Contains("--show-island", adapter.RunEntries[AppMetadata.StartupRunValueName]);

            Assert.True(svc.SetStartupEnabled(false, string.Empty));
            Assert.False(svc.IsStartupEnabled());
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    [Fact]
    public void PresentMonFpsProvider_ParsesValidCsv_AndNeverFakesMissingSource()
    {
        var dir = CreateTempDir();
        try
        {
            var provider = new PresentMonFpsProvider();
            Assert.Null(provider.TrySampleForProcess(1234, "game.exe"));

            var csvPath = Path.Combine(dir, "presentmon-capture.csv");
            File.WriteAllText(csvPath, """
                Application,ProcessID,DisplayedFps,MsBetweenPresents,1%Low
                eldenring.exe,4420,118.4,8.45,94.2
                """);

            provider.ConfigureTelemetrySource(csvPath);
            Assert.True(provider.IsAvailable);

            var sample = provider.TrySampleForProcess(4420, "eldenring.exe");
            Assert.NotNull(sample);
            Assert.Equal(118.4, sample!.Fps);
            Assert.Equal(8.45, sample.FrameTimeMs);
            Assert.Equal(94.2, sample.OnePercentLowFps);
            Assert.Contains("eldenring.exe", sample.SourceLabel);

            var gameSvc = new GameDetectionService(dir, null, null, null, null, provider);
            var hud = gameSvc.BuildHudState(new SystemTelemetrySnapshot(12, 40, 6.4, 16.0, 22, null, "N/A", 100, true, false, 10, 2, DateTimeOffset.UtcNow));
            Assert.Contains("118 FPS", hud.FpsCapabilityNote);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    [Fact]
    public async Task WindowsUserNotificationAdapter_SafeWhenUnpackaged()
    {
        var adapter = new WindowsUserNotificationAdapter();
        var started = await adapter.StartAsync();
        if (!adapter.HasPackageIdentity)
        {
            Assert.False(started);
            Assert.Equal("Requires Sparse MSIX Identity", adapter.AccessStatus);
        }
    }

    [Fact]
    public async Task LanCompanionServer_EnforcesHmacAuthAndDevicePermissions()
    {
        var dir = CreateTempDir();
        try
        {
            var logger = new FileDiagnosticLogger(Path.Combine(dir, "logs"));
            var pairedMgr = new PairedDeviceManager(logger, Path.Combine(dir, "devices"));
            var paired = await pairedMgr.PairLocalDeviceAsync("Pixel 9", "Android", "127.0.0.1:45843");

            var activityStorage = new SqliteActivityAndAutomationStorage(
                new SqliteDatabaseInitializer(Path.Combine(dir, "act.db"), logger), logger);
            var activityEngine = new UniversalActivityEngine(logger, activityStorage);

            string? receivedClipboard = null;
            using var server = new LanCompanionServer(
                pairedMgr,
                activityEngine,
                clip => receivedClipboard = clip,
                logger);

            await server.StartAsync(port: 0, localhostOnly: true);
            var port = server.ListeningPort;
            Assert.True(port > 0);

            // 1. Reject forged HMAC signature
            using (var badClient = new TcpClient())
            {
                await badClient.ConnectAsync("127.0.0.1", port);
                await using var s = badClient.GetStream();
                using var r = new StreamReader(s, Encoding.UTF8);
                await using var w = new StreamWriter(s, Encoding.UTF8) { AutoFlush = true };

                var hello = await r.ReadLineAsync();
                Assert.StartsWith("HELLO|", hello);
                await w.WriteLineAsync($"AUTH|{paired.DeviceId}|DEADBEEF");
                var resp = await r.ReadLineAsync();
                Assert.Equal("ERR|INVALID_SIGNATURE", resp);
            }

            // 2. Valid HMAC auth + permission enforcement
            using (var goodClient = new TcpClient())
            {
                await goodClient.ConnectAsync("127.0.0.1", port);
                await using var s = goodClient.GetStream();
                using var r = new StreamReader(s, Encoding.UTF8);
                await using var w = new StreamWriter(s, Encoding.UTF8) { AutoFlush = true };

                var hello = await r.ReadLineAsync();
                var nonce = hello!.Split('|')[1];
                var proof = LanCompanionServer.ComputeChallengeProof(paired.PairingFingerprint, nonce, paired.DeviceId);

                await w.WriteLineAsync($"AUTH|{paired.DeviceId}|{proof}");
                var authOk = await r.ReadLineAsync();
                Assert.Equal("OK|AUTH|Pixel 9", authOk);

                // Clipboard must be rejected before user explicitly grants permission
                await w.WriteLineAsync("CLIPBOARD|blocked-secret");
                Assert.Equal("ERR|CLIPBOARD_PERMISSION_DENIED", await r.ReadLineAsync());
                Assert.Null(receivedClipboard);

                // Grant clipboard permission and retry
                await pairedMgr.UpdatePermissionsAsync(paired.DeviceId, allowClipboard: true, allowFiles: false, allowNotifications: false);
                await w.WriteLineAsync("CLIPBOARD|synced-from-phone");
                Assert.Equal("OK|CLIPBOARD", await r.ReadLineAsync());
                Assert.Equal("synced-from-phone", receivedClipboard);

                await w.WriteLineAsync("BATTERY|84");
                Assert.Equal("OK|BATTERY|84", await r.ReadLineAsync());
                Assert.Equal(84, pairedMgr.Devices.Single(d => d.DeviceId == paired.DeviceId).BatteryPercent);
            }

            await server.StopAsync();
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    [Fact]
    public async Task LocalUpdateVerifier_EvaluatesVersionAndSha256Integrity()
    {
        var dir = CreateTempDir();
        try
        {
            var pkgPath = Path.Combine(dir, "WinPersonalization-win-x64.zip");
            await File.WriteAllBytesAsync(pkgPath, Encoding.UTF8.GetBytes("synthetic-release-archive-payload"));

            var verifier = new LocalUpdateVerifier();
            var hash = await verifier.ComputeFileSha256Async(pkgPath);

            var validManifest = JsonSerializer.Serialize(new ReleaseManifestDto
            {
                Version = "0.8.0",
                AssetFileName = "WinPersonalization-win-x64.zip",
                Sha256 = hash,
                ReleaseNotes = "Test update"
            });

            var okResult = await verifier.EvaluateLocalManifestAsync(validManifest, pkgPath);
            Assert.True(okResult.IsUpdateAvailable);
            Assert.True(okResult.IsPackageVerified);

            var tamperedManifest = validManifest.Replace(hash, new string('0', 64), StringComparison.Ordinal);
            var badResult = await verifier.EvaluateLocalManifestAsync(tamperedManifest, pkgPath);
            Assert.False(badResult.IsPackageVerified);
            Assert.Contains("mismatch", badResult.Summary, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    [Fact]
    public async Task PerformanceBenchmarks_EnginesMeetLatencyBudgets()
    {
        var dir = CreateTempDir();
        try
        {
            var logger = new FileDiagnosticLogger(Path.Combine(dir, "logs"));
            var dbInit = new SqliteDatabaseInitializer(Path.Combine(dir, "bench.db"), logger);
            var themeStorage = new SqliteThemeStorage(dbInit, logger);
            var settingsStore = new JsonSettingsStore(dir, logger);
            var activityStorage = new SqliteActivityAndAutomationStorage(dbInit, logger);

            var themeEngine = new ThemeEngineService(themeStorage, settingsStore, logger);
            await themeEngine.InitializeAsync();
            var activityEngine = new UniversalActivityEngine(logger, activityStorage);

            // Benchmark 1: 1,000 Universal Activity Engine updates
            var swActivity = Stopwatch.StartNew();
            for (var i = 0; i < 1000; i++)
            {
                activityEngine.PublishOrUpdate(new IslandActivity
                {
                    Id = $"bench-{i % 10}",
                    Kind = WinPersonalization.Core.Models.ActivityKind.Download,
                    SourceApp = "Bench",
                    Title = $"Asset {i}",
                    Progress = (i % 100) / 100.0,
                    Priority = ActivityPriority.BackgroundProgress
                });
            }
            swActivity.Stop();

            // Benchmark 2: 500 IslandThemeMapper resolutions
            var basePreset = new DynamicIslandConfig();
            var swMap = Stopwatch.StartNew();
            for (var i = 0; i < 500; i++)
            {
                _ = IslandThemeMapper.ResolveEffectiveConfig(basePreset, themeEngine.ActiveTheme);
            }
            swMap.Stop();

            // Benchmark 3: 40 ThemeEngine preview mutations + undo stack
            var swTheme = Stopwatch.StartNew();
            for (var i = 0; i < 40; i++)
            {
                var idx = i;
                themeEngine.UpdatePreview(t => t.WindowAppearance.CornerRadius = 6 + (idx % 12));
            }
            while (themeEngine.CanUndo)
            {
                _ = themeEngine.UndoPreview();
            }
            swTheme.Stop();

            _output.WriteLine($"Benchmark Activity1000={swActivity.ElapsedMilliseconds}ms Map500={swMap.ElapsedMilliseconds}ms Theme40Undo={swTheme.ElapsedMilliseconds}ms");

            Assert.True(swActivity.ElapsedMilliseconds < 2500, $"Activity burst exceeded budget: {swActivity.ElapsedMilliseconds}ms");
            Assert.True(swMap.ElapsedMilliseconds < 1000, $"Island theme mapping exceeded budget: {swMap.ElapsedMilliseconds}ms");
            Assert.True(swTheme.ElapsedMilliseconds < 1500, $"Theme preview/undo exceeded budget: {swTheme.ElapsedMilliseconds}ms");
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    [Fact]
    public async Task BuiltInLookThemes_AllValidateAndCoverAllPresets()
    {
        var dir = CreateTempDir();
        try
        {
            var logger = new FileDiagnosticLogger(Path.Combine(dir, "logs"));
            var dbInit = new SqliteDatabaseInitializer(Path.Combine(dir, "themes.db"), logger);
            var themeStorage = new SqliteThemeStorage(dbInit, logger);
            var settingsStore = new JsonSettingsStore(dir, logger);
            var themeEngine = new ThemeEngineService(themeStorage, settingsStore, logger);
            await themeEngine.InitializeAsync();

            var themes = BuiltInThemes.CreateAll();
            var ids = themes.Select(t => t.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);

            var expectedIds = new[]
            {
                "obsidian-linear",
                "daylight-paper",
                "look-wabisabi-light",
                "look-wabisabi-dark",
                "look-matte-dark",
                "look-glass-dark",
                "look-glass-light",
                "look-nothing-dark",
                "look-neo-dark",
                "look-win11-dark"
            };

            foreach (var expected in expectedIds)
            {
                Assert.Contains(expected, ids);
            }

            foreach (var theme in themes)
            {
                var result = themeEngine.ValidateManifest(theme);
                Assert.True(result.IsValid, $"Theme '{theme.Id}' failed validation: {string.Join("; ", result.Errors)}");
            }
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    [Fact]
    public void ProceduralWallpaperGenerator_WritesValid24BitBmpForAllStyles()
    {
        var dir = CreateTempDir();
        try
        {
            const int expectedBytes = 54 + (1920 * 3 * 1080);
            foreach (var preset in Enum.GetValues<ShellStylePreset>())
            {
                var darkPath = ProceduralWallpaperGenerator.EnsureStyleWallpaperGenerated(preset, isLight: false, dir);
                Assert.True(File.Exists(darkPath));
                var header = new byte[54];
                using (var fs = File.OpenRead(darkPath))
                {
                    Assert.Equal(expectedBytes, fs.Length);
                    _ = fs.Read(header, 0, header.Length);
                }
                Assert.Equal((byte)'B', header[0]);
                Assert.Equal((byte)'M', header[1]);
                Assert.Equal(1920, BitConverter.ToInt32(header, 18));
                Assert.Equal(1080, BitConverter.ToInt32(header, 22));
            }

            var wabiLight = ProceduralWallpaperGenerator.EnsureStyleWallpaperGenerated(ShellStylePreset.WabiSabi, isLight: true, dir);
            var wabiLight2 = ProceduralWallpaperGenerator.EnsureStyleWallpaperGenerated(ShellStylePreset.WabiSabi, isLight: true, dir);
            Assert.Equal(wabiLight, wabiLight2);
            Assert.True(File.Exists(wabiLight));
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    [Fact]
    public async Task WingetUpdateProbeService_ParsesTabularOutputAndRejectsUnsafeIds()
    {
        const string sampleStdout = """
            Name                               Id                              Version        Available      Source
            -----------------------------------------------------------------------------------------------------
            Microsoft Visual Studio Code       Microsoft.VisualStudioCode      1.95.1         1.96.2         winget
            Mozilla Firefox                    Mozilla.Firefox                 132.0.1        133.0          winget
            2 upgrades available.
            """;

        var items = WingetUpdateProbeService.ParseWingetUpgradeOutput(sampleStdout);
        Assert.Equal(2, items.Count);
        Assert.Equal("Microsoft Visual Studio Code", items[0].Name);
        Assert.Equal("Microsoft.VisualStudioCode", items[0].PackageId);
        Assert.Equal("1.95.1", items[0].InstalledVersion);
        Assert.Equal("1.96.2", items[0].AvailableVersion);
        Assert.Equal("Mozilla.Firefox", items[1].PackageId);

        var (ok, note) = await WingetUpdateProbeService.UpgradePackageAsync("bad pkg & rm -rf");
        Assert.False(ok);
        Assert.Contains("Invalid", note, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void DynamicIslandConfig_EnsureAllModulesPresent_PreservesPriorToggles()
    {
        var cfg = new DynamicIslandConfig
        {
            Modules =
            [
                new IslandModulePreference { ModuleId = IslandModuleId.MusicPlayer, DisplayName = "Music Player", IsEnabled = false },
                new IslandModulePreference { ModuleId = IslandModuleId.BatteryMonitor, DisplayName = "Battery", IsEnabled = true }
            ]
        };

        cfg.EnsureAllModulesPresent();

        var allEnumValues = Enum.GetValues<IslandModuleId>();
        Assert.Equal(allEnumValues.Length, cfg.Modules.Count);
        Assert.Contains(cfg.Modules, m => m.ModuleId == IslandModuleId.Updates);
        Assert.Contains(cfg.Modules, m => m.ModuleId == IslandModuleId.LockKeys);
        Assert.Contains(cfg.Modules, m => m.ModuleId == IslandModuleId.VolumeBrightnessOsd);
        Assert.Contains(cfg.Modules, m => m.ModuleId == IslandModuleId.ScreenRecording);
        Assert.False(cfg.Modules.First(m => m.ModuleId == IslandModuleId.MusicPlayer).IsEnabled);
        Assert.Contains(BuiltInIslandPresets.CreateAll(), p =>
            p.Id == "bloom-top-notch"
            && p.Config.VisualStyle == IslandVisualStyle.BloomNotch
            && p.Config.ExpandOnHover
            && p.Config.OffsetY == 0);
    }

    [Fact]
    public void QuickCalculatorEngine_EvaluatesLauncherExpressionsSafely()
    {
        var (ok1, val1, disp1) = QuickCalculatorEngine.Evaluate("24*15+10");
        Assert.True(ok1);
        Assert.Equal(370, val1);
        Assert.Equal("370", disp1);

        var (ok2, val2, _) = QuickCalculatorEngine.Evaluate("(100 / 4) - 5");
        Assert.True(ok2);
        Assert.Equal(20, val2);

        var (okBad, _, _) = QuickCalculatorEngine.Evaluate("import os");
        Assert.False(okBad);
    }

    [Fact]
    public void ProcessMemoryOptimizer_TrimWorkingSet_ExecutesSafely()
    {
        var ex = Record.Exception(() =>
            ProcessMemoryOptimizer.TrimWorkingSet(includeGcCollect: true, compactLargeObjectHeap: true, force: true));
        Assert.Null(ex);
    }

    [Fact]
    public async Task WallpaperCollectionCatalog_ContainsMultiGenreCollectionAndRendersValidPng()
    {
        Assert.InRange(WallpaperCollectionCatalog.Entries.Count, 12, 24);
        Assert.True(WallpaperCollectionCatalog.Genres.Count >= 6);

        var dir = CreateTempDir();
        try
        {
            // Verify full-spec 4K dimensions for two distinct genres and fast resolution verification across sample entries
            var azure = WallpaperCollectionCatalog.Entries.First(e => e.Id == "liquid-glass-azure");
            var azure4k = await WallpaperCollectionCatalog.EnsureWallpaperAsync(azure, dir);
            Assert.True(Png24Encoder.HasValidPngResolution(azure4k, 3840, 2160));

            var solaris = WallpaperCollectionCatalog.Entries.First(e => e.Id == "solaris-horizon");
            var solaris1080 = await WallpaperCollectionCatalog.EnsureWallpaperAsync(solaris, dir, width: 1920, height: 1080);
            Assert.True(Png24Encoder.HasValidPngResolution(solaris1080, 1920, 1080));
            Assert.False(Png24Encoder.HasValidPngResolution(solaris1080, 3840, 2160));
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    [Fact]
    public async Task ProceduralWallpaperGenerator_ExposesAllStyleEntriesAndRendersMinecraftBmp()
    {
        Assert.Equal(15, ProceduralWallpaperGenerator.Entries.Count);
        Assert.Contains(ProceduralWallpaperGenerator.Entries, e => e.Variant == "minecraft-dark");
        Assert.Contains(ProceduralWallpaperGenerator.Entries, e => e.Variant == "minecraft-light");
        Assert.Contains(ProceduralWallpaperGenerator.Entries, e => e.Variant == "arcade-dark");

        var dir = CreateTempDir();
        try
        {
            var mcDark = ProceduralWallpaperGenerator.Entries.First(e => e.Variant == "minecraft-dark");
            var bmpPath = await ProceduralWallpaperGenerator.EnsureStyleWallpaperAsync(mcDark, dir);
            Assert.True(ProceduralWallpaperGenerator.HasValidBmpResolution(bmpPath, 1920, 1080));
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    [Fact]
    public async Task HardwareBrightnessAndBluetoothVerification_DoNotMisreportOrThrow()
    {
        var dir = CreateTempDir();
        try
        {
            var (supported, pct) = MasterAudioAndBrightnessService.GetMonitorBrightnessPercent();
            Assert.InRange(pct, 0, 100);
            if (supported)
            {
                Assert.True(MasterAudioAndBrightnessService.SetMonitorBrightnessPercent(pct));
            }

            var logger = new FileDiagnosticLogger(Path.Combine(dir, "logs"));
            var bt = new WinPersonalization.Platform.Devices.BluetoothCompanionProvider(logger);
            var radioOn = await WinPersonalization.Platform.Devices.BluetoothCompanionProvider.IsBluetoothRadioEnabledAsync();
            var devices = await bt.GetConnectedDevicesAsync();
            if (!radioOn)
            {
                Assert.Empty(devices);
            }
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }
}
