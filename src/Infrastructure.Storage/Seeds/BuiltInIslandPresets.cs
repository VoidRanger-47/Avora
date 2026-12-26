using WinPersonalization.Core.Models;

namespace WinPersonalization.Storage.Seeds;

public static class BuiltInIslandPresets
{
    public static IReadOnlyList<DynamicIslandPreset> CreateAll()
    {
        var now = DateTimeOffset.UtcNow;
        return
        [
            new DynamicIslandPreset
            {
                Id = "fluent-dark-pill",
                Name = "Fluent Dark Pill",
                Description = "Balanced top-center capsule synced automatically with your active desktop theme.",
                Author = "Built-in Starter",
                IsBuiltIn = true,
                ModifiedUtc = now,
                Config = new DynamicIslandConfig
                {
                    FollowActiveTheme = true,
                    VisualStyle = IslandVisualStyle.FluentPill,
                    CompactWidth = 224,
                    CompactHeight = 34,
                    ExpandedWidth = 468,
                    ExpandedHeight = 252,
                    CornerRadius = 17,
                    Anchor = IslandAnchorPosition.TopCenter,
                    OffsetY = 12,
                    Opacity = 0.94
                }
            },
            new DynamicIslandPreset
            {
                Id = "minimal-glass-capsule",
                Name = "Minimal Glass Capsule",
                Description = "Compact low-profile translucent capsule with reduced padding for minimal distractions.",
                Author = "Built-in Starter",
                IsBuiltIn = true,
                ModifiedUtc = now,
                Config = new DynamicIslandConfig
                {
                    FollowActiveTheme = false,
                    VisualStyle = IslandVisualStyle.GlassCapsule,
                    CompactWidth = 208,
                    CompactHeight = 32,
                    ExpandedWidth = 456,
                    ExpandedHeight = 246,
                    CornerRadius = 16,
                    Anchor = IslandAnchorPosition.TopCenter,
                    OffsetY = 10,
                    BackgroundHex = "#101318",
                    BorderHex = "#48FFFFFF",
                    AccentHex = "#0A84FF",
                    TextHex = "#F6F6F8",
                    Opacity = 0.90,
                    BlurStrength = 0.85
                }
            },
            new DynamicIslandPreset
            {
                Id = "theme-synced-bar",
                Name = "Theme-Synced Studio Bar",
                Description = "Crisp architectural bar with sharper geometry matching Theme Studio corner radii.",
                Author = "Built-in Starter",
                IsBuiltIn = true,
                ModifiedUtc = now,
                Config = new DynamicIslandConfig
                {
                    FollowActiveTheme = true,
                    VisualStyle = IslandVisualStyle.ThemeMatched,
                    CompactWidth = 248,
                    CompactHeight = 36,
                    ExpandedWidth = 476,
                    ExpandedHeight = 258,
                    CornerRadius = 12,
                    Anchor = IslandAnchorPosition.TopCenter,
                    OffsetY = 14,
                    Opacity = 0.96
                }
            },
            new DynamicIslandPreset
            {
                Id = "bloom-top-notch",
                Name = "Bloom Top Notch",
                Description = "Bloom-inspired screen-top notch with flat top bezel, spring hover-expand, wheel lens cycling, and 6-band WASAPI visualizer.",
                Author = "Built-in Starter",
                IsBuiltIn = true,
                ModifiedUtc = now,
                Config = new DynamicIslandConfig
                {
                    FollowActiveTheme = true,
                    VisualStyle = IslandVisualStyle.BloomNotch,
                    CompactWidth = 236,
                    CompactHeight = 36,
                    ExpandedWidth = 486,
                    ExpandedHeight = 264,
                    CornerRadius = 20,
                    Anchor = IslandAnchorPosition.TopCenter,
                    OffsetY = 0,
                    Opacity = 0.96,
                    ExpandOnHover = true,
                    ExpansionSpeed = IslandExpansionSpeed.Smooth
                }
            }
        ];
    }

    public static IReadOnlyList<CustomShortcutItem> CreateDefaultShortcuts() =>
    [
        new CustomShortcutItem { Id = "sc-terminal", Label = "Terminal", Target = "wt.exe", IconGlyph = "\uE756" },
        new CustomShortcutItem { Id = "sc-explorer", Label = "Files", Target = "explorer.exe", IconGlyph = "\uE8B7" },
        new CustomShortcutItem { Id = "sc-settings", Label = "Win Settings", Target = "ms-settings:", IconGlyph = "\uE713" },
        new CustomShortcutItem { Id = "sc-notepad", Label = "Notes", Target = "notepad.exe", IconGlyph = "\uE70B" }
    ];
}
