using System.Diagnostics;
using System.Runtime.InteropServices;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Platform.Audio;

public sealed class WasapiSessionMixerProvider : IAudioSessionMixerProvider
{
    private static readonly Guid ClsidMmDeviceEnumerator = new("BCDE0395-E52F-467C-8E3D-C4579291692E");
    private static readonly Guid IidAudioSessionManager2 = new("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F");
    private static Guid _eventContext = new("8E3B9D4A-4C21-4B73-9C4D-1A7D6D8F1102");

    private readonly IDiagnosticLogger _logger;

    public WasapiSessionMixerProvider(IDiagnosticLogger logger)
    {
        _logger = logger;
    }

    public string GetDefaultOutputDeviceName()
    {
        try
        {
            using var scope = OpenDefaultDevice();
            if (scope.Device is null) return "Default Output";
            return scope.Device.GetId(out var idPtr) == 0 && idPtr != IntPtr.Zero
                ? ReadAndFreeCoTaskMemString(idPtr) is { Length: > 0 }
                    ? "Windows Default Output"
                    : "Default Output"
                : "Default Output";
        }
        catch
        {
            return "Default Output";
        }
    }

    public IReadOnlyList<AudioSessionAppInfo> GetActiveSessions()
    {
        var results = new List<AudioSessionAppInfo>();

        try
        {
            using var scope = OpenDefaultDevice();
            if (scope.SessionManager is null) return results;

            if (scope.SessionManager.GetSessionEnumerator(out var enumerator) != 0 || enumerator is null)
            {
                return results;
            }

            try
            {
                if (enumerator.GetCount(out var count) != 0) return results;

                for (var i = 0; i < count; i++)
                {
                    if (enumerator.GetSession(i, out var control) != 0 || control is null) continue;

                    try
                    {
                        if (control.GetState(out var state) != 0 || state == AudioSessionState.Expired)
                        {
                            continue;
                        }

                        var control2 = control as IAudioSessionControl2;
                        var volControl = control as ISimpleAudioVolume;
                        if (control2 is null || volControl is null) continue;

                        _ = control2.GetProcessId(out var pid);
                        var isSysSounds = control2.IsSystemSoundsSession() == 0;
                        var sessionId = control2.GetSessionInstanceIdentifier(out var idPtr) == 0
                            ? ReadAndFreeCoTaskMemString(idPtr) ?? $"pid-{pid}"
                            : $"pid-{pid}";

                        var rawDisplay = control.GetDisplayName(out var namePtr) == 0
                            ? ReadAndFreeCoTaskMemString(namePtr)
                            : null;

                        var processName = ResolveProcessName(pid, isSysSounds);
                        var displayName = CleanDisplayName(rawDisplay, processName, isSysSounds);

                        _ = volControl.GetMasterVolume(out var level);
                        _ = volControl.GetMute(out var muted);

                        results.Add(new AudioSessionAppInfo(
                            sessionId,
                            pid,
                            processName,
                            displayName,
                            Math.Clamp(level, 0f, 1f),
                            muted,
                            isSysSounds));
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(control);
                    }
                }
            }
            finally
            {
                Marshal.ReleaseComObject(enumerator);
            }
        }
        catch (Exception ex)
        {
            _logger.Warning(nameof(WasapiSessionMixerProvider), $"Failed reading WASAPI sessions: {ex.Message}");
        }

        return results
            .OrderBy(s => s.IsSystemSounds)
            .ThenBy(s => s.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public bool SetSessionVolume(uint processId, string sessionId, float level) =>
        ModifySession(processId, sessionId, vol => vol.SetMasterVolume(Math.Clamp(level, 0f, 1f), ref _eventContext) == 0);

    public bool SetSessionMute(uint processId, string sessionId, bool mute) =>
        ModifySession(processId, sessionId, vol => vol.SetMute(mute, ref _eventContext) == 0);

    private bool ModifySession(uint processId, string sessionId, Func<ISimpleAudioVolume, bool> action)
    {
        try
        {
            using var scope = OpenDefaultDevice();
            if (scope.SessionManager is null) return false;
            if (scope.SessionManager.GetSessionEnumerator(out var enumerator) != 0 || enumerator is null) return false;

            try
            {
                if (enumerator.GetCount(out var count) != 0) return false;
                var updated = false;

                for (var i = 0; i < count; i++)
                {
                    if (enumerator.GetSession(i, out var control) != 0 || control is null) continue;
                    try
                    {
                        if (control is not IAudioSessionControl2 control2 || control is not ISimpleAudioVolume vol) continue;
                        _ = control2.GetProcessId(out var pid);
                        var id = control2.GetSessionInstanceIdentifier(out var idPtr) == 0
                            ? ReadAndFreeCoTaskMemString(idPtr)
                            : null;

                        if (string.Equals(id, sessionId, StringComparison.OrdinalIgnoreCase) || (pid != 0 && pid == processId))
                        {
                            updated |= action(vol);
                        }
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(control);
                    }
                }

                return updated;
            }
            finally
            {
                Marshal.ReleaseComObject(enumerator);
            }
        }
        catch
        {
            return false;
        }
    }

    private static string ResolveProcessName(uint pid, bool isSystemSounds)
    {
        if (isSystemSounds) return "System Sounds";
        if (pid == 0) return "Idle / System";
        try
        {
            using var p = Process.GetProcessById((int)pid);
            return p.ProcessName;
        }
        catch
        {
            return $"Process {pid}";
        }
    }

    private static string CleanDisplayName(string? rawDisplay, string processName, bool isSystemSounds)
    {
        if (isSystemSounds) return "System Sounds";
        if (!string.IsNullOrWhiteSpace(rawDisplay) && !rawDisplay.StartsWith("@", StringComparison.Ordinal))
        {
            return rawDisplay.Trim();
        }

        return processName;
    }

    private static string? ReadAndFreeCoTaskMemString(IntPtr ptr)
    {
        if (ptr == IntPtr.Zero) return null;
        try { return Marshal.PtrToStringUni(ptr); }
        finally { Marshal.FreeCoTaskMem(ptr); }
    }

    private static DeviceScope OpenDefaultDevice()
    {
        var type = Type.GetTypeFromCLSID(ClsidMmDeviceEnumerator);
        if (type is null) return default;
        var enumerator = (IMMDeviceEnumerator?)Activator.CreateInstance(type);
        if (enumerator is null) return default;

        if (enumerator.GetDefaultAudioEndpoint(0 /* eRender */, 1 /* eMultimedia */, out var device) != 0 || device is null)
        {
            Marshal.ReleaseComObject(enumerator);
            return default;
        }

        var iid = IidAudioSessionManager2;
        if (device.Activate(ref iid, 23 /* CLSCTX_ALL */, IntPtr.Zero, out var mgrObj) != 0 || mgrObj is not IAudioSessionManager2 mgr)
        {
            Marshal.ReleaseComObject(device);
            Marshal.ReleaseComObject(enumerator);
            return default;
        }

        return new DeviceScope(enumerator, device, mgr);
    }

    private readonly struct DeviceScope : IDisposable
    {
        private readonly IMMDeviceEnumerator? _enumerator;
        public readonly IMMDevice? Device;
        public readonly IAudioSessionManager2? SessionManager;

        public DeviceScope(IMMDeviceEnumerator enumerator, IMMDevice device, IAudioSessionManager2 manager)
        {
            _enumerator = enumerator;
            Device = device;
            SessionManager = manager;
        }

        public void Dispose()
        {
            if (SessionManager is not null) Marshal.ReleaseComObject(SessionManager);
            if (Device is not null) Marshal.ReleaseComObject(Device);
            if (_enumerator is not null) Marshal.ReleaseComObject(_enumerator);
        }
    }

    private enum AudioSessionState { Inactive = 0, Active = 1, Expired = 2 }

    [ComImport]
    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        int EnumAudioEndpoints(int dataFlow, uint dwState, out IntPtr ppDevices);
        int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice? ppEndpoint);
    }

