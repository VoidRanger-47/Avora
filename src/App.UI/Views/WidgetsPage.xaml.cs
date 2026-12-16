using System.Collections.ObjectModel;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using WinPersonalization.App.FloatingWidgets;
using WinPersonalization.App.Helpers;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.App.Views;

public sealed class WidgetListEntry
{
    public required DesktopWidgetConfig Config { get; init; }
    public required bool IsLive { get; init; }
    public string Id => Config.Id;
    public string Title => Config.Title;
    public string MetaLine => $"{Config.WidgetType} • {Config.Width:0}×{Config.Height:0} at ({Config.X:0}, {Config.Y:0})";
    public string StatusLabel => IsLive ? "Live" : (Config.IsEnabled ? "Enabled" : "Off");
}

public sealed partial class WidgetsPage : Page
{
    private readonly IWidgetHostManager? _widgetManager;
    private readonly DispatcherQueueTimer _saveDebounceTimer;
    private readonly ObservableCollection<WidgetListEntry> _entries = [];

    private DesktopWidgetConfig? _selected;
    private bool _isBinding;
    private bool _eventsAttached;

    public WidgetsPage()
    {
        _widgetManager = App.Services.ResolvePhaseService<IWidgetHostManager>();
        InitializeComponent();

        _saveDebounceTimer = DispatcherQueue.CreateTimer();
        _saveDebounceTimer.Interval = TimeSpan.FromMilliseconds(200);
        _saveDebounceTimer.IsRepeating = false;
        _saveDebounceTimer.Tick += async (_, _) => await PersistSelectedWidgetAsync();

        PopulateWidgetTypeCombo();

        Loaded += WidgetsPage_Loaded;
        Unloaded += WidgetsPage_Unloaded;
    }

    private void PopulateWidgetTypeCombo()
    {
        NewWidgetTypeCombo.ItemsSource = Enum.GetValues<BuiltInWidgetType>();
        NewWidgetTypeCombo.SelectedItem = BuiltInWidgetType.Clock;
        NewWidgetTitleBox.Text = GetDefaultTitleForType(BuiltInWidgetType.Clock);
    }

    private async void WidgetsPage_Loaded(object sender, RoutedEventArgs e)
    {
        AttachExternalEvents();

        if (_widgetManager is null)
        {
            ServiceMissingBanner.IsOpen = true;
            SetStudioEnabled(false);
            StatusFooterText.Text = "Register WidgetHostManager in AppServices.cs to manage and persist desktop widgets.";
            return;
        }

        ServiceMissingBanner.IsOpen = false;
        SetStudioEnabled(true);

        await _widgetManager.LoadAsync();
        RefreshList(_selected?.Id);
        UpdateTelemetryReadout();
    }

    private void WidgetsPage_Unloaded(object sender, RoutedEventArgs e)
    {
        _saveDebounceTimer.Stop();
        DetachExternalEvents();
    }

    private void AttachExternalEvents()
    {
        if (_eventsAttached) return;
        _eventsAttached = true;

        DesktopWidgetWindow.OpenWidgetsChanged += OnOpenWidgetsChanged;
        App.Services.ThemeEngine.ActiveThemeChanged += OnThemeChanged;
        if (_widgetManager is not null)
        {
            _widgetManager.WidgetsChanged += OnWidgetsChanged;
        }
    }

    private void DetachExternalEvents()
    {
        if (!_eventsAttached) return;
        _eventsAttached = false;

        DesktopWidgetWindow.OpenWidgetsChanged -= OnOpenWidgetsChanged;
        App.Services.ThemeEngine.ActiveThemeChanged -= OnThemeChanged;
        if (_widgetManager is not null)
        {
            _widgetManager.WidgetsChanged -= OnWidgetsChanged;
        }
    }

