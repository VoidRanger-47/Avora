using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using WinPersonalization.App.Helpers;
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
        App.Services.AppearanceService.IslandStyleApplied += OnIslandStyleApplied;
        if (App.Services.DesktopShell is not null)
        {
            App.Services.DesktopShell.ModuleVisibilityChanged += OnModuleVisibilityChanged;
        }
        await InitializeAsync();
    }

    private void OnPageUnloaded(object sender, RoutedEventArgs e)
    {
        App.Services.DynamicIslandService.VisibilityChanged -= OnLiveVisibilityChanged;
        App.Services.AppearanceService.IslandStyleApplied -= OnIslandStyleApplied;
        if (App.Services.DesktopShell is not null)
        {
            App.Services.DesktopShell.ModuleVisibilityChanged -= OnModuleVisibilityChanged;
        }
    }

    private void OnIslandStyleApplied(object? sender, string label)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            var prev = _isBinding;
            _isBinding = true;
            try
            {
                var s = AvoraIslandLite.IslandSettings.Load();
                SelectComboByTagOrContent(DrapeoLookCombo, s.Look.ToString());
                SelectComboByContent(MinimalThemeCombo, s.Theme.ToString());
                StatusFooterText.Text = $"Island & Studio Hub synced: {label}.";
            }
            finally
            {
                _isBinding = prev;
            }
        });
    }

    private void OnModuleVisibilityChanged(object? sender, EventArgs e)
    {
        DispatcherQueue.TryEnqueue(SyncModuleToggles);
    }

    private void SyncModuleToggles()
    {
        var shell = App.Services.DesktopShell;
        var prev = _isBinding;
        _isBinding = true;
        try
        {
            LiveIslandToggle.IsOn = _viewModel.IsLiveIslandVisible;
            if (App.Services.DynamicIslandService is Services.DynamicIslandService svc)
            {
                ClassicGlassSwitchBtn.Content = svc.IsUsingClassicGlass ? "Use Lite Main" : "Classic Glass";
            }
            if (shell is not null)
            {
                LeftModuleToggle.IsOn = shell.IsLeftModuleVisible;
                RightModuleToggle.IsOn = shell.IsRightModuleVisible;
                var allOn = _viewModel.IsLiveIslandVisible && shell.IsLeftModuleVisible && shell.IsRightModuleVisible;
                ToggleAllModulesBtn.Content = allOn ? "Hide All" : "Show All";
            }
        }
        finally
        {
            _isBinding = prev;
        }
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
            if (App.Services.DynamicIslandService is Services.DynamicIslandService svc)
            {
                ClassicGlassSwitchBtn.Content = svc.IsUsingClassicGlass ? "Use Lite Main" : "Classic Glass";
            }
            if (App.Services.DesktopShell is { } shell)
            {
                LeftModuleToggle.IsOn = shell.IsLeftModuleVisible;
                RightModuleToggle.IsOn = shell.IsRightModuleVisible;
                var allOn = _viewModel.IsLiveIslandVisible && shell.IsLeftModuleVisible && shell.IsRightModuleVisible;
                ToggleAllModulesBtn.Content = allOn ? "Hide All" : "Show All";
            }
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
            OffsetXSlider.Value = cfg.OffsetX;
            OffsetYSlider.Value = cfg.OffsetY;

            FollowThemeToggle.IsOn = cfg.FollowActiveTheme;
            OpacitySlider.Value = cfg.Opacity;
            FontSizeSlider.Value = cfg.FontSize;
            SyncColorInputs(cfg);

            SelectComboByContent(OrbSlotCombo, cfg.OrbSlot.ToString());
            SelectComboByContent(ArtGlyphSlotCombo, cfg.ArtGlyphSlot.ToString());
            SelectComboByContent(TitleClockSlotCombo, cfg.TitleClockSlot.ToString());
            SelectComboByContent(DateBadgeSlotCombo, cfg.DateBadgeSlot.ToString());
            SelectComboByContent(VisualizerSlotCombo, cfg.VisualizerSlot.ToString());
            TabBarTopToggle.IsOn = cfg.ExpandedTabBarTop;

            AutoCollapseSlider.Value = cfg.AutoCollapseSeconds;
            AlwaysOnTopToggle.IsOn = cfg.AlwaysOnTop;
            ExpandOnHoverToggle.IsOn = cfg.ExpandOnHover;
            AutoHideIdleToggle.IsOn = cfg.AutoHideWhenIdle;
            SuppressFullscreenToggle.IsOn = cfg.SuppressInFullscreen;
            PrivacyRedactToggle.IsOn = cfg.PrivacyRedactInNotifications;
            ExcludedAppsBox.Text = string.Join(", ", cfg.ExcludedProcessNames);

            LoadLiteTaskbarSettings();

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

    private void SyncColorInputs(DynamicIslandConfig cfg)
    {
        var eff = _viewModel.EffectiveConfig;
        CustomBgBox.Text = cfg.FollowActiveTheme ? eff.BackgroundHex : cfg.BackgroundHex;
        CustomBorderBox.Text = cfg.FollowActiveTheme ? eff.BorderHex : cfg.BorderHex;
        CustomAccentBox.Text = cfg.FollowActiveTheme ? eff.AccentHex : cfg.AccentHex;
        CustomTextBox.Text = cfg.FollowActiveTheme ? eff.TextHex : cfg.TextHex;
        CustomSubTextBox.Text = cfg.FollowActiveTheme ? eff.SecondaryTextHex : cfg.SecondaryTextHex;
        CustomIconBox.Text = cfg.FollowActiveTheme ? eff.IconHex : cfg.IconHex;

        SwatchBgPreview.Fill = new SolidColorBrush(ColorConversionHelper.ParseHexColor(CustomBgBox.Text, Color.FromArgb(255, 6, 6, 8)));
        SwatchBorderPreview.Fill = new SolidColorBrush(ColorConversionHelper.ParseHexColor(CustomBorderBox.Text, Color.FromArgb(255, 46, 46, 54)));
        SwatchAccentPreview.Fill = new SolidColorBrush(ColorConversionHelper.ParseHexColor(CustomAccentBox.Text, Color.FromArgb(255, 215, 25, 32)));
        SwatchTextPreview.Fill = new SolidColorBrush(ColorConversionHelper.ParseHexColor(CustomTextBox.Text, Color.FromArgb(255, 246, 246, 248)));
        SwatchSubTextPreview.Fill = new SolidColorBrush(ColorConversionHelper.ParseHexColor(CustomSubTextBox.Text, Color.FromArgb(255, 164, 164, 174)));
        SwatchIconPreview.Fill = new SolidColorBrush(ColorConversionHelper.ParseHexColor(CustomIconBox.Text, Color.FromArgb(255, 246, 246, 248)));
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
        SyncModuleToggles();
        StatusFooterText.Text = _viewModel.StatusMessage;
    }

    private async void LeftModuleToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isBinding || App.Services.DesktopShell is null) return;
        await App.Services.DesktopShell.SetLeftModuleVisibleAsync(LeftModuleToggle.IsOn);
        SyncModuleToggles();
        StatusFooterText.Text = LeftModuleToggle.IsOn ? "Left module shown." : "Left module hidden.";
    }

    private async void RightModuleToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isBinding || App.Services.DesktopShell is null) return;
        await App.Services.DesktopShell.SetRightModuleVisibleAsync(RightModuleToggle.IsOn);
        SyncModuleToggles();
        StatusFooterText.Text = RightModuleToggle.IsOn ? "Right module shown." : "Right module hidden.";
    }

    private async void ToggleAllModules_Click(object sender, RoutedEventArgs e)
    {
        if (App.Services.DesktopShell is null) return;
        var allCurrentlyOn = _viewModel.IsLiveIslandVisible
                             && App.Services.DesktopShell.IsLeftModuleVisible
                             && App.Services.DesktopShell.IsRightModuleVisible;
        var target = !allCurrentlyOn;
        await App.Services.DesktopShell.SetAllTopModulesVisibleAsync(target);
        _viewModel.SyncFromService();
        SyncModuleToggles();
        StatusFooterText.Text = target ? "Avora Island, Left, and Right modules shown." : "Avora Island, Left, and Right modules hidden.";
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
            c.OffsetX = OffsetXSlider.Value;
            c.OffsetY = OffsetYSlider.Value;
        });
        RefreshPreviewOnly();
    }

    private void AppearanceToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isBinding) return;
        var follow = FollowThemeToggle.IsOn;
        _viewModel.UpdateConfig(c => c.FollowActiveTheme = follow);
        _isBinding = true;
        try { SyncColorInputs(_viewModel.PreviewPreset.Config); }
        finally { _isBinding = false; }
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

    private void CustomColorBox_LostFocus(object sender, RoutedEventArgs e) => ApplyCustomHexInputs();

    private void CustomColorBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Enter)
        {
            ApplyCustomHexInputs();
        }
    }

    private void ApplyCustomHexInputs()
    {
        if (!IsLoaded || _isBinding) return;
        _viewModel.UpdateConfig(c =>
        {
            c.FollowActiveTheme = false;
            if (!string.IsNullOrWhiteSpace(CustomBgBox.Text)) c.BackgroundHex = CustomBgBox.Text.Trim();
            if (!string.IsNullOrWhiteSpace(CustomBorderBox.Text)) c.BorderHex = CustomBorderBox.Text.Trim();
            if (!string.IsNullOrWhiteSpace(CustomAccentBox.Text)) c.AccentHex = CustomAccentBox.Text.Trim();
            if (!string.IsNullOrWhiteSpace(CustomTextBox.Text)) c.TextHex = CustomTextBox.Text.Trim();
            if (!string.IsNullOrWhiteSpace(CustomSubTextBox.Text)) c.SecondaryTextHex = CustomSubTextBox.Text.Trim();
            if (!string.IsNullOrWhiteSpace(CustomIconBox.Text)) c.IconHex = CustomIconBox.Text.Trim();
        });
        _isBinding = true;
        try
        {
            FollowThemeToggle.IsOn = false;
            SyncColorInputs(_viewModel.PreviewPreset.Config);
        }
        finally
        {
            _isBinding = false;
        }
        RefreshPreviewOnly();
    }

    private void ColorSwatch_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tag }) return;
        var parts = tag.Split(':', 2);
        if (parts.Length != 2) return;

        var key = parts[0];
        var hex = parts[1];
        _viewModel.UpdateConfig(c =>
        {
            c.FollowActiveTheme = false;
            switch (key)
            {
                case "bg": c.BackgroundHex = hex; break;
                case "border": c.BorderHex = hex; break;
                case "accent": c.AccentHex = hex; break;
                case "text": c.TextHex = hex; break;
                case "subtext": c.SecondaryTextHex = hex; break;
                case "icon": c.IconHex = hex; break;
            }
        });

        _isBinding = true;
        try
        {
            FollowThemeToggle.IsOn = false;
            SyncColorInputs(_viewModel.PreviewPreset.Config);
        }
        finally
        {
            _isBinding = false;
        }
        RefreshPreviewOnly();
    }

    private void ResetColors_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.UpdateConfig(c =>
        {
            c.FollowActiveTheme = false;
            c.BackgroundHex = "#060608";
            c.BorderHex = "#2E2E36";
            c.AccentHex = "#D71920";
            c.TextHex = "#F6F6F8";
            c.SecondaryTextHex = "#A4A4AE";
            c.IconHex = "#F6F6F8";
            c.Opacity = 0.94;
        });
        _isBinding = true;
        try
        {
            FollowThemeToggle.IsOn = false;
            OpacitySlider.Value = 0.94;
            SyncColorInputs(_viewModel.PreviewPreset.Config);
        }
        finally
        {
            _isBinding = false;
        }
        RefreshPreviewOnly();
        StatusFooterText.Text = "Reset colors to OLED Black + Signal Red.";
    }

    private void SlotCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _isBinding || sender is not ComboBox { Tag: string key, SelectedItem: ComboBoxItem { Content: string raw } })
        {
            return;
        }
        if (!Enum.TryParse<IslandSlotPosition>(raw, out var slot)) return;

        _viewModel.UpdateConfig(c =>
        {
            switch (key)
            {
                case "Orb": c.OrbSlot = slot; break;
                case "ArtGlyph": c.ArtGlyphSlot = slot; break;
                case "TitleClock": c.TitleClockSlot = slot; break;
                case "DateBadge": c.DateBadgeSlot = slot; break;
                case "Visualizer": c.VisualizerSlot = slot; break;
            }
        });
        RefreshPreviewOnly();
    }

    private void TabBarTopToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isBinding) return;
        _viewModel.UpdateConfig(c => c.ExpandedTabBarTop = TabBarTopToggle.IsOn);
        RefreshPreviewOnly();
    }

    private void ResetPlacement_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.UpdateConfig(c =>
        {
            c.OrbSlot = IslandSlotPosition.Left;
            c.ArtGlyphSlot = IslandSlotPosition.Left;
            c.TitleClockSlot = IslandSlotPosition.Center;
            c.DateBadgeSlot = IslandSlotPosition.Right;
            c.VisualizerSlot = IslandSlotPosition.Right;
            c.ExpandedTabBarTop = false;
        });
        _isBinding = true;
        try
        {
            SelectComboByContent(OrbSlotCombo, nameof(IslandSlotPosition.Left));
            SelectComboByContent(ArtGlyphSlotCombo, nameof(IslandSlotPosition.Left));
            SelectComboByContent(TitleClockSlotCombo, nameof(IslandSlotPosition.Center));
            SelectComboByContent(DateBadgeSlotCombo, nameof(IslandSlotPosition.Right));
            SelectComboByContent(VisualizerSlotCombo, nameof(IslandSlotPosition.Right));
            TabBarTopToggle.IsOn = false;
        }
        finally
        {
            _isBinding = false;
        }
        RefreshPreviewOnly();
        StatusFooterText.Text = "Reset icon placement to default.";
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
            _viewModel.SyncFromService();
            _isBinding = true;
            try { SyncColorInputs(_viewModel.PreviewPreset.Config); }
            finally { _isBinding = false; }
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
        _viewModel.SyncFromService();
        _isBinding = true;
        try { SyncColorInputs(_viewModel.PreviewPreset.Config); }
        finally { _isBinding = false; }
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

    private async void ToggleIslandEngine_Click(object sender, RoutedEventArgs e)
    {
        if (App.Services.DynamicIslandService is not Services.DynamicIslandService svc)
        {
            return;
        }

        var nextClassic = !svc.IsUsingClassicGlass;
        await svc.SetClassicGlassModeAsync(nextClassic);
        ClassicGlassSwitchBtn.Content = nextClassic ? "Use Lite Main" : "Classic Glass";
        SyncModuleToggles();
        StatusFooterText.Text = nextClassic
            ? "Switched to Classic WinUI 3 Liquid Glass pill."
            : "Switched back to Main Windhawk-style Lite Island (~20 MB RAM).";
    }

    private const uint WM_APP_RELOAD_SETTINGS = 0x800E;
    private const uint WM_APP_GENIE_DEMO = 0x800F;
    private const uint WM_APP_ALTTAB_DEMO = 0x8010;
    private const uint WM_APP_DESKTOP_DEMO = 0x8011;
    private const uint WM_APP_KINETIC = 0x8017;
    private const uint WM_APP_QUICK_SETTINGS = 0x8018;
    private const uint WM_APP_FOCUS = 0x8019;
    private const uint WM_APP_CLEAR_LYRICS = 0x801A;
    private const int SW_SHOW = 5;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowW(string? lpClassName, string? lpWindowName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowExW(IntPtr hwndParent, IntPtr hwndChildAfter, string? lpszClass, string? lpszWindow);

    [DllImport("user32.dll")]
    private static extern bool PostMessageW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    private static string LiteSettingsPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AvoraIslandLite", "settings.ini");

    private void LoadLiteTaskbarSettings()
    {
        var tbOn = false;
        var hideReal = true;
        var zoom = true;
        var altTabAnim = true;
        var desktopAnim = true;
        var embeddedEngine = false;
        var autoHideTop = false;
        var tbTheme = "MacOS";
        var minMode = "Genie";
        var drapeoLook = "None";
        var minimalTheme = "Obsidian";
        var material = "Solid";
        var character = "Minimal";
        var spectrumStyle = "Bars";
        var progressStyle = "Pill";
        var animStyle = "Default";
        var position = "TopCenter";
        var scalePct = "100";
        var opacityPct = "96";
        var aqiScale = "US";
        var lyricOffset = "0";
        var pinExpanded = false;
        var pillLyrics = false;
        var weather = true;
        var rings = true;
        var privacy = true;
        var spectrum = true;
        var trackTint = true;
        var reactClock = true;
        var use12h = false;
        var showSeconds = false;
        var weekMon = false;
        var followMouse = false;
        var aqiOn = true;

        try
        {
            if (File.Exists(LiteSettingsPath))
            {
                foreach (var line in File.ReadAllLines(LiteSettingsPath))
                {
                    var eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    var k = line[..eq].Trim();
                    var v = line[(eq + 1)..].Trim();
                    switch (k)
                    {
                        case "tb_on": tbOn = v == "1"; break;
                        case "tb_hide_real": hideReal = v != "0"; break;
                        case "tb_zoom": zoom = v != "0"; break;
                        case "alttab_anim": altTabAnim = v != "0"; break;
                        case "desktop_anim": desktopAnim = v != "0"; break;
                        case "embedded_island": embeddedEngine = v == "1"; break;
                        case "auto_hide": autoHideTop = v == "1"; break;
                        case "tb_theme": tbTheme = v; break;
                        case "genie_mode": minMode = v; break;
                        case "look": drapeoLook = v; break;
                        case "theme": minimalTheme = v; break;
                        case "material": material = v; break;
                        case "character": character = v; break;
                        case "spectrum_style": spectrumStyle = v; break;
                        case "progress_style": progressStyle = v; break;
                        case "anim": animStyle = v; break;
                        case "position": position = v; break;
                        case "scale": scalePct = v; break;
                        case "opacity": opacityPct = v; break;
                        case "aqi_scale": aqiScale = v; break;
                        case "lyric_offset": lyricOffset = v; break;
                        case "pin": pinExpanded = v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase); break;
                        case "pill_lyrics": pillLyrics = v == "1"; break;
                        case "weather": weather = v != "0"; break;
                        case "rings": rings = v != "0"; break;
                        case "privacy": privacy = v != "0"; break;
                        case "spectrum": spectrum = v != "0"; break;
                        case "track_tint": trackTint = v != "0"; break;
                        case "react_clock": reactClock = v != "0"; break;
                        case "12h": use12h = v == "1"; break;
                        case "seconds": showSeconds = v == "1"; break;
                        case "week_mon": weekMon = v == "1"; break;
                        case "follow_mouse": followMouse = v == "1"; break;
                        case "aqi_on": aqiOn = v != "0"; break;
                    }
                }
            }
        }
        catch { }

        CustomTaskbarToggle.IsOn = tbOn;
        HideRealTaskbarToggle.IsOn = hideReal;
        DockZoomToggle.IsOn = zoom;
        AltTabAnimToggle.IsOn = altTabAnim;
        DesktopAnimToggle.IsOn = desktopAnim;
        BuiltInEngineToggle.IsOn = embeddedEngine;
        AutoHideTopToggle.IsOn = autoHideTop;
        LitePinToggle.IsOn = pinExpanded;
        LitePillLyricsToggle.IsOn = pillLyrics;
        LiteWeatherToggle.IsOn = weather;
        LiteRingsToggle.IsOn = rings;
        LitePrivacyToggle.IsOn = privacy;
        LiteSpectrumToggle.IsOn = spectrum;
        LiteTrackTintToggle.IsOn = trackTint;
        LiteReactClockToggle.IsOn = reactClock;
        Lite12hToggle.IsOn = use12h;
        LiteSecondsToggle.IsOn = showSeconds;
        LiteWeekMonToggle.IsOn = weekMon;
        LiteFollowMouseToggle.IsOn = followMouse;
        LiteAqiToggle.IsOn = aqiOn;
        SelectComboByContent(TaskbarThemeCombo, tbTheme);
        SelectComboByContent(MinimizeAnimCombo, minMode);
        SelectComboByTagOrContent(DrapeoLookCombo, drapeoLook);
        SelectComboByContent(MinimalThemeCombo, minimalTheme);
        SelectComboByTagOrContent(LiteMaterialCombo, material);
        SelectComboByTagOrContent(LiteCharCombo, character);
        SelectComboByTagOrContent(LiteSpectrumCombo, spectrumStyle);
        SelectComboByTagOrContent(LiteProgressCombo, progressStyle);
        SelectComboByTagOrContent(LiteAnimCombo, animStyle);
        SelectComboByTagOrContent(LitePositionCombo, position);
        SelectComboByTagOrContent(LiteScaleCombo, scalePct);
        SelectComboByTagOrContent(LiteOpacityCombo, opacityPct);
        SelectComboByTagOrContent(LiteAqiUnitCombo, aqiScale);
        SelectComboByTagOrContent(LiteLyricSyncCombo, lyricOffset);
    }

    private static void SelectComboByTagOrContent(ComboBox combo, string target)
    {
        foreach (var item in combo.Items.OfType<ComboBoxItem>())
        {
            if (string.Equals(item.Tag as string, target, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(item.Content as string, target, StringComparison.OrdinalIgnoreCase))
            {
                combo.SelectedItem = item;
                return;
            }
        }
    }

    private void SaveAndPushLiteTaskbarSettings(bool launchIfMissing)
    {
        try
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var files = new List<string>();
            var tasks = new List<string>();
            if (File.Exists(LiteSettingsPath))
            {
                foreach (var line in File.ReadAllLines(LiteSettingsPath))
                {
                    var eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    var k = line[..eq].Trim();
                    var v = line[(eq + 1)..].Trim();
                    if (k == "file") files.Add(v);
                    else if (k == "task") tasks.Add(v);
                    else dict[k] = v;
                }
            }

            dict["tb_on"] = CustomTaskbarToggle.IsOn ? "1" : "0";
            dict["tb_hide_real"] = HideRealTaskbarToggle.IsOn ? "1" : "0";
            dict["tb_zoom"] = DockZoomToggle.IsOn ? "1" : "0";
            dict["alttab_anim"] = AltTabAnimToggle.IsOn ? "1" : "0";
            dict["desktop_anim"] = DesktopAnimToggle.IsOn ? "1" : "0";
            dict["embedded_island"] = BuiltInEngineToggle.IsOn ? "1" : "0";
            dict["auto_hide"] = AutoHideTopToggle.IsOn ? "1" : "0";
            dict["pin"] = LitePinToggle.IsOn ? "1" : "0";
            dict["pill_lyrics"] = LitePillLyricsToggle.IsOn ? "1" : "0";
            dict["weather"] = LiteWeatherToggle.IsOn ? "1" : "0";
            dict["rings"] = LiteRingsToggle.IsOn ? "1" : "0";
            dict["privacy"] = LitePrivacyToggle.IsOn ? "1" : "0";
            dict["spectrum"] = LiteSpectrumToggle.IsOn ? "1" : "0";
            dict["track_tint"] = LiteTrackTintToggle.IsOn ? "1" : "0";
            dict["react_clock"] = LiteReactClockToggle.IsOn ? "1" : "0";
            dict["12h"] = Lite12hToggle.IsOn ? "1" : "0";
            dict["seconds"] = LiteSecondsToggle.IsOn ? "1" : "0";
            dict["week_mon"] = LiteWeekMonToggle.IsOn ? "1" : "0";
            dict["follow_mouse"] = LiteFollowMouseToggle.IsOn ? "1" : "0";
            dict["aqi_on"] = LiteAqiToggle.IsOn ? "1" : "0";
            if (LiteMaterialCombo.SelectedItem is ComboBoxItem matIt) dict["material"] = matIt.Tag as string ?? "Solid";
            if (LiteCharCombo.SelectedItem is ComboBoxItem chIt) dict["character"] = chIt.Tag as string ?? "Minimal";
            if (LiteSpectrumCombo.SelectedItem is ComboBoxItem spIt) dict["spectrum_style"] = spIt.Tag as string ?? "Bars";
            if (LiteProgressCombo.SelectedItem is ComboBoxItem prIt) dict["progress_style"] = prIt.Tag as string ?? "Pill";
            if (LiteAnimCombo.SelectedItem is ComboBoxItem anIt) dict["anim"] = anIt.Tag as string ?? "Default";
            if (LitePositionCombo.SelectedItem is ComboBoxItem posIt) dict["position"] = posIt.Tag as string ?? "TopCenter";
            if (LiteScaleCombo.SelectedItem is ComboBoxItem scIt) dict["scale"] = scIt.Tag as string ?? "100";
            if (LiteOpacityCombo.SelectedItem is ComboBoxItem opIt) dict["opacity"] = opIt.Tag as string ?? "96";
            if (LiteAqiUnitCombo.SelectedItem is ComboBoxItem aqIt) dict["aqi_scale"] = aqIt.Tag as string ?? "US";
            if (LiteLyricSyncCombo.SelectedItem is ComboBoxItem lsIt) dict["lyric_offset"] = lsIt.Tag as string ?? "0";
            if (TaskbarThemeCombo.SelectedItem is ComboBoxItem { Content: string th }) dict["tb_theme"] = th;
            if (MinimizeAnimCombo.SelectedItem is ComboBoxItem { Content: string mm }) dict["genie_mode"] = mm;
            if (DrapeoLookCombo.SelectedItem is ComboBoxItem lookItem)
                dict["look"] = lookItem.Tag as string ?? lookItem.Content as string ?? "None";
            if (MinimalThemeCombo.SelectedItem is ComboBoxItem { Content: string mt }) dict["theme"] = mt;

            Directory.CreateDirectory(Path.GetDirectoryName(LiteSettingsPath)!);
            var sb = new System.Text.StringBuilder();
            foreach (var kv in dict) sb.AppendLine($"{kv.Key}={kv.Value}");
            foreach (var f in files) sb.AppendLine($"file={f}");
            foreach (var tk in tasks) sb.AppendLine($"task={tk}");
            File.WriteAllText(LiteSettingsPath, sb.ToString());

            var hwnd = FindWindowW("AvoraIslandLiteWnd", null);
            if (hwnd != IntPtr.Zero)
            {
                PostMessageW(hwnd, WM_APP_RELOAD_SETTINGS, IntPtr.Zero, IntPtr.Zero);
            }
            else if (launchIfMissing)
            {
                _ = _viewModel.SetLiveVisibleAsync(true);
            }
        }
        catch (Exception ex)
        {
            StatusFooterText.Text = $"Could not save taskbar settings: {ex.Message}";
        }
    }

    private void LiteTaskbarSetting_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isBinding) return;
        SaveAndPushLiteTaskbarSettings(CustomTaskbarToggle.IsOn);
        StatusFooterText.Text = CustomTaskbarToggle.IsOn
            ? (HideRealTaskbarToggle.IsOn ? "Custom taskbar active — real Windows taskbar removed." : "Custom taskbar active.")
            : "Custom taskbar off — real Windows taskbar restored.";
    }

    private void LiteSwitcherSetting_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isBinding) return;
        SaveAndPushLiteTaskbarSettings(false);
        StatusFooterText.Text = string.Format("Switchers updated — Alt+Tab: {0}, Desktop Slide: {1}.",
            AltTabAnimToggle.IsOn ? "On" : "Off",
            DesktopAnimToggle.IsOn ? "On" : "Off");
    }

    private void AutoHideTopToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isBinding) return;
        SaveAndPushLiteTaskbarSettings(false);
        StatusFooterText.Text = AutoHideTopToggle.IsOn
            ? "Auto-hide on — move your cursor near the top edge to call the Island."
            : "Auto-hide off — Island stays visible.";
    }

    private async void BuiltInEngineToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isBinding) return;
        var useBuiltIn = BuiltInEngineToggle.IsOn;
        SaveAndPushLiteTaskbarSettings(false);
        await App.Services.DynamicIslandService.SetBuiltInEngineModeAsync(useBuiltIn);
        StatusFooterText.Text = useBuiltIn
            ? "Built-in single-EXE engine active (runs inside Avora.exe)."
            : "Separate AvoraIsland.exe mode active (lowest idle RAM).";
    }

    private void LiteTaskbarCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _isBinding) return;
        SaveAndPushLiteTaskbarSettings(CustomTaskbarToggle.IsOn);
        if (ReferenceEquals(sender, DrapeoLookCombo))
        {
            var lookStr = (DrapeoLookCombo.SelectedItem as ComboBoxItem)?.Tag as string
                          ?? (DrapeoLookCombo.SelectedItem as ComboBoxItem)?.Content as string
                          ?? "None";
            var themeStr = (MinimalThemeCombo.SelectedItem as ComboBoxItem)?.Content as string ?? "Obsidian";
            FloatingShell.ShellThemePalette.InvalidateWindhawkOrbPaletteCache();
            App.Services.AppearanceService.ApplyIslandLookAndTheme(lookStr, themeStr);
            App.Services.DesktopShell?.RefreshIslandStyleOnShell();
            StatusFooterText.Text = $"Applied style across Island & Hub: {App.Services.AppearanceService.ActiveIslandStyleLabel ?? lookStr}.";
        }
    }

    private void MinimalThemeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _isBinding) return;
        _isBinding = true;
        try { SelectComboByTagOrContent(DrapeoLookCombo, "None"); }
        finally { _isBinding = false; }
        SaveAndPushLiteTaskbarSettings(false);
        if (MinimalThemeCombo.SelectedItem is ComboBoxItem { Content: string mt })
        {
            FloatingShell.ShellThemePalette.InvalidateWindhawkOrbPaletteCache();
            App.Services.AppearanceService.ApplyIslandLookAndTheme("None", mt);
            App.Services.DesktopShell?.RefreshIslandStyleOnShell();
            StatusFooterText.Text = $"Applied Minimal theme across Island & Hub: {mt}.";
        }
    }

    private async void PreviewGenie_Click(object sender, RoutedEventArgs e)
    {
        await TriggerLitePreviewAsync(WM_APP_GENIE_DEMO, "Playing Fluid Funnel minimize preview.");
    }

    private async void PreviewAltTab_Click(object sender, RoutedEventArgs e)
    {
        await TriggerLitePreviewAsync(WM_APP_ALTTAB_DEMO, "Playing animated Alt+Tab switcher preview.");
    }

    private async void PreviewDesktop_Click(object sender, RoutedEventArgs e)
    {
        await TriggerLitePreviewAsync(WM_APP_DESKTOP_DEMO, "Playing animated Desktop Switcher preview.");
    }

    private async Task TriggerLitePreviewAsync(uint msg, string status, int wParam = 0)
    {
        var hwnd = FindWindowW("AvoraIslandLiteWnd", null);
        if (hwnd == IntPtr.Zero)
        {
            await _viewModel.SetLiveVisibleAsync(true);
            await Task.Delay(500);
            hwnd = FindWindowW("AvoraIslandLiteWnd", null);
        }
        if (hwnd != IntPtr.Zero)
        {
            PostMessageW(hwnd, msg, new IntPtr(wParam), IntPtr.Zero);
            StatusFooterText.Text = status;
        }
    }

    private void LiteOption_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _isBinding) return;
        SaveAndPushLiteTaskbarSettings(false);
        StatusFooterText.Text = "Island option updated live.";
    }

    private void LiteOption_Toggled(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isBinding) return;
        SaveAndPushLiteTaskbarSettings(false);
        StatusFooterText.Text = "Island setting synced live.";
    }

    private async void LaunchKinetic_Click(object sender, RoutedEventArgs e) =>
        await TriggerLitePreviewAsync(WM_APP_KINETIC, "Toggled full-screen Kinetic lyrics overlay.");

    private async void OpenQuickSettings_Click(object sender, RoutedEventArgs e) =>
        await TriggerLitePreviewAsync(WM_APP_QUICK_SETTINGS, "Toggled Quick Settings (Wi-Fi, Bluetooth, Win+A).");

    private async void Focus25_Click(object sender, RoutedEventArgs e) =>
        await TriggerLitePreviewAsync(WM_APP_FOCUS, "Started 25-minute focus timer on Island.", 25);

    private async void Focus5_Click(object sender, RoutedEventArgs e) =>
        await TriggerLitePreviewAsync(WM_APP_FOCUS, "Started 5-minute break timer on Island.", 5);

    private async void FocusStop_Click(object sender, RoutedEventArgs e) =>
        await TriggerLitePreviewAsync(WM_APP_FOCUS, "Stopped focus timer.", 0);

    private async void ClearLyricsCache_Click(object sender, RoutedEventArgs e) =>
        await TriggerLitePreviewAsync(WM_APP_CLEAR_LYRICS, "Cleared local lyrics cache.");

    private void QuitAllAvora_Click(object sender, RoutedEventArgs e)
    {
        if (AvoraIslandLite.Program.QuitAllRequested is { } quit)
        {
            quit();
            return;
        }
        AvoraIslandLite.TaskbarStylerOverlay.RestoreAllNativeTaskbars(-1);
        AvoraIslandLite.GenieAnimator.RestoreSystemMinimizeAnimation();
        Environment.Exit(0);
    }

    private void RestoreRealTaskbar_Click(object sender, RoutedEventArgs e)
    {
        _isBinding = true;
        try
        {
            CustomTaskbarToggle.IsOn = false;
        }
        finally { _isBinding = false; }

        SaveAndPushLiteTaskbarSettings(false);
        var primary = FindWindowW("Shell_TrayWnd", null);
        if (primary != IntPtr.Zero) ShowWindow(primary, SW_SHOW);
        var sec = IntPtr.Zero;
        while ((sec = FindWindowExW(IntPtr.Zero, sec, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero)
        {
            ShowWindow(sec, SW_SHOW);
        }
        StatusFooterText.Text = "Real Windows taskbar restored.";
    }
}
