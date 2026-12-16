using Microsoft.UI;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using WinPersonalization.Core.Models;

namespace WinPersonalization.App.Services;

public sealed class AppAppearanceService : IAppAppearanceService
{
    private Window? _window;
    private FrameworkElement? _rootElement;
    private ShellStylePreset _currentPreset = ShellStylePreset.ForestAmber;

    public AppThemeMode CurrentThemeMode { get; private set; } = AppThemeMode.Dark;
    public AppBackdropKind CurrentBackdrop { get; private set; } = AppBackdropKind.Mica;
    public bool IsMicaSupported => MicaController.IsSupported();
    public bool IsAcrylicSupported => DesktopAcrylicController.IsSupported();

    public void AttachWindow(Window window, FrameworkElement rootElement)
    {
        _window = window;
        _rootElement = rootElement;
        _rootElement.ActualThemeChanged += (_, _) => SyncTitleBarColors();
    }

    public void ApplyAppearance(AppThemeMode themeMode, AppBackdropKind backdrop)
    {
        CurrentThemeMode = themeMode;
        CurrentBackdrop = backdrop;

        if (_rootElement is not null)
        {
            _rootElement.RequestedTheme = themeMode switch
            {
                AppThemeMode.Dark => ElementTheme.Dark,
                AppThemeMode.Light => ElementTheme.Light,
                _ => ElementTheme.Default
            };
        }

        if (_window is not null)
        {
            _window.SystemBackdrop = backdrop switch
            {
                AppBackdropKind.Mica when IsMicaSupported => new MicaBackdrop { Kind = MicaKind.Base },
                AppBackdropKind.MicaAlt when IsMicaSupported => new MicaBackdrop { Kind = MicaKind.BaseAlt },
                AppBackdropKind.Acrylic when IsAcrylicSupported => new DesktopAcrylicBackdrop(),
                _ => null
            };

            UpdatePanelFallback();
        }

        SyncTitleBarColors();
    }

