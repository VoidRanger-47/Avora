using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using WinPersonalization.Core.Models;

namespace WinPersonalization.App.Views;

public sealed partial class ModulesPage : Page
{
    private bool _isBinding;

    public ModulesPage()
    {
        InitializeComponent();
        PreviewLeftCpuArc.Data = BuildArcGeometry(252 - 96, 96, 15.5);
        PreviewLeftRamArc.Data = BuildArcGeometry(-72, 108, 15.5);
        PreviewRightSignalArc.Data = BuildArcGeometry(252 - 122, 122, 15.5);
        PreviewRightBatteryArc.Data = BuildArcGeometry(-72, 118, 15.5);

        Loaded += async (_, _) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        var full = await App.Services.SettingsStore.LoadAsync();
        BindFromSettings(full.DesktopShell);
    }

    private void BindFromSettings(DesktopShellSettings s)
    {
        _isBinding = true;
        try
        {
            LeftOrbEnableToggle.IsOn = s.EnableLeftModule;
            RightOrbEnableToggle.IsOn = s.EnableRightModule;
            Use24HourToggle.IsOn = s.Use24HourClock;
            OrbGaugeThicknessSlider.Value = Math.Clamp(s.OrbGaugeThickness, 1.4, 4.0);
            OrbGaugeThicknessValueText.Text = $"{OrbGaugeThicknessSlider.Value:F1} px";

            LeftCpuArcToggle.IsOn = s.LeftOrbShowCpuArc;
            LeftTimerRamArcToggle.IsOn = s.LeftOrbShowTimerOrRamArc;
            LeftStatusDotToggle.IsOn = s.LeftOrbShowStatusDot;

            var leftModes = s.LeftOrbEnabledModes ?? ["Vitals", "Timer", "AI", "Snap"];
            LeftModeVitalsCheck.IsChecked = leftModes.Contains("Vitals", StringComparer.OrdinalIgnoreCase);
            LeftModeTimerCheck.IsChecked = leftModes.Contains("Timer", StringComparer.OrdinalIgnoreCase);
            LeftModeAiCheck.IsChecked = leftModes.Contains("AI", StringComparer.OrdinalIgnoreCase);
            LeftModeSnapCheck.IsChecked = leftModes.Contains("Snap", StringComparer.OrdinalIgnoreCase);

            SelectByTag(LeftDefaultModeCombo, s.LeftOrbDefaultMode);
            SelectByTag(LeftClickCombo, s.LeftOrbClickAction);
            SelectByTag(LeftRightClickCombo, s.LeftOrbRightClickAction);

            RightSignalArcToggle.IsOn = s.RightOrbShowSignalArc;
            RightBatteryArcToggle.IsOn = s.RightOrbShowBatteryArc;
            RightStatusDotToggle.IsOn = s.RightOrbShowStatusDot;

            var rightModes = s.RightOrbEnabledModes ?? ["Sliders", "Wifi", "Volume", "Battery", "Focus"];
            RightModeSlidersCheck.IsChecked = rightModes.Contains("Sliders", StringComparer.OrdinalIgnoreCase);
            RightModeWifiCheck.IsChecked = rightModes.Contains("Wifi", StringComparer.OrdinalIgnoreCase);
            RightModeVolumeCheck.IsChecked = rightModes.Contains("Volume", StringComparer.OrdinalIgnoreCase);
            RightModeBatteryCheck.IsChecked = rightModes.Contains("Battery", StringComparer.OrdinalIgnoreCase);
            RightModeFocusCheck.IsChecked = rightModes.Contains("Focus", StringComparer.OrdinalIgnoreCase);

            SelectByTag(RightDefaultModeCombo, s.RightOrbDefaultMode);
            SelectByTag(RightClickCombo, s.RightOrbClickAction);
            SelectByTag(RightRightClickCombo, s.RightOrbRightClickAction);

            RefreshMiniPreviews();
            StatusText.Text = "Live preview • Click Save & Apply";
        }
        finally
        {
            _isBinding = false;
        }
    }

