using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using WinPersonalization.App.Helpers;
using WinPersonalization.App.ViewModels;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;
using WinPersonalization.Platform.Performance;

namespace WinPersonalization.App.Views;

public sealed partial class SettingsPage : Page
{
    private readonly SettingsViewModel _viewModel;
    private bool _isBinding;

    public SettingsPage()
    {
        _viewModel = App.Services.CreateSettingsViewModel();
        InitializeComponent();
        Loaded += async (_, _) => await InitializeAsync();
    }

    private async Task InitializeAsync()
    {
        await _viewModel.LoadAsync();
        BindAll();
    }

    private void BindAll()
    {
        _isBinding = true;
        try
        {
            var s = _viewModel.Settings;

            SelectComboByTag(AppThemeCombo, App.Services.AppearanceService.CurrentThemeMode.ToString());
            SelectComboByTag(BackdropCombo, s.General.WindowBackdrop.ToString());
            SelectComboByTag(LanguageCombo, s.General.LanguageCode);
            StartupToggle.IsOn = App.Services.ResolvePhaseService<IWindowsPersonalizationService>()?.IsStartupEnabled()
                                 ?? s.General.LaunchOnStartup;
            HighPriorityStartupToggle.IsOn = s.General.StartupHighPriority;
            NotificationsToggle.IsOn = s.General.EnableNotifications;
            TopShellBarsToggle.IsOn = App.Services.DesktopShell?.AreBarsVisible ?? s.DesktopShell.EnableTopShellBars;
            Use24HourClockToggle.IsOn = s.DesktopShell.Use24HourClock;

            DefaultThemeCombo.ItemsSource = _viewModel.AvailableThemes;
            DefaultThemeCombo.SelectedItem = _viewModel.AvailableThemes
                .FirstOrDefault(t => string.Equals(t.Id, s.Personalization.DefaultThemeId, StringComparison.OrdinalIgnoreCase))
                ?? _viewModel.AvailableThemes.FirstOrDefault();

            AutoRollbackToggle.IsOn = s.Personalization.CreateRollbackBeforeApply;
            ShowBadgesToggle.IsOn = s.Personalization.ShowCapabilityBadgesInPreview;

            SelectComboByTag(AnimationQualityCombo, s.Performance.AnimationQuality.ToString());
            PauseFullscreenToggle.IsOn = s.Performance.PauseAnimatedWallpapersWhenFullscreen;
            MinimizeBgToggle.IsOn = s.Performance.MinimizeBackgroundActivity;

            OsInspectionToggle.IsOn = s.Integrations.EnableReadOnlyOsInspection;
            LocalPipeToggle.IsOn = s.Integrations.EnableLocalActivityPipe;
            SignedPluginsToggle.IsOn = s.Integrations.RequireSignedPlugins;

            ReduceMotionToggle.IsOn = s.Accessibility.ReduceMotion;
            HighContrastFocusToggle.IsOn = s.Accessibility.HighContrastFocusBorders;
            TextScaleSlider.Value = Math.Clamp(s.Accessibility.TextScaleFactor, 0.90, 1.30);

            var notifAdapter = App.Services.ResolvePhaseService<IOsNotificationFeedProvider>();
            var fpsProvider = App.Services.ResolvePhaseService<IFpsTelemetryProvider>();
            var hotkeys = App.Services.ResolvePhaseService<IGlobalHotkeyService>();
            var hkLabels = hotkeys?.Bindings.Where(b => b.IsRegistered).Select(b => b.DisplayShortcut).ToList() ?? [];
            AdapterDiagnosticsText.Text =
                $"Notifications: {notifAdapter?.AccessStatus ?? "Unavailable"}  •  " +
                $"FPS Adapter: {(fpsProvider?.IsAvailable == true ? "Ready" : "Unavailable (Optional PresentMon)")}  •  " +
                $"Global Hotkeys: {(hkLabels.Count > 0 ? string.Join(", ", hkLabels) : "Window-scoped Ctrl+K")}";

            CapabilityMatrixList.ItemsSource = _viewModel.IntegrationCapabilities;
            MemoryTelemetryText.Text = _viewModel.MemoryDiagnostics;
            DatabaseTelemetryText.Text = _viewModel.DatabaseDiagnostics;
            ConfigPathText.Text = $"Config: {_viewModel.ConfigFilePath}";

            AboutTitleText.Text = $"{_viewModel.AppDisplayName} • Version {_viewModel.AppVersion}";
            AboutPlaceholderText.Text = _viewModel.PlaceholderNotice;
            AboutRuntimeText.Text = _viewModel.Environment is { } env
                ? $"Runtime: .NET 8 • WinUI 3 • {env.OsDisplayName} Build {env.BuildNumber} ({env.DisplayVersion})"
                : "Runtime: .NET 8 • WinUI 3";

            StatusBannerText.Text = _viewModel.StatusMessage;
        }
        finally
        {
            _isBinding = false;
        }
    }

