using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;
using WinPersonalization.App.Helpers;
using WinPersonalization.Core.Models;

namespace WinPersonalization.App.FloatingShell;

internal sealed class ResolvedShellPalette
{
    public ResolvedShellPalette(
        bool isLight,
        ShellStylePreset stylePreset,
        Color surfaceBg,
        Color cardBg,
        Color pillIdleBg,
        Color borderColor,
        Color accentColor,
        Color secondaryAccentColor,
        Color readableAccent,
        Color primaryText,
        Color secondaryText,
        Color mutedText,
        Color accentForeground,
        double outerBorderThickness,
        double capsuleRadius,
        Brush? customSurfaceBrush = null,
        Brush? customCardBrush = null,
        Brush? customBorderBrush = null)
    {
        IsLight = isLight;
        StylePreset = stylePreset;
        SurfaceBg = surfaceBg;
        CardBg = cardBg;
        PillIdleBg = pillIdleBg;
        BorderColor = borderColor;
        AccentColor = accentColor;
        SecondaryAccentColor = secondaryAccentColor;
        ReadableAccent = readableAccent;
        PrimaryText = primaryText;
        SecondaryText = secondaryText;
        MutedText = mutedText;
        AccentForeground = accentForeground;
        OuterBorderThickness = outerBorderThickness;
        CapsuleRadius = capsuleRadius;
        _surfaceBrush = customSurfaceBrush;
        _cardBrush = customCardBrush;
        _borderBrush = customBorderBrush;
    }

    public bool IsLight { get; }
    public ShellStylePreset StylePreset { get; }
    public Color SurfaceBg { get; }
    public Color CardBg { get; }
    public Color PillIdleBg { get; }
    public Color BorderColor { get; }
    public Color AccentColor { get; }
    public Color SecondaryAccentColor { get; }
    public Color ReadableAccent { get; }
    public Color PrimaryText { get; }
    public Color SecondaryText { get; }
    public Color MutedText { get; }
    public Color AccentForeground { get; }
    public double OuterBorderThickness { get; }
    public double CapsuleRadius { get; }

    private Brush? _surfaceBrush;
    private Brush? _cardBrush;
    private Brush? _pillIdleBrush;
    private Brush? _borderBrush;
    private SolidColorBrush? _accentBrush;
    private SolidColorBrush? _secondaryAccentBrush;
    private SolidColorBrush? _readableAccentBrush;
    private SolidColorBrush? _primaryBrush;
    private SolidColorBrush? _secondaryBrush;
    private SolidColorBrush? _mutedBrush;
    private SolidColorBrush? _accentFgBrush;

    public Brush SurfaceBrush => _surfaceBrush ??= new SolidColorBrush(SurfaceBg);
    public Brush CardBrush => _cardBrush ??= new SolidColorBrush(CardBg);
    public Brush PillIdleBrush => _pillIdleBrush ??= new SolidColorBrush(PillIdleBg);
    public Brush BorderBrush => _borderBrush ??= new SolidColorBrush(BorderColor);
    public SolidColorBrush AccentBrush => _accentBrush ??= new(AccentColor);
    public SolidColorBrush SecondaryAccentBrush => _secondaryAccentBrush ??= new(SecondaryAccentColor);
    public SolidColorBrush ReadableAccentBrush => _readableAccentBrush ??= new(ReadableAccent);
    public SolidColorBrush PrimaryBrush => _primaryBrush ??= new(PrimaryText);
    public SolidColorBrush SecondaryBrush => _secondaryBrush ??= new(SecondaryText);
    public SolidColorBrush MutedBrush => _mutedBrush ??= new(MutedText);
    public SolidColorBrush AccentFgBrush => _accentFgBrush ??= new(AccentForeground);
    public ElementTheme Theme => IsLight ? ElementTheme.Light : ElementTheme.Dark;
}

