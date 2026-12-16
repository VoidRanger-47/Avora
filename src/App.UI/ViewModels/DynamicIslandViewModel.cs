using System.Collections.ObjectModel;
using System.Text.Json;
using WinPersonalization.App.Services;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.App.ViewModels;

public sealed class DynamicIslandViewModel : ObservableBase
{
    private static readonly JsonSerializerOptions PrettyJson = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly DynamicIslandService _islandService;
    private readonly IDeveloperActivityBridge _developerBridge;
    private readonly IDynamicIslandPresetStorage _storage;
    private readonly ISettingsStore _settingsStore;

    private DynamicIslandPreset _previewPreset = new();
    private DynamicIslandConfig _effectiveConfig = new();
    private bool _isLiveIslandVisible;
    private bool _previewExpanded;
    private string _statusMessage = string.Empty;
    private string _developerJsonInput = """
        {
          "schemaVersion": "1.0.0",
          "publisherId": "com.demo.packager",
          "publisherName": "Package Client",
          "activityId": "dl-01",
          "kind": "Download",
          "priority": "BackgroundProgress",
          "title": "Downloading Asset Pack",
          "subtitle": "118 MB of 240 MB • 14.2 MB/s",
          "accentHex": "#A55704",
          "progress": 0.49,
          "durationSeconds": 12
        }
        """;

    public DynamicIslandViewModel(
        DynamicIslandService islandService,
        IDeveloperActivityBridge developerBridge,
        IDynamicIslandPresetStorage storage,
        ISettingsStore settingsStore)
    {
        _islandService = islandService;
        _developerBridge = developerBridge;
        _storage = storage;
        _settingsStore = settingsStore;
    }

    public ObservableCollection<DynamicIslandPreset> Presets { get; } = [];
    public ObservableCollection<IslandModulePreference> Modules { get; } = [];
    public ObservableCollection<ModuleHealthInfo> ModuleHealthList { get; } = [];
    public ObservableCollection<CustomShortcutItem> Shortcuts { get; } = [];
    public ObservableCollection<string> MonitorLabels { get; } = [];

    public DynamicIslandPreset PreviewPreset
    {
        get => _previewPreset;
        private set => SetProperty(ref _previewPreset, value);
    }

    public DynamicIslandConfig EffectiveConfig
    {
        get => _effectiveConfig;
        private set => SetProperty(ref _effectiveConfig, value);
    }

    public bool IsLiveIslandVisible
    {
        get => _isLiveIslandVisible;
        private set => SetProperty(ref _isLiveIslandVisible, value);
    }

