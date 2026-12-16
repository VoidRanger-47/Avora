namespace WinPersonalization.Core.Interfaces;

[Flags]
public enum PluginPermissions
{
    None = 0,
    ReadSystemState = 1 << 0,
    ProvideThemeComponents = 1 << 1,
    ProvideDesktopWidget = 1 << 2,
    ProvideWallpaperRenderer = 1 << 3,
    OptionalWindowsIntegration = 1 << 4
}

/// <summary>
/// Module 9: Permission-based Plugin Host (Phase 7).
/// </summary>
public interface IPluginHost
{
    IReadOnlyList<PluginDescriptor> GetDiscoveredPlugins();
    bool HasPermission(string pluginId, PluginPermissions permission);
}

public sealed record PluginDescriptor(
    string PluginId,
    string Name,
    string Version,
    string Author,
    PluginPermissions RequestedPermissions,
    bool IsEnabled);
