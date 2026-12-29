using System.Runtime.InteropServices;

namespace WinPersonalization.App.Services;

/// <summary>
/// Pure Win32 Shell_NotifyIconW system tray host (no WinForms dependency).
/// Keeps Avora running in Hidden Icons when the Studio window is closed — like Discord/WhatsApp —
/// and automatically restores the tray icon if Explorer restarts.
/// </summary>
public sealed class SystemTrayIconService : IDisposable
{
    private const uint WmUser = 0x0400;
    private const uint WmTrayCallback = WmUser + 0x101;
    private const uint WmNull = 0x0000;
    private const uint WmLButtonUp = 0x0202;
    private const uint WmLButtonDblClk = 0x0203;
    private const uint WmRButtonUp = 0x0205;
    private const uint WmContextMenu = 0x007B;
    private const uint WmQueryEndSession = 0x0011;
    private const uint WmEndSession = 0x0016;
    private const uint WmNcDestroy = 0x0082;

    private const uint NimAdd = 0x00000000;
    private const uint NimModify = 0x00000001;
    private const uint NimDelete = 0x00000002;
    private const uint NifMessage = 0x00000001;
    private const uint NifIcon = 0x00000002;
    private const uint NifTip = 0x00000004;
    private const uint NifInfo = 0x00000010;
    private const uint NiifInfo = 0x00000001;

    private const uint ImageIcon = 1;
    private const uint LrLoadFromFile = 0x00000010;
    private const uint LrDefaultSize = 0x00000040;
    private const int IdiApplication = 32512;

    private const uint MfString = 0x0000;
    private const uint MfSeparator = 0x0800;
    private const uint MfDefault = 0x1000;
    private const uint TpmRightButton = 0x0002;
    private const uint TpmReturnCmd = 0x0100;
    private const uint TpmNonotify = 0x0080;

    private const uint CmdOpenStudio = 1;
    private const uint CmdToggleIsland = 2;
    private const uint CmdRestoreTaskbar = 3;
    private const uint CmdQuitAll = 4;

    private static readonly UIntPtr SubclassId = new(0x41565452); // 'AVTR'
    private readonly uint _wmTaskbarCreated;
    private readonly SubclassProc _subclassProc;
    private IntPtr _hwnd;
    private IntPtr _hIcon;
    private bool _ownsIcon;
    private bool _added;
    private bool _subclassAttached;
    private bool _disposed;

