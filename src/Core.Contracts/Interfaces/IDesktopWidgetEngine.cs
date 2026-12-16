using WinPersonalization.Core.Models;

namespace WinPersonalization.Core.Interfaces;

/// <summary>
/// Module 4: Desktop Widget Engine — lifecycle and low-resource scheduling for desktop widgets (Phase 5).
/// </summary>
public interface IDesktopWidgetEngine
{
    bool IsSupportedInCurrentPhase { get; }
    Task<IReadOnlyList<string>> GetRegisteredWidgetTypesAsync(CancellationToken cancellationToken = default);
    Task ApplyWidgetLayoutAsync(WidgetLayoutSettings layout, CancellationToken cancellationToken = default);
}
