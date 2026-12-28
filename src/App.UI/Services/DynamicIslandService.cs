using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using WinPersonalization.App.FloatingIsland;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;
using WinPersonalization.DynamicIsland;
using WinPersonalization.Platform.Shell;
using ActivityKind = WinPersonalization.Core.Models.ActivityKind;

namespace WinPersonalization.App.Services;

public sealed class DynamicIslandService : IDynamicIslandService, IIslandMonitorTopology, IDisposable
{
    private readonly IThemeEngine _themeEngine;
    private readonly ISettingsStore _settingsStore;
    private readonly IDynamicIslandPresetStorage _presetStorage;
    private readonly IUniversalActivityEngine _activityEngine;
    private readonly IMediaSessionProvider _mediaProvider;
    private readonly IAudioMeterProvider _audioMeter;
    private readonly IAudioSessionMixerProvider _audioMixer;
    private readonly IBluetoothCompanionProvider _bluetoothProvider;
    private readonly IFileDropZoneService _dropZoneService;
    private readonly IPrivacySensorMonitor _privacyMonitor;
    private readonly ISharedSystemMonitorService _sharedMonitor;
    private readonly IClipboardMonitorService _clipboardMonitor;
    private readonly IDownloadWatcherService _downloadWatcher;
    private readonly IFullscreenStateMonitor _fullscreenMonitor;
    private readonly IShortcutExecutor _shortcutExecutor;
    private readonly ILocalActivityIpcListener _ipcListener;
    private readonly IDiagnosticLogger _logger;

    private readonly TimerStopwatchEngine _timerEngine;
    private readonly FocusModeEngine _focusEngine;
    private readonly LockKeysAndOsdMonitor _osdMonitor;
    private readonly List<ModuleHealthInfo> _moduleHealth = [];
    private IReadOnlyList<WingetUpgradeItem> _cachedUpdates = [];
    private bool _updatesCheckedOnce;

    private DynamicIslandPreset _activePreset = new();
    private DynamicIslandPreset _previewPreset = new();
    private DynamicIslandWindow? _islandWindow;
    private Process? _liteProcess;
    private bool _useClassicGlassIsland;
    private bool _isInitialized;
    private bool _isIslandVisible;
    private bool _isExpanded;
    private bool _hasPackageIdentity;

    private const uint WM_CLOSE = 0x0010;
    private const uint WM_APP_TOGGLE_EXPAND = 0x800A;
    private const uint WM_APP_EXPAND = 0x800B;
    private const uint WM_APP_COLLAPSE = 0x800C;
    private const int SW_SHOWNOACTIVATE = 4;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowW(string? lpClassName, string? lpWindowName);

    [DllImport("user32.dll")]
    private static extern bool PostMessageW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    public DynamicIslandService(
        IThemeEngine themeEngine,
        ISettingsStore settingsStore,
        IDynamicIslandPresetStorage presetStorage,
        IUniversalActivityEngine activityEngine,
        IMediaSessionProvider mediaProvider,
        IAudioMeterProvider audioMeter,
        IAudioSessionMixerProvider audioMixer,
        IBluetoothCompanionProvider bluetoothProvider,
        IFileDropZoneService dropZoneService,
        IPrivacySensorMonitor privacyMonitor,
        ISharedSystemMonitorService sharedMonitor,
        IClipboardMonitorService clipboardMonitor,
        IDownloadWatcherService downloadWatcher,
        IFullscreenStateMonitor fullscreenMonitor,
        IShortcutExecutor shortcutExecutor,
        ILocalActivityIpcListener ipcListener,
        IDiagnosticLogger logger)
    {
        _themeEngine = themeEngine;
        _settingsStore = settingsStore;
        _presetStorage = presetStorage;
        _activityEngine = activityEngine;
        _mediaProvider = mediaProvider;
        _audioMeter = audioMeter;
        _audioMixer = audioMixer;
        _bluetoothProvider = bluetoothProvider;
        _dropZoneService = dropZoneService;
        _privacyMonitor = privacyMonitor;
        _sharedMonitor = sharedMonitor;
        _clipboardMonitor = clipboardMonitor;
        _downloadWatcher = downloadWatcher;
        _fullscreenMonitor = fullscreenMonitor;
        _shortcutExecutor = shortcutExecutor;
        _ipcListener = ipcListener;
        _logger = logger;

        _timerEngine = new TimerStopwatchEngine(_activityEngine);
        _focusEngine = new FocusModeEngine(_activityEngine);
        _osdMonitor = new LockKeysAndOsdMonitor(_activityEngine, _logger);
    }

