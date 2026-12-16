using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Platform.Downloads;

/// <summary>
/// Event-driven FileSystemWatcher tracking active browser partial downloads (*.crdownload, *.part, *.opdownload).
/// Zero polling; emits updates only on filesystem events.
/// </summary>
public sealed class DownloadWatcherService : IDownloadWatcherService
{
    private static readonly HashSet<string> ActiveExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".crdownload",
        ".part",
        ".opdownload"
    };

    private readonly IDiagnosticLogger _logger;
    private FileSystemWatcher? _watcher;

    public DownloadWatcherService(IDiagnosticLogger logger)
    {
        _logger = logger;
    }

    public event EventHandler<IslandActivity>? DownloadDetected;
    public event EventHandler<string>? DownloadFinishedOrRemoved;

    public void Start()
    {
        if (_watcher is not null)
        {
            return;
        }

        var downloadsPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "Downloads");

        if (!Directory.Exists(downloadsPath))
        {
            return;
        }

        try
        {
            _watcher = new FileSystemWatcher(downloadsPath)
            {
                IncludeSubdirectories = false,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.LastWrite,
                EnableRaisingEvents = true
            };

            _watcher.Created += OnFileEvent;
            _watcher.Changed += OnFileEvent;
            _watcher.Renamed += OnRenamed;
            _watcher.Deleted += OnDeleted;
        }
        catch (Exception ex)
        {
            _logger.Warning(nameof(DownloadWatcherService), $"Could not watch Downloads folder: {ex.Message}");
        }
    }

    private void OnFileEvent(object sender, FileSystemEventArgs e)
    {
        if (!IsTrackedDownload(e.FullPath))
        {
            return;
        }

        long sizeBytes = 0;
        try { sizeBytes = new FileInfo(e.FullPath).Length; } catch { }

        var activity = new IslandActivity
        {
            Id = BuildActivityId(e.FullPath),
            GroupKey = "downloads",
            SourceApp = "Downloads",
            SourceModule = IslandModuleId.DownloadProgress,
            Kind = ActivityKind.Download,
            Priority = ActivityPriority.BackgroundProgress,
            Title = $"Downloading {Path.GetFileNameWithoutExtension(e.Name)}",
            Subtitle = $"{sizeBytes / (1024.0 * 1024.0):F1} MB received (browser partial file)",
            IconGlyph = "\uE896",
            IsIndeterminate = true,
            IsTransient = false
        };

        DownloadDetected?.Invoke(this, activity);
    }

    private void OnRenamed(object sender, RenamedEventArgs e)
    {
        if (IsTrackedDownload(e.OldFullPath) && !IsTrackedDownload(e.FullPath))
        {
            DownloadFinishedOrRemoved?.Invoke(this, BuildActivityId(e.OldFullPath));
        }
    }

    private void OnDeleted(object sender, FileSystemEventArgs e)
    {
        if (IsTrackedDownload(e.FullPath))
        {
            DownloadFinishedOrRemoved?.Invoke(this, BuildActivityId(e.FullPath));
        }
    }

    private static bool IsTrackedDownload(string path) =>
        ActiveExtensions.Contains(Path.GetExtension(path));

    private static string BuildActivityId(string fullPath) =>
        $"dl-{fullPath.GetHashCode(StringComparison.OrdinalIgnoreCase):X8}";

    public void Dispose()
    {
        if (_watcher is not null)
        {
            _watcher.EnableRaisingEvents = false;
            _watcher.Dispose();
            _watcher = null;
        }
    }
}
