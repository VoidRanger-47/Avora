using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinPersonalization.App.ViewModels;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.App.Views;

public sealed partial class ThemeStudioPage : Page
{
    private readonly ThemeStudioViewModel _viewModel;
    private bool _isSyncing;

    public ThemeStudioPage()
    {
        _viewModel = App.Services.CreateThemeStudioViewModel();
        InitializeComponent();
        Loaded += async (_, _) => await InitializeAsync();
    }

    private async Task InitializeAsync()
    {
        await _viewModel.LoadAsync();
        CategoriesListView.SelectedIndex = 0;
        SyncControlsFromPreview();
    }

    private void SyncControlsFromPreview()
    {
        _isSyncing = true;
        try
        {
            var t = _viewModel.PreviewTheme;
            PreviewSubjectTitle.Text = $"Live Preview — {t.Name}";
            ValidationBadgeText.Text = _viewModel.ValidationSummary;
            StudioStatusText.Text = _viewModel.StatusMessage;
            UndoButton.IsEnabled = _viewModel.CanUndo;
            RedoButton.IsEnabled = _viewModel.CanRedo;

            StudioPreviewControl.ShowCapabilityBadges = _viewModel.ShowCapabilityBadges;
            StudioPreviewControl.PreviewTheme = t;
            StudioPreviewControl.RefreshVisuals();

            ThemeNameTextBox.Text = t.Name;
            AccentHexBox.Text = t.Colors.Accent;
            SurfaceHexBox.Text = t.Colors.Surface;
            TextHexBox.Text = t.Colors.Text;

            SelectComboByContent(FontFamilyCombo, t.Typography.FontFamily);
            BaseFontSizeSlider.Value = t.Typography.BaseFontSize;
            HeadingScaleSlider.Value = t.Typography.HeadingScale;

            SelectComboByContent(BackdropStyleCombo, t.WindowAppearance.BackdropStyle.ToString());
            CornerRadiusSlider.Value = t.WindowAppearance.CornerRadius;
            WindowOpacitySlider.Value = t.WindowAppearance.Transparency.WindowOpacity;
            TaskbarOpacitySlider.Value = t.WindowAppearance.Transparency.TaskbarOpacity;
            ShadowsToggle.IsOn = t.WindowAppearance.Shadows.Enabled;

            SelectComboByContent(WallpaperKindCombo, t.Wallpaper.Kind.ToString());

            ClockWidgetToggle.IsOn = t.Widgets.ShowClockWidget;
            SystemWidgetToggle.IsOn = t.Widgets.ShowSystemWidget;
            WidgetOpacitySlider.Value = t.Widgets.Opacity;
            WidgetRadiusSlider.Value = t.Widgets.CornerRadius;
        }
        finally
        {
            _isSyncing = false;
        }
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

        if (combo.Items.Count > 0)
        {
            combo.SelectedIndex = 0;
        }
    }

