using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;
using WinPersonalization.App.Helpers;
using WinPersonalization.Core.Models;

namespace WinPersonalization.App.FloatingShell;

internal enum AvoraHubLayoutKind
{
    LiquidGlass,
    Material,
    Arcade,
    MicaQuiet,
    Neo,
    Monochrome,
    Matte,
    Minecraft,
    Minimal,
    WarmClassic
}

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
        Brush? customBorderBrush = null,
        AvoraHubLayoutKind hubLayout = AvoraHubLayoutKind.WarmClassic,
        string themeLabel = "",
        bool isMinimalTheme = false,
        Color? accent2 = null,
        Color? accent3 = null,
        Color? accent4 = null,
        double hardShadowOffset = 0.0,
        bool useMono = false,
        double cardRadius = 12.0)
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
        HubLayout = hubLayout;
        ThemeLabel = themeLabel;
        IsMinimalTheme = isMinimalTheme;
        Accent2 = accent2 ?? secondaryAccentColor;
        Accent3 = accent3 ?? accentColor;
        Accent4 = accent4 ?? secondaryAccentColor;
        HardShadowOffset = hardShadowOffset;
        UseMono = useMono;
        CardRadius = cardRadius;
    }

    public bool IsLight { get; }
    public ShellStylePreset StylePreset { get; }
    public AvoraHubLayoutKind HubLayout { get; }
    public string ThemeLabel { get; }
    public bool IsMinimalTheme { get; }
    public Color SurfaceBg { get; }
    public Color CardBg { get; }
    public Color PillIdleBg { get; }
    public Color BorderColor { get; }
    public Color AccentColor { get; }
    public Color SecondaryAccentColor { get; }
    public Color Accent2 { get; }
    public Color Accent3 { get; }
    public Color Accent4 { get; }
    public Color ReadableAccent { get; }
    public Color PrimaryText { get; }
    public Color SecondaryText { get; }
    public Color MutedText { get; }
    public Color AccentForeground { get; }
    public double OuterBorderThickness { get; }
    public double CapsuleRadius { get; }
    public double HardShadowOffset { get; }
    public bool UseMono { get; }
    public double CardRadius { get; }

    private Brush? _surfaceBrush;
    private Brush? _cardBrush;
    private Brush? _pillIdleBrush;
    private Brush? _borderBrush;
    private SolidColorBrush? _accentBrush;
    private SolidColorBrush? _secondaryAccentBrush;
    private SolidColorBrush? _accent2Brush;
    private SolidColorBrush? _accent3Brush;
    private SolidColorBrush? _accent4Brush;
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
    public SolidColorBrush Accent2Brush => _accent2Brush ??= new(Accent2);
    public SolidColorBrush Accent3Brush => _accent3Brush ??= new(Accent3);
    public SolidColorBrush Accent4Brush => _accent4Brush ??= new(Accent4);
    public SolidColorBrush ReadableAccentBrush => _readableAccentBrush ??= new(ReadableAccent);
    public SolidColorBrush PrimaryBrush => _primaryBrush ??= new(PrimaryText);
    public SolidColorBrush SecondaryBrush => _secondaryBrush ??= new(SecondaryText);
    public SolidColorBrush MutedBrush => _mutedBrush ??= new(MutedText);
    public SolidColorBrush AccentFgBrush => _accentFgBrush ??= new(AccentForeground);
    public ElementTheme Theme => IsLight ? ElementTheme.Light : ElementTheme.Dark;
}

