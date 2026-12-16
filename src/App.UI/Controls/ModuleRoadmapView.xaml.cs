using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinPersonalization.Core.Models;

namespace WinPersonalization.App.Controls;

public sealed partial class ModuleRoadmapView : UserControl
{
    public ModuleRoadmapView()
    {
        InitializeComponent();
    }

    public void Configure(
        string title,
        string subtitle,
        string bannerTitle,
        string phaseLabel,
        string bannerDescription,
        string contractName,
        string architectureSummary,
        IntegrationTier tier,
        string tierLabel,
        string boundariesSummary)
    {
        PageTitleText.Text = title;
        PageSubtitleText.Text = subtitle;
        StatusBanner.Title = bannerTitle;
        StatusBanner.PhaseLabel = phaseLabel;
        StatusBanner.Description = bannerDescription;
        ContractNameText.Text = contractName;
        ArchitectureSummaryText.Text = architectureSummary;
        TierBadge.Tier = tier;
        TierBadge.CustomText = tierLabel;
        BoundariesText.Text = boundariesSummary;
    }

    private void OpenStudio_Click(object sender, RoutedEventArgs e) =>
        App.Services.NavigationService.NavigateTo("ThemeStudio");

    private void OpenSettings_Click(object sender, RoutedEventArgs e) =>
        App.Services.NavigationService.NavigateTo("Settings");
}