    private DesktopShellSettings CollectSettings(DesktopShellSettings existing)
    {
        existing.EnableLeftModule = LeftOrbEnableToggle.IsOn;
        existing.EnableRightModule = RightOrbEnableToggle.IsOn;
        existing.EnableTopShellBars = existing.EnableLeftModule || existing.EnableRightModule;
        existing.Use24HourClock = Use24HourToggle.IsOn;
        existing.OrbGaugeThickness = Math.Round(Math.Clamp(OrbGaugeThicknessSlider.Value, 1.4, 4.0), 1);

        existing.LeftOrbShowCpuArc = LeftCpuArcToggle.IsOn;
        existing.LeftOrbShowTimerOrRamArc = LeftTimerRamArcToggle.IsOn;
        existing.LeftOrbShowStatusDot = LeftStatusDotToggle.IsOn;
        existing.LeftOrbDefaultMode = SelectedTag(LeftDefaultModeCombo, "Vitals");
        existing.LeftOrbClickAction = SelectedTag(LeftClickCombo, "Default");
        existing.LeftOrbRightClickAction = SelectedTag(LeftRightClickCombo, "Default");

        var leftModes = new List<string>();
        if (LeftModeVitalsCheck.IsChecked == true) leftModes.Add("Vitals");
        if (LeftModeTimerCheck.IsChecked == true) leftModes.Add("Timer");
        if (LeftModeAiCheck.IsChecked == true) leftModes.Add("AI");
        if (LeftModeSnapCheck.IsChecked == true) leftModes.Add("Snap");
        if (leftModes.Count == 0) leftModes.Add(existing.LeftOrbDefaultMode);
        existing.LeftOrbEnabledModes = leftModes;

        existing.RightOrbShowSignalArc = RightSignalArcToggle.IsOn;
        existing.RightOrbShowBatteryArc = RightBatteryArcToggle.IsOn;
        existing.RightOrbShowStatusDot = RightStatusDotToggle.IsOn;
        existing.RightOrbDefaultMode = SelectedTag(RightDefaultModeCombo, "Sliders");
        existing.RightOrbClickAction = SelectedTag(RightClickCombo, "Overview");
        existing.RightOrbRightClickAction = SelectedTag(RightRightClickCombo, "Notifications");

        var rightModes = new List<string>();
        if (RightModeSlidersCheck.IsChecked == true) rightModes.Add("Sliders");
        if (RightModeWifiCheck.IsChecked == true) rightModes.Add("Wifi");
        if (RightModeVolumeCheck.IsChecked == true) rightModes.Add("Volume");
        if (RightModeBatteryCheck.IsChecked == true) rightModes.Add("Battery");
        if (RightModeFocusCheck.IsChecked == true) rightModes.Add("Focus");
        if (rightModes.Count == 0) rightModes.Add(existing.RightOrbDefaultMode);
        existing.RightOrbEnabledModes = rightModes;

        return existing;
    }

    private void RefreshMiniPreviews()
    {
        var thickness = Math.Clamp(OrbGaugeThicknessSlider.Value, 1.4, 4.0);
        PreviewLeftCpuArc.StrokeThickness = thickness;
        PreviewLeftRamArc.StrokeThickness = thickness;
        PreviewRightSignalArc.StrokeThickness = thickness;
        PreviewRightBatteryArc.StrokeThickness = thickness;
        PreviewLeftCpuArc.Visibility = LeftCpuArcToggle.IsOn ? Visibility.Visible : Visibility.Collapsed;
        PreviewLeftRamArc.Visibility = LeftTimerRamArcToggle.IsOn ? Visibility.Visible : Visibility.Collapsed;
        PreviewLeftDot.Visibility = LeftStatusDotToggle.IsOn ? Visibility.Visible : Visibility.Collapsed;
        PreviewLeftCenterIcon.Glyph = SelectedTag(LeftDefaultModeCombo, "Vitals") switch
        {
            "Timer" => "\uE916",
            "AI" => "\uE945",
            "Snap" => "\uE74C",
            _ => "\uE9D9"
        };

        PreviewRightSignalArc.Visibility = RightSignalArcToggle.IsOn ? Visibility.Visible : Visibility.Collapsed;
        PreviewRightBatteryArc.Visibility = RightBatteryArcToggle.IsOn ? Visibility.Visible : Visibility.Collapsed;
        PreviewRightDot.Visibility = RightStatusDotToggle.IsOn ? Visibility.Visible : Visibility.Collapsed;
        PreviewRightCenterIcon.Glyph = SelectedTag(RightDefaultModeCombo, "Sliders") switch
        {
            "Wifi" => "\uE701",
            "Volume" => "\uE767",
            "Battery" => "\uE83F",
            "Focus" => "\uE708",
            _ => "\uE713"
        };
    }

