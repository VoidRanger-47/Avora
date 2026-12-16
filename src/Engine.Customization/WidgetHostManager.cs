using System.Text.Json;
using WinPersonalization.Core;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Customization;

/// <summary>
/// Persists DesktopWidgetConfig instances under %LocalAppData%\WinPersonalizationPlaceholder\customization\
/// with seeded starter configurations for Clock, System Monitor, Media Player, Quick Notes, and Battery.
/// </summary>
public sealed class WidgetHostManager : IWidgetHostManager
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly object _sync = new();
    private readonly IDiagnosticLogger? _logger;
    private List<DesktopWidgetConfig> _widgets = [];

    public WidgetHostManager(string? customizationDirectoryPath = null, IDiagnosticLogger? logger = null)
    {
        var baseDir = string.IsNullOrWhiteSpace(customizationDirectoryPath)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                AppMetadata.LocalDataFolderName,
                "customization")
            : customizationDirectoryPath;

        CustomizationDirectoryPath = baseDir;
        WidgetsFilePath = Path.Combine(baseDir, "widgets.json");
        _logger = logger;
    }

    public string CustomizationDirectoryPath { get; }
    public string WidgetsFilePath { get; }

    public event EventHandler? WidgetsChanged;

    public IReadOnlyList<DesktopWidgetConfig> Widgets
    {
        get
        {
            lock (_sync)
            {
                return _widgets.Select(CloneConfig).ToList();
            }
        }
    }

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        bool seeded = false;

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            Directory.CreateDirectory(CustomizationDirectoryPath);

            if (!File.Exists(WidgetsFilePath))
            {
                var defaults = CreateSeededDefaults();
                await WriteAtomicallyAsync(defaults, cancellationToken).ConfigureAwait(false);
                lock (_sync)
                {
                    _widgets = defaults;
                }
                seeded = true;
            }
            else
            {
                var loaded = await TryReadWidgetsAsync(WidgetsFilePath, cancellationToken).ConfigureAwait(false);
                if (loaded is null && File.Exists(WidgetsFilePath + ".bak"))
                {
                    _logger?.Warning(nameof(WidgetHostManager), "Primary widgets config unreadable; recovering from backup.");
                    loaded = await TryReadWidgetsAsync(WidgetsFilePath + ".bak", cancellationToken).ConfigureAwait(false);
                }

                if (loaded is null)
                {
                    var defaults = CreateSeededDefaults();
                    await WriteAtomicallyAsync(defaults, cancellationToken).ConfigureAwait(false);
                    lock (_sync)
                    {
                        _widgets = defaults;
                    }
                    seeded = true;
                }
                else
                {
                    var normalized = loaded.Select(NormalizeConfig).ToList();
                    lock (_sync)
                    {
                        _widgets = normalized;
                    }
                }
            }
        }
        finally
        {
            _gate.Release();
        }

        if (seeded)
        {
            WidgetsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public async Task SaveWidgetAsync(DesktopWidgetConfig widget, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(widget);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var normalized = NormalizeConfig(widget);
            List<DesktopWidgetConfig> snapshot;
            lock (_sync)
            {
                var idx = _widgets.FindIndex(w => string.Equals(w.Id, normalized.Id, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0)
                {
                    _widgets[idx] = normalized;
                }
                else
                {
                    _widgets.Add(normalized);
                }

                snapshot = _widgets.Select(CloneConfig).ToList();
            }

            await WriteAtomicallyAsync(snapshot, cancellationToken).ConfigureAwait(false);
            _logger?.Info(nameof(WidgetHostManager), $"Saved widget '{normalized.Title}' ({normalized.WidgetType}, {normalized.Id}).");
        }
        finally
        {
            _gate.Release();
        }

        WidgetsChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task<bool> DeleteWidgetAsync(string widgetId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(widgetId))
        {
            return false;
        }

        bool removed;
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            List<DesktopWidgetConfig> snapshot;
            lock (_sync)
            {
                var count = _widgets.RemoveAll(w => string.Equals(w.Id, widgetId, StringComparison.OrdinalIgnoreCase));
                removed = count > 0;
                snapshot = _widgets.Select(CloneConfig).ToList();
            }

            if (removed)
            {
                await WriteAtomicallyAsync(snapshot, cancellationToken).ConfigureAwait(false);
                _logger?.Info(nameof(WidgetHostManager), $"Deleted widget '{widgetId}'.");
            }
        }
        finally
        {
            _gate.Release();
        }

        if (removed)
        {
            WidgetsChanged?.Invoke(this, EventArgs.Empty);
        }

        return removed;
    }

    public static List<DesktopWidgetConfig> CreateSeededDefaults() =>
    [
        new DesktopWidgetConfig
        {
            Id = "widget-clock",
            WidgetType = BuiltInWidgetType.Clock,
            Title = "Desktop Clock",
            IsEnabled = true,
            X = 36,
            Y = 36,
            Width = 250,
            Height = 126,
            Opacity = 0.90,
            CornerRadius = 14,
            AlwaysOnTop = false,
            FollowActiveTheme = true
        },
        new DesktopWidgetConfig
        {
            Id = "widget-sysmon",
            WidgetType = BuiltInWidgetType.SystemMonitor,
            Title = "System Monitor",
            IsEnabled = true,
            X = 36,
            Y = 178,
            Width = 276,
            Height = 156,
            Opacity = 0.90,
            CornerRadius = 14,
            AlwaysOnTop = false,
            FollowActiveTheme = true
        },
        new DesktopWidgetConfig
        {
            Id = "widget-media",
            WidgetType = BuiltInWidgetType.MediaPlayer,
            Title = "Now Playing",
            IsEnabled = false,
            X = 36,
            Y = 350,
            Width = 284,
            Height = 126,
            Opacity = 0.90,
            CornerRadius = 14,
            AlwaysOnTop = false,
            FollowActiveTheme = true
        },
        new DesktopWidgetConfig
        {
            Id = "widget-notes",
            WidgetType = BuiltInWidgetType.QuickNotes,
            Title = "Quick Notes",
            IsEnabled = false,
            X = 336,
            Y = 36,
            Width = 270,
            Height = 166,
            Opacity = 0.92,
            CornerRadius = 14,
            AlwaysOnTop = false,
            FollowActiveTheme = true
        },
        new DesktopWidgetConfig
        {
            Id = "widget-battery",
            WidgetType = BuiltInWidgetType.Battery,
            Title = "Battery & Power",
            IsEnabled = false,
            X = 336,
            Y = 218,
            Width = 248,
            Height = 124,
            Opacity = 0.90,
            CornerRadius = 14,
            AlwaysOnTop = false,
            FollowActiveTheme = true
        }
    ];

    private async Task<List<DesktopWidgetConfig>?> TryReadWidgetsAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            var json = await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
            return JsonSerializer.Deserialize<List<DesktopWidgetConfig>>(json, SerializerOptions);
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            _logger?.Warning(nameof(WidgetHostManager), $"Failed reading widgets from '{path}': {ex.Message}");
            return null;
        }
    }

    private async Task WriteAtomicallyAsync(List<DesktopWidgetConfig> widgets, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(CustomizationDirectoryPath);
        var tempPath = WidgetsFilePath + ".tmp";
        var backupPath = WidgetsFilePath + ".bak";
        var json = JsonSerializer.Serialize(widgets, SerializerOptions);

        await File.WriteAllTextAsync(tempPath, json, cancellationToken).ConfigureAwait(false);
        if (File.Exists(WidgetsFilePath))
        {
            File.Copy(WidgetsFilePath, backupPath, overwrite: true);
        }

        File.Move(tempPath, WidgetsFilePath, overwrite: true);
    }

    private static DesktopWidgetConfig NormalizeConfig(DesktopWidgetConfig w) => new()
    {
        Id = string.IsNullOrWhiteSpace(w.Id) ? Guid.NewGuid().ToString("N")[..10] : w.Id.Trim(),
        WidgetType = w.WidgetType,
        Title = string.IsNullOrWhiteSpace(w.Title) ? w.WidgetType.ToString() : w.Title.Trim(),
        IsEnabled = w.IsEnabled,
        X = Math.Clamp(w.X, 0, 10000),
        Y = Math.Clamp(w.Y, 0, 10000),
        Width = Math.Clamp(w.Width, 160, 800),
        Height = Math.Clamp(w.Height, 90, 600),
        Opacity = Math.Clamp(w.Opacity, 0.25, 1.0),
        CornerRadius = Math.Clamp(w.CornerRadius, 0, 28),
        AlwaysOnTop = w.AlwaysOnTop,
        FollowActiveTheme = w.FollowActiveTheme,
        CustomBackgroundHex = string.IsNullOrWhiteSpace(w.CustomBackgroundHex) ? "#0D2D23" : w.CustomBackgroundHex.Trim(),
        CustomAccentHex = string.IsNullOrWhiteSpace(w.CustomAccentHex) ? "#A55704" : w.CustomAccentHex.Trim()
    };

    private static DesktopWidgetConfig CloneConfig(DesktopWidgetConfig w) => new()
    {
        Id = w.Id,
        WidgetType = w.WidgetType,
        Title = w.Title,
        IsEnabled = w.IsEnabled,
        X = w.X,
        Y = w.Y,
        Width = w.Width,
        Height = w.Height,
        Opacity = w.Opacity,
        CornerRadius = w.CornerRadius,
        AlwaysOnTop = w.AlwaysOnTop,
        FollowActiveTheme = w.FollowActiveTheme,
        CustomBackgroundHex = w.CustomBackgroundHex,
        CustomAccentHex = w.CustomAccentHex
    };
}