    private void OnOpenWidgetsChanged(object? sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(() =>
        {
            RefreshList(_selected?.Id);
            UpdateTelemetryReadout();
        });

    private void OnWidgetsChanged(object? sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(() => RefreshList(_selected?.Id));

    private void OnThemeChanged(object? sender, ThemeManifest e) =>
        DispatcherQueue.TryEnqueue(UpdatePreviewVisuals);

    private void RefreshList(string? preferredId = null)
    {
        if (_widgetManager is null) return;

        var items = _widgetManager.Widgets;
        _isBinding = true;
        try
        {
            _entries.Clear();
            foreach (var w in items)
            {
                _entries.Add(new WidgetListEntry
                {
                    Config = w,
                    IsLive = DesktopWidgetWindow.IsOpen(w.Id)
                });
            }

            WidgetsListView.ItemsSource = _entries;
            WidgetCountText.Text = $"{_entries.Count} total • {DesktopWidgetWindow.OpenWidgetIds.Count} live";

            var match = !string.IsNullOrWhiteSpace(preferredId)
                ? _entries.FirstOrDefault(x => string.Equals(x.Id, preferredId, StringComparison.OrdinalIgnoreCase))
                : null;
            match ??= _entries.FirstOrDefault();

            WidgetsListView.SelectedItem = match;
            _selected = match is not null ? CloneConfig(match.Config) : null;
        }
        finally
        {
            _isBinding = false;
        }

        BindInspector();
    }

    private void BindInspector()
    {
        _isBinding = true;
        try
        {
            var hasSelection = _selected is not null && _widgetManager is not null;
            LaunchToggleButton.IsEnabled = hasSelection;
            DeleteWidgetButton.IsEnabled = hasSelection;
            TitleTextBox.IsEnabled = hasSelection;
            EnabledToggle.IsEnabled = hasSelection;
            AlwaysOnTopToggle.IsEnabled = hasSelection;
            FollowThemeToggle.IsEnabled = hasSelection;
            ShareWidgetButton.IsEnabled = hasSelection;
            PosXSlider.IsEnabled = hasSelection;
            PosYSlider.IsEnabled = hasSelection;
            WidthSlider.IsEnabled = hasSelection;
            HeightSlider.IsEnabled = hasSelection;
            OpacitySlider.IsEnabled = hasSelection;
            CornerRadiusSlider.IsEnabled = hasSelection;

            if (_selected is null)
            {
                InspectorTitleText.Text = "No Widget Selected";
                InspectorMetaText.Text = "Add a widget on the left to configure and launch it.";
                CustomBgTextBox.IsEnabled = false;
                CustomAccentTextBox.IsEnabled = false;
                LaunchToggleButton.Content = "Launch Live Widget";
                return;
            }

            var isLive = DesktopWidgetWindow.IsOpen(_selected.Id);
            InspectorTitleText.Text = _selected.Title;
            InspectorMetaText.Text = $"{_selected.WidgetType} • ID: {_selected.Id} • {(isLive ? "Live window open on desktop" : "Window closed")}";
            LaunchToggleButton.Content = isLive ? "Close Live Widget" : "Launch Live Widget";

            TitleTextBox.Text = _selected.Title;
            EnabledToggle.IsOn = _selected.IsEnabled;
            AlwaysOnTopToggle.IsOn = _selected.AlwaysOnTop;
            FollowThemeToggle.IsOn = _selected.FollowActiveTheme;

            CustomBgTextBox.Text = _selected.CustomBackgroundHex;
            CustomAccentTextBox.Text = _selected.CustomAccentHex;
            CustomBgTextBox.IsEnabled = !_selected.FollowActiveTheme;
            CustomAccentTextBox.IsEnabled = !_selected.FollowActiveTheme;

            PosXSlider.Value = _selected.X;
            PosYSlider.Value = _selected.Y;
            WidthSlider.Value = _selected.Width;
            HeightSlider.Value = _selected.Height;
            OpacitySlider.Value = _selected.Opacity;
            CornerRadiusSlider.Value = _selected.CornerRadius;

            UpdateSliderHeaders();
            UpdatePreviewVisuals();
        }
        finally
        {
            _isBinding = false;
        }
    }

    private void UpdateSliderHeaders()
    {
        if (_selected is null) return;
        PosXSlider.Header = $"X Position ({_selected.X:0} px)";
        PosYSlider.Header = $"Y Position ({_selected.Y:0} px)";
        WidthSlider.Header = $"Width ({_selected.Width:0} px)";
        HeightSlider.Header = $"Height ({_selected.Height:0} px)";
        OpacitySlider.Header = $"Opacity ({_selected.Opacity:P0})";
        CornerRadiusSlider.Header = $"Corner Radius ({_selected.CornerRadius:0} px)";
    }

    private void UpdatePreviewVisuals()
    {
        if (_selected is null) return;

        var activeTheme = App.Services.ThemeEngine.ActiveTheme;
        Color bg;
        Color accent;
        Color text;
        Color border;

        if (_selected.FollowActiveTheme && activeTheme is not null)
        {
            bg = ColorConversionHelper.ParseHexColor(activeTheme.Colors.Surface, Color.FromArgb(255, 13, 45, 35));
            accent = ColorConversionHelper.ParseHexColor(activeTheme.Colors.Accent, Color.FromArgb(255, 165, 87, 4));
            text = ColorConversionHelper.ParseHexColor(activeTheme.Colors.Text, Color.FromArgb(255, 248, 234, 220));
            border = ColorConversionHelper.ParseHexColor(activeTheme.WindowAppearance.BorderColor, Color.FromArgb(255, 43, 98, 79));
        }
        else
        {
            bg = ColorConversionHelper.ParseHexColor(_selected.CustomBackgroundHex, Color.FromArgb(255, 13, 45, 35));
            accent = ColorConversionHelper.ParseHexColor(_selected.CustomAccentHex, Color.FromArgb(255, 165, 87, 4));
            border = ColorConversionHelper.Blend(bg, accent, 0.25);
            text = ColorConversionHelper.IsLightColor(bg)
                ? Color.FromArgb(255, 9, 37, 28)
                : Color.FromArgb(255, 248, 234, 220);
        }

        PreviewWidgetBorder.Width = Math.Clamp(_selected.Width * 0.92, 180, 380);
        PreviewWidgetBorder.Height = Math.Clamp(_selected.Height * 0.88, 96, 220);
        PreviewWidgetBorder.CornerRadius = new CornerRadius(Math.Clamp(_selected.CornerRadius, 0, 28));
        PreviewWidgetBorder.Background = new SolidColorBrush(ColorConversionHelper.WithOpacity(bg, _selected.Opacity));
        PreviewWidgetBorder.BorderBrush = new SolidColorBrush(border);

        PreviewWidgetHeaderText.Text = _selected.Title;
        PreviewWidgetHeaderText.Foreground = new SolidColorBrush(accent);
        PreviewWidgetPrimaryText.Foreground = new SolidColorBrush(text);
        PreviewWidgetSubText.Foreground = new SolidColorBrush(text);

        (PreviewWidgetPrimaryText.Text, PreviewWidgetSubText.Text) = _selected.WidgetType switch
        {
            BuiltInWidgetType.Clock => (DateTime.Now.ToString("HH:mm:ss"), DateTime.Now.ToString("ddd, MMM d")),
            BuiltInWidgetType.Calendar => (DateTime.Now.ToString("MMM d"), DateTime.Now.ToString("dddd • yyyy")),
            BuiltInWidgetType.SystemMonitor => ("CPU 18% • RAM 46%", "Live telemetry while open"),
            BuiltInWidgetType.CpuMonitor => ("CPU 18%", "Shared telemetry feed"),
            BuiltInWidgetType.GpuMonitor => ("GPU Telemetry", "PDH engine counter"),
            BuiltInWidgetType.RamMonitor => ("RAM 46%", "Memory usage bar"),
            BuiltInWidgetType.NetworkMonitor => ("↓ 120 KB/s", "Active network adapters"),
            BuiltInWidgetType.Battery => ("88% • AC", "Power & Battery Saver state"),
            BuiltInWidgetType.MediaPlayer => ("Now Playing", "SMTC Prev / Play / Next"),
            BuiltInWidgetType.QuickNotes => ("Pinned Notes", "Synced with Quick Notes"),
            BuiltInWidgetType.Clipboard => ("Clipboard Feed", "Recent copied snippets"),
            _ => (_selected.WidgetType.ToString(), "Floating WinUI 3 surface")
        };

        UpdateTelemetryReadout();
    }

    private void UpdateTelemetryReadout()
    {
        var count = App.Services.DynamicIslandService.SharedMonitor.SubscriberCount;
        TelemetryHealthText.Text = $"Shared Monitor Subscribers: {count}";
    }

    private void SetStudioEnabled(bool enabled)
    {
        AddWidgetButton.IsEnabled = enabled;
        LaunchEnabledButton.IsEnabled = enabled;
        CloseAllLiveButton.IsEnabled = enabled;
        InspectorRoot.Opacity = enabled ? 1.0 : 0.55;
    }

    private void NewWidgetTypeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (NewWidgetTypeCombo.SelectedItem is BuiltInWidgetType type)
        {
            NewWidgetTitleBox.Text = GetDefaultTitleForType(type);
        }
    }

    private async void AddWidgetButton_Click(object sender, RoutedEventArgs e)
    {
        if (_widgetManager is null || NewWidgetTypeCombo.SelectedItem is not BuiltInWidgetType type)
        {
            return;
        }

        var existingCount = _widgetManager.Widgets.Count;
        var offset = (existingCount % 6) * 28;
        var (w, h) = GetDefaultSizeForType(type);
        var title = string.IsNullOrWhiteSpace(NewWidgetTitleBox.Text)
            ? GetDefaultTitleForType(type)
            : NewWidgetTitleBox.Text.Trim();

        var created = new DesktopWidgetConfig
        {
            Id = $"widget-{Guid.NewGuid().ToString("N")[..8]}",
            WidgetType = type,
            Title = title,
            IsEnabled = true,
            X = 36 + offset,
            Y = 36 + offset,
            Width = w,
            Height = h,
            Opacity = 0.90,
            CornerRadius = 14,
            AlwaysOnTop = false,
            FollowActiveTheme = true
        };

        await _widgetManager.SaveWidgetAsync(created);
        RefreshList(created.Id);
        StatusFooterText.Text = $"Added '{created.Title}' ({created.WidgetType}).";
    }

    private void WidgetsListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _isBinding) return;

