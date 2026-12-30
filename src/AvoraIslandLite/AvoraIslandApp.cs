using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;

namespace AvoraIslandLite
{
    internal sealed class HitRegion
    {
        public RectangleF Rect;
        public string Id;
        public HitRegion(RectangleF rect, string id) { Rect = rect; Id = id; }
    }

    internal static class Program
    {
        public static Action OpenStudioRequested;
        public static Action QuitAllRequested;
        public static Action<string, string> ThemeChanged;
        public static Action<bool> AutoHideChanged;
        public static Func<bool> ExternalKeepVisible;

#if !AVORA_HOSTED
        [STAThread]
        private static void Main(string[] args)
        {
            RunInProcess(args, true);
        }
#endif

        public static void RunInProcess(string[] args, bool manageProcessHooks = false)
        {
            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (string.Equals(args[i], "--restore-taskbar", StringComparison.OrdinalIgnoreCase))
                    {
                        TaskbarStylerOverlay.RestoreAllNativeTaskbars(-1);
                        GenieAnimator.RestoreSystemMinimizeAnimation();
                        return;
                    }
                    if (string.Equals(args[i], "--quit", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(args[i], "--close", StringComparison.OrdinalIgnoreCase))
                    {
                        IntPtr existing = Native.FindWindowW("AvoraIslandLiteWnd", null);
                        if (existing != IntPtr.Zero)
                            Native.PostMessageW(existing, Native.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                        return;
                    }
                }
            }

            if (manageProcessHooks)
            {
                AppDomain.CurrentDomain.ProcessExit += delegate { TaskbarStylerOverlay.RestoreAllNativeTaskbars(-1); GenieAnimator.RestoreSystemMinimizeAnimation(); };
                AppDomain.CurrentDomain.UnhandledException += delegate { TaskbarStylerOverlay.RestoreAllNativeTaskbars(-1); GenieAnimator.RestoreSystemMinimizeAnimation(); };
                Native.EnablePerMonitorDpi();
            }
            var app = new AvoraIslandApp(args);
            app.Run();
        }
    }

    internal sealed class AvoraIslandApp
    {
        private const string WindowClassName = "AvoraIslandLiteWnd";
        private static readonly IntPtr TIMER_ANIM = new IntPtr(1);
        private static readonly IntPtr TIMER_SLOW = new IntPtr(2);
        private static readonly IntPtr TIMER_OUTSIDE_CLICK = new IntPtr(3);
        private static readonly IntPtr TIMER_AUTO_HIDE = new IntPtr(4);
        private static readonly IntPtr TIMER_GLASS = new IntPtr(5);
        private const int HOTKEY_TOGGLE = 0xA401;
        private const int HOTKEY_MIC = 0xA402;
        private const int HOTKEY_RESTORE_TB = 0xA403;
        private const int HOTKEY_QUIT_ALL = 0xA404;

        // Menu command IDs
        private const uint CMD_PIN = 100;
        private const uint CMD_OPEN_STUDIO = 101;
        private const uint CMD_HIDE = 102;
        private const uint CMD_EXIT = 103;
        private const uint CMD_TOG_WEATHER = 104;
        private const uint CMD_TOG_PRIVACY = 105;
        private const uint CMD_TOG_SPECTRUM = 106;
        private const uint CMD_TOG_PILL_LYRICS = 107;
        private const uint CMD_TOG_RINGS = 108;
        private const uint CMD_TOG_SECONDS = 109;
        private const uint CMD_TOG_12H = 110;
        private const uint CMD_TOG_WEEK_MON = 111;
        private const uint CMD_TOG_FOLLOW_MOUSE = 112;
        private const uint CMD_TOG_REACT_CLOCK = 113;
        private const uint CMD_TOG_AQI = 114;
        private const uint CMD_TOG_TINT = 115;
        private const uint CMD_CLEAR_LYRICS = 116;
        private const uint CMD_FOCUS_25 = 120;
        private const uint CMD_FOCUS_5 = 121;
        private const uint CMD_FOCUS_STOP = 122;
        private const uint CMD_KINETIC = 123;
        private const uint CMD_TASKBAR_TOG = 124;
        private const uint CMD_GENIE_DEMO = 125;
        private const uint CMD_ALTTAB_TOG = 126;
        private const uint CMD_DESKTOP_TOG = 127;
        private const uint CMD_ALTTAB_DEMO = 128;
        private const uint CMD_DESKTOP_DEMO = 129;
        private const uint CMD_QUICK_SETTINGS = 130;
        private const uint CMD_TOG_AUTO_HIDE = 131;

        private const uint CMD_THEME_BASE = 200;
        private const uint CMD_LOOK_BASE = 250;
        private const uint CMD_TB_BASE = 900;
        private const uint CMD_CHAR_BASE = 300;
        private const uint CMD_POS_BASE = 400;
        private const uint CMD_OPACITY_BASE = 500;
        private const uint CMD_MATERIAL_BASE = 550;
        private const uint CMD_SPEC_BASE = 600;
        private const uint CMD_PROG_BASE = 650;
        private const uint CMD_ANIM_BASE = 700;
        private const uint CMD_SCALE_BASE = 750;
        private const uint CMD_AQI_BASE = 800;
        private const uint CMD_SYNC_BASE = 850;

        private readonly IslandSettings _settings;
        private readonly SystemTelemetry _telemetry = new SystemTelemetry();
        private readonly WeatherSnapshot _weather = new WeatherSnapshot();
        private readonly AirQualitySnapshot _aqi = new AirQualitySnapshot();
        private readonly LyricsEngine _lyrics = new LyricsEngine();
        private readonly DownloadTracker _downloads = new DownloadTracker();
        private readonly List<ClipEntry> _clips = new List<ClipEntry>();
        private List<BluetoothDeviceInfo> _btDevices = new List<BluetoothDeviceInfo>();
        private readonly List<HitRegion> _hits = new List<HitRegion>();
        private readonly RenderContext _ctx = new RenderContext();
        private readonly KineticLyricsOverlay _kinetic = new KineticLyricsOverlay();
        private readonly GenieAnimator _genie = new GenieAnimator();
        private TaskbarStylerOverlay _taskbar;
        private SwitcherHookManager _switcherHook;
        private AltTabSwitcherOverlay _altTab;
        private DesktopSwitcherOverlay _desktopSwitcher;

        private Native.WndProc _wndProcKeepAlive;
        private IntPtr _hwnd;
        private float _dpi = 1.0f;
        private int _lastDayOfYear;

        // Reused layered-window DIB buffer & frosted noise brush (zero per-frame allocs!)
        private IntPtr _memDc, _dibBmp, _oldBmp, _dibBits;
        private int _dibW, _dibH;
        private TextureBrush _noiseBrush;
        private Bitmap _noiseBmp;

        private Font _fontTime, _fontTitle, _fontBody, _fontSmall, _fontMicro, _fontBig, _fontMono;

        // Spring physics state
        private bool _expanded, _hovering, _trackingLeave, _animRunning, _animPeriodActive;
        private bool _outsideTimerActive, _prevAnyMouseDown, _inContextMenu;
        private bool _autoHideTimerActive, _autoHiddenByEdge, _manuallyHidden;
        private bool _leftOrbWasVisBeforeAutoHide, _rightOrbWasVisBeforeAutoHide;
        private long _lastHoverEdgeQpc;
        private long _expandedAtQpc;
        private IntPtr _leftOrbHwnd, _rightOrbHwnd;
        private long _nextOrbProbeQpc;
        private int _lastLeftOrbX = int.MinValue, _lastLeftOrbY = int.MinValue;
        private int _lastRightOrbX = int.MinValue, _lastRightOrbY = int.MinValue;
        private long _qpcFreq, _lastQpc;
        private float _curW = 240f, _curH = 36f, _curR = 18f;
        private float _velW, _velH, _velR;
        private float _expandT;
        private IslandTab _tab = IslandTab.Dash;

        // Live runtime state
        private string _nowPlayingTitle = "", _nowPlayingSrc = "";
        private bool _camActive, _micActive, _micMuted;
        private float _audioPeak;
        private float[] _bars = new float[8];
        private int _slowTick;
        private int _lastMinute = -1;
        private float _clockPulse;
        private float _phase;
        private float _lastVolToastAlpha, _lastVolScalar;
        private bool _lastVolMuted;
        private float _lastBrightToastAlpha;
        private int _lastBrightPct = 70;
        private string _dragSliderId;
        private RectangleF _dragSliderRect;
        private string _hoverId;
        private string _pressedId;
        private readonly Dictionary<string, float> _hoverMix = new Dictionary<string, float>();
        private string _qaToastId;
        private string _qaToastText;
        private float _qaToastAlpha;
        private readonly IslandLiquidGlassEngine _liquidGlass = new IslandLiquidGlassEngine();
        private bool _glassTimerActive;
        private float _glassLightNx = -0.52f, _glassLightNy = -0.68f;
        private float _glassTargetLightNx = -0.52f, _glassTargetLightNy = -0.68f;
        private long _lastBrightWriteQpc;
        private readonly object _brightWriteLock = new object();
        private int _pendingBrightWrite = -1;
        private bool _brightWorkerActive;
        private bool _focusRunning;
        private DateTime _focusEndUtc;
        private bool _startKinetic;
        private bool _startGenieDemo;
        private bool _startAltTabDemo;
        private bool _startDesktopDemo;

        // Geometry constants (DIPs, scaled by ScalePercent)
        private const float ShadowPad = 14f;
        private const float CompactWBase = 240f;
        private const float CompactWLyrics = 330f;
        private const float CompactH = 36f;
        private const float ExpandedW = 584f;
        private const float ExpandedH = 278f;

