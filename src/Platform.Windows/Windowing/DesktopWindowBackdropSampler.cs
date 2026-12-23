using System.Runtime.InteropServices;

namespace WinPersonalization.Platform.Windowing;

/// <summary>
/// Captures the live desktop application windows directly behind a floating glass rectangle
/// without hiding the floating window or using WDA_EXCLUDEFROMCAPTURE (100% screenshot-safe,
/// zero self-capture feedback loop).
/// </summary>
public static class DesktopWindowBackdropSampler
{
    private const uint GW_HWNDNEXT = 2;
    private const int DWMWA_CLOAKED = 14;
    private const uint PW_RENDERFULLCONTENT = 0x00000002;
    private const int GWL_EXSTYLE = -20;
    private const long WS_EX_TOOLWINDOW = 0x00000080L;

    private static readonly object ExcludedLock = new();
    private static readonly HashSet<IntPtr> ExcludedHwnds = [];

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

        var memDc = CreateCompatibleDC(hdcScreen);
        if (memDc == IntPtr.Zero)
        {
            _ = ReleaseDC(IntPtr.Zero, hdcScreen);
            return false;
        }

        var bmi = new BITMAPINFO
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

        var dib = CreateDIBSection(memDc, ref bmi, 0, out var bitsPtr, IntPtr.Zero, 0);
        if (dib == IntPtr.Zero || bitsPtr == IntPtr.Zero)
        {
            _ = DeleteDC(memDc);
            _ = ReleaseDC(IntPtr.Zero, hdcScreen);
            return false;
        }

        var oldObj = SelectObject(memDc, dib);
        var renderedAny = false;

        try
        {
            var byteCount = width * height * 4;
            var scratch = new byte[byteCount];

            // Draw back-to-front so topmost app window behind the Island wins.
            for (var i = hits.Count - 1; i >= 0; i--)
            {
                var (winHwnd, winRect) = hits[i];

                // Clear scratch DIB to 0 before PrintWindow
                Marshal.Copy(new byte[byteCount], 0, bitsPtr, byteCount);

                _ = SetViewportOrgEx(memDc, winRect.Left - screenX, winRect.Top - screenY, IntPtr.Zero);
                var ok = PrintWindow(winHwnd, memDc, PW_RENDERFULLCONTENT);
                _ = SetViewportOrgEx(memDc, 0, 0, IntPtr.Zero);

                if (!ok) continue;

                Marshal.Copy(bitsPtr, scratch, 0, byteCount);

                // Compute intersection bounds inside [0..width, 0..height]
                var ix0 = Math.Max(0, winRect.Left - screenX);
                var iy0 = Math.Max(0, winRect.Top - screenY);
                var ix1 = Math.Min(width, winRect.Right - screenX);
                var iy1 = Math.Min(height, winRect.Bottom - screenY);

                // Check that PrintWindow actually painted non-empty content inside the intersection
                var hasNonZero = false;
                for (var y = iy0; y < iy1 && !hasNonZero; y++)
                {
                    var rowBase = y * width * 4;
                    for (var x = ix0; x < ix1; x++)
                    {
                        var idx = rowBase + x * 4;
                        if (scratch[idx] != 0 || scratch[idx + 1] != 0 || scratch[idx + 2] != 0 || scratch[idx + 3] != 0)
                        {
                            hasNonZero = true;
                            break;
                        }
                    }
                }

                if (!hasNonZero) continue;

                for (var y = iy0; y < iy1; y++)
                {
                    var rowBase = y * width * 4;
                    for (var x = ix0; x < ix1; x++)
                    {
                        var idx = rowBase + x * 4;
                        dstBgra[idx] = scratch[idx];
                        dstBgra[idx + 1] = scratch[idx + 1];
                        dstBgra[idx + 2] = scratch[idx + 2];
                        dstBgra[idx + 3] = 255;
                    }
                }

                renderedAny = true;
            }
        }
        finally
        {
            _ = SelectObject(memDc, oldObj);
            _ = DeleteObject(dib);
            _ = DeleteDC(memDc);
            _ = ReleaseDC(IntPtr.Zero, hdcScreen);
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
                            // Skip Windows desktop host / shell tray / invisible input windows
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
    private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO pbmi, uint usage, out IntPtr ppvBits, IntPtr hSection, uint offset);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr hdc, IntPtr h);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr ho);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetViewportOrgEx(IntPtr hdc, int x, int y, IntPtr lppt);
}
