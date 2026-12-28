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
using System.Threading.Tasks;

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
        public bool MinecraftHotbarStyle;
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
                    Accent = A(255, 0x86C5FF), TextColor = A(255, 0xF8FAFC), Indicator = RunningIndicatorStyle.Pill },
                new TaskbarThemeSpec { Id = TaskbarThemeId.Minecraft, Name = "Minecraft", ShortNote = "Blocky hotbar + XP",
                    FullWidth = false, MinecraftHotbarStyle = true, Radius = 0f, FloatMargin = 8f, BorderW = 2.0f,
                    BarTop = A(248, 0x2F322D), BarBot = A(252, 0x1E201C), ItemBg = A(255, 0x4E514A), Border = A(255, 0x0B0C0A),
                    Accent = A(255, 0x7EE856), TextColor = A(255, 0xF4F6EE), Indicator = RunningIndicatorStyle.Underline }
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
    // - Zero DLL injection (out-of-process WinEvent hooks + PrintWindow + pre-minimize capture)
    // - Suppresses competing Windows zoom animation via SPI_SETANIMATION (session-only, always restored)
    // - DwmFlush() hardware V-Sync loop (locks to 60/120/144/240/340Hz+ with zero WM_TIMER jitter!)
    // - Pre-computed cosine LUT + 16.16 fixed-point DDA + full 2D bilinear sampling + AA curved edges
    // - UpdateLayeredWindowIndirect dirty-rect upload (<0.6ms) + cached raw int[] snapshots (zero frame-0 stall)
    internal sealed class GenieAnimator
    {
        private sealed class CachedWinSnap
        {
            public int[] Pixels;
            public int W;
            public int H;
            public Rectangle Rect;
            public long CapturedQpc;
            public bool IsStale;
            public bool IsProvisional; // Low-detail launch shell (e.g. WinUI/Electron before child UI paints)
        }

        private const string ClsName = "AvoraGenieWnd";
        private static readonly IntPtr TIMER_PRECAPTURE = new IntPtr(10);
        private const int MaxCachedSnaps = 16;

        private struct HiddenAlphaState
        {
            public int OrigEx;
            public bool WasLayered;
            public uint OrigKey;
            public byte OrigAlpha;
            public uint OrigFlags;
        }

        private static readonly float[] CurveLut = BuildCurveLut();
        private static int _savedMinAnimate = -1;
        private static bool _minAnimSuppressed;
        private static readonly HashSet<IntPtr> _dwmSuppressedWindows = new HashSet<IntPtr>();
        private static readonly Dictionary<IntPtr, HiddenAlphaState> _hiddenAlphaWindows = new Dictionary<IntPtr, HiddenAlphaState>();
        private static readonly object _dwmLock = new object();

        private static float[] BuildCurveLut()
        {
            var lut = new float[257];
            for (int i = 0; i <= 256; i++)
            {
                double s = i / 256.0;
                double bell = Math.Pow(s, 1.15);
                lut[i] = (float)(0.5 * (1.0 - Math.Cos(bell * Math.PI)));
            }
            return lut;
        }

        private Native.WinEventDelegate _hookDelegate;
        private Native.WinEventDelegate _fgHookDelegate;
        private Native.WinEventDelegate _locHookDelegate;
        private Native.WndProc _wndProcKeepAlive;
        private IntPtr _hHook;
        private IntPtr _hFgHook;
        private IntPtr _hLocHook;
        private IntPtr _hwndOverlay;
        private bool _running;
        private bool _inLoop;
        private bool _restartRequested;
        private bool _stopRequested;
        private bool _timerPeriodActive;

        // Pre-allocated animation resources (zero allocations per frame!)
        private int[] _srcBuf;
        private int _srcW, _srcH;
        private int[] _prevStart, _prevEnd;
        private readonly int[] _bandMinX = new int[8];
        private readonly int[] _bandMaxX = new int[8];
        private int _prevMinY = int.MaxValue, _prevMaxY = -1;
        private int _prevDirtyL = int.MaxValue, _prevDirtyT = int.MaxValue, _prevDirtyR = -1, _prevDirtyB = -1;
        private IntPtr _memDc, _dibBmp, _oldBmp, _dibBits;
        private int _boxX, _boxY, _boxW, _boxH;

        // Pinned parameter buffers for zero-alloc UpdateLayeredWindowIndirect calls
        private Native.POINT[] _ulwDst = new Native.POINT[1];
        private Native.POINT[] _ulwSrc = new Native.POINT[1];
        private Native.SIZE[] _ulwSize = new Native.SIZE[1];
        private Native.BLENDFUNCTION[] _ulwBlend = new Native.BLENDFUNCTION[1];
        private Native.RECT[] _ulwDirty = new Native.RECT[1];
        private GCHandle _ghDst, _ghSrc, _ghSize, _ghBlend, _ghDirty;
        private bool _pinnedReady;

        private Rectangle _startRect;
        private Rectangle _endRect;
        private Point _targetPt;
        private bool _targetAbove;
        private bool _isRestore;
        private bool _isZoomMorph;
        private long _qpcFreq, _startQpc;
        private int _durationMs = 500;
        private int _tempDurationOverride;
        private MinimizeAnimMode _mode = MinimizeAnimMode.Genie;
        private Func<IntPtr, Point> _targetLocator;
        private IntPtr _dockHwnd;

        private Action _pendingCallback;
        private bool _callbackFired;
        private float _callbackThreshold = 0.88f;
        private readonly Dictionary<IntPtr, long> _suppressMinUntil = new Dictionary<IntPtr, long>();
        private readonly Dictionary<IntPtr, long> _suppressResUntil = new Dictionary<IntPtr, long>();
        private readonly Dictionary<IntPtr, long> _suppressLocUntil = new Dictionary<IntPtr, long>();

        private readonly Dictionary<IntPtr, CachedWinSnap> _snaps = new Dictionary<IntPtr, CachedWinSnap>();
        private readonly List<IntPtr> _snapOrder = new List<IntPtr>();
        private readonly Dictionary<IntPtr, bool> _zoomState = new Dictionary<IntPtr, bool>();
        private readonly Dictionary<IntPtr, Rectangle> _lastBounds = new Dictionary<IntPtr, Rectangle>();
        private readonly Dictionary<IntPtr, Rectangle> _normalRects = new Dictionary<IntPtr, Rectangle>();
        private readonly List<IntPtr> _bgCandidates = new List<IntPtr>();
        private int _bgCursor;
        private IntPtr _lastFgSnapped;
        private long _lastHoverSnapQpc;
        private long _lastBgSnapQpc;
        private long _lastBgEnumQpc;
        private bool _preCaptureActive;

        // Next pending restart payload (avoids recursive message-pump calls if minimizing rapidly!)
        private int[] _nextSrc;
        private int _nextSrcW, _nextSrcH;
        private Rectangle _nextWinRect;
        private Rectangle _nextEndRect;
        private Point _nextTargetPt;
        private bool _nextIsRestore;
        private bool _nextIsZoomMorph;
        private int _nextDurOverride;
        private Action _nextCallback;
        private float _nextCbThreshold;

        public static void RestoreSystemMinimizeAnimation()
        {
            RestoreAllHiddenAlphaWindows();
            RestoreAllDwmTransitions();
            if (!_minAnimSuppressed) return;
            try
            {
                var ai = new Native.ANIMATIONINFO();
                ai.cbSize = (uint)Marshal.SizeOf(typeof(Native.ANIMATIONINFO));
                ai.iMinAnimate = _savedMinAnimate >= 0 ? _savedMinAnimate : 1;
                Native.SystemParametersInfoW(Native.SPI_SETANIMATION, (int)ai.cbSize, ref ai, Native.SPIF_SENDCHANGE);
                _minAnimSuppressed = false;
            }
            catch { }
        }

        private static void SuppressWindowDwmTransition(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || !Native.IsWindow(hwnd)) return;
            try
            {
                lock (_dwmLock)
                {
                    if (_dwmSuppressedWindows.Contains(hwnd)) return;
                    _dwmSuppressedWindows.Add(hwnd);
                }
                int disable = 1;
                Native.DwmSetWindowAttribute(hwnd, Native.DWMWA_TRANSITIONS_FORCEDISABLED, ref disable, 4);
            }
            catch { }
        }

        private static void HideWindowFully(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || !Native.IsWindow(hwnd) || Native.IsOwnProcessWindow(hwnd)) return;
            try
            {
                int origEx = Native.GetWindowLongW(hwnd, Native.GWL_EXSTYLE);
                bool wasLayered = (origEx & (int)Native.WS_EX_LAYERED) != 0;
                uint origKey = 0, origFlags = Native.LWA_ALPHA;
                byte origAlpha = 255;
                if (wasLayered)
                {
                    // Only mutate already-layered windows that use LWA_ALPHA (never per-pixel UpdateLayeredWindow!)
                    if (!Native.GetLayeredWindowAttributes(hwnd, out origKey, out origAlpha, out origFlags) ||
                        (origFlags & Native.LWA_ALPHA) == 0)
                        return;
                }
                lock (_dwmLock)
                {
                    if (!_hiddenAlphaWindows.ContainsKey(hwnd))
                    {
                        _hiddenAlphaWindows[hwnd] = new HiddenAlphaState
                        {
                            OrigEx = origEx,
                            WasLayered = wasLayered,
                            OrigKey = origKey,
                            OrigAlpha = origAlpha,
                            OrigFlags = origFlags
                        };
                    }
                }
                if (!wasLayered)
                    Native.SetWindowLongW(hwnd, Native.GWL_EXSTYLE, origEx | (int)Native.WS_EX_LAYERED);
                Native.SetLayeredWindowAttributes(hwnd, 0, 0, Native.LWA_ALPHA);
            }
            catch { }
        }

        private static void RestoreWindowFully(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            HiddenAlphaState st;
            bool found;
            lock (_dwmLock)
            {
                found = _hiddenAlphaWindows.TryGetValue(hwnd, out st);
                if (found) _hiddenAlphaWindows.Remove(hwnd);
            }
            if (!found) return;
            try
            {
                if (Native.IsWindow(hwnd))
                {
                    if (st.WasLayered)
                        Native.SetLayeredWindowAttributes(hwnd, st.OrigKey, st.OrigAlpha, st.OrigFlags);
                    else
                    {
                        Native.SetLayeredWindowAttributes(hwnd, 0, 255, Native.LWA_ALPHA);
                        Native.SetWindowLongW(hwnd, Native.GWL_EXSTYLE, st.OrigEx);
                    }
                }
            }
            catch { }
        }

        private static void RestoreAllHiddenAlphaWindows()
        {
            KeyValuePair<IntPtr, HiddenAlphaState>[] items;
            lock (_dwmLock)
            {
                if (_hiddenAlphaWindows.Count == 0) return;
                items = new KeyValuePair<IntPtr, HiddenAlphaState>[_hiddenAlphaWindows.Count];
                int i = 0;
                foreach (var kv in _hiddenAlphaWindows) items[i++] = kv;
                _hiddenAlphaWindows.Clear();
            }
            for (int i = 0; i < items.Length; i++)
            {
                try
                {
                    IntPtr h = items[i].Key;
                    HiddenAlphaState st = items[i].Value;
                    if (Native.IsWindow(h))
                    {
                        if (st.WasLayered)
                            Native.SetLayeredWindowAttributes(h, st.OrigKey, st.OrigAlpha, st.OrigFlags);
                        else
                        {
                            Native.SetLayeredWindowAttributes(h, 0, 255, Native.LWA_ALPHA);
                            Native.SetWindowLongW(h, Native.GWL_EXSTYLE, st.OrigEx);
                        }
                    }
                }
                catch { }
            }
        }

        private static void RestoreAllDwmTransitions()
        {
            IntPtr[] list;
            lock (_dwmLock)
            {
                if (_dwmSuppressedWindows.Count == 0) return;
                list = new IntPtr[_dwmSuppressedWindows.Count];
                _dwmSuppressedWindows.CopyTo(list);
                _dwmSuppressedWindows.Clear();
            }
            int enable = 0;
            for (int i = 0; i < list.Length; i++)
            {
                try
                {
                    if (Native.IsWindow(list[i]))
                        Native.DwmSetWindowAttribute(list[i], Native.DWMWA_TRANSITIONS_FORCEDISABLED, ref enable, 4);
                }
                catch { }
            }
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
                    Native.SystemParametersInfoW(Native.SPI_SETANIMATION, (int)off.cbSize, ref off, Native.SPIF_SENDCHANGE);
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

        private static void SuppressAllOpenWindows()
        {
            try
            {
                Native.EnumWindows(delegate (IntPtr h, IntPtr l)
                {
                    if (IsCapturableAppWindow(h))
                        SuppressWindowDwmTransition(h);
                    return true;
                }, IntPtr.Zero);
            }
            catch { }
        }

        private void OnForegroundEvent(IntPtr hHook, uint evType, IntPtr hwnd, int idObj, int idChild, uint thr, uint time)
        {
            if (_mode == MinimizeAnimMode.Off || idObj != 0 || hwnd == IntPtr.Zero || hwnd == _hwndOverlay) return;
            if (!IsCapturableAppWindow(hwnd)) return;
            SuppressWindowDwmTransition(hwnd);
            RecordWindowState(hwnd);
            if (!_running && !_inLoop && !HasFreshSnap(hwnd, 1500))
                TrySnapWindow(hwnd, 960, true);
        }

        private void OnLocationChangeEvent(IntPtr hHook, uint evType, IntPtr hwnd, int idObj, int idChild, uint thr, uint time)
        {
            if (_mode == MinimizeAnimMode.Off || idObj != 0 || idChild != 0 || hwnd == IntPtr.Zero || hwnd == _hwndOverlay) return;
            if (_running || _inLoop) return;
            if (IsEventSuppressed(_suppressLocUntil, hwnd)) return;

            bool prevZoom;
            if (_zoomState.TryGetValue(hwnd, out prevZoom))
            {
                if (Native.IsIconic(hwnd)) return;
                bool zNow = Native.IsZoomed(hwnd);
                if (zNow == prevZoom)
                {
                    Rectangle curRc;
                    if (TryGetVisualBounds(hwnd, out curRc))
                    {
                        _lastBounds[hwnd] = curRc;
                        if (!zNow) _normalRects[hwnd] = curRc;
                    }
                    return;
                }

                // Hide real window FIRST (<0.1ms) before any extra bounds/DWM queries so
                // the resized app background never flashes before the morph starts!
                HideWindowFully(hwnd);
                PlayZoomMorph(hwnd, zNow);
                return;
            }

            if (Native.IsIconic(hwnd) || !IsCapturableAppWindow(hwnd)) return;
            bool nowZoom = Native.IsZoomed(hwnd);
            Rectangle newRect;
            if (!TryGetVisualBounds(hwnd, out newRect)) return;
            _zoomState[hwnd] = nowZoom;
            _lastBounds[hwnd] = newRect;
            if (!nowZoom) _normalRects[hwnd] = newRect;
        }

        private void PlayZoomMorph(IntPtr hwnd, bool nowZoom)
        {
            try
            {
                Rectangle newRect;
                if (!TryGetVisualBounds(hwnd, out newRect))
                {
                    RestoreWindowFully(hwnd);
                    return;
                }

                Rectangle oldRect;
                if (!_lastBounds.TryGetValue(hwnd, out oldRect) ||
                    (Math.Abs(oldRect.Width - newRect.Width) <= 40 && Math.Abs(oldRect.Height - newRect.Height) <= 40))
                {
                    if (nowZoom)
                    {
                        if (!_normalRects.TryGetValue(hwnd, out oldRect))
                        {
                            var wp = new Native.WINDOWPLACEMENT();
                            wp.length = (uint)Marshal.SizeOf(typeof(Native.WINDOWPLACEMENT));
                            if (Native.GetWindowPlacement(hwnd, ref wp))
                            {
                                var nr = wp.rcNormalPosition;
                                oldRect = new Rectangle(nr.Left, nr.Top, nr.Right - nr.Left, nr.Bottom - nr.Top);
                            }
                        }
                    }
                }

                _zoomState[hwnd] = nowZoom;
                _lastBounds[hwnd] = newRect;
                if (!nowZoom) _normalRects[hwnd] = newRect;

                if (oldRect.Width < 120 || oldRect.Height < 80 ||
                    (Math.Abs(oldRect.Width - newRect.Width) <= 40 && Math.Abs(oldRect.Height - newRect.Height) <= 40))
                {
                    RestoreWindowFully(hwnd);
                    return;
                }

                SuppressWindowDwmTransition(hwnd);
                SuppressEvent(_suppressLocUntil, hwnd, 450);

                // Prefer a crisp, rich pre-transition cached snapshot at 0ms — eliminates both
                // the ~100ms DwmFlush+PrintWindow disappear gap AND capturing an unpainted app bg!
                int sw = 0, sh = 0;
                int[] px = null;
                CachedWinSnap cached;
                bool hasRichCached = _snaps.TryGetValue(hwnd, out cached) && cached != null && cached.Pixels != null &&
                    !cached.IsProvisional && HasValidInteriorPixels(cached.Pixels, cached.W, cached.H);
                if (hasRichCached)
                {
                    px = cached.Pixels;
                    sw = cached.W;
                    sh = cached.H;
                    cached.IsStale = true; // Refresh post-morph snapshot on next TickPreCapture!
                }
                else
                {
                    // Avoid stalling or morphing a half-painted shell frame when no rich snapshot exists
                    px = CaptureWindowPixels(hwnd, newRect.Left, newRect.Top, newRect.Width, newRect.Height, 1080, false, out sw, out sh);
                    if (px != null && !IsLowDetailShellFrame(px, sw, sh))
                        CachePixels(hwnd, px, sw, sh, newRect);
                    else
                        px = null;
                }

                if (px == null)
                {
                    RestoreWindowFully(hwnd);
                    return;
                }

                IntPtr morphHwnd = hwnd;
                Point centerPt = new Point(newRect.Left + newRect.Width / 2, newRect.Top + newRect.Height / 2);
                QueueOrPlay(
                    px, sw, sh, oldRect, newRect, centerPt, false, true, 220,
                    delegate { RestoreWindowFully(morphHwnd); }, 0.92f, null);
            }
            catch
            {
                RestoreWindowFully(hwnd);
            }
        }

        public void Start(MinimizeAnimMode mode, int durationMs, Func<IntPtr, Point> targetLocator)
        {
            _mode = mode;
            _durationMs = durationMs;
            _targetLocator = targetLocator;
            Native.QueryPerformanceFrequency(out _qpcFreq);
            EnsureWindow();
            ApplySystemMinimizeSuppression(mode != MinimizeAnimMode.Off);
            if (mode != MinimizeAnimMode.Off)
            {
                SuppressAllOpenWindows();
                WarmInitialSnapshots();
                int warmBands = Math.Min(8, Math.Max(2, Environment.ProcessorCount));
                Parallel.For(0, warmBands, delegate (int _) { });
            }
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
            if (_hFgHook == IntPtr.Zero)
            {
                _fgHookDelegate = OnForegroundEvent;
                _hFgHook = Native.SetWinEventHook(
                    Native.EVENT_SYSTEM_FOREGROUND,
                    Native.EVENT_SYSTEM_FOREGROUND,
                    IntPtr.Zero,
                    _fgHookDelegate,
                    0, 0,
                    Native.WINEVENT_OUTOFCONTEXT | Native.WINEVENT_SKIPOWNPROCESS);
            }
            if (_hLocHook == IntPtr.Zero)
            {
                _locHookDelegate = OnLocationChangeEvent;
                _hLocHook = Native.SetWinEventHook(
                    Native.EVENT_OBJECT_LOCATIONCHANGE,
                    Native.EVENT_OBJECT_LOCATIONCHANGE,
                    IntPtr.Zero,
                    _locHookDelegate,
                    0, 0,
                    Native.WINEVENT_OUTOFCONTEXT | Native.WINEVENT_SKIPOWNPROCESS);
            }
        }

        public void UpdateSettings(MinimizeAnimMode mode, int durationMs)
        {
            _mode = mode;
            _durationMs = durationMs;
            ApplySystemMinimizeSuppression(mode != MinimizeAnimMode.Off);
            if (mode != MinimizeAnimMode.Off)
            {
                SuppressAllOpenWindows();
                WarmInitialSnapshots();
                int warmBands = Math.Min(8, Math.Max(2, Environment.ProcessorCount));
                Parallel.For(0, warmBands, delegate (int _) { });
            }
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

        private static bool IsExternalAppWindow(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || !Native.IsWindow(hwnd)) return false;
            if (Native.IsOwnProcessWindow(hwnd)) return false;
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

        private static bool IsCapturableAppWindow(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || !Native.IsWindowVisible(hwnd) || Native.IsIconic(hwnd)) return false;
            // CRITICAL: In single-EXE mode, Avora's own WinUI 3 windows (MainWindow, TopLeftBarWindow,
            // TopRightBarWindow) have class WinUIDesktopWin32WindowClass — never mutate them from this thread!
            if (!IsExternalAppWindow(hwnd)) return false;
            int cloaked = 0;
            if (Native.DwmGetWindowAttribute(hwnd, Native.DWMWA_CLOAKED, out cloaked, 4) == 0 && cloaked != 0) return false;
            return true;
        }

        private void RecordWindowState(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || Native.IsIconic(hwnd) || !IsCapturableAppWindow(hwnd)) return;
            Rectangle rc;
            if (!TryGetVisualBounds(hwnd, out rc)) return;
            bool z = Native.IsZoomed(hwnd);
            _zoomState[hwnd] = z;
            _lastBounds[hwnd] = rc;
            if (!z) _normalRects[hwnd] = rc;
        }

        private bool HasFreshSnap(IntPtr hwnd, int maxAgeMs)
        {
            CachedWinSnap s;
            if (!_snaps.TryGetValue(hwnd, out s) || s == null || s.Pixels == null || s.IsStale || s.IsProvisional) return false;
            long now;
            Native.QueryPerformanceCounter(out now);
            return (now - s.CapturedQpc) <= (_qpcFreq * maxAgeMs / 1000);
        }

        private bool TrySnapWindow(IntPtr hwnd, int maxW, bool allowScreenFallback)
        {
            Rectangle rc;
            if (!TryGetVisualBounds(hwnd, out rc)) return false;
            int sw, sh;
            int[] px = CaptureWindowPixels(hwnd, rc.Left, rc.Top, rc.Width, rc.Height, maxW, allowScreenFallback, out sw, out sh);
            if (px == null) return false;
            bool isProv = IsLowDetailShellFrame(px, sw, sh);
            CachedWinSnap existing;
            if (_snaps.TryGetValue(hwnd, out existing) && existing != null && existing.Pixels != null)
            {
                // Never overwrite a valid rich snapshot with a black-client or empty-shell launch frame!
                if (!HasValidInteriorPixels(px, sw, sh) && HasValidInteriorPixels(existing.Pixels, existing.W, existing.H))
                    return false;
                if (isProv && !existing.IsProvisional && Math.Abs(existing.Rect.Width - rc.Width) <= 16 && Math.Abs(existing.Rect.Height - rc.Height) <= 16)
                    return false;
            }
            CachePixels(hwnd, px, sw, sh, rc);
            CachedWinSnap saved;
            if (_snaps.TryGetValue(hwnd, out saved) && saved != null) saved.IsProvisional = isProv;
            return true;
        }

        private void WarmInitialSnapshots()
        {
            try
            {
                _bgCandidates.Clear();
                Native.EnumWindows(delegate (IntPtr h, IntPtr l)
                {
                    if (IsCapturableAppWindow(h))
                    {
                        SuppressWindowDwmTransition(h);
                        RecordWindowState(h);
                        _bgCandidates.Add(h);
                    }
                    return true;
                }, IntPtr.Zero);
                _bgCursor = 0;
                // Pre-snap up to 4 top-level windows immediately so even immediate minimize works at 0ms!
                int snapped = 0;
                for (int i = 0; i < _bgCandidates.Count && snapped < 4; i++)
                {
                    if (TrySnapWindow(_bgCandidates[i], 960, false))
                        snapped++;
                }
            }
            catch { }
        }

        private void TickPreCapture()
        {
            if (_running || _inLoop || _mode == MinimizeAnimMode.Off) return;
            long now;
            Native.QueryPerformanceCounter(out now);

            IntPtr fg = Native.GetForegroundWindow();
            if (IsCapturableAppWindow(fg))
            {
                SuppressWindowDwmTransition(fg);
                if (!IsEventSuppressed(_suppressLocUntil, fg))
                    RecordWindowState(fg);

                Rectangle rc;
                if (TryGetVisualBounds(fg, out rc))
                {
                    bool needSnap = (fg != _lastFgSnapped) || !HasFreshSnap(fg, 800);
                    if (!needSnap)
                    {
                        Native.POINT pt;
                        if (Native.GetCursorPos(out pt) &&
                            pt.X >= rc.Right - 220 && pt.X <= rc.Right + 16 &&
                            pt.Y >= rc.Top - 8 && pt.Y <= rc.Top + 64)
                        {
                            if (now - _lastHoverSnapQpc >= (_qpcFreq * 450 / 1000))
                            {
                                _lastHoverSnapQpc = now;
                                needSnap = true;
                            }
                        }
                    }
                    if (needSnap)
                    {
                        if (TrySnapWindow(fg, 960, true))
                            _lastFgSnapped = fg;
                        return; // Keep timer ticks <= 1 capture per 250ms for silky idle CPU!
                    }
                }
            }

            // Round-robin background window pre-capture so clicking '_' on unfocused windows,
            // Win+M / Win+D, or taskbar minimize hits a warm snapshot at 0ms!
            if (_bgCandidates.Count == 0 || (now - _lastBgEnumQpc) >= (_qpcFreq * 2500 / 1000))
            {
                _lastBgEnumQpc = now;
                _bgCandidates.Clear();
                Native.EnumWindows(delegate (IntPtr h, IntPtr l)
                {
                    if (_bgCandidates.Count >= MaxCachedSnaps) return false;
                    if (IsCapturableAppWindow(h))
                    {
                        SuppressWindowDwmTransition(h);
                        if (!IsEventSuppressed(_suppressLocUntil, h))
                            RecordWindowState(h);
                        _bgCandidates.Add(h);
                    }
                    return true;
                }, IntPtr.Zero);
                if (_bgCursor >= _bgCandidates.Count) _bgCursor = 0;
            }

            if (_bgCandidates.Count == 0) return;

            // Prioritize any visible window without a snapshot yet (every tick); refresh older ones every 1.2s
            for (int tries = 0; tries < _bgCandidates.Count; tries++)
            {
                int idx = (_bgCursor + tries) % _bgCandidates.Count;
                IntPtr cand = _bgCandidates[idx];
                if (!IsCapturableAppWindow(cand)) continue;
                bool missingOrStale = !HasFreshSnap(cand, 6000);
                if (!missingOrStale) continue;
                bool neverSnapped = !_snaps.ContainsKey(cand);
                if (!neverSnapped && (now - _lastBgSnapQpc) < (_qpcFreq * 1200 / 1000)) continue;
                _bgCursor = (idx + 1) % _bgCandidates.Count;
                _lastBgSnapQpc = now;
                TrySnapWindow(cand, 860, false);
                break;
            }
        }

        public void Stop()
        {
            _stopRequested = true;
            StopActiveAnimation(true);
            SetPreCaptureTimer(false);
            RestoreSystemMinimizeAnimation();
            if (_hHook != IntPtr.Zero) { Native.UnhookWinEvent(_hHook); _hHook = IntPtr.Zero; }
            if (_hFgHook != IntPtr.Zero) { Native.UnhookWinEvent(_hFgHook); _hFgHook = IntPtr.Zero; }
            if (_hLocHook != IntPtr.Zero) { Native.UnhookWinEvent(_hLocHook); _hLocHook = IntPtr.Zero; }
            if (_hwndOverlay != IntPtr.Zero) { Native.DestroyWindow(_hwndOverlay); _hwndOverlay = IntPtr.Zero; }
            FreeDib();
            FreePinnedUlw();
            _snaps.Clear();
            _snapOrder.Clear();
            _zoomState.Clear();
            _lastBounds.Clear();
            _normalRects.Clear();
            _bgCandidates.Clear();
            _suppressMinUntil.Clear();
            _suppressResUntil.Clear();
            _suppressLocUntil.Clear();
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
                    g.DrawString("S-curve cosine funnel\nV-Sync 2D bilinear warp", f2, gy, new RectangleF(228, 184, w - 264, 48), sf);
                }
            }
            int sw, sh;
            int[] px = ExtractPixelsFromBitmap(demo, out sw, out sh);
            demo.Dispose();
            Point tgt = _targetLocator != null ? _targetLocator(IntPtr.Zero) : DefaultTargetForRect(new Rectangle(x, y, w, h));
            QueueOrPlay(px, sw, sh, new Rectangle(x, y, w, h), Rectangle.Empty, tgt, false, false, 600, null, 1f, null);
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
            int sw = 0, sh = 0;
            int[] px = null;
            CachedWinSnap cached;
            bool hasCached = _snaps.TryGetValue(hwnd, out cached) && cached != null && cached.Pixels != null;
            if (TryGetVisualBounds(hwnd, out rc))
            {
                px = CaptureWindowPixels(hwnd, rc.Left, rc.Top, rc.Width, rc.Height, 1080, true, out sw, out sh);
                if (px != null)
                {
                    if (hasCached && !HasValidInteriorPixels(px, sw, sh) && HasValidInteriorPixels(cached.Pixels, cached.W, cached.H))
                    {
                        px = cached.Pixels; sw = cached.W; sh = cached.H;
                    }
                    else
                    {
                        CachePixels(hwnd, px, sw, sh, rc);
                    }
                }
            }
            else
            {
                rc = Rectangle.Empty;
            }
            if (px == null)
            {
                if (!hasCached)
                {
                    if (doMinimizeNow != null) doMinimizeNow();
                    return;
                }
                px = cached.Pixels;
                sw = cached.W;
                sh = cached.H;
                if (rc.Width < 120 || rc.Height < 80) rc = cached.Rect;
                if (rc.Width < 120 || rc.Height < 80)
                {
                    if (doMinimizeNow != null) doMinimizeNow();
                    return;
                }
            }
            RecordWindowState(hwnd);
            SuppressWindowDwmTransition(hwnd);
            ClearEventSuppression(_suppressResUntil, hwnd);
            SuppressEvent(_suppressMinUntil, hwnd, 500);
            SuppressEvent(_suppressLocUntil, hwnd, 500);
            Point tgt = _targetLocator != null ? _targetLocator(hwnd) : DefaultTargetForRect(rc);
            // Render opaque Frame 0 FIRST, flush 1 V-Sync, THEN minimize the real window beneath it
            // so the original app never lingers or shrinks alongside the Fluid Funnel warp!
            QueueOrPlay(px, sw, sh, rc, Rectangle.Empty, tgt, false, false, 0, null, 1f, doMinimizeNow);
        }

        // Called directly by TaskbarStylerOverlay when clicking a minimized app icon (real window waits for funnel!)
        public bool StartSynchronizedRestore(IntPtr hwnd, Action doRestoreAtEnd)
        {
            if (_mode == MinimizeAnimMode.Off || hwnd == IntPtr.Zero) return false;
            SuppressWindowDwmTransition(hwnd);
            ClearEventSuppression(_suppressMinUntil, hwnd);
            SuppressEvent(_suppressResUntil, hwnd, 950);
            SuppressEvent(_suppressLocUntil, hwnd, 700);

            CachedWinSnap snap;
            if (_snaps.TryGetValue(hwnd, out snap) && snap != null && snap.Pixels != null)
            {
                snap.IsStale = true;
                Point src = _targetLocator != null ? _targetLocator(hwnd) : DefaultTargetForRect(snap.Rect);
                QueueOrPlay(snap.Pixels, snap.W, snap.H, snap.Rect, Rectangle.Empty, src, true, false, 0, doRestoreAtEnd, 0.88f, null);
                return true;
            }

            // Uncached restore fallback (e.g. window minimized BEFORE Avora launched, or evicted):
            // Hide immediately, restore silently beneath, capture live pixels, and Genie-zoom up!
            bool hideExternal = IsExternalAppWindow(hwnd);
            if (hideExternal) HideWindowFully(hwnd);
            if (doRestoreAtEnd != null) { try { doRestoreAtEnd(); } catch { } }
            try
            {
                Rectangle dest = Rectangle.Empty;
                int sw = 0, sh = 0;
                int[] px = null;
                for (int attempt = 0; attempt < 4 && px == null; attempt++)
                {
                    Native.DwmFlush();
                    if (Native.IsIconic(hwnd)) continue;
                    if (TryGetVisualBounds(hwnd, out dest))
                        px = CaptureWindowPixels(hwnd, dest.Left, dest.Top, dest.Width, dest.Height, 1080, false, out sw, out sh);
                }
                if (px == null)
                {
                    RestoreWindowFully(hwnd);
                    return true;
                }
                CachePixels(hwnd, px, sw, sh, dest);
                Point src = _targetLocator != null ? _targetLocator(hwnd) : DefaultTargetForRect(dest);
                IntPtr restoreHwnd = hwnd;
                QueueOrPlay(px, sw, sh, dest, Rectangle.Empty, src, true, false, 0,
                    delegate { RestoreWindowFully(restoreHwnd); }, 0.90f, null);
                return true;
            }
            catch
            {
                RestoreWindowFully(hwnd);
                return true;
            }
        }

        private void CachePixels(IntPtr hwnd, int[] px, int w, int h, Rectangle rc)
        {
            long now;
            Native.QueryPerformanceCounter(out now);
            _snaps[hwnd] = new CachedWinSnap { Pixels = px, W = w, H = h, Rect = rc, CapturedQpc = now, IsStale = false };
            _snapOrder.Remove(hwnd);
            _snapOrder.Add(hwnd);

            // First prune destroyed handles
            for (int i = _snapOrder.Count - 1; i >= 0; i--)
            {
                IntPtr wh = _snapOrder[i];
                if (!Native.IsWindow(wh))
                {
                    _snapOrder.RemoveAt(i);
                    _snaps.Remove(wh);
                    _zoomState.Remove(wh);
                    _lastBounds.Remove(wh);
                    _normalRects.Remove(wh);
                }
            }

            // Never evict a currently minimized window while any non-minimized snapshot can be evicted!
            while (_snapOrder.Count > MaxCachedSnaps)
            {
                int evictIdx = -1;
                for (int i = 0; i < _snapOrder.Count; i++)
                {
                    if (!Native.IsIconic(_snapOrder[i]))
                    {
                        evictIdx = i;
                        break;
                    }
                }
                if (evictIdx < 0) evictIdx = 0;
                IntPtr evict = _snapOrder[evictIdx];
                _snapOrder.RemoveAt(evictIdx);
                _snaps.Remove(evict);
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

        private void SuppressEvent(Dictionary<IntPtr, long> dict, IntPtr hwnd, int ms)
        {
            long now;
            Native.QueryPerformanceCounter(out now);
            dict[hwnd] = now + (_qpcFreq * ms / 1000);
        }

        private static void ClearEventSuppression(Dictionary<IntPtr, long> dict, IntPtr hwnd)
        {
            dict.Remove(hwnd);
        }

        private static bool IsEventSuppressed(Dictionary<IntPtr, long> dict, IntPtr hwnd)
        {
            long until;
            if (!dict.TryGetValue(hwnd, out until)) return false;
            long now;
            Native.QueryPerformanceCounter(out now);
            if (now <= until) return true;
            dict.Remove(hwnd);
            return false;
        }

        private void OnWinEvent(IntPtr hHook, uint evType, IntPtr hwnd, int idObj, int idChild, uint thr, uint time)
        {
            if (_mode == MinimizeAnimMode.Off || idObj != 0 || hwnd == IntPtr.Zero || hwnd == _hwndOverlay) return;
            try
            {
                if (evType == Native.EVENT_SYSTEM_MINIMIZESTART)
                {
                    if (IsEventSuppressed(_suppressMinUntil, hwnd)) return;
                    if (!IsExternalAppWindow(hwnd)) return;
                    ClearEventSuppression(_suppressResUntil, hwnd);
                    SuppressEvent(_suppressLocUntil, hwnd, 500);
                    SuppressWindowDwmTransition(hwnd);

                    Rectangle rc;
                    int sw = 0, sh = 0;
                    int[] px = null;
                    CachedWinSnap cached;
                    bool hasCached = _snaps.TryGetValue(hwnd, out cached) && cached != null && cached.Pixels != null;

                    if (!Native.IsIconic(hwnd) && TryGetVisualBounds(hwnd, out rc))
                    {
                        // Prefer a fresh pre-captured snapshot (0ms!) to beat DWM's minimize transition
                        if (hasCached && !cached.IsStale && HasFreshSnap(hwnd, 2500) &&
                            Math.Abs(cached.Rect.Width - rc.Width) <= 8 && Math.Abs(cached.Rect.Height - rc.Height) <= 8)
                        {
                            px = cached.Pixels;
                            sw = cached.W;
                            sh = cached.H;
                        }
                        else
                        {
                            px = CaptureWindowPixels(hwnd, rc.Left, rc.Top, rc.Width, rc.Height, 1080, true, out sw, out sh);
                            if (px != null)
                            {
                                // Never overwrite a good cached snapshot with a transient black-client frame!
                                if (hasCached && !HasValidInteriorPixels(px, sw, sh) && HasValidInteriorPixels(cached.Pixels, cached.W, cached.H))
                                {
                                    px = cached.Pixels; sw = cached.W; sh = cached.H;
                                }
                                else
                                {
                                    CachePixels(hwnd, px, sw, sh, rc);
                                }
                            }
                        }
                        _lastBounds[hwnd] = rc;
                        bool z = Native.IsZoomed(hwnd);
                        _zoomState[hwnd] = z;
                        if (!z) _normalRects[hwnd] = rc;
                    }
                    else
                    {
                        // Windows 11 sometimes sets IsIconic=true before firing EVENT_SYSTEM_MINIMIZESTART:
                        // try reading placement rect + live PrintWindow before falling back to cache!
                        rc = Rectangle.Empty;
                        var wp = new Native.WINDOWPLACEMENT();
                        wp.length = (uint)Marshal.SizeOf(typeof(Native.WINDOWPLACEMENT));
                        if (Native.GetWindowPlacement(hwnd, ref wp))
                        {
                            var nr = wp.rcNormalPosition;
                            rc = new Rectangle(nr.Left, nr.Top, nr.Right - nr.Left, nr.Bottom - nr.Top);
                        }
                        if (!hasCached && rc.Width >= 120 && rc.Height >= 80)
                        {
                            px = CaptureWindowPixels(hwnd, rc.Left, rc.Top, rc.Width, rc.Height, 1080, false, out sw, out sh);
                            if (px != null) CachePixels(hwnd, px, sw, sh, rc);
                        }
                    }

                    if (px == null)
                    {
                        if (!hasCached) return;
                        rc = cached.Rect;
                        if (rc.Width < 120 || rc.Height < 80)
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
                        px = cached.Pixels;
                        sw = cached.W;
                        sh = cached.H;
                    }

                    Point tgt = _targetLocator != null ? _targetLocator(hwnd) : DefaultTargetForRect(rc);
                    QueueOrPlay(px, sw, sh, rc, Rectangle.Empty, tgt, false, false, 0, null, 1f, null);
                }
                else if (evType == Native.EVENT_SYSTEM_MINIMIZEEND)
                {
                    if (IsEventSuppressed(_suppressResUntil, hwnd)) return;
                    if (!IsExternalAppWindow(hwnd)) return;
                    ClearEventSuppression(_suppressMinUntil, hwnd);
                    SuppressEvent(_suppressLocUntil, hwnd, 700);
                    SuppressWindowDwmTransition(hwnd);

                    bool hideExternal = IsExternalAppWindow(hwnd);
                    IntPtr restoreHwnd = hwnd;
                    if (hideExternal) HideWindowFully(restoreHwnd);

                    Rectangle dest;
                    if (!TryGetVisualBounds(hwnd, out dest)) dest = Rectangle.Empty;

                    CachedWinSnap cached;
                    bool hasCached = _snaps.TryGetValue(hwnd, out cached) && cached != null && cached.Pixels != null;
                    int[] px = null;
                    int sw = 0, sh = 0;

                    if (hasCached)
                    {
                        px = cached.Pixels;
                        sw = cached.W;
                        sh = cached.H;
                        cached.IsStale = true;
                        if (dest.Width < 120 || dest.Height < 80) dest = cached.Rect;
                    }
                    else
                    {
                        // Uncached restore (e.g., window minimized before Avora launched, or evicted):
                        // wait up to 3 DWM frames and capture the freshly restored window while hidden!
                        for (int attempt = 0; attempt < 3 && px == null; attempt++)
                        {
                            if (dest.Width < 120 || dest.Height < 80)
                                TryGetVisualBounds(hwnd, out dest);
                            if (dest.Width >= 120 && dest.Height >= 80)
                                px = CaptureWindowPixels(hwnd, dest.Left, dest.Top, dest.Width, dest.Height, 1080, false, out sw, out sh);
                            if (px == null) Native.DwmFlush();
                        }
                        if (px != null) CachePixels(hwnd, px, sw, sh, dest);
                    }

                    if (px == null || dest.Width < 120 || dest.Height < 80)
                    {
                        RestoreWindowFully(restoreHwnd);
                        return;
                    }

                    _lastBounds[hwnd] = dest;
                    bool z = Native.IsZoomed(hwnd);
                    _zoomState[hwnd] = z;
                    if (!z) _normalRects[hwnd] = dest;

                    Point src = _targetLocator != null ? _targetLocator(hwnd) : DefaultTargetForRect(dest);
                    QueueOrPlay(
                        px, sw, sh, dest, Rectangle.Empty, src, true, false, 0,
                        delegate { RestoreWindowFully(restoreHwnd); }, 0.90f, null);
                }
            }
            catch
            {
                RestoreWindowFully(hwnd);
            }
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

        private static bool IsLowDetailShellFrame(int[] buf, int w, int h)
        {
            // Detect unpainted WinUI 3 / Electron / Chromium launch shells (flat background + icon/buttons,
            // zero tabs/toolbar/text). Count distinct RGB colors in the upper chrome strip (y = 6..100px).
            if (buf == null || buf.Length == 0 || w < 160 || h < 120) return true;
            int yEnd = Math.Min(h - 1, Math.Max(72, (h * 20) / 100));
            int xEnd = Math.Min(w - 1, (w * 65) / 100);
            int[] seen = new int[16];
            int count = 0;
            int yStep = Math.Max(2, (yEnd - 6) / 18);
            int xStep = Math.Max(4, (xEnd - 44) / 28);
            for (int y = 6; y < yEnd; y += yStep)
            {
                int row = y * w;
                for (int x = 44; x < xEnd; x += xStep)
                {
                    // Quantize slightly (4 bits per channel? No, keep 6 bits to ignore 1-LSB dithering)
                    int c = buf[row + x] & 0x00FCFCFC;
                    bool found = false;
                    for (int k = 0; k < count; k++)
                    {
                        if (seen[k] == c) { found = true; break; }
                    }
                    if (!found)
                    {
                        seen[count++] = c;
                        if (count >= 7) return false;
                    }
                }
            }
            return count <= 6;
        }

        private static bool HasValidInteriorPixels(int[] buf, int w, int h)
        {
            if (buf == null || buf.Length == 0 || w < 32 || h < 32) return false;
            int nonBlack = 0;
            for (int sy = 0; sy < 5; sy++)
            {
                int py = (h * (25 + sy * 15)) / 100;
                if (py >= h) py = h - 1;
                int row = py * w;
                for (int sx = 0; sx < 5; sx++)
                {
                    int px = (w * (15 + sx * 17)) / 100;
                    if (px >= w) px = w - 1;
                    int c = buf[row + px];
                    if ((c & 0x00FFFFFF) != 0) { nonBlack++; if (nonBlack >= 2) return true; }
                }
            }
            return false;
        }

        private static bool IsPureBlackOrZero(int argb)
        {
            return (argb & 0xFF000000) == 0 || (argb & 0x00FFFFFF) == 0;
        }

        private static unsafe void DetectDrawnAndTrimBorder(Bitmap full, int capW, int capH, int defX, int defY, int defW, int defH, bool isZoomed, out int rx, out int ry, out int rw, out int rh, out bool isBlank, out bool isClientBlack)
        {
            rx = defX; ry = defY; rw = defW; rh = defH;
            isBlank = true;
            isClientBlack = true;
            var bd = full.LockBits(new Rectangle(0, 0, capW, capH), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            try
            {
                int stride4 = bd.Stride / 4;
                int* baseP = (int*)bd.Scan0.ToPointer();

                // 1) Detect actual drawn right/bottom extent (handles cross-DPI PrintWindow on 125%/150%/200% displays
                //    where logical-sized pixels sit in the top-left of a physical-sized bitmap!)
                int drawnR = -1;
                int[] probeYs = new int[] { Math.Min(capH - 1, 16), capH / 4, capH / 2, (capH * 3) / 4 };
                for (int i = 0; i < probeYs.Length; i++)
                {
                    int* row = baseP + probeYs[i] * stride4;
                    for (int x = capW - 1; x > drawnR; x--)
                    {
                        if (row[x] != 0) { drawnR = x; break; }
                    }
                }
                int drawnB = -1;
                int maxProbeX = drawnR >= 100 ? drawnR : capW - 1;
                int[] probeXs = new int[] { Math.Max(0, maxProbeX / 4), Math.Max(0, maxProbeX / 2), Math.Max(0, (maxProbeX * 3) / 4) };
                for (int i = 0; i < probeXs.Length; i++)
                {
                    int px = probeXs[i];
                    for (int y = capH - 1; y > drawnB; y--)
                    {
                        if (baseP[y * stride4 + px] != 0) { drawnB = y; break; }
                    }
                }

                if (drawnR < 32 || drawnB < 32) return;
                isBlank = false;

                // Use detected logical sub-rect if significantly smaller than capW x capH (cross-DPI)
                if (drawnR < capW - 24 || drawnB < capH - 24)
                {
                    rx = 0; ry = 0;
                    rw = drawnR + 1;
                    rh = drawnB + 1;
                }

                // 2) Trim uniform pure-black / transparent outer Win11 resize border (up to 14px),
                //    but ONLY if pixels just inside are non-black so OLED #000000 apps are never clipped!
                int maxTrim = Math.Min(14, Math.Min(rw, rh) / 6);
                int l = rx, r = rx + rw - 1, t = ry, b = ry + rh - 1;

                // Check interior non-blackness
                int nonBlackHits = 0;
                for (int sy = 0; sy < 5; sy++)
                {
                    int py = t + ((b - t) * (25 + sy * 15)) / 100;
                    int* row = baseP + py * stride4;
                    for (int sx = 0; sx < 5; sx++)
                    {
                        int px = l + ((r - l) * (15 + sx * 17)) / 100;
                        if (!IsPureBlackOrZero(row[px])) nonBlackHits++;
                    }
                }
                isClientBlack = (nonBlackHits < 2);

                if (!isClientBlack && maxTrim > 0)
                {
                    // Trim left if col is all pure-black/transparent AND interior col (l + maxTrim) has color
                    int checkMidR = Math.Min(r, l + maxTrim + 2);
                    bool leftInnerLit = false;
                    for (int k = 1; k <= 6; k++)
                    {
                        int py = t + ((b - t) * k) / 7;
                        if (!IsPureBlackOrZero(baseP[py * stride4 + checkMidR])) { leftInnerLit = true; break; }
                    }
                    if (leftInnerLit)
                    {
                        for (int step = 0; step < maxTrim; step++)
                        {
                            bool allBlk = true;
                            for (int k = 1; k <= 7; k++)
                            {
                                int py = t + ((b - t) * k) / 8;
                                if (!IsPureBlackOrZero(baseP[py * stride4 + l])) { allBlk = false; break; }
                            }
                            if (allBlk) l++; else break;
                        }
                    }

                    // Trim right
                    int checkMidL = Math.Max(l, r - maxTrim - 2);
                    bool rightInnerLit = false;
                    for (int k = 1; k <= 6; k++)
                    {
                        int py = t + ((b - t) * k) / 7;
                        if (!IsPureBlackOrZero(baseP[py * stride4 + checkMidL])) { rightInnerLit = true; break; }
                    }
                    if (rightInnerLit)
                    {
                        for (int step = 0; step < maxTrim; step++)
                        {
                            bool allBlk = true;
                            for (int k = 1; k <= 7; k++)
                            {
                                int py = t + ((b - t) * k) / 8;
                                if (!IsPureBlackOrZero(baseP[py * stride4 + r])) { allBlk = false; break; }
                            }
                            if (allBlk) r--; else break;
                        }
                    }

                    // Trim bottom
                    int checkMidT = Math.Max(t, b - maxTrim - 2);
                    bool botInnerLit = false;
                    for (int k = 1; k <= 6; k++)
                    {
                        int px = l + ((r - l) * k) / 7;
                        if (!IsPureBlackOrZero(baseP[checkMidT * stride4 + px])) { botInnerLit = true; break; }
                    }
                    if (botInnerLit)
                    {
                        for (int step = 0; step < maxTrim; step++)
                        {
                            bool allBlk = true;
                            for (int k = 1; k <= 7; k++)
                            {
                                int px = l + ((r - l) * k) / 8;
                                if (!IsPureBlackOrZero(baseP[b * stride4 + px])) { allBlk = false; break; }
                            }
                            if (allBlk) b--; else break;
                        }
                    }

                    // Trim top (only if outer top border is pure black/transparent — typical on maximized Win11 frames!)
                    int checkMidB = Math.Min(b, t + maxTrim + 2);
                    bool topInnerLit = false;
                    for (int k = 1; k <= 6; k++)
                    {
                        int px = l + ((r - l) * k) / 7;
                        if (!IsPureBlackOrZero(baseP[checkMidB * stride4 + px])) { topInnerLit = true; break; }
                    }
                    if (topInnerLit && (isZoomed || IsPureBlackOrZero(baseP[t * stride4 + (l + r) / 2])))
                    {
                        for (int step = 0; step < maxTrim; step++)
                        {
                            bool allBlk = true;
                            for (int k = 1; k <= 7; k++)
                            {
                                int px = l + ((r - l) * k) / 8;
                                if (!IsPureBlackOrZero(baseP[t * stride4 + px])) { allBlk = false; break; }
                            }
                            if (allBlk) t++; else break;
                        }
                    }
                }

                if (r - l + 1 >= 32 && b - t + 1 >= 32)
                {
                    rx = l; ry = t; rw = r - l + 1; rh = b - t + 1;
                }
            }
            finally { full.UnlockBits(bd); }
        }

        private static int[] CaptureWindowPixels(IntPtr hwnd, int x, int y, int w, int h, int maxW, bool allowScreenFallback, out int outW, out int outH)
        {
            outW = 0; outH = 0;
            if (hwnd == IntPtr.Zero || w < 32 || h < 32 || w > 4096 || h > 2560) return null;
            int cw = Math.Min(w, maxW);
            int ch = Math.Max(1, (int)Math.Round(h * (cw / (double)w)));

            Native.RECT wr;
            int capW = w, capH = h, cropX = 0, cropY = 0, cropW = w, cropH = h;
            bool isZoomed = Native.IsZoomed(hwnd);
            if (Native.GetWindowRect(hwnd, out wr))
            {
                int rw = wr.Right - wr.Left;
                int rh = wr.Bottom - wr.Top;
                if (rw >= 32 && rh >= 32 && rw <= 4200 && rh <= 2700)
                {
                    capW = rw;
                    capH = rh;
                    int ox = x - wr.Left;
                    int oy = y - wr.Top;
                    if (ox >= 0 && ox < capW - 16) cropX = ox;
                    if (oy >= 0 && oy < capH - 16) cropY = oy;
                    cropW = Math.Max(16, Math.Min(capW - cropX, w));
                    cropH = Math.Max(16, Math.Min(capH - cropY, h));
                }
            }

            var full = new Bitmap(capW, capH, PixelFormat.Format32bppPArgb);
            int[] blackFallbackPx = null;
            int blackFallbackW = 0, blackFallbackH = 0;
            try
            {
                // Strategy 1: PrintWindow(PW_RENDERFULLCONTENT) — works for DWM/WPF/WinUI/Chromium
                // Strategy 2: PrintWindow(0) — works for legacy Win32/GDI apps
                // Strategy 3: GetWindowDC + BitBlt — visible foreground windows only
                int maxStrat = (allowScreenFallback && !Native.IsIconic(hwnd)) ? 3 : 2;
                for (int strat = 1; strat <= maxStrat; strat++)
                {
                    if (!TryPrintOrBlt(hwnd, full, capW, capH, strat)) continue;
                    int rx, ry, rw, rh;
                    bool isBlank, isClientBlack;
                    DetectDrawnAndTrimBorder(full, capW, capH, cropX, cropY, cropW, cropH, isZoomed, out rx, out ry, out rw, out rh, out isBlank, out isClientBlack);
                    if (isBlank) continue;
                    int[] extracted = ScaleCropped(full, rx, ry, rw, rh, cw, ch, out outW, out outH);
                    if (!isClientBlack) return extracted;
                    if (blackFallbackPx == null)
                    {
                        blackFallbackPx = extracted;
                        blackFallbackW = outW;
                        blackFallbackH = outH;
                    }
                    outW = 0; outH = 0;
                }

                // Strategy 4: CopyFromScreen — only when caller allows (visible non-hidden, non-iconic window)
                if (allowScreenFallback && !Native.IsIconic(hwnd) && x > -16000 && y > -16000)
                {
                    try
                    {
                        using (var screenBmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
                        {
                            using (var g = Graphics.FromImage(screenBmp))
                                g.CopyFromScreen(x, y, 0, 0, new Size(w, h));
                            int rx, ry, rw, rh;
                            bool isBlank, isClientBlack;
                            DetectDrawnAndTrimBorder(screenBmp, w, h, 0, 0, w, h, isZoomed, out rx, out ry, out rw, out rh, out isBlank, out isClientBlack);
                            if (!isBlank && !isClientBlack)
                                return ScaleCropped(screenBmp, rx, ry, rw, rh, cw, ch, out outW, out outH);
                        }
                    }
                    catch { }
                }

                // Final fallback: genuinely pure-black OLED window
                if (blackFallbackPx != null)
                {
                    outW = blackFallbackW;
                    outH = blackFallbackH;
                    return blackFallbackPx;
                }
                return null;
            }
            finally
            {
                full.Dispose();
            }
        }

        private static bool TryPrintOrBlt(IntPtr hwnd, Bitmap target, int w, int h, int strategy)
        {
            using (var g = Graphics.FromImage(target))
            {
                g.Clear(Color.Transparent);
                IntPtr hdc = g.GetHdc();
                try
                {
                    if (strategy == 1)
                        return Native.PrintWindow(hwnd, hdc, Native.PW_RENDERFULLCONTENT);
                    if (strategy == 2)
                        return Native.PrintWindow(hwnd, hdc, 0);
                    IntPtr wdc = Native.GetWindowDC(hwnd);
                    if (wdc == IntPtr.Zero) return false;
                    try { return Native.BitBlt(hdc, 0, 0, w, h, wdc, 0, 0, Native.SRCCOPY); }
                    finally { Native.ReleaseDC(hwnd, wdc); }
                }
                finally { g.ReleaseHdc(hdc); }
            }
        }

        private static int[] ScaleCropped(Bitmap full, int cropX, int cropY, int cropW, int cropH, int cw, int ch, out int outW, out int outH)
        {
            if (cw == cropW && ch == cropH && cropX == 0 && cropY == 0 && cropW == full.Width && cropH == full.Height)
            {
                int[] px = ExtractPixelsFromBitmap(full, out outW, out outH);
                EnsureOpaqueIfAlphaLost(px, outW, outH);
                return px;
            }

            using (var scaled = new Bitmap(cw, ch, PixelFormat.Format32bppPArgb))
            {
                using (var gs = Graphics.FromImage(scaled))
                {
                    gs.InterpolationMode = InterpolationMode.Bilinear;
                    gs.DrawImage(full, new Rectangle(0, 0, cw, ch), new Rectangle(cropX, cropY, cropW, cropH), GraphicsUnit.Pixel);
                }
                int[] spx = ExtractPixelsFromBitmap(scaled, out outW, out outH);
                EnsureOpaqueIfAlphaLost(spx, outW, outH);
                return spx;
            }
        }

        private static void EnsureOpaqueIfAlphaLost(int[] buf, int w, int h)
        {
            if (buf == null || buf.Length == 0 || w < 8 || h < 8) return;
            // Guard against legacy Win32 apps whose PrintWindow/BitBlt writes A=0 across opaque pixels
            int c1 = buf[(h / 2) * w + (w / 2)];
            int c2 = buf[(h / 3) * w + (w / 3)];
            int c3 = buf[(h * 2 / 3) * w + (w * 2 / 3)];
            if (((c1 | c2 | c3) & unchecked((int)0xFF000000)) == 0)
            {
                for (int i = 0; i < buf.Length; i++)
                    buf[i] |= unchecked((int)0xFF000000);
            }
        }

        private static int[] ExtractPixelsFromBitmap(Bitmap snap, out int w, out int h)
        {
            w = snap.Width;
            h = snap.Height;
            var buf = new int[w * h];
            var bd = snap.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            try
            {
                if (bd.Stride == w * 4)
                    Marshal.Copy(bd.Scan0, buf, 0, buf.Length);
                else
                {
                    for (int row = 0; row < h; row++)
                        Marshal.Copy(IntPtr.Add(bd.Scan0, row * bd.Stride), buf, row * w, w);
                }
            }
            finally { snap.UnlockBits(bd); }
            return buf;
        }

        private void EnsurePinnedUlw()
        {
            if (_pinnedReady) return;
            _ghDst = GCHandle.Alloc(_ulwDst, GCHandleType.Pinned);
            _ghSrc = GCHandle.Alloc(_ulwSrc, GCHandleType.Pinned);
            _ghSize = GCHandle.Alloc(_ulwSize, GCHandleType.Pinned);
            _ghBlend = GCHandle.Alloc(_ulwBlend, GCHandleType.Pinned);
            _ghDirty = GCHandle.Alloc(_ulwDirty, GCHandleType.Pinned);
            _ulwBlend[0] = new Native.BLENDFUNCTION { BlendOp = Native.AC_SRC_OVER, SourceConstantAlpha = 255, AlphaFormat = Native.AC_SRC_ALPHA };
            _ulwSrc[0] = new Native.POINT { X = 0, Y = 0 };
            _pinnedReady = true;
        }

        private void FreePinnedUlw()
        {
            if (!_pinnedReady) return;
            _ghDst.Free(); _ghSrc.Free(); _ghSize.Free(); _ghBlend.Free(); _ghDirty.Free();
            _pinnedReady = false;
        }

        private void EnsureDib(int w, int h)
        {
            if (_dibBmp != IntPtr.Zero && _boxW == w && _boxH == h)
            {
                unsafe { ClearRectRaw((uint*)_dibBits.ToPointer(), 0, _boxW * _boxH); }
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
            _prevStart = new int[_boxH];
            _prevEnd = new int[_boxH];
            ResetDirty();
        }

        private static unsafe void ClearRectRaw(uint* p, int start, int count)
        {
            if (count <= 0) return;
            uint* cur = p + start;
            int n = count;
            if ((((long)cur) & 4) != 0 && n > 0) { *cur++ = 0u; n--; }
            ulong* cur8 = (ulong*)cur;
            while (n >= 4) { cur8[0] = 0UL; cur8[1] = 0UL; cur8 += 2; n -= 4; }
            cur = (uint*)cur8;
            while (n-- > 0) *cur++ = 0u;
        }

        private void ResetDirty()
        {
            _prevMinY = int.MaxValue;
            _prevMaxY = -1;
            _prevDirtyL = int.MaxValue; _prevDirtyT = int.MaxValue; _prevDirtyR = -1; _prevDirtyB = -1;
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
            _prevStart = null; _prevEnd = null;
            _boxW = 0; _boxH = 0;
        }

        private void QueueOrPlay(int[] src, int sw, int sh, Rectangle winRect, Rectangle endRect, Point targetPt, bool isRestore, bool isZoomMorph, int durOverride, Action endCallback, float cbThreshold, Action afterFrame0Shown = null)
        {
            if (_inLoop)
            {
                // Seamless non-recursive restart if a second window animates mid-flight!
                // Never drop a displaced pending callback (could leave a window LWA_ALPHA=0 invisible!)
                if (_restartRequested && _nextCallback != null)
                {
                    var displaced = _nextCallback;
                    _nextCallback = null;
                    try { displaced(); } catch { }
                }
                _nextSrc = src; _nextSrcW = sw; _nextSrcH = sh;
                _nextWinRect = winRect; _nextEndRect = endRect; _nextTargetPt = targetPt;
                _nextIsRestore = isRestore; _nextIsZoomMorph = isZoomMorph; _nextDurOverride = durOverride;
                _nextCallback = endCallback; _nextCbThreshold = cbThreshold;
                _restartRequested = true;
                if (afterFrame0Shown != null) { try { afterFrame0Shown(); } catch { } }
                return;
            }
            SetupAnimation(src, sw, sh, winRect, endRect, targetPt, isRestore, isZoomMorph, durOverride, endCallback, cbThreshold);
            if (afterFrame0Shown != null)
            {
                Native.DwmFlush();
                try { afterFrame0Shown(); } catch { }
            }
            RunVsyncLoop();
        }

        private void SetupAnimation(int[] src, int sw, int sh, Rectangle winRect, Rectangle endRect, Point targetPt, bool isRestore, bool isZoomMorph, int durOverride, Action endCallback, float cbThreshold)
        {
            EnsureWindow();
            EnsurePinnedUlw();

            _srcBuf = src;
            _srcW = sw;
            _srcH = sh;
            _startRect = winRect;
            _endRect = endRect;
            _targetPt = targetPt;
            _targetAbove = targetPt.Y < (winRect.Top + winRect.Height * 0.5f);
            _isRestore = isRestore;
            _isZoomMorph = isZoomMorph;
            _tempDurationOverride = durOverride;
            _pendingCallback = endCallback;
            _callbackFired = false;
            _callbackThreshold = cbThreshold;
            _stopRequested = false;

            const int pad = 16;
            int minX, minY, maxX, maxY;
            if (isZoomMorph)
            {
                minX = Math.Min(winRect.Left, endRect.Left) - pad;
                minY = Math.Min(winRect.Top, endRect.Top) - pad;
                maxX = Math.Max(winRect.Right, endRect.Right) + pad;
                maxY = Math.Max(winRect.Bottom, endRect.Bottom) + pad;
            }
            else
            {
                minX = Math.Min(winRect.Left, targetPt.X - 48) - pad;
                minY = Math.Min(winRect.Top, targetPt.Y - 12) - pad;
                maxX = Math.Max(winRect.Right, targetPt.X + 48) + pad;
                maxY = Math.Max(winRect.Bottom, targetPt.Y + 12) + pad;
            }
            _boxX = minX;
            _boxY = minY;
            EnsureDib(Math.Min(3840, maxX - minX), Math.Min(2160, maxY - minY));

            _running = true;
            // Upload opaque Frame 0 BEFORE revealing the overlay so a blank/stale frame never flashes!
            RenderFrame(0.0f, true);
            Native.ShowWindow(_hwndOverlay, Native.SW_SHOWNOACTIVATE);
            IntPtr zAfter = (_dockHwnd != IntPtr.Zero && Native.IsWindowVisible(_dockHwnd)) ? _dockHwnd : Native.HWND_TOPMOST;
            Native.SetWindowPos(_hwndOverlay, zAfter, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        }

        private void RunVsyncLoop()
        {
            _inLoop = true;
            var curThread = System.Threading.Thread.CurrentThread;
            var prevPrio = curThread.Priority;
            try
            {
                curThread.Priority = System.Threading.ThreadPriority.AboveNormal;
                if (!_timerPeriodActive) { Native.timeBeginPeriod(1); _timerPeriodActive = true; }

                // Start clock immediately after Frame 0 was uploaded (no double-DwmFlush freeze!)
                Native.QueryPerformanceCounter(out _startQpc);

                while (_running && !_stopRequested)
                {
                    if (_restartRequested)
                    {
                        _restartRequested = false;
                        FirePendingCallbackIfNeeded();
                        SetupAnimation(_nextSrc, _nextSrcW, _nextSrcH, _nextWinRect, _nextEndRect, _nextTargetPt, _nextIsRestore, _nextIsZoomMorph, _nextDurOverride, _nextCallback, _nextCbThreshold);
                        _nextSrc = null; _nextCallback = null;
                        Native.DwmFlush();
                        Native.QueryPerformanceCounter(out _startQpc);
                        continue;
                    }

                    Native.DwmFlush();

                    long now;
                    Native.QueryPerformanceCounter(out now);
                    double ms = (now - _startQpc) * 1000.0 / Math.Max(1, _qpcFreq);
                    int dur = _tempDurationOverride > 0 ? _tempDurationOverride : _durationMs;
                    float rawT = (float)Math.Min(1.0, ms / Math.Max(160, dur));
                    RenderFrame(rawT, false);

                    if (_pendingCallback != null && !_callbackFired && rawT >= _callbackThreshold)
                        FirePendingCallbackIfNeeded();

                    if (rawT >= 1f) break;

                    // Keep the thread responsive to quit/hotkey/close messages without stalling on WM_TIMER
                    Native.MSG msg;
                    int pumped = 0;
                    while (pumped < 8 && Native.PeekMessageW(out msg, IntPtr.Zero, 0, 0, Native.PM_REMOVE))
                    {
                        pumped++;
                        if (msg.message == Native.WM_QUIT) { _stopRequested = true; break; }
                        if (msg.message == Native.WM_TIMER) continue;
                        Native.TranslateMessage(ref msg);
                        Native.DispatchMessageW(ref msg);
                    }
                }

                StopActiveAnimation(true);
                if (_hwndOverlay != IntPtr.Zero) Native.ShowWindow(_hwndOverlay, Native.SW_HIDE);
                FreeDib();
                _srcBuf = null;
                Native.TrimMemory();
            }
            finally
            {
                try { curThread.Priority = prevPrio; } catch { }
                if (_timerPeriodActive) { Native.timeEndPeriod(1); _timerPeriodActive = false; }
                _inLoop = false;
                _restartRequested = false;
            }
        }

        private void FirePendingCallbackIfNeeded()
        {
            if (_pendingCallback == null || _callbackFired) return;
            _callbackFired = true;
            var cb = _pendingCallback;
            _pendingCallback = null;
            try { cb(); } catch { }
        }

        private void StopActiveAnimation(bool firePending)
        {
            _running = false;
            _tempDurationOverride = 0;
            if (_timerPeriodActive) { Native.timeEndPeriod(1); _timerPeriodActive = false; }
            if (firePending) FirePendingCallbackIfNeeded();
            else _pendingCallback = null;
        }

        private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            if (msg == Native.WM_TIMER && wParam == TIMER_PRECAPTURE)
            {
                try { TickPreCapture(); } catch { }
                return IntPtr.Zero;
            }
            return Native.DefWindowProcW(hWnd, msg, wParam, lParam);
        }

        private unsafe void RenderFrame(float rawT, bool fullUpload)
        {
            if (_hwndOverlay == IntPtr.Zero || _srcBuf == null || _dibBits == IntPtr.Zero || _prevStart == null) return;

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
            uint aScale = effT > 0.88f ? (uint)(Math.Max(0.45f, 1f - (effT - 0.88f) / 0.12f * 0.55f) * 256f + 0.5f) : 256u;

            float yTop, yBot;
            bool genie = (!_isZoomMorph && _mode != MinimizeAnimMode.Scale);
            float formT = 1f;
            float funnelStart = _targetAbove ? winB : winT;
            float funnelSpan = _targetAbove ? Math.Max(20f, winB - ty) : Math.Max(20f, ty - winT);
            float invFunnelSpan = 1f / funnelSpan;

            if (_isZoomMorph)
            {
                // Snappy macOS-style EaseOutCubic takeoff (zero dead opening frame!)
                float inv = 1f - rawT;
                float p = 1f - inv * inv * inv;
                winL = Lerp(_startRect.Left - _boxX, _endRect.Left - _boxX, p);
                winR = Lerp(_startRect.Right - _boxX, _endRect.Right - _boxX, p);
                yTop = Lerp(_startRect.Top - _boxY, _endRect.Top - _boxY, p);
                yBot = Lerp(_startRect.Bottom - _boxY, _endRect.Bottom - _boxY, p);
                formT = 0f;
                aScale = 256u;
            }
            else if (!genie)
            {
                float p = SmootherStep(effT);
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
                // C2-continuous silky macOS Genie easing (zero sudden acceleration kinks or start pause!)
                formT = SmootherStep(Clamp01(effT / 0.46f));
                float pullT = EaseOutQuart(Clamp01(effT / 0.50f));
                float slideT = 0.55f * (effT * effT * (3f - 2f * effT)) + 0.45f * (effT * effT * effT);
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

            int bw = _boxW;
            int bh = _boxH;
            int sw = _srcW;
            int sh = _srcH;
            float spanH = Math.Max(1f, yBot - yTop);
            float invSpanH = 1f / spanH;
            int iy0 = Math.Max(0, (int)Math.Ceiling(yTop));
            int iy1 = Math.Min(bh - 1, (int)Math.Floor(yBot));
            int srcMaxX = sw - 1;
            int srcMaxY = sh - 1;
            int srcMaxX16 = srcMaxX << 16;
            float invSpout = 1f / 0.92f;
            float invParam = 1f / 0.96f;
            bool allowVertBlend = ((iy1 - iy0) < 680 && winW < 1200f);
            float[] lut = CurveLut;
            int[] prevS = _prevStart;
            int[] prevE = _prevEnd;
            uint* pDstBase = (uint*)_dibBits.ToPointer();

            // Clear only old rows completely OUTSIDE the new [iy0..iy1] range
            if (_prevMinY <= _prevMaxY)
            {
                int topClearEnd = Math.Min(_prevMaxY, iy0 - 1);
                for (int y = _prevMinY; y <= topClearEnd; y++)
                {
                    if (prevE[y] >= prevS[y]) ClearRectRaw(pDstBase, y * bw + prevS[y], prevE[y] - prevS[y] + 1);
                    prevS[y] = bw; prevE[y] = -1;
                }
                int botClearStart = Math.Max(_prevMinY, iy1 + 1);
                for (int y = botClearStart; y <= _prevMaxY; y++)
                {
                    if (prevE[y] >= prevS[y]) ClearRectRaw(pDstBase, y * bw + prevS[y], prevE[y] - prevS[y] + 1);
                    prevS[y] = bw; prevE[y] = -1;
                }
            }

            int totalRows = iy1 - iy0 + 1;
            int bands = totalRows >= 120 ? Math.Min(8, Math.Max(2, Environment.ProcessorCount)) : 1;
            int curMinX = bw, curMaxX = -1;

            fixed (int* pSrcBase = _srcBuf)
            {
                uint* pSrcU = (uint*)pSrcBase;
                Action<int> runBand = delegate (int bIdx)
                {
                    int yStart = iy0 + totalRows * bIdx / bands;
                    int yEnd = iy0 + totalRows * (bIdx + 1) / bands - 1;
                    int lMinX = bw, lMaxX = -1;

                    for (int y = yStart; y <= yEnd; y++)
                    {
                        float vRow = (y - yTop) * invSpanH;
                        if (vRow < 0f) vRow = 0f; else if (vRow > 1f) vRow = 1f;

                        float xL = winL, xR = winR;
                        if (genie && formT > 0.0005f)
                        {
                            float u = _targetAbove ? (funnelStart - y) * invFunnelSpan : (y - funnelStart) * invFunnelSpan;
                            if (u < 0f) u = 0f; else if (u > 1f) u = 1f;
                            float uSpout = u * invSpout;
                            if (uSpout > 1f) uSpout = 1f;
                            float sParam = (0.55f * uSpout + 0.45f * vRow) * invParam;
                            if (sParam <= 0f) sParam = 0f; else if (sParam > 1f) sParam = 1f;

                            float fl = sParam * 256f;
                            int li = (int)fl;
                            float curve = li >= 256 ? lut[256] : (lut[li] + (lut[li + 1] - lut[li]) * (fl - li));
                            float ct = curve * formT;
                            xL = winL + (iconL - winL) * ct;
                            xR = winR + (iconR - winR) * ct;
                        }

                        float rowW = xR - xL;
                        int oldS = prevS[y], oldE = prevE[y];
                        uint* dstRow = pDstBase + y * bw;

                        if (rowW < 1f)
                        {
                            if (oldE >= oldS) ClearRectRaw(dstRow, oldS, oldE - oldS + 1);
                            prevS[y] = bw; prevE[y] = -1;
                            continue;
                        }

                        int ixL = (int)xL; if (ixL < 0) ixL = 0;
                        int ixR = (int)(xR + 0.999f); if (ixR >= bw) ixR = bw - 1;
                        if (ixR < ixL)
                        {
                            if (oldE >= oldS) ClearRectRaw(dstRow, oldS, oldE - oldS + 1);
                            prevS[y] = bw; prevE[y] = -1;
                            continue;
                        }

                        // Zero-redundancy wing clear: only erase pixels OUTSIDE the new [ixL..ixR] span!
                        if (oldE >= oldS)
                        {
                            if (oldS < ixL) ClearRectRaw(dstRow, oldS, Math.Min(ixL - 1, oldE) - oldS + 1);
                            if (oldE > ixR) { int rs = Math.Max(ixR + 1, oldS); ClearRectRaw(dstRow, rs, oldE - rs + 1); }
                        }

                        float fsy = vRow * srcMaxY;
                        int sy0 = (int)fsy; if (sy0 >= srcMaxY) sy0 = srcMaxY;
                        int sy1 = sy0 < srcMaxY ? sy0 + 1 : sy0;
                        uint ty8 = (uint)((fsy - sy0) * 256f);
                        uint ity8 = 256u - ty8;
                        bool useV = allowVertBlend && ty8 > 4u && sy1 != sy0;
                        uint* sr0 = pSrcU + sy0 * sw;
                        uint* sr1 = pSrcU + sy1 * sw;

                        // 16.16 fixed-point DDA + packed SWAR 2-channel bilinear (zero floats inside inner loop!)
                        int fxStep16 = (int)(srcMaxX16 / rowW);
                        int fx16 = (int)((ixL - xL) * fxStep16);

                        uint covL = aScale;
                        { float cl = 1f - (xL - ixL); if (cl < 0f) cl = 0f; else if (cl > 1f) cl = 1f; covL = (uint)(aScale * cl); }
                        uint covR = aScale;
                        { float cr = xR - (ixR - 1); if (cr < 0f) cr = 0f; else if (cr > 1f) cr = 1f; covR = (uint)(aScale * cr); }

                        for (int x = ixL; x <= ixR; x++)
                        {
                            int sx0 = fx16 >> 16;
                            uint tx8;
                            if (sx0 < 0) { sx0 = 0; tx8 = 0u; }
                            else if (sx0 >= srcMaxX) { sx0 = srcMaxX; tx8 = 0u; }
                            else tx8 = (uint)((fx16 >> 8) & 0xFF);
                            int sx1 = sx0 < srcMaxX ? sx0 + 1 : sx0;
                            uint itx8 = 256u - tx8;

                            uint p0 = sr0[sx0], p1 = sr0[sx1];
                            uint rb0 = (((p0 & 0x00FF00FFu) * itx8 + (p1 & 0x00FF00FFu) * tx8) >> 8) & 0x00FF00FFu;
                            uint ag0 = (((p0 >> 8) & 0x00FF00FFu) * itx8 + ((p1 >> 8) & 0x00FF00FFu) * tx8) & 0xFF00FF00u;
                            uint px;
                            if (useV)
                            {
                                uint q0 = sr1[sx0], q1 = sr1[sx1];
                                uint rb1 = (((q0 & 0x00FF00FFu) * itx8 + (q1 & 0x00FF00FFu) * tx8) >> 8) & 0x00FF00FFu;
                                uint ag1 = (((q0 >> 8) & 0x00FF00FFu) * itx8 + ((q1 >> 8) & 0x00FF00FFu) * tx8) & 0xFF00FF00u;
                                px = (((rb0 * ity8 + rb1 * ty8) >> 8) & 0x00FF00FFu) | (((ag0 >> 8) * ity8 + (ag1 >> 8) * ty8) & 0xFF00FF00u);
                            }
                            else
                            {
                                px = rb0 | ag0;
                            }

                            uint cov = x == ixL ? covL : (x == ixR ? covR : aScale);
                            if (cov < 256u)
                            {
                                px = (((px & 0x00FF00FFu) * cov >> 8) & 0x00FF00FFu) | ((((px >> 8) & 0x00FF00FFu) * cov) & 0xFF00FF00u);
                            }

                            dstRow[x] = px;
                            fx16 += fxStep16;
                        }

                        prevS[y] = ixL;
                        prevE[y] = ixR;
                        if (ixL < lMinX) lMinX = ixL;
                        if (ixR > lMaxX) lMaxX = ixR;
                    }

                    _bandMinX[bIdx] = lMinX;
                    _bandMaxX[bIdx] = lMaxX;
                };

                if (bands == 1)
                {
                    runBand(0);
                    curMinX = _bandMinX[0];
                    curMaxX = _bandMaxX[0];
                }
                else
                {
                    Parallel.For(0, bands, runBand);
                    for (int b = 0; b < bands; b++)
                    {
                        if (_bandMinX[b] < curMinX) curMinX = _bandMinX[b];
                        if (_bandMaxX[b] > curMaxX) curMaxX = _bandMaxX[b];
                    }
                }
            }

            _prevMinY = totalRows > 0 ? iy0 : bh;
            _prevMaxY = totalRows > 0 ? iy1 : -1;

            int dirtyL = Math.Max(0, Math.Min(_prevDirtyL, curMinX));
            int dirtyT = Math.Max(0, Math.Min(_prevDirtyT, iy0));
            int dirtyR = Math.Min(bw, Math.Max(_prevDirtyR, curMaxX + 1));
            int dirtyB = Math.Min(bh, Math.Max(_prevDirtyB, iy1 + 1));
            _prevDirtyL = curMinX; _prevDirtyT = iy0; _prevDirtyR = curMaxX + 1; _prevDirtyB = iy1 + 1;

            // Zero Marshal.Copy overhead: we already rendered directly into the pinned DIB section!
            // Use full UpdateLayeredWindow (still ~0.4-1.6ms on 144Hz) so Windows 11 DWM's
            // multi-buffered swapchain never resurrects a stale unwarped Frame 0 from outside prcDirty.
            IntPtr sdc = Native.GetDC(IntPtr.Zero);
            var ptDst = new Native.POINT { X = _boxX, Y = _boxY };
            var sz = new Native.SIZE { cx = bw, cy = bh };
            var ptSrc = _ulwSrc[0];
            var bl = _ulwBlend[0];
            Native.UpdateLayeredWindow(_hwndOverlay, sdc, ref ptDst, ref sz, _memDc, ref ptSrc, 0, ref bl, Native.ULW_ALPHA);
            Native.ReleaseDC(IntPtr.Zero, sdc);
        }

        private static float Clamp01(float v) { return v < 0f ? 0f : (v > 1f ? 1f : v); }
        private static float Lerp(float a, float b, float t) { return a + (b - a) * t; }
        private static float SmootherStep(float t) { return t * t * t * (t * (t * 6f - 15f) + 10f); }
        private static float EaseOutQuart(float t) { float u = 1f - t; return 1f - u * u * u * u; }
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
        private RectangleF _trayRect;
        private RectangleF _clockRect;
        private int _hoverIdx = -1;
        private bool _hoverTray;
        private bool _hoverClock;
        private bool _trackingLeave;
        private int _savedNativeState = -1;
        private bool _autoHideApplied;
        private bool _realTaskbarHidden;
        private readonly Font _fontClock = new Font("Segoe UI", 9.0f, FontStyle.Bold, GraphicsUnit.Point);
        private readonly Font _fontMicro = new Font("Segoe UI", 7.6f, FontStyle.Bold, GraphicsUnit.Point);
        private Action _onChanged;
        private QuickSettingsFlyout _flyout;

        // Cached lightweight tray status (0% idle CPU)
        private bool _netUp = true, _wifiOn = true, _btOn = false, _volMuted = false, _hasBatt = false, _onAc = true;
        private int _battPct = 100;
        private int _trayTick;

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
                SampleTrayStatus();
                RefreshApps();
                Render();
                Native.ShowWindow(_hwnd, Native.SW_SHOWNOACTIVATE);
                Native.SetTimer(_hwnd, TIMER_REFRESH, 1200, IntPtr.Zero);
            }
            else if (_hwnd != IntPtr.Zero)
            {
                if (_flyout != null) _flyout.Hide();
                Native.KillTimer(_hwnd, TIMER_REFRESH);
                Native.ShowWindow(_hwnd, Native.SW_HIDE);
            }
        }

        public void ToggleQuickSettings()
        {
            if (_flyout == null) _flyout = new QuickSettingsFlyout(_settings, delegate { _settings.EnableStyledTaskbar = false; ApplyVisibility(); _settings.Save(); if (_onChanged != null) _onChanged(); });
            _flyout.Toggle(_hwnd, _settings.TaskbarTopEdge);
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
            if (_flyout != null) { _flyout.Dispose(); _flyout = null; }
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
                if (Native.IsOwnProcessWindow(h)) return true;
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
                    using (var raw = ic.ToBitmap())
                        return new Bitmap(raw, 36, 36);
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
                                if (ai != null)
                                    using (var raw = ai.ToBitmap())
                                        return new Bitmap(raw, 36, 36);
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
                        SampleTrayStatus();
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
                        int my = (short)((lParam.ToInt64() >> 16) & 0xFFFF);
                        int next = -1;
                        for (int i = 0; i < _apps.Count; i++)
                            if (mx >= _apps[i].SlotRect.X && mx <= _apps[i].SlotRect.Right) { next = i; break; }
                        bool nt = _trayRect.Contains(mx, my);
                        bool nc = _clockRect.Contains(mx, my);
                        if (next != _hoverIdx || nt != _hoverTray || nc != _hoverClock)
                        {
                            _hoverIdx = next; _hoverTray = nt; _hoverClock = nc;
                            Render();
                        }
                    }
                    return IntPtr.Zero;
                case Native.WM_MOUSELEAVE:
                    _trackingLeave = false;
                    if (_hoverIdx != -1 || _hoverTray || _hoverClock) { _hoverIdx = -1; _hoverTray = false; _hoverClock = false; Render(); }
                    return IntPtr.Zero;
                case Native.WM_MOUSEWHEEL:
                    {
                        int delta = (short)((wParam.ToInt64() >> 16) & 0xFFFF);
                        CoreAudioHelper.AdjustOutputVolume(delta > 0 ? 0.04f : -0.04f);
                        SampleTrayStatus();
                        Render();
                        if (_flyout != null && _flyout.IsVisible) _flyout.Refresh();
                        return IntPtr.Zero;
                    }
                case Native.WM_LBUTTONUP:
                    {
                        int x = (short)(lParam.ToInt64() & 0xFFFF);
                        int y = (short)((lParam.ToInt64() >> 16) & 0xFFFF);
                        if (_startRect.Contains(x, y))
                        {
                            Native.SendMediaKey(Native.VK_LWIN);
                            return IntPtr.Zero;
                        }
                        if (_trayRect.Contains(x, y))
                        {
                            ToggleQuickSettings();
                            return IntPtr.Zero;
                        }
                        if (_clockRect.Contains(x, y))
                        {
                            Native.SendWinKeyCombo(Native.VK_N);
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
            Native.AppendMenuW(menu, Native.MF_POPUP, new UIntPtr((ulong)thMenu.ToInt64()), "Taskbar Styler theme (16)");

            IntPtr gMenu = Native.CreatePopupMenu();
            Native.AppendMenuW(gMenu, Native.MF_STRING | (_settings.MinimizeMode == MinimizeAnimMode.Genie ? Native.MF_CHECKED : 0), new UIntPtr(1100), "Fluid Funnel");
            Native.AppendMenuW(gMenu, Native.MF_STRING | (_settings.MinimizeMode == MinimizeAnimMode.Scale ? Native.MF_CHECKED : 0), new UIntPtr(1101), "Smooth Scale");
            Native.AppendMenuW(gMenu, Native.MF_STRING | (_settings.MinimizeMode == MinimizeAnimMode.Off ? Native.MF_CHECKED : 0), new UIntPtr(1102), "Off");
            Native.AppendMenuW(menu, Native.MF_POPUP, new UIntPtr((ulong)gMenu.ToInt64()), "Minimize animation");

            Native.AppendMenuW(menu, Native.MF_STRING, new UIntPtr(1114), "Quick Settings (Wi-Fi, Bluetooth, Win+A)");
            Native.AppendMenuW(menu, Native.MF_STRING, new UIntPtr(1115), "Open Windows Quick Settings (Win+A)");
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

            if (cmd >= 1000 && cmd < 1016) _settings.TaskbarTheme = (TaskbarThemeId)(cmd - 1000);
            else if (cmd == 1100) _settings.MinimizeMode = MinimizeAnimMode.Genie;
            else if (cmd == 1101) _settings.MinimizeMode = MinimizeAnimMode.Scale;
            else if (cmd == 1102) _settings.MinimizeMode = MinimizeAnimMode.Off;
            else if (cmd == 1114) { ToggleQuickSettings(); return; }
            else if (cmd == 1115) { Native.SendWinKeyCombo(Native.VK_A); return; }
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
            int trayW = _hasBatt ? 78 : 56;
            int clockW = 66;
            int rightClusterW = trayW + clockW + 10;
            int dockContentW = (count + 1) * slotW + 34 + rightClusterW;
            int winW = spec.FullWidth ? screenW : Math.Min(screenW - 24, Math.Max(360, dockContentW + (int)spec.FloatMargin * 2));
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
                    float startX = spec.FullWidth ? (winW - appsCenterW - rightClusterW) * 0.5f : 12f;
                    if (startX < 10f) startX = 10f;

                    if (spec.SplitPills)
                    {
                        var leftPill = new RectangleF(10f, barY, 54f, barH);
                        var midPill = new RectangleF((winW - Math.Max(140f, count * slotW + 24f)) * 0.5f, barY, Math.Max(140f, count * slotW + 24f), barH);
                        var rightPill = new RectangleF(winW - rightClusterW - 10f, barY, rightClusterW, barH);
                        DrawBarPlate(g, leftPill, spec);
                        DrawBarPlate(g, midPill, spec);
                        DrawBarPlate(g, rightPill, spec);
                        _startRect = leftPill;
                        DrawStartGlyph(g, leftPill, spec);
                        DrawAppsRow(g, midPill.X + 12f, barY, slotW, barH, spec);
                        _trayRect = new RectangleF(rightPill.X + 4f, barY + 4f, trayW, barH - 8f);
                        _clockRect = new RectangleF(_trayRect.Right + 2f, barY + 4f, clockW, barH - 8f);
                        DrawTrayCluster(g, _trayRect, spec);
                        DrawClock(g, _clockRect, spec);
                    }
                    else if (spec.BubbleItems)
                    {
                        _startRect = new RectangleF(startX, barY + 3f, slotW - 4f, barH - 6f);
                        DrawBubble(g, _startRect, spec);
                        DrawStartGlyph(g, _startRect, spec);
                        DrawAppsRow(g, _startRect.Right + 10f, barY, slotW, barH, spec);
                        var cRect = new RectangleF(_startRect.Right + 16f + count * slotW, barY + 4f, rightClusterW, barH - 8f);
                        DrawBubble(g, cRect, spec);
                        _trayRect = new RectangleF(cRect.X + 6f, cRect.Y + 2f, trayW, cRect.Height - 4f);
                        _clockRect = new RectangleF(_trayRect.Right + 2f, cRect.Y + 2f, clockW - 4f, cRect.Height - 4f);
                        DrawTrayCluster(g, _trayRect, spec);
                        DrawClock(g, _clockRect, spec);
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
                            var tray = new RectangleF(barRect.Right - rightClusterW - 6f, barY, rightClusterW + 6f, barH);
                            using (var tb = new LinearGradientBrush(tray, Color.FromArgb(255, 22, 160, 240), Color.FromArgb(255, 16, 124, 214), LinearGradientMode.Vertical))
                                g.FillRectangle(tb, tray);
                            _trayRect = new RectangleF(tray.X + 6f, barY + 4f, trayW, barH - 8f);
                            _clockRect = new RectangleF(_trayRect.Right + 2f, barY + 4f, clockW, barH - 8f);
                            DrawTrayCluster(g, _trayRect, spec);
                            DrawClock(g, _clockRect, spec);
                        }
                        else
                        {
                            _startRect = new RectangleF(startX, barY + 4f, slotW - 4f, barH - 8f);
                            DrawStartGlyph(g, _startRect, spec);
                            DrawAppsRow(g, _startRect.Right + 8f, barY, slotW, barH, spec);
                            _trayRect = new RectangleF(barRect.Right - rightClusterW - 4f, barY + 4f, trayW, barH - 8f);
                            _clockRect = new RectangleF(_trayRect.Right + 2f, barY + 4f, clockW, barH - 8f);
                            DrawTrayCluster(g, _trayRect, spec);
                            DrawClock(g, _clockRect, spec);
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
            if (spec.MinecraftHotbarStyle)
            {
                DrapeoRenderers.DrawMinecraftBevelCard(g, r, spec.BarTop, spec.Border, spec.BorderW);
                using (var grass = new SolidBrush(Color.FromArgb(255, 94, 168, 58)))
                    g.FillRectangle(grass, r.X + 2f, r.Y + 2f, r.Width - 4f, 3f);
                return;
            }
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
                if (spec.MinecraftHotbarStyle)
                {
                    // Iconic 2x2 creeper-inspired green block Start icon
                    using (var block = new SolidBrush(Color.FromArgb(255, 94, 168, 58)))
                        g.FillRectangle(block, cx - 9f, cy - 9f, 18f, 18f);
                    using (var bPen = new Pen(Color.FromArgb(255, 16, 28, 12), 1.5f))
                        g.DrawRectangle(bPen, cx - 9f, cy - 9f, 18f, 18f);
                    using (var dark = new SolidBrush(Color.FromArgb(255, 18, 28, 14)))
                    {
                        g.FillRectangle(dark, cx - 6f, cy - 5f, 4f, 4f);
                        g.FillRectangle(dark, cx + 2f, cy - 5f, 4f, 4f);
                        g.FillRectangle(dark, cx - 2f, cy - 1f, 4f, 4f);
                        g.FillRectangle(dark, cx - 4f, cy + 2f, 2f, 4f);
                        g.FillRectangle(dark, cx + 2f, cy + 2f, 2f, 4f);
                    }
                }
                else if (spec.VistaAeroStyle)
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

                if (spec.MinecraftHotbarStyle)
                {
                    var slotBox = new RectangleF(slot.X + 2f, barY + 4f, slot.Width - 4f, barH - 8f);
                    using (var well = new SolidBrush(Color.FromArgb(235, 36, 38, 34)))
                        g.FillRectangle(well, slotBox);
                    using (var inHi = new Pen(Color.FromArgb(95, 0, 0, 0), 1.4f))
                    {
                        g.DrawLine(inHi, slotBox.X, slotBox.Y, slotBox.Right, slotBox.Y);
                        g.DrawLine(inHi, slotBox.X, slotBox.Y, slotBox.X, slotBox.Bottom);
                    }
                    using (var selPen = new Pen(app.IsActive ? Color.FromArgb(255, 255, 255, 255) : (i == _hoverIdx ? Color.FromArgb(190, 126, 232, 86) : Color.FromArgb(180, 122, 126, 118)), app.IsActive ? 2.4f : 1.3f))
                        g.DrawRectangle(selPen, slotBox.X, slotBox.Y, slotBox.Width, slotBox.Height);
                }
                else if (spec.BubbleItems)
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

        private void SampleTrayStatus()
        {
            _trayTick++;
            bool wifi;
            _netUp = Native.IsNetworkConnected(out wifi);
            _wifiOn = wifi;
            CoreAudioHelper.GetOutputVolume(out _volMuted);

            Native.SYSTEM_POWER_STATUS sps;
            if (Native.GetSystemPowerStatus(out sps))
            {
                _hasBatt = sps.BatteryFlag != 128 && sps.BatteryLifePercent <= 100;
                if (_hasBatt) _battPct = sps.BatteryLifePercent;
                _onAc = sps.ACLineStatus == 1;
            }

            // Bluetooth radio probe every ~5 seconds (low overhead)
            if (_trayTick % 4 == 1)
            {
                try
                {
                    var bts = Native.QueryBluetoothDevices();
                    bool anyConn = false;
                    for (int i = 0; i < bts.Count; i++) if (bts[i].Connected) { anyConn = true; break; }
                    _btOn = anyConn;
                }
                catch { }
            }
        }

        private void DrawTrayCluster(Graphics g, RectangleF r, TaskbarThemeSpec spec)
        {
            if (_hoverTray)
            {
                using (var hp = IslandRenderers.RoundedPath(r, 8f))
                using (var hb = new SolidBrush(Color.FromArgb(46, 255, 255, 255)))
                    g.FillPath(hb, hp);
            }

            float cy = r.Y + r.Height * 0.5f;
            float x = r.X + 7f;
            Color fg = spec.TextColor;
            Color dim = Color.FromArgb(120, fg);

            // 1) Wi-Fi arcs
            using (var pen = new Pen(_netUp ? fg : dim, 1.5f))
            {
                pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round;
                g.DrawArc(pen, x + 0f, cy - 6f, 14f, 14f, 225f, 90f);
                g.DrawArc(pen, x + 2.5f, cy - 3.5f, 9f, 9f, 225f, 90f);
            }
            using (var dotB = new SolidBrush(_netUp ? (_wifiOn ? fg : spec.Accent) : dim))
                g.FillEllipse(dotB, x + 5.8f, cy + 2.6f, 2.5f, 2.5f);
            x += 19f;

            // 2) Bluetooth rune
            using (var bPen = new Pen(_btOn ? spec.Accent : Color.FromArgb(175, fg), 1.35f))
            {
                bPen.StartCap = LineCap.Round; bPen.EndCap = LineCap.Round;
                g.DrawLine(bPen, x + 4f, cy - 5.5f, x + 4f, cy + 5.5f);
                g.DrawLine(bPen, x + 4f, cy - 5.5f, x + 7.8f, cy - 2.4f);
                g.DrawLine(bPen, x + 7.8f, cy - 2.4f, x + 0.8f, cy + 2.6f);
                g.DrawLine(bPen, x + 4f, cy + 5.5f, x + 7.8f, cy + 2.4f);
                g.DrawLine(bPen, x + 7.8f, cy + 2.4f, x + 0.8f, cy - 2.6f);
            }
            x += 14f;

            // 3) Volume speaker
            using (var sb = new SolidBrush(_volMuted ? dim : fg))
            {
                var pts = new[] {
                    new PointF(x + 0f, cy - 2.5f), new PointF(x + 3.2f, cy - 2.5f),
                    new PointF(x + 6.8f, cy - 5.5f), new PointF(x + 6.8f, cy + 5.5f),
                    new PointF(x + 3.2f, cy + 2.5f), new PointF(x + 0f, cy + 2.5f)
                };
                g.FillPolygon(sb, pts);
            }
            if (!_volMuted)
            {
                using (var wp = new Pen(fg, 1.35f))
                {
                    wp.StartCap = LineCap.Round; wp.EndCap = LineCap.Round;
                    g.DrawArc(wp, x + 5f, cy - 3.6f, 6f, 7.2f, -55f, 110f);
                    g.DrawArc(wp, x + 6.8f, cy - 5.5f, 7f, 11f, -55f, 110f);
                }
            }
            else
            {
                using (var xp = new Pen(Color.FromArgb(230, 239, 68, 68), 1.5f))
                {
                    g.DrawLine(xp, x + 9f, cy - 3f, x + 13f, cy + 3f);
                    g.DrawLine(xp, x + 13f, cy - 3f, x + 9f, cy + 3f);
                }
            }
            x += 18f;

            // 4) Battery icon (laptops/tablets)
            if (_hasBatt)
            {
                var bRect = new RectangleF(x, cy - 4.5f, 15f, 9f);
                using (var bp = new Pen(fg, 1.2f))
                    g.DrawRectangle(bp, bRect.X, bRect.Y, bRect.Width, bRect.Height);
                using (var tipB = new SolidBrush(fg))
                    g.FillRectangle(tipB, bRect.Right + 1f, cy - 2f, 1.8f, 4f);
                float fillW = Math.Max(1.5f, (bRect.Width - 3f) * (_battPct / 100f));
                Color fillCol = _battPct <= 20 ? Color.FromArgb(255, 239, 68, 68) : (_onAc ? Color.FromArgb(255, 52, 211, 153) : fg);
                using (var fb = new SolidBrush(fillCol))
                    g.FillRectangle(fb, bRect.X + 1.5f, bRect.Y + 1.5f, fillW, bRect.Height - 3f);
            }
        }

        private void DrawClock(Graphics g, RectangleF r, TaskbarThemeSpec spec)
        {
            if (_hoverClock)
            {
                using (var hp = IslandRenderers.RoundedPath(r, 8f))
                using (var hb = new SolidBrush(Color.FromArgb(46, 255, 255, 255)))
                    g.FillPath(hb, hp);
            }
            var now = DateTime.Now;
            using (var tb = new SolidBrush(spec.TextColor))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString(now.ToString("HH:mm"), _fontClock, tb, new RectangleF(r.X, r.Y - 6f, r.Width, r.Height), sf);
            using (var db = new SolidBrush(Color.FromArgb(190, spec.TextColor)))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString(now.ToString("ddd dd"), _fontMicro, db, new RectangleF(r.X, r.Y + 9f, r.Width, r.Height), sf);
        }
    }

    // Native Win+A style Quick Settings Flyout anchored to the Custom Taskbar's System Tray
    internal sealed class QuickSettingsFlyout
    {
        private const string ClsName = "AvoraQuickSettingsWnd";
        private readonly IslandSettings _settings;
        private readonly Action _onRestoreTaskbar;
        private readonly List<HitRegion> _hits = new List<HitRegion>();

        private Native.WndProc _wndProc;
        private IntPtr _hwnd;
        private IntPtr _memDc, _dibBmp, _oldBmp, _dibBits;
        private int _dibW, _dibH;
        private Font _fontTitle, _fontBody, _fontSmall;
        private bool _visible;
        private bool _draggingVol, _draggingBright;
        private RectangleF _volTrack, _brightTrack;
        private int _brightCache = 70;
        private int _hoverIdx = -1;

        public bool IsVisible { get { return _visible && _hwnd != IntPtr.Zero && Native.IsWindowVisible(_hwnd); } }

        public QuickSettingsFlyout(IslandSettings settings, Action onRestoreTaskbar)
        {
            _settings = settings;
            _onRestoreTaskbar = onRestoreTaskbar;
        }

        public void Toggle(IntPtr dockHwnd, bool topEdge)
        {
            if (IsVisible) { Hide(); return; }
            Show(dockHwnd, topEdge);
        }

        public void Show(IntPtr dockHwnd, bool topEdge)
        {
            EnsureWindow();
            Render(dockHwnd, topEdge);
            _visible = true;
            Native.ShowWindow(_hwnd, 5 /* SW_SHOW */);
            Native.SetForegroundWindow(_hwnd);
        }

        public void Hide()
        {
            _visible = false;
            _draggingVol = false;
            _draggingBright = false;
            if (_hwnd != IntPtr.Zero) Native.ShowWindow(_hwnd, Native.SW_HIDE);
            FreeDib();
            Native.TrimMemory();
        }

        public void Refresh()
        {
            if (IsVisible) Render(IntPtr.Zero, _settings.TaskbarTopEdge);
        }

        private void EnsureWindow()
        {
            if (_hwnd != IntPtr.Zero) return;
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
                Native.WS_EX_LAYERED | Native.WS_EX_TOPMOST | Native.WS_EX_TOOLWINDOW,
                ClsName, "Avora Quick Settings", Native.WS_POPUP,
                0, 0, 360, 320, IntPtr.Zero, IntPtr.Zero, hInst, IntPtr.Zero);
            _fontTitle = new Font("Segoe UI", 9.6f, FontStyle.Bold, GraphicsUnit.Point);
            _fontBody = new Font("Segoe UI", 8.6f, FontStyle.Bold, GraphicsUnit.Point);
            _fontSmall = new Font("Segoe UI", 7.6f, FontStyle.Regular, GraphicsUnit.Point);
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

        private void Render(IntPtr dockHwnd, bool topEdge)
        {
            float dpi = Native.GetPrimaryDpiScale();
            const float W = 380f, H = 286f, Pad = 14f;
            int pxW = (int)Math.Ceiling((W + Pad * 2f) * dpi);
            int pxH = (int)Math.Ceiling((H + Pad * 2f) * dpi);
            EnsureDib(pxW, pxH);
            _hits.Clear();

            Color bg, cardBg, border, accent, textPri, textDim;
            float outerR, shadowOff;
            bool glassRim, mono;
            SwitcherWindowUtils.ResolvePalette(_settings, out bg, out cardBg, out border, out accent, out textPri, out textDim, out outerR, out shadowOff, out glassRim, out mono);

            bool wifi;
            bool netUp = Native.IsNetworkConnected(out wifi);
            int btConn = 0;
            try { var bts = Native.QueryBluetoothDevices(); for (int i = 0; i < bts.Count; i++) if (bts[i].Connected) btConn++; } catch { }
            bool micMuted = CoreAudioHelper.IsMicMuted();
            bool volMuted;
            float volScalar = CoreAudioHelper.GetOutputVolume(out volMuted);
            int volPct = (int)Math.Round(volScalar * 100f);
            bool brightSup;
            int bPct = Native.GetBrightnessPercent(out brightSup);
            if (brightSup) _brightCache = bPct; else bPct = _brightCache;

            Native.SYSTEM_POWER_STATUS sps;
            bool hasBatt = false, onAc = true; int battPct = 100;
            if (Native.GetSystemPowerStatus(out sps))
            {
                hasBatt = sps.BatteryFlag != 128 && sps.BatteryLifePercent <= 100;
                if (hasBatt) battPct = sps.BatteryLifePercent;
                onAc = sps.ACLineStatus == 1;
            }

            using (var bmp = new Bitmap(pxW, pxH, pxW * 4, PixelFormat.Format32bppPArgb, _dibBits))
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.ScaleTransform(dpi, dpi);

                var plate = new RectangleF(Pad, Pad, W, H);
                for (int s = 3; s >= 1; s--)
                {
                    var sr = new RectangleF(plate.X - s * 2f, plate.Y + s * 2.5f, plate.Width + s * 4f, plate.Height + s * 2f);
                    using (var sp = IslandRenderers.RoundedPath(sr, 20f))
                    using (var sb = new SolidBrush(Color.FromArgb(24 + (3 - s) * 14, 0, 0, 0)))
                        g.FillPath(sb, sp);
                }
                using (var pp = IslandRenderers.RoundedPath(plate, 18f))
                {
                    using (var pb = new SolidBrush(Color.FromArgb(246, bg)))
                        g.FillPath(pb, pp);
                    using (var pen = new Pen(Color.FromArgb(64, 255, 255, 255), 1.0f))
                        g.DrawPath(pen, pp);
                }

                // Header
                using (var tb = new SolidBrush(textPri))
                    g.DrawString("Quick Settings", _fontTitle, tb, plate.X + 16f, plate.Y + 13f);
                if (hasBatt)
                {
                    string batTxt = string.Format("{0}%{1}", battPct, onAc ? " AC" : "");
                    using (var db = new SolidBrush(textDim))
                    using (var sf = new StringFormat { Alignment = StringAlignment.Far })
                        g.DrawString(batTxt, _fontSmall, db, new RectangleF(plate.Right - 96f, plate.Y + 15f, 80f, 16f), sf);
                }

                // 2x3 Action Tiles
                string[] ids = { "qs:wifi", "qs:bt", "qs:mic", "qs:wina", "qs:winn", "qs:restore" };
                string[] titles = {
                    "Wi-Fi",
                    "Bluetooth",
                    micMuted ? "Mic Muted" : "Mic Live",
                    "Win+A",
                    "Win+N",
                    "Taskbar"
                };
                string[] subs = {
                    netUp ? (wifi ? "Connected" : "Ethernet") : "Offline",
                    btConn > 0 ? string.Format("{0} paired", btConn) : "Devices",
                    micMuted ? "Unmute" : "Mute",
                    "Quick Panel",
                    "Alerts",
                    "Restore Win"
                };
                bool[] active = { netUp, btConn > 0, !micMuted, false, false, false };

                float tileW = (W - 32f - 16f) / 3f;
                float tileH = 54f;
                for (int i = 0; i < 6; i++)
                {
                    int col = i % 3;
                    int row = i / 3;
                    var tr = new RectangleF(plate.X + 16f + col * (tileW + 8f), plate.Y + 42f + row * (tileH + 8f), tileW, tileH);
                    _hits.Add(new HitRegion(tr, ids[i]));
                    bool hov = (_hoverIdx == i);
                    Color fill = active[i] ? Color.FromArgb(hov ? 68 : 48, accent) : Color.FromArgb(hov ? 255 : 230, cardBg);
                    using (var tp = IslandRenderers.RoundedPath(tr, 12f))
                    using (var tb = new SolidBrush(fill))
                    using (var pen = new Pen(active[i] ? Color.FromArgb(145, accent) : border, 1f))
                    { g.FillPath(tb, tp); g.DrawPath(pen, tp); }

                    using (var tb = new SolidBrush(textPri))
                    using (var db = new SolidBrush(textDim))
                    using (var sf = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                    {
                        g.DrawString(titles[i], _fontBody, tb, new RectangleF(tr.X + 9f, tr.Y + 10f, tr.Width - 18f, 17f), sf);
                        g.DrawString(subs[i], _fontSmall, db, new RectangleF(tr.X + 9f, tr.Y + 28f, tr.Width - 18f, 16f), sf);
                    }
                }

                // Volume Slider
                float sy1 = plate.Y + 170f;
                var muteBtn = new RectangleF(plate.X + 16f, sy1 + 2f, 46f, 24f);
                _hits.Add(new HitRegion(muteBtn, "qs:mute"));
                using (var mp = IslandRenderers.RoundedPath(muteBtn, 8f))
                using (var mb = new SolidBrush(volMuted ? Color.FromArgb(160, 239, 68, 68) : cardBg))
                    g.FillPath(mb, mp);
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                using (var tb = new SolidBrush(textPri))
                    g.DrawString(volMuted ? "Muted" : "Vol", _fontSmall, tb, muteBtn, sf);

                _volTrack = new RectangleF(plate.X + 70f, sy1 + 8f, W - 130f, 12f);
                _hits.Add(new HitRegion(new RectangleF(_volTrack.X - 6f, sy1, _volTrack.Width + 12f, 28f), "qs:vol"));
                DrawSliderBar(g, _volTrack, volScalar, accent, cardBg);
                using (var sf = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
                using (var tb = new SolidBrush(textPri))
                    g.DrawString(volPct + "%", _fontSmall, tb, new RectangleF(plate.Right - 56f, sy1 + 2f, 40f, 24f), sf);

                // Brightness Slider
                float sy2 = plate.Y + 214f;
                using (var tb = new SolidBrush(textDim))
                    g.DrawString("Bright", _fontSmall, tb, plate.X + 18f, sy2 + 6f);
                _brightTrack = new RectangleF(plate.X + 70f, sy2 + 8f, W - 130f, 12f);
                _hits.Add(new HitRegion(new RectangleF(_brightTrack.X - 6f, sy2, _brightTrack.Width + 12f, 28f), "qs:bright"));
                DrawSliderBar(g, _brightTrack, bPct / 100f, accent, cardBg);
                using (var sf = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
                using (var tb = new SolidBrush(textPri))
                    g.DrawString(bPct + "%", _fontSmall, tb, new RectangleF(plate.Right - 56f, sy2 + 2f, 40f, 24f), sf);

                // Footer note
                using (var db = new SolidBrush(Color.FromArgb(140, textDim)))
                    g.DrawString("Click Wi-Fi or Bluetooth to pick networks/devices", _fontSmall, db, plate.X + 16f, plate.Bottom - 24f);
            }

            // Position anchored right above (or below) the custom taskbar
            Native.RECT wa = Native.GetTargetWorkArea(false);
            int winX = wa.Right - pxW - (int)(8 * dpi);
            int winY = topEdge ? (wa.Top + (int)(56 * dpi)) : (Native.GetSystemMetrics(Native.SM_CYSCREEN) - (int)(66 * dpi) - pxH);
            if (dockHwnd != IntPtr.Zero)
            {
                Native.RECT dr;
                if (Native.GetWindowRect(dockHwnd, out dr))
                {
                    winX = Math.Max(wa.Left + 8, Math.Min(wa.Right - pxW - 8, dr.Right - pxW + (int)(Pad * dpi)));
                    winY = topEdge ? (dr.Bottom + 4) : (dr.Top - pxH + (int)(6 * dpi));
                }
            }

            IntPtr sdc = Native.GetDC(IntPtr.Zero);
            var dst = new Native.POINT { X = winX, Y = winY };
            var sz = new Native.SIZE { cx = pxW, cy = pxH };
            var src = new Native.POINT { X = 0, Y = 0 };
            var bl = new Native.BLENDFUNCTION { BlendOp = Native.AC_SRC_OVER, SourceConstantAlpha = 255, AlphaFormat = Native.AC_SRC_ALPHA };
            Native.UpdateLayeredWindow(_hwnd, sdc, ref dst, ref sz, _memDc, ref src, 0, ref bl, Native.ULW_ALPHA);
            Native.ReleaseDC(IntPtr.Zero, sdc);
        }

        private static void DrawSliderBar(Graphics g, RectangleF r, float frac, Color accent, Color trackBg)
        {
            frac = Math.Max(0f, Math.Min(1f, frac));
            using (var tp = IslandRenderers.RoundedPath(r, r.Height * 0.5f))
            using (var tb = new SolidBrush(Color.FromArgb(190, trackBg)))
                g.FillPath(tb, tp);
            float fw = Math.Max(r.Height, r.Width * frac);
            var fr = new RectangleF(r.X, r.Y, fw, r.Height);
            using (var fp = IslandRenderers.RoundedPath(fr, r.Height * 0.5f))
            using (var fb = new SolidBrush(accent))
                g.FillPath(fb, fp);
        }

        private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            switch (msg)
            {
                case Native.WM_ACTIVATE:
                    if ((wParam.ToInt64() & 0xFFFF) == Native.WA_INACTIVE) Hide();
                    return IntPtr.Zero;
                case Native.WM_KEYDOWN:
                    if (wParam.ToInt32() == Native.VK_ESCAPE) { Hide(); return IntPtr.Zero; }
                    break;
                case Native.WM_LBUTTONDOWN:
                    {
                        float dpi = Native.GetPrimaryDpiScale();
                        float x = (short)(lParam.ToInt64() & 0xFFFF) / dpi;
                        float y = (short)((lParam.ToInt64() >> 16) & 0xFFFF) / dpi;
                        if (Math.Abs(y - (_volTrack.Y + 6f)) < 16f && x >= _volTrack.X - 6f && x <= _volTrack.Right + 6f)
                        {
                            _draggingVol = true;
                            CoreAudioHelper.SetOutputVolume((x - _volTrack.X) / Math.Max(1f, _volTrack.Width));
                            Render(IntPtr.Zero, _settings.TaskbarTopEdge);
                            return IntPtr.Zero;
                        }
                        if (Math.Abs(y - (_brightTrack.Y + 6f)) < 16f && x >= _brightTrack.X - 6f && x <= _brightTrack.Right + 6f)
                        {
                            _draggingBright = true;
                            int pct = (int)Math.Round(Math.Max(10f, Math.Min(100f, ((x - _brightTrack.X) / Math.Max(1f, _brightTrack.Width)) * 100f)));
                            _brightCache = pct;
                            Native.SetBrightnessPercent(pct);
                            Render(IntPtr.Zero, _settings.TaskbarTopEdge);
                            return IntPtr.Zero;
                        }
                        return IntPtr.Zero;
                    }
                case Native.WM_MOUSEMOVE:
                    {
                        float dpi = Native.GetPrimaryDpiScale();
                        float x = (short)(lParam.ToInt64() & 0xFFFF) / dpi;
                        float y = (short)((lParam.ToInt64() >> 16) & 0xFFFF) / dpi;
                        if (_draggingVol)
                        {
                            CoreAudioHelper.SetOutputVolume((x - _volTrack.X) / Math.Max(1f, _volTrack.Width));
                            Render(IntPtr.Zero, _settings.TaskbarTopEdge);
                            return IntPtr.Zero;
                        }
                        if (_draggingBright)
                        {
                            int pct = (int)Math.Round(Math.Max(10f, Math.Min(100f, ((x - _brightTrack.X) / Math.Max(1f, _brightTrack.Width)) * 100f)));
                            _brightCache = pct;
                            Native.SetBrightnessPercent(pct);
                            Render(IntPtr.Zero, _settings.TaskbarTopEdge);
                            return IntPtr.Zero;
                        }
                        int hov = -1;
                        for (int i = 0; i < 6 && i < _hits.Count; i++)
                            if (_hits[i].Rect.Contains(x, y)) { hov = i; break; }
                        if (hov != _hoverIdx) { _hoverIdx = hov; Render(IntPtr.Zero, _settings.TaskbarTopEdge); }
                        return IntPtr.Zero;
                    }
                case Native.WM_LBUTTONUP:
                    {
                        if (_draggingVol || _draggingBright) { _draggingVol = false; _draggingBright = false; return IntPtr.Zero; }
                        float dpi = Native.GetPrimaryDpiScale();
                        float x = (short)(lParam.ToInt64() & 0xFFFF) / dpi;
                        float y = (short)((lParam.ToInt64() >> 16) & 0xFFFF) / dpi;
                        for (int i = 0; i < _hits.Count; i++)
                        {
                            if (!_hits[i].Rect.Contains(x, y)) continue;
                            string id = _hits[i].Id;
                            if (id == "qs:wifi") { Hide(); try { Process.Start(new ProcessStartInfo("ms-availablenetworks:") { UseShellExecute = true }); } catch { try { Process.Start(new ProcessStartInfo("ms-settings:network-wifi") { UseShellExecute = true }); } catch { } } return IntPtr.Zero; }
                            if (id == "qs:bt") { Hide(); try { Process.Start(new ProcessStartInfo("ms-settings:bluetooth") { UseShellExecute = true }); } catch { } return IntPtr.Zero; }
                            if (id == "qs:mic") { CoreAudioHelper.ToggleMicMute(); Render(IntPtr.Zero, _settings.TaskbarTopEdge); return IntPtr.Zero; }
                            if (id == "qs:mute") { CoreAudioHelper.ToggleOutputMute(); Render(IntPtr.Zero, _settings.TaskbarTopEdge); return IntPtr.Zero; }
                            if (id == "qs:wina") { Hide(); Native.SendWinKeyCombo(Native.VK_A); return IntPtr.Zero; }
                            if (id == "qs:winn") { Hide(); Native.SendWinKeyCombo(Native.VK_N); return IntPtr.Zero; }
                            if (id == "qs:restore") { Hide(); if (_onRestoreTaskbar != null) _onRestoreTaskbar(); return IntPtr.Zero; }
                        }
                        return IntPtr.Zero;
                    }
            }
            return Native.DefWindowProcW(hWnd, msg, wParam, lParam);
        }

        public void Dispose()
        {
            Hide();
            if (_hwnd != IntPtr.Zero) { Native.DestroyWindow(_hwnd); _hwnd = IntPtr.Zero; }
            if (_fontTitle != null) { _fontTitle.Dispose(); _fontTitle = null; }
            if (_fontBody != null) { _fontBody.Dispose(); _fontBody = null; }
            if (_fontSmall != null) { _fontSmall.Dispose(); _fontSmall = null; }
        }
    }
}
