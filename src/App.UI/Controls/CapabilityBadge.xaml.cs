using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WinPersonalization.Core.Models;

namespace WinPersonalization.App.Controls;

public sealed partial class CapabilityBadge : UserControl
{
    public static readonly DependencyProperty TierProperty =
        DependencyProperty.Register(
            nameof(Tier),
            typeof(IntegrationTier),
            typeof(CapabilityBadge),
            new PropertyMetadata(IntegrationTier.OfficialApi, OnPropertyUpdated));

    public static readonly DependencyProperty CustomTextProperty =
        DependencyProperty.Register(
            nameof(CustomText),
            typeof(string),
            typeof(CapabilityBadge),
            new PropertyMetadata(string.Empty, OnPropertyUpdated));

    public CapabilityBadge()
    {
        InitializeComponent();
        Loaded += (_, _) => ApplyVisualState();
        ActualThemeChanged += (_, _) => ApplyVisualState();
    }

    public IntegrationTier Tier
    {
        get => (IntegrationTier)GetValue(TierProperty);
        set => SetValue(TierProperty, value);
    }

    public string CustomText
    {
        get => (string)GetValue(CustomTextProperty);
        set => SetValue(CustomTextProperty, value);
    }

    private static void OnPropertyUpdated(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is CapabilityBadge badge)
        {
            badge.ApplyVisualState();
        }
    }

    private void ApplyVisualState()
    {
        var (bgKey, fgKey, defaultLabel) = Tier switch
        {
            IntegrationTier.OfficialApi => ("StudioBadgeOfficialBgBrush", "StudioBadgeOfficialFgBrush", "Official API"),
            IntegrationTier.RegistryShell => ("StudioBadgeRegistryBgBrush", "StudioBadgeRegistryFgBrush", "Registry / Shell"),
            _ => ("StudioBadgeSimulatedBgBrush", "StudioBadgeSimulatedFgBrush", "Simulated")
        };

        if (TryGetThemeBrush(bgKey, out var bgBrush))
        {
            BadgeBorder.Background = bgBrush;
        }

        if (TryGetThemeBrush(fgKey, out var fgBrush))
        {
            DotIndicator.Fill = fgBrush;
            LabelText.Foreground = fgBrush;
        }

        LabelText.Text = string.IsNullOrWhiteSpace(CustomText) ? defaultLabel : CustomText;
    }

    private bool TryGetThemeBrush(string key, out Brush? brush)
    {
        if (Application.Current.Resources.TryGetValue(key, out var val) && val is Brush b)
        {
            brush = b;
            return true;
        }

        brush = null;
        return false;
    }
}