    public bool PreviewExpanded
    {
        get => _previewExpanded;
        set => SetProperty(ref _previewExpanded, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public string DeveloperJsonInput
    {
        get => _developerJsonInput;
        set => SetProperty(ref _developerJsonInput, value);
    }

    public async Task LoadAsync()
    {
        var presets = await _islandService.GetPresetsAsync();
        Presets.Clear();
        foreach (var preset in presets)
        {
            Presets.Add(preset);
        }

        MonitorLabels.Clear();
        foreach (var label in _islandService.GetMonitorLabels())
        {
            MonitorLabels.Add(label);
        }

        await RefreshShortcutsAsync();
        SyncFromService();
    }

    public async Task RefreshShortcutsAsync()
    {
        var items = await _storage.GetCustomShortcutsAsync();
        Shortcuts.Clear();
        foreach (var sc in items)
        {
            Shortcuts.Add(sc);
        }
    }

    public async Task SetLiveVisibleAsync(bool visible)
    {
        await _islandService.SetIslandVisibleAsync(visible);
        IsLiveIslandVisible = _islandService.IsIslandVisible;
        StatusMessage = visible ? "Floating Dynamic Island enabled on desktop." : "Floating Dynamic Island hidden.";
    }

    public void ToggleLiveExpanded()
    {
        if (!_islandService.IsIslandVisible)
        {
            StatusMessage = "Show the floating Dynamic Island first to toggle live desktop expansion.";
            return;
        }

        _islandService.ToggleExpanded();
    }

    public void SelectPreset(DynamicIslandPreset preset)
    {
        _islandService.LoadPresetIntoPreview(preset);
        SyncFromService();
        StatusMessage = $"Loaded preset '{preset.Name}' into Studio.";
    }

    public void UpdateConfig(Action<DynamicIslandConfig> mutator)
    {
        _islandService.UpdatePreviewConfig(mutator);
        SyncFromService();
    }

    public async Task SavePresetCopyAsync(string? customName = null)
    {
        var copy = _islandService.PreviewPreset.Clone();
        copy.Id = $"island-{Guid.NewGuid().ToString("N")[..8]}";
        copy.Name = string.IsNullOrWhiteSpace(customName)
            ? (copy.Name.EndsWith("(Custom)", StringComparison.Ordinal) ? copy.Name : $"{copy.Name} (Custom)")
            : customName.Trim();
        copy.Author = "Local User";
        copy.IsBuiltIn = false;

        await _islandService.ApplyAndSavePresetAsync(copy);
        await LoadAsync();
        StatusMessage = $"Saved and applied preset '{copy.Name}'.";
    }

    public async Task ApplyCurrentPresetAsync()
    {
        await _islandService.ApplyAndSavePresetAsync(_islandService.PreviewPreset.Clone());
        SyncFromService();
        StatusMessage = $"Applied preset '{PreviewPreset.Name}' as active.";
    }

    public async Task ExportPresetJsonAsync()
    {
        var baseDir = _settingsStore.SettingsDirectoryPath;
        var exportDir = Path.Combine(baseDir, "island-presets");
        Directory.CreateDirectory(exportDir);
        var path = Path.Combine(exportDir, $"{PreviewPreset.Id}-{DateTime.Now:yyyyMMdd-HHmmss}.json");
        await File.WriteAllTextAsync(path, JsonSerializer.Serialize(PreviewPreset, PrettyJson));
        StatusMessage = $"Exported preset JSON to {path}";
    }

    public async Task AddShortcutAsync(string label, string target)
    {
        if (string.IsNullOrWhiteSpace(label) || string.IsNullOrWhiteSpace(target))
        {
            StatusMessage = "Shortcut label and target are required.";
            return;
        }

        await _storage.SaveCustomShortcutAsync(new CustomShortcutItem
        {
            Label = label.Trim(),
            Target = target.Trim(),
            IconGlyph = "\uE71B"
        });
        await RefreshShortcutsAsync();
        StatusMessage = $"Saved shortcut '{label.Trim()}'.";
    }

    public async Task DeleteShortcutAsync(string shortcutId)
    {
        if (await _storage.DeleteCustomShortcutAsync(shortcutId))
        {
            await RefreshShortcutsAsync();
            StatusMessage = "Deleted custom shortcut.";
        }
    }

    public void SubmitDeveloperJson(string json)
    {
        var (accepted, message) = _developerBridge.SubmitExternalActivityJson(json);
        StatusMessage = message;
        if (accepted && !_islandService.IsIslandVisible)
        {
            StatusMessage += " (Toggle 'Show Floating Island' above to view it live on desktop.)";
        }
    }

    public void PublishPresetSampleActivity(ActivityKind kind)
    {
        var payload = kind switch
        {
            ActivityKind.Download => new DeveloperActivityPayload
            {
                PublisherId = "com.sample.browser",
                PublisherName = "Browser",
                ActivityId = "dl-sample",
                Kind = ActivityKind.Download,
                Priority = ActivityPriority.BackgroundProgress,
                Title = "Downloading WindowsThemePack.zip",
                Subtitle = "64 MB of 96 MB • 18.5 MB/s",
                Progress = 0.67,
                DurationSeconds = 12
            },
            ActivityKind.FileTransfer => new DeveloperActivityPayload
            {
                PublisherId = "com.sample.files",
                PublisherName = "File Transfer",
                ActivityId = "xfer-sample",
                Kind = ActivityKind.FileTransfer,
                Priority = ActivityPriority.BackgroundProgress,
                Title = "Copying Project Assets",
                Subtitle = "142 of 180 files • NVMe Drive",
                Progress = 0.79,
                DurationSeconds = 10
            },
            ActivityKind.Installation => new DeveloperActivityPayload
            {
                PublisherId = "com.sample.installer",
                PublisherName = "Installer",
                ActivityId = "inst-sample",
                Kind = ActivityKind.Installation,
                Priority = ActivityPriority.High,
                Title = "Installing Runtime Update",
                Subtitle = "Verifying package signature...",
                IsIndeterminate = true,
                DurationSeconds = 10
            },
            _ => new DeveloperActivityPayload
            {
                PublisherId = "com.sample.notifier",
                PublisherName = "Workspace",
                ActivityId = $"notif-{DateTime.UtcNow.Ticks % 1000}",
                Kind = ActivityKind.Notification,
                Priority = ActivityPriority.High,
                Title = "Build Pipeline Succeeded",
                Subtitle = "All 14 checks passed cleanly",
                DurationSeconds = 8
            }
        };

        var (_, msg) = _developerBridge.SubmitExternalActivity(payload);
        StatusMessage = msg;
    }

    public void SyncFromService()
    {
        PreviewPreset = _islandService.PreviewPreset.Clone();
        EffectiveConfig = _islandService.GetEffectiveConfig();
        IsLiveIslandVisible = _islandService.IsIslandVisible;

        Modules.Clear();
        foreach (var mod in PreviewPreset.Config.Modules)
        {
            Modules.Add(mod);
        }

        ModuleHealthList.Clear();
        foreach (var h in _islandService.GetModuleHealth())
        {
            ModuleHealthList.Add(h);
        }
    }
}