    public bool IsIslandVisible => _isIslandVisible || IsLiteIslandRunning();
    public bool IsExpanded => _isExpanded;
    public bool IsUsingClassicGlass => _useClassicGlassIsland;
    public bool IsLiteIslandRunning()
    {
        if (FindWindowW("AvoraIslandLiteWnd", null) != IntPtr.Zero)
        {
            return true;
        }

        try
        {
            return _liteProcess is { HasExited: false };
        }
        catch
        {
            return false;
        }
    }
    public DynamicIslandPreset ActivePreset => _activePreset;
    public DynamicIslandPreset PreviewPreset => _previewPreset;
    public IReadOnlyList<WingetUpgradeItem> CachedWingetUpdates => _cachedUpdates;
    public LockKeysAndOsdMonitor OsdMonitor => _osdMonitor;
    public event EventHandler? WingetUpdatesChanged;

    public async Task RefreshWingetUpdatesAsync(bool force = false, CancellationToken cancellationToken = default)
    {
        if (!force && _updatesCheckedOnce)
        {
            return;
        }

        _updatesCheckedOnce = true;
        var (_, items, note) = await WingetUpdateProbeService.CheckAvailableUpgradesAsync(cancellationToken).ConfigureAwait(false);
        _cachedUpdates = items;
        _logger.Info(nameof(DynamicIslandService), $"Winget update check: {note}");
        WingetUpdatesChanged?.Invoke(this, EventArgs.Empty);
    }

    public TimerStopwatchEngine TimerEngine => _timerEngine;
    public FocusModeEngine FocusEngine => _focusEngine;
    public IUniversalActivityEngine ActivityEngine => _activityEngine;
    public IMediaSessionProvider MediaProvider => _mediaProvider;
    public IAudioMeterProvider AudioMeter => _audioMeter;
    public IAudioSessionMixerProvider AudioMixer => _audioMixer;
    public IBluetoothCompanionProvider BluetoothProvider => _bluetoothProvider;
    public IFileDropZoneService DropZoneService => _dropZoneService;
    public IPrivacySensorMonitor PrivacyMonitor => _privacyMonitor;
    public ISharedSystemMonitorService SharedMonitor => _sharedMonitor;
    public IClipboardMonitorService ClipboardMonitor => _clipboardMonitor;
    public IFullscreenStateMonitor FullscreenMonitor => _fullscreenMonitor;
    public IShortcutExecutor ShortcutExecutor => _shortcutExecutor;
    public IDynamicIslandPresetStorage PresetStorage => _presetStorage;
    public ILocalActivityIpcListener IpcListener => _ipcListener;

    public event EventHandler<DynamicIslandPreset>? PreviewPresetChanged;
    public event EventHandler<bool>? VisibilityChanged;

