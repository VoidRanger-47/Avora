using System.Collections.ObjectModel;
using System.Text.Json;
using WinPersonalization.App.Services;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.App.ViewModels;

public sealed class MyThemesViewModel : ObservableBase
{
    private static readonly JsonSerializerOptions PrettyJsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly IThemeEngine _themeEngine;
    private readonly IThemeStorage _themeStorage;
    private readonly NavigationService _navigationService;

    private ThemeManifest? _selectedTheme;
    private string _selectedManifestJson = string.Empty;
    private string _statusMessage = string.Empty;

    public MyThemesViewModel(
        IThemeEngine themeEngine,
        IThemeStorage themeStorage,
        NavigationService navigationService)
    {
        _themeEngine = themeEngine;
        _themeStorage = themeStorage;
        _navigationService = navigationService;
    }

    public ObservableCollection<ThemeManifest> Themes { get; } = [];

    public ThemeManifest? SelectedTheme
    {
        get => _selectedTheme;
        set
        {
            if (SetProperty(ref _selectedTheme, value))
            {
                SelectedManifestJson = value is null
                    ? string.Empty
                    : JsonSerializer.Serialize(value, PrettyJsonOptions);
                OnPropertyChanged(nameof(CanDeleteSelected));
            }
        }
    }

    public string SelectedManifestJson
    {
        get => _selectedManifestJson;
        private set => SetProperty(ref _selectedManifestJson, value);
    }

    public bool CanDeleteSelected => SelectedTheme is { IsBuiltIn: false };

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public async Task LoadAsync()
    {
        var all = await _themeEngine.GetAllThemesAsync();
        Themes.Clear();
        foreach (var item in all)
        {
            Themes.Add(item);
        }

        SelectedTheme = Themes.FirstOrDefault(t => t.Id == _themeEngine.ActiveTheme.Id) ?? Themes.FirstOrDefault();
    }

    public async Task SetSelectedAsActiveAsync()
    {
        if (SelectedTheme is null)
        {
            return;
        }

        await _themeEngine.SetActiveThemeAsync(SelectedTheme.Id);
        StatusMessage = $"'{SelectedTheme.Name}' is now the active workspace theme.";
    }

    public async Task DuplicateSelectedAsync()
    {
        if (SelectedTheme is null)
        {
            return;
        }

        var copy = SelectedTheme.Clone();
        copy.Id = $"custom-{Guid.NewGuid().ToString("N")[..8]}";
        copy.Name = $"{SelectedTheme.Name} (Copy)";
        copy.Author = "Local User";
        copy.IsBuiltIn = false;
        copy.CreatedUtc = DateTimeOffset.UtcNow;
        copy.ModifiedUtc = DateTimeOffset.UtcNow;

        await _themeStorage.SaveThemeAsync(copy);
        await LoadAsync();
        SelectedTheme = Themes.FirstOrDefault(t => t.Id == copy.Id);
        StatusMessage = $"Saved duplicate '{copy.Name}' to SQLite.";
    }

    public async Task DeleteSelectedAsync()
    {
        if (SelectedTheme is null || SelectedTheme.IsBuiltIn)
        {
            return;
        }

        var removedName = SelectedTheme.Name;
        if (await _themeStorage.DeleteThemeAsync(SelectedTheme.Id))
        {
            await LoadAsync();
            StatusMessage = $"Deleted custom theme '{removedName}'.";
        }
    }

    public void EditSelectedInStudio()
    {
        if (SelectedTheme is null)
        {
            return;
        }

        _themeEngine.LoadIntoPreview(SelectedTheme, recordHistory: false);
        _navigationService.NavigateTo("ThemeStudio");
    }
}
