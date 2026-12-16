using System.Runtime.InteropServices;
using WinPersonalization.Core.Interfaces;

namespace WinPersonalization.Platform.Audio;

public sealed class WasapiAudioMeterProvider : IAudioMeterProvider
{
    private static readonly Guid ClsidMmDeviceEnumerator = new("BCDE0395-E52F-467C-8E3D-C4579291692E");
    private static readonly Guid IidAudioMeterInformation = new("C02216F6-8C67-4B5B-9D00-D008E73E0064");

    private IAudioMeterInformation? _meter;
    private readonly object _sync = new();
    private bool _disposed;

    public float GetCurrentPeakLevel()
    {
        if (_disposed)
        {
            return 0f;
        }

        lock (_sync)
        {
            try
            {
                _meter ??= AcquireDefaultMeter();
                if (_meter is null)
                {
                    return 0f;
                }

                var hr = _meter.GetPeakValue(out var peak);
                if (hr == 0)
                {
                    return Math.Clamp(peak, 0f, 1f);
                }

                // Device invalidated (e.g. headphones plugged/unplugged); reacquire next call.
                ReleaseMeterLocked();
                return 0f;
            }
            catch
            {
                ReleaseMeterLocked();
                return 0f;
            }
        }
    }

    private static IAudioMeterInformation? AcquireDefaultMeter()
    {
        var type = Type.GetTypeFromCLSID(ClsidMmDeviceEnumerator);
        if (type is null)
        {
            return null;
        }

        var enumerator = (IMMDeviceEnumerator?)Activator.CreateInstance(type);
        if (enumerator is null)
        {
            return null;
        }

        try
        {
            if (enumerator.GetDefaultAudioEndpoint(EDataFlow.Render, ERole.Multimedia, out var device) != 0 || device is null)
            {
                return null;
            }

            try
            {
                var iid = IidAudioMeterInformation;
                if (device.Activate(ref iid, 23 /* CLSCTX_ALL */, IntPtr.Zero, out var meterObj) == 0 &&
                    meterObj is IAudioMeterInformation meter)
                {
                    return meter;
                }

                return null;
            }
            finally
            {
                Marshal.ReleaseComObject(device);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(enumerator);
        }
    }

    private void ReleaseMeterLocked()
    {
        if (_meter is not null)
        {
            try { Marshal.ReleaseComObject(_meter); } catch { }
            _meter = null;
        }
    }

    public void Dispose()
    {
        _disposed = true;
        lock (_sync)
        {
            ReleaseMeterLocked();
        }
    }

    private enum EDataFlow { Render = 0 }
    private enum ERole { Multimedia = 1 }

    [ComImport]
    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        int EnumAudioEndpoints(EDataFlow dataFlow, uint dwState, out IntPtr ppDevices);
        int GetDefaultAudioEndpoint(EDataFlow dataFlow, ERole role, out IMMDevice? ppEndpoint);
    }

    [ComImport]
    [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        int Activate(ref Guid id, uint clsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
    }

    [ComImport]
    [Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioMeterInformation
    {
        int GetPeakValue(out float pfPeak);
        int GetMeteringChannelCount(out uint pnChannelCount);
        int QueryHardwareSupport(out uint pdwHardwareSupport);
        int GetChannelsPeakValues(uint u32ChannelCount, [Out] float[] afPeakValues);
    }
}
