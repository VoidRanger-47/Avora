using System.Numerics;
using Microsoft.UI.Dispatching;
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
using WinPersonalization.Platform.Windowing;
using WinRT.Interop;

namespace WinPersonalization.App.FloatingShell;

public sealed partial class TopRightBarWindow : Window
{
    private const double WindowWidthDip = 48;
    private const double WindowHeightDip = 46;
    private const double OrbSizeDip = 34;
    private const double PadXDip = (WindowWidthDip - OrbSizeDip) / 2.0;
    private const double PadYDip = (WindowHeightDip - OrbSizeDip) / 2.0;

    private readonly DesktopShellController _controller;
    private readonly IThemeEngine _themeEngine;
    private readonly DynamicIslandService _islandService;
    private readonly IntPtr _hwnd;
    private readonly DispatcherQueueTimer _clockTimer;
    private readonly DispatcherQueueTimer _liquidRefreshTimer;
    private readonly LiquidGlassPhysicsRenderer _liquidRenderer = new();
    private bool _isLiquidActive;
    private DateTime _lastLiteMtimeUtc = DateTime.MinValue;
    private int _clockTickCounter;
    private bool _allowClose;
    private bool _isShowing;
    private bool _isHovered;
    private bool _isPressed;
    private bool _isRightClick;
    private int? _batteryPercent;
    private int? _batteryRemainingMinutes;
    private bool _isAcPower;
    private QuickNetworkSnapshot _network = new(true, false, true, 100, "Network", "Online");
    private int? _volumePercent;
    private int _orbModeIndex;
    private DateTimeOffset _lastWheelUtc;
    private static readonly string[] OrbModes = ["Sliders", "Wifi", "Volume", "Battery", "Focus"];

    public TopRightBarWindow(DesktopShellController controller, IThemeEngine themeEngine, DynamicIslandService islandService)
    {
        _controller = controller;
        _themeEngine = themeEngine;
        _islandService = islandService;

        InitializeComponent();
        Title = "AvoraRightOrb";

        _hwnd = WindowNative.GetWindowHandle(this);
        WindowChromeUtility.ConfigureFloatingToolWindow(AppWindow, _hwnd, isAlwaysOnTop: true);

        _clockTimer = DispatcherQueue.CreateTimer();
        _clockTimer.Interval = TimeSpan.FromSeconds(2);
        _clockTimer.Tick += (_, _) =>
        {
            var curMtime = ShellThemePalette.GetLiteSettingsMtimeUtc();
            var themeChanged = curMtime != _lastLiteMtimeUtc;
            if (themeChanged)
            {
                ApplyTheme(_themeEngine.ActiveTheme);
            }
            PositionWindow();
            if (themeChanged || (++_clockTickCounter % 5 == 0))
            {
                UpdateClockAndStatus();
            }
        };

        _liquidRefreshTimer = DispatcherQueue.CreateTimer();
        _liquidRefreshTimer.Interval = TimeSpan.FromMilliseconds(220);
        _liquidRefreshTimer.Tick += (_, _) =>
        {
            if (_isShowing && _isLiquidActive) RefreshLiquidFrame();
        };

        RootGrid.Loaded += (_, _) =>
        {
            if (_isShowing)
            {
                ApplyTheme(_themeEngine.ActiveTheme);
                PositionWindow();
                UpdateClockAndStatus();
            }
        };

        _islandService.ActivityEngine.ActivitiesChanged += OnActivitiesChanged;
        try { Windows.Networking.Connectivity.NetworkInformation.NetworkStatusChanged += OnNetworkStatusChanged; } catch { }
        AppWindow.Closing += OnClosing;
    }

    public void ReloadModulePreferences()
    {
        var s = _controller.CurrentShellSettings;
        var enabled = GetEnabledModes(s);
        var defaultIdx = enabled.IndexOf(s.RightOrbDefaultMode);
        _orbModeIndex = defaultIdx >= 0 ? defaultIdx : 0;
        UpdateClockAndStatus();
    }