        if (WidgetsListView.SelectedItem is WidgetListEntry entry)
        {
            _selected = CloneConfig(entry.Config);
            BindInspector();
        }
    }

    private void LaunchEnabledButton_Click(object sender, RoutedEventArgs e)
    {
        if (_widgetManager is null) return;

        var enabled = _widgetManager.Widgets.Where(w => w.IsEnabled).ToList();
        if (enabled.Count == 0)
        {
            StatusFooterText.Text = "No widgets are enabled. Enable at least one widget first.";
            return;
        }

        foreach (var w in enabled)
        {
            DesktopWidgetWindow.ShowOrUpdate(w, OnWidgetWindowMovedAsync);
        }

        RefreshList(_selected?.Id);
        StatusFooterText.Text = $"Launched {enabled.Count} enabled floating widget window(s).";
    }

    private void CloseAllLiveButton_Click(object sender, RoutedEventArgs e)
    {
        var count = DesktopWidgetWindow.OpenWidgetIds.Count;
        DesktopWidgetWindow.CloseAll();
        RefreshList(_selected?.Id);
        StatusFooterText.Text = count > 0
            ? $"Closed {count} floating widget window(s) and released telemetry subscriptions."
            : "No floating widget windows were open.";
    }

    private async void LaunchToggleButton_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null || _widgetManager is null) return;

        if (DesktopWidgetWindow.IsOpen(_selected.Id))
        {
            DesktopWidgetWindow.CloseWidget(_selected.Id);
            StatusFooterText.Text = $"Closed live widget '{_selected.Title}'.";
        }
        else
        {
            await PersistSelectedWidgetAsync();
            DesktopWidgetWindow.ShowOrUpdate(_selected, OnWidgetWindowMovedAsync);
            StatusFooterText.Text = $"Launched live floating widget '{_selected.Title}'. Drag header to reposition.";
        }

        RefreshList(_selected.Id);
    }

    private async void DeleteWidgetButton_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null || _widgetManager is null) return;

        var id = _selected.Id;
        var title = _selected.Title;
        DesktopWidgetWindow.CloseWidget(id);
        if (await _widgetManager.DeleteWidgetAsync(id))
        {
            _selected = null;
            RefreshList();
            StatusFooterText.Text = $"Deleted widget '{title}'.";
        }
    }

    private async void TitleTextBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_isBinding || _selected is null) return;
        _selected.Title = string.IsNullOrWhiteSpace(TitleTextBox.Text) ? _selected.WidgetType.ToString() : TitleTextBox.Text.Trim();
        await PersistAndSyncLiveAsync();
    }

    private async void BehaviorToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isBinding || _selected is null) return;

        _selected.IsEnabled = EnabledToggle.IsOn;
        _selected.AlwaysOnTop = AlwaysOnTopToggle.IsOn;
        _selected.FollowActiveTheme = FollowThemeToggle.IsOn;

        CustomBgTextBox.IsEnabled = !_selected.FollowActiveTheme;
        CustomAccentTextBox.IsEnabled = !_selected.FollowActiveTheme;

        await PersistAndSyncLiveAsync();
    }

    private async void CustomColorBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_isBinding || _selected is null) return;

        _selected.CustomBackgroundHex = string.IsNullOrWhiteSpace(CustomBgTextBox.Text) ? "#0D2D23" : CustomBgTextBox.Text.Trim();
        _selected.CustomAccentHex = string.IsNullOrWhiteSpace(CustomAccentTextBox.Text) ? "#A55704" : CustomAccentTextBox.Text.Trim();
        await PersistAndSyncLiveAsync();
    }

    private void GeometrySlider_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (!IsLoaded || _isBinding || _selected is null) return;

        _selected.X = PosXSlider.Value;
        _selected.Y = PosYSlider.Value;
        _selected.Width = WidthSlider.Value;
        _selected.Height = HeightSlider.Value;
        _selected.Opacity = Math.Round(OpacitySlider.Value, 2);
        _selected.CornerRadius = CornerRadiusSlider.Value;

        UpdateSliderHeaders();
        UpdatePreviewVisuals();

        if (DesktopWidgetWindow.IsOpen(_selected.Id))
        {
            DesktopWidgetWindow.ShowOrUpdate(_selected, OnWidgetWindowMovedAsync);
        }

        _saveDebounceTimer.Stop();
        _saveDebounceTimer.Start();
    }

    private async Task PersistAndSyncLiveAsync()
    {
        if (_selected is null) return;

        UpdatePreviewVisuals();
        if (DesktopWidgetWindow.IsOpen(_selected.Id))
        {
            DesktopWidgetWindow.ShowOrUpdate(_selected, OnWidgetWindowMovedAsync);
        }

        await PersistSelectedWidgetAsync();
    }

    private async Task PersistSelectedWidgetAsync()
    {
        if (_selected is null || _widgetManager is null) return;

        await _widgetManager.SaveWidgetAsync(_selected);
        StatusFooterText.Text = $"Saved '{_selected.Title}' at {DateTime.Now:HH:mm:ss}.";
    }

    private async Task OnWidgetWindowMovedAsync(DesktopWidgetConfig movedConfig)
    {
        if (_widgetManager is null) return;

        await _widgetManager.SaveWidgetAsync(movedConfig);
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_selected is not null && string.Equals(_selected.Id, movedConfig.Id, StringComparison.OrdinalIgnoreCase))
            {
                _selected.X = movedConfig.X;
                _selected.Y = movedConfig.Y;
                BindInspector();
            }
        });
    }

    private static string GetDefaultTitleForType(BuiltInWidgetType type) => type switch
    {
        BuiltInWidgetType.Clock => "Desktop Clock",
        BuiltInWidgetType.Calendar => "Calendar Date",
        BuiltInWidgetType.SystemMonitor => "System Monitor",
        BuiltInWidgetType.CpuMonitor => "CPU Load",
        BuiltInWidgetType.GpuMonitor => "GPU Load",
        BuiltInWidgetType.RamMonitor => "RAM Usage",
        BuiltInWidgetType.NetworkMonitor => "Network Speed",
        BuiltInWidgetType.MediaPlayer => "Now Playing",
        BuiltInWidgetType.QuickNotes => "Quick Notes",
        BuiltInWidgetType.Clipboard => "Clipboard Feed",
        BuiltInWidgetType.Battery => "Battery & Power",
        BuiltInWidgetType.Downloads => "Active Downloads",
        BuiltInWidgetType.DeveloperStatus => "Developer Activity",
        BuiltInWidgetType.GamingStats => "Gaming Telemetry",
        BuiltInWidgetType.Weather => "Weather",
        _ => type.ToString()
    };

    private static (double Width, double Height) GetDefaultSizeForType(BuiltInWidgetType type) => type switch
    {
        BuiltInWidgetType.Clock or BuiltInWidgetType.Calendar => (250, 126),
        BuiltInWidgetType.Battery => (248, 124),
        BuiltInWidgetType.MediaPlayer => (284, 126),
        BuiltInWidgetType.QuickNotes or BuiltInWidgetType.Clipboard => (272, 168),
        _ => (276, 156)
    };

    private async void ShareWidget_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null || XamlRoot is null) return;
        var json = AvoraShareHelper.SerializeWidget(_selected);
        var slug = new string(_selected.Title.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(slug)) slug = "widget";
        await AvoraShareHelper.ShowShareDialogAsync(
            XamlRoot,
            $"Share Widget: {_selected.Title}",
            json,
            $"avora-widget-{slug}");
        StatusFooterText.Text = $"Shared '{_selected.Title}' to clipboard.";
    }

    private async void ImportWidget_Click(object sender, RoutedEventArgs e)
    {
        if (_widgetManager is null || XamlRoot is null) return;
        var raw = await AvoraShareHelper.PromptImportJsonAsync(
            XamlRoot,
            "Import Shared Widget",
            "Add a widget shared by another Avora user via .json file or share code.");
        if (raw is null) return;

        if (!AvoraShareHelper.TryDeserializeWidget(raw, out var imported, out var error) || imported is null)
        {
            StatusFooterText.Text = error;
            return;
        }

        await _widgetManager.SaveWidgetAsync(imported);
        RefreshList(imported.Id);
        StatusFooterText.Text = $"Imported widget '{imported.Title}'!";
    }

    private static DesktopWidgetConfig CloneConfig(DesktopWidgetConfig w) => new()
    {
        Id = w.Id,
        WidgetType = w.WidgetType,
        Title = w.Title,
        IsEnabled = w.IsEnabled,
        X = w.X,
        Y = w.Y,
        Width = w.Width,
        Height = w.Height,
        Opacity = w.Opacity,
        CornerRadius = w.CornerRadius,
        AlwaysOnTop = w.AlwaysOnTop,
        FollowActiveTheme = w.FollowActiveTheme,
        CustomBackgroundHex = w.CustomBackgroundHex,
        CustomAccentHex = w.CustomAccentHex
    };
}
