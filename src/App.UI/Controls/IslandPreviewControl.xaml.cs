using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using WinPersonalization.App.Helpers;
using WinPersonalization.Core.Models;

namespace WinPersonalization.App.Controls;

public sealed partial class IslandPreviewControl : UserControl
{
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

        var bg = ColorConversionHelper.ParseHexColor(cfg.BackgroundHex, Color.FromArgb(255, 9, 37, 28));
        var border = ColorConversionHelper.ParseHexColor(cfg.BorderHex, Color.FromArgb(255, 37, 88, 70));
        var accent = ColorConversionHelper.ParseHexColor(cfg.AccentHex, Color.FromArgb(255, 165, 87, 4));
        var text = ColorConversionHelper.ParseHexColor(cfg.TextHex, Color.FromArgb(255, 248, 234, 220));

        var isBloomNotch = cfg.VisualStyle == IslandVisualStyle.BloomNotch && cfg.Anchor != IslandAnchorPosition.BottomCenter;
        PreviewCapsule.Width = Math.Clamp(PreviewExpanded ? cfg.ExpandedWidth * 0.88 : cfg.CompactWidth, 170, 440);
        PreviewCapsule.Height = PreviewExpanded ? double.NaN : Math.Clamp(cfg.CompactHeight, 30, 56);
        PreviewCapsule.MinHeight = PreviewExpanded ? 168 : 0;
        var previewRadius = Math.Clamp(cfg.CornerRadius, 6, 28);
        PreviewCapsule.CornerRadius = isBloomNotch
            ? new CornerRadius(0, 0, previewRadius, previewRadius)
            : new CornerRadius(previewRadius);
        PreviewCapsule.BorderThickness = isBloomNotch ? new Thickness(1, 0, 1, 1) : new Thickness(1);
        PreviewCapsule.Background = new SolidColorBrush(ColorConversionHelper.WithOpacity(bg, cfg.Opacity));
        PreviewCapsule.BorderBrush = new SolidColorBrush(border);

        var isLightBg = ColorConversionHelper.IsLightColor(bg);
        PreviewMonitorFrame.Background = new SolidColorBrush(isLightBg
            ? Color.FromArgb(255, 243, 210, 175)
            : Color.FromArgb(255, 13, 45, 35));
        BackdropCanvas.Background = new SolidColorBrush(isLightBg
            ? Color.FromArgb(255, 248, 234, 220)
            : Color.FromArgb(255, 9, 37, 28));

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

        var font = new FontFamily(string.IsNullOrWhiteSpace(cfg.FontFamily) ? "Segoe UI Variable Text" : cfg.FontFamily);
        var textBrush = new SolidColorBrush(text);
        var sandOrForest = isLightBg
            ? Color.FromArgb(255, 9, 37, 28)
            : Color.FromArgb(255, 243, 210, 175);
        var highlightAccent = isLightBg
            ? Color.FromArgb(255, 165, 87, 4)
            : Color.FromArgb(255, 243, 210, 175);
        var accentBrush = new SolidColorBrush(highlightAccent);
        var secondaryBrush = new SolidColorBrush(sandOrForest);

        CompactSampleTitle.FontFamily = font;
        CompactSampleTitle.FontSize = Math.Clamp(cfg.FontSize, 10, 15);
        CompactSampleTitle.Foreground = textBrush;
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
        ExpandedArtBox.Background = new SolidColorBrush(ColorConversionHelper.WithOpacity(accent, 0.35));
        ExpandedArtIcon.Foreground = textBrush;
        ExpandedChip.Background = new SolidColorBrush(accent);
        ExpandedChipText.Foreground = new SolidColorBrush(
            ColorConversionHelper.IsLightColor(accent)
                ? Color.FromArgb(255, 9, 37, 28)
                : Color.FromArgb(255, 248, 234, 220));
        ExpandedProgress.Foreground = accentBrush;

        foreach (var m in new[] { Metric1Text, Metric2Text, Metric3Text })
        {
            m.Foreground = textBrush;
        }

        MetaReadoutText.Foreground = secondaryBrush;

        MetaReadoutText.Text = $"{cfg.VisualStyle} • {cfg.Anchor} • {(PreviewExpanded ? $"{cfg.ExpandedWidth:0}×{cfg.ExpandedHeight:0}" : $"{cfg.CompactWidth:0}×{cfg.CompactHeight:0}")} • R{cfg.CornerRadius:0}px • {(cfg.FollowActiveTheme ? "Theme-Synced" : "Custom Colors")}";
    }
}
