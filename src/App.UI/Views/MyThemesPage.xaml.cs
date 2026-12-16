using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinPersonalization.App.ViewModels;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.App.Views;

public sealed partial class MyThemesPage : Page
{
    private readonly MyThemesViewModel _viewModel;
    private bool _isBinding;

    public MyThemesPage()
    {
        _viewModel = App.Services.CreateMyThemesViewModel();
        InitializeComponent();
        Loaded += async (_, _) => await RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        await _viewModel.LoadAsync();
        BindList();
    }

    private void BindList()
    {
        _isBinding = true;
        try
        {
            ThemesListView.ItemsSource = _viewModel.Themes;
            ThemesListView.SelectedItem = _viewModel.SelectedTheme;
        }
        finally
        {
            _isBinding = false;
        }

        UpdateSelectedDetails();
    }

    private void UpdateSelectedDetails()
    {
        var theme = _viewModel.SelectedTheme;
        if (theme is null)
        {
            return;
        }

        SelectedThemeTitle.Text = theme.Name;
        SelectedThemeMeta.Text = $"{theme.Author} • Schema v{theme.SchemaVersion} • {(theme.IsBuiltIn ? "Built-in Starter" : "Custom Saved")}";
        DeleteThemeButton.IsEnabled = _viewModel.CanDeleteSelected;

        ThemePreviewControl.PreviewTheme = theme;
        ThemePreviewControl.RefreshVisuals();
        JsonManifestTextBox.Text = _viewModel.SelectedManifestJson;
        StatusText.Text = _viewModel.StatusMessage;
    }

    private void ThemesListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _isBinding || ThemesListView.SelectedItem is not ThemeManifest selected)
        {
            return;
        }

        _viewModel.SelectedTheme = selected;
        UpdateSelectedDetails();
    }

    private async void ActivateButton_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.SetSelectedAsActiveAsync();
        StatusText.Text = _viewModel.StatusMessage;
    }

    private async void ApplyToWindowsButton_Click(object sender, RoutedEventArgs e)
    {
        var theme = _viewModel.SelectedTheme;
        var personalization = App.Services.ResolvePhaseService<IWindowsPersonalizationService>();
        if (theme is null || personalization is null)
        {
            StatusText.Text = "Select a theme to apply to Windows.";
            return;
        }

        var settings = await App.Services.SettingsStore.LoadAsync();
        var result = await personalization.ApplyThemeToWindowsAsync(
            theme,
            new WindowsApplyOptions { CreateRollbackSnapshot = settings.Personalization.CreateRollbackBeforeApply });
        StatusText.Text = result.Summary;
    }

    private async void RollbackOsButton_Click(object sender, RoutedEventArgs e)
    {
        var personalization = App.Services.ResolvePhaseService<IWindowsPersonalizationService>();
        if (personalization is null) return;
        var result = await personalization.RollbackLastSnapshotAsync();
        StatusText.Text = result.Summary;
    }

    private void EditStudioButton_Click(object sender, RoutedEventArgs e) => _viewModel.EditSelectedInStudio();

    private async void DuplicateButton_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.DuplicateSelectedAsync();
        BindList();
    }

    private async void DeleteButton_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.DeleteSelectedAsync();
        BindList();
    }
}
