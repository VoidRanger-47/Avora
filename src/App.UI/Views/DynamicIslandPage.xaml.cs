using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinPersonalization.App.ViewModels;
using WinPersonalization.Core.Models;

namespace WinPersonalization.App.Views;

public sealed partial class DynamicIslandPage : Page
{
    private readonly DynamicIslandViewModel _viewModel;
    private bool _isBinding;

    public DynamicIslandPage()
    {
        _viewModel = App.Services.CreateDynamicIslandViewModel();
        InitializeComponent();
        Loaded += OnPageLoaded;
        Unloaded += OnPageUnloaded;
    }

    private async void OnPageLoaded(object sender, RoutedEventArgs e)
    {
        App.Services.DynamicIslandService.VisibilityChanged += OnLiveVisibilityChanged;
        await InitializeAsync();
    }

    private void OnPageUnloaded(object sender, RoutedEventArgs e)
    {
        App.Services.DynamicIslandService.VisibilityChanged -= OnLiveVisibilityChanged;
    }

    private void OnLiveVisibilityChanged(object? sender, bool visible)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            _isBinding = true;
            try
            {
                LiveIslandToggle.IsOn = visible;
                StatusFooterText.Text = visible ? "Floating Dynamic Island is visible." : "Floating Dynamic Island is hidden.";
            }
            finally
            {
                _isBinding = false;
            }
        });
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
            PresetsCombo.ItemsSource = _viewModel.Presets;
            PresetsCombo.SelectedItem = _viewModel.Presets.FirstOrDefault(p => p.Id == _viewModel.PreviewPreset.Id)
                                        ?? _viewModel.Presets.FirstOrDefault();

            MonitorCombo.ItemsSource = _viewModel.MonitorLabels;
            if (_viewModel.MonitorLabels.Count > 0)
            {
                MonitorCombo.SelectedIndex = Math.Clamp(_viewModel.PreviewPreset.Config.MonitorIndex, 0, _viewModel.MonitorLabels.Count - 1);
            }

            LiveIslandToggle.IsOn = _viewModel.IsLiveIslandVisible;
            PreviewExpandedSwitch.IsOn = _viewModel.PreviewExpanded;

            var cfg = _viewModel.PreviewPreset.Config;
            SelectComboByContent(VisualStyleCombo, cfg.VisualStyle.ToString());
            SelectComboByContent(AnchorCombo, cfg.Anchor.ToString());
            SelectComboByContent(SpeedCombo, cfg.ExpansionSpeed.ToString());

            CompactWidthSlider.Value = cfg.CompactWidth;
            ExpandedWidthSlider.Value = cfg.ExpandedWidth;
            CompactHeightSlider.Value = cfg.CompactHeight;
            ExpandedHeightSlider.Value = cfg.ExpandedHeight;
            CornerRadiusSlider.Value = cfg.CornerRadius;
            OffsetYSlider.Value = cfg.OffsetY;

            FollowThemeToggle.IsOn = cfg.FollowActiveTheme;
            OpacitySlider.Value = cfg.Opacity;
            FontSizeSlider.Value = cfg.FontSize;
            CustomBgBox.Text = cfg.BackgroundHex;
            CustomAccentBox.Text = cfg.AccentHex;
            CustomBgBox.IsEnabled = !cfg.FollowActiveTheme;
            CustomAccentBox.IsEnabled = !cfg.FollowActiveTheme;

            AutoCollapseSlider.Value = cfg.AutoCollapseSeconds;
            AlwaysOnTopToggle.IsOn = cfg.AlwaysOnTop;
            ExpandOnHoverToggle.IsOn = cfg.ExpandOnHover;
            AutoHideIdleToggle.IsOn = cfg.AutoHideWhenIdle;
            SuppressFullscreenToggle.IsOn = cfg.SuppressInFullscreen;
            PrivacyRedactToggle.IsOn = cfg.PrivacyRedactInNotifications;
            ExcludedAppsBox.Text = string.Join(", ", cfg.ExcludedProcessNames);

            var currentTheme = App.Services.ThemeEngine.ActiveTheme;
            LookPolaritySwitch.IsOn = FloatingShell.ShellThemePalette.Resolve(currentTheme).IsLight;

            ModulesItemsControl.ItemsSource = _viewModel.ModuleHealthList;
            ShortcutsItemsControl.ItemsSource = _viewModel.Shortcuts;
            DeveloperJsonBox.Text = _viewModel.DeveloperJsonInput;

            RefreshPreviewOnly();
        }
        finally
        {
            _isBinding = false;
        }
    }

    private void RefreshPreviewOnly()
    {
        StudioIslandPreview.Config = _viewModel.EffectiveConfig;
        StudioIslandPreview.PreviewExpanded = _viewModel.PreviewExpanded;
        StudioIslandPreview.RefreshVisuals();
        StatusFooterText.Text = _viewModel.StatusMessage;
    }

    private static void SelectComboByContent(ComboBox combo, string target)
    {
        foreach (var item in combo.Items.OfType<ComboBoxItem>())
        {
            if (string.Equals(item.Content as string, target, StringComparison.OrdinalIgnoreCase))
            {
                combo.SelectedItem = item;
                return;
            }
        }

        if (combo.Items.Count > 0) combo.SelectedIndex = 0;
    }

    private async void LiveIslandToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isBinding) return;
        await _viewModel.SetLiveVisibleAsync(LiveIslandToggle.IsOn);
        StatusFooterText.Text = _viewModel.StatusMessage;
    }

    private void ToggleLiveExpand_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.ToggleLiveExpanded();
        StatusFooterText.Text = _viewModel.StatusMessage;
    }

    private void PreviewExpandedSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isBinding) return;
        _viewModel.PreviewExpanded = PreviewExpandedSwitch.IsOn;
        RefreshPreviewOnly();
    }

    private void PresetsCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _isBinding || PresetsCombo.SelectedItem is not DynamicIslandPreset preset) return;
        _viewModel.SelectPreset(preset);
        BindAll();
    }

    private async void SaveCopy_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.SavePresetCopyAsync();
        BindAll();
    }

    private async void ApplyPreset_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.ApplyCurrentPresetAsync();
        RefreshPreviewOnly();
    }

    private async void ExportPreset_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.ExportPresetJsonAsync();
        StatusFooterText.Text = _viewModel.StatusMessage;
    }

    private void VisualStyleCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _isBinding || VisualStyleCombo.SelectedItem is not ComboBoxItem { Content: string raw }) return;
        if (Enum.TryParse<IslandVisualStyle>(raw, out var style))
        {
            _viewModel.UpdateConfig(c => c.VisualStyle = style);
            RefreshPreviewOnly();
        }
    }

    private void AnchorCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _isBinding || AnchorCombo.SelectedItem is not ComboBoxItem { Content: string raw }) return;
        if (Enum.TryParse<IslandAnchorPosition>(raw, out var anchor))
        {
            _viewModel.UpdateConfig(c => c.Anchor = anchor);
            RefreshPreviewOnly();
        }
    }

    private void MonitorCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _isBinding || MonitorCombo.SelectedIndex < 0) return;
        var idx = MonitorCombo.SelectedIndex;
        _viewModel.UpdateConfig(c => c.MonitorIndex = idx);
        RefreshPreviewOnly();
    }

    private void GeometrySlider_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (!IsLoaded || _isBinding) return;
        _viewModel.UpdateConfig(c =>
        {
            c.CompactWidth = CompactWidthSlider.Value;
            c.ExpandedWidth = ExpandedWidthSlider.Value;
            c.CompactHeight = CompactHeightSlider.Value;
            c.ExpandedHeight = ExpandedHeightSlider.Value;
            c.CornerRadius = CornerRadiusSlider.Value;
            c.OffsetY = OffsetYSlider.Value;
        });
        RefreshPreviewOnly();
    }

    private void AppearanceToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isBinding) return;
        var follow = FollowThemeToggle.IsOn;
        CustomBgBox.IsEnabled = !follow;
        CustomAccentBox.IsEnabled = !follow;
        _viewModel.UpdateConfig(c => c.FollowActiveTheme = follow);
        RefreshPreviewOnly();
    }

    private void AppearanceSlider_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (!IsLoaded || _isBinding) return;
        _viewModel.UpdateConfig(c =>
        {
            c.Opacity = OpacitySlider.Value;
            c.FontSize = FontSizeSlider.Value;
        });
        RefreshPreviewOnly();
    }

    private void CustomColorBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isBinding) return;
        _viewModel.UpdateConfig(c =>
        {
            if (!string.IsNullOrWhiteSpace(CustomBgBox.Text)) c.BackgroundHex = CustomBgBox.Text.Trim();
            if (!string.IsNullOrWhiteSpace(CustomAccentBox.Text)) c.AccentHex = CustomAccentBox.Text.Trim();
        });
        RefreshPreviewOnly();
    }

    private void SpeedCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _isBinding || SpeedCombo.SelectedItem is not ComboBoxItem { Content: string raw }) return;
        if (Enum.TryParse<IslandExpansionSpeed>(raw, out var speed))
        {
            _viewModel.UpdateConfig(c => c.ExpansionSpeed = speed);
            RefreshPreviewOnly();
        }
    }

    private void BehaviorSlider_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (!IsLoaded || _isBinding) return;
        _viewModel.UpdateConfig(c => c.AutoCollapseSeconds = (int)AutoCollapseSlider.Value);
    }

    private void BehaviorToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isBinding) return;
        _viewModel.UpdateConfig(c =>
        {
            c.AlwaysOnTop = AlwaysOnTopToggle.IsOn;
            c.ExpandOnHover = ExpandOnHoverToggle.IsOn;
            c.AutoHideWhenIdle = AutoHideIdleToggle.IsOn;
            c.SuppressInFullscreen = SuppressFullscreenToggle.IsOn;
            c.PrivacyRedactInNotifications = PrivacyRedactToggle.IsOn;
        });
    }

    private void ExcludedAppsBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isBinding) return;
        var list = ExcludedAppsBox.Text
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();
        _viewModel.UpdateConfig(c => c.ExcludedProcessNames = list);
    }

    private void ModuleToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isBinding || sender is not ToggleSwitch { Tag: IslandModuleId moduleId } toggle) return;
        _viewModel.UpdateConfig(c =>
        {
            var entry = c.Modules.FirstOrDefault(m => m.ModuleId == moduleId);
            if (entry is not null)
            {
                entry.IsEnabled = toggle.IsOn;
            }
        });

        if (moduleId == IslandModuleId.LockKeys)
        {
            App.Services.DynamicIslandService.OsdMonitor.EnableLockKeyOsd = toggle.IsOn;
        }
        else if (moduleId == IslandModuleId.VolumeBrightnessOsd)
        {
            App.Services.DynamicIslandService.OsdMonitor.EnableVolumeOsd = toggle.IsOn;
        }
    }

    private async void LookStylePreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tag } || !Enum.TryParse<ShellStylePreset>(tag, out var preset))
        {
            return;
        }

        if (App.Services.DesktopShell is not null)
        {
            await App.Services.DesktopShell.ApplyLookStyleAsync(
                preset,
                lightMode: LookPolaritySwitch.IsOn,
                applyGeneratedWallpaper: ApplyStyleWallpaperCheck.IsChecked == true);
            RefreshPreviewOnly();
            StatusFooterText.Text = $"Applied Look Style '{preset}' across shell, Dynamic Island, and popups.";
        }
    }

    private async void LookPolaritySwitch_Toggled(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isBinding || App.Services.DesktopShell is null) return;
        var currentPreset = FloatingShell.ShellThemePalette.DetectPreset(App.Services.ThemeEngine.ActiveTheme);
        await App.Services.DesktopShell.ApplyLookStyleAsync(
            currentPreset,
            lightMode: LookPolaritySwitch.IsOn,
            applyGeneratedWallpaper: ApplyStyleWallpaperCheck.IsChecked == true);
        RefreshPreviewOnly();
    }

    private async void AddShortcut_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.AddShortcutAsync(ShortcutLabelBox.Text, ShortcutTargetBox.Text);
        ShortcutLabelBox.Text = string.Empty;
        ShortcutTargetBox.Text = string.Empty;
        StatusFooterText.Text = _viewModel.StatusMessage;
    }

    private async void DeleteShortcut_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string id })
        {
            await _viewModel.DeleteShortcutAsync(id);
            StatusFooterText.Text = _viewModel.StatusMessage;
        }
    }

    private void SimDownload_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.PublishPresetSampleActivity(ActivityKind.Download);
        StatusFooterText.Text = _viewModel.StatusMessage;
    }

    private void SimTransfer_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.PublishPresetSampleActivity(ActivityKind.FileTransfer);
        StatusFooterText.Text = _viewModel.StatusMessage;
    }

    private void SimInstall_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.PublishPresetSampleActivity(ActivityKind.Installation);
        StatusFooterText.Text = _viewModel.StatusMessage;
    }

    private void SimAlert_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.PublishPresetSampleActivity(ActivityKind.Notification);
        StatusFooterText.Text = _viewModel.StatusMessage;
    }

    private void PublishJsonActivity_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.SubmitDeveloperJson(DeveloperJsonBox.Text);
        StatusFooterText.Text = _viewModel.StatusMessage;
    }
}