    public void ApplyStyleTokens(ShellStylePreset preset)
    {
        _currentPreset = preset;
        var resources = Application.Current?.Resources;
        if (resources is null)
        {
            return;
        }

        var isGlass = preset == ShellStylePreset.Glass;

        // 1. Update global Fluent control accent brushes
        if (isGlass)
        {
            resources["SystemAccentColor"] = Color.FromArgb(255, 10, 132, 255);
            SetSolidBrush(resources, "AccentFillColorDefaultBrush", Color.FromArgb(255, 10, 132, 255));
            SetSolidBrush(resources, "AccentFillColorSecondaryBrush", Color.FromArgb(255, 56, 182, 255));
            SetSolidBrush(resources, "AccentFillColorTertiaryBrush", Color.FromArgb(255, 0, 102, 204));
            SetSolidBrush(resources, "AccentButtonBackground", Color.FromArgb(255, 10, 132, 255));
            SetSolidBrush(resources, "AccentButtonBackgroundPointerOver", Color.FromArgb(255, 50, 173, 230));
            SetSolidBrush(resources, "AccentButtonBackgroundPressed", Color.FromArgb(255, 0, 102, 204));
            SetSolidBrush(resources, "AccentButtonForeground", Color.FromArgb(255, 248, 251, 255));
            SetSolidBrush(resources, "AccentButtonForegroundPointerOver", Color.FromArgb(255, 255, 255, 255));
            SetSolidBrush(resources, "AccentButtonForegroundPressed", Color.FromArgb(255, 214, 238, 255));
            SetSolidBrush(resources, "ToggleSwitchFillOn", Color.FromArgb(255, 10, 132, 255));
            SetSolidBrush(resources, "ToggleSwitchFillOnPointerOver", Color.FromArgb(255, 50, 173, 230));
            SetSolidBrush(resources, "ToggleSwitchFillOnPressed", Color.FromArgb(255, 0, 102, 204));
            SetSolidBrush(resources, "ToggleSwitchKnobFillOn", Color.FromArgb(255, 255, 255, 255));
            SetSolidBrush(resources, "SliderTrackValueFill", Color.FromArgb(255, 10, 132, 255));
            SetSolidBrush(resources, "SliderTrackValueFillPointerOver", Color.FromArgb(255, 56, 182, 255));
            SetSolidBrush(resources, "SliderThumbBackground", Color.FromArgb(255, 240, 248, 255));
            SetSolidBrush(resources, "SliderThumbBackgroundPointerOver", Color.FromArgb(255, 255, 255, 255));
            SetSolidBrush(resources, "NavigationViewSelectionIndicatorForeground", Color.FromArgb(255, 56, 182, 255));
        }
        else
        {
            resources["SystemAccentColor"] = Color.FromArgb(255, 165, 87, 4);
            SetSolidBrush(resources, "AccentFillColorDefaultBrush", Color.FromArgb(255, 165, 87, 4));
            SetSolidBrush(resources, "AccentFillColorSecondaryBrush", Color.FromArgb(255, 191, 104, 11));
            SetSolidBrush(resources, "AccentFillColorTertiaryBrush", Color.FromArgb(255, 135, 70, 3));
            SetSolidBrush(resources, "AccentButtonBackground", Color.FromArgb(255, 165, 87, 4));
            SetSolidBrush(resources, "AccentButtonBackgroundPointerOver", Color.FromArgb(255, 194, 107, 14));
            SetSolidBrush(resources, "AccentButtonBackgroundPressed", Color.FromArgb(255, 132, 68, 3));
            SetSolidBrush(resources, "AccentButtonForeground", Color.FromArgb(255, 248, 234, 220));
            SetSolidBrush(resources, "AccentButtonForegroundPointerOver", Color.FromArgb(255, 248, 234, 220));
            SetSolidBrush(resources, "AccentButtonForegroundPressed", Color.FromArgb(255, 243, 210, 175));
            SetSolidBrush(resources, "ToggleSwitchFillOn", Color.FromArgb(255, 165, 87, 4));
            SetSolidBrush(resources, "ToggleSwitchFillOnPointerOver", Color.FromArgb(255, 194, 107, 14));
            SetSolidBrush(resources, "ToggleSwitchFillOnPressed", Color.FromArgb(255, 132, 68, 3));
            SetSolidBrush(resources, "ToggleSwitchKnobFillOn", Color.FromArgb(255, 248, 234, 220));
            SetSolidBrush(resources, "SliderTrackValueFill", Color.FromArgb(255, 165, 87, 4));
            SetSolidBrush(resources, "SliderTrackValueFillPointerOver", Color.FromArgb(255, 194, 107, 14));
            SetSolidBrush(resources, "SliderThumbBackground", Color.FromArgb(255, 243, 210, 175));
            SetSolidBrush(resources, "SliderThumbBackgroundPointerOver", Color.FromArgb(255, 248, 234, 220));
            SetSolidBrush(resources, "NavigationViewSelectionIndicatorForeground", Color.FromArgb(255, 214, 122, 25));
        }

        // 2. Update Dark & Light DesignTokens ThemeDictionaries dynamically
        foreach (var dict in resources.MergedDictionaries)
        {
            if (dict.ThemeDictionaries.TryGetValue("Dark", out var darkObj) && darkObj is ResourceDictionary dark)
            {
                ApplyStudioDarkTokens(dark, isGlass);
            }

            if (dict.ThemeDictionaries.TryGetValue("Light", out var lightObj) && lightObj is ResourceDictionary light)
            {
                ApplyStudioLightTokens(light, isGlass);
            }
        }

        UpdatePanelFallback();
        SyncTitleBarColors();
    }

