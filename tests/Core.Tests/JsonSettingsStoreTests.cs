using WinPersonalization.Core.Models;
using WinPersonalization.Storage.Configuration;
using WinPersonalization.Storage.Logging;
using Xunit;

namespace Core.Tests;

public sealed class JsonSettingsStoreTests : IDisposable
{
    private readonly string _tempDir;
    private readonly JsonSettingsStore _store;

    public JsonSettingsStoreTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"wp-cfg-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        var logger = new FileDiagnosticLogger(Path.Combine(_tempDir, "logs"));
        _store = new JsonSettingsStore(_tempDir, logger);
    }

    [Fact]
    public async Task SaveAndLoad_PersistsSettingsAndRecoversFromBackup()
    {
        var initial = await _store.LoadAsync();
        initial.General.ApplicationTheme = AppThemeMode.Light;
        initial.General.WindowBackdrop = AppBackdropKind.Acrylic;
        await _store.SaveAsync(initial);

        // Save a second time so .bak holds the valid Light/Acrylic state
        initial.General.EnableNotifications = false;
        await _store.SaveAsync(initial);

        // Corrupt primary config.json
        await File.WriteAllTextAsync(_store.SettingsFilePath, "{ broken json");

        var recovered = await _store.LoadAsync();
        Assert.Equal(AppThemeMode.Light, recovered.General.ApplicationTheme);
        Assert.Equal(AppBackdropKind.Acrylic, recovered.General.WindowBackdrop);
    }

    [Fact]
    public async Task ExportAndReset_CreatesExportFileAndRestoresDefaults()
    {
        var settings = await _store.LoadAsync();
        settings.General.ApplicationTheme = AppThemeMode.Light;
        await _store.SaveAsync(settings);

        var exportPath = Path.Combine(_tempDir, "backups", "exported.json");
        await _store.ExportConfigurationAsync(exportPath);
        Assert.True(File.Exists(exportPath));

        var reset = await _store.ResetToDefaultsAsync();
        Assert.Equal(AppThemeMode.Dark, reset.General.ApplicationTheme);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