    private static void SelectComboByTag(ComboBox combo, string tag)
    {
        foreach (var item in combo.Items.OfType<ComboBoxItem>())
        {
            if (string.Equals(item.Tag as string, tag, StringComparison.OrdinalIgnoreCase))
            {
                combo.SelectedItem = item;
                return;
            }
        }

        if (combo.Items.Count > 0)
        {
            combo.SelectedIndex = 0;
        }
    }

    private async void AppThemeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _isBinding || AppThemeCombo.SelectedItem is not ComboBoxItem { Tag: string raw }) return;
        if (Enum.TryParse<AppThemeMode>(raw, out var mode))
        {
            _viewModel.Settings.General.ApplicationTheme = mode;
            await _viewModel.SaveChangesAsync(reapplyAppearance: true);
            StatusBannerText.Text = _viewModel.StatusMessage;
        }
    }

    private async void BackdropCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _isBinding || BackdropCombo.SelectedItem is not ComboBoxItem { Tag: string raw }) return;
        if (Enum.TryParse<AppBackdropKind>(raw, out var backdrop))
        {
            _viewModel.Settings.General.WindowBackdrop = backdrop;
            await _viewModel.SaveChangesAsync(reapplyAppearance: true);
            StatusBannerText.Text = _viewModel.StatusMessage;
        }
    }

    private async void LanguageCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _isBinding || LanguageCombo.SelectedItem is not ComboBoxItem { Tag: string lang }) return;
        _viewModel.Settings.General.LanguageCode = lang;
        await _viewModel.SaveChangesAsync();
        StatusBannerText.Text = _viewModel.StatusMessage;
    }

    private async void GeneralToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isBinding) return;
        if (ReferenceEquals(sender, StartupToggle) || ReferenceEquals(sender, HighPriorityStartupToggle))
        {
            _viewModel.Settings.General.LaunchOnStartup = StartupToggle.IsOn;
            _viewModel.Settings.General.StartupHighPriority = HighPriorityStartupToggle.IsOn;
            if (StartupToggle.IsOn || ReferenceEquals(sender, StartupToggle))
            {
                _ = _viewModel.ApplyStartupRegistration(StartupToggle.IsOn, HighPriorityStartupToggle.IsOn);
            }
            else
            {
                _ = _viewModel.ApplyProcessPriority(HighPriorityStartupToggle.IsOn);
            }
        }
        _viewModel.Settings.General.EnableNotifications = NotificationsToggle.IsOn;
        await _viewModel.SaveChangesAsync();
        StatusBannerText.Text = _viewModel.StatusMessage;
    }

    private async void ShellToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isBinding) return;
        _viewModel.Settings.DesktopShell.Use24HourClock = Use24HourClockToggle.IsOn;
        _viewModel.Settings.DesktopShell.EnableTopShellBars = TopShellBarsToggle.IsOn;
        _viewModel.Settings.DesktopShell.ShowOnAppLaunch = TopShellBarsToggle.IsOn;
        await _viewModel.SaveChangesAsync();
        if (App.Services.DesktopShell is not null && ReferenceEquals(sender, TopShellBarsToggle))
        {
            await App.Services.DesktopShell.SetTopShellBarsVisibleAsync(TopShellBarsToggle.IsOn);
        }
        StatusBannerText.Text = _viewModel.StatusMessage;
    }

    private async void DefaultThemeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _isBinding || DefaultThemeCombo.SelectedItem is not ThemeManifest theme) return;
        _viewModel.Settings.Personalization.DefaultThemeId = theme.Id;
        await _viewModel.SaveChangesAsync();
        StatusBannerText.Text = _viewModel.StatusMessage;
    }

    private async void PersonalizationToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isBinding) return;
        _viewModel.Settings.Personalization.CreateRollbackBeforeApply = AutoRollbackToggle.IsOn;
        _viewModel.Settings.Personalization.ShowCapabilityBadgesInPreview = ShowBadgesToggle.IsOn;
        await _viewModel.SaveChangesAsync();
        StatusBannerText.Text = _viewModel.StatusMessage;
    }

    private async void AnimationQualityCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _isBinding || AnimationQualityCombo.SelectedItem is not ComboBoxItem { Tag: string raw }) return;
        if (Enum.TryParse<AnimationQualityLevel>(raw, out var quality))
        {
            _viewModel.Settings.Performance.AnimationQuality = quality;
            await _viewModel.SaveChangesAsync();
            StatusBannerText.Text = _viewModel.StatusMessage;
        }
    }

    private async void PerformanceToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isBinding) return;
        _viewModel.Settings.Performance.PauseAnimatedWallpapersWhenFullscreen = PauseFullscreenToggle.IsOn;
        _viewModel.Settings.Performance.MinimizeBackgroundActivity = MinimizeBgToggle.IsOn;
        await _viewModel.SaveChangesAsync();
        StatusBannerText.Text = _viewModel.StatusMessage;
    }

    private async void IntegrationsToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isBinding) return;
        _viewModel.Settings.Integrations.EnableReadOnlyOsInspection = OsInspectionToggle.IsOn;
        _viewModel.Settings.Integrations.EnableLocalActivityPipe = LocalPipeToggle.IsOn;
        _viewModel.Settings.Integrations.RequireSignedPlugins = SignedPluginsToggle.IsOn;
        await _viewModel.SaveChangesAsync();
        StatusBannerText.Text = _viewModel.StatusMessage;
    }

    private async void AccessibilityToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isBinding) return;
        _viewModel.Settings.Accessibility.ReduceMotion = ReduceMotionToggle.IsOn;
        _viewModel.Settings.Accessibility.HighContrastFocusBorders = HighContrastFocusToggle.IsOn;
        await _viewModel.SaveChangesAsync();
        _ = AccessibilityAuditHelper.ApplyAndAuditTree(XamlRoot?.Content as FrameworkElement ?? this, _viewModel.Settings.Accessibility);
        StatusBannerText.Text = _viewModel.StatusMessage;
    }

    private async void TextScaleSlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (!IsLoaded || _isBinding) return;
        _viewModel.Settings.Accessibility.TextScaleFactor = Math.Round(e.NewValue, 2);
        await _viewModel.SaveChangesAsync();
        _ = AccessibilityAuditHelper.ApplyAndAuditTree(XamlRoot?.Content as FrameworkElement ?? this, _viewModel.Settings.Accessibility);
        StatusBannerText.Text = _viewModel.StatusMessage;
    }

    private async void RollbackOs_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.RollbackLastOsSnapshotAsync();
        StatusBannerText.Text = _viewModel.StatusMessage;
    }

    private async void RestoreOsDefaults_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.RestoreWindowsDefaultsAsync();
        StatusBannerText.Text = _viewModel.StatusMessage;
    }

    private async void VerifyUpdateManifest_Click(object sender, RoutedEventArgs e)
    {
        var updater = App.Services.ResolvePhaseService<ILocalUpdateService>();
        if (updater is null)
        {
            UpdateCheckResultText.Text = "ILocalUpdateService unavailable.";
            return;
        }

        var path = UpdateManifestPathBox.Text?.Trim();
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            UpdateCheckResultText.Text = "Provide a valid local release-manifest.json path first.";
            return;
        }

        var manifestJson = await File.ReadAllTextAsync(path);
        var siblingAsset = Path.Combine(Path.GetDirectoryName(path) ?? ".", "WinPersonalization-win-x64.zip");
        var check = await updater.EvaluateLocalManifestAsync(manifestJson, File.Exists(siblingAsset) ? siblingAsset : null);
        UpdateCheckResultText.Text = check.Summary;
    }

    private async void TrimMemoryNow_Click(object sender, RoutedEventArgs e)
    {
        ProcessMemoryOptimizer.TrimWorkingSet(includeGcCollect: true, compactLargeObjectHeap: true, force: true);
        await _viewModel.RefreshDiagnosticsAsync();
        MemoryTelemetryText.Text = _viewModel.MemoryDiagnostics;
        DatabaseTelemetryText.Text = _viewModel.DatabaseDiagnostics;
        StatusBannerText.Text = $"Memory trimmed • {_viewModel.MemoryDiagnostics}";
    }

    private async void RefreshTelemetry_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.RefreshDiagnosticsAsync();
        MemoryTelemetryText.Text = _viewModel.MemoryDiagnostics;
        DatabaseTelemetryText.Text = _viewModel.DatabaseDiagnostics;
    }

    private async void ExportConfig_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.ExportConfigurationSnapshotAsync();
        StatusBannerText.Text = _viewModel.StatusMessage;
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e) => _viewModel.OpenDataFolderInExplorer();

    private async void ResetSettings_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.ResetSettingsToDefaultsAsync();
        BindAll();
    }
}