    private static void ApplyStudioDarkTokens(ResourceDictionary dark, bool isGlass)
    {
        if (isGlass)
        {
            SetSolidBrush(dark, "StudioRootSolidFallbackBrush", Color.FromArgb(255, 7, 19, 38));
            SetSolidBrush(dark, "StudioSurfacePrimaryBrush", Color.FromArgb(216, 16, 32, 54));
            SetSolidBrush(dark, "StudioSurfaceElevatedBrush", Color.FromArgb(234, 24, 46, 76));
            SetSolidBrush(dark, "StudioSurfaceSubtleBrush", Color.FromArgb(48, 158, 214, 255));
            SetSolidBrush(dark, "StudioCardBorderBrush", Color.FromArgb(114, 200, 234, 255));
            SetSolidBrush(dark, "StudioCardBorderHoverBrush", Color.FromArgb(196, 228, 245, 255));
            SetSolidBrush(dark, "StudioDividerBrush", Color.FromArgb(56, 184, 224, 255));
            SetSolidBrush(dark, "StudioTextPrimaryBrush", Color.FromArgb(255, 247, 251, 255));
            SetSolidBrush(dark, "StudioTextSecondaryBrush", Color.FromArgb(255, 206, 228, 250));
            SetSolidBrush(dark, "StudioTextMutedBrush", Color.FromArgb(255, 152, 184, 218));
            SetSolidBrush(dark, "StudioAccentBrush", Color.FromArgb(255, 90, 200, 250));
            SetSolidBrush(dark, "StudioAccentSubtleBrush", Color.FromArgb(92, 10, 132, 255));
            SetSolidBrush(dark, "StudioSuccessDotBrush", Color.FromArgb(255, 48, 209, 88));
            SetSolidBrush(dark, "StudioBadgeOfficialBgBrush", Color.FromArgb(68, 48, 209, 88));
            SetSolidBrush(dark, "StudioBadgeOfficialFgBrush", Color.FromArgb(255, 242, 255, 247));
            SetSolidBrush(dark, "StudioBadgeRegistryBgBrush", Color.FromArgb(84, 10, 132, 255));
            SetSolidBrush(dark, "StudioBadgeRegistryFgBrush", Color.FromArgb(255, 235, 246, 255));
            SetSolidBrush(dark, "StudioBadgeSimulatedBgBrush", Color.FromArgb(56, 184, 224, 255));
            SetSolidBrush(dark, "StudioBadgeSimulatedFgBrush", Color.FromArgb(255, 235, 246, 255));
        }
        else
        {
            SetSolidBrush(dark, "StudioRootSolidFallbackBrush", Color.FromArgb(255, 9, 37, 28));
            SetSolidBrush(dark, "StudioSurfacePrimaryBrush", Color.FromArgb(230, 13, 46, 35));
            SetSolidBrush(dark, "StudioSurfaceElevatedBrush", Color.FromArgb(245, 19, 60, 46));
            SetSolidBrush(dark, "StudioSurfaceSubtleBrush", Color.FromArgb(36, 243, 210, 175));
            SetSolidBrush(dark, "StudioCardBorderBrush", Color.FromArgb(68, 243, 210, 175));
            SetSolidBrush(dark, "StudioCardBorderHoverBrush", Color.FromArgb(128, 243, 210, 175));
            SetSolidBrush(dark, "StudioDividerBrush", Color.FromArgb(44, 243, 210, 175));
            SetSolidBrush(dark, "StudioTextPrimaryBrush", Color.FromArgb(255, 248, 234, 220));
            SetSolidBrush(dark, "StudioTextSecondaryBrush", Color.FromArgb(255, 243, 210, 175));
            SetSolidBrush(dark, "StudioTextMutedBrush", Color.FromArgb(255, 223, 195, 165));
            SetSolidBrush(dark, "StudioAccentBrush", Color.FromArgb(255, 243, 210, 175));
            SetSolidBrush(dark, "StudioAccentSubtleBrush", Color.FromArgb(204, 165, 87, 4));
            SetSolidBrush(dark, "StudioSuccessDotBrush", Color.FromArgb(255, 243, 210, 175));
            SetSolidBrush(dark, "StudioBadgeOfficialBgBrush", Color.FromArgb(77, 25, 94, 71));
            SetSolidBrush(dark, "StudioBadgeOfficialFgBrush", Color.FromArgb(255, 248, 234, 220));
            SetSolidBrush(dark, "StudioBadgeRegistryBgBrush", Color.FromArgb(184, 165, 87, 4));
            SetSolidBrush(dark, "StudioBadgeRegistryFgBrush", Color.FromArgb(255, 248, 234, 220));
            SetSolidBrush(dark, "StudioBadgeSimulatedBgBrush", Color.FromArgb(51, 243, 210, 175));
            SetSolidBrush(dark, "StudioBadgeSimulatedFgBrush", Color.FromArgb(255, 248, 234, 220));
        }
    }