internal static class ShellThemePalette
{
    public static ShellStylePreset DetectPreset(ThemeManifest? theme, ShellStylePreset? overridePreset = null)
    {
        if (overridePreset is { } explicitPreset)
        {
            return explicitPreset;
        }

        var id = theme?.Id ?? string.Empty;
        if (id.Contains("wabisabi", StringComparison.OrdinalIgnoreCase)) return ShellStylePreset.WabiSabi;
        if (id.Contains("matte", StringComparison.OrdinalIgnoreCase)) return ShellStylePreset.Matte;
        if (id.Contains("glass", StringComparison.OrdinalIgnoreCase)) return ShellStylePreset.Glass;
        if (id.Contains("nothing", StringComparison.OrdinalIgnoreCase) ||
            id.Equals("obsidian-linear", StringComparison.OrdinalIgnoreCase)) return ShellStylePreset.Nothing;
        if (id.Contains("arcade", StringComparison.OrdinalIgnoreCase)) return ShellStylePreset.Arcade;
        if (id.Contains("material", StringComparison.OrdinalIgnoreCase)) return ShellStylePreset.Material;
        if (id.Contains("neo", StringComparison.OrdinalIgnoreCase)) return ShellStylePreset.Neo;
        if (id.Contains("win11", StringComparison.OrdinalIgnoreCase)) return ShellStylePreset.Windows11;
        return ShellStylePreset.ForestAmber;
    }

    public static string GetThemeIdForPreset(ShellStylePreset preset, bool preferLight) => preset switch
    {
        ShellStylePreset.WabiSabi => preferLight ? "look-wabisabi-light" : "look-wabisabi-dark",
        ShellStylePreset.Matte => "look-matte-dark",
        ShellStylePreset.Glass => preferLight ? "look-glass-light" : "look-glass-dark",
        ShellStylePreset.Nothing => "look-nothing-dark",
        ShellStylePreset.Neo => "look-neo-dark",
        ShellStylePreset.Arcade => "look-arcade-dark",
        ShellStylePreset.Material => preferLight ? "look-material-light" : "look-material-dark",
        ShellStylePreset.Windows11 => "look-win11-dark",
        _ => preferLight ? "daylight-paper" : "obsidian-linear"
    };

