using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;
using WinPersonalization.Platform.Interop;

namespace WinPersonalization.Platform.Telemetry;

public sealed class WindowsSystemTelemetryProvider : ISystemTelemetryProvider, IDisposable
{
    private ulong _prevIdle;
    private ulong _prevKernel;
    private ulong _prevUser;
    private bool _hasCpuBaseline;

    private long _prevRxBytes;
    private long _prevTxBytes;
    private DateTimeOffset _prevNetTime;
    private bool _hasNetBaseline;
    private double _lastCpuPercent;

    private bool _pdhInitialized;
    private IntPtr _gpuQuery;
    private IntPtr _gpuCounter;
    private IntPtr _tempQuery;
    private IntPtr _tempCounter;

    public SystemTelemetrySnapshot Sample()
    {
        EnsurePdhInitialized();

        var cpu = SampleCpuPercent();
        var (ramPercent, ramUsedGb, ramTotalGb) = SampleMemory();
        var (batteryPct, onAc, batterySaver) = SampleBattery();
        var (downKbps, upKbps) = SampleNetworkKbps();
        var gpuPct = SamplePersistentPdh(_gpuQuery, _gpuCounter);
        var tempKelvin = SamplePersistentPdh(_tempQuery, _tempCounter);

        double? tempC = tempKelvin is > 200 and < 420
            ? Math.Round(tempKelvin.Value - 273.15, 1)
            : null;
        var tempNote = tempC is not null
            ? "ACPI Thermal Zone"
            : "Unsupported by firmware / vendor SDK required";

        return new SystemTelemetrySnapshot(
            Math.Round(cpu, 1),
            Math.Round(ramPercent, 1),
            Math.Round(ramUsedGb, 1),
            Math.Round(ramTotalGb, 1),
            gpuPct is not null ? Math.Round(Math.Clamp(gpuPct.Value, 0, 100), 1) : null,
            tempC,
            tempNote,
            batteryPct,
            onAc,
            batterySaver,
            Math.Round(downKbps, 1),
            Math.Round(upKbps, 1),
            DateTimeOffset.UtcNow);
    }

    private void EnsurePdhInitialized()
    {
        if (_pdhInitialized) return;
        _pdhInitialized = true;

        (_gpuQuery, _gpuCounter) = TryOpenCounter(@"\GPU Engine(*)\Utilization Percentage");
        (_tempQuery, _tempCounter) = TryOpenCounter(@"\Thermal Zone Information(*)\Temperature");
    }

    private static (IntPtr Query, IntPtr Counter) TryOpenCounter(string path)
    {
        if (DynamicIslandNative.PdhOpenQueryW(null, IntPtr.Zero, out var query) != 0)
        {
            return (IntPtr.Zero, IntPtr.Zero);
        }

        if (DynamicIslandNative.PdhAddEnglishCounterW(query, path, IntPtr.Zero, out var counter) != 0)
        {
            DynamicIslandNative.PdhCloseQuery(query);
            return (IntPtr.Zero, IntPtr.Zero);
        }

        _ = DynamicIslandNative.PdhCollectQueryData(query);
        return (query, counter);
    }

    private static double? SamplePersistentPdh(IntPtr query, IntPtr counter)
    {
        if (query == IntPtr.Zero || counter == IntPtr.Zero) return null;
        if (DynamicIslandNative.PdhCollectQueryData(query) != 0) return null;
        if (DynamicIslandNative.PdhGetFormattedCounterValue(counter, DynamicIslandNative.PDH_FMT_DOUBLE, out _, out var val) != 0)
        {
            return null;
        }

        return val.doubleValue;
    }

    private double SampleCpuPercent()
    {
        if (!DynamicIslandNative.GetSystemTimes(out var idleFt, out var kernelFt, out var userFt))
        {
            return _lastCpuPercent;
        }

        var idle = idleFt.ToUInt64();
        var kernel = kernelFt.ToUInt64();
        var user = userFt.ToUInt64();

        if (!_hasCpuBaseline)
        {
            _prevIdle = idle;
            _prevKernel = kernel;
            _prevUser = user;
            _hasCpuBaseline = true;
            return _lastCpuPercent;
        }

        var idleDelta = idle - _prevIdle;
        var totalDelta = (kernel - _prevKernel) + (user - _prevUser);

        _prevIdle = idle;
        _prevKernel = kernel;
        _prevUser = user;

        if (totalDelta > 0)
        {
            var busy = totalDelta > idleDelta ? totalDelta - idleDelta : 0;
            _lastCpuPercent = Math.Clamp(busy * 100.0 / totalDelta, 0, 100);
        }

        return _lastCpuPercent;
    }

