using System.Runtime.InteropServices;

namespace WinPersonalization.Platform.Windowing;

/// <summary>
/// Captures the exact live desktop application pixels directly behind a floating glass rectangle
/// without hiding the floating window or using WDA_EXCLUDEFROMCAPTURE (100% screenshot-safe,
/// zero self-capture feedback loop, exact coordinate cropping for PW_RENDERFULLCONTENT apps).
/// </summary>
public static class DesktopWindowBackdropSampler
{
    private const uint GW_HWNDNEXT = 2;
    private const int DWMWA_CLOAKED = 14;
    private const uint PW_RENDERFULLCONTENT = 0x00000002;
    private const uint SRCCOPY = 0x00CC0020;
    private const int GWL_EXSTYLE = -20;
    private const long WS_EX_TOOLWINDOW = 0x00000080L;

    private static readonly object ExcludedLock = new();
    private static readonly HashSet<IntPtr> ExcludedHwnds = [];

    private static readonly object BufferLock = new();
    private static byte[] s_scratch = [];
    private static byte[] s_zero = [];

    public static void RegisterExcludedWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        lock (ExcludedLock)
        {
            ExcludedHwnds.Add(hwnd);
        }
    }

    public static void UnregisterExcludedWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        lock (ExcludedLock)
        {
            ExcludedHwnds.Remove(hwnd);
        }
    }

    /// <summary>
    /// Captures visible app windows intersecting the given physical screen rect into <paramref name="dstBgra"/>
    /// (length >= width * height * 4), compositing back-to-front over whatever base pixels are already in
    /// <paramref name="dstBgra"/> (such as the cropped desktop wallpaper).
    /// Returns true if at least one non-desktop app window intersected the region.
    /// </summary>
    public static bool CompositeVisibleWindowsIntoBgra(
        int screenX,
        int screenY,
        int width,
        int height,
        byte[] dstBgra)
    {
        if (width < 4 || height < 4 || dstBgra.Length < width * height * 4)
        {
            return false;
        }

        var hits = CollectIntersectingWindows(screenX, screenY, width, height, maxWindows: 3);
        if (hits.Count == 0)
        {
            return false;
        }

        var hdcScreen = GetDC(IntPtr.Zero);
        if (hdcScreen == IntPtr.Zero) return false;

        var dstDc = CreateCompatibleDC(hdcScreen);
        if (dstDc == IntPtr.Zero)
        {
            _ = ReleaseDC(IntPtr.Zero, hdcScreen);
            return false;
        }

        var dstBmi = new BITMAPINFO
        {
            bmiHeader = new BITMAPINFOHEADER
            {
                biSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>(),
                biWidth = width,
                biHeight = -height, // top-down DIB
                biPlanes = 1,
                biBitCount = 32,
                biCompression = 0 // BI_RGB
            }
        };

        var dstDib = CreateDIBSection(dstDc, ref dstBmi, 0, out var dstBitsPtr, IntPtr.Zero, 0);
        if (dstDib == IntPtr.Zero || dstBitsPtr == IntPtr.Zero)
        {
            _ = DeleteDC(dstDc);
            _ = ReleaseDC(IntPtr.Zero, hdcScreen);
            return false;
        }

        var oldDstObj = SelectObject(dstDc, dstDib);
        var renderedAny = false;

        lock (BufferLock)
        {
            try
            {
                var byteCount = width * height * 4;
                if (s_scratch.Length != byteCount) s_scratch = new byte[byteCount];
                if (s_zero.Length != byteCount) s_zero = new byte[byteCount];

                // Draw back-to-front so topmost app window directly behind the Island wins.
                for (var i = hits.Count - 1; i >= 0; i--)
                {
                    var (winHwnd, winRect) = hits[i];

                    // Intersection in screen coordinates
                    var ix0 = Math.Max(screenX, winRect.Left);
                    var iy0 = Math.Max(screenY, winRect.Top);
                    var ix1 = Math.Min(screenX + width, winRect.Right);
                    var iy1 = Math.Min(screenY + height, winRect.Bottom);
                    var iw = ix1 - ix0;
                    var ih = iy1 - iy0;
                    if (iw < 2 || ih < 2) continue;

                    // PW_RENDERFULLCONTENT ignores SetViewportOrgEx on Chromium/Edge/WinUI 3 windows
                    // and always renders starting at the target window's (0, 0). Capture a tight slice
                    // from (0, 0) up to (ix1 - winRect.Left, iy1 - winRect.Top), then BitBlt the exact
                    // sub-rectangle directly behind the Island!
                    var srcX = Math.Max(0, ix0 - winRect.Left);
                    var srcY = Math.Max(0, iy0 - winRect.Top);
                    var capWinW = Math.Clamp(srcX + iw, 4, 3840);
                    var capWinH = Math.Clamp(srcY + ih, 4, 2160);

                    // Skip excessively tall bottom-of-screen crops (>600px) to keep CPU negligible
                    if (capWinH > 640) continue;

                    var winDc = CreateCompatibleDC(hdcScreen);
                    if (winDc == IntPtr.Zero) continue;

                    var winBmp = CreateCompatibleBitmap(hdcScreen, capWinW, capWinH);
                    if (winBmp == IntPtr.Zero)
                    {
                        _ = DeleteDC(winDc);
                        continue;
                    }

                    var oldWinObj = SelectObject(winDc, winBmp);
                    try
                    {
                        // Render target window's top-left slice [0..capWinW, 0..capWinH]
                        var ok = PrintWindow(winHwnd, winDc, PW_RENDERFULLCONTENT);
                        if (!ok) continue;

                        // Clear dst DIB slice before BitBlt
                        Marshal.Copy(s_zero, 0, dstBitsPtr, byteCount);

                        var dstX = ix0 - screenX;
                        var dstY = iy0 - screenY;
                        _ = BitBlt(dstDc, dstX, dstY, iw, ih, winDc, srcX, srcY, SRCCOPY);
                        Marshal.Copy(dstBitsPtr, s_scratch, 0, byteCount);

                        // Verify we actually captured non-empty pixels inside the intersection
                        var hasNonZero = false;
                        for (var y = dstY; y < dstY + ih && !hasNonZero; y++)
                        {
                            var rowBase = y * width * 4;
                            for (var x = dstX; x < dstX + iw; x++)
                            {
                                var idx = rowBase + x * 4;
                                if (s_scratch[idx] != 0 || s_scratch[idx + 1] != 0 || s_scratch[idx + 2] != 0)
                                {
                                    hasNonZero = true;
                                    break;
                                }
                            }
                        }

                        if (!hasNonZero) continue;

                        for (var y = dstY; y < dstY + ih; y++)
                        {
                            var rowBase = y * width * 4;
                            for (var x = dstX; x < dstX + iw; x++)
                            {
                                var idx = rowBase + x * 4;
                                dstBgra[idx] = s_scratch[idx];
                                dstBgra[idx + 1] = s_scratch[idx + 1];
                                dstBgra[idx + 2] = s_scratch[idx + 2];
                                dstBgra[idx + 3] = 255;
                            }
                        }

                        renderedAny = true;
                    }
                    finally
                    {
                        _ = SelectObject(winDc, oldWinObj);
                        _ = DeleteObject(winBmp);
                        _ = DeleteDC(winDc);
                    }
                }
            }
            finally
            {
                _ = SelectObject(dstDc, oldDstObj);
                _ = DeleteObject(dstDib);
                _ = DeleteDC(dstDc);
                _ = ReleaseDC(IntPtr.Zero, hdcScreen);
            }
        }

        return renderedAny;
    }

    private static List<(IntPtr Hwnd, RECT Rect)> CollectIntersectingWindows(
        int screenX,
        int screenY,
        int width,
        int height,
        int maxWindows)
    {
        var results = new List<(IntPtr, RECT)>(maxWindows);
        var right = screenX + width;
        var bottom = screenY + height;

        var hwnd = GetTopWindow(IntPtr.Zero);
        var guard = 0;
        while (hwnd != IntPtr.Zero && guard++ < 256 && results.Count < maxWindows)
        {
            bool isExcluded;
            lock (ExcludedLock)
            {
                isExcluded = ExcludedHwnds.Contains(hwnd);
            }

            if (!isExcluded && IsWindowVisible(hwnd) && !IsIconic(hwnd))
            {
                if (DwmGetWindowAttribute(hwnd, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked == 0)
                {
                    var exStyle = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
                    var isTool = (exStyle & WS_EX_TOOLWINDOW) != 0;
                    if (!isTool || GetWindowTextLength(hwnd) > 0)
                    {
                        if (GetWindowRect(hwnd, out var r) &&
                            r.Right > screenX && r.Left < right &&
                            r.Bottom > screenY && r.Top < bottom &&
                            (r.Right - r.Left) >= 40 && (r.Bottom - r.Top) >= 24)
                        {
                            var cls = GetWindowClassName(hwnd);
                            if (cls is not ("Progman" or "WorkerW" or "Shell_TrayWnd" or "Windows.UI.Core.CoreWindow"))
                            {
                                results.Add((hwnd, r));
                            }
                        }
                    }
                }
            }

            hwnd = GetWindow(hwnd, GW_HWNDNEXT);
        }

        return results;
    }

    private static string GetWindowClassName(IntPtr hwnd)
    {
        var buffer = new char[64];
        var len = GetClassName(hwnd, buffer, buffer.Length);
        return len > 0 ? new string(buffer, 0, len) : string.Empty;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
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
    private struct BITMAPINFO
    {
        public BITMAPINFOHEADER bmiHeader;
        public uint bmiColors;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetTopWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, [Out] char[] lpClassName, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern int GetWindowTextLength(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int nWidth, int nHeight);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO pbmi, uint usage, out IntPtr ppvBits, IntPtr hSection, uint offset);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr hdc, IntPtr h);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr ho);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool BitBlt(IntPtr hdc, int x, int y, int cx, int cy, IntPtr hdcSrc, int x1, int y1, uint rop);
}
