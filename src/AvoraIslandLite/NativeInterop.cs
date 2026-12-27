using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace AvoraIslandLite
{
    internal static class Native
    {
        // Window styles & messages
        public const uint WS_POPUP = 0x80000000;
        public const uint WS_VISIBLE = 0x10000000;
        public const uint WS_EX_LAYERED = 0x00080000;
        public const uint WS_EX_TOPMOST = 0x00000008;
        public const uint WS_EX_TOOLWINDOW = 0x00000080;
        public const uint WS_EX_NOACTIVATE = 0x08000000;
        public const uint WS_EX_ACCEPTFILES = 0x00000010;

        public const int WM_DESTROY = 0x0002;
        public const int WM_SIZE = 0x0005;
        public const int WM_CLOSE = 0x0010;
        public const int WM_APP_TOGGLE_EXPAND = 0x800A;
        public const int WM_APP_EXPAND = 0x800B;
        public const int WM_APP_COLLAPSE = 0x800C;
        public const int WM_SETCURSOR = 0x0020;
        public const int WM_MOUSEACTIVATE = 0x0021;
        public const int WM_DISPLAYCHANGE = 0x007E;
        public const int WM_TIMER = 0x0113;
        public const int WM_COMMAND = 0x0111;
        public const int WM_MOUSEMOVE = 0x0200;
        public const int WM_LBUTTONDOWN = 0x0201;
        public const int WM_LBUTTONUP = 0x0202;
        public const int WM_RBUTTONUP = 0x0205;
        public const int WM_MOUSEWHEEL = 0x020A;
        public const int WM_MOUSELEAVE = 0x02A3;
        public const int WM_DROPFILES = 0x0233;
        public const int WM_HOTKEY = 0x0312;
        public const int WM_DPICHANGED = 0x02E0;
        public const int MA_NOACTIVATE = 3;

        public const uint MOD_ALT = 0x0001;
        public const uint MOD_CONTROL = 0x0002;
        public const uint MOD_NOREPEAT = 0x4000;
        public const int VK_D = 0x44;
        public const byte VK_MEDIA_NEXT_TRACK = 0xB0;
        public const byte VK_MEDIA_PREV_TRACK = 0xB1;
        public const byte VK_MEDIA_PLAY_PAUSE = 0xB3;
        public const byte VK_VOLUME_MUTE = 0xAD;
        public const uint KEYEVENTF_KEYUP = 0x0002;

        public const uint ULW_ALPHA = 0x00000002;
        public const byte AC_SRC_OVER = 0x00;
        public const byte AC_SRC_ALPHA = 0x01;
        public const uint DIB_RGB_COLORS = 0;
        public const uint BI_RGB = 0;
        public const int SW_SHOWNOACTIVATE = 4;
        public const int SW_HIDE = 0;
        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_SHOWWINDOW = 0x0040;
        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint TME_LEAVE = 0x00000002;

        public const uint MF_STRING = 0x00000000;
        public const uint MF_SEPARATOR = 0x00000800;
        public const uint MF_POPUP = 0x00000010;
        public const uint MF_CHECKED = 0x00000008;
        public const uint MF_UNCHECKED = 0x00000000;
        public const uint TPM_RIGHTBUTTON = 0x0002;
        public const uint TPM_RETURNCMD = 0x0100;
        public const uint TPM_NONOTIFY = 0x0080;

        public const int SM_CXSCREEN = 0;
        public const int SM_CYSCREEN = 1;
        public const int SPI_GETWORKAREA = 0x0030;

        public const int IDC_ARROW = 32512;
        public const int IDC_HAND = 32649;

        public delegate IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct WNDCLASSEXW
        {
            public uint cbSize;
            public uint style;
            public WndProc lpfnWndProc;
            public int cbClsExtra;
            public int cbWndExtra;
            public IntPtr hInstance;
            public IntPtr hIcon;
            public IntPtr hCursor;
            public IntPtr hbrBackground;
            public string lpszMenuName;
            public string lpszClassName;
            public IntPtr hIconSm;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MSG
        {
            public IntPtr hwnd;
            public uint message;
            public IntPtr wParam;
            public IntPtr lParam;
            public uint time;
            public POINT pt;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        public struct SIZE { public int cx, cy; }

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        public struct BLENDFUNCTION
        {
            public byte BlendOp;
            public byte BlendFlags;
            public byte SourceConstantAlpha;
            public byte AlphaFormat;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct BITMAPINFOHEADER
        {
            public uint biSize;
            public int biWidth;
            public int biHeight;
            public ushort biPlanes;
            public ushort biBitCount;
            public uint biCompression;
            public uint biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public uint biClrUsed;
            public uint biClrImportant;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct BITMAPINFO
        {
            public BITMAPINFOHEADER bmiHeader;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct TRACKMOUSEEVENT
        {
            public uint cbSize;
            public uint dwFlags;
            public IntPtr hwndTrack;
            public uint dwHoverTime;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct SYSTEM_POWER_STATUS
        {
            public byte ACLineStatus;
            public byte BatteryFlag;
            public byte BatteryLifePercent;
            public byte SystemStatusFlag;
            public int BatteryLifeTime;
            public int BatteryFullLifeTime;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct FILETIME
        {
            public uint dwLowDateTime;
            public uint dwHighDateTime;
            public ulong ToUInt64() { return ((ulong)dwHighDateTime << 32) | dwLowDateTime; }
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MONITORINFO
        {
            public uint cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        // Kernel32 / Psapi
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandleW(string lpModuleName);
        [DllImport("kernel32.dll")] public static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")] public static extern bool SetProcessWorkingSetSize(IntPtr hProcess, IntPtr minSize, IntPtr maxSize);
        [DllImport("psapi.dll")] public static extern bool EmptyWorkingSet(IntPtr hProcess);
        [DllImport("kernel32.dll")] public static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);
        [DllImport("kernel32.dll")] public static extern bool GetSystemTimes(out FILETIME idle, out FILETIME kernel, out FILETIME user);
        [DllImport("kernel32.dll")] public static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS sps);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern bool GetDiskFreeSpaceExW(string dir, out ulong freeBytes, out ulong totalBytes, out ulong totalFree);
        [DllImport("kernel32.dll")] public static extern bool QueryPerformanceCounter(out long count);
        [DllImport("kernel32.dll")] public static extern bool QueryPerformanceFrequency(out long freq);

        // User32
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern ushort RegisterClassExW(ref WNDCLASSEXW lpwcx);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr CreateWindowExW(uint exStyle, string className, string title, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);
        [DllImport("user32.dll")] public static extern IntPtr DefWindowProcW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hAfter, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern int GetMessageW(out MSG msg, IntPtr hWnd, uint min, uint max);
        [DllImport("user32.dll")] public static extern bool TranslateMessage(ref MSG msg);
        [DllImport("user32.dll")] public static extern IntPtr DispatchMessageW(ref MSG msg);
        [DllImport("user32.dll")] public static extern void PostQuitMessage(int exitCode);
        [DllImport("user32.dll")] public static extern IntPtr SetTimer(IntPtr hWnd, IntPtr id, uint ms, IntPtr proc);
        [DllImport("user32.dll")] public static extern bool KillTimer(IntPtr hWnd, IntPtr id);
        [DllImport("user32.dll")] public static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pptSrc, uint crKey, ref BLENDFUNCTION pblend, uint dwFlags);
        [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("user32.dll")] public static extern bool TrackMouseEvent(ref TRACKMOUSEEVENT lpEventTrack);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT pt);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT r);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern IntPtr LoadCursorW(IntPtr hInstance, IntPtr name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowW(string lpClassName, string lpWindowName);
        [DllImport("user32.dll")] public static extern bool PostMessageW(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] public static extern bool DestroyWindow(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern IntPtr SetCursor(IntPtr hCursor);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll")] public static extern IntPtr CreatePopupMenu();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool AppendMenuW(IntPtr hMenu, uint flags, UIntPtr id, string text);
        [DllImport("user32.dll")] public static extern uint TrackPopupMenuEx(IntPtr hMenu, uint flags, int x, int y, IntPtr hwnd, IntPtr tpm);
        [DllImport("user32.dll")] public static extern bool DestroyMenu(IntPtr hMenu);
        [DllImport("user32.dll")] public static extern int GetSystemMetrics(int nIndex);
        [DllImport("user32.dll")] public static extern bool SystemParametersInfoW(int uiAction, int uiParam, ref RECT pvParam, int fWinIni);
        [DllImport("user32.dll")] public static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc proc, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowTextW(IntPtr hWnd, StringBuilder sb, int max);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromPoint(POINT pt, uint flags);
        [DllImport("user32.dll")] public static extern bool GetMonitorInfoW(IntPtr hMon, ref MONITORINFO mi);
        [DllImport("shcore.dll")] public static extern int GetDpiForMonitor(IntPtr hMon, int dpiType, out uint dpiX, out uint dpiY);

        // GDI32
        [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO pbmi, uint usage, out IntPtr bits, IntPtr section, uint offset);
        [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr obj);

        // Shell32
        [DllImport("shell32.dll")] public static extern void DragAcceptFiles(IntPtr hWnd, bool fAccept);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern uint DragQueryFileW(IntPtr hDrop, uint iFile, StringBuilder lpszFile, uint cch);
        [DllImport("shell32.dll")] public static extern void DragFinish(IntPtr hDrop);

        public static void TrimMemory()
        {
            try
            {
                GC.Collect(1, GCCollectionMode.Optimized, false);
                EmptyWorkingSet(GetCurrentProcess());
                SetProcessWorkingSetSize(GetCurrentProcess(), new IntPtr(-1), new IntPtr(-1));
            }
            catch { }
        }

        public static void EnablePerMonitorDpi()
        {
            try { SetProcessDpiAwarenessContext(new IntPtr(-4)); }
            catch { try { SetProcessDPIAware(); } catch { } }
        }

        public static float GetPrimaryDpiScale()
        {
            try
            {
                POINT pt = new POINT { X = 0, Y = 0 };
                IntPtr hMon = MonitorFromPoint(pt, 1);
                uint dx, dy;
                if (GetDpiForMonitor(hMon, 0, out dx, out dy) == 0 && dx >= 72 && dx <= 480)
                    return dx / 96f;
            }
            catch { }
            return 1.0f;
        }

        public static RECT GetPrimaryWorkArea()
        {
            RECT r = new RECT();
            if (SystemParametersInfoW(SPI_GETWORKAREA, 0, ref r, 0))
                return r;
            r.Left = 0; r.Top = 0;
            r.Right = GetSystemMetrics(SM_CXSCREEN);
            r.Bottom = GetSystemMetrics(SM_CYSCREEN);
            return r;
        }

        public static void SendMediaKey(byte vk)
        {
            keybd_event(vk, 0, 0, UIntPtr.Zero);
            keybd_event(vk, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
        }

        public static bool IsPrivacyDeviceActive(string capabilityName)
        {
            try
            {
                string basePath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\" + capabilityName;
                if (CheckConsentSubkey(Registry.CurrentUser, basePath)) return true;
                if (CheckConsentSubkey(Registry.LocalMachine, basePath)) return true;
            }
            catch { }
            return false;
        }

        private static bool CheckConsentSubkey(RegistryKey root, string path)
        {
            using (var key = root.OpenSubKey(path))
            {
                if (key == null) return false;
                foreach (var sub in key.GetSubKeyNames())
                {
                    if (string.Equals(sub, "NonPackaged", StringComparison.OrdinalIgnoreCase))
                    {
                        using (var np = key.OpenSubKey(sub))
                        {
                            if (np == null) continue;
                            foreach (var app in np.GetSubKeyNames())
                            {
                                using (var ak = np.OpenSubKey(app))
                                {
                                    if (ak != null && IsActiveStopTime(ak.GetValue("LastUsedTimeStop")))
                                        return true;
                                }
                            }
                        }
                    }
                    else
                    {
                        using (var sk = key.OpenSubKey(sub))
                        {
                            if (sk != null && IsActiveStopTime(sk.GetValue("LastUsedTimeStop")))
                                return true;
                        }
                    }
                }
            }
            return false;
        }

        private static bool IsActiveStopTime(object stopVal)
        {
            if (stopVal is long) return (long)stopVal == 0;
            if (stopVal is ulong) return (ulong)stopVal == 0;
            return false;
        }

        public static string DetectNowPlayingTitle(out string source)
        {
            source = "";
            string foundTitle = "";
            string foundSrc = "";
            try
            {
                EnumWindows(delegate (IntPtr h, IntPtr l)
                {
                    if (!IsWindowVisible(h)) return true;
                    var sb = new StringBuilder(256);
                    if (GetWindowTextW(h, sb, 256) <= 0) return true;
                    string title = sb.ToString();
                    if (string.IsNullOrWhiteSpace(title)) return true;

                    uint pid;
                    GetWindowThreadProcessId(h, out pid);
                    string procName = "";
                    try
                    {
                        using (var p = Process.GetProcessById((int)pid))
                            procName = p.ProcessName.ToLowerInvariant();
                    }
                    catch { }

                    if (procName == "spotify" && title.Contains(" - ") && !title.Equals("Spotify Free", StringComparison.OrdinalIgnoreCase) && !title.Equals("Spotify Premium", StringComparison.OrdinalIgnoreCase))
                    {
                        foundTitle = title;
                        foundSrc = "Spotify";
                        return false;
                    }
                    if (procName == "vlc" && title.EndsWith(" - VLC media player", StringComparison.OrdinalIgnoreCase))
                    {
                        foundTitle = title.Substring(0, title.Length - " - VLC media player".Length);
                        foundSrc = "VLC";
                        return false;
                    }
                    if ((procName == "chrome" || procName == "msedge" || procName == "firefox" || procName == "brave") &&
                        (title.Contains(" - YouTube") || title.Contains("YouTube Music")))
                    {
                        int idx = title.IndexOf(" - YouTube", StringComparison.OrdinalIgnoreCase);
                        foundTitle = idx > 0 ? title.Substring(0, idx) : title;
                        foundSrc = title.Contains("YouTube Music") ? "YT Music" : "YouTube";
                        return true; // keep looking in case Spotify is open
                    }
                    return true;
                }, IntPtr.Zero);
            }
            catch { }
            source = foundSrc;
            return foundTitle;
        }
    }

    // Minimal CoreAudio COM interop for system volume, live audio meter spectrum, and mic mute
    internal static class CoreAudioHelper
    {
        private static readonly Guid CLSID_MMDeviceEnumerator = new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E");
        private static readonly Guid IID_IAudioEndpointVolume = new Guid("5CDF2C82-841E-4546-9722-0CF74078229A");
        private static readonly Guid IID_IAudioMeterInformation = new Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064");

        private const int eRender = 0;
        private const int eCapture = 1;
        private const int eMultimedia = 1;
        private const uint CLSCTX_ALL = 23;

        private static IAudioEndpointVolume _renderVol;
        private static IAudioMeterInformation _renderMeter;
        private static IAudioEndpointVolume _micVol;
        private static bool _initAttempted;

        public static void EnsureInit()
        {
            if (_initAttempted) return;
            _initAttempted = true;
            try
            {
                var t = Type.GetTypeFromCLSID(CLSID_MMDeviceEnumerator);
                var en = (IMMDeviceEnumerator)Activator.CreateInstance(t);
                IMMDevice rDev;
                if (en.GetDefaultAudioEndpoint(eRender, eMultimedia, out rDev) == 0 && rDev != null)
                {
                    object o1;
                    Guid g1 = IID_IAudioEndpointVolume;
                    if (rDev.Activate(ref g1, CLSCTX_ALL, IntPtr.Zero, out o1) == 0)
                        _renderVol = (IAudioEndpointVolume)o1;
                    object o2;
                    Guid g2 = IID_IAudioMeterInformation;
                    if (rDev.Activate(ref g2, CLSCTX_ALL, IntPtr.Zero, out o2) == 0)
                        _renderMeter = (IAudioMeterInformation)o2;
                }
                IMMDevice mDev;
                if (en.GetDefaultAudioEndpoint(eCapture, eMultimedia, out mDev) == 0 && mDev != null)
                {
                    object o3;
                    Guid g3 = IID_IAudioEndpointVolume;
                    if (mDev.Activate(ref g3, CLSCTX_ALL, IntPtr.Zero, out o3) == 0)
                        _micVol = (IAudioEndpointVolume)o3;
                }
            }
            catch { }
        }

        public static float GetOutputVolume(out bool muted)
        {
            EnsureInit();
            muted = false;
            try
            {
                if (_renderVol != null)
                {
                    float v; bool m;
                    _renderVol.GetMasterVolumeLevelScalar(out v);
                    _renderVol.GetMute(out m);
                    muted = m;
                    return v;
                }
            }
            catch { }
            return 0f;
        }

        public static void AdjustOutputVolume(float delta)
        {
            EnsureInit();
            try
            {
                if (_renderVol != null)
                {
                    float v;
                    _renderVol.GetMasterVolumeLevelScalar(out v);
                    v = Math.Max(0f, Math.Min(1f, v + delta));
                    Guid empty = Guid.Empty;
                    _renderVol.SetMasterVolumeLevelScalar(v, ref empty);
                    _renderVol.SetMute(false, ref empty);
                }
            }
            catch { }
        }

        public static float GetAudioPeak()
        {
            EnsureInit();
            try
            {
                if (_renderMeter != null)
                {
                    float p;
                    if (_renderMeter.GetPeakValue(out p) == 0) return Math.Max(0f, Math.Min(1f, p));
                }
            }
            catch { }
            return 0f;
        }

        public static bool ToggleMicMute()
        {
            EnsureInit();
            try
            {
                if (_micVol != null)
                {
                    bool m;
                    _micVol.GetMute(out m);
                    Guid empty = Guid.Empty;
                    _micVol.SetMute(!m, ref empty);
                    return !m;
                }
            }
            catch { }
            return false;
        }

        public static bool IsMicMuted()
        {
            EnsureInit();
            try
            {
                if (_micVol != null)
                {
                    bool m;
                    _micVol.GetMute(out m);
                    return m;
                }
            }
            catch { }
            return false;
        }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            int EnumAudioEndpoints(int dataFlow, uint stateMask, out IntPtr devices);
            int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            int Activate(ref Guid iid, uint clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object interfacePtr);
        }

        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioEndpointVolume
        {
            int RegisterControlChangeNotify(IntPtr pNotify);
            int UnregisterControlChangeNotify(IntPtr pNotify);
            int GetChannelCount(out uint channelCount);
            int SetMasterVolumeLevel(float levelDB, ref Guid eventContext);
            int SetMasterVolumeLevelScalar(float level, ref Guid eventContext);
            int GetMasterVolumeLevel(out float levelDB);
            int GetMasterVolumeLevelScalar(out float level);
            int SetChannelVolumeLevel(uint channel, float levelDB, ref Guid eventContext);
            int SetChannelVolumeLevelScalar(uint channel, float level, ref Guid eventContext);
            int GetChannelVolumeLevel(uint channel, out float levelDB);
            int GetChannelVolumeLevelScalar(uint channel, out float level);
            int SetMute([MarshalAs(UnmanagedType.Bool)] bool isMuted, ref Guid eventContext);
            int GetMute([MarshalAs(UnmanagedType.Bool)] out bool isMuted);
        }

        [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioMeterInformation
        {
            int GetPeakValue(out float peak);
        }
    }
}