    [ComImport]
    [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        int Activate(ref Guid id, uint clsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
        int OpenPropertyStore(uint stgmAccess, out IntPtr ppProperties);
        int GetId(out IntPtr ppstrId);
    }

    [ComImport]
    [Guid("BFA971F1-FFD5-4464-8562-F5067C87C19E")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionManager
    {
        [PreserveSig] int GetAudioSessionControl(ref Guid audioSessionGuid, bool crossProcess, out IAudioSessionControl session);
        [PreserveSig] int GetSimpleAudioVolume(ref Guid audioSessionGuid, uint streamFlags, out ISimpleAudioVolume audioVolume);
    }

    [ComImport]
    [Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionManager2 : IAudioSessionManager
    {
        [PreserveSig] new int GetAudioSessionControl(ref Guid audioSessionGuid, bool crossProcess, out IAudioSessionControl session);
        [PreserveSig] new int GetSimpleAudioVolume(ref Guid audioSessionGuid, uint streamFlags, out ISimpleAudioVolume audioVolume);
        [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator? sessionEnum);
        [PreserveSig] int RegisterSessionNotification(IntPtr sessionNotification);
        [PreserveSig] int UnregisterSessionNotification(IntPtr sessionNotification);
        [PreserveSig] int RegisterDuckNotification([MarshalAs(UnmanagedType.LPWStr)] string sessionId, IntPtr duckNotification);
        [PreserveSig] int UnregisterDuckNotification(IntPtr duckNotification);
    }

    [ComImport]
    [Guid("E2F5BB11-0570-40CA-ACDD-3AA01277dee8")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionEnumerator
    {
        [PreserveSig] int GetCount(out int sessionCount);
        [PreserveSig] int GetSession(int sessionIndex, out IAudioSessionControl? session);
    }

    [ComImport]
    [Guid("F4B1A599-7266-4319-A8CA-E70ACB11E8CD")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionControl
    {
        [PreserveSig] int GetState(out AudioSessionState pRetVal);
        [PreserveSig] int GetDisplayName(out IntPtr pRetVal);
        [PreserveSig] int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string value, IntPtr eventContext);
        [PreserveSig] int GetIconPath(out IntPtr pRetVal);
        [PreserveSig] int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string value, IntPtr eventContext);
        [PreserveSig] int GetGroupingParam(out Guid pRetVal);
        [PreserveSig] int SetGroupingParam(ref Guid @override, IntPtr eventContext);
        [PreserveSig] int RegisterAudioSessionNotification(IntPtr newNotifications);
        [PreserveSig] int UnregisterAudioSessionNotification(IntPtr newNotifications);
    }

    [ComImport]
    [Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionControl2 : IAudioSessionControl
    {
        [PreserveSig] new int GetState(out AudioSessionState pRetVal);
        [PreserveSig] new int GetDisplayName(out IntPtr pRetVal);
        [PreserveSig] new int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string value, IntPtr eventContext);
        [PreserveSig] new int GetIconPath(out IntPtr pRetVal);
        [PreserveSig] new int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string value, IntPtr eventContext);
        [PreserveSig] new int GetGroupingParam(out Guid pRetVal);
        [PreserveSig] new int SetGroupingParam(ref Guid @override, IntPtr eventContext);
        [PreserveSig] new int RegisterAudioSessionNotification(IntPtr newNotifications);
        [PreserveSig] new int UnregisterAudioSessionNotification(IntPtr newNotifications);
        [PreserveSig] int GetSessionIdentifier(out IntPtr pRetVal);
        [PreserveSig] int GetSessionInstanceIdentifier(out IntPtr pRetVal);
        [PreserveSig] int GetProcessId(out uint pRetVal);
        [PreserveSig] int IsSystemSoundsSession();
        [PreserveSig] int SetDuckingPreference(bool optOut);
    }

    [ComImport]
    [Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISimpleAudioVolume
    {
        [PreserveSig] int SetMasterVolume(float fLevel, ref Guid eventContext);
        [PreserveSig] int GetMasterVolume(out float pfLevel);
        [PreserveSig] int SetMute(bool bMute, ref Guid eventContext);
        [PreserveSig] int GetMute(out bool pbMute);
    }
}
