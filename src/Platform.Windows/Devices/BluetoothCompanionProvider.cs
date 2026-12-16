using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using Windows.Devices.Radios;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Platform.Devices;

public sealed class BluetoothCompanionProvider : IBluetoothCompanionProvider
{
    private const string BatteryLevelKey = "System.Devices.BatteryLevel";
    private const string HandsFreeBatteryKey = "{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2";

    private readonly IDiagnosticLogger _logger;

    public BluetoothCompanionProvider(IDiagnosticLogger logger)
    {
        _logger = logger;
    }

    public static async Task<bool> IsBluetoothRadioEnabledAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var radios = await Radio.GetRadiosAsync();
            var btRadios = radios.Where(r => r.Kind == RadioKind.Bluetooth).ToList();
            if (btRadios.Count == 0)
            {
                return true; // If OS hides radio state, allow DeviceInformation query to decide via live handle verification
            }

            return btRadios.Any(r => r.State == RadioState.On);
        }
        catch
        {
            return true;
        }
    }

    public async Task<IReadOnlyList<BluetoothDeviceSummary>> GetConnectedDevicesAsync(CancellationToken cancellationToken = default)
    {
        if (!await IsBluetoothRadioEnabledAsync(cancellationToken).ConfigureAwait(false))
        {
            return [];
        }

        var results = new Dictionary<string, BluetoothDeviceSummary>(StringComparer.OrdinalIgnoreCase);
        var props = new[] { BatteryLevelKey, HandsFreeBatteryKey };

        await QuerySelectorAsync(
            BluetoothDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected),
            "Classic",
            isBle: false,
            props,
            results,
            cancellationToken).ConfigureAwait(false);

        await QuerySelectorAsync(
            BluetoothLEDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected),
            "BLE",
            isBle: true,
            props,
            results,
            cancellationToken).ConfigureAwait(false);

        return results.Values
            .OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private async Task QuerySelectorAsync(
        string selector,
        string transportKind,
        bool isBle,
        string[] requestedProperties,
        Dictionary<string, BluetoothDeviceSummary> output,
        CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            DeviceInformationCollection devices;
            try
            {
                devices = await DeviceInformation.FindAllAsync(selector, requestedProperties);
            }
            catch
            {
                devices = await DeviceInformation.FindAllAsync(selector);
            }

            for (var i = 0; i < devices.Count; i++)
            {
                var dev = devices[i];
                if (string.IsNullOrWhiteSpace(dev.Name) || !dev.IsEnabled) continue;

                // Windows 11 FindAllAsync can return cached offline paired entries; verify live ConnectionStatus.
                if (!await VerifyLiveConnectedAsync(dev.Id, isBle).ConfigureAwait(false))
                {
                    continue;
                }

                int? battery = null;
                if (TryExtractPercent(dev.Properties, BatteryLevelKey, out var pct1))
                {
                    battery = pct1;
                }
                else if (TryExtractPercent(dev.Properties, HandsFreeBatteryKey, out var pct2))
                {
                    battery = pct2;
                }

                output[dev.Name] = new BluetoothDeviceSummary(dev.Id, dev.Name, true, battery, transportKind);
            }
        }
        catch (Exception ex)
        {
            _logger.Warning(nameof(BluetoothCompanionProvider), $"Bluetooth {transportKind} query unavailable: {ex.Message}");
        }
    }

    private static async Task<bool> VerifyLiveConnectedAsync(string deviceId, bool isBle)
    {
        try
        {
            if (isBle)
            {
                using var ble = await BluetoothLEDevice.FromIdAsync(deviceId);
                return ble is { ConnectionStatus: BluetoothConnectionStatus.Connected };
            }

            using var classic = await BluetoothDevice.FromIdAsync(deviceId);
            return classic is { ConnectionStatus: BluetoothConnectionStatus.Connected };
        }
        catch
        {
            return false;
        }
    }

    private static bool TryExtractPercent(IReadOnlyDictionary<string, object> props, string key, out int percent)
    {
        percent = 0;
        if (props.TryGetValue(key, out var val) && val is not null)
        {
            try
            {
                var num = Convert.ToInt32(val);
                if (num is >= 0 and <= 100)
                {
                    percent = num;
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        return false;
    }
}
