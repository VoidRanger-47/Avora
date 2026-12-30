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
            new GradientStop { Color = isLight ? Color.FromArgb(168, 250, 252, 255) : Color.FromArgb(108, 34, 42, 62), Offset = 0.0 },
            new GradientStop { Color = isLight ? Color.FromArgb(132, 236, 242, 252) : Color.FromArgb(74, 20, 25, 38), Offset = 0.52 },
            new GradientStop { Color = isLight ? Color.FromArgb(152, 242, 244, 255) : Color.FromArgb(92, 28, 32, 50), Offset = 1.0 }
        }
    };

    public static LinearGradientBrush CreatePrimaryCardBrush(bool isLight) => new()
    {
        StartPoint = new Point(0, 0),
        EndPoint = new Point(1.0, 1.0),
        GradientStops =
        {
            new GradientStop { Color = isLight ? Color.FromArgb(156, 255, 255, 255) : Color.FromArgb(72, 255, 255, 255), Offset = 0.0 },
            new GradientStop { Color = isLight ? Color.FromArgb(112, 244, 248, 255) : Color.FromArgb(26, 212, 224, 255), Offset = 0.48 },
            new GradientStop { Color = isLight ? Color.FromArgb(128, 236, 244, 255) : Color.FromArgb(38, 176, 198, 244), Offset = 1.0 }
        }
    };

    public static LinearGradientBrush CreateElevatedCardBrush(bool isLight) => new()
    {
        StartPoint = new Point(0, 0),
        EndPoint = new Point(1.0, 1.0),
        GradientStops =
        {
            new GradientStop { Color = isLight ? Color.FromArgb(196, 255, 255, 255) : Color.FromArgb(124, 255, 255, 255), Offset = 0.0 },
            new GradientStop { Color = isLight ? Color.FromArgb(148, 246, 250, 255) : Color.FromArgb(58, 224, 234, 255), Offset = 0.50 },
            new GradientStop { Color = isLight ? Color.FromArgb(168, 240, 246, 255) : Color.FromArgb(80, 198, 214, 255), Offset = 1.0 }
        }
    };

    public static LinearGradientBrush CreateControlWellBrush(bool isLight) => new()
    {
        StartPoint = new Point(0.5, 0),
        EndPoint = new Point(0.5, 1),
        GradientStops =
        {
            new GradientStop { Color = isLight ? Color.FromArgb(120, 255, 255, 255) : Color.FromArgb(62, 255, 255, 255), Offset = 0.0 },
            new GradientStop { Color = isLight ? Color.FromArgb(72, 220, 232, 248) : Color.FromArgb(26, 196, 216, 255), Offset = 1.0 }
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
            new GradientStop { Color = isLight ? Color.FromArgb(72, 255, 255, 255) : Color.FromArgb(42, 168, 214, 255), Offset = 0.0 },
            new GradientStop { Color = Color.FromArgb(0, 120, 150, 200), Offset = 0.45 },
            new GradientStop { Color = isLight ? Color.FromArgb(46, 198, 224, 255) : Color.FromArgb(32, 184, 158, 255), Offset = 1.0 }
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
            new GradientStop { Color = isLight ? Color.FromArgb(174, 255, 255, 255) : Color.FromArgb(108, 255, 255, 255), Offset = 0.0 },
            new GradientStop { Color = isLight ? Color.FromArgb(118, 242, 248, 255) : Color.FromArgb(42, 202, 220, 255), Offset = 0.48 },
            new GradientStop { Color = isLight ? Color.FromArgb(148, 244, 240, 255) : Color.FromArgb(70, 210, 194, 255), Offset = 1.0 }
        }
    };
}
