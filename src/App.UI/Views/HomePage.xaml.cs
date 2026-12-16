using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using WinPersonalization.App.Helpers;
using WinPersonalization.App.ViewModels;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.App.Views;

public sealed partial class HomePage : Page
{
    private readonly HomeViewModel _viewModel;
    private IDesktopModeEngine? _modeEngine;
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
        _modeEngine = App.Services.ResolvePhaseService<IDesktopModeEngine>();
        if (_modeEngine is not null)
        {
            _modeEngine.ActiveModeChanged += OnActiveModeChanged;
        }

        await InitializePageAsync();
    }

    private void OnPageUnloaded(object sender, RoutedEventArgs e)
    {
        App.Services.DynamicIslandService.VisibilityChanged -= OnIslandVisibilityChanged;
        if (_modeEngine is not null)
        {
            _modeEngine.ActiveModeChanged -= OnActiveModeChanged;
        }
    }

    private void OnIslandVisibilityChanged(object? sender, bool visible) =>
        DispatcherQueue.TryEnqueue(UpdateIslandButtonLabel);

    private void OnActiveModeChanged(object? sender, DesktopModeProfile? mode) =>
        DispatcherQueue.TryEnqueue(UpdateActiveModeBadge);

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

        CapabilityToggleSwitch.IsOn = _viewModel.ShowCapabilityBadges;
        UpdateIslandButtonLabel();
        UpdateActiveModeBadge();
        UpdatePreviewBindings();

        if (_viewModel.Environment is { } env)
        {
            EnvOsText.Text = $"{env.OsDisplayName} ({env.DisplayVersion} • Build {env.BuildNumber})";
            EnvThemeModeText.Text = $"Apps: {(env.AppsUseLightTheme ? "Light" : "Dark")} | System: {(env.SystemUsesLightTheme ? "Light" : "Dark")}";
            EnvAccentText.Text = env.SystemAccentHex;
            EnvAccentSwatch.Background = new SolidColorBrush(
                ColorConversionHelper.ParseHexColor(env.SystemAccentHex, Color.FromArgb(255, 165, 87, 4)));
            EnvWallpaperText.Text = string.IsNullOrWhiteSpace(env.CurrentWallpaperPath)
                ? "None / Solid background"
                : Path.GetFileName(env.CurrentWallpaperPath);
        }

        StatusFooterText.Text = _viewModel.StatusMessage;
    }

    private void UpdatePreviewBindings()
    {
        ActiveThemeTitleText.Text = _viewModel.ActiveTheme.Name;
        ActiveThemeCategoryText.Text = _viewModel.ActiveTheme.Category;
        ActiveThemeDescText.Text = _viewModel.ActiveTheme.Description;

        HomePreviewControl.ShowCapabilityBadges = _viewModel.ShowCapabilityBadges;
        HomePreviewControl.PreviewTheme = _viewModel.ActiveTheme;
        HomePreviewControl.RefreshVisuals();
        StatusFooterText.Text = _viewModel.StatusMessage;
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

    private void CapabilityToggleSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isBindingList)
        {
            return;
        }

        _viewModel.ShowCapabilityBadges = CapabilityToggleSwitch.IsOn;
        UpdatePreviewBindings();
    }

    private async void SetDarkMode_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.SetShellThemeModeAsync(AppThemeMode.Dark);
        StatusFooterText.Text = _viewModel.StatusMessage;
    }

    private async void SetLightMode_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.SetShellThemeModeAsync(AppThemeMode.Light);
        StatusFooterText.Text = _viewModel.StatusMessage;
    }

    private async void SetSystemMode_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.SetShellThemeModeAsync(AppThemeMode.System);
        StatusFooterText.Text = _viewModel.StatusMessage;
    }

    private void QuickAccent_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string accentHex })
        {
            _viewModel.PreviewAccentOverride(accentHex);
            UpdatePreviewBindings();
        }
    }

    private void OpenStudioButton_Click(object sender, RoutedEventArgs e) => _viewModel.OpenInThemeStudio();
    private void OpenSettingsButton_Click(object sender, RoutedEventArgs e) => _viewModel.OpenSettings();
    private void ViewAllThemes_Click(object sender, RoutedEventArgs e) => App.Services.NavigationService.NavigateTo("MyThemes");

    private void QuickJump_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tag })
        {
            App.Services.NavigationService.NavigateTo(tag);
        }
    }

    private void UpdateActiveModeBadge()
    {
        var activeMode = _modeEngine?.ActiveMode;
        HomeActiveModeText.Text = activeMode is null ? "Mode: Custom / Standard" : $"Mode: {activeMode.Name}";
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
