using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using WinPersonalization.Core;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Ecosystem;

/// <summary>
/// Out-of-process, anti-cheat-safe game session detector and profile orchestrator.
/// Never injects DLLs or modifies target game processes; uses foreground process inspection
/// and cleanly rolls back theme/focus changes when a game session ends.
/// </summary>
public sealed class GameDetectionService : IGameDetectionService
{
    public const string GamingActivityId = "ecosystem-active-game";
    public const string DefaultFpsCapabilityNote =
        "FPS unavailable — requires optional out-of-process DXGI/PresentMon ETW adapter (zero game injection).";

    private const string ProfilesFileName = "game-profiles.json";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _profilesFilePath;
    private readonly IThemeEngine? _themeEngine;
    private readonly IActivityManager? _activityManager;
    private readonly Func<string, CancellationToken, Task>? _applyIslandPresetCallback;
    private readonly IFpsTelemetryProvider? _fpsProvider;
    private readonly IDiagnosticLogger? _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly object _sync = new();

    private readonly List<GameProfile> _profiles = [];
    private GameProfile? _activeGame;
    private string? _rollbackThemeId;
    private bool _previousFocusMode;
    private bool _isLoaded;

    public GameDetectionService(
        string? ecosystemDirectoryPath = null,
        IThemeEngine? themeEngine = null,
        IActivityManager? activityManager = null,
        Func<string, CancellationToken, Task>? applyIslandPresetCallback = null,
        IDiagnosticLogger? logger = null,
        IFpsTelemetryProvider? fpsProvider = null)
    {
        var baseDir = string.IsNullOrWhiteSpace(ecosystemDirectoryPath)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                AppMetadata.LocalDataFolderName,
                "ecosystem")
            : ecosystemDirectoryPath;

        Directory.CreateDirectory(baseDir);
        _profilesFilePath = Path.Combine(baseDir, ProfilesFileName);
        _themeEngine = themeEngine;
        _activityManager = activityManager;
        _applyIslandPresetCallback = applyIslandPresetCallback;
        _logger = logger;
        _fpsProvider = fpsProvider;

