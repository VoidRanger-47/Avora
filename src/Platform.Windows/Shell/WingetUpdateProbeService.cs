using System.Diagnostics;
using System.Text.RegularExpressions;

namespace WinPersonalization.Platform.Shell;

public sealed record WingetUpgradeItem(
    string Name,
    string PackageId,
    string InstalledVersion,
    string AvailableVersion);

/// <summary>
/// Real, non-intrusive wrapper around Windows winget (`winget list --upgrade-available`).
/// Probes available local app upgrades on demand cleanly without silent background polling.
/// </summary>
public static partial class WingetUpdateProbeService
{
    public static async Task<(bool WingetAvailable, IReadOnlyList<WingetUpgradeItem> Updates, string StatusNote)> CheckAvailableUpgradesAsync(
        CancellationToken cancellationToken = default)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "winget.exe",
                Arguments = "list --upgrade-available --accept-source-agreements --disable-interactivity",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var proc = Process.Start(psi);
            if (proc is null)
            {
                return (false, [], "winget.exe could not be launched.");
            }

            var output = await proc.StandardOutput.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(15));
            await proc.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);

            var parsed = ParseWingetUpgradeOutput(output);
            var note = parsed.Count == 0
                ? "All winget packages appear up to date."
                : $"{parsed.Count} app update(s) found via winget.";
            return (true, parsed, note);
        }
        catch (OperationCanceledException)
        {
            return (true, [], "winget check timed out.");
        }
        catch (Exception ex)
        {
            return (false, [], $"winget unavailable ({ex.Message}).");
        }
    }

    public static async Task<(bool Succeeded, string OutputNote)> UpgradePackageAsync(string packageId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(packageId) || !SafePackageIdRegex().IsMatch(packageId))
        {
            return (false, "Invalid winget package identifier.");
        }

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "winget.exe",
                Arguments = $"upgrade --id \"{packageId}\" --exact --accept-package-agreements --accept-source-agreements --disable-interactivity",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var proc = Process.Start(psi);
            if (proc is null)
            {
                return (false, $"Failed to start upgrade for '{packageId}'.");
            }

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromMinutes(3));
            await proc.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);

            return proc.ExitCode == 0
                ? (true, $"Upgraded '{packageId}' successfully.")
                : (false, $"winget upgrade exited cleanly with code {proc.ExitCode}.");
        }
        catch (Exception ex)
        {
            return (false, $"Upgrade failed cleanly: {ex.Message}");
        }
    }

    public static IReadOnlyList<WingetUpgradeItem> ParseWingetUpgradeOutput(string stdout)
    {
        if (string.IsNullOrWhiteSpace(stdout))
        {
            return [];
        }

        var lines = stdout.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        var headerIdx = -1;
        for (var i = 0; i < lines.Length; i++)
        {
            if (lines[i].Contains("Name", StringComparison.OrdinalIgnoreCase) &&
                lines[i].Contains("Id", StringComparison.OrdinalIgnoreCase) &&
                lines[i].Contains("Version", StringComparison.OrdinalIgnoreCase))
            {
                headerIdx = i;
                break;
            }
        }

        if (headerIdx < 0 || headerIdx + 2 >= lines.Length)
        {
            return [];
        }

        var items = new List<WingetUpgradeItem>();
        for (var i = headerIdx + 2; i < lines.Length; i++)
        {
            var raw = lines[i].Trim();
            if (string.IsNullOrWhiteSpace(raw) || raw.StartsWith('-') || raw.EndsWith("upgrades available.", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            // winget columns are separated by >= 2 spaces
            var cols = MultiSpaceSplitRegex().Split(raw);
            if (cols.Length < 4)
            {
                continue;
            }

            var name = cols[0].Trim();
            var id = cols[1].Trim();
            var installed = cols[2].Trim();
            var available = cols[3].Trim();
            if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(id) &&
                SafePackageIdRegex().IsMatch(id))
            {
                items.Add(new WingetUpgradeItem(name, id, installed, available));
            }
        }

        return items;
    }

    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex MultiSpaceSplitRegex();

    [GeneratedRegex(@"^[a-zA-Z0-9._\-+]{2,120}$")]
    private static partial Regex SafePackageIdRegex();
}
