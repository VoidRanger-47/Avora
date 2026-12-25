using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;
using WinPersonalization.Ecosystem;

namespace WinPersonalization.App.Views;

public sealed partial class GamingPage : Page
{
    private IGameDetectionService? _gameDetection;
    private GameDetectionService? _concreteDetector;
    private ISharedSystemMonitorService? _sharedMonitor;
    private IDisposable? _telemetryLease;
    private IReadOnlyList<ThemeManifest> _themes = [];
    private IReadOnlyList<DynamicIslandPreset> _presets = [];
    private string? _editingProfileId;

    public GamingPage()
    {
        InitializeComponent();
        Loaded += OnPageLoaded;
        Unloaded += OnPageUnloaded;
    }

    private async void OnPageLoaded(object sender, RoutedEventArgs e)
    {
        _gameDetection = App.Services.ResolvePhaseService<IGameDetectionService>();
        _concreteDetector = _gameDetection as GameDetectionService;
        _sharedMonitor = App.Services.DynamicIslandService.SharedMonitor;

        if (_sharedMonitor is not null)
        {
            _sharedMonitor.SnapshotUpdated += OnTelemetryUpdated;
            _telemetryLease ??= _sharedMonitor.AcquireSubscription();
        }

        if (_gameDetection is not null)
        {
            _gameDetection.ActiveGameChanged += OnActiveGameChanged;
            await _gameDetection.LoadAsync();
        }
        else
        {
            ShowStatus("IGameDetectionService is not registered in AppServices.", InfoBarSeverity.Warning);
        }

        await LoadPickersAsync();
        RefreshProfiles();
        RefreshTelemetryUi();
        UpdateHudButtonLabel();
    }

    private void OnPageUnloaded(object sender, RoutedEventArgs e)
    {
        if (_sharedMonitor is not null)
        {
            _sharedMonitor.SnapshotUpdated -= OnTelemetryUpdated;
        }

        if (_gameDetection is not null)
        {
            _gameDetection.ActiveGameChanged -= OnActiveGameChanged;
        }

        _telemetryLease?.Dispose();
        _telemetryLease = null;
    }

    private async Task LoadPickersAsync()
    {
        _themes = await App.Services.ThemeEngine.GetAllThemesAsync();
        _presets = await App.Services.DynamicIslandService.GetPresetsAsync();

        ThemeCombo.ItemsSource = _themes;
        IslandPresetCombo.ItemsSource = _presets;
        if (ThemeCombo.SelectedIndex < 0 && _themes.Count > 0) ThemeCombo.SelectedIndex = 0;
        if (IslandPresetCombo.SelectedIndex < 0 && _presets.Count > 0) IslandPresetCombo.SelectedIndex = 0;
    }

    private void OnTelemetryUpdated(object? sender, SystemTelemetrySnapshot e) =>
        DispatcherQueue.TryEnqueue(RefreshTelemetryUi);

