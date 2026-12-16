using System.Security.Cryptography;
using System.Text.Json;
using WinPersonalization.Core;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Extensions;

/// <summary>
/// Offline-first release manifest evaluator and SHA-256 package verifier.
/// Never initiates silent network polling; verifies downloaded or local ZIP/MSIX packages against signed/expected digests.
/// </summary>
public sealed class LocalUpdateVerifier : ILocalUpdateService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<string> ComputeFileSha256Async(string filePath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            throw new FileNotFoundException("Release package file was not found.", filePath);
        }

        await using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        var hash = await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public async Task<UpdateCheckResult> EvaluateLocalManifestAsync(
        string manifestJson,
        string? packageFilePath = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(manifestJson))
        {
            return new UpdateCheckResult(false, false, AppMetadata.AppVersion, AppMetadata.AppVersion, "Manifest JSON is empty.", null);
        }

        ReleaseManifestDto? manifest;
        try
        {
            manifest = JsonSerializer.Deserialize<ReleaseManifestDto>(manifestJson, JsonOptions);
        }
        catch (JsonException ex)
        {
            return new UpdateCheckResult(false, false, AppMetadata.AppVersion, AppMetadata.AppVersion, $"Invalid release manifest JSON: {ex.Message}", null);
        }

        if (manifest is null || string.IsNullOrWhiteSpace(manifest.Version))
        {
            return new UpdateCheckResult(false, false, AppMetadata.AppVersion, AppMetadata.AppVersion, "Release manifest requires a valid SemVer 'version'.", null);
        }

        if (!TryParseCoreVersion(manifest.Version, out var candidateVer))
        {
            return new UpdateCheckResult(false, false, AppMetadata.AppVersion, manifest.Version, $"Invalid release version '{manifest.Version}'.", manifest);
        }

        _ = TryParseCoreVersion(AppMetadata.AppVersion, out var currentVer);
        var isNewer = candidateVer > currentVer;

        var isVerified = false;
        string digestMessage;
        if (!string.IsNullOrWhiteSpace(packageFilePath))
        {
            if (!File.Exists(packageFilePath))
            {
                return new UpdateCheckResult(isNewer, false, AppMetadata.AppVersion, manifest.Version, $"Package file not found: {packageFilePath}", manifest);
            }

            if (string.IsNullOrWhiteSpace(manifest.Sha256))
            {
                return new UpdateCheckResult(isNewer, false, AppMetadata.AppVersion, manifest.Version, "Manifest is missing required SHA-256 digest.", manifest);
            }

            var actualHash = await ComputeFileSha256Async(packageFilePath, cancellationToken).ConfigureAwait(false);
            var expectedHash = manifest.Sha256.Trim().ToLowerInvariant();
            isVerified = string.Equals(actualHash, expectedHash, StringComparison.Ordinal);
            digestMessage = isVerified
                ? $"SHA-256 verified ({actualHash[..12]}...)"
                : $"SHA-256 mismatch: expected {expectedHash}, got {actualHash}";

            if (!isVerified)
            {
                return new UpdateCheckResult(isNewer, false, AppMetadata.AppVersion, manifest.Version, digestMessage, manifest);
            }
        }
        else
        {
            digestMessage = "Metadata evaluated offline (no installer file provided for SHA-256 check).";
        }

        var summary = isNewer
            ? $"Update v{manifest.Version} available (current v{AppMetadata.AppVersion}). {digestMessage}"
            : $"Up to date on v{AppMetadata.AppVersion} (manifest v{manifest.Version}). {digestMessage}";

        return new UpdateCheckResult(isNewer, isVerified, AppMetadata.AppVersion, manifest.Version, summary, manifest);
    }

    internal static bool TryParseCoreVersion(string raw, out Version version)
    {
        var core = raw.Split('-', '+')[0].Trim();
        return Version.TryParse(core, out version!);
    }
}
