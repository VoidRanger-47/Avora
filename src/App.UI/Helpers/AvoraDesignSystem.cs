using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.UI;

namespace WinPersonalization.App.Helpers;

/// <summary>
/// Unified Avora Design System — single source of truth for colour palettes,
/// 5-tier Liquid Glass optical materials, Fresnel specular rims, typography accents,
/// spacing, and corner geometry shared across Avora App, Avora Island, Avora Hub,
/// and the companion orbs.
/// </summary>
internal static class AvoraDesignSystem
{
    // ── Shared Geometry Tokens ───────────────────────────────────────────────────────────────
    public const double RadiusHubOuter = 20.0;
    public const double RadiusHubCard = 13.0;
    public const double RadiusStage = 16.0;
    public const double RadiusControl = 9.0;
    public const double RadiusChip = 7.0;
    public const double RadiusOrb = 17.0;

    // ── Signature Avora Optical Palette (Sapphire-Obsidian Dark / Glacier-Porcelain Light) ──
    public static readonly Color DarkCanvas = Color.FromArgb(255, 11, 14, 22);
    public static readonly Color DarkChromeTop = Color.FromArgb(212, 22, 28, 42);
    public static readonly Color DarkChromeMid = Color.FromArgb(196, 13, 17, 27);
    public static readonly Color DarkChromeBot = Color.FromArgb(204, 18, 24, 38);
    public static readonly Color DarkPrimaryCardTop = Color.FromArgb(182, 30, 39, 58);
    public static readonly Color DarkPrimaryCardMid = Color.FromArgb(158, 17, 23, 36);
    public static readonly Color DarkPrimaryCardBot = Color.FromArgb(170, 22, 30, 47);
    public static readonly Color DarkElevatedTop = Color.FromArgb(208, 38, 49, 72);
    public static readonly Color DarkElevatedMid = Color.FromArgb(188, 22, 29, 46);
    public static readonly Color DarkElevatedBot = Color.FromArgb(198, 28, 38, 59);
    public static readonly Color DarkControlTop = Color.FromArgb(152, 46, 58, 82);
    public static readonly Color DarkControlBot = Color.FromArgb(132, 24, 32, 48);
    public static readonly Color DarkAccent = Color.FromArgb(255, 124, 196, 255);      // Avora Ice Sapphire
    public static readonly Color DarkAccent2 = Color.FromArgb(255, 72, 214, 168);      // Calm Emerald Signal
    public static readonly Color DarkTextPrimary = Color.FromArgb(255, 244, 247, 252);
    public static readonly Color DarkTextSecondary = Color.FromArgb(255, 198, 208, 226);
    public static readonly Color DarkTextMuted = Color.FromArgb(255, 146, 160, 184);

    public static readonly Color LightCanvas = Color.FromArgb(255, 232, 239, 248);
    public static readonly Color LightChromeTop = Color.FromArgb(220, 248, 251, 255);
    public static readonly Color LightChromeMid = Color.FromArgb(202, 236, 242, 251);
    public static readonly Color LightChromeBot = Color.FromArgb(212, 241, 246, 253);
    public static readonly Color LightPrimaryCardTop = Color.FromArgb(224, 255, 255, 255);
    public static readonly Color LightPrimaryCardMid = Color.FromArgb(198, 245, 249, 255);
    public static readonly Color LightPrimaryCardBot = Color.FromArgb(210, 238, 244, 252);
    public static readonly Color LightElevatedTop = Color.FromArgb(240, 255, 255, 255);
    public static readonly Color LightElevatedMid = Color.FromArgb(220, 248, 251, 255);
    public static readonly Color LightElevatedBot = Color.FromArgb(228, 241, 247, 255);
    public static readonly Color LightControlTop = Color.FromArgb(196, 255, 255, 255);
    public static readonly Color LightControlBot = Color.FromArgb(172, 230, 238, 249);
    public static readonly Color LightAccent = Color.FromArgb(255, 20, 108, 214);      // Deep Glacier Blue
    public static readonly Color LightAccent2 = Color.FromArgb(255, 20, 138, 92);
    public static readonly Color LightTextPrimary = Color.FromArgb(255, 14, 22, 34);
    public static readonly Color LightTextSecondary = Color.FromArgb(255, 50, 68, 92);
    public static readonly Color LightTextMuted = Color.FromArgb(255, 90, 108, 132);

    // ── Tier 1: Shell Chrome / Sidebar / Hub Frame ───────────────────────────────────────────
    public static LinearGradientBrush CreateShellChromeBrush(bool isLight) => new()
    {
        StartPoint = new Point(0, 0),
        EndPoint = new Point(0.88, 1.0),
        GradientStops =
        {
            new GradientStop { Color = isLight ? LightChromeTop : DarkChromeTop, Offset = 0.0 },
            new GradientStop { Color = isLight ? LightChromeMid : DarkChromeMid, Offset = 0.52 },
            new GradientStop { Color = isLight ? LightChromeBot : DarkChromeBot, Offset = 1.0 }
        }
    };