        public AvoraIslandApp(string[] args)
        {
            _settings = IslandSettings.Load();
            _lastDayOfYear = DateTime.Now.DayOfYear;
            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (args[i] == "--expand") _expanded = true;
                    else if (args[i] == "--focus") { _focusRunning = true; _focusEndUtc = DateTime.UtcNow.AddMinutes(25); }
                    else if (args[i] == "--kinetic") { _tab = IslandTab.Media; _startKinetic = true; }
                    else if (args[i] == "--taskbar") { _settings.EnableStyledTaskbar = true; }
                    else if (args[i] == "--genie-demo") { _startGenieDemo = true; }
                    else if (args[i] == "--alttab-demo") { _startAltTabDemo = true; }
                    else if (args[i] == "--desktop-demo") { _startDesktopDemo = true; }
                    else if (args[i] == "--tb-theme" && i + 1 < args.Length)
                    {
                        TaskbarThemeId tt;
                        if (Enum.TryParse(args[i + 1], true, out tt)) { _settings.TaskbarTheme = tt; _settings.EnableStyledTaskbar = true; }
                    }
                    else if (args[i] == "--tab" && i + 1 < args.Length)
                    {
                        int ti;
                        IslandTab parsed;
                        if (int.TryParse(args[i + 1], out ti) && ti >= 0 && ti <= 14) _tab = (IslandTab)ti;
                        else if (Enum.TryParse(args[i + 1], true, out parsed)) _tab = parsed;
                    }
                    else if (args[i] == "--look" && i + 1 < args.Length)
                    {
                        DrapeoLook dl;
                        if (Enum.TryParse(args[i + 1], true, out dl)) _settings.Look = dl;
                    }
                    else if (args[i] == "--theme" && i + 1 < args.Length)
                    {
                        IslandThemeId th;
                        if (Enum.TryParse(args[i + 1], true, out th)) _settings.Theme = th;
                    }
                    else if (args[i] == "--character" && i + 1 < args.Length)
                    {
                        ClockCharacter cc;
                        if (Enum.TryParse(args[i + 1], true, out cc)) _settings.Character = cc;
                    }
                    else if (args[i] == "--material" && i + 1 < args.Length)
                    {
                        BackdropMaterial bm;
                        if (Enum.TryParse(args[i + 1], true, out bm)) _settings.Material = bm;
                    }
                    else if (args[i] == "--spectrum" && i + 1 < args.Length)
                    {
                        SpectrumStyle ss;
                        if (Enum.TryParse(args[i + 1], true, out ss)) _settings.Spectrum = ss;
                    }
                    else if (args[i] == "--progress" && i + 1 < args.Length)
                    {
                        ProgressBarStyle ps;
                        if (Enum.TryParse(args[i + 1], true, out ps)) _settings.ProgressStyle = ps;
                    }
                }
            }
            if (_settings.PinExpanded) _expanded = true;
            float cw = GetCompactTargetW();
            _curW = _expanded ? ExpandedW : cw;
            _curH = _expanded ? ExpandedH : CompactH;
            _curR = _expanded ? 24f : CompactH * 0.5f;
            _expandT = _expanded ? 1f : 0f;
            Native.QueryPerformanceFrequency(out _qpcFreq);
        }

        private float GetCompactTargetW()
        {
            return (_settings.ShowCollapsedLyrics && !string.IsNullOrEmpty(_nowPlayingTitle)) ? CompactWLyrics : CompactWBase;
        }

        private float EffScale()
        {
            return _dpi * (_settings.ScalePercent / 100f);
        }

        public void Run()
        {
            _dpi = Native.GetPrimaryDpiScale();
            CreateFontsAndNoise();

            _wndProcKeepAlive = WndProc;
            IntPtr hInst = Native.GetModuleHandleW(null);
            var wc = new Native.WNDCLASSEXW
            {
                cbSize = (uint)Marshal.SizeOf(typeof(Native.WNDCLASSEXW)),
                lpfnWndProc = _wndProcKeepAlive,
                hInstance = hInst,
                hCursor = Native.LoadCursorW(IntPtr.Zero, new IntPtr(Native.IDC_ARROW)),
                lpszClassName = WindowClassName
            };
            Native.RegisterClassExW(ref wc);

            float sc = EffScale();
            int initW = (int)Math.Ceiling((_curW + ShadowPad * 2f) * sc);
            int initH = (int)Math.Ceiling((_curH + ShadowPad * 2f) * sc);
            _hwnd = Native.CreateWindowExW(
                Native.WS_EX_LAYERED | Native.WS_EX_TOPMOST | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | Native.WS_EX_ACCEPTFILES,
                WindowClassName,
                "Avora Island Lite",
                Native.WS_POPUP,
                0, 0, initW, initH,
                IntPtr.Zero, IntPtr.Zero, hInst, IntPtr.Zero);

            if (_hwnd == IntPtr.Zero) return;
            IslandLiquidGlassEngine.RegisterExcludedWindow(_hwnd);

            Native.DragAcceptFiles(_hwnd, true);
            Native.AddClipboardFormatListener(_hwnd);
            Native.RegisterHotKey(_hwnd, HOTKEY_TOGGLE, Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_NOREPEAT, Native.VK_D);
            Native.RegisterHotKey(_hwnd, HOTKEY_MIC, Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_NOREPEAT, Native.VK_M);
            Native.RegisterHotKey(_hwnd, HOTKEY_RESTORE_TB, Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_SHIFT | Native.MOD_NOREPEAT, 0x54 /* T */);
#if !AVORA_HOSTED
            Native.RegisterHotKey(_hwnd, HOTKEY_QUIT_ALL, Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_SHIFT | Native.MOD_NOREPEAT, 0x51 /* Q */);
#endif

            _telemetry.Sample();
            _downloads.Refresh();
            RefreshMediaAndPrivacy();
            SyncBrightnessAsync();
            KickWeatherAndAqi();
            if (_tab == IslandTab.Bluetooth) _btDevices = Native.QueryBluetoothDevices();

            RenderFrame();
            Native.ShowWindow(_hwnd, Native.SW_SHOWNOACTIVATE);
            Native.SetTimer(_hwnd, TIMER_SLOW, 1000, IntPtr.Zero);
            SyncAutoHideTimer();
            SyncGlassTimer();

            _taskbar = new TaskbarStylerOverlay(_settings, _genie, delegate { RequestAsyncRefresh(); });
            _genie.Start(_settings.MinimizeMode, _settings.GenieDurationMs, _taskbar.LocateTargetForWindow);
            _taskbar.ApplyVisibility();

            _altTab = new AltTabSwitcherOverlay(_hwnd, _settings);
            _desktopSwitcher = new DesktopSwitcherOverlay(_settings);
            _switcherHook = new SwitcherHookManager(_hwnd, _settings, delegate { return _altTab != null && _altTab.IsActive; });
            _switcherHook.Sync();

            if (_startKinetic)
            {
                var pal = ThemePalette.Get(_settings.Theme);
                _kinetic.Toggle(_nowPlayingTitle, _nowPlayingSrc, _lyrics, _settings.LyricsOffsetMs, pal.Accent, null);
            }
            if (_startGenieDemo) _genie.PreviewDemo();
            if (_startAltTabDemo) _altTab.PreviewDemo();
            if (_startDesktopDemo) _desktopSwitcher.PreviewDemo();
            Native.TrimMemory();

            Native.MSG msg;
            while (Native.GetMessageW(out msg, IntPtr.Zero, 0, 0) > 0)
            {
                Native.TranslateMessage(ref msg);
                Native.DispatchMessageW(ref msg);
            }
        }

        private void CreateFontsAndNoise()
        {
            _fontTime = new Font("Segoe UI", 9.6f, FontStyle.Bold, GraphicsUnit.Point);
            _fontTitle = new Font("Segoe UI", 11.4f, FontStyle.Bold, GraphicsUnit.Point);
            _fontBody = new Font("Segoe UI", 8.8f, FontStyle.Regular, GraphicsUnit.Point);
            _fontSmall = new Font("Segoe UI", 7.8f, FontStyle.Regular, GraphicsUnit.Point);
            _fontMicro = new Font("Segoe UI", 7.0f, FontStyle.Bold, GraphicsUnit.Point);
            _fontBig = new Font("Segoe UI", 17.5f, FontStyle.Bold, GraphicsUnit.Point);
            _fontMono = new Font("Consolas", 8.1f, FontStyle.Regular, GraphicsUnit.Point);

            // Silky ultra-subtle frosted acrylic grain tile (9 KB, alpha 1..3 so zero grit!)
            _noiseBmp = new Bitmap(48, 48, PixelFormat.Format32bppPArgb);
            var rnd = new Random(47);
            for (int y = 0; y < 48; y++)
            {
                for (int x = 0; x < 48; x++)
                {
                    int v = rnd.Next(2) == 0 ? 255 : 180;
                    _noiseBmp.SetPixel(x, y, Color.FromArgb(rnd.Next(1, 4), v, v, v));
                }
            }
            _noiseBrush = new TextureBrush(_noiseBmp, WrapMode.Tile);
        }

        private void EnsureDib(int w, int h)
        {
            if (_dibBmp != IntPtr.Zero && _dibW == w && _dibH == h) return;
            if (_memDc == IntPtr.Zero)
            {
                IntPtr sdc = Native.GetDC(IntPtr.Zero);
                _memDc = Native.CreateCompatibleDC(sdc);
                Native.ReleaseDC(IntPtr.Zero, sdc);
            }
            if (_oldBmp != IntPtr.Zero) { Native.SelectObject(_memDc, _oldBmp); _oldBmp = IntPtr.Zero; }
            if (_dibBmp != IntPtr.Zero) { Native.DeleteObject(_dibBmp); _dibBmp = IntPtr.Zero; }

            var bi = new Native.BITMAPINFO();
            bi.bmiHeader.biSize = (uint)Marshal.SizeOf(typeof(Native.BITMAPINFOHEADER));
            bi.bmiHeader.biWidth = w;
            bi.bmiHeader.biHeight = -h;
            bi.bmiHeader.biPlanes = 1;
            bi.bmiHeader.biBitCount = 32;
            bi.bmiHeader.biCompression = Native.BI_RGB;

            _dibBmp = Native.CreateDIBSection(_memDc, ref bi, Native.DIB_RGB_COLORS, out _dibBits, IntPtr.Zero, 0);
            _oldBmp = Native.SelectObject(_memDc, _dibBmp);
            _dibW = w;
            _dibH = h;
        }

        private void RequestAsyncRefresh()
        {
            if (_hwnd != IntPtr.Zero)
                Native.PostMessageW(_hwnd, Native.WM_APP_REFRESH, IntPtr.Zero, IntPtr.Zero);
        }

        private void KickWeatherAndAqi()
        {
            if (_settings.EnableAirQuality && !double.IsNaN(_settings.LastLat) && !double.IsNaN(_settings.LastLon))
            {
                _aqi.RefreshAsync(_settings.LastLat, _settings.LastLon, delegate { RequestAsyncRefresh(); });
            }
            if (_settings.ShowWeather)
            {
                _weather.RefreshAsync(delegate
                {
                    if (!double.IsNaN(_weather.Latitude) && !double.IsNaN(_weather.Longitude))
                    {
                        _settings.LastLat = _weather.Latitude;
                        _settings.LastLon = _weather.Longitude;
                        _settings.Save();
                    }
                    if (_settings.EnableAirQuality && !_aqi.Loaded)
                        _aqi.RefreshAsync(_weather.Latitude, _weather.Longitude, delegate { RequestAsyncRefresh(); });
                    RequestAsyncRefresh();
                });
            }
            else if (_settings.EnableAirQuality && !_aqi.Loaded)
            {
                _aqi.RefreshAsync(_settings.LastLat, _settings.LastLon, delegate { RequestAsyncRefresh(); });
            }
        }
        private void StartAnim()
        {
            if (_animRunning) return;
            _animRunning = true;
            if (!_animPeriodActive) { Native.timeBeginPeriod(1); _animPeriodActive = true; }
            Native.QueryPerformanceCounter(out _lastQpc);
            Native.SetTimer(_hwnd, TIMER_ANIM, 8, IntPtr.Zero);
        }

        private void StopAnim()
        {
            if (!_animRunning) return;
            _animRunning = false;
            Native.KillTimer(_hwnd, TIMER_ANIM);
            if (_animPeriodActive) { Native.timeEndPeriod(1); _animPeriodActive = false; }
            if (!_expanded) Native.TrimMemory();
        }

        private static bool IsAnyMouseButtonDown()
        {
            return (Native.GetAsyncKeyState(Native.VK_LBUTTON) & 0x8000) != 0 ||
                   (Native.GetAsyncKeyState(Native.VK_RBUTTON) & 0x8000) != 0;
        }

        private void SetOutsideClickTimer(bool enable)
        {
            if (_hwnd == IntPtr.Zero) return;
            if (enable && !_outsideTimerActive)
            {
                _prevAnyMouseDown = IsAnyMouseButtonDown();
                Native.SetTimer(_hwnd, TIMER_OUTSIDE_CLICK, 50, IntPtr.Zero);
                _outsideTimerActive = true;
            }
            else if (!enable && _outsideTimerActive)
            {
                Native.KillTimer(_hwnd, TIMER_OUTSIDE_CLICK);
                _outsideTimerActive = false;
            }
        }

        private void OnOutsideClickTick()
        {
            if (!_expanded) { SetOutsideClickTimer(false); return; }
            if (_settings.PinExpanded || _inContextMenu || _dragSliderId != null)
            {
                _prevAnyMouseDown = IsAnyMouseButtonDown();
                return;
            }
            long now;
            Native.QueryPerformanceCounter(out now);
            bool down = IsAnyMouseButtonDown();
            if (down && !_prevAnyMouseDown && (now - _expandedAtQpc) >= (_qpcFreq * 180 / 1000))
            {
                Native.POINT pt;
                Native.RECT wr;
                if (Native.GetCursorPos(out pt) && Native.GetWindowRect(_hwnd, out wr))
                {
                    float sc = EffScale();
                    int pad = (int)Math.Round(ShadowPad * sc);
                    int visL = wr.Left + pad;
                    int visR = wr.Right - pad;
                    int visT = wr.Top + (int)Math.Round((ShadowPad - 2f) * sc);
                    int visB = wr.Bottom - pad;
                    if (pt.X < visL || pt.X > visR || pt.Y < visT || pt.Y > visB)
                    {
                        SetExpanded(false);
                        _prevAnyMouseDown = down;
                        return;
                    }
                }
            }
            _prevAnyMouseDown = down;
        }

        private void SetExpanded(bool expand)
        {
            if (_expanded == expand) return;
            _expanded = expand;
            if (expand)
            {
                Native.QueryPerformanceCounter(out _expandedAtQpc);
                SetOutsideClickTimer(true);
            }
            else
            {
                SetOutsideClickTimer(false);
            }
            // Start the spring animation & orb sync IMMEDIATELY (0ms latency!)
            StartAnim();
            OnAnimTick();
            if (expand)
            {
                System.Threading.ThreadPool.QueueUserWorkItem(delegate
                {
                    try { _telemetry.Sample(); } catch { }
                    try { _downloads.Refresh(); } catch { }
                    try { bool sup; int cur = Native.GetBrightnessPercent(out sup); if (sup && cur >= 0) _lastBrightPct = cur; } catch { }
                    try { if (_tab == IslandTab.Bluetooth) _btDevices = Native.QueryBluetoothDevices(); } catch { }
                    RequestAsyncRefresh();
                });
                KickWeatherAndAqi();
            }
        }

        private const uint SWP_NOZORDER_FLAG = 0x0004;

        [StructLayout(LayoutKind.Sequential)]
        private struct WINDOWPOS
        {
            public IntPtr hwnd;
            public IntPtr hwndInsertAfter;
            public int x, y, cx, cy;
            public uint flags;
        }

        private void KeepOnTop()
        {
            if (_hwnd == IntPtr.Zero || _autoHiddenByEdge || _manuallyHidden || !Native.IsWindowVisible(_hwnd)) return;
            Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, 0, 0, 0, 0,
                Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
            uint orbFlags = Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_ASYNCWINDOWPOS;
            if (_leftOrbHwnd != IntPtr.Zero && Native.IsWindowVisible(_leftOrbHwnd))
                Native.SetWindowPos(_leftOrbHwnd, Native.HWND_TOPMOST, 0, 0, 0, 0, orbFlags);
            if (_rightOrbHwnd != IntPtr.Zero && Native.IsWindowVisible(_rightOrbHwnd))
                Native.SetWindowPos(_rightOrbHwnd, Native.HWND_TOPMOST, 0, 0, 0, 0, orbFlags);
        }

        private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            switch (msg)
            {
                case Native.WM_WINDOWPOSCHANGING:
                    if (!_autoHiddenByEdge && !_manuallyHidden && lParam != IntPtr.Zero)
                    {
                        var wp = (WINDOWPOS)Marshal.PtrToStructure(lParam, typeof(WINDOWPOS));
                        if ((wp.flags & SWP_NOZORDER_FLAG) == 0 && wp.hwndInsertAfter != Native.HWND_TOPMOST)
                        {
                            wp.hwndInsertAfter = Native.HWND_TOPMOST;
                            Marshal.StructureToPtr(wp, lParam, false);
                        }
                    }
                    return IntPtr.Zero;

                case Native.WM_MOUSEACTIVATE:
                    return new IntPtr(Native.MA_NOACTIVATE);

                case Native.WM_SETCURSOR:
                    Native.SetCursor(Native.LoadCursorW(IntPtr.Zero, new IntPtr(Native.IDC_HAND)));
                    return new IntPtr(1);

                case Native.WM_TIMER:
                    if (wParam == TIMER_ANIM) OnAnimTick();
                    else if (wParam == TIMER_SLOW) OnSlowTick();
                    else if (wParam == TIMER_OUTSIDE_CLICK) OnOutsideClickTick();
                    else if (wParam == TIMER_AUTO_HIDE) OnAutoHideTick();
                    else if (wParam == TIMER_GLASS) OnGlassRefreshTick();
                    return IntPtr.Zero;

                case Native.WM_LBUTTONDOWN:
                    {
                        if (_expanded)
                        {
                            int x = (short)(lParam.ToInt64() & 0xFFFF);
                            int y = (short)((lParam.ToInt64() >> 16) & 0xFFFF);
                            float sc = EffScale();
                            float xDip = x / sc, yDip = y / sc;
                            string sid; RectangleF sRect;
                            if (FindSliderHit(xDip, yDip, out sid, out sRect))
                            {
                                _dragSliderId = sid;
                                _dragSliderRect = sRect;
                                _pressedId = sid;
                                Native.SetCapture(hWnd);
                                ApplySliderAt(sid, sRect, xDip, yDip, false);
                                return IntPtr.Zero;
                            }
                            string hid = FindTopHitId(xDip, yDip);
                            if (hid != null)
                            {
                                _pressedId = hid;
                                _hoverId = hid;
                                StartAnim();
                                RenderFrame();
                            }
                        }
                        return IntPtr.Zero;
                    }

                case Native.WM_MOUSEMOVE:
                    {
                        int mx = (short)(lParam.ToInt64() & 0xFFFF);
                        int my = (short)((lParam.ToInt64() >> 16) & 0xFFFF);
                        float sc = EffScale();
                        if (_dragSliderId != null)
                        {
                            ApplySliderAt(_dragSliderId, _dragSliderRect, mx / sc, my / sc, false);
                            return IntPtr.Zero;
                        }
                        bool changed = false;
                        if (!_trackingLeave)
                        {
                            var tme = new Native.TRACKMOUSEEVENT { cbSize = (uint)Marshal.SizeOf(typeof(Native.TRACKMOUSEEVENT)), dwFlags = Native.TME_LEAVE, hwndTrack = hWnd };
                            Native.TrackMouseEvent(ref tme);
                            _trackingLeave = true;
                            _hovering = true;
                            changed = true;
                        }
                        if (_expanded)
                        {
                            string newHover = FindTopHitId(mx / sc, my / sc);
                            if (newHover != _hoverId)
                            {
                                _hoverId = newHover;
                                if (newHover != null && !_hoverMix.ContainsKey(newHover))
                                    _hoverMix[newHover] = 0f;
                                StartAnim();
                                changed = true;
                            }
                        }
                        if (_settings.Look == DrapeoLook.LiquidGlass)
                        {
                            float wPx = Math.Max(1f, (_curW + ShadowPad * 2f) * sc);
                            float hPx = Math.Max(1f, (_curH + ShadowPad * 2f) * sc);
                            _glassTargetLightNx = Math.Max(-0.92f, Math.Min(0.92f, (mx / wPx - 0.5f) * 1.9f));
                            _glassTargetLightNy = Math.Max(-0.92f, Math.Min(0.92f, (my / hPx - 0.5f) * 1.9f));
                            StartAnim();
                        }
                        if (changed) RenderFrame();
                        return IntPtr.Zero;
                    }

                case Native.WM_MOUSELEAVE:
                    _trackingLeave = false;
                    _hovering = false;
                    _hoverId = null;
                    _pressedId = null;
                    _glassTargetLightNx = -0.52f;
                    _glassTargetLightNy = -0.68f;
                    if (_expanded || _settings.Look == DrapeoLook.LiquidGlass) StartAnim();
                    RenderFrame();
                    return IntPtr.Zero;

                case Native.WM_LBUTTONUP:
                    {
                        int x = (short)(lParam.ToInt64() & 0xFFFF);
                        int y = (short)((lParam.ToInt64() >> 16) & 0xFFFF);
                        float sc = EffScale();
                        _pressedId = null;
                        if (_dragSliderId != null)
                        {
                            string sid = _dragSliderId;
                            RectangleF sr = _dragSliderRect;
                            _dragSliderId = null;
                            Native.ReleaseCapture();
                            ApplySliderAt(sid, sr, x / sc, y / sc, true);
                            return IntPtr.Zero;
                        }
                        HandleClick(x / sc, y / sc);
                        return IntPtr.Zero;
                    }

                case Native.WM_CAPTURECHANGED:
                    _dragSliderId = null;
                    _pressedId = null;
                    return IntPtr.Zero;

                case Native.WM_RBUTTONUP:
                    ShowContextMenu();
                    return IntPtr.Zero;

                case Native.WM_MOUSEWHEEL:
                    {
                        int delta = (short)((wParam.ToInt64() >> 16) & 0xFFFF);
                        if (_expanded)
                        {
                            Native.POINT cpt;
                            Native.RECT wr;
                            if (Native.GetCursorPos(out cpt) && Native.GetWindowRect(hWnd, out wr))
                            {
                                float sc = EffScale();
                                float xDip = (cpt.X - wr.Left) / sc;
                                float yDip = (cpt.Y - wr.Top) / sc;
                                string sid; RectangleF sRect;
                                if (FindSliderHit(xDip, yDip, out sid, out sRect))
                                {
                                    int step = delta > 0 ? 5 : -5;
                                    if (sid.EndsWith(":vol"))
                                    {
                                        CoreAudioHelper.AdjustOutputVolume(step / 100f);
                                        _lastVolScalar = CoreAudioHelper.GetOutputVolume(out _lastVolMuted);
                                        RenderFrame();
                                    }
                                    else
                                    {
                                        int next = Math.Max(0, Math.Min(100, _lastBrightPct + step));
                                        _lastBrightPct = next;
                                        QueueBrightnessWrite(next, true);
                                        RenderFrame();
                                    }
                                    return IntPtr.Zero;
                                }
                                if (HitContainsId(xDip, yDip, "media:vol"))
                                {
                                    CoreAudioHelper.AdjustOutputVolume(delta > 0 ? 0.04f : -0.04f);
                                    _lastVolScalar = CoreAudioHelper.GetOutputVolume(out _lastVolMuted);
                                    RenderFrame();
                                    return IntPtr.Zero;
                                }
                            }
                            int dir = delta > 0 ? -1 : 1;
                            int nextTab = ((int)_tab + dir + 15) % 15;
                            _tab = (IslandTab)nextTab;
                            if (_tab == IslandTab.Bluetooth) _btDevices = Native.QueryBluetoothDevices();
                            if (_tab == IslandTab.Transfers) _downloads.Refresh();
                            if (_tab == IslandTab.Aqi && _settings.EnableAirQuality) _aqi.RefreshAsync(_weather.Latitude, _weather.Longitude, delegate { RequestAsyncRefresh(); });
                            RenderFrame();
                        }
                        else
                        {
                            CoreAudioHelper.AdjustOutputVolume(delta > 0 ? 0.04f : -0.04f);
                            _lastVolScalar = CoreAudioHelper.GetOutputVolume(out _lastVolMuted);
                            _lastVolToastAlpha = 1.0f;
                            StartAnim();
                        }
                        return IntPtr.Zero;
                    }

                case Native.WM_CLIPBOARDUPDATE:
                    CaptureClipboard();
                    return IntPtr.Zero;

                case Native.WM_DROPFILES:
                    HandleDropFiles(wParam);
                    return IntPtr.Zero;

                case Native.WM_HOTKEY:
                    if (wParam.ToInt32() == HOTKEY_TOGGLE)
                    {
                        bool vis = Native.IsWindowVisible(hWnd);
                        if (vis && !_manuallyHidden)
                        {
                            HideIslandAndOrbs(isAutoHide: false);
                        }
                        else
                        {
                            ShowIslandAndOrbs(resetAutoHideTimer: true);
                        }
                    }
                    else if (wParam.ToInt32() == HOTKEY_MIC)
                    {
                        _micMuted = CoreAudioHelper.ToggleMicMute();
                        RenderFrame();
                    }
                    else if (wParam.ToInt32() == HOTKEY_RESTORE_TB)
                    {
                        _settings.EnableStyledTaskbar = false;
                        if (_taskbar != null) _taskbar.ApplyVisibility();
                        TaskbarStylerOverlay.RestoreAllNativeTaskbars(-1);
                        _settings.Save();
                        RenderFrame();
                    }
                    else if (wParam.ToInt32() == HOTKEY_QUIT_ALL)
                    {
                        TerminateAllAvoraFromIsland();
                    }
                    return IntPtr.Zero;

                case Native.WM_DISPLAYCHANGE:
                case Native.WM_DPICHANGED:
                    _dpi = Native.GetPrimaryDpiScale();
                    RenderFrame();
                    return IntPtr.Zero;

                case Native.WM_APP_TOGGLE_EXPAND: SetExpanded(!_expanded); return IntPtr.Zero;
                case Native.WM_APP_EXPAND: SetExpanded(true); return IntPtr.Zero;
                case Native.WM_APP_COLLAPSE: SetExpanded(false); return IntPtr.Zero;
                case Native.WM_APP_REFRESH: Native.TrimMemory(); RenderFrame(); return IntPtr.Zero;
                case Native.WM_APP_GENIE_DEMO: _genie.PreviewDemo(); return IntPtr.Zero;
                case Native.WM_APP_ALTTAB_DEMO: if (_altTab != null) _altTab.PreviewDemo(); return IntPtr.Zero;
                case Native.WM_APP_DESKTOP_DEMO: if (_desktopSwitcher != null) _desktopSwitcher.PreviewDemo(); return IntPtr.Zero;
                case Native.WM_APP_ALTTAB_STEP: if (_altTab != null) _altTab.OpenOrStep(wParam.ToInt32()); KeepOnTop(); return IntPtr.Zero;
                case Native.WM_APP_ALTTAB_COMMIT: if (_altTab != null) _altTab.Commit(); KeepOnTop(); return IntPtr.Zero;
                case Native.WM_APP_ALTTAB_CANCEL: if (_altTab != null) _altTab.Cancel(); KeepOnTop(); return IntPtr.Zero;
                case Native.WM_APP_ALTTAB_THUMBS: if (_altTab != null) _altTab.ApplyReadyThumbnails(); KeepOnTop(); return IntPtr.Zero;
                case Native.WM_APP_DESKTOP_SWITCH: if (_desktopSwitcher != null) _desktopSwitcher.SwitchDesktop(wParam.ToInt32()); KeepOnTop(); return IntPtr.Zero;
                case Native.WM_APP_KINETIC:
                    {
                        var sp = DrapeoStyleSpec.Get(_settings.Look);
                        _kinetic.Toggle(_nowPlayingTitle, _nowPlayingSrc, _lyrics, _settings.LyricsOffsetMs, sp != null ? sp.Accent : ThemePalette.Get(_settings.Theme).Accent, null);
                        return IntPtr.Zero;
                    }
                case Native.WM_APP_QUICK_SETTINGS:
                    if (_taskbar != null) _taskbar.ToggleQuickSettings();
                    return IntPtr.Zero;
                case Native.WM_APP_FOCUS:
                    {
                        int mins = wParam.ToInt32();
                        if (mins > 0) { _focusRunning = true; _focusEndUtc = DateTime.UtcNow.AddMinutes(mins); }
                        else { _focusRunning = false; }
                        RenderFrame();
                        return IntPtr.Zero;
                    }
                case Native.WM_APP_CLEAR_LYRICS:
                    {
                        int fc; long bc;
                        LyricsEngine.ClearCache(out fc, out bc);
                        return IntPtr.Zero;
                    }
                case Native.WM_APP_RELOAD_SETTINGS:
                    {
                        var fresh = IslandSettings.Load();
                        bool wasPinned = _settings.PinExpanded;
                        var prevLook = _settings.Look;
                        var prevTheme = _settings.Theme;
                        _settings.Look = fresh.Look;
                        _settings.Theme = fresh.Theme;
                        _settings.Material = fresh.Material;
                        _settings.Character = fresh.Character;
                        _settings.Spectrum = fresh.Spectrum;
                        _settings.ProgressStyle = fresh.ProgressStyle;
                        _settings.Animation = fresh.Animation;
                        _settings.AqiUnit = fresh.AqiUnit;
                        _settings.LyricsOffsetMs = fresh.LyricsOffsetMs;
                        _settings.PinExpanded = fresh.PinExpanded;
                        _settings.ShowWeather = fresh.ShowWeather;
                        _settings.ShowPrivacyDots = fresh.ShowPrivacyDots;
                        _settings.ShowSpectrum = fresh.ShowSpectrum;
                        _settings.ShowCollapsedLyrics = fresh.ShowCollapsedLyrics;
                        _settings.ShowTransferRings = fresh.ShowTransferRings;
                        _settings.ShowSeconds = fresh.ShowSeconds;
                        _settings.Use12Hour = fresh.Use12Hour;
                        _settings.WeekStartsMonday = fresh.WeekStartsMonday;
                        _settings.FollowMouseMonitor = fresh.FollowMouseMonitor;
                        _settings.ReactToClock = fresh.ReactToClock;
                        _settings.EnableAirQuality = fresh.EnableAirQuality;
                        _settings.LiveTrackTint = fresh.LiveTrackTint;
                        _settings.Position = fresh.Position;
                        _settings.OpacityPercent = fresh.OpacityPercent;
                        _settings.ScalePercent = fresh.ScalePercent;
                        _settings.EnableStyledTaskbar = fresh.EnableStyledTaskbar;
                        _settings.HideRealTaskbar = fresh.HideRealTaskbar;
                        _settings.DockHoverZoom = fresh.DockHoverZoom;
                        _settings.TaskbarTopEdge = fresh.TaskbarTopEdge;
                        _settings.TaskbarTheme = fresh.TaskbarTheme;
                        _settings.MinimizeMode = fresh.MinimizeMode;
                        _settings.GenieDurationMs = fresh.GenieDurationMs;
                        _settings.EnableAltTabAnim = fresh.EnableAltTabAnim;
                        _settings.EnableDesktopAnim = fresh.EnableDesktopAnim;
                        _settings.SwitcherDurationMs = fresh.SwitcherDurationMs;
                        _settings.AutoHideTopEdge = fresh.AutoHideTopEdge;
                        _genie.UpdateSettings(_settings.MinimizeMode, _settings.GenieDurationMs);
                        if (_switcherHook != null) _switcherHook.Sync();
                        if (_taskbar != null) _taskbar.ApplyVisibility();
                        if (_settings.EnableAirQuality) _aqi.RefreshAsync(_weather.Latitude, _weather.Longitude, delegate { RequestAsyncRefresh(); });
                        if (_settings.PinExpanded && !wasPinned) SetExpanded(true);
                        SyncAutoHideTimer();
                        SyncGlassTimer();
                        StartAnim();
                        RenderFrame();
                        if ((prevLook != _settings.Look || prevTheme != _settings.Theme) && Program.ThemeChanged != null)
                            Program.ThemeChanged(_settings.Look.ToString(), _settings.Theme.ToString());
                        return IntPtr.Zero;
                    }

                case Native.WM_CLOSE:
                    Native.DestroyWindow(hWnd);
                    return IntPtr.Zero;

                case Native.WM_DESTROY:
                    Native.RemoveClipboardFormatListener(hWnd);
                    Native.UnregisterHotKey(hWnd, HOTKEY_TOGGLE);
                    Native.UnregisterHotKey(hWnd, HOTKEY_MIC);
                    Native.UnregisterHotKey(hWnd, HOTKEY_RESTORE_TB);
#if !AVORA_HOSTED
                    Native.UnregisterHotKey(hWnd, HOTKEY_QUIT_ALL);
#endif
                    Native.KillTimer(hWnd, TIMER_ANIM);
                    Native.KillTimer(hWnd, TIMER_SLOW);
                    SetOutsideClickTimer(false);
                    if (_autoHideTimerActive) { Native.KillTimer(hWnd, TIMER_AUTO_HIDE); _autoHideTimerActive = false; }
                    if (_glassTimerActive) { Native.KillTimer(hWnd, TIMER_GLASS); _glassTimerActive = false; }
                    IslandLiquidGlassEngine.UnregisterExcludedWindow(_hwnd);
                    if (_autoHiddenByEdge || _manuallyHidden) RestoreOrbsAfterAutoHide();
                    CleanupResources();
                    Native.PostQuitMessage(0);
                    return IntPtr.Zero;
            }
            return Native.DefWindowProcW(hWnd, msg, wParam, lParam);
        }

        private void CaptureClipboard()
        {
            string txt = Native.ReadClipboardText(_hwnd);
            if (string.IsNullOrWhiteSpace(txt)) return;
            if (_clips.Count > 0 && _clips[0].Text == txt) return;
            _clips.Insert(0, new ClipEntry { Text = txt, Time = DateTime.Now });
            if (_clips.Count > 8) _clips.RemoveAt(_clips.Count - 1);
            if (_expanded && _tab == IslandTab.Clipboard) RenderFrame();
        }

        private void SyncBrightnessAsync()
        {
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    bool sup;
                    int cur = Native.GetBrightnessPercent(out sup);
                    if (sup && cur >= 0)
                    {
                        _lastBrightPct = cur;
                        RequestAsyncRefresh();
                    }
                }
                catch { }
            });
        }

        private void QueueBrightnessWrite(int pct, bool force)
        {
            pct = Math.Max(0, Math.Min(100, pct));
            long nowQpc;
            Native.QueryPerformanceCounter(out nowQpc);
            if (!force && (nowQpc - _lastBrightWriteQpc) < (_qpcFreq * 40 / 1000))
            {
                lock (_brightWriteLock) { _pendingBrightWrite = pct; }
                return;
            }
            _lastBrightWriteQpc = nowQpc;
            lock (_brightWriteLock)
            {
                _pendingBrightWrite = pct;
                if (_brightWorkerActive) return;
                _brightWorkerActive = true;
            }
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                while (true)
                {
                    int target;
                    lock (_brightWriteLock)
                    {
                        target = _pendingBrightWrite;
                        _pendingBrightWrite = -1;
                        if (target < 0) { _brightWorkerActive = false; return; }
                    }
                    try { Native.SetBrightnessPercent(target); } catch { }
                }
            });
        }

        private string FindTopHitId(float xDip, float yDip)
        {
            for (int i = _hits.Count - 1; i >= 0; i--)
            {
                if (_hits[i].Rect.Contains(xDip, yDip)) return _hits[i].Id;
            }
            return null;
        }

        private void TriggerQaToast(string id, string text)
        {
            _qaToastId = id;
            _qaToastText = text;
            _qaToastAlpha = 1.0f;
            StartAnim();
            RenderFrame();
        }

        private bool FindSliderHit(float xDip, float yDip, out string id, out RectangleF rect)
        {
            for (int i = _hits.Count - 1; i >= 0; i--)
            {
                var h = _hits[i];
                if (h.Id == "dash:vol" || h.Id == "dash:bright")
                {
                    var pad = new RectangleF(h.Rect.X - 4f, h.Rect.Y - 4f, h.Rect.Width + 8f, h.Rect.Height + 8f);
                    if (pad.Contains(xDip, yDip)) { id = h.Id; rect = h.Rect; return true; }
                }
                else if (h.Id == "mixer:vol" || h.Id == "mixer:bright")
                {
                    var pad = new RectangleF(h.Rect.X - 8f, h.Rect.Y - 12f, h.Rect.Width + 16f, h.Rect.Height + 24f);
                    if (pad.Contains(xDip, yDip)) { id = h.Id; rect = h.Rect; return true; }
                }
            }
            id = null;
            rect = RectangleF.Empty;
            return false;
        }

        private bool HitContainsId(float xDip, float yDip, string id)
        {
            for (int i = _hits.Count - 1; i >= 0; i--)
                if (_hits[i].Id == id && _hits[i].Rect.Contains(xDip, yDip)) return true;
            return false;
        }

        private void ApplySliderAt(string id, RectangleF rect, float xDip, float yDip, bool forceWrite)
        {
            float t;
            if (id.StartsWith("dash:"))
                t = Math.Max(0f, Math.Min(1f, (rect.Bottom - yDip) / Math.Max(1f, rect.Height)));
            else
                t = Math.Max(0f, Math.Min(1f, (xDip - rect.X) / Math.Max(1f, rect.Width)));

            if (id.EndsWith(":vol"))
            {
                CoreAudioHelper.SetOutputVolume(t);
                _lastVolScalar = CoreAudioHelper.GetOutputVolume(out _lastVolMuted);
                RenderFrame();
            }
            else if (id.EndsWith(":bright"))
            {
                int pct = Math.Max(0, Math.Min(100, (int)Math.Round(t * 100f)));
                _lastBrightPct = pct;
                RenderFrame();
                QueueBrightnessWrite(pct, forceWrite);
            }
        }

        private void HandleClick(float xDip, float yDip)
        {
            for (int i = _hits.Count - 1; i >= 0; i--)
            {
                var h = _hits[i];
                if (!h.Rect.Contains(xDip, yDip)) continue;

                if (h.Id == "mic") { _micMuted = CoreAudioHelper.ToggleMicMute(); RenderFrame(); return; }
                if (h.Id.StartsWith("tab:"))
                {
                    _tab = (IslandTab)int.Parse(h.Id.Substring(4));
                    if (_tab == IslandTab.Bluetooth) _btDevices = Native.QueryBluetoothDevices();
                    if (_tab == IslandTab.Transfers) _downloads.Refresh();
                    if (_tab == IslandTab.Aqi && _settings.EnableAirQuality) _aqi.RefreshAsync(_weather.Latitude, _weather.Longitude, delegate { RequestAsyncRefresh(); });
                    RenderFrame();
                    return;
                }
                if (h.Id == "dash:calendar") { _tab = IslandTab.Calendar; RenderFrame(); return; }
                if (h.Id == "dash:weather") { _tab = IslandTab.Weather; KickWeatherAndAqi(); RenderFrame(); return; }
                if (h.Id == "dash:media") { _tab = IslandTab.Media; RenderFrame(); return; }
                if (h.Id == "dash:vitals") { _tab = IslandTab.Vitals; _telemetry.Sample(); RenderFrame(); return; }
                if (h.Id == "media:prev") { Native.SendMediaKey(Native.VK_MEDIA_PREV_TRACK); _lyrics.TrackStartUtc = DateTime.UtcNow; TriggerQaToast("media:prev", ""); return; }
                if (h.Id == "media:play") { Native.SendMediaKey(Native.VK_MEDIA_PLAY_PAUSE); TriggerQaToast("media:play", ""); return; }
                if (h.Id == "media:next") { Native.SendMediaKey(Native.VK_MEDIA_NEXT_TRACK); _lyrics.TrackStartUtc = DateTime.UtcNow; TriggerQaToast("media:next", ""); return; }
                if (h.Id == "media:mute" || h.Id == "media:vol") { CoreAudioHelper.ToggleOutputMute(); _lastVolScalar = CoreAudioHelper.GetOutputVolume(out _lastVolMuted); RenderFrame(); return; }
                if (h.Id == "bright:down" || h.Id == "bright:up")
                {
                    int next = Math.Max(0, Math.Min(100, _lastBrightPct + (h.Id == "bright:up" ? 10 : -10)));
                    _lastBrightPct = next;
                    QueueBrightnessWrite(next, true);
                    _lastBrightToastAlpha = 1.0f;
                    StartAnim();
                    RenderFrame();
                    return;
                }
                if (h.Id == "vol:down") { CoreAudioHelper.AdjustOutputVolume(-0.08f); _lastVolScalar = CoreAudioHelper.GetOutputVolume(out _lastVolMuted); RenderFrame(); return; }
                if (h.Id == "vol:up") { CoreAudioHelper.AdjustOutputVolume(0.08f); _lastVolScalar = CoreAudioHelper.GetOutputVolume(out _lastVolMuted); RenderFrame(); return; }
                if (h.Id == "qa:ram")
                {
                    long beforeMb = 0, afterMb = 0;
                    try { using (var p = Process.GetCurrentProcess()) beforeMb = p.WorkingSet64 / (1024 * 1024); } catch { }
                    Native.TrimMemory();
                    _telemetry.Sample();
                    try { using (var p = Process.GetCurrentProcess()) afterMb = p.WorkingSet64 / (1024 * 1024); } catch { }
                    long freed = Math.Max(0, beforeMb - afterMb);
                    TriggerQaToast("qa:ram", freed > 0 ? ("✓ -" + freed + " MB") : "✓ Clean");
                    return;
                }
                if (h.Id == "qa:tmp")
                {
                    int fc; long bc;
                    LyricsEngine.ClearCache(out fc, out bc);
                    TriggerQaToast("qa:tmp", fc > 0 ? ("✓ -" + fc + " files") : "✓ Clean");
                    return;
                }
                if (h.Id == "qa:focus")
                {
                    if (_focusRunning)
                    {
                        _focusRunning = false;
                        TriggerQaToast("qa:focus", "Stopped");
                    }
                    else
                    {
                        _focusRunning = true;
                        _focusEndUtc = DateTime.UtcNow.AddMinutes(25);
                        TriggerQaToast("qa:focus", "✓ 25m ON");
                    }
                    return;
                }
                if (h.Id == "focus:start") { _focusRunning = true; _focusEndUtc = DateTime.UtcNow.AddMinutes(25); RenderFrame(); return; }
                if (h.Id == "focus:stop") { _focusRunning = false; RenderFrame(); return; }
                if (h.Id == "qa:kinetic" || h.Id == "qa:kinetic2")
                {
                    var spec = DrapeoStyleSpec.Get(_settings.Look);
                    Color ac = spec != null ? spec.Accent : ThemePalette.Get(_settings.Theme).Accent;
                    _kinetic.Toggle(_nowPlayingTitle, _nowPlayingSrc, _lyrics, _settings.LyricsOffsetMs, ac, delegate { RequestAsyncRefresh(); });
                    TriggerQaToast(h.Id, _kinetic.IsOpen ? "✓ Open" : "Closed");
                    return;
                }
                if (h.Id == "task:add")
                {
                    string txt = Native.ReadClipboardText(_hwnd);
                    if (!string.IsNullOrWhiteSpace(txt) && _settings.Tasks.Count < 16)
                    {
                        _settings.Tasks.Insert(0, new TaskEntry { Text = txt.Replace("\r", " ").Replace("\n", " ").Trim(), Done = false });
                        _settings.Save();
                    }
                    RenderFrame(); return;
                }
                if (h.Id == "task:clear")
                {
                    _settings.Tasks.RemoveAll(delegate (TaskEntry te) { return te.Done; });
                    _settings.Save(); RenderFrame(); return;
                }
                if (h.Id.StartsWith("task:tog:"))
                {
                    int ti = int.Parse(h.Id.Substring(9));
                    if (ti >= 0 && ti < _settings.Tasks.Count) { _settings.Tasks[ti].Done = !_settings.Tasks[ti].Done; _settings.Save(); RenderFrame(); }
                    return;
                }
                if (h.Id == "tb:toggle") { _settings.EnableStyledTaskbar = !_settings.EnableStyledTaskbar; _taskbar.ApplyVisibility(); _settings.Save(); RenderFrame(); return; }
                if (h.Id == "tb:autohide") { _settings.HideRealTaskbar = !_settings.HideRealTaskbar; _taskbar.ApplyVisibility(); _settings.Save(); RenderFrame(); return; }
                if (h.Id == "tb:zoom") { _settings.DockHoverZoom = !_settings.DockHoverZoom; _taskbar.RenderNow(); _settings.Save(); RenderFrame(); return; }
                if (h.Id == "tb:genie") { _settings.MinimizeMode = (MinimizeAnimMode)(((int)_settings.MinimizeMode + 1) % 3); _genie.UpdateSettings(_settings.MinimizeMode, _settings.GenieDurationMs); _settings.Save(); RenderFrame(); return; }
                if (h.Id == "tb:preview") { _genie.PreviewDemo(); return; }
                if (h.Id.StartsWith("tb:theme:"))
                {
                    int idx = int.Parse(h.Id.Substring(9));
                    if (idx >= 0 && idx < TaskbarThemeSpec.All.Length)
                    {
                        _settings.TaskbarTheme = (TaskbarThemeId)idx;
                        _settings.EnableStyledTaskbar = true;
                        _taskbar.ApplyVisibility();
                        _settings.Save();
                        RenderFrame();
                    }
                    return;
                }
                if (h.Id == "collapse") { SetExpanded(false); return; }
                if (h.Id == "file:clear") { _settings.FileTray.Clear(); _settings.Save(); RenderFrame(); return; }
                if (h.Id == "clip:clear") { _clips.Clear(); RenderFrame(); return; }
                if (h.Id.StartsWith("file:open:"))
                {
                    int idx = int.Parse(h.Id.Substring(10));
                    if (idx >= 0 && idx < _settings.FileTray.Count)
                        try { Process.Start(new ProcessStartInfo(_settings.FileTray[idx]) { UseShellExecute = true }); } catch { }
                    return;
                }
                if (h.Id.StartsWith("file:del:"))
                {
                    int idx = int.Parse(h.Id.Substring(9));
                    if (idx >= 0 && idx < _settings.FileTray.Count) { _settings.FileTray.RemoveAt(idx); _settings.Save(); RenderFrame(); }
                    return;
                }
                if (h.Id.StartsWith("clip:"))
                {
                    int idx = int.Parse(h.Id.Substring(5));
                    if (idx >= 0 && idx < _clips.Count) Native.WriteClipboardText(_hwnd, _clips[idx].Text);
                    return;
                }
                if (h.Id.StartsWith("dl:"))
                {
                    int idx = int.Parse(h.Id.Substring(3));
                    if (idx >= 0 && idx < _downloads.Items.Count)
                        try { Process.Start(new ProcessStartInfo(_downloads.Items[idx].FullPath) { UseShellExecute = true }); } catch { }
                    return;
                }
                if (h.Id == "pill:toggle") { SetExpanded(!_expanded); return; }
            }
            if (!_expanded) SetExpanded(true);
        }

        private void HandleDropFiles(IntPtr hDrop)
        {
            try
            {
                uint count = Native.DragQueryFileW(hDrop, 0xFFFFFFFF, null, 0);
                var sb = new System.Text.StringBuilder(1024);
                for (uint i = 0; i < count && _settings.FileTray.Count < 10; i++)
                {
                    sb.Length = 0;
                    if (Native.DragQueryFileW(hDrop, i, sb, (uint)sb.Capacity) > 0)
                    {
                        string path = sb.ToString();
                        if (!_settings.FileTray.Contains(path)) _settings.FileTray.Add(path);
                    }
                }
                _settings.Save();
                _tab = IslandTab.Files;
                SetExpanded(true);
                RenderFrame();
            }
            finally { Native.DragFinish(hDrop); }
        }

        private void GetSpringParams(out float k, out float d)
        {
            switch (_settings.Animation)
            {
                case AnimStyle.Smooth: k = 220f; d = 29f; break;
                case AnimStyle.Bouncy: k = 380f; d = 22f; break;
                case AnimStyle.Snappy: k = 540f; d = 44f; break;
                default: k = 320f; d = 32f; break;
            }
        }

        private void OnAnimTick()
        {
            long nowQpc;
            Native.QueryPerformanceCounter(out nowQpc);
            float dt = (float)((nowQpc - _lastQpc) / (double)_qpcFreq);
            _lastQpc = nowQpc;
            dt = Math.Max(0.001f, Math.Min(0.032f, dt));

            float targetW = _expanded ? ExpandedW : GetCompactTargetW();
            float targetH = _expanded ? ExpandedH : CompactH;
            float targetR = _expanded ? 24f : CompactH * 0.5f;

            float k, d;
            GetSpringParams(out k, out d);
            _velW += ((targetW - _curW) * k - _velW * d) * dt; _curW += _velW * dt;
            _velH += ((targetH - _curH) * k - _velH * d) * dt; _curH += _velH * dt;
            _velR += ((targetR - _curR) * k - _velR * d) * dt; _curR += _velR * dt;

            float targetT = _expanded ? 1f : 0f;
            _expandT += (targetT - _expandT) * Math.Min(1f, dt * 16f);

            if (_clockPulse > 0f) _clockPulse = Math.Max(0f, _clockPulse - dt * 2.4f);

            _audioPeak = _settings.ShowSpectrum ? CoreAudioHelper.GetAudioPeak() : 0f;
            _phase += dt * 7f;
            for (int i = 0; i < _bars.Length; i++)
            {
                float wave = 0.35f + 0.65f * (float)Math.Abs(Math.Sin(_phase + i * 0.9f));
                float tgt = _audioPeak > 0.01f ? Math.Max(0.12f, Math.Min(1f, _audioPeak * 1.9f * wave)) : 0.1f;
                _bars[i] += (tgt - _bars[i]) * Math.Min(1f, dt * 18f);
            }

            if (_lastVolToastAlpha > 0f) _lastVolToastAlpha = Math.Max(0f, _lastVolToastAlpha - dt * 0.65f);
            if (_lastBrightToastAlpha > 0f) _lastBrightToastAlpha = Math.Max(0f, _lastBrightToastAlpha - dt * 0.65f);
            if (_qaToastAlpha > 0f) _qaToastAlpha = Math.Max(0f, _qaToastAlpha - dt * 0.72f);

            bool glassAnimating = false;
            if (_settings.Look == DrapeoLook.LiquidGlass)
            {
                float glStep = Math.Min(1f, dt * 10f);
                float dlx = Math.Abs(_glassTargetLightNx - _glassLightNx);
                float dly = Math.Abs(_glassTargetLightNy - _glassLightNy);
                _glassLightNx += (_glassTargetLightNx - _glassLightNx) * glStep;
                _glassLightNy += (_glassTargetLightNy - _glassLightNy) * glStep;
                bool adaptMoving = _liquidGlass.StepAdaptation(dt);
                glassAnimating = dlx > 0.01f || dly > 0.01f || adaptMoving;
            }

            bool hoverAnimating = false;
            if (_hoverMix.Count > 0)
            {
                var keys = new List<string>(_hoverMix.Keys);
                float hStep = Math.Min(1f, dt * 14f);
                for (int i = 0; i < keys.Count; i++)
                {
                    string key = keys[i];
                    float tgt = (key == _hoverId) ? 1f : 0f;
                    float cur = _hoverMix[key];
                    float next = cur + (tgt - cur) * hStep;
                    if (Math.Abs(tgt - next) < 0.015f)
                    {
                        if (tgt <= 0f) _hoverMix.Remove(key);
                        else _hoverMix[key] = 1f;
                    }
                    else
                    {
                        _hoverMix[key] = next;
                        hoverAnimating = true;
                    }
                }
            }

            RenderFrame();

            bool sizeSettled = Math.Abs(targetW - _curW) < 0.25f && Math.Abs(targetH - _curH) < 0.25f && Math.Abs(_velW) < 0.6f && Math.Abs(_velH) < 0.6f;
            bool audioLive = _settings.ShowSpectrum && _audioPeak > 0.015f;
            bool activeAnim = audioLive || hoverAnimating || glassAnimating || _pressedId != null || _qaToastAlpha > 0.01f || _lastVolToastAlpha > 0.01f || _lastBrightToastAlpha > 0.01f || _clockPulse > 0.01f || (_settings.ShowTransferRings && _downloads.HasActive);
            if (sizeSettled && !activeAnim)
            {
                _curW = targetW; _curH = targetH; _curR = targetR; _velW = 0f; _velH = 0f; _velR = 0f;
                _expandT = targetT;
                RenderFrame();
                StopAnim();
            }
        }

        private void OnSlowTick()
        {
            _slowTick++;
            var now = DateTime.Now;
            if (now.DayOfYear != _lastDayOfYear)
            {
                _lastDayOfYear = now.DayOfYear;
                _clips.Clear(); // Windhawk midnight auto-clear
            }
            if (_settings.ReactToClock && now.Minute != _lastMinute && _lastMinute >= 0)
            {
                _clockPulse = 1.0f;
                StartAnim();
            }
            _lastMinute = now.Minute;

            if (_focusRunning && DateTime.UtcNow >= _focusEndUtc)
            {
                _focusRunning = false;
                _settings.FocusSessionsDone++;
                _settings.Save();
            }

            if (_expanded || _slowTick % 3 == 0) _telemetry.Sample();
            if (_slowTick % 2 == 0) RefreshMediaAndPrivacy();
            if (_slowTick % 5 == 0) _downloads.Refresh();
            if (_settings.ShowSpectrum && !string.IsNullOrEmpty(_nowPlayingTitle))
            {
                if (CoreAudioHelper.GetAudioPeak() > 0.02f) StartAnim();
            }
            if (_settings.ShowTransferRings && _downloads.HasActive) StartAnim();
            if (_slowTick % 60 == 0 && !_expanded) Native.TrimMemory();
            KeepOnTop();
            RenderFrame();
        }

        private void RefreshMediaAndPrivacy()
        {
            string src;
            string prev = _nowPlayingTitle;
            _nowPlayingTitle = Native.DetectNowPlayingTitle(out src);
            _nowPlayingSrc = src;
            if (_nowPlayingTitle != prev)
            {
                _lyrics.SetTrack(_nowPlayingTitle, delegate { RequestAsyncRefresh(); });
                StartAnim();
            }
            if (_settings.ShowPrivacyDots)
            {
                _camActive = Native.IsPrivacyDeviceActive("webcam");
                _micActive = Native.IsPrivacyDeviceActive("microphone");
                _micMuted = CoreAudioHelper.IsMicMuted();
            }
            else { _camActive = false; _micActive = false; }
        }

        private void RenderFrame()
        {
            if (_hwnd == IntPtr.Zero) return;

            float sc = EffScale();
            float totalW = _curW + ShadowPad * 2f;
            float totalH = _curH + ShadowPad * 2f;
            int pxW = Math.Max(64, (int)Math.Ceiling(totalW * sc));
            int pxH = Math.Max(32, (int)Math.Ceiling(totalH * sc));

            EnsureDib(pxW, pxH);
            var wa = Native.GetTargetWorkArea(_settings.FollowMouseMonitor);
            int winX, winY;
            switch (_settings.Position)
            {
                case IslandPosition.TopLeft: winX = wa.Left + (int)(10 * _dpi); winY = wa.Top + (int)(4 * _dpi); break;
                case IslandPosition.TopRight: winX = wa.Right - pxW - (int)(10 * _dpi); winY = wa.Top + (int)(4 * _dpi); break;
                case IslandPosition.BottomCenter: winX = wa.Left + (wa.Right - wa.Left - pxW) / 2; winY = wa.Bottom - pxH - (int)(4 * _dpi); break;
                default: winX = wa.Left + (wa.Right - wa.Left - pxW) / 2; winY = wa.Top + (int)(4 * _dpi); break;
            }

            var spec = DrapeoStyleSpec.Get(_settings.Look);
            var pal = ThemePalette.Get(_settings.Theme);
            bool isLiquidGlass = spec != null && spec.Look == DrapeoLook.LiquidGlass;
            if (spec != null)
            {
                bool lgLight = isLiquidGlass && _liquidGlass.PreferDarkInk;
                pal = new ThemePalette
                {
                    Name = spec.Name,
                    IsLight = lgLight,
                    TopBg = lgLight ? Color.FromArgb(255, 246, 250, 255) : spec.OuterBg,
                    BottomBg = lgLight ? Color.FromArgb(255, 232, 240, 252) : spec.OuterBg,
                    CardBg = lgLight ? Color.FromArgb(255, 244, 248, 255) : spec.CardBg,
                    Accent = lgLight ? Color.FromArgb(255, 16, 108, 224) : spec.Accent,
                    AccentSoft = Color.FromArgb(40, lgLight ? Color.FromArgb(255, 16, 108, 224) : spec.Accent),
                    TextPrimary = lgLight ? Color.FromArgb(255, 16, 22, 32) : spec.TextPrimary,
                    TextSecondary = lgLight ? Color.FromArgb(255, 42, 54, 72) : spec.TextSecondary,
                    TextMuted = lgLight ? Color.FromArgb(255, 86, 102, 126) : spec.TextMuted,
                    Shadow = Color.FromArgb(lgLight ? 85 : 145, 0, 0, 0)
                };
            }
            Color activeAccent = (_settings.LiveTrackTint && spec == null && !string.IsNullOrEmpty(_nowPlayingTitle))
                ? ThemePalette.DeriveTrackAccent(_nowPlayingTitle, pal.Accent)
                : pal.Accent;
            _hits.Clear();

            using (var bmp = new Bitmap(pxW, pxH, pxW * 4, PixelFormat.Format32bppPArgb, _dibBits))
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.ScaleTransform(sc, sc);

                var pillRect = new RectangleF(ShadowPad, ShadowPad - 2f, _curW, _curH);
                float radius = spec != null
                    ? (_expanded ? spec.OuterRadius : Math.Min(spec.OuterRadius, _curH * 0.5f))
                    : Math.Max(6f, Math.Min(_curR, _curH * 0.5f));

                if (spec != null)
                {
                    int liftD = _hovering ? 7 : 0;
                    Color fillD = Color.FromArgb(isLiquidGlass ? Math.Min(spec.Alpha, (int)(255 * (_settings.OpacityPercent / 100.0))) : spec.Alpha,
                        Math.Min(255, spec.OuterBg.R + liftD),
                        Math.Min(255, spec.OuterBg.G + liftD),
                        Math.Min(255, spec.OuterBg.B + liftD));
                    if (spec.ShadowOffset <= 0f)
                    {
                        for (int i = isLiquidGlass ? 4 : 3; i >= 1; i--)
                        {
                            float spread = i * (isLiquidGlass ? 2.6f : 2.1f);
                            int alpha = isLiquidGlass ? (26 * (5 - i) / 4) : (22 * (4 - i) / 3);
                            var sr = new RectangleF(pillRect.X - spread * 0.5f, pillRect.Y + i * 1.45f, pillRect.Width + spread, pillRect.Height + spread * 0.7f);
                            using (var sp = IslandRenderers.RoundedPath(sr, radius + spread * 0.4f))
                            using (var sb = new SolidBrush(Color.FromArgb(alpha, 6, 10, 22)))
                                g.FillPath(sb, sp);
                        }
                    }

                    if (isLiquidGlass)
                    {
                        int scrX = winX + (int)Math.Round(pillRect.X * sc);
                        int scrY = winY + (int)Math.Round(pillRect.Y * sc);
                        int scrW = Math.Max(16, (int)Math.Round(pillRect.Width * sc));
                        int scrH = Math.Max(16, (int)Math.Round(pillRect.Height * sc));
                        _liquidGlass.DrawLiquidGlassPill(
                            g, pillRect, radius, scrX, scrY, scrW, scrH,
                            _glassLightNx, _glassLightNy,
                            _settings.OpacityPercent / 100f,
                            _expandT >= 0.45f, _hovering);
                    }
                    else
                    {
                        DrapeoRenderers.DrawSurfaceCard(g, pillRect, radius, fillD, spec.Border, spec.BorderWidth, _expanded ? spec.ShadowOffset : Math.Min(2f, spec.ShadowOffset), spec.GlassRim, false);
                    }

                    using (var path = IslandRenderers.RoundedPath(pillRect, radius))
                    {
                        g.SetClip(path);
                        if (spec.Look == DrapeoLook.Minecraft)
                            DrapeoRenderers.DrawMinecraftGrassCap(g, pillRect, _expandT >= 0.45f);
                        PopulateCtx(pal, activeAccent, spec);
                        if (_expandT < 0.45f) IslandRenderers.DrawCompact(g, pillRect, _ctx);
                        else IslandRenderers.DrawExpanded(g, pillRect, _ctx);
                        g.ResetClip();
                    }
                }
                else
                {
                    // Windhawk clean flat material: soft multi-step drop shadow (zero boxy outline!)
                    for (int i = 4; i >= 1; i--)
                    {
                        float spread = i * 2.1f;
                        int alpha = (pal.IsLight ? 13 : 28) * (5 - i) / 4;
                        var sr = new RectangleF(pillRect.X - spread * 0.5f, pillRect.Y + i * 1.4f, pillRect.Width + spread, pillRect.Height + spread * 0.7f);
                        using (var sp = IslandRenderers.RoundedPath(sr, radius + spread * 0.4f))
                        using (var sb = new SolidBrush(Color.FromArgb(alpha, 0, 0, 0)))
                            g.FillPath(sb, sp);
                    }

                    int matAlpha = _settings.Material == BackdropMaterial.Acrylic
                        ? (int)Math.Round(255 * Math.Min(0.84, _settings.OpacityPercent / 100.0))
                        : (_settings.Material == BackdropMaterial.Translucent
                            ? (int)Math.Round(255 * Math.Min(0.89, _settings.OpacityPercent / 100.0))
                            : (int)Math.Round(255 * (_settings.OpacityPercent / 100.0)));
                    int lift = _hovering ? (pal.IsLight ? 6 : 9) : 0;

                    using (var path = IslandRenderers.RoundedPath(pillRect, radius))
                    {
                        Color topC = Color.FromArgb(matAlpha,
                            Math.Min(255, pal.TopBg.R + lift),
                            Math.Min(255, pal.TopBg.G + lift),
                            Math.Min(255, pal.TopBg.B + lift));
                        Color botC = Color.FromArgb(matAlpha,
                            Math.Min(255, pal.BottomBg.R + lift / 2),
                            Math.Min(255, pal.BottomBg.G + lift / 2),
                            Math.Min(255, pal.BottomBg.B + lift / 2));
                        using (var bg = new LinearGradientBrush(pillRect, topC, botC, LinearGradientMode.Vertical))
                            g.FillPath(bg, path);

                        g.SetClip(path);
                        using (var wash = new LinearGradientBrush(pillRect, Color.FromArgb(pal.IsLight ? 18 : 30, activeAccent), Color.FromArgb(0, activeAccent), LinearGradientMode.Vertical))
                            g.FillRectangle(wash, pillRect);

                        if (_settings.Material == BackdropMaterial.Acrylic && _noiseBrush != null)
                        {
                            using (var sheen = new LinearGradientBrush(pillRect, Color.FromArgb(pal.IsLight ? 38 : 16, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), LinearGradientMode.Vertical))
                                g.FillRectangle(sheen, pillRect.X, pillRect.Y, pillRect.Width, pillRect.Height * 0.48f);
                            g.FillRectangle(_noiseBrush, pillRect);
                        }

                        PopulateCtx(pal, activeAccent, null);
                        if (_expandT < 0.45f) IslandRenderers.DrawCompact(g, pillRect, _ctx);
                        else IslandRenderers.DrawExpanded(g, pillRect, _ctx);
                        g.ResetClip();
                    }
                }
            }

            IntPtr screenDc = Native.GetDC(IntPtr.Zero);
            var dst = new Native.POINT { X = winX, Y = winY };
            var size = new Native.SIZE { cx = pxW, cy = pxH };
            var src = new Native.POINT { X = 0, Y = 0 };
            var blend = new Native.BLENDFUNCTION { BlendOp = Native.AC_SRC_OVER, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = Native.AC_SRC_ALPHA };
            Native.UpdateLayeredWindow(_hwnd, screenDc, ref dst, ref size, _memDc, ref src, 0, ref blend, Native.ULW_ALPHA);
            Native.ReleaseDC(IntPtr.Zero, screenDc);

            if (!_autoHiddenByEdge && !_manuallyHidden)
            {
                SyncCompanionOrbs(winX, winY, sc, wa, forceShowOrbs: false);
            }
        }

        private void RefreshOrbHandles()
        {
            if (_leftOrbHwnd == IntPtr.Zero || !Native.IsWindow(_leftOrbHwnd))
            {
                _leftOrbHwnd = Native.FindWindowW(null, "AvoraLeftOrb");
                if (_leftOrbHwnd != IntPtr.Zero) IslandLiquidGlassEngine.RegisterExcludedWindow(_leftOrbHwnd);
                _lastLeftOrbX = int.MinValue;
                _lastLeftOrbY = int.MinValue;
            }
            if (_rightOrbHwnd == IntPtr.Zero || !Native.IsWindow(_rightOrbHwnd))
            {
                _rightOrbHwnd = Native.FindWindowW(null, "AvoraRightOrb");
                if (_rightOrbHwnd != IntPtr.Zero) IslandLiquidGlassEngine.RegisterExcludedWindow(_rightOrbHwnd);
                _lastRightOrbX = int.MinValue;
                _lastRightOrbY = int.MinValue;
            }
        }

        // Frame-locked companion orb sync: rides the exact spring width of AvoraIslandLiteWnd
        // on every RenderFrame() tick (0% idle CPU, zero IPC lag, zero overlap/stranding!)
        private void SyncCompanionOrbs(int winX, int winY, float sc, Native.RECT wa, bool forceShowOrbs)
        {
            if ((_leftOrbHwnd == IntPtr.Zero || !Native.IsWindow(_leftOrbHwnd)) ||
                (_rightOrbHwnd == IntPtr.Zero || !Native.IsWindow(_rightOrbHwnd)))
            {
                long now;
                Native.QueryPerformanceCounter(out now);
                if (!forceShowOrbs && now < _nextOrbProbeQpc) return;
                _nextOrbProbeQpc = now + (_qpcFreq / 2);
                RefreshOrbHandles();
                if (_leftOrbHwnd == IntPtr.Zero && _rightOrbHwnd == IntPtr.Zero) return;
            }

            int visLeft = winX + (int)Math.Round(ShadowPad * sc);
            int visRight = winX + (int)Math.Round((ShadowPad + _curW) * sc);
            float pillTopOff = _settings.Position == IslandPosition.BottomCenter
                ? (ShadowPad - 2f + Math.Max(0f, _curH - CompactH))
                : (ShadowPad - 2f);
            int visTop = winY + (int)Math.Round(pillTopOff * sc);
            int compactPx = (int)Math.Round(CompactH * sc);

            int orbPx = (int)Math.Round(34.0 * _dpi);
            int padX = (int)Math.Round(7.0 * _dpi);
            int padY = (int)Math.Round(6.0 * _dpi);
            int gapPx = (int)Math.Round(8.0 * _dpi);
            int visOrbY = visTop + (compactPx - orbPx) / 2;
            int oy = Math.Max(wa.Top - padY, visOrbY - padY);
            // Synchronous 0ms lockstep when cross-process (AvoraIsland.exe);
            // SWP_ASYNCWINDOWPOS when in-process (Avora.exe) so this background STA thread
            // never deadlocks or re-enters WinUI 3's CoreMessagingXP thread!
            uint baseSwpFlags = Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE;

            bool leftShow = _leftOrbHwnd != IntPtr.Zero && (Native.IsWindowVisible(_leftOrbHwnd) || (forceShowOrbs && _leftOrbWasVisBeforeAutoHide));
            if (leftShow)
            {
                int lx = Math.Max(wa.Left + (int)Math.Round(4.0 * _dpi) - padX, visLeft - gapPx - orbPx - padX);
                if (forceShowOrbs || lx != _lastLeftOrbX || oy != _lastLeftOrbY)
                {
                    _lastLeftOrbX = lx;
                    _lastLeftOrbY = oy;
                    uint f = baseSwpFlags | (forceShowOrbs ? Native.SWP_SHOWWINDOW : 0u);
                    if (Native.IsOwnProcessWindow(_leftOrbHwnd)) f |= Native.SWP_ASYNCWINDOWPOS;
                    Native.SetWindowPos(_leftOrbHwnd, IntPtr.Zero, lx, oy, 0, 0, f);
                }
            }
            bool rightShow = _rightOrbHwnd != IntPtr.Zero && (Native.IsWindowVisible(_rightOrbHwnd) || (forceShowOrbs && _rightOrbWasVisBeforeAutoHide));
            if (rightShow)
            {
                int rx = Math.Min(wa.Right - orbPx - (int)Math.Round(4.0 * _dpi) - padX, visRight + gapPx - padX);
                if (forceShowOrbs || rx != _lastRightOrbX || oy != _lastRightOrbY)
                {
                    _lastRightOrbX = rx;
                    _lastRightOrbY = oy;
                    uint f = baseSwpFlags | (forceShowOrbs ? Native.SWP_SHOWWINDOW : 0u);
                    if (Native.IsOwnProcessWindow(_rightOrbHwnd)) f |= Native.SWP_ASYNCWINDOWPOS;
                    Native.SetWindowPos(_rightOrbHwnd, IntPtr.Zero, rx, oy, 0, 0, f);
                }
            }
        }

        private void PopulateCtx(ThemePalette pal, Color activeAccent, DrapeoStyleSpec spec)
        {
            _ctx.Settings = _settings;
            _ctx.Pal = pal;
            _ctx.ActiveAccent = activeAccent;
            _ctx.Telemetry = _telemetry;
            _ctx.Weather = _weather;
            _ctx.Aqi = _aqi;
            _ctx.Lyrics = _lyrics;
            _ctx.Downloads = _downloads;
            _ctx.Clips = _clips;
            _ctx.BtDevices = _btDevices;
            _ctx.Hits = _hits;
            _ctx.FontTime = _fontTime;
            _ctx.FontTitle = _fontTitle;
            _ctx.FontBody = _fontBody;
            _ctx.FontSmall = _fontSmall;
            _ctx.FontMicro = _fontMicro;
            _ctx.FontBig = _fontBig;
            _ctx.FontMono = _fontMono;
            _ctx.NowPlayingTitle = _nowPlayingTitle;
            _ctx.NowPlayingSrc = _nowPlayingSrc;
            _ctx.CamActive = _camActive;
            _ctx.MicActive = _micActive;
            _ctx.MicMuted = _micMuted;
            _ctx.AudioPeak = _audioPeak;
            _ctx.Bars = _bars;
            _ctx.Phase = _phase;
            _ctx.LastVolToastAlpha = _lastVolToastAlpha;
            _ctx.LastVolScalar = _lastVolScalar;
            _ctx.LastVolMuted = _lastVolMuted;
            _ctx.LastBrightToastAlpha = _lastBrightToastAlpha;
            _ctx.LastBrightPct = _lastBrightPct;
            _ctx.FocusRunning = _focusRunning;
            _ctx.FocusRemaining = _focusRunning ? (_focusEndUtc > DateTime.UtcNow ? _focusEndUtc - DateTime.UtcNow : TimeSpan.Zero) : TimeSpan.Zero;
            _ctx.ClockPulse = _clockPulse;
            _ctx.Tab = _tab;
            _ctx.DrapeoSpec = spec;
            _ctx.HoverId = _hoverId;
            _ctx.PressedId = _pressedId;
            _ctx.HoverMix = _hoverMix;
            _ctx.QaToastId = _qaToastId;
            _ctx.QaToastText = _qaToastText;
            _ctx.QaToastAlpha = _qaToastAlpha;
            _ctx.KineticOpen = _kinetic != null && _kinetic.IsOpen;
        }

        private void ShowContextMenu()
        {
            IntPtr menu = Native.CreatePopupMenu();
            Native.AppendMenuW(menu, Native.MF_STRING | (_settings.PinExpanded ? Native.MF_CHECKED : 0), new UIntPtr(CMD_PIN), "Pin expanded");
            Native.AppendMenuW(menu, Native.MF_STRING, new UIntPtr(CMD_KINETIC), "Kinetic lyrics (full screen)");
            Native.AppendMenuW(menu, Native.MF_STRING | (_settings.EnableStyledTaskbar ? Native.MF_CHECKED : 0), new UIntPtr(CMD_TASKBAR_TOG), "Custom Taskbar (16 themes)");
            Native.AppendMenuW(menu, Native.MF_STRING, new UIntPtr(CMD_QUICK_SETTINGS), "Quick Settings (Wi-Fi, Bluetooth, Win+A)");
            Native.AppendMenuW(menu, Native.MF_STRING, new UIntPtr(CMD_GENIE_DEMO), "Preview Fluid Funnel minimize");
            Native.AppendMenuW(menu, Native.MF_STRING | (_settings.EnableAltTabAnim ? Native.MF_CHECKED : 0), new UIntPtr(CMD_ALTTAB_TOG), "Animated Alt+Tab switcher");
            Native.AppendMenuW(menu, Native.MF_STRING | (_settings.EnableDesktopAnim ? Native.MF_CHECKED : 0), new UIntPtr(CMD_DESKTOP_TOG), "Animated Desktop switcher");
            Native.AppendMenuW(menu, Native.MF_STRING, new UIntPtr(CMD_ALTTAB_DEMO), "Preview Alt+Tab switcher");
            Native.AppendMenuW(menu, Native.MF_STRING, new UIntPtr(CMD_DESKTOP_DEMO), "Preview Desktop switcher");
            IntPtr tbMenu = Native.CreatePopupMenu();
            for (int i = 0; i < TaskbarThemeSpec.All.Length; i++)
                Native.AppendMenuW(tbMenu, Native.MF_STRING | (_settings.TaskbarTheme == (TaskbarThemeId)i ? Native.MF_CHECKED : 0), new UIntPtr(CMD_TB_BASE + (uint)i), TaskbarThemeSpec.All[i].Name);
            Native.AppendMenuW(menu, Native.MF_POPUP, new UIntPtr((ulong)tbMenu.ToInt64()), "Taskbar theme");
            Native.AppendMenuW(menu, Native.MF_SEPARATOR, UIntPtr.Zero, null);

            IntPtr lookMenu = BuildEnumMenu(CMD_LOOK_BASE, new[] { "Minimal (Classic Themes)", "Material (Sage)", "Arcade (Pixel)", "Mica Quiet", "Neo (Outlined)", "Monochrome (OLED Red)", "Matte (Flat)", "Liquid Glass", "Minecraft (Voxel)" }, (int)_settings.Look);
            Native.AppendMenuW(menu, Native.MF_POPUP, new UIntPtr((ulong)lookMenu.ToInt64()), "Studio look");

            IntPtr themeMenu = BuildEnumMenu(CMD_THEME_BASE, new[] { "Obsidian", "Graphite", "Slate", "Nord", "Evergreen", "Espresso", "Plum", "Porcelain" }, (int)_settings.Theme);
            Native.AppendMenuW(menu, Native.MF_POPUP, new UIntPtr((ulong)themeMenu.ToInt64()), "Minimal theme (AvoraIsland)");

            IntPtr matMenu = BuildEnumMenu(CMD_MATERIAL_BASE, new[] { "Solid (Flat)", "Translucent", "Acrylic (Frosted)" }, (int)_settings.Material);
            Native.AppendMenuW(menu, Native.MF_POPUP, new UIntPtr((ulong)matMenu.ToInt64()), "Backdrop material");

            IntPtr charMenu = BuildEnumMenu(CMD_CHAR_BASE, new[] { "Minimal Clock", "Sky Cat", "Aurora Planet", "Astronaut", "Black Hole" }, (int)_settings.Character);
            Native.AppendMenuW(menu, Native.MF_POPUP, new UIntPtr((ulong)charMenu.ToInt64()), "Clock character");

            IntPtr specMenu = BuildEnumMenu(CMD_SPEC_BASE, new[] { "Bars", "Mirror", "Wave", "Dots" }, (int)_settings.Spectrum);
            Native.AppendMenuW(menu, Native.MF_POPUP, new UIntPtr((ulong)specMenu.ToInt64()), "Spectrum style");

            IntPtr progMenu = BuildEnumMenu(CMD_PROG_BASE, new[] { "Pill", "Glow", "Minimal" }, (int)_settings.ProgressStyle);
            Native.AppendMenuW(menu, Native.MF_POPUP, new UIntPtr((ulong)progMenu.ToInt64()), "Progress bar style");

            IntPtr animMenu = BuildEnumMenu(CMD_ANIM_BASE, new[] { "Smooth", "Default", "Bouncy", "Snappy" }, (int)_settings.Animation);
            Native.AppendMenuW(menu, Native.MF_POPUP, new UIntPtr((ulong)animMenu.ToInt64()), "Animation style");

            IntPtr posMenu = BuildEnumMenu(CMD_POS_BASE, new[] { "Top Center", "Top Left", "Top Right", "Bottom Center" }, (int)_settings.Position);
            Native.AppendMenuW(menu, Native.MF_POPUP, new UIntPtr((ulong)posMenu.ToInt64()), "Position");

            int[] scales = { 85, 100, 115, 130 };
            IntPtr scaleMenu = Native.CreatePopupMenu();
            for (int i = 0; i < scales.Length; i++)
                Native.AppendMenuW(scaleMenu, Native.MF_STRING | (_settings.ScalePercent == scales[i] ? Native.MF_CHECKED : 0), new UIntPtr(CMD_SCALE_BASE + (uint)i), scales[i] + "%");
            Native.AppendMenuW(menu, Native.MF_POPUP, new UIntPtr((ulong)scaleMenu.ToInt64()), "Size scale");

            int[] ops = { 100, 96, 88, 76 };
            IntPtr opMenu = Native.CreatePopupMenu();
            for (int i = 0; i < ops.Length; i++)
                Native.AppendMenuW(opMenu, Native.MF_STRING | (_settings.OpacityPercent == ops[i] ? Native.MF_CHECKED : 0), new UIntPtr(CMD_OPACITY_BASE + (uint)i), ops[i] + "%");
            Native.AppendMenuW(menu, Native.MF_POPUP, new UIntPtr((ulong)opMenu.ToInt64()), "Opacity");

            IntPtr aqiMenu = BuildEnumMenu(CMD_AQI_BASE, new[] { "US AQI", "European AQI", "Indian AQI" }, (int)_settings.AqiUnit);
            Native.AppendMenuW(menu, Native.MF_POPUP, new UIntPtr((ulong)aqiMenu.ToInt64()), "AQI scale");

            int[] syncs = { -500, -250, 0, 250, 500 };
            IntPtr syncMenu = Native.CreatePopupMenu();
            for (int i = 0; i < syncs.Length; i++)
                Native.AppendMenuW(syncMenu, Native.MF_STRING | (_settings.LyricsOffsetMs == syncs[i] ? Native.MF_CHECKED : 0), new UIntPtr(CMD_SYNC_BASE + (uint)i), syncs[i] + " ms");
            Native.AppendMenuW(menu, Native.MF_POPUP, new UIntPtr((ulong)syncMenu.ToInt64()), "Lyrics sync");

            IntPtr focusMenu = Native.CreatePopupMenu();
            Native.AppendMenuW(focusMenu, Native.MF_STRING, new UIntPtr(CMD_FOCUS_25), "Start 25 min focus");
            Native.AppendMenuW(focusMenu, Native.MF_STRING, new UIntPtr(CMD_FOCUS_5), "Start 5 min break");
            Native.AppendMenuW(focusMenu, Native.MF_STRING, new UIntPtr(CMD_FOCUS_STOP), "Stop timer");
            Native.AppendMenuW(menu, Native.MF_POPUP, new UIntPtr((ulong)focusMenu.ToInt64()), "Focus timer");

            Native.AppendMenuW(menu, Native.MF_SEPARATOR, UIntPtr.Zero, null);
            Native.AppendMenuW(menu, Native.MF_STRING | (_settings.ShowCollapsedLyrics ? Native.MF_CHECKED : 0), new UIntPtr(CMD_TOG_PILL_LYRICS), "Show lyrics on pill");
            Native.AppendMenuW(menu, Native.MF_STRING | (_settings.ShowWeather ? Native.MF_CHECKED : 0), new UIntPtr(CMD_TOG_WEATHER), "Weather on pill");
            Native.AppendMenuW(menu, Native.MF_STRING | (_settings.ShowTransferRings ? Native.MF_CHECKED : 0), new UIntPtr(CMD_TOG_RINGS), "Transfer rings on pill");
            Native.AppendMenuW(menu, Native.MF_STRING | (_settings.ShowPrivacyDots ? Native.MF_CHECKED : 0), new UIntPtr(CMD_TOG_PRIVACY), "Camera / Mic dots");
            Native.AppendMenuW(menu, Native.MF_STRING | (_settings.ShowSpectrum ? Native.MF_CHECKED : 0), new UIntPtr(CMD_TOG_SPECTRUM), "Audio spectrum");
            Native.AppendMenuW(menu, Native.MF_STRING | (_settings.LiveTrackTint ? Native.MF_CHECKED : 0), new UIntPtr(CMD_TOG_TINT), "Live track accent tint");
            Native.AppendMenuW(menu, Native.MF_STRING | (_settings.ReactToClock ? Native.MF_CHECKED : 0), new UIntPtr(CMD_TOG_REACT_CLOCK), "React to clock");
            Native.AppendMenuW(menu, Native.MF_STRING | (_settings.Use12Hour ? Native.MF_CHECKED : 0), new UIntPtr(CMD_TOG_12H), "12-hour clock");
            Native.AppendMenuW(menu, Native.MF_STRING | (_settings.ShowSeconds ? Native.MF_CHECKED : 0), new UIntPtr(CMD_TOG_SECONDS), "Show seconds");
            Native.AppendMenuW(menu, Native.MF_STRING | (_settings.WeekStartsMonday ? Native.MF_CHECKED : 0), new UIntPtr(CMD_TOG_WEEK_MON), "Week starts Monday");
            Native.AppendMenuW(menu, Native.MF_STRING | (_settings.FollowMouseMonitor ? Native.MF_CHECKED : 0), new UIntPtr(CMD_TOG_FOLLOW_MOUSE), "Follow mouse monitor");
            Native.AppendMenuW(menu, Native.MF_STRING | (_settings.EnableAirQuality ? Native.MF_CHECKED : 0), new UIntPtr(CMD_TOG_AQI), "Air quality (Open-Meteo)");
            Native.AppendMenuW(menu, Native.MF_SEPARATOR, UIntPtr.Zero, null);
            Native.AppendMenuW(menu, Native.MF_STRING, new UIntPtr(CMD_CLEAR_LYRICS), "Clear lyrics cache");
            Native.AppendMenuW(menu, Native.MF_STRING | (_settings.AutoHideTopEdge ? Native.MF_CHECKED : 0), new UIntPtr(CMD_TOG_AUTO_HIDE), "Auto-hide near top edge");
            Native.AppendMenuW(menu, Native.MF_STRING, new UIntPtr(CMD_OPEN_STUDIO), "Open Avora Studio");
            Native.AppendMenuW(menu, Native.MF_STRING, new UIntPtr(CMD_HIDE), "Hide Island (Ctrl+Alt+D)");
            Native.AppendMenuW(menu, Native.MF_STRING, new UIntPtr(CMD_EXIT), "Exit All Avora (Ctrl+Alt+Shift+Q)");

            Native.POINT pt;
            Native.GetCursorPos(out pt);
            Native.SetForegroundWindow(_hwnd);
            uint cmd;
            _inContextMenu = true;
            try
            {
                cmd = Native.TrackPopupMenuEx(menu, Native.TPM_RIGHTBUTTON | Native.TPM_RETURNCMD | Native.TPM_NONOTIFY, pt.X, pt.Y, _hwnd, IntPtr.Zero);
            }
            finally
            {
                _inContextMenu = false;
                _prevAnyMouseDown = IsAnyMouseButtonDown();
            }
            Native.DestroyMenu(menu);

            if (cmd == CMD_PIN) { _settings.PinExpanded = !_settings.PinExpanded; SetExpanded(_settings.PinExpanded); }
            else if (cmd == CMD_TOG_WEATHER) _settings.ShowWeather = !_settings.ShowWeather;
            else if (cmd == CMD_TOG_PRIVACY) { _settings.ShowPrivacyDots = !_settings.ShowPrivacyDots; RefreshMediaAndPrivacy(); }
            else if (cmd == CMD_TOG_SPECTRUM) _settings.ShowSpectrum = !_settings.ShowSpectrum;
            else if (cmd == CMD_TOG_PILL_LYRICS) { _settings.ShowCollapsedLyrics = !_settings.ShowCollapsedLyrics; StartAnim(); }
            else if (cmd == CMD_TOG_RINGS) _settings.ShowTransferRings = !_settings.ShowTransferRings;
            else if (cmd == CMD_TOG_SECONDS) _settings.ShowSeconds = !_settings.ShowSeconds;
            else if (cmd == CMD_TOG_12H) _settings.Use12Hour = !_settings.Use12Hour;
            else if (cmd == CMD_TOG_WEEK_MON) _settings.WeekStartsMonday = !_settings.WeekStartsMonday;
            else if (cmd == CMD_TOG_FOLLOW_MOUSE) _settings.FollowMouseMonitor = !_settings.FollowMouseMonitor;
            else if (cmd == CMD_TOG_REACT_CLOCK) _settings.ReactToClock = !_settings.ReactToClock;
            else if (cmd == CMD_TOG_TINT) _settings.LiveTrackTint = !_settings.LiveTrackTint;
            else if (cmd == CMD_TOG_AQI) { _settings.EnableAirQuality = !_settings.EnableAirQuality; if (_settings.EnableAirQuality) _aqi.RefreshAsync(_weather.Latitude, _weather.Longitude, delegate { RequestAsyncRefresh(); }); }
            else if (cmd == CMD_FOCUS_25) { _focusRunning = true; _focusEndUtc = DateTime.UtcNow.AddMinutes(25); }
            else if (cmd == CMD_FOCUS_5) { _focusRunning = true; _focusEndUtc = DateTime.UtcNow.AddMinutes(5); }
            else if (cmd == CMD_FOCUS_STOP) { _focusRunning = false; }
            else if (cmd == CMD_CLEAR_LYRICS) { int fc; long bc; LyricsEngine.ClearCache(out fc, out bc); }
            else if (cmd == CMD_KINETIC) { var sp = DrapeoStyleSpec.Get(_settings.Look); _kinetic.Toggle(_nowPlayingTitle, _nowPlayingSrc, _lyrics, _settings.LyricsOffsetMs, sp != null ? sp.Accent : ThemePalette.Get(_settings.Theme).Accent, null); return; }
            else if (cmd == CMD_TASKBAR_TOG) { _settings.EnableStyledTaskbar = !_settings.EnableStyledTaskbar; _taskbar.ApplyVisibility(); }
            else if (cmd == CMD_QUICK_SETTINGS) { if (_taskbar != null) _taskbar.ToggleQuickSettings(); return; }
            else if (cmd == CMD_GENIE_DEMO) { _genie.PreviewDemo(); return; }
            else if (cmd == CMD_ALTTAB_TOG) { _settings.EnableAltTabAnim = !_settings.EnableAltTabAnim; if (_switcherHook != null) _switcherHook.Sync(); }
            else if (cmd == CMD_DESKTOP_TOG) { _settings.EnableDesktopAnim = !_settings.EnableDesktopAnim; if (_switcherHook != null) _switcherHook.Sync(); }
            else if (cmd == CMD_ALTTAB_DEMO) { if (_altTab != null) _altTab.PreviewDemo(); return; }
            else if (cmd == CMD_DESKTOP_DEMO) { if (_desktopSwitcher != null) _desktopSwitcher.PreviewDemo(); return; }
            else if (cmd >= CMD_TB_BASE && cmd < CMD_TB_BASE + 16) { _settings.TaskbarTheme = (TaskbarThemeId)(cmd - CMD_TB_BASE); _settings.EnableStyledTaskbar = true; _taskbar.ApplyVisibility(); }
            else if (cmd >= CMD_LOOK_BASE && cmd < CMD_LOOK_BASE + 9) { _settings.Look = (DrapeoLook)(cmd - CMD_LOOK_BASE); _tab = _settings.Look == DrapeoLook.None ? _tab : IslandTab.Dash; }
            else if (cmd >= CMD_THEME_BASE && cmd < CMD_THEME_BASE + 8) { _settings.Look = DrapeoLook.None; _settings.Theme = (IslandThemeId)(cmd - CMD_THEME_BASE); }
            else if (cmd >= CMD_MATERIAL_BASE && cmd < CMD_MATERIAL_BASE + 3) _settings.Material = (BackdropMaterial)(cmd - CMD_MATERIAL_BASE);
            else if (cmd >= CMD_CHAR_BASE && cmd < CMD_CHAR_BASE + 5) _settings.Character = (ClockCharacter)(cmd - CMD_CHAR_BASE);
            else if (cmd >= CMD_SPEC_BASE && cmd < CMD_SPEC_BASE + 4) _settings.Spectrum = (SpectrumStyle)(cmd - CMD_SPEC_BASE);
            else if (cmd >= CMD_PROG_BASE && cmd < CMD_PROG_BASE + 3) _settings.ProgressStyle = (ProgressBarStyle)(cmd - CMD_PROG_BASE);
            else if (cmd >= CMD_ANIM_BASE && cmd < CMD_ANIM_BASE + 4) _settings.Animation = (AnimStyle)(cmd - CMD_ANIM_BASE);
            else if (cmd >= CMD_POS_BASE && cmd < CMD_POS_BASE + 4) _settings.Position = (IslandPosition)(cmd - CMD_POS_BASE);
            else if (cmd >= CMD_SCALE_BASE && cmd < CMD_SCALE_BASE + 4) _settings.ScalePercent = scales[cmd - CMD_SCALE_BASE];
            else if (cmd >= CMD_OPACITY_BASE && cmd < CMD_OPACITY_BASE + 4) _settings.OpacityPercent = ops[cmd - CMD_OPACITY_BASE];
            else if (cmd >= CMD_AQI_BASE && cmd < CMD_AQI_BASE + 3) _settings.AqiUnit = (AqiScale)(cmd - CMD_AQI_BASE);
            else if (cmd >= CMD_SYNC_BASE && cmd < CMD_SYNC_BASE + 5) _settings.LyricsOffsetMs = syncs[cmd - CMD_SYNC_BASE];
            else if (cmd == CMD_OPEN_STUDIO)
            {
                if (Program.OpenStudioRequested != null)
                {
                    Program.OpenStudioRequested();
                    return;
                }
                var running = Process.GetProcessesByName("Avora");
                bool anyRunning = running.Length > 0;
                for (int i = 0; i < running.Length; i++) running[i].Dispose();
                if (anyRunning)
                {
                    IntPtr existingHwnd = Native.FindWindowW(null, "Avora");
                    if (existingHwnd != IntPtr.Zero)
                    {
                        Native.ShowWindow(existingHwnd, Native.SW_RESTORE);
                        Native.SetForegroundWindow(existingHwnd);
                    }
                }
                else
                {
                    string studio = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Avora.exe");
                    if (!File.Exists(studio)) studio = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\..\App.UI\bin\Release\net8.0-windows10.0.19041.0\win-x64\Avora.exe"));
                    if (File.Exists(studio)) { try { Process.Start(studio); } catch { } }
                }
                return;
            }
            else if (cmd == CMD_HIDE) { HideIslandAndOrbs(isAutoHide: false); return; }
            else if (cmd == CMD_TOG_AUTO_HIDE) { _settings.AutoHideTopEdge = !_settings.AutoHideTopEdge; SyncAutoHideTimer(); }
            else if (cmd == CMD_EXIT) { TerminateAllAvoraFromIsland(); return; }
            else return;

            _settings.Save();
            SyncGlassTimer();
            RenderFrame();
            if ((cmd >= CMD_LOOK_BASE && cmd < CMD_LOOK_BASE + 9) || (cmd >= CMD_THEME_BASE && cmd < CMD_THEME_BASE + 8))
            {
                if (Program.ThemeChanged != null)
                    Program.ThemeChanged(_settings.Look.ToString(), _settings.Theme.ToString());
            }
        }

        private void SyncGlassTimer()
        {
            if (_hwnd == IntPtr.Zero) return;
            bool want = _settings.Look == DrapeoLook.LiquidGlass;
            if (want && !_glassTimerActive)
            {
                Native.SetTimer(_hwnd, TIMER_GLASS, 220, IntPtr.Zero);
                _glassTimerActive = true;
            }
            else if (!want && _glassTimerActive)
            {
                Native.KillTimer(_hwnd, TIMER_GLASS);
                _glassTimerActive = false;
                _liquidGlass.Dispose();
            }
        }

        private void OnGlassRefreshTick()
        {
            if (_settings.Look != DrapeoLook.LiquidGlass || _autoHiddenByEdge || _manuallyHidden || !Native.IsWindowVisible(_hwnd)) return;
            RenderFrame();
            if (Math.Abs(_liquidGlass.TargetLuma - _liquidGlass.SmoothLuma) > 1.2f)
                StartAnim();
        }

        private void SyncAutoHideTimer()
        {
            if (_hwnd == IntPtr.Zero) return;
            if (_settings.AutoHideTopEdge)
            {
                long nowQpc;
                Native.QueryPerformanceCounter(out nowQpc);
                _lastHoverEdgeQpc = nowQpc;
                if (!_autoHideTimerActive)
                {
                    Native.SetTimer(_hwnd, TIMER_AUTO_HIDE, 80, IntPtr.Zero);
                    _autoHideTimerActive = true;
                }
            }
            else
            {
                if (_autoHideTimerActive)
                {
                    Native.KillTimer(_hwnd, TIMER_AUTO_HIDE);
                    _autoHideTimerActive = false;
                }
                if (_autoHiddenByEdge)
                {
                    SetAutoHidden(false);
                }
            }
        }

        private void OnAutoHideTick()
        {
            if (!_settings.AutoHideTopEdge)
            {
                SyncAutoHideTimer();
                return;
            }
            if (_manuallyHidden)
            {
                EnsureOrbsHiddenWhileAutoHidden();
                return;
            }

            long nowQpc;
            Native.QueryPerformanceCounter(out nowQpc);

            bool externalKeep = Program.ExternalKeepVisible != null && Program.ExternalKeepVisible();
            if (_expanded || _settings.PinExpanded || _inContextMenu || _dragSliderId != null || externalKeep)
            {
                _lastHoverEdgeQpc = nowQpc;
                if (_autoHiddenByEdge) SetAutoHidden(false);
                return;
            }

            Native.POINT pt;
            if (!Native.GetCursorPos(out pt)) return;

            var wa = Native.GetTargetWorkArea(_settings.FollowMouseMonitor);
            int edgeBand = Math.Max(6, (int)Math.Round(10f * _dpi));
            int halfZone = (int)Math.Round(260f * _dpi);
            int sideZone = (int)Math.Round(380f * _dpi);

            bool inHoriz;
            switch (_settings.Position)
            {
                case IslandPosition.TopLeft:
                    inHoriz = pt.X >= wa.Left && pt.X <= wa.Left + sideZone;
                    break;
                case IslandPosition.TopRight:
                    inHoriz = pt.X >= wa.Right - sideZone && pt.X <= wa.Right;
                    break;
                default:
                    int midX = (wa.Left + wa.Right) / 2;
                    inHoriz = Math.Abs(pt.X - midX) <= halfZone;
                    break;
            }

            bool inVertEdge = _settings.Position == IslandPosition.BottomCenter
                ? (pt.Y >= wa.Bottom - edgeBand && pt.Y <= wa.Bottom + 4)
                : (pt.Y >= wa.Top - 4 && pt.Y <= wa.Top + edgeBand);
            bool inEdgeZone = inHoriz && inVertEdge;

            if (_autoHiddenByEdge)
            {
                if (inEdgeZone)
                {
                    _lastHoverEdgeQpc = nowQpc;
                    SetAutoHidden(false);
                }
                else
                {
                    // Guard against late-created or externally re-shown orbs while Island is auto-hidden.
                    EnsureOrbsHiddenWhileAutoHidden();
                }
                return;
            }

            if (!Native.IsWindowVisible(_hwnd)) return;

            bool inIslandZone = false;
            Native.RECT wr;
            if (Native.GetWindowRect(_hwnd, out wr))
            {
                int padX = (int)Math.Round(60f * _dpi);
                int padY = (int)Math.Round(12f * _dpi);
                inIslandZone = pt.X >= wr.Left - padX && pt.X <= wr.Right + padX
                    && pt.Y >= wr.Top - padY && pt.Y <= wr.Bottom + padY;
            }

            if (inEdgeZone || inIslandZone)
            {
                _lastHoverEdgeQpc = nowQpc;
            }
            else if ((nowQpc - _lastHoverEdgeQpc) >= (_qpcFreq * 1100 / 1000))
            {
                SetAutoHidden(true);
            }
        }

        private void EnsureOrbsHiddenWhileAutoHidden()
        {
            RefreshOrbHandles();
            uint hideFlags = Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | Native.SWP_HIDEWINDOW | Native.SWP_ASYNCWINDOWPOS;
            if (_leftOrbHwnd != IntPtr.Zero && Native.IsWindow(_leftOrbHwnd) && Native.IsWindowVisible(_leftOrbHwnd))
            {
                _leftOrbWasVisBeforeAutoHide = true;
                Native.SetWindowPos(_leftOrbHwnd, IntPtr.Zero, 0, 0, 0, 0, hideFlags);
                if (Program.AutoHideChanged != null) Program.AutoHideChanged(true);
            }
            if (_rightOrbHwnd != IntPtr.Zero && Native.IsWindow(_rightOrbHwnd) && Native.IsWindowVisible(_rightOrbHwnd))
            {
                _rightOrbWasVisBeforeAutoHide = true;
                Native.SetWindowPos(_rightOrbHwnd, IntPtr.Zero, 0, 0, 0, 0, hideFlags);
                if (Program.AutoHideChanged != null) Program.AutoHideChanged(true);
            }
        }

        private void HideIslandAndOrbs(bool isAutoHide)
        {
            if (isAutoHide)
            {
                if (_autoHiddenByEdge || _manuallyHidden) return;
                if (Program.ExternalKeepVisible != null && Program.ExternalKeepVisible()) return;
                if (!Native.IsWindowVisible(_hwnd)) return;
                _autoHiddenByEdge = true;
            }
            else
            {
                _manuallyHidden = true;
                _autoHiddenByEdge = false;
            }

            RefreshOrbHandles();
            bool leftVis = _leftOrbHwnd != IntPtr.Zero && Native.IsWindow(_leftOrbHwnd) && Native.IsWindowVisible(_leftOrbHwnd);
            bool rightVis = _rightOrbHwnd != IntPtr.Zero && Native.IsWindow(_rightOrbHwnd) && Native.IsWindowVisible(_rightOrbHwnd);
            if (leftVis) _leftOrbWasVisBeforeAutoHide = true;
            if (rightVis) _rightOrbWasVisBeforeAutoHide = true;

            if (Program.AutoHideChanged != null) Program.AutoHideChanged(true);

            uint hideFlags = Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | Native.SWP_HIDEWINDOW | Native.SWP_ASYNCWINDOWPOS;
            if (leftVis) Native.SetWindowPos(_leftOrbHwnd, IntPtr.Zero, 0, 0, 0, 0, hideFlags);
            if (rightVis) Native.SetWindowPos(_rightOrbHwnd, IntPtr.Zero, 0, 0, 0, 0, hideFlags);
            Native.ShowWindow(_hwnd, Native.SW_HIDE);
            if (!isAutoHide) Native.TrimMemory();
        }

        private void ShowIslandAndOrbs(bool resetAutoHideTimer)
        {
            _autoHiddenByEdge = false;
            _manuallyHidden = false;
            if (resetAutoHideTimer)
            {
                long nowQpc;
                Native.QueryPerformanceCounter(out nowQpc);
                _lastHoverEdgeQpc = nowQpc;
            }

            _lastLeftOrbX = int.MinValue;
            _lastLeftOrbY = int.MinValue;
            _lastRightOrbX = int.MinValue;
            _lastRightOrbY = int.MinValue;
            RefreshOrbHandles();

            Native.ShowWindow(_hwnd, Native.SW_SHOWNOACTIVATE);
            RenderFrame();

            // Position & reveal orbs atomically directly beside the Island's exact current rect.
            var wa = Native.GetTargetWorkArea(_settings.FollowMouseMonitor);
            float sc = EffScale();
            int pxW = Math.Max(64, (int)Math.Ceiling((_curW + ShadowPad * 2f) * sc));
            int pxH = Math.Max(32, (int)Math.Ceiling((_curH + ShadowPad * 2f) * sc));
            int winX, winY;
            switch (_settings.Position)
            {
                case IslandPosition.TopLeft: winX = wa.Left + (int)(10 * _dpi); winY = wa.Top + (int)(4 * _dpi); break;
                case IslandPosition.TopRight: winX = wa.Right - pxW - (int)(10 * _dpi); winY = wa.Top + (int)(4 * _dpi); break;
                case IslandPosition.BottomCenter: winX = wa.Left + (wa.Right - wa.Left - pxW) / 2; winY = wa.Bottom - pxH - (int)(4 * _dpi); break;
                default: winX = wa.Left + (wa.Right - wa.Left - pxW) / 2; winY = wa.Top + (int)(4 * _dpi); break;
            }
            SyncCompanionOrbs(winX, winY, sc, wa, forceShowOrbs: true);
            _leftOrbWasVisBeforeAutoHide = false;
            _rightOrbWasVisBeforeAutoHide = false;

            if (Program.AutoHideChanged != null) Program.AutoHideChanged(false);
            KeepOnTop();
        }

        private void SetAutoHidden(bool hide)
        {
            if (hide) HideIslandAndOrbs(isAutoHide: true);
            else ShowIslandAndOrbs(resetAutoHideTimer: true);
        }

        private void RestoreOrbsAfterAutoHide()
        {
            RefreshOrbHandles();
            uint showFlags = Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW | Native.SWP_ASYNCWINDOWPOS;
            if (_leftOrbWasVisBeforeAutoHide && _leftOrbHwnd != IntPtr.Zero && Native.IsWindow(_leftOrbHwnd))
                Native.SetWindowPos(_leftOrbHwnd, IntPtr.Zero, 0, 0, 0, 0, showFlags);
            if (_rightOrbWasVisBeforeAutoHide && _rightOrbHwnd != IntPtr.Zero && Native.IsWindow(_rightOrbHwnd))
                Native.SetWindowPos(_rightOrbHwnd, IntPtr.Zero, 0, 0, 0, 0, showFlags);
            _leftOrbWasVisBeforeAutoHide = false;
            _rightOrbWasVisBeforeAutoHide = false;
            if (Program.AutoHideChanged != null) Program.AutoHideChanged(false);
        }

        private void TerminateAllAvoraFromIsland()
        {
            if (Program.QuitAllRequested != null)
            {
                Program.QuitAllRequested();
                return;
            }
            try { TaskbarStylerOverlay.RestoreAllNativeTaskbars(-1); } catch { }
            try { GenieAnimator.RestoreSystemMinimizeAnimation(); } catch { }
            int myPid = Process.GetCurrentProcess().Id;
            string[] names = { "Avora", "AvoraIsland", "AvoraIslandLite" };
            for (int n = 0; n < names.Length; n++)
            {
                try
                {
                    var procs = Process.GetProcessesByName(names[n]);
                    for (int i = 0; i < procs.Length; i++)
                    {
                        using (procs[i])
                        {
                            if (procs[i].Id != myPid)
                            {
                                try { procs[i].Kill(); } catch { }
                            }
                        }
                    }
                }
                catch { }
            }
            Native.DestroyWindow(_hwnd);
        }

        private static IntPtr BuildEnumMenu(uint baseId, string[] labels, int activeIdx)
        {
            IntPtr m = Native.CreatePopupMenu();
            for (int i = 0; i < labels.Length; i++)
                Native.AppendMenuW(m, Native.MF_STRING | (i == activeIdx ? Native.MF_CHECKED : 0), new UIntPtr(baseId + (uint)i), labels[i]);
            return m;
        }

        private void CleanupResources()
        {
            SetOutsideClickTimer(false);
            if (_animPeriodActive) { Native.timeEndPeriod(1); _animPeriodActive = false; }
            if (_glassTimerActive && _hwnd != IntPtr.Zero) { Native.KillTimer(_hwnd, TIMER_GLASS); _glassTimerActive = false; }
            IslandLiquidGlassEngine.UnregisterExcludedWindow(_hwnd);
            _liquidGlass.Dispose();
            _kinetic.Close();
            if (_switcherHook != null) { _switcherHook.Stop(); _switcherHook = null; }
            if (_altTab != null) { _altTab.Dispose(); _altTab = null; }
            if (_desktopSwitcher != null) { _desktopSwitcher.Dispose(); _desktopSwitcher = null; }
            if (_taskbar != null) { _taskbar.Dispose(); _taskbar = null; }
            _genie.Stop();
            if (_oldBmp != IntPtr.Zero && _memDc != IntPtr.Zero) Native.SelectObject(_memDc, _oldBmp);
            if (_dibBmp != IntPtr.Zero) Native.DeleteObject(_dibBmp);
            if (_memDc != IntPtr.Zero) Native.DeleteDC(_memDc);
            if (_noiseBrush != null) _noiseBrush.Dispose();
            if (_noiseBmp != null) _noiseBmp.Dispose();
            if (_fontTime != null) _fontTime.Dispose();
            if (_fontTitle != null) _fontTitle.Dispose();
            if (_fontBody != null) _fontBody.Dispose();
            if (_fontSmall != null) _fontSmall.Dispose();
            if (_fontMicro != null) _fontMicro.Dispose();
            if (_fontBig != null) _fontBig.Dispose();
            if (_fontMono != null) _fontMono.Dispose();
        }
    }
}
