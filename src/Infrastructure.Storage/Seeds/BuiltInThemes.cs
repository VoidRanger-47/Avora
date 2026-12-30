using WinPersonalization.Core.Models;

namespace WinPersonalization.Storage.Seeds;

public static class BuiltInThemes
{
    public static IReadOnlyList<ThemeManifest> CreateAll()
    {
        var now = DateTimeOffset.UtcNow;
        return
        [
            new ThemeManifest
            {
                Id = "obsidian-linear",
                Name = "Monochrome Signal",
                Description = "Stark OLED black canvas (#08080A) with crisp monochrome cards, subtle hairline borders, and Signal Red (#D71920) highlights.",
                Author = "Built-in Starter",
                Version = "1.0.0",
                Category = "Minimal",
                IsBuiltIn = true,
                PreferredMode = ThemeModePreference.Dark,
                CreatedUtc = now,
                ModifiedUtc = now,
                Colors = new ThemeColorPalette
                {
                    Primary = "#141418",
                    Secondary = "#202026",
                    Accent = "#D71920",
                    Background = "#08080A",
                    Surface = "#101014",
                    Text = "#F6F6F8"
                },
                WindowAppearance = new WindowAppearanceSettings
                {
                    CornerRadius = 10,
                    BorderThickness = 1,
                    BorderColor = "#2E2E36",
                    BackdropStyle = BackdropStyle.Solid,
                    Transparency = new TransparencySettings { WindowOpacity = 0.96, TaskbarOpacity = 0.90, BlurIntensity = 0.25 },
                    Shadows = new ShadowSettings { Enabled = true, Elevation = 16, Opacity = 0.40 }
                },
                Typography = new TypographySettings
                {
                    FontFamily = "Segoe UI Variable Text",
                    MonoFontFamily = "Cascadia Mono",
                    BaseFontSize = 14,
                    HeadingScale = 1.35
                },
                Wallpaper = new WallpaperSettings
                {
                    Kind = WallpaperKind.Gradient,
                    PrimaryColor = "#060608",
                    SecondaryColor = "#141418",
                    AccentGlowColor = "#D71920",
                    FitMode = "Fill"
                },
                IconPack = new PackReference { PackId = "fluent-monoline", Name = "Fluent Monoline", StyleHint = "Minimal" },
                CursorPack = new PackReference { PackId = "precision-dark", Name = "Precision Dark", StyleHint = "Dark" },
                Widgets = new WidgetLayoutSettings { PresetName = "Minimal Status", ShowClockWidget = true, ShowSystemWidget = true, Opacity = 0.88, CornerRadius = 10 }
            },
            new ThemeManifest
            {
                Id = "nordic-slate",
                Name = "Pine & Sand",
                Description = "Deep botanical forest surfaces paired with warm sand (#F3D2AF) highlights and calm readability.",
                Author = "Built-in Starter",
                Version = "1.0.0",
                Category = "Productivity",
                IsBuiltIn = true,
                PreferredMode = ThemeModePreference.Dark,
                CreatedUtc = now,
                ModifiedUtc = now,
                Colors = new ThemeColorPalette
                {
                    Primary = "#12382B",
                    Secondary = "#1B4C3B",
                    Accent = "#D67A19",
                    Background = "#0B2920",
                    Surface = "#103328",
                    Text = "#F8EADC"
                },
                WindowAppearance = new WindowAppearanceSettings
                {
                    CornerRadius = 12,
                    BorderThickness = 1,
                    BorderColor = "#2B624F",
                    BackdropStyle = BackdropStyle.MicaAlt,
                    Transparency = new TransparencySettings { WindowOpacity = 0.92, TaskbarOpacity = 0.78, BlurIntensity = 0.72 },
                    Shadows = new ShadowSettings { Enabled = true, Elevation = 14, Opacity = 0.34 }
                },
                Typography = new TypographySettings
                {
                    FontFamily = "Segoe UI Variable Text",
                    MonoFontFamily = "Cascadia Mono",
                    BaseFontSize = 14,
                    HeadingScale = 1.30
                },
                Wallpaper = new WallpaperSettings
                {
                    Kind = WallpaperKind.Gradient,
                    PrimaryColor = "#09251C",
                    SecondaryColor = "#1C4F3E",
                    AccentGlowColor = "#F3D2AF",
                    FitMode = "Fill"
                },
                IconPack = new PackReference { PackId = "slate-outline", Name = "Slate Outline", StyleHint = "Clean" },
                CursorPack = new PackReference { PackId = "nord-pointer", Name = "Nord Pointer", StyleHint = "Cool Dark" },
                Widgets = new WidgetLayoutSettings { PresetName = "Developer Telemetry", ShowClockWidget = true, ShowSystemWidget = true, Opacity = 0.86, CornerRadius = 12 }
            },
            new ThemeManifest
            {
                Id = "studio-nocturne",
                Name = "Roasted Bronze",
                Description = "Warm bronze-tinted dark forest theme featuring soft apricot sand (#F3D2AF) controls and ivory contrast.",
                Author = "Built-in Starter",
                Version = "1.0.0",
                Category = "Creative",
                IsBuiltIn = true,
                PreferredMode = ThemeModePreference.Dark,
                CreatedUtc = now,
                ModifiedUtc = now,
                Colors = new ThemeColorPalette
                {
                    Primary = "#262319",
                    Secondary = "#3B2D19",
                    Accent = "#F3D2AF",
                    Background = "#142119",
                    Surface = "#1C291E",
                    Text = "#F8EADC"
                },
                WindowAppearance = new WindowAppearanceSettings
                {
                    CornerRadius = 8,
                    BorderThickness = 1,
                    BorderColor = "#5A4326",
                    BackdropStyle = BackdropStyle.Acrylic,
                    Transparency = new TransparencySettings { WindowOpacity = 0.94, TaskbarOpacity = 0.86, BlurIntensity = 0.55 },
                    Shadows = new ShadowSettings { Enabled = true, Elevation = 18, Opacity = 0.45 }
                },
                Typography = new TypographySettings
                {
                    FontFamily = "Bahnschrift",
                    MonoFontFamily = "Cascadia Mono",
                    BaseFontSize = 14,
                    HeadingScale = 1.32
                },
                Wallpaper = new WallpaperSettings
                {
                    Kind = WallpaperKind.Gradient,
                    PrimaryColor = "#09251C",
                    SecondaryColor = "#422709",
                    AccentGlowColor = "#A55704",
                    FitMode = "Fill"
                },
                IconPack = new PackReference { PackId = "studio-glyph", Name = "Studio Glyph", StyleHint = "Technical" },
                CursorPack = new PackReference { PackId = "precision-dark", Name = "Precision Dark", StyleHint = "Dark" },
                Widgets = new WidgetLayoutSettings { PresetName = "Compact Time", ShowClockWidget = true, ShowSystemWidget = false, Opacity = 0.88, CornerRadius = 8 }
            },
            new ThemeManifest
            {
                Id = "daylight-paper",
                Name = "Ivory Botanical",
                Description = "Sunlit ivory (#F8EADC) canvas with warm sand (#F3D2AF) panels, bronze (#A55704) accents, and crisp pine (#09251C) ink.",
                Author = "Built-in Starter",
                Version = "1.0.0",
                Category = "Light",
                IsBuiltIn = true,
                PreferredMode = ThemeModePreference.Light,
                CreatedUtc = now,
                ModifiedUtc = now,
                Colors = new ThemeColorPalette
                {
                    Primary = "#F3D2AF",
                    Secondary = "#E8C097",
                    Accent = "#A55704",
                    Background = "#F8EADC",
                    Surface = "#FCF4EC",
                    Text = "#09251C"
                },
                WindowAppearance = new WindowAppearanceSettings
                {
                    CornerRadius = 10,
                    BorderThickness = 1,
                    BorderColor = "#D8B894",
                    BackdropStyle = BackdropStyle.Mica,
                    Transparency = new TransparencySettings { WindowOpacity = 0.96, TaskbarOpacity = 0.86, BlurIntensity = 0.60 },
                    Shadows = new ShadowSettings { Enabled = true, Elevation = 12, Opacity = 0.16 }
                },
                Typography = new TypographySettings
                {
                    FontFamily = "Segoe UI Variable Text",
                    MonoFontFamily = "Cascadia Mono",
                    BaseFontSize = 14,
                    HeadingScale = 1.35
                },
                Wallpaper = new WallpaperSettings
                {
                    Kind = WallpaperKind.Gradient,
                    PrimaryColor = "#F8EADC",
                    SecondaryColor = "#F3D2AF",
                    AccentGlowColor = "#A55704",
                    FitMode = "Fill"
                },
                IconPack = new PackReference { PackId = "fluent-default", Name = "Windows 11 Fluent", StyleHint = "Native" },
                CursorPack = new PackReference { PackId = "windows-default", Name = "Windows Default", StyleHint = "Light" },
                Widgets = new WidgetLayoutSettings { PresetName = "Daylight Clean", ShowClockWidget = true, ShowSystemWidget = true, Opacity = 0.92, CornerRadius = 10 }
            },
            new ThemeManifest
            {
                Id = "look-wabisabi-light",
                Name = "Warm Stone Paper",
                Description = "Tactile Japanese warm paper (#ECEAE2) with vermilion terracotta (#C74B37), moss green (#4E6E46), and delicate stone borders.",
                Author = "Built-in Look Style",
                Version = "1.0.0",
                Category = "Look Style",
                IsBuiltIn = true,
                PreferredMode = ThemeModePreference.Light,
                CreatedUtc = now,
                ModifiedUtc = now,
                Colors = new ThemeColorPalette
                {
                    Primary = "#E3E0D6",
                    Secondary = "#D5D1C4",
                    Accent = "#C74B37",
                    Background = "#ECEAE2",
                    Surface = "#F3F1EA",
                    Text = "#2B2924"
                },
                WindowAppearance = new WindowAppearanceSettings
                {
                    CornerRadius = 10,
                    BorderThickness = 1,
                    BorderColor = "#CFCBC0",
                    BackdropStyle = BackdropStyle.Mica,
                    Transparency = new TransparencySettings { WindowOpacity = 0.95, TaskbarOpacity = 0.88, BlurIntensity = 0.45 },
                    Shadows = new ShadowSettings { Enabled = true, Elevation = 12, Opacity = 0.14 }
                },
                Wallpaper = new WallpaperSettings
                {
                    Kind = WallpaperKind.Gradient,
                    PrimaryColor = "#ECEAE2",
                    SecondaryColor = "#D8D3C6",
                    AccentGlowColor = "#4E6E46",
                    FitMode = "Fill"
                },
                Widgets = new WidgetLayoutSettings { PresetName = "Warm Stone Paper", ShowClockWidget = true, ShowSystemWidget = true, Opacity = 0.94, CornerRadius = 14 }
            },
            new ThemeManifest
            {
                Id = "look-wabisabi-dark",
                Name = "Warm Stone Earth",
                Description = "Warm smoked charcoal (#1E1D1A) stoneware with terracotta (#D9654F), olive moss, and soft bone typography.",
                Author = "Built-in Look Style",
                Version = "1.0.0",
                Category = "Look Style",
                IsBuiltIn = true,
                PreferredMode = ThemeModePreference.Dark,
                CreatedUtc = now,
                ModifiedUtc = now,
                Colors = new ThemeColorPalette
                {
                    Primary = "#282622",
                    Secondary = "#34312B",
                    Accent = "#D9654F",
                    Background = "#191815",
                    Surface = "#22201C",
                    Text = "#ECEAE2"
                },
                WindowAppearance = new WindowAppearanceSettings
                {
                    CornerRadius = 10,
                    BorderThickness = 1,
                    BorderColor = "#423E36",
                    BackdropStyle = BackdropStyle.Mica,
                    Transparency = new TransparencySettings { WindowOpacity = 0.95, TaskbarOpacity = 0.88, BlurIntensity = 0.50 },
                    Shadows = new ShadowSettings { Enabled = true, Elevation = 16, Opacity = 0.38 }
                },
                Wallpaper = new WallpaperSettings
                {
                    Kind = WallpaperKind.Gradient,
                    PrimaryColor = "#191815",
                    SecondaryColor = "#2E2B25",
                    AccentGlowColor = "#D9654F",
                    FitMode = "Fill"
                },
                Widgets = new WidgetLayoutSettings { PresetName = "Warm Stone Dark", ShowClockWidget = true, ShowSystemWidget = true, Opacity = 0.92, CornerRadius = 14 }
            },
            new ThemeManifest
            {
                Id = "look-matte-dark",
                Name = "Matte Obsidian",
                Description = "Low-glare matte charcoal (#1B1C1E) workspace with recessed Avora Hub cards, warm coral telemetry accents, and hairline dividers.",
                Author = "Built-in Look Style",
                Version = "1.0.0",
                Category = "Look Style",
                IsBuiltIn = true,
                PreferredMode = ThemeModePreference.Dark,
                CreatedUtc = now,
                ModifiedUtc = now,
                Colors = new ThemeColorPalette
                {
                    Primary = "#242528",
                    Secondary = "#2E3035",
                    Accent = "#E06D53",
                    Background = "#151618",
                    Surface = "#1F2023",
                    Text = "#ECEEF2"
                },
                WindowAppearance = new WindowAppearanceSettings
                {
                    CornerRadius = 12,
                    BorderThickness = 1,
                    BorderColor = "#34363C",
                    BackdropStyle = BackdropStyle.Solid,
                    Transparency = new TransparencySettings { WindowOpacity = 0.98, TaskbarOpacity = 0.96, BlurIntensity = 0.15 },
                    Shadows = new ShadowSettings { Enabled = true, Elevation = 18, Opacity = 0.48 }
                },
                Wallpaper = new WallpaperSettings
                {
                    Kind = WallpaperKind.Gradient,
                    PrimaryColor = "#111214",
                    SecondaryColor = "#23252A",
                    AccentGlowColor = "#E06D53",
                    FitMode = "Fill"
                },
                Widgets = new WidgetLayoutSettings { PresetName = "Matte Telemetry", ShowClockWidget = true, ShowSystemWidget = true, Opacity = 0.96, CornerRadius = 12 }
            },
            new ThemeManifest
            {
                Id = "look-glass-dark",
                Name = "iOS Liquid Glass Dark",
                Description = "Apple iOS-inspired translucent Liquid Glass capsules with specular refractive borders, sapphire Acrylic depth, and glowing aqua highlights.",
                Author = "Built-in Look Style",
                Version = "1.0.0",
                Category = "Look Style",
                IsBuiltIn = true,
                PreferredMode = ThemeModePreference.Dark,
                CreatedUtc = now,
                ModifiedUtc = now,
                Colors = new ThemeColorPalette
                {
                    Primary = "#172B47",
                    Secondary = "#24426B",
                    Accent = "#38B6FF",
                    Background = "#071326",
                    Surface = "#12233C",
                    Text = "#F7FBFF"
                },
                WindowAppearance = new WindowAppearanceSettings
                {
                    CornerRadius = 20,
                    BorderThickness = 1.4,
                    BorderColor = "#D8F0FF",
                    BackdropStyle = BackdropStyle.Acrylic,
                    Transparency = new TransparencySettings { WindowOpacity = 0.70, TaskbarOpacity = 0.66, BlurIntensity = 0.96 },
                    Shadows = new ShadowSettings { Enabled = true, Elevation = 22, Opacity = 0.42 }
                },
                Wallpaper = new WallpaperSettings
                {
                    Kind = WallpaperKind.Gradient,
                    PrimaryColor = "#051022",
                    SecondaryColor = "#145CA8",
                    AccentGlowColor = "#5AC8FA",
                    FitMode = "Fill"
                },
                Widgets = new WidgetLayoutSettings { PresetName = "iOS Liquid Glass Dark", ShowClockWidget = true, ShowSystemWidget = true, Opacity = 0.72, CornerRadius = 20 }
            },
            new ThemeManifest
            {
                Id = "look-glass-light",
                Name = "iOS Liquid Glass Light",
                Description = "Airy iOS Liquid Glass panels with crystalline white edge highlights, soft ice translucency, and vivid iOS Blue interactive controls.",
                Author = "Built-in Look Style",
                Version = "1.0.0",
                Category = "Look Style",
                IsBuiltIn = true,
                PreferredMode = ThemeModePreference.Light,
                CreatedUtc = now,
                ModifiedUtc = now,
                Colors = new ThemeColorPalette
                {
                    Primary = "#EAF4FF",
                    Secondary = "#DBEBFD",
                    Accent = "#007AFF",
                    Background = "#EBF3FC",
                    Surface = "#F5FAFF",
                    Text = "#0D1622"
                },
                WindowAppearance = new WindowAppearanceSettings
                {
                    CornerRadius = 20,
                    BorderThickness = 1.4,
                    BorderColor = "#FFFFFF",
                    BackdropStyle = BackdropStyle.Acrylic,
                    Transparency = new TransparencySettings { WindowOpacity = 0.74, TaskbarOpacity = 0.70, BlurIntensity = 0.94 },
                    Shadows = new ShadowSettings { Enabled = true, Elevation = 16, Opacity = 0.14 }
                },
                Wallpaper = new WallpaperSettings
                {
                    Kind = WallpaperKind.Gradient,
                    PrimaryColor = "#DCECFB",
                    SecondaryColor = "#9CD0FA",
                    AccentGlowColor = "#007AFF",
                    FitMode = "Fill"
                },
                Widgets = new WidgetLayoutSettings { PresetName = "iOS Liquid Glass Light", ShowClockWidget = true, ShowSystemWidget = true, Opacity = 0.76, CornerRadius = 20 }
            },
            new ThemeManifest
            {
                Id = "look-nothing-dark",
                Name = "Dot Matrix Noir",
                Description = "Ultra-stark OLED black canvas (#060608) punctuated by crisp Signal Red (#D71921) status dots and typographic contrast.",
                Author = "Built-in Look Style",
                Version = "1.0.0",
                Category = "Look Style",
                IsBuiltIn = true,
                PreferredMode = ThemeModePreference.Dark,
                CreatedUtc = now,
                ModifiedUtc = now,
                Colors = new ThemeColorPalette
                {
                    Primary = "#161616",
                    Secondary = "#222222",
                    Accent = "#D71921",
                    Background = "#080808",
                    Surface = "#121212",
                    Text = "#F6F6F6"
                },
                WindowAppearance = new WindowAppearanceSettings
                {
                    CornerRadius = 16,
                    BorderThickness = 1,
                    BorderColor = "#323232",
                    BackdropStyle = BackdropStyle.Solid,
                    Transparency = new TransparencySettings { WindowOpacity = 0.98, TaskbarOpacity = 0.95, BlurIntensity = 0.10 },
                    Shadows = new ShadowSettings { Enabled = false, Elevation = 0, Opacity = 0.0 }
                },
                Typography = new TypographySettings
                {
                    FontFamily = "Cascadia Mono",
                    MonoFontFamily = "Cascadia Mono",
                    BaseFontSize = 13.5,
                    HeadingScale = 1.30
                },
                Wallpaper = new WallpaperSettings
                {
                    Kind = WallpaperKind.Gradient,
                    PrimaryColor = "#050505",
                    SecondaryColor = "#141414",
                    AccentGlowColor = "#D71921",
                    FitMode = "Fill"
                },
                Widgets = new WidgetLayoutSettings { PresetName = "Signal Dot", ShowClockWidget = true, ShowSystemWidget = true, Opacity = 0.96, CornerRadius = 16 }
            },
            new ThemeManifest
            {
                Id = "look-neo-dark",
                Name = "Neo Lavender",
                Description = "Modern neobrutalist soft periwinkle (#B8B3FF) accents on crisp ink-violet surfaces with bold structural borders.",
                Author = "Built-in Look Style",
                Version = "1.0.0",
                Category = "Look Style",
                IsBuiltIn = true,
                PreferredMode = ThemeModePreference.Dark,
                CreatedUtc = now,
                ModifiedUtc = now,
                Colors = new ThemeColorPalette
                {
                    Primary = "#1F1E2C",
                    Secondary = "#2B293D",
                    Accent = "#B8B3FF",
                    Background = "#12121A",
                    Surface = "#1A1925",
                    Text = "#F3F2FF"
                },
                WindowAppearance = new WindowAppearanceSettings
                {
                    CornerRadius = 10,
                    BorderThickness = 1.6,
                    BorderColor = "#B8B3FF",
                    BackdropStyle = BackdropStyle.Solid,
                    Transparency = new TransparencySettings { WindowOpacity = 0.98, TaskbarOpacity = 0.95, BlurIntensity = 0.25 },
                    Shadows = new ShadowSettings { Enabled = true, Elevation = 8, Opacity = 0.40 }
                },
                Wallpaper = new WallpaperSettings
                {
                    Kind = WallpaperKind.Gradient,
                    PrimaryColor = "#111019",
                    SecondaryColor = "#24223A",
                    AccentGlowColor = "#B8B3FF",
                    FitMode = "Fill"
                },
                Widgets = new WidgetLayoutSettings { PresetName = "Neo Crisp", ShowClockWidget = true, ShowSystemWidget = true, Opacity = 0.96, CornerRadius = 10 }
            },
            new ThemeManifest
            {
                Id = "look-win11-dark",
                Name = "Windows 11 Fluent",
                Description = "Clean Windows 11 native Mica slate palette with classic Fluent Azure highlights (#60CDFF).",
                Author = "Built-in Look Style",
                Version = "1.0.0",
                Category = "Look Style",
                IsBuiltIn = true,
                PreferredMode = ThemeModePreference.Dark,
                CreatedUtc = now,
                ModifiedUtc = now,
                Colors = new ThemeColorPalette
                {
                    Primary = "#252629",
                    Secondary = "#2F3136",
                    Accent = "#60CDFF",
                    Background = "#1C1D20",
                    Surface = "#242528",
                    Text = "#FFFFFF"
                },
                WindowAppearance = new WindowAppearanceSettings
                {
                    CornerRadius = 10,
                    BorderThickness = 1,
                    BorderColor = "#3B3D42",
                    BackdropStyle = BackdropStyle.Mica,
                    Transparency = new TransparencySettings { WindowOpacity = 0.94, TaskbarOpacity = 0.85, BlurIntensity = 0.70 },
                    Shadows = new ShadowSettings { Enabled = true, Elevation = 16, Opacity = 0.36 }
                },
                Wallpaper = new WallpaperSettings
                {
                    Kind = WallpaperKind.Gradient,
                    PrimaryColor = "#101828",
                    SecondaryColor = "#1D3557",
                    AccentGlowColor = "#60CDFF",
                    FitMode = "Fill"
                },
                Widgets = new WidgetLayoutSettings { PresetName = "Windows 11 Native", ShowClockWidget = true, ShowSystemWidget = true, Opacity = 0.92, CornerRadius = 10 }
            },
            new ThemeManifest
            {
                Id = "look-arcade-dark",
                Name = "Arcade Pop",
                Description = "Chunky retro arcade boxes (#11151C) with hot pink (#FF6B9E), electric cyan (#4CC9F0), sunny yellow, and crisp monospace type.",
                Author = "Built-in Look Style",
                Version = "1.0.0",
                Category = "Look Style",
                IsBuiltIn = true,
                PreferredMode = ThemeModePreference.Dark,
                CreatedUtc = now,
                ModifiedUtc = now,
                Colors = new ThemeColorPalette
                {
                    Primary = "#181E28",
                    Secondary = "#232B3A",
                    Accent = "#FF6B9E",
                    Background = "#0C0F14",
                    Surface = "#11151C",
                    Text = "#F8FAFC"
                },
                WindowAppearance = new WindowAppearanceSettings
                {
                    CornerRadius = 6,
                    BorderThickness = 2,
                    BorderColor = "#33415C",
                    BackdropStyle = BackdropStyle.Solid,
                    Transparency = new TransparencySettings { WindowOpacity = 0.99, TaskbarOpacity = 0.98, BlurIntensity = 0.0 },
                    Shadows = new ShadowSettings { Enabled = true, Elevation = 6, Opacity = 0.45 }
                },
                Typography = new TypographySettings { FontFamily = "Cascadia Mono, Consolas" },
                Wallpaper = new WallpaperSettings
                {
                    Kind = WallpaperKind.Gradient,
                    PrimaryColor = "#191229",
                    SecondaryColor = "#F07178",
                    AccentGlowColor = "#FFE066",
                    FitMode = "Fill"
                },
                Widgets = new WidgetLayoutSettings { PresetName = "Arcade Chunky", ShowClockWidget = true, ShowSystemWidget = true, Opacity = 0.98, CornerRadius = 6 }
            },
            new ThemeManifest
            {
                Id = "look-material-dark",
                Name = "Material Sage",
                Description = "Soft, rounded botanical dark sage (#1F271A) panels with pistachio green (#9EE37D) accents and wallpaper-inspired warmth.",
                Author = "Built-in Look Style",
                Version = "1.0.0",
                Category = "Look Style",
                IsBuiltIn = true,
                PreferredMode = ThemeModePreference.Dark,
                CreatedUtc = now,
                ModifiedUtc = now,
                Colors = new ThemeColorPalette
                {
                    Primary = "#283322",
                    Secondary = "#34422D",
                    Accent = "#9EE37D",
                    Background = "#151B12",
                    Surface = "#1F271A",
                    Text = "#F2F6EE"
                },
                WindowAppearance = new WindowAppearanceSettings
                {
                    CornerRadius = 18,
                    BorderThickness = 1,
                    BorderColor = "#3E4F36",
                    BackdropStyle = BackdropStyle.Mica,
                    Transparency = new TransparencySettings { WindowOpacity = 0.95, TaskbarOpacity = 0.90, BlurIntensity = 0.55 },
                    Shadows = new ShadowSettings { Enabled = true, Elevation = 16, Opacity = 0.34 }
                },
                Wallpaper = new WallpaperSettings
                {
                    Kind = WallpaperKind.Gradient,
                    PrimaryColor = "#172014",
                    SecondaryColor = "#2E4025",
                    AccentGlowColor = "#9EE37D",
                    FitMode = "Fill"
                },
                Widgets = new WidgetLayoutSettings { PresetName = "Material Soft", ShowClockWidget = true, ShowSystemWidget = true, Opacity = 0.95, CornerRadius = 18 }
            },
            new ThemeManifest
            {
                Id = "look-material-light",
                Name = "Material Meadow",
                Description = "Soft sunlit sage-tinted paper (#F0F5EC) with crisp forest green (#3B6E28) accents and pill-round surfaces.",
                Author = "Built-in Look Style",
                Version = "1.0.0",
                Category = "Look Style",
                IsBuiltIn = true,
                PreferredMode = ThemeModePreference.Light,
                CreatedUtc = now,
                ModifiedUtc = now,
                Colors = new ThemeColorPalette
                {
                    Primary = "#E5ECE0",
                    Secondary = "#D5E2CC",
                    Accent = "#3B6E28",
                    Background = "#F0F5EC",
                    Surface = "#F7FAF4",
                    Text = "#1B2418"
                },
                WindowAppearance = new WindowAppearanceSettings
                {
                    CornerRadius = 18,
                    BorderThickness = 1,
                    BorderColor = "#C8D5BF",
                    BackdropStyle = BackdropStyle.Mica,
                    Transparency = new TransparencySettings { WindowOpacity = 0.96, TaskbarOpacity = 0.92, BlurIntensity = 0.50 },
                    Shadows = new ShadowSettings { Enabled = true, Elevation = 12, Opacity = 0.14 }
                },
                Wallpaper = new WallpaperSettings
                {
                    Kind = WallpaperKind.Gradient,
                    PrimaryColor = "#E6EFE0",
                    SecondaryColor = "#C3D8B8",
                    AccentGlowColor = "#3B6E28",
                    FitMode = "Fill"
                },
                Widgets = new WidgetLayoutSettings { PresetName = "Material Meadow", ShowClockWidget = true, ShowSystemWidget = true, Opacity = 0.96, CornerRadius = 18 }
            },
            new ThemeManifest
            {
                Id = "look-minecraft-dark",
                Name = "Minecraft Overworld",
                Description = "Blocky Overworld night palette with deepslate stone (#1D1F1C), grass green (#5EA83A), XP lime (#7EE856), diamond cyan (#4CE2E0), and sharp pixel bevels.",
                Author = "Built-in Look Style",
                Version = "1.0.0",
                Category = "Look Style",
                IsBuiltIn = true,
                PreferredMode = ThemeModePreference.Dark,
                CreatedUtc = now,
                ModifiedUtc = now,
                Colors = new ThemeColorPalette
                {
                    Primary = "#292B28",
                    Secondary = "#3B3E39",
                    Accent = "#5EA83A",
                    Background = "#141812",
                    Surface = "#1D1F1C",
                    Text = "#F4F6EE"
                },
                WindowAppearance = new WindowAppearanceSettings
                {
                    CornerRadius = 2,
                    BorderThickness = 2,
                    BorderColor = "#4A4E47",
                    BackdropStyle = BackdropStyle.Solid,
                    Transparency = new TransparencySettings { WindowOpacity = 0.99, TaskbarOpacity = 0.98, BlurIntensity = 0.0 },
                    Shadows = new ShadowSettings { Enabled = true, Elevation = 8, Opacity = 0.46 }
                },
                Typography = new TypographySettings
                {
                    FontFamily = "Cascadia Mono",
                    MonoFontFamily = "Cascadia Mono",
                    BaseFontSize = 13.5,
                    HeadingScale = 1.28
                },
                Wallpaper = new WallpaperSettings
                {
                    Kind = WallpaperKind.Gradient,
                    PrimaryColor = "#132036",
                    SecondaryColor = "#5EA83A",
                    AccentGlowColor = "#4CE2E0",
                    FitMode = "Fill"
                },
                IconPack = new PackReference { PackId = "studio-glyph", Name = "Block Glyph", StyleHint = "Voxel" },
                CursorPack = new PackReference { PackId = "precision-dark", Name = "Precision Dark", StyleHint = "Dark" },
                Widgets = new WidgetLayoutSettings { PresetName = "Minecraft Hotbar", ShowClockWidget = true, ShowSystemWidget = true, Opacity = 0.98, CornerRadius = 2 }
            },
            new ThemeManifest
            {
                Id = "look-minecraft-light",
                Name = "Minecraft Daylight",
                Description = "Bright Overworld birch & sky palette (#E6EFE0) with crisp grass green (#3E7E24), sandstone panels, diamond cyan highlights, and blocky geometry.",
                Author = "Built-in Look Style",
                Version = "1.0.0",
                Category = "Look Style",
                IsBuiltIn = true,
                PreferredMode = ThemeModePreference.Light,
                CreatedUtc = now,
                ModifiedUtc = now,
                Colors = new ThemeColorPalette
                {
                    Primary = "#DCD6C8",
                    Secondary = "#C7BFA9",
                    Accent = "#3E7E24",
                    Background = "#E6EFE0",
                    Surface = "#F2EFE6",
                    Text = "#1B1F18"
                },
                WindowAppearance = new WindowAppearanceSettings
                {
                    CornerRadius = 2,
                    BorderThickness = 2,
                    BorderColor = "#9A8F7A",
                    BackdropStyle = BackdropStyle.Solid,
                    Transparency = new TransparencySettings { WindowOpacity = 0.99, TaskbarOpacity = 0.96, BlurIntensity = 0.0 },
                    Shadows = new ShadowSettings { Enabled = true, Elevation = 6, Opacity = 0.22 }
                },
                Typography = new TypographySettings
                {
                    FontFamily = "Cascadia Mono",
                    MonoFontFamily = "Cascadia Mono",
                    BaseFontSize = 13.5,
                    HeadingScale = 1.28
                },
                Wallpaper = new WallpaperSettings
                {
                    Kind = WallpaperKind.Gradient,
                    PrimaryColor = "#75B6F2",
                    SecondaryColor = "#5EA83A",
                    AccentGlowColor = "#FFE066",
                    FitMode = "Fill"
                },
                IconPack = new PackReference { PackId = "fluent-default", Name = "Block Light", StyleHint = "Voxel" },
                CursorPack = new PackReference { PackId = "windows-default", Name = "Block Light", StyleHint = "Voxel" },
                Widgets = new WidgetLayoutSettings { PresetName = "Minecraft Daylight", ShowClockWidget = true, ShowSystemWidget = true, Opacity = 0.98, CornerRadius = 2 }
            },
            // Classic AvoraIsland Minimal themes (matched 1:1 with AvoraIslandLite ThemePalette)
            new ThemeManifest
            {
                Id = "island-obsidian", Name = "Obsidian",
                Description = "Classic AvoraIsland deep obsidian flat-material theme with coral accent (#FF6B5E).",
                Author = "AvoraIsland Classic", Version = "1.0.0", Category = "Minimal", IsBuiltIn = true,
                PreferredMode = ThemeModePreference.Dark, CreatedUtc = now, ModifiedUtc = now,
                Colors = new ThemeColorPalette { Primary = "#141418", Secondary = "#1E1E25", Accent = "#FF6B5E", Background = "#09090C", Surface = "#141418", Text = "#F5F5F7" },
                WindowAppearance = new WindowAppearanceSettings { CornerRadius = 18, BorderThickness = 1, BorderColor = "#2A2A34", BackdropStyle = BackdropStyle.Solid, Transparency = new TransparencySettings { WindowOpacity = 0.96, TaskbarOpacity = 0.94, BlurIntensity = 0.1 }, Shadows = new ShadowSettings { Enabled = true, Elevation = 16, Opacity = 0.4 } },
                Widgets = new WidgetLayoutSettings { PresetName = "Obsidian", ShowClockWidget = true, ShowSystemWidget = true, Opacity = 0.96, CornerRadius = 18 }
            },
            new ThemeManifest
            {
                Id = "island-graphite", Name = "Graphite",
                Description = "Classic AvoraIsland neutral graphite theme with soft sky blue accent (#8AB4F8).",
                Author = "AvoraIsland Classic", Version = "1.0.0", Category = "Minimal", IsBuiltIn = true,
                PreferredMode = ThemeModePreference.Dark, CreatedUtc = now, ModifiedUtc = now,
                Colors = new ThemeColorPalette { Primary = "#222326", Secondary = "#2C2F36", Accent = "#8AB4F8", Background = "#16171A", Surface = "#222326", Text = "#F3F4F6" },
                WindowAppearance = new WindowAppearanceSettings { CornerRadius = 18, BorderThickness = 1, BorderColor = "#34373F", BackdropStyle = BackdropStyle.Solid, Transparency = new TransparencySettings { WindowOpacity = 0.96, TaskbarOpacity = 0.94, BlurIntensity = 0.15 }, Shadows = new ShadowSettings { Enabled = true, Elevation = 14, Opacity = 0.36 } },
                Widgets = new WidgetLayoutSettings { PresetName = "Graphite", ShowClockWidget = true, ShowSystemWidget = true, Opacity = 0.96, CornerRadius = 18 }
            },
            new ThemeManifest
            {
                Id = "island-slate", Name = "Slate",
                Description = "Classic AvoraIsland cool slate navy theme with electric blue accent (#60A5FA).",
                Author = "AvoraIsland Classic", Version = "1.0.0", Category = "Minimal", IsBuiltIn = true,
                PreferredMode = ThemeModePreference.Dark, CreatedUtc = now, ModifiedUtc = now,
                Colors = new ThemeColorPalette { Primary = "#1D2532", Secondary = "#273243", Accent = "#60A5FA", Background = "#121822", Surface = "#1D2532", Text = "#EEF4FF" },
                WindowAppearance = new WindowAppearanceSettings { CornerRadius = 18, BorderThickness = 1, BorderColor = "#324156", BackdropStyle = BackdropStyle.Solid, Transparency = new TransparencySettings { WindowOpacity = 0.96, TaskbarOpacity = 0.94, BlurIntensity = 0.15 }, Shadows = new ShadowSettings { Enabled = true, Elevation = 14, Opacity = 0.36 } },
                Widgets = new WidgetLayoutSettings { PresetName = "Slate", ShowClockWidget = true, ShowSystemWidget = true, Opacity = 0.96, CornerRadius = 18 }
            },
            new ThemeManifest
            {
                Id = "island-nord", Name = "Nord",
                Description = "Classic AvoraIsland Arctic Nord palette with frost cyan accent (#88C0D0).",
                Author = "AvoraIsland Classic", Version = "1.0.0", Category = "Minimal", IsBuiltIn = true,
                PreferredMode = ThemeModePreference.Dark, CreatedUtc = now, ModifiedUtc = now,
                Colors = new ThemeColorPalette { Primary = "#2E3440", Secondary = "#3B4252", Accent = "#88C0D0", Background = "#232831", Surface = "#2E3440", Text = "#ECEFF4" },
                WindowAppearance = new WindowAppearanceSettings { CornerRadius = 18, BorderThickness = 1, BorderColor = "#434C5E", BackdropStyle = BackdropStyle.Solid, Transparency = new TransparencySettings { WindowOpacity = 0.96, TaskbarOpacity = 0.94, BlurIntensity = 0.15 }, Shadows = new ShadowSettings { Enabled = true, Elevation = 14, Opacity = 0.34 } },
                Widgets = new WidgetLayoutSettings { PresetName = "Nord", ShowClockWidget = true, ShowSystemWidget = true, Opacity = 0.96, CornerRadius = 18 }
            },
            new ThemeManifest
            {
                Id = "island-evergreen", Name = "Evergreen",
                Description = "Classic AvoraIsland deep forest green theme with emerald mint accent (#52C992).",
                Author = "AvoraIsland Classic", Version = "1.0.0", Category = "Minimal", IsBuiltIn = true,
                PreferredMode = ThemeModePreference.Dark, CreatedUtc = now, ModifiedUtc = now,
                Colors = new ThemeColorPalette { Primary = "#15261F", Secondary = "#1E342B", Accent = "#52C992", Background = "#0E1915", Surface = "#15261F", Text = "#ECF7F1" },
                WindowAppearance = new WindowAppearanceSettings { CornerRadius = 18, BorderThickness = 1, BorderColor = "#2A463A", BackdropStyle = BackdropStyle.Solid, Transparency = new TransparencySettings { WindowOpacity = 0.96, TaskbarOpacity = 0.94, BlurIntensity = 0.15 }, Shadows = new ShadowSettings { Enabled = true, Elevation = 14, Opacity = 0.36 } },
                Widgets = new WidgetLayoutSettings { PresetName = "Evergreen", ShowClockWidget = true, ShowSystemWidget = true, Opacity = 0.96, CornerRadius = 18 }
            },
            new ThemeManifest
            {
                Id = "island-espresso", Name = "Espresso",
                Description = "Classic AvoraIsland warm roasted espresso brown theme with amber accent (#E29E63).",
                Author = "AvoraIsland Classic", Version = "1.0.0", Category = "Minimal", IsBuiltIn = true,
                PreferredMode = ThemeModePreference.Dark, CreatedUtc = now, ModifiedUtc = now,
                Colors = new ThemeColorPalette { Primary = "#261E19", Secondary = "#332822", Accent = "#E29E63", Background = "#18120F", Surface = "#261E19", Text = "#F7EFE7" },
                WindowAppearance = new WindowAppearanceSettings { CornerRadius = 18, BorderThickness = 1, BorderColor = "#42342C", BackdropStyle = BackdropStyle.Solid, Transparency = new TransparencySettings { WindowOpacity = 0.96, TaskbarOpacity = 0.94, BlurIntensity = 0.15 }, Shadows = new ShadowSettings { Enabled = true, Elevation = 14, Opacity = 0.38 } },
                Widgets = new WidgetLayoutSettings { PresetName = "Espresso", ShowClockWidget = true, ShowSystemWidget = true, Opacity = 0.96, CornerRadius = 18 }
            },
            new ThemeManifest
            {
                Id = "island-plum", Name = "Plum",
                Description = "Classic AvoraIsland muted velvet plum theme with soft lilac accent (#C896F2).",
                Author = "AvoraIsland Classic", Version = "1.0.0", Category = "Minimal", IsBuiltIn = true,
                PreferredMode = ThemeModePreference.Dark, CreatedUtc = now, ModifiedUtc = now,
                Colors = new ThemeColorPalette { Primary = "#251C2B", Secondary = "#32263B", Accent = "#C896F2", Background = "#18111D", Surface = "#251C2B", Text = "#F5EFF9" },
                WindowAppearance = new WindowAppearanceSettings { CornerRadius = 18, BorderThickness = 1, BorderColor = "#41314D", BackdropStyle = BackdropStyle.Solid, Transparency = new TransparencySettings { WindowOpacity = 0.96, TaskbarOpacity = 0.94, BlurIntensity = 0.15 }, Shadows = new ShadowSettings { Enabled = true, Elevation = 14, Opacity = 0.38 } },
                Widgets = new WidgetLayoutSettings { PresetName = "Plum", ShowClockWidget = true, ShowSystemWidget = true, Opacity = 0.96, CornerRadius = 18 }
            },
            new ThemeManifest
            {
                Id = "island-porcelain", Name = "Porcelain",
                Description = "Classic AvoraIsland bright light porcelain theme with crisp cobalt blue accent (#0A66D9).",
                Author = "AvoraIsland Classic", Version = "1.0.0", Category = "Minimal", IsBuiltIn = true,
                PreferredMode = ThemeModePreference.Light, CreatedUtc = now, ModifiedUtc = now,
                Colors = new ThemeColorPalette { Primary = "#F7F7FA", Secondary = "#E0E0EA", Accent = "#0A66D9", Background = "#ECECF2", Surface = "#F7F7FA", Text = "#141519" },
                WindowAppearance = new WindowAppearanceSettings { CornerRadius = 18, BorderThickness = 1, BorderColor = "#D0D0DC", BackdropStyle = BackdropStyle.Solid, Transparency = new TransparencySettings { WindowOpacity = 0.96, TaskbarOpacity = 0.94, BlurIntensity = 0.15 }, Shadows = new ShadowSettings { Enabled = true, Elevation = 12, Opacity = 0.16 } },
                Widgets = new WidgetLayoutSettings { PresetName = "Porcelain", ShowClockWidget = true, ShowSystemWidget = true, Opacity = 0.96, CornerRadius = 18 }
            }
        ];
    }
}