    // ── Tier 2: Primary Surface Cards ────────────────────────────────────────────────────────
    public static LinearGradientBrush CreatePrimaryCardBrush(bool isLight) => new()
    {
        StartPoint = new Point(0, 0),
        EndPoint = new Point(1.0, 1.0),
        GradientStops =
        {
            new GradientStop { Color = isLight ? LightPrimaryCardTop : DarkPrimaryCardTop, Offset = 0.0 },
            new GradientStop { Color = isLight ? LightPrimaryCardMid : DarkPrimaryCardMid, Offset = 0.48 },
            new GradientStop { Color = isLight ? LightPrimaryCardBot : DarkPrimaryCardBot, Offset = 1.0 }
        }
    };

    // ── Tier 3: Elevated Floating Modules & Stage ────────────────────────────────────────────
    public static LinearGradientBrush CreateElevatedCardBrush(bool isLight) => new()
    {
        StartPoint = new Point(0, 0),
        EndPoint = new Point(1.0, 1.0),
        GradientStops =
        {
            new GradientStop { Color = isLight ? LightElevatedTop : DarkElevatedTop, Offset = 0.0 },
            new GradientStop { Color = isLight ? LightElevatedMid : DarkElevatedMid, Offset = 0.50 },
            new GradientStop { Color = isLight ? LightElevatedBot : DarkElevatedBot, Offset = 1.0 }
        }
    };

    // ── Tier 4: Recessed Control Wells & Hover Pills ─────────────────────────────────────────
    public static LinearGradientBrush CreateControlWellBrush(bool isLight) => new()
    {
        StartPoint = new Point(0.5, 0),
        EndPoint = new Point(0.5, 1),
        GradientStops =
        {
            new GradientStop { Color = isLight ? LightControlTop : DarkControlTop, Offset = 0.0 },
            new GradientStop { Color = isLight ? LightControlBot : DarkControlBot, Offset = 1.0 }
        }
    };

