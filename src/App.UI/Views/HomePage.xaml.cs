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
            var featured = new List<ThemeManifest>();
            var active = _viewModel.StarterThemes.FirstOrDefault(t => t.Id == _viewModel.ActiveTheme.Id);
            if (active is not null)
            {
                featured.Add(active);
            }
            foreach (var theme in _viewModel.StarterThemes)
            {
                if (featured.Count >= 5) break;
                if (featured.All(t => t.Id != theme.Id))
                {
                    featured.Add(theme);
                }
            }

            StarterThemesList.ItemsSource = featured;
            StarterThemesList.SelectedItem = active ?? featured.FirstOrDefault();
        }
        finally
        {
            _isBindingList = false;
        }

        UpdateIslandButtonLabel();
        UpdateModeSegmentHighlight();
        UpdatePreviewBindings();
    }

    private void UpdatePreviewBindings()
    {
        ActiveThemeTitleText.Text = _viewModel.ActiveTheme.Name;
        ActiveThemeCategoryText.Text = (_viewModel.ActiveTheme.Category ?? "Look").ToUpperInvariant();

        HomePreviewControl.ShowCapabilityBadges = false;
        HomePreviewControl.PreviewTheme = _viewModel.ActiveTheme;
        HomePreviewControl.RefreshVisuals();
    }

    private void UpdateModeSegmentHighlight()
    {
        var current = App.Services.AppearanceService.CurrentThemeMode;
        var activeBg = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["StudioPrimaryButtonBgBrush"];
        var activeFg = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["StudioPrimaryButtonFgBrush"];
        var idleBg = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent);
        var idleFg = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["StudioTextSecondaryBrush"];

        void StyleBtn(Button btn, bool selected)
        {
            btn.Background = selected ? activeBg : idleBg;
            btn.Foreground = selected ? activeFg : idleFg;
            btn.FontWeight = selected ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal;
        }

        StyleBtn(DarkModeButton, current == AppThemeMode.Dark);
        StyleBtn(LightModeButton, current == AppThemeMode.Light);
        StyleBtn(SystemModeButton, current == AppThemeMode.System);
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

    private async void SetDarkMode_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.SetShellThemeModeAsync(AppThemeMode.Dark);
        UpdateModeSegmentHighlight();
    }

    private async void SetLightMode_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.SetShellThemeModeAsync(AppThemeMode.Light);
        UpdateModeSegmentHighlight();
    }

    private async void SetSystemMode_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.SetShellThemeModeAsync(AppThemeMode.System);
        UpdateModeSegmentHighlight();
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
