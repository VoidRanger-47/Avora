using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.App.Views;

public sealed class BluetoothDeviceRow
{
    public string DeviceId { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string TransportSummary { get; init; } = string.Empty;
    public string BatterySummary { get; init; } = string.Empty;
}

public sealed class PairedDeviceRow
{
    public string DeviceId { get; init; } = string.Empty;
    public string HeaderTitle { get; init; } = string.Empty;
    public string EndpointSummary { get; init; } = string.Empty;
    public string FingerprintSummary { get; init; } = string.Empty;
    public bool AllowClipboardSync { get; init; }
    public bool AllowFileTransfer { get; init; }
    public bool AllowNotificationMirror { get; init; }
}

public sealed class SmartDeviceRow
{
    public string DeviceId { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string StatusSummary { get; init; } = string.Empty;
    public bool IsOn { get; init; }
}

public sealed partial class DeviceHubPage : Page
{
    private IBluetoothCompanionProvider? _bluetoothProvider;
    private IPairedDeviceManager? _pairedManager;
    private ISmartDeviceHub? _smartHub;
    private ILanCompanionTransport? _lanTransport;
    private bool _isBinding;

    public DeviceHubPage()
    {
        InitializeComponent();
        Loaded += async (_, _) => await InitializeAndRefreshAsync();
        Unloaded += (_, _) =>
        {
            if (_lanTransport is not null)
            {
                _lanTransport.StatusChanged -= OnLanStatusChanged;
            }
        };
    }

    private void ResolveServices()
    {
        _bluetoothProvider = App.Services.ResolvePhaseService<IBluetoothCompanionProvider>()
                             ?? App.Services.DynamicIslandService.BluetoothProvider;
        _pairedManager = App.Services.ResolvePhaseService<IPairedDeviceManager>();
        _smartHub = App.Services.ResolvePhaseService<ISmartDeviceHub>();
        var nextTransport = App.Services.ResolvePhaseService<ILanCompanionTransport>();
        if (!ReferenceEquals(_lanTransport, nextTransport))
        {
            if (_lanTransport is not null) _lanTransport.StatusChanged -= OnLanStatusChanged;
            _lanTransport = nextTransport;
            if (_lanTransport is not null) _lanTransport.StatusChanged += OnLanStatusChanged;
        }
    }

    private async Task InitializeAndRefreshAsync()
    {
        ResolveServices();

        if (_pairedManager is not null)
        {
            await _pairedManager.LoadAsync();
        }

        if (_smartHub is not null)
        {
            await _smartHub.LoadAsync();
        }

        PairDeviceButton.IsEnabled = _pairedManager is not null;
        AddSmartDeviceButton.IsEnabled = _smartHub is not null;

        await RefreshBluetoothAsync();
        BindPairedDevices();
        BindSmartDevices();
        RefreshLanStatusUi(_lanTransport?.Status);

        if (_pairedManager is null || _smartHub is null)
        {
            StatusText.Text = "One or more Phase 6 device services are not registered in AppServices yet.";
        }
    }