    private static (double Percent, double UsedGb, double TotalGb) SampleMemory()
    {
        var mem = new DynamicIslandNative.MEMORYSTATUSEX
        {
            dwLength = (uint)Marshal.SizeOf<DynamicIslandNative.MEMORYSTATUSEX>()
        };

        if (!DynamicIslandNative.GlobalMemoryStatusEx(ref mem) || mem.ullTotalPhys == 0)
        {
            return (0, 0, 0);
        }

        const double bytesPerGb = 1024.0 * 1024.0 * 1024.0;
        var totalGb = mem.ullTotalPhys / bytesPerGb;
        var usedGb = (mem.ullTotalPhys - mem.ullAvailPhys) / bytesPerGb;
        return (mem.dwMemoryLoad, usedGb, totalGb);
    }

    private static (int? Percent, bool OnAc, bool BatterySaver) SampleBattery()
    {
        if (!DynamicIslandNative.GetSystemPowerStatus(out var power))
        {
            return (null, true, false);
        }

        int? pct = power.BatteryLifePercent <= 100 ? power.BatteryLifePercent : null;
        if ((power.BatteryFlag & 128) != 0) pct = null;
        return (pct, power.ACLineStatus == 1, (power.SystemStatusFlag & 1) != 0);
    }

    private (double DownKbps, double UpKbps) SampleNetworkKbps()
    {
        long totalRx = 0;
        long totalTx = 0;

        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up ||
                    nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                {
                    continue;
                }

                var stats = nic.GetIPStatistics();
                totalRx += stats.BytesReceived;
                totalTx += stats.BytesSent;
            }
        }
        catch
        {
            return (0, 0);
        }

        var now = DateTimeOffset.UtcNow;
        if (!_hasNetBaseline)
        {
            _prevRxBytes = totalRx;
            _prevTxBytes = totalTx;
            _prevNetTime = now;
            _hasNetBaseline = true;
            return (0, 0);
        }

        var seconds = (now - _prevNetTime).TotalSeconds;
        var rxDelta = Math.Max(0, totalRx - _prevRxBytes);
        var txDelta = Math.Max(0, totalTx - _prevTxBytes);

        _prevRxBytes = totalRx;
        _prevTxBytes = totalTx;
        _prevNetTime = now;

        if (seconds < 0.05) return (0, 0);
        return ((rxDelta / 1024.0) / seconds, (txDelta / 1024.0) / seconds);
    }

    public void Dispose()
    {
        if (_gpuQuery != IntPtr.Zero) DynamicIslandNative.PdhCloseQuery(_gpuQuery);
        if (_tempQuery != IntPtr.Zero) DynamicIslandNative.PdhCloseQuery(_tempQuery);
        _gpuQuery = IntPtr.Zero;
        _tempQuery = IntPtr.Zero;
    }
}

public sealed class SharedSystemMonitorService : ISharedSystemMonitorService
{
    private readonly ISystemTelemetryProvider _provider;
    private readonly Timer _timer;
    private readonly object _sync = new();
    private int _subscribers;
    private SystemTelemetrySnapshot _latest = new(0, 0, 0, 0, null, null, "Not sampled yet", null, true, false, 0, 0, DateTimeOffset.UtcNow);

    public SharedSystemMonitorService(ISystemTelemetryProvider provider)
    {
        _provider = provider;
        _timer = new Timer(_ => SampleAndNotify(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    public SystemTelemetrySnapshot LatestSnapshot
    {
        get { lock (_sync) { return _latest; } }
    }

    public int SubscriberCount
    {
        get { lock (_sync) { return _subscribers; } }
    }

    public event EventHandler<SystemTelemetrySnapshot>? SnapshotUpdated;

    public IDisposable AcquireSubscription()
    {
        lock (_sync)
        {
            _subscribers++;
            if (_subscribers == 1)
            {
                _latest = _provider.Sample();
                _timer.Change(TimeSpan.FromMilliseconds(1500), TimeSpan.FromMilliseconds(1500));
            }
        }

        return new SubscriptionToken(this);
    }

    private void ReleaseSubscription()
    {
        lock (_sync)
        {
            _subscribers = Math.Max(0, _subscribers - 1);
            if (_subscribers == 0)
            {
                _timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            }
        }
    }

    private void SampleAndNotify()
    {
        var snap = _provider.Sample();
        lock (_sync)
        {
            _latest = snap;
        }

        SnapshotUpdated?.Invoke(this, snap);
    }

    public void Dispose()
    {
        _timer.Dispose();
        if (_provider is IDisposable d) d.Dispose();
    }

    private sealed class SubscriptionToken : IDisposable
    {
        private SharedSystemMonitorService? _owner;
        public SubscriptionToken(SharedSystemMonitorService owner) => _owner = owner;
        public void Dispose() => Interlocked.Exchange(ref _owner, null)?.ReleaseSubscription();
    }
}
