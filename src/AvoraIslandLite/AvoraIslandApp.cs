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
        [STAThread]
        private static void Main(string[] args)
        {
            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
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

            Native.EnablePerMonitorDpi();
            var app = new AvoraIslandApp(args);
            app.Run();
        }
    }

    internal sealed class AvoraIslandApp
    {
        private const string WindowClassName = "AvoraIslandLiteWnd";
        private static readonly IntPtr TIMER_ANIM = new IntPtr(1);
        private static readonly IntPtr TIMER_SLOW = new IntPtr(2);
        private const int HOTKEY_TOGGLE = 0xA401;

        // Menu command IDs
        private const uint CMD_PIN = 100;
        private const uint CMD_OPEN_STUDIO = 101;
        private const uint CMD_HIDE = 102;
        private const uint CMD_EXIT = 103;
        private const uint CMD_TOG_WEATHER = 104;
        private const uint CMD_TOG_PRIVACY = 105;
        private const uint CMD_TOG_SPECTRUM = 106;
        private const uint CMD_THEME_BASE = 200;
        private const uint CMD_CHAR_BASE = 300;
        private const uint CMD_POS_BASE = 400;
        private const uint CMD_OPACITY_BASE = 500;

        private readonly IslandSettings _settings;
        private readonly SystemTelemetry _telemetry = new SystemTelemetry();
        private readonly WeatherSnapshot _weather = new WeatherSnapshot();
        private readonly List<HitRegion> _hits = new List<HitRegion>();
        private Native.WndProc _wndProcKeepAlive;
        private IntPtr _hwnd;
        private float _dpi = 1.0f;

        // Reused layered-window DIB buffer (zero per-frame allocations!)
        private IntPtr _memDc;
        private IntPtr _dibBmp;
        private IntPtr _oldBmp;
        private IntPtr _dibBits;
        private int _dibW;
        private int _dibH;

        // Reused fonts & GDI objects
        private Font _fontTime;
        private Font _fontTitle;
        private Font _fontBody;
        private Font _fontSmall;
        private Font _fontMicro;
        private Font _fontBig;
        private Font _fontMono;

        // Spring physics state (360Hz-ready dt-clamped critical damping)
        private bool _expanded;
        private bool _hovering;
        private bool _trackingLeave;
        private bool _animRunning;
        private long _qpcFreq;
        private long _lastQpc;
        private float _curW = 216f, _curH = 34f, _curR = 17f;
        private float _velW, _velH, _velR;
        private float _expandT; // 0 = compact, 1 = expanded
        private IslandTab _tab = IslandTab.Media;

        // Live state
        private string _nowPlayingTitle = "";
        private string _nowPlayingSrc = "";
        private bool _camActive;
        private bool _micActive;
        private bool _micMuted;
        private float _audioPeak;
        private float[] _bars = new float[7];
        private int _slowTick;
        private float _phase;
        private float _lastVolToastAlpha;
        private float _lastVolScalar;
        private bool _lastVolMuted;
        private readonly Random _rng = new Random();

        // Dimensions (DIPs)
        private const float ShadowPad = 14f;
        private const float CompactW = 228f;
        private const float CompactH = 36f;
        private const float ExpandedW = 460f;
        private const float ExpandedH = 228f;

        public AvoraIslandApp(string[] args)
        {
            _settings = IslandSettings.Load();
            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (args[i] == "--expand") _expanded = true;
                    else if (args[i] == "--tab" && i + 1 < args.Length)
                    {
                        int ti;
                        if (int.TryParse(args[i + 1], out ti) && ti >= 0 && ti <= 5) _tab = (IslandTab)ti;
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
                }
            }
            if (_settings.PinExpanded) _expanded = true;
            _curW = _expanded ? ExpandedW : CompactW;
            _curH = _expanded ? ExpandedH : CompactH;
            _curR = _expanded ? 22f : CompactH / 2f;
            _expandT = _expanded ? 1f : 0f;
            Native.QueryPerformanceFrequency(out _qpcFreq);
        }

        public void Run()
        {
            _dpi = Native.GetPrimaryDpiScale();
            CreateFonts();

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

            int initW = (int)Math.Ceiling((_curW + ShadowPad * 2) * _dpi);
            int initH = (int)Math.Ceiling((_curH + ShadowPad * 2) * _dpi);
            _hwnd = Native.CreateWindowExW(
                Native.WS_EX_LAYERED | Native.WS_EX_TOPMOST | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | Native.WS_EX_ACCEPTFILES,
                WindowClassName,
                "Avora Island Lite",
                Native.WS_POPUP,
                0, 0, initW, initH,
                IntPtr.Zero, IntPtr.Zero, hInst, IntPtr.Zero);

            if (_hwnd == IntPtr.Zero) return;

            Native.DragAcceptFiles(_hwnd, true);
            Native.RegisterHotKey(_hwnd, HOTKEY_TOGGLE, Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_NOREPEAT, Native.VK_D);

            _telemetry.Sample();
            RefreshMediaAndPrivacy();
            if (_settings.ShowWeather) _weather.RefreshAsync(() => { RenderFrame(); });

            RenderFrame();
            Native.ShowWindow(_hwnd, Native.SW_SHOWNOACTIVATE);
            Native.SetTimer(_hwnd, TIMER_SLOW, 1000, IntPtr.Zero);
            Native.TrimMemory();

            Native.MSG msg;
            while (Native.GetMessageW(out msg, IntPtr.Zero, 0, 0) > 0)
            {
                Native.TranslateMessage(ref msg);
                Native.DispatchMessageW(ref msg);
            }
        }

        private void CreateFonts()
        {
            _fontTime = new Font("Segoe UI", 9.5f, FontStyle.Bold, GraphicsUnit.Point);
            _fontTitle = new Font("Segoe UI", 11.5f, FontStyle.Bold, GraphicsUnit.Point);
            _fontBody = new Font("Segoe UI", 8.8f, FontStyle.Regular, GraphicsUnit.Point);
            _fontSmall = new Font("Segoe UI", 7.8f, FontStyle.Regular, GraphicsUnit.Point);
            _fontMicro = new Font("Segoe UI", 7.0f, FontStyle.Bold, GraphicsUnit.Point);
            _fontBig = new Font("Segoe UI", 17f, FontStyle.Bold, GraphicsUnit.Point);
            _fontMono = new Font("Consolas", 8.2f, FontStyle.Regular, GraphicsUnit.Point);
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
            bi.bmiHeader.biHeight = -h; // top-down DIB
            bi.bmiHeader.biPlanes = 1;
            bi.bmiHeader.biBitCount = 32;
            bi.bmiHeader.biCompression = Native.BI_RGB;

            _dibBmp = Native.CreateDIBSection(_memDc, ref bi, Native.DIB_RGB_COLORS, out _dibBits, IntPtr.Zero, 0);
            _oldBmp = Native.SelectObject(_memDc, _dibBmp);
            _dibW = w;
            _dibH = h;
        }

        private void StartAnim()
        {
            if (_animRunning) return;
            _animRunning = true;
            Native.QueryPerformanceCounter(out _lastQpc);
            // 8ms interval (~125Hz baseline; dt-integrated so 60–360Hz+ monitors feel effortless)
            Native.SetTimer(_hwnd, TIMER_ANIM, 8, IntPtr.Zero);
        }

        private void StopAnim()
        {
            if (!_animRunning) return;
            _animRunning = false;
            Native.KillTimer(_hwnd, TIMER_ANIM);
        }

        private void SetExpanded(bool expand)
        {
            if (_expanded == expand) return;
            _expanded = expand;
            if (expand)
            {
                _telemetry.Sample();
                if (_settings.ShowWeather) _weather.RefreshAsync(() => { RenderFrame(); });
            }
            StartAnim();
            if (!expand)
            {
                Native.TrimMemory();
            }
        }

        private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            switch (msg)
            {
                case Native.WM_MOUSEACTIVATE:
                    return new IntPtr(Native.MA_NOACTIVATE);

                case Native.WM_SETCURSOR:
                    Native.SetCursor(Native.LoadCursorW(IntPtr.Zero, new IntPtr(Native.IDC_HAND)));
                    return new IntPtr(1);

                case Native.WM_TIMER:
                    if (wParam == TIMER_ANIM) OnAnimTick();
                    else if (wParam == TIMER_SLOW) OnSlowTick();
                    return IntPtr.Zero;

                case Native.WM_MOUSEMOVE:
                    if (!_trackingLeave)
                    {
                        var tme = new Native.TRACKMOUSEEVENT { cbSize = (uint)Marshal.SizeOf(typeof(Native.TRACKMOUSEEVENT)), dwFlags = Native.TME_LEAVE, hwndTrack = hWnd };
                        Native.TrackMouseEvent(ref tme);
                        _trackingLeave = true;
                        _hovering = true;
                        RenderFrame();
                    }
                    return IntPtr.Zero;

                case Native.WM_MOUSELEAVE:
                    _trackingLeave = false;
                    _hovering = false;
                    RenderFrame();
                    return IntPtr.Zero;

                case Native.WM_LBUTTONUP:
                    {
                        int x = (short)(lParam.ToInt64() & 0xFFFF);
                        int y = (short)((lParam.ToInt64() >> 16) & 0xFFFF);
                        HandleClick(x / _dpi, y / _dpi);
                        return IntPtr.Zero;
                    }

                case Native.WM_RBUTTONUP:
                    ShowContextMenu();
                    return IntPtr.Zero;

                case Native.WM_MOUSEWHEEL:
                    {
                        int delta = (short)((wParam.ToInt64() >> 16) & 0xFFFF);
                        if (_expanded)
                        {
                            int dir = delta > 0 ? -1 : 1;
                            int next = ((int)_tab + dir + 6) % 6;
                            _tab = (IslandTab)next;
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

                case Native.WM_DROPFILES:
                    HandleDropFiles(wParam);
                    return IntPtr.Zero;

                case Native.WM_HOTKEY:
                    if (wParam.ToInt32() == HOTKEY_TOGGLE)
                    {
                        bool vis = Native.IsWindowVisible(hWnd);
                        Native.ShowWindow(hWnd, vis ? Native.SW_HIDE : Native.SW_SHOWNOACTIVATE);
                        if (vis) Native.TrimMemory();
                    }
                    return IntPtr.Zero;

                case Native.WM_DISPLAYCHANGE:
                case Native.WM_DPICHANGED:
                    _dpi = Native.GetPrimaryDpiScale();
                    RenderFrame();
                    return IntPtr.Zero;

                case Native.WM_APP_TOGGLE_EXPAND:
                    SetExpanded(!_expanded);
                    return IntPtr.Zero;

                case Native.WM_APP_EXPAND:
                    SetExpanded(true);
                    return IntPtr.Zero;

                case Native.WM_APP_COLLAPSE:
                    SetExpanded(false);
                    return IntPtr.Zero;

                case Native.WM_CLOSE:
                    Native.DestroyWindow(hWnd);
                    return IntPtr.Zero;

                case Native.WM_DESTROY:
                    Native.UnregisterHotKey(hWnd, HOTKEY_TOGGLE);
                    Native.KillTimer(hWnd, TIMER_ANIM);
                    Native.KillTimer(hWnd, TIMER_SLOW);
                    CleanupResources();
                    Native.PostQuitMessage(0);
                    return IntPtr.Zero;
            }
            return Native.DefWindowProcW(hWnd, msg, wParam, lParam);
        }

        private void HandleClick(float xDip, float yDip)
        {
            for (int i = _hits.Count - 1; i >= 0; i--)
            {
                var h = _hits[i];
                if (!h.Rect.Contains(xDip, yDip)) continue;

                if (h.Id == "mic")
                {
                    _micMuted = CoreAudioHelper.ToggleMicMute();
                    RenderFrame();
                    return;
                }
                if (h.Id.StartsWith("tab:"))
                {
                    _tab = (IslandTab)int.Parse(h.Id.Substring(4));
                    RenderFrame();
                    return;
                }
                if (h.Id == "media:prev") { Native.SendMediaKey(Native.VK_MEDIA_PREV_TRACK); return; }
                if (h.Id == "media:play") { Native.SendMediaKey(Native.VK_MEDIA_PLAY_PAUSE); return; }
                if (h.Id == "media:next") { Native.SendMediaKey(Native.VK_MEDIA_NEXT_TRACK); return; }
                if (h.Id == "media:mute") { Native.SendMediaKey(Native.VK_VOLUME_MUTE); RenderFrame(); return; }
                if (h.Id == "collapse") { SetExpanded(false); return; }
                if (h.Id == "quit") { Native.DestroyWindow(_hwnd); return; }
                if (h.Id == "file:clear")
                {
                    _settings.FileTray.Clear();
                    _settings.Save();
                    RenderFrame();
                    return;
                }
                if (h.Id.StartsWith("file:open:"))
                {
                    int idx = int.Parse(h.Id.Substring(10));
                    if (idx >= 0 && idx < _settings.FileTray.Count)
                    {
                        try { Process.Start(new ProcessStartInfo(_settings.FileTray[idx]) { UseShellExecute = true }); } catch { }
                    }
                    return;
                }
                if (h.Id.StartsWith("file:del:"))
                {
                    int idx = int.Parse(h.Id.Substring(9));
                    if (idx >= 0 && idx < _settings.FileTray.Count)
                    {
                        _settings.FileTray.RemoveAt(idx);
                        _settings.Save();
                        RenderFrame();
                    }
                    return;
                }
                if (h.Id == "pill:toggle")
                {
                    SetExpanded(!_expanded);
                    return;
                }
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
            finally
            {
                Native.DragFinish(hDrop);
            }
        }

        private void OnAnimTick()
        {
            long nowQpc;
            Native.QueryPerformanceCounter(out nowQpc);
            float dt = (float)((nowQpc - _lastQpc) / (double)_qpcFreq);
            _lastQpc = nowQpc;
            dt = Math.Max(0.001f, Math.Min(0.032f, dt));

            float targetW = _expanded ? ExpandedW : CompactW;
            float targetH = _expanded ? ExpandedH : CompactH;
            float targetR = _expanded ? 22f : CompactH / 2f;

            // Critically damped spring (omega = 20 -> snappy, zero bounce jitter)
            const float k = 320f;
            const float d = 32f;
            _velW += ((targetW - _curW) * k - _velW * d) * dt; _curW += _velW * dt;
            _velH += ((targetH - _curH) * k - _velH * d) * dt; _curH += _velH * dt;
            _velR += ((targetR - _curR) * k - _velR * d) * dt; _curR += _velR * dt;

            float targetT = _expanded ? 1f : 0f;
            _expandT += (targetT - _expandT) * Math.Min(1f, dt * 16f);

            // Live spectrum smoothed peak
            _audioPeak = _settings.ShowSpectrum ? CoreAudioHelper.GetAudioPeak() : 0f;
            _phase += dt * 7f;
            for (int i = 0; i < _bars.Length; i++)
            {
                float wave = 0.35f + 0.65f * (float)Math.Abs(Math.Sin(_phase + i * 0.9f));
                float tgt = _audioPeak > 0.01f ? Math.Max(0.12f, Math.Min(1f, _audioPeak * 1.9f * wave)) : 0.1f;
                _bars[i] += (tgt - _bars[i]) * Math.Min(1f, dt * 18f);
            }

            if (_lastVolToastAlpha > 0f)
                _lastVolToastAlpha = Math.Max(0f, _lastVolToastAlpha - dt * 0.65f);

            RenderFrame();

            bool sizeSettled = Math.Abs(targetW - _curW) < 0.25f && Math.Abs(targetH - _curH) < 0.25f && Math.Abs(_velW) < 0.6f && Math.Abs(_velH) < 0.6f;
            bool audioLive = _settings.ShowSpectrum && _audioPeak > 0.015f;
            bool volLive = _lastVolToastAlpha > 0.01f;
            if (sizeSettled && !audioLive && !volLive)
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
            if (_expanded || _slowTick % 3 == 0)
            {
                _telemetry.Sample();
            }
            if (_slowTick % 2 == 0)
            {
                RefreshMediaAndPrivacy();
            }
            if (_settings.ShowSpectrum && !string.IsNullOrEmpty(_nowPlayingTitle))
            {
                float pk = CoreAudioHelper.GetAudioPeak();
                if (pk > 0.02f) StartAnim();
            }
            if (_slowTick % 60 == 0 && !_expanded)
            {
                Native.TrimMemory();
            }
            RenderFrame();
        }

        private void RefreshMediaAndPrivacy()
        {
            string src;
            _nowPlayingTitle = Native.DetectNowPlayingTitle(out src);
            _nowPlayingSrc = src;
            if (_settings.ShowPrivacyDots)
            {
                _camActive = Native.IsPrivacyDeviceActive("webcam");
                _micActive = Native.IsPrivacyDeviceActive("microphone");
                _micMuted = CoreAudioHelper.IsMicMuted();
            }
            else
            {
                _camActive = false; _micActive = false;
            }
        }

        private void RenderFrame()
        {
            if (_hwnd == IntPtr.Zero) return;

            float totalW = _curW + ShadowPad * 2f;
            float totalH = _curH + ShadowPad * 2f;
            int pxW = Math.Max(64, (int)Math.Ceiling(totalW * _dpi));
            int pxH = Math.Max(32, (int)Math.Ceiling(totalH * _dpi));

            EnsureDib(pxW, pxH);
            var pal = ThemePalette.Get(_settings.Theme);
            _hits.Clear();

            using (var bmp = new Bitmap(pxW, pxH, pxW * 4, PixelFormat.Format32bppPArgb, _dibBits))
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.ScaleTransform(_dpi, _dpi);

                var pillRect = new RectangleF(ShadowPad, ShadowPad - 2f, _curW, _curH);
                float radius = Math.Max(6f, Math.Min(_curR, _curH / 2f));

                // 1. Soft multi-step drop shadow (Windhawk clean flat depth, zero bright rim!)
                for (int i = 4; i >= 1; i--)
                {
                    float spread = i * 2.1f;
                    int alpha = (pal.IsLight ? 12 : 26) * (5 - i) / 4;
                    var sr = new RectangleF(pillRect.X - spread * 0.5f, pillRect.Y + i * 1.4f, pillRect.Width + spread, pillRect.Height + spread * 0.7f);
                    using (var sp = RoundedPath(sr, radius + spread * 0.4f))
                    using (var sb = new SolidBrush(Color.FromArgb(alpha, 0, 0, 0)))
                    {
                        g.FillPath(sb, sp);
                    }
                }

                // 2. Flat downward depth-shaded pill surface (+ subtle Windhawk hover brighten)
                int baseAlpha = (int)Math.Round(255 * (_settings.OpacityPercent / 100.0));
                int lift = _hovering ? (pal.IsLight ? 6 : 9) : 0;
                using (var path = RoundedPath(pillRect, radius))
                {
                    Color topC = Color.FromArgb(baseAlpha,
                        Math.Min(255, pal.TopBg.R + lift),
                        Math.Min(255, pal.TopBg.G + lift),
                        Math.Min(255, pal.TopBg.B + lift));
                    Color botC = Color.FromArgb(baseAlpha,
                        Math.Min(255, pal.BottomBg.R + lift / 2),
                        Math.Min(255, pal.BottomBg.G + lift / 2),
                        Math.Min(255, pal.BottomBg.B + lift / 2));
                    using (var bg = new LinearGradientBrush(pillRect, topC, botC, LinearGradientMode.Vertical))
                    {
                        g.FillPath(bg, path);
                    }

                    // Subtle ambient accent wash from top (zero outline stroke!)
                    g.SetClip(path);
                    using (var wash = new LinearGradientBrush(pillRect, Color.FromArgb(pal.IsLight ? 18 : 26, pal.Accent), Color.FromArgb(0, pal.Accent), LinearGradientMode.Vertical))
                    {
                        g.FillRectangle(wash, pillRect);
                    }

                    // 3. Content
                    if (_expandT < 0.45f)
                    {
                        DrawCompactContent(g, pillRect, pal);
                    }
                    else
                    {
                        DrawExpandedContent(g, pillRect, pal);
                    }
                    g.ResetClip();
                }
            }

            // Position on primary monitor work area
            var wa = Native.GetPrimaryWorkArea();
            int winX, winY;
            switch (_settings.Position)
            {
                case IslandPosition.TopLeft:
                    winX = wa.Left + (int)(10 * _dpi);
                    winY = wa.Top + (int)(4 * _dpi);
                    break;
                case IslandPosition.TopRight:
                    winX = wa.Right - pxW - (int)(10 * _dpi);
                    winY = wa.Top + (int)(4 * _dpi);
                    break;
                case IslandPosition.BottomCenter:
                    winX = wa.Left + (wa.Right - wa.Left - pxW) / 2;
                    winY = wa.Bottom - pxH - (int)(4 * _dpi);
                    break;
                default:
                    winX = wa.Left + (wa.Right - wa.Left - pxW) / 2;
                    winY = wa.Top + (int)(4 * _dpi);
                    break;
            }

            IntPtr screenDc = Native.GetDC(IntPtr.Zero);
            var dst = new Native.POINT { X = winX, Y = winY };
            var size = new Native.SIZE { cx = pxW, cy = pxH };
            var src = new Native.POINT { X = 0, Y = 0 };
            var blend = new Native.BLENDFUNCTION
            {
                BlendOp = Native.AC_SRC_OVER,
                BlendFlags = 0,
                SourceConstantAlpha = 255,
                AlphaFormat = Native.AC_SRC_ALPHA
            };
            Native.UpdateLayeredWindow(_hwnd, screenDc, ref dst, ref size, _memDc, ref src, 0, ref blend, Native.ULW_ALPHA);
            Native.ReleaseDC(IntPtr.Zero, screenDc);
        }

        private void DrawCompactContent(Graphics g, RectangleF r, ThemePalette pal)
        {
            _hits.Add(new HitRegion(r, "pill:toggle"));

            // Volume HUD toast overlay when scrolling compact pill
            if (_lastVolToastAlpha > 0.05f)
            {
                DrawCompactVolumeBar(g, r, pal);
                return;
            }

            float leftX = r.X + 12f;
            float cy = r.Y + r.Height * 0.5f;

            // Left: Illustrated Clock Character OR Album Pulse Dot
            if (!string.IsNullOrEmpty(_nowPlayingTitle))
            {
                // Tiny glowing music indicator dot
                using (var b = new SolidBrush(pal.Accent))
                    g.FillEllipse(b, leftX, cy - 4f, 8f, 8f);
                leftX += 15f;
            }
            else if (_settings.Character != ClockCharacter.Minimal)
            {
                DrawClockCharacter(g, new RectangleF(leftX, cy - 11f, 22f, 22f), pal);
                leftX += 28f;
            }

            // Center: Time (or compact track title if playing)
            var now = DateTime.Now;
            string centerText = !string.IsNullOrEmpty(_nowPlayingTitle)
                ? Truncate(_nowPlayingTitle, 20)
                : now.ToString("HH:mm");

            using (var tb = new SolidBrush(pal.TextPrimary))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                var tr = new RectangleF(r.X + 36f, r.Y, r.Width - 88f, r.Height);
                g.DrawString(centerText, _fontTime, tb, tr, sf);
            }

            // Right: Privacy dots, live audio spectrum, or Weather temp
            float rx = r.Right - 12f;

            if (_camActive)
            {
                using (var cb = new SolidBrush(Color.FromArgb(255, 48, 209, 88)))
                    g.FillEllipse(cb, rx - 7f, cy - 3.5f, 7f, 7f);
                rx -= 11f;
            }
            if (_micActive)
            {
                var micRect = new RectangleF(rx - 9f, cy - 6f, 12f, 12f);
                using (var mb = new SolidBrush(_micMuted ? Color.FromArgb(255, 130, 130, 140) : Color.FromArgb(255, 255, 149, 0)))
                    g.FillEllipse(mb, rx - 7f, cy - 3.5f, 7f, 7f);
                _hits.Add(new HitRegion(micRect, "mic"));
                rx -= 11f;
            }

            if (_settings.ShowSpectrum && !string.IsNullOrEmpty(_nowPlayingTitle) && _audioPeak > 0.01f)
            {
                for (int i = 0; i < 4; i++)
                {
                    float bh = Math.Max(3f, _bars[i] * 14f);
                    using (var bb = new SolidBrush(pal.Accent))
                        g.FillRectangle(bb, rx - (3 - i) * 4f - 2f, cy - bh * 0.5f, 2.2f, bh);
                }
            }
            else if (_settings.ShowWeather && _weather.Loaded)
            {
                using (var wb = new SolidBrush(pal.TextSecondary))
                using (var sf = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
                {
                    g.DrawString(_weather.Temp, _fontSmall, wb, new RectangleF(rx - 44f, r.Y, 44f, r.Height), sf);
                }
            }
            else
            {
                using (var db = new SolidBrush(pal.TextMuted))
                using (var sf = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
                {
                    g.DrawString(now.ToString("ddd d"), _fontSmall, db, new RectangleF(rx - 48f, r.Y, 48f, r.Height), sf);
                }
            }
        }

        private void DrawCompactVolumeBar(Graphics g, RectangleF r, ThemePalette pal)
        {
            float cy = r.Y + r.Height * 0.5f;
            string lbl = _lastVolMuted ? "Muted" : ((int)Math.Round(_lastVolScalar * 100f) + "%");
            using (var tb = new SolidBrush(pal.TextPrimary))
                g.DrawString("VOL", _fontMicro, tb, r.X + 14f, cy - 5.5f);

            var track = new RectangleF(r.X + 44f, cy - 2.5f, r.Width - 96f, 5f);
            using (var tp = RoundedPath(track, 2.5f))
            using (var tbr = new SolidBrush(pal.CardBg))
                g.FillPath(tbr, tp);

            float fillW = Math.Max(4f, track.Width * (_lastVolMuted ? 0f : _lastVolScalar));
            var fill = new RectangleF(track.X, track.Y, fillW, track.Height);
            using (var fp = RoundedPath(fill, 2.5f))
            using (var fbr = new SolidBrush(pal.Accent))
                g.FillPath(fbr, fp);

            using (var vb = new SolidBrush(pal.TextSecondary))
            using (var sf = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
                g.DrawString(lbl, _fontSmall, vb, new RectangleF(r.Right - 50f, r.Y, 38f, r.Height), sf);
        }

        // Windhawk-inspired illustrated clock characters (hour gold dot, minute pale dot)
        private void DrawClockCharacter(Graphics g, RectangleF box, ThemePalette pal)
        {
            var now = DateTime.Now;
            double hrAng = ((now.Hour % 12) + now.Minute / 60.0) / 12.0 * Math.PI * 2.0 - Math.PI * 0.5;
            double minAng = (now.Minute / 60.0) * Math.PI * 2.0 - Math.PI * 0.5;
            float cx = box.X + box.Width * 0.5f;
            float cy = box.Y + box.Height * 0.5f;

            // Backdrop disc
            using (var bg = new SolidBrush(_settings.Character == ClockCharacter.Astronaut ? Color.FromArgb(220, 48, 82, 130) : Color.FromArgb(220, 18, 20, 34)))
                g.FillEllipse(bg, box);

            switch (_settings.Character)
            {
                case ClockCharacter.SkyCat:
                    using (var moon = new SolidBrush(Color.FromArgb(245, 250, 224, 150)))
                        g.FillEllipse(moon, box.X + 4f, box.Y + 4f, 10f, 10f);
                    using (var cut = new SolidBrush(Color.FromArgb(255, 18, 20, 34)))
                        g.FillEllipse(cut, box.X + 7f, box.Y + 3f, 9f, 9f);
                    using (var cat = new SolidBrush(Color.FromArgb(255, 235, 238, 248)))
                        g.FillEllipse(cat, cx - 3.5f, cy + 1f, 7f, 6f);
                    break;
                case ClockCharacter.AuroraPlanet:
                    using (var ring = new Pen(Color.FromArgb(200, 178, 156, 255), 1.6f))
                        g.DrawEllipse(ring, box.X + 2f, cy - 3.5f, box.Width - 4f, 7f);
                    using (var pl = new SolidBrush(Color.FromArgb(255, 130, 170, 255)))
                        g.FillEllipse(pl, cx - 5f, cy - 5f, 10f, 10f);
                    break;
                case ClockCharacter.Astronaut:
                    using (var h = new SolidBrush(Color.White))
                        g.FillEllipse(h, cx - 5.5f, cy - 5.5f, 11f, 11f);
                    using (var v = new SolidBrush(Color.FromArgb(255, 245, 190, 72)))
                        g.FillEllipse(v, cx - 3.5f, cy - 3.5f, 7f, 5.5f);
                    break;
                case ClockCharacter.BlackHole:
                    using (var disc = new Pen(Color.FromArgb(230, 255, 168, 86), 2.2f))
                        g.DrawEllipse(disc, box.X + 2f, cy - 3.2f, box.Width - 4f, 6.4f);
                    using (var core = new SolidBrush(Color.Black))
                        g.FillEllipse(core, cx - 4f, cy - 4f, 8f, 8f);
                    break;
            }

            // Gold inner hour dot + pale outer minute dot
            float hx = cx + (float)Math.Cos(hrAng) * 5.2f;
            float hy = cy + (float)Math.Sin(hrAng) * 5.2f;
            float mx = cx + (float)Math.Cos(minAng) * 8.6f;
            float my = cy + (float)Math.Sin(minAng) * 8.6f;
            using (var hb = new SolidBrush(Color.FromArgb(255, 255, 204, 72)))
                g.FillEllipse(hb, hx - 1.6f, hy - 1.6f, 3.2f, 3.2f);
            using (var mb = new SolidBrush(Color.FromArgb(255, 232, 240, 255)))
                g.FillEllipse(mb, mx - 1.3f, my - 1.3f, 2.6f, 2.6f);
        }

        private void DrawExpandedContent(Graphics g, RectangleF r, ThemePalette pal)
        {
            // Top bar: tabs + collapse button
            float padX = 16f;
            float headerY = r.Y + 12f;
            string[] names = { "Media", "Vitals", "Calendar", "Weather", "Sky", "Files" };
            float tx = r.X + padX;
            for (int i = 0; i < names.Length; i++)
            {
                bool active = (int)_tab == i;
                var tr = new RectangleF(tx, headerY, i == 2 ? 56f : (i == 3 ? 54f : 44f), 22f);
                if (active)
                {
                    using (var tp = RoundedPath(tr, 11f))
                    using (var tb = new SolidBrush(pal.AccentSoft))
                        g.FillPath(tb, tp);
                }
                using (var fb = new SolidBrush(active ? pal.Accent : pal.TextSecondary))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(names[i], _fontMicro, fb, tr, sf);
                _hits.Add(new HitRegion(tr, "tab:" + i));
                tx += tr.Width + 4f;
            }

            // Collapse (–) + Close/Quit (×) pill buttons (crisp vector glyphs for exact centering at all DPIs)
            var colRect = new RectangleF(r.Right - padX - 52f, headerY, 24f, 22f);
            using (var cp = RoundedPath(colRect, 11f))
            using (var cb = new SolidBrush(pal.CardBg))
                g.FillPath(cb, cp);
            using (var cpen = new Pen(pal.TextSecondary, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                float ccx = colRect.X + colRect.Width * 0.5f;
                float ccy = colRect.Y + colRect.Height * 0.5f;
                g.DrawLine(cpen, ccx - 4.5f, ccy, ccx + 4.5f, ccy);
            }
            _hits.Add(new HitRegion(colRect, "collapse"));

            var quitRect = new RectangleF(r.Right - padX - 24f, headerY, 24f, 22f);
            using (var qp = RoundedPath(quitRect, 11f))
            using (var qb = new SolidBrush(Color.FromArgb(pal.IsLight ? 38 : 54, 225, 64, 56)))
                g.FillPath(qb, qp);
            using (var qpen = new Pen(pal.IsLight ? Color.FromArgb(255, 190, 36, 32) : Color.FromArgb(255, 255, 108, 102), 1.55f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                float qcx = quitRect.X + quitRect.Width * 0.5f;
                float qcy = quitRect.Y + quitRect.Height * 0.5f;
                g.DrawLine(qpen, qcx - 3.6f, qcy - 3.6f, qcx + 3.6f, qcy + 3.6f);
                g.DrawLine(qpen, qcx + 3.6f, qcy - 3.6f, qcx - 3.6f, qcy + 3.6f);
            }
            _hits.Add(new HitRegion(quitRect, "quit"));

            var body = new RectangleF(r.X + padX, headerY + 30f, r.Width - padX * 2f, r.Height - 54f);
            switch (_tab)
            {
                case IslandTab.Media: DrawMediaTab(g, body, pal); break;
                case IslandTab.Vitals: DrawVitalsTab(g, body, pal); break;
                case IslandTab.Calendar: DrawCalendarTab(g, body, pal); break;
                case IslandTab.Weather: DrawWeatherTab(g, body, pal); break;
                case IslandTab.Sky: DrawSkyTab(g, body, pal); break;
                case IslandTab.Files: DrawFilesTab(g, body, pal); break;
            }
        }

        private void DrawMediaTab(Graphics g, RectangleF b, ThemePalette pal)
        {
            // Cover art placeholder disc with live accent gradient
            var art = new RectangleF(b.X, b.Y + 4f, 72f, 72f);
            using (var ap = RoundedPath(art, 14f))
            using (var ab = new LinearGradientBrush(art, Color.FromArgb(200, pal.Accent), pal.CardBg, LinearGradientMode.ForwardDiagonal))
                g.FillPath(ab, ap);
            using (var mf = new SolidBrush(Color.FromArgb(230, 255, 255, 255)))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString("♪", _fontBig, mf, art, sf);

            string title = string.IsNullOrEmpty(_nowPlayingTitle) ? "Nothing playing" : _nowPlayingTitle;
            string src = string.IsNullOrEmpty(_nowPlayingSrc) ? "Ready to play" : _nowPlayingSrc;
            float rx = art.Right + 14f;
            float rw = b.Right - rx;

            using (var sb = new SolidBrush(pal.Accent))
                g.DrawString(src.ToUpperInvariant(), _fontMicro, sb, rx, b.Y + 4f);
            using (var tb = new SolidBrush(pal.TextPrimary))
                g.DrawString(Truncate(title, 30), _fontTitle, tb, new RectangleF(rx, b.Y + 18f, rw, 26f));

            // Live spectrum bars
            float sy = b.Y + 52f;
            for (int i = 0; i < _bars.Length; i++)
            {
                float bh = Math.Max(4f, _bars[i] * 22f);
                using (var bb = new SolidBrush(i < 5 ? pal.Accent : pal.TextMuted))
                    g.FillRectangle(bb, rx + i * 6f, sy + (22f - bh) * 0.5f, 3.2f, bh);
            }

            // Bottom transport controls (crisp vector icons!) + volume readout
            float cy = b.Bottom - 46f;
            string[] ids = { "media:prev", "media:play", "media:next", "media:mute" };
            float bx = b.X;
            for (int i = 0; i < 4; i++)
            {
                float bw = i == 1 ? 52f : (i == 3 ? 48f : 40f);
                var br = new RectangleF(bx, cy, bw, 30f);
                using (var bp = RoundedPath(br, 10f))
                using (var bb = new SolidBrush(i == 1 ? pal.Accent : pal.CardBg))
                    g.FillPath(bb, bp);
                Color fg = i == 1 ? (pal.IsLight ? Color.White : Color.Black) : pal.TextPrimary;
                float icx = br.X + br.Width * 0.5f;
                float icy = br.Y + br.Height * 0.5f;
                using (var fb = new SolidBrush(fg))
                {
                    if (i == 0)
                    {
                        g.FillRectangle(fb, icx - 6f, icy - 4.5f, 1.8f, 9f);
                        g.FillPolygon(fb, new[] { new PointF(icx - 4f, icy), new PointF(icx + 4.5f, icy - 4.8f), new PointF(icx + 4.5f, icy + 4.8f) });
                    }
                    else if (i == 1)
                    {
                        g.FillPolygon(fb, new[] { new PointF(icx - 6f, icy - 5f), new PointF(icx + 1f, icy), new PointF(icx - 6f, icy + 5f) });
                        g.FillRectangle(fb, icx + 2.8f, icy - 4.8f, 2f, 9.6f);
                        g.FillRectangle(fb, icx + 6.2f, icy - 4.8f, 2f, 9.6f);
                    }
                    else if (i == 2)
                    {
                        g.FillPolygon(fb, new[] { new PointF(icx - 4.5f, icy - 4.8f), new PointF(icx + 4f, icy), new PointF(icx - 4.5f, icy + 4.8f) });
                        g.FillRectangle(fb, icx + 4.2f, icy - 4.5f, 1.8f, 9f);
                    }
                    else
                    {
                        using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                            g.DrawString("Mute", _fontMicro, fb, br, sf);
                    }
                }
                _hits.Add(new HitRegion(br, ids[i]));
                bx += bw + 8f;
            }

            bool muted;
            float vol = CoreAudioHelper.GetOutputVolume(out muted);
            string volStr = muted ? "VOL MUTED" : ("VOL " + (int)Math.Round(vol * 100f) + "%");
            using (var vb = new SolidBrush(pal.TextSecondary))
            using (var sf = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
                g.DrawString(volStr, _fontMono, vb, new RectangleF(b.Right - 108f, cy, 108f, 30f), sf);

            // RAM badge footer
            using (var rb = new SolidBrush(pal.TextMuted))
                g.DrawString(string.Format("Avora Lite • {0:0.0} MB RAM • Scroll to switch tabs", _telemetry.SelfWorkingSetMb), _fontMicro, rb, b.X, b.Bottom - 10f);
        }

        private void DrawVitalsTab(Graphics g, RectangleF b, ThemePalette pal)
        {
            float gap = 8f;
            float cw = (b.Width - gap * 2f) / 3f;
            float ch = (b.Height - gap) * 0.5f;

            DrawStatTile(g, new RectangleF(b.X, b.Y, cw, ch), "CPU", _telemetry.CpuPercent + "%", "Processor load", _telemetry.CpuPercent / 100f, pal);
            DrawStatTile(g, new RectangleF(b.X + cw + gap, b.Y, cw, ch), "RAM", _telemetry.RamPercent + "%", string.Format("{0:0.0}/{1:0.0} GB", _telemetry.RamUsedGb, _telemetry.RamTotalGb), _telemetry.RamPercent / 100f, pal);
            DrawStatTile(g, new RectangleF(b.X + (cw + gap) * 2f, b.Y, cw, ch), "BATTERY", _telemetry.HasBattery ? _telemetry.BatteryPercent + "%" : "AC", _telemetry.OnAc ? "Plugged in" : "On battery", _telemetry.BatteryPercent / 100f, pal);

            DrawStatTile(g, new RectangleF(b.X, b.Y + ch + gap, cw, ch), "DISK C:", string.Format("{0:0} GB", _telemetry.DiskFreeGb), "Free space", 0f, pal);
            DrawStatTile(g, new RectangleF(b.X + cw + gap, b.Y + ch + gap, cw, ch), "NETWORK", FormatSpeed(_telemetry.NetDownKbps), "Up " + FormatSpeed(_telemetry.NetUpKbps), 0f, pal);
            DrawStatTile(g, new RectangleF(b.X + (cw + gap) * 2f, b.Y + ch + gap, cw, ch), "ISLAND RAM", string.Format("{0:0.0} MB", _telemetry.SelfWorkingSetMb), "Lite native engine", Math.Min(1f, (float)(_telemetry.SelfWorkingSetMb / 40.0)), pal);
        }

        private void DrawStatTile(Graphics g, RectangleF r, string label, string val, string sub, float pct, ThemePalette pal)
        {
            using (var p = RoundedPath(r, 12f))
            using (var bg = new SolidBrush(pal.CardBg))
                g.FillPath(bg, p);
            using (var lb = new SolidBrush(pal.TextMuted))
                g.DrawString(label, _fontMicro, lb, r.X + 10f, r.Y + 9f);
            using (var vb = new SolidBrush(pal.TextPrimary))
                g.DrawString(val, _fontTitle, vb, r.X + 10f, r.Y + 23f);
            using (var sb = new SolidBrush(pal.TextSecondary))
                g.DrawString(sub, _fontSmall, sb, r.X + 10f, r.Y + 46f);
            if (pct > 0.001f)
            {
                var track = new RectangleF(r.X + 10f, r.Bottom - 10f, r.Width - 20f, 3.5f);
                using (var tb = new SolidBrush(Color.FromArgb(40, pal.TextMuted)))
                    g.FillRectangle(tb, track);
                using (var fb = new SolidBrush(pal.Accent))
                    g.FillRectangle(fb, track.X, track.Y, track.Width * Math.Max(0.03f, Math.Min(1f, pct)), track.Height);
            }
        }

        private void DrawCalendarTab(Graphics g, RectangleF b, ThemePalette pal)
        {
            var now = DateTime.Now;
            using (var tb = new SolidBrush(pal.TextPrimary))
                g.DrawString(now.ToString("MMMM"), _fontBig, tb, b.X, b.Y + 4f);
            using (var yb = new SolidBrush(pal.Accent))
                g.DrawString(now.ToString("yyyy"), _fontTitle, yb, b.X, b.Y + 34f);
            using (var sb = new SolidBrush(pal.TextSecondary))
                g.DrawString(now.ToString("dddd\nHH:mm"), _fontSmall, sb, b.X, b.Y + 60f);

            string[] days = { "S", "M", "T", "W", "T", "F", "S" };
            float gx = b.X + 168f;
            float cellW = (b.Right - gx) / 7f;
            for (int i = 0; i < 7; i++)
            {
                using (var db = new SolidBrush(pal.TextMuted))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center })
                    g.DrawString(days[i], _fontMicro, db, new RectangleF(gx + i * cellW, b.Y + 2f, cellW, 14f), sf);
            }

            var first = new DateTime(now.Year, now.Month, 1);
            int offset = (int)first.DayOfWeek;
            int total = DateTime.DaysInMonth(now.Year, now.Month);
            for (int d = 1; d <= total; d++)
            {
                int slot = offset + d - 1;
                int row = slot / 7;
                int col = slot % 7;
                var cr = new RectangleF(gx + col * cellW + 2f, b.Y + 20f + row * 22f, cellW - 4f, 19f);
                if (d == now.Day)
                {
                    using (var tp = RoundedPath(cr, 9f))
                    using (var tb = new SolidBrush(pal.Accent))
                        g.FillPath(tb, tp);
                }
                using (var nb = new SolidBrush(d == now.Day ? (pal.IsLight ? Color.White : Color.Black) : pal.TextPrimary))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(d.ToString(), _fontSmall, nb, cr, sf);
            }
        }

        private void DrawWeatherTab(Graphics g, RectangleF b, ThemePalette pal)
        {
            using (var bg = new SolidBrush(pal.CardBg))
            using (var p = RoundedPath(b, 14f))
                g.FillPath(bg, p);

            using (var tb = new SolidBrush(pal.TextPrimary))
                g.DrawString(_weather.Loaded ? _weather.Temp : "--°", _fontBig, tb, b.X + 18f, b.Y + 18f);
            using (var cb = new SolidBrush(pal.Accent))
                g.DrawString(_weather.City.ToUpperInvariant(), _fontMicro, cb, b.X + 18f, b.Y + 58f);
            using (var db = new SolidBrush(pal.TextSecondary))
                g.DrawString(_weather.Condition, _fontTitle, db, b.X + 18f, b.Y + 74f);
            using (var mb = new SolidBrush(pal.TextMuted))
                g.DrawString(string.Format("Wind {0}   •   Humidity {1}", _weather.Wind, _weather.Humidity), _fontBody, mb, b.X + 18f, b.Y + 112f);
        }

        private void DrawSkyTab(Graphics g, RectangleF b, ThemePalette pal)
        {
            double phase = SkyCalc.GetMoonPhase(DateTime.UtcNow);
            double illum = (1.0 - Math.Cos(phase * Math.PI * 2.0)) * 0.5 * 100.0;
            var moonBox = new RectangleF(b.X + 18f, b.Y + 28f, 84f, 84f);
            var prevClip = g.Clip;
            using (var mp = new GraphicsPath())
            {
                mp.AddEllipse(moonBox);
                g.SetClip(mp, CombineMode.Intersect);
                using (var mb = new SolidBrush(Color.FromArgb(245, 236, 240, 250)))
                    g.FillEllipse(mb, moonBox);
                // Smooth shadow offset: 0 = fully covered (new moon), ±width = off-disc (full moon)
                float mag = (float)(Math.Sin(phase * Math.PI) * moonBox.Width * 1.05);
                float shift = phase <= 0.5 ? mag : -mag;
                using (var sh = new SolidBrush(Color.FromArgb(235, pal.BottomBg.R, pal.BottomBg.G, pal.BottomBg.B)))
                    g.FillEllipse(sh, moonBox.X + shift, moonBox.Y - 1f, moonBox.Width, moonBox.Height + 2f);
                g.Clip = prevClip;
            }

            using (var tb = new SolidBrush(pal.TextPrimary))
                g.DrawString(SkyCalc.MoonPhaseName(phase), _fontTitle, tb, b.X + 124f, b.Y + 34f);
            using (var sb = new SolidBrush(pal.TextSecondary))
                g.DrawString(string.Format("Illumination: {0:0}%", illum), _fontBody, sb, b.X + 124f, b.Y + 62f);

            var now = DateTime.Now;
            float dayPct = (float)((now.Hour * 60 + now.Minute) / 1440.0);
            using (var lb = new SolidBrush(pal.TextMuted))
                g.DrawString(string.Format("Day progress ({0:0}%) • Local {1:HH:mm}", dayPct * 100f, now), _fontSmall, lb, b.X + 124f, b.Y + 92f);
            var track = new RectangleF(b.X + 124f, b.Y + 114f, b.Width - 140f, 5f);
            using (var tp = RoundedPath(track, 2.5f))
            using (var tbg = new SolidBrush(pal.CardBg))
                g.FillPath(tbg, tp);
            using (var fp = RoundedPath(new RectangleF(track.X, track.Y, Math.Max(6f, track.Width * dayPct), track.Height), 2.5f))
            using (var fbg = new SolidBrush(pal.Accent))
                g.FillPath(fbg, fp);
        }

        private void DrawFilesTab(Graphics g, RectangleF b, ThemePalette pal)
        {
            if (_settings.FileTray.Count == 0)
            {
                using (var p = RoundedPath(b, 12f))
                using (var pen = new Pen(Color.FromArgb(90, pal.TextMuted), 1.2f) { DashStyle = DashStyle.Dash })
                    g.DrawPath(pen, p);
                using (var tb = new SolidBrush(pal.TextSecondary))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString("Drag & drop files onto the island to park them here.\nPaths are referenced only — nothing is copied.", _fontBody, tb, b, sf);
                return;
            }

            float y = b.Y;
            int maxShow = Math.Min(4, _settings.FileTray.Count);
            for (int i = 0; i < maxShow; i++)
            {
                var row = new RectangleF(b.X, y, b.Width - 28f, 28f);
                using (var rp = RoundedPath(row, 8f))
                using (var rbg = new SolidBrush(pal.CardBg))
                    g.FillPath(rbg, rp);
                string name = Path.GetFileName(_settings.FileTray[i]);
                using (var nb = new SolidBrush(pal.TextPrimary))
                using (var sf = new StringFormat { LineAlignment = StringAlignment.Center })
                    g.DrawString(Truncate(name, 42), _fontBody, nb, new RectangleF(row.X + 10f, row.Y, row.Width - 16f, row.Height), sf);
                _hits.Add(new HitRegion(row, "file:open:" + i));

                var del = new RectangleF(row.Right + 4f, y, 24f, 28f);
                using (var df = new SolidBrush(pal.TextMuted))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString("×", _fontBody, df, del, sf);
                _hits.Add(new HitRegion(del, "file:del:" + i));
                y += 33f;
            }

            var clr = new RectangleF(b.Right - 64f, b.Bottom - 22f, 64f, 20f);
            using (var cb = new SolidBrush(pal.Accent))
            using (var sf = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
                g.DrawString("Clear All", _fontMicro, cb, clr, sf);
            _hits.Add(new HitRegion(clr, "file:clear"));
        }

        private void ShowContextMenu()
        {
            IntPtr menu = Native.CreatePopupMenu();
            Native.AppendMenuW(menu, Native.MF_STRING | (_settings.PinExpanded ? Native.MF_CHECKED : 0), new UIntPtr(CMD_PIN), "Pin expanded");
            Native.AppendMenuW(menu, Native.MF_SEPARATOR, UIntPtr.Zero, null);

            IntPtr themeMenu = Native.CreatePopupMenu();
            for (int i = 0; i < 8; i++)
            {
                var tid = (IslandThemeId)i;
                Native.AppendMenuW(themeMenu, Native.MF_STRING | (_settings.Theme == tid ? Native.MF_CHECKED : 0), new UIntPtr(CMD_THEME_BASE + (uint)i), tid.ToString());
            }
            Native.AppendMenuW(menu, Native.MF_POPUP, new UIntPtr((ulong)themeMenu.ToInt64()), "Theme");

            IntPtr charMenu = Native.CreatePopupMenu();
            string[] cNames = { "Minimal Clock", "Sky Cat", "Aurora Planet", "Astronaut", "Black Hole" };
            for (int i = 0; i < cNames.Length; i++)
            {
                var cc = (ClockCharacter)i;
                Native.AppendMenuW(charMenu, Native.MF_STRING | (_settings.Character == cc ? Native.MF_CHECKED : 0), new UIntPtr(CMD_CHAR_BASE + (uint)i), cNames[i]);
            }
            Native.AppendMenuW(menu, Native.MF_POPUP, new UIntPtr((ulong)charMenu.ToInt64()), "Clock character");

            IntPtr posMenu = Native.CreatePopupMenu();
            string[] pNames = { "Top Center", "Top Left", "Top Right", "Bottom Center" };
            for (int i = 0; i < pNames.Length; i++)
            {
                var pos = (IslandPosition)i;
                Native.AppendMenuW(posMenu, Native.MF_STRING | (_settings.Position == pos ? Native.MF_CHECKED : 0), new UIntPtr(CMD_POS_BASE + (uint)i), pNames[i]);
            }
            Native.AppendMenuW(menu, Native.MF_POPUP, new UIntPtr((ulong)posMenu.ToInt64()), "Position");

            IntPtr opMenu = Native.CreatePopupMenu();
            int[] ops = { 100, 96, 88, 76 };
            for (int i = 0; i < ops.Length; i++)
                Native.AppendMenuW(opMenu, Native.MF_STRING | (_settings.OpacityPercent == ops[i] ? Native.MF_CHECKED : 0), new UIntPtr(CMD_OPACITY_BASE + (uint)i), ops[i] + "%");
            Native.AppendMenuW(menu, Native.MF_POPUP, new UIntPtr((ulong)opMenu.ToInt64()), "Opacity");

            Native.AppendMenuW(menu, Native.MF_SEPARATOR, UIntPtr.Zero, null);
            Native.AppendMenuW(menu, Native.MF_STRING | (_settings.ShowWeather ? Native.MF_CHECKED : 0), new UIntPtr(CMD_TOG_WEATHER), "Weather on pill");
            Native.AppendMenuW(menu, Native.MF_STRING | (_settings.ShowPrivacyDots ? Native.MF_CHECKED : 0), new UIntPtr(CMD_TOG_PRIVACY), "Camera / Mic dots");
            Native.AppendMenuW(menu, Native.MF_STRING | (_settings.ShowSpectrum ? Native.MF_CHECKED : 0), new UIntPtr(CMD_TOG_SPECTRUM), "Audio spectrum");
            Native.AppendMenuW(menu, Native.MF_SEPARATOR, UIntPtr.Zero, null);
            Native.AppendMenuW(menu, Native.MF_STRING, new UIntPtr(CMD_OPEN_STUDIO), "Open Avora Studio");
            Native.AppendMenuW(menu, Native.MF_STRING, new UIntPtr(CMD_HIDE), "Hide Island (Ctrl+Alt+D)");
            Native.AppendMenuW(menu, Native.MF_STRING, new UIntPtr(CMD_EXIT), "Exit");

            Native.POINT pt;
            Native.GetCursorPos(out pt);
            Native.SetForegroundWindow(_hwnd);
            uint cmd = Native.TrackPopupMenuEx(menu, Native.TPM_RIGHTBUTTON | Native.TPM_RETURNCMD | Native.TPM_NONOTIFY, pt.X, pt.Y, _hwnd, IntPtr.Zero);
            Native.DestroyMenu(menu);

            if (cmd == CMD_PIN)
            {
                _settings.PinExpanded = !_settings.PinExpanded;
                SetExpanded(_settings.PinExpanded);
                _settings.Save();
            }
            else if (cmd == CMD_TOG_WEATHER) { _settings.ShowWeather = !_settings.ShowWeather; _settings.Save(); RenderFrame(); }
            else if (cmd == CMD_TOG_PRIVACY) { _settings.ShowPrivacyDots = !_settings.ShowPrivacyDots; _settings.Save(); RefreshMediaAndPrivacy(); RenderFrame(); }
            else if (cmd == CMD_TOG_SPECTRUM) { _settings.ShowSpectrum = !_settings.ShowSpectrum; _settings.Save(); RenderFrame(); }
            else if (cmd >= CMD_THEME_BASE && cmd < CMD_THEME_BASE + 8) { _settings.Theme = (IslandThemeId)(cmd - CMD_THEME_BASE); _settings.Save(); RenderFrame(); }
            else if (cmd >= CMD_CHAR_BASE && cmd < CMD_CHAR_BASE + 5) { _settings.Character = (ClockCharacter)(cmd - CMD_CHAR_BASE); _settings.Save(); RenderFrame(); }
            else if (cmd >= CMD_POS_BASE && cmd < CMD_POS_BASE + 4) { _settings.Position = (IslandPosition)(cmd - CMD_POS_BASE); _settings.Save(); RenderFrame(); }
            else if (cmd >= CMD_OPACITY_BASE && cmd < CMD_OPACITY_BASE + 4)
            {
                _settings.OpacityPercent = ops[cmd - CMD_OPACITY_BASE];
                _settings.Save();
                RenderFrame();
            }
            else if (cmd == CMD_OPEN_STUDIO)
            {
                var running = Process.GetProcessesByName("Avora");
                bool anyRunning = running.Length > 0;
                for (int i = 0; i < running.Length; i++) running[i].Dispose();
                if (anyRunning)
                {
                    IntPtr existingHwnd = Native.FindWindowW(null, "Avora");
                    if (existingHwnd != IntPtr.Zero) Native.SetForegroundWindow(existingHwnd);
                }
                else
                {
                    string studio = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Avora.exe");
                    if (!File.Exists(studio)) studio = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\..\App.UI\bin\Release\net8.0-windows10.0.19041.0\win-x64\Avora.exe"));
                    if (File.Exists(studio)) { try { Process.Start(studio); } catch { } }
                }
            }
            else if (cmd == CMD_HIDE) { Native.ShowWindow(_hwnd, Native.SW_HIDE); Native.TrimMemory(); }
            else if (cmd == CMD_EXIT) { Native.DestroyWindow(_hwnd); }
        }

        private static GraphicsPath RoundedPath(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            float d = Math.Min(Math.Min(r.Width, r.Height), Math.Max(0.5f, radius * 2f));
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        private static string Truncate(string s, int max)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= max) return s ?? "";
            return s.Substring(0, max - 1) + "…";
        }

        private static string FormatSpeed(double kbps)
        {
            if (kbps >= 1024.0) return string.Format("{0:0.0} MB/s", kbps / 1024.0);
            return string.Format("{0:0} KB/s", kbps);
        }

        private void CleanupResources()
        {
            if (_oldBmp != IntPtr.Zero && _memDc != IntPtr.Zero) Native.SelectObject(_memDc, _oldBmp);
            if (_dibBmp != IntPtr.Zero) Native.DeleteObject(_dibBmp);
            if (_memDc != IntPtr.Zero) Native.DeleteDC(_memDc);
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