    private void OnActiveGameChanged(object? sender, GameProfile? e)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            RefreshProfiles();
            RefreshTelemetryUi();
            UpdateHudButtonLabel();
        });
    }

    private void RefreshTelemetryUi()
    {
        if (_sharedMonitor is null)
        {
            return;
        }

        var snapshot = _sharedMonitor.LatestSnapshot;
        var state = _concreteDetector?.BuildHudState(snapshot) ?? new GamingHudState(
            false,
            null,
            snapshot.CpuPercent,
            snapshot.GpuPercent,
            snapshot.RamPercent,
            snapshot.TemperatureCelsius,
            snapshot.TemperatureStatusNote,
            snapshot.NetworkDownloadKbps,
            GameDetectionService.DefaultFpsCapabilityNote);

        ActiveGamePillText.Text = state.IsGameSessionActive
            ? $"Session: {state.ActiveGameName}"
            : "Session: Idle";

        EndSessionButton.IsEnabled = state.IsGameSessionActive;
        CpuMetricText.Text = $"{state.CpuPercent:F1}%";
        GpuMetricText.Text = state.GpuPercent is not null ? $"{state.GpuPercent.Value:F1}%" : "N/A";
        RamMetricText.Text = $"{state.RamPercent:F1}%";
        TempMetricText.Text = state.TemperatureCelsius is not null ? $"{state.TemperatureCelsius.Value:F1}°C" : "N/A";
        TempNoteText.Text = state.TemperatureNote;
        NetMetricText.Text = state.NetworkDownKbps >= 1024
            ? $"{state.NetworkDownKbps / 1024.0:F1} MB/s"
            : $"{state.NetworkDownKbps:F0} KB/s";
        FpsCapabilityText.Text = state.FpsCapabilityNote;

        var suppression = App.Services.ActivityEngine.IsSuppressedByEnvironment
            ? "Fullscreen suppression active (D3D/Presentation mode detected)"
            : "No fullscreen D3D lock detected right now";
        FullscreenMonitorStatusText.Text = $"Fullscreen monitor: {suppression}";
    }

    private void RefreshProfiles()
    {
        if (_gameDetection is null)
        {
            ProfilesList.ItemsSource = Array.Empty<GameProfileRow>();
            return;
        }

        var activeId = _gameDetection.ActiveGame?.Id;
        var accentBrush = new SolidColorBrush(Color.FromArgb(255, 165, 87, 4));
        var neutralBrush = Helpers.ThemeResourceHelper.ResolveBrush(
            this,
            "StudioCardBorderBrush",
            new SolidColorBrush(Color.FromArgb(80, 148, 163, 184)));

        var rows = _gameDetection.Profiles.Select(p =>
        {
            var isActive = string.Equals(p.Id, activeId, StringComparison.OrdinalIgnoreCase);
            return new GameProfileRow(
                p.Id,
                isActive ? $"{p.GameName} (Active)" : p.GameName,
                p.ProcessName,
                $"Process: {p.ProcessName} • Theme: {p.ThemeId}",
                $"HUD: {(p.EnableGamingHud ? "On" : "Off")} • Focus: {(p.SuppressNotifications ? "On" : "Off")} • Reduced Motion: {(p.ReduceAnimations ? "On" : "Off")}",
                isActive ? accentBrush : neutralBrush);
        }).ToList();

        ProfilesList.ItemsSource = rows;
    }

    private async void SaveProfile_Click(object sender, RoutedEventArgs e)
    {
        if (_gameDetection is null)
        {
            return;
        }

        var gameName = GameNameBox.Text?.Trim() ?? string.Empty;
        var processName = ProcessNameBox.Text?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(gameName) || string.IsNullOrWhiteSpace(processName))
        {
            ShowStatus("Provide both a Game Name and an Executable Name (e.g., eldenring.exe).", InfoBarSeverity.Warning);
            return;
        }

        var themeId = (ThemeCombo.SelectedItem as ThemeManifest)?.Id ?? "obsidian-linear";
        var presetId = (IslandPresetCombo.SelectedItem as DynamicIslandPreset)?.Id ?? "minimal-glass-capsule";

        var profile = new GameProfile
        {
            Id = string.IsNullOrWhiteSpace(_editingProfileId) ? Guid.NewGuid().ToString("N")[..10] : _editingProfileId,
            GameName = gameName,
            ProcessName = processName,
            ThemeId = themeId,
            IslandPresetId = presetId,
            EnableGamingHud = EnableHudToggle.IsOn,
            SuppressNotifications = SuppressNotificationsToggle.IsOn,
            ReduceAnimations = ReduceAnimationsToggle.IsOn
        };

        await _gameDetection.SaveProfileAsync(profile);
        _editingProfileId = null;
        ClearForm();
        RefreshProfiles();
        ShowStatus($"Saved profile for {profile.GameName} ({profile.ProcessName}).", InfoBarSeverity.Success);
    }

    private void ClearForm_Click(object sender, RoutedEventArgs e) => ClearForm();

    private void ClearForm()
    {
        _editingProfileId = null;
        GameNameBox.Text = string.Empty;
        ProcessNameBox.Text = string.Empty;
        EnableHudToggle.IsOn = true;
        SuppressNotificationsToggle.IsOn = true;
        ReduceAnimationsToggle.IsOn = true;
    }

    private void SimulateLaunch_Click(object sender, RoutedEventArgs e)
    {
        if (_gameDetection is null || (sender as FrameworkElement)?.Tag is not string processName)
        {
            return;
        }

        var activated = _gameDetection.EvaluateForegroundProcess(processName);
        if (activated is not null)
        {
            ShowStatus($"Activated game session '{activated.GameName}'. Theme/Focus changes will roll back when the session ends.", InfoBarSeverity.Success);
        }

        RefreshProfiles();
        RefreshTelemetryUi();
        UpdateHudButtonLabel();
    }

    private void EditProfile_Click(object sender, RoutedEventArgs e)
    {
        if (_gameDetection is null || (sender as FrameworkElement)?.Tag is not string profileId)
        {
            return;
        }

        var found = _gameDetection.Profiles.FirstOrDefault(p => string.Equals(p.Id, profileId, StringComparison.OrdinalIgnoreCase));
        if (found is null)
        {
            return;
        }

        _editingProfileId = found.Id;
        GameNameBox.Text = found.GameName;
        ProcessNameBox.Text = found.ProcessName;
        ThemeCombo.SelectedItem = _themes.FirstOrDefault(t => string.Equals(t.Id, found.ThemeId, StringComparison.OrdinalIgnoreCase));
        IslandPresetCombo.SelectedItem = _presets.FirstOrDefault(p => string.Equals(p.Id, found.IslandPresetId, StringComparison.OrdinalIgnoreCase));
        EnableHudToggle.IsOn = found.EnableGamingHud;
        SuppressNotificationsToggle.IsOn = found.SuppressNotifications;
        ReduceAnimationsToggle.IsOn = found.ReduceAnimations;
    }

    private async void DeleteProfile_Click(object sender, RoutedEventArgs e)
    {
        if (_gameDetection is null || (sender as FrameworkElement)?.Tag is not string profileId)
        {
            return;
        }

        if (await _gameDetection.DeleteProfileAsync(profileId))
        {
            RefreshProfiles();
            RefreshTelemetryUi();
            ShowStatus("Deleted game profile.", InfoBarSeverity.Informational);
        }
    }

    private void CheckForeground_Click(object sender, RoutedEventArgs e)
    {
        if (_gameDetection is null)
        {
            return;
        }

        var fg = GameDetectionService.TryGetForegroundProcessExecutableName();
        var matched = _gameDetection.EvaluateForegroundProcess(fg);
        RefreshProfiles();
        RefreshTelemetryUi();
        UpdateHudButtonLabel();

        ShowStatus(
            matched is not null
                ? $"Detected configured game executable '{fg}' -> activated '{matched.GameName}'."
                : $"Foreground process '{fg ?? "None"}' does not match any saved game profile.",
            InfoBarSeverity.Informational);
    }

    private void EndSession_Click(object sender, RoutedEventArgs e)
    {
        if (_gameDetection is null)
        {
            return;
        }

        _gameDetection.EvaluateForegroundProcess("explorer.exe");
        RefreshProfiles();
        RefreshTelemetryUi();
        UpdateHudButtonLabel();
        ShowStatus("Ended active game session and rolled back previous desktop appearance.", InfoBarSeverity.Success);
    }

    private void ToggleHud_Click(object sender, RoutedEventArgs e)
    {
        var hud = App.Services.GamingHud;
        if (hud is null)
        {
            ShowStatus("Gaming HUD window controller is not initialized.", InfoBarSeverity.Warning);
            return;
        }

        if (hud.IsShowing)
        {
            hud.HideHud();
        }
        else
        {
            hud.ShowHud();
        }

        UpdateHudButtonLabel();
    }

    private void UpdateHudButtonLabel()
    {
        var showing = App.Services.GamingHud?.IsShowing ?? false;
        ToggleHudButton.Content = showing ? "Hide Gaming HUD" : "Show Gaming HUD";
    }

    private void RefreshTelemetry_Click(object sender, RoutedEventArgs e) => RefreshTelemetryUi();
    private void RefreshProfiles_Click(object sender, RoutedEventArgs e) => RefreshProfiles();

    private void ConnectFpsStream_Click(object sender, RoutedEventArgs e)
    {
        var fpsProvider = App.Services.ResolvePhaseService<IFpsTelemetryProvider>();
        if (fpsProvider is null)
        {
            ShowStatus("IFpsTelemetryProvider unavailable.", InfoBarSeverity.Warning);
            return;
        }

        var path = PresentMonCsvBox.Text?.Trim();
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            ShowStatus("Provide a valid existing PresentMon CSV output file path first.", InfoBarSeverity.Warning);
            return;
        }

        fpsProvider.ConfigureTelemetrySource(path);
        RefreshTelemetryUi();
        ShowStatus(fpsProvider.CapabilityNote, InfoBarSeverity.Success);
    }

    private void ClearFpsStream_Click(object sender, RoutedEventArgs e)
    {
        var fpsProvider = App.Services.ResolvePhaseService<IFpsTelemetryProvider>();
        fpsProvider?.ConfigureTelemetrySource(null);
        PresentMonCsvBox.Text = string.Empty;
        RefreshTelemetryUi();
        ShowStatus("Cleared external PresentMon CSV telemetry stream.", InfoBarSeverity.Informational);
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusInfoBar.Severity = severity;
        StatusInfoBar.Message = message;
        StatusInfoBar.IsOpen = true;
    }
}

public sealed record GameProfileRow(
    string Id,
    string GameName,
    string ProcessName,
    string ProcessLine,
    string OptionsLine,
    Brush BorderBrush);