    private static List<string> GetEnabledModes(DesktopShellSettings s)
    {
        var valid = (s.RightOrbEnabledModes ?? [])
            .Where(m => OrbModes.Contains(m, StringComparer.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        return valid.Count > 0 ? valid : ["Sliders"];
    }

    private string CurrentModeName()
    {
        var enabled = GetEnabledModes(_controller.CurrentShellSettings);
        return enabled[_orbModeIndex % enabled.Count];
    }

    public void ShowBar(bool startHidden = false)
    {
        _isShowing = true;
        ReloadModulePreferences();
        UpdateClockAndStatus();
        ApplyTheme(_themeEngine.ActiveTheme);
        PositionWindow();

        if (startHidden)
        {
            AppWindow.Hide();
            return;
        }

        var speed = _islandService.GetEffectiveConfig().ExpansionSpeed;
        IslandMotionHelper.PrepareMacWindowOpen(BarCapsule, speed, OrbSizeDip, OrbSizeDip, OrbSizeDip / 2.0, OrbSizeDip / 2.0, startScale: 0.78f);
        AppWindow.Show(false);
        _clockTimer.Start();
        IslandMotionHelper.AnimateMacWindowOpen(BarCapsule, speed, fromTop: true, knownWidth: OrbSizeDip, knownHeight: OrbSizeDip, originX: OrbSizeDip / 2.0, originY: OrbSizeDip / 2.0);
    }

    public void SetHiddenByAutoHide(bool hidden)
    {
        if (hidden)
        {
            _clockTimer.Stop();
            _liquidRefreshTimer.Stop();
            AppWindow.Hide();
        }
        else if (_isShowing)
        {
            UpdateClockAndStatus();
            PositionWindow();
            AppWindow.Show(false);
            _clockTimer.Start();
            if (_isLiquidActive) _liquidRefreshTimer.Start();
        }
    }

    public void HideBar()
    {
        _isShowing = false;
        _clockTimer.Stop();
        _liquidRefreshTimer.Stop();
        AppWindow.Hide();
    }

    public void AllowShutdownClose()
    {
        _allowClose = true;
        _isShowing = false;
        _clockTimer.Stop();
        _liquidRefreshTimer.Stop();
        _islandService.ActivityEngine.ActivitiesChanged -= OnActivitiesChanged;
        try { Windows.Networking.Connectivity.NetworkInformation.NetworkStatusChanged -= OnNetworkStatusChanged; } catch { }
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
            ShellThemePalette.ApplyWindhawkOrbAppearance(BarCapsule, InnerLensRing, OrbShadowOuter, OrbShadowInner, HoverGlow, NotifyUnreadDot, wp, _isHovered);
            LiquidLensImage.Visibility = Visibility.Collapsed;
            LiquidLensImage.Source = null;

            var flatPrimary = new SolidColorBrush(wp.TextPrimary);
            var flatAccent = new SolidColorBrush(wp.Accent);
            var flatTrack = new SolidColorBrush(ColorConversionHelper.WithOpacity(wp.TextPrimary, wp.IsLight ? 0.30 : 0.38));
            SliderTrackTop.Background = flatTrack;
            SliderTrackBottom.Background = flatTrack;
            SliderKnobTop.Fill = _isHovered ? flatAccent : flatPrimary;
            SliderKnobBottom.Fill = flatPrimary;

            UpdateBatteryArcVisual(p, wp);
            UpdateSignalArcVisual(p, wp);
            UpdateCenterModeVisual(p, isGlass: false, wp);
            return;
        }

        RootGrid.RequestedTheme = p.Theme;
        OrbShadowOuter.Visibility = Visibility.Collapsed;
        OrbShadowInner.Visibility = Visibility.Collapsed;
        ShellThemePalette.ApplyDropletOrbAppearance(BarCapsule, InnerLensRing, HoverGlow, NotifyUnreadDot, theme, _isHovered);

        var trackColor = ColorConversionHelper.WithOpacity(p.PrimaryText, p.IsLight ? 0.35 : 0.45);
        SliderTrackTop.Background = new SolidColorBrush(trackColor);
        SliderTrackBottom.Background = new SolidColorBrush(trackColor);
        SliderKnobTop.Fill = _isHovered ? p.AccentBrush : p.PrimaryBrush;
        SliderKnobBottom.Fill = p.PrimaryBrush;

        var isGlass = wp.IsLiquidGlassLook
                      || p.StylePreset == ShellStylePreset.Glass
                      || _islandService.GetEffectiveConfig().VisualStyle == IslandVisualStyle.GlassCapsule;
        _isLiquidActive = isGlass;

        UpdateBatteryArcVisual(p, null);
        UpdateSignalArcVisual(p, null);
        UpdateCenterModeVisual(p, isGlass, null);

        if (isGlass)
        {
            BarCapsule.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
            BarCapsule.BorderThickness = new Thickness(0);
            InnerLensRing.Visibility = Visibility.Collapsed;
            LiquidLensImage.Visibility = Visibility.Visible;
            if (_isShowing && !_liquidRefreshTimer.IsRunning) _liquidRefreshTimer.Start();
            var whiteBrush = new SolidColorBrush(Microsoft.UI.Colors.White);
            var trackBrush = new SolidColorBrush(Color.FromArgb(140, 255, 255, 255));
            SliderTrackTop.Background = trackBrush;
            SliderTrackBottom.Background = trackBrush;
            SliderKnobTop.Fill = _isHovered ? p.AccentBrush : whiteBrush;
            SliderKnobBottom.Fill = whiteBrush;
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
            var darkInk = _liquidRenderer.PreferDarkInk;
            var ink = darkInk ? AvoraDesignSystem.LightTextPrimary : AvoraDesignSystem.DarkTextPrimary;
            var inkBrush = new SolidColorBrush(ink);
            var trackBrush = new SolidColorBrush(Color.FromArgb(darkInk ? (byte)110 : (byte)135, ink.R, ink.G, ink.B));
            SliderTrackTop.Background = trackBrush;
            SliderTrackBottom.Background = trackBrush;
            if (!_isHovered) SliderKnobTop.Fill = inkBrush;
            SliderKnobBottom.Fill = inkBrush;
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
        var hasBounds = _controller.TryGetIslandBoundsPx(out _, out var islandRight, out var islandTop, out _, out var compactH);
        var visibleRight = hasBounds ? islandRight : (work.X + (work.Width / 2) + (int)Math.Round(89 * scale));
        var visibleY = hasBounds ? islandTop + ((compactH - orbPx) / 2) : work.Y + (int)Math.Round(4 * scale);

        var x = Math.Min(work.X + work.Width - orbPx - (int)Math.Round(4 * scale) - padX, visibleRight + gapPx - padX);
        var y = Math.Max(work.Y - padY, visibleY - padY);
        if (AppWindow.Position.X == x && AppWindow.Position.Y == y && AppWindow.Size.Width == winW && AppWindow.Size.Height == winH)
            return;
        AppWindow.MoveAndResize(new RectInt32(x, y, winW, winH));
    }

    public void RefreshClockFormat() => UpdateClockAndStatus();

    private void UpdateClockAndStatus()
    {
        var nextClock = _controller.FormatClockText(DateTime.Now);
        (_batteryPercent, _isAcPower, _batteryRemainingMinutes) = WindowsSystemShellActions.ReadQuickBatteryDetails();
        _network = WindowsSystemShellActions.ReadQuickNetworkStatus();
        _volumePercent = WinPersonalization.Platform.Shell.MasterAudioAndBrightnessService.GetMasterVolumePercent();

        var privacy = _islandService.PrivacyMonitor.Current;
        var focusOn = _islandService.FocusEngine.IsActive;
        var activeCount = _islandService.ActivityEngine.ActiveActivities.Count;
        var ramPct = _islandService.SharedMonitor.LatestSnapshot.RamPercent;

        var batText = _batteryPercent is int pct
            ? $"{pct}%{(_isAcPower ? " Charging" : (_batteryRemainingMinutes is int rm ? $" ({rm / 60}h {rm % 60}m left)" : ""))}"
            : "AC Power";
        var netText = !_network.IsConnected
            ? "Offline"
            : _network.IsWifi
                ? $"Wi-Fi: {_network.Name} ({_network.SignalPercent}% • {_network.QualityLabel})"
                : $"Ethernet: {_network.Name}";
        var volText = _volumePercent is int v ? (v == 0 ? "Muted" : $"{v}%") : "--";
        var privacyText = privacy.IsCameraActive ? "Cam Active" : privacy.IsMicrophoneActive ? "Mic Active" : "Mic/Cam Idle";
        var modeName = CurrentModeName();
        var enabledModes = string.Join(" • ", GetEnabledModes(_controller.CurrentShellSettings));

        var tip = $"{nextClock} • {modeName}\n" +
                  $"Battery: {batText}\n" +
                  $"{netText}\n" +
                  $"Volume: {volText} • Focus: {(focusOn ? "On" : "Off")}\n" +
                  $"Privacy: {privacyText} • RAM: {ramPct:F0}%\n" +
                  $"{(activeCount > 0 ? $"{activeCount} active • " : "")}Scroll: {enabledModes}";
        ToolTipService.SetToolTip(BarCapsule, tip);

        // Priority corner indicator dot: Mic/Cam active > Offline warning > Focus Mode > Unread notifications
        if (!_controller.CurrentShellSettings.RightOrbShowStatusDot)
        {
            NotifyUnreadDot.Visibility = Visibility.Collapsed;
        }
        else if (privacy.IsCameraActive || privacy.IsMicrophoneActive)
        {
            NotifyUnreadDot.Fill = new SolidColorBrush(Color.FromArgb(255, 255, 159, 10)); // Privacy amber
            NotifyUnreadDot.Visibility = Visibility.Visible;
        }
        else if (!_network.IsConnected)
        {
            NotifyUnreadDot.Fill = new SolidColorBrush(Color.FromArgb(255, 215, 25, 32)); // Offline red
            NotifyUnreadDot.Visibility = Visibility.Visible;
        }
        else if (focusOn)
        {
            NotifyUnreadDot.Fill = new SolidColorBrush(Color.FromArgb(255, 167, 139, 250)); // Focus violet
            NotifyUnreadDot.Visibility = Visibility.Visible;
        }
        else if (activeCount > 0)
        {
            NotifyUnreadDot.Fill = new SolidColorBrush(Color.FromArgb(255, 215, 25, 32)); // Unread alert
            NotifyUnreadDot.Visibility = Visibility.Visible;
        }
        else
        {
            NotifyUnreadDot.Visibility = Visibility.Collapsed;
        }

        var palette = ShellThemePalette.Resolve(_themeEngine.ActiveTheme);
        var wp = ShellThemePalette.LoadWindhawkOrbPalette();
        var useFlat = !_islandService.IsUsingClassicGlass && !wp.IsLiquidGlassLook;
        var isGlass = !useFlat && (wp.IsLiquidGlassLook
                      || palette.StylePreset == ShellStylePreset.Glass
                      || _islandService.GetEffectiveConfig().VisualStyle == IslandVisualStyle.GlassCapsule);
        UpdateBatteryArcVisual(palette, useFlat ? wp : null);
        UpdateSignalArcVisual(palette, useFlat ? wp : null);
        UpdateCenterModeVisual(palette, isGlass, useFlat ? wp : null);
    }

    private void UpdateBatteryArcVisual(ResolvedShellPalette p, WindhawkOrbPalette? wp)
    {
        if (!_controller.CurrentShellSettings.RightOrbShowBatteryArc)
        {
            BatteryArcPath.Visibility = Visibility.Collapsed;
            return;
        }
        BatteryArcPath.Visibility = Visibility.Visible;
        BatteryArcPath.StrokeThickness = Math.Clamp(_controller.CurrentShellSettings.OrbGaugeThickness, 1.4, 4.0);

        if (_batteryPercent is not int pct)
        {
            BatteryArcPath.Data = BuildArcGeometry(startDeg: -72, sweepDeg: 144, radius: 13.5);
            BatteryArcPath.Stroke = new SolidColorBrush(ColorConversionHelper.WithOpacity(wp?.TextPrimary ?? p.PrimaryText, 0.25));
            return;
        }

        // Right semicircle arc (-72° to +72°, total 144°) scaled by battery %
        var sweep = Math.Clamp(pct / 100.0, 0.08, 1.0) * 144.0;
        BatteryArcPath.Data = BuildArcGeometry(startDeg: -72.0, sweepDeg: sweep, radius: 13.5);

        Color arcColor;
        if (pct <= 20 && !_isAcPower)
        {
            arcColor = Color.FromArgb(240, 239, 68, 68);
        }
        else if (_isAcPower)
        {
            arcColor = Color.FromArgb(225, 82, 201, 146);
        }
        else if (pct <= 30)
        {
            arcColor = Color.FromArgb(225, 226, 158, 99);
        }
        else if (wp is not null)
        {
            arcColor = ColorConversionHelper.WithOpacity(wp.TextPrimary, wp.IsLight ? 0.45 : 0.56);
        }
        else
        {
            arcColor = ColorConversionHelper.WithOpacity(p.IsLight ? p.PrimaryText : Microsoft.UI.Colors.White, p.IsLight ? 0.45 : 0.62);
        }

        BatteryArcPath.Stroke = new SolidColorBrush(arcColor);
    }

    private void UpdateSignalArcVisual(ResolvedShellPalette p, WindhawkOrbPalette? wp)
    {
        if (!_controller.CurrentShellSettings.RightOrbShowSignalArc)
        {
            SignalArcPath.Visibility = Visibility.Collapsed;
            return;
        }
        SignalArcPath.Visibility = Visibility.Visible;
        SignalArcPath.StrokeThickness = Math.Clamp(_controller.CurrentShellSettings.OrbGaugeThickness, 1.4, 4.0);

        // Left semicircle arc (+252° sweeping counter-clockwise / +108° sweeping clockwise up to +252° = 144°)
        if (!_network.IsConnected)
        {
            SignalArcPath.Data = BuildArcGeometry(startDeg: 162.0, sweepDeg: 36.0, radius: 13.5);
            SignalArcPath.Stroke = new SolidColorBrush(Color.FromArgb(235, 215, 25, 32));
            return;
        }

        var sweep = Math.Clamp(_network.SignalPercent / 100.0, 0.14, 1.0) * 144.0;
        // Start from bottom-left (252° - sweep) so rising strength climbs upward toward the top!
        SignalArcPath.Data = BuildArcGeometry(startDeg: 252.0 - sweep, sweepDeg: sweep, radius: 13.5);

        Color sigColor;
        if (_network.IsEthernet)
        {
            sigColor = wp is not null ? Color.FromArgb(220, wp.Accent.R, wp.Accent.G, wp.Accent.B) : Color.FromArgb(225, 56, 189, 248);
        }
        else if (_network.SignalPercent >= 70)
        {
            sigColor = wp is not null ? Color.FromArgb(220, wp.Accent.R, wp.Accent.G, wp.Accent.B) : Color.FromArgb(230, 56, 189, 248);
        }
        else if (_network.SignalPercent >= 40)
        {
            sigColor = Color.FromArgb(225, 226, 158, 99); // Fair Wi-Fi amber
        }
        else
        {
            sigColor = Color.FromArgb(240, 239, 68, 68); // Weak Wi-Fi red
        }

        SignalArcPath.Stroke = new SolidColorBrush(sigColor);
    }

    private void UpdateCenterModeVisual(ResolvedShellPalette p, bool isGlass, WindhawkOrbPalette? wp)
    {
        var mode = CurrentModeName();
        var fg = new SolidColorBrush(isGlass ? Microsoft.UI.Colors.White : (wp?.TextPrimary ?? p.PrimaryText));

        SlidersGlyphPanel.Visibility = mode == "Sliders" ? Visibility.Visible : Visibility.Collapsed;
        OrbModeGlyph.Visibility = mode is "Wifi" or "Volume" or "Focus" ? Visibility.Visible : Visibility.Collapsed;
        OrbModeText.Visibility = mode == "Battery" ? Visibility.Visible : Visibility.Collapsed;

        switch (mode)
        {
            case "Wifi":
                OrbModeGlyph.Glyph = !_network.IsConnected
                    ? "\uE871" // Wifi error / offline
                    : _network.IsEthernet
                        ? "\uE839" // Ethernet
                        : _network.SignalPercent >= 75 ? "\uE701"
                        : _network.SignalPercent >= 50 ? "\uE874"
                        : _network.SignalPercent >= 25 ? "\uE873"
                        : "\uE872";
                OrbModeGlyph.Foreground = !_network.IsConnected
                    ? new SolidColorBrush(Color.FromArgb(255, 239, 68, 68))
                    : _network.SignalPercent < 40 && _network.IsWifi
                        ? new SolidColorBrush(Color.FromArgb(255, 245, 158, 11))
                        : fg;
                break;

            case "Volume":
                var v = _volumePercent ?? 0;
                OrbModeGlyph.Glyph = v == 0 ? "\uE74F" : v < 35 ? "\uE993" : v < 70 ? "\uE994" : "\uE767";
                OrbModeGlyph.Foreground = v == 0 ? new SolidColorBrush(Color.FromArgb(255, 245, 158, 11)) : fg;
                break;

            case "Battery":
                OrbModeText.Text = _batteryPercent is int pct ? $"{pct}" : "AC";
                OrbModeText.Foreground = _isAcPower
                    ? new SolidColorBrush(Color.FromArgb(255, 48, 209, 88))
                    : (_batteryPercent is int low && low <= 20 ? new SolidColorBrush(Color.FromArgb(255, 239, 68, 68)) : fg);
                break;

            case "Focus":
                var focusOn = _islandService.FocusEngine.IsActive;
                var micOn = _islandService.PrivacyMonitor.Current.IsMicrophoneActive || _islandService.PrivacyMonitor.Current.IsCameraActive;
                OrbModeGlyph.Glyph = micOn ? "\uE720" : "\uE708";
                OrbModeGlyph.Foreground = micOn
                    ? new SolidColorBrush(Color.FromArgb(255, 255, 159, 10))
                    : focusOn ? new SolidColorBrush(Color.FromArgb(255, 167, 139, 250)) : fg;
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

    private void OnNetworkStatusChanged(object? sender)
    {
        if (_allowClose) return;
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_allowClose) return;
            UpdateClockAndStatus();
        });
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
        UpdateClockAndStatus();
        IslandMotionHelper.AnimateSpringScale(BarCapsule, new Vector3(1.10f, 1.10f, 1f), _islandService.GetEffectiveConfig().ExpansionSpeed, damping: 0.62f, periodMs: 42);
    }

    private void OnActivitiesChanged(object? sender, EventArgs e)
    {
        if (_allowClose) return;
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_allowClose) return;
            UpdateClockAndStatus();
        });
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
        if (!_isRightClick)
        {
            _controller.TogglePopup(ParsePopupKind(_controller.CurrentShellSettings.RightOrbClickAction, ShellPopupKind.Overview), this);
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
        _controller.TogglePopup(ParsePopupKind(_controller.CurrentShellSettings.RightOrbRightClickAction, ShellPopupKind.Notifications), this);
    }

    private static ShellPopupKind ParsePopupKind(string? name, ShellPopupKind fallback) => name switch
    {
        "Overview" => ShellPopupKind.Overview,
        "Notifications" => ShellPopupKind.Notifications,
        "Volume" => ShellPopupKind.Volume,
        "Wifi" => ShellPopupKind.Wifi,
        "Battery" => ShellPopupKind.Battery,
        "Calendar" => ShellPopupKind.Calendar,
        _ => fallback
    };

    private void OnClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (!_allowClose)
        {
            args.Cancel = true;
            HideBar();
        }
    }
}