internal sealed class WindhawkOrbPalette
{
    public WindhawkOrbPalette(
        string name,
        bool isLight,
        Color topBg,
        Color bottomBg,
        Color cardBg,
        Color accent,
        Color textPrimary,
        Color textMuted,
        int opacityPercent,
        int scalePercent,
        bool isLiquidGlassLook,
        Color? flatBorderColor = null,
        double flatBorderThickness = 0.0,
        string lookId = "None",
        string themeId = "Obsidian",
        bool isMinimalTheme = true,
        Color? accent2 = null,
        Color? accent3 = null,
        Color? accent4 = null,
        double hardShadowOffset = 0.0,
        bool useMono = false,
        double outerRadius = 18.0,
        double cardRadius = 14.0)
    {
        Name = name;
        IsLight = isLight;
        TopBg = topBg;
        BottomBg = bottomBg;
        CardBg = cardBg;
        Accent = accent;
        TextPrimary = textPrimary;
        TextMuted = textMuted;
        OpacityPercent = opacityPercent;
        ScalePercent = scalePercent;
        IsLiquidGlassLook = isLiquidGlassLook;
        FlatBorderColor = flatBorderColor;
        FlatBorderThickness = flatBorderThickness;
        LookId = lookId;
        ThemeId = themeId;
        IsMinimalTheme = isMinimalTheme;
        Accent2 = accent2 ?? accent;
        Accent3 = accent3 ?? accent;
        Accent4 = accent4 ?? accent;
        HardShadowOffset = hardShadowOffset;
        UseMono = useMono;
        OuterRadius = outerRadius;
        CardRadius = cardRadius;
    }

    public string Name { get; }
    public bool IsLight { get; }
    public Color TopBg { get; }
    public Color BottomBg { get; }
    public Color CardBg { get; }
    public Color Accent { get; }
    public Color Accent2 { get; }
    public Color Accent3 { get; }
    public Color Accent4 { get; }
    public Color TextPrimary { get; }
    public Color TextMuted { get; }
    public int OpacityPercent { get; }
    public int ScalePercent { get; }
    public bool IsLiquidGlassLook { get; }
    public Color? FlatBorderColor { get; }
    public double FlatBorderThickness { get; }
    public string LookId { get; }
    public string ThemeId { get; }
    public bool IsMinimalTheme { get; }
    public double HardShadowOffset { get; }
    public bool UseMono { get; }
    public double OuterRadius { get; }
    public double CardRadius { get; }
}

internal static class ShellThemePalette
{
    private static readonly object LiteCacheLock = new();
    private static DateTime _liteSettingsMtimeUtc = DateTime.MinValue;
    private static WindhawkOrbPalette? _liteCachedPalette;

    public static void InvalidateWindhawkOrbPaletteCache()
    {
        lock (LiteCacheLock)
        {
            _liteCachedPalette = null;
            _liteSettingsMtimeUtc = DateTime.MinValue;
        }
    }

    public static DateTime GetLiteSettingsMtimeUtc()
    {
        try
        {
            var path = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AvoraIslandLite", "settings.ini");
            return File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue;
        }
        catch
        {
            return DateTime.MinValue;
        }
    }

    /// <summary>
    /// Reads the live active theme / look / opacity / scale from AvoraIslandLite's settings.ini
    /// (timestamp-cached) so the left &amp; right orbs visually match the main Windhawk pill 1:1.
    /// </summary>
    public static WindhawkOrbPalette LoadWindhawkOrbPalette()
    {
        lock (LiteCacheLock)
        {
            var mtime = GetLiteSettingsMtimeUtc();
            if (_liteCachedPalette is not null && mtime == _liteSettingsMtimeUtc)
            {
                return _liteCachedPalette;
            }

            var themeId = "Obsidian";
            var lookId = "None";
            var opacity = 96;
            var scale = 100;

            try
            {
                var path = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AvoraIslandLite", "settings.ini");
                if (File.Exists(path))
                {
                    foreach (var raw in File.ReadAllLines(path))
                    {
                        var eq = raw.IndexOf('=');
                        if (eq <= 0) continue;
                        var k = raw[..eq].Trim();
                        var v = raw[(eq + 1)..].Trim();
                        if (k.Equals("theme", StringComparison.OrdinalIgnoreCase)) themeId = v;
                        else if (k.Equals("look", StringComparison.OrdinalIgnoreCase)) lookId = v;
                        else if (k.Equals("opacity", StringComparison.OrdinalIgnoreCase) && int.TryParse(v, out var op)) opacity = Math.Clamp(op, 65, 100);
                        else if (k.Equals("scale", StringComparison.OrdinalIgnoreCase) && int.TryParse(v, out var sc)) scale = Math.Clamp(sc, 70, 160);
                    }
                }
            }
            catch
            {
                // Fall back safely to default Obsidian palette.
            }

            _liteSettingsMtimeUtc = mtime;
            _liteCachedPalette = BuildWindhawkOrbPalette(themeId, lookId, opacity, scale);
            return _liteCachedPalette;
        }
    }

