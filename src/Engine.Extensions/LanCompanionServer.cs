using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using WinPersonalization.Core;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Extensions;

/// <summary>
/// Opt-in local LAN companion TCP server using HMAC-SHA256 challenge-response authentication
/// bound to PairedDeviceManager SHA-256 fingerprints and strict per-device permission enforcement.
/// Disabled by default until explicitly started by the user; never opens cloud relays.
/// </summary>
public sealed class LanCompanionServer : ILanCompanionTransport
{
    private readonly IPairedDeviceManager _pairedDeviceManager;
    private readonly IUniversalActivityEngine? _activityEngine;
    private readonly Action<string>? _clipboardHandoff;
    private readonly IDiagnosticLogger? _logger;
    private readonly SemaphoreSlim _lifecycleGate = new(1, 1);

    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private Task? _acceptLoopTask;
    private int _activeClients;
    private LanCompanionStatus _status = new(false, AppMetadata.DefaultCompanionPort, 0, "Idle (opt-in LAN listener off)");

    public LanCompanionServer(
        IPairedDeviceManager pairedDeviceManager,
        IUniversalActivityEngine? activityEngine = null,
        Action<string>? clipboardHandoff = null,
        IDiagnosticLogger? logger = null)
    {
        _pairedDeviceManager = pairedDeviceManager ?? throw new ArgumentNullException(nameof(pairedDeviceManager));
        _activityEngine = activityEngine;
        _clipboardHandoff = clipboardHandoff;
        _logger = logger;
    }

    public LanCompanionStatus Status => _status;
    public int ListeningPort => (_listener?.LocalEndpoint as IPEndPoint)?.Port ?? _status.Port;

    public event EventHandler<LanCompanionStatus>? StatusChanged;

    public async Task StartAsync(int port = AppMetadata.DefaultCompanionPort, bool localhostOnly = false, CancellationToken cancellationToken = default)
    {
        await _lifecycleGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_listener is not null)
            {
                return;
            }

            var bindAddr = localhostOnly ? IPAddress.Loopback : IPAddress.Any;
            _listener = new TcpListener(bindAddr, port);
            _listener.Start();
            var actualPort = (_listener.LocalEndpoint as IPEndPoint)?.Port ?? port;

            _cts = new CancellationTokenSource();
            _acceptLoopTask = Task.Run(() => AcceptLoopAsync(_listener, _cts.Token), _cts.Token);

