using Microsoft.UI;
using Windows.UI;

namespace WinPersonalization.App.Helpers;

public static class ColorConversionHelper
{
    public static Color ParseHexColor(string? hex, Color fallback)
    {
        if (string.IsNullOrWhiteSpace(hex))
        {
            return fallback;
        }

        var span = hex.AsSpan().Trim();
        if (span.StartsWith("#"))
        {
            span = span[1..];
        }

        try
        {
            return span.Length switch
            {
                3 => Color.FromArgb(
                    255,
                    Convert.ToByte(new string(span[0], 2), 16),
                    Convert.ToByte(new string(span[1], 2), 16),
                    Convert.ToByte(new string(span[2], 2), 16)),
                6 => Color.FromArgb(
                    255,
                    Convert.ToByte(span[0..2].ToString(), 16),
                    Convert.ToByte(span[2..4].ToString(), 16),
                    Convert.ToByte(span[4..6].ToString(), 16)),
                8 => Color.FromArgb(
                    Convert.ToByte(span[0..2].ToString(), 16),
                    Convert.ToByte(span[2..4].ToString(), 16),
                    Convert.ToByte(span[4..6].ToString(), 16),
                    Convert.ToByte(span[6..8].ToString(), 16)),
                _ => fallback
            };
        }
        catch
        {
            return fallback;
        }
    }

    public static Color WithOpacity(Color baseColor, double opacity)
    {
        var clamped = Math.Clamp(opacity, 0.0, 1.0);
        return Color.FromArgb((byte)Math.Round(clamped * 255), baseColor.R, baseColor.G, baseColor.B);
    }

    public static Color Blend(Color a, Color b, double amount)
    {
        var t = Math.Clamp(amount, 0.0, 1.0);
        return Color.FromArgb(
            (byte)Math.Round(a.A + (b.A - a.A) * t),
            (byte)Math.Round(a.R + (b.R - a.R) * t),
            (byte)Math.Round(a.G + (b.G - a.G) * t),
            (byte)Math.Round(a.B + (b.B - a.B) * t));
    }

    public static double GetRelativeLuminance(Color color)
    {
        static double ToLinear(byte channel)
        {
            var s = channel / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * ToLinear(color.R)) +
               (0.7152 * ToLinear(color.G)) +
               (0.0722 * ToLinear(color.B));
    }

    public static Color EnsureReadableAccent(Color accent, bool isLightBackground)
    {
        var lum = GetRelativeLuminance(accent);
        if (!isLightBackground && lum < 0.28)
        {
            return Blend(accent, Color.FromArgb(255, 243, 210, 175), 0.52);
        }

        if (isLightBackground && lum > 0.45)
        {
            return Blend(accent, Color.FromArgb(255, 9, 37, 28), 0.55);
        }

        return accent;
    }

    public static bool IsLightColor(Color color)
    {
        var luminance = (0.2126 * color.R + 0.7152 * color.G + 0.0722 * color.B) / 255.0;
        return luminance > 0.55;
    }
}