    private void CategoriesListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || CategoriesListView.SelectedItem is not ListViewItem { Tag: string tag })
        {
            return;
        }

        InspectorHeaderText.Text = CategoriesListView.SelectedItem is ListViewItem item ? item.Content?.ToString() ?? tag : tag;

        ColoursPanel.Visibility = tag == "Colours" ? Visibility.Visible : Visibility.Collapsed;
        TypographyPanel.Visibility = tag == "Typography" ? Visibility.Visible : Visibility.Collapsed;
        WindowPanel.Visibility = tag == "Window" ? Visibility.Visible : Visibility.Collapsed;
        WallpaperPanel.Visibility = tag == "Wallpaper" ? Visibility.Visible : Visibility.Collapsed;
        WidgetsPanel.Visibility = tag == "Widgets" ? Visibility.Visible : Visibility.Collapsed;
        ScopePanel.Visibility = tag == "Scope" ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UndoButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.Undo();
        SyncControlsFromPreview();
    }

    private void RedoButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.Redo();
        SyncControlsFromPreview();
    }

    private void ResetButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.ResetToActive();
        SyncControlsFromPreview();
    }

    private async void SaveCopyButton_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.SavePreviewCopyAsync();
        SyncControlsFromPreview();
    }

    private async void ApplyToWindowsButton_Click(object sender, RoutedEventArgs e)
    {
        var personalization = App.Services.ResolvePhaseService<IWindowsPersonalizationService>();
        if (personalization is null)
        {
            StudioStatusText.Text = "Windows personalization service unavailable.";
            return;
        }

        var settings = await App.Services.SettingsStore.LoadAsync();
        var options = new WindowsApplyOptions
        {
            ApplyAppsThemeMode = true,
            ApplySystemThemeMode = true,
            ApplyWallpaper = true,
            ApplyCursorScheme = false,
            CreateRollbackSnapshot = settings.Personalization.CreateRollbackBeforeApply
        };

        var result = await personalization.ApplyThemeToWindowsAsync(_viewModel.PreviewTheme, options);
        StudioStatusText.Text = result.Summary;
    }

    private async void RollbackOsButton_Click(object sender, RoutedEventArgs e)
    {
        var personalization = App.Services.ResolvePhaseService<IWindowsPersonalizationService>();
        if (personalization is null)
        {
            StudioStatusText.Text = "Windows personalization service unavailable.";
            return;
        }

        var result = await personalization.RollbackLastSnapshotAsync();
        StudioStatusText.Text = result.Summary;
    }

    private void OpenIslandStudio_Click(object sender, RoutedEventArgs e) =>
        App.Services.NavigationService.NavigateTo("DynamicIsland");

    private void ThemeNameTextBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isSyncing) return;
        var text = ThemeNameTextBox.Text.Trim();
        if (!string.IsNullOrWhiteSpace(text))
        {
            _viewModel.UpdatePreview(t => t.Name = text);
            SyncControlsFromPreview();
        }
    }

    private void AccentPreset_Click(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isSyncing || sender is not Button { Tag: string hex }) return;
        _viewModel.UpdatePreview(t => t.Colors.Accent = hex);
        SyncControlsFromPreview();
    }

    private void ColorHexBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isSyncing) return;
        _viewModel.UpdatePreview(t =>
        {
            t.Colors.Accent = AccentHexBox.Text.Trim();
            t.Colors.Surface = SurfaceHexBox.Text.Trim();
            t.Colors.Text = TextHexBox.Text.Trim();
        });
        SyncControlsFromPreview();
    }

    private void FontFamilyCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _isSyncing || FontFamilyCombo.SelectedItem is not ComboBoxItem { Content: string font }) return;
        _viewModel.UpdatePreview(t => t.Typography.FontFamily = font);
        SyncControlsFromPreview();
    }

    private void TypographySlider_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (!IsLoaded || _isSyncing) return;
        _viewModel.UpdatePreview(t =>
        {
            t.Typography.BaseFontSize = BaseFontSizeSlider.Value;
            t.Typography.HeadingScale = HeadingScaleSlider.Value;
        });
        SyncControlsFromPreview();
    }

    private void BackdropStyleCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _isSyncing || BackdropStyleCombo.SelectedItem is not ComboBoxItem { Content: string raw }) return;
        if (Enum.TryParse<BackdropStyle>(raw, out var style))
        {
            _viewModel.UpdatePreview(t => t.WindowAppearance.BackdropStyle = style);
            SyncControlsFromPreview();
        }
    }

    private void WindowSlider_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (!IsLoaded || _isSyncing) return;
        _viewModel.UpdatePreview(t =>
        {
            t.WindowAppearance.CornerRadius = CornerRadiusSlider.Value;
            t.WindowAppearance.Transparency.WindowOpacity = WindowOpacitySlider.Value;
            t.WindowAppearance.Transparency.TaskbarOpacity = TaskbarOpacitySlider.Value;
        });
        SyncControlsFromPreview();
    }

    private void ShadowsToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isSyncing) return;
        _viewModel.UpdatePreview(t => t.WindowAppearance.Shadows.Enabled = ShadowsToggle.IsOn);
        SyncControlsFromPreview();
    }

    private void WallpaperKindCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _isSyncing || WallpaperKindCombo.SelectedItem is not ComboBoxItem { Content: string raw }) return;
        if (Enum.TryParse<WallpaperKind>(raw, out var kind))
        {
            _viewModel.UpdatePreview(t => t.Wallpaper.Kind = kind);
            SyncControlsFromPreview();
        }
    }

    private void WallpaperPreset_Click(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isSyncing || sender is not Button { Tag: string raw }) return;
        var parts = raw.Split('|');
        if (parts.Length == 3)
        {
            _viewModel.UpdatePreview(t =>
            {
                t.Wallpaper.PrimaryColor = parts[0];
                t.Wallpaper.SecondaryColor = parts[1];
                t.Wallpaper.AccentGlowColor = parts[2];
            });
            SyncControlsFromPreview();
        }
    }

    private void WidgetToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isSyncing) return;
        _viewModel.UpdatePreview(t =>
        {
            t.Widgets.ShowClockWidget = ClockWidgetToggle.IsOn;
            t.Widgets.ShowSystemWidget = SystemWidgetToggle.IsOn;
        });
        SyncControlsFromPreview();
    }

    private async void LookStyleQuick_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string raw } &&
            Enum.TryParse<ShellStylePreset>(raw, out var preset) &&
            App.Services.DesktopShell is not null)
        {
            await App.Services.DesktopShell.ApplyLookStyleAsync(preset);
            await _viewModel.LoadAsync();
            SyncControlsFromPreview();
        }
    }

    private void WidgetSlider_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (!IsLoaded || _isSyncing) return;
        _viewModel.UpdatePreview(t =>
        {
            t.Widgets.Opacity = WidgetOpacitySlider.Value;
            t.Widgets.CornerRadius = WidgetRadiusSlider.Value;
        });
        SyncControlsFromPreview();
    }
}
