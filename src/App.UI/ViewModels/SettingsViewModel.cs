using System.Collections.ObjectModel;
using System.Diagnostics;
using WinPersonalization.App.Services;
using WinPersonalization.Core;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.App.ViewModels;

public sealed class SettingsViewModel : ObservableBase
{
    private readonly ISettingsStore _settingsStore;
    private readonly IThemeStorage _themeStorage;
    private readonly IThemeEngine _themeEngine;
    private readonly IWindowsIntegrationLayer _windowsIntegration;
    private readonly IAppAppearanceService _appearanceService;
    private readonly IUniversalActivityEngine _activityEngine;
    private readonly ISharedSystemMonitorService _sharedMonitor;
    private readonly IDiagnosticLogger _logger;

    private AppSettings _settings = new();
    private WindowsEnvironmentSnapshot? _environment;
    private string _databaseDiagnostics = "Loading...";
    private string _memoryDiagnostics = "Measuring...";
    private string _statusMessage = string.Empty;
    private bool _isLoading;

    public SettingsViewModel(
        ISettingsStore settingsStore,
        IThemeStorage themeStorage,
        IThemeEngine themeEngine,
        IWindowsIntegrationLayer windowsIntegration,
        IAppAppearanceService appearanceService,
        IUniversalActivityEngine activityEngine,
        ISharedSystemMonitorService sharedMonitor,
        IDiagnosticLogger logger)
    {
        _settingsStore = settingsStore;
        _themeStorage = themeStorage;
        _themeEngine = themeEngine;
        _windowsIntegration = windowsIntegration;
        _appearanceService = appearanceService;
        _activityEngine = activityEngine;
        _sharedMonitor = sharedMonitor;
        _logger = logger;
    }

    public ObservableCollection<ThemeManifest> AvailableThemes { get; } = [];
    public ObservableCollection<CapabilityDescriptor> IntegrationCapabilities { get; } = [];

    public AppSettings Settings
    {
        get => _settings;
        private set => SetProperty(ref _settings, value);
    }

    public WindowsEnvironmentSnapshot? Environment
    {
        get => _environment;
        private set => SetProperty(ref _environment, value);
    }

    public string ConfigDirectoryPath => _settingsStore.SettingsDirectoryPath;
    public string ConfigFilePath => _settingsStore.SettingsFilePath;
    public string LogDirectoryPath => _logger.LogDirectoryPath;
    public string AppDisplayName => AppMetadata.ApplicationDisplayName;
    public string PlaceholderNotice => AppMetadata.PlaceholderNotice;
    public string AppVersion => AppMetadata.AppVersion;

    public string DatabaseDiagnostics
    {
        get => _databaseDiagnostics;
        private set => SetProperty(ref _databaseDiagnostics, value);
    }

