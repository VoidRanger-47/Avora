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
        ActualThemeChanged += (_, _) => UpdateModeSegmentHighlight();
    }

    private async void OnPageLoaded(object sender, RoutedEventArgs e)
    {
        App.Services.DynamicIslandService.VisibilityChanged += OnIslandVisibilityChanged;
        App.Services.AppearanceService.IslandStyleApplied += OnIslandStyleApplied;
        await InitializePageAsync();
    }

    private void OnPageUnloaded(object sender, RoutedEventArgs e)
    {
        App.Services.DynamicIslandService.VisibilityChanged -= OnIslandVisibilityChanged;
        App.Services.AppearanceService.IslandStyleApplied -= OnIslandStyleApplied;
    }

    private void OnIslandStyleApplied(object? sender, string label) =>
        DispatcherQueue.TryEnqueue(() =>
        {
            UpdateModeSegmentHighlight();
            UpdatePreviewBindings();
        });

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
        var isl = AvoraIslandLite.IslandSettings.Load();
        var drapeo = AvoraIslandLite.DrapeoStyleSpec.Get(isl.Look);
        var minPal = AvoraIslandLite.ThemePalette.Get(isl.Theme);
        var preview = _viewModel.ActiveTheme.Clone();

        static string Hex(System.Drawing.Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

        if (drapeo is not null)
        {
            preview.Id = drapeo.Look == AvoraIslandLite.DrapeoLook.LiquidGlass ? "look-glass-dark" : $"look-{drapeo.Look.ToString().ToLowerInvariant()}-dark";
            preview.Name = drapeo.Name;
            preview.Category = "Studio Look";
            preview.PreferredMode = ThemeModePreference.Dark;
            preview.WindowAppearance.BackdropStyle = drapeo.Look == AvoraIslandLite.DrapeoLook.LiquidGlass
                ? BackdropStyle.Acrylic
                : (drapeo.Look == AvoraIslandLite.DrapeoLook.Windows11 ? BackdropStyle.Mica : BackdropStyle.Solid);
            preview.Colors.Background = Hex(drapeo.OuterBg);
            preview.Colors.Surface = Hex(drapeo.OuterBg);
            preview.Colors.Primary = Hex(drapeo.CardBg);
            preview.Colors.Secondary = Hex(drapeo.CardBg);
            preview.Colors.Accent = Hex(drapeo.GlassRim ? drapeo.Accent2 : drapeo.Accent);
            preview.Colors.Text = Hex(drapeo.TextPrimary);
            preview.WindowAppearance.BorderColor = Hex(drapeo.Border);
            preview.WindowAppearance.CornerRadius = (int)Math.Round(drapeo.CardRadius);
            preview.Wallpaper.PrimaryColor = Hex(drapeo.OuterBg);
            preview.Wallpaper.SecondaryColor = Hex(drapeo.CardBg);
            preview.Wallpaper.AccentGlowColor = Hex(drapeo.Accent);
            ActiveThemeTitleText.Text = drapeo.Name;
            ActiveThemeCategoryText.Text = "STUDIO LOOK";
        }
        else
        {
            preview.Name = minPal.Name;
            preview.Category = minPal.IsLight ? "Minimal Light" : "Minimal";
            preview.PreferredMode = minPal.IsLight ? ThemeModePreference.Light : ThemeModePreference.Dark;
            preview.Colors.Background = Hex(minPal.BottomBg);
            preview.Colors.Surface = Hex(minPal.TopBg);
            preview.Colors.Primary = Hex(minPal.CardBg);
            preview.Colors.Secondary = Hex(minPal.CardBg);
            preview.Colors.Accent = Hex(minPal.Accent);
            preview.Colors.Text = Hex(minPal.TextPrimary);
            preview.WindowAppearance.BorderColor = Hex(minPal.CardBg);
            preview.WindowAppearance.CornerRadius = 12;
            preview.Wallpaper.PrimaryColor = Hex(minPal.BottomBg);
            preview.Wallpaper.SecondaryColor = Hex(minPal.TopBg);
            preview.Wallpaper.AccentGlowColor = Hex(minPal.Accent);
            ActiveThemeTitleText.Text = minPal.Name;
            ActiveThemeCategoryText.Text = minPal.IsLight ? "MINIMAL LIGHT" : "MINIMAL";
        }

        HomePreviewControl.ShowCapabilityBadges = false;
        HomePreviewControl.PreviewTheme = preview;
        HomePreviewControl.RefreshVisuals();
    }

    private Microsoft.UI.Xaml.Media.Brush ResolveThemeBrush(string key) =>
        Helpers.ThemeResourceHelper.ResolveBrush(this, key);

    private void UpdateModeSegmentHighlight()
    {
        var current = App.Services.AppearanceService.CurrentThemeMode;
        var activeBg = ResolveThemeBrush("StudioPrimaryButtonBgBrush");
        var activeFg = ResolveThemeBrush("StudioPrimaryButtonFgBrush");
        var idleBg = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent);
        var idleFg = ResolveThemeBrush("StudioTextSecondaryBrush");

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

    private void HomeRootStack_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var narrow = e.NewSize.Width > 0 && e.NewSize.Width < 840;
        var minimal = e.NewSize.Width > 0 && e.NewSize.Width < 544;
        var compactStage = e.NewSize.Width > 0 && e.NewSize.Width < 500;
        HomeRootStack.Padding = minimal
            ? new Thickness(20, 46, 20, 32)
            : (narrow ? new Thickness(20, 18, 20, 32) : new Thickness(36, 26, 36, 44));
        if (ActiveLookCategoryBadge is not null)
        {
            ActiveLookCategoryBadge.Visibility = compactStage ? Visibility.Collapsed : Visibility.Visible;
        }
        if (LiveStageEyebrow is not null)
        {
            LiveStageEyebrow.Visibility = compactStage ? Visibility.Collapsed : Visibility.Visible;
        }

        if (narrow)
        {
            Grid.SetRow(HeroActionsPanel, 1);
            Grid.SetColumn(HeroActionsPanel, 0);
            HeroActionsPanel.HorizontalAlignment = HorizontalAlignment.Left;
            HeroActionsPanel.Margin = new Thickness(0, 14, 0, 0);

            BottomLeftColDef.Width = new GridLength(1, GridUnitType.Star);
            BottomRightColDef.Width = new GridLength(0);
            Grid.SetRow(AppearanceColumnStack, 1);
            Grid.SetColumn(AppearanceColumnStack, 0);
            AppearanceColumnStack.Margin = new Thickness(0, 26, 0, 0);
        }
        else
        {
            Grid.SetRow(HeroActionsPanel, 0);
            Grid.SetColumn(HeroActionsPanel, 1);
            HeroActionsPanel.HorizontalAlignment = HorizontalAlignment.Right;
            HeroActionsPanel.Margin = new Thickness(0);

            BottomLeftColDef.Width = new GridLength(1.25, GridUnitType.Star);
            BottomRightColDef.Width = new GridLength(1, GridUnitType.Star);
            Grid.SetRow(AppearanceColumnStack, 0);
            Grid.SetColumn(AppearanceColumnStack, 1);
            AppearanceColumnStack.Margin = new Thickness(0);
        }
    }
}
