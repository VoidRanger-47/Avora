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
    /// (zero boxy DWM/GDI window region clipping) and optionally excludes it from desktop capture
    /// while live optical glass refraction samples the screen directly behind it.
    /// </summary>
    public static void SetExcludeFromCapture(IntPtr hwnd, bool exclude)
    {
        if (hwnd == IntPtr.Zero) return;
        try
        {
            _ = DynamicIslandNative.SetWindowRgn(hwnd, IntPtr.Zero, true);
            _ = DynamicIslandNative.SetWindowDisplayAffinity(
                hwnd,
                exclude ? DynamicIslandNative.WDA_EXCLUDEFROMCAPTURE : DynamicIslandNative.WDA_NONE);
        }
        catch
        {
        }
    }

    /// <summary>
    /// Captures a raw BGRA32 screen region (screen coordinates) into the provided buffer
    /// (resizing the buffer only when dimensions change). Used by the Liquid Glass optical lens.
    /// </summary>
    public static bool CaptureScreenRegionBgra(int screenX, int screenY, int width, int height, ref byte[] buffer)
    {
        if (width <= 0 || height <= 0) return false;
        var needed = width * height * 4;
        if (buffer.Length != needed)
        {
            buffer = new byte[needed];
        }

        var screenDc = DynamicIslandNative.GetDC(IntPtr.Zero);
        if (screenDc == IntPtr.Zero) return false;

        var memDc = IntPtr.Zero;
        var hBmp = IntPtr.Zero;
        var oldObj = IntPtr.Zero;
        try
        {
            memDc = DynamicIslandNative.CreateCompatibleDC(screenDc);
            if (memDc == IntPtr.Zero) return false;

            hBmp = DynamicIslandNative.CreateCompatibleBitmap(screenDc, width, height);
            if (hBmp == IntPtr.Zero) return false;

            oldObj = DynamicIslandNative.SelectObject(memDc, hBmp);
            if (!DynamicIslandNative.BitBlt(memDc, 0, 0, width, height, screenDc, screenX, screenY, DynamicIslandNative.SRCCOPY))
            {
                return false;
            }

            var bi = new DynamicIslandNative.BITMAPINFO
            {
                bmiHeader = new DynamicIslandNative.BITMAPINFOHEADER
                {
                    biSize = (uint)Marshal.SizeOf<DynamicIslandNative.BITMAPINFOHEADER>(),
                    biWidth = width,
                    biHeight = -height, // top-down DIB
                    biPlanes = 1,
                    biBitCount = 32,
                    biCompression = DynamicIslandNative.BI_RGB
                }
            };

            return DynamicIslandNative.GetDIBits(memDc, hBmp, 0, (uint)height, buffer, ref bi, DynamicIslandNative.DIB_RGB_COLORS) != 0;
        }
        catch
        {
            return false;
        }
        finally
        {
            if (oldObj != IntPtr.Zero && memDc != IntPtr.Zero) DynamicIslandNative.SelectObject(memDc, oldObj);
            if (hBmp != IntPtr.Zero) DynamicIslandNative.DeleteObject(hBmp);
            if (memDc != IntPtr.Zero) DynamicIslandNative.DeleteDC(memDc);
            DynamicIslandNative.ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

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
