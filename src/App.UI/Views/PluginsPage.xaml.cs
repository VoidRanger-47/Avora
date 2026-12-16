using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.App.Views;

public sealed class PermissionBadgeRow
{
    public string Label { get; init; } = string.Empty;
    public IntegrationTier Tier { get; init; } = IntegrationTier.OfficialApi;
}

public sealed class PluginRow
{
    public string PluginId { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string MetaLine { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public bool IsEnabled { get; init; }
    public IReadOnlyList<PermissionBadgeRow> PermissionBadges { get; init; } = [];
}

public sealed partial class PluginsPage : Page
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private ILocalPluginManager? _pluginManager;
    private bool _isBinding;

    public PluginsPage()
    {
        InitializeComponent();
        Loaded += async (_, _) => await InitializeAndRefreshAsync();
    }

    private async Task InitializeAndRefreshAsync()
    {
        _pluginManager = App.Services.ResolvePhaseService<ILocalPluginManager>();
        var available = _pluginManager is not null;

        ValidateOnlyButton.IsEnabled = available;
        InstallManifestButton.IsEnabled = available;

        if (_pluginManager is null)
        {
            BindPlugins([]);
            StatusText.Text = "ILocalPluginManager is not registered in AppServices yet.";
            return;
        }

        await _pluginManager.LoadAsync();
        BindPlugins(_pluginManager.InstalledPlugins);

        if (string.IsNullOrWhiteSpace(ManifestJsonBox.Text))
        {
            ManifestJsonBox.Text = CreateSampleWidgetJson();
        }
    }

    private void BindPlugins(IReadOnlyList<PluginPackageManifest> plugins)
    {
        _isBinding = true;
        try
        {
            var rows = plugins.Select(p => new PluginRow
            {
                PluginId = p.PluginId,
                Name = p.Name,
                MetaLine = $"{p.PluginId} • v{p.Version} • by {p.Author} • Schema {p.SchemaVersion}",
                Description = string.IsNullOrWhiteSpace(p.Description) ? "No description provided." : p.Description,
                IsEnabled = p.IsEnabled,
                PermissionBadges = BuildPermissionBadges(p.RequestedPermissions)
            }).ToList();

            PluginsList.ItemsSource = rows;
            NoPluginsText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        finally
        {
            _isBinding = false;
        }
    }

    private static IReadOnlyList<PermissionBadgeRow> BuildPermissionBadges(PluginPermissions permissions)
    {
        if (permissions == PluginPermissions.None)
        {
            return [new PermissionBadgeRow { Label = "None (Metadata Only)", Tier = IntegrationTier.SimulatedOnly }];
        }

        var badges = new List<PermissionBadgeRow>();
        if (permissions.HasFlag(PluginPermissions.ReadSystemState))
        {
            badges.Add(new PermissionBadgeRow { Label = "ReadSystemState", Tier = IntegrationTier.OfficialApi });
        }

        if (permissions.HasFlag(PluginPermissions.ProvideThemeComponents))
        {
            badges.Add(new PermissionBadgeRow { Label = "ProvideThemeComponents", Tier = IntegrationTier.OfficialApi });
        }

        if (permissions.HasFlag(PluginPermissions.ProvideDesktopWidget))
        {
            badges.Add(new PermissionBadgeRow { Label = "ProvideDesktopWidget", Tier = IntegrationTier.OfficialApi });
        }

        if (permissions.HasFlag(PluginPermissions.ProvideWallpaperRenderer))
        {
            badges.Add(new PermissionBadgeRow { Label = "ProvideWallpaperRenderer", Tier = IntegrationTier.OfficialApi });
        }

        if (permissions.HasFlag(PluginPermissions.OptionalWindowsIntegration))
        {
            badges.Add(new PermissionBadgeRow { Label = "OptionalWindowsIntegration", Tier = IntegrationTier.RegistryShell });
        }

        return badges;
    }

    private void LoadWidgetSample_Click(object sender, RoutedEventArgs e)
    {
        ManifestJsonBox.Text = CreateSampleWidgetJson();
        ValidationResultText.Text = "Loaded declarative widget sample JSON.";
    }

    private void LoadThemeSample_Click(object sender, RoutedEventArgs e)
    {
        ManifestJsonBox.Text = CreateSampleThemeJson();
        ValidationResultText.Text = "Loaded declarative theme component sample JSON.";
    }

    private void ValidateOnly_Click(object sender, RoutedEventArgs e)
    {
        if (_pluginManager is null) return;

        try
        {
            var manifest = JsonSerializer.Deserialize<PluginPackageManifest>(ManifestJsonBox.Text, JsonOptions);
            if (manifest is null)
            {
                ValidationResultText.Text = "Could not parse PluginPackageManifest.";
                return;
            }

            var (isValid, message) = _pluginManager.ValidateManifest(manifest);
            ValidationResultText.Text = isValid ? $"Valid: {message}" : $"Invalid: {message}";
        }
        catch (Exception ex)
        {
            ValidationResultText.Text = $"JSON parse error: {ex.Message}";
        }
    }

    private async void InstallManifest_Click(object sender, RoutedEventArgs e)
    {
        if (_pluginManager is null) return;

        var (success, message) = await _pluginManager.InstallLocalManifestAsync(ManifestJsonBox.Text);
        ValidationResultText.Text = message;
        StatusText.Text = message;

        if (success)
        {
            BindPlugins(_pluginManager.InstalledPlugins);
        }
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e)
    {
        await InitializeAndRefreshAsync();
        StatusText.Text = "Refreshed local plugin registry.";
    }

    private async void PluginEnable_Toggled(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isBinding || _pluginManager is null ||
            sender is not ToggleSwitch { IsLoaded: true, Tag: string pluginId } toggle)
        {
            return;
        }

        var existing = _pluginManager.InstalledPlugins.FirstOrDefault(p => p.PluginId == pluginId);
        if (existing is null || existing.IsEnabled == toggle.IsOn)
        {
            return;
        }

        try
        {
            await _pluginManager.SetPluginEnabledAsync(pluginId, toggle.IsOn);
            BindPlugins(_pluginManager.InstalledPlugins);
            StatusText.Text = $"Plugin '{existing.Name}' {(toggle.IsOn ? "enabled" : "disabled")}.";
        }
        catch (Exception ex)
        {
            BindPlugins(_pluginManager.InstalledPlugins);
            StatusText.Text = ex.Message;
        }
    }

    private async void UninstallPlugin_Click(object sender, RoutedEventArgs e)
    {
        if (_pluginManager is null || sender is not Button { Tag: string pluginId }) return;

        if (await _pluginManager.UninstallPluginAsync(pluginId))
        {
            BindPlugins(_pluginManager.InstalledPlugins);
            StatusText.Text = $"Uninstalled plugin '{pluginId}'.";
        }
    }

    private static string CreateSampleWidgetJson() => """
        {
          "schemaVersion": "1.0.0",
          "pluginId": "com.example.focus-pomodoro-card",
          "name": "Focus Pomodoro Widget",
          "version": "1.0.0",
          "author": "Local Extension Author",
          "description": "Declarative widget descriptor requesting system state read and desktop widget placement.",
          "minAppVersion": "0.1.0",
          "requestedPermissions": "ReadSystemState, ProvideDesktopWidget"
        }
        """;

    private static string CreateSampleThemeJson() => """
        {
          "schemaVersion": "1.0.0",
          "pluginId": "com.example.carbon-palette-pack",
          "name": "Carbon Palette Pack",
          "version": "1.1.0",
          "author": "Theme Craft",
          "description": "Provides declarative theme color and typography component presets.",
          "minAppVersion": "0.1.0",
          "requestedPermissions": "ProvideThemeComponents"
        }
        """;
}
