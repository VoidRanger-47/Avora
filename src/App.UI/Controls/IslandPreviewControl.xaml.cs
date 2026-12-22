using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.UI;
using WinPersonalization.App.FloatingShell;
using WinPersonalization.App.Helpers;
using WinPersonalization.Core.Models;

namespace WinPersonalization.App.Controls;

public sealed partial class IslandPreviewControl : UserControl
{
    private readonly LiquidGlassPhysicsRenderer _liquidRenderer = new();
    private bool _sheenRunning;
    public static readonly DependencyProperty ConfigProperty =
        DependencyProperty.Register(nameof(Config), typeof(DynamicIslandConfig), typeof(IslandPreviewControl), new PropertyMetadata(null, OnChanged));

    public static readonly DependencyProperty PreviewExpandedProperty =
        DependencyProperty.Register(nameof(PreviewExpanded), typeof(bool), typeof(IslandPreviewControl), new PropertyMetadata(false, OnChanged));

    public IslandPreviewControl()
    {
        InitializeComponent();
        Loaded += (_, _) => RefreshVisuals();
    }

    public DynamicIslandConfig? Config
    {
        get => (DynamicIslandConfig?)GetValue(ConfigProperty);
        set => SetValue(ConfigProperty, value);
    }

    public bool PreviewExpanded
    {
        get => (bool)GetValue(PreviewExpandedProperty);
        set => SetValue(PreviewExpandedProperty, value);
    }

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is IslandPreviewControl control)
        {
            control.RefreshVisuals();
        }
    }

    public void RefreshVisuals()
    {
        var cfg = Config;
        if (cfg is null)
        {
            return;
        }

        var bg = ColorConversionHelper.ParseHexColor(cfg.BackgroundHex, Color.FromArgb(255, 6, 6, 8));
        var isLightBg = ColorConversionHelper.IsLightColor(bg);
        var border = ColorConversionHelper.ParseHexColor(
            cfg.BorderHex,
            isLightBg ? Color.FromArgb(255, 198, 198, 206) : Color.FromArgb(255, 46, 46, 54));
        var accent = ColorConversionHelper.ParseHexColor(cfg.AccentHex, Color.FromArgb(255, 215, 25, 32));
        var text = ColorConversionHelper.ParseHexColor(
            cfg.TextHex,
            isLightBg ? Color.FromArgb(255, 18, 18, 22) : Color.FromArgb(255, 246, 246, 248));
        var subText = ColorConversionHelper.ParseHexColor(
            cfg.SecondaryTextHex,
            isLightBg ? Color.FromArgb(255, 72, 72, 82) : Color.FromArgb(255, 164, 164, 174));
        var iconColor = ColorConversionHelper.ParseHexColor(cfg.IconHex, text);

        var isBloomNotch = cfg.VisualStyle == IslandVisualStyle.BloomNotch && cfg.Anchor != IslandAnchorPosition.BottomCenter;
        var activeTheme = App.Services.ThemeEngine.ActiveTheme;
        var isLiquidGlass = cfg.VisualStyle == IslandVisualStyle.GlassCapsule
                            || (cfg.FollowActiveTheme && ShellThemePalette.DetectPreset(activeTheme) == ShellStylePreset.Glass);

        PreviewCapsule.Width = Math.Clamp(PreviewExpanded ? cfg.ExpandedWidth * 0.88 : cfg.CompactWidth, 170, 440);
        PreviewCapsule.Height = PreviewExpanded ? double.NaN : Math.Clamp(cfg.CompactHeight, 30, 56);
        PreviewCapsule.MinHeight = PreviewExpanded ? 174 : 0;
        var previewRadius = isLiquidGlass
            ? Math.Clamp(Math.Max(cfg.CornerRadius, 19), 8, 28)
            : Math.Clamp(cfg.CornerRadius, 6, 28);
        PreviewCapsule.CornerRadius = isBloomNotch
            ? new CornerRadius(0, 0, previewRadius, previewRadius)
            : new CornerRadius(previewRadius);
        PreviewCapsule.BorderThickness = isBloomNotch ? new Thickness(1, 0, 1, 1) : new Thickness(isLiquidGlass ? 1.15 : 1);

        if (isLiquidGlass)
        {
            // Render real optical Snell's-law refraction + double-sided Fresnel rim over vibrant iOS 26 mesh!
            var capW = PreviewCapsule.Width;
            var capH = PreviewExpanded ? 174 : PreviewCapsule.Height;
            var rW = Math.Max(120, (int)Math.Round(capW));
            var rH = Math.Max(28, (int)Math.Round(capH));
            var bmp = _liquidRenderer.RenderOverSyntheticBackdrop(
                rW, rH, (float)previewRadius, isLightBg, -0.56f, -0.66f, phase: 0.25f, refractionStrength: 1.25f);
            PreviewLiquidLens.Source = bmp;
            PreviewLiquidLens.Visibility = Visibility.Visible;
            PreviewCapsule.Background = new SolidColorBrush(Colors.Transparent);
            PreviewCapsule.BorderBrush = null;
            PreviewCapsule.BorderThickness = new Thickness(0);

            PreviewOpticalLayer.Visibility = Visibility.Visible;
            var prevW = PreviewOpticalLayer.ActualWidth > 10 ? PreviewOpticalLayer.ActualWidth : capW;
            var prevH = PreviewOpticalLayer.ActualHeight > 10 ? PreviewOpticalLayer.ActualHeight : capH;
            IslandMotionHelper.ApplyRoundedClip(PreviewOpticalLayer, prevW, prevH, Math.Max(0, previewRadius), enabled: true);
            PreviewMeniscus.Visibility = Visibility.Collapsed;
            if (!_sheenRunning)
            {
                _sheenRunning = true;
                IslandMotionHelper.StartLiquidSheenDrift(PreviewCausticStreak, enabled: true, travelX: 110f);
            }

            // Vibrant purple/magenta/indigo backdrop matching the iOS 26 Liquid Glass reference.
            PreviewMonitorFrame.Background = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1),
                GradientStops =
                {
                    new GradientStop { Color = isLightBg ? Color.FromArgb(255, 198, 206, 255) : Color.FromArgb(255, 86, 52, 168), Offset = 0.0 },
                    new GradientStop { Color = isLightBg ? Color.FromArgb(255, 240, 198, 232) : Color.FromArgb(255, 166, 78, 152), Offset = 0.50 },
                    new GradientStop { Color = isLightBg ? Color.FromArgb(255, 184, 212, 255) : Color.FromArgb(255, 36, 46, 178), Offset = 1.0 }
                }
            };
            BackdropCanvas.Background = new SolidColorBrush(isLightBg
                ? Color.FromArgb(255, 232, 236, 255)
                : Color.FromArgb(255, 18, 12, 34));
        }
        else
        {
            PreviewLiquidLens.Visibility = Visibility.Collapsed;
            PreviewLiquidLens.Source = null;
            PreviewCapsule.Background = new SolidColorBrush(ColorConversionHelper.WithOpacity(bg, cfg.Opacity));
            PreviewCapsule.BorderBrush = new SolidColorBrush(border);
            PreviewOpticalLayer.Visibility = Visibility.Collapsed;
            IslandMotionHelper.ApplyRoundedClip(PreviewOpticalLayer, 0, 0, 0, enabled: false);
            if (_sheenRunning)
            {
                _sheenRunning = false;
                IslandMotionHelper.StartLiquidSheenDrift(PreviewCausticStreak, enabled: false);
            }

            PreviewMonitorFrame.Background = new SolidColorBrush(isLightBg
                ? Color.FromArgb(255, 232, 232, 238)
                : Color.FromArgb(255, 18, 18, 22));
            BackdropCanvas.Background = new SolidColorBrush(isLightBg
                ? Color.FromArgb(255, 244, 244, 248)
                : Color.FromArgb(255, 10, 10, 13));
        }

        var shadowAlpha = cfg.ShadowEnabled ? Math.Clamp(cfg.ShadowOpacity * 0.6, 0.05, 0.45) : 0.0;
        ShadowLayer.CornerRadius = new CornerRadius(Math.Clamp(cfg.CornerRadius + 2, 8, 30));
        ShadowLayer.Background = new SolidColorBrush(Color.FromArgb((byte)Math.Round(shadowAlpha * 255), 0, 0, 0));

        AnchorContainer.HorizontalAlignment = cfg.Anchor switch
        {
            IslandAnchorPosition.TopLeft => HorizontalAlignment.Left,
            IslandAnchorPosition.TopRight => HorizontalAlignment.Right,
            _ => HorizontalAlignment.Center
        };
        AnchorContainer.VerticalAlignment = cfg.Anchor == IslandAnchorPosition.BottomCenter
            ? VerticalAlignment.Bottom
            : VerticalAlignment.Top;
        AnchorContainer.Margin = new Thickness(0);

        CompactSample.Visibility = PreviewExpanded ? Visibility.Collapsed : Visibility.Visible;
        ExpandedSample.Visibility = PreviewExpanded ? Visibility.Visible : Visibility.Collapsed;

        // Compact 3-slot placement preview
        MovePreviewSlot(CompactOrbRing, cfg.OrbSlot);
        MovePreviewSlot(CompactArtGlyph, cfg.ArtGlyphSlot);
        MovePreviewSlot(CompactSampleTitle, cfg.TitleClockSlot);
        MovePreviewSlot(CompactDateBadge, cfg.DateBadgeSlot);
        MovePreviewSlot(CompactVisPanel, cfg.VisualizerSlot);

        // Expanded tab bar top/bottom placement preview
        PreviewExpRow0.Height = cfg.ExpandedTabBarTop ? GridLength.Auto : new GridLength(1, GridUnitType.Star);
        PreviewExpRow1.Height = cfg.ExpandedTabBarTop ? new GridLength(1, GridUnitType.Star) : GridLength.Auto;
        Grid.SetRow(PreviewExpContent, cfg.ExpandedTabBarTop ? 1 : 0);
        Grid.SetRow(PreviewTabStrip, cfg.ExpandedTabBarTop ? 0 : 1);

        var font = new FontFamily(string.IsNullOrWhiteSpace(cfg.FontFamily) ? "Segoe UI Variable Text" : cfg.FontFamily);
        var textBrush = new SolidColorBrush(text);
        var secondaryBrush = new SolidColorBrush(subText);
        var iconBrush = new SolidColorBrush(iconColor);
        var highlightAccent = ColorConversionHelper.EnsureReadableAccent(accent, isLightBg);
        var accentBrush = new SolidColorBrush(highlightAccent);
        var chipBg = new SolidColorBrush(isLightBg ? Color.FromArgb(20, 0, 0, 0) : Color.FromArgb(26, 255, 255, 255));

        CompactSampleTitle.FontFamily = font;
        CompactSampleTitle.FontSize = Math.Clamp(cfg.FontSize - 1, 10, 15);
        CompactSampleTitle.Foreground = textBrush;
        CompactArtGlyph.Foreground = iconBrush;
        CompactDateBadge.Background = chipBg;
        CompactDateBadgeText.Foreground = secondaryBrush;
        CompactOrbRing.Background = new SolidColorBrush(ColorConversionHelper.WithOpacity(accent, 0.28));
        CompactOrbRing.BorderBrush = new SolidColorBrush(ColorConversionHelper.WithOpacity(highlightAccent, 0.45));
        CompactOrbCore.Background = accentBrush;

        foreach (var v in new[] { Vis1, Vis2, Vis3 })
        {
            v.Background = accentBrush;
        }

        ExpandedTitleText.FontFamily = font;
        ExpandedTitleText.Foreground = textBrush;
        ExpandedSubText.Foreground = secondaryBrush;
        ExpandedArtBox.Background = new SolidColorBrush(ColorConversionHelper.WithOpacity(accent, 0.28));
        ExpandedArtIcon.Foreground = iconBrush;
        ExpandedChip.Background = new SolidColorBrush(accent);
        ExpandedChipText.Foreground = new SolidColorBrush(
            ColorConversionHelper.IsLightColor(accent)
                ? Color.FromArgb(255, 14, 14, 18)
                : Color.FromArgb(255, 248, 248, 250));
        ExpandedProgress.Foreground = accentBrush;

        foreach (var card in new[] { Metric1Card, Metric2Card, Metric3Card })
        {
            card.Background = chipBg;
        }
        PreviewTabStrip.Background = chipBg;
        PrevTabIcon1.Foreground = accentBrush;
        foreach (var ic in new[] { PrevTabIcon2, PrevTabIcon3, PrevTabIcon4, PrevTabIcon5 })
        {
            ic.Foreground = iconBrush;
        }

        foreach (var m in new[] { Metric1Text, Metric2Text, Metric3Text })
        {
            m.Foreground = textBrush;
        }

        MetaReadoutText.Foreground = secondaryBrush;

        MetaReadoutText.Text = $"{cfg.VisualStyle} • {cfg.Anchor} • {(PreviewExpanded ? $"{cfg.ExpandedWidth:0}×{cfg.ExpandedHeight:0}" : $"{cfg.CompactWidth:0}×{cfg.CompactHeight:0}")} • R{cfg.CornerRadius:0}px • {(cfg.FollowActiveTheme ? "Follows Theme" : "Custom Colors")}";
    }

    private void MovePreviewSlot(FrameworkElement element, IslandSlotPosition slot)
    {
        if (slot == IslandSlotPosition.Hidden)
        {
            element.Visibility = Visibility.Collapsed;
            return;
        }

        element.Visibility = Visibility.Visible;
        var target = slot switch
        {
            IslandSlotPosition.Left => PreviewLeftSlot,
            IslandSlotPosition.Right => PreviewRightSlot,
            _ => PreviewCenterSlot
        };

        if (target.Children.Contains(element))
        {
            return;
        }

        PreviewLeftSlot.Children.Remove(element);
        PreviewCenterSlot.Children.Remove(element);
        PreviewRightSlot.Children.Remove(element);
        target.Children.Add(element);
    }
}