    private static WindhawkOrbPalette BuildWindhawkOrbPalette(string themeId, string lookId, int opacity, int scale)
    {
        static Color Hex(int rgb) => Color.FromArgb(255, (byte)((rgb >> 16) & 0xFF), (byte)((rgb >> 8) & 0xFF), (byte)(rgb & 0xFF));
        static Color ToWinUi(System.Drawing.Color c) => Color.FromArgb(255, c.R, c.G, c.B);

        // Exact Drapeo/Studio look overrides when look != None
        if (!lookId.Equals("None", StringComparison.OrdinalIgnoreCase) &&
            Enum.TryParse<AvoraIslandLite.DrapeoLook>(lookId, ignoreCase: true, out var parsedLook) &&
            AvoraIslandLite.DrapeoStyleSpec.Get(parsedLook) is { } spec)
        {
            var isGlass = parsedLook == AvoraIslandLite.DrapeoLook.LiquidGlass;
            var hasHardBorder = spec.ShadowOffset > 0.0f || parsedLook == AvoraIslandLite.DrapeoLook.Minecraft;
            Color? flatBorder = isGlass ? null : (hasHardBorder ? ToWinUi(spec.Border) : ToWinUi(spec.Border));
            var borderW = isGlass ? 0.0 : (hasHardBorder ? spec.BorderWidth : 1.0);
            var topBg = parsedLook switch
            {
                AvoraIslandLite.DrapeoLook.Material => Hex(0x20261D),
                AvoraIslandLite.DrapeoLook.Arcade => Hex(0x171D29),
                AvoraIslandLite.DrapeoLook.Windows11 => Hex(0x24252A),
                AvoraIslandLite.DrapeoLook.Neo => Hex(0x1A1B2A),
                AvoraIslandLite.DrapeoLook.Monochrome => Hex(0x0D0D10),
                AvoraIslandLite.DrapeoLook.Matte => Hex(0x202227),
                AvoraIslandLite.DrapeoLook.Minecraft => Hex(0x242822),
                _ => ToWinUi(spec.OuterBg)
            };
            var botBg = parsedLook switch
            {
                AvoraIslandLite.DrapeoLook.Material => Hex(0x161B14),
                AvoraIslandLite.DrapeoLook.Arcade => Hex(0x10141E),
                AvoraIslandLite.DrapeoLook.Windows11 => Hex(0x1B1C20),
                AvoraIslandLite.DrapeoLook.Neo => Hex(0x13131F),
                AvoraIslandLite.DrapeoLook.Monochrome => Hex(0x050507),
                AvoraIslandLite.DrapeoLook.Matte => Hex(0x17181C),
                AvoraIslandLite.DrapeoLook.Minecraft => Hex(0x181A17),
                _ => Hex(0x161924)
            };
            return new WindhawkOrbPalette(
                spec.Name,
                isLight: false,
                topBg,
                botBg,
                ToWinUi(spec.CardBg),
                ToWinUi(spec.Accent),
                ToWinUi(spec.TextPrimary),
                ToWinUi(spec.TextMuted),
                opacity,
                scale,
                isGlass,
                flatBorder,
                borderW,
                lookId: parsedLook.ToString(),
                themeId: themeId,
                isMinimalTheme: false,
                accent2: ToWinUi(spec.Accent2),
                accent3: ToWinUi(spec.Accent3),
                accent4: ToWinUi(spec.Accent4),
                hardShadowOffset: spec.ShadowOffset,
                useMono: spec.UseMono,
                outerRadius: spec.OuterRadius,
                cardRadius: spec.CardRadius);
        }

        // Exact 8 Windhawk Dynamic Island flat-material palettes (verbatim from src/AvoraIslandLite/ThemesAndState.cs)
        return themeId.ToLowerInvariant() switch
        {
            "graphite" => new("Graphite", false, Hex(0x222326), Hex(0x16171A), Hex(0x2C2F36), Hex(0x8AB4F8), Hex(0xF3F4F6), Hex(0x7E8492), opacity, scale, false, lookId: "None", themeId: "Graphite", isMinimalTheme: true, accent2: Hex(0x9FB7D8), accent3: Hex(0x7AC7A0), accent4: Hex(0xE0B36B), outerRadius: 18, cardRadius: 14),
            "slate" => new("Slate", false, Hex(0x1D2532), Hex(0x121822), Hex(0x273243), Hex(0x60A5FA), Hex(0xEEF4FF), Hex(0x7487A5), opacity, scale, false, lookId: "None", themeId: "Slate", isMinimalTheme: true, accent2: Hex(0x7CC4FF), accent3: Hex(0x52C992), accent4: Hex(0xE5B567), outerRadius: 18, cardRadius: 14),
            "nord" => new("Nord", false, Hex(0x2E3440), Hex(0x232831), Hex(0x3B4252), Hex(0x88C0D0), Hex(0xECEFF4), Hex(0x8C96A8), opacity, scale, false, lookId: "None", themeId: "Nord", isMinimalTheme: true, accent2: Hex(0x81A1C1), accent3: Hex(0xA3BE8C), accent4: Hex(0xEBCB8B), outerRadius: 18, cardRadius: 14),
            "evergreen" => new("Evergreen", false, Hex(0x15261F), Hex(0x0E1915), Hex(0x1E342B), Hex(0x52C992), Hex(0xECF7F1), Hex(0x6F8E7F), opacity, scale, false, lookId: "None", themeId: "Evergreen", isMinimalTheme: true, accent2: Hex(0x7FD1B2), accent3: Hex(0xE5C17B), accent4: Hex(0x8EC5E8), outerRadius: 18, cardRadius: 14),
            "espresso" => new("Espresso", false, Hex(0x261E19), Hex(0x18120F), Hex(0x332822), Hex(0xE29E63), Hex(0xF7EFE7), Hex(0x8F7C6C), opacity, scale, false, lookId: "None", themeId: "Espresso", isMinimalTheme: true, accent2: Hex(0xD4B596), accent3: Hex(0x86B89A), accent4: Hex(0xE07A6B), outerRadius: 18, cardRadius: 14),
            "plum" => new("Plum", false, Hex(0x251C2B), Hex(0x18111D), Hex(0x32263B), Hex(0xC896F2), Hex(0xF5EFF9), Hex(0x8B799B), opacity, scale, false, lookId: "None", themeId: "Plum", isMinimalTheme: true, accent2: Hex(0x9FB6F5), accent3: Hex(0xF09BB8), accent4: Hex(0x88D4B8), outerRadius: 18, cardRadius: 14),
            "porcelain" => new("Porcelain", true, Hex(0xF7F7FA), Hex(0xECECF2), Hex(0xE0E0EA), Hex(0x0A66D9), Hex(0x141519), Hex(0x707582), opacity, scale, false, lookId: "None", themeId: "Porcelain", isMinimalTheme: true, accent2: Hex(0x1C7ED6), accent3: Hex(0x2B8A3E), accent4: Hex(0xD9480F), outerRadius: 18, cardRadius: 14),
            _ => new("Obsidian", false, Hex(0x141418), Hex(0x09090C), Hex(0x1E1E25), Hex(0xFF6B5E), Hex(0xF5F5F7), Hex(0x71717E), opacity, scale, false, lookId: "None", themeId: "Obsidian", isMinimalTheme: true, accent2: Hex(0x8AB4F8), accent3: Hex(0x52C992), accent4: Hex(0xF2C97D), outerRadius: 18, cardRadius: 14)
        };
    }

