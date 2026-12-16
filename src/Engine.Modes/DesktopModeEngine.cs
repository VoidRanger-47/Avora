using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Modes;

/// <summary>
/// Phase 4 Desktop Mode Engine — manages the 7 built-in and custom desktop modes,
/// atomic JSON persistence, theme/Island/focus coordination, and process/time trigger evaluation.
/// </summary>
public sealed class DesktopModeEngine : IDesktopModeEngine
{
    public const string FocusActivityId = "builtin-focus-mode";
    private const string StorageFileName = "desktop-modes.json";
    private static readonly TimeSpan ScheduleActiveWindow = TimeSpan.FromHours(8);

    private static readonly HashSet<string> BuiltInModeIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "mode-productivity",
        "mode-gaming",
        "mode-developer",
        "mode-minimal",
        "mode-creative",
        "mode-entertainment",
        "mode-night"
    };

    private readonly string _storageFilePath;
    private readonly IThemeEngine? _themeEngine;
    private readonly IActivityManager? _activityManager;
    private readonly IDynamicIslandService? _dynamicIslandService;
    private readonly ISettingsStore? _settingsStore;
    private readonly IDiagnosticLogger? _logger;
    private readonly Func<string, CancellationToken, Task>? _applyIslandPresetCallback;
    private readonly Action<bool>? _setFocusModeCallback;
    private readonly Action<DesktopModeProfile>? _modePostApplyCallback;

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly object _sync = new();
    private readonly List<DesktopModeProfile> _modes = [];
    private DesktopModeProfile? _activeMode;
    private bool _isLoaded;

    public DesktopModeEngine(
        string storageDirectoryPath,
        IThemeEngine? themeEngine = null,
        IActivityManager? activityManager = null,
        IDynamicIslandService? dynamicIslandService = null,
        ISettingsStore? settingsStore = null,
        IDiagnosticLogger? logger = null,
        Func<string, CancellationToken, Task>? applyIslandPresetCallback = null,
        Action<bool>? setFocusModeCallback = null,
        Action<DesktopModeProfile>? modePostApplyCallback = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storageDirectoryPath);
        Directory.CreateDirectory(storageDirectoryPath);
        _storageFilePath = Path.Combine(storageDirectoryPath, StorageFileName);

        _themeEngine = themeEngine;
        _activityManager = activityManager;
        _dynamicIslandService = dynamicIslandService;
        _settingsStore = settingsStore;
        _logger = logger;
        _applyIslandPresetCallback = applyIslandPresetCallback;
        _setFocusModeCallback = setFocusModeCallback;
        _modePostApplyCallback = modePostApplyCallback;

        _modes.AddRange(CreateBuiltInModes());
    }

    public IReadOnlyList<DesktopModeProfile> Modes
    {
        get
        {
            lock (_sync)
            {
                return _modes.Select(ModesPersistenceHelper.CloneMode).ToList();
            }
        }
    }

    public DesktopModeProfile? ActiveMode
    {
        get
        {
            lock (_sync)
            {
                return _activeMode is null ? null : ModesPersistenceHelper.CloneMode(_activeMode);
            }
        }
    }

    public event EventHandler<DesktopModeProfile?>? ActiveModeChanged;

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var persisted = await ModesPersistenceHelper
                .ReadJsonOrDefaultAsync<PersistedModesState>(_storageFilePath, _logger, nameof(DesktopModeEngine), cancellationToken)
                .ConfigureAwait(false);

            var builtIns = CreateBuiltInModes();
            var merged = new List<DesktopModeProfile>();

            if (persisted is not null && persisted.Modes.Count > 0)
            {
                foreach (var item in persisted.Modes)
                {
                    if (string.IsNullOrWhiteSpace(item.Id))
                    {
                        item.Id = $"mode-{Guid.NewGuid().ToString("N")[..8]}";
                    }

                    item.IsBuiltIn = BuiltInModeIds.Contains(item.Id);
                    item.ActiveWidgetIds ??= [];
                    item.AutoSwitchProcessTriggers ??= [];
                    merged.Add(ModesPersistenceHelper.CloneMode(item));
                }

                foreach (var seed in builtIns)
                {
                    if (!merged.Any(m => string.Equals(m.Id, seed.Id, StringComparison.OrdinalIgnoreCase)))
                    {
                        merged.Add(seed);
                    }
                }
            }
            else
            {
                merged.AddRange(builtIns);
            }

            DesktopModeProfile? restoredActive = null;
            if (!string.IsNullOrWhiteSpace(persisted?.ActiveModeId))
            {
                var found = merged.FirstOrDefault(m => string.Equals(m.Id, persisted.ActiveModeId, StringComparison.OrdinalIgnoreCase));
                if (found is not null)
                {
                    restoredActive = ModesPersistenceHelper.CloneMode(found);
                }
            }

            lock (_sync)
            {
                _modes.Clear();
                _modes.AddRange(merged);
                _activeMode = restoredActive;
                _isLoaded = true;
            }

            if (persisted is null)
            {
                await SaveStateUnsafeAsync(cancellationToken).ConfigureAwait(false);
            }

            _logger?.Info(nameof(DesktopModeEngine), $"Loaded {merged.Count} desktop mode(s). Active='{restoredActive?.Name ?? "None"}'.");
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveModeAsync(DesktopModeProfile mode, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(mode);

        await EnsureLoadedAsync(cancellationToken).ConfigureAwait(false);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var copy = ModesPersistenceHelper.CloneMode(mode);
            if (string.IsNullOrWhiteSpace(copy.Id))
            {
                copy.Id = $"mode-{Guid.NewGuid().ToString("N")[..8]}";
            }

            if (string.IsNullOrWhiteSpace(copy.Name))
            {
                copy.Name = "Custom Mode";
            }
            else
            {
                copy.Name = copy.Name.Trim();
            }

            copy.IsBuiltIn = BuiltInModeIds.Contains(copy.Id);

            copy.AutoSwitchProcessTriggers = copy.AutoSwitchProcessTriggers
                .Select(t => t.Trim())
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            copy.ActiveWidgetIds = copy.ActiveWidgetIds
                .Select(w => w.Trim())
                .Where(w => !string.IsNullOrWhiteSpace(w))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            DesktopModeProfile? updatedActive = null;
            lock (_sync)
            {
                var idx = _modes.FindIndex(m => string.Equals(m.Id, copy.Id, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0)
                {
                    _modes[idx] = copy;
                }
                else
                {
                    _modes.Add(copy);
                }

                if (_activeMode is not null && string.Equals(_activeMode.Id, copy.Id, StringComparison.OrdinalIgnoreCase))
                {
                    _activeMode = ModesPersistenceHelper.CloneMode(copy);
                    updatedActive = ModesPersistenceHelper.CloneMode(copy);
                }
            }

            await SaveStateUnsafeAsync(cancellationToken).ConfigureAwait(false);

            if (updatedActive is not null)
            {
                ActiveModeChanged?.Invoke(this, updatedActive);
            }

            _logger?.Info(nameof(DesktopModeEngine), $"Saved desktop mode '{copy.Name}' ({copy.Id}).");
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<DesktopModeProfile?> DuplicateModeAsync(
        string modeId,
        string? newName = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(modeId))
        {
            return null;
        }

        await EnsureLoadedAsync(cancellationToken).ConfigureAwait(false);

        DesktopModeProfile? source;
        lock (_sync)
        {
            source = _modes.FirstOrDefault(m => string.Equals(m.Id, modeId, StringComparison.OrdinalIgnoreCase));
            source = source is null ? null : ModesPersistenceHelper.CloneMode(source);
        }

        if (source is null)
        {
            return null;
        }

        source.Id = $"mode-{Guid.NewGuid().ToString("N")[..8]}";
        source.Name = string.IsNullOrWhiteSpace(newName) ? $"{source.Name} (Copy)" : newName.Trim();
        source.Kind = BuiltInDesktopModeKind.Custom;
        source.IsBuiltIn = false;

        await SaveModeAsync(source, cancellationToken).ConfigureAwait(false);
        return source;
    }

    public async Task<bool> DeleteModeAsync(string modeId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(modeId))
        {
            return false;
        }

        await EnsureLoadedAsync(cancellationToken).ConfigureAwait(false);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var clearedActive = false;
            lock (_sync)
            {
                var idx = _modes.FindIndex(m => string.Equals(m.Id, modeId, StringComparison.OrdinalIgnoreCase));
                if (idx < 0)
                {
                    return false;
                }

                if (_modes[idx].IsBuiltIn || BuiltInModeIds.Contains(_modes[idx].Id))
                {
                    return false;
                }

                _modes.RemoveAt(idx);
                if (_activeMode is not null && string.Equals(_activeMode.Id, modeId, StringComparison.OrdinalIgnoreCase))
                {
                    _activeMode = null;
                    clearedActive = true;
                }
            }

            await SaveStateUnsafeAsync(cancellationToken).ConfigureAwait(false);

            if (clearedActive)
            {
                ActiveModeChanged?.Invoke(this, null);
            }

            _logger?.Info(nameof(DesktopModeEngine), $"Deleted custom desktop mode '{modeId}'.");
            return true;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<(bool Success, string Message)> ActivateModeAsync(string modeId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(modeId))
        {
            return (false, "Desktop mode ID is required.");
        }

        await EnsureLoadedAsync(cancellationToken).ConfigureAwait(false);

        DesktopModeProfile? target;
        lock (_sync)
        {
            var match = _modes.FirstOrDefault(m => string.Equals(m.Id, modeId, StringComparison.OrdinalIgnoreCase));
            target = match is null ? null : ModesPersistenceHelper.CloneMode(match);
        }

        if (target is null)
        {
            return (false, $"Desktop mode '{modeId}' was not found.");
        }

        var notes = new List<string>();

        // 1. Activate Theme
        if (_themeEngine is not null && !string.IsNullOrWhiteSpace(target.ThemeId))
        {
            try
            {
                await _themeEngine.SetActiveThemeAsync(target.ThemeId, cancellationToken).ConfigureAwait(false);
                notes.Add($"theme '{target.ThemeId}'");
            }
            catch (Exception ex) when (ex is KeyNotFoundException or InvalidOperationException)
            {
                _logger?.Warning(nameof(DesktopModeEngine), $"Theme '{target.ThemeId}' could not be applied for mode '{target.Name}': {ex.Message}");
                notes.Add($"theme '{target.ThemeId}' unavailable");
            }
        }

        // 2. Activate Dynamic Island Preset
        if (!string.IsNullOrWhiteSpace(target.IslandPresetId))
        {
            if (_applyIslandPresetCallback is not null)
            {
                await _applyIslandPresetCallback(target.IslandPresetId, cancellationToken).ConfigureAwait(false);
                notes.Add($"island '{target.IslandPresetId}'");
            }
            else if (_dynamicIslandService is not null)
            {
                var presets = await _dynamicIslandService.GetPresetsAsync(cancellationToken).ConfigureAwait(false);
                var preset = presets.FirstOrDefault(p => string.Equals(p.Id, target.IslandPresetId, StringComparison.OrdinalIgnoreCase));
                if (preset is not null)
                {
                    await _dynamicIslandService.ApplyAndSavePresetAsync(preset.Clone(), cancellationToken).ConfigureAwait(false);
                    notes.Add($"island '{preset.Name}'");
                }
                else
                {
                    notes.Add($"island '{target.IslandPresetId}' not found");
                }
            }
        }

        // 3. Apply Focus Suppression
        if (_setFocusModeCallback is not null)
        {
            _setFocusModeCallback(target.EnableFocusSuppression);
            notes.Add($"focus {(target.EnableFocusSuppression ? "ON" : "OFF")}");
        }
        else if (_activityManager is not null)
        {
            _activityManager.SetFocusMode(target.EnableFocusSuppression);
            if (target.EnableFocusSuppression)
            {
                _activityManager.PublishOrUpdate(new IslandActivity
                {
                    Id = FocusActivityId,
                    SourceApp = "Focus Mode",
                    SourceModule = IslandModuleId.FocusMode,
                    Kind = ActivityKind.Focus,
                    Priority = ActivityPriority.High,
                    Title = $"{target.Name} Focus",
                    Subtitle = "Non-critical notifications muted",
                    IconGlyph = "\uE708",
                    IsTransient = false
                });
            }
            else
            {
                _activityManager.Dismiss(FocusActivityId);
            }

            notes.Add($"focus {(target.EnableFocusSuppression ? "ON" : "OFF")}");
        }

        // 4. Sync motion / animation preferences in settings
        if (_settingsStore is not null)
        {
            var settings = await _settingsStore.LoadAsync(cancellationToken).ConfigureAwait(false);
            settings.Accessibility.ReduceMotion = target.ReduceAnimations;
            settings.Performance.AnimationQuality = target.ReduceAnimations
                ? AnimationQualityLevel.Reduced
                : AnimationQualityLevel.Standard;
            if (_themeEngine is null && !string.IsNullOrWhiteSpace(target.ThemeId))
            {
                settings.Personalization.ActiveThemeId = target.ThemeId;
            }
            if (_dynamicIslandService is null && _applyIslandPresetCallback is null && !string.IsNullOrWhiteSpace(target.IslandPresetId))
            {
                settings.DynamicIsland.ActivePresetId = target.IslandPresetId;
            }

            await _settingsStore.SaveAsync(settings, cancellationToken).ConfigureAwait(false);
        }

        _modePostApplyCallback?.Invoke(ModesPersistenceHelper.CloneMode(target));

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            lock (_sync)
            {
                _activeMode = ModesPersistenceHelper.CloneMode(target);
            }

            await SaveStateUnsafeAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }

        ActiveModeChanged?.Invoke(this, ModesPersistenceHelper.CloneMode(target));
        var summary = notes.Count > 0
            ? $"Activated '{target.Name}' mode ({string.Join(", ", notes)})."
            : $"Activated '{target.Name}' mode.";

        _logger?.Info(nameof(DesktopModeEngine), summary);
        return (true, summary);
    }

    public async Task ClearActiveModeAsync(CancellationToken cancellationToken = default)
    {
        await EnsureLoadedAsync(cancellationToken).ConfigureAwait(false);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            lock (_sync)
            {
                _activeMode = null;
            }

            await SaveStateUnsafeAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }

        ActiveModeChanged?.Invoke(this, null);
    }

    public DesktopModeProfile? EvaluateAutomaticMode(string? foregroundProcessName, DateTimeOffset nowLocal)
    {
        List<DesktopModeProfile> snapshot;
        lock (_sync)
        {
            snapshot = _modes.Select(ModesPersistenceHelper.CloneMode).ToList();
        }

        // 1. Process triggers take highest priority (custom overrides first)
        var normalizedFg = ModesPersistenceHelper.NormalizeProcessName(foregroundProcessName);
        if (!string.IsNullOrEmpty(normalizedFg))
        {
            var processMatch = snapshot
                .OrderBy(m => m.IsBuiltIn)
                .FirstOrDefault(m => m.AutoSwitchProcessTriggers.Any(
                    t => string.Equals(ModesPersistenceHelper.NormalizeProcessName(t), normalizedFg, StringComparison.OrdinalIgnoreCase)));

            if (processMatch is not null)
            {
                return processMatch;
            }
        }

        // 2. Time-based triggers within an 8-hour active window from ScheduledStartLocal
        var nowTime = nowLocal.TimeOfDay;
        DesktopModeProfile? bestTimeMatch = null;
        var smallestElapsed = TimeSpan.MaxValue;

        foreach (var mode in snapshot.OrderBy(m => m.IsBuiltIn))
        {
            if (mode.ScheduledStartLocal is not TimeSpan start)
            {
                continue;
            }

            var startNormalized = TimeSpan.FromTicks(((start.Ticks % TimeSpan.TicksPerDay) + TimeSpan.TicksPerDay) % TimeSpan.TicksPerDay);
            var elapsed = nowTime - startNormalized;
            if (elapsed < TimeSpan.Zero)
            {
                elapsed += TimeSpan.FromDays(1);
            }

            if (elapsed < ScheduleActiveWindow && elapsed < smallestElapsed)
            {
                smallestElapsed = elapsed;
                bestTimeMatch = mode;
            }
        }

        return bestTimeMatch;
    }

    private async Task EnsureLoadedAsync(CancellationToken cancellationToken)
    {
        bool loaded;
        lock (_sync)
        {
            loaded = _isLoaded;
        }

        if (!loaded)
        {
            await LoadAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private Task SaveStateUnsafeAsync(CancellationToken cancellationToken)
    {
        PersistedModesState state;
        lock (_sync)
        {
            state = new PersistedModesState
            {
                ActiveModeId = _activeMode?.Id,
                Modes = _modes.Select(ModesPersistenceHelper.CloneMode).ToList()
            };
        }

        return ModesPersistenceHelper.WriteJsonAtomicallyAsync(_storageFilePath, state, cancellationToken);
    }

    public static IReadOnlyList<DesktopModeProfile> CreateBuiltInModes() =>
    [
        new DesktopModeProfile
        {
            Id = "mode-productivity",
            Name = "Productivity",
            Description = "Crisp, legible workspace with app dock enabled and distraction suppression for deep document and planning sessions.",
            Kind = BuiltInDesktopModeKind.Productivity,
            IsBuiltIn = true,
            ThemeId = "daylight-paper",
            IslandPresetId = "theme-synced-bar",
            EnableFocusSuppression = true,
            ReduceAnimations = false,
            EnableDock = true,
            ActiveWidgetIds = ["clock", "calendar", "quick-notes"],
            AutoSwitchProcessTriggers = ["winword.exe", "excel.exe", "powerpnt.exe", "onenote.exe"]
        },
        new DesktopModeProfile
        {
            Id = "mode-gaming",
            Name = "Gaming",
            Description = "Minimal glass Island, reduced UI motion, and strict focus suppression when launching full-screen games.",
            Kind = BuiltInDesktopModeKind.Gaming,
            IsBuiltIn = true,
            ThemeId = "obsidian-linear",
            IslandPresetId = "minimal-glass-capsule",
            EnableFocusSuppression = true,
            ReduceAnimations = true,
            EnableDock = false,
            ActiveWidgetIds = ["gaming-stats", "gpu-monitor"],
            AutoSwitchProcessTriggers = ["valorant.exe", "cs2.exe", "eldenring.exe", "cyberpunk2077.exe"]
        },
        new DesktopModeProfile
        {
            Id = "mode-developer",
            Name = "Developer",
            Description = "Nordic Slate high-contrast dark theme with build/agent telemetry Island bar and quick terminal dock access.",
            Kind = BuiltInDesktopModeKind.Developer,
            IsBuiltIn = true,
            ThemeId = "nordic-slate",
            IslandPresetId = "theme-synced-bar",
            EnableFocusSuppression = false,
            ReduceAnimations = true,
            EnableDock = true,
            ActiveWidgetIds = ["developer-status", "cpu-monitor", "ram-monitor", "clock"],
            AutoSwitchProcessTriggers = ["devenv.exe", "code.exe", "rider64.exe", "wt.exe"]
        },
        new DesktopModeProfile
        {
            Id = "mode-minimal",
            Name = "Minimal",
            Description = "Low-clutter monochrome environment keeping only an unobtrusive clock widget and muted notifications.",
            Kind = BuiltInDesktopModeKind.Minimal,
            IsBuiltIn = true,
            ThemeId = "obsidian-linear",
            IslandPresetId = "minimal-glass-capsule",
            EnableFocusSuppression = true,
            ReduceAnimations = true,
            EnableDock = false,
            ActiveWidgetIds = ["clock"]
        },
        new DesktopModeProfile
        {
            Id = "mode-creative",
            Name = "Creative",
            Description = "Warm Studio Nocturne palette crafted for visual design, audio mastering, and 3D workstations.",
            Kind = BuiltInDesktopModeKind.Creative,
            IsBuiltIn = true,
            ThemeId = "studio-nocturne",
            IslandPresetId = "fluent-dark-pill",
            EnableFocusSuppression = false,
            ReduceAnimations = false,
            EnableDock = true,
            ActiveWidgetIds = ["clock", "media-player", "ram-monitor"],
            AutoSwitchProcessTriggers = ["photoshop.exe", "illustrator.exe", "premiere.exe", "blender.exe", "figma.exe"]
        },
        new DesktopModeProfile
        {
            Id = "mode-entertainment",
            Name = "Entertainment",
            Description = "Immersive media-first profile highlighting Dynamic Island playback controls while silencing work alerts.",
            Kind = BuiltInDesktopModeKind.Entertainment,
            IsBuiltIn = true,
            ThemeId = "obsidian-linear",
            IslandPresetId = "fluent-dark-pill",
            EnableFocusSuppression = true,
            ReduceAnimations = false,
            EnableDock = false,
            ActiveWidgetIds = ["media-player"],
            AutoSwitchProcessTriggers = ["vlc.exe", "spotify.exe", "mpv.exe"]
        },
        new DesktopModeProfile
        {
            Id = "mode-night",
            Name = "Night",
            Description = "Warm low-glare dark mode with reduced motion and automatic evening activation starting at 22:00.",
            Kind = BuiltInDesktopModeKind.Night,
            IsBuiltIn = true,
            ThemeId = "studio-nocturne",
            IslandPresetId = "minimal-glass-capsule",
            EnableFocusSuppression = true,
            ReduceAnimations = true,
            EnableDock = false,
            ActiveWidgetIds = ["clock"],
            ScheduledStartLocal = new TimeSpan(22, 0, 0)
        }
    ];

    private sealed class PersistedModesState
    {
        public string? ActiveModeId { get; set; }
        public List<DesktopModeProfile> Modes { get; set; } = [];
    }
}
