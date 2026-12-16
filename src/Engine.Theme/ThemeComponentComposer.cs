using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Engine;

/// <summary>
/// Implements modular component-level theme interoperability (colors from Theme A,
/// typography from Theme B, window geometry from Theme C, widgets from Theme D).
/// </summary>
public sealed class ThemeComponentComposer : ICustomizationEngine
{
    public ThemeManifest ComposeProfileTheme(
        ThemeManifest baseTheme,
        IReadOnlyDictionary<ThemeComponentFlags, ThemeManifest> overrides)
    {
        ArgumentNullException.ThrowIfNull(baseTheme);
        ArgumentNullException.ThrowIfNull(overrides);

        var composed = baseTheme.Clone();
        composed.Id = $"composed-{Guid.NewGuid().ToString("N")[..8]}";
        composed.IsBuiltIn = false;
        composed.Author = "Component Composer";
        composed.CreatedUtc = DateTimeOffset.UtcNow;
        composed.ModifiedUtc = DateTimeOffset.UtcNow;

        foreach (var (component, source) in overrides)
        {
            if (component.HasFlag(ThemeComponentFlags.Colors))
            {
                composed.Colors = source.Clone().Colors;
                composed.PreferredMode = source.PreferredMode;
            }

            if (component.HasFlag(ThemeComponentFlags.Typography))
            {
                composed.Typography = source.Clone().Typography;
            }

            if (component.HasFlag(ThemeComponentFlags.WindowAppearance))
            {
                composed.WindowAppearance = source.Clone().WindowAppearance;
            }

            if (component.HasFlag(ThemeComponentFlags.Wallpaper))
            {
                composed.Wallpaper = source.Clone().Wallpaper;
            }

            if (component.HasFlag(ThemeComponentFlags.Icons))
            {
                composed.IconPack = source.Clone().IconPack;
            }

            if (component.HasFlag(ThemeComponentFlags.Cursors))
            {
                composed.CursorPack = source.Clone().CursorPack;
            }

            if (component.HasFlag(ThemeComponentFlags.Widgets))
            {
                composed.Widgets = source.Clone().Widgets;
            }

            if (component.HasFlag(ThemeComponentFlags.Animations))
            {
                composed.Animations = source.Clone().Animations;
            }
        }

        return composed;
    }

    public ComponentDependencyResult EvaluateDependencies(ThemeManifest candidate)
    {
        var notes = new List<string>();
        var isLightBg = IsLikelyLightHex(candidate.Colors.Surface);
        var isLightText = IsLikelyLightHex(candidate.Colors.Text);

        if (isLightBg == isLightText)
        {
            notes.Add("Contrast warning: Surface and Text colors have matching luminance; text may lose legibility.");
            return new ComponentDependencyResult(false, notes);
        }

        if (candidate.WindowAppearance.Transparency.WindowOpacity < 0.65 &&
            candidate.WindowAppearance.BackdropStyle == BackdropStyle.Solid)
        {
            notes.Add("Low window opacity paired with Solid backdrop yields minimal depth; Mica or Acrylic recommended.");
        }

        if (notes.Count == 0)
        {
            notes.Add("All composed theme components pass contrast and compatibility checks.");
        }

        return new ComponentDependencyResult(true, notes);
    }

    private static bool IsLikelyLightHex(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) return false;
        var span = hex.AsSpan().Trim();
        if (span.StartsWith("#")) span = span[1..];
        if (span.Length != 6 && span.Length != 8) return false;
        var offset = span.Length == 8 ? 2 : 0;

        try
        {
            var r = Convert.ToByte(span[offset..(offset + 2)].ToString(), 16);
            var g = Convert.ToByte(span[(offset + 2)..(offset + 4)].ToString(), 16);
            var b = Convert.ToByte(span[(offset + 4)..(offset + 6)].ToString(), 16);
            return (0.2126 * r + 0.7152 * g + 0.0722 * b) / 255.0 > 0.52;
        }
        catch
        {
            return false;
        }
    }
}
