using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.UI;
using WinPersonalization.App.Helpers;
using WinPersonalization.Core.Models;

namespace WinPersonalization.App.Controls;

public sealed partial class DesktopPreviewControl : UserControl
{
    public static readonly DependencyProperty PreviewThemeProperty =
        DependencyProperty.Register(
            nameof(PreviewTheme),
            typeof(ThemeManifest),
            typeof(DesktopPreviewControl),
            new PropertyMetadata(null, OnPreviewChanged));

    public static readonly DependencyProperty ShowCapabilityBadgesProperty =
        DependencyProperty.Register(
            nameof(ShowCapabilityBadges),
            typeof(bool),
            typeof(DesktopPreviewControl),
            new PropertyMetadata(true, OnPreviewChanged));

    public DesktopPreviewControl()
    {
        InitializeComponent();
        Loaded += (_, _) => ApplyThemeToVisuals();
        SizeChanged += (_, e) => UpdateResponsiveLayout(e.NewSize.Width);
    }

    private void UpdateResponsiveLayout(double width)
    {
        if (width <= 0) return;
        SimulatedWidgetCard.Visibility = width < 600 ? Visibility.Collapsed : Visibility.Visible;
        DesktopIconsColumn.Visibility = width < 430 ? Visibility.Collapsed : Visibility.Visible;
        var ultraCompact = width < 320;
        CaptionControl1.Visibility = ultraCompact ? Visibility.Collapsed : Visibility.Visible;
        CaptionControl2.Visibility = ultraCompact ? Visibility.Collapsed : Visibility.Visible;
        CaptionControl3.Visibility = ultraCompact ? Visibility.Collapsed : Visibility.Visible;
        SimulatedWindowTitleText.TextTrimming = TextTrimming.CharacterEllipsis;
    }

    public ThemeManifest? PreviewTheme
    {
        get => (ThemeManifest?)GetValue(PreviewThemeProperty);
        set => SetValue(PreviewThemeProperty, value);
    }

    public bool ShowCapabilityBadges
    {
        get => (bool)GetValue(ShowCapabilityBadgesProperty);
        set => SetValue(ShowCapabilityBadgesProperty, value);
    }

