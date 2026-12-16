using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinPersonalization.App.ViewModels;
using WinPersonalization.Core.Models;

namespace WinPersonalization.App.Views;

public sealed partial class ActivityHubPage : Page
{
    private readonly ActivityHubViewModel _viewModel;

    public ActivityHubPage()
    {
        _viewModel = App.Services.CreateActivityHubViewModel();
        InitializeComponent();
        Loaded += async (_, _) =>
        {
            App.Services.ActivityEngine.ActivitiesChanged += OnActivitiesChanged;
            await RefreshUiAsync();
        };
        Unloaded += (_, _) => App.Services.ActivityEngine.ActivitiesChanged -= OnActivitiesChanged;
    }

    private void OnActivitiesChanged(object? sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(async () => await RefreshUiAsync());

    private async Task RefreshUiAsync()
    {
        await _viewModel.RefreshAsync();
        LiveActivitiesList.ItemsSource = _viewModel.LiveActivities;
        HistoryList.ItemsSource = _viewModel.History;
        NoLiveText.Visibility = _viewModel.LiveActivities.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        NoHistoryText.Visibility = _viewModel.History.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        PipeStatusText.Text = _viewModel.PipeStatusText;
        StatusFooterText.Text = _viewModel.StatusMessage;
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await RefreshUiAsync();
    private async void ClearHistory_Click(object sender, RoutedEventArgs e) => await _viewModel.ClearHistoryAsync();

    private void SimAgent_Click(object sender, RoutedEventArgs e) => _viewModel.PublishSample(ActivityKind.CodingAgent);
    private void SimBuild_Click(object sender, RoutedEventArgs e) => _viewModel.PublishSample(ActivityKind.Build);
    private void SimTest_Click(object sender, RoutedEventArgs e) => _viewModel.PublishSample(ActivityKind.TestExecution);
    private void SimDeploy_Click(object sender, RoutedEventArgs e) => _viewModel.PublishSample(ActivityKind.Deployment);
    private void SimMeeting_Click(object sender, RoutedEventArgs e) => _viewModel.PublishSample(ActivityKind.Meeting);

    private void CompleteActivity_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string id }) _viewModel.CompleteActivity(id);
    }

    private void DismissActivity_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string id }) _viewModel.DismissActivity(id);
    }
}
