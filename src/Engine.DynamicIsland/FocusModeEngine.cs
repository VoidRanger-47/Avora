using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.DynamicIsland;

public sealed class FocusModeEngine
{
    public const string FocusActivityId = "builtin-focus-mode";
    private readonly IActivityManager _activityManager;

    public FocusModeEngine(IActivityManager activityManager)
    {
        _activityManager = activityManager;
    }

    public bool IsActive => _activityManager.IsFocusModeActive;

    public void Toggle()
    {
        SetEnabled(!IsActive);
    }

    public void SetEnabled(bool enabled)
    {
        _activityManager.SetFocusMode(enabled);
        if (enabled)
        {
            _activityManager.PublishOrUpdate(new IslandActivity
            {
                Id = FocusActivityId,
                SourceApp = "Focus Mode",
                SourceModule = IslandModuleId.FocusMode,
                Kind = ActivityKind.Focus,
                Priority = ActivityPriority.High,
                Title = "Focus Mode Active",
                Subtitle = "Non-critical notifications muted",
                IconGlyph = "\uE708",
                IsTransient = false
            });
        }
        else
        {
            _activityManager.Dismiss(FocusActivityId);
        }
    }
}