    public event Action? OpenStudioRequested;
    public event Action? ToggleIslandRequested;
    public event Action? RestoreTaskbarRequested;
    public event Action? QuitAllRequested;
    public event Action? SessionEnding;

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate IntPtr SubclassProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam, UIntPtr uIdSubclass, UIntPtr dwRefData);

    [StructLayout(LayoutKind.Sequential)]
    private struct PointStruct { public int X, Y; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconDataW
    {
        public uint cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szTip;
        public uint dwState;
        public uint dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string szInfo;
        public uint uTimeoutOrVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string szInfoTitle;
        public uint dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Shell_NotifyIconW(uint dwMessage, ref NotifyIconDataW lpData);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadImageW(IntPtr hInst, string name, uint type, int cx, int cy, uint fuLoad);

    [DllImport("user32.dll")]
    private static extern IntPtr LoadIconW(IntPtr hInstance, IntPtr lpIconName);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessageW(string lpString);

    [DllImport("user32.dll")]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AppendMenuW(IntPtr hMenu, uint uFlags, UIntPtr uIDNewItem, string? lpNewItem);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetMenuDefaultItem(IntPtr hMenu, uint uItem, uint fByPos);

    [DllImport("user32.dll")]
    private static extern uint TrackPopupMenuEx(IntPtr hmenu, uint fuFlags, int x, int y, IntPtr hwnd, IntPtr lptpm);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyMenu(IntPtr hMenu);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out PointStruct lpPoint);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessageW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("comctl32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowSubclass(IntPtr hWnd, SubclassProc pfnSubclass, UIntPtr uIdSubclass, UIntPtr dwRefData);

    [DllImport("comctl32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RemoveWindowSubclass(IntPtr hWnd, SubclassProc pfnSubclass, UIntPtr uIdSubclass);

    [DllImport("comctl32.dll")]
    private static extern IntPtr DefSubclassProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);

    public SystemTrayIconService()
    {
        _wmTaskbarCreated = RegisterWindowMessageW("TaskbarCreated");
        _subclassProc = OnSubclassMessage;
    }

    public void Attach(IntPtr hwnd, string? iconPath = null)
    {
        if (hwnd == IntPtr.Zero || _disposed) return;

        DetachIcon();
        DetachSubclass();

        _hwnd = hwnd;
        _subclassAttached = SetWindowSubclass(_hwnd, _subclassProc, SubclassId, UIntPtr.Zero);

        if (!string.IsNullOrWhiteSpace(iconPath) && File.Exists(iconPath))
        {
            _hIcon = LoadImageW(IntPtr.Zero, iconPath, ImageIcon, 16, 16, LrLoadFromFile);
            _ownsIcon = _hIcon != IntPtr.Zero;
        }
        if (_hIcon == IntPtr.Zero)
        {
            _hIcon = LoadIconW(IntPtr.Zero, new IntPtr(IdiApplication));
            _ownsIcon = false;
        }

        AddTrayIcon();
    }

    public void ShowBalloonHint(string title, string message)
    {
        if (!_added || _hwnd == IntPtr.Zero || _disposed) return;

        var data = CreateBaseData();
        data.uFlags = NifInfo;
        data.szInfoTitle = title;
        data.szInfo = message;
        data.dwInfoFlags = NiifInfo;
        data.uTimeoutOrVersion = 3500;
        _ = Shell_NotifyIconW(NimModify, ref data);
    }

    private void AddTrayIcon()
    {
        if (_hwnd == IntPtr.Zero || _disposed) return;
        var data = CreateBaseData();
        data.uFlags = NifMessage | NifIcon | NifTip;
        data.uCallbackMessage = WmTrayCallback;
        data.hIcon = _hIcon;
        data.szTip = "Avora — Click to open Studio";
        _added = Shell_NotifyIconW(NimAdd, ref data);
    }

    private NotifyIconDataW CreateBaseData() => new()
    {
        cbSize = (uint)Marshal.SizeOf<NotifyIconDataW>(),
        hWnd = _hwnd,
        uID = 1,
        szTip = string.Empty,
        szInfo = string.Empty,
        szInfoTitle = string.Empty
    };

    private void ShowContextMenu()
    {
        var menu = CreatePopupMenu();
        if (menu == IntPtr.Zero) return;

        try
        {
            AppendMenuW(menu, MfString | MfDefault, new UIntPtr(CmdOpenStudio), "Open Avora Studio");
            AppendMenuW(menu, MfString, new UIntPtr(CmdToggleIsland), "Show / Hide Dynamic Island\tCtrl+Alt+D");
            AppendMenuW(menu, MfString, new UIntPtr(CmdRestoreTaskbar), "Restore Native Taskbar\tCtrl+Alt+Shift+T");
            AppendMenuW(menu, MfSeparator, UIntPtr.Zero, null);
            AppendMenuW(menu, MfString, new UIntPtr(CmdQuitAll), "Quit All Avora\tCtrl+Alt+Shift+Q");
            SetMenuDefaultItem(menu, CmdOpenStudio, 0);

            GetCursorPos(out var pt);
            SetForegroundWindow(_hwnd);
            var cmd = TrackPopupMenuEx(menu, TpmRightButton | TpmReturnCmd | TpmNonotify, pt.X, pt.Y, _hwnd, IntPtr.Zero);
            PostMessageW(_hwnd, WmNull, IntPtr.Zero, IntPtr.Zero);

            switch (cmd)
            {
                case CmdOpenStudio:
                    OpenStudioRequested?.Invoke();
                    break;
                case CmdToggleIsland:
                    ToggleIslandRequested?.Invoke();
                    break;
                case CmdRestoreTaskbar:
                    RestoreTaskbarRequested?.Invoke();
                    break;
                case CmdQuitAll:
                    QuitAllRequested?.Invoke();
                    break;
            }
        }
        finally
        {
            DestroyMenu(menu);
        }
    }

    private IntPtr OnSubclassMessage(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam, UIntPtr uIdSubclass, UIntPtr dwRefData)
    {
        if (uMsg == WmTrayCallback)
        {
            var evt = (uint)(lParam.ToInt64() & 0xFFFF);
            if (evt == WmLButtonUp || evt == WmLButtonDblClk)
            {
                OpenStudioRequested?.Invoke();
                return IntPtr.Zero;
            }
            if (evt == WmRButtonUp || evt == WmContextMenu)
            {
                ShowContextMenu();
                return IntPtr.Zero;
            }
        }
        else if (_wmTaskbarCreated != 0 && uMsg == _wmTaskbarCreated)
        {
            AddTrayIcon();
        }
        else if (uMsg == WmQueryEndSession || (uMsg == WmEndSession && wParam != IntPtr.Zero))
        {
            SessionEnding?.Invoke();
        }
        else if (uMsg == WmNcDestroy)
        {
            DetachIcon();
            _subclassAttached = false;
        }

        return DefSubclassProc(hWnd, uMsg, wParam, lParam);
    }

    private void DetachIcon()
    {
        if (_added && _hwnd != IntPtr.Zero)
        {
            var data = CreateBaseData();
            _ = Shell_NotifyIconW(NimDelete, ref data);
            _added = false;
        }
        if (_ownsIcon && _hIcon != IntPtr.Zero)
        {
            DestroyIcon(_hIcon);
            _hIcon = IntPtr.Zero;
            _ownsIcon = false;
        }
    }

    private void DetachSubclass()
    {
        if (_subclassAttached && _hwnd != IntPtr.Zero)
        {
            _ = RemoveWindowSubclass(_hwnd, _subclassProc, SubclassId);
            _subclassAttached = false;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        DetachIcon();
        DetachSubclass();
    }
}