    public static ResolvedShellPalette Resolve(ThemeManifest? theme, ShellStylePreset? explicitStyle = null)
    {
        var rawBg = ColorConversionHelper.ParseHexColor(theme?.Colors.Surface, Color.FromArgb(255, 9, 37, 28));
        var isLight = ColorConversionHelper.IsLightColor(rawBg);
        var style = DetectPreset(theme, explicitStyle);

        return style switch
        {
            ShellStylePreset.WabiSabi when isLight => Build(
                isLight: true,
                style: style,
                surface: Color.FromArgb(245, 236, 234, 226),
                card: Color.FromArgb(255, 244, 242, 235),
                pillIdle: Color.FromArgb(26, 43, 41, 36),
                border: Color.FromArgb(145, 198, 194, 182),
                accent: Color.FromArgb(255, 199, 75, 55),
                secondaryAccent: Color.FromArgb(255, 78, 110, 70),
                primary: Color.FromArgb(255, 43, 41, 36),
                secondary: Color.FromArgb(255, 84, 80, 72),
                muted: Color.FromArgb(255, 122, 118, 108),
                borderThickness: 1.0,
                radius: 16),

            ShellStylePreset.WabiSabi => Build(
                isLight: false,
                style: style,
                surface: Color.FromArgb(242, 30, 29, 26),
                card: Color.FromArgb(255, 40, 38, 34),
                pillIdle: Color.FromArgb(30, 236, 234, 226),
                border: Color.FromArgb(110, 120, 114, 100),
                accent: Color.FromArgb(255, 217, 101, 79),
                secondaryAccent: Color.FromArgb(255, 106, 153, 94),
                primary: Color.FromArgb(255, 236, 234, 226),
                secondary: Color.FromArgb(255, 200, 195, 182),
                muted: Color.FromArgb(255, 152, 146, 134),
                borderThickness: 1.0,
                radius: 16),

            ShellStylePreset.Matte => Build(
                isLight: false,
                style: style,
                surface: Color.FromArgb(250, 28, 29, 32),
                card: Color.FromArgb(255, 36, 37, 41),
                pillIdle: Color.FromArgb(255, 45, 47, 52),
                border: Color.FromArgb(255, 56, 58, 64),
                accent: Color.FromArgb(255, 224, 109, 83),
                secondaryAccent: Color.FromArgb(255, 92, 178, 112),
                primary: Color.FromArgb(255, 236, 238, 242),
                secondary: Color.FromArgb(255, 188, 192, 200),
                muted: Color.FromArgb(255, 134, 138, 148),
                borderThickness: 1.0,
                radius: 14),

            ShellStylePreset.Glass when isLight => BuildLiquidGlass(isLight: true),

            ShellStylePreset.Glass => BuildLiquidGlass(isLight: false),

            ShellStylePreset.Nothing => Build(
                isLight: false,
                style: style,
                surface: Color.FromArgb(250, 10, 10, 10),
                card: Color.FromArgb(255, 20, 20, 20),
                pillIdle: Color.FromArgb(255, 30, 30, 30),
                border: Color.FromArgb(255, 58, 58, 58),
                accent: Color.FromArgb(255, 215, 25, 33),
                secondaryAccent: Color.FromArgb(255, 245, 245, 245),
                primary: Color.FromArgb(255, 248, 248, 248),
                secondary: Color.FromArgb(255, 200, 200, 200),
                muted: Color.FromArgb(255, 140, 140, 140),
                borderThickness: 1.0,
                radius: 18),

            ShellStylePreset.Arcade => Build(
                isLight: false,
                style: style,
                surface: Color.FromArgb(252, 17, 21, 28),
                card: Color.FromArgb(255, 24, 30, 40),
                pillIdle: Color.FromArgb(255, 34, 42, 56),
                border: Color.FromArgb(255, 51, 65, 92),
                accent: Color.FromArgb(255, 255, 107, 158),
                secondaryAccent: Color.FromArgb(255, 76, 201, 240),
                primary: Color.FromArgb(255, 248, 250, 252),
                secondary: Color.FromArgb(255, 203, 213, 225),
                muted: Color.FromArgb(255, 148, 163, 184),
                borderThickness: 2.0,
                radius: 6),

            ShellStylePreset.Material when isLight => Build(
                isLight: true,
                style: style,
                surface: Color.FromArgb(245, 240, 245, 236),
                card: Color.FromArgb(255, 248, 251, 245),
                pillIdle: Color.FromArgb(30, 59, 110, 40),
                border: Color.FromArgb(145, 184, 204, 172),
                accent: Color.FromArgb(255, 59, 110, 40),
                secondaryAccent: Color.FromArgb(255, 104, 159, 56),
                primary: Color.FromArgb(255, 27, 36, 24),
                secondary: Color.FromArgb(255, 62, 78, 56),
                muted: Color.FromArgb(255, 104, 120, 96),
                borderThickness: 1.0,
                radius: 20),

            ShellStylePreset.Material => Build(
                isLight: false,
                style: style,
                surface: Color.FromArgb(246, 31, 39, 26),
                card: Color.FromArgb(255, 40, 51, 34),
                pillIdle: Color.FromArgb(36, 158, 227, 125),
                border: Color.FromArgb(128, 78, 102, 66),
                accent: Color.FromArgb(255, 158, 227, 125),
                secondaryAccent: Color.FromArgb(255, 118, 204, 164),
                primary: Color.FromArgb(255, 242, 246, 238),
                secondary: Color.FromArgb(255, 200, 216, 192),
                muted: Color.FromArgb(255, 148, 166, 140),
                borderThickness: 1.0,
                radius: 20),

            ShellStylePreset.Neo => Build(
                isLight: false,
                style: style,
                surface: Color.FromArgb(250, 22, 21, 32),
                card: Color.FromArgb(255, 32, 30, 46),
                pillIdle: Color.FromArgb(255, 44, 41, 64),
                border: Color.FromArgb(225, 184, 179, 255),
                accent: Color.FromArgb(255, 184, 179, 255),
                secondaryAccent: Color.FromArgb(255, 118, 226, 174),
                primary: Color.FromArgb(255, 244, 243, 255),
                secondary: Color.FromArgb(255, 206, 202, 242),
                muted: Color.FromArgb(255, 155, 150, 198),
                borderThickness: 1.6,
                radius: 10),

            ShellStylePreset.Windows11 => Build(
                isLight: isLight,
                style: style,
                surface: isLight ? Color.FromArgb(245, 243, 246, 251) : Color.FromArgb(244, 32, 33, 36),
                card: isLight ? Color.FromArgb(255, 255, 255, 255) : Color.FromArgb(255, 44, 45, 50),
                pillIdle: isLight ? Color.FromArgb(24, 0, 0, 0) : Color.FromArgb(30, 255, 255, 255),
                border: isLight ? Color.FromArgb(90, 0, 0, 0) : Color.FromArgb(90, 255, 255, 255),
                accent: isLight ? Color.FromArgb(255, 0, 103, 192) : Color.FromArgb(255, 96, 205, 255),
                secondaryAccent: Color.FromArgb(255, 38, 162, 105),
                primary: isLight ? Color.FromArgb(255, 24, 24, 27) : Color.FromArgb(255, 255, 255, 255),
                secondary: isLight ? Color.FromArgb(255, 68, 72, 82) : Color.FromArgb(255, 208, 214, 224),
                muted: isLight ? Color.FromArgb(255, 112, 118, 130) : Color.FromArgb(255, 156, 163, 175),
                borderThickness: 1.0,
                radius: 12),

            _ => ResolveForestAmber(theme, isLight, rawBg)
        };
    }