    private async Task RefreshBluetoothAsync()
    {
        if (_bluetoothProvider is null)
        {
            BluetoothList.ItemsSource = Array.Empty<BluetoothDeviceRow>();
            NoBluetoothText.Visibility = Visibility.Visible;
            return;
        }

        var devices = await _bluetoothProvider.GetConnectedDevicesAsync();
        var rows = devices.Select(d => new BluetoothDeviceRow
        {
            DeviceId = d.DeviceId,
            Name = d.Name,
            TransportSummary = $"{d.TransportKind} • {d.DeviceId}",
            BatterySummary = d.BatteryPercent is int pct ? $"Battery {pct}%" : "Battery N/A"
        }).ToList();

        BluetoothList.ItemsSource = rows;
        NoBluetoothText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void BindPairedDevices()
    {
        _isBinding = true;
        try
        {
            var devices = _pairedManager?.Devices ?? [];
            var rows = devices.Select(d => new PairedDeviceRow
            {
                DeviceId = d.DeviceId,
                HeaderTitle = $"{d.DeviceName} ({d.Platform})",
                EndpointSummary = $"{d.LocalEndpoint} • {(d.IsConnected ? "LAN Connected" : "Awaiting LAN Companion")}",
                FingerprintSummary = d.PairingFingerprint,
                AllowClipboardSync = d.AllowClipboardSync,
                AllowFileTransfer = d.AllowFileTransfer,
                AllowNotificationMirror = d.AllowNotificationMirror
            }).ToList();

            PairedDevicesList.ItemsSource = rows;
            NoPairedDevicesText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        finally
        {
            _isBinding = false;
        }
    }

    private void BindSmartDevices()
    {
        _isBinding = true;
        try
        {
            var devices = _smartHub?.Devices ?? [];
            var rows = devices.Select(d => new SmartDeviceRow
            {
                DeviceId = d.DeviceId,
                Title = $"{d.Name} ({d.Category})",
                StatusSummary = d.StatusSummary,
                IsOn = d.IsOn
            }).ToList();

            SmartDevicesList.ItemsSource = rows;
            NoSmartDevicesText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        finally
        {
            _isBinding = false;
        }
    }

    private async void RefreshAll_Click(object sender, RoutedEventArgs e)
    {
        await InitializeAndRefreshAsync();
        StatusText.Text = "Refreshed Bluetooth peripherals, paired devices, and smart devices.";
    }

    private async void PairDevice_Click(object sender, RoutedEventArgs e)
    {
        if (_pairedManager is null) return;

        var platform = (PairPlatformCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Android";
        try
        {
            var paired = await _pairedManager.PairLocalDeviceAsync(
                PairDeviceNameBox.Text,
                platform,
                PairEndpointBox.Text);

            PairDeviceNameBox.Text = string.Empty;
            PairEndpointBox.Text = string.Empty;
            BindPairedDevices();
            StatusText.Text = $"Paired '{paired.DeviceName}' locally ({paired.PairingFingerprint[..Math.Min(28, paired.PairingFingerprint.Length)]}...).";
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
        }
    }

    private async void ClipboardPermission_Toggled(object sender, RoutedEventArgs e)
        => await HandlePermissionToggleAsync(sender, PermissionField.Clipboard);

    private async void FilePermission_Toggled(object sender, RoutedEventArgs e)
        => await HandlePermissionToggleAsync(sender, PermissionField.Files);

    private async void NotificationPermission_Toggled(object sender, RoutedEventArgs e)
        => await HandlePermissionToggleAsync(sender, PermissionField.Notifications);

    private enum PermissionField
    {
        Clipboard,
        Files,
        Notifications
    }

    private async Task HandlePermissionToggleAsync(object sender, PermissionField field)
    {
        if (!IsLoaded || _isBinding || _pairedManager is null ||
            sender is not ToggleSwitch { IsLoaded: true, Tag: string deviceId } toggle)
        {
            return;
        }

        var existing = _pairedManager.Devices.FirstOrDefault(d => d.DeviceId == deviceId);
        if (existing is null) return;

        var clipboard = field == PermissionField.Clipboard ? toggle.IsOn : existing.AllowClipboardSync;
        var files = field == PermissionField.Files ? toggle.IsOn : existing.AllowFileTransfer;
        var notifications = field == PermissionField.Notifications ? toggle.IsOn : existing.AllowNotificationMirror;

        if (clipboard == existing.AllowClipboardSync &&
            files == existing.AllowFileTransfer &&
            notifications == existing.AllowNotificationMirror)
        {
            return;
        }

        await _pairedManager.UpdatePermissionsAsync(deviceId, clipboard, files, notifications);
        StatusText.Text = $"Updated {field} permission for '{existing.DeviceName}' -> {(toggle.IsOn ? "Allowed" : "Disabled")}.";
    }

    private async void RevokeDevice_Click(object sender, RoutedEventArgs e)
    {
        if (_pairedManager is null || sender is not Button { Tag: string deviceId }) return;

        if (await _pairedManager.RevokeDeviceAsync(deviceId))
        {
            BindPairedDevices();
            StatusText.Text = $"Revoked local pairing for device '{deviceId}'.";
        }
    }

    private async void AddSmartDevice_Click(object sender, RoutedEventArgs e)
    {
        if (_smartHub is null) return;

        var category = (SmartCategoryCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Light";
        try
        {
            var item = new SmartHomeDeviceItem
            {
                Name = SmartNameBox.Text,
                Category = category,
                Provider = "Local Adapter",
                IsOn = false
            };

            await _smartHub.SaveDeviceAsync(item);
            SmartNameBox.Text = string.Empty;
            BindSmartDevices();
            StatusText.Text = $"Registered smart device '{item.Name}' ({item.Category}).";
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
        }
    }

    private async void SmartDevice_Toggled(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isBinding || _smartHub is null ||
            sender is not ToggleSwitch { IsLoaded: true, Tag: string deviceId } toggle)
        {
            return;
        }

        var existing = _smartHub.Devices.FirstOrDefault(d => d.DeviceId == deviceId);
        if (existing is null || existing.IsOn == toggle.IsOn) return;

        existing.IsOn = toggle.IsOn;
        await _smartHub.SaveDeviceAsync(existing);
        BindSmartDevices();
        StatusText.Text = $"Updated '{existing.Name}' state -> {(existing.IsOn ? "On" : "Off")}.";
    }

    private async void ToggleLanServer_Click(object sender, RoutedEventArgs e)
    {
        if (_lanTransport is null)
        {
            StatusText.Text = "ILanCompanionTransport is unavailable.";
            return;
        }

        if (_lanTransport.Status.IsListening)
        {
            await _lanTransport.StopAsync();
            RefreshLanStatusUi(_lanTransport.Status);
            StatusText.Text = "Stopped LAN companion listener.";
            return;
        }

        if (!int.TryParse(LanPortBox.Text?.Trim(), out var port) || port < 1024 || port > 65535)
        {
            port = 45843;
            LanPortBox.Text = port.ToString();
        }

        var localhostOnly = LanLocalhostCheck.IsChecked == true;
        await _lanTransport.StartAsync(port, localhostOnly);
        RefreshLanStatusUi(_lanTransport.Status);
        StatusText.Text = _lanTransport.Status.LastEventMessage;
    }

    private void OnLanStatusChanged(object? sender, LanCompanionStatus status) =>
        DispatcherQueue.TryEnqueue(() =>
        {
            RefreshLanStatusUi(status);
            BindPairedDevices();
        });

    private void RefreshLanStatusUi(LanCompanionStatus? status)
    {
        if (status is null)
        {
            ToggleLanServerButton.IsEnabled = false;
            LanServerStatusText.Text = "LAN Companion transport unavailable.";
            return;
        }

        ToggleLanServerButton.IsEnabled = true;
        ToggleLanServerButton.Content = status.IsListening ? "Stop LAN Listener" : "Start LAN Listener";
        LanServerStatusText.Text = status.IsListening
            ? $"Active on port {status.Port} • {status.ActiveAuthenticatedClients} connected client(s) • {status.LastEventMessage}"
            : (status.LastEventMessage.StartsWith("Idle", StringComparison.OrdinalIgnoreCase)
                ? status.LastEventMessage
                : $"Idle — {status.LastEventMessage}");
    }

    private async void RemoveSmartDevice_Click(object sender, RoutedEventArgs e)
    {
        if (_smartHub is null || sender is not Button { Tag: string deviceId }) return;

        if (await _smartHub.DeleteDeviceAsync(deviceId))
        {
            BindSmartDevices();
            StatusText.Text = $"Removed smart device '{deviceId}'.";
        }
    }
}
