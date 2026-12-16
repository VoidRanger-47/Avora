using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Platform.Clipboard;

public sealed class ClipboardMonitorService : IClipboardMonitorService
{
    private const int MaxEntries = 15;
    private readonly List<ClipboardHistoryEntry> _entries = [];
    private readonly object _sync = new();
    private bool _started;

    public bool IsPaused { get; set; }

    public IReadOnlyList<ClipboardHistoryEntry> History
    {
        get
        {
            lock (_sync)
            {
                return _entries.ToList();
            }
        }
    }

    public event EventHandler? HistoryChanged;

    public void Start()
    {
        if (_started)
        {
            return;
        }

        _started = true;
        try
        {
            Windows.ApplicationModel.DataTransfer.Clipboard.ContentChanged += OnClipboardContentChanged;
        }
        catch
        {
            // Can fail if called off STA thread; App.UI captures via TryReadFromClipboardAsync on DispatcherQueue.
        }
    }

    private async void OnClipboardContentChanged(object? sender, object e)
    {
        if (IsPaused)
        {
            return;
        }

        try
        {
            var data = Windows.ApplicationModel.DataTransfer.Clipboard.GetContent();
            if (data.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.Text))
            {
                var text = await data.GetTextAsync();
                RecordTextSnippet(text);
            }
        }
        catch
        {
            // Clipboard may be transiently locked by another app.
        }
    }

    public void RecordTextSnippet(string text)
    {
        if (IsPaused || string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        var trimmed = text.Trim();
        var preview = trimmed.Replace('\r', ' ').Replace('\n', ' ');
        if (preview.Length > 64)
        {
            preview = preview[..61] + "...";
        }

        lock (_sync)
        {
            if (_entries.FirstOrDefault()?.FullText == trimmed)
            {
                return;
            }

            _entries.RemoveAll(e => e.FullText == trimmed);
            _entries.Insert(0, new ClipboardHistoryEntry(
                Guid.NewGuid().ToString("N")[..8],
                preview,
                trimmed,
                DateTimeOffset.UtcNow));

            if (_entries.Count > MaxEntries)
            {
                _entries.RemoveRange(MaxEntries, _entries.Count - MaxEntries);
            }
        }

        HistoryChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ClearHistory()
    {
        lock (_sync)
        {
            _entries.Clear();
        }

        HistoryChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        if (_started)
        {
            try
            {
                Windows.ApplicationModel.DataTransfer.Clipboard.ContentChanged -= OnClipboardContentChanged;
            }
            catch { }
        }
    }
}
