using WinPersonalization.Core.Models;

namespace WinPersonalization.Core.Interfaces;

/// <summary>
/// Module 2: Theme Engine — validates, loads, previews, and manages active theme state.
/// </summary>
public interface IThemeEngine
{
    ThemeManifest ActiveTheme { get; }
    ThemeManifest PreviewTheme { get; }
    bool CanUndo { get; }
    bool CanRedo { get; }

    event EventHandler<ThemeManifest>? PreviewThemeChanged;
    event EventHandler<ThemeManifest>? ActiveThemeChanged;

    Task InitializeAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ThemeManifest>> GetAllThemesAsync(CancellationToken cancellationToken = default);
    Task SetActiveThemeAsync(string themeId, CancellationToken cancellationToken = default);
    void LoadIntoPreview(ThemeManifest theme, bool recordHistory = true);
    void UpdatePreview(Action<ThemeManifest> mutator, bool recordHistory = true);
    void ResetPreviewToActive();
    bool UndoPreview();
    bool RedoPreview();
    ThemeValidationResult ValidateManifest(ThemeManifest manifest);
    IReadOnlyList<CapabilityDescriptor> GetCapabilities();
}
