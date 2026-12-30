using System.Numerics;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.Graphics;
using Windows.UI;
using WinPersonalization.App.Helpers;
using WinPersonalization.App.Services;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;
using WinPersonalization.DynamicIsland;
using WinPersonalization.Platform.Windowing;
using WinRT.Interop;

namespace WinPersonalization.App.FloatingShell;

/// <summary>
/// 4-in-1 Left Companion Orb combining:
/// 1) Live System Vitals dual-arc gauge (CPU % left arc, RAM % / Focus Timer right arc)
/// 2) Focus Timer / Pomodoro quick-toggle &amp; live radial countdown
/// 3) Instant AI / Command Palette quick launch
/// 4) Window Snap &amp; Quick Layout preset cycling
/// </summary>
public sealed partial class TopLeftBarWindow : Window
{
    private const double WindowWidthDip = 48;
    private const double WindowHeightDip = 46;
    private const double OrbSizeDip = 34;
    private const double PadXDip = (WindowWidthDip - OrbSizeDip) / 2.0;
    private const double PadYDip = (WindowHeightDip - OrbSizeDip) / 2.0;

    private static readonly string[] OrbModes = ["Vitals", "Timer", "AI", "Snap"];

    private readonly DesktopShellController _controller;
    private readonly IThemeEngine _themeEngine;
    private readonly DynamicIslandService _islandService;
    private readonly IntPtr _hwnd;
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _liquidRefreshTimer;
    private readonly LiquidGlassPhysicsRenderer _liquidRenderer = new();

    private IDisposable? _monitorSubscription;
    private SystemTelemetrySnapshot _telemetry = new(0, 0, 0, 0, null, null, string.Empty, null, true, false, 0, 0, DateTimeOffset.UtcNow);
    private int _orbModeIndex;
    private int _layoutPresetCursor;
    private DateTimeOffset _lastWheelUtc;

    private bool _isLiquidActive;
    private DateTime _lastLiteMtimeUtc = DateTime.MinValue;
    private bool _allowClose;
    private bool _isShowing;
    private bool _isHovered;
    private bool _isPressed;
    private bool _isRightClick;

    public TopLeftBarWindow(DesktopShellController controller, IThemeEngine themeEngine, DynamicIslandService islandService)
    {
        _controller = controller;
        _themeEngine = themeEngine;
        _islandService = islandService;

        InitializeComponent();
        Title = "AvoraLeftOrb";

        _hwnd = WindowNative.GetWindowHandle(this);
        WindowChromeUtility.ConfigureFloatingToolWindow(AppWindow, _hwnd, isAlwaysOnTop: true);

        _telemetry = _islandService.SharedMonitor.LatestSnapshot;

        RootGrid.Loaded += (_, _) =>
        {
            if (_isShowing)
            {
                ApplyTheme(_themeEngine.ActiveTheme);
                PositionWindow();
                UpdateStatusVisuals();
            }
        };

        _islandService.TimerEngine.StateChanged += OnStatusChanged;
        _islandService.ActivityEngine.ActivitiesChanged += OnStatusChanged;
        _islandService.SharedMonitor.SnapshotUpdated += OnTelemetryUpdated;
        _liquidRefreshTimer = DispatcherQueue.CreateTimer();
        _liquidRefreshTimer.Interval = TimeSpan.FromMilliseconds(220);
        _liquidRefreshTimer.Tick += (_, _) =>
        {
            if (_isShowing && _isLiquidActive) RefreshLiquidFrame();
        };
        AppWindow.Closing += OnClosing;
    }

    public void ReloadModulePreferences()
    {
        var s = _controller.CurrentShellSettings;
        var strokeW = Math.Clamp(s.OrbGaugeThickness, 1.4, 4.0);
        CpuArcPath.StrokeThickness = strokeW;
        TimerOrMemArcPath.StrokeThickness = strokeW;
        var enabled = GetEnabledModes(s);
        var defaultIdx = enabled.IndexOf(s.LeftOrbDefaultMode);
        _orbModeIndex = defaultIdx >= 0 ? defaultIdx : 0;
        UpdateStatusVisuals();
    }