    public DynamicIslandConfig GetEffectiveConfig()
    {
        var effective = IslandThemeMapper.ResolveEffectiveConfig(_previewPreset.Config, _themeEngine.ActiveTheme);
        effective.EnsureAllModulesPresent();
        return effective;
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (_isInitialized) return;

        _hasPackageIdentity = DetectPackageIdentity();

        var settings = await _settingsStore.LoadAsync(cancellationToken);
        _dropZoneService.ExpirationMinutes = settings.DynamicIsland.DropZoneExpirationMinutes;

        var presets = await _presetStorage.GetPresetsAsync(cancellationToken);
        var chosen = presets.FirstOrDefault(p =>
                         string.Equals(p.Id, settings.DynamicIsland.ActivePresetId, StringComparison.OrdinalIgnoreCase))
                     ?? presets.FirstOrDefault()
                     ?? new DynamicIslandPreset { Id = "fluent-dark-pill", Name = "Fluent Dark Pill" };

        _activePreset = chosen.Clone();
        _previewPreset = chosen.Clone();

        _activityEngine.ConfigureRules(GetEffectiveConfig());

        _themeEngine.ActiveThemeChanged += (_, _) =>
        {
            _activityEngine.ConfigureRules(GetEffectiveConfig());
            PreviewPresetChanged?.Invoke(this, _previewPreset.Clone());
            _islandWindow?.RefreshAppearanceFromConfig();
        };

        await StartModulesSafelyAsync(settings, cancellationToken);
        _isInitialized = true;

        try
        {
            var iniPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AvoraIslandLite", "settings.ini");
            if (File.Exists(iniPath))
            {
                foreach (var line in File.ReadAllLines(iniPath))
                {
                    if (line.Trim().Equals("embedded_island=1", StringComparison.OrdinalIgnoreCase))
                    {
                        _useBuiltInIslandEngine = true;
                        break;
                    }
                }
            }
        }
        catch { }

        if (settings.DynamicIsland.Enabled && settings.DynamicIsland.ShowOnAppLaunch)
        {
            await SetIslandVisibleAsync(true);
        }
    }

    public async Task SetClassicGlassModeAsync(bool useClassic)
    {
        _useClassicGlassIsland = useClassic;
        if (_isIslandVisible || IsLiteIslandRunning())
        {
            await SetIslandVisibleAsync(true);
        }
    }

    public async Task SetIslandVisibleAsync(bool visible)
    {
        var settings = await _settingsStore.LoadAsync();
        settings.DynamicIsland.Enabled = visible;
        settings.DynamicIsland.ShowOnAppLaunch = visible;
        await _settingsStore.SaveAsync(settings);

        _isIslandVisible = visible;
        if (visible)
        {
            var litePath = ResolveLiteIslandPath();
            if (!_useClassicGlassIsland)
            {
                // Ensure the legacy WinUI 3 pill stays hidden so only the active island shows.
                _islandWindow?.HideIsland();
                bool useInProc = _useBuiltInIslandEngine || litePath is null;
                if (useInProc)
                {
                    StopExternalLiteProcesses();
                    LaunchBuiltInIsland();
                }
                else
                {
                    LaunchLiteIsland(litePath!);
                }
            }
            else
            {
                StopLiteIsland();
                EnsureWindowCreated();
                _islandWindow!.ShowIsland(GetEffectiveConfig());
            }
        }
        else
        {
            _isExpanded = false;
            StopLiteIsland();
            _islandWindow?.HideIsland();
        }

        VisibilityChanged?.Invoke(this, _isIslandVisible);
    }

    private bool _useBuiltInIslandEngine = true;
    private Thread? _inProcIslandThread;

    public bool UseBuiltInIslandEngine => _useBuiltInIslandEngine;

    public async Task SetBuiltInEngineModeAsync(bool useBuiltIn)
    {
        _useBuiltInIslandEngine = useBuiltIn;
        if (_isIslandVisible || IsLiteIslandRunning())
        {
            StopLiteIsland();
            await SetIslandVisibleAsync(true);
        }
    }

