using WinPersonalization.Core.Models;

namespace WinPersonalization.Core.Interfaces;

// ─── Phase 2 Interfaces ─────────────────────────────────────────────────────────────────────

public interface ICommandPaletteService
{
    IReadOnlyList<CommandPaletteEntry> Search(string query, int limit = 25);
    IReadOnlyList<string> RecentQueries { get; }
    Task<(bool Success, string Message)> ExecuteCommandAsync(CommandPaletteEntry entry, CancellationToken cancellationToken = default);
}

public interface IQuickNotesService
{
    IReadOnlyList<QuickNoteItem> Notes { get; }
    event EventHandler? NotesChanged;
    Task LoadAsync(CancellationToken cancellationToken = default);
    Task<QuickNoteItem> SaveNoteAsync(QuickNoteItem note, CancellationToken cancellationToken = default);
    Task<bool> DeleteNoteAsync(string noteId, CancellationToken cancellationToken = default);
    IReadOnlyList<QuickNoteItem> Search(string query);
}

public interface IWorkspaceManager
{
    IReadOnlyList<WorkspaceDefinition> Workspaces { get; }
    Task LoadAsync(CancellationToken cancellationToken = default);
    Task SaveWorkspaceAsync(WorkspaceDefinition workspace, CancellationToken cancellationToken = default);
    Task<bool> DeleteWorkspaceAsync(string workspaceId, CancellationToken cancellationToken = default);
    Task<(bool Success, string Summary)> ActivateWorkspaceAsync(string workspaceId, CancellationToken cancellationToken = default);
}

public interface IAppDockService
{
    DockConfiguration Config { get; }
    event EventHandler? ConfigChanged;
    Task LoadAsync(CancellationToken cancellationToken = default);
    Task UpdateConfigAsync(Action<DockConfiguration> mutator, CancellationToken cancellationToken = default);
}

// ─── Phase 3 Interfaces ─────────────────────────────────────────────────────────────────────

public interface IDynamicThemeScheduler
{
    IReadOnlyList<DynamicThemeRule> Rules { get; }
    Task LoadAsync(CancellationToken cancellationToken = default);
    Task SaveRuleAsync(DynamicThemeRule rule, CancellationToken cancellationToken = default);
    Task<bool> DeleteRuleAsync(string ruleId, CancellationToken cancellationToken = default);
    string? EvaluateRecommendedThemeId(DateTimeOffset nowLocal, bool isBatterySaverOn);
}

public interface IThemeArchiveService
{
    string ExportThemeJson(ThemeManifest theme);
    (bool Success, ThemeManifest? Theme, string Message) ImportThemeJson(string json);
}

public interface IWidgetHostManager
{
    IReadOnlyList<DesktopWidgetConfig> Widgets { get; }
    event EventHandler? WidgetsChanged;
    Task LoadAsync(CancellationToken cancellationToken = default);
    Task SaveWidgetAsync(DesktopWidgetConfig widget, CancellationToken cancellationToken = default);
    Task<bool> DeleteWidgetAsync(string widgetId, CancellationToken cancellationToken = default);
}

// ─── Phase 4 Interfaces ─────────────────────────────────────────────────────────────────────

public interface IDesktopModeEngine
{
    IReadOnlyList<DesktopModeProfile> Modes { get; }
    DesktopModeProfile? ActiveMode { get; }
    event EventHandler<DesktopModeProfile?>? ActiveModeChanged;
    Task LoadAsync(CancellationToken cancellationToken = default);
    Task SaveModeAsync(DesktopModeProfile mode, CancellationToken cancellationToken = default);
    Task<bool> DeleteModeAsync(string modeId, CancellationToken cancellationToken = default);
    Task<(bool Success, string Message)> ActivateModeAsync(string modeId, CancellationToken cancellationToken = default);
    DesktopModeProfile? EvaluateAutomaticMode(string? foregroundProcessName, DateTimeOffset nowLocal);
}

public interface IWindowLayoutManager
{
    IReadOnlyList<WindowLayoutPreset> Presets { get; }
    Task LoadAsync(CancellationToken cancellationToken = default);
    Task SavePresetAsync(WindowLayoutPreset preset, CancellationToken cancellationToken = default);
    Task<bool> DeletePresetAsync(string presetId, CancellationToken cancellationToken = default);
    Task<(int RepositionedCount, string Message)> ApplyLayoutAsync(string presetId, CancellationToken cancellationToken = default);
}

public interface IDesktopSnapshotService
{
    Task<IReadOnlyList<DesktopSnapshotBundle>> GetSnapshotsAsync(CancellationToken cancellationToken = default);
    Task<DesktopSnapshotBundle> CreateSnapshotAsync(string name, CancellationToken cancellationToken = default);
    Task<(bool Success, string Message)> RestoreSnapshotAsync(string snapshotId, CancellationToken cancellationToken = default);
}

// ─── Phase 5 Interfaces ─────────────────────────────────────────────────────────────────────

public interface IGameDetectionService
{
    IReadOnlyList<GameProfile> Profiles { get; }
    GameProfile? ActiveGame { get; }
    event EventHandler<GameProfile?>? ActiveGameChanged;
    Task LoadAsync(CancellationToken cancellationToken = default);
    Task SaveProfileAsync(GameProfile profile, CancellationToken cancellationToken = default);
    Task<bool> DeleteProfileAsync(string profileId, CancellationToken cancellationToken = default);
    GameProfile? EvaluateForegroundProcess(string? processName);
}

public interface IDeveloperCompanionService
{
    IReadOnlyList<DeveloperAgentSession> ActiveSessions { get; }
    event EventHandler? SessionsChanged;
    void TrackAgentActivity(string agentName, string repositoryName, string statusText, ActivityLifecycleState state);
}

// ─── Phase 6 Interfaces ─────────────────────────────────────────────────────────────────────

public interface IPairedDeviceManager
{
    IReadOnlyList<PairedDeviceDescriptor> Devices { get; }
    event EventHandler? DevicesChanged;
    Task LoadAsync(CancellationToken cancellationToken = default);
    Task<PairedDeviceDescriptor> PairLocalDeviceAsync(string deviceName, string platform, string localEndpoint, CancellationToken cancellationToken = default);
    Task UpdatePermissionsAsync(string deviceId, bool allowClipboard, bool allowFiles, bool allowNotifications, CancellationToken cancellationToken = default);
    Task UpdateConnectionStateAsync(string deviceId, bool isConnected, int? batteryPercent, CancellationToken cancellationToken = default);
    Task<bool> RevokeDeviceAsync(string deviceId, CancellationToken cancellationToken = default);
}

public interface ISmartDeviceHub
{
    IReadOnlyList<SmartHomeDeviceItem> Devices { get; }
    Task LoadAsync(CancellationToken cancellationToken = default);
    Task SaveDeviceAsync(SmartHomeDeviceItem device, CancellationToken cancellationToken = default);
    Task<bool> DeleteDeviceAsync(string deviceId, CancellationToken cancellationToken = default);
}

public interface ILocalPluginManager
{
    IReadOnlyList<PluginPackageManifest> InstalledPlugins { get; }
    Task LoadAsync(CancellationToken cancellationToken = default);
    (bool IsValid, string Message) ValidateManifest(PluginPackageManifest manifest);
    Task<(bool Success, string Message)> InstallLocalManifestAsync(string jsonManifest, CancellationToken cancellationToken = default);
    Task SetPluginEnabledAsync(string pluginId, bool enabled, CancellationToken cancellationToken = default);
    Task<bool> UninstallPluginAsync(string pluginId, CancellationToken cancellationToken = default);
}