    private static List<string> GetEnabledModes(DesktopShellSettings s)
    {
        var valid = (s.LeftOrbEnabledModes ?? [])
            .Where(m => OrbModes.Contains(m, StringComparer.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        return valid.Count > 0 ? valid : ["Vitals"];
    }

    private string CurrentModeName()
    {
        var enabled = GetEnabledModes(_controller.CurrentShellSettings);
        return enabled[_orbModeIndex % enabled.Count];
    }

    public void ShowBar(bool startHidden = false)
    {
        _isShowing = true;
        _monitorSubscription ??= _islandService.SharedMonitor.AcquireSubscription();
        _telemetry = _islandService.SharedMonitor.LatestSnapshot;
        ReloadModulePreferences();

        ApplyTheme(_themeEngine.ActiveTheme);
        UpdateStatusVisuals();
        PositionWindow();

        if (startHidden)
        {
            AppWindow.Hide();
            return;
        }

        var speed = _islandService.GetEffectiveConfig().ExpansionSpeed;
        IslandMotionHelper.PrepareMacWindowOpen(BarCapsule, speed, OrbSizeDip, OrbSizeDip, OrbSizeDip / 2.0, OrbSizeDip / 2.0, startScale: 0.78f);
        AppWindow.Show(false);
        IslandMotionHelper.AnimateMacWindowOpen(BarCapsule, speed, fromTop: true, knownWidth: OrbSizeDip, knownHeight: OrbSizeDip, originX: OrbSizeDip / 2.0, originY: OrbSizeDip / 2.0);
    }

    public void SetHiddenByAutoHide(bool hidden)
    {
        if (hidden)
        {
            _liquidRefreshTimer.Stop();
            AppWindow.Hide();
        }
        else if (_isShowing)
        {
            PositionWindow();
            AppWindow.Show(false);
            if (_isLiquidActive) _liquidRefreshTimer.Start();
        }
    }

    public void HideBar()
    {
        _isShowing = false;
        _liquidRefreshTimer.Stop();
        _monitorSubscription?.Dispose();
        _monitorSubscription = null;
        AppWindow.Hide();
    }

    public void AllowShutdownClose()
    {
        _allowClose = true;
        _isShowing = false;
        _liquidRefreshTimer.Stop();
        _monitorSubscription?.Dispose();
        _monitorSubscription = null;
        _islandService.TimerEngine.StateChanged -= OnStatusChanged;
        _islandService.ActivityEngine.ActivitiesChanged -= OnStatusChanged;
        _islandService.SharedMonitor.SnapshotUpdated -= OnTelemetryUpdated;
    }

    public void ApplyTheme(ThemeManifest? theme)
    {
        var wp = ShellThemePalette.LoadWindhawkOrbPalette();
        _lastLiteMtimeUtc = ShellThemePalette.GetLiteSettingsMtimeUtc();
        var useFlatWindhawk = !_islandService.IsUsingClassicGlass && !wp.IsLiquidGlassLook;
        var p = ShellThemePalette.Resolve(theme);
        FloatingWindowHelper.EnsureScreenshotVisibleTransparency(_hwnd);

        if (useFlatWindhawk)
        {
            _isLiquidActive = false;
            _liquidRefreshTimer.Stop();
            RootGrid.RequestedTheme = wp.IsLight ? ElementTheme.Light : ElementTheme.Dark;
            ShellThemePalette.ApplyWindhawkOrbAppearance(BarCapsule, InnerLensRing, OrbShadowOuter, OrbShadowInner, HoverGlow, StatusDot, wp, _isHovered);
            LiquidLensImage.Visibility = Visibility.Collapsed;
            LiquidLensImage.Source = null;

            var isLiveFlat = _islandService.TimerEngine.IsRunning || _islandService.FocusEngine.IsActive;
            var flatPrimary = new SolidColorBrush(wp.TextPrimary);
            var flatAccent = new SolidColorBrush(wp.Accent);
            DotTL.Fill = _telemetry.CpuPercent >= 75 ? new SolidColorBrush(Color.FromArgb(255, 245, 158, 11)) : flatPrimary;
            DotBL.Fill = flatPrimary;
            DotBR.Fill = flatPrimary;
            DotTR.Fill = (_isHovered || isLiveFlat) ? flatAccent : flatPrimary;

            UpdateGaugeArcs(p, wp);
            UpdateCenterModeVisual(p, isGlass: false, wp);
            return;
        }

        RootGrid.RequestedTheme = p.Theme;
        OrbShadowOuter.Visibility = Visibility.Collapsed;
        OrbShadowInner.Visibility = Visibility.Collapsed;
        ShellThemePalette.ApplyDropletOrbAppearance(BarCapsule, InnerLensRing, HoverGlow, StatusDot, theme, _isHovered);

        var isGlass = wp.IsLiquidGlassLook
                      || p.StylePreset == ShellStylePreset.Glass
                      || _islandService.GetEffectiveConfig().VisualStyle == IslandVisualStyle.GlassCapsule;
        _isLiquidActive = isGlass;

        var isLive = _islandService.TimerEngine.IsRunning || _islandService.FocusEngine.IsActive;
        var primaryBrush = isGlass ? new SolidColorBrush(Microsoft.UI.Colors.White) : p.PrimaryBrush;
        DotTL.Fill = _telemetry.CpuPercent >= 75 ? new SolidColorBrush(Color.FromArgb(255, 245, 158, 11)) : primaryBrush;
        DotBL.Fill = primaryBrush;
        DotBR.Fill = primaryBrush;
        DotTR.Fill = (_isHovered || isLive) ? p.AccentBrush : primaryBrush;

        UpdateGaugeArcs(p, null);
        UpdateCenterModeVisual(p, isGlass, null);

        if (isGlass)
        {
            BarCapsule.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
            BarCapsule.BorderThickness = new Thickness(0);
            InnerLensRing.Visibility = Visibility.Collapsed;
            LiquidLensImage.Visibility = Visibility.Visible;
            if (_isShowing && !_liquidRefreshTimer.IsRunning) _liquidRefreshTimer.Start();
            LiquidGlassPhysicsRenderer.EnsureWallpaperCacheLoadedAsync(() =>
                DispatcherQueue.TryEnqueue(RefreshLiquidFrame));
            RefreshLiquidFrame();
        }
        else
        {
            _liquidRefreshTimer.Stop();
            BarCapsule.BorderThickness = new Thickness(1);
            InnerLensRing.Visibility = Visibility.Visible;
            LiquidLensImage.Visibility = Visibility.Collapsed;
            LiquidLensImage.Source = null;
        }
    }

    private void RefreshLiquidFrame()
    {
        if (!_isLiquidActive || !_isShowing || _hwnd == IntPtr.Zero) return;
        var bounds = GetWindowBounds();
        var areas = WindowChromeUtility.GetOrderedDisplayAreas();
        var outer = areas.Count > 0 ? areas[0].OuterBounds : DisplayArea.Primary.OuterBounds;
        var normX = Math.Clamp((bounds.X - outer.X) / (double)Math.Max(1, outer.Width), 0.0, 0.99);
        var normY = Math.Clamp((bounds.Y - outer.Y) / (double)Math.Max(1, outer.Height), 0.0, 0.99);
        var normW = Math.Clamp(bounds.Width / (double)Math.Max(1, outer.Width), 0.01, 1.0 - normX);
        var normH = Math.Clamp(bounds.Height / (double)Math.Max(1, outer.Height), 0.01, 1.0 - normY);
        var isLight = ShellThemePalette.Resolve(_themeEngine.ActiveTheme).IsLight;
        var ok = _liquidRenderer.RenderFromWallpaperRegion(
            normX, normY, normW, normH,
            64, 64, 31f, isLight, _isHovered ? -0.35f : -0.58f, _isHovered ? -0.45f : -0.68f,
            refractionStrength: 1.15f, blurRadius: 5,
            screenX: bounds.X, screenY: bounds.Y, screenW: bounds.Width, screenH: bounds.Height,
            autoAdaptInk: true);
        if (ok && _liquidRenderer.Bitmap is { } bmp && !ReferenceEquals(LiquidLensImage.Source, bmp))
        {
            LiquidLensImage.Source = bmp;
        }
        if (ok)
        {
            var ink = _liquidRenderer.PreferDarkInk ? AvoraDesignSystem.LightTextPrimary : AvoraDesignSystem.DarkTextPrimary;
            var inkBrush = new SolidColorBrush(ink);
            if (_telemetry.CpuPercent < 75) DotTL.Fill = inkBrush;
            DotBL.Fill = inkBrush;
            DotBR.Fill = inkBrush;
            if (!_isHovered && !_islandService.TimerEngine.IsRunning && !_islandService.FocusEngine.IsActive) DotTR.Fill = inkBrush;
        }
    }

    public RectInt32 GetWindowBounds()
    {
        var scale = WindowChromeUtility.GetScaleForWindow(_hwnd, RootGrid.XamlRoot);
        var padX = (int)Math.Round(PadXDip * scale);
        var padY = (int)Math.Round(PadYDip * scale);
        var orbPx = (int)Math.Round(OrbSizeDip * scale);
        return new RectInt32(AppWindow.Position.X + padX, AppWindow.Position.Y + padY, orbPx, orbPx);
    }

    public void PositionWindow()
    {
        if (_controller.IsHiddenByIslandAutoHide) return;
        var scale = WindowChromeUtility.GetScaleForWindow(_hwnd, RootGrid.XamlRoot);
        var winW = (int)Math.Round(WindowWidthDip * scale);
        var winH = (int)Math.Round(WindowHeightDip * scale);
        var orbPx = (int)Math.Round(OrbSizeDip * scale);
        var padX = (int)Math.Round(PadXDip * scale);
        var padY = (int)Math.Round(PadYDip * scale);
        var gapPx = (int)Math.Round(8 * scale);

        var areas = WindowChromeUtility.GetOrderedDisplayAreas();
        var work = areas.Count > 0 ? areas[0].WorkArea : DisplayArea.Primary.WorkArea;
        var hasBounds = _controller.TryGetIslandBoundsPx(out var islandLeft, out _, out var islandTop, out _, out var compactH);
        var visibleLeft = hasBounds ? islandLeft : (work.X + (work.Width / 2) - (int)Math.Round(89 * scale));
        var visibleY = hasBounds ? islandTop + ((compactH - orbPx) / 2) : work.Y + (int)Math.Round(4 * scale);

        var x = Math.Max(work.X + (int)Math.Round(4 * scale) - padX, visibleLeft - gapPx - orbPx - padX);
        var y = Math.Max(work.Y - padY, visibleY - padY);
        if (AppWindow.Position.X == x && AppWindow.Position.Y == y && AppWindow.Size.Width == winW && AppWindow.Size.Height == winH)
            return;
        AppWindow.MoveAndResize(new RectInt32(x, y, winW, winH));
    }

    private void OnTelemetryUpdated(object? sender, SystemTelemetrySnapshot snapshot)
    {
        if (_allowClose || !_isShowing) return;
        _telemetry = snapshot;
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_allowClose || !_isShowing || _controller.IsHiddenByIslandAutoHide) return;
            var curMtime = ShellThemePalette.GetLiteSettingsMtimeUtc();
            if (curMtime != _lastLiteMtimeUtc)
            {
                ApplyTheme(_themeEngine.ActiveTheme);
                PositionWindow();
            }
            else
            {
                PositionWindow();
            }
            UpdateStatusVisuals();
        });
    }

    private void OnStatusChanged(object? sender, EventArgs e)
    {
        if (_allowClose) return;
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_allowClose) return;
            UpdateStatusVisuals();
        });
    }

    private void UpdateStatusVisuals()
    {
        var p = ShellThemePalette.Resolve(_themeEngine.ActiveTheme);
        var wp = ShellThemePalette.LoadWindhawkOrbPalette();
        var useFlat = !_islandService.IsUsingClassicGlass && !wp.IsLiquidGlassLook;
        var isGlass = !useFlat && (wp.IsLiquidGlassLook
                      || p.StylePreset == ShellStylePreset.Glass
                      || _islandService.GetEffectiveConfig().VisualStyle == IslandVisualStyle.GlassCapsule);

        var timerRunning = _islandService.TimerEngine.IsRunning;
        var focusOn = _islandService.FocusEngine.IsActive;
        var cpuHigh = _telemetry.CpuPercent >= 80;

        var s = _controller.CurrentShellSettings;
        var strokeW = Math.Clamp(s.OrbGaugeThickness, 1.4, 4.0);
        CpuArcPath.StrokeThickness = strokeW;
        TimerOrMemArcPath.StrokeThickness = strokeW;
        if (!s.LeftOrbShowStatusDot)
        {
            StatusDot.Visibility = Visibility.Collapsed;
        }
        else if (cpuHigh)
        {
            StatusDot.Fill = new SolidColorBrush(Color.FromArgb(255, 245, 158, 11)); // High CPU amber
            StatusDot.Visibility = Visibility.Visible;
        }
        else if (timerRunning)
        {
            StatusDot.Fill = useFlat ? new SolidColorBrush(wp.Accent) : p.AccentBrush; // Active timer accent
            StatusDot.Visibility = Visibility.Visible;
        }
        else if (focusOn)
        {
            StatusDot.Fill = new SolidColorBrush(Color.FromArgb(255, 167, 139, 250)); // Focus violet
            StatusDot.Visibility = Visibility.Visible;
        }
        else
        {
            StatusDot.Visibility = Visibility.Collapsed;
        }

        UpdateGaugeArcs(p, useFlat ? wp : null);
        UpdateCenterModeVisual(p, isGlass, useFlat ? wp : null);

        var mode = CurrentModeName();
        var enabledModes = string.Join(" • ", GetEnabledModes(s));
        var gpuPart = _telemetry.GpuPercent is double gpu ? $" • GPU {gpu:0}%" : string.Empty;
        var timerPart = timerRunning
            ? $"Timer {TimerStopwatchEngine.FormatDuration(_islandService.TimerEngine.CurrentDisplayTime)}"
            : "Timer ready";
        var actionHint = mode switch
        {
            "Timer" => "Click: Start/Pause • Right-click: Reset",
            "AI" => "Click: Quick AI / Command Palette • Right-click: Apps",
            "Snap" => "Click: Cycle Window Layout • Right-click: Timer",
            _ => "Click: Tasks & Timer • Right-click: Quick Launcher"
        };

        ToolTipService.SetToolTip(
            BarCapsule,
            $"Left Hub • {mode}\nCPU {_telemetry.CpuPercent:0}% • RAM {_telemetry.RamPercent:0}%{gpuPart}\n{timerPart}\n{actionHint}\nScroll: {enabledModes}");
    }

    private void UpdateGaugeArcs(ResolvedShellPalette p, WindhawkOrbPalette? wp)
    {
        var s = _controller.CurrentShellSettings;
        var strokeW = Math.Clamp(s.OrbGaugeThickness, 1.4, 4.0);
        CpuArcPath.StrokeThickness = strokeW;
        TimerOrMemArcPath.StrokeThickness = strokeW;

        // Left semicircle arc: Live CPU % climbing upward from bottom-left (252° - sweep → 252°)
        if (s.LeftOrbShowCpuArc)
        {
            var cpuFrac = Math.Clamp(_telemetry.CpuPercent / 100.0, 0.10, 1.0);
            var cpuSweep = cpuFrac * 144.0;
            CpuArcPath.Data = BuildArcGeometry(startDeg: 252.0 - cpuSweep, sweepDeg: cpuSweep, radius: 13.5);
            var cpuColor = _telemetry.CpuPercent >= 80
                ? Color.FromArgb(235, 239, 68, 68)
                : _telemetry.CpuPercent >= 55
                    ? Color.FromArgb(225, 226, 158, 99)
                    : Color.FromArgb(220, 82, 201, 146);
            CpuArcPath.Stroke = new SolidColorBrush(cpuColor);
            CpuArcPath.Visibility = Visibility.Visible;
        }
        else
        {
            CpuArcPath.Visibility = Visibility.Collapsed;
        }

        // Right semicircle arc (-72° to +72°): Focus Timer progress when running, otherwise live RAM %
        if (s.LeftOrbShowTimerOrRamArc)
        {
            TimerOrMemArcPath.Visibility = Visibility.Visible;
            if (_islandService.TimerEngine.IsRunning && _islandService.TimerEngine.IsCountdownMode)
            {
                var targetSec = Math.Max(1.0, _islandService.TimerEngine.CountdownTarget.TotalSeconds);
                var remSec = Math.Max(0.0, _islandService.TimerEngine.CurrentDisplayTime.TotalSeconds);
                var frac = Math.Clamp(remSec / targetSec, 0.06, 1.0);
                TimerOrMemArcPath.Data = BuildArcGeometry(startDeg: -72.0, sweepDeg: frac * 144.0, radius: 13.5);
                TimerOrMemArcPath.Stroke = wp is not null ? new SolidColorBrush(wp.Accent) : p.AccentBrush;
            }
            else
            {
                var ramFrac = Math.Clamp(_telemetry.RamPercent / 100.0, 0.10, 1.0);
                TimerOrMemArcPath.Data = BuildArcGeometry(startDeg: -72.0, sweepDeg: ramFrac * 144.0, radius: 13.5);
                var ramColor = _telemetry.RamPercent >= 85
                    ? Color.FromArgb(235, 239, 68, 68)
                    : wp is not null
                        ? Color.FromArgb(215, wp.Accent.R, wp.Accent.G, wp.Accent.B)
                        : Color.FromArgb(220, 129, 140, 248);
                TimerOrMemArcPath.Stroke = new SolidColorBrush(ramColor);
            }
        }
        else
        {
            TimerOrMemArcPath.Visibility = Visibility.Collapsed;
        }
    }

    private void UpdateCenterModeVisual(ResolvedShellPalette p, bool isGlass, WindhawkOrbPalette? wp)
    {
        var mode = CurrentModeName();
        var fg = new SolidColorBrush(isGlass ? Microsoft.UI.Colors.White : (wp?.TextPrimary ?? p.PrimaryText));
        var accent = wp is not null ? new SolidColorBrush(wp.Accent) : p.AccentBrush;
        var timerRunning = _islandService.TimerEngine.IsRunning;

        VitalsDotsGrid.Visibility = mode == "Vitals" ? Visibility.Visible : Visibility.Collapsed;
        OrbModeText.Visibility = (mode == "Timer" && timerRunning) ? Visibility.Visible : Visibility.Collapsed;
        OrbModeGlyph.Visibility = (mode is "AI" or "Snap") || (mode == "Timer" && !timerRunning)
            ? Visibility.Visible
            : Visibility.Collapsed;

        switch (mode)
        {
            case "Timer":
                if (timerRunning)
                {
                    var rem = _islandService.TimerEngine.CurrentDisplayTime;
                    OrbModeText.Text = rem.TotalMinutes >= 1 ? $"{Math.Ceiling(rem.TotalMinutes):0}m" : $"{Math.Ceiling(rem.TotalSeconds):0}";
                    OrbModeText.Foreground = accent;
                }
                else
                {
                    OrbModeGlyph.Glyph = "\uE916"; // Stopwatch / Timer
                    OrbModeGlyph.Foreground = fg;
                }
                break;

            case "AI":
                OrbModeGlyph.Glyph = "\uE945"; // Sparkle / Quick AI Prompt
                OrbModeGlyph.Foreground = accent;
                break;

            case "Snap":
                OrbModeGlyph.Glyph = "\uE74C"; // Window layout grid
                OrbModeGlyph.Foreground = fg;
                break;
        }
    }

    private static PathGeometry BuildArcGeometry(double startDeg, double sweepDeg, double radius)
    {
        const double center = 16.0;
        var clampedSweep = Math.Clamp(sweepDeg, 2.0, 359.0);
        var startRad = startDeg * Math.PI / 180.0;
        var endRad = (startDeg + clampedSweep) * Math.PI / 180.0;

        var startPt = new Point(center + (radius * Math.Cos(startRad)), center + (radius * Math.Sin(startRad)));
        var endPt = new Point(center + (radius * Math.Cos(endRad)), center + (radius * Math.Sin(endRad)));

        var figure = new PathFigure { StartPoint = startPt, IsClosed = false };
        figure.Segments.Add(new ArcSegment
        {
            Point = endPt,
            Size = new Size(radius, radius),
            IsLargeArc = clampedSweep > 180.0,
            SweepDirection = SweepDirection.Clockwise
        });

        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        return geometry;
    }

    private void Orb_PointerWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        if ((DateTimeOffset.UtcNow - _lastWheelUtc).TotalMilliseconds < 140) return;
        var delta = e.GetCurrentPoint(BarCapsule).Properties.MouseWheelDelta;
        if (delta == 0) return;

        e.Handled = true;
        _lastWheelUtc = DateTimeOffset.UtcNow;
        var enabled = GetEnabledModes(_controller.CurrentShellSettings);
        if (enabled.Count <= 1) return;
        var step = delta < 0 ? 1 : -1;
        _orbModeIndex = (_orbModeIndex + step + enabled.Count) % enabled.Count;
        UpdateStatusVisuals();
        IslandMotionHelper.AnimateSpringScale(BarCapsule, new Vector3(1.10f, 1.10f, 1f), _islandService.GetEffectiveConfig().ExpansionSpeed, damping: 0.62f, periodMs: 42);
    }

    private void Orb_PointerEntered(object sender, PointerRoutedEventArgs e)
    {
        _isHovered = true;
        ApplyTheme(_themeEngine.ActiveTheme);
        IslandMotionHelper.AnimateSpringScale(BarCapsule, new Vector3(1.07f, 1.07f, 1f), _islandService.GetEffectiveConfig().ExpansionSpeed, damping: 0.72f, periodMs: 62);
    }

    private void Orb_PointerExited(object sender, PointerRoutedEventArgs e)
    {
        _isHovered = false;
        _isPressed = false;
        ApplyTheme(_themeEngine.ActiveTheme);
        IslandMotionHelper.AnimateSpringScale(BarCapsule, Vector3.One, _islandService.GetEffectiveConfig().ExpansionSpeed, damping: 0.78f, periodMs: 68);
    }

    private void Orb_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        var props = e.GetCurrentPoint(BarCapsule).Properties;
        _isRightClick = props.IsRightButtonPressed;
        if (!props.IsLeftButtonPressed) return;
        _isPressed = true;
        BarCapsule.CapturePointer(e.Pointer);
        IslandMotionHelper.AnimateSpringScale(BarCapsule, new Vector3(0.90f, 0.90f, 1f), _islandService.GetEffectiveConfig().ExpansionSpeed, damping: 0.80f, periodMs: 42);
    }

    private void Orb_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!_isPressed) return;
        _isPressed = false;
        BarCapsule.ReleasePointerCapture(e.Pointer);
        var target = _isHovered ? new Vector3(1.07f, 1.07f, 1f) : Vector3.One;
        IslandMotionHelper.AnimateSpringScale(BarCapsule, target, _islandService.GetEffectiveConfig().ExpansionSpeed, damping: 0.64f, periodMs: 62);
        if (_isRightClick) return;

        var configuredClick = _controller.CurrentShellSettings.LeftOrbClickAction;
        if (configuredClick != "Default")
        {
            ExecuteConfiguredAction(configuredClick);
            return;
        }

        switch (CurrentModeName())
        {
            case "Timer":
                ToggleTimerQuick();
                break;

            case "AI":
                _controller.OpenCommandPaletteFromShell();
                break;

            case "Snap":
                _ = CycleWindowLayoutAsync();
                break;

            default:
                _controller.TogglePopup(ShellPopupKind.TasksTimer, this);
                break;
        }
    }

    private void ExecuteConfiguredAction(string action)
    {
        switch (action)
        {
            case "TasksTimer":
                _controller.TogglePopup(ShellPopupKind.TasksTimer, this);
                break;
            case "Apps":
                _controller.TogglePopup(ShellPopupKind.Apps, this);
                break;
            case "QuickAI":
                _controller.OpenCommandPaletteFromShell();
                break;
            case "CycleLayout":
                _ = CycleWindowLayoutAsync();
                break;
            case "ResetTimer":
                _islandService.TimerEngine.StopAndReset();
                _controller.ShowBriefDesktopToast("Timer Reset");
                break;
            default:
                _controller.TogglePopup(ShellPopupKind.TasksTimer, this);
                break;
        }
    }

    private void ToggleTimerQuick()
    {
        var engine = _islandService.TimerEngine;
        if (engine.IsRunning)
        {
            engine.Pause();
            _controller.ShowBriefDesktopToast($"Timer Paused • {TimerStopwatchEngine.FormatDuration(engine.CurrentDisplayTime)}");
        }
        else
        {
            if (engine.CurrentDisplayTime <= TimeSpan.Zero)
            {
                engine.ConfigureCountdown(TimeSpan.FromMinutes(25));
            }
            engine.StartOrResume();
            _controller.ShowBriefDesktopToast($"Focus Timer • {TimerStopwatchEngine.FormatDuration(engine.CurrentDisplayTime)}");
        }
    }

    private async Task CycleWindowLayoutAsync()
    {
        var layoutManager = App.Services.ResolvePhaseService<IWindowLayoutManager>();
        if (layoutManager is null)
        {
            _controller.TogglePopup(ShellPopupKind.Apps, this);
            return;
        }

        try
        {
            var presets = layoutManager.Presets;
            if (presets.Count == 0)
            {
                await layoutManager.LoadAsync();
                presets = layoutManager.Presets;
            }
            if (presets.Count == 0)
            {
                _controller.ShowBriefDesktopToast("No saved window layouts");
                return;
            }

            var target = presets[_layoutPresetCursor % presets.Count];
            _layoutPresetCursor = (_layoutPresetCursor + 1) % presets.Count;
            _ = await layoutManager.ApplyLayoutAsync(target.Id);
            _controller.ShowBriefDesktopToast($"Layout: {target.Name}");
        }
        catch (Exception ex)
        {
            _controller.ShowBriefDesktopToast($"Snap failed: {ex.Message}");
        }
    }

    private void Orb_PointerCaptureLost(object sender, PointerRoutedEventArgs e)
    {
        _isPressed = false;
        var target = _isHovered ? new Vector3(1.07f, 1.07f, 1f) : Vector3.One;
        IslandMotionHelper.AnimateSpringScale(BarCapsule, target, _islandService.GetEffectiveConfig().ExpansionSpeed, damping: 0.78f, periodMs: 68);
    }

    private void Orb_RightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        e.Handled = true;
        var configuredRight = _controller.CurrentShellSettings.LeftOrbRightClickAction;
        if (configuredRight != "Default")
        {
            ExecuteConfiguredAction(configuredRight);
            return;
        }

        switch (CurrentModeName())
        {
            case "Timer":
                _islandService.TimerEngine.StopAndReset();
                _controller.ShowBriefDesktopToast("Timer Reset");
                break;

            case "AI":
                _controller.TogglePopup(ShellPopupKind.Apps, this);
                break;

            case "Snap":
                _controller.TogglePopup(ShellPopupKind.TasksTimer, this);
                break;

            default:
                _controller.TogglePopup(ShellPopupKind.Apps, this);
                break;
        }
    }

    private void OnClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (!_allowClose)
        {
            args.Cancel = true;
            HideBar();
        }
    }
}