    private static ResolvedShellPalette ResolveForestAmber(ThemeManifest? theme, bool isLight, Color rawBg)
    {
        var surfaceBg = isLight
            ? ColorConversionHelper.WithOpacity(ColorConversionHelper.Blend(rawBg, Color.FromArgb(255, 248, 234, 220), 0.45), 0.96)
            : ColorConversionHelper.WithOpacity(ColorConversionHelper.Blend(rawBg, Color.FromArgb(255, 6, 22, 17), 0.40), 0.94);

        var cardBg = isLight
            ? Color.FromArgb(255, 243, 221, 198)
            : Color.FromArgb(255, 14, 43, 33);

        var pillIdleBg = isLight
            ? Color.FromArgb(30, 9, 37, 28)
            : Color.FromArgb(30, 243, 210, 175);

        var border = isLight
            ? Color.FromArgb(145, 165, 87, 4)
            : Color.FromArgb(120, 243, 210, 175);

        var accent = ColorConversionHelper.ParseHexColor(theme?.Colors.Accent, Color.FromArgb(255, 165, 87, 4));
        var primary = isLight
            ? Color.FromArgb(255, 9, 37, 28)
            : Color.FromArgb(255, 248, 234, 220);

        var secondary = isLight
            ? Color.FromArgb(255, 124, 65, 3)
            : Color.FromArgb(255, 243, 210, 175);

        var muted = isLight
            ? Color.FromArgb(255, 62, 74, 68)
            : Color.FromArgb(255, 216, 189, 160);

        return Build(isLight, ShellStylePreset.ForestAmber, surfaceBg, cardBg, pillIdleBg, border, accent, Color.FromArgb(255, 78, 138, 102), primary, secondary, muted, 1.1, 14);
    }

