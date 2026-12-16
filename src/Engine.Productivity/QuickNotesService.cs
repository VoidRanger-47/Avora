using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Productivity;

public sealed class QuickNotesService : IQuickNotesService
{
    private readonly ProductivityStorage _storage;
    private readonly IDiagnosticLogger? _logger;
    private readonly SemaphoreSlim _mutationGate = new(1, 1);
    private readonly object _sync = new();
    private List<QuickNoteItem> _notes = [];

    public QuickNotesService(ProductivityStorage storage, IDiagnosticLogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(storage);
        _storage = storage;
        _logger = logger;
    }

    public IReadOnlyList<QuickNoteItem> Notes
    {
        get
        {
            lock (_sync)
            {
                return _notes.Select(CloneNote).ToList();
            }
        }
    }

    public event EventHandler? NotesChanged;

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        await _mutationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var loaded = await _storage.LoadNotesAsync(cancellationToken).ConfigureAwait(false);
            var normalized = SortNotes(loaded.Select(NormalizeNote));
            lock (_sync)
            {
                _notes = normalized;
            }

            _logger?.Info(nameof(QuickNotesService), $"Loaded {normalized.Count} quick note(s).");
        }
        finally
        {
            _mutationGate.Release();
        }

        NotesChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task<QuickNoteItem> SaveNoteAsync(QuickNoteItem note, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(note);

        QuickNoteItem savedCopy;
        await _mutationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            savedCopy = NormalizeNote(CloneNote(note));
            savedCopy.UpdatedUtc = DateTimeOffset.UtcNow;

            List<QuickNoteItem> snapshotToPersist;
            lock (_sync)
            {
                var updated = _notes.ToList();
                var idx = updated.FindIndex(n => string.Equals(n.Id, savedCopy.Id, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0)
                {
                    updated[idx] = savedCopy;
                }
                else
                {
                    updated.Add(savedCopy);
                }

                _notes = SortNotes(updated);
                snapshotToPersist = _notes.Select(CloneNote).ToList();
            }

            await _storage.SaveNotesAsync(snapshotToPersist, cancellationToken).ConfigureAwait(false);
            _logger?.Info(nameof(QuickNotesService), $"Saved quick note '{savedCopy.Title}' ({savedCopy.Id}).");
        }
        finally
        {
            _mutationGate.Release();
        }

        NotesChanged?.Invoke(this, EventArgs.Empty);
        return CloneNote(savedCopy);
    }

    public async Task<bool> DeleteNoteAsync(string noteId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(noteId))
        {
            return false;
        }

        var removed = false;
        await _mutationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            List<QuickNoteItem>? snapshotToPersist = null;
            lock (_sync)
            {
                var countBefore = _notes.Count;
                var updated = _notes
                    .Where(n => !string.Equals(n.Id, noteId.Trim(), StringComparison.OrdinalIgnoreCase))
                    .ToList();
                removed = updated.Count < countBefore;
                if (removed)
                {
                    _notes = updated;
                    snapshotToPersist = _notes.Select(CloneNote).ToList();
                }
            }

            if (snapshotToPersist is not null)
            {
                await _storage.SaveNotesAsync(snapshotToPersist, cancellationToken).ConfigureAwait(false);
                _logger?.Info(nameof(QuickNotesService), $"Deleted quick note '{noteId}'.");
            }
        }
        finally
        {
            _mutationGate.Release();
        }

        if (removed)
        {
            NotesChanged?.Invoke(this, EventArgs.Empty);
        }

        return removed;
    }

    public IReadOnlyList<QuickNoteItem> Search(string query)
    {
        List<QuickNoteItem> snapshot;
        lock (_sync)
        {
            snapshot = _notes.Select(CloneNote).ToList();
        }

        if (string.IsNullOrWhiteSpace(query))
        {
            return snapshot;
        }

        var tokens = query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return snapshot
            .Where(n => tokens.All(token =>
                n.Title.Contains(token, StringComparison.OrdinalIgnoreCase) ||
                n.Content.Contains(token, StringComparison.OrdinalIgnoreCase) ||
                n.Category.Contains(token, StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(n => n.IsPinned)
            .ThenByDescending(n => n.Title.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(n => n.UpdatedUtc)
            .ToList();
    }

    private static List<QuickNoteItem> SortNotes(IEnumerable<QuickNoteItem> items) =>
        items.OrderByDescending(n => n.IsPinned)
             .ThenByDescending(n => n.UpdatedUtc)
             .ToList();

    private static QuickNoteItem NormalizeNote(QuickNoteItem note)
    {
        if (string.IsNullOrWhiteSpace(note.Id))
        {
            note.Id = Guid.NewGuid().ToString("N")[..10];
        }

        note.Content ??= string.Empty;
        if (string.IsNullOrWhiteSpace(note.Title))
        {
            var firstLine = note.Content
                .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .FirstOrDefault();
            note.Title = string.IsNullOrWhiteSpace(firstLine)
                ? "Quick Note"
                : (firstLine.Length > 42 ? firstLine[..39] + "..." : firstLine);
        }
        else
        {
            note.Title = note.Title.Trim();
        }

        note.Category = string.IsNullOrWhiteSpace(note.Category) ? "General" : note.Category.Trim();
        note.AccentHex = string.IsNullOrWhiteSpace(note.AccentHex) ? "#5E8BFF" : note.AccentHex.Trim();
        return note;
    }

    private static QuickNoteItem CloneNote(QuickNoteItem source) => new()
    {
        Id = source.Id,
        Title = source.Title,
        Content = source.Content,
        Category = source.Category,
        AccentHex = source.AccentHex,
        IsPinned = source.IsPinned,
        AlwaysOnTop = source.AlwaysOnTop,
        ReminderUtc = source.ReminderUtc,
        UpdatedUtc = source.UpdatedUtc
    };
}
