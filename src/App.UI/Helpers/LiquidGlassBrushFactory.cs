using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.UI;

namespace WinPersonalization.App.Helpers;

/// <summary>
/// Centralized iOS 26-inspired Liquid Glass material factory for Avora Hub.
/// Establishes a clear 5-tier optical hierarchy (Canvas -> Chrome -> Primary -> Elevated -> Controls)
/// using GPU-accelerated multi-stop optical gradients and double-sided Fresnel specular borders
/// instead of flat uniform transparency.
/// </summary>
internal static class LiquidGlassBrushFactory
{
    public static LinearGradientBrush CreateShellChromeBrush(bool isLight) => new()
    {
        StartPoint = new Point(0, 0),
        EndPoint = new Point(0.9, 1.0),
        GradientStops =
        {
            new GradientStop { Color = isLight ? Color.FromArgb(204, 248, 251, 255) : Color.FromArgb(196, 22, 28, 42), Offset = 0.0 },
            new GradientStop { Color = isLight ? Color.FromArgb(178, 236, 243, 252) : Color.FromArgb(176, 14, 18, 28), Offset = 0.52 },
            new GradientStop { Color = isLight ? Color.FromArgb(192, 242, 246, 255) : Color.FromArgb(188, 18, 24, 38), Offset = 1.0 }
        }
    };

    public static LinearGradientBrush CreatePrimaryCardBrush(bool isLight) => new()
    {
        StartPoint = new Point(0, 0),
        EndPoint = new Point(1.0, 1.0),
        GradientStops =
        {
            new GradientStop { Color = isLight ? Color.FromArgb(208, 255, 255, 255) : Color.FromArgb(164, 32, 42, 62), Offset = 0.0 },
            new GradientStop { Color = isLight ? Color.FromArgb(178, 246, 249, 255) : Color.FromArgb(138, 18, 24, 38), Offset = 0.48 },
            new GradientStop { Color = isLight ? Color.FromArgb(190, 238, 245, 255) : Color.FromArgb(152, 24, 32, 50), Offset = 1.0 }
        }
    };

    public static LinearGradientBrush CreateElevatedCardBrush(bool isLight) => new()
    {
        StartPoint = new Point(0, 0),
        EndPoint = new Point(1.0, 1.0),
        GradientStops =
        {
            new GradientStop { Color = isLight ? Color.FromArgb(228, 255, 255, 255) : Color.FromArgb(198, 38, 48, 70), Offset = 0.0 },
            new GradientStop { Color = isLight ? Color.FromArgb(202, 248, 251, 255) : Color.FromArgb(178, 22, 29, 46), Offset = 0.50 },
            new GradientStop { Color = isLight ? Color.FromArgb(214, 240, 246, 255) : Color.FromArgb(190, 28, 38, 58), Offset = 1.0 }
        }
    };

    public static LinearGradientBrush CreateControlWellBrush(bool isLight) => new()
    {
        StartPoint = new Point(0.5, 0),
        EndPoint = new Point(0.5, 1),
        GradientStops =
        {
            new GradientStop { Color = isLight ? Color.FromArgb(178, 255, 255, 255) : Color.FromArgb(136, 46, 58, 82), Offset = 0.0 },
            new GradientStop { Color = isLight ? Color.FromArgb(148, 230, 238, 250) : Color.FromArgb(118, 24, 31, 48), Offset = 1.0 }
        }
    };

    /// <summary>
    /// Double-sided iOS 26 Fresnel rim: crisp luminous top-left glint, sheer midsection,
    /// subtle bottom-right chromatic bounce highlight.
    /// </summary>
    public static LinearGradientBrush CreateFresnelBorderBrush(bool isLight, bool hover = false)
    {
        byte topA = hover ? (byte)255 : (isLight ? (byte)242 : (byte)204);
        byte midA = hover ? (byte)(isLight ? 130 : 96) : (isLight ? (byte)76 : (byte)42);
        byte botA = hover ? (byte)238 : (isLight ? (byte)206 : (byte)162);
        return new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 1),
            GradientStops =
            {
                new GradientStop { Color = Color.FromArgb(topA, 255, 255, 255), Offset = 0.0 },
                new GradientStop { Color = Color.FromArgb(midA, 226, 240, 255), Offset = 0.36 },
                new GradientStop { Color = Color.FromArgb((byte)Math.Max(22, midA - 8), 204, 224, 255), Offset = 0.66 },
                new GradientStop { Color = Color.FromArgb(botA, 212, 234, 255), Offset = 1.0 }
            }
        };
    }

    public static LinearGradientBrush CreateDividerBrush(bool isLight) => new()
    {
        StartPoint = new Point(0, 0),
        EndPoint = new Point(1, 0),
        GradientStops =
        {
            new GradientStop { Color = Color.FromArgb(0, 255, 255, 255), Offset = 0.0 },
            new GradientStop { Color = Color.FromArgb(isLight ? (byte)160 : (byte)112, 255, 255, 255), Offset = 0.30 },
            new GradientStop { Color = Color.FromArgb(isLight ? (byte)110 : (byte)76, 198, 226, 255), Offset = 0.72 },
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
                    ? Color.FromArgb(hover ? (byte)255 : (byte)242, 30, 40, 58)
                    : Color.FromArgb(hover ? (byte)255 : (byte)244, 255, 255, 255),
                Offset = 0.0
            },
            new GradientStop
            {
                Color = isLight
                    ? Color.FromArgb(hover ? (byte)245 : (byte)228, 18, 24, 38)
                    : Color.FromArgb(hover ? (byte)242 : (byte)216, 214, 234, 255),
                Offset = 1.0
            }
        }
    };

    /// <summary>
    /// Subtle directional ambient skylight wash sitting above DesktopAcrylicBackdrop
    /// so the Hub canvas reads as deep curved optical glass instead of flat gray fog.
    /// </summary>
    public static LinearGradientBrush CreateAmbientCanvasWash(bool isLight) => new()
    {
        StartPoint = new Point(0, 0),
        EndPoint = new Point(1, 1),
        GradientStops =
        {
            new GradientStop { Color = isLight ? Color.FromArgb(84, 248, 252, 255) : Color.FromArgb(96, 18, 26, 42), Offset = 0.0 },
            new GradientStop { Color = isLight ? Color.FromArgb(24, 220, 232, 248) : Color.FromArgb(76, 10, 14, 24), Offset = 0.45 },
            new GradientStop { Color = isLight ? Color.FromArgb(64, 206, 228, 252) : Color.FromArgb(88, 20, 24, 40), Offset = 1.0 }
        }
    };

    /// <summary>
    /// Refined Taskbar/Widget frosted optical sheet for DesktopPreviewControl.
    /// </summary>
    public static LinearGradientBrush CreatePreviewWindowBrush(bool isLight) => new()
    {
        StartPoint = new Point(0, 0),
        EndPoint = new Point(1, 1),
        GradientStops =
        {
            new GradientStop { Color = isLight ? Color.FromArgb(218, 255, 255, 255) : Color.FromArgb(184, 34, 44, 64), Offset = 0.0 },
            new GradientStop { Color = isLight ? Color.FromArgb(186, 244, 249, 255) : Color.FromArgb(158, 18, 25, 40), Offset = 0.48 },
            new GradientStop { Color = isLight ? Color.FromArgb(204, 240, 246, 255) : Color.FromArgb(174, 26, 34, 52), Offset = 1.0 }
        }
    };
}