    private static ResolvedShellPalette BuildLiquidGlass(bool isLight)
    {
        // Luminous iOS 26 clear-neutral frosted glass (no murky blue cast) so wallpaper glows right through.
        var surfaceColor = isLight ? Color.FromArgb(62, 255, 255, 255) : Color.FromArgb(46, 236, 240, 255);
        var cardColor = isLight ? Color.FromArgb(68, 255, 255, 255) : Color.FromArgb(44, 242, 244, 255);
        var pillIdleColor = isLight ? Color.FromArgb(72, 255, 255, 255) : Color.FromArgb(40, 255, 255, 255);
        var borderColor = isLight ? Color.FromArgb(228, 255, 255, 255) : Color.FromArgb(186, 255, 255, 255);
        var accent = isLight ? Color.FromArgb(255, 18, 22, 30) : Color.FromArgb(255, 250, 250, 252);
        var secondaryAccent = isLight ? Color.FromArgb(255, 52, 199, 89) : Color.FromArgb(255, 48, 209, 88);
        var primary = isLight ? Color.FromArgb(255, 16, 16, 22) : Color.FromArgb(255, 255, 255, 255);
        var secondary = isLight ? Color.FromArgb(255, 48, 48, 62) : Color.FromArgb(255, 236, 238, 248);
        var muted = isLight ? Color.FromArgb(255, 88, 88, 108) : Color.FromArgb(255, 198, 202, 220);

        var surfaceBrush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 1),
            GradientStops =
            {
                new GradientStop { Color = isLight ? Color.FromArgb(118, 255, 255, 255) : Color.FromArgb(76, 255, 255, 255), Offset = 0.0 },
                new GradientStop { Color = isLight ? Color.FromArgb(52, 248, 248, 255) : Color.FromArgb(28, 228, 232, 255), Offset = 0.48 },
                new GradientStop { Color = isLight ? Color.FromArgb(92, 255, 242, 255) : Color.FromArgb(58, 244, 228, 255), Offset = 1.0 }
            }
        };

        var cardBrush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 1),
            GradientStops =
            {
                new GradientStop { Color = isLight ? Color.FromArgb(112, 255, 255, 255) : Color.FromArgb(66, 255, 255, 255), Offset = 0.0 },
                new GradientStop { Color = isLight ? Color.FromArgb(48, 246, 248, 255) : Color.FromArgb(28, 232, 236, 255), Offset = 0.52 },
                new GradientStop { Color = isLight ? Color.FromArgb(84, 255, 244, 255) : Color.FromArgb(52, 244, 230, 255), Offset = 1.0 }
            }
        };

        // Double-sided iOS 26 specular Fresnel rim: bright top-left -> sheer middle -> bright bottom-right!
        var rimBrush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 1),
            GradientStops =
            {
                new GradientStop { Color = Color.FromArgb(245, 255, 255, 255), Offset = 0.0 },
                new GradientStop { Color = Color.FromArgb(48, 255, 255, 255), Offset = 0.36 },
                new GradientStop { Color = Color.FromArgb(44, 220, 234, 255), Offset = 0.64 },
                new GradientStop { Color = Color.FromArgb(215, 255, 248, 255), Offset = 1.0 }
            }
        };

        return Build(
            isLight,
            ShellStylePreset.Glass,
            surfaceColor,
            cardColor,
            pillIdleColor,
            borderColor,
            accent,
            secondaryAccent,
            primary,
            secondary,
            muted,
            1.0,
            22,
            surfaceBrush,
            cardBrush,
            rimBrush);
    }

    public static Brush BuildLiquidMeniscusBrush(bool isLight) => new LinearGradientBrush
    {
        StartPoint = new Point(0.5, 0),
        EndPoint = new Point(0.5, 1),
        GradientStops =
        {
            new GradientStop { Color = isLight ? Color.FromArgb(200, 255, 255, 255) : Color.FromArgb(132, 255, 255, 255), Offset = 0.0 },
            new GradientStop { Color = isLight ? Color.FromArgb(64, 235, 248, 255) : Color.FromArgb(32, 188, 230, 255), Offset = 0.45 },
            new GradientStop { Color = Color.FromArgb(0, 255, 255, 255), Offset = 1.0 }
        }
    };

    public static RadialGradientBrush BuildLiquidSpecBrush(bool isLight, Point hotspot, bool activeHover)
    {
        // Keep the overlay sheen whisper-subtle so it never stacks with the Fresnel shader and hides text.
        var peakAlpha = activeHover
            ? (isLight ? (byte)34 : (byte)20)
            : (isLight ? (byte)18 : (byte)10);
        return new RadialGradientBrush
        {
            Center = hotspot,
            GradientOrigin = hotspot,
            RadiusX = 0.44,
            RadiusY = 0.62,
            GradientStops =
            {
                new GradientStop { Color = Color.FromArgb(peakAlpha, 255, 255, 255), Offset = 0.0 },
                new GradientStop { Color = Color.FromArgb((byte)(peakAlpha / 3), 180, 226, 255), Offset = 0.55 },
                new GradientStop { Color = Color.FromArgb(0, 120, 200, 255), Offset = 1.0 }
            }
        };
    }

    public static uint GetLiquidAcrylicTintAbgr(bool isLight) =>
        isLight
            ? 0x42FFF6F0u // A=0x42, B=0xFF, G=0xF6, R=0xF0 — airy icy crystal
            : 0x3C301C10u; // A=0x3C, B=0x30, G=0x1C, R=0x10 — sheer deep sapphire glass

    private static ResolvedShellPalette Build(
        bool isLight,
        ShellStylePreset style,
        Color surface,
        Color card,
        Color pillIdle,
        Color border,
        Color accent,
        Color secondaryAccent,
        Color primary,
        Color secondary,
        Color muted,
        double borderThickness,
        double radius,
        Brush? customSurfaceBrush = null,
        Brush? customCardBrush = null,
        Brush? customBorderBrush = null)
    {
        var readableAccent = ColorConversionHelper.EnsureReadableAccent(accent, isLight);
        var accentFg = ColorConversionHelper.IsLightColor(accent)
            ? Color.FromArgb(255, 18, 22, 20)
            : Color.FromArgb(255, 248, 251, 255);

        return new ResolvedShellPalette(
            isLight,
            style,
            surface,
            card,
            pillIdle,
            border,
            accent,
            secondaryAccent,
            readableAccent,
            primary,
            secondary,
            muted,
            accentFg,
            borderThickness,
            radius,
            customSurfaceBrush,
            customCardBrush,
            customBorderBrush);
    }

    public static void ApplyDropletOrbAppearance(
        Border capsule,
        Border innerRing,
        FrameworkElement hoverGlow,
        Ellipse? notificationDot,
        ThemeManifest? theme,
        bool isHovered = false)
    {
        var p = Resolve(theme);

        // Clean sculpted glass / OLED droplet fill following the active theme (pure OLED black by default).
        var isGlass = p.StylePreset == ShellStylePreset.Glass;
        var isPureDark = !p.IsLight && p.StylePreset == ShellStylePreset.Nothing;
        var baseColor = isGlass
            ? (p.IsLight ? Color.FromArgb(108, 232, 244, 255) : Color.FromArgb(78, 18, 34, 58))
            : isPureDark
                ? Color.FromArgb(250, 6, 6, 8)
                : Color.FromArgb(p.IsLight ? (byte)242 : (byte)238, p.SurfaceBg.R, p.SurfaceBg.G, p.SurfaceBg.B);
        var topHighlight = isGlass
            ? Color.FromArgb(isHovered ? (byte)235 : (byte)195, 255, 255, 255)
            : p.IsLight
                ? Color.FromArgb(255, 255, 255, 255)
                : (isHovered ? Color.FromArgb(62, 255, 255, 255) : Color.FromArgb(32, 255, 255, 255));
        var bottomEdge = isGlass
            ? (p.IsLight ? Color.FromArgb(148, 174, 216, 255) : Color.FromArgb(128, 72, 168, 238))
            : isPureDark
                ? Color.FromArgb(255, 3, 3, 5)
                : Color.FromArgb(252, p.SurfaceBg.R, p.SurfaceBg.G, p.SurfaceBg.B);

        var bg = new RadialGradientBrush
        {
            Center = new Point(isGlass ? 0.30 : 0.35, isGlass ? 0.18 : 0.22),
            GradientOrigin = new Point(isGlass ? 0.28 : 0.35, isGlass ? 0.16 : 0.22),
            RadiusX = isGlass ? 0.96 : 0.90,
            RadiusY = isGlass ? 0.96 : 0.90
        };
        bg.GradientStops.Add(new GradientStop { Color = topHighlight, Offset = 0.0 });
        bg.GradientStops.Add(new GradientStop { Color = baseColor, Offset = isGlass ? 0.44 : 0.52 });
        bg.GradientStops.Add(new GradientStop { Color = bottomEdge, Offset = 1.0 });

        var rim = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 1)
        };
        if (isGlass)
        {
            rim.GradientStops.Add(new GradientStop { Color = Color.FromArgb(250, 255, 255, 255), Offset = 0.0 });
            rim.GradientStops.Add(new GradientStop { Color = Color.FromArgb(72, 186, 230, 255), Offset = 0.45 });
            rim.GradientStops.Add(new GradientStop { Color = isHovered ? Color.FromArgb(245, 56, 189, 248) : Color.FromArgb(215, 134, 218, 255), Offset = 1.0 });
        }
        else if (isHovered)
        {
            var hoverAccent = ColorConversionHelper.WithOpacity(p.AccentColor, p.IsLight ? 0.72 : 0.85);
            rim.GradientStops.Add(new GradientStop { Color = p.IsLight ? Color.FromArgb(180, 0, 0, 0) : Color.FromArgb(165, 255, 255, 255), Offset = 0.0 });
            rim.GradientStops.Add(new GradientStop { Color = hoverAccent, Offset = 1.0 });
        }
        else if (p.IsLight)
        {
            rim.GradientStops.Add(new GradientStop { Color = Color.FromArgb(95, 255, 255, 255), Offset = 0.0 });
            rim.GradientStops.Add(new GradientStop { Color = Color.FromArgb(52, 0, 0, 0), Offset = 1.0 });
        }
        else
        {
            rim.GradientStops.Add(new GradientStop { Color = Color.FromArgb(96, 255, 255, 255), Offset = 0.0 });
            rim.GradientStops.Add(new GradientStop { Color = Color.FromArgb(26, 255, 255, 255), Offset = 1.0 });
        }

        capsule.Background = bg;
        capsule.BorderBrush = rim;
        capsule.BorderThickness = new Thickness(isGlass ? 1.15 : 1.0);

        innerRing.BorderBrush = new SolidColorBrush(
            isGlass
                ? Color.FromArgb(isHovered ? (byte)136 : (byte)84, 255, 255, 255)
                : p.IsLight
                    ? Color.FromArgb(isHovered ? (byte)42 : (byte)20, 0, 0, 0)
                    : Color.FromArgb(isHovered ? (byte)52 : (byte)22, 255, 255, 255));

        if (hoverGlow is Border glowBorder)
        {
            glowBorder.Background = new SolidColorBrush(ColorConversionHelper.WithOpacity(p.AccentColor, p.IsLight ? 0.10 : 0.16));
            glowBorder.Opacity = isHovered ? 1.0 : 0.0;
        }

        if (notificationDot is not null)
        {
            notificationDot.Fill = p.AccentBrush;
            notificationDot.Stroke = new SolidColorBrush(Color.FromArgb(255, baseColor.R, baseColor.G, baseColor.B));
        }
    }
}