    private void LaunchBuiltInIsland()
    {
        try
        {
            var existingHwnd = FindWindowW("AvoraIslandLiteWnd", null);
            if (existingHwnd != IntPtr.Zero)
            {
                if (!IsWindowVisible(existingHwnd))
                    ShowWindow(existingHwnd, SW_SHOWNOACTIVATE);
                return;
            }
            if (_inProcIslandThread is { IsAlive: true }) return;

            var t = new Thread(() =>
            {
                try
                {
                    AvoraIslandLite.Program.RunInProcess(Array.Empty<string>(), false);
                }
                catch (Exception ex)
                {
                    _logger.Error(nameof(DynamicIslandService), "Built-in island engine error.", ex);
                }
            })
            {
                IsBackground = true,
                Name = "AvoraBuiltInIsland"
            };
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            _inProcIslandThread = t;
            _logger.Info(nameof(DynamicIslandService), "Started built-in in-process island engine inside Avora.exe.");
        }
        catch (Exception ex)
        {
            _logger.Error(nameof(DynamicIslandService), "Failed to start built-in island engine.", ex);
        }
    }

    private void StopExternalLiteProcesses()
    {
        if (_liteProcess is not null)
        {
            try
            {
                if (!_liteProcess.HasExited && !_liteProcess.WaitForExit(350))
                    _liteProcess.Kill(entireProcessTree: true);
            }
            catch { }
            _liteProcess.Dispose();
            _liteProcess = null;
        }
        foreach (var p in Process.GetProcessesByName("AvoraIsland"))
        {
            using (p)
            {
                try
                {
                    if (!p.HasExited && !p.WaitForExit(350))
                        p.Kill(entireProcessTree: true);
                }
                catch { }
            }
        }
    }