        lock (_sync)
        {
            _profiles.AddRange(CreateStarterProfiles());
        }
    }

    public string ProfilesFilePath => _profilesFilePath;

    public IReadOnlyList<GameProfile> Profiles
    {
        get
        {
            lock (_sync)
            {
                return _profiles.Select(CloneProfile).ToList();
            }
        }
    }

    public GameProfile? ActiveGame
    {
        get
        {
            lock (_sync)
            {
                return _activeGame is null ? null : CloneProfile(_activeGame);
            }
        }
    }

    public event EventHandler<GameProfile?>? ActiveGameChanged;

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (File.Exists(_profilesFilePath))
            {
                var loaded = await TryReadProfilesAsync(_profilesFilePath, cancellationToken).ConfigureAwait(false);
                if (loaded is null && File.Exists(_profilesFilePath + ".bak"))
                {
                    _logger?.Warning(nameof(GameDetectionService), "Primary game-profiles.json unreadable; recovering from backup.");
                    loaded = await TryReadProfilesAsync(_profilesFilePath + ".bak", cancellationToken).ConfigureAwait(false);
                }

                if (loaded is not null)
                {
                    lock (_sync)
                    {
                        _profiles.Clear();
                        _profiles.AddRange(loaded.Select(NormalizeProfile));
                        _isLoaded = true;
                    }
                    return;
                }
            }

            var starters = CreateStarterProfiles();
            await WriteProfilesAtomicallyAsync(starters, cancellationToken).ConfigureAwait(false);
            lock (_sync)
            {
                _profiles.Clear();
                _profiles.AddRange(starters);
                _isLoaded = true;
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveProfileAsync(GameProfile profile, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (string.IsNullOrWhiteSpace(profile.GameName))
        {
            throw new ArgumentException("Game name cannot be empty.", nameof(profile));
        }

        if (string.IsNullOrWhiteSpace(profile.ProcessName))
        {
            throw new ArgumentException("Process executable name cannot be empty.", nameof(profile));
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var normalized = NormalizeProfile(profile);
            List<GameProfile> snapshot;
            lock (_sync)
            {
                var idx = _profiles.FindIndex(p => string.Equals(p.Id, normalized.Id, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0)
                {
                    _profiles[idx] = normalized;
                }
                else
                {
                    _profiles.Add(normalized);
                }

                snapshot = _profiles.Select(CloneProfile).ToList();
            }

            await WriteProfilesAtomicallyAsync(snapshot, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> DeleteProfileAsync(string profileId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(profileId))
        {
            return false;
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            bool removed;
            bool clearedActive = false;
            List<GameProfile> snapshot;

            lock (_sync)
            {
                var idx = _profiles.FindIndex(p => string.Equals(p.Id, profileId, StringComparison.OrdinalIgnoreCase));
                if (idx < 0)
                {
                    return false;
                }

                _profiles.RemoveAt(idx);
                removed = true;

                if (_activeGame is not null && string.Equals(_activeGame.Id, profileId, StringComparison.OrdinalIgnoreCase))
                {
                    _activeGame = null;
                    clearedActive = true;
                }

                snapshot = _profiles.Select(CloneProfile).ToList();
            }

            await WriteProfilesAtomicallyAsync(snapshot, cancellationToken).ConfigureAwait(false);

            if (clearedActive)
            {
                RollbackPreviousDesktopState();
                ActiveGameChanged?.Invoke(this, null);
            }

            return removed;
        }
        finally
        {
            _gate.Release();
        }
    }

    public GameProfile? EvaluateForegroundProcess(string? processName)
    {
        var normalizedInput = NormalizeProcessName(processName);
        GameProfile? matched = null;
        bool stateChanged = false;
        bool enteredGame = false;
        bool exitedGame = false;

        lock (_sync)
        {
            if (!_isLoaded && _profiles.Count == 0)
            {
                _profiles.AddRange(CreateStarterProfiles());
            }

            if (!string.IsNullOrEmpty(normalizedInput))
            {
                matched = _profiles.FirstOrDefault(p =>
                    string.Equals(NormalizeProcessName(p.ProcessName), normalizedInput, StringComparison.OrdinalIgnoreCase));
            }

            var currentId = _activeGame?.Id;
            var matchedId = matched?.Id;
            if (!string.Equals(currentId, matchedId, StringComparison.OrdinalIgnoreCase))
            {
                stateChanged = true;
                if (matched is not null)
                {
                    enteredGame = true;
                    if (_activeGame is null)
                    {
                        _rollbackThemeId = _themeEngine?.ActiveTheme.Id;
                        _previousFocusMode = _activityManager?.IsFocusModeActive ?? false;
                    }

                    _activeGame = CloneProfile(matched);
                }
                else
                {
                    exitedGame = true;
                    _activeGame = null;
                }
            }
        }

        if (stateChanged)
        {
            if (enteredGame && matched is not null)
            {
                ApplyGameProfileEffects(matched);
                ActiveGameChanged?.Invoke(this, CloneProfile(matched));
            }
            else if (exitedGame)
            {
                RollbackPreviousDesktopState();
                ActiveGameChanged?.Invoke(this, null);
            }
        }

        return matched is null ? null : CloneProfile(matched);
    }

    public GamingHudState BuildHudState(SystemTelemetrySnapshot telemetry)
    {
        var active = ActiveGame;
        var fpsNote = DefaultFpsCapabilityNote;
        if (_fpsProvider is not null)
        {
            var reading = _fpsProvider.TrySampleForProcess(0, active?.ProcessName);
            if (reading is not null)
            {
                fpsNote = reading.FrameTimeMs is double ms
                    ? $"{reading.Fps:F0} FPS • {ms:F1} ms ({reading.SourceLabel})"
                    : $"{reading.Fps:F0} FPS ({reading.SourceLabel})";
            }
            else if (_fpsProvider.IsAvailable)
            {
                fpsNote = _fpsProvider.CapabilityNote;
            }
        }

        return new GamingHudState(
            IsGameSessionActive: active is not null,
            ActiveGameName: active?.GameName,
            CpuPercent: telemetry.CpuPercent,
            GpuPercent: telemetry.GpuPercent,
            RamPercent: telemetry.RamPercent,
            TemperatureCelsius: telemetry.TemperatureCelsius,
            TemperatureNote: telemetry.TemperatureStatusNote,
            NetworkDownKbps: telemetry.NetworkDownloadKbps,
            FpsCapabilityNote: fpsNote);
    }

    public static string? TryGetForegroundProcessExecutableName()
    {
        try
        {
            var hwnd = NativeMethods.GetForegroundWindow();
            if (hwnd == IntPtr.Zero)
            {
                return null;
            }

            _ = NativeMethods.GetWindowThreadProcessId(hwnd, out var pid);
            if (pid == 0 || pid == Environment.ProcessId)
            {
                return null;
            }

            var handle = NativeMethods.OpenProcess(0x1000 /* PROCESS_QUERY_LIMITED_INFORMATION */, false, pid);
            if (handle == IntPtr.Zero)
            {
                return null;
            }

            try
            {
                var buffer = new StringBuilder(520);
                var size = (uint)buffer.Capacity;
                if (NativeMethods.QueryFullProcessImageNameW(handle, 0, buffer, ref size))
                {
                    return Path.GetFileName(buffer.ToString());
                }
            }
            finally
            {
                NativeMethods.CloseHandle(handle);
            }
        }
        catch
        {
            // Ignore transient access-denied / protected system processes.
        }

        return null;
    }

    private void ApplyGameProfileEffects(GameProfile profile)
    {
        if (_themeEngine is not null && !string.IsNullOrWhiteSpace(profile.ThemeId))
        {
            _ = ApplyThemeSafeAsync(profile.ThemeId);
        }

        if (_applyIslandPresetCallback is not null && !string.IsNullOrWhiteSpace(profile.IslandPresetId))
        {
            _ = ApplyPresetSafeAsync(profile.IslandPresetId);
        }

        if (_activityManager is not null)
        {
            if (profile.SuppressNotifications)
            {
                _activityManager.SetFocusMode(true);
            }

            _activityManager.PublishOrUpdate(new IslandActivity
            {
                Id = GamingActivityId,
                GroupKey = "gaming-session",
                SourceApp = profile.ProcessName,
                SourceModule = IslandModuleId.FocusMode,
                Kind = ActivityKind.Gaming,
                Priority = profile.SuppressNotifications ? ActivityPriority.Critical : ActivityPriority.High,
                Title = $"Game Active: {profile.GameName}",
                Subtitle = profile.SuppressNotifications ? "Notifications suppressed • HUD ready" : "Profile active",
                IconGlyph = "\uE7FC",
                State = ActivityLifecycleState.Active
            });
        }

        _logger?.Info(nameof(GameDetectionService), $"Activated game profile '{profile.GameName}' ({profile.ProcessName}).");
    }

    private void RollbackPreviousDesktopState()
    {
        string? rollbackTheme;
        bool restoreFocus;
        lock (_sync)
        {
            rollbackTheme = _rollbackThemeId;
            restoreFocus = _previousFocusMode;
            _rollbackThemeId = null;
            _previousFocusMode = false;
        }

        if (_themeEngine is not null && !string.IsNullOrWhiteSpace(rollbackTheme))
        {
            _ = ApplyThemeSafeAsync(rollbackTheme);
        }

        if (_activityManager is not null)
        {
            _activityManager.SetFocusMode(restoreFocus);
            if (_activityManager is IUniversalActivityEngine universal)
            {
                universal.CompleteActivity(GamingActivityId, succeeded: true, "Game closed — profile rolled back");
            }
            else
            {
                _activityManager.Dismiss(GamingActivityId);
            }
        }

        _logger?.Info(nameof(GameDetectionService), "Ended game session and rolled back previous desktop configuration.");
    }

    private async Task ApplyThemeSafeAsync(string themeId)
    {
        try
        {
            if (_themeEngine is not null)
            {
                await _themeEngine.SetActiveThemeAsync(themeId).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            _logger?.Warning(nameof(GameDetectionService), $"Could not apply game theme '{themeId}': {ex.Message}");
        }
    }

    private async Task ApplyPresetSafeAsync(string presetId)
    {
        try
        {
            if (_applyIslandPresetCallback is not null)
            {
                await _applyIslandPresetCallback(presetId, CancellationToken.None).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            _logger?.Warning(nameof(GameDetectionService), $"Could not apply Island preset '{presetId}': {ex.Message}");
        }
    }

    private async Task<List<GameProfile>?> TryReadProfilesAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            var json = await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
            return JsonSerializer.Deserialize<List<GameProfile>>(json, SerializerOptions);
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            _logger?.Warning(nameof(GameDetectionService), $"Failed reading '{Path.GetFileName(path)}': {ex.Message}");
            return null;
        }
    }

    private async Task WriteProfilesAtomicallyAsync(List<GameProfile> profiles, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_profilesFilePath)!);
        var tempPath = _profilesFilePath + ".tmp";
        var bakPath = _profilesFilePath + ".bak";
        var json = JsonSerializer.Serialize(profiles, SerializerOptions);

        await File.WriteAllTextAsync(tempPath, json, cancellationToken).ConfigureAwait(false);
        if (File.Exists(_profilesFilePath))
        {
            File.Copy(_profilesFilePath, bakPath, overwrite: true);
        }

        File.Move(tempPath, _profilesFilePath, overwrite: true);
    }

    public static string NormalizeProcessName(string? processName)
    {
        if (string.IsNullOrWhiteSpace(processName))
        {
            return string.Empty;
        }

        var name = Path.GetFileName(processName.Trim());
        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            name = name[..^4];
        }

        return name.Trim().ToLowerInvariant();
    }

    private static GameProfile NormalizeProfile(GameProfile source) => new()
    {
        Id = string.IsNullOrWhiteSpace(source.Id) ? Guid.NewGuid().ToString("N")[..10] : source.Id.Trim(),
        GameName = source.GameName.Trim(),
        ProcessName = EnsureExeSuffix(source.ProcessName),
        ThemeId = string.IsNullOrWhiteSpace(source.ThemeId) ? "obsidian-linear" : source.ThemeId.Trim(),
        IslandPresetId = string.IsNullOrWhiteSpace(source.IslandPresetId) ? "minimal-glass-capsule" : source.IslandPresetId.Trim(),
        EnableGamingHud = source.EnableGamingHud,
        SuppressNotifications = source.SuppressNotifications,
        ReduceAnimations = source.ReduceAnimations
    };

    private static string EnsureExeSuffix(string rawProcess)
    {
        var fileName = Path.GetFileName(rawProcess.Trim());
        return fileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? fileName
            : fileName + ".exe";
    }

    private static GameProfile CloneProfile(GameProfile source) => new()
    {
        Id = source.Id,
        GameName = source.GameName,
        ProcessName = source.ProcessName,
        ThemeId = source.ThemeId,
        IslandPresetId = source.IslandPresetId,
        EnableGamingHud = source.EnableGamingHud,
        SuppressNotifications = source.SuppressNotifications,
        ReduceAnimations = source.ReduceAnimations
    };

    private static List<GameProfile> CreateStarterProfiles() =>
    [
        new GameProfile
        {
            Id = "sample-cyberpunk",
            GameName = "Cyberpunk 2077 (Sample)",
            ProcessName = "Cyberpunk2077.exe",
            ThemeId = "obsidian-linear",
            IslandPresetId = "minimal-glass-capsule",
            EnableGamingHud = true,
            SuppressNotifications = true,
            ReduceAnimations = true
        },
        new GameProfile
        {
            Id = "sample-cs2",
            GameName = "Counter-Strike 2 (Sample)",
            ProcessName = "cs2.exe",
            ThemeId = "obsidian-linear",
            IslandPresetId = "minimal-glass-capsule",
            EnableGamingHud = true,
            SuppressNotifications = true,
            ReduceAnimations = true
        }
    ];

    private static class NativeMethods
    {
        [DllImport("user32.dll")]
        internal static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        internal static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        internal static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool QueryFullProcessImageNameW(IntPtr hProcess, uint dwFlags, StringBuilder lpExeName, ref uint lpdwSize);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool CloseHandle(IntPtr hObject);
    }
}
