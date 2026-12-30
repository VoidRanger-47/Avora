using Microsoft.UI.Xaml.Media;

namespace WinPersonalization.App.Helpers;

/// <summary>
/// Compatibility facade delegating to <see cref="AvoraDesignSystem"/> so Avora App,
/// Avora Hub, Companion Orbs, and Avora Island share one unified Liquid Glass material system.
/// </summary>
internal static class LiquidGlassBrushFactory
{
    public static LinearGradientBrush CreateShellChromeBrush(bool isLight) => AvoraDesignSystem.CreateShellChromeBrush(isLight);
    public static LinearGradientBrush CreatePrimaryCardBrush(bool isLight) => AvoraDesignSystem.CreatePrimaryCardBrush(isLight);
    public static LinearGradientBrush CreateElevatedCardBrush(bool isLight) => AvoraDesignSystem.CreateElevatedCardBrush(isLight);
    public static LinearGradientBrush CreateControlWellBrush(bool isLight) => AvoraDesignSystem.CreateControlWellBrush(isLight);
    public static LinearGradientBrush CreateFresnelBorderBrush(bool isLight, bool hover = false) => AvoraDesignSystem.CreateFresnelBorderBrush(isLight, hover);
    public static LinearGradientBrush CreateDividerBrush(bool isLight) => AvoraDesignSystem.CreateDividerBrush(isLight);
    public static LinearGradientBrush CreatePrimaryButtonBrush(bool isLight, bool hover = false) => AvoraDesignSystem.CreatePrimaryButtonBrush(isLight, hover);
    public static LinearGradientBrush CreateAmbientCanvasWash(bool isLight) => AvoraDesignSystem.CreateAmbientCanvasWash(isLight);
    public static LinearGradientBrush CreatePreviewWindowBrush(bool isLight) => AvoraDesignSystem.CreatePreviewWindowBrush(isLight);
}
