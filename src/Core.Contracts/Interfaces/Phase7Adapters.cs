using WinPersonalization.Core.Models;

namespace WinPersonalization.Core.Interfaces;

/// <summary>
/// Testable platform abstraction for user-scoped HKCU Windows personalization and Win32 broadcasts.
/// </summary>
public interface IWindowsOsApplyAdapter
{
    WindowsOsRollbackState ReadCurrentOsState();
    void SetPersonalizeTheme(bool appsUseLightTheme, bool systemUsesLightTheme);
    void SetCursorScheme(string schemeName, IReadOnlyDictionary<string, string>? exactCursorMap = null);
    void RestoreWallpaperState(string? wallpaperPath, string wallpaperStyle, string tileWallpaper);
    bool ReadStartupRunEntry(string valueName);
    bool WriteStartupRunEntry(string valueName, string? commandLine);
    IReadOnlyList<string> GetAvailableCursorSchemes();
}

/// <summary>
/// Safe, snapshot-backed Windows OS personalization applier & rollback orchestrator.
/// </summary>
public interface IWindowsPersonalizationService
{
    Task<WindowsOsRollbackState> CaptureSnapshotAsync(string reason, CancellationToken cancellationToken = default);
    Task<WindowsPersonalizationApplyResult> ApplyThemeToWindowsAsync(ThemeManifest theme, WindowsApplyOptions options, CancellationToken cancellationToken = default);
    Task<WindowsPersonalizationApplyResult> RollbackLastSnapshotAsync(CancellationToken cancellationToken = default);
    Task<WindowsPersonalizationApplyResult> RestoreWindowsDefaultsAsync(CancellationToken cancellationToken = default);
    IReadOnlyList<string> GetAvailableCursorSchemes();
    bool IsStartupEnabled();
    bool SetStartupEnabled(bool enabled, string executablePath, string launchArguments = "--show-island");
}

/// <summary>
/// Optional Windows notification feed adapter (requires MSIX Sparse Package identity for UserNotificationListener).
/// </summary>
public interface IOsNotificationFeedProvider : IDisposable
{
    bool HasPackageIdentity { get; }
    string AccessStatus { get; }
    event EventHandler<IslandActivity>? NotificationReceived;
    Task<bool> StartAsync(CancellationToken cancellationToken = default);
    void Stop();
}

/// <summary>
/// Optional out-of-process DXGI/ETW (PresentMon) FPS provider; never injects into games.
/// </summary>
public interface IFpsTelemetryProvider : IDisposable
{
    bool IsAvailable { get; }
    string CapabilityNote { get; }
    void ConfigureTelemetrySource(string? sourcePathOrPipe);
    FpsTelemetryReading? TrySampleForProcess(int processId, string? processName = null);
    bool TryParsePresentMonCsvLine(string headerCsvLine, string dataCsvLine, out FpsTelemetryReading? reading);
}

/// <summary>
/// Opt-in local LAN companion receiver with HMAC-SHA256 challenge-response authentication
/// bound to PairedDeviceManager fingerprints and explicit per-device permissions.
/// </summary>
public interface ILanCompanionTransport : IDisposable
{
    LanCompanionStatus Status { get; }
    event EventHandler<LanCompanionStatus>? StatusChanged;
    Task StartAsync(int port = 45843, bool localhostOnly = false, CancellationToken cancellationToken = default);
    Task StopAsync();
}

/// <summary>
/// Offline-first release manifest evaluator and SHA-256 package verifier.
/// </summary>
public interface ILocalUpdateService
{
    Task<string> ComputeFileSha256Async(string filePath, CancellationToken cancellationToken = default);
    Task<UpdateCheckResult> EvaluateLocalManifestAsync(string manifestJson, string? packageFilePath = null, CancellationToken cancellationToken = default);
}

/// <summary>
/// System-wide Win32 RegisterHotKey dispatcher (Alt+Space command palette, Ctrl+Alt+I island).
/// </summary>
public interface IGlobalHotkeyService : IDisposable
{
    IReadOnlyList<GlobalHotkeyBinding> Bindings { get; }
    event EventHandler<HotkeyAction>? HotkeyPressed;
    void AttachWindow(IntPtr hwnd);
    bool RegisterDefaultHotkeys();
    void UnregisterAll();
}
