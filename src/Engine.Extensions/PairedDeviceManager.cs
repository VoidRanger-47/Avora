using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using WinPersonalization.Core;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Extensions;

/// <summary>
/// Local-first paired device registry persisted under %LocalAppData%\WinPersonalizationPlaceholder\devices\.
/// Generates SHA-256 pairing fingerprints and enforces explicit per-device permission flags.
/// Note: Live remote Android client transport (clipboard, file transfer, notification mirror)
/// requires the companion Android application connected over encrypted local LAN.
/// </summary>
public sealed partial class PairedDeviceManager : IPairedDeviceManager
{
    public const string CompanionTransportNotice =
        "Local pairing registry only. Live remote Android client transport requires the companion app over local LAN.";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private static readonly string[] ForbiddenEndpointSchemes =
        ["javascript:", "vbscript:", "powershell:", "cmd:", "mshta:", "file:"];

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly IDiagnosticLogger? _logger;
    private readonly List<PairedDeviceDescriptor> _devices = [];

    public PairedDeviceManager(IDiagnosticLogger? logger = null, string? devicesDirectoryPath = null)
    {
        _logger = logger;
        DevicesDirectoryPath = string.IsNullOrWhiteSpace(devicesDirectoryPath)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                AppMetadata.LocalDataFolderName,
                "devices")
            : devicesDirectoryPath;
        RegistryFilePath = Path.Combine(DevicesDirectoryPath, "paired-devices.json");
        Directory.CreateDirectory(DevicesDirectoryPath);
    }

    public string DevicesDirectoryPath { get; }
    public string RegistryFilePath { get; }

    public IReadOnlyList<PairedDeviceDescriptor> Devices
    {
        get
        {
            lock (_devices)
            {
                return _devices.Select(CloneDescriptor).ToList();
            }
        }
    }

    public event EventHandler? DevicesChanged;

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            List<PairedDeviceDescriptor> loaded = [];
            if (File.Exists(RegistryFilePath))
            {
                loaded = await ReadWithBackupFallbackAsync(cancellationToken).ConfigureAwait(false);
            }

            lock (_devices)
            {
                _devices.Clear();
                foreach (var item in loaded)
                {
                    if (!string.IsNullOrWhiteSpace(item.DeviceId) && !string.IsNullOrWhiteSpace(item.DeviceName))
                    {
                        // Remote companion connections are never assumed live on cold startup.
                        item.IsConnected = false;
                        _devices.Add(item);
                    }
                }
            }
        }
        finally
        {
            _gate.Release();
        }

        DevicesChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task<PairedDeviceDescriptor> PairLocalDeviceAsync(
        string deviceName,
        string platform,
        string localEndpoint,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(deviceName) || deviceName.Trim().Length > 80)
        {
            throw new ArgumentException("Device name is required and must not exceed 80 characters.", nameof(deviceName));
        }

        var trimmedName = deviceName.Trim();
        var trimmedPlatform = string.IsNullOrWhiteSpace(platform) ? "Android" : platform.Trim();
        if (trimmedPlatform.Length > 32)
        {
            throw new ArgumentException("Platform name must not exceed 32 characters.", nameof(platform));
        }

        var trimmedEndpoint = (localEndpoint ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmedEndpoint) || !IsSafeLocalEndpoint(trimmedEndpoint))
        {
            throw new ArgumentException(
                "A valid local LAN endpoint (e.g., 192.168.1.42:8443 or phone.local:8443) is required.",
                nameof(localEndpoint));
        }

        var deviceId = Guid.NewGuid().ToString("N")[..12];
        var pairedAt = DateTimeOffset.UtcNow;
        var fingerprint = ComputePairingFingerprint(deviceId, trimmedName, trimmedPlatform, trimmedEndpoint, pairedAt);

        var descriptor = new PairedDeviceDescriptor
        {
            DeviceId = deviceId,
            DeviceName = trimmedName,
            Platform = trimmedPlatform,
            LocalEndpoint = trimmedEndpoint,
            PairingFingerprint = fingerprint,
            IsConnected = false, // Requires companion app active on local LAN.
            BatteryPercent = null,
            AllowClipboardSync = false,
            AllowFileTransfer = false,
            AllowNotificationMirror = false,
            PairedAtUtc = pairedAt
        };

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await EnsureLoadedUnlockedAsync(cancellationToken).ConfigureAwait(false);
            lock (_devices)
            {
                _devices.Add(descriptor);
            }

            await PersistAtomicallyUnlockedAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }

        _logger?.Info(nameof(PairedDeviceManager),
            $"Paired local device '{descriptor.DeviceName}' ({descriptor.Platform}) with SHA256 fingerprint {descriptor.PairingFingerprint}. {CompanionTransportNotice}");
        DevicesChanged?.Invoke(this, EventArgs.Empty);
        return CloneDescriptor(descriptor);
    }

    public async Task UpdatePermissionsAsync(
        string deviceId,
        bool allowClipboard,
        bool allowFiles,
        bool allowNotifications,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
        {
            throw new ArgumentException("DeviceId is required.", nameof(deviceId));
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await EnsureLoadedUnlockedAsync(cancellationToken).ConfigureAwait(false);
            PairedDeviceDescriptor? target;
            lock (_devices)
            {
                target = _devices.FirstOrDefault(d => string.Equals(d.DeviceId, deviceId, StringComparison.OrdinalIgnoreCase));
                if (target is null)
                {
                    throw new KeyNotFoundException($"Paired device '{deviceId}' was not found.");
                }

                target.AllowClipboardSync = allowClipboard;
                target.AllowFileTransfer = allowFiles;
                target.AllowNotificationMirror = allowNotifications;
            }

            await PersistAtomicallyUnlockedAsync(cancellationToken).ConfigureAwait(false);
            _logger?.Info(nameof(PairedDeviceManager),
                $"Updated permissions for '{target.DeviceName}' ({target.DeviceId}): Clipboard={allowClipboard}, Files={allowFiles}, Notifications={allowNotifications}.");
        }
        finally
        {
            _gate.Release();
        }

        DevicesChanged?.Invoke(this, EventArgs.Empty);
    }

    public Task UpdateConnectionStateAsync(
        string deviceId,
        bool isConnected,
        int? batteryPercent,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
        {
            return Task.CompletedTask;
        }

        var changed = false;
        lock (_devices)
        {
            var target = _devices.FirstOrDefault(d => string.Equals(d.DeviceId, deviceId, StringComparison.OrdinalIgnoreCase));
            if (target is not null)
            {
                if (target.IsConnected != isConnected || target.BatteryPercent != batteryPercent)
                {
                    target.IsConnected = isConnected;
                    target.BatteryPercent = batteryPercent;
                    changed = true;
                }
            }
        }

        if (changed)
        {
            DevicesChanged?.Invoke(this, EventArgs.Empty);
        }

        return Task.CompletedTask;
    }

    public async Task<bool> RevokeDeviceAsync(string deviceId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
        {
            return false;
        }

        bool removed;
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await EnsureLoadedUnlockedAsync(cancellationToken).ConfigureAwait(false);
            lock (_devices)
            {
                var idx = _devices.FindIndex(d => string.Equals(d.DeviceId, deviceId, StringComparison.OrdinalIgnoreCase));
                if (idx < 0)
                {
                    return false;
                }

                var target = _devices[idx];
                _devices.RemoveAt(idx);
                removed = true;
                _logger?.Info(nameof(PairedDeviceManager), $"Revoked paired device '{target.DeviceName}' ({target.DeviceId}).");
            }

            if (removed)
            {
                await PersistAtomicallyUnlockedAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            _gate.Release();
        }

        DevicesChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public static string ComputePairingFingerprint(
        string deviceId,
        string deviceName,
        string platform,
        string localEndpoint,
        DateTimeOffset pairedAtUtc)
    {
        var entropy = RandomNumberGenerator.GetBytes(16);
        var material = $"{deviceId}|{deviceName}|{platform}|{localEndpoint}|{pairedAtUtc:O}|{Convert.ToHexString(entropy)}";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(material));
        return "SHA256:" + string.Join(":", hash.Select(b => b.ToString("X2")));
    }

    private static bool IsSafeLocalEndpoint(string endpoint)
    {
        if (endpoint.Length > 128 || endpoint.Any(char.IsControl))
        {
            return false;
        }

        if (ForbiddenEndpointSchemes.Any(s => endpoint.Contains(s, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        return SafeEndpointRegex().IsMatch(endpoint);
    }

    private async Task EnsureLoadedUnlockedAsync(CancellationToken cancellationToken)
    {
        lock (_devices)
        {
            if (_devices.Count > 0 || !File.Exists(RegistryFilePath))
            {
                return;
            }
        }

        var loaded = await ReadWithBackupFallbackAsync(cancellationToken).ConfigureAwait(false);
        lock (_devices)
        {
            if (_devices.Count == 0)
            {
                foreach (var item in loaded)
                {
                    item.IsConnected = false;
                    _devices.Add(item);
                }
            }
        }
    }

    private async Task<List<PairedDeviceDescriptor>> ReadWithBackupFallbackAsync(CancellationToken cancellationToken)
    {
        try
        {
            var json = await File.ReadAllTextAsync(RegistryFilePath, cancellationToken).ConfigureAwait(false);
            return JsonSerializer.Deserialize<List<PairedDeviceDescriptor>>(json, SerializerOptions) ?? [];
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            _logger?.Warning(nameof(PairedDeviceManager), $"Primary device registry unreadable ({ex.Message}); trying backup.");
            var backupPath = RegistryFilePath + ".bak";
            if (File.Exists(backupPath))
            {
                try
                {
                    var backupJson = await File.ReadAllTextAsync(backupPath, cancellationToken).ConfigureAwait(false);
                    return JsonSerializer.Deserialize<List<PairedDeviceDescriptor>>(backupJson, SerializerOptions) ?? [];
                }
                catch (Exception backupEx)
                {
                    _logger?.Error(nameof(PairedDeviceManager), "Device registry backup recovery failed.", backupEx);
                }
            }

            return [];
        }
    }

    private async Task PersistAtomicallyUnlockedAsync(CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(DevicesDirectoryPath);
        List<PairedDeviceDescriptor> snapshot;
        lock (_devices)
        {
            snapshot = _devices.Select(CloneDescriptor).ToList();
        }

        var tempPath = RegistryFilePath + ".tmp";
        var backupPath = RegistryFilePath + ".bak";
        var json = JsonSerializer.Serialize(snapshot, SerializerOptions);

        await File.WriteAllTextAsync(tempPath, json, cancellationToken).ConfigureAwait(false);
        if (File.Exists(RegistryFilePath))
        {
            File.Copy(RegistryFilePath, backupPath, overwrite: true);
        }

        File.Move(tempPath, RegistryFilePath, overwrite: true);
    }

    private static PairedDeviceDescriptor CloneDescriptor(PairedDeviceDescriptor source) => new()
    {
        DeviceId = source.DeviceId,
        DeviceName = source.DeviceName,
        Platform = source.Platform,
        LocalEndpoint = source.LocalEndpoint,
        PairingFingerprint = source.PairingFingerprint,
        IsConnected = source.IsConnected,
        BatteryPercent = source.BatteryPercent,
        AllowClipboardSync = source.AllowClipboardSync,
        AllowFileTransfer = source.AllowFileTransfer,
        AllowNotificationMirror = source.AllowNotificationMirror,
        PairedAtUtc = source.PairedAtUtc
    };

    [GeneratedRegex(@"^(https?://)?[a-zA-Z0-9._:\[\]-]{2,100}(:\d{1,5})?(/[\w./-]*)?$")]
    private static partial Regex SafeEndpointRegex();
}
