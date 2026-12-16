using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinPersonalization.Core.Models;

namespace WinPersonalization.App.Views;

public sealed partial class AutomationPage : Page
{
    private IReadOnlyList<AutomationRule> _rules = [];
    private bool _isBinding;

    public AutomationPage()
    {
        InitializeComponent();
        Loaded += async (_, _) => await RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        _isBinding = true;
        try
        {
            _rules = await App.Services.AutomationEngine.GetRulesAsync();
            RulesList.ItemsSource = _rules;
            HistoryList.ItemsSource = await App.Services.AutomationEngine.GetExecutionHistoryAsync();
        }
        finally
        {
            _isBinding = false;
        }
    }

    private async void AddRule_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(RuleNameBox.Text))
        {
            StatusText.Text = "Rule name is required.";
            return;
        }

        var triggerStr = (TriggerCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Manual";
        var actionStr = (ActionCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "PublishActivityNotification";

        _ = Enum.TryParse<AutomationTriggerType>(triggerStr, out var trigger);
        _ = Enum.TryParse<AutomationActionType>(actionStr, out var action);

        var rule = new AutomationRule
        {
            Name = RuleNameBox.Text.Trim(),
            Description = $"{trigger} -> {action}",
            IsEnabled = true,
            Trigger = trigger,
            Action = action,
            ActionParameter = ParamBox.Text.Trim()
        };

        await App.Services.AutomationEngine.SaveRuleAsync(rule);
        RuleNameBox.Text = string.Empty;
        ParamBox.Text = string.Empty;
        StatusText.Text = $"Saved automation rule '{rule.Name}'.";
        await RefreshAsync();
    }

    private async void RuleToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isBinding || sender is not ToggleSwitch { Tag: string ruleId } toggle) return;
        var target = _rules.FirstOrDefault(r => r.Id == ruleId);
        if (target is null) return;

        target.IsEnabled = toggle.IsOn;
        await App.Services.AutomationEngine.SaveRuleAsync(target);
        StatusText.Text = $"Rule '{target.Name}' {(target.IsEnabled ? "enabled" : "disabled")}.";
    }

    private async void DeleteRule_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string ruleId })
        {
            await App.Services.AutomationEngine.DeleteRuleAsync(ruleId);
            await RefreshAsync();
        }
    }

    private async void TestTrigger_Click(object sender, RoutedEventArgs e)
    {
        var executed = await App.Services.AutomationEngine.EvaluateTriggerAsync(
            AutomationTriggerType.ActivityCompleted,
            contextActivity: new IslandActivity { Kind = ActivityKind.Build, Title = "Test Build" });

        StatusText.Text = $"Evaluated ActivityCompleted trigger: {executed.Count} rule(s) ran.";
        await RefreshAsync();
    }
}
