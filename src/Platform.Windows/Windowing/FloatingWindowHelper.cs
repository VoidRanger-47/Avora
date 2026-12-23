using System.Runtime.InteropServices;
using WinPersonalization.Platform.Interop;

namespace WinPersonalization.Platform.Windowing;

public static class FloatingWindowHelper
{
    private static readonly UIntPtr BorderlessSubclassId = new(0x49534C4E); // 'ISLN'
    private static readonly DynamicIslandNative.SUBCLASSPROC BorderlessSubclassProc = OnBorderlessWindowMessage;

    public static void ConfigureTransparentToolWindow(IntPtr hwnd)
    {
        ApplyBorderlessPopupStyles(hwnd);

        var ncDisabled = DynamicIslandNative.DWMNCRP_DISABLED;
        _ = DynamicIslandNative.DwmSetWindowAttribute(
            hwnd,
            DynamicIslandNative.DWMWA_NCRENDERING_POLICY,
            ref ncDisabled,
            sizeof(uint));

        var noRound = DynamicIslandNative.DWMWCP_DONOTROUND;
        _ = DynamicIslandNative.DwmSetWindowAttribute(
            hwnd,
            DynamicIslandNative.DWMWA_WINDOW_CORNER_PREFERENCE,
            ref noRound,
            sizeof(uint));

        var margins = new DynamicIslandNative.MARGINS
        {
            cxLeftWidth = -1,
            cxRightWidth = -1,
            cyTopHeight = -1,
            cyBottomHeight = -1
        };
        _ = DynamicIslandNative.DwmExtendFrameIntoClientArea(hwnd, ref margins);

        // Enable per-pixel alpha transparency over desktop windows using an empty blur region,
        // avoiding opaque dark/white rectangular corners outside XAML rounded borders.
        var emptyBlurRgn = DynamicIslandNative.CreateRectRgn(-2, -2, -1, -1);
        try
        {
            var bb = new DynamicIslandNative.DWM_BLURBEHIND
            {
                dwFlags = DynamicIslandNative.DWM_BB_ENABLE | DynamicIslandNative.DWM_BB_BLURREGION,
                fEnable = true,
                hRgnBlur = emptyBlurRgn,
                fTransitionOnMaximized = false
            };
            _ = DynamicIslandNative.DwmEnableBlurBehindWindow(hwnd, ref bb);
        }
        finally
        {
            if (emptyBlurRgn != IntPtr.Zero)
            {
                DynamicIslandNative.DeleteObject(emptyBlurRgn);
            }
        }

        FinalizePopupFrame(hwnd);
    }

    public static void ConfigureFrostedPopupWindow(IntPtr hwnd)
    {
        ApplyBorderlessPopupStyles(hwnd);

        var round = DynamicIslandNative.DWMWCP_ROUND;
        _ = DynamicIslandNative.DwmSetWindowAttribute(
            hwnd,
            DynamicIslandNative.DWMWA_WINDOW_CORNER_PREFERENCE,
            ref round,
            sizeof(uint));

        var margins = new DynamicIslandNative.MARGINS
        {
            cxLeftWidth = -1,
            cxRightWidth = -1,
            cyTopHeight = -1,
            cyBottomHeight = -1
        };
        _ = DynamicIslandNative.DwmExtendFrameIntoClientArea(hwnd, ref margins);

        FinalizePopupFrame(hwnd);
    }

    /// <summary>
    /// Ensures a borderless WinUI 3 floating window uses pure per-pixel alpha transparency
    /// (zero boxy DWM/GDI window region clipping) and stays 100% visible in all screenshots.
    /// </summary>
    public static void EnsureScreenshotVisibleTransparency(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        try
        {
            DesktopWindowBackdropSampler.RegisterExcludedWindow(hwnd);
            _ = DynamicIslandNative.SetWindowRgn(hwnd, IntPtr.Zero, true);
            _ = DynamicIslandNative.SetWindowDisplayAffinity(hwnd, DynamicIslandNative.WDA_NONE);
        }
        catch
        {
        }
    }

    /// <summary>Returns the current Windows desktop wallpaper file path, if set.</summary>
    public static string? TryGetCurrentWallpaperPath() => NativeMethods.TryGetCurrentWallpaperPath();

    private static void ApplyBorderlessPopupStyles(IntPtr hwnd)
    {
        var style = DynamicIslandNative.GetWindowLongPtr(hwnd, DynamicIslandNative.GWL_STYLE);
        var frameFlags = DynamicIslandNative.WS_CAPTION
                       | DynamicIslandNative.WS_BORDER
                       | DynamicIslandNative.WS_DLGFRAME
                       | DynamicIslandNative.WS_THICKFRAME
                       | DynamicIslandNative.WS_MINIMIZEBOX
                       | DynamicIslandNative.WS_MAXIMIZEBOX
                       | DynamicIslandNative.WS_SYSMENU;
        DynamicIslandNative.SetWindowLongPtr(
            hwnd,
            DynamicIslandNative.GWL_STYLE,
            (style & ~frameFlags) | DynamicIslandNative.WS_POPUP);

        var exStyle = DynamicIslandNative.GetWindowLongPtr(hwnd, DynamicIslandNative.GWL_EXSTYLE);
        DynamicIslandNative.SetWindowLongPtr(
            hwnd,
            DynamicIslandNative.GWL_EXSTYLE,
            exStyle | DynamicIslandNative.WS_EX_TOOLWINDOW | DynamicIslandNative.WS_EX_NOACTIVATE);

        var noneColor = DynamicIslandNative.DWMWA_COLOR_NONE;
        _ = DynamicIslandNative.DwmSetWindowAttribute(
            hwnd,
            DynamicIslandNative.DWMWA_BORDER_COLOR,
            ref noneColor,
            sizeof(uint));
    }

