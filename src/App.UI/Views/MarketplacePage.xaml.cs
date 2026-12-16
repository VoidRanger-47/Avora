using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.App.Views;

public sealed class MarketplaceListingRow
{
    public string PackageId { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string MetaLine { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public IntegrationTier BadgeTier { get; init; } = IntegrationTier.OfficialApi;
    public string BadgeLabel { get; init; } = "Verified Local";
}

public sealed partial class MarketplacePage : Page
{
    private static readonly string[] ForbiddenJsonMembers =
        ["$type", "assembly", "executable", "script", "command", "powershell", "eval"];

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private IThemeMarketplace? _marketplace;
    private IThemeArchiveService? _archiveService;

    public MarketplacePage()
    {
        InitializeComponent();
        Loaded += async (_, _) => await InitializeAndSearchAsync();
    }

    private async Task InitializeAndSearchAsync()
    {
        _marketplace = App.Services.ResolvePhaseService<IThemeMarketplace>();
        _archiveService = App.Services.ResolvePhaseService<IThemeArchiveService>();

        CatalogModeBadge.CustomText = _marketplace?.IsCloudSyncConfigured == true
            ? "Cloud Sync Enabled"
            : "Offline Local Catalog";

        if (string.IsNullOrWhiteSpace(ThemeJsonBox.Text))
        {
            ThemeJsonBox.Text = CreateSampleThemeJson();
        }

        await RefreshCatalogAsync();
    }

    private async Task RefreshCatalogAsync()
    {
        var query = SearchBox.Text?.Trim();
        var category = (CategoryCombo.SelectedItem as ComboBoxItem)?.Content?.ToString();

        IReadOnlyList<MarketplaceListingSummary> listings;
        if (_marketplace is not null)
        {
            listings = await _marketplace.SearchLocalCatalogAsync(query, category);
        }
        else
        {
            // Graceful fallback when IThemeMarketplace has not been wired into AppServices yet.
            var stored = await App.Services.ThemeStorage.GetThemesAsync();
            listings = stored
                .Where(t => string.IsNullOrWhiteSpace(category) || category == "All" ||
                            string.Equals(t.Category, category, StringComparison.OrdinalIgnoreCase))
                .Where(t => string.IsNullOrWhiteSpace(query) ||
                            t.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                            t.Author.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                            t.Description.Contains(query, StringComparison.OrdinalIgnoreCase))
                .Select(t => new MarketplaceListingSummary(
                    t.Id,
                    t.Name,
                    t.Author,
                    t.Version,
                    t.Category,
                    t.Description,
                    t.IsBuiltIn))
                .ToList();
        }

        var rows = listings.Select(item => new MarketplaceListingRow
        {
            PackageId = item.PackageId,
            Name = item.Name,
            MetaLine = $"{item.PackageId} • v{item.Version} • {item.Category} • by {item.Creator}",
            Description = string.IsNullOrWhiteSpace(item.Description) ? "Declarative theme package." : item.Description,
            BadgeTier = item.IsVerifiedSafePackage ? IntegrationTier.OfficialApi : IntegrationTier.SimulatedOnly,
            BadgeLabel = item.IsVerifiedSafePackage ? "Verified Safe Package" : "Local Custom"
        }).ToList();

        CatalogList.ItemsSource = rows;
        EmptyCatalogText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (IsLoaded) await RefreshCatalogAsync();
    }

    private async void CategoryCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded) await RefreshCatalogAsync();
    }

    private async void RefreshCatalog_Click(object sender, RoutedEventArgs e)
    {
        await RefreshCatalogAsync();
        StatusText.Text = "Refreshed local theme catalog.";
    }

