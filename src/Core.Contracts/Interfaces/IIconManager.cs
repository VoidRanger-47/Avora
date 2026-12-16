using WinPersonalization.Core.Models;

namespace WinPersonalization.Core.Interfaces;

/// <summary>
/// Module 6: Icon & Cursor Management — safe user-scoped shell/folder icons and cursor schemes (Phase 4).
/// </summary>
public interface IIconManager
{
    Task<IReadOnlyList<PackReference>> GetInstalledIconPacksAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PackReference>> GetInstalledCursorPacksAsync(CancellationToken cancellationToken = default);
}
