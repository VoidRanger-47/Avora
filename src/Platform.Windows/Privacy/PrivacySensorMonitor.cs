using Microsoft.Win32;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;
using WinPersonalization.Platform.Interop;

namespace WinPersonalization.Platform.Privacy;

/// <summary>
/// Event-driven monitor inspecting Windows CapabilityAccessManager ConsentStore registry keys
/// to detect active microphone and camera streams without polling.
/// </summary>
public sealed class PrivacySensorMonitor : IPrivacySensorMonitor
{
    private const string MicStorePath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone";
    private const string CamStorePath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\webcam";

    private readonly IDiagnosticLogger _logger;
    private readonly ManualResetEventSlim _stopEvent = new(false);
    private Thread? _watchThread;
    private PrivacyStatusSnapshot _current = new(false, null, false, null);

    public PrivacySensorMonitor(IDiagnosticLogger logger)
    {
        _logger = logger;
    }

    public PrivacyStatusSnapshot Current => _current;
    public event EventHandler<PrivacyStatusSnapshot>? PrivacyStatusChanged;

    public void Start()
    {
        RefreshNow();

        if (_watchThread is not null)
        {
            return;
        }

        _watchThread = new Thread(WatchLoop)
        {
            IsBackground = true,
            Name = "PrivacyConsentStoreWatcher"
        };
        _watchThread.Start();
    }

    private void WatchLoop()
    {
        IntPtr micKey = IntPtr.Zero;
        IntPtr camKey = IntPtr.Zero;
        using var regChangedEvent = new AutoResetEvent(false);

        try
        {
            DynamicIslandNative.RegOpenKeyExW(
                DynamicIslandNative.HKEY_CURRENT_USER,
                MicStorePath,
                0,
                DynamicIslandNative.KEY_NOTIFY | DynamicIslandNative.KEY_READ,
                out micKey);

            DynamicIslandNative.RegOpenKeyExW(
                DynamicIslandNative.HKEY_CURRENT_USER,
                CamStorePath,
                0,
                DynamicIslandNative.KEY_NOTIFY | DynamicIslandNative.KEY_READ,
                out camKey);

            var waitHandles = new WaitHandle[] { _stopEvent.WaitHandle, regChangedEvent };

            while (!_stopEvent.IsSet)
            {
                if (micKey != IntPtr.Zero)
                {
                    DynamicIslandNative.RegNotifyChangeKeyValue(
                        micKey,
                        bWatchSubtree: true,
                        DynamicIslandNative.REG_NOTIFY_CHANGE_NAME | DynamicIslandNative.REG_NOTIFY_CHANGE_LAST_SET,
                        regChangedEvent.SafeWaitHandle.DangerousGetHandle(),
                        fAsynchronous: true);
                }

                if (camKey != IntPtr.Zero)
                {
                    DynamicIslandNative.RegNotifyChangeKeyValue(
                        camKey,
                        bWatchSubtree: true,
                        DynamicIslandNative.REG_NOTIFY_CHANGE_NAME | DynamicIslandNative.REG_NOTIFY_CHANGE_LAST_SET,
                        regChangedEvent.SafeWaitHandle.DangerousGetHandle(),
                        fAsynchronous: true);
                }

                var signaled = WaitHandle.WaitAny(waitHandles);
                if (signaled == 0)
                {
                    break;
                }

                RefreshNow();
            }
        }
        catch (Exception ex)
        {
            _logger.Warning(nameof(PrivacySensorMonitor), $"ConsentStore watcher exited: {ex.Message}");
        }
        finally
        {
            if (micKey != IntPtr.Zero) DynamicIslandNative.RegCloseKey(micKey);
            if (camKey != IntPtr.Zero) DynamicIslandNative.RegCloseKey(camKey);
        }
    }

    private void RefreshNow()
    {
        var micApp = FindActiveApp(MicStorePath);
        var camApp = FindActiveApp(CamStorePath);

        var next = new PrivacyStatusSnapshot(
            micApp is not null,
            micApp,
            camApp is not null,
            camApp);

        if (!Equals(next, _current))
        {
            _current = next;
            PrivacyStatusChanged?.Invoke(this, next);
        }
    }

    private static string? FindActiveApp(string relativeKeyPath)
    {
        try
        {
            using var root = Registry.CurrentUser.OpenSubKey(relativeKeyPath);
            if (root is null)
            {
                return null;
            }

            foreach (var subName in root.GetSubKeyNames())
            {
                if (string.Equals(subName, "NonPackaged", StringComparison.OrdinalIgnoreCase))
                {
                    using var nonPackaged = root.OpenSubKey(subName);
                    if (nonPackaged is null) continue;
                    foreach (var npName in nonPackaged.GetSubKeyNames())
                    {
                        using var appKey = nonPackaged.OpenSubKey(npName);
                        if (IsKeyCurrentlyInUse(appKey))
                        {
                            return CleanAppName(npName);
                        }
                    }
                }
                else
                {
                    using var appKey = root.OpenSubKey(subName);
                    if (IsKeyCurrentlyInUse(appKey))
                    {
                        return CleanAppName(subName);
                    }
                }
            }
        }
        catch
        {
            return null;
        }

        return null;
    }

    private static bool IsKeyCurrentlyInUse(RegistryKey? key)
    {
        if (key is null)
        {
            return false;
        }

        var stopObj = key.GetValue("LastUsedTimeStop");
        var startObj = key.GetValue("LastUsedTimeStart");
        if (stopObj is long stop && startObj is long start)
        {
            return start > 0 && stop == 0;
        }

        return false;
    }

    private static string CleanAppName(string rawSubKeyName)
    {
        if (rawSubKeyName.Contains('#'))
        {
            var lastSegment = rawSubKeyName.Split('#', StringSplitOptions.RemoveEmptyEntries).LastOrDefault();
            if (!string.IsNullOrWhiteSpace(lastSegment))
            {
                return Path.GetFileNameWithoutExtension(lastSegment);
            }
        }

        var underscoreIndex = rawSubKeyName.IndexOf('_');
        return underscoreIndex > 0 ? rawSubKeyName[..underscoreIndex] : rawSubKeyName;
    }

    public void Dispose()
    {
        _stopEvent.Set();
        _watchThread?.Join(TimeSpan.FromMilliseconds(250));
        _stopEvent.Dispose();
    }
}
