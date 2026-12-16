using System.IO.Pipes;
using System.Text;
using WinPersonalization.Core;
using WinPersonalization.Core.Interfaces;

namespace WinPersonalization.Platform.Ipc;

/// <summary>
/// Offline-first, user-session-isolated Named Pipe listener enabling external tools
/// (Claude Code, Codex, MSBuild, CLI scripts) to publish validated DeveloperActivityPayload lines.
/// </summary>
public sealed class NamedPipeActivityListener : ILocalActivityIpcListener
{
    private readonly IDeveloperActivityBridge _bridge;
    private readonly IDiagnosticLogger _logger;
    private readonly CancellationTokenSource _cts = new();
    private Task? _listenTask;
    private long _acceptedCount;

    public NamedPipeActivityListener(IDeveloperActivityBridge bridge, IDiagnosticLogger logger)
    {
        _bridge = bridge;
        _logger = logger;
    }

    public string PipeName => AppMetadata.ActivityPipeName;
    public bool IsListening { get; private set; }
    public long AcceptedMessages => Interlocked.Read(ref _acceptedCount);

    public void Start()
    {
        if (_listenTask is not null) return;
        IsListening = true;
        _listenTask = Task.Run(() => AcceptLoopAsync(_cts.Token));
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await using var server = new NamedPipeServerStream(
                    PipeName,
                    PipeDirection.In,
                    NamedPipeServerStream.MaxAllowedServerInstances,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

                await server.WaitForConnectionAsync(ct).ConfigureAwait(false);
                using var reader = new StreamReader(server, Encoding.UTF8, leaveOpen: true);

                while (!ct.IsCancellationRequested && server.IsConnected)
                {
                    var line = await reader.ReadLineAsync(ct).ConfigureAwait(false);
                    if (line is null) break;
                    if (string.IsNullOrWhiteSpace(line)) continue;

                    var (accepted, _) = _bridge.SubmitExternalActivityJson(line);
                    if (accepted)
                    {
                        Interlocked.Increment(ref _acceptedCount);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.Warning(nameof(NamedPipeActivityListener), $"Named-pipe cycle recovered: {ex.Message}");
                try { await Task.Delay(500, ct).ConfigureAwait(false); } catch { break; }
            }
        }

        IsListening = false;
    }

    public void Dispose()
    {
        _cts.Cancel();
        _cts.Dispose();
    }
}
