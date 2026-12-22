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
    private ShellStylePreset _currentPreset = ShellStylePreset.Nothing;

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
            resources["SystemAccentColor"] = Color.FromArgb(255, 215, 25, 32);
            SetSolidBrush(resources, "AccentFillColorDefaultBrush", Color.FromArgb(255, 215, 25, 32));
            SetSolidBrush(resources, "AccentFillColorSecondaryBrush", Color.FromArgb(255, 230, 43, 50));
            SetSolidBrush(resources, "AccentFillColorTertiaryBrush", Color.FromArgb(255, 179, 20, 26));
            SetSolidBrush(resources, "AccentButtonBackground", Color.FromArgb(255, 215, 25, 32));
            SetSolidBrush(resources, "AccentButtonBackgroundPointerOver", Color.FromArgb(255, 235, 45, 52));
            SetSolidBrush(resources, "AccentButtonBackgroundPressed", Color.FromArgb(255, 176, 19, 25));
            SetSolidBrush(resources, "AccentButtonForeground", Color.FromArgb(255, 255, 255, 255));
            SetSolidBrush(resources, "AccentButtonForegroundPointerOver", Color.FromArgb(255, 255, 255, 255));
            SetSolidBrush(resources, "AccentButtonForegroundPressed", Color.FromArgb(255, 255, 228, 230));
            SetSolidBrush(resources, "ToggleSwitchFillOn", Color.FromArgb(255, 215, 25, 32));
            SetSolidBrush(resources, "ToggleSwitchFillOnPointerOver", Color.FromArgb(255, 235, 45, 52));
            SetSolidBrush(resources, "ToggleSwitchFillOnPressed", Color.FromArgb(255, 176, 19, 25));
            SetSolidBrush(resources, "ToggleSwitchKnobFillOn", Color.FromArgb(255, 255, 255, 255));
            SetSolidBrush(resources, "SliderTrackValueFill", Color.FromArgb(255, 215, 25, 32));
            SetSolidBrush(resources, "SliderTrackValueFillPointerOver", Color.FromArgb(255, 235, 45, 52));
            SetSolidBrush(resources, "SliderThumbBackground", Color.FromArgb(255, 244, 244, 246));
            SetSolidBrush(resources, "SliderThumbBackgroundPointerOver", Color.FromArgb(255, 255, 255, 255));
            SetSolidBrush(resources, "NavigationViewSelectionIndicatorForeground", Color.FromArgb(255, 215, 25, 32));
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
            SetSolidBrush(dark, "StudioRootSolidFallbackBrush", Color.FromArgb(255, 8, 20, 38));
            SetSolidBrush(dark, "StudioSurfacePrimaryBrush", Color.FromArgb(106, 16, 32, 56));
            SetSolidBrush(dark, "StudioSurfaceElevatedBrush", Color.FromArgb(88, 28, 52, 86));
            SetSolidBrush(dark, "StudioSurfaceSubtleBrush", Color.FromArgb(46, 178, 224, 255));
            SetSolidBrush(dark, "StudioCardBorderBrush", Color.FromArgb(138, 212, 240, 255));
            SetSolidBrush(dark, "StudioCardBorderHoverBrush", Color.FromArgb(228, 240, 250, 255));
            SetSolidBrush(dark, "StudioDividerBrush", Color.FromArgb(72, 198, 232, 255));
            SetSolidBrush(dark, "StudioTextPrimaryBrush", Color.FromArgb(255, 247, 251, 255));
            SetSolidBrush(dark, "StudioTextSecondaryBrush", Color.FromArgb(255, 206, 228, 250));
            SetSolidBrush(dark, "StudioTextMutedBrush", Color.FromArgb(255, 152, 184, 218));
            SetSolidBrush(dark, "StudioAccentBrush", Color.FromArgb(255, 90, 200, 250));
            SetSolidBrush(dark, "StudioAccentSubtleBrush", Color.FromArgb(92, 10, 132, 255));
            SetSolidBrush(dark, "StudioPrimaryButtonBgBrush", Color.FromArgb(245, 240, 248, 255));
            SetSolidBrush(dark, "StudioPrimaryButtonFgBrush", Color.FromArgb(255, 10, 22, 38));
            SetSolidBrush(dark, "StudioPrimaryButtonHoverBrush", Color.FromArgb(255, 214, 236, 255));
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
            SetSolidBrush(dark, "StudioRootSolidFallbackBrush", Color.FromArgb(255, 14, 16, 15));
            SetSolidBrush(dark, "StudioSurfacePrimaryBrush", Color.FromArgb(238, 20, 23, 22));
            SetSolidBrush(dark, "StudioSurfaceElevatedBrush", Color.FromArgb(245, 27, 31, 30));
            SetSolidBrush(dark, "StudioSurfaceSubtleBrush", Color.FromArgb(16, 232, 229, 218));
            SetSolidBrush(dark, "StudioCardBorderBrush", Color.FromArgb(28, 232, 229, 218));
            SetSolidBrush(dark, "StudioCardBorderHoverBrush", Color.FromArgb(60, 232, 229, 218));
            SetSolidBrush(dark, "StudioDividerBrush", Color.FromArgb(26, 232, 229, 218));
            SetSolidBrush(dark, "StudioTextPrimaryBrush", Color.FromArgb(255, 237, 234, 224));
            SetSolidBrush(dark, "StudioTextSecondaryBrush", Color.FromArgb(255, 166, 166, 158));
            SetSolidBrush(dark, "StudioTextMutedBrush", Color.FromArgb(255, 111, 114, 108));
            SetSolidBrush(dark, "StudioAccentBrush", Color.FromArgb(255, 215, 25, 32));
            SetSolidBrush(dark, "StudioAccentSubtleBrush", Color.FromArgb(36, 215, 25, 32));
            SetSolidBrush(dark, "StudioPrimaryButtonBgBrush", Color.FromArgb(255, 237, 234, 224));
            SetSolidBrush(dark, "StudioPrimaryButtonFgBrush", Color.FromArgb(255, 18, 21, 20));
            SetSolidBrush(dark, "StudioPrimaryButtonHoverBrush", Color.FromArgb(255, 222, 219, 208));
            SetSolidBrush(dark, "StudioSuccessDotBrush", Color.FromArgb(255, 52, 211, 153));
            SetSolidBrush(dark, "StudioBadgeOfficialBgBrush", Color.FromArgb(22, 232, 229, 218));
            SetSolidBrush(dark, "StudioBadgeOfficialFgBrush", Color.FromArgb(255, 237, 234, 224));
            SetSolidBrush(dark, "StudioBadgeRegistryBgBrush", Color.FromArgb(36, 215, 25, 32));
            SetSolidBrush(dark, "StudioBadgeRegistryFgBrush", Color.FromArgb(255, 255, 228, 230));
            SetSolidBrush(dark, "StudioBadgeSimulatedBgBrush", Color.FromArgb(18, 232, 229, 218));
            SetSolidBrush(dark, "StudioBadgeSimulatedFgBrush", Color.FromArgb(255, 182, 182, 174));
        }
    }

    private static void ApplyStudioLightTokens(ResourceDictionary light, bool isGlass)
    {
        if (isGlass)
        {
            SetSolidBrush(light, "StudioRootSolidFallbackBrush", Color.FromArgb(255, 226, 240, 255));
            SetSolidBrush(light, "StudioSurfacePrimaryBrush", Color.FromArgb(132, 242, 249, 255));
            SetSolidBrush(light, "StudioSurfaceElevatedBrush", Color.FromArgb(156, 255, 255, 255));
            SetSolidBrush(light, "StudioSurfaceSubtleBrush", Color.FromArgb(88, 212, 234, 255));
            SetSolidBrush(light, "StudioCardBorderBrush", Color.FromArgb(218, 255, 255, 255));
            SetSolidBrush(light, "StudioCardBorderHoverBrush", Color.FromArgb(236, 0, 122, 255));
            SetSolidBrush(light, "StudioDividerBrush", Color.FromArgb(62, 32, 80, 128));
            SetSolidBrush(light, "StudioTextPrimaryBrush", Color.FromArgb(255, 13, 22, 34));
            SetSolidBrush(light, "StudioTextSecondaryBrush", Color.FromArgb(255, 38, 62, 89));
            SetSolidBrush(light, "StudioTextMutedBrush", Color.FromArgb(255, 82, 106, 132));
            SetSolidBrush(light, "StudioAccentBrush", Color.FromArgb(255, 0, 102, 214));
            SetSolidBrush(light, "StudioAccentSubtleBrush", Color.FromArgb(64, 0, 122, 255));
            SetSolidBrush(light, "StudioPrimaryButtonBgBrush", Color.FromArgb(255, 13, 22, 34));
            SetSolidBrush(light, "StudioPrimaryButtonFgBrush", Color.FromArgb(255, 245, 250, 255));
            SetSolidBrush(light, "StudioPrimaryButtonHoverBrush", Color.FromArgb(255, 32, 48, 70));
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
            SetSolidBrush(light, "StudioRootSolidFallbackBrush", Color.FromArgb(255, 222, 219, 208));
            SetSolidBrush(light, "StudioSurfacePrimaryBrush", Color.FromArgb(242, 236, 233, 223));
            SetSolidBrush(light, "StudioSurfaceElevatedBrush", Color.FromArgb(255, 245, 242, 232));
            SetSolidBrush(light, "StudioSurfaceSubtleBrush", Color.FromArgb(15, 27, 30, 28));
            SetSolidBrush(light, "StudioCardBorderBrush", Color.FromArgb(30, 27, 30, 28));
            SetSolidBrush(light, "StudioCardBorderHoverBrush", Color.FromArgb(60, 27, 30, 28));
            SetSolidBrush(light, "StudioDividerBrush", Color.FromArgb(24, 27, 30, 28));
            SetSolidBrush(light, "StudioTextPrimaryBrush", Color.FromArgb(255, 27, 30, 28));
            SetSolidBrush(light, "StudioTextSecondaryBrush", Color.FromArgb(255, 79, 83, 79));
            SetSolidBrush(light, "StudioTextMutedBrush", Color.FromArgb(255, 119, 122, 116));
            SetSolidBrush(light, "StudioAccentBrush", Color.FromArgb(255, 215, 25, 32));
            SetSolidBrush(light, "StudioAccentSubtleBrush", Color.FromArgb(30, 215, 25, 32));
            SetSolidBrush(light, "StudioPrimaryButtonBgBrush", Color.FromArgb(255, 27, 30, 28));
            SetSolidBrush(light, "StudioPrimaryButtonFgBrush", Color.FromArgb(255, 237, 234, 224));
            SetSolidBrush(light, "StudioPrimaryButtonHoverBrush", Color.FromArgb(255, 45, 50, 47));
            SetSolidBrush(light, "StudioSuccessDotBrush", Color.FromArgb(255, 31, 122, 77));
            SetSolidBrush(light, "StudioBadgeOfficialBgBrush", Color.FromArgb(18, 27, 30, 28));
            SetSolidBrush(light, "StudioBadgeOfficialFgBrush", Color.FromArgb(255, 27, 30, 28));
            SetSolidBrush(light, "StudioBadgeRegistryBgBrush", Color.FromArgb(30, 215, 25, 32));
            SetSolidBrush(light, "StudioBadgeRegistryFgBrush", Color.FromArgb(255, 158, 17, 23));
            SetSolidBrush(light, "StudioBadgeSimulatedBgBrush", Color.FromArgb(18, 27, 30, 28));
            SetSolidBrush(light, "StudioBadgeSimulatedFgBrush", Color.FromArgb(255, 62, 66, 62));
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
                    ? Color.FromArgb(255, 222, 219, 208)
                    : Color.FromArgb(255, 14, 16, 15));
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
            titleBar.ButtonForegroundColor = Color.FromArgb(255, 246, 246, 248);
            titleBar.ButtonHoverForegroundColor = Color.FromArgb(255, 255, 255, 255);
            titleBar.ButtonHoverBackgroundColor = Color.FromArgb(28, 255, 255, 255);
            titleBar.ButtonPressedForegroundColor = Color.FromArgb(255, 255, 255, 255);
            titleBar.ButtonPressedBackgroundColor = Color.FromArgb(64, 215, 25, 32);
            titleBar.ButtonInactiveForegroundColor = Color.FromArgb(255, 130, 130, 140);
        }
        else
        {
            titleBar.ButtonForegroundColor = Color.FromArgb(255, 12, 12, 14);
            titleBar.ButtonHoverForegroundColor = Color.FromArgb(255, 0, 0, 0);
            titleBar.ButtonHoverBackgroundColor = Color.FromArgb(24, 0, 0, 0);
            titleBar.ButtonPressedForegroundColor = Color.FromArgb(255, 215, 25, 32);
            titleBar.ButtonPressedBackgroundColor = Color.FromArgb(44, 215, 25, 32);
            titleBar.ButtonInactiveForegroundColor = Color.FromArgb(255, 110, 110, 118);
        }
    }
}
