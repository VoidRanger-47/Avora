using System.Collections;
using System.Reflection;
using System.Runtime.InteropServices;

namespace WinPersonalization.Platform.Shell;

/// <summary>
/// Real WASAPI master speaker volume control (IAudioEndpointVolume),
/// Windows WMI internal laptop panel brightness (WmiMonitorBrightness / WmiSetBrightness),
/// and DDC/CI external monitor brightness with debounced async queuing for smooth UI sliders.
/// </summary>
public static class MasterAudioAndBrightnessService
{
    private static readonly Guid ClsidMMDeviceEnumerator = new("BCDE0395-E52F-467C-8E3D-C4579291692E");
    private static readonly Guid IidIAudioEndpointVolume = new("5CDF2C82-841E-4546-9722-0CF74078229A");
    private static readonly Type? WbemLocatorType = Type.GetTypeFromProgID("WbemScripting.SWbemLocator");

    private static readonly object BrightnessQueueLock = new();
    private static int _pendingBrightness = -1;
    private static bool _brightnessWorkerRunning;

    public static int? GetMasterVolumePercent()
    {
        return WithEndpointVolume(ep =>
        {
            var hr = ep.GetMasterVolumeLevelScalar(out var scalar);
            return hr == 0 ? (int?)Math.Clamp((int)Math.Round(scalar * 100f), 0, 100) : null;
        }, fallback: null);
    }

    public static bool SetMasterVolumePercent(int percent)
    {
        var scalar = Math.Clamp(percent, 0, 100) / 100f;
        var ctx = Guid.Empty;
        return WithEndpointVolume(ep => ep.SetMasterVolumeLevelScalar(scalar, ref ctx) == 0, fallback: false);
    }

    public static (bool IsSupported, int Percent) GetMonitorBrightnessPercent()
    {
        var wmi = TryGetWmiBrightness();
        if (wmi.IsSupported)
        {
            return wmi;
        }

        return TryGetDdcBrightness();
    }

    public static bool SetMonitorBrightnessPercent(int percent)
    {
        var clamped = Math.Clamp(percent, 0, 100);
        var wmiOk = TrySetWmiBrightness(clamped);
        var ddcOk = TrySetDdcBrightness(clamped);
        return wmiOk || ddcOk;
    }

    public static void QueueSetMonitorBrightnessPercent(int percent)
    {
        var clamped = Math.Clamp(percent, 0, 100);
        lock (BrightnessQueueLock)
        {
            _pendingBrightness = clamped;
            if (_brightnessWorkerRunning)
            {
                return;
            }

            _brightnessWorkerRunning = true;
        }

        _ = Task.Run(() =>
        {
            while (true)
            {
                int target;
                lock (BrightnessQueueLock)
                {
                    target = _pendingBrightness;
                    if (target < 0)
                    {
                        _brightnessWorkerRunning = false;
                        return;
                    }
                    _pendingBrightness = -1;
                }

                _ = SetMonitorBrightnessPercent(target);
            }
        });
    }

    private static (bool IsSupported, int Percent) TryGetWmiBrightness()
    {
        object? locator = null;
        object? service = null;
        object? items = null;
        try
        {
            if (WbemLocatorType is null) return (false, 80);
            locator = Activator.CreateInstance(WbemLocatorType);
            if (locator is null) return (false, 80);

            service = WbemLocatorType.InvokeMember(
                "ConnectServer",
                BindingFlags.InvokeMethod,
                null,
                locator,
                [".", @"root\wmi"]);
            if (service is null) return (false, 80);

            items = service.GetType().InvokeMember(
                "ExecQuery",
                BindingFlags.InvokeMethod,
                null,
                service,
                ["SELECT CurrentBrightness FROM WmiMonitorBrightness"]);

            if (items is IEnumerable enumerable)
            {
                foreach (var item in enumerable)
                {
                    if (item is null) continue;
                    try
                    {
                        var val = item.GetType().InvokeMember(
                            "CurrentBrightness",
                            BindingFlags.GetProperty,
                            null,
                            item,
                            null);
                        if (val is not null)
                        {
                            return (true, Math.Clamp(Convert.ToInt32(val), 0, 100));
                        }
                    }
                    finally
                    {
                        if (Marshal.IsComObject(item)) Marshal.ReleaseComObject(item);
                    }
                }
            }
        }
        catch
        {
        }
        finally
        {
            if (items is not null && Marshal.IsComObject(items)) Marshal.ReleaseComObject(items);
            if (service is not null && Marshal.IsComObject(service)) Marshal.ReleaseComObject(service);
            if (locator is not null && Marshal.IsComObject(locator)) Marshal.ReleaseComObject(locator);
        }

        return (false, 80);
    }

    private static bool TrySetWmiBrightness(int clampedPercent)
    {
        object? locator = null;
        object? service = null;
        object? items = null;
        try
        {
            if (WbemLocatorType is null) return false;
            locator = Activator.CreateInstance(WbemLocatorType);
            if (locator is null) return false;

            service = WbemLocatorType.InvokeMember(
                "ConnectServer",
                BindingFlags.InvokeMethod,
                null,
                locator,
                [".", @"root\wmi"]);
            if (service is null) return false;

            items = service.GetType().InvokeMember(
                "ExecQuery",
                BindingFlags.InvokeMethod,
                null,
                service,
                ["SELECT * FROM WmiMonitorBrightnessMethods"]);

            var anyUpdated = false;
            if (items is IEnumerable enumerable)
            {
                foreach (var item in enumerable)
                {
                    if (item is null) continue;
                    try
                    {
                        _ = item.GetType().InvokeMember(
                            "WmiSetBrightness",
                            BindingFlags.InvokeMethod,
                            null,
                            item,
                            [1, (byte)clampedPercent]);
                        anyUpdated = true;
                    }
                    finally
                    {
                        if (Marshal.IsComObject(item)) Marshal.ReleaseComObject(item);
                    }
                }
            }

            return anyUpdated;
        }
        catch
        {
            return false;
        }
        finally
        {
            if (items is not null && Marshal.IsComObject(items)) Marshal.ReleaseComObject(items);
            if (service is not null && Marshal.IsComObject(service)) Marshal.ReleaseComObject(service);
            if (locator is not null && Marshal.IsComObject(locator)) Marshal.ReleaseComObject(locator);
        }
    }

