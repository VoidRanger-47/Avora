using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace AvoraIslandLite
{
    internal sealed class BluetoothDeviceInfo
    {
        public string Name;
        public int BatteryPercent; // -1 if unknown
        public bool Connected;
        public string Kind; // Headphones, Mouse, Keyboard, Audio, Device
    }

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
        public const uint WS_EX_TRANSPARENT = 0x00000020;
        public const uint WS_EX_APPWINDOW = 0x00040000;
        public const uint LWA_ALPHA = 0x00000002;
        public const int GWL_STYLE = -16;
        public const int GWL_EXSTYLE = -20;
        public const uint GW_OWNER = 4;
        public const uint WS_MINIMIZE = 0x20000000;
        public const int SW_RESTORE = 9;
        public const int SW_MINIMIZE = 6;
        public const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
        public const uint EVENT_SYSTEM_MINIMIZESTART = 0x0016;
        public const uint EVENT_SYSTEM_MINIMIZEEND = 0x0017;
        public const uint EVENT_OBJECT_LOCATIONCHANGE = 0x800B;
        public const uint WINEVENT_OUTOFCONTEXT = 0x0000;
        public const uint WINEVENT_SKIPOWNPROCESS = 0x0002;
        public const uint PW_RENDERFULLCONTENT = 0x00000002;
        public const uint SRCCOPY = 0x00CC0020;
        public const uint ABM_GETSTATE = 0x00000004;
        public const uint ABM_SETSTATE = 0x0000000A;
        public const int ABS_AUTOHIDE = 0x0000001;
        public const int ABS_ALWAYSONTOP = 0x0000002;
        public const int DWMWA_CLOAKED = 14;
        public const byte VK_LWIN = 0x5B;
        public const uint WM_GETICON = 0x007F;
        public const int ICON_BIG = 1;
        public const int ICON_SMALL2 = 2;
        public const int GCLP_HICON = -14;
        public const int GCLP_HICONSM = -34;
        public const uint SMTO_ABORTIFHUNG = 0x0002;

        public const int WM_DESTROY = 0x0002;
        public const int WM_SIZE = 0x0005;
        public const int WM_ACTIVATE = 0x0006;
        public const int WA_INACTIVE = 0;
        public const int WM_CLOSE = 0x0010;
        public const int WM_QUIT = 0x0012;
        public const int WM_APP_TOGGLE_EXPAND = 0x800A;
        public const int WM_APP_EXPAND = 0x800B;
        public const int WM_APP_COLLAPSE = 0x800C;
        public const int WM_APP_REFRESH = 0x800D;
        public const int WM_APP_RELOAD_SETTINGS = 0x800E;
        public const int WM_APP_GENIE_DEMO = 0x800F;
        public const int WM_APP_ALTTAB_DEMO = 0x8010;
        public const int WM_APP_DESKTOP_DEMO = 0x8011;
        public const int WM_APP_ALTTAB_STEP = 0x8012;
        public const int WM_APP_ALTTAB_COMMIT = 0x8013;
        public const int WM_APP_ALTTAB_CANCEL = 0x8014;
        public const int WM_APP_ALTTAB_THUMBS = 0x8015;
        public const int WM_APP_DESKTOP_SWITCH = 0x8016;
        public const int WM_APP_KINETIC = 0x8017;
        public const int WM_APP_QUICK_SETTINGS = 0x8018;
        public const int WM_APP_FOCUS = 0x8019;
        public const int WM_APP_CLEAR_LYRICS = 0x801A;
        public const int WM_WINDOWPOSCHANGING = 0x0046;
        public const int WM_KEYDOWN = 0x0100;
        public const int WM_KEYUP = 0x0101;
        public const int WM_SYSKEYDOWN = 0x0104;
        public const int WM_SYSKEYUP = 0x0105;
        public const int WH_KEYBOARD_LL = 13;
        public const uint LLKHF_ALTDOWN = 0x20;
        public const uint LLKHF_INJECTED = 0x10;
        public const uint WDA_NONE = 0x00000000;
        public const uint WDA_EXCLUDEFROMCAPTURE = 0x00000011;
        public const int VK_LBUTTON = 0x01;
        public const int VK_RBUTTON = 0x02;
        public const int VK_TAB = 0x09;
        public const int VK_RETURN = 0x0D;
        public const int VK_SHIFT = 0x10;
        public const int VK_CONTROL = 0x11;
        public const int VK_MENU = 0x12;
        public const int VK_ESCAPE = 0x1B;
        public const int VK_LEFT = 0x25;
        public const int VK_RIGHT = 0x27;
        public const int VK_LWIN_INT = 0x5B;
        public const int VK_RWIN_INT = 0x5C;
        public const int VK_LSHIFT = 0xA0;
        public const int VK_RSHIFT = 0xA1;
        public const int VK_LCONTROL = 0xA2;
        public const int VK_RCONTROL = 0xA3;
        public const int VK_LMENU = 0xA4;
        public const int VK_RMENU = 0xA5;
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
        public const int WM_CAPTURECHANGED = 0x0215;
        public const int WM_MOUSELEAVE = 0x02A3;
        public const int WM_DROPFILES = 0x0233;
        public const int WM_HOTKEY = 0x0312;
        public const int WM_CLIPBOARDUPDATE = 0x031D;
        public const int WM_DPICHANGED = 0x02E0;
        public const int MA_NOACTIVATE = 3;

        public const uint MOD_ALT = 0x0001;
        public const uint MOD_CONTROL = 0x0002;
        public const uint MOD_SHIFT = 0x0004;
        public const uint MOD_NOREPEAT = 0x4000;
        public const int VK_D = 0x44;
        public const int VK_M = 0x4D;
        public const byte VK_MEDIA_NEXT_TRACK = 0xB0;
        public const byte VK_MEDIA_PREV_TRACK = 0xB1;
        public const byte VK_MEDIA_PLAY_PAUSE = 0xB3;
        public const byte VK_VOLUME_MUTE = 0xAD;
        public const byte VK_A = 0x41;
        public const byte VK_N = 0x4E;
        public const uint KEYEVENTF_KEYUP = 0x0002;

        public const uint ULW_ALPHA = 0x00000002;
        public const byte AC_SRC_OVER = 0x00;
        public const byte AC_SRC_ALPHA = 0x01;
        public const uint DIB_RGB_COLORS = 0;
        public const uint BI_RGB = 0;
        public const int SW_SHOWNOACTIVATE = 4;
        public const int SW_HIDE = 0;
        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOZORDER = 0x0004;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_SHOWWINDOW = 0x0040;
        public const uint SWP_HIDEWINDOW = 0x0080;
        public const uint SWP_ASYNCWINDOWPOS = 0x4000;
        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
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
        public const int SPI_GETANIMATION = 0x0048;
        public const int SPI_SETANIMATION = 0x0049;
        public const int SPIF_SENDCHANGE = 0x0002;
        public const int DWMWA_TRANSITIONS_FORCEDISABLED = 3;
        public const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;
        public const uint MONITOR_DEFAULTTONEAREST = 2;
        public const uint CF_UNICODETEXT = 13;
        public const uint GMEM_MOVEABLE = 0x0002;

        public const int IDC_ARROW = 32512;
        public const int IDC_HAND = 32649;

        public delegate IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        public delegate void WinEventDelegate(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);
        public delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        public struct KBDLLHOOKSTRUCT
        {
            public uint vkCode;
            public uint scanCode;
            public uint flags;
            public uint time;
            public UIntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct APPBARDATA
        {
            public uint cbSize;
            public IntPtr hWnd;
            public uint uCallbackMessage;
            public uint uEdge;
            public RECT rc;
            public IntPtr lParam;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct WINDOWPLACEMENT
        {
            public uint length;
            public uint flags;
            public uint showCmd;
            public POINT ptMinPosition;
            public POINT ptMaxPosition;
            public RECT rcNormalPosition;
        }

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
        public struct ANIMATIONINFO
        {
            public uint cbSize;
            public int iMinAnimate;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MONITORINFO
        {
            public uint cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct BLUETOOTH_FIND_RADIO_PARAMS
        {
            public uint dwSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct BLUETOOTH_DEVICE_SEARCH_PARAMS
        {
            public uint dwSize;
            [MarshalAs(UnmanagedType.Bool)] public bool fReturnAuthenticated;
            [MarshalAs(UnmanagedType.Bool)] public bool fReturnRemembered;
            [MarshalAs(UnmanagedType.Bool)] public bool fReturnUnknown;
            [MarshalAs(UnmanagedType.Bool)] public bool fReturnConnected;
            [MarshalAs(UnmanagedType.Bool)] public bool fIssueInquiry;
            public byte cTimeoutMultiplier;
            public IntPtr hRadio;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct SYSTEMTIME
        {
            public ushort wYear, wMonth, wDayOfWeek, wDay, wHour, wMinute, wSecond, wMilliseconds;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct BLUETOOTH_DEVICE_INFO
        {
            public uint dwSize;
            public ulong Address;
            public uint ulClassofDevice;
            [MarshalAs(UnmanagedType.Bool)] public bool fConnected;
            [MarshalAs(UnmanagedType.Bool)] public bool fRemembered;
            [MarshalAs(UnmanagedType.Bool)] public bool fAuthenticated;
            public SYSTEMTIME stLastSeen;
            public SYSTEMTIME stLastUsed;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 248)]
            public string szName;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct PHYSICAL_MONITOR
        {
            public IntPtr hPhysicalMonitor;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string szPhysicalMonitorDescription;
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
        [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr hObject);
        [DllImport("kernel32.dll")] public static extern IntPtr GlobalLock(IntPtr hMem);
        [DllImport("kernel32.dll")] public static extern bool GlobalUnlock(IntPtr hMem);
        [DllImport("kernel32.dll")] public static extern IntPtr GlobalAlloc(uint uFlags, UIntPtr dwBytes);
        [DllImport("kernel32.dll")] public static extern IntPtr GlobalFree(IntPtr hMem);

        // User32
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern ushort RegisterClassExW(ref WNDCLASSEXW lpwcx);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr CreateWindowExW(uint exStyle, string className, string title, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);
        [DllImport("user32.dll")] public static extern IntPtr DefWindowProcW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern int GetMessageW(out MSG msg, IntPtr hWnd, uint min, uint max);
        [DllImport("user32.dll")] public static extern bool TranslateMessage(ref MSG msg);
        [DllImport("user32.dll")] public static extern IntPtr DispatchMessageW(ref MSG msg);
        [DllImport("user32.dll")] public static extern void PostQuitMessage(int exitCode);
        [DllImport("user32.dll")] public static extern IntPtr SetTimer(IntPtr hWnd, IntPtr id, uint ms, IntPtr proc);
        [DllImport("user32.dll")] public static extern bool KillTimer(IntPtr hWnd, IntPtr id);
        public const uint PM_REMOVE = 0x0001;
        public const uint QS_ALLINPUT = 0x04FF;

        [StructLayout(LayoutKind.Sequential)]
        public struct UPDATELAYEREDWINDOWINFO
        {
            public uint cbSize;
            public IntPtr hdcDst;
            public IntPtr pptDst;
            public IntPtr psize;
            public IntPtr hdcSrc;
            public IntPtr pptSrc;
            public uint crKey;
            public IntPtr pblend;
            public uint dwFlags;
            public IntPtr prcDirty;
        }

        [DllImport("user32.dll")] public static extern bool PeekMessageW(out MSG msg, IntPtr hWnd, uint msgFilterMin, uint msgFilterMax, uint wRemoveMsg);
        [DllImport("user32.dll")] public static extern bool UpdateLayeredWindowIndirect(IntPtr hwnd, ref UPDATELAYEREDWINDOWINFO info);
        [DllImport("dwmapi.dll")] public static extern int DwmFlush();
        [DllImport("user32.dll")] public static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pptSrc, uint crKey, ref BLENDFUNCTION pblend, uint dwFlags);
        [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("user32.dll")] public static extern bool TrackMouseEvent(ref TRACKMOUSEEVENT lpEventTrack);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT pt);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT r);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern IntPtr SetCapture(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool ReleaseCapture();
        [DllImport("user32.dll")] public static extern IntPtr LoadCursorW(IntPtr hInstance, IntPtr name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowW(string lpClassName, string lpWindowName);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowExW(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string lpszWindow);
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
        [DllImport("user32.dll")] public static extern bool SystemParametersInfoW(int uiAction, int uiParam, ref ANIMATIONINFO pvParam, int fWinIni);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);
        [DllImport("winmm.dll")] public static extern uint timeBeginPeriod(uint uPeriod);
        [DllImport("winmm.dll")] public static extern uint timeEndPeriod(uint uPeriod);
        [DllImport("user32.dll")] public static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc proc, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowTextW(IntPtr hWnd, StringBuilder sb, int max);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromPoint(POINT pt, uint flags);
        [DllImport("user32.dll")] public static extern bool GetMonitorInfoW(IntPtr hMon, ref MONITORINFO mi);
        [DllImport("shcore.dll")] public static extern int GetDpiForMonitor(IntPtr hMon, int dpiType, out uint dpiX, out uint dpiY);
        [DllImport("user32.dll")] public static extern bool AddClipboardFormatListener(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern bool RemoveClipboardFormatListener(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern bool OpenClipboard(IntPtr hWndNewOwner);
        [DllImport("user32.dll")] public static extern bool CloseClipboard();
        [DllImport("user32.dll")] public static extern bool EmptyClipboard();
        [DllImport("user32.dll")] public static extern IntPtr GetClipboardData(uint uFormat);
        [DllImport("user32.dll")] public static extern IntPtr SetClipboardData(uint uFormat, IntPtr hMem);

        // Bluetooth APIs (built into Windows!)
        [DllImport("bthprops.cpl")] private static extern IntPtr BluetoothFindFirstRadio(ref BLUETOOTH_FIND_RADIO_PARAMS pParams, out IntPtr phRadio);
        [DllImport("bthprops.cpl")] private static extern bool BluetoothFindRadioClose(IntPtr hFind);
        [DllImport("bthprops.cpl", CharSet = CharSet.Unicode)] private static extern IntPtr BluetoothFindFirstDevice(ref BLUETOOTH_DEVICE_SEARCH_PARAMS pParams, ref BLUETOOTH_DEVICE_INFO pInfo);
        [DllImport("bthprops.cpl", CharSet = CharSet.Unicode)] private static extern bool BluetoothFindNextDevice(IntPtr hFind, ref BLUETOOTH_DEVICE_INFO pInfo);
        [DllImport("bthprops.cpl")] private static extern bool BluetoothFindDeviceClose(IntPtr hFind);

        // Dxva2 monitor brightness (works on external DDC/CI + fallback cleanly)
        [DllImport("dxva2.dll")] private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, out uint count);
        [DllImport("dxva2.dll", CharSet = CharSet.Unicode)] private static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, uint size, [Out] PHYSICAL_MONITOR[] arr);
        [DllImport("dxva2.dll")] private static extern bool DestroyPhysicalMonitors(uint size, [In] PHYSICAL_MONITOR[] arr);
        [DllImport("dxva2.dll")] private static extern bool GetMonitorBrightness(IntPtr hMon, out uint min, out uint cur, out uint max);
        [DllImport("dxva2.dll")] private static extern bool SetMonitorBrightness(IntPtr hMon, uint brightness);

        // GDI32
        [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO pbmi, uint usage, out IntPtr bits, IntPtr section, uint offset);
        [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] public static extern bool BitBlt(IntPtr hdcDst, int x, int y, int w, int h, IntPtr hdcSrc, int sx, int sy, uint rop);
        [DllImport("user32.dll")] public static extern int SetWindowLongW(IntPtr hWnd, int nIndex, int dwNewLong);
        [DllImport("user32.dll")] public static extern bool SetLayeredWindowAttributes(IntPtr hWnd, uint crKey, byte bAlpha, uint dwFlags);
        [DllImport("user32.dll")] public static extern bool GetLayeredWindowAttributes(IntPtr hWnd, out uint pcrKey, out byte pbAlpha, out uint pdwFlags);

        // Taskbar Styler / Genie Minimize APIs
        [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr hmod, WinEventDelegate proc, uint idProcess, uint idThread, uint dwFlags);
        [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr hHook);
        [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr SetWindowsHookExW(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool UnhookWindowsHookEx(IntPtr hhk);
        [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vKey);
        [DllImport("user32.dll")] public static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);
        [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);
        [DllImport("user32.dll")] public static extern IntPtr GetWindowDC(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);
        [DllImport("user32.dll")] public static extern int GetWindowLongW(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")] public static extern IntPtr GetClassLongPtrW(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")] public static extern bool GetWindowPlacement(IntPtr hWnd, ref WINDOWPLACEMENT lpwndpl);
        [DllImport("user32.dll")] public static extern IntPtr SendMessageTimeoutW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, uint fuFlags, uint uTimeout, out IntPtr lpdwResult);
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr hIcon);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out int value, int size);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out RECT value, int size);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        [DllImport("shell32.dll")] public static extern UIntPtr SHAppBarMessage(uint dwMessage, ref APPBARDATA pData);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassNameW(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);
        [DllImport("kernel32.dll")] public static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern bool QueryFullProcessImageNameW(IntPtr hProcess, uint dwFlags, StringBuilder lpExeName, ref uint lpdwSize);

        // Shell32
        [DllImport("shell32.dll")] public static extern void DragAcceptFiles(IntPtr hWnd, bool fAccept);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern uint DragQueryFileW(IntPtr hDrop, uint iFile, StringBuilder lpszFile, uint cch);
        [DllImport("shell32.dll")] public static extern void DragFinish(IntPtr hDrop);

        public static void SendWinKeyCombo(byte vk)
        {
            try
            {
                keybd_event(VK_LWIN, 0, 0, UIntPtr.Zero);
                keybd_event(vk, 0, 0, UIntPtr.Zero);
                keybd_event(vk, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
                keybd_event(VK_LWIN, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
            }
            catch { }
        }

        public static bool IsNetworkConnected(out bool isWifi)
        {
            isWifi = false;
            bool anyUp = false;
            try
            {
                var nics = System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces();
                for (int i = 0; i < nics.Length; i++)
                {
                    var n = nics[i];
                    if (n.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                    var t = n.NetworkInterfaceType;
                    if (t == System.Net.NetworkInformation.NetworkInterfaceType.Loopback ||
                        t == System.Net.NetworkInformation.NetworkInterfaceType.Tunnel) continue;
                    anyUp = true;
                    if (t == System.Net.NetworkInformation.NetworkInterfaceType.Wireless80211)
                        isWifi = true;
                }
            }
            catch { }
            return anyUp;
        }

        public static readonly uint CurrentProcessId = (uint)Process.GetCurrentProcess().Id;

        public static bool IsOwnProcessWindow(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return false;
            try
            {
                uint pid;
                GetWindowThreadProcessId(hwnd, out pid);
                return pid == CurrentProcessId;
            }
            catch { return false; }
        }

        public static void TrimMemory()
        {
#if AVORA_HOSTED
            // Do not call EmptyWorkingSet / SetProcessWorkingSetSize inside the WinUI 3 host process;
            // thrashing active CoreMessagingXP / DirectComposition pages causes instability and stalls.
            return;
#else
            try
            {
                GC.Collect(1, GCCollectionMode.Optimized, false);
                EmptyWorkingSet(GetCurrentProcess());
                SetProcessWorkingSetSize(GetCurrentProcess(), new IntPtr(-1), new IntPtr(-1));
            }
            catch { }
#endif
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

        public static RECT GetTargetWorkArea(bool followMouse)
        {
            try
            {
                POINT pt = new POINT { X = 0, Y = 0 };
                if (followMouse) GetCursorPos(out pt);
                IntPtr hMon = MonitorFromPoint(pt, 1);
                MONITORINFO mi = new MONITORINFO();
                mi.cbSize = (uint)Marshal.SizeOf(typeof(MONITORINFO));
                if (GetMonitorInfoW(hMon, ref mi))
                    return mi.rcWork;
            }
            catch { }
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

        public static string ReadClipboardText(IntPtr hwnd)
        {
            string res = null;
            if (!OpenClipboard(hwnd)) return null;
            try
            {
                IntPtr hData = GetClipboardData(CF_UNICODETEXT);
                if (hData != IntPtr.Zero)
                {
                    IntPtr p = GlobalLock(hData);
                    if (p != IntPtr.Zero)
                    {
                        try { res = Marshal.PtrToStringUni(p); }
                        finally { GlobalUnlock(hData); }
                    }
                }
            }
            catch { }
            finally { CloseClipboard(); }
            return res;
        }

        public static bool WriteClipboardText(IntPtr hwnd, string text)
        {
            if (text == null) return false;
            if (!OpenClipboard(hwnd)) return false;
            try
            {
                EmptyClipboard();
                byte[] bytes = Encoding.Unicode.GetBytes(text + "\0");
                IntPtr hMem = GlobalAlloc(GMEM_MOVEABLE, new UIntPtr((uint)bytes.Length));
                if (hMem == IntPtr.Zero) return false;
                IntPtr p = GlobalLock(hMem);
                if (p == IntPtr.Zero) { GlobalFree(hMem); return false; }
                Marshal.Copy(bytes, 0, p, bytes.Length);
                GlobalUnlock(hMem);
                if (SetClipboardData(CF_UNICODETEXT, hMem) == IntPtr.Zero)
                {
                    GlobalFree(hMem);
                    return false;
                }
                return true;
            }
            catch { return false; }
            finally { CloseClipboard(); }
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

        public static List<BluetoothDeviceInfo> QueryBluetoothDevices()
        {
            var list = new List<BluetoothDeviceInfo>();
            try
            {
                var rParams = new BLUETOOTH_FIND_RADIO_PARAMS();
                rParams.dwSize = (uint)Marshal.SizeOf(typeof(BLUETOOTH_FIND_RADIO_PARAMS));
                IntPtr hRadio;
                IntPtr hFindRadio = BluetoothFindFirstRadio(ref rParams, out hRadio);
                if (hFindRadio != IntPtr.Zero)
                {
                    try
                    {
                        var dParams = new BLUETOOTH_DEVICE_SEARCH_PARAMS();
                        dParams.dwSize = (uint)Marshal.SizeOf(typeof(BLUETOOTH_DEVICE_SEARCH_PARAMS));
                        dParams.fReturnAuthenticated = true;
                        dParams.fReturnRemembered = true;
                        dParams.fReturnConnected = true;
                        dParams.fIssueInquiry = false;
                        dParams.hRadio = hRadio;

                        var dInfo = new BLUETOOTH_DEVICE_INFO();
                        dInfo.dwSize = (uint)Marshal.SizeOf(typeof(BLUETOOTH_DEVICE_INFO));
                        IntPtr hDev = BluetoothFindFirstDevice(ref dParams, ref dInfo);
                        if (hDev != IntPtr.Zero)
                        {
                            try
                            {
                                do
                                {
                                    if (string.IsNullOrWhiteSpace(dInfo.szName)) continue;
                                    string kind = ClassifyBtKind(dInfo.ulClassofDevice, dInfo.szName);
                                    list.Add(new BluetoothDeviceInfo
                                    {
                                        Name = dInfo.szName.Trim(),
                                        Connected = dInfo.fConnected,
                                        Kind = kind,
                                        BatteryPercent = -1
                                    });
                                    dInfo.dwSize = (uint)Marshal.SizeOf(typeof(BLUETOOTH_DEVICE_INFO));
                                } while (list.Count < 8 && BluetoothFindNextDevice(hDev, ref dInfo));
                            }
                            finally { BluetoothFindDeviceClose(hDev); }
                        }
                    }
                    finally
                    {
                        CloseHandle(hRadio);
                        BluetoothFindRadioClose(hFindRadio);
                    }
                }
            }
            catch { }

            // Sort connected devices first
            list.Sort(delegate (BluetoothDeviceInfo a, BluetoothDeviceInfo b)
            {
                if (a.Connected != b.Connected) return a.Connected ? -1 : 1;
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });
            return list;
        }

        private static string ClassifyBtKind(uint cod, string name)
        {
            string nl = (name ?? "").ToLowerInvariant();
            if (nl.Contains("buds") || nl.Contains("pods") || nl.Contains("head") || nl.Contains("wh-") || nl.Contains("audio")) return "Headphones";
            if (nl.Contains("mouse") || nl.Contains("mx ")) return "Mouse";
            if (nl.Contains("key") || nl.Contains("kbd")) return "Keyboard";
            if (nl.Contains("phone") || nl.Contains("iphone") || nl.Contains("pixel") || nl.Contains("galaxy")) return "Phone";
            uint major = (cod >> 8) & 0x1F;
            if (major == 4) return "Audio";
            if (major == 5) return "Peripheral";
            if (major == 2) return "Phone";
            return "Device";
        }

        public static int GetBrightnessPercent(out bool supported)
        {
            supported = false;
            try
            {
                POINT pt = new POINT { X = 0, Y = 0 };
                IntPtr hMon = MonitorFromPoint(pt, 1);
                uint count;
                if (GetNumberOfPhysicalMonitorsFromHMONITOR(hMon, out count) && count > 0)
                {
                    var arr = new PHYSICAL_MONITOR[count];
                    if (GetPhysicalMonitorsFromHMONITOR(hMon, count, arr))
                    {
                        try
                        {
                            uint min, cur, max;
                            if (GetMonitorBrightness(arr[0].hPhysicalMonitor, out min, out cur, out max) && max > min)
                            {
                                supported = true;
                                return (int)Math.Round(((double)(cur - min) / (max - min)) * 100.0);
                            }
                        }
                        finally { DestroyPhysicalMonitors(count, arr); }
                    }
                }
            }
            catch { }
            return GetWmiBrightnessPercent(out supported);
        }

        public static bool SetBrightnessPercent(int pct)
        {
            pct = Math.Max(0, Math.Min(100, pct));
            try
            {
                POINT pt = new POINT { X = 0, Y = 0 };
                IntPtr hMon = MonitorFromPoint(pt, 1);
                uint count;
                if (GetNumberOfPhysicalMonitorsFromHMONITOR(hMon, out count) && count > 0)
                {
                    var arr = new PHYSICAL_MONITOR[count];
                    if (GetPhysicalMonitorsFromHMONITOR(hMon, count, arr))
                    {
                        try
                        {
                            uint min, cur, max;
                            if (GetMonitorBrightness(arr[0].hPhysicalMonitor, out min, out cur, out max) && max > min)
                            {
                                uint target = min + (uint)Math.Round((pct / 100.0) * (max - min));
                                if (SetMonitorBrightness(arr[0].hPhysicalMonitor, target))
                                    return true;
                            }
                        }
                        finally { DestroyPhysicalMonitors(count, arr); }
                    }
                }
            }
            catch { }
            return SetWmiBrightnessPercent(pct);
        }

        private static readonly object _wmiBrightLock = new object();

        private static int GetWmiBrightnessPercent(out bool supported)
        {
            supported = false;
            lock (_wmiBrightLock)
            {
                try
                {
                    Type locType = Type.GetTypeFromProgID("WbemScripting.SWbemLocator");
                    if (locType == null) return -1;
                    dynamic loc = Activator.CreateInstance(locType);
                    dynamic svc = loc.ConnectServer(".", @"root\WMI");
                    dynamic items = svc.ExecQuery("SELECT CurrentBrightness FROM WmiMonitorBrightness");
                    foreach (dynamic it in items)
                    {
                        object val = it.Properties_.Item("CurrentBrightness").Value;
                        if (val != null)
                        {
                            supported = true;
                            return Math.Max(0, Math.Min(100, Convert.ToInt32(val)));
                        }
                    }
                }
                catch { }
            }
            return -1;
        }

        private static bool SetWmiBrightnessPercent(int pct)
        {
            lock (_wmiBrightLock)
            {
                try
                {
                    Type locType = Type.GetTypeFromProgID("WbemScripting.SWbemLocator");
                    if (locType == null) return false;
                    dynamic loc = Activator.CreateInstance(locType);
                    dynamic svc = loc.ConnectServer(".", @"root\WMI");
                    dynamic items = svc.ExecQuery("SELECT * FROM WmiMonitorBrightnessMethods");
                    bool ok = false;
                    foreach (dynamic it in items)
                    {
                        dynamic method = it.Methods_.Item("WmiSetBrightness");
                        dynamic inParams = method.InParameters.SpawnInstance_();
                        inParams.Properties_.Item("Brightness").Value = (byte)pct;
                        inParams.Properties_.Item("Timeout").Value = 1;
                        it.ExecMethod_("WmiSetBrightness", inParams);
                        ok = true;
                    }
                    return ok;
                }
                catch { }
            }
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
                        return true;
                    }
                    return true;
                }, IntPtr.Zero);
            }
            catch { }
            source = foundSrc;
            return foundTitle;
        }
    }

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

        public static void SetOutputVolume(float scalar)
        {
            EnsureInit();
            try
            {
                if (_renderVol != null)
                {
                    float v = Math.Max(0f, Math.Min(1f, scalar));
                    Guid empty = Guid.Empty;
                    _renderVol.SetMasterVolumeLevelScalar(v, ref empty);
                    if (v > 0.005f) _renderVol.SetMute(false, ref empty);
                }
            }
            catch { }
        }

        public static void ToggleOutputMute()
        {
            EnsureInit();
            try
            {
                if (_renderVol != null)
                {
                    bool m;
                    _renderVol.GetMute(out m);
                    Guid empty = Guid.Empty;
                    _renderVol.SetMute(!m, ref empty);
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
