using WinPersonalization.Core.Models;

namespace WinPersonalization.Engine;

/// <summary>
/// Bounded undo/redo stack for live Theme Studio preview edits.
/// </summary>
public sealed class PreviewHistoryStack
{
    private readonly int _maxDepth;
    private readonly Stack<ThemeManifest> _undoStack = new();
    private readonly Stack<ThemeManifest> _redoStack = new();

    public PreviewHistoryStack(int maxDepth = 50)
    {
        _maxDepth = Math.Clamp(maxDepth, 5, 200);
    }

    public bool CanUndo => _undoStack.Count > 0;
    public bool CanRedo => _redoStack.Count > 0;

    public void PushUndoState(ThemeManifest snapshot)
    {
        _undoStack.Push(snapshot.Clone());
        _redoStack.Clear();

        if (_undoStack.Count > _maxDepth)
        {
            var trimmed = _undoStack.Take(_maxDepth).Reverse().ToList();
            _undoStack.Clear();
            foreach (var item in trimmed)
            {
                _undoStack.Push(item);
            }
        }
    }

    public ThemeManifest? Undo(ThemeManifest current)
    {
        if (_undoStack.Count == 0)
        {
            return null;
        }

        _redoStack.Push(current.Clone());
        return _undoStack.Pop();
    }

    public ThemeManifest? Redo(ThemeManifest current)
    {
        if (_redoStack.Count == 0)
        {
            return null;
        }

        _undoStack.Push(current.Clone());
        return _redoStack.Pop();
    }

    public void Clear()
    {
        _undoStack.Clear();
        _redoStack.Clear();
    }
}
