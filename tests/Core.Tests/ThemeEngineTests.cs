using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;
using WinPersonalization.Engine;
using WinPersonalization.Storage.Configuration;
using WinPersonalization.Storage.Logging;
using WinPersonalization.Storage.Sqlite;
using Xunit;

namespace Core.Tests;

public sealed class ThemeEngineTests : IDisposable
{
    private readonly string _tempDir;
    private readonly ThemeEngineService _engine;

    public ThemeEngineTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"wp-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        var logger = new FileDiagnosticLogger(Path.Combine(_tempDir, "logs"));
        var settingsStore = new JsonSettingsStore(_tempDir, logger);
        var dbInit = new SqliteDatabaseInitializer(Path.Combine(_tempDir, "test.db"), logger);
        var storage = new SqliteThemeStorage(dbInit, logger);
        _engine = new ThemeEngineService(storage, settingsStore, logger);
    }

    [Fact]
    public async Task InitializeAsync_SeedsStarterThemesAndSetsActive()
    {
        await _engine.InitializeAsync();
        var all = await _engine.GetAllThemesAsync();

        Assert.True(all.Count >= 4);
        Assert.Equal("obsidian-linear", _engine.ActiveTheme.Id);
        Assert.Equal(_engine.ActiveTheme.Id, _engine.PreviewTheme.Id);
    }

    [Fact]
    public async Task PreviewUndoRedo_RestoresPreviousAndNextStates()
    {
        await _engine.InitializeAsync();
        var originalAccent = _engine.PreviewTheme.Colors.Accent;

        _engine.UpdatePreview(t => t.Colors.Accent = "#10B981");
        Assert.Equal("#10B981", _engine.PreviewTheme.Colors.Accent);
        Assert.True(_engine.CanUndo);

        _engine.UpdatePreview(t => t.WindowAppearance.CornerRadius = 18);
        Assert.Equal(18, _engine.PreviewTheme.WindowAppearance.CornerRadius);

        Assert.True(_engine.UndoPreview());
        Assert.Equal(10, _engine.PreviewTheme.WindowAppearance.CornerRadius);
        Assert.True(_engine.CanRedo);

        Assert.True(_engine.RedoPreview());
        Assert.Equal(18, _engine.PreviewTheme.WindowAppearance.CornerRadius);

        _engine.ResetPreviewToActive();
        Assert.Equal(originalAccent, _engine.PreviewTheme.Colors.Accent);
    }

    [Fact]
    public void ValidateManifest_RejectsInvalidHexAndOutOfRangeValues()
    {
        var invalid = new ThemeManifest
        {
            Name = "",
            SchemaVersion = "2.0.0",
            Colors = new ThemeColorPalette { Accent = "not-a-hex" },
            WindowAppearance = new WindowAppearanceSettings
            {
                CornerRadius = 40,
                Transparency = new TransparencySettings { WindowOpacity = 0.05 }
            }
        };

        var result = _engine.ValidateManifest(invalid);
        Assert.False(result.IsValid);
        Assert.True(result.Errors.Count >= 4);
    }

    [Fact]
    public void CapabilityCatalog_SeparatesRealAndSimulatedTiers()
    {
        var capabilities = _engine.GetCapabilities();
        Assert.Contains(capabilities, c => c.Tier == IntegrationTier.OfficialApi);
        Assert.Contains(capabilities, c => c.Tier == IntegrationTier.RegistryShell);
        Assert.Contains(capabilities, c => c.Tier == IntegrationTier.SimulatedOnly);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