    public string MemoryDiagnostics
    {
        get => _memoryDiagnostics;
        private set => SetProperty(ref _memoryDiagnostics, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public async Task LoadAsync()
    {
        _isLoading = true;
        try
        {
            Settings = await _settingsStore.LoadAsync();

            var themes = await _themeEngine.GetAllThemesAsync();
            AvailableThemes.Clear();
            foreach (var theme in themes)
            {
                AvailableThemes.Add(theme);
            }

            Environment = await _windowsIntegration.ReadEnvironmentAsync();
            IntegrationCapabilities.Clear();
            foreach (var cap in _windowsIntegration.GetWindowsCapabilitySupportMatrix(Environment))
            {
                IntegrationCapabilities.Add(cap);
            }

            await RefreshDiagnosticsAsync();
        }
        finally
        {
            _isLoading = false;
        }
    }

    public async Task SaveChangesAsync(bool reapplyAppearance = false)
    {
        if (_isLoading)
        {
            return;
        }

        await _settingsStore.SaveAsync(Settings);
        App.Services.DesktopShell?.RefreshShellPreferences(Settings);
        if (reapplyAppearance)
        {
            _appearanceService.ApplyAppearance(Settings.General.ApplicationTheme, Settings.General.WindowBackdrop);
        }

        StatusMessage = $"Saved settings at {DateTime.Now:HH:mm:ss}.";
    }

    public async Task RefreshDiagnosticsAsync()
    {
        var (themeCount, snapshotCount, schemaVersion) = await _themeStorage.GetDatabaseDiagnosticsAsync();
        DatabaseDiagnostics = $"Schema v{schemaVersion} • {themeCount} themes • {snapshotCount} rollback snapshots";

        using var process = Process.GetCurrentProcess();
        var workingSetMb = process.WorkingSet64 / (1024.0 * 1024.0);
        var managedMb = GC.GetTotalMemory(false) / (1024.0 * 1024.0);
        MemoryDiagnostics = $"Working Set: {workingSetMb:F1} MB • Managed Heap: {managedMb:F1} MB • Active Activities: {_activityEngine.ActiveActivities.Count} • Telemetry Subscribers: {_sharedMonitor.SubscriberCount}";
    }

    public async Task ExportConfigurationSnapshotAsync()
    {
        var backupDir = Path.Combine(ConfigDirectoryPath, "backups");
        var fileName = $"config-backup-{DateTime.Now:yyyyMMdd-HHmmss}.json";
        var targetPath = Path.Combine(backupDir, fileName);

        await _settingsStore.ExportConfigurationAsync(targetPath);
        Settings = await _settingsStore.LoadAsync();
        StatusMessage = $"Exported configuration snapshot to {targetPath}";
    }

    public async Task ResetSettingsToDefaultsAsync()
    {
        Settings = await _settingsStore.ResetToDefaultsAsync();
        _appearanceService.ApplyAppearance(Settings.General.ApplicationTheme, Settings.General.WindowBackdrop);
        StatusMessage = "Settings reset to factory defaults.";
    }

    public bool ApplyStartupRegistration(bool enabled, bool highPriority = false)
    {
        var personalization = App.Services.ResolvePhaseService<IWindowsPersonalizationService>();
        if (personalization is null)
        {
            StatusMessage = "Windows personalization service unavailable.";
            return false;
        }

        var exePath = System.Environment.ProcessPath ?? string.Empty;
        var args = highPriority ? "--show-island --high-priority" : "--show-island";
        var ok = personalization.SetStartupEnabled(enabled, exePath, args);
        var priorityApplied = ApplyProcessPriority(highPriority);

        if (!ok)
        {
            StatusMessage = "Could not update HKCU startup Run entry.";
            return false;
        }

        if (enabled)
        {
            StatusMessage = highPriority
                ? (priorityApplied
                    ? "Registered startup with High process priority (--show-island --high-priority)."
                    : "Registered startup (--high-priority); OS kept current priority class.")
                : "Registered Windows startup Run entry (--show-island).";
        }
        else
        {
            StatusMessage = "Cleared Windows startup Run entry.";
        }

        return true;
    }

    public bool ApplyProcessPriority(bool highPriority)
    {
        try
        {
            var process = System.Diagnostics.Process.GetCurrentProcess();
            var target = highPriority
                ? System.Diagnostics.ProcessPriorityClass.High
                : System.Diagnostics.ProcessPriorityClass.Normal;
            if (process.PriorityClass != target)
            {
                process.PriorityClass = target;
            }
            StatusMessage = highPriority
                ? "Process priority set to High."
                : "Process priority restored to Normal.";
            return true;
        }
        catch
        {
            StatusMessage = "Could not change process priority.";
            return false;
        }
    }

    public async Task RollbackLastOsSnapshotAsync()
    {
        var personalization = App.Services.ResolvePhaseService<IWindowsPersonalizationService>();
        if (personalization is null)
        {
            StatusMessage = "Windows personalization service unavailable.";
            return;
        }

        var res = await personalization.RollbackLastSnapshotAsync();
        StatusMessage = res.Summary;
    }

    public async Task RestoreWindowsDefaultsAsync()
    {
        var personalization = App.Services.ResolvePhaseService<IWindowsPersonalizationService>();
        if (personalization is null)
        {
            StatusMessage = "Windows personalization service unavailable.";
            return;
        }

        var res = await personalization.RestoreWindowsDefaultsAsync();
        StatusMessage = res.Summary;
    }

    public void OpenDataFolderInExplorer()
    {
        Directory.CreateDirectory(ConfigDirectoryPath);
        Process.Start(new ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = $"\"{ConfigDirectoryPath}\"",
            UseShellExecute = true
        });
    }
}
