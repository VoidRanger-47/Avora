namespace WinPersonalization.Core.Interfaces;

/// <summary>
/// Module 8: Theme Marketplace — local-first validated package catalog with future cloud feed abstraction (Phase 6).
/// </summary>
public interface IThemeMarketplace
{
    bool IsCloudSyncConfigured { get; }
    Task<IReadOnlyList<MarketplaceListingSummary>> SearchLocalCatalogAsync(string? query, string? category, CancellationToken cancellationToken = default);
}

public sealed record MarketplaceListingSummary(
    string PackageId,
    string Name,
    string Creator,
    string Version,
    string Category,
    string Description,
    bool IsVerifiedSafePackage);