    private static string? ResolveLiteIslandPath()
    {
        var baseDir = AppContext.BaseDirectory;
        var candidates = new[]
        {
            Path.Combine(baseDir, "AvoraIsland.exe"),
            Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "..", "AvoraIslandLite", "bin", "AvoraIsland.exe"))
        };
        return candidates.FirstOrDefault(File.Exists);
    }

    private void LaunchLiteIsland(string exePath)
    {
        try
        {
            var existingHwnd = FindWindowW("AvoraIslandLiteWnd", null);
            if (existingHwnd != IntPtr.Zero)
            {
                if (!IsWindowVisible(existingHwnd))
                {
                    ShowWindow(existingHwnd, SW_SHOWNOACTIVATE);
                }
                return;
            }
            if (IsLiteIslandRunning())
            {
                return;
            }

            var proc = Process.Start(new ProcessStartInfo
            {
                FileName = exePath,
                UseShellExecute = true
            });
            if (proc is not null)
            {
                proc.EnableRaisingEvents = true;
                proc.Exited += (_, _) =>
                {
                    if (!_useClassicGlassIsland && !IsLiteIslandRunning())
                    {
                        _isIslandVisible = false;
                        _isExpanded = false;
                        VisibilityChanged?.Invoke(this, false);
                    }
                };
                _liteProcess = proc;
            }

            _logger.Info(nameof(DynamicIslandService), $"Launched main Lite Island from '{exePath}'.");
        }
        catch (Exception ex)
        {
            _logger.Error(nameof(DynamicIslandService), "Failed to launch AvoraIsland.exe.", ex);
        }
    }

    public void StopLiteIsland()
    {
        try
        {
            var hwnd = FindWindowW("AvoraIslandLiteWnd", null);
            if (hwnd != IntPtr.Zero)
            {
                PostMessageW(hwnd, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
            }

            if (_inProcIslandThread is not null)
            {
                if (_inProcIslandThread.IsAlive)
                    _inProcIslandThread.Join(1200);
                _inProcIslandThread = null;
            }

            StopExternalLiteProcesses();
        }
        catch (Exception ex)
        {
            _logger.Warning(nameof(DynamicIslandService), $"StopLiteIsland warning: {ex.Message}");
        }
    }

    public void ToggleExpanded(bool? expand = null)
    {
        var targetExpand = expand ?? !_isExpanded;
        if (targetExpand && !IsIslandVisible)
        {
            _ = ShowAndExpandAsync();
            return;
        }

        _isExpanded = targetExpand;
        if (!_useClassicGlassIsland)
        {
            var hwnd = FindWindowW("AvoraIslandLiteWnd", null);
            if (hwnd != IntPtr.Zero)
            {
                PostMessageW(hwnd, expand.HasValue ? (expand.Value ? WM_APP_EXPAND : WM_APP_COLLAPSE) : WM_APP_TOGGLE_EXPAND, IntPtr.Zero, IntPtr.Zero);
                return;
            }
        }

        _islandWindow?.SetExpanded(_isExpanded);
    }

    private async Task ShowAndExpandAsync()
    {
        await SetIslandVisibleAsync(true);
        _isExpanded = true;
        if (!_useClassicGlassIsland)
        {
            await Task.Delay(350);
            var hwnd = FindWindowW("AvoraIslandLiteWnd", null);
            if (hwnd != IntPtr.Zero)
            {
                PostMessageW(hwnd, WM_APP_EXPAND, IntPtr.Zero, IntPtr.Zero);
                return;
            }
        }

        _islandWindow?.SetExpanded(true);
    }

    public void UpdatePreviewConfig(Action<DynamicIslandConfig> mutator)
    {
        ArgumentNullException.ThrowIfNull(mutator);
        var copy = _previewPreset.Clone();
        mutator(copy.Config);
        copy.ModifiedUtc = DateTimeOffset.UtcNow;
        _previewPreset = copy;

        _activityEngine.ConfigureRules(GetEffectiveConfig());
        PreviewPresetChanged?.Invoke(this, _previewPreset.Clone());
        _islandWindow?.RefreshAppearanceFromConfig();
    }

    public void LoadPresetIntoPreview(DynamicIslandPreset preset)
    {
        _previewPreset = preset.Clone();
        _activityEngine.ConfigureRules(GetEffectiveConfig());
        PreviewPresetChanged?.Invoke(this, _previewPreset.Clone());
        _islandWindow?.RefreshAppearanceFromConfig();
    }

    public async Task ApplyAndSavePresetAsync(DynamicIslandPreset preset, CancellationToken cancellationToken = default)
    {
        await _presetStorage.SavePresetAsync(preset, cancellationToken);
        _activePreset = preset.Clone();
        _previewPreset = preset.Clone();

        var settings = await _settingsStore.LoadAsync(cancellationToken);
        settings.DynamicIsland.ActivePresetId = preset.Id;
        await _settingsStore.SaveAsync(settings, cancellationToken);

        _activityEngine.ConfigureRules(GetEffectiveConfig());
        PreviewPresetChanged?.Invoke(this, _previewPreset.Clone());
        _islandWindow?.RefreshAppearanceFromConfig();
    }

    public Task<IReadOnlyList<DynamicIslandPreset>> GetPresetsAsync(CancellationToken cancellationToken = default) =>
        _presetStorage.GetPresetsAsync(cancellationToken);

    public IReadOnlyList<ModuleHealthInfo> GetModuleHealth()
    {
        var effective = GetEffectiveConfig();
        return effective.Modules.Select(m =>
        {
            var existing = _moduleHealth.FirstOrDefault(h => h.ModuleId == m.ModuleId);
            var note = existing?.StatusNote ?? GetDefaultModuleStatusNote(m.ModuleId);
            return new ModuleHealthInfo(m.ModuleId, m.DisplayName, m.IsEnabled, existing?.IsHealthy ?? true, note);
        }).ToList();
    }

    public IReadOnlyList<string> GetMonitorLabels()
    {
        try
        {
            var areas = Helpers.WindowChromeUtility.GetOrderedDisplayAreas();
            var labels = new List<string>(areas.Count);
            for (var i = 0; i < areas.Count; i++)
            {
                var area = areas[i];
                var primaryTag = area.IsPrimary ? " (Primary)" : string.Empty;
                labels.Add($"Display {i + 1}: {area.OuterBounds.Width}×{area.OuterBounds.Height}{primaryTag}");
            }

            return labels.Count > 0 ? labels : ["Display 1 (Primary)"];
        }
        catch
        {
            return ["Display 1 (Primary)"];
        }
    }

    private void EnsureWindowCreated()
    {
        if (_islandWindow is not null) return;

        _islandWindow = new DynamicIslandWindow(this, _logger);
        _islandWindow.Closed += (_, _) =>
        {
            _islandWindow = null;
            _isIslandVisible = false;
            _isExpanded = false;
            VisibilityChanged?.Invoke(this, false);
        };
    }

    private async Task StartModulesSafelyAsync(AppSettings settings, CancellationToken cancellationToken)
    {
        _moduleHealth.Clear();

        try
        {
            _mediaProvider.MediaChanged += (_, media) => SyncMediaActivity(media);
            await _mediaProvider.InitializeAsync(cancellationToken);
            SyncMediaActivity(_mediaProvider.Current);
            RecordHealth(IslandModuleId.MusicPlayer, true, "SMTC event stream + Per-App WASAPI Mixer active");
        }
        catch (Exception ex)
        {
            RecordHealth(IslandModuleId.MusicPlayer, false, ex.Message);
        }

        try
        {
            _privacyMonitor.PrivacyStatusChanged += (_, privacy) => SyncPrivacyActivity(privacy);
            _privacyMonitor.Start();
            SyncPrivacyActivity(_privacyMonitor.Current);
            RecordHealth(IslandModuleId.MicCameraPrivacy, true, "Registry ConsentStore watcher active");
        }
        catch (Exception ex)
        {
            RecordHealth(IslandModuleId.MicCameraPrivacy, false, ex.Message);
        }

        try
        {
            _downloadWatcher.DownloadDetected += (_, activity) => _activityEngine.PublishOrUpdate(activity);
            _downloadWatcher.DownloadFinishedOrRemoved += (_, id) => _activityEngine.CompleteActivity(id, true, "Download finished");
            _downloadWatcher.Start();
            RecordHealth(IslandModuleId.DownloadProgress, true, "FileSystemWatcher + Universal Activity Bus");
        }
        catch (Exception ex)
        {
            RecordHealth(IslandModuleId.DownloadProgress, false, ex.Message);
        }

        try
        {
            _clipboardMonitor.Start();
            RecordHealth(IslandModuleId.ClipboardHistory, true, "Clipboard listener active");
        }
        catch (Exception ex)
        {
            RecordHealth(IslandModuleId.ClipboardHistory, false, ex.Message);
        }

        if (settings.Integrations.EnableLocalActivityPipe)
        {
            try
            {
                _ipcListener.Start();
            }
            catch (Exception ex)
            {
                _logger.Warning(nameof(DynamicIslandService), $"Named-pipe listener failed: {ex.Message}");
            }
        }

        RecordHealth(
            IslandModuleId.WindowsNotifications,
            true,
            _hasPackageIdentity
                ? "OS UserNotificationListener + Universal Activity Bus"
                : "Unpackaged mode: Universal Activity Bus active (OS listener requires Sparse MSIX)");

        try
        {
            _osdMonitor.EnableLockKeyOsd = settings.DesktopShell.EnableLockKeyOsd;
            _osdMonitor.EnableVolumeOsd = settings.DesktopShell.EnableVolumeBrightnessOsd;
            _osdMonitor.Start();
            RecordHealth(IslandModuleId.LockKeys, true, "Caps/Num Lock + Volume OSD active");
        }
        catch (Exception ex)
        {
            RecordHealth(IslandModuleId.LockKeys, false, ex.Message);
        }

        if (settings.DesktopShell.EnableUpdatesOsd && !settings.Performance.MinimizeBackgroundActivity)
        {
            _ = Task.Run(async () =>
            {
                await Task.Delay(2500, cancellationToken).ConfigureAwait(false);
                await RefreshWingetUpdatesAsync(force: true, cancellationToken).ConfigureAwait(false);
            }, cancellationToken);
        }
    }

    private void SyncMediaActivity(MediaSessionSnapshot media)
    {
        const string mediaId = "builtin-smtc-media";
        if (!media.HasActiveSession)
        {
            _activityEngine.Dismiss(mediaId);
            return;
        }

        _activityEngine.PublishOrUpdate(new IslandActivity
        {
            Id = mediaId,
            GroupKey = "media",
            SourceApp = string.IsNullOrWhiteSpace(media.SourceAppId) ? "Media" : media.SourceAppId,
            SourceModule = IslandModuleId.MusicPlayer,
            Kind = ActivityKind.Music,
            Priority = ActivityPriority.Media,
            Title = media.Title,
            Subtitle = string.IsNullOrWhiteSpace(media.Artist)
                ? (media.IsPlaying ? "Playing" : "Paused")
                : $"{media.Artist} • {(media.IsPlaying ? "Playing" : "Paused")}",
            IconGlyph = media.IsPlaying ? "\uE8D6" : "\uE768",
            Progress = media.Duration.TotalSeconds > 1
                ? Math.Clamp(media.Position.TotalSeconds / media.Duration.TotalSeconds, 0, 1)
                : null,
            IsTransient = false
        });
    }

    private void SyncPrivacyActivity(PrivacyStatusSnapshot privacy)
    {
        const string privacyId = "builtin-privacy-mic-cam";
        if (!privacy.IsMicrophoneActive && !privacy.IsCameraActive)
        {
            _activityEngine.Dismiss(privacyId);
            return;
        }

        var parts = new List<string>(2);
        if (privacy.IsCameraActive) parts.Add($"Camera ({privacy.CameraAppName ?? "App"})");
        if (privacy.IsMicrophoneActive) parts.Add($"Mic ({privacy.MicrophoneAppName ?? "App"})");

        _activityEngine.PublishOrUpdate(new IslandActivity
        {
            Id = privacyId,
            GroupKey = "privacy",
            SourceApp = "Privacy",
            SourceModule = IslandModuleId.MicCameraPrivacy,
            Kind = ActivityKind.PrivacyIndicator,
            Priority = ActivityPriority.Critical,
            Title = string.Join(" & ", parts),
            Subtitle = "Active hardware access detected",
            IconGlyph = privacy.IsCameraActive ? "\uE714" : "\uE720",
            AccentHex = "#F59E0B",
            IsTransient = false
        });
    }

    private void RecordHealth(IslandModuleId moduleId, bool healthy, string note)
    {
        _moduleHealth.RemoveAll(h => h.ModuleId == moduleId);
        _moduleHealth.Add(new ModuleHealthInfo(moduleId, moduleId.ToString(), true, healthy, note));
    }

    private static string GetDefaultModuleStatusNote(IslandModuleId moduleId) => moduleId switch
    {
        IslandModuleId.FileTransferProgress or IslandModuleId.AppInstallProgress => "Universal Activity Engine + Named Pipe IPC",
        IslandModuleId.TemperatureMonitor => "ACPI PDH probe (firmware-dependent)",
        IslandModuleId.GpuMonitor => "Persistent PDH GPU Engine counter",
        _ => "Ready"
    };

    private static bool DetectPackageIdentity()
    {
        try
        {
            _ = Windows.ApplicationModel.Package.Current.Id;
            return true;
        }
        catch
        {
            return false;
        }
    }

    public void RefreshDisplayLayout()
    {
        _islandWindow?.DispatcherQueue.TryEnqueue(() => _islandWindow.RefreshDisplayLayout());
    }

    public void Dispose()
    {
        if (_islandWindow is not null)
        {
            _islandWindow.AllowShutdownClose();
            _islandWindow.Close();
        }

        _ipcListener.Dispose();
        _osdMonitor.Dispose();
        _dropZoneService.Dispose();
        _timerEngine.Dispose();
        _mediaProvider.Dispose();
        _audioMeter.Dispose();
        _privacyMonitor.Dispose();
        _sharedMonitor.Dispose();
        _clipboardMonitor.Dispose();
        _downloadWatcher.Dispose();
        _activityEngine.Dispose();
    }
}