    // ── Whisper-Thin Directional Fresnel Rim (no thick white borders!) ───────────────────────
    public static LinearGradientBrush CreateFresnelBorderBrush(bool isLight, bool hover = false)
    {
        byte topA = hover ? (byte)(isLight ? 245 : 196) : (isLight ? (byte)222 : (byte)132);
        byte midA = hover ? (byte)(isLight ? 110 : 72) : (isLight ? (byte)64 : (byte)32);
        byte botA = hover ? (byte)(isLight ? 196 : 148) : (isLight ? (byte)158 : (byte)92);
        var edgeBase = isLight ? Color.FromArgb(255, 255, 255, 255) : Color.FromArgb(255, 214, 232, 255);
        var bounce = isLight ? Color.FromArgb(255, 198, 220, 248) : Color.FromArgb(255, 168, 206, 255);
        return new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 1),
            GradientStops =
            {
                new GradientStop { Color = Color.FromArgb(topA, 255, 255, 255), Offset = 0.0 },
                new GradientStop { Color = Color.FromArgb(midA, edgeBase.R, edgeBase.G, edgeBase.B), Offset = 0.36 },
                new GradientStop { Color = Color.FromArgb((byte)Math.Max(14, midA - 10), edgeBase.R, edgeBase.G, edgeBase.B), Offset = 0.68 },
                new GradientStop { Color = Color.FromArgb(botA, bounce.R, bounce.G, bounce.B), Offset = 1.0 }
            }
        };
    }

    // ── Internal Top Meniscus Specular Hairline ──────────────────────────────────────────────
    public static LinearGradientBrush CreateTopSpecularBrush(bool isLight) => new()
    {
        StartPoint = new Point(0, 0),
        EndPoint = new Point(1, 0),
        GradientStops =
        {
            new GradientStop { Color = Color.FromArgb(0, 255, 255, 255), Offset = 0.0 },
            new GradientStop { Color = Color.FromArgb(isLight ? (byte)185 : (byte)108, 255, 255, 255), Offset = 0.32 },
            new GradientStop { Color = Color.FromArgb(isLight ? (byte)120 : (byte)56, 204, 228, 255), Offset = 0.70 },
            new GradientStop { Color = Color.FromArgb(0, 255, 255, 255), Offset = 1.0 }
        }
    };

    public static LinearGradientBrush CreateDividerBrush(bool isLight) => new()
    {
        StartPoint = new Point(0, 0),
        EndPoint = new Point(1, 0),
        GradientStops =
        {
            new GradientStop { Color = Color.FromArgb(0, 255, 255, 255), Offset = 0.0 },
            new GradientStop { Color = Color.FromArgb(isLight ? (byte)64 : (byte)68, isLight ? (byte)32 : (byte)220, isLight ? (byte)56 : (byte)236, isLight ? (byte)90 : (byte)255), Offset = 0.25 },
            new GradientStop { Color = Color.FromArgb(isLight ? (byte)48 : (byte)48, isLight ? (byte)32 : (byte)190, isLight ? (byte)56 : (byte)220, isLight ? (byte)90 : (byte)255), Offset = 0.75 },
            new GradientStop { Color = Color.FromArgb(0, 255, 255, 255), Offset = 1.0 }
        }
    };

    public static LinearGradientBrush CreatePrimaryButtonBrush(bool isLight, bool hover = false) => new()
    {
        StartPoint = new Point(0.5, 0),
        EndPoint = new Point(0.5, 1),
        GradientStops =
        {
            new GradientStop
            {
                Color = isLight
                    ? Color.FromArgb(hover ? (byte)255 : (byte)242, 26, 38, 56)
                    : Color.FromArgb(hover ? (byte)255 : (byte)246, 244, 249, 255),
                Offset = 0.0
            },
            new GradientStop
            {
                Color = isLight
                    ? Color.FromArgb(hover ? (byte)246 : (byte)230, 14, 22, 36)
                    : Color.FromArgb(hover ? (byte)244 : (byte)224, 206, 228, 252),
                Offset = 1.0
            }
        }
    };

    // ── Directional Skylight Wash (Tier 0, sits above Acrylic backdrop) ──────────────────────
    public static LinearGradientBrush CreateAmbientCanvasWash(bool isLight) => new()
    {
        StartPoint = new Point(0, 0),
        EndPoint = new Point(1, 1),
        GradientStops =
        {
            new GradientStop { Color = isLight ? Color.FromArgb(88, 246, 250, 255) : Color.FromArgb(104, 18, 26, 44), Offset = 0.0 },
            new GradientStop { Color = isLight ? Color.FromArgb(30, 218, 232, 248) : Color.FromArgb(82, 10, 14, 24), Offset = 0.46 },
            new GradientStop { Color = isLight ? Color.FromArgb(66, 204, 226, 250) : Color.FromArgb(94, 19, 26, 42), Offset = 1.0 }
        }
    };

    // ── Preview Window & Taskbar Optical Sheet ───────────────────────────────────────────────
    public static LinearGradientBrush CreatePreviewWindowBrush(bool isLight) => new()
    {
        StartPoint = new Point(0, 0),
        EndPoint = new Point(1, 1),
        GradientStops =
        {
            new GradientStop { Color = isLight ? Color.FromArgb(228, 255, 255, 255) : Color.FromArgb(198, 32, 42, 62), Offset = 0.0 },
            new GradientStop { Color = isLight ? Color.FromArgb(200, 244, 249, 255) : Color.FromArgb(174, 18, 24, 38), Offset = 0.50 },
            new GradientStop { Color = isLight ? Color.FromArgb(212, 238, 245, 254) : Color.FromArgb(186, 24, 33, 50), Offset = 1.0 }
        }
    };

    // ── Sculpted Companion Orb Optical Glass Body ────────────────────────────────────────────
    public static RadialGradientBrush CreateOrbGlassBodyBrush(bool isLight, bool isHovered)
    {
        var topGlint = isLight
            ? Color.FromArgb(isHovered ? (byte)230 : (byte)190, 255, 255, 255)
            : Color.FromArgb(isHovered ? (byte)112 : (byte)76, 224, 238, 255);
        var core = isLight
            ? Color.FromArgb(216, 242, 247, 254)
            : Color.FromArgb(196, 20, 27, 42);
        var baseEdge = isLight
            ? Color.FromArgb(224, 214, 228, 246)
            : Color.FromArgb(214, 14, 22, 36);
        return new RadialGradientBrush
        {
            Center = new Point(0.32, 0.22),
            GradientOrigin = new Point(0.28, 0.18),
            RadiusX = 0.94,
            RadiusY = 0.94,
            GradientStops =
            {
                new GradientStop { Color = topGlint, Offset = 0.0 },
                new GradientStop { Color = core, Offset = 0.48 },
                new GradientStop { Color = baseEdge, Offset = 1.0 }
            }
        };
    }

    // ── Hub / Island Glass Surface Helper ────────────────────────────────────────────────────
    public static void ApplyGlassCard(Border card, bool isLight, bool elevated = false, double radius = RadiusHubCard)
    {
        card.CornerRadius = new CornerRadius(radius);
        card.Background = elevated ? CreateElevatedCardBrush(isLight) : CreatePrimaryCardBrush(isLight);
        card.BorderBrush = CreateFresnelBorderBrush(isLight, hover: false);
        card.BorderThickness = new Thickness(0.95);
    }

    public static Border CreateTopSpecularHairline(bool isLight, double insetHorizontal = 14) => new()
    {
        Height = 1,
        Margin = new Thickness(insetHorizontal, 0, insetHorizontal, 0),
        VerticalAlignment = VerticalAlignment.Top,
        IsHitTestVisible = false,
        Background = CreateTopSpecularBrush(isLight)
    };
}