    private async void SaveAndApply_Click(object sender, RoutedEventArgs e)
    {
        var full = await App.Services.SettingsStore.LoadAsync();
        var updated = CollectSettings(full.DesktopShell);
        if (App.Services.DesktopShell is not null)
        {
            await App.Services.DesktopShell.ApplyModuleSettingsAsync(updated);
        }
        else
        {
            full.DesktopShell = updated;
            await App.Services.SettingsStore.SaveAsync(full);
        }
        StatusText.Text = "Saved & applied to Left and Right orbs.";
    }

    private async void ResetDefaults_Click(object sender, RoutedEventArgs e)
    {
        var full = await App.Services.SettingsStore.LoadAsync();
        var s = full.DesktopShell;
        s.EnableLeftModule = true;
        s.EnableRightModule = true;
        s.EnableTopShellBars = true;
        s.OrbGaugeThickness = 2.6;
        s.LeftOrbDefaultMode = "Vitals";
        s.LeftOrbShowCpuArc = true;
        s.LeftOrbShowTimerOrRamArc = true;
        s.LeftOrbShowStatusDot = true;
        s.LeftOrbEnabledModes = ["Vitals", "Timer", "AI", "Snap"];
        s.LeftOrbClickAction = "Default";
        s.LeftOrbRightClickAction = "Default";
        s.RightOrbDefaultMode = "Sliders";
        s.RightOrbShowBatteryArc = true;
        s.RightOrbShowSignalArc = true;
        s.RightOrbShowStatusDot = true;
        s.RightOrbEnabledModes = ["Sliders", "Wifi", "Volume", "Battery", "Focus"];
        s.RightOrbClickAction = "Overview";
        s.RightOrbRightClickAction = "Notifications";

        BindFromSettings(s);
        if (App.Services.DesktopShell is not null)
        {
            await App.Services.DesktopShell.ApplyModuleSettingsAsync(s);
        }
        StatusText.Text = "Restored default Left & Right module settings.";
    }

    private void AnySettingChanged(object sender, RoutedEventArgs e)
    {
        if (!_isBinding) RefreshMiniPreviews();
    }

    private void AnySelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isBinding) RefreshMiniPreviews();
    }

    private void AnyCheckChanged(object sender, RoutedEventArgs e)
    {
        if (!_isBinding) RefreshMiniPreviews();
    }

    private void OrbGaugeThicknessSlider_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (OrbGaugeThicknessValueText is null) return;
        OrbGaugeThicknessValueText.Text = $"{e.NewValue:F1} px";
        if (IsLoaded && !_isBinding) RefreshMiniPreviews();
    }

    private static void SelectByTag(ComboBox combo, string? tag)
    {
        for (var i = 0; i < combo.Items.Count; i++)
        {
            if (combo.Items[i] is ComboBoxItem item &&
                string.Equals(item.Tag as string, tag, StringComparison.OrdinalIgnoreCase))
            {
                combo.SelectedIndex = i;
                return;
            }
        }
        if (combo.Items.Count > 0) combo.SelectedIndex = 0;
    }

    private static string SelectedTag(ComboBox combo, string fallback) =>
        (combo.SelectedItem as ComboBoxItem)?.Tag as string ?? fallback;

    private static PathGeometry BuildArcGeometry(double startDeg, double sweepDeg, double radius)
    {
        const double center = 18.0;
        var clampedSweep = Math.Clamp(sweepDeg, 2.0, 359.0);
        var startRad = startDeg * Math.PI / 180.0;
        var endRad = (startDeg + clampedSweep) * Math.PI / 180.0;
        var startPt = new Point(center + (radius * Math.Cos(startRad)), center + (radius * Math.Sin(startRad)));
        var endPt = new Point(center + (radius * Math.Cos(endRad)), center + (radius * Math.Sin(endRad)));

        var figure = new PathFigure { StartPoint = startPt, IsClosed = false };
        figure.Segments.Add(new ArcSegment
        {
            Point = endPt,
            Size = new Size(radius, radius),
            IsLargeArc = clampedSweep > 180.0,
            SweepDirection = SweepDirection.Clockwise
        });
        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        return geometry;
    }
}
