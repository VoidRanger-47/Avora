using WinPersonalization.Core.Models;

namespace WinPersonalization.Core.Interfaces;

/// <summary>
/// Module 3: Modular Customization Engine — composes themes from independent components and checks dependencies.
/// </summary>
public interface ICustomizationEngine
{
    ThemeManifest ComposeProfileTheme(
        ThemeManifest baseTheme,
        IReadOnlyDictionary<ThemeComponentFlags, ThemeManifest> overrides);

    ComponentDependencyResult EvaluateDependencies(ThemeManifest candidate);
}
