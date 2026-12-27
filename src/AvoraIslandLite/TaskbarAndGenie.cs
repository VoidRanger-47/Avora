using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace AvoraIslandLite
{
    // Exact Top 15 Windhawk Windows 11 Taskbar Styler Themes (ramensoftware/windows-11-taskbar-styling-guide)
    internal sealed class TaskbarThemeSpec
    {
        public TaskbarThemeId Id;
        public string Name;
        public string ShortNote;
        public bool FullWidth;
        public bool SplitPills;
        public bool BubbleItems;
        public bool GlassRim;
        public bool XpLunaStyle;
        public bool VistaAeroStyle;
        public float Radius;
        public float FloatMargin;
        public float BorderW;
        public Color BarTop;
        public Color BarBot;
        public Color ItemBg;
        public Color Border;
        public Color Accent;
        public Color TextColor;
        public RunningIndicatorStyle Indicator;

        public static readonly TaskbarThemeSpec[] All = BuildAll();

        public static TaskbarThemeSpec Get(TaskbarThemeId id)
        {
            int idx = (int)id;
            if (idx >= 0 && idx < All.Length) return All[idx];
            return All[0];
        }

        private static Color A(int a, int rgb)
        {
            return Color.FromArgb(a, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
        }

        private static TaskbarThemeSpec[] BuildAll()
        {
            return new[]
            {
                new TaskbarThemeSpec { Id = TaskbarThemeId.DockLike, Name = "DockLike", ShortNote = "Compact floating dock",
                    FullWidth = false, Radius = 16f, FloatMargin = 8f, BorderW = 1.0f,
                    BarTop = A(222, 0x1D1F24), BarBot = A(232, 0x131418), ItemBg = A(38, 0xFFFFFF), Border = A(58, 0xFFFFFF),
                    Accent = A(255, 0x60A5FA), TextColor = A(255, 0xF5F6F8), Indicator = RunningIndicatorStyle.Pill },
                new TaskbarThemeSpec { Id = TaskbarThemeId.TranslucentTaskbar, Name = "Translucent", ShortNote = "Crystal clear bar",
                    FullWidth = true, Radius = 0f, FloatMargin = 0f, BorderW = 0f,
                    BarTop = A(38, 0x101218), BarBot = A(56, 0x0A0C10), ItemBg = A(32, 0xFFFFFF), Border = A(0, 0xFFFFFF),
                    Accent = A(255, 0xFFFFFF), TextColor = A(255, 0xF8FAFC), Indicator = RunningIndicatorStyle.Dot },
                new TaskbarThemeSpec { Id = TaskbarThemeId.LiquidGlass2, Name = "LiquidGlass2", ShortNote = "Diagonal Fresnel glass",
                    FullWidth = false, GlassRim = true, Radius = 20f, FloatMargin = 8f, BorderW = 1.3f,
                    BarTop = A(118, 0xECF0FF), BarBot = A(78, 0x98A8CC), ItemBg = A(54, 0xFFFFFF), Border = A(220, 0xFFFFFF),
                    Accent = A(255, 0xFFFFFF), TextColor = A(255, 0xFFFFFF), Indicator = RunningIndicatorStyle.Pill },
                new TaskbarThemeSpec { Id = TaskbarThemeId.RosePine, Name = "RosePine", ShortNote = "Muted pastel palette",
                    FullWidth = false, Radius = 15f, FloatMargin = 8f, BorderW = 1.2f,
                    BarTop = A(242, 0x1F1D2E), BarBot = A(248, 0x191724), ItemBg = A(255, 0x26233A), Border = A(200, 0x403D52),
                    Accent = A(255, 0xEB6F92), TextColor = A(255, 0xE0DEF4), Indicator = RunningIndicatorStyle.Pill },
                new TaskbarThemeSpec { Id = TaskbarThemeId.Matter, Name = "Matter", ShortNote = "Elevated material pill",
                    FullWidth = false, Radius = 18f, FloatMargin = 9f, BorderW = 1.0f,
                    BarTop = A(244, 0x1A1D24), BarBot = A(248, 0x12141A), ItemBg = A(255, 0x272B35), Border = A(140, 0x393E4D),
                    Accent = A(255, 0x7C9EFF), TextColor = A(255, 0xF1F5F9), Indicator = RunningIndicatorStyle.Box },
                new TaskbarThemeSpec { Id = TaskbarThemeId.MacOS, Name = "Cupertino", ShortNote = "Frosted dock + zoom",
                    FullWidth = false, GlassRim = true, Radius = 20f, FloatMargin = 6f, BorderW = 1.0f,
                    BarTop = A(148, 0x2A2E38), BarBot = A(122, 0x1C1F26), ItemBg = A(44, 0xFFFFFF), Border = A(140, 0xFFFFFF),
                    Accent = A(255, 0xF8FAFC), TextColor = A(255, 0xFFFFFF), Indicator = RunningIndicatorStyle.Dot },
                new TaskbarThemeSpec { Id = TaskbarThemeId.Bubbles, Name = "Bubbles", ShortNote = "Floating round bubbles",
                    FullWidth = false, BubbleItems = true, Radius = 24f, FloatMargin = 8f, BorderW = 1.0f,
                    BarTop = A(0, 0x000000), BarBot = A(0, 0x000000), ItemBg = A(230, 0x1D202A), Border = A(90, 0xFFFFFF),
                    Accent = A(255, 0x67E8F9), TextColor = A(255, 0xF8FAFC), Indicator = RunningIndicatorStyle.Dot },
                new TaskbarThemeSpec { Id = TaskbarThemeId.Pills, Name = "Pills", ShortNote = "Triple split capsules",
                    FullWidth = true, SplitPills = true, Radius = 22f, FloatMargin = 7f, BorderW = 1.0f,
                    BarTop = A(226, 0x1A1B20), BarBot = A(234, 0x121318), ItemBg = A(40, 0xFFFFFF), Border = A(55, 0xFFFFFF),
                    Accent = A(255, 0xA78BFA), TextColor = A(255, 0xF5F5F7), Indicator = RunningIndicatorStyle.Pill },
                new TaskbarThemeSpec { Id = TaskbarThemeId.Squircle, Name = "Squircle", ShortNote = "Rounded square tiles",
                    FullWidth = false, Radius = 12f, FloatMargin = 7f, BorderW = 1.0f,
                    BarTop = A(238, 0x181A1F), BarBot = A(244, 0x111317), ItemBg = A(255, 0x262A34), Border = A(135, 0x383D4C),
                    Accent = A(255, 0x34D399), TextColor = A(255, 0xF1F5F9), Indicator = RunningIndicatorStyle.Box },
                new TaskbarThemeSpec { Id = TaskbarThemeId.WinXP, Name = "Luna Blue", ShortNote = "Classic blue gradient bar",
                    FullWidth = true, XpLunaStyle = true, Radius = 0f, FloatMargin = 0f, BorderW = 1.0f,
                    BarTop = A(255, 0x245EDC), BarBot = A(255, 0x1941A5), ItemBg = A(255, 0x3C7CE8), Border = A(255, 0x0E2F82),
                    Accent = A(255, 0x45A832), TextColor = A(255, 0xFFFFFF), Indicator = RunningIndicatorStyle.Box },
                new TaskbarThemeSpec { Id = TaskbarThemeId.WinVista, Name = "Aero Classic", ShortNote = "Glossy dark glass bar",
                    FullWidth = true, VistaAeroStyle = true, Radius = 0f, FloatMargin = 0f, BorderW = 1.0f,
                    BarTop = A(214, 0x2B333E), BarBot = A(232, 0x0B0E14), ItemBg = A(65, 0xDCE8FF), Border = A(110, 0xFFFFFF),
                    Accent = A(255, 0x5CC8FF), TextColor = A(255, 0xFFFFFF), Indicator = RunningIndicatorStyle.Box },
                new TaskbarThemeSpec { Id = TaskbarThemeId.CleanSlate, Name = "CleanSlate", ShortNote = "Minimal dark hairline",
                    FullWidth = true, Radius = 0f, FloatMargin = 0f, BorderW = 1.0f,
                    BarTop = A(236, 0x111318), BarBot = A(242, 0x0B0D11), ItemBg = A(24, 0xFFFFFF), Border = A(38, 0xFFFFFF),
                    Accent = A(255, 0x38BDF8), TextColor = A(255, 0xE2E8F0), Indicator = RunningIndicatorStyle.Underline },
                new TaskbarThemeSpec { Id = TaskbarThemeId.Plasma, Name = "Plasma", ShortNote = "KDE Plasma floating",
                    FullWidth = true, Radius = 10f, FloatMargin = 5f, BorderW = 1.0f,
                    BarTop = A(232, 0x23262F), BarBot = A(238, 0x1A1D24), ItemBg = A(40, 0x3DAEE9), Border = A(90, 0x3DAEE9),
                    Accent = A(255, 0x3DAEE9), TextColor = A(255, 0xEFF0F1), Indicator = RunningIndicatorStyle.Underline },
                new TaskbarThemeSpec { Id = TaskbarThemeId.FrostedAcrylic, Name = "Frosted", ShortNote = "Soft acrylic + tray card",
                    FullWidth = true, Radius = 14f, FloatMargin = 6f, BorderW = 1.0f,
                    BarTop = A(176, 0x26282E), BarBot = A(192, 0x1A1C22), ItemBg = A(42, 0xFFFFFF), Border = A(85, 0xFFFFFF),
                    Accent = A(255, 0xFBBF24), TextColor = A(255, 0xFFFFFF), Indicator = RunningIndicatorStyle.Pill },
                new TaskbarThemeSpec { Id = TaskbarThemeId.WindowGlass, Name = "WindowGlass", ShortNote = "Smoky glass island",
                    FullWidth = false, GlassRim = true, Radius = 18f, FloatMargin = 8f, BorderW = 1.1f,
                    BarTop = A(142, 0x1B212F), BarBot = A(164, 0x10141D), ItemBg = A(48, 0xFFFFFF), Border = A(132, 0xBFD7FF),
                    Accent = A(255, 0x86C5FF), TextColor = A(255, 0xF8FAFC), Indicator = RunningIndicatorStyle.Pill }
            };
        }
    }

    internal sealed class TaskAppItem
    {
        public IntPtr Hwnd;
        public string Title;
        public bool IsActive;
        public bool IsMinimized;
        public Bitmap IconBmp;
        public RectangleF SlotRect;
    }

    // Authentic macOS Genie Effect Minimize / Restore animator using out-of-process WinEvent hooks (zero DLL injection!)
    internal sealed class GenieAnimator
    {
        private const string ClsName = "AvoraGenieWnd";
        private static readonly IntPtr TIMER_GENIE = new IntPtr(9);

        private Native.WinEventDelegate _hookDelegate;
        private Native.WndProc _wndProcKeepAlive;
        private IntPtr _hHook;
        private IntPtr _hwndOverlay;
        private bool _running;

        private Bitmap _captured;
        private Rectangle _startRect;
        private Point _targetPt;
        private bool _isRestore;
        private long _qpcFreq, _startQpc;
        private int _durationMs = 420;
        private int _tempDurationOverride;
        private MinimizeAnimMode _mode = MinimizeAnimMode.Genie;
        private Func<IntPtr, Point> _targetLocator;
        private readonly Dictionary<IntPtr, Rectangle> _lastRects = new Dictionary<IntPtr, Rectangle>();
        private readonly Dictionary<IntPtr, Bitmap> _lastSnaps = new Dictionary<IntPtr, Bitmap>();

        public void Start(MinimizeAnimMode mode, int durationMs, Func<IntPtr, Point> targetLocator)
        {
            _mode = mode;
            _durationMs = durationMs;
            _targetLocator = targetLocator;
            Native.QueryPerformanceFrequency(out _qpcFreq);
            EnsureWindow();
            if (_hHook == IntPtr.Zero)
            {
                _hookDelegate = OnWinEvent;
                _hHook = Native.SetWinEventHook(
                    Native.EVENT_SYSTEM_MINIMIZESTART,
                    Native.EVENT_SYSTEM_MINIMIZEEND,
                    IntPtr.Zero,
                    _hookDelegate,
                    0, 0,
                    Native.WINEVENT_OUTOFCONTEXT | Native.WINEVENT_SKIPOWNPROCESS);
            }
        }

        public void UpdateSettings(MinimizeAnimMode mode, int durationMs)
        {
            _mode = mode;
            _durationMs = durationMs;
        }

        public void Stop()
        {
            if (_hHook != IntPtr.Zero) { Native.UnhookWinEvent(_hHook); _hHook = IntPtr.Zero; }
            if (_hwndOverlay != IntPtr.Zero) { Native.DestroyWindow(_hwndOverlay); _hwndOverlay = IntPtr.Zero; }
            if (_captured != null) { _captured.Dispose(); _captured = null; }
            foreach (var kv in _lastSnaps) if (kv.Value != null) kv.Value.Dispose();
            _lastSnaps.Clear();
            _lastRects.Clear();
        }

        public void PreviewDemo()
        {
            var wa = Native.GetTargetWorkArea(false);
            int w = 520, h = 320;
            int x = wa.Left + (wa.Right - wa.Left - w) / 2;
            int y = wa.Top + (wa.Bottom - wa.Top - h) / 2 - 40;
            var demo = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(demo))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var p = IslandRenderers.RoundedPath(new RectangleF(0, 0, w - 1, h - 1), 16f))
                using (var bg = new LinearGradientBrush(new Rectangle(0, 0, w, h), Color.FromArgb(255, 34, 42, 68), Color.FromArgb(255, 18, 22, 38), LinearGradientMode.Vertical))
                    g.FillPath(bg, p);
                using (var bar = new SolidBrush(Color.FromArgb(255, 48, 56, 84)))
                    g.FillRectangle(bar, 0, 0, w, 40);
                using (var p = IslandRenderers.RoundedPath(new RectangleF(1, 1, w - 3, h - 3), 16f))
                using (var brd = new Pen(Color.FromArgb(165, 148, 194, 255), 2.0f))
                    g.DrawPath(brd, p);
                // macOS traffic lights
                using (var r = new SolidBrush(Color.FromArgb(255, 255, 95, 87))) g.FillEllipse(r, 16, 13, 12, 12);
                using (var yl = new SolidBrush(Color.FromArgb(255, 254, 188, 46))) g.FillEllipse(yl, 36, 13, 12, 12);
                using (var gn = new SolidBrush(Color.FromArgb(255, 40, 200, 64))) g.FillEllipse(gn, 56, 13, 12, 12);
                using (var f1 = new Font("Segoe UI", 22f, FontStyle.Bold))
                using (var f2 = new Font("Segoe UI", 11f, FontStyle.Regular))
                using (var wh = new SolidBrush(Color.White))
                using (var gy = new SolidBrush(Color.FromArgb(200, 180, 194, 218)))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center })
                {
                    g.DrawString("Fluid Funnel Minimize", f1, wh, new RectangleF(20, 108, w - 40, 46), sf);
                    g.DrawString("Curved cubic-Bezier funnel warp into your styled taskbar", f2, gy, new RectangleF(20, 162, w - 40, 32), sf);
                }
            }
            Point tgt = new Point(wa.Left + (wa.Right - wa.Left) / 2, wa.Bottom - 26);
            _tempDurationOverride = 720;
            PlayAnimation(demo, new Rectangle(x, y, w, h), tgt, false);
        }

        private void EnsureWindow()
        {
            if (_hwndOverlay != IntPtr.Zero) return;
            _wndProcKeepAlive = WndProc;
            IntPtr hInst = Native.GetModuleHandleW(null);
            var wc = new Native.WNDCLASSEXW
            {
                cbSize = (uint)Marshal.SizeOf(typeof(Native.WNDCLASSEXW)),
                lpfnWndProc = _wndProcKeepAlive,
                hInstance = hInst,
                lpszClassName = ClsName
            };
            Native.RegisterClassExW(ref wc);
            int sw = Native.GetSystemMetrics(Native.SM_CXSCREEN);
            int sh = Native.GetSystemMetrics(Native.SM_CYSCREEN);
            _hwndOverlay = Native.CreateWindowExW(
                Native.WS_EX_LAYERED | Native.WS_EX_TOPMOST | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | Native.WS_EX_TRANSPARENT,
                ClsName, "Avora Genie", Native.WS_POPUP,
                0, 0, sw, sh, IntPtr.Zero, IntPtr.Zero, hInst, IntPtr.Zero);
        }

        private void OnWinEvent(IntPtr hHook, uint evType, IntPtr hwnd, int idObj, int idChild, uint thr, uint time)
        {
            if (_mode == MinimizeAnimMode.Off || idObj != 0 || hwnd == IntPtr.Zero || hwnd == _hwndOverlay) return;
            try
            {
                if (evType == Native.EVENT_SYSTEM_MINIMIZESTART)
                {
                    Native.RECT rc;
                    if (!Native.GetWindowRect(hwnd, out rc)) return;
                    int w = rc.Right - rc.Left, h = rc.Bottom - rc.Top;
                    if (w < 120 || h < 80 || rc.Left < -8000) return;

                    Bitmap snap = CaptureWindow(hwnd, rc.Left, rc.Top, w, h);
                    if (snap == null) return;

                    // Cache snapshot for reverse Genie restore!
                    if (_lastSnaps.ContainsKey(hwnd)) { if (_lastSnaps[hwnd] != null) _lastSnaps[hwnd].Dispose(); }
                    _lastSnaps[hwnd] = (Bitmap)snap.Clone();
                    _lastRects[hwnd] = new Rectangle(rc.Left, rc.Top, w, h);

                    Point tgt = _targetLocator != null ? _targetLocator(hwnd) : DefaultTarget();
                    PlayAnimation(snap, new Rectangle(rc.Left, rc.Top, w, h), tgt, false);
                }
                else if (evType == Native.EVENT_SYSTEM_MINIMIZEEND)
                {
                    Rectangle dest;
                    Bitmap snap;
                    if (_lastRects.TryGetValue(hwnd, out dest) && _lastSnaps.TryGetValue(hwnd, out snap) && snap != null)
                    {
                        _lastSnaps.Remove(hwnd);
                        Point src = _targetLocator != null ? _targetLocator(hwnd) : DefaultTarget();
                        PlayAnimation(snap, dest, src, true);
                    }
                }
            }
            catch { }
        }

        private static Point DefaultTarget()
        {
            var wa = Native.GetTargetWorkArea(false);
            return new Point(wa.Left + (wa.Right - wa.Left) / 2, wa.Bottom - 22);
        }

        private static Bitmap CaptureWindow(IntPtr hwnd, int x, int y, int w, int h)
        {
            // Downscale very large windows slightly so 60-120fps CPU warp stays silky & under 8MB!
            int cw = Math.Min(w, 960);
            int ch = Math.Max(1, (int)Math.Round(h * (cw / (double)w)));
            var full = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            bool ok = false;
            using (var g = Graphics.FromImage(full))
            {
                IntPtr hdc = g.GetHdc();
                try
                {
                    ok = Native.PrintWindow(hwnd, hdc, Native.PW_RENDERFULLCONTENT);
                }
                finally { g.ReleaseHdc(hdc); }
            }
            if (!ok)
            {
                try
                {
                    using (var g = Graphics.FromImage(full))
                        g.CopyFromScreen(x, y, 0, 0, new Size(w, h));
                }
                catch { full.Dispose(); return null; }
            }
            if (cw == w && ch == h) return full;
            var scaled = new Bitmap(cw, ch, PixelFormat.Format32bppPArgb);
            using (var gs = Graphics.FromImage(scaled))
            {
                gs.InterpolationMode = InterpolationMode.Bilinear;
                gs.DrawImage(full, 0, 0, cw, ch);
            }
            full.Dispose();
            return scaled;
        }

        private void PlayAnimation(Bitmap snap, Rectangle winRect, Point targetPt, bool isRestore)
        {
            EnsureWindow();
            if (_captured != null) { _captured.Dispose(); _captured = null; }
            _captured = snap;
            _startRect = winRect;
            _targetPt = targetPt;
            _isRestore = isRestore;
            _running = true;
            Native.QueryPerformanceCounter(out _startQpc);
            Native.ShowWindow(_hwndOverlay, Native.SW_SHOWNOACTIVATE);
            Native.SetTimer(_hwndOverlay, TIMER_GENIE, 10, IntPtr.Zero);
            RenderFrame(0.02f);
        }

        private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            if (msg == Native.WM_TIMER && wParam == TIMER_GENIE && _running)
            {
                long now;
                Native.QueryPerformanceCounter(out now);
                double ms = (now - _startQpc) * 1000.0 / Math.Max(1, _qpcFreq);
                int dur = _tempDurationOverride > 0 ? _tempDurationOverride : _durationMs;
                float t = (float)Math.Min(1.0, ms / Math.Max(120, dur));
                RenderFrame(t);
                if (t >= 1f)
                {
                    _running = false;
                    _tempDurationOverride = 0;
                    Native.KillTimer(hWnd, TIMER_GENIE);
                    Native.ShowWindow(hWnd, Native.SW_HIDE);
                    if (_captured != null) { _captured.Dispose(); _captured = null; }
                    Native.TrimMemory();
                }
                return IntPtr.Zero;
            }
            return Native.DefWindowProcW(hWnd, msg, wParam, lParam);
        }

        private void RenderFrame(float rawT)
        {
            if (_hwndOverlay == IntPtr.Zero || _captured == null) return;
            int sw = Native.GetSystemMetrics(Native.SM_CXSCREEN);
            int sh = Native.GetSystemMetrics(Native.SM_CYSCREEN);
            float p = _isRestore ? (1f - EaseInOutCubic(rawT)) : EaseInOutCubic(rawT);

            IntPtr sdc = Native.GetDC(IntPtr.Zero);
            IntPtr mem = Native.CreateCompatibleDC(sdc);
            IntPtr bits;
            var bi = new Native.BITMAPINFO();
            bi.bmiHeader.biSize = (uint)Marshal.SizeOf(typeof(Native.BITMAPINFOHEADER));
            bi.bmiHeader.biWidth = sw;
            bi.bmiHeader.biHeight = -sh;
            bi.bmiHeader.biPlanes = 1;
            bi.bmiHeader.biBitCount = 32;
            bi.bmiHeader.biCompression = Native.BI_RGB;
            IntPtr dib = Native.CreateDIBSection(mem, ref bi, Native.DIB_RGB_COLORS, out bits, IntPtr.Zero, 0);
            IntPtr old = Native.SelectObject(mem, dib);

            try
            {
                using (var canvas = new Bitmap(sw, sh, sw * 4, PixelFormat.Format32bppPArgb, bits))
                using (var g = Graphics.FromImage(canvas))
                {
                    g.Clear(Color.Transparent);
                    g.InterpolationMode = InterpolationMode.Bilinear;
                    g.PixelOffsetMode = PixelOffsetMode.HighSpeed;

                    float alpha = Math.Max(0.28f, 1f - p * 0.42f);
                    var ia = new ImageAttributes();
                    var cm = new ColorMatrix { Matrix33 = alpha };
                    ia.SetColorMatrix(cm);

                    if (_mode == MinimizeAnimMode.Scale)
                    {
                        float s = 1f - p * 0.88f;
                        float cw = _startRect.Width * s;
                        float ch = _startRect.Height * s;
                        float cx = Lerp(_startRect.X + _startRect.Width * 0.5f, _targetPt.X, p);
                        float cy = Lerp(_startRect.Y + _startRect.Height * 0.5f, _targetPt.Y, p);
                        g.DrawImage(_captured, new Rectangle((int)(cx - cw * 0.5f), (int)(cy - ch * 0.5f), Math.Max(1, (int)cw), Math.Max(1, (int)ch)),
                            0, 0, _captured.Width, _captured.Height, GraphicsUnit.Pixel, ia);
                    }
                    else
                    {
                        // Authentic macOS Genie inverted-funnel warp (top stays wide, bottom necks cleanly into dock!)
                        const int strips = 32;
                        float neckW = 30f;
                        float topPinch = EaseInQuad(Math.Max(0f, (p - 0.35f) / 0.65f));
                        float botPinch = EaseOutCubic(Math.Min(1f, p * 1.35f));
                        float yTop = Lerp(_startRect.Top, _targetPt.Y - 10f, topPinch);
                        float yBot = Lerp(_startRect.Bottom, _targetPt.Y, botPinch);
                        float totalH = Math.Max(8f, yBot - yTop);
                        int srcStripH = Math.Max(1, _captured.Height / strips);

                        for (int i = 0; i < strips; i++)
                        {
                            float v0 = i / (float)strips;
                            float v1 = (i + 1) / (float)strips;
                            // Smooth S-curve: strictly wider at top (v0=0), tapering gracefully into neckW at bottom (v0=1)!
                            float sCurve = v0 * v0 * (3f - 2f * v0);
                            float pinch = Lerp(topPinch, botPinch, sCurve);

                            float leftX = Lerp(_startRect.Left, _targetPt.X - neckW * 0.5f, pinch);
                            float rightX = Lerp(_startRect.Right, _targetPt.X + neckW * 0.5f, pinch);
                            float sy0 = yTop + v0 * totalH;
                            float sy1 = yTop + v1 * totalH + 1.2f;

                            var destRect = new Rectangle((int)leftX, (int)sy0, Math.Max(2, (int)(rightX - leftX)), Math.Max(2, (int)(sy1 - sy0)));
                            g.DrawImage(_captured, destRect, 0, i * srcStripH, _captured.Width, srcStripH, GraphicsUnit.Pixel, ia);
                        }
                    }
                    ia.Dispose();
                }

                var dst = new Native.POINT { X = 0, Y = 0 };
                var sz = new Native.SIZE { cx = sw, cy = sh };
                var src = new Native.POINT { X = 0, Y = 0 };
                var bl = new Native.BLENDFUNCTION { BlendOp = Native.AC_SRC_OVER, SourceConstantAlpha = 255, AlphaFormat = Native.AC_SRC_ALPHA };
                Native.UpdateLayeredWindow(_hwndOverlay, sdc, ref dst, ref sz, mem, ref src, 0, ref bl, Native.ULW_ALPHA);
            }
            finally
            {
                Native.SelectObject(mem, old);
                Native.DeleteObject(dib);
                Native.DeleteDC(mem);
                Native.ReleaseDC(IntPtr.Zero, sdc);
            }
        }

        private static float Lerp(float a, float b, float t) { return a + (b - a) * t; }
        private static float EaseInOutCubic(float t) { return t < 0.5f ? 4f * t * t * t : 1f - (float)Math.Pow(-2f * t + 2f, 3) * 0.5f; }
        private static float EaseOutCubic(float t) { return 1f - (float)Math.Pow(1f - t, 3); }
        private static float EaseInQuad(float t) { return t * t; }
    }

    // Windhawk Windows 11 Taskbar Styler live dock/taskbar overlay (zero Explorer DLL injection!)
    internal sealed class TaskbarStylerOverlay
    {
        private const string ClsName = "AvoraTaskbarWnd";
        private static readonly IntPtr TIMER_REFRESH = new IntPtr(11);
        private static readonly IntPtr TIMER_ANIM = new IntPtr(12);

        private IntPtr _hwnd;
        private Native.WndProc _keepAlive;
        private readonly IslandSettings _settings;
        private readonly GenieAnimator _genie;
        private readonly List<TaskAppItem> _apps = new List<TaskAppItem>();
        private RectangleF _startRect;
        private int _hoverIdx = -1;
        private bool _trackingLeave;
        private int _savedNativeState = -1;
        private bool _autoHideApplied;
        private bool _realTaskbarHidden;
        private readonly Font _fontClock = new Font("Segoe UI", 9.0f, FontStyle.Bold, GraphicsUnit.Point);
        private readonly Font _fontMicro = new Font("Segoe UI", 7.6f, FontStyle.Bold, GraphicsUnit.Point);
        private Action _onChanged;

        public bool IsShown { get { return _hwnd != IntPtr.Zero && Native.IsWindowVisible(_hwnd); } }

        public TaskbarStylerOverlay(IslandSettings settings, GenieAnimator genie, Action onChanged)
        {
            _settings = settings;
            _genie = genie;
            _onChanged = onChanged;
        }

        public Point LocateTargetForWindow(IntPtr targetHwnd)
        {
            if (IsShown)
            {
                Native.RECT tr;
                if (Native.GetWindowRect(_hwnd, out tr))
                {
                    for (int i = 0; i < _apps.Count; i++)
                    {
                        if (_apps[i].Hwnd == targetHwnd)
                            return new Point(tr.Left + (int)(_apps[i].SlotRect.X + _apps[i].SlotRect.Width * 0.5f),
                                             tr.Top + (int)(_apps[i].SlotRect.Y + _apps[i].SlotRect.Height * 0.5f));
                    }
                    return new Point((tr.Left + tr.Right) / 2, (tr.Top + tr.Bottom) / 2);
                }
            }
            var wa = Native.GetTargetWorkArea(false);
            return new Point(wa.Left + (wa.Right - wa.Left) / 2, wa.Bottom - 24);
        }

        public void ApplyVisibility()
        {
            bool hideReal = _settings.EnableStyledTaskbar && _settings.HideRealTaskbar;
            ApplyNativeTaskbarRemoved(hideReal);
            if (!hideReal)
                ApplyNativeAutoHide(_settings.EnableStyledTaskbar && _settings.AutoHideNativeTaskbar);

            if (_settings.EnableStyledTaskbar)
            {
                EnsureWindow();
                RefreshApps();
                Render();
                Native.ShowWindow(_hwnd, Native.SW_SHOWNOACTIVATE);
                Native.SetTimer(_hwnd, TIMER_REFRESH, 1200, IntPtr.Zero);
            }
            else if (_hwnd != IntPtr.Zero)
            {
                Native.KillTimer(_hwnd, TIMER_REFRESH);
                Native.ShowWindow(_hwnd, Native.SW_HIDE);
            }
        }

        public void RenderNow()
        {
            if (IsShown) Render();
        }

        public void Dispose()
        {
            // GUARANTEED safe restoration of user's real Windows taskbar on exit!
            RestoreAllNativeTaskbars(_savedNativeState);
            _realTaskbarHidden = false;
            _autoHideApplied = false;
            if (_hwnd != IntPtr.Zero) { Native.DestroyWindow(_hwnd); _hwnd = IntPtr.Zero; }
            ClearIcons();
            _fontClock.Dispose();
            _fontMicro.Dispose();
        }

        public static void RestoreAllNativeTaskbars(int savedState)
        {
            try
            {
                var abd = new Native.APPBARDATA();
                abd.cbSize = (uint)Marshal.SizeOf(typeof(Native.APPBARDATA));
                abd.lParam = new IntPtr(savedState >= 0 ? savedState : Native.ABS_ALWAYSONTOP);
                Native.SHAppBarMessage(Native.ABM_SETSTATE, ref abd);

                IntPtr primary = Native.FindWindowW("Shell_TrayWnd", null);
                if (primary != IntPtr.Zero) Native.ShowWindow(primary, 5 /* SW_SHOW */);

                IntPtr sec = IntPtr.Zero;
                while ((sec = Native.FindWindowExW(IntPtr.Zero, sec, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero)
                    Native.ShowWindow(sec, 5 /* SW_SHOW */);
            }
            catch { }
        }

        private void ApplyNativeTaskbarRemoved(bool remove)
        {
            try
            {
                if (remove)
                {
                    if (!_autoHideApplied)
                    {
                        var abd = new Native.APPBARDATA();
                        abd.cbSize = (uint)Marshal.SizeOf(typeof(Native.APPBARDATA));
                        _savedNativeState = (int)Native.SHAppBarMessage(Native.ABM_GETSTATE, ref abd).ToUInt64();
                        abd.lParam = new IntPtr(Native.ABS_AUTOHIDE | Native.ABS_ALWAYSONTOP);
                        Native.SHAppBarMessage(Native.ABM_SETSTATE, ref abd);
                        _autoHideApplied = true;
                    }
                    IntPtr primary = Native.FindWindowW("Shell_TrayWnd", null);
                    if (primary != IntPtr.Zero && Native.IsWindowVisible(primary))
                        Native.ShowWindow(primary, Native.SW_HIDE);

                    IntPtr sec = IntPtr.Zero;
                    while ((sec = Native.FindWindowExW(IntPtr.Zero, sec, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero)
                        if (Native.IsWindowVisible(sec)) Native.ShowWindow(sec, Native.SW_HIDE);

                    _realTaskbarHidden = true;
                }
                else if (_realTaskbarHidden)
                {
                    RestoreAllNativeTaskbars(_savedNativeState);
                    _realTaskbarHidden = false;
                    _autoHideApplied = false;
                }
            }
            catch { }
        }

        private void ApplyNativeAutoHide(bool enable)
        {
            try
            {
                var abd = new Native.APPBARDATA();
                abd.cbSize = (uint)Marshal.SizeOf(typeof(Native.APPBARDATA));
                if (enable)
                {
                    if (!_autoHideApplied)
                    {
                        _savedNativeState = (int)Native.SHAppBarMessage(Native.ABM_GETSTATE, ref abd).ToUInt64();
                        _autoHideApplied = true;
                    }
                    abd.lParam = new IntPtr(Native.ABS_AUTOHIDE | Native.ABS_ALWAYSONTOP);
                    Native.SHAppBarMessage(Native.ABM_SETSTATE, ref abd);
                }
                else if (_autoHideApplied)
                {
                    abd.lParam = new IntPtr(_savedNativeState >= 0 ? _savedNativeState : Native.ABS_ALWAYSONTOP);
                    Native.SHAppBarMessage(Native.ABM_SETSTATE, ref abd);
                    _autoHideApplied = false;
                }
            }
            catch { }
        }

        private void EnsureWindow()
        {
            if (_hwnd != IntPtr.Zero) return;
            _keepAlive = WndProc;
            IntPtr hInst = Native.GetModuleHandleW(null);
            var wc = new Native.WNDCLASSEXW
            {
                cbSize = (uint)Marshal.SizeOf(typeof(Native.WNDCLASSEXW)),
                lpfnWndProc = _keepAlive,
                hInstance = hInst,
                hCursor = Native.LoadCursorW(IntPtr.Zero, new IntPtr(Native.IDC_HAND)),
                lpszClassName = ClsName
            };
            Native.RegisterClassExW(ref wc);
            _hwnd = Native.CreateWindowExW(
                Native.WS_EX_LAYERED | Native.WS_EX_TOPMOST | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE,
                ClsName, "Avora Styled Taskbar", Native.WS_POPUP,
                0, 0, 600, 72, IntPtr.Zero, IntPtr.Zero, hInst, IntPtr.Zero);
        }

        private void ClearIcons()
        {
            for (int i = 0; i < _apps.Count; i++) if (_apps[i].IconBmp != null) _apps[i].IconBmp.Dispose();
            _apps.Clear();
        }

        private void RefreshApps()
        {
            ClearIcons();
            IntPtr fg = Native.GetForegroundWindow();
            Native.EnumWindows(delegate (IntPtr h, IntPtr l)
            {
                if (_apps.Count >= 14) return false;
                if (!Native.IsWindowVisible(h)) return true;
                if (Native.GetWindow(h, Native.GW_OWNER) != IntPtr.Zero) return true;
                int ex = Native.GetWindowLongW(h, Native.GWL_EXSTYLE);
                if ((ex & (int)Native.WS_EX_TOOLWINDOW) != 0 && (ex & (int)Native.WS_EX_APPWINDOW) == 0) return true;
                int cloaked = 0;
                if (Native.DwmGetWindowAttribute(h, Native.DWMWA_CLOAKED, out cloaked, 4) == 0 && cloaked != 0) return true;
                var sb = new StringBuilder(128);
                if (Native.GetWindowTextW(h, sb, 128) <= 0) return true;
                var cls = new StringBuilder(64);
                Native.GetClassNameW(h, cls, 64);
                string c = cls.ToString();
                if (c == "Shell_TrayWnd" || c == "Progman" || c == "WorkerW" || c.StartsWith("Avora")) return true;

                Bitmap ico = TryGetWindowIcon(h);
                _apps.Add(new TaskAppItem { Hwnd = h, Title = sb.ToString(), IsActive = (h == fg), IsMinimized = Native.IsIconic(h), IconBmp = ico });
                return true;
            }, IntPtr.Zero);
        }

        private static Bitmap TryGetWindowIcon(IntPtr hwnd)
        {
            try
            {
                IntPtr hIcon = IntPtr.Zero;
                IntPtr res;
                Native.SendMessageTimeoutW(hwnd, Native.WM_GETICON, new IntPtr(Native.ICON_BIG), IntPtr.Zero, Native.SMTO_ABORTIFHUNG, 60, out res);
                hIcon = res;
                if (hIcon == IntPtr.Zero) hIcon = Native.GetClassLongPtrW(hwnd, Native.GCLP_HICON);
                if (hIcon == IntPtr.Zero) hIcon = Native.GetClassLongPtrW(hwnd, Native.GCLP_HICONSM);
                if (hIcon != IntPtr.Zero)
                {
                    using (var ic = Icon.FromHandle(hIcon))
                        return new Bitmap(ic.ToBitmap(), 36, 36);
                }
                uint pid;
                Native.GetWindowThreadProcessId(hwnd, out pid);
                IntPtr hp = Native.OpenProcess(0x1000, false, pid);
                if (hp != IntPtr.Zero)
                {
                    try
                    {
                        var path = new StringBuilder(512);
                        uint sz = (uint)path.Capacity;
                        if (Native.QueryFullProcessImageNameW(hp, 0, path, ref sz))
                        {
                            using (var ai = Icon.ExtractAssociatedIcon(path.ToString()))
                                if (ai != null) return new Bitmap(ai.ToBitmap(), 36, 36);
                        }
                    }
                    finally { Native.CloseHandle(hp); }
                }
            }
            catch { }
            return null;
        }

        private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            switch (msg)
            {
                case Native.WM_MOUSEACTIVATE: return new IntPtr(Native.MA_NOACTIVATE);
                case Native.WM_TIMER:
                    if (wParam == TIMER_REFRESH)
                    {
                        if (_settings.EnableStyledTaskbar && _settings.HideRealTaskbar)
                            ApplyNativeTaskbarRemoved(true);
                        RefreshApps();
                        Render();
                    }
                    return IntPtr.Zero;
                case Native.WM_MOUSEMOVE:
                    if (!_trackingLeave)
                    {
                        var tme = new Native.TRACKMOUSEEVENT { cbSize = (uint)Marshal.SizeOf(typeof(Native.TRACKMOUSEEVENT)), dwFlags = Native.TME_LEAVE, hwndTrack = hWnd };
                        Native.TrackMouseEvent(ref tme);
                        _trackingLeave = true;
                    }
                    {
                        int mx = (short)(lParam.ToInt64() & 0xFFFF);
                        int next = -1;
                        for (int i = 0; i < _apps.Count; i++)
                            if (mx >= _apps[i].SlotRect.X && mx <= _apps[i].SlotRect.Right) { next = i; break; }
                        if (next != _hoverIdx) { _hoverIdx = next; Render(); }
                    }
                    return IntPtr.Zero;
                case Native.WM_MOUSELEAVE:
                    _trackingLeave = false;
                    if (_hoverIdx != -1) { _hoverIdx = -1; Render(); }
                    return IntPtr.Zero;
                case Native.WM_LBUTTONUP:
                    {
                        int x = (short)(lParam.ToInt64() & 0xFFFF);
                        int y = (short)((lParam.ToInt64() >> 16) & 0xFFFF);
                        if (_startRect.Contains(x, y))
                        {
                            Native.SendMediaKey(Native.VK_LWIN);
                            return IntPtr.Zero;
                        }
                        for (int i = 0; i < _apps.Count; i++)
                        {
                            if (_apps[i].SlotRect.Contains(x, y))
                            {
                                var target = _apps[i].Hwnd;
                                if (Native.IsIconic(target)) { Native.ShowWindowAsync(target, Native.SW_RESTORE); Native.SetForegroundWindow(target); }
                                else if (target == Native.GetForegroundWindow()) Native.ShowWindowAsync(target, Native.SW_MINIMIZE);
                                else Native.SetForegroundWindow(target);
                                RefreshApps(); Render();
                                return IntPtr.Zero;
                            }
                        }
                        return IntPtr.Zero;
                    }
                case Native.WM_RBUTTONUP:
                    ShowTaskbarMenu();
                    return IntPtr.Zero;
            }
            return Native.DefWindowProcW(hWnd, msg, wParam, lParam);
        }

        private void ShowTaskbarMenu()
        {
            IntPtr menu = Native.CreatePopupMenu();
            IntPtr thMenu = Native.CreatePopupMenu();
            for (int i = 0; i < TaskbarThemeSpec.All.Length; i++)
                Native.AppendMenuW(thMenu, Native.MF_STRING | (_settings.TaskbarTheme == (TaskbarThemeId)i ? Native.MF_CHECKED : 0),
                    new UIntPtr(1000u + (uint)i), TaskbarThemeSpec.All[i].Name + " — " + TaskbarThemeSpec.All[i].ShortNote);
            Native.AppendMenuW(menu, Native.MF_POPUP, new UIntPtr((ulong)thMenu.ToInt64()), "Taskbar Styler theme (15)");

            IntPtr gMenu = Native.CreatePopupMenu();
            Native.AppendMenuW(gMenu, Native.MF_STRING | (_settings.MinimizeMode == MinimizeAnimMode.Genie ? Native.MF_CHECKED : 0), new UIntPtr(1100), "Fluid Funnel");
            Native.AppendMenuW(gMenu, Native.MF_STRING | (_settings.MinimizeMode == MinimizeAnimMode.Scale ? Native.MF_CHECKED : 0), new UIntPtr(1101), "Smooth Scale");
            Native.AppendMenuW(gMenu, Native.MF_STRING | (_settings.MinimizeMode == MinimizeAnimMode.Off ? Native.MF_CHECKED : 0), new UIntPtr(1102), "Off");
            Native.AppendMenuW(menu, Native.MF_POPUP, new UIntPtr((ulong)gMenu.ToInt64()), "Minimize animation");

            Native.AppendMenuW(menu, Native.MF_STRING, new UIntPtr(1110), "Preview Fluid Funnel effect");
            Native.AppendMenuW(menu, Native.MF_STRING | (_settings.DockHoverZoom ? Native.MF_CHECKED : 0), new UIntPtr(1111), "Dock hover zoom");
            Native.AppendMenuW(menu, Native.MF_STRING | (_settings.HideRealTaskbar ? Native.MF_CHECKED : 0), new UIntPtr(1112), "Remove real Windows taskbar");
            Native.AppendMenuW(menu, Native.MF_SEPARATOR, UIntPtr.Zero, null);
            Native.AppendMenuW(menu, Native.MF_STRING, new UIntPtr(1113), "Close Styled Taskbar");

            Native.POINT pt;
            Native.GetCursorPos(out pt);
            Native.SetForegroundWindow(_hwnd);
            uint cmd = Native.TrackPopupMenuEx(menu, Native.TPM_RIGHTBUTTON | Native.TPM_RETURNCMD | Native.TPM_NONOTIFY, pt.X, pt.Y, _hwnd, IntPtr.Zero);
            Native.DestroyMenu(menu);

            if (cmd >= 1000 && cmd < 1015) _settings.TaskbarTheme = (TaskbarThemeId)(cmd - 1000);
            else if (cmd == 1100) _settings.MinimizeMode = MinimizeAnimMode.Genie;
            else if (cmd == 1101) _settings.MinimizeMode = MinimizeAnimMode.Scale;
            else if (cmd == 1102) _settings.MinimizeMode = MinimizeAnimMode.Off;
            else if (cmd == 1110) { _genie.PreviewDemo(); return; }
            else if (cmd == 1111) _settings.DockHoverZoom = !_settings.DockHoverZoom;
            else if (cmd == 1112) { _settings.HideRealTaskbar = !_settings.HideRealTaskbar; ApplyVisibility(); }
            else if (cmd == 1113) { _settings.EnableStyledTaskbar = false; ApplyVisibility(); _settings.Save(); if (_onChanged != null) _onChanged(); return; }
            else return;

            _genie.UpdateSettings(_settings.MinimizeMode, _settings.GenieDurationMs);
            _settings.Save();
            Render();
            if (_onChanged != null) _onChanged();
        }

        private void Render()
        {
            if (_hwnd == IntPtr.Zero) return;
            var spec = TaskbarThemeSpec.Get(_settings.TaskbarTheme);
            var wa = Native.GetTargetWorkArea(false);
            int screenW = wa.Right - wa.Left;
            int barH = _settings.TaskbarHeight;
            int padTop = 22; // extra headroom for macOS hover zoom magnification!
            int totalH = barH + padTop + (int)spec.FloatMargin;
            int slotW = barH - 2;
            int count = _apps.Count;
            int dockContentW = (count + 1) * slotW + 44 + 84; // Start + apps + clean gap + clock
            int winW = spec.FullWidth ? screenW : Math.Min(screenW - 24, Math.Max(280, dockContentW + (int)spec.FloatMargin * 2));
            int winX = wa.Left + (screenW - winW) / 2;
            int winY = _settings.TaskbarTopEdge ? wa.Top : (Native.GetSystemMetrics(Native.SM_CYSCREEN) - totalH);

            IntPtr sdc = Native.GetDC(IntPtr.Zero);
            IntPtr mem = Native.CreateCompatibleDC(sdc);
            IntPtr bits;
            var bi = new Native.BITMAPINFO();
            bi.bmiHeader.biSize = (uint)Marshal.SizeOf(typeof(Native.BITMAPINFOHEADER));
            bi.bmiHeader.biWidth = winW;
            bi.bmiHeader.biHeight = -totalH;
            bi.bmiHeader.biPlanes = 1;
            bi.bmiHeader.biBitCount = 32;
            bi.bmiHeader.biCompression = Native.BI_RGB;
            IntPtr dib = Native.CreateDIBSection(mem, ref bi, Native.DIB_RGB_COLORS, out bits, IntPtr.Zero, 0);
            IntPtr old = Native.SelectObject(mem, dib);

            try
            {
                using (var bmp = new Bitmap(winW, totalH, winW * 4, PixelFormat.Format32bppPArgb, bits))
                using (var g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

                    float barY = _settings.TaskbarTopEdge ? spec.FloatMargin : padTop;
                    var barRect = new RectangleF(spec.FullWidth ? 0 : 4, barY, spec.FullWidth ? winW : winW - 8, barH);
                    float appsCenterW = (count + 1) * slotW + 18;
                    float startX = spec.FullWidth ? (winW - appsCenterW - 80) * 0.5f : 12f;
                    if (startX < 10f) startX = 10f;

                    if (spec.SplitPills)
                    {
                        var leftPill = new RectangleF(10f, barY, 54f, barH);
                        var midPill = new RectangleF((winW - Math.Max(140f, count * slotW + 24f)) * 0.5f, barY, Math.Max(140f, count * slotW + 24f), barH);
                        var rightPill = new RectangleF(winW - 96f, barY, 86f, barH);
                        DrawBarPlate(g, leftPill, spec);
                        DrawBarPlate(g, midPill, spec);
                        DrawBarPlate(g, rightPill, spec);
                        _startRect = leftPill;
                        DrawStartGlyph(g, leftPill, spec);
                        DrawAppsRow(g, midPill.X + 12f, barY, slotW, barH, spec);
                        DrawClock(g, rightPill, spec);
                    }
                    else if (spec.BubbleItems)
                    {
                        _startRect = new RectangleF(startX, barY + 3f, slotW - 4f, barH - 6f);
                        DrawBubble(g, _startRect, spec);
                        DrawStartGlyph(g, _startRect, spec);
                        DrawAppsRow(g, _startRect.Right + 10f, barY, slotW, barH, spec);
                        var cRect = new RectangleF(_startRect.Right + 18f + count * slotW, barY + 4f, 68f, barH - 8f);
                        DrawBubble(g, cRect, spec);
                        DrawClock(g, cRect, spec);
                    }
                    else
                    {
                        DrawBarPlate(g, barRect, spec);
                        if (spec.XpLunaStyle)
                        {
                            // Classic iconic green Windows XP Start button!
                            var xpStart = new RectangleF(0, barY, 78f, barH);
                            using (var gb = new LinearGradientBrush(xpStart, Color.FromArgb(255, 76, 178, 56), Color.FromArgb(255, 38, 128, 28), LinearGradientMode.Vertical))
                            using (var p = IslandRenderers.RoundedPath(xpStart, 10f))
                                g.FillPath(gb, p);
                            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                            using (var wb = new SolidBrush(Color.White))
                                g.DrawString("start", _fontClock, wb, xpStart, sf);
                            _startRect = xpStart;
                            DrawAppsRow(g, 88f, barY, slotW, barH, spec);
                            var tray = new RectangleF(barRect.Right - 82f, barY, 82f, barH);
                            using (var tb = new LinearGradientBrush(tray, Color.FromArgb(255, 22, 160, 240), Color.FromArgb(255, 16, 124, 214), LinearGradientMode.Vertical))
                                g.FillRectangle(tb, tray);
                            DrawClock(g, tray, spec);
                        }
                        else
                        {
                            _startRect = new RectangleF(startX, barY + 4f, slotW - 4f, barH - 8f);
                            DrawStartGlyph(g, _startRect, spec);
                            DrawAppsRow(g, _startRect.Right + 8f, barY, slotW, barH, spec);
                            var clk = new RectangleF(barRect.Right - 80f, barY, 72f, barH);
                            DrawClock(g, clk, spec);
                        }
                    }
                }

                var dst = new Native.POINT { X = winX, Y = winY };
                var sz = new Native.SIZE { cx = winW, cy = totalH };
                var src = new Native.POINT { X = 0, Y = 0 };
                var bl = new Native.BLENDFUNCTION { BlendOp = Native.AC_SRC_OVER, SourceConstantAlpha = 255, AlphaFormat = Native.AC_SRC_ALPHA };
                Native.UpdateLayeredWindow(_hwnd, sdc, ref dst, ref sz, mem, ref src, 0, ref bl, Native.ULW_ALPHA);
            }
            finally
            {
                Native.SelectObject(mem, old);
                Native.DeleteObject(dib);
                Native.DeleteDC(mem);
                Native.ReleaseDC(IntPtr.Zero, sdc);
            }
        }

        private static void DrawBarPlate(Graphics g, RectangleF r, TaskbarThemeSpec spec)
        {
            using (var p = IslandRenderers.RoundedPath(r, spec.Radius))
            {
                using (var bg = new LinearGradientBrush(r, spec.BarTop, spec.BarBot, LinearGradientMode.Vertical))
                    g.FillPath(bg, p);
                if (spec.VistaAeroStyle)
                {
                    using (var sheen = new LinearGradientBrush(new RectangleF(r.X, r.Y, r.Width, r.Height * 0.5f),
                        Color.FromArgb(72, 255, 255, 255), Color.FromArgb(8, 255, 255, 255), LinearGradientMode.Vertical))
                        g.FillRectangle(sheen, r.X, r.Y, r.Width, r.Height * 0.5f);
                }
                if (spec.GlassRim)
                {
                    using (var rim = new LinearGradientBrush(r, Color.FromArgb(225, 255, 255, 255), Color.FromArgb(60, 255, 255, 255), LinearGradientMode.ForwardDiagonal))
                    using (var pen = new Pen(rim, spec.BorderW))
                        g.DrawPath(pen, p);
                }
                else if (spec.BorderW > 0.1f)
                {
                    using (var pen = new Pen(spec.Border, spec.BorderW))
                        g.DrawPath(pen, p);
                }
            }
        }

        private static void DrawBubble(Graphics g, RectangleF r, TaskbarThemeSpec spec)
        {
            using (var p = IslandRenderers.RoundedPath(r, r.Height * 0.5f))
            using (var bg = new SolidBrush(spec.ItemBg))
                g.FillPath(bg, p);
            using (var p = IslandRenderers.RoundedPath(r, r.Height * 0.5f))
            using (var pen = new Pen(spec.Border, spec.BorderW))
                g.DrawPath(pen, p);
        }

        private static void DrawStartGlyph(Graphics g, RectangleF r, TaskbarThemeSpec spec)
        {
            float cx = r.X + r.Width * 0.5f, cy = r.Y + r.Height * 0.5f;
            Color c = spec.VistaAeroStyle ? Color.FromArgb(255, 92, 200, 255) : spec.Accent;
            using (var br = new SolidBrush(c))
            {
                if (spec.VistaAeroStyle)
                {
                    g.FillEllipse(br, cx - 10f, cy - 10f, 20f, 20f);
                    using (var hi = new SolidBrush(Color.FromArgb(140, 255, 255, 255)))
                        g.FillEllipse(hi, cx - 6f, cy - 8f, 12f, 7f);
                }
                else
                {
                    g.FillRectangle(br, cx - 7f, cy - 7f, 6f, 6f);
                    g.FillRectangle(br, cx + 1f, cy - 7f, 6f, 6f);
                    g.FillRectangle(br, cx - 7f, cy + 1f, 6f, 6f);
                    g.FillRectangle(br, cx + 1f, cy + 1f, 6f, 6f);
                }
            }
        }

        private void DrawAppsRow(Graphics g, float x, float barY, int slotW, int barH, TaskbarThemeSpec spec)
        {
            for (int i = 0; i < _apps.Count; i++)
            {
                var app = _apps[i];
                var slot = new RectangleF(x + i * slotW, barY, slotW, barH);
                app.SlotRect = slot;

                // Parabolic macOS Dock hover magnification wave!
                float scale = 1.0f;
                float liftY = 0f;
                if (_settings.DockHoverZoom && _hoverIdx >= 0)
                {
                    int dist = Math.Abs(i - _hoverIdx);
                    if (dist == 0) { scale = 1.38f; liftY = 9f; }
                    else if (dist == 1) { scale = 1.18f; liftY = 4f; }
                }

                if (spec.BubbleItems)
                {
                    var bb = new RectangleF(slot.X + 2f, barY + 4f - liftY * 0.4f, slot.Width - 4f, barH - 8f);
                    DrawBubble(g, bb, spec);
                }
                else if (app.IsActive || i == _hoverIdx)
                {
                    var bgR = new RectangleF(slot.X + 3f, barY + 5f, slot.Width - 6f, barH - 10f);
                    using (var bp = IslandRenderers.RoundedPath(bgR, Math.Min(10f, Math.Max(4f, spec.Radius * 0.5f))))
                    using (var bb = new SolidBrush(Color.FromArgb(app.IsActive ? 78 : 42, spec.ItemBg.R == 0 ? 255 : spec.ItemBg.R, spec.ItemBg.G == 0 ? 255 : spec.ItemBg.G, spec.ItemBg.B == 0 ? 255 : spec.ItemBg.B)))
                        g.FillPath(bb, bp);
                }

                float iconSz = 24f * scale;
                float ix = slot.X + (slot.Width - iconSz) * 0.5f;
                float iy = barY + (barH - iconSz) * 0.5f - liftY;
                if (app.IconBmp != null)
                    g.DrawImage(app.IconBmp, ix, iy, iconSz, iconSz);
                else
                {
                    using (var fb = new SolidBrush(spec.Accent))
                    using (var fp = IslandRenderers.RoundedPath(new RectangleF(ix, iy, iconSz, iconSz), 6f))
                        g.FillPath(fb, fp);
                }

                // Running indicator matching theme (Dot / Pill / Underline / Box)
                using (var ib = new SolidBrush(app.IsActive ? spec.Accent : Color.FromArgb(145, spec.TextColor)))
                {
                    if (spec.Indicator == RunningIndicatorStyle.Dot)
                        g.FillEllipse(ib, slot.X + slot.Width * 0.5f - 2f, barY + barH - 6f, 4f, 4f);
                    else if (spec.Indicator == RunningIndicatorStyle.Pill)
                        using (var pp = IslandRenderers.RoundedPath(new RectangleF(slot.X + slot.Width * 0.5f - (app.IsActive ? 8f : 4f), barY + barH - 5f, app.IsActive ? 16f : 8f, 3f), 1.5f))
                            g.FillPath(ib, pp);
                    else if (spec.Indicator == RunningIndicatorStyle.Underline)
                        g.FillRectangle(ib, slot.X + 8f, barY + barH - 3f, slot.Width - 16f, 2.5f);
                }
            }
        }

        private void DrawClock(Graphics g, RectangleF r, TaskbarThemeSpec spec)
        {
            var now = DateTime.Now;
            using (var tb = new SolidBrush(spec.TextColor))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString(now.ToString("HH:mm"), _fontClock, tb, new RectangleF(r.X, r.Y - 6f, r.Width, r.Height), sf);
            using (var db = new SolidBrush(Color.FromArgb(190, spec.TextColor)))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString(now.ToString("ddd dd"), _fontMicro, db, new RectangleF(r.X, r.Y + 9f, r.Width, r.Height), sf);
        }
    }
}
