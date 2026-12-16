using WinPersonalization.Core.Models;

namespace WinPersonalization.Core.Interfaces;

/// <summary>
/// Module 5: Wallpaper Engine — static, animated, video, and multi-monitor wallpaper policies (Phase 4/5).
/// </summary>
public interface IWallpaperEngine
{
    bool IsAnimatedEngineAvailable { get; }
    Task ApplyWallpaperAsync(WallpaperSettings settings, CancellationToken cancellationToken = default);
    Task PausePlaybackAsync(CancellationToken cancellationToken = default);
    Task ResumePlaybackAsync(CancellationToken cancellationToken = default);
}
