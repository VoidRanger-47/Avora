using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Productivity;

public sealed class AppDockService : IAppDockService
{
    private readonly ProductivityStorage _storage;
    private readonly IDiagnosticLogger? _logger;
    private readonly SemaphoreSlim _mutationGate = new(1, 1);
    private readonly object _sync = new();
    private DockConfiguration _config = new();

    public AppDockService(ProductivityStorage storage, IDiagnosticLogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(storage);
        _storage = storage;
        _logger = logger;
    }

    public DockConfiguration Config
    {
        get
        {
            lock (_sync)
            {
                return CloneConfig(_config);
            }
        }
    }

    public event EventHandler? ConfigChanged;

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        await _mutationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var loaded = await _storage.LoadDockConfigAsync(cancellationToken).ConfigureAwait(false);
            var normalized = NormalizeConfig(loaded);
            lock (_sync)
            {
                _config = normalized;
            }

            _logger?.Info(nameof(AppDockService), $"Loaded dock configuration ({normalized.PinnedApps.Count} pinned app(s), enabled={normalized.IsEnabled}).");
        }
        finally
        {
            _mutationGate.Release();
        }

        ConfigChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task UpdateConfigAsync(Action<DockConfiguration> mutator, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(mutator);

        await _mutationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            DockConfiguration updated;
            lock (_sync)
            {
                updated = CloneConfig(_config);
            }

            mutator(updated);
            updated = NormalizeConfig(updated);

            await _storage.SaveDockConfigAsync(updated, cancellationToken).ConfigureAwait(false);

            lock (_sync)
            {
                _config = updated;
            }
        }
        finally
        {
            _mutationGate.Release();
        }

        ConfigChanged?.Invoke(this, EventArgs.Empty);
    }

    public Task AddPinnedAppAsync(PinnedDockApp app, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(app);

        return UpdateConfigAsync(cfg =>
        {
            var nextOrder = cfg.PinnedApps.Count == 0 ? 0 : cfg.PinnedApps.Max(a => a.Order) + 1;
            var candidate = new PinnedDockApp
            {
                Id = string.IsNullOrWhiteSpace(app.Id) ? Guid.NewGuid().ToString("N")[..10] : app.Id.Trim(),
                Label = string.IsNullOrWhiteSpace(app.Label) ? Path.GetFileNameWithoutExtension(app.Target) : app.Label.Trim(),
                Target = app.Target.Trim(),
                IconGlyph = string.IsNullOrWhiteSpace(app.IconGlyph) ? "\uE737" : app.IconGlyph.Trim(),
                Order = app.Order > 0 ? app.Order : nextOrder
            };

            var existingIndex = cfg.PinnedApps.FindIndex(a => string.Equals(a.Id, candidate.Id, StringComparison.OrdinalIgnoreCase));
            if (existingIndex >= 0)
            {
                cfg.PinnedApps[existingIndex] = candidate;
            }
            else
            {
                cfg.PinnedApps.Add(candidate);
            }
        }, cancellationToken);
    }

    public async Task<bool> RemovePinnedAppAsync(string appId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(appId))
        {
            return false;
        }

        var removed = false;
        await UpdateConfigAsync(cfg =>
        {
            var before = cfg.PinnedApps.Count;
            cfg.PinnedApps.RemoveAll(a => string.Equals(a.Id, appId.Trim(), StringComparison.OrdinalIgnoreCase));
            removed = cfg.PinnedApps.Count < before;
        }, cancellationToken).ConfigureAwait(false);

        return removed;
    }

    private static DockConfiguration NormalizeConfig(DockConfiguration config)
    {
        config.IconSize = Math.Clamp(config.IconSize <= 0 ? 36 : config.IconSize, 24, 64);
        config.Opacity = Math.Clamp(config.Opacity <= 0 ? 0.90 : config.Opacity, 0.35, 1.0);
        config.MonitorIndex = Math.Max(0, config.MonitorIndex);
        config.PinnedApps = (config.PinnedApps ?? [])
            .Where(a => !string.IsNullOrWhiteSpace(a.Target) || !string.IsNullOrWhiteSpace(a.Label))
            .OrderBy(a => a.Order)
            .Select((a, idx) => new PinnedDockApp
            {
                Id = string.IsNullOrWhiteSpace(a.Id) ? Guid.NewGuid().ToString("N")[..10] : a.Id.Trim(),
                Label = string.IsNullOrWhiteSpace(a.Label) ? a.Target.Trim() : a.Label.Trim(),
                Target = a.Target?.Trim() ?? string.Empty,
                IconGlyph = string.IsNullOrWhiteSpace(a.IconGlyph) ? "\uE737" : a.IconGlyph.Trim(),
                Order = idx
            })
            .ToList();
        return config;
    }

    private static DockConfiguration CloneConfig(DockConfiguration source) => new()
    {
        IsEnabled = source.IsEnabled,
        Position = source.Position,
        MonitorIndex = source.MonitorIndex,
        IconSize = source.IconSize,
        Opacity = source.Opacity,
        ShowRunningIndicators = source.ShowRunningIndicators,
        PinnedApps = source.PinnedApps.Select(a => new PinnedDockApp
        {
            Id = a.Id,
            Label = a.Label,
            Target = a.Target,
            IconGlyph = a.IconGlyph,
            Order = a.Order
        }).ToList()
    };
}