    private static void ApplyStudioLightTokens(ResourceDictionary light, bool isGlass)
    {
        if (isGlass)
        {
            SetSolidBrush(light, "StudioRootSolidFallbackBrush", Color.FromArgb(255, 235, 243, 252));
            SetSolidBrush(light, "StudioSurfacePrimaryBrush", Color.FromArgb(224, 239, 246, 255));
            SetSolidBrush(light, "StudioSurfaceElevatedBrush", Color.FromArgb(242, 255, 255, 255));
            SetSolidBrush(light, "StudioSurfaceSubtleBrush", Color.FromArgb(92, 203, 228, 255));
            SetSolidBrush(light, "StudioCardBorderBrush", Color.FromArgb(176, 168, 208, 240));
            SetSolidBrush(light, "StudioCardBorderHoverBrush", Color.FromArgb(221, 0, 122, 255));
            SetSolidBrush(light, "StudioDividerBrush", Color.FromArgb(56, 32, 80, 128));
            SetSolidBrush(light, "StudioTextPrimaryBrush", Color.FromArgb(255, 13, 22, 34));
            SetSolidBrush(light, "StudioTextSecondaryBrush", Color.FromArgb(255, 38, 62, 89));
            SetSolidBrush(light, "StudioTextMutedBrush", Color.FromArgb(255, 82, 106, 132));
            SetSolidBrush(light, "StudioAccentBrush", Color.FromArgb(255, 0, 102, 214));
            SetSolidBrush(light, "StudioAccentSubtleBrush", Color.FromArgb(64, 0, 122, 255));
            SetSolidBrush(light, "StudioSuccessDotBrush", Color.FromArgb(255, 36, 138, 61));
            SetSolidBrush(light, "StudioBadgeOfficialBgBrush", Color.FromArgb(36, 36, 138, 61));
            SetSolidBrush(light, "StudioBadgeOfficialFgBrush", Color.FromArgb(255, 13, 75, 34));
            SetSolidBrush(light, "StudioBadgeRegistryBgBrush", Color.FromArgb(40, 0, 122, 255));
            SetSolidBrush(light, "StudioBadgeRegistryFgBrush", Color.FromArgb(255, 0, 68, 153));
            SetSolidBrush(light, "StudioBadgeSimulatedBgBrush", Color.FromArgb(40, 82, 106, 132));
            SetSolidBrush(light, "StudioBadgeSimulatedFgBrush", Color.FromArgb(255, 29, 50, 72));
        }
        else
        {
            SetSolidBrush(light, "StudioRootSolidFallbackBrush", Color.FromArgb(255, 248, 234, 220));
            SetSolidBrush(light, "StudioSurfacePrimaryBrush", Color.FromArgb(245, 252, 245, 238));
            SetSolidBrush(light, "StudioSurfaceElevatedBrush", Color.FromArgb(255, 253, 249, 244));
            SetSolidBrush(light, "StudioSurfaceSubtleBrush", Color.FromArgb(56, 243, 210, 175));
            SetSolidBrush(light, "StudioCardBorderBrush", Color.FromArgb(68, 9, 37, 28));
            SetSolidBrush(light, "StudioCardBorderHoverBrush", Color.FromArgb(119, 165, 87, 4));
            SetSolidBrush(light, "StudioDividerBrush", Color.FromArgb(44, 9, 37, 28));
            SetSolidBrush(light, "StudioTextPrimaryBrush", Color.FromArgb(255, 9, 37, 28));
            SetSolidBrush(light, "StudioTextSecondaryBrush", Color.FromArgb(255, 31, 65, 53));
            SetSolidBrush(light, "StudioTextMutedBrush", Color.FromArgb(255, 86, 71, 56));
            SetSolidBrush(light, "StudioAccentBrush", Color.FromArgb(255, 165, 87, 4));
            SetSolidBrush(light, "StudioAccentSubtleBrush", Color.FromArgb(82, 243, 210, 175));
            SetSolidBrush(light, "StudioSuccessDotBrush", Color.FromArgb(255, 165, 87, 4));
            SetSolidBrush(light, "StudioBadgeOfficialBgBrush", Color.FromArgb(40, 9, 37, 28));
            SetSolidBrush(light, "StudioBadgeOfficialFgBrush", Color.FromArgb(255, 9, 37, 28));
            SetSolidBrush(light, "StudioBadgeRegistryBgBrush", Color.FromArgb(51, 165, 87, 4));
            SetSolidBrush(light, "StudioBadgeRegistryFgBrush", Color.FromArgb(255, 122, 62, 2));
            SetSolidBrush(light, "StudioBadgeSimulatedBgBrush", Color.FromArgb(85, 243, 210, 175));
            SetSolidBrush(light, "StudioBadgeSimulatedFgBrush", Color.FromArgb(255, 9, 37, 28));
        }
    }

