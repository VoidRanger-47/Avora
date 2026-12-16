using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.DynamicIsland;

/// <summary>
/// Manages temporary dropped files/folders in Dynamic Island with configurable auto-expiration.
/// </summary>
public sealed class FileDropZoneService : IFileDropZoneService
{
    private readonly object _sync = new();
    private readonly List<DropZoneFileItem> _items = [];
    private readonly Timer _expiryTimer;
    private int _expirationMinutes = 30;

    public FileDropZoneService()
    {
        _expiryTimer = new Timer(_ => PurgeExpired(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    public int ExpirationMinutes
    {
        get { lock (_sync) { return _expirationMinutes; } }
        set { lock (_sync) { _expirationMinutes = Math.Clamp(value, 1, 1440); } }
    }

    public IReadOnlyList<DropZoneFileItem> Items
    {
        get { lock (_sync) { return _items.ToList(); } }
    }

    public event EventHandler? ItemsChanged;

    public void AddPaths(IEnumerable<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var changed = false;

        lock (_sync)
        {
            var expiresAt = DateTimeOffset.UtcNow.AddMinutes(_expirationMinutes);
            foreach (var raw in paths)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                var fullPath = Path.GetFullPath(raw.Trim());
                var isDir = Directory.Exists(fullPath);
                var isFile = !isDir && File.Exists(fullPath);
                if (!isDir && !isFile) continue;

                _items.RemoveAll(i => string.Equals(i.FullPath, fullPath, StringComparison.OrdinalIgnoreCase));

                long size = 0;
                if (isFile)
                {
                    try { size = new FileInfo(fullPath).Length; } catch { }
                }

                _items.Insert(0, new DropZoneFileItem
                {
                    FileName = Path.GetFileName(fullPath),
                    FullPath = fullPath,
                    IsDirectory = isDir,
                    SizeBytes = size,
                    AddedAtUtc = DateTimeOffset.UtcNow,
                    ExpiresAtUtc = expiresAt
                });
                changed = true;
            }

            if (_items.Count > 24)
            {
                _items.RemoveRange(24, _items.Count - 24);
            }

            RescheduleTimerLocked();
        }

        if (changed)
        {
            ItemsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void Remove(string itemId)
    {
        bool removed;
        lock (_sync)
        {
            removed = _items.RemoveAll(i => i.Id == itemId) > 0;
            if (removed) RescheduleTimerLocked();
        }

        if (removed)
        {
            ItemsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void Clear()
    {
        bool hadItems;
        lock (_sync)
        {
            hadItems = _items.Count > 0;
            _items.Clear();
            _expiryTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }

        if (hadItems)
        {
            ItemsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void PurgeExpired()
    {
        bool removed;
        lock (_sync)
        {
            var now = DateTimeOffset.UtcNow;
            removed = _items.RemoveAll(i => i.ExpiresAtUtc is not null && i.ExpiresAtUtc <= now) > 0;
            RescheduleTimerLocked();
        }

        if (removed)
        {
            ItemsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void RescheduleTimerLocked()
    {
        var next = _items
            .Where(i => i.ExpiresAtUtc is not null)
            .Select(i => i.ExpiresAtUtc!.Value)
            .OrderBy(t => t)
            .FirstOrDefault();

        if (next == default)
        {
            _expiryTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            return;
        }

        var delay = next - DateTimeOffset.UtcNow;
        if (delay < TimeSpan.FromSeconds(1)) delay = TimeSpan.FromSeconds(1);
        _expiryTimer.Change(delay, Timeout.InfiniteTimeSpan);
    }

    public void Dispose() => _expiryTimer.Dispose();
}
