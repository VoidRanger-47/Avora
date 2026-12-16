using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinPersonalization.App.ViewModels;
using WinPersonalization.Core.Models;

namespace WinPersonalization.App.Views;

public sealed partial class HomePage : Page
{
    private readonly HomeViewModel _viewModel;
    private bool _isBindingList;

    public HomePage()
    {
        _viewModel = App.Services.CreateHomeViewModel();
        InitializeComponent();
        Loaded += OnPageLoaded;
        Unloaded += OnPageUnloaded;
    }

    private async void OnPageLoaded(object sender, RoutedEventArgs e)
    {
        App.Services.DynamicIslandService.VisibilityChanged += OnIslandVisibilityChanged;
        await InitializePageAsync();
    }

    private void OnPageUnloaded(object sender, RoutedEventArgs e)
    {
        App.Services.DynamicIslandService.VisibilityChanged -= OnIslandVisibilityChanged;
    }

    private void OnIslandVisibilityChanged(object? sender, bool visible) =>
        DispatcherQueue.TryEnqueue(UpdateIslandButtonLabel);

    private async Task InitializePageAsync()
    {
        await _viewModel.LoadAsync();
        BindView();
    }

    private void BindView()
    {
        _isBindingList = true;
        try
        {
            StarterThemesList.ItemsSource = _viewModel.StarterThemes;
            StarterThemesList.SelectedItem = _viewModel.StarterThemes
                .FirstOrDefault(t => t.Id == _viewModel.ActiveTheme.Id);
        }
        finally
        {
            _isBindingList = false;
        }

        UpdateIslandButtonLabel();
        UpdatePreviewBindings();
    }

    private void UpdatePreviewBindings()
    {
        ActiveThemeTitleText.Text = _viewModel.ActiveTheme.Name;
        ActiveThemeCategoryText.Text = _viewModel.ActiveTheme.Category;

        HomePreviewControl.ShowCapabilityBadges = false;
        HomePreviewControl.PreviewTheme = _viewModel.ActiveTheme;
        HomePreviewControl.RefreshVisuals();
    }

    private async void StarterThemesList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isBindingList || StarterThemesList.SelectedItem is not ThemeManifest selected)
        {
            return;
        }

        await _viewModel.ActivateThemeAsync(selected.Id);
        UpdatePreviewBindings();
    }

    private async void SetDarkMode_Click(object sender, RoutedEventArgs e) =>
        await _viewModel.SetShellThemeModeAsync(AppThemeMode.Dark);

    private async void SetLightMode_Click(object sender, RoutedEventArgs e) =>
        await _viewModel.SetShellThemeModeAsync(AppThemeMode.Light);

    private async void SetSystemMode_Click(object sender, RoutedEventArgs e) =>
        await _viewModel.SetShellThemeModeAsync(AppThemeMode.System);

    private void QuickAccent_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string accentHex })
        {
            _viewModel.PreviewAccentOverride(accentHex);
            UpdatePreviewBindings();
        }
    }

    private void OpenStudioButton_Click(object sender, RoutedEventArgs e) => _viewModel.OpenInThemeStudio();
    private void ViewAllThemes_Click(object sender, RoutedEventArgs e) => App.Services.NavigationService.NavigateTo("MyThemes");

    private void QuickJump_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tag })
        {
            App.Services.NavigationService.NavigateTo(tag);
        }
    }

    private async void ToggleDynamicIsland_Click(object sender, RoutedEventArgs e)
    {
        var next = !App.Services.DynamicIslandService.IsIslandVisible;
        await App.Services.DynamicIslandService.SetIslandVisibleAsync(next);
        UpdateIslandButtonLabel();
    }

    private void UpdateIslandButtonLabel()
    {
        HomeIslandToggleButton.Content = App.Services.DynamicIslandService.IsIslandVisible
            ? "Hide Dynamic Island"
            : "Show Dynamic Island";
    }
}