    private static void OnPreviewChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is DesktopPreviewControl control)
        {
            control.ApplyThemeToVisuals();
        }
    }

    public void RefreshVisuals() => ApplyThemeToVisuals();

    private void ApplyThemeToVisuals()
    {
        CapabilityLegendStrip.Visibility = ShowCapabilityBadges ? Visibility.Visible : Visibility.Collapsed;
        WidgetSimulatedTag.Visibility = ShowCapabilityBadges ? Visibility.Visible : Visibility.Collapsed;
        TaskbarSimulatedNote.Visibility = ShowCapabilityBadges ? Visibility.Visible : Visibility.Collapsed;

        var theme = PreviewTheme;
        if (theme is null)
        {
            return;
        }

        var bg = ColorConversionHelper.ParseHexColor(theme.Colors.Background, Color.FromArgb(255, 9, 37, 28));
        var surface = ColorConversionHelper.ParseHexColor(theme.Colors.Surface, Color.FromArgb(255, 13, 45, 35));
        var primary = ColorConversionHelper.ParseHexColor(theme.Colors.Primary, Color.FromArgb(255, 14, 49, 38));
        var secondary = ColorConversionHelper.ParseHexColor(theme.Colors.Secondary, Color.FromArgb(255, 22, 68, 53));
        var accent = ColorConversionHelper.ParseHexColor(theme.Colors.Accent, Color.FromArgb(255, 165, 87, 4));
        var text = ColorConversionHelper.ParseHexColor(theme.Colors.Text, Color.FromArgb(255, 248, 234, 220));
        var border = ColorConversionHelper.ParseHexColor(theme.WindowAppearance.BorderColor, Color.FromArgb(255, 37, 88, 70));

        var wallPrimary = ColorConversionHelper.ParseHexColor(theme.Wallpaper.PrimaryColor, bg);
        var wallSecondary = ColorConversionHelper.ParseHexColor(theme.Wallpaper.SecondaryColor, primary);
        var wallGlow = ColorConversionHelper.ParseHexColor(theme.Wallpaper.AccentGlowColor, accent);

        // 1. Wallpaper Gradient
        WallpaperSurface.Background = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 1),
            GradientStops =
            {
                new GradientStop { Color = wallPrimary, Offset = 0.0 },
                new GradientStop { Color = theme.Wallpaper.Kind == WallpaperKind.Solid ? wallPrimary : wallSecondary, Offset = 1.0 }
            }
        };

        AtmosphericHighlight.Background = new LinearGradientBrush
        {
            StartPoint = new Point(1, 0),
            EndPoint = new Point(0.25, 0.85),
            GradientStops =
            {
                new GradientStop { Color = ColorConversionHelper.WithOpacity(wallGlow, 0.32), Offset = 0.0 },
                new GradientStop { Color = ColorConversionHelper.WithOpacity(wallGlow, 0.0), Offset = 0.75 }
            }
        };

        // 2. Desktop icons & wallpaper text contrast
        var wallpaperTextBrush = new SolidColorBrush(ColorConversionHelper.IsLightColor(wallPrimary)
            ? Color.FromArgb(255, 9, 37, 28)
            : Color.FromArgb(255, 248, 234, 220));
        var iconTileBrush = new SolidColorBrush(ColorConversionHelper.WithOpacity(surface, 0.85));
        var iconGlyphBrush = new SolidColorBrush(ColorConversionHelper.IsLightColor(surface)
            ? accent
            : Color.FromArgb(255, 243, 210, 175));

        foreach (var tile in new[] { IconTile1, IconTile2, IconTile3 })
        {
            tile.Background = iconTileBrush;
        }
        foreach (var glyph in new[] { IconGlyph1, IconGlyph2, IconGlyph3 })
        {
            glyph.Foreground = iconGlyphBrush;
        }
        foreach (var label in new[] { IconLabel1, IconLabel2, IconLabel3 })
        {
            label.Foreground = wallpaperTextBrush;
        }

        // 3. Simulated Window Appearance
        var isLiquidGlass = theme.Id.Contains("glass", StringComparison.OrdinalIgnoreCase);
        var isLightGlass = isLiquidGlass && ColorConversionHelper.IsLightColor(surface);
        var windowRadius = Math.Clamp(theme.WindowAppearance.CornerRadius, 0, 20);
        SimulatedWindowFrame.CornerRadius = new CornerRadius(windowRadius);
        SimulatedWindowFrame.BorderThickness = new Thickness(isLiquidGlass
            ? Math.Clamp(theme.WindowAppearance.BorderThickness, 1.2, 2.2)
            : Math.Clamp(theme.WindowAppearance.BorderThickness, 0, 3));

        if (isLiquidGlass)
        {
            var palette = FloatingShell.ShellThemePalette.Resolve(theme, Core.Models.ShellStylePreset.Glass);
            SimulatedWindowFrame.BorderBrush = palette.BorderBrush;
            SimulatedWindowFrame.Background = palette.SurfaceBrush;
            SimulatedWindowTitleBar.Background = new SolidColorBrush(ColorConversionHelper.WithOpacity(
                isLightGlass ? Color.FromArgb(255, 255, 255, 255) : Color.FromArgb(255, 28, 52, 84),
                0.76));
        }
        else
        {
            SimulatedWindowFrame.BorderBrush = new SolidColorBrush(border);
            SimulatedWindowFrame.Background = new SolidColorBrush(
                ColorConversionHelper.WithOpacity(surface, theme.WindowAppearance.Transparency.WindowOpacity));
            SimulatedWindowTitleBar.Background = new SolidColorBrush(
                ColorConversionHelper.WithOpacity(primary, Math.Min(1.0, theme.WindowAppearance.Transparency.WindowOpacity + 0.04)));
        }
        SimulatedWindowTitleBar.CornerRadius = new CornerRadius(windowRadius, windowRadius, 0, 0);

        var shadowAlpha = theme.WindowAppearance.Shadows.Enabled
            ? Math.Clamp(theme.WindowAppearance.Shadows.Opacity * 0.55, 0.05, 0.45)
            : 0.0;
        WindowShadowLayer.CornerRadius = new CornerRadius(windowRadius + 2);
        WindowShadowLayer.Background = new SolidColorBrush(Color.FromArgb((byte)Math.Round(shadowAlpha * 255), 0, 0, 0));

        var textBrush = new SolidColorBrush(text);
        var mutedTextColor = isLiquidGlass
            ? (isLightGlass ? Color.FromArgb(255, 52, 80, 110) : Color.FromArgb(255, 190, 220, 248))
            : (ColorConversionHelper.IsLightColor(surface)
                ? Color.FromArgb(255, 31, 65, 53)
                : Color.FromArgb(255, 243, 210, 175));
        var mutedTextBrush = new SolidColorBrush(mutedTextColor);
        SimulatedWindowTitleText.Foreground = textBrush;
        WindowAccentDot.Background = new SolidColorBrush(accent);

        var captionColor = ColorConversionHelper.Blend(text, primary, 0.25);
        CaptionControl1.Background = new SolidColorBrush(captionColor);
        CaptionControl2.Background = new SolidColorBrush(captionColor);
        CaptionControl3.Background = new SolidColorBrush(accent);

        // 4. Typography
        var font = SafeFontFamily(theme.Typography.FontFamily, "Segoe UI Variable Text");
        var mono = SafeFontFamily(theme.Typography.MonoFontFamily, "Cascadia Mono, Consolas");
        var bodySize = Math.Clamp(theme.Typography.BaseFontSize, 11, 18);
        var headingSize = Math.Round(bodySize * Math.Clamp(theme.Typography.HeadingScale, 1.1, 1.8), 1);

        PreviewHeadingText.Text = theme.Name;
        PreviewHeadingText.FontFamily = font;
        PreviewHeadingText.FontSize = headingSize;
        PreviewHeadingText.Foreground = textBrush;

        PreviewBodyText.FontFamily = font;
        PreviewBodyText.FontSize = Math.Max(11.5, bodySize - 1.5);
        PreviewBodyText.Foreground = mutedTextBrush;

        PreviewPrimaryButton.Background = new SolidColorBrush(accent);
        PreviewPrimaryButtonText.Foreground = new SolidColorBrush(
            ColorConversionHelper.IsLightColor(accent)
                ? Color.FromArgb(255, 9, 37, 28)
                : Color.FromArgb(255, 248, 234, 220));

        PreviewSecondaryChip.Background = new SolidColorBrush(secondary);
        PreviewSecondaryChipText.Foreground = textBrush;

        PreviewMetaStrip.Background = new SolidColorBrush(ColorConversionHelper.WithOpacity(primary, 0.65));
        PreviewMonoMetaText.FontFamily = mono;
        PreviewMonoMetaText.Foreground = mutedTextBrush;
        PreviewMonoMetaText.Text = $"{theme.Colors.Accent} • {theme.WindowAppearance.BackdropStyle} • R{windowRadius:0}px • {theme.Typography.FontFamily}";

        // 5. Desktop Widget Card
        var showWidget = theme.Widgets.ShowClockWidget || theme.Widgets.ShowSystemWidget;
        SimulatedWidgetCard.Visibility = showWidget ? Visibility.Visible : Visibility.Collapsed;
        if (showWidget)
        {
            SimulatedWidgetCard.CornerRadius = new CornerRadius(Math.Clamp(theme.Widgets.CornerRadius, 0, 20));
            if (isLiquidGlass)
            {
                var palette = FloatingShell.ShellThemePalette.Resolve(theme, Core.Models.ShellStylePreset.Glass);
                SimulatedWidgetCard.Background = palette.CardBrush;
                SimulatedWidgetCard.BorderBrush = palette.BorderBrush;
            }
            else
            {
                SimulatedWidgetCard.Background = new SolidColorBrush(ColorConversionHelper.WithOpacity(surface, theme.Widgets.Opacity));
                SimulatedWidgetCard.BorderBrush = new SolidColorBrush(border);
            }

            WidgetClockSection.Visibility = theme.Widgets.ShowClockWidget ? Visibility.Visible : Visibility.Collapsed;
            WidgetTelemetrySection.Visibility = theme.Widgets.ShowSystemWidget ? Visibility.Visible : Visibility.Collapsed;

            WidgetTimeText.Text = DateTime.Now.ToString("HH:mm");
            WidgetTimeText.FontFamily = font;
            WidgetTimeText.Foreground = textBrush;

            WidgetDateText.Text = DateTime.Now.ToString("ddd, MMM d");
            WidgetDateText.Foreground = mutedTextBrush;

            WidgetDivider.Background = new SolidColorBrush(border);
            WidgetMetricLabel1.Foreground = mutedTextBrush;
            WidgetMetricValue1.Text = theme.PreferredMode.ToString();
            WidgetMetricValue1.Foreground = textBrush;

            WidgetMetricLabel2.Foreground = mutedTextBrush;
            WidgetMetricValue2.Text = theme.WindowAppearance.BackdropStyle.ToString();
            WidgetMetricValue2.Foreground = mutedTextBrush;
            WidgetSimulatedTag.Foreground = mutedTextBrush;
        }

        // 6. Taskbar
        if (isLiquidGlass)
        {
            var palette = FloatingShell.ShellThemePalette.Resolve(theme, Core.Models.ShellStylePreset.Glass);
            SimulatedTaskbar.Background = palette.SurfaceBrush;
            SimulatedTaskbar.BorderBrush = palette.BorderBrush;
        }
        else
        {
            SimulatedTaskbar.Background = new SolidColorBrush(
                ColorConversionHelper.WithOpacity(bg, theme.WindowAppearance.Transparency.TaskbarOpacity));
            SimulatedTaskbar.BorderBrush = new SolidColorBrush(ColorConversionHelper.WithOpacity(border, 0.65));
        }
        TaskbarSimulatedNote.Foreground = mutedTextBrush;
        TaskbarTrayText.Text = DateTime.Now.ToString("HH:mm");
        TaskbarTrayText.Foreground = textBrush;

        var taskbarTileBrush = new SolidColorBrush(ColorConversionHelper.WithOpacity(secondary, 0.85));
        TaskbarItem1.Background = taskbarTileBrush;
        TaskbarItem2.Background = taskbarTileBrush;
        TaskbarItem3.Background = taskbarTileBrush;
        TaskbarItem4.Background = taskbarTileBrush;
        TaskbarActivePill.Background = new SolidColorBrush(accent);
    }

    private static FontFamily SafeFontFamily(string? name, string fallback)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return new FontFamily(fallback);
        }

        return new FontFamily($"{name}, {fallback}");
    }
}