    /// <summary>
    /// Clean flat material matching the main Dynamic Island: soft downward depth shading,
    /// soft drop shadow, subtle hover accent wash, and ZERO rim lighting or glossy glass rings.
    /// </summary>
    public static void ApplyWindhawkOrbAppearance(
        Border capsule,
        Border innerRing,
        Border shadowOuter,
        Border shadowInner,
        FrameworkElement hoverGlow,
        Ellipse? statusDot,
        WindhawkOrbPalette wp,
        bool isHovered = false)
    {
        var baseAlpha = (byte)Math.Clamp((int)Math.Round(wp.OpacityPercent * 2.55), 185, 255);
        var topCol = Color.FromArgb(baseAlpha, wp.TopBg.R, wp.TopBg.G, wp.TopBg.B);
        var botCol = Color.FromArgb(baseAlpha, wp.BottomBg.R, wp.BottomBg.G, wp.BottomBg.B);

        capsule.Background = new LinearGradientBrush
        {
            StartPoint = new Point(0.5, 0.0),
            EndPoint = new Point(0.5, 1.0),
            GradientStops =
            {
                new GradientStop { Color = topCol, Offset = 0.0 },
                new GradientStop { Color = botCol, Offset = 1.0 }
            }
        };

        if (wp.FlatBorderColor is { } bc && wp.FlatBorderThickness > 0.1)
        {
            capsule.BorderBrush = new SolidColorBrush(bc);
            capsule.BorderThickness = new Thickness(wp.FlatBorderThickness);
        }
        else
        {
            capsule.BorderBrush = null;
            capsule.BorderThickness = new Thickness(0);
        }

        // Zero concentric inner glass ring in flat material mode
        innerRing.Visibility = Visibility.Collapsed;

        // Soft ambient drop shadow mirroring the main pill's floating depth
        shadowOuter.Visibility = Visibility.Visible;
        shadowInner.Visibility = Visibility.Visible;
        shadowOuter.Background = new SolidColorBrush(Color.FromArgb(wp.IsLight ? (byte)28 : (byte)64, 0, 0, 0));
        shadowInner.Background = new SolidColorBrush(Color.FromArgb(wp.IsLight ? (byte)40 : (byte)90, 0, 0, 0));

        if (hoverGlow is Border glowBorder)
        {
            glowBorder.Background = new SolidColorBrush(Color.FromArgb(wp.IsLight ? (byte)26 : (byte)36, wp.Accent.R, wp.Accent.G, wp.Accent.B));
            glowBorder.Opacity = isHovered ? 1.0 : 0.0;
        }

        if (statusDot is not null)
        {
            statusDot.Fill = new SolidColorBrush(wp.Accent);
            statusDot.Stroke = new SolidColorBrush(Color.FromArgb(255, wp.BottomBg.R, wp.BottomBg.G, wp.BottomBg.B));
        }
    }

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
        if (id.Contains("minecraft", StringComparison.OrdinalIgnoreCase)) return ShellStylePreset.Minecraft;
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
        ShellStylePreset.Minecraft => preferLight ? "look-minecraft-light" : "look-minecraft-dark",
        ShellStylePreset.Material => preferLight ? "look-material-light" : "look-material-dark",
        ShellStylePreset.Windows11 => "look-win11-dark",
        _ => preferLight ? "daylight-paper" : "obsidian-linear"
    };

    public static ResolvedShellPalette ResolveFromWindhawkPalette(WindhawkOrbPalette wp)
    {
        if (wp.IsLiquidGlassLook)
        {
            return BuildLiquidGlass(wp.IsLight);
        }

        if (wp.IsMinimalTheme)
        {
            var minBorder = wp.IsLight
                ? Color.FromArgb(46, 20, 21, 25)
                : Color.FromArgb(0, 0, 0, 0);
            var minPill = wp.IsLight
                ? Color.FromArgb(20, 20, 21, 25)
                : Color.FromArgb(26, wp.TextPrimary.R, wp.TextPrimary.G, wp.TextPrimary.B);
            var minSecondary = ColorConversionHelper.Blend(wp.TextPrimary, wp.TextMuted, 0.42);
            var minSurfaceBrush = new LinearGradientBrush
            {
                StartPoint = new Point(0.5, 0.0),
                EndPoint = new Point(0.5, 1.0),
                GradientStops =
                {
                    new GradientStop { Color = Color.FromArgb(wp.IsLight ? (byte)252 : (byte)248, wp.TopBg.R, wp.TopBg.G, wp.TopBg.B), Offset = 0.0 },
                    new GradientStop { Color = Color.FromArgb(wp.IsLight ? (byte)252 : (byte)248, wp.BottomBg.R, wp.BottomBg.G, wp.BottomBg.B), Offset = 1.0 }
                }
            };
            return Build(
                wp.IsLight,
                ShellStylePreset.Matte,
                Color.FromArgb(248, wp.TopBg.R, wp.TopBg.G, wp.TopBg.B),
                wp.CardBg,
                minPill,
                minBorder,
                wp.Accent,
                wp.Accent2,
                wp.TextPrimary,
                minSecondary,
                wp.TextMuted,
                wp.IsLight ? 0.8 : 0.0,
                wp.OuterRadius,
                customSurfaceBrush: minSurfaceBrush,
                hubLayout: AvoraHubLayoutKind.Minimal,
                themeLabel: wp.Name,
                isMinimalTheme: true,
                accent2: wp.Accent2,
                accent3: wp.Accent3,
                accent4: wp.Accent4,
                hardShadowOffset: 0.0,
                useMono: false,
                cardRadius: wp.CardRadius);
        }

        var (style, hubLayout) = wp.LookId.ToLowerInvariant() switch
        {
            "material" => (ShellStylePreset.Material, AvoraHubLayoutKind.Material),
            "arcade" => (ShellStylePreset.Arcade, AvoraHubLayoutKind.Arcade),
            "windows11" => (ShellStylePreset.Windows11, AvoraHubLayoutKind.MicaQuiet),
            "neo" => (ShellStylePreset.Neo, AvoraHubLayoutKind.Neo),
            "monochrome" => (ShellStylePreset.Nothing, AvoraHubLayoutKind.Monochrome),
            "matte" => (ShellStylePreset.Matte, AvoraHubLayoutKind.Matte),
            "minecraft" => (ShellStylePreset.Minecraft, AvoraHubLayoutKind.Minecraft),
            _ => (ShellStylePreset.Matte, AvoraHubLayoutKind.Matte)
        };

        var borderCol = wp.FlatBorderColor
            ?? ColorConversionHelper.Blend(wp.CardBg, wp.TextPrimary, wp.IsLight ? 0.16 : 0.14);
        var pillIdle = wp.IsLight
            ? Color.FromArgb(22, wp.TextPrimary.R, wp.TextPrimary.G, wp.TextPrimary.B)
            : (hubLayout == AvoraHubLayoutKind.Monochrome
                ? Color.FromArgb(255, 22, 22, 26)
                : Color.FromArgb(26, wp.TextPrimary.R, wp.TextPrimary.G, wp.TextPrimary.B));
        var secondaryText = ColorConversionHelper.Blend(wp.TextPrimary, wp.TextMuted, 0.42);
        var borderThick = wp.HardShadowOffset > 0 || hubLayout == AvoraHubLayoutKind.Minecraft
            ? Math.Max(1.8, wp.FlatBorderThickness)
            : (wp.FlatBorderThickness > 0 ? Math.Min(1.2, wp.FlatBorderThickness) : 1.0);
        return Build(
            wp.IsLight,
            style,
            Color.FromArgb(wp.IsLight ? (byte)250 : (byte)248, wp.TopBg.R, wp.TopBg.G, wp.TopBg.B),
            wp.CardBg,
            pillIdle,
            borderCol,
            wp.Accent,
            wp.Accent2,
            wp.TextPrimary,
            secondaryText,
            wp.TextMuted,
            borderThick,
            wp.OuterRadius,
            hubLayout: hubLayout,
            themeLabel: wp.Name,
            isMinimalTheme: false,
            accent2: wp.Accent2,
            accent3: wp.Accent3,
            accent4: wp.Accent4,
            hardShadowOffset: wp.HardShadowOffset,
            useMono: wp.UseMono,
            cardRadius: wp.CardRadius);
    }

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

            ShellStylePreset.Minecraft when isLight => Build(
                isLight: true,
                style: style,
                surface: Color.FromArgb(248, 242, 239, 230),
                card: Color.FromArgb(255, 250, 248, 242),
                pillIdle: Color.FromArgb(30, 62, 126, 36),
                border: Color.FromArgb(200, 154, 143, 122),
                accent: Color.FromArgb(255, 62, 126, 36),
                secondaryAccent: Color.FromArgb(255, 27, 142, 153),
                primary: Color.FromArgb(255, 27, 31, 24),
                secondary: Color.FromArgb(255, 68, 76, 60),
                muted: Color.FromArgb(255, 110, 116, 100),
                borderThickness: 2.0,
                radius: 2),

            ShellStylePreset.Minecraft => Build(
                isLight: false,
                style: style,
                surface: Color.FromArgb(252, 29, 31, 28),
                card: Color.FromArgb(255, 45, 48, 43),
                pillIdle: Color.FromArgb(255, 58, 62, 56),
                border: Color.FromArgb(255, 74, 78, 71),
                accent: Color.FromArgb(255, 94, 168, 58),
                secondaryAccent: Color.FromArgb(255, 76, 226, 224),
                primary: Color.FromArgb(255, 244, 246, 238),
                secondary: Color.FromArgb(255, 198, 204, 185),
                muted: Color.FromArgb(255, 141, 148, 129),
                borderThickness: 2.0,
                radius: 2),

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
        // Unified Avora Design System Liquid Glass: smoked sapphire-obsidian dark / glacier-porcelain light
        // with whisper-thin Fresnel rims — zero flat milky white cards or double-thick borders.
        var surfaceColor = isLight ? AvoraDesignSystem.LightChromeMid : AvoraDesignSystem.DarkChromeMid;
        var cardColor = isLight ? AvoraDesignSystem.LightPrimaryCardMid : AvoraDesignSystem.DarkPrimaryCardMid;
        var pillIdleColor = isLight ? AvoraDesignSystem.LightControlBot : AvoraDesignSystem.DarkControlBot;
        var borderColor = isLight ? Color.FromArgb(196, 255, 255, 255) : Color.FromArgb(108, 214, 232, 255);
        var accent = isLight ? AvoraDesignSystem.LightAccent : AvoraDesignSystem.DarkAccent;
        var secondaryAccent = isLight ? AvoraDesignSystem.LightAccent2 : AvoraDesignSystem.DarkAccent2;
        var primary = isLight ? AvoraDesignSystem.LightTextPrimary : AvoraDesignSystem.DarkTextPrimary;
        var secondary = isLight ? AvoraDesignSystem.LightTextSecondary : AvoraDesignSystem.DarkTextSecondary;
        var muted = isLight ? AvoraDesignSystem.LightTextMuted : AvoraDesignSystem.DarkTextMuted;

        var surfaceBrush = AvoraDesignSystem.CreateShellChromeBrush(isLight);
        var cardBrush = AvoraDesignSystem.CreatePrimaryCardBrush(isLight);
        var rimBrush = AvoraDesignSystem.CreateFresnelBorderBrush(isLight, hover: false);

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
            0.95,
            AvoraDesignSystem.RadiusHubOuter,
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
        Brush? customBorderBrush = null,
        AvoraHubLayoutKind? hubLayout = null,
        string themeLabel = "",
        bool isMinimalTheme = false,
        Color? accent2 = null,
        Color? accent3 = null,
        Color? accent4 = null,
        double? hardShadowOffset = null,
        bool? useMono = null,
        double? cardRadius = null)
    {
        var readableAccent = ColorConversionHelper.EnsureReadableAccent(accent, isLight);
        var accentFg = ColorConversionHelper.IsLightColor(accent)
            ? Color.FromArgb(255, 18, 22, 20)
            : Color.FromArgb(255, 248, 251, 255);
        var resolvedLayout = hubLayout ?? style switch
        {
            ShellStylePreset.Glass => AvoraHubLayoutKind.LiquidGlass,
            ShellStylePreset.Material => AvoraHubLayoutKind.Material,
            ShellStylePreset.Arcade => AvoraHubLayoutKind.Arcade,
            ShellStylePreset.Windows11 => AvoraHubLayoutKind.MicaQuiet,
            ShellStylePreset.Neo => AvoraHubLayoutKind.Neo,
            ShellStylePreset.Nothing => AvoraHubLayoutKind.Monochrome,
            ShellStylePreset.Matte => AvoraHubLayoutKind.Matte,
            ShellStylePreset.Minecraft => AvoraHubLayoutKind.Minecraft,
            _ => AvoraHubLayoutKind.WarmClassic
        };
        var resolvedShadow = hardShadowOffset ?? (resolvedLayout is AvoraHubLayoutKind.Arcade or AvoraHubLayoutKind.Neo ? 3.0 : (resolvedLayout == AvoraHubLayoutKind.Minecraft ? 2.0 : 0.0));
        var resolvedMono = useMono ?? resolvedLayout is AvoraHubLayoutKind.Arcade or AvoraHubLayoutKind.Neo or AvoraHubLayoutKind.Monochrome or AvoraHubLayoutKind.Minecraft;
        var resolvedCardRadius = cardRadius ?? resolvedLayout switch
        {
            AvoraHubLayoutKind.Minecraft => 0.0,
            AvoraHubLayoutKind.Arcade => 5.0,
            AvoraHubLayoutKind.Neo => 8.0,
            AvoraHubLayoutKind.MicaQuiet => 9.0,
            AvoraHubLayoutKind.Material => 18.0,
            AvoraHubLayoutKind.LiquidGlass => AvoraDesignSystem.RadiusHubCard,
            AvoraHubLayoutKind.Monochrome => 12.0,
            AvoraHubLayoutKind.Minimal => 14.0,
            _ => 12.0
        };
        var resolvedLabel = string.IsNullOrWhiteSpace(themeLabel) ? style.ToString() : themeLabel;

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
            customBorderBrush,
            resolvedLayout,
            resolvedLabel,
            isMinimalTheme,
            accent2,
            accent3,
            accent4,
            resolvedShadow,
            resolvedMono,
            resolvedCardRadius);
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

        capsule.Background = isGlass
            ? AvoraDesignSystem.CreateOrbGlassBodyBrush(p.IsLight, isHovered)
            : bg;
        capsule.BorderBrush = isGlass
            ? AvoraDesignSystem.CreateFresnelBorderBrush(p.IsLight, isHovered)
            : rim;
        capsule.BorderThickness = new Thickness(isGlass ? 0.95 : 1.0);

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
