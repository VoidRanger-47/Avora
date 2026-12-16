using System.Text.RegularExpressions;
using WinPersonalization.Core;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Engine;

public sealed partial class ThemeEngineService : IThemeEngine
{
    private readonly IThemeStorage _storage;
    private readonly ISettingsStore _settingsStore;
    private readonly IDiagnosticLogger _logger;
    private readonly PreviewHistoryStack _history = new(50);

    private ThemeManifest _activeTheme = new();
    private ThemeManifest _previewTheme = new();

    public ThemeEngineService(IThemeStorage storage, ISettingsStore settingsStore, IDiagnosticLogger logger)
    {
        _storage = storage;
        _settingsStore = settingsStore;
        _logger = logger;
    }

    public ThemeManifest ActiveTheme => _activeTheme;
    public ThemeManifest PreviewTheme => _previewTheme;
    public bool CanUndo => _history.CanUndo;
    public bool CanRedo => _history.CanRedo;

    public event EventHandler<ThemeManifest>? PreviewThemeChanged;
    public event EventHandler<ThemeManifest>? ActiveThemeChanged;

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await _storage.InitializeAsync(cancellationToken).ConfigureAwait(false);
        var settings = await _settingsStore.LoadAsync(cancellationToken).ConfigureAwait(false);
        var themes = await _storage.GetThemesAsync(cancellationToken).ConfigureAwait(false);

        var preferred = themes.FirstOrDefault(t => string.Equals(t.Id, settings.Personalization.ActiveThemeId, StringComparison.OrdinalIgnoreCase))
                        ?? themes.FirstOrDefault()
                        ?? new ThemeManifest { Id = "fallback-default", Name = "Default Dark" };

        _activeTheme = preferred.Clone();
        _previewTheme = preferred.Clone();
        _history.Clear();