    private static (bool IsSupported, int Percent) TryGetDdcBrightness()
    {
        try
        {
            var pt = new POINT { x = 1, y = 1 };
            var hMon = MonitorFromPoint(pt, 2 /* MONITOR_DEFAULTTONEAREST */);
            if (hMon == IntPtr.Zero || !GetNumberOfPhysicalMonitorsFromHMONITOR(hMon, out var count) || count == 0)
            {
                return (false, 80);
            }

            var mons = new PHYSICAL_MONITOR[count];
            if (!GetPhysicalMonitorsFromHMONITOR(hMon, count, mons))
            {
                return (false, 80);
            }

            try
            {
                if (GetMonitorBrightness(mons[0].hPhysicalMonitor, out var min, out var cur, out var max) && max > min)
                {
                    var pct = (int)Math.Round((cur - min) * 100.0 / (max - min));
                    return (true, Math.Clamp(pct, 0, 100));
                }
            }
            finally
            {
                _ = DestroyPhysicalMonitors(count, mons);
            }
        }
        catch
        {
        }

        return (false, 80);
    }

    private static bool TrySetDdcBrightness(int clampedPercent)
    {
        try
        {
            var pt = new POINT { x = 1, y = 1 };
            var hMon = MonitorFromPoint(pt, 2);
            if (hMon == IntPtr.Zero || !GetNumberOfPhysicalMonitorsFromHMONITOR(hMon, out var count) || count == 0)
            {
                return false;
            }

            var mons = new PHYSICAL_MONITOR[count];
            if (!GetPhysicalMonitorsFromHMONITOR(hMon, count, mons))
            {
                return false;
            }

            try
            {
                if (GetMonitorBrightness(mons[0].hPhysicalMonitor, out var min, out _, out var max) && max > min)
                {
                    var target = min + (uint)Math.Round((max - min) * (clampedPercent / 100.0));
                    return SetMonitorBrightness(mons[0].hPhysicalMonitor, target);
                }
            }
            finally
            {
                _ = DestroyPhysicalMonitors(count, mons);
            }
        }
        catch
        {
        }

        return false;
    }

    private static T WithEndpointVolume<T>(Func<IAudioEndpointVolume, T> action, T fallback)
    {
        IMMDeviceEnumerator? enumerator = null;
        IMMDevice? device = null;
        object? epObj = null;
        try
        {
            var type = Type.GetTypeFromCLSID(ClsidMMDeviceEnumerator);
            if (type is null) return fallback;
            enumerator = Activator.CreateInstance(type) as IMMDeviceEnumerator;
            if (enumerator is null) return fallback;

            if (enumerator.GetDefaultAudioEndpoint(0 /* eRender */, 1 /* eMultimedia */, out device) != 0 || device is null)
            {
                return fallback;
            }

            var iid = IidIAudioEndpointVolume;
            if (device.Activate(ref iid, 23 /* CLSCTX_ALL */, IntPtr.Zero, out epObj) != 0 || epObj is not IAudioEndpointVolume ep)
            {
                return fallback;
            }

            return action(ep);
        }
        catch
        {
            return fallback;
        }
        finally
        {
            if (epObj is not null && Marshal.IsComObject(epObj)) Marshal.ReleaseComObject(epObj);
            if (device is not null && Marshal.IsComObject(device)) Marshal.ReleaseComObject(device);
            if (enumerator is not null && Marshal.IsComObject(enumerator)) Marshal.ReleaseComObject(enumerator);
        }
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);

    [DllImport("dxva2.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, out uint pdwNumberOfPhysicalMonitors);

    [DllImport("dxva2.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, uint dwPhysicalMonitorArraySize, [Out] PHYSICAL_MONITOR[] pPhysicalMonitorArray);

    [DllImport("dxva2.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyPhysicalMonitors(uint dwPhysicalMonitorArraySize, [In] PHYSICAL_MONITOR[] pPhysicalMonitorArray);

    [DllImport("dxva2.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorBrightness(IntPtr hMonitor, out uint pdwMinimumBrightness, out uint pdwCurrentBrightness, out uint pdwMaximumBrightness);

    [DllImport("dxva2.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetMonitorBrightness(IntPtr hMonitor, uint dwNewBrightness);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int x, y; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PHYSICAL_MONITOR
    {
        public IntPtr hPhysicalMonitor;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szPhysicalMonitorDescription;
    }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        int EnumAudioEndpoints(int dataFlow, int dwStateMask, out IntPtr ppDevices);
        int GetDefaultAudioEndpoint(int dataFlow, int role, [MarshalAs(UnmanagedType.Interface)] out IMMDevice ppEndpoint);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        int RegisterControlChangeNotify(IntPtr pNotify);
        int UnregisterControlChangeNotify(IntPtr pNotify);
        int GetChannelCount(out uint pnChannelCount);
        int SetMasterVolumeLevel(float fLevelDB, ref Guid pguidEventContext);
        int SetMasterVolumeLevelScalar(float fLevel, ref Guid pguidEventContext);
        int GetMasterVolumeLevel(out float pfLevelDB);
        int GetMasterVolumeLevelScalar(out float pfLevel);
    }
}