    private static void SetSolidBrush(ResourceDictionary dict, string key, Color color)
    {
        if (dict.TryGetValue(key, out var value) && value is SolidColorBrush brush)
        {
            brush.Color = color;
        }
    }

    private void UpdatePanelFallback()
    {
        if (_window is null || _rootElement is not Panel panel)
        {
            return;
        }

        if (_window.SystemBackdrop is null)
        {
            var isLight = CurrentThemeMode == AppThemeMode.Light ||
                          (CurrentThemeMode == AppThemeMode.System && _rootElement.ActualTheme == ElementTheme.Light);
            panel.Background = _currentPreset == ShellStylePreset.Glass
                ? new SolidColorBrush(isLight
                    ? Color.FromArgb(255, 235, 243, 252)
                    : Color.FromArgb(255, 7, 19, 38))
                : new SolidColorBrush(isLight
                    ? Color.FromArgb(255, 248, 234, 220)
                    : Color.FromArgb(255, 13, 30, 24));
        }
        else
        {
            panel.Background = new SolidColorBrush(Colors.Transparent);
        }
    }

    public void SyncTitleBarColors()
    {
        if (_window is null || _rootElement is null || !AppWindowTitleBar.IsCustomizationSupported())
        {
            return;
        }

        var titleBar = _window.AppWindow.TitleBar;
        var isDark = _rootElement.ActualTheme == ElementTheme.Dark;
        var isGlass = _currentPreset == ShellStylePreset.Glass;

        titleBar.BackgroundColor = Colors.Transparent;
        titleBar.InactiveBackgroundColor = Colors.Transparent;
        titleBar.ButtonBackgroundColor = Colors.Transparent;
        titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;

        if (isGlass)
        {
            if (isDark)
            {
                titleBar.ButtonForegroundColor = Color.FromArgb(255, 247, 251, 255);
                titleBar.ButtonHoverForegroundColor = Color.FromArgb(255, 255, 255, 255);
                titleBar.ButtonHoverBackgroundColor = Color.FromArgb(46, 148, 212, 255);
                titleBar.ButtonPressedForegroundColor = Color.FromArgb(255, 200, 234, 255);
                titleBar.ButtonPressedBackgroundColor = Color.FromArgb(72, 10, 132, 255);
                titleBar.ButtonInactiveForegroundColor = Color.FromArgb(255, 152, 184, 218);
            }
            else
            {
                titleBar.ButtonForegroundColor = Color.FromArgb(255, 13, 22, 34);
                titleBar.ButtonHoverForegroundColor = Color.FromArgb(255, 0, 102, 204);
                titleBar.ButtonHoverBackgroundColor = Color.FromArgb(52, 190, 224, 255);
                titleBar.ButtonPressedForegroundColor = Color.FromArgb(255, 0, 122, 255);
                titleBar.ButtonPressedBackgroundColor = Color.FromArgb(64, 0, 122, 255);
                titleBar.ButtonInactiveForegroundColor = Color.FromArgb(255, 88, 110, 136);
            }

            return;
        }

        if (isDark)
        {
            titleBar.ButtonForegroundColor = Color.FromArgb(255, 248, 234, 220);
            titleBar.ButtonHoverForegroundColor = Color.FromArgb(255, 248, 234, 220);
            titleBar.ButtonHoverBackgroundColor = Color.FromArgb(38, 243, 210, 175);
            titleBar.ButtonPressedForegroundColor = Color.FromArgb(255, 243, 210, 175);
            titleBar.ButtonPressedBackgroundColor = Color.FromArgb(64, 165, 87, 4);
            titleBar.ButtonInactiveForegroundColor = Color.FromArgb(255, 196, 168, 139);
        }
        else
        {
            titleBar.ButtonForegroundColor = Color.FromArgb(255, 9, 37, 28);
            titleBar.ButtonHoverForegroundColor = Color.FromArgb(255, 9, 37, 28);
            titleBar.ButtonHoverBackgroundColor = Color.FromArgb(44, 243, 210, 175);
            titleBar.ButtonPressedForegroundColor = Color.FromArgb(255, 165, 87, 4);
            titleBar.ButtonPressedBackgroundColor = Color.FromArgb(54, 165, 87, 4);
            titleBar.ButtonInactiveForegroundColor = Color.FromArgb(255, 104, 89, 74);
        }
    }
}