        _logger.Info(nameof(ThemeEngineService), $"Initialized with active theme '{_activeTheme.Name}' ({_activeTheme.Id}).");
    }

    public Task<IReadOnlyList<ThemeManifest>> GetAllThemesAsync(CancellationToken cancellationToken = default) =>
        _storage.GetThemesAsync(cancellationToken);

    public async Task SetActiveThemeAsync(string themeId, CancellationToken cancellationToken = default)
    {
        var theme = await _storage.GetThemeByIdAsync(themeId, cancellationToken).ConfigureAwait(false);
        if (theme is null)
        {
            throw new KeyNotFoundException($"Theme '{themeId}' was not found in storage.");
        }

        var validation = ValidateManifest(theme);
        if (!validation.IsValid)
        {
            throw new InvalidOperationException($"Theme validation failed: {string.Join("; ", validation.Errors)}");
        }

        _activeTheme = theme.Clone();
        _previewTheme = theme.Clone();
        _history.Clear();

        var settings = await _settingsStore.LoadAsync(cancellationToken).ConfigureAwait(false);
        settings.Personalization.ActiveThemeId = _activeTheme.Id;
        await _settingsStore.SaveAsync(settings, cancellationToken).ConfigureAwait(false);
        await _storage.RecordAuditEntryAsync("ThemeEngine", $"Activated workspace theme '{_activeTheme.Name}'.", cancellationToken).ConfigureAwait(false);

        ActiveThemeChanged?.Invoke(this, _activeTheme.Clone());
        PreviewThemeChanged?.Invoke(this, _previewTheme.Clone());
    }

    public void LoadIntoPreview(ThemeManifest theme, bool recordHistory = true)
    {
        if (recordHistory)
        {
            _history.PushUndoState(_previewTheme);
        }

        _previewTheme = theme.Clone();
        PreviewThemeChanged?.Invoke(this, _previewTheme.Clone());
    }

    public void UpdatePreview(Action<ThemeManifest> mutator, bool recordHistory = true)
    {
        ArgumentNullException.ThrowIfNull(mutator);
        if (recordHistory)
        {
            _history.PushUndoState(_previewTheme);
        }

        var updated = _previewTheme.Clone();
        mutator(updated);
        updated.ModifiedUtc = DateTimeOffset.UtcNow;
        _previewTheme = updated;
        PreviewThemeChanged?.Invoke(this, _previewTheme.Clone());
    }

    public void ResetPreviewToActive()
    {
        _history.PushUndoState(_previewTheme);
        _previewTheme = _activeTheme.Clone();
        PreviewThemeChanged?.Invoke(this, _previewTheme.Clone());
    }

    public bool UndoPreview()
    {
        var previous = _history.Undo(_previewTheme);
        if (previous is null)
        {
            return false;
        }

        _previewTheme = previous;
        PreviewThemeChanged?.Invoke(this, _previewTheme.Clone());
        return true;
    }

    public bool RedoPreview()
    {
        var next = _history.Redo(_previewTheme);
        if (next is null)
        {
            return false;
        }

        _previewTheme = next;
        PreviewThemeChanged?.Invoke(this, _previewTheme.Clone());
        return true;
    }

    public ThemeValidationResult ValidateManifest(ThemeManifest manifest)
    {
        var errors = new List<string>();
        var warnings = new List<string>();

        if (string.IsNullOrWhiteSpace(manifest.Name))
        {
            errors.Add("Theme name is required.");
        }

        if (string.IsNullOrWhiteSpace(manifest.SchemaVersion))
        {
            errors.Add("SchemaVersion is required.");
        }
        else if (!manifest.SchemaVersion.StartsWith("1.", StringComparison.Ordinal))
        {
            errors.Add($"Unsupported SchemaVersion '{manifest.SchemaVersion}'. Expected 1.x.");
        }

        ValidateHex(manifest.Colors.Primary, "Colors.Primary", errors);
        ValidateHex(manifest.Colors.Secondary, "Colors.Secondary", errors);
        ValidateHex(manifest.Colors.Accent, "Colors.Accent", errors);
        ValidateHex(manifest.Colors.Background, "Colors.Background", errors);
        ValidateHex(manifest.Colors.Surface, "Colors.Surface", errors);
        ValidateHex(manifest.Colors.Text, "Colors.Text", errors);
        ValidateHex(manifest.WindowAppearance.BorderColor, "WindowAppearance.BorderColor", errors);
        ValidateHex(manifest.Wallpaper.PrimaryColor, "Wallpaper.PrimaryColor", errors);
        ValidateHex(manifest.Wallpaper.SecondaryColor, "Wallpaper.SecondaryColor", errors);

        if (manifest.WindowAppearance.CornerRadius is < 0 or > 24)
        {
            errors.Add("WindowAppearance.CornerRadius must be between 0 and 24.");
        }

        if (manifest.WindowAppearance.Transparency.WindowOpacity is < 0.2 or > 1.0)
        {
            errors.Add("Transparency.WindowOpacity must be between 0.2 and 1.0.");
        }

        if (manifest.Typography.BaseFontSize is < 10 or > 24)
        {
            errors.Add("Typography.BaseFontSize must be between 10 and 24.");
        }

        if (manifest.Compatibility.MinAppVersion != AppMetadata.AppVersion &&
            Version.TryParse(manifest.Compatibility.MinAppVersion, out var minVer) &&
            minVer > new Version(0, 1, 0))
        {
            warnings.Add($"Theme targets newer app version {manifest.Compatibility.MinAppVersion}.");
        }

        return new ThemeValidationResult(errors.Count == 0, errors, warnings);
    }

    public IReadOnlyList<CapabilityDescriptor> GetCapabilities() => CapabilityCatalog.GetAllCapabilities();

    private static void ValidateHex(string? hex, string fieldName, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(hex) || !HexColorRegex().IsMatch(hex))
        {
            errors.Add($"{fieldName} ('{hex}') must be a valid #RGB, #RRGGBB, or #AARRGGBB color.");
        }
    }

    [GeneratedRegex("^#([0-9A-Fa-f]{3}|[0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})$")]
    private static partial Regex HexColorRegex();
}
