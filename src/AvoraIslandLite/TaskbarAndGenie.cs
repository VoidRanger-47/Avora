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

    // Authentic macOS Genie Effect Minimize / Restore animator:
    // - Zero DLL injection (out-of-process WinEvent hooks + PrintWindow)
    // - Suppresses competing Windows zoom animation via SPI_SETANIMATION (session-only, always restored)
    // - Pre-allocated tight-bbox 32bpp DIB + per-scanline cosine-funnel warp with bilinear filtering & AA edges
    internal sealed class GenieAnimator
    {
        private const string ClsName = "AvoraGenieWnd";
        private static readonly IntPtr TIMER_GENIE = new IntPtr(9);
        private static readonly IntPtr TIMER_PRECAPTURE = new IntPtr(10);
        private const int MaxCachedSnaps = 4;

        private static int _savedMinAnimate = -1;
        private static bool _minAnimSuppressed;

        private Native.WinEventDelegate _hookDelegate;
        private Native.WndProc _wndProcKeepAlive;
        private IntPtr _hHook;
        private IntPtr _hwndOverlay;
        private bool _running;
        private bool _timerPeriodActive;

        // Pre-allocated animation resources (zero allocations per frame!)
        private int[] _srcBuf;
        private int _srcW, _srcH;
        private int[] _dstBuf;
        private int[] _prevStart, _prevEnd;
        private int _prevMinY = int.MaxValue, _prevMaxY = -1;
        private IntPtr _memDc, _dibBmp, _oldBmp, _dibBits;
        private int _boxX, _boxY, _boxW, _boxH;

        private Rectangle _startRect;
        private Point _targetPt;
        private bool _targetAbove;
        private bool _isRestore;
        private long _qpcFreq, _startQpc;
        private int _durationMs = 500;
        private int _tempDurationOverride;
        private MinimizeAnimMode _mode = MinimizeAnimMode.Genie;
        private Func<IntPtr, Point> _targetLocator;
        private IntPtr _dockHwnd;

        private Action _pendingCallback;
        private bool _callbackFired;
        private float _callbackThreshold = 0.88f;
        private IntPtr _suppressHookHwnd;
        private long _suppressHookUntilQpc;

        private readonly Dictionary<IntPtr, Rectangle> _lastRects = new Dictionary<IntPtr, Rectangle>();
        private readonly Dictionary<IntPtr, Bitmap> _lastSnaps = new Dictionary<IntPtr, Bitmap>();
        private readonly List<IntPtr> _snapOrder = new List<IntPtr>();
        private IntPtr _lastFgSnapped;
        private long _lastHoverSnapQpc;
        private bool _preCaptureActive;

        public static void RestoreSystemMinimizeAnimation()
        {
            if (!_minAnimSuppressed) return;
            try
            {
                var ai = new Native.ANIMATIONINFO();
                ai.cbSize = (uint)Marshal.SizeOf(typeof(Native.ANIMATIONINFO));
                ai.iMinAnimate = _savedMinAnimate >= 0 ? _savedMinAnimate : 1;
                Native.SystemParametersInfoW(Native.SPI_SETANIMATION, (int)ai.cbSize, ref ai, 0);
                _minAnimSuppressed = false;
            }
            catch { }
        }

        private static void ApplySystemMinimizeSuppression(bool suppress)
        {
            try
            {
                if (suppress)
                {
                    if (!_minAnimSuppressed)
                    {
                        var cur = new Native.ANIMATIONINFO();
                        cur.cbSize = (uint)Marshal.SizeOf(typeof(Native.ANIMATIONINFO));
                        if (Native.SystemParametersInfoW(Native.SPI_GETANIMATION, (int)cur.cbSize, ref cur, 0))
                            _savedMinAnimate = cur.iMinAnimate;
                        else
                            _savedMinAnimate = 1;
                        _minAnimSuppressed = true;
                    }
                    var off = new Native.ANIMATIONINFO();
                    off.cbSize = (uint)Marshal.SizeOf(typeof(Native.ANIMATIONINFO));
                    off.iMinAnimate = 0;
                    Native.SystemParametersInfoW(Native.SPI_SETANIMATION, (int)off.cbSize, ref off, 0);
                }
                else
                {
                    RestoreSystemMinimizeAnimation();
                }
            }
            catch { }
        }

        public void SetDockWindow(IntPtr dockHwnd)
        {
            _dockHwnd = dockHwnd;
        }

        public void Start(MinimizeAnimMode mode, int durationMs, Func<IntPtr, Point> targetLocator)
        {
            _mode = mode;
            _durationMs = durationMs;
            _targetLocator = targetLocator;
            Native.QueryPerformanceFrequency(out _qpcFreq);
            EnsureWindow();
            ApplySystemMinimizeSuppression(mode != MinimizeAnimMode.Off);
            SetPreCaptureTimer(mode != MinimizeAnimMode.Off);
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
            ApplySystemMinimizeSuppression(mode != MinimizeAnimMode.Off);
            SetPreCaptureTimer(mode != MinimizeAnimMode.Off);
        }

        private void SetPreCaptureTimer(bool enable)
        {
            if (_hwndOverlay == IntPtr.Zero) return;
            if (enable && !_preCaptureActive)
            {
                Native.SetTimer(_hwndOverlay, TIMER_PRECAPTURE, 250, IntPtr.Zero);
                _preCaptureActive = true;
            }
            else if (!enable && _preCaptureActive)
            {
                Native.KillTimer(_hwndOverlay, TIMER_PRECAPTURE);
                _preCaptureActive = false;
            }
        }

        private static bool IsCapturableAppWindow(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || !Native.IsWindowVisible(hwnd) || Native.IsIconic(hwnd)) return false;
            int ex = Native.GetWindowLongW(hwnd, Native.GWL_EXSTYLE);
            if ((ex & (int)Native.WS_EX_TOOLWINDOW) != 0 && (ex & (int)Native.WS_EX_APPWINDOW) == 0) return false;
            var cls = new StringBuilder(64);
            Native.GetClassNameW(hwnd, cls, 64);
            string c = cls.ToString();
            if (c.StartsWith("Avora") || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd" ||
                c == "Progman" || c == "WorkerW" || c == "Windows.UI.Core.CoreWindow")
                return false;
            return true;
        }

        private void TickPreCapture()
        {
            if (_running || _mode == MinimizeAnimMode.Off) return;
            IntPtr fg = Native.GetForegroundWindow();
            if (!IsCapturableAppWindow(fg)) return;

            Rectangle rc;
            if (!TryGetVisualBounds(fg, out rc)) return;

            bool needSnap = (fg != _lastFgSnapped);
            if (!needSnap)
            {
                // Pre-capture right as the cursor enters the top-right titlebar caption-button zone
                // so clicking '_' ALWAYS animates an up-to-the-millisecond screenshot!
                Native.POINT pt;
                if (Native.GetCursorPos(out pt) &&
                    pt.X >= rc.Right - 220 && pt.X <= rc.Right + 16 &&
                    pt.Y >= rc.Top - 8 && pt.Y <= rc.Top + 64)
                {
                    long now;
                    Native.QueryPerformanceCounter(out now);
                    if (now - _lastHoverSnapQpc >= (_qpcFreq * 450 / 1000))
                    {
                        _lastHoverSnapQpc = now;
                        needSnap = true;
                    }
                }
            }
            if (!needSnap) return;

            // Keep cached snaps at 960px max width so peak RAM stays tiny (<8MB for 4 windows)
            Bitmap snap = CaptureWindow(fg, rc.Left, rc.Top, rc.Width, rc.Height, 960);
            if (snap == null) return;
            CacheSnapshot(fg, snap, rc, false);
            snap.Dispose();
            _lastFgSnapped = fg;
        }

        public void Stop()
        {
            StopActiveAnimation(true);
            SetPreCaptureTimer(false);
            RestoreSystemMinimizeAnimation();
            if (_hHook != IntPtr.Zero) { Native.UnhookWinEvent(_hHook); _hHook = IntPtr.Zero; }
            if (_hwndOverlay != IntPtr.Zero) { Native.DestroyWindow(_hwndOverlay); _hwndOverlay = IntPtr.Zero; }
            FreeDib();
            foreach (var kv in _lastSnaps) if (kv.Value != null) kv.Value.Dispose();
            _lastSnaps.Clear();
            _lastRects.Clear();
            _snapOrder.Clear();
            _lastFgSnapped = IntPtr.Zero;
        }

        public void PreviewDemo()
        {
            var wa = Native.GetTargetWorkArea(false);
            int w = 620, h = 380;
            int x = wa.Left + (wa.Right - wa.Left - w) / 2 - 90;
            int y = wa.Top + (wa.Bottom - wa.Top - h) / 2 - 60;
            var demo = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(demo))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                using (var p = IslandRenderers.RoundedPath(new RectangleF(0, 0, w - 1, h - 1), 18f))
                using (var bg = new LinearGradientBrush(new Rectangle(0, 0, w, h), Color.FromArgb(255, 30, 36, 54), Color.FromArgb(255, 16, 19, 30), LinearGradientMode.Vertical))
                    g.FillPath(bg, p);
                using (var clipP = IslandRenderers.RoundedPath(new RectangleF(0, 0, w - 1, h - 1), 18f))
                {
                    g.SetClip(clipP);
                    using (var bar = new SolidBrush(Color.FromArgb(255, 44, 52, 74)))
                        g.FillRectangle(bar, 0, 0, w, 44);
                    // Crisp horizontal guide lines so the curved cosine funnel warp is unmistakably readable
                    using (var ln = new Pen(Color.FromArgb(36, 255, 255, 255), 1f))
                        for (int gy = 84; gy < h - 24; gy += 36) g.DrawLine(ln, 24, gy, w - 24, gy);
                    using (var card = new SolidBrush(Color.FromArgb(55, 96, 165, 250)))
                    using (var cp = IslandRenderers.RoundedPath(new RectangleF(28, 72, 176, 110), 12f))
                        g.FillPath(card, cp);
                    using (var card2 = new SolidBrush(Color.FromArgb(40, 255, 255, 255)))
                    using (var cp2 = IslandRenderers.RoundedPath(new RectangleF(220, 72, w - 248, 224), 12f))
                        g.FillPath(card2, cp2);
                    g.ResetClip();
                }
                using (var p = IslandRenderers.RoundedPath(new RectangleF(1, 1, w - 3, h - 3), 18f))
                using (var brd = new Pen(Color.FromArgb(180, 152, 198, 255), 2.0f))
                    g.DrawPath(brd, p);
                using (var r = new SolidBrush(Color.FromArgb(255, 255, 95, 87))) g.FillEllipse(r, 18, 16, 12, 12);
                using (var yl = new SolidBrush(Color.FromArgb(255, 254, 188, 46))) g.FillEllipse(yl, 38, 16, 12, 12);
                using (var gn = new SolidBrush(Color.FromArgb(255, 40, 200, 64))) g.FillEllipse(gn, 58, 16, 12, 12);
                using (var f1 = new Font("Segoe UI", 19f, FontStyle.Bold))
                using (var f2 = new Font("Segoe UI", 10.5f, FontStyle.Regular))
                using (var wh = new SolidBrush(Color.White))
                using (var gy = new SolidBrush(Color.FromArgb(215, 192, 206, 228)))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center })
                {
                    g.DrawString("Fluid Funnel Minimize", f1, wh, new RectangleF(228, 134, w - 264, 42), sf);
                    g.DrawString("S-curve cosine funnel\n120Hz anti-aliased warp", f2, gy, new RectangleF(228, 184, w - 264, 48), sf);
                }
            }
            Point tgt = _targetLocator != null ? _targetLocator(IntPtr.Zero) : DefaultTargetForRect(new Rectangle(x, y, w, h));
            _tempDurationOverride = 640;
            PlayAnimation(demo, new Rectangle(x, y, w, h), tgt, false, null, 1f);
            demo.Dispose();
        }

        // Called directly by TaskbarStylerOverlay when clicking an active app icon (zero capture race!)
        public void StartSynchronizedMinimize(IntPtr hwnd, Action doMinimizeNow)
        {
            if (_mode == MinimizeAnimMode.Off || hwnd == IntPtr.Zero)
            {
                if (doMinimizeNow != null) doMinimizeNow();
                return;
            }
            Rectangle rc;
            if (!TryGetVisualBounds(hwnd, out rc))
            {
                if (doMinimizeNow != null) doMinimizeNow();
                return;
            }
            Bitmap snap = CaptureWindow(hwnd, rc.Left, rc.Top, rc.Width, rc.Height, 1080);
            if (snap == null)
            {
                if (doMinimizeNow != null) doMinimizeNow();
                return;
            }
            CacheSnapshot(hwnd, snap, rc, true);
            SuppressHookFor(hwnd, 550);
            if (doMinimizeNow != null) doMinimizeNow();
            Point tgt = _targetLocator != null ? _targetLocator(hwnd) : DefaultTargetForRect(rc);
            PlayAnimation(snap, rc, tgt, false, null, 1f);
            snap.Dispose();
        }

        // Called directly by TaskbarStylerOverlay when clicking a minimized app icon (real window waits for funnel!)
        public bool StartSynchronizedRestore(IntPtr hwnd, Action doRestoreAtEnd)
        {
            if (_mode == MinimizeAnimMode.Off || hwnd == IntPtr.Zero) return false;
            Rectangle dest;
            Bitmap snap;
            if (!_lastRects.TryGetValue(hwnd, out dest) || !_lastSnaps.TryGetValue(hwnd, out snap) || snap == null)
                return false;
            _lastSnaps.Remove(hwnd);
            SuppressHookFor(hwnd, 900);
            Point src = _targetLocator != null ? _targetLocator(hwnd) : DefaultTargetForRect(dest);
            PlayAnimation(snap, dest, src, true, doRestoreAtEnd, 0.88f);
            snap.Dispose();
            return true;
        }

        private void SuppressHookFor(IntPtr hwnd, int ms)
        {
            long now;
            Native.QueryPerformanceCounter(out now);
            _suppressHookHwnd = hwnd;
            _suppressHookUntilQpc = now + (_qpcFreq * ms / 1000);
        }

        private bool IsHookSuppressed(IntPtr hwnd)
        {
            if (hwnd != _suppressHookHwnd) return false;
            long now;
            Native.QueryPerformanceCounter(out now);
            return now <= _suppressHookUntilQpc;
        }

        private void CacheSnapshot(IntPtr hwnd, Bitmap snap, Rectangle rc, bool keepClone)
        {
            Bitmap old;
            if (_lastSnaps.TryGetValue(hwnd, out old) && old != null) old.Dispose();
            _lastSnaps[hwnd] = keepClone ? (Bitmap)snap.Clone() : (Bitmap)snap.Clone();
            _lastRects[hwnd] = rc;
            _snapOrder.Remove(hwnd);
            _snapOrder.Add(hwnd);
            while (_snapOrder.Count > MaxCachedSnaps)
            {
                IntPtr evict = _snapOrder[0];
                _snapOrder.RemoveAt(0);
                Bitmap eb;
                if (_lastSnaps.TryGetValue(evict, out eb) && eb != null) eb.Dispose();
                _lastSnaps.Remove(evict);
                _lastRects.Remove(evict);
            }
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
            _hwndOverlay = Native.CreateWindowExW(
                Native.WS_EX_LAYERED | Native.WS_EX_TOPMOST | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | Native.WS_EX_TRANSPARENT,
                ClsName, "Avora Genie", Native.WS_POPUP,
                0, 0, 16, 16, IntPtr.Zero, IntPtr.Zero, hInst, IntPtr.Zero);
        }

        private static bool TryGetVisualBounds(IntPtr hwnd, out Rectangle rect)
        {
            rect = Rectangle.Empty;
            Native.RECT r;
            if (Native.DwmGetWindowAttribute(hwnd, Native.DWMWA_EXTENDED_FRAME_BOUNDS, out r, Marshal.SizeOf(typeof(Native.RECT))) != 0)
            {
                if (!Native.GetWindowRect(hwnd, out r)) return false;
            }
            int w = r.Right - r.Left, h = r.Bottom - r.Top;
            if (w < 120 || h < 80 || r.Left < -16000 || r.Top < -16000) return false;
            rect = new Rectangle(r.Left, r.Top, w, h);
            return true;
        }

        private void OnWinEvent(IntPtr hHook, uint evType, IntPtr hwnd, int idObj, int idChild, uint thr, uint time)
        {
            if (_mode == MinimizeAnimMode.Off || idObj != 0 || hwnd == IntPtr.Zero || hwnd == _hwndOverlay) return;
            if (IsHookSuppressed(hwnd)) return;
            try
            {
                if (evType == Native.EVENT_SYSTEM_MINIMIZESTART)
                {
                    // Windows 11 fires EVENT_SYSTEM_MINIMIZESTART AFTER marking the window iconic at (-32000,-32000)!
                    // Try live capture first; if already iconic/offscreen, seamlessly use our pre-captured snapshot.
                    Rectangle rc;
                    Bitmap snap = null;
                    bool isFresh = false;
                    if (!Native.IsIconic(hwnd) && TryGetVisualBounds(hwnd, out rc))
                    {
                        snap = CaptureWindow(hwnd, rc.Left, rc.Top, rc.Width, rc.Height, 1080);
                        isFresh = (snap != null);
                    }
                    else
                    {
                        rc = Rectangle.Empty;
                    }

                    if (snap != null)
                    {
                        CacheSnapshot(hwnd, snap, rc, true);
                    }
                    else
                    {
                        Bitmap cached;
                        if (!_lastSnaps.TryGetValue(hwnd, out cached) || cached == null) return;
                        if (!_lastRects.TryGetValue(hwnd, out rc) || rc.Width < 120 || rc.Height < 80)
                        {
                            var wp = new Native.WINDOWPLACEMENT();
                            wp.length = (uint)Marshal.SizeOf(typeof(Native.WINDOWPLACEMENT));
                            if (Native.GetWindowPlacement(hwnd, ref wp))
                            {
                                var nr = wp.rcNormalPosition;
                                rc = new Rectangle(nr.Left, nr.Top, nr.Right - nr.Left, nr.Bottom - nr.Top);
                            }
                            if (rc.Width < 120 || rc.Height < 80) return;
                        }
                        snap = (Bitmap)cached.Clone();
                    }

                    if (snap == null) return;
                    Point tgt = _targetLocator != null ? _targetLocator(hwnd) : DefaultTargetForRect(rc);
                    PlayAnimation(snap, rc, tgt, false, null, 1f);
                    if (isFresh || snap != null) snap.Dispose();
                }
                else if (evType == Native.EVENT_SYSTEM_MINIMIZEEND)
                {
                    Rectangle dest;
                    Bitmap snap;
                    if (!_lastSnaps.TryGetValue(hwnd, out snap) || snap == null) return;
                    if (!TryGetVisualBounds(hwnd, out dest))
                    {
                        if (!_lastRects.TryGetValue(hwnd, out dest)) return;
                    }
                    _lastSnaps.Remove(hwnd);
                    _snapOrder.Remove(hwnd);
                    Point src = _targetLocator != null ? _targetLocator(hwnd) : DefaultTargetForRect(dest);
                    PlayAnimation(snap, dest, src, true, null, 1f);
                    snap.Dispose();
                }
            }
            catch { }
        }

        private static Point DefaultTargetForRect(Rectangle winRect)
        {
            // Center on the monitor containing the window so multi-monitor setups curve accurately!
            var pt = new Native.POINT { X = winRect.Left + winRect.Width / 2, Y = winRect.Top + winRect.Height / 2 };
            IntPtr hMon = Native.MonitorFromPoint(pt, Native.MONITOR_DEFAULTTONEAREST);
            var mi = new Native.MONITORINFO();
            mi.cbSize = (uint)Marshal.SizeOf(typeof(Native.MONITORINFO));
            if (Native.GetMonitorInfoW(hMon, ref mi))
                return new Point((mi.rcMonitor.Left + mi.rcMonitor.Right) / 2, mi.rcMonitor.Bottom - 24);
            var wa = Native.GetTargetWorkArea(false);
            return new Point(wa.Left + (wa.Right - wa.Left) / 2, wa.Bottom - 24);
        }

        private static Bitmap CaptureWindow(IntPtr hwnd, int x, int y, int w, int h, int maxW)
        {
            // Cap snapshot width for razor-sharp visuals + ultra-fast L2-cache scanline warping & tiny RAM
            int cw = Math.Min(w, maxW);
            int ch = Math.Max(1, (int)Math.Round(h * (cw / (double)w)));
            var full = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            bool ok = false;
            using (var g = Graphics.FromImage(full))
            {
                IntPtr hdc = g.GetHdc();
                try { ok = Native.PrintWindow(hwnd, hdc, Native.PW_RENDERFULLCONTENT); }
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

        private void ExtractSourceBuffer(Bitmap snap)
        {
            _srcW = snap.Width;
            _srcH = snap.Height;
            _srcBuf = new int[_srcW * _srcH];
            var bd = snap.LockBits(new Rectangle(0, 0, _srcW, _srcH), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            try
            {
                if (bd.Stride == _srcW * 4)
                    Marshal.Copy(bd.Scan0, _srcBuf, 0, _srcBuf.Length);
                else
                {
                    for (int row = 0; row < _srcH; row++)
                        Marshal.Copy(IntPtr.Add(bd.Scan0, row * bd.Stride), _srcBuf, row * _srcW, _srcW);
                }
            }
            finally { snap.UnlockBits(bd); }

            // Guard against legacy Win32 apps whose PrintWindow writes A=0 across opaque pixels
            int c1 = _srcBuf[(_srcH / 2) * _srcW + (_srcW / 2)];
            int c2 = _srcBuf[(_srcH / 3) * _srcW + (_srcW / 3)];
            int c3 = _srcBuf[(_srcH * 2 / 3) * _srcW + (_srcW * 2 / 3)];
            if (((c1 | c2 | c3) & unchecked((int)0xFF000000)) == 0)
            {
                for (int i = 0; i < _srcBuf.Length; i++)
                    _srcBuf[i] |= unchecked((int)0xFF000000);
            }
        }

        private void EnsureDib(int w, int h)
        {
            if (_dibBmp != IntPtr.Zero && _boxW == w && _boxH == h)
            {
                Array.Clear(_dstBuf, 0, _dstBuf.Length);
                ResetDirty();
                return;
            }
            FreeDib();
            _boxW = Math.Max(16, w);
            _boxH = Math.Max(16, h);
            IntPtr sdc = Native.GetDC(IntPtr.Zero);
            _memDc = Native.CreateCompatibleDC(sdc);
            var bi = new Native.BITMAPINFO();
            bi.bmiHeader.biSize = (uint)Marshal.SizeOf(typeof(Native.BITMAPINFOHEADER));
            bi.bmiHeader.biWidth = _boxW;
            bi.bmiHeader.biHeight = -_boxH;
            bi.bmiHeader.biPlanes = 1;
            bi.bmiHeader.biBitCount = 32;
            bi.bmiHeader.biCompression = Native.BI_RGB;
            _dibBmp = Native.CreateDIBSection(_memDc, ref bi, Native.DIB_RGB_COLORS, out _dibBits, IntPtr.Zero, 0);
            _oldBmp = Native.SelectObject(_memDc, _dibBmp);
            Native.ReleaseDC(IntPtr.Zero, sdc);
            _dstBuf = new int[_boxW * _boxH];
            _prevStart = new int[_boxH];
            _prevEnd = new int[_boxH];
            ResetDirty();
        }

        private void ResetDirty()
        {
            _prevMinY = int.MaxValue;
            _prevMaxY = -1;
            if (_prevStart != null)
            {
                for (int y = 0; y < _boxH; y++) { _prevStart[y] = _boxW; _prevEnd[y] = -1; }
            }
        }

        private void FreeDib()
        {
            if (_oldBmp != IntPtr.Zero && _memDc != IntPtr.Zero) Native.SelectObject(_memDc, _oldBmp);
            if (_dibBmp != IntPtr.Zero) Native.DeleteObject(_dibBmp);
            if (_memDc != IntPtr.Zero) Native.DeleteDC(_memDc);
            _oldBmp = IntPtr.Zero; _dibBmp = IntPtr.Zero; _memDc = IntPtr.Zero; _dibBits = IntPtr.Zero;
            _dstBuf = null; _prevStart = null; _prevEnd = null;
            _boxW = 0; _boxH = 0;
        }

        private void PlayAnimation(Bitmap snap, Rectangle winRect, Point targetPt, bool isRestore, Action endCallback, float cbThreshold)
        {
            StopActiveAnimation(true);
            EnsureWindow();
            ExtractSourceBuffer(snap);

            _startRect = winRect;
            _targetPt = targetPt;
            _targetAbove = targetPt.Y < (winRect.Top + winRect.Height * 0.5f);
            _isRestore = isRestore;
            _pendingCallback = endCallback;
            _callbackFired = false;
            _callbackThreshold = cbThreshold;

            const int pad = 16;
            int minX = Math.Min(winRect.Left, targetPt.X - 48) - pad;
            int minY = Math.Min(winRect.Top, targetPt.Y - 12) - pad;
            int maxX = Math.Max(winRect.Right, targetPt.X + 48) + pad;
            int maxY = Math.Max(winRect.Bottom, targetPt.Y + 12) + pad;
            _boxX = minX;
            _boxY = minY;
            EnsureDib(Math.Min(3840, maxX - minX), Math.Min(2160, maxY - minY));

            _running = true;
            Native.QueryPerformanceCounter(out _startQpc);
            if (!_timerPeriodActive) { Native.timeBeginPeriod(1); _timerPeriodActive = true; }
            Native.ShowWindow(_hwndOverlay, Native.SW_SHOWNOACTIVATE);
            // Place funnel immediately BEHIND the styled dock so it tucks cleanly inside the icon!
            IntPtr zAfter = (_dockHwnd != IntPtr.Zero && Native.IsWindowVisible(_dockHwnd)) ? _dockHwnd : Native.HWND_TOPMOST;
            Native.SetWindowPos(_hwndOverlay, zAfter, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
            Native.SetTimer(_hwndOverlay, TIMER_GENIE, 8, IntPtr.Zero);
            RenderFrame(0.0f);
        }

        private void StopActiveAnimation(bool firePending)
        {
            if (_running && _hwndOverlay != IntPtr.Zero) Native.KillTimer(_hwndOverlay, TIMER_GENIE);
            _running = false;
            _tempDurationOverride = 0;
            if (_timerPeriodActive) { Native.timeEndPeriod(1); _timerPeriodActive = false; }
            if (firePending && _pendingCallback != null && !_callbackFired)
            {
                _callbackFired = true;
                var cb = _pendingCallback;
                _pendingCallback = null;
                try { cb(); } catch { }
            }
            else
            {
                _pendingCallback = null;
            }
        }

        private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            if (msg == Native.WM_TIMER && wParam == TIMER_PRECAPTURE)
            {
                try { TickPreCapture(); } catch { }
                return IntPtr.Zero;
            }
            if (msg == Native.WM_TIMER && wParam == TIMER_GENIE && _running)
            {
                long now;
                Native.QueryPerformanceCounter(out now);
                double ms = (now - _startQpc) * 1000.0 / Math.Max(1, _qpcFreq);
                int dur = _tempDurationOverride > 0 ? _tempDurationOverride : _durationMs;
                float rawT = (float)Math.Min(1.0, ms / Math.Max(140, dur));
                RenderFrame(rawT);

                if (_pendingCallback != null && !_callbackFired && rawT >= _callbackThreshold)
                {
                    _callbackFired = true;
                    var cb = _pendingCallback;
                    _pendingCallback = null;
                    try { cb(); } catch { }
                }

                if (rawT >= 1f)
                {
                    StopActiveAnimation(true);
                    Native.ShowWindow(hWnd, Native.SW_HIDE);
                    FreeDib();
                    _srcBuf = null;
                    Native.TrimMemory();
                }
                return IntPtr.Zero;
            }
            return Native.DefWindowProcW(hWnd, msg, wParam, lParam);
        }

        private void RenderFrame(float rawT)
        {
            if (_hwndOverlay == IntPtr.Zero || _srcBuf == null || _dstBuf == null || _dibBits == IntPtr.Zero) return;

            // Clear ONLY previously touched scanline spans (<0.05ms!)
            int clearTop = _prevMinY;
            int clearBot = _prevMaxY;
            if (clearTop <= clearBot)
            {
                for (int y = clearTop; y <= clearBot; y++)
                {
                    int xs = _prevStart[y];
                    int xe = _prevEnd[y];
                    if (xe >= xs) Array.Clear(_dstBuf, y * _boxW + xs, xe - xs + 1);
                    _prevStart[y] = _boxW;
                    _prevEnd[y] = -1;
                }
            }

            float effT = _isRestore ? (1f - rawT) : rawT;
            float winL = _startRect.Left - _boxX;
            float winR = _startRect.Right - _boxX;
            float winT = _startRect.Top - _boxY;
            float winB = _startRect.Bottom - _boxY;
            float winW = Math.Max(1f, winR - winL);
            float tx = _targetPt.X - _boxX;
            float ty = _targetPt.Y - _boxY;
            float neckHalf = 19f;
            float iconL = tx - neckHalf;
            float iconR = tx + neckHalf;

            // Stay crisp & solid until the final 12% as the window tucks behind the dock icon lip!
            float alphaMul = effT > 0.88f ? Math.Max(0.45f, 1f - (effT - 0.88f) / 0.12f * 0.55f) : 1f;

            float yTop, yBot;
            bool genie = (_mode != MinimizeAnimMode.Scale);
            float formT = 1f;
            float funnelStart = _targetAbove ? winB : winT;
            float funnelSpan = _targetAbove ? Math.Max(20f, winB - ty) : Math.Max(20f, ty - winT);

            if (!genie)
            {
                float p = EaseInOutCubic(effT);
                float s = 1f - p * 0.90f;
                float cw = winW * s;
                float ch = (winB - winT) * s;
                float cx = Lerp((winL + winR) * 0.5f, tx, p);
                float cy = Lerp((winT + winB) * 0.5f, ty, p);
                yTop = cy - ch * 0.5f;
                yBot = cy + ch * 0.5f;
                winL = cx - cw * 0.5f;
                winR = cx + cw * 0.5f;
                formT = 0f;
            }
            else
            {
                // Iconic two-stage macOS Genie curve:
                // 1) Horizontal edges curl smoothly into a cosine lamp funnel (0..38%)
                // 2) Dock-facing edge pulls down rapidly to the icon (0..44%) while trailing edge slides into the spout (14..100%)
                formT = SmoothStep(Clamp01(effT / 0.38f));
                float pullT = EaseOutCubic(Clamp01(effT / 0.44f));
                float tailRaw = Clamp01((effT - 0.14f) / 0.86f);
                float slideT = 0.65f * EaseInQuad(tailRaw) + 0.35f * EaseInOutCubic(tailRaw);
                if (_targetAbove)
                {
                    yTop = Lerp(winT, ty, pullT);
                    yBot = Lerp(winB, ty + 2f, slideT);
                }
                else
                {
                    yTop = Lerp(winT, ty - 2f, slideT);
                    yBot = Lerp(winB, ty, pullT);
                }
            }

            float spanH = Math.Max(1f, yBot - yTop);
            int iy0 = Math.Max(0, (int)Math.Ceiling(yTop));
            int iy1 = Math.Min(_boxH - 1, (int)Math.Floor(yBot));
            int curMinY = int.MaxValue, curMaxY = -1;
            int srcMaxX = _srcW - 1;
            int srcMaxY = _srcH - 1;
            int aScale = (int)(alphaMul * 256f + 0.5f);

            for (int y = iy0; y <= iy1; y++)
            {
                float xL = winL, xR = winR;
                float vRow = (y - yTop) / spanH;
                if (vRow < 0f) vRow = 0f; else if (vRow > 1f) vRow = 1f;
                if (genie && formT > 0.0005f)
                {
                    float u = _targetAbove ? Clamp01((funnelStart - y) / funnelSpan) : Clamp01((y - funnelStart) / funnelSpan);
                    float uSpout = Clamp01(u / 0.92f);
                    // Blend screen-space funnel with row-space v so the iconic Aladdin's lamp S-curve
                    // bell waist stays visibly curved from start through late suction (never a flat V-cone!).
                    float sParam = Clamp01((0.55f * uSpout + 0.45f * vRow) / 0.96f);
                    float sBell = (float)Math.Pow(sParam, 1.15);
                    float curve = 0.5f * (1f - (float)Math.Cos(sBell * Math.PI));
                    float fL = winL + (iconL - winL) * curve;
                    float fR = winR + (iconR - winR) * curve;
                    xL = winL + (fL - winL) * formT;
                    xR = winR + (fR - winR) * formT;
                }

                float rowW = xR - xL;
                if (rowW < 1f) continue;

                int ixL = (int)Math.Floor(xL);
                int ixR = (int)Math.Ceiling(xR);
                if (ixL < 0) ixL = 0;
                if (ixR >= _boxW) ixR = _boxW - 1;
                if (ixR < ixL) continue;

                int sy = (int)(vRow * srcMaxY + 0.5f);
                if (sy > srcMaxY) sy = srcMaxY;
                int srcRowOff = sy * _srcW;
                int dstRowOff = y * _boxW;

                float invRowW = srcMaxX / rowW;
                // Gentle volumetric edge darkening only inside the pinched neck (max ~10% at edges)
                float pinchAmt = genie ? Clamp01((1f - rowW / winW) * 1.15f) : 0f;
                float shadeGain = 1f - pinchAmt * 0.11f;

                int xEnd = ixR;
                for (int x = ixL; x <= xEnd; x++)
                {
                    float fx = (x - xL) * invRowW;
                    int sx0 = (int)fx;
                    if (sx0 < 0) sx0 = 0;
                    else if (sx0 >= srcMaxX) sx0 = srcMaxX;
                    int sx1 = sx0 < srcMaxX ? sx0 + 1 : sx0;
                    int t8 = (int)((fx - sx0) * 256f);
                    if (t8 < 0) t8 = 0; else if (t8 > 256) t8 = 256;
                    int it8 = 256 - t8;

                    int p0 = _srcBuf[srcRowOff + sx0];
                    int p1 = _srcBuf[srcRowOff + sx1];

                    int a = ((p0 >> 24) & 0xFF) * it8 + ((p1 >> 24) & 0xFF) * t8;
                    int r = ((p0 >> 16) & 0xFF) * it8 + ((p1 >> 16) & 0xFF) * t8;
                    int g = ((p0 >> 8) & 0xFF) * it8 + ((p1 >> 8) & 0xFF) * t8;
                    int b = (p0 & 0xFF) * it8 + (p1 & 0xFF) * t8;
                    a >>= 8; r >>= 8; g >>= 8; b >>= 8;

                    // Sub-pixel edge anti-aliasing for silky razor-sharp curved funnel borders!
                    int cov = aScale;
                    if (x == ixL) { float c = 1f - (xL - ixL); if (c < 0f) c = 0f; else if (c > 1f) c = 1f; cov = (int)(cov * c); }
                    if (x == ixR) { float c = xR - (ixR - 1); if (c < 0f) c = 0f; else if (c > 1f) c = 1f; cov = (int)(cov * c); }

                    if (pinchAmt > 0.05f)
                    {
                        float nx = (x - xL) / rowW;
                        float edgeDist = nx < 0.5f ? (0.5f - nx) * 2f : (nx - 0.5f) * 2f;
                        int sh = (int)((1f - (1f - shadeGain) * edgeDist * edgeDist) * 256f);
                        r = (r * sh) >> 8;
                        g = (g * sh) >> 8;
                        b = (b * sh) >> 8;
                    }

                    if (cov < 256)
                    {
                        a = (a * cov) >> 8;
                        r = (r * cov) >> 8;
                        g = (g * cov) >> 8;
                        b = (b * cov) >> 8;
                    }

                    _dstBuf[dstRowOff + x] = (a << 24) | (r << 16) | (g << 8) | b;
                }

                _prevStart[y] = ixL;
                _prevEnd[y] = xEnd;
                if (y < curMinY) curMinY = y;
                if (y > curMaxY) curMaxY = y;
            }

            _prevMinY = curMinY;
            _prevMaxY = curMaxY;

            // Upload only the dirty vertical band into the persistent DIB section
            int dirtyTop = Math.Min(clearTop, curMinY);
            int dirtyBot = Math.Max(clearBot, curMaxY);
            if (dirtyTop <= dirtyBot)
            {
                if (dirtyTop < 0) dirtyTop = 0;
                if (dirtyBot >= _boxH) dirtyBot = _boxH - 1;
                int offset = dirtyTop * _boxW;
                int count = (dirtyBot - dirtyTop + 1) * _boxW;
                Marshal.Copy(_dstBuf, offset, IntPtr.Add(_dibBits, offset * 4), count);
            }

            IntPtr sdc = Native.GetDC(IntPtr.Zero);
            var dst = new Native.POINT { X = _boxX, Y = _boxY };
            var sz = new Native.SIZE { cx = _boxW, cy = _boxH };
            var src = new Native.POINT { X = 0, Y = 0 };
            var bl = new Native.BLENDFUNCTION { BlendOp = Native.AC_SRC_OVER, SourceConstantAlpha = 255, AlphaFormat = Native.AC_SRC_ALPHA };
            Native.UpdateLayeredWindow(_hwndOverlay, sdc, ref dst, ref sz, _memDc, ref src, 0, ref bl, Native.ULW_ALPHA);
            Native.ReleaseDC(IntPtr.Zero, sdc);
        }

        private static float Clamp01(float v) { return v < 0f ? 0f : (v > 1f ? 1f : v); }
        private static float Lerp(float a, float b, float t) { return a + (b - a) * t; }
        private static float SmoothStep(float t) { return t * t * (3f - 2f * t); }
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
                    // Demo / fallback targets the middle app icon rather than the clock!
                    if (_apps.Count > 0)
                    {
                        var mid = _apps[_apps.Count / 2];
                        return new Point(tr.Left + (int)(mid.SlotRect.X + mid.SlotRect.Width * 0.5f),
                                         tr.Top + (int)(mid.SlotRect.Y + mid.SlotRect.Height * 0.5f));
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
                if (_genie != null) _genie.SetDockWindow(_hwnd);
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
                                if (Native.IsIconic(target))
                                {
                                    bool animated = _genie != null && _genie.StartSynchronizedRestore(target, delegate
                                    {
                                        Native.ShowWindowAsync(target, Native.SW_RESTORE);
                                        Native.SetForegroundWindow(target);
                                        RefreshApps(); Render();
                                    });
                                    if (!animated)
                                    {
                                        Native.ShowWindowAsync(target, Native.SW_RESTORE);
                                        Native.SetForegroundWindow(target);
                                        RefreshApps(); Render();
                                    }
                                }
                                else if (target == Native.GetForegroundWindow())
                                {
                                    if (_genie != null)
                                        _genie.StartSynchronizedMinimize(target, delegate { Native.ShowWindowAsync(target, Native.SW_MINIMIZE); });
                                    else
                                        Native.ShowWindowAsync(target, Native.SW_MINIMIZE);
                                    RefreshApps(); Render();
                                }
                                else
                                {
                                    Native.SetForegroundWindow(target);
                                    RefreshApps(); Render();
                                }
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
