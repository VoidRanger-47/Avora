using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.App.ViewModels;

public sealed class ThemeStudioViewModel : ObservableBase
{
    private readonly IThemeEngine _themeEngine;
    private readonly IThemeStorage _themeStorage;
    private readonly ISettingsStore _settingsStore;

    private ThemeManifest _previewTheme = new();
    private string _selectedCategory = "Colours";
    private bool _showCapabilityBadges = true;
    private string _validationSummary = "Valid Theme Schema v1.0.0";
    private string _statusMessage = string.Empty;

    public ThemeStudioViewModel(
        IThemeEngine themeEngine,
        IThemeStorage themeStorage,
        ISettingsStore settingsStore)
    {
        _themeEngine = themeEngine;
        _themeStorage = themeStorage;
        _settingsStore = settingsStore;
    }

    public ThemeManifest PreviewTheme
    {
        get => _previewTheme;
        private set => SetProperty(ref _previewTheme, value);
    }

    public string SelectedCategory
    {
        get => _selectedCategory;
        set => SetProperty(ref _selectedCategory, value);
    }

    public bool ShowCapabilityBadges
    {
        get => _showCapabilityBadges;
        set => SetProperty(ref _showCapabilityBadges, value);
    }

    public string ValidationSummary
    {
        get => _validationSummary;
        private set => SetProperty(ref _validationSummary, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public bool CanUndo => _themeEngine.CanUndo;
    public bool CanRedo => _themeEngine.CanRedo;

    public async Task LoadAsync()
    {
        var settings = await _settingsStore.LoadAsync();
        ShowCapabilityBadges = settings.Personalization.ShowCapabilityBadgesInPreview;
        SyncFromEngine();
    }

    public void UpdatePreview(Action<ThemeManifest> mutator)
    {
        _themeEngine.UpdatePreview(mutator);
        SyncFromEngine();
    }

    public void Undo()
    {
        if (_themeEngine.UndoPreview())
        {
            SyncFromEngine();
            StatusMessage = "Reverted last preview change.";
        }
    }

    public void Redo()
    {
        if (_themeEngine.RedoPreview())
        {
            SyncFromEngine();
            StatusMessage = "Reapplied preview change.";
        }
    }

    public void ResetToActive()
    {
        _themeEngine.ResetPreviewToActive();
        SyncFromEngine();
        StatusMessage = "Reset preview to active theme.";
    }

    public async Task SavePreviewCopyAsync()
    {
        var validation = _themeEngine.ValidateManifest(_themeEngine.PreviewTheme);
        if (!validation.IsValid)
        {
            StatusMessage = $"Validation failed: {string.Join(" ", validation.Errors)}";
            return;
        }

        var copy = _themeEngine.PreviewTheme.Clone();
        copy.Id = $"studio-{Guid.NewGuid().ToString("N")[..8]}";
        copy.Name = copy.Name.EndsWith("(Studio)", StringComparison.Ordinal) ? copy.Name : $"{copy.Name} (Studio)";
        copy.Author = "Theme Studio";
        copy.IsBuiltIn = false;
        copy.CreatedUtc = DateTimeOffset.UtcNow;
        copy.ModifiedUtc = DateTimeOffset.UtcNow;

        await _themeStorage.SaveThemeAsync(copy);
        await _themeEngine.SetActiveThemeAsync(copy.Id);
        SyncFromEngine();
        StatusMessage = $"Saved & activated '{copy.Name}' in SQLite.";
    }

    private void SyncFromEngine()
    {
        PreviewTheme = _themeEngine.PreviewTheme.Clone();
        var validation = _themeEngine.ValidateManifest(PreviewTheme);
        ValidationSummary = validation.IsValid
            ? $"Schema v{PreviewTheme.SchemaVersion} Valid"
            : $"Invalid: {validation.Errors[0]}";
        OnPropertyChanged(nameof(CanUndo));
        OnPropertyChanged(nameof(CanRedo));
    }
}