    private async void PreviewListing_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string packageId }) return;

        var theme = await App.Services.ThemeStorage.GetThemeByIdAsync(packageId);
        if (theme is null)
        {
            StatusText.Text = $"Theme '{packageId}' is listed in the catalog but has not been imported into local storage yet.";
            return;
        }

        App.Services.ThemeEngine.LoadIntoPreview(theme);
        App.Services.NavigationService.NavigateTo("ThemeStudio");
    }

    private async void ApplyListing_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string packageId }) return;

        try
        {
            await App.Services.ThemeEngine.SetActiveThemeAsync(packageId);
            StatusText.Text = $"Activated local theme package '{packageId}'.";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Could not activate '{packageId}': {ex.Message}";
        }
    }

    private void LoadSampleTheme_Click(object sender, RoutedEventArgs e)
    {
        ThemeJsonBox.Text = CreateSampleThemeJson();
        ImportStatusText.Text = "Loaded sample declarative v1.0.0 theme JSON.";
    }

    private async void ImportTheme_Click(object sender, RoutedEventArgs e)
    {
        var rawJson = ThemeJsonBox.Text;
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            ImportStatusText.Text = "Paste a declarative ThemeManifest JSON document first.";
            return;
        }

        ThemeManifest? parsedTheme = null;

        if (_archiveService is not null)
        {
            var (ok, archivedTheme, msg) = _archiveService.ImportThemeJson(rawJson);
            if (!ok || archivedTheme is null)
            {
                ImportStatusText.Text = msg;
                return;
            }

            parsedTheme = archivedTheme;
        }
        else
        {
            try
            {
                using var doc = JsonDocument.Parse(rawJson);
                if (doc.RootElement.ValueKind != JsonValueKind.Object)
                {
                    ImportStatusText.Text = "Theme JSON root must be an object.";
                    return;
                }

                if (ContainsForbiddenMember(doc.RootElement, out var offending))
                {
                    ImportStatusText.Text = $"Rejected unsafe field '{offending}'. Theme packages must be declarative data only.";
                    return;
                }

                parsedTheme = JsonSerializer.Deserialize<ThemeManifest>(rawJson, JsonOptions);
            }
            catch (JsonException ex)
            {
                ImportStatusText.Text = $"Invalid JSON syntax: {ex.Message}";
                return;
            }
        }

        if (parsedTheme is null)
        {
            ImportStatusText.Text = "Failed to deserialize ThemeManifest.";
            return;
        }

        var validation = App.Services.ThemeEngine.ValidateManifest(parsedTheme);
        if (!validation.IsValid)
        {
            ImportStatusText.Text = $"Validation failed: {string.Join("; ", validation.Errors)}";
            return;
        }

        parsedTheme.IsBuiltIn = false;
        if (string.IsNullOrWhiteSpace(parsedTheme.Id))
        {
            parsedTheme.Id = $"imported-{Guid.NewGuid().ToString("N")[..8]}";
        }

        await App.Services.ThemeStorage.SaveThemeAsync(parsedTheme);
        ImportStatusText.Text = $"Imported '{parsedTheme.Name}' ({parsedTheme.Id}) into local SQLite catalog.";
        StatusText.Text = ImportStatusText.Text;
        await RefreshCatalogAsync();
    }

    private static bool ContainsForbiddenMember(JsonElement element, out string offendingKey)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var prop in element.EnumerateObject())
                {
                    if (ForbiddenJsonMembers.Any(f => string.Equals(prop.Name, f, StringComparison.OrdinalIgnoreCase)))
                    {
                        offendingKey = prop.Name;
                        return true;
                    }

                    if (ContainsForbiddenMember(prop.Value, out offendingKey))
                    {
                        return true;
                    }
                }
                break;

            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    if (ContainsForbiddenMember(item, out offendingKey))
                    {
                        return true;
                    }
                }
                break;
        }

        offendingKey = string.Empty;
        return false;
    }

    private static string CreateSampleThemeJson() => """
        {
          "schemaVersion": "1.0.0",
          "id": "emerald-console",
          "name": "Emerald Console",
          "description": "High-contrast slate surface with calm emerald accents for terminal-heavy workflows.",
          "author": "Local Creator",
          "version": "1.0.0",
          "category": "Productivity",
          "preferredMode": "Dark",
          "colors": {
            "primary": "#0E3126",
            "secondary": "#164435",
            "accent": "#A55704",
            "background": "#09251C",
            "surface": "#0D2D23",
            "text": "#F8EADC"
          },
          "windowAppearance": {
            "cornerRadius": 10,
            "borderThickness": 1,
            "borderColor": "#255846",
            "backdropStyle": "Mica",
            "transparency": {
              "windowOpacity": 0.92,
              "taskbarOpacity": 0.80,
              "blurIntensity": 0.65
            }
          },
          "typography": {
            "fontFamily": "Segoe UI Variable Text",
            "monoFontFamily": "Cascadia Mono",
            "baseFontSize": 14,
            "headingScale": 1.35
          },
          "wallpaper": {
            "kind": "Gradient",
            "primaryColor": "#09251C",
            "secondaryColor": "#144233",
            "accentGlowColor": "#A55704",
            "fitMode": "Fill"
          }
        }
        """;
}
