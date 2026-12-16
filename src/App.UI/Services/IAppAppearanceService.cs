using WinPersonalization.Core.Models;

namespace WinPersonalization.App.Services;

public interface IAppAppearanceService
{
    AppThemeMode CurrentThemeMode { get; }
    AppBackdropKind CurrentBackdrop { get; }
    bool IsMicaSupported { get; }
    bool IsAcrylicSupported { get; }

    void AttachWindow(Microsoft.UI.Xaml.Window window, Microsoft.UI.Xaml.FrameworkElement rootElement);
    void ApplyAppearance(AppThemeMode themeMode, AppBackdropKind backdrop);
    void ApplyStyleTokens(WinPersonalization.Core.Models.ShellStylePreset preset);
    void SyncTitleBarColors();
}
