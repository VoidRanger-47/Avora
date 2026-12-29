using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace AvoraIslandLite
{
    internal sealed class SwitcherWindowItem
    {
        public IntPtr Hwnd;
        public string Title;
        public string AppName;
        public Bitmap IconBmp;
        public Bitmap ThumbBmp;
        public RectangleF CardRect;
    }

    internal static class VirtualDesktopHelper
    {
        private const string RegKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\VirtualDesktops";

        public static byte[] GetCurrentDesktopId()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RegKey, false))
                {
                    if (k == null) return null;
                    return k.GetValue("CurrentVirtualDesktop") as byte[];
                }
            }
            catch { return null; }
        }

        public static bool IdsEqual(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        public static void GetDesktopInfo(out int index1Based, out int count)
        {
            index1Based = 1;
            count = 1;
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RegKey, false))
                {
                    if (k == null) return;
                    var all = k.GetValue("VirtualDesktopIDs") as byte[];
                    var cur = k.GetValue("CurrentVirtualDesktop") as byte[];
                    if (all == null || all.Length < 16 || (all.Length % 16) != 0) return;
                    count = all.Length / 16;
                    if (cur != null && cur.Length == 16)
                    {
                        for (int i = 0; i < count; i++)
                        {
                            bool match = true;
                            int off = i * 16;
                            for (int b = 0; b < 16; b++)
                            {
                                if (all[off + b] != cur[b]) { match = false; break; }
                            }
                            if (match) { index1Based = i + 1; break; }
                        }
                    }
                }
            }
            catch { }
        }
    }

    internal static class SwitcherWindowUtils
    {
        public static List<SwitcherWindowItem> EnumerateWindows(int maxCount)
        {
            var list = new List<SwitcherWindowItem>();
            Native.EnumWindows(delegate (IntPtr h, IntPtr l)
            {
                if (list.Count >= maxCount) return false;
                if (!Native.IsWindowVisible(h)) return true;
                if (Native.IsOwnProcessWindow(h)) return true;
                if (Native.GetWindow(h, Native.GW_OWNER) != IntPtr.Zero) return true;
                int ex = Native.GetWindowLongW(h, Native.GWL_EXSTYLE);
                if ((ex & (int)Native.WS_EX_TOOLWINDOW) != 0 && (ex & (int)Native.WS_EX_APPWINDOW) == 0) return true;
                int cloaked = 0;
                if (Native.DwmGetWindowAttribute(h, Native.DWMWA_CLOAKED, out cloaked, 4) == 0 && cloaked != 0) return true;
                var sb = new StringBuilder(160);
                if (Native.GetWindowTextW(h, sb, 160) <= 0) return true;
                var cls = new StringBuilder(64);
                Native.GetClassNameW(h, cls, 64);
                string c = cls.ToString();
                if (c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd" || c == "Progman" || c == "WorkerW" ||
                    c == "Windows.UI.Core.CoreWindow" || c.StartsWith("Avora"))
                    return true;

                string title = sb.ToString().Trim();
                if (title.Length == 0) return true;
                string appName;
                Bitmap icon = ExtractIconAndApp(h, out appName);
                list.Add(new SwitcherWindowItem { Hwnd = h, Title = title, AppName = appName, IconBmp = icon });
                return true;
            }, IntPtr.Zero);
            return list;
        }

        private static Bitmap ExtractIconAndApp(IntPtr hwnd, out string appName)
        {
            appName = "Window";
            Bitmap bmp = null;
            try
            {
                uint pid;
                Native.GetWindowThreadProcessId(hwnd, out pid);
                string exePath = null;
                IntPtr hp = Native.OpenProcess(0x1000, false, pid);
                if (hp != IntPtr.Zero)
                {
                    try
                    {
                        var path = new StringBuilder(512);
                        uint sz = (uint)path.Capacity;
                        if (Native.QueryFullProcessImageNameW(hp, 0, path, ref sz))
                        {
                            exePath = path.ToString();
                            string fn = System.IO.Path.GetFileNameWithoutExtension(exePath);
                            if (!string.IsNullOrEmpty(fn)) appName = char.ToUpper(fn[0]) + fn.Substring(1);
                        }
                    }
                    finally { Native.CloseHandle(hp); }
                }

                IntPtr res;
                Native.SendMessageTimeoutW(hwnd, Native.WM_GETICON, new IntPtr(Native.ICON_BIG), IntPtr.Zero, Native.SMTO_ABORTIFHUNG, 40, out res);
                IntPtr hIcon = res;
                if (hIcon == IntPtr.Zero) hIcon = Native.GetClassLongPtrW(hwnd, Native.GCLP_HICON);
                if (hIcon == IntPtr.Zero) hIcon = Native.GetClassLongPtrW(hwnd, Native.GCLP_HICONSM);
                if (hIcon != IntPtr.Zero)
                {
                    using (var ic = Icon.FromHandle(hIcon))
                    using (var raw = ic.ToBitmap())
                        bmp = new Bitmap(raw, 40, 40);
                }
                else if (!string.IsNullOrEmpty(exePath))
                {
                    using (var ai = Icon.ExtractAssociatedIcon(exePath))
                    {
                        if (ai != null)
                        {
                            using (var raw = ai.ToBitmap())
                                bmp = new Bitmap(raw, 40, 40);
                        }
                    }
                }
            }
            catch { }
            return bmp;
        }

        public static Bitmap CaptureThumbnail(IntPtr hwnd, int tw, int th)
        {
            if (hwnd == IntPtr.Zero || !Native.IsWindow(hwnd) || Native.IsIconic(hwnd)) return null;
            Native.RECT r;
            if (!Native.GetWindowRect(hwnd, out r)) return null;
            int w = r.Right - r.Left;
            int h = r.Bottom - r.Top;
            if (w < 64 || h < 64 || w > 4096 || h > 2560) return null;

            IntPtr sdc = IntPtr.Zero, fullDc = IntPtr.Zero, fullBmp = IntPtr.Zero, oldFull = IntPtr.Zero;
            try
            {
                sdc = Native.GetDC(IntPtr.Zero);
                fullDc = Native.CreateCompatibleDC(sdc);
                var bi = new Native.BITMAPINFO();
                bi.bmiHeader.biSize = (uint)Marshal.SizeOf(typeof(Native.BITMAPINFOHEADER));
                bi.bmiHeader.biWidth = w;
                bi.bmiHeader.biHeight = -h;
                bi.bmiHeader.biPlanes = 1;
                bi.bmiHeader.biBitCount = 32;
                bi.bmiHeader.biCompression = Native.BI_RGB;
                IntPtr bits;
                fullBmp = Native.CreateDIBSection(fullDc, ref bi, Native.DIB_RGB_COLORS, out bits, IntPtr.Zero, 0);
                if (fullBmp == IntPtr.Zero) return null;
                oldFull = Native.SelectObject(fullDc, fullBmp);

                bool ok = Native.PrintWindow(hwnd, fullDc, Native.PW_RENDERFULLCONTENT);
                if (!ok) ok = Native.PrintWindow(hwnd, fullDc, 0);
                if (!ok)
                {
                    IntPtr wdc = Native.GetWindowDC(hwnd);
                    if (wdc != IntPtr.Zero)
                    {
                        try { ok = Native.BitBlt(fullDc, 0, 0, w, h, wdc, 0, 0, Native.SRCCOPY); }
                        finally { Native.ReleaseDC(hwnd, wdc); }
                    }
                }
                if (!ok) return null;

                // Quick non-blank sample (avoid returning solid black frame)
                bool anyLit = false;
                for (int sy = 0; sy < 6 && !anyLit; sy++)
                {
                    int py = (h * (sy + 1)) / 7;
                    for (int sx = 0; sx < 6; sx++)
                    {
                        int px = (w * (sx + 1)) / 7;
                        int argb = Marshal.ReadInt32(bits, (py * w + px) * 4);
                        if ((argb & 0x00FFFFFF) != 0) { anyLit = true; break; }
                    }
                }
                if (!anyLit) return null;

                var thumb = new Bitmap(tw, th, PixelFormat.Format32bppPArgb);
                using (var srcBmp = new Bitmap(w, h, w * 4, PixelFormat.Format32bppRgb, bits))
                using (var g = Graphics.FromImage(thumb))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    // Cover-crop cleanly to card aspect ratio
                    float srcAspect = (float)w / h;
                    float dstAspect = (float)tw / th;
                    RectangleF srcRect;
                    if (srcAspect > dstAspect)
                    {
                        float cw = h * dstAspect;
                        srcRect = new RectangleF((w - cw) * 0.5f, 0f, cw, h);
                    }
                    else
                    {
                        float ch = w / dstAspect;
                        srcRect = new RectangleF(0f, 0f, w, ch);
                    }
                    g.DrawImage(srcBmp, new RectangleF(0, 0, tw, th), srcRect, GraphicsUnit.Pixel);
                }
                return thumb;
            }
            catch { return null; }
            finally
            {
                if (oldFull != IntPtr.Zero && fullDc != IntPtr.Zero) Native.SelectObject(fullDc, oldFull);
                if (fullBmp != IntPtr.Zero) Native.DeleteObject(fullBmp);
                if (fullDc != IntPtr.Zero) Native.DeleteDC(fullDc);
                if (sdc != IntPtr.Zero) Native.ReleaseDC(IntPtr.Zero, sdc);
            }
        }

        public static Color ScaleAlpha(Color c, float factor)
        {
            int a = (int)Math.Round(c.A * Math.Max(0f, Math.Min(1f, factor)));
            return Color.FromArgb(a, c.R, c.G, c.B);
        }

        public static Color GetActiveAccent(IslandSettings s)
        {
            var spec = DrapeoStyleSpec.Get(s.Look);
            if (spec != null) return spec.Accent;
            return ThemePalette.Get(s.Theme).Accent;
        }

        public static void ResolvePalette(IslandSettings s, out Color bg, out Color card, out Color border, out Color accent, out Color textPri, out Color textDim, out float radius, out float shadowOffset, out bool glassRim, out bool mono)
        {
            var spec = DrapeoStyleSpec.Get(s.Look);
            if (spec != null)
            {
                bg = Color.FromArgb(spec.Look == DrapeoLook.LiquidGlass ? 182 : 244, spec.OuterBg);
                card = Color.FromArgb(spec.Look == DrapeoLook.LiquidGlass ? 156 : 255, spec.CardBg);
                border = spec.Border;
                accent = spec.Accent;
                textPri = spec.TextPrimary;
                textDim = spec.TextSecondary;
                radius = spec.OuterRadius;
                shadowOffset = spec.ShadowOffset;
                glassRim = spec.GlassRim;
                mono = spec.UseMono;
            }
            else
            {
                var pal = ThemePalette.Get(s.Theme);
                bg = Color.FromArgb(240, pal.TopBg);
                card = Color.FromArgb(255, pal.CardBg);
                border = pal.IsLight ? Color.FromArgb(36, 0, 0, 0) : Color.FromArgb(46, 255, 255, 255);
                accent = pal.Accent;
                textPri = pal.TextPrimary;
                textDim = pal.TextSecondary;
                radius = 22f;
                shadowOffset = 0f;
                glassRim = false;
                mono = false;
            }
        }
    }

    // Ultra-lightweight WH_KEYBOARD_LL hook (zero allocations, zero I/O, never stalls input)
    internal sealed class SwitcherHookManager
    {
        public static readonly UIntPtr InjectedTag = new UIntPtr(0x41564F52); // "AVOR"

        private readonly IntPtr _ownerHwnd;
        private readonly IslandSettings _settings;
        private readonly Func<bool> _isAltTabActive;
        private Native.LowLevelKeyboardProc _proc;
        private IntPtr _hook;

        public SwitcherHookManager(IntPtr ownerHwnd, IslandSettings settings, Func<bool> isAltTabActive)
        {
            _ownerHwnd = ownerHwnd;
            _settings = settings;
            _isAltTabActive = isAltTabActive;
        }

        public void Sync()
        {
            bool need = _settings.EnableAltTabAnim || _settings.EnableDesktopAnim;
            if (need && _hook == IntPtr.Zero)
            {
                _proc = HookCallback;
                IntPtr hMod = Native.GetModuleHandleW(null);
                _hook = Native.SetWindowsHookExW(Native.WH_KEYBOARD_LL, _proc, hMod, 0);
            }
            else if (!need && _hook != IntPtr.Zero)
            {
                Stop();
            }
        }

        public void Stop()
        {
            if (_hook != IntPtr.Zero)
            {
                Native.UnhookWindowsHookEx(_hook);
                _hook = IntPtr.Zero;
            }
        }

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && lParam != IntPtr.Zero)
            {
                int msg = wParam.ToInt32();
                bool isDown = (msg == Native.WM_KEYDOWN || msg == Native.WM_SYSKEYDOWN);
                bool isUp = (msg == Native.WM_KEYUP || msg == Native.WM_SYSKEYUP);

                var kb = (Native.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.KBDLLHOOKSTRUCT));
                if (kb.dwExtraInfo == InjectedTag)
                    return Native.CallNextHookEx(_hook, nCode, wParam, lParam);

                int vk = (int)kb.vkCode;
                bool active = _isAltTabActive != null && _isAltTabActive();

                if (isUp && active && (vk == Native.VK_MENU || vk == Native.VK_LMENU || vk == Native.VK_RMENU))
                {
                    Native.PostMessageW(_ownerHwnd, Native.WM_APP_ALTTAB_COMMIT, IntPtr.Zero, IntPtr.Zero);
                    return Native.CallNextHookEx(_hook, nCode, wParam, lParam);
                }

                if (isDown)
                {
                    bool altHeld = (kb.flags & Native.LLKHF_ALTDOWN) != 0 ||
                                   (Native.GetAsyncKeyState(Native.VK_MENU) & 0x8000) != 0;
                    bool ctrlHeld = (Native.GetAsyncKeyState(Native.VK_CONTROL) & 0x8000) != 0 ||
                                    (Native.GetAsyncKeyState(Native.VK_LCONTROL) & 0x8000) != 0 ||
                                    (Native.GetAsyncKeyState(Native.VK_RCONTROL) & 0x8000) != 0;
                    bool winHeld = (Native.GetAsyncKeyState(Native.VK_LWIN_INT) & 0x8000) != 0 ||
                                   (Native.GetAsyncKeyState(Native.VK_RWIN_INT) & 0x8000) != 0;
                    bool shiftHeld = (Native.GetAsyncKeyState(Native.VK_SHIFT) & 0x8000) != 0 ||
                                     (Native.GetAsyncKeyState(Native.VK_LSHIFT) & 0x8000) != 0 ||
                                     (Native.GetAsyncKeyState(Native.VK_RSHIFT) & 0x8000) != 0;

                    // Alt+Tab / Alt+Shift+Tab -> Animated Alt+Tab Switcher
                    if (_settings.EnableAltTabAnim && vk == Native.VK_TAB && altHeld && !ctrlHeld && !winHeld)
                    {
                        int dir = shiftHeld ? -1 : 1;
                        Native.PostMessageW(_ownerHwnd, Native.WM_APP_ALTTAB_STEP, new IntPtr(dir), IntPtr.Zero);
                        return new IntPtr(1);
                    }

                    // Active Alt+Tab navigation keys
                    if (active)
                    {
                        if (vk == Native.VK_ESCAPE)
                        {
                            Native.PostMessageW(_ownerHwnd, Native.WM_APP_ALTTAB_CANCEL, IntPtr.Zero, IntPtr.Zero);
                            return new IntPtr(1);
                        }
                        if (vk == Native.VK_RETURN)
                        {
                            Native.PostMessageW(_ownerHwnd, Native.WM_APP_ALTTAB_COMMIT, IntPtr.Zero, IntPtr.Zero);
                            return new IntPtr(1);
                        }
                        if (vk == Native.VK_RIGHT)
                        {
                            Native.PostMessageW(_ownerHwnd, Native.WM_APP_ALTTAB_STEP, new IntPtr(1), IntPtr.Zero);
                            return new IntPtr(1);
                        }
                        if (vk == Native.VK_LEFT)
                        {
                            Native.PostMessageW(_ownerHwnd, Native.WM_APP_ALTTAB_STEP, new IntPtr(-1), IntPtr.Zero);
                            return new IntPtr(1);
                        }
                    }

                    // Ctrl+Win+Left / Ctrl+Win+Right -> Animated Virtual Desktop Switcher
                    if (_settings.EnableDesktopAnim && ctrlHeld && winHeld && !altHeld &&
                        (vk == Native.VK_LEFT || vk == Native.VK_RIGHT))
                    {
                        int dir = vk == Native.VK_RIGHT ? 1 : -1;
                        Native.PostMessageW(_ownerHwnd, Native.WM_APP_DESKTOP_SWITCH, new IntPtr(dir), IntPtr.Zero);
                        return new IntPtr(1);
                    }
                }
            }
            return Native.CallNextHookEx(_hook, nCode, wParam, lParam);
        }
    }

    // Spring-animated V-Sync Alt+Tab Switcher overlay (zero idle RAM, < 2 MB peak)
    internal sealed class AltTabSwitcherOverlay
    {
        private const string ClsName = "AvoraAltTabWnd";
        private static readonly IntPtr TIMER_ANIM = new IntPtr(31);
        private const float CardW = 196f;
        private const float CardH = 154f;
        private const float CardGap = 14f;
        private const float HeaderH = 44f;
        private const float FooterH = 30f;
        private const float PadX = 24f;
        private const float ShadowPad = 24f;
        private const int MaxVisibleCards = 5;

        private readonly IntPtr _ownerHwnd;
        private readonly IslandSettings _settings;
        private readonly List<SwitcherWindowItem> _items = new List<SwitcherWindowItem>();
        private readonly object _thumbLock = new object();
        private readonly Dictionary<IntPtr, Bitmap> _pendingThumbs = new Dictionary<IntPtr, Bitmap>();

        private Native.WndProc _wndProc;
        private IntPtr _hwnd;
        private IntPtr _memDc, _dibBmp, _oldBmp, _dibBits;
        private int _dibW, _dibH;
        private Font _fontTitle, _fontApp, _fontMeta, _fontBadge;

        private bool _active;
        private bool _closing;
        private bool _demoMode;
        private bool _commitOnClose;
        private int _sessionId;
        private int _selIdx;
        private float _selVisual;
        private float _selVel;
        private float _scrollVisual;
        private float _openAlpha;
        private float _openVel;
        private float _thumbAlpha;
        private int _hoverIdx = -1;
        private float _lastMouseX = -1f, _lastMouseY = -1f;
        private bool _timerActive;
        private bool _periodActive;
        private long _qpcFreq, _lastQpc;
        private long _demoStartQpc;
        private bool _demoCycled;
        private float _dpi = 1.0f;

        public bool IsActive { get { return _active && !_closing; } }

        public AltTabSwitcherOverlay(IntPtr ownerHwnd, IslandSettings settings)
        {
            _ownerHwnd = ownerHwnd;
            _settings = settings;
            Native.QueryPerformanceFrequency(out _qpcFreq);
        }

        public void OpenOrStep(int dir)
        {
            if (!_active || _closing)
            {
                OpenSession(false);
                if (_items.Count == 0) return;
                if (_items.Count > 1)
                {
                    _selIdx = dir >= 0 ? 1 : _items.Count - 1;
                    _selVisual = 0f;
                    _selVel = 0f;
                }
                else
                {
                    _selIdx = 0;
                    _selVisual = 0f;
                }
            }
            else
            {
                if (_items.Count <= 1) return;
                _selIdx = (_selIdx + dir + _items.Count) % _items.Count;
            }
            StartLoop();
        }

        public void PreviewDemo()
        {
            OpenSession(true);
            if (_items.Count == 0)
            {
                _items.Add(new SwitcherWindowItem { Hwnd = IntPtr.Zero, Title = "Avora Studio", AppName = "Avora" });
                _items.Add(new SwitcherWindowItem { Hwnd = IntPtr.Zero, Title = "Workspace Notes", AppName = "Editor" });
                _items.Add(new SwitcherWindowItem { Hwnd = IntPtr.Zero, Title = "Now Playing", AppName = "Media" });
            }
            _selIdx = _items.Count > 1 ? 1 : 0;
            _selVisual = 0f;
            _selVel = 0f;
            _demoCycled = false;
            Native.QueryPerformanceCounter(out _demoStartQpc);
            StartLoop();
        }

        public void Commit()
        {
            if (!_active || _closing) return;
            _commitOnClose = true;
            _closing = true;
            StartLoop();
        }

        public void Cancel()
        {
            if (!_active || _closing) return;
            _commitOnClose = false;
            _closing = true;
            StartLoop();
        }

        public void ApplyReadyThumbnails()
        {
            if (!_active) { ClearPendingThumbs(); return; }
            bool changed = false;
            lock (_thumbLock)
            {
                for (int i = 0; i < _items.Count; i++)
                {
                    Bitmap bm;
                    if (_pendingThumbs.TryGetValue(_items[i].Hwnd, out bm))
                    {
                        if (_items[i].ThumbBmp != null) _items[i].ThumbBmp.Dispose();
                        _items[i].ThumbBmp = bm;
                        _pendingThumbs.Remove(_items[i].Hwnd);
                        changed = true;
                    }
                }
                foreach (var kv in _pendingThumbs) if (kv.Value != null) kv.Value.Dispose();
                _pendingThumbs.Clear();
            }
            if (changed) StartLoop();
        }

        private void ClearPendingThumbs()
        {
            lock (_thumbLock)
            {
                foreach (var kv in _pendingThumbs) if (kv.Value != null) kv.Value.Dispose();
                _pendingThumbs.Clear();
            }
        }

        private void OpenSession(bool demo)
        {
            ClearItems();
            ClearPendingThumbs();
            _sessionId++;
            int sid = _sessionId;
            _dpi = Native.GetPrimaryDpiScale();
            EnsureWindowAndFonts();

            var found = SwitcherWindowUtils.EnumerateWindows(12);
            for (int i = 0; i < found.Count; i++) _items.Add(found[i]);
            if (_items.Count == 0 && !demo) return;

            _active = true;
            _closing = false;
            _demoMode = demo;
            _commitOnClose = false;
            _openAlpha = 0.05f;
            _openVel = 0f;
            _thumbAlpha = 0f;
            _hoverIdx = -1;
            _lastMouseX = -1f;
            _lastMouseY = -1f;
            _scrollVisual = 0f;

            // Async thumbnail capture on ThreadPool (0ms open latency!)
            var targets = new List<IntPtr>();
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i].Hwnd != IntPtr.Zero && !Native.IsIconic(_items[i].Hwnd))
                    targets.Add(_items[i].Hwnd);
            }
            if (targets.Count > 0)
            {
                ThreadPool.QueueUserWorkItem(delegate
                {
                    var captured = new List<KeyValuePair<IntPtr, Bitmap>>();
                    for (int i = 0; i < targets.Count; i++)
                    {
                        if (sid != _sessionId || !_active) break;
                        Bitmap tb = SwitcherWindowUtils.CaptureThumbnail(targets[i], 360, 208);
                        if (tb != null) captured.Add(new KeyValuePair<IntPtr, Bitmap>(targets[i], tb));
                    }
                    if (sid != _sessionId || !_active)
                    {
                        for (int i = 0; i < captured.Count; i++) captured[i].Value.Dispose();
                        return;
                    }
                    if (captured.Count > 0)
                    {
                        lock (_thumbLock)
                        {
                            for (int i = 0; i < captured.Count; i++)
                            {
                                Bitmap old;
                                if (_pendingThumbs.TryGetValue(captured[i].Key, out old) && old != null) old.Dispose();
                                _pendingThumbs[captured[i].Key] = captured[i].Value;
                            }
                        }
                        Native.PostMessageW(_ownerHwnd, Native.WM_APP_ALTTAB_THUMBS, IntPtr.Zero, IntPtr.Zero);
                    }
                });
            }

            RenderFrame();
            Native.ShowWindow(_hwnd, Native.SW_SHOWNOACTIVATE);
            Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
            KeepIslandAboveSwitcher();
        }

        internal static void KeepIslandAboveSwitcher()
        {
            IntPtr isl = Native.FindWindowW("AvoraIslandLiteWnd", null);
            if (isl != IntPtr.Zero && Native.IsWindowVisible(isl))
                Native.SetWindowPos(isl, Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
            uint orbFlags = Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_ASYNCWINDOWPOS;
            IntPtr lOrb = Native.FindWindowW(null, "AvoraLeftOrb");
            if (lOrb != IntPtr.Zero && Native.IsWindowVisible(lOrb))
                Native.SetWindowPos(lOrb, Native.HWND_TOPMOST, 0, 0, 0, 0, orbFlags);
            IntPtr rOrb = Native.FindWindowW(null, "AvoraRightOrb");
            if (rOrb != IntPtr.Zero && Native.IsWindowVisible(rOrb))
                Native.SetWindowPos(rOrb, Native.HWND_TOPMOST, 0, 0, 0, 0, orbFlags);
        }

        private void EnsureWindowAndFonts()
        {
            if (_hwnd == IntPtr.Zero)
            {
                _wndProc = WndProc;
                IntPtr hInst = Native.GetModuleHandleW(null);
                var wc = new Native.WNDCLASSEXW
                {
                    cbSize = (uint)Marshal.SizeOf(typeof(Native.WNDCLASSEXW)),
                    lpfnWndProc = _wndProc,
                    hInstance = hInst,
                    hCursor = Native.LoadCursorW(IntPtr.Zero, new IntPtr(Native.IDC_HAND)),
                    lpszClassName = ClsName
                };
                Native.RegisterClassExW(ref wc);
                _hwnd = Native.CreateWindowExW(
                    Native.WS_EX_LAYERED | Native.WS_EX_TOPMOST | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE,
                    ClsName, "Avora AltTab Switcher", Native.WS_POPUP,
                    0, 0, 400, 260, IntPtr.Zero, IntPtr.Zero, hInst, IntPtr.Zero);
            }
            if (_fontTitle == null)
            {
                _fontTitle = new Font("Segoe UI", 9.0f, FontStyle.Bold, GraphicsUnit.Point);
                _fontApp = new Font("Segoe UI", 7.6f, FontStyle.Regular, GraphicsUnit.Point);
                _fontMeta = new Font("Segoe UI", 8.2f, FontStyle.Bold, GraphicsUnit.Point);
                _fontBadge = new Font("Consolas", 7.6f, FontStyle.Bold, GraphicsUnit.Point);
            }
        }

        private void EnsureDib(int w, int h)
        {
            if (_dibBmp != IntPtr.Zero && _dibW == w && _dibH == h) return;
            FreeDib();
            IntPtr sdc = Native.GetDC(IntPtr.Zero);
            _memDc = Native.CreateCompatibleDC(sdc);
            var bi = new Native.BITMAPINFO();
            bi.bmiHeader.biSize = (uint)Marshal.SizeOf(typeof(Native.BITMAPINFOHEADER));
            bi.bmiHeader.biWidth = w;
            bi.bmiHeader.biHeight = -h;
            bi.bmiHeader.biPlanes = 1;
            bi.bmiHeader.biBitCount = 32;
            bi.bmiHeader.biCompression = Native.BI_RGB;
            _dibBmp = Native.CreateDIBSection(_memDc, ref bi, Native.DIB_RGB_COLORS, out _dibBits, IntPtr.Zero, 0);
            _oldBmp = Native.SelectObject(_memDc, _dibBmp);
            Native.ReleaseDC(IntPtr.Zero, sdc);
            _dibW = w; _dibH = h;
        }

        private void FreeDib()
        {
            if (_oldBmp != IntPtr.Zero && _memDc != IntPtr.Zero) Native.SelectObject(_memDc, _oldBmp);
            if (_dibBmp != IntPtr.Zero) Native.DeleteObject(_dibBmp);
            if (_memDc != IntPtr.Zero) Native.DeleteDC(_memDc);
            _oldBmp = IntPtr.Zero; _dibBmp = IntPtr.Zero; _memDc = IntPtr.Zero; _dibBits = IntPtr.Zero;
            _dibW = 0; _dibH = 0;
        }

        private void ClearItems()
        {
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i].IconBmp != null) _items[i].IconBmp.Dispose();
                if (_items[i].ThumbBmp != null) _items[i].ThumbBmp.Dispose();
            }
            _items.Clear();
        }

        private void StartLoop()
        {
            if (_hwnd == IntPtr.Zero || _timerActive) return;
            _timerActive = true;
            if (!_periodActive) { Native.timeBeginPeriod(1); _periodActive = true; }
            Native.QueryPerformanceCounter(out _lastQpc);
            Native.SetTimer(_hwnd, TIMER_ANIM, 7, IntPtr.Zero);
        }

        private void StopLoop()
        {
            if (!_timerActive) return;
            _timerActive = false;
            if (_hwnd != IntPtr.Zero) Native.KillTimer(_hwnd, TIMER_ANIM);
            if (_periodActive) { Native.timeEndPeriod(1); _periodActive = false; }
        }

        private void FinishClose()
        {
            StopLoop();
            IntPtr target = IntPtr.Zero;
            if (_commitOnClose && _selIdx >= 0 && _selIdx < _items.Count)
                target = _items[_selIdx].Hwnd;

            _active = false;
            _closing = false;
            _demoMode = false;
            if (_hwnd != IntPtr.Zero) Native.ShowWindow(_hwnd, Native.SW_HIDE);
            ClearItems();
            ClearPendingThumbs();
            FreeDib();

            if (target != IntPtr.Zero && Native.IsWindow(target))
            {
                if (Native.IsIconic(target)) Native.ShowWindowAsync(target, Native.SW_RESTORE);
                Native.SetForegroundWindow(target);
            }
            Native.TrimMemory();
        }

        private void OnTick()
        {
            if (!_active) { StopLoop(); return; }

            long now;
            Native.QueryPerformanceCounter(out now);
            float dt = (float)((now - _lastQpc) / (double)Math.Max(1, _qpcFreq));
            _lastQpc = now;
            dt = Math.Max(0.001f, Math.Min(0.032f, dt));

            // Safety auto-commit if Alt key was physically released outside hook focus
            if (!_demoMode && !_closing && (Native.GetAsyncKeyState(Native.VK_MENU) & 0x8000) == 0)
            {
                _commitOnClose = true;
                _closing = true;
            }

            // Demo choreography: slide across once smoothly, hold, then auto-dismiss cleanly
            if (_demoMode && !_closing)
            {
                double elapsedMs = (now - _demoStartQpc) * 1000.0 / Math.Max(1, _qpcFreq);
                if (elapsedMs > 900 && !_demoCycled && _items.Count > 2)
                {
                    _selIdx = 2;
                    _demoCycled = true;
                }
                else if (elapsedMs > 2800)
                {
                    _commitOnClose = false;
                    _closing = true;
                }
            }

            float targetA = _closing ? 0f : 1f;
            float kA = _closing ? 460f : 380f;
            float dA = _closing ? 40f : 30f;
            _openVel += ((targetA - _openAlpha) * kA - _openVel * dA) * dt;
            _openAlpha = Math.Max(0f, Math.Min(1.06f, _openAlpha + _openVel * dt));

            _selVel += ((_selIdx - _selVisual) * 420f - _selVel * 32f) * dt;
            _selVisual += _selVel * dt;

            float maxScroll = Math.Max(0f, _items.Count - MaxVisibleCards);
            float targetScroll = Math.Max(0f, Math.Min(maxScroll, _selIdx - (MaxVisibleCards - 1) * 0.5f));
            _scrollVisual += (targetScroll - _scrollVisual) * Math.Min(1f, dt * 16f);

            bool hasAnyThumb = false;
            for (int i = 0; i < _items.Count; i++) if (_items[i].ThumbBmp != null) { hasAnyThumb = true; break; }
            if (hasAnyThumb && _thumbAlpha < 1f) _thumbAlpha = Math.Min(1f, _thumbAlpha + dt * 6.5f);

            RenderFrame();

            if (_closing && _openAlpha <= 0.02f)
            {
                FinishClose();
                return;
            }

            bool settled = !_demoMode && !_closing &&
                           Math.Abs(targetA - _openAlpha) < 0.008f &&
                           Math.Abs(_selIdx - _selVisual) < 0.008f &&
                           Math.Abs(targetScroll - _scrollVisual) < 0.008f &&
                           Math.Abs(_selVel) < 0.03f &&
                           (!hasAnyThumb || _thumbAlpha >= 0.995f);
            if (settled)
            {
                _openAlpha = 1f; _selVisual = _selIdx; _scrollVisual = targetScroll; _selVel = 0f;
                RenderFrame();
                StopLoop();
            }
        }

        private void RenderFrame()
        {
            if (_hwnd == IntPtr.Zero || _items.Count == 0) return;

            Color bg, cardBg, border, accent, textPri, textDim;
            float outerR, shadowOff;
            bool glassRim, mono;
            SwitcherWindowUtils.ResolvePalette(_settings, out bg, out cardBg, out border, out accent, out textPri, out textDim, out outerR, out shadowOff, out glassRim, out mono);

            int visible = Math.Min(MaxVisibleCards, _items.Count);
            float contentW = PadX * 2f + visible * CardW + (visible - 1) * CardGap;
            float contentH = HeaderH + CardH + FooterH + 14f;
            float totalDipW = contentW + ShadowPad * 2f;
            float totalDipH = contentH + ShadowPad * 2f;

            float sc = _dpi;
            int pxW = Math.Max(120, (int)Math.Ceiling(totalDipW * sc));
            int pxH = Math.Max(120, (int)Math.Ceiling(totalDipH * sc));
            EnsureDib(pxW, pxH);

            float visA = Math.Max(0f, Math.Min(1f, _openAlpha));
            float plateScale = 0.90f + 0.10f * Math.Min(1.03f, _openAlpha);
            float liftY = (1f - Math.Min(1f, _openAlpha)) * 18f;

            using (var bmp = new Bitmap(pxW, pxH, pxW * 4, PixelFormat.Format32bppPArgb, _dibBits))
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.ScaleTransform(sc, sc);

                // Spring zoom & lift centered in plate
                float cx = totalDipW * 0.5f;
                float cy = totalDipH * 0.5f + liftY;
                g.TranslateTransform(cx, cy);
                g.ScaleTransform(plateScale, plateScale);
                g.TranslateTransform(-totalDipW * 0.5f, -totalDipH * 0.5f);

                var plate = new RectangleF(ShadowPad, ShadowPad, contentW, contentH);

                // Soft multi-layer elevation shadow (flat minimal material, or crisp offset shadow for Arcade/Neo)
                if (shadowOff > 0.1f)
                {
                    var sr = new RectangleF(plate.X + shadowOff + 2f, plate.Y + shadowOff + 2f, plate.Width, plate.Height);
                    using (var sp = IslandRenderers.RoundedPath(sr, outerR))
                    using (var sb = new SolidBrush(SwitcherWindowUtils.ScaleAlpha(Color.FromArgb(225, 0, 0, 0), visA)))
                        g.FillPath(sb, sp);
                }
                else
                {
                    for (int s = 3; s >= 1; s--)
                    {
                        float ex = s * 5f;
                        var sr = new RectangleF(plate.X - ex * 0.45f, plate.Y + s * 3.5f, plate.Width + ex * 0.9f, plate.Height + ex * 0.6f);
                        using (var sp = IslandRenderers.RoundedPath(sr, outerR + ex * 0.4f))
                        using (var sb = new SolidBrush(SwitcherWindowUtils.ScaleAlpha(Color.FromArgb(26 + (3 - s) * 14, 0, 0, 0), visA)))
                            g.FillPath(sb, sp);
                    }
                }

                // Plate body
                using (var pp = IslandRenderers.RoundedPath(plate, outerR))
                {
                    using (var pb = new SolidBrush(SwitcherWindowUtils.ScaleAlpha(bg, visA)))
                        g.FillPath(pb, pp);

                    // Subtle top-down sheen
                    using (var sheen = new LinearGradientBrush(plate,
                        SwitcherWindowUtils.ScaleAlpha(Color.FromArgb(glassRim ? 52 : 16, 255, 255, 255), visA),
                        Color.Transparent, LinearGradientMode.Vertical))
                        g.FillPath(sheen, pp);

                    if (glassRim || shadowOff > 0.1f || border.A > 18)
                    {
                        using (var pen = new Pen(SwitcherWindowUtils.ScaleAlpha(glassRim ? Color.FromArgb(165, 255, 255, 255) : border, visA), shadowOff > 0.1f ? 1.8f : 1.0f))
                            g.DrawPath(pen, pp);
                    }
                }

                // Header strip
                float headY = plate.Y + 11f;
                using (var tb = new SolidBrush(SwitcherWindowUtils.ScaleAlpha(textPri, visA)))
                    g.DrawString("Switch Windows", _fontMeta, tb, plate.X + PadX, headY + 2f);

                string countTxt = string.Format("{0} / {1}", _selIdx + 1, _items.Count);
                SizeF cs = g.MeasureString(countTxt, _fontBadge);
                var badgeR = new RectangleF(plate.Right - PadX - cs.Width - 14f, headY, cs.Width + 14f, 20f);
                using (var bp = IslandRenderers.RoundedPath(badgeR, 10f))
                using (var bb = new SolidBrush(SwitcherWindowUtils.ScaleAlpha(Color.FromArgb(46, accent), visA)))
                    g.FillPath(bb, bp);
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                using (var ab = new SolidBrush(SwitcherWindowUtils.ScaleAlpha(accent, visA)))
                    g.DrawString(countTxt, _fontBadge, ab, badgeR, sf);

                // Cards viewport
                var viewRect = new RectangleF(plate.X + PadX - 8f, plate.Y + HeaderH - 8f, contentW - PadX * 2f + 16f, CardH + 18f);
                var savedClip = g.Clip;
                g.SetClip(viewRect);

                float rowX0 = plate.X + PadX - _scrollVisual * (CardW + CardGap);
                float rowY = plate.Y + HeaderH;

                // Spring-gliding selection capsule behind the focused card
                float capX = rowX0 + _selVisual * (CardW + CardGap) - 4f;
                var capR = new RectangleF(capX, rowY - 8f, CardW + 8f, CardH + 10f);
                float cardRad = Math.Min(15f, Math.Max(6f, outerR - 6f));
                using (var cp = IslandRenderers.RoundedPath(capR, cardRad + 2f))
                {
                    using (var cb = new SolidBrush(SwitcherWindowUtils.ScaleAlpha(Color.FromArgb(32, accent), visA)))
                        g.FillPath(cb, cp);
                    using (var cpen = new Pen(SwitcherWindowUtils.ScaleAlpha(Color.FromArgb(225, accent), visA), 2.0f))
                        g.DrawPath(cpen, cp);
                }

                for (int i = 0; i < _items.Count; i++)
                {
                    float cxItem = rowX0 + i * (CardW + CardGap);
                    if (cxItem + CardW < viewRect.Left - 20f || cxItem > viewRect.Right + 20f) continue;

                    float dist = Math.Abs(i - _selVisual);
                    float focus = Math.Max(0f, 1f - dist);
                    float lift = focus * 4f;
                    float cardA = visA * (0.64f + 0.36f * focus);
                    var cr = new RectangleF(cxItem, rowY - lift, CardW, CardH);
                    _items[i].CardRect = cr;

                    using (var cp = IslandRenderers.RoundedPath(cr, cardRad))
                    using (var cb = new SolidBrush(SwitcherWindowUtils.ScaleAlpha(cardBg, cardA)))
                        g.FillPath(cb, cp);

                    // Preview box inside card
                    var pv = new RectangleF(cr.X + 7f, cr.Y + 7f, cr.Width - 14f, 100f);
                    using (var pvp = IslandRenderers.RoundedPath(pv, Math.Max(4f, cardRad - 5f)))
                    {
                        using (var pvb = new SolidBrush(SwitcherWindowUtils.ScaleAlpha(Color.FromArgb(90, 0, 0, 0), cardA)))
                            g.FillPath(pvb, pvp);

                        var oldC = g.Clip;
                        g.SetClip(pvp, CombineMode.Intersect);
                        if (_items[i].ThumbBmp != null && _thumbAlpha > 0.02f)
                        {
                            var cm = new ColorMatrix { Matrix33 = cardA * _thumbAlpha };
                            using (var ia = new ImageAttributes())
                            {
                                ia.SetColorMatrix(cm);
                                g.DrawImage(_items[i].ThumbBmp, Rectangle.Round(pv), 0, 0, _items[i].ThumbBmp.Width, _items[i].ThumbBmp.Height, GraphicsUnit.Pixel, ia);
                            }
                        }
                        else if (_items[i].IconBmp != null)
                        {
                            // Clean elevated icon card placeholder
                            using (var glow = new SolidBrush(SwitcherWindowUtils.ScaleAlpha(Color.FromArgb(26, accent), cardA)))
                                g.FillEllipse(glow, pv.X + pv.Width * 0.5f - 30f, pv.Y + pv.Height * 0.5f - 30f, 60f, 60f);
                            g.DrawImage(_items[i].IconBmp, pv.X + (pv.Width - 38f) * 0.5f, pv.Y + (pv.Height - 38f) * 0.5f, 38f, 38f);
                        }
                        else
                        {
                            using (var fb = new SolidBrush(SwitcherWindowUtils.ScaleAlpha(Color.FromArgb(72, accent), cardA)))
                                g.FillEllipse(fb, pv.X + pv.Width * 0.5f - 18f, pv.Y + pv.Height * 0.5f - 18f, 36f, 36f);
                        }
                        g.Clip = oldC;
                    }

                    // Bottom metadata strip: icon + single-line title + app name (generous height for descenders)
                    float textX = cr.X + 10f;
                    if (_items[i].IconBmp != null)
                    {
                        g.DrawImage(_items[i].IconBmp, textX, cr.Y + 118f, 20f, 20f);
                        textX += 26f;
                    }
                    using (var sf = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                    using (var tb = new SolidBrush(SwitcherWindowUtils.ScaleAlpha(focus > 0.45f ? textPri : textDim, cardA)))
                        g.DrawString(_items[i].Title, _fontTitle, tb, new RectangleF(textX, cr.Y + 112f, cr.Right - textX - 8f, 20f), sf);
                    using (var sf = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                    using (var ab = new SolidBrush(SwitcherWindowUtils.ScaleAlpha(textDim, cardA * 0.85f)))
                        g.DrawString(_items[i].AppName, _fontApp, ab, new RectangleF(textX, cr.Y + 131f, cr.Right - textX - 8f, 17f), sf);
                }
                g.Clip = savedClip;

                // Subtle footer shortcut hint
                using (var sf = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                using (var ab = new SolidBrush(SwitcherWindowUtils.ScaleAlpha(textDim, visA * 0.9f)))
                    g.DrawString(_demoMode ? "Preview • Tab / Arrow keys cycle • Esc closes" : "Release Alt to switch  •  Tab / Arrows  •  Esc cancel",
                        _fontApp, ab, new RectangleF(plate.X + PadX, plate.Bottom - FooterH, plate.Width - PadX * 2f - 48f, FooterH), sf);
            }

            Native.RECT wa = Native.GetTargetWorkArea(_settings.FollowMouseMonitor);
            int winX = wa.Left + (wa.Right - wa.Left - pxW) / 2;
            int winY = wa.Top + (wa.Bottom - wa.Top - pxH) / 2;

            IntPtr sdc = Native.GetDC(IntPtr.Zero);
            var dst = new Native.POINT { X = winX, Y = winY };
            var sz = new Native.SIZE { cx = pxW, cy = pxH };
            var src = new Native.POINT { X = 0, Y = 0 };
            var bl = new Native.BLENDFUNCTION { BlendOp = Native.AC_SRC_OVER, SourceConstantAlpha = 255, AlphaFormat = Native.AC_SRC_ALPHA };
            Native.UpdateLayeredWindow(_hwnd, sdc, ref dst, ref sz, _memDc, ref src, 0, ref bl, Native.ULW_ALPHA);
            Native.ReleaseDC(IntPtr.Zero, sdc);
        }

        private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            switch (msg)
            {
                case Native.WM_MOUSEACTIVATE:
                    return new IntPtr(Native.MA_NOACTIVATE);
                case Native.WM_TIMER:
                    if (wParam == TIMER_ANIM) OnTick();
                    return IntPtr.Zero;
                case Native.WM_MOUSEMOVE:
                    {
                        if (_demoMode) return IntPtr.Zero;
                        float mx = (short)(lParam.ToInt64() & 0xFFFF) / _dpi;
                        float my = (short)((lParam.ToInt64() >> 16) & 0xFFFF) / _dpi;
                        if (_lastMouseX < 0f) { _lastMouseX = mx; _lastMouseY = my; return IntPtr.Zero; }
                        if (Math.Abs(mx - _lastMouseX) < 3f && Math.Abs(my - _lastMouseY) < 3f) return IntPtr.Zero;
                        _lastMouseX = mx; _lastMouseY = my;
                        for (int i = 0; i < _items.Count; i++)
                        {
                            if (_items[i].CardRect.Contains(mx, my))
                            {
                                if (_hoverIdx != i) { _hoverIdx = i; _selIdx = i; StartLoop(); }
                                break;
                            }
                        }
                        return IntPtr.Zero;
                    }
                case Native.WM_LBUTTONUP:
                    {
                        float mx = (short)(lParam.ToInt64() & 0xFFFF) / _dpi;
                        float my = (short)((lParam.ToInt64() >> 16) & 0xFFFF) / _dpi;
                        for (int i = 0; i < _items.Count; i++)
                        {
                            if (_items[i].CardRect.Contains(mx, my))
                            {
                                _selIdx = i;
                                Commit();
                                return IntPtr.Zero;
                            }
                        }
                        Cancel();
                        return IntPtr.Zero;
                    }
                case Native.WM_RBUTTONUP:
                    Cancel();
                    return IntPtr.Zero;
            }
            return Native.DefWindowProcW(hWnd, msg, wParam, lParam);
        }

        public void Dispose()
        {
            StopLoop();
            ClearItems();
            ClearPendingThumbs();
            FreeDib();
            if (_hwnd != IntPtr.Zero) { Native.DestroyWindow(_hwnd); _hwnd = IntPtr.Zero; }
            if (_fontTitle != null) { _fontTitle.Dispose(); _fontTitle = null; }
            if (_fontApp != null) { _fontApp.Dispose(); _fontApp = null; }
            if (_fontMeta != null) { _fontMeta.Dispose(); _fontMeta = null; }
            if (_fontBadge != null) { _fontBadge.Dispose(); _fontBadge = null; }
        }
    }

    // Hardware V-Sync (DwmFlush) parallel parallax Virtual Desktop Switcher overlay
    internal sealed class DesktopSwitcherOverlay
    {
        private const string ClsName = "AvoraDesktopSwitchWnd";

        private readonly IslandSettings _settings;
        private Native.WndProc _wndProc;
        private IntPtr _hwnd;
        private IntPtr _memDc, _dibBmp, _oldBmp, _dibBits;
        private int _dibW, _dibH;
        private Font _fontHud, _fontHudSub, _fontDemoBig;
        private bool _inLoop;
        private bool _wdaOk;
        private long _qpcFreq;

        public DesktopSwitcherOverlay(IslandSettings settings)
        {
            _settings = settings;
            Native.QueryPerformanceFrequency(out _qpcFreq);
        }

        public void SwitchDesktop(int dir)
        {
            if (_inLoop) return;
            dir = dir >= 0 ? 1 : -1;

            var bounds = GetTargetMonitorBounds();
            int sw = bounds.Right - bounds.Left;
            int sh = bounds.Bottom - bounds.Top;
            if (sw < 320 || sh < 240) { SendRealDesktopSwitch(dir); return; }

            byte[] prevId = VirtualDesktopHelper.GetCurrentDesktopId();
            int prevIdx, prevCount;
            VirtualDesktopHelper.GetDesktopInfo(out prevIdx, out prevCount);

            EnsureWindowAndFonts();
            EnsureDib(sw, sh);

            int[] bufA = CaptureScreenPixels(bounds.Left, bounds.Top, sw, sh);
            if (bufA == null) { SendRealDesktopSwitch(dir); return; }

            // Present opaque Frame A covering the real desktop BEFORE switching!
            RenderCompositeFrame(bufA, null, sw, sh, dir, 0f, prevIdx, prevCount, false);
            Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, bounds.Left, bounds.Top, sw, sh, Native.SWP_NOACTIVATE);
            Native.ShowWindow(_hwnd, Native.SW_SHOWNOACTIVATE);
            AltTabSwitcherOverlay.KeepIslandAboveSwitcher();

            SendRealDesktopSwitch(dir);

            // Wait briefly for DWM / Explorer to finish switching desktop invisibly underneath WDA_EXCLUDEFROMCAPTURE
            bool changed = false;
            int newIdx = prevIdx, newCount = prevCount;
            long startQpc;
            Native.QueryPerformanceCounter(out startQpc);
            int maxWaitMs = prevCount <= 1 ? 60 : 120;

            while (true)
            {
                PumpMessages();
                Native.DwmFlush();
                byte[] curId = VirtualDesktopHelper.GetCurrentDesktopId();
                if (prevId != null && curId != null && !VirtualDesktopHelper.IdsEqual(prevId, curId))
                {
                    changed = true;
                    break;
                }
                long now;
                Native.QueryPerformanceCounter(out now);
                if ((now - startQpc) * 1000.0 / Math.Max(1, _qpcFreq) >= maxWaitMs)
                    break;
            }

            VirtualDesktopHelper.GetDesktopInfo(out newIdx, out newCount);
            if (!changed && newIdx != prevIdx) changed = true;

            int[] bufB = null;
            if (changed && _wdaOk)
            {
                // Exclude overlay ONLY for the single DWM capture frame of the new desktop,
                // keeping it visible to recordings and screenshots during the actual slide!
                Native.SetWindowDisplayAffinity(_hwnd, Native.WDA_EXCLUDEFROMCAPTURE);
                try
                {
                    Native.DwmFlush();
                    bufB = CaptureScreenPixels(bounds.Left, bounds.Top, sw, sh);
                }
                finally
                {
                    Native.SetWindowDisplayAffinity(_hwnd, Native.WDA_NONE);
                }
            }

            try
            {
                if (changed && bufB != null)
                {
                    RunSlideLoop(bufA, bufB, sw, sh, dir, _settings.SwitcherDurationMs, newIdx, newCount, bounds.Left, bounds.Top);
                }
                else
                {
                    // Boundary or single-desktop elastic rubber-band feedback
                    RunBounceLoop(bufA, sw, sh, dir, 220, prevIdx, prevCount, bounds.Left, bounds.Top);
                }
            }
            finally
            {
                HideAndFree();
            }
        }

        public void PreviewDemo()
        {
            if (_inLoop) return;
            var bounds = GetTargetMonitorBounds();
            int sw = bounds.Right - bounds.Left;
            int sh = bounds.Bottom - bounds.Top;
            if (sw < 320 || sh < 240) return;

            EnsureWindowAndFonts();
            EnsureDib(sw, sh);

            int[] bufA = CaptureScreenPixels(bounds.Left, bounds.Top, sw, sh);
            if (bufA == null) return;
            int[] bufB = RenderDemoWorkspacePixels(sw, sh, 2, 3);

            Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, bounds.Left, bounds.Top, sw, sh, Native.SWP_NOACTIVATE);
            Native.ShowWindow(_hwnd, Native.SW_SHOWNOACTIVATE);
            AltTabSwitcherOverlay.KeepIslandAboveSwitcher();

            try
            {
                int dur = Math.Max(260, _settings.SwitcherDurationMs + 40);
                // Smooth slide into Workspace 2, hold briefly, then glide cleanly back to real desktop
                RunSlideLoop(bufA, bufB, sw, sh, 1, dur, 2, 3, bounds.Left, bounds.Top);
                HoldFrame(bufB, sw, sh, 1, 2, 3, 520, bounds.Left, bounds.Top);
                RunSlideLoop(bufB, bufA, sw, sh, -1, dur, 1, 3, bounds.Left, bounds.Top);
            }
            finally
            {
                HideAndFree();
            }
        }

        private void HoldFrame(int[] frame, int sw, int sh, int dir, int dIdx, int dCount, int msHold, int wx, int wy)
        {
            _inLoop = true;
            long startQpc;
            Native.QueryPerformanceCounter(out startQpc);
            try
            {
                while (true)
                {
                    RenderCompositeFrame(frame, null, sw, sh, dir, 1f, dIdx, dCount, false);
                    PumpMessages();
                    Native.DwmFlush();
                    long now;
                    Native.QueryPerformanceCounter(out now);
                    if ((now - startQpc) * 1000.0 / Math.Max(1, _qpcFreq) >= msHold) break;
                }
            }
            finally { _inLoop = false; }
        }

        private void RunSlideLoop(int[] bufA, int[] bufB, int sw, int sh, int dir, int durMs, int dIdx, int dCount, int wx, int wy)
        {
            _inLoop = true;
            var curThread = Thread.CurrentThread;
            var prevPrio = curThread.Priority;
            bool timerOn = false;
            try
            {
                curThread.Priority = ThreadPriority.AboveNormal;
                Native.timeBeginPeriod(1);
                timerOn = true;

                Parallel.For(0, Math.Min(8, Math.Max(2, Environment.ProcessorCount)), delegate (int _) { });
                Native.DwmFlush();
                long startQpc;
                Native.QueryPerformanceCounter(out startQpc);

                while (true)
                {
                    long now;
                    Native.QueryPerformanceCounter(out now);
                    double ms = (now - startQpc) * 1000.0 / Math.Max(1, _qpcFreq);
                    float rawT = (float)Math.Min(1.0, ms / Math.Max(120, durMs));
                    // Quintic smooth ease-out: fast responsive launch, silky deceleration into lock
                    float inv = 1f - rawT;
                    float ease = 1f - inv * inv * inv * inv;

                    RenderCompositeFrame(bufA, bufB, sw, sh, dir, ease, dIdx, dCount, false);
                    PumpMessages();
                    if (rawT >= 1.0f) break;
                    Native.DwmFlush();
                }
            }
            finally
            {
                if (timerOn) Native.timeEndPeriod(1);
                curThread.Priority = prevPrio;
                _inLoop = false;
            }
        }

        private void RunBounceLoop(int[] bufA, int sw, int sh, int dir, int durMs, int dIdx, int dCount, int wx, int wy)
        {
            _inLoop = true;
            bool timerOn = false;
            try
            {
                Native.timeBeginPeriod(1);
                timerOn = true;
                Native.DwmFlush();
                long startQpc;
                Native.QueryPerformanceCounter(out startQpc);

                while (true)
                {
                    long now;
                    Native.QueryPerformanceCounter(out now);
                    double ms = (now - startQpc) * 1000.0 / Math.Max(1, _qpcFreq);
                    float rawT = (float)Math.Min(1.0, ms / Math.Max(140, durMs));
                    // Elastic rubber-band kick (max ~48px)
                    float kick = (float)(Math.Sin(rawT * Math.PI) * (1.0 - rawT * 0.45));
                    RenderCompositeFrame(bufA, null, sw, sh, dir, kick, dIdx, dCount, true);
                    PumpMessages();
                    if (rawT >= 1.0f) break;
                    Native.DwmFlush();
                }
            }
            finally
            {
                if (timerOn) Native.timeEndPeriod(1);
                _inLoop = false;
            }
        }

        private unsafe void RenderCompositeFrame(int[] bufA, int[] bufB, int sw, int sh, int dir, float t, int dIdx, int dCount, bool isBounce)
        {
            if (_dibBits == IntPtr.Zero || _dibW != sw || _dibH != sh) return;

            int* dstBase = (int*)_dibBits;
            int gutter = Math.Max(18, sw / 54);
            int maxBands = Math.Min(8, Math.Max(2, Environment.ProcessorCount));
            int bandH = (sh + maxBands - 1) / maxBands;

            // Compute horizontal offsets, subtle cinema zoom-out during transit, and dim intensity
            float transit = (bufB != null) ? (float)Math.Sin(t * Math.PI) : 0f;
            float scaleA, scaleB;
            int offAx, offBx = sw * 2;
            int dimA, dimB;

            if (isBounce)
            {
                int bump = (int)Math.Round(-dir * t * Math.Min(56f, sw * 0.036f));
                offAx = bump;
                scaleA = 1.0f - t * 0.025f;
                scaleB = 1.0f;
                dimA = 255 - (int)(t * 28f);
                dimB = 255;
            }
            else if (bufB != null)
            {
                float span = sw + gutter;
                offAx = (int)Math.Round(-dir * t * span);
                offBx = (int)Math.Round(dir * (1f - t) * span);
                scaleA = 1.0f - transit * 0.065f;
                scaleB = 1.0f - transit * 0.065f;
                dimA = 255 - (int)(t * 68f);
                dimB = 255 - (int)((1f - t) * 52f);
            }
            else
            {
                offAx = 0;
                scaleA = 1.0f;
                scaleB = 1.0f;
                dimA = 255;
                dimB = 255;
            }

            // Fill dark cinema backdrop + blit A and B in parallel row bands
            fixed (int* pA = bufA)
            fixed (int* pB = bufB)
            {
                int* srcA = pA;
                int* srcB = pB;
                int bgCol = unchecked((int)0xFF0B0D10);

                int aW = Math.Max(1, (int)Math.Round(sw * scaleA));
                int aH = Math.Max(1, (int)Math.Round(sh * scaleA));
                int aLeft = (sw - aW) / 2 + offAx;
                int aTop = (sh - aH) / 2;

                int bW = Math.Max(1, (int)Math.Round(sw * scaleB));
                int bH = Math.Max(1, (int)Math.Round(sh * scaleB));
                int bLeft = (sw - bW) / 2 + offBx;
                int bTop = (sh - bH) / 2;

                int stepAx = (sw << 16) / aW;
                int stepAy = (sh << 16) / aH;
                int stepBx = (sw << 16) / bW;
                int stepBy = (sh << 16) / bH;

                int radA = (transit > 0.02f || isBounce) ? 18 : 0;
                int radB = (transit > 0.02f) ? 18 : 0;

                Parallel.For(0, maxBands, delegate (int band)
                {
                    int y0 = band * bandH;
                    int y1 = Math.Min(sh, y0 + bandH);
                    for (int y = y0; y < y1; y++)
                    {
                        int* dstRow = dstBase + y * sw;
                        // Fill row with opaque dark cinema backdrop only when margins/gutter exist
                        if (bufB != null || isBounce || scaleA < 0.999f)
                        {
                            for (int x = 0; x < sw; x++) dstRow[x] = bgCol;
                        }

                        if (srcA != null) BlitPanelRow(dstRow, sw, srcA, sw, sh, y, aLeft, aTop, aW, aH, stepAx, stepAy, dimA, radA);
                        if (srcB != null) BlitPanelRow(dstRow, sw, srcB, sw, sh, y, bLeft, bTop, bW, bH, stepBx, stepBy, dimB, radB);
                    }
                });
            }

            // Draw sleek Workspace Pill HUD centered just below the Dynamic Island
            float dpi = Native.GetPrimaryDpiScale();
            float pillAlpha = isBounce ? Math.Max(0f, Math.Min(1f, t * 2.2f)) : 1.0f;
            if (pillAlpha > 0.02f)
            {
                using (var bmp = new Bitmap(sw, sh, sw * 4, PixelFormat.Format32bppPArgb, _dibBits))
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    DrawWorkspaceHud(g, sw, dpi, dir, dIdx, dCount, pillAlpha, isBounce);
                }
            }

            IntPtr sdc = Native.GetDC(IntPtr.Zero);
            var dstPt = new Native.POINT { X = 0, Y = 0 };
            var winSz = new Native.SIZE { cx = sw, cy = sh };
            var srcPt = new Native.POINT { X = 0, Y = 0 };
            Native.RECT bounds = GetTargetMonitorBounds();
            dstPt.X = bounds.Left;
            dstPt.Y = bounds.Top;
            var bl = new Native.BLENDFUNCTION { BlendOp = Native.AC_SRC_OVER, SourceConstantAlpha = 255, AlphaFormat = Native.AC_SRC_ALPHA };
            Native.UpdateLayeredWindow(_hwnd, sdc, ref dstPt, ref winSz, _memDc, ref srcPt, 0, ref bl, Native.ULW_ALPHA);
            Native.ReleaseDC(IntPtr.Zero, sdc);
        }

        private static unsafe void BlitPanelRow(
            int* dstRow, int dstStride, int* src, int sw, int sh,
            int y, int pLeft, int pTop, int pW, int pH, int stepX, int stepY, int dim255, int radius)
        {
            int ry = y - pTop;
            if (ry < 0 || ry >= pH) return;

            int xStart = Math.Max(0, pLeft);
            int xEnd = Math.Min(dstStride, pLeft + pW);
            if (radius > 0)
            {
                int dy = 0;
                if (ry < radius) dy = radius - ry;
                else if (ry >= pH - radius) dy = ry - (pH - radius - 1);
                if (dy > 0)
                {
                    int inset = radius - (int)Math.Sqrt(Math.Max(0, radius * radius - dy * dy));
                    xStart = Math.Max(xStart, pLeft + inset);
                    xEnd = Math.Min(xEnd, pLeft + pW - inset);
                }
            }
            if (xStart >= xEnd) return;

            int sy = (ry * stepY) >> 16;
            if (sy >= sh) sy = sh - 1;
            int* srcRow = src + sy * sw;

            // Ultra-fast identity copy when unscaled & undimmed
            if (stepX == 65536 && dim255 >= 254)
            {
                int sx = xStart - pLeft;
                int count = xEnd - xStart;
                Buffer.MemoryCopy(srcRow + sx, dstRow + xStart, count * 4L, count * 4L);
                return;
            }

            int fx = (xStart - pLeft) * stepX;
            if (dim255 >= 254)
            {
                for (int x = xStart; x < xEnd; x++)
                {
                    int sx = fx >> 16;
                    if (sx >= sw) sx = sw - 1;
                    dstRow[x] = srcRow[sx] | unchecked((int)0xFF000000);
                    fx += stepX;
                }
            }
            else
            {
                for (int x = xStart; x < xEnd; x++)
                {
                    int sx = fx >> 16;
                    if (sx >= sw) sx = sw - 1;
                    int px = srcRow[sx];
                    int r = (((px >> 16) & 0xFF) * dim255) >> 8;
                    int g = (((px >> 8) & 0xFF) * dim255) >> 8;
                    int b = ((px & 0xFF) * dim255) >> 8;
                    dstRow[x] = unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;
                    fx += stepX;
                }
            }
        }

        private void DrawWorkspaceHud(Graphics g, int sw, float dpi, int dir, int dIdx, int dCount, float alpha, bool isBounce)
        {
            Color bg, cardBg, border, accent, textPri, textDim;
            float outerR, shadowOff;
            bool glassRim, mono;
            SwitcherWindowUtils.ResolvePalette(_settings, out bg, out cardBg, out border, out accent, out textPri, out textDim, out outerR, out shadowOff, out glassRim, out mono);

            int dots = Math.Max(2, Math.Min(6, dCount));
            float pillW = (200f + (dots - 2) * 18f) * dpi;
            float pillH = 44f * dpi;
            float px = (sw - pillW) * 0.5f;
            float py = 66f * dpi;
            var r = new RectangleF(px, py, pillW, pillH);

            using (var sr = IslandRenderers.RoundedPath(new RectangleF(px + 2f, py + 5f * dpi, pillW - 4f, pillH), pillH * 0.5f))
            using (var sb = new SolidBrush(SwitcherWindowUtils.ScaleAlpha(Color.FromArgb(120, 0, 0, 0), alpha)))
                g.FillPath(sb, sr);

            using (var p = IslandRenderers.RoundedPath(r, pillH * 0.5f))
            {
                using (var bb = new SolidBrush(SwitcherWindowUtils.ScaleAlpha(Color.FromArgb(242, bg), alpha)))
                    g.FillPath(bb, p);
                using (var pen = new Pen(SwitcherWindowUtils.ScaleAlpha(isBounce ? Color.FromArgb(180, 239, 68, 68) : Color.FromArgb(140, accent), alpha), 1.3f * dpi))
                    g.DrawPath(pen, p);
            }

            string label = dCount > 1 ? string.Format("{0}  Desktop {1} / {2}", dir > 0 ? "→" : "←", dIdx, dCount) : string.Format("{0}  Desktop 1 (only 1)", dir > 0 ? "→" : "←");
            using (var tb = new SolidBrush(SwitcherWindowUtils.ScaleAlpha(textPri, alpha)))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.DrawString(label, _fontHud, tb, new RectangleF(px + 8f * dpi, py + 2f * dpi, pillW - 16f * dpi, pillH - 14f * dpi), sf);
            }

            // Sliding dot strip along bottom of pill
            float dotY = py + pillH - 12f * dpi;
            float totalDotsW = (dots - 1) * 14f * dpi + 22f * dpi;
            float dx = px + (pillW - totalDotsW) * 0.5f;
            for (int i = 1; i <= dots; i++)
            {
                bool activeDot = (i == dIdx) || (dCount == 1 && i == 1);
                float dw = (activeDot ? 22f : 6f) * dpi;
                using (var dp = IslandRenderers.RoundedPath(new RectangleF(dx, dotY, dw, 4.5f * dpi), 2.25f * dpi))
                using (var db = new SolidBrush(SwitcherWindowUtils.ScaleAlpha(activeDot ? accent : Color.FromArgb(95, textDim), alpha)))
                    g.FillPath(db, dp);
                dx += dw + 8f * dpi;
            }
        }

        private int[] RenderDemoWorkspacePixels(int sw, int sh, int wsIndex, int wsTotal)
        {
            Color bg, cardBg, border, accent, textPri, textDim;
            float outerR, shadowOff;
            bool glassRim, mono;
            SwitcherWindowUtils.ResolvePalette(_settings, out bg, out cardBg, out border, out accent, out textPri, out textDim, out outerR, out shadowOff, out glassRim, out mono);

            int[] pixels = new int[sw * sh];
            GCHandle gh = GCHandle.Alloc(pixels, GCHandleType.Pinned);
            try
            {
                using (var bmp = new Bitmap(sw, sh, sw * 4, PixelFormat.Format32bppRgb, gh.AddrOfPinnedObject()))
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    using (var grad = new LinearGradientBrush(new Rectangle(0, 0, sw, sh),
                        Color.FromArgb(255, Math.Min(255, bg.R + 12), Math.Min(255, bg.G + 14), Math.Min(255, bg.B + 22)),
                        Color.FromArgb(255, Math.Max(0, bg.R - 6), Math.Max(0, bg.G - 6), Math.Max(0, bg.B - 4)),
                        LinearGradientMode.ForwardDiagonal))
                        g.FillRectangle(grad, 0, 0, sw, sh);

                    DrawSoftGlow(g, sw * 0.78f, sh * 0.28f, sw * 0.42f, Color.FromArgb(62, accent));
                    DrawSoftGlow(g, sw * 0.14f, sh * 0.78f, sw * 0.36f, Color.FromArgb(32, textPri));

                    // Clean mocked adjacent workspace window cards
                    var card1 = new RectangleF(sw * 0.11f, sh * 0.22f, sw * 0.46f, sh * 0.56f);
                    var card2 = new RectangleF(sw * 0.60f, sh * 0.26f, sw * 0.29f, sh * 0.48f);
                    using (var p1 = IslandRenderers.RoundedPath(card1, 18f))
                    using (var b1 = new SolidBrush(Color.FromArgb(205, cardBg)))
                    using (var pn = new Pen(Color.FromArgb(52, 255, 255, 255), 1.2f))
                    { g.FillPath(b1, p1); g.DrawPath(pn, p1); }
                    using (var p2 = IslandRenderers.RoundedPath(card2, 18f))
                    using (var b2 = new SolidBrush(Color.FromArgb(192, cardBg)))
                    using (var pn = new Pen(Color.FromArgb(52, 255, 255, 255), 1.2f))
                    { g.FillPath(b2, p2); g.DrawPath(pn, p2); }

                    using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    using (var tb = new SolidBrush(textPri))
                    using (var ab = new SolidBrush(textDim))
                    {
                        g.DrawString(string.Format("Desktop {0}", wsIndex), _fontDemoBig, tb, new RectangleF(card1.X, card1.Y - 20f, card1.Width, card1.Height), sf);
                        g.DrawString("Smooth 144Hz+ workspace parallax preview", _fontHudSub, ab, new RectangleF(card1.X, card1.Y + 34f, card1.Width, card1.Height), sf);
                        g.DrawString(DateTime.Now.ToString("HH:mm"), _fontDemoBig, tb, new RectangleF(card2.X, card2.Y - 20f, card2.Width, card2.Height), sf);
                        g.DrawString(string.Format("Workspace {0} of {1}", wsIndex, wsTotal), _fontHudSub, ab, new RectangleF(card2.X, card2.Y + 34f, card2.Width, card2.Height), sf);
                    }
                }
            }
            finally { gh.Free(); }
            return pixels;
        }

        private static void DrawSoftGlow(Graphics g, float cx, float cy, float radius, Color centerColor)
        {
            using (var gp = new GraphicsPath())
            {
                gp.AddEllipse(cx - radius, cy - radius, radius * 2f, radius * 2f);
                using (var pgb = new PathGradientBrush(gp))
                {
                    pgb.CenterColor = centerColor;
                    pgb.SurroundColors = new[] { Color.FromArgb(0, centerColor) };
                    g.FillPath(pgb, gp);
                }
            }
        }

        private static int[] CaptureScreenPixels(int left, int top, int sw, int sh)
        {
            IntPtr sdc = IntPtr.Zero, mdc = IntPtr.Zero, bmp = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                sdc = Native.GetDC(IntPtr.Zero);
                mdc = Native.CreateCompatibleDC(sdc);
                var bi = new Native.BITMAPINFO();
                bi.bmiHeader.biSize = (uint)Marshal.SizeOf(typeof(Native.BITMAPINFOHEADER));
                bi.bmiHeader.biWidth = sw;
                bi.bmiHeader.biHeight = -sh;
                bi.bmiHeader.biPlanes = 1;
                bi.bmiHeader.biBitCount = 32;
                bi.bmiHeader.biCompression = Native.BI_RGB;
                IntPtr bits;
                bmp = Native.CreateDIBSection(mdc, ref bi, Native.DIB_RGB_COLORS, out bits, IntPtr.Zero, 0);
                if (bmp == IntPtr.Zero) return null;
                old = Native.SelectObject(mdc, bmp);
                if (!Native.BitBlt(mdc, 0, 0, sw, sh, sdc, left, top, Native.SRCCOPY)) return null;
                var arr = new int[sw * sh];
                Marshal.Copy(bits, arr, 0, arr.Length);
                return arr;
            }
            catch { return null; }
            finally
            {
                if (old != IntPtr.Zero && mdc != IntPtr.Zero) Native.SelectObject(mdc, old);
                if (bmp != IntPtr.Zero) Native.DeleteObject(bmp);
                if (mdc != IntPtr.Zero) Native.DeleteDC(mdc);
                if (sdc != IntPtr.Zero) Native.ReleaseDC(IntPtr.Zero, sdc);
            }
        }

        private static void SendRealDesktopSwitch(int dir)
        {
            byte arrow = (byte)(dir > 0 ? Native.VK_RIGHT : Native.VK_LEFT);
            UIntPtr tag = SwitcherHookManager.InjectedTag;
            Native.keybd_event((byte)Native.VK_LCONTROL, 0, 0, tag);
            Native.keybd_event(Native.VK_LWIN, 0, 0, tag);
            Native.keybd_event(arrow, 0, 0, tag);
            Native.keybd_event(arrow, 0, Native.KEYEVENTF_KEYUP, tag);
            Native.keybd_event(Native.VK_LWIN, 0, Native.KEYEVENTF_KEYUP, tag);
            Native.keybd_event((byte)Native.VK_LCONTROL, 0, Native.KEYEVENTF_KEYUP, tag);
        }

        private Native.RECT GetTargetMonitorBounds()
        {
            try
            {
                var pt = new Native.POINT { X = 0, Y = 0 };
                if (_settings.FollowMouseMonitor) Native.GetCursorPos(out pt);
                IntPtr hMon = Native.MonitorFromPoint(pt, Native.MONITOR_DEFAULTTONEAREST);
                var mi = new Native.MONITORINFO { cbSize = (uint)Marshal.SizeOf(typeof(Native.MONITORINFO)) };
                if (Native.GetMonitorInfoW(hMon, ref mi)) return mi.rcMonitor;
            }
            catch { }
            return new Native.RECT { Left = 0, Top = 0, Right = Native.GetSystemMetrics(Native.SM_CXSCREEN), Bottom = Native.GetSystemMetrics(Native.SM_CYSCREEN) };
        }

        private void EnsureWindowAndFonts()
        {
            if (_hwnd == IntPtr.Zero)
            {
                _wndProc = WndProc;
                IntPtr hInst = Native.GetModuleHandleW(null);
                var wc = new Native.WNDCLASSEXW
                {
                    cbSize = (uint)Marshal.SizeOf(typeof(Native.WNDCLASSEXW)),
                    lpfnWndProc = _wndProc,
                    hInstance = hInst,
                    hCursor = Native.LoadCursorW(IntPtr.Zero, new IntPtr(Native.IDC_ARROW)),
                    lpszClassName = ClsName
                };
                Native.RegisterClassExW(ref wc);
                _hwnd = Native.CreateWindowExW(
                    Native.WS_EX_LAYERED | Native.WS_EX_TOPMOST | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE,
                    ClsName, "Avora Desktop Switcher", Native.WS_POPUP,
                    0, 0, 64, 64, IntPtr.Zero, IntPtr.Zero, hInst, IntPtr.Zero);
                if (_hwnd != IntPtr.Zero)
                {
                    // Probe support and immediately restore WDA_NONE so slides remain visible in captures
                    _wdaOk = Native.SetWindowDisplayAffinity(_hwnd, Native.WDA_EXCLUDEFROMCAPTURE);
                    if (_wdaOk) Native.SetWindowDisplayAffinity(_hwnd, Native.WDA_NONE);
                }
            }
            if (_fontHud == null)
            {
                float dpi = Native.GetPrimaryDpiScale();
                _fontHud = new Font("Segoe UI", 12.0f * dpi, FontStyle.Bold, GraphicsUnit.Pixel);
                _fontHudSub = new Font("Segoe UI", 11.5f * dpi, FontStyle.Regular, GraphicsUnit.Pixel);
                _fontDemoBig = new Font("Segoe UI", 42f * dpi, FontStyle.Bold, GraphicsUnit.Pixel);
            }
        }

        private void EnsureDib(int w, int h)
        {
            if (_dibBmp != IntPtr.Zero && _dibW == w && _dibH == h) return;
            FreeDib();
            IntPtr sdc = Native.GetDC(IntPtr.Zero);
            _memDc = Native.CreateCompatibleDC(sdc);
            var bi = new Native.BITMAPINFO();
            bi.bmiHeader.biSize = (uint)Marshal.SizeOf(typeof(Native.BITMAPINFOHEADER));
            bi.bmiHeader.biWidth = w;
            bi.bmiHeader.biHeight = -h;
            bi.bmiHeader.biPlanes = 1;
            bi.bmiHeader.biBitCount = 32;
            bi.bmiHeader.biCompression = Native.BI_RGB;
            _dibBmp = Native.CreateDIBSection(_memDc, ref bi, Native.DIB_RGB_COLORS, out _dibBits, IntPtr.Zero, 0);
            _oldBmp = Native.SelectObject(_memDc, _dibBmp);
            Native.ReleaseDC(IntPtr.Zero, sdc);
            _dibW = w; _dibH = h;
        }

        private void FreeDib()
        {
            if (_oldBmp != IntPtr.Zero && _memDc != IntPtr.Zero) Native.SelectObject(_memDc, _oldBmp);
            if (_dibBmp != IntPtr.Zero) Native.DeleteObject(_dibBmp);
            if (_memDc != IntPtr.Zero) Native.DeleteDC(_memDc);
            _oldBmp = IntPtr.Zero; _dibBmp = IntPtr.Zero; _memDc = IntPtr.Zero; _dibBits = IntPtr.Zero;
            _dibW = 0; _dibH = 0;
        }

        private void HideAndFree()
        {
            if (_hwnd != IntPtr.Zero) Native.ShowWindow(_hwnd, Native.SW_HIDE);
            FreeDib();
            Native.TrimMemory();
        }

        private static void PumpMessages()
        {
            Native.MSG m;
            while (Native.PeekMessageW(out m, IntPtr.Zero, 0, 0, Native.PM_REMOVE))
            {
                if (m.message == Native.WM_QUIT) break;
                Native.TranslateMessage(ref m);
                Native.DispatchMessageW(ref m);
            }
        }

        private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            if (msg == Native.WM_MOUSEACTIVATE) return new IntPtr(Native.MA_NOACTIVATE);
            return Native.DefWindowProcW(hWnd, msg, wParam, lParam);
        }

        public void Dispose()
        {
            HideAndFree();
            if (_hwnd != IntPtr.Zero) { Native.DestroyWindow(_hwnd); _hwnd = IntPtr.Zero; }
            if (_fontHud != null) { _fontHud.Dispose(); _fontHud = null; }
            if (_fontHudSub != null) { _fontHudSub.Dispose(); _fontHudSub = null; }
            if (_fontDemoBig != null) { _fontDemoBig.Dispose(); _fontDemoBig = null; }
        }
    }
}