    private static void FinalizePopupFrame(IntPtr hwnd)
    {
        _ = DynamicIslandNative.SetWindowSubclass(hwnd, BorderlessSubclassProc, BorderlessSubclassId, UIntPtr.Zero);

        _ = DynamicIslandNative.SetWindowPos(
            hwnd,
            IntPtr.Zero,
            0, 0, 0, 0,
            DynamicIslandNative.SWP_NOMOVE
            | DynamicIslandNative.SWP_NOSIZE
            | DynamicIslandNative.SWP_NOZORDER
            | DynamicIslandNative.SWP_NOACTIVATE
            | DynamicIslandNative.SWP_FRAMECHANGED);
    }

    public static void SetNoActivate(IntPtr hwnd, bool noActivate)
    {
        if (hwnd == IntPtr.Zero) return;
        var exStyle = DynamicIslandNative.GetWindowLongPtr(hwnd, DynamicIslandNative.GWL_EXSTYLE);
        var updated = noActivate
            ? exStyle | DynamicIslandNative.WS_EX_NOACTIVATE
            : exStyle & ~DynamicIslandNative.WS_EX_NOACTIVATE;
        if (updated != exStyle)
        {
            DynamicIslandNative.SetWindowLongPtr(hwnd, DynamicIslandNative.GWL_EXSTYLE, updated);
        }
    }

    public static IDisposable? AttachOutsideClickDetector(IntPtr hwnd, Func<bool> shouldMonitor, Action onOutsideMouseDown)
    {
        if (hwnd == IntPtr.Zero) return null;
        return new OutsideClickHookScope(hwnd, shouldMonitor, onOutsideMouseDown);
    }

    private sealed class OutsideClickHookScope : IDisposable
    {
        private readonly IntPtr _hwnd;
        private readonly Func<bool> _shouldMonitor;
        private readonly Action _onOutsideMouseDown;
        private readonly DynamicIslandNative.LowLevelMouseProc _hookProc;
        private IntPtr _hookHandle;

        public OutsideClickHookScope(IntPtr hwnd, Func<bool> shouldMonitor, Action onOutsideMouseDown)
        {
            _hwnd = hwnd;
            _shouldMonitor = shouldMonitor;
            _onOutsideMouseDown = onOutsideMouseDown;
            _hookProc = OnMouseEvent;
            _hookHandle = DynamicIslandNative.SetWindowsHookEx(DynamicIslandNative.WH_MOUSE_LL, _hookProc, IntPtr.Zero, 0);
        }

        private IntPtr OnMouseEvent(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && _shouldMonitor())
            {
                var msg = (uint)wParam.ToInt64();
                if (msg == DynamicIslandNative.WM_LBUTTONDOWN || msg == DynamicIslandNative.WM_RBUTTONDOWN)
                {
                    if (DynamicIslandNative.GetWindowRect(_hwnd, out var rect))
                    {
                        var hookStruct = Marshal.PtrToStructure<DynamicIslandNative.MSLLHOOKSTRUCT>(lParam);
                        var inside = hookStruct.pt.X >= rect.Left &&
                                     hookStruct.pt.X < rect.Right &&
                                     hookStruct.pt.Y >= rect.Top &&
                                     hookStruct.pt.Y < rect.Bottom;
                        if (!inside)
                        {
                            _onOutsideMouseDown();
                        }
                    }
                }
            }

            return DynamicIslandNative.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
        }

        public void Dispose()
        {
            if (_hookHandle != IntPtr.Zero)
            {
                DynamicIslandNative.UnhookWindowsHookEx(_hookHandle);
                _hookHandle = IntPtr.Zero;
            }
        }
    }

    private static IntPtr OnBorderlessWindowMessage(
        IntPtr hWnd,
        uint uMsg,
        IntPtr wParam,
        IntPtr lParam,
        UIntPtr uIdSubclass,
        UIntPtr dwRefData)
    {
        if (uMsg == DynamicIslandNative.WM_NCCALCSIZE && wParam != IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        if (uMsg == DynamicIslandNative.WM_ERASEBKGND)
        {
            return (IntPtr)1;
        }

        if (uMsg == DynamicIslandNative.WM_NCDESTROY)
        {
            DynamicIslandNative.RemoveWindowSubclass(hWnd, BorderlessSubclassProc, uIdSubclass);
        }

        return DynamicIslandNative.DefSubclassProc(hWnd, uMsg, wParam, lParam);
    }
}
