using WinPersonalization.Core.Models;

namespace WinPersonalization.DynamicIsland;

/// <summary>
/// Derives Dynamic Island colors, typography, and geometry from the active desktop theme
/// when FollowActiveTheme is enabled, while keeping user layout dimensions intact.
/// </summary>
public static class IslandThemeMapper
{
    public static DynamicIslandConfig ResolveEffectiveConfig(DynamicIslandConfig baseConfig, ThemeManifest? activeTheme)
    {
        var copy = new DynamicIslandConfig
        {
            FollowActiveTheme = baseConfig.FollowActiveTheme,
            VisualStyle = baseConfig.VisualStyle,
            CompactWidth = baseConfig.CompactWidth,
            CompactHeight = baseConfig.CompactHeight,
            ExpandedWidth = baseConfig.ExpandedWidth,
            ExpandedHeight = baseConfig.ExpandedHeight,
            CornerRadius = baseConfig.CornerRadius,
            Anchor = baseConfig.Anchor,
            MonitorIndex = baseConfig.MonitorIndex,
            OffsetX = baseConfig.OffsetX,
            OffsetY = baseConfig.OffsetY,
            BackgroundHex = baseConfig.BackgroundHex,
            BorderHex = baseConfig.BorderHex,
            AccentHex = baseConfig.AccentHex,
            TextHex = baseConfig.TextHex,
            SecondaryTextHex = baseConfig.SecondaryTextHex,
            IconHex = baseConfig.IconHex,
            Opacity = baseConfig.Opacity,
            BlurStrength = baseConfig.BlurStrength,
            ShadowEnabled = baseConfig.ShadowEnabled,
            ShadowOpacity = baseConfig.ShadowOpacity,
            FontFamily = baseConfig.FontFamily,
            FontSize = baseConfig.FontSize,
            OrbSlot = baseConfig.OrbSlot,
            ArtGlyphSlot = baseConfig.ArtGlyphSlot,
            TitleClockSlot = baseConfig.TitleClockSlot,
            DateBadgeSlot = baseConfig.DateBadgeSlot,
            VisualizerSlot = baseConfig.VisualizerSlot,
            ExpandedTabBarTop = baseConfig.ExpandedTabBarTop,
            AlwaysOnTop = baseConfig.AlwaysOnTop,
            AutoHideWhenIdle = baseConfig.AutoHideWhenIdle,
            ExpandOnHover = baseConfig.ExpandOnHover,
            AutoCollapseSeconds = baseConfig.AutoCollapseSeconds,
            DefaultNotificationSeconds = baseConfig.DefaultNotificationSeconds,
            ExpandOnHighPriority = baseConfig.ExpandOnHighPriority,
            SuppressInFullscreen = baseConfig.SuppressInFullscreen,
            PrivacyRedactInNotifications = baseConfig.PrivacyRedactInNotifications,
            ExpansionSpeed = baseConfig.ExpansionSpeed,
            ExcludedProcessNames = [.. baseConfig.ExcludedProcessNames],
            Modules = baseConfig.Modules.Select(m => new IslandModulePreference
            {
                ModuleId = m.ModuleId,
                DisplayName = m.DisplayName,
                IsEnabled = m.IsEnabled,
                ShowInCompactMode = m.ShowInCompactMode,
                PriorityWeight = m.PriorityWeight
            }).ToList()
        };

        if (copy.FollowActiveTheme && activeTheme is not null)
        {
            copy.BackgroundHex = activeTheme.Colors.Surface;
            copy.BorderHex = activeTheme.WindowAppearance.BorderColor;
            copy.AccentHex = activeTheme.Colors.Accent;
            copy.TextHex = activeTheme.Colors.Text;
            copy.IconHex = activeTheme.Colors.Text;
            copy.FontFamily = activeTheme.Typography.FontFamily;
            copy.ShadowEnabled = activeTheme.WindowAppearance.Shadows.Enabled;
            copy.ShadowOpacity = activeTheme.WindowAppearance.Shadows.Opacity;

            if (copy.VisualStyle == IslandVisualStyle.ThemeMatched)
            {
                copy.CornerRadius = Math.Clamp(activeTheme.WindowAppearance.CornerRadius * 1.4, 8, 28);
            }
        }

        return copy;
    }
}
