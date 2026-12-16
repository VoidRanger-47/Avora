using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.App.Controls;

public sealed partial class CommandPaletteDialog : ContentDialog
{
    private readonly ICommandPaletteService? _palette;

    public CommandPaletteDialog(ICommandPaletteService? palette)
    {
        _palette = palette;
        InitializeComponent();

        PrimaryButtonClick += async (_, args) =>
        {
            var deferral = args.GetDeferral();
            try
            {
                await ExecuteSelectedAsync();
            }
            finally
            {
                deferral.Complete();
            }
        };

        Loaded += (_, _) =>
        {
            RefreshResults(string.Empty);
            SearchInputBox.Focus(FocusState.Programmatic);
        };
    }

    private void RefreshResults(string query)
    {
        if (_palette is null)
        {
            ResultsListView.ItemsSource = Array.Empty<CommandPaletteEntry>();
            StatusText.Text = "ICommandPaletteService is unavailable.";
            return;
        }

        var items = _palette.Search(query, limit: 20);
        ResultsListView.ItemsSource = items;
        if (items.Count > 0)
        {
            ResultsListView.SelectedIndex = 0;
            StatusText.Text = $"{items.Count} matching action(s) • Enter or click 'Run Selected'";
        }
        else
        {
            StatusText.Text = "No matching commands, themes, modes, notes, or apps.";
        }
    }

    private void SearchInputBox_TextChanged(object sender, TextChangedEventArgs e) =>
        RefreshResults(SearchInputBox.Text ?? string.Empty);

    private async void SearchInputBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Down && ResultsListView.Items.Count > 0)
        {
            var next = Math.Min(ResultsListView.Items.Count - 1, Math.Max(0, ResultsListView.SelectedIndex + 1));
            ResultsListView.SelectedIndex = next;
            e.Handled = true;
        }
        else if (e.Key == VirtualKey.Up && ResultsListView.Items.Count > 0)
        {
            var prev = Math.Max(0, ResultsListView.SelectedIndex - 1);
            ResultsListView.SelectedIndex = prev;
            e.Handled = true;
        }
        else if (e.Key == VirtualKey.Enter && ResultsListView.SelectedItem is CommandPaletteEntry)
        {
            e.Handled = true;
            await ExecuteSelectedAsync();
            Hide();
        }
    }

    private async void ResultsListView_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if (ResultsListView.SelectedItem is CommandPaletteEntry)
        {
            await ExecuteSelectedAsync();
            Hide();
        }
    }

    private async Task ExecuteSelectedAsync()
    {
        if (_palette is null || ResultsListView.SelectedItem is not CommandPaletteEntry entry)
        {
            return;
        }

        var (ok, message) = await _palette.ExecuteCommandAsync(entry);
        StatusText.Text = ok ? message : $"Could not execute: {message}";
    }
}
