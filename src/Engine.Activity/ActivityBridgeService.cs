using System.Text.Json;
using System.Text.RegularExpressions;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Activity;

public static partial class ActivityPayloadValidator
{
    private static readonly string[] ForbiddenPrefixes =
        ["javascript:", "vbscript:", "powershell:", "cmd:", "mshta:"];

    public static (bool IsValid, string? Error) Validate(DeveloperActivityPayload payload)
    {
        if (string.IsNullOrWhiteSpace(payload.SchemaVersion) || !payload.SchemaVersion.StartsWith("1.", StringComparison.Ordinal))
        {
            return (false, "Unsupported Developer Activity schemaVersion. Expected 1.x.");
        }

        if (!SafeIdentifierRegex().IsMatch(payload.PublisherId))
        {
            return (false, "PublisherId must be 2–64 alphanumeric, dot, underscore, or hyphen characters.");
        }

        if (!SafeIdentifierRegex().IsMatch(payload.ActivityId))
        {
            return (false, "ActivityId must be 2–64 alphanumeric, dot, underscore, or hyphen characters.");
        }

        if (string.IsNullOrWhiteSpace(payload.Title) || payload.Title.Length > 80)
        {
            return (false, "Title is required and must not exceed 80 characters.");
        }

        if (payload.Subtitle.Length > 140)
        {
            return (false, "Subtitle must not exceed 140 characters.");
        }

        if (ContainsUnsafeText(payload.Title) || ContainsUnsafeText(payload.Subtitle))
        {
            return (false, "Activity payload rejected due to forbidden URI/script sequence.");
        }

        if (payload.Progress is < 0 or > 1)
        {
            return (false, "Progress must be between 0.0 and 1.0.");
        }

        if (!string.IsNullOrWhiteSpace(payload.AccentHex) && !HexColorRegex().IsMatch(payload.AccentHex))
        {
            return (false, "AccentHex must be a valid #RGB, #RRGGBB, or #AARRGGBB color.");
        }

        if (payload.Actions.Count > 3)
        {
            return (false, "A maximum of 3 activity actions is permitted.");
        }

        foreach (var action in payload.Actions)
        {
            if (string.IsNullOrWhiteSpace(action.Label) || action.Label.Length > 24 || ContainsUnsafeText(action.Label))
            {
                return (false, "Each action label must be 1–24 safe characters.");
            }
        }

        return (true, null);
    }

    private static bool ContainsUnsafeText(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return false;
        }

        return ForbiddenPrefixes.Any(p => value.Contains(p, StringComparison.OrdinalIgnoreCase));
    }

    [GeneratedRegex("^[a-zA-Z0-9._-]{2,64}$")]
    private static partial Regex SafeIdentifierRegex();

    [GeneratedRegex("^#([0-9A-Fa-f]{3}|[0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})$")]
    private static partial Regex HexColorRegex();
}

public sealed class ActivityBridgeService : IDeveloperActivityBridge
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly IUniversalActivityEngine _activityEngine;
    private readonly IDiagnosticLogger _logger;

    public ActivityBridgeService(IUniversalActivityEngine activityEngine, IDiagnosticLogger logger)
    {
        _activityEngine = activityEngine;
        _logger = logger;
    }

    public (bool Accepted, string Message) SubmitExternalActivity(DeveloperActivityPayload payload)
    {
        var (isValid, error) = ActivityPayloadValidator.Validate(payload);
        if (!isValid)
        {
            _logger.Warning(nameof(ActivityBridgeService), $"Rejected external payload: {error}");
            return (false, error ?? "Invalid activity payload.");
        }

        var (module, defaultGlyph) = payload.Kind switch
        {
            ActivityKind.Download => (IslandModuleId.DownloadProgress, "\uE896"),
            ActivityKind.FileTransfer => (IslandModuleId.FileTransferProgress, "\uE8DE"),
            ActivityKind.Installation => (IslandModuleId.AppInstallProgress, "\uE7B8"),
            ActivityKind.Notification => (IslandModuleId.WindowsNotifications, "\uEA8F"),
            ActivityKind.CodingAgent => (IslandModuleId.CustomShortcuts, "\uE943"),
            ActivityKind.Build => (IslandModuleId.CustomShortcuts, "\uE756"),
            ActivityKind.TestExecution => (IslandModuleId.CustomShortcuts, "\uE9D5"),
            ActivityKind.Deployment => (IslandModuleId.CustomShortcuts, "\uE753"),
            ActivityKind.Meeting => (IslandModuleId.WindowsNotifications, "\uE787"),
            ActivityKind.Bluetooth => (IslandModuleId.CustomShortcuts, "\uE702"),
            ActivityKind.Gaming => (IslandModuleId.CustomShortcuts, "\uE7FC"),
            _ => (IslandModuleId.CustomShortcuts, "\uE946")
        };

        var activity = new IslandActivity
        {
            Id = $"ext-{payload.PublisherId}-{payload.ActivityId}",
            GroupKey = payload.PublisherId,
            SourceApp = string.IsNullOrWhiteSpace(payload.PublisherName) ? payload.PublisherId : payload.PublisherName,
            SourceModule = module,
            Kind = payload.Kind,
            Priority = payload.Priority,
            Title = payload.Title.Trim(),
            Subtitle = payload.Subtitle.Trim(),
            IconGlyph = string.IsNullOrWhiteSpace(payload.IconGlyph) ? defaultGlyph : payload.IconGlyph,
            AccentHex = payload.AccentHex,
            Progress = payload.Progress,
            IsIndeterminate = payload.IsIndeterminate,
            AutoExpand = payload.AutoExpand,
            IsTransient = payload.DurationSeconds > 0,
            ExpiresUtc = payload.DurationSeconds > 0
                ? DateTimeOffset.UtcNow.AddSeconds(Math.Clamp(payload.DurationSeconds, 2, 180))
                : null,
            Actions = payload.Actions.Take(3).ToList()
        };

        _activityEngine.PublishOrUpdate(activity);
        _logger.Info(nameof(ActivityBridgeService), $"Published activity '{activity.Id}' ({activity.Kind}).");
        return (true, $"Accepted activity '{activity.Title}' into Universal Activity Engine.");
    }

    public (bool Accepted, string Message) SubmitExternalActivityJson(string rawJson)
    {
        if (string.IsNullOrWhiteSpace(rawJson) || rawJson.Length > 16384)
        {
            return (false, "JSON payload must be non-empty and under 16 KB.");
        }

        try
        {
            var payload = JsonSerializer.Deserialize<DeveloperActivityPayload>(rawJson, JsonOptions);
            if (payload is null)
            {
                return (false, "Could not deserialize DeveloperActivityPayload.");
            }

            return SubmitExternalActivity(payload);
        }
        catch (JsonException ex)
        {
            return (false, $"Invalid JSON syntax: {ex.Message}");
        }
    }
}
