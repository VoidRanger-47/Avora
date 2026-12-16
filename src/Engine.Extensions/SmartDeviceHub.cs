using System.Text.Json;
using WinPersonalization.Core;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Extensions;

/// <summary>
/// Provider adapter abstraction for local smart device integrations.
/// Future LAN adapters (Matter, Home Assistant local REST, Philips Hue bridge) implement this contract.
/// </summary>
public interface ISmartDeviceProviderAdapter
{
    string ProviderName { get; }
    Task<string> ApplyStateAsync(SmartHomeDeviceItem device, CancellationToken cancellationToken = default);
}

/// <summary>
/// Default offline-first local adapter managing registry state without network or cloud calls.
/// </summary>
public sealed class LocalRegistrySmartDeviceAdapter : ISmartDeviceProviderAdapter
{
    public string ProviderName => "Local Adapter";

    public Task<string> ApplyStateAsync(SmartHomeDeviceItem device, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var stateLabel = device.IsOn ? "On" : "Off";
        return Task.FromResult($"{ProviderName} • {stateLabel} (local registry state; hardware bridge not connected)");
    }
}

/// <summary>
/// Local smart device registry and state toggle hub persisted under %LocalAppData%\WinPersonalizationPlaceholder\devices\.
/// </summary>
public sealed class SmartDeviceHub : ISmartDeviceHub
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private static readonly HashSet<string> AllowedCategories = new(StringComparer.OrdinalIgnoreCase)
    {
        "Light", "Plug", "Sensor", "Display"
    };

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly IDiagnosticLogger? _logger;
    private readonly Dictionary<string, ISmartDeviceProviderAdapter> _adapters = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<SmartHomeDeviceItem> _devices = [];

    public SmartDeviceHub(
        IDiagnosticLogger? logger = null,
        string? devicesDirectoryPath = null,
        IEnumerable<ISmartDeviceProviderAdapter>? providerAdapters = null)
    {
        _logger = logger;
        DevicesDirectoryPath = string.IsNullOrWhiteSpace(devicesDirectoryPath)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                AppMetadata.LocalDataFolderName,
                "devices")
            : devicesDirectoryPath;
        RegistryFilePath = Path.Combine(DevicesDirectoryPath, "smart-devices.json");
        Directory.CreateDirectory(DevicesDirectoryPath);

        var defaultAdapter = new LocalRegistrySmartDeviceAdapter();
        _adapters[defaultAdapter.ProviderName] = defaultAdapter;

        if (providerAdapters is not null)
        {
            foreach (var adapter in providerAdapters)
            {
                if (!string.IsNullOrWhiteSpace(adapter.ProviderName))
                {
                    _adapters[adapter.ProviderName] = adapter;
                }
            }
        }
    }

    public string DevicesDirectoryPath { get; }
    public string RegistryFilePath { get; }

    public IReadOnlyList<SmartHomeDeviceItem> Devices
    {
        get
        {
            lock (_devices)
            {
                return _devices.Select(CloneDevice).ToList();
            }
        }
    }

    public event EventHandler? DevicesChanged;

    public void RegisterAdapter(ISmartDeviceProviderAdapter adapter)
    {
        ArgumentNullException.ThrowIfNull(adapter);
        if (string.IsNullOrWhiteSpace(adapter.ProviderName))
        {
            throw new ArgumentException("ProviderName is required.", nameof(adapter));
        }

        lock (_adapters)
        {
            _adapters[adapter.ProviderName] = adapter;
        }
    }

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            List<SmartHomeDeviceItem> loaded = [];
            if (File.Exists(RegistryFilePath))
            {
                loaded = await ReadWithBackupFallbackAsync(cancellationToken).ConfigureAwait(false);
            }

            lock (_devices)
            {
                _devices.Clear();
                foreach (var item in loaded)
                {
                    if (!string.IsNullOrWhiteSpace(item.DeviceId) && !string.IsNullOrWhiteSpace(item.Name))
                    {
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

    public async Task SaveDeviceAsync(SmartHomeDeviceItem device, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(device);
        if (string.IsNullOrWhiteSpace(device.Name) || device.Name.Trim().Length > 80)
        {
            throw new ArgumentException("Smart device Name is required and must not exceed 80 characters.", nameof(device));
        }

        var normalized = CloneDevice(device);
        if (string.IsNullOrWhiteSpace(normalized.DeviceId))
        {
            normalized.DeviceId = Guid.NewGuid().ToString("N")[..10];
        }

        normalized.Name = normalized.Name.Trim();
        normalized.Category = AllowedCategories.Contains(normalized.Category)
            ? AllowedCategories.First(c => string.Equals(c, normalized.Category, StringComparison.OrdinalIgnoreCase))
            : "Light";
        normalized.Provider = string.IsNullOrWhiteSpace(normalized.Provider) ? "Local Adapter" : normalized.Provider.Trim();

        var adapter = ResolveAdapter(normalized.Provider);
        normalized.StatusSummary = await adapter.ApplyStateAsync(normalized, cancellationToken).ConfigureAwait(false);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await EnsureLoadedUnlockedAsync(cancellationToken).ConfigureAwait(false);
            lock (_devices)
            {
                var idx = _devices.FindIndex(d => string.Equals(d.DeviceId, normalized.DeviceId, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0)
                {
                    _devices[idx] = normalized;
                }
                else
                {
                    _devices.Add(normalized);
                }
            }

            await PersistAtomicallyUnlockedAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }

        _logger?.Info(nameof(SmartDeviceHub),
            $"Saved smart device '{normalized.Name}' ({normalized.Category}, Provider={normalized.Provider}, IsOn={normalized.IsOn}).");
        DevicesChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task<SmartHomeDeviceItem?> ToggleDeviceStateAsync(string deviceId, CancellationToken cancellationToken = default)
    {
        SmartHomeDeviceItem? existing;
        lock (_devices)
        {
            existing = _devices.FirstOrDefault(d => string.Equals(d.DeviceId, deviceId, StringComparison.OrdinalIgnoreCase));
        }

        if (existing is null)
        {
            return null;
        }

        var toggled = CloneDevice(existing);
        toggled.IsOn = !toggled.IsOn;
        await SaveDeviceAsync(toggled, cancellationToken).ConfigureAwait(false);

        lock (_devices)
        {
            var saved = _devices.FirstOrDefault(d => string.Equals(d.DeviceId, deviceId, StringComparison.OrdinalIgnoreCase));
            return saved is null ? null : CloneDevice(saved);
        }
    }

    public async Task<bool> DeleteDeviceAsync(string deviceId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
        {
            return false;
        }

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

                var removed = _devices[idx];
                _devices.RemoveAt(idx);
                _logger?.Info(nameof(SmartDeviceHub), $"Removed smart device '{removed.Name}' ({removed.DeviceId}).");
            }

            await PersistAtomicallyUnlockedAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }

        DevicesChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    private ISmartDeviceProviderAdapter ResolveAdapter(string providerName)
    {
        lock (_adapters)
        {
            if (_adapters.TryGetValue(providerName, out var exact))
            {
                return exact;
            }

            return _adapters["Local Adapter"];
        }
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
                _devices.AddRange(loaded);
            }
        }
    }

    private async Task<List<SmartHomeDeviceItem>> ReadWithBackupFallbackAsync(CancellationToken cancellationToken)
    {
        try
        {
            var json = await File.ReadAllTextAsync(RegistryFilePath, cancellationToken).ConfigureAwait(false);
            return JsonSerializer.Deserialize<List<SmartHomeDeviceItem>>(json, SerializerOptions) ?? [];
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            _logger?.Warning(nameof(SmartDeviceHub), $"Smart device registry unreadable ({ex.Message}); trying backup.");
            var backupPath = RegistryFilePath + ".bak";
            if (File.Exists(backupPath))
            {
                try
                {
                    var backupJson = await File.ReadAllTextAsync(backupPath, cancellationToken).ConfigureAwait(false);
                    return JsonSerializer.Deserialize<List<SmartHomeDeviceItem>>(backupJson, SerializerOptions) ?? [];
                }
                catch (Exception backupEx)
                {
                    _logger?.Error(nameof(SmartDeviceHub), "Smart device backup recovery failed.", backupEx);
                }
            }

            return [];
        }
    }

    private async Task PersistAtomicallyUnlockedAsync(CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(DevicesDirectoryPath);
        List<SmartHomeDeviceItem> snapshot;
        lock (_devices)
        {
            snapshot = _devices.Select(CloneDevice).ToList();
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

    private static SmartHomeDeviceItem CloneDevice(SmartHomeDeviceItem source) => new()
    {
        DeviceId = source.DeviceId,
        Name = source.Name,
        Category = source.Category,
        Provider = source.Provider,
        IsOn = source.IsOn,
        StatusSummary = source.StatusSummary
    };
}