            UpdateStatus(new LanCompanionStatus(
                true,
                actualPort,
                0,
                localhostOnly
                    ? $"Listening on localhost:{actualPort} (HMAC-SHA256 paired devices only)"
                    : $"Listening on LAN port {actualPort} (HMAC-SHA256 paired devices only)"));
            _logger?.Info(nameof(LanCompanionServer), _status.LastEventMessage);
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }

    public async Task StopAsync()
    {
        await _lifecycleGate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_listener is null)
            {
                return;
            }

            try { _cts?.Cancel(); } catch { }
            try { _listener.Stop(); } catch { }

            if (_acceptLoopTask is not null)
            {
                try { await _acceptLoopTask.ConfigureAwait(false); } catch { }
            }

            _listener = null;
            _cts?.Dispose();
            _cts = null;
            _acceptLoopTask = null;
            Interlocked.Exchange(ref _activeClients, 0);

            foreach (var dev in _pairedDeviceManager.Devices.Where(d => d.IsConnected))
            {
                await _pairedDeviceManager.UpdateConnectionStateAsync(dev.DeviceId, false, dev.BatteryPercent).ConfigureAwait(false);
            }

            UpdateStatus(new LanCompanionStatus(false, AppMetadata.DefaultCompanionPort, 0, "Stopped"));
            _logger?.Info(nameof(LanCompanionServer), "Stopped LAN companion listener.");
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }

    public void Dispose() => _ = StopAsync();

    public static string ComputeChallengeProof(string pairingFingerprint, string nonce, string deviceId)
    {
        var keyBytes = Encoding.UTF8.GetBytes(pairingFingerprint);
        var payloadBytes = Encoding.UTF8.GetBytes($"{nonce}:{deviceId}");
        var mac = HMACSHA256.HashData(keyBytes, payloadBytes);
        return Convert.ToHexString(mac);
    }

    private async Task AcceptLoopAsync(TcpListener listener, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient? client = null;
            try
            {
                client = await listener.AcceptTcpClientAsync(ct).ConfigureAwait(false);
                _ = Task.Run(() => HandleClientAsync(client, ct), ct);
            }
            catch (OperationCanceledException)
            {
                client?.Dispose();
                break;
            }
            catch (ObjectDisposedException)
            {
                client?.Dispose();
                break;
            }
            catch (Exception ex)
            {
                client?.Dispose();
                _logger?.Warning(nameof(LanCompanionServer), $"Accept error: {ex.Message}");
            }
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken ct)
    {
        string? authenticatedDeviceId = null;
        try
        {
            using var _ = client;
            await using var stream = client.GetStream();
            using var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);
            await using var writer = new StreamWriter(stream, Encoding.UTF8, leaveOpen: true) { AutoFlush = true };

            var nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
            await writer.WriteLineAsync($"HELLO|{nonce}".AsMemory(), ct).ConfigureAwait(false);

            var authLine = await reader.ReadLineAsync(ct).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(authLine))
            {
                return;
            }

            var authParts = authLine.Split('|', 3);
            if (authParts.Length != 3 || !string.Equals(authParts[0], "AUTH", StringComparison.Ordinal))
            {
                await writer.WriteLineAsync("ERR|AUTH_REQUIRED".AsMemory(), ct).ConfigureAwait(false);
                return;
            }

            var deviceId = authParts[1].Trim();
            var providedMacHex = authParts[2].Trim();

            var device = _pairedDeviceManager.Devices.FirstOrDefault(d =>
                string.Equals(d.DeviceId, deviceId, StringComparison.OrdinalIgnoreCase));
            if (device is null)
            {
                await writer.WriteLineAsync("ERR|UNKNOWN_DEVICE".AsMemory(), ct).ConfigureAwait(false);
                return;
            }

            var expectedHex = ComputeChallengeProof(device.PairingFingerprint, nonce, device.DeviceId);
            if (!FixedTimeEqualsHex(expectedHex, providedMacHex))
            {
                await writer.WriteLineAsync("ERR|INVALID_SIGNATURE".AsMemory(), ct).ConfigureAwait(false);
                _logger?.Warning(nameof(LanCompanionServer), $"Rejected LAN companion auth for device '{deviceId}' due to signature mismatch.");
                return;
            }

            authenticatedDeviceId = device.DeviceId;
            await _pairedDeviceManager.UpdateConnectionStateAsync(device.DeviceId, true, device.BatteryPercent, ct).ConfigureAwait(false);
            var count = Interlocked.Increment(ref _activeClients);
            UpdateStatus(new LanCompanionStatus(true, ListeningPort, count, $"Authenticated '{device.DeviceName}' over LAN"));
            await writer.WriteLineAsync($"OK|AUTH|{device.DeviceName}".AsMemory(), ct).ConfigureAwait(false);

            while (!ct.IsCancellationRequested && await reader.ReadLineAsync(ct).ConfigureAwait(false) is { } frame)
            {
                var current = _pairedDeviceManager.Devices.FirstOrDefault(d =>
                    string.Equals(d.DeviceId, authenticatedDeviceId, StringComparison.OrdinalIgnoreCase));
                if (current is null)
                {
                    await writer.WriteLineAsync("ERR|REVOKED".AsMemory(), ct).ConfigureAwait(false);
                    break;
                }

                var parts = frame.Split('|', 3);
                var cmd = parts[0].Trim().ToUpperInvariant();
                switch (cmd)
                {
                    case "PING":
                        await writer.WriteLineAsync("OK|PONG".AsMemory(), ct).ConfigureAwait(false);
                        break;

                    case "BATTERY" when parts.Length >= 2 && int.TryParse(parts[1], out var pct) && pct is >= 0 and <= 100:
                        await _pairedDeviceManager.UpdateConnectionStateAsync(current.DeviceId, true, pct, ct).ConfigureAwait(false);
                        await writer.WriteLineAsync($"OK|BATTERY|{pct}".AsMemory(), ct).ConfigureAwait(false);
                        break;

                    case "CLIPBOARD" when parts.Length >= 2:
                        if (!current.AllowClipboardSync)
                        {
                            await writer.WriteLineAsync("ERR|CLIPBOARD_PERMISSION_DENIED".AsMemory(), ct).ConfigureAwait(false);
                        }
                        else
                        {
                            var clipText = parts.Length == 3 ? $"{parts[1]}|{parts[2]}" : parts[1];
                            if (clipText.Length > 4096) clipText = clipText[..4096];
                            _clipboardHandoff?.Invoke(clipText);
                            _activityEngine?.PublishOrUpdate(new IslandActivity
                            {
                                Id = $"lan-clip-{current.DeviceId}",
                                Kind = ActivityKind.CustomExternal,
                                SourceApp = current.DeviceName,
                                Title = $"Clipboard received from {current.DeviceName}",
                                Subtitle = clipText.Length > 80 ? clipText[..80] + "..." : clipText,
                                Priority = ActivityPriority.BackgroundProgress,
                                ExpiresUtc = DateTimeOffset.UtcNow.AddSeconds(8)
                            });
                            await writer.WriteLineAsync("OK|CLIPBOARD".AsMemory(), ct).ConfigureAwait(false);
                        }
                        break;

                    case "NOTIFY" when parts.Length >= 2:
                        if (!current.AllowNotificationMirror)
                        {
                            await writer.WriteLineAsync("ERR|NOTIFICATION_PERMISSION_DENIED".AsMemory(), ct).ConfigureAwait(false);
                        }
                        else
                        {
                            var title = parts[1].Trim();
                            var body = parts.Length >= 3 ? parts[2].Trim() : "Companion notification";
                            _activityEngine?.PublishOrUpdate(new IslandActivity
                            {
                                Id = $"lan-note-{current.DeviceId}-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}",
                                Kind = ActivityKind.Notification,
                                SourceApp = current.DeviceName,
                                Title = string.IsNullOrWhiteSpace(title) ? current.DeviceName : title,
                                Subtitle = body,
                                Priority = ActivityPriority.High,
                                ExpiresUtc = DateTimeOffset.UtcNow.AddSeconds(12)
                            });
                            await writer.WriteLineAsync("OK|NOTIFY".AsMemory(), ct).ConfigureAwait(false);
                        }
                        break;

                    default:
                        await writer.WriteLineAsync("ERR|UNSUPPORTED_COMMAND".AsMemory(), ct).ConfigureAwait(false);
                        break;
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            _logger?.Warning(nameof(LanCompanionServer), $"Companion session ended: {ex.Message}");
        }
        finally
        {
            if (authenticatedDeviceId is not null)
            {
                await _pairedDeviceManager.UpdateConnectionStateAsync(authenticatedDeviceId, false, null).ConfigureAwait(false);
                var remaining = Math.Max(0, Interlocked.Decrement(ref _activeClients));
                UpdateStatus(new LanCompanionStatus(_listener is not null, ListeningPort, remaining, $"Disconnected '{authenticatedDeviceId}'"));
            }
        }
    }

    private void UpdateStatus(LanCompanionStatus status)
    {
        _status = status;
        StatusChanged?.Invoke(this, status);
    }

    private static bool FixedTimeEqualsHex(string expectedHex, string providedHex)
    {
        var a = Encoding.ASCII.GetBytes(expectedHex.ToUpperInvariant());
        var b = Encoding.ASCII.GetBytes(providedHex.ToUpperInvariant());
        return a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);
    }
}
