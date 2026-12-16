using System.Text.RegularExpressions;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;
using WinPersonalization.Extensions;
using WinPersonalization.Storage.Configuration;
using WinPersonalization.Storage.Logging;
using WinPersonalization.Storage.Sqlite;
using Xunit;

namespace Phase6.Tests;

public sealed class PluginAndDeviceTests : IDisposable
{
    private readonly string _tempDir;
    private readonly FileDiagnosticLogger _logger;

    public PluginAndDeviceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"wp-phase6-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        _logger = new FileDiagnosticLogger(Path.Combine(_tempDir, "logs"));
    }

    // ─── PairedDeviceManager Tests ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task PairedDeviceManager_PairsWithSha256FingerprintUpdatesPermissionsAndRevokes()
    {
        var devicesDir = Path.Combine(_tempDir, "devices");
        var manager = new PairedDeviceManager(_logger, devicesDir);
        var changeCount = 0;
        manager.DevicesChanged += (_, _) => changeCount++;

        var paired = await manager.PairLocalDeviceAsync("Pixel 9 Pro", "Android", "192.168.1.42:8443");

        Assert.Equal("Pixel 9 Pro", paired.DeviceName);
        Assert.Equal("Android", paired.Platform);
        Assert.False(paired.IsConnected); // Honest: requires companion app on local LAN
        Assert.False(paired.AllowClipboardSync);
        Assert.False(paired.AllowFileTransfer);
        Assert.False(paired.AllowNotificationMirror);
        Assert.Matches(new Regex(@"^SHA256:([0-9A-F]{2}:){31}[0-9A-F]{2}$"), paired.PairingFingerprint);

        await manager.UpdatePermissionsAsync(paired.DeviceId, allowClipboard: true, allowFiles: true, allowNotifications: false);

        // Reload in a fresh instance to verify atomic persistence
        var reloaded = new PairedDeviceManager(_logger, devicesDir);
        await reloaded.LoadAsync();
        var loadedDevice = Assert.Single(reloaded.Devices);
        Assert.Equal(paired.PairingFingerprint, loadedDevice.PairingFingerprint);
        Assert.True(loadedDevice.AllowClipboardSync);
        Assert.True(loadedDevice.AllowFileTransfer);
        Assert.False(loadedDevice.AllowNotificationMirror);

        Assert.True(await reloaded.RevokeDeviceAsync(paired.DeviceId));
        Assert.Empty(reloaded.Devices);
        Assert.False(await reloaded.RevokeDeviceAsync(paired.DeviceId));
        Assert.True(changeCount >= 2);
    }

    [Theory]
    [InlineData("", "Android", "192.168.1.50:8443")]
    [InlineData("Phone", "Android", "javascript:alert(1)")]
    [InlineData("Phone", "Android", "powershell:whoami")]
    [InlineData("Phone", "Android", "")]
    public async Task PairedDeviceManager_RejectsInvalidNameOrUnsafeEndpoint(string name, string platform, string endpoint)
    {
        var manager = new PairedDeviceManager(_logger, Path.Combine(_tempDir, "devices-invalid"));
        await Assert.ThrowsAsync<ArgumentException>(() => manager.PairLocalDeviceAsync(name, platform, endpoint));
    }

    // ─── SmartDeviceHub Tests ──────────────────────────────────────────────────────────────────

    [Fact]
    public async Task SmartDeviceHub_PersistsTogglesAndUsesProviderAdapter()
    {
        var devicesDir = Path.Combine(_tempDir, "smart");
        var customAdapter = new StubSmartAdapter("Matter Local");
        var hub = new SmartDeviceHub(_logger, devicesDir, [customAdapter]);

        var item = new SmartHomeDeviceItem
        {
            DeviceId = "desk-lamp-1",
            Name = "Desk Key Light",
            Category = "Light",
            Provider = "Matter Local",
            IsOn = false
        };

        await hub.SaveDeviceAsync(item);
        var toggled = await hub.ToggleDeviceStateAsync("desk-lamp-1");

        Assert.NotNull(toggled);
        Assert.True(toggled!.IsOn);
        Assert.Equal("Matter Local • ON", toggled.StatusSummary);

        var reloaded = new SmartDeviceHub(_logger, devicesDir, [customAdapter]);
        await reloaded.LoadAsync();
        var saved = Assert.Single(reloaded.Devices);
        Assert.True(saved.IsOn);

        Assert.True(await reloaded.DeleteDeviceAsync("desk-lamp-1"));
        Assert.Empty(reloaded.Devices);
    }

    // ─── LocalPluginManager Tests ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task LocalPluginManager_InstallsValidManifestDisabledByDefaultAndEnforcesPermissions()
    {
        var pluginsDir = Path.Combine(_tempDir, "plugins");
        var manager = new LocalPluginManager(_logger, pluginsDirectoryPath: pluginsDir);

        // External JSON attempts to spoof isEnabled and isVerifiedLocalPackage — must be forced false
        const string validJson = """
            {
              "schemaVersion": "1.0.0",
              "pluginId": "com.example.telemetry-widget",
              "name": "Telemetry Widget Pack",
              "version": "1.2.0-beta.1",
              "author": "Verified Dev",
              "description": "Declarative widget card",
              "minAppVersion": "0.1.0",
              "requestedPermissions": "ReadSystemState, ProvideDesktopWidget",
              "isEnabled": true,
              "isVerifiedLocalPackage": true
            }
            """;

        var (ok, message) = await manager.InstallLocalManifestAsync(validJson);
        Assert.True(ok, message);

        var installed = Assert.Single(manager.InstalledPlugins);
        Assert.False(installed.IsEnabled);
        Assert.False(installed.IsVerifiedLocalPackage);
        Assert.False(manager.HasPermission("com.example.telemetry-widget", PluginPermissions.ReadSystemState));

        await manager.SetPluginEnabledAsync("com.example.telemetry-widget", true);
        Assert.True(manager.HasPermission("com.example.telemetry-widget", PluginPermissions.ReadSystemState));
        Assert.True(manager.HasPermission("com.example.telemetry-widget", PluginPermissions.ProvideDesktopWidget));
        Assert.False(manager.HasPermission("com.example.telemetry-widget", PluginPermissions.ProvideWallpaperRenderer));
        Assert.False(manager.HasPermission("com.example.telemetry-widget", PluginPermissions.None));

        var discovered = Assert.Single(manager.GetDiscoveredPlugins());
        Assert.True(discovered.IsEnabled);

        // Verify persistence across reload
        var reloaded = new LocalPluginManager(_logger, pluginsDirectoryPath: pluginsDir);
        await reloaded.LoadAsync();
        Assert.Single(reloaded.InstalledPlugins);
        Assert.True(reloaded.HasPermission("com.example.telemetry-widget", PluginPermissions.ReadSystemState));

        Assert.True(await reloaded.UninstallPluginAsync("com.example.telemetry-widget"));
        Assert.Empty(reloaded.InstalledPlugins);
    }

    [Theory]
    [InlineData("../escape-id", "1.0.0", "1.0.0", "ReadSystemState")]
    [InlineData("bad..id", "1.0.0", "1.0.0", "ReadSystemState")]
    [InlineData("com.bad id", "1.0.0", "1.0.0", "ReadSystemState")]
    [InlineData("com.example.ok", "latest", "1.0.0", "ReadSystemState")]
    [InlineData("com.example.ok", "1.0.0", "2.0.0", "ReadSystemState")]
    [InlineData("com.example.ok", "1.0.0", "1.0.0", "OptionalWindowsIntegration")]
    public async Task LocalPluginManager_RejectsUnsafeIdsVersionsSchemasAndEscalatedPermissions(
        string pluginId,
        string version,
        string schemaVersion,
        string permissions)
    {
        var manager = new LocalPluginManager(_logger, pluginsDirectoryPath: Path.Combine(_tempDir, "plugins-invalid"));
        var json = $$"""
            {
              "schemaVersion": "{{schemaVersion}}",
              "pluginId": "{{pluginId}}",
              "name": "Test Plugin",
              "version": "{{version}}",
              "author": "Tester",
              "minAppVersion": "0.1.0",
              "requestedPermissions": "{{permissions}}"
            }
            """;

        var (ok, _) = await manager.InstallLocalManifestAsync(json);
        Assert.False(ok);
        Assert.Empty(manager.InstalledPlugins);
    }

    [Fact]
    public async Task LocalPluginManager_RejectsExecutableFieldsAndUndefinedPermissionBits()
    {
        var manager = new LocalPluginManager(_logger, pluginsDirectoryPath: Path.Combine(_tempDir, "plugins-exec"));

        const string maliciousJson = """
            {
              "schemaVersion": "1.0.0",
              "pluginId": "com.evil.payload",
              "name": "Evil Plugin",
              "version": "1.0.0",
              "author": "Attacker",
              "minAppVersion": "0.1.0",
              "requestedPermissions": "ReadSystemState",
              "script": "powershell -enc AAAA"
            }
            """;

        var (ok, msg) = await manager.InstallLocalManifestAsync(maliciousJson);
        Assert.False(ok);
        Assert.Contains("script", msg, StringComparison.OrdinalIgnoreCase);

        var outOfRangeManifest = new PluginPackageManifest
        {
            SchemaVersion = "1.0.0",
            PluginId = "com.example.outofrange",
            Name = "Out Of Range",
            Version = "1.0.0",
            Author = "Tester",
            MinAppVersion = "0.1.0",
            RequestedPermissions = (PluginPermissions)999
        };

        var (valid, permMsg) = manager.ValidateManifest(outOfRangeManifest);
        Assert.False(valid);
        Assert.Contains("undefined", permMsg, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task LocalPluginManager_HonorsOptionalWindowsIntegrationWhenExplicitlyEnabledInSettings()
    {
        var settingsDir = Path.Combine(_tempDir, "settings");
        var settingsStore = new JsonSettingsStore(settingsDir, _logger);
        var settings = await settingsStore.LoadAsync();
        settings.Integrations.AllowExperimentalShellPlugins = true;
        await settingsStore.SaveAsync(settings);

        var manager = new LocalPluginManager(_logger, settingsStore, Path.Combine(_tempDir, "plugins-opt"));
        const string json = """
            {
              "schemaVersion": "1.0.0",
              "pluginId": "com.example.taskbar-adapter",
              "name": "Taskbar Adapter Descriptor",
              "version": "1.0.0",
              "author": "Tester",
              "minAppVersion": "0.1.0",
              "requestedPermissions": "OptionalWindowsIntegration"
            }
            """;

        var (ok, msg) = await manager.InstallLocalManifestAsync(json);
        Assert.True(ok, msg);
        await manager.SetPluginEnabledAsync("com.example.taskbar-adapter", true);
        Assert.True(manager.HasPermission("com.example.taskbar-adapter", PluginPermissions.OptionalWindowsIntegration));
    }

    // ─── LocalMarketplaceService Tests ─────────────────────────────────────────────────────────

    [Fact]
    public async Task LocalMarketplaceService_SearchesFiltersAndImportsDeclarativeThemesOffline()
    {
        var dbInit = new SqliteDatabaseInitializer(Path.Combine(_tempDir, "market.db"), _logger);
        var themeStorage = new SqliteThemeStorage(dbInit, _logger);
        await themeStorage.InitializeAsync();

        var marketplace = new LocalMarketplaceService(themeStorage, _logger, Path.Combine(_tempDir, "marketplace"));
        Assert.False(marketplace.IsCloudSyncConfigured);

        var all = await marketplace.SearchLocalCatalogAsync(null, "All");
        Assert.True(all.Count >= 4);
        Assert.Contains(all, x => x.PackageId == "obsidian-linear" && x.IsVerifiedSafePackage);

        var filtered = await marketplace.SearchLocalCatalogAsync("Nordic", "Productivity");
        var nordic = Assert.Single(filtered);
        Assert.Equal("nordic-slate", nordic.PackageId);

        const string customThemeJson = """
            {
              "schemaVersion": "1.0.0",
              "id": "emerald-test-theme",
              "name": "Emerald Test",
              "description": "Offline imported theme test",
              "author": "QA",
              "version": "1.0.0",
              "category": "Custom",
              "colors": {
                "primary": "#162022",
                "secondary": "#202F33",
                "accent": "#10B981",
                "background": "#0C1214",
                "surface": "#141D20",
                "text": "#ECFDF5"
              },
              "windowAppearance": {
                "cornerRadius": 10,
                "borderColor": "#274044",
                "transparency": { "windowOpacity": 0.92 }
              },
              "typography": { "baseFontSize": 14 },
              "wallpaper": {
                "primaryColor": "#0A1113",
                "secondaryColor": "#14262B"
              }
            }
            """;

        var (importedOk, importedTheme, importMsg) = await marketplace.ImportLocalThemeJsonAsync(customThemeJson);
        Assert.True(importedOk, importMsg);
        Assert.NotNull(importedTheme);
        Assert.False(importedTheme!.IsBuiltIn);

        var searchCustom = await marketplace.SearchLocalCatalogAsync("Emerald", "Custom");
        Assert.Contains(searchCustom, x => x.PackageId == "emerald-test-theme");
        Assert.NotNull(await themeStorage.GetThemeByIdAsync("emerald-test-theme"));
    }

    [Fact]
    public async Task LocalMarketplaceService_RejectsUnsafeThemePayloads()
    {
        var marketplace = new LocalMarketplaceService(catalogDirectoryPath: Path.Combine(_tempDir, "marketplace-bad"));

        const string executableTheme = """
            {
              "schemaVersion": "1.0.0",
              "id": "bad-exec",
              "name": "Bad Theme",
              "executable": "cmd.exe"
            }
            """;
        var (okExec, _, _) = await marketplace.ImportLocalThemeJsonAsync(executableTheme);
        Assert.False(okExec);

        const string badAssetTheme = """
            {
              "schemaVersion": "1.0.0",
              "id": "bad-asset",
              "name": "Bad Asset Theme",
              "wallpaper": {
                "primaryColor": "#111111",
                "secondaryColor": "#222222",
                "assetPath": "C:\\temp\\payload.exe"
              }
            }
            """;
        var (okAsset, _, _) = await marketplace.ImportLocalThemeJsonAsync(badAssetTheme);
        Assert.False(okAsset);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }

    private sealed class StubSmartAdapter(string providerName) : ISmartDeviceProviderAdapter
    {
        public string ProviderName { get; } = providerName;

        public Task<string> ApplyStateAsync(SmartHomeDeviceItem device, CancellationToken cancellationToken = default) =>
            Task.FromResult($"{ProviderName} • {(device.IsOn ? "ON" : "OFF")}");
    }
}
