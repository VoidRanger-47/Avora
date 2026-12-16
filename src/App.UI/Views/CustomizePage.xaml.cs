using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinPersonalization.Core.Models;

namespace WinPersonalization.App.Views;

public sealed partial class CustomizePage : Page
{
    private IReadOnlyList<ThemeManifest> _themes = [];
    private IReadOnlyList<DynamicIslandPreset> _islandPresets = [];
    private ThemeManifest? _currentComposed;
    private bool _isBinding;

    public CustomizePage()
    {
        InitializeComponent();
        Loaded += async (_, _) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        _isBinding = true;
        try
        {
            _themes = await App.Services.ThemeEngine.GetAllThemesAsync();
            _islandPresets = await App.Services.DynamicIslandService.GetPresetsAsync();

            foreach (var combo in new[] { ColorsSourceCombo, TypographySourceCombo, WindowSourceCombo, WallpaperSourceCombo, WidgetsSourceCombo })
            {
                combo.ItemsSource = _themes;
                if (_themes.Count > 0) combo.SelectedIndex = 0;
            }

            IslandPresetCombo.ItemsSource = _islandPresets;
            IslandPresetCombo.SelectedItem = _islandPresets.FirstOrDefault(p => p.Id == App.Services.DynamicIslandService.ActivePreset.Id)
                                             ?? _islandPresets.FirstOrDefault();
        }
        finally
        {
            _isBinding = false;
        }

        RecomputePreview();
    }

    private void RecomputePreview()
    {
        if (ColorsSourceCombo.SelectedItem is not ThemeManifest colorsSrc) return;

        var overrides = new Dictionary<ThemeComponentFlags, ThemeManifest>
        {
            [ThemeComponentFlags.Colors] = colorsSrc
        };

        if (TypographySourceCombo.SelectedItem is ThemeManifest typoSrc) overrides[ThemeComponentFlags.Typography] = typoSrc;
        if (WindowSourceCombo.SelectedItem is ThemeManifest winSrc) overrides[ThemeComponentFlags.WindowAppearance] = winSrc;
        if (WallpaperSourceCombo.SelectedItem is ThemeManifest wallSrc) overrides[ThemeComponentFlags.Wallpaper] = wallSrc;
        if (WidgetsSourceCombo.SelectedItem is ThemeManifest widSrc) overrides[ThemeComponentFlags.Widgets] = widSrc;

        var composed = App.Services.ThemeComposer.ComposeProfileTheme(colorsSrc, overrides);
        composed.Name = string.IsNullOrWhiteSpace(ComposedNameBox.Text) ? "Custom Mixed Theme" : ComposedNameBox.Text.Trim();
        _currentComposed = composed;

        var dep = App.Services.ThemeComposer.EvaluateDependencies(composed);
        DependencyNoteText.Text = string.Join(" ", dep.Notes);

        ComposedPreviewControl.PreviewTheme = composed;
        ComposedPreviewControl.RefreshVisuals();
    }

    private void SourceCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _isBinding) return;
        RecomputePreview();
    }

    private void IslandPresetCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _isBinding) return;
        if (IslandPresetCombo.SelectedItem is DynamicIslandPreset preset)
        {
            App.Services.DynamicIslandService.LoadPresetIntoPreview(preset);
            StatusText.Text = $"Paired Dynamic Island preset '{preset.Name}'.";
        }
    }

    private async void SaveComposed_Click(object sender, RoutedEventArgs e)
    {
        RecomputePreview();
        if (_currentComposed is null) return;

        await App.Services.ThemeStorage.SaveThemeAsync(_currentComposed);
        await App.Services.ThemeEngine.SetActiveThemeAsync(_currentComposed.Id);

        if (IslandPresetCombo.SelectedItem is DynamicIslandPreset preset)
        {
            await App.Services.DynamicIslandService.ApplyAndSavePresetAsync(preset.Clone());
        }

        StatusText.Text = $"Saved & activated composed theme '{_currentComposed.Name}' in SQLite.";
    }
}
