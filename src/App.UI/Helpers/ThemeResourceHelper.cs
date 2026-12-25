using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace WinPersonalization.App.Helpers;

/// <summary>
/// Resolves Light/Dark ThemeDictionary brushes from the active element's ActualTheme
/// instead of Application.Current.Resources (which returns the Dark dictionary in WinUI 3).
/// </summary>
public static class ThemeResourceHelper
{
    public static Brush ResolveBrush(FrameworkElement? context, string key, Brush? fallback = null)
    {
        var isLight = context is not null && context.ActualTheme != ElementTheme.Default
            ? context.ActualTheme == ElementTheme.Light
            : Application.Current.RequestedTheme == ApplicationTheme.Light;

        var themeKey = isLight ? "Light" : "Dark";

        foreach (var dict in Application.Current.Resources.MergedDictionaries)
        {
            if (dict.ThemeDictionaries.TryGetValue(themeKey, out var tdObj) &&
                tdObj is ResourceDictionary td &&
                td.TryGetValue(key, out var val) &&
                val is Brush brush)
            {
                return brush;
            }
        }

        if (Application.Current.Resources.TryGetValue(key, out var rootVal) && rootVal is Brush rootBrush)
        {
            return rootBrush;
        }

        return fallback ?? new SolidColorBrush(Microsoft.UI.Colors.Transparent);
    }

    public static bool TryResolveBrush(FrameworkElement? context, string key, out Brush? brush)
    {
        var isLight = context is not null && context.ActualTheme != ElementTheme.Default
            ? context.ActualTheme == ElementTheme.Light
            : Application.Current.RequestedTheme == ApplicationTheme.Light;

        var themeKey = isLight ? "Light" : "Dark";

        foreach (var dict in Application.Current.Resources.MergedDictionaries)
        {
            if (dict.ThemeDictionaries.TryGetValue(themeKey, out var tdObj) &&
                tdObj is ResourceDictionary td &&
                td.TryGetValue(key, out var val) &&
                val is Brush tdBrush)
            {
                brush = tdBrush;
                return true;
            }
        }

        if (Application.Current.Resources.TryGetValue(key, out var rootVal) && rootVal is Brush rootBrush)
        {
            brush = rootBrush;
            return true;
        }

        brush = null;
        return false;
    }

    public static Style? ResolveStyle(string key) =>
        Application.Current.Resources.TryGetValue(key, out var val) && val is Style style
            ? style
            : null;
}
