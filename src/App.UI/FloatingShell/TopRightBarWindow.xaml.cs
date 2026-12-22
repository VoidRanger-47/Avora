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
    private const double WindowWidthDip = 44;
    private const double WindowHeightDip = 40;
    private const double OrbSizeDip = 32;
    private const double PadXDip = (WindowWidthDip - OrbSizeDip) / 2.0;
    private const double PadYDip = (WindowHeightDip - OrbSizeDip) / 2.0;

    private readonly DesktopShellController _controller;
    private readonly IThemeEngine _themeEngine;
    private readonly DynamicIslandService _islandService;
    private readonly IntPtr _hwnd;
    private readonly DispatcherQueueTimer _clockTimer;
    private readonly LiquidGlassPhysicsRenderer _liquidRenderer = new();
    private bool _isLiquidActive;
    private bool _allowClose;
    private bool _isShowing;
    private bool _isHovered;
    private bool _isPressed;
    private bool _isRightClick;
    private int? _batteryPercent;
    private bool _isAcPower;

    public TopRightBarWindow(DesktopShellController controller, IThemeEngine themeEngine, DynamicIslandService islandService)
    {
        _controller = controller;
        _themeEngine = themeEngine;
        _islandService = islandService;

        InitializeComponent();

        _hwnd = WindowNative.GetWindowHandle(this);
        WindowChromeUtility.ConfigureFloatingToolWindow(AppWindow, _hwnd, isAlwaysOnTop: true);

        _clockTimer = DispatcherQueue.CreateTimer();
        _clockTimer.Interval = TimeSpan.FromSeconds(15);
        _clockTimer.Tick += (_, _) => UpdateClockAndStatus();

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
        AppWindow.Closing += OnClosing;
    }

    public void ShowBar()
    {
        _isShowing = true;
        UpdateClockAndStatus();
        ApplyTheme(_themeEngine.ActiveTheme);
        PositionWindow();

        var speed = _islandService.GetEffectiveConfig().ExpansionSpeed;
        IslandMotionHelper.PrepareMacWindowOpen(BarCapsule, speed, OrbSizeDip, OrbSizeDip, OrbSizeDip / 2.0, OrbSizeDip / 2.0, startScale: 0.78f);
        AppWindow.Show(false);
        _clockTimer.Start();
        IslandMotionHelper.AnimateMacWindowOpen(BarCapsule, speed, fromTop: true, knownWidth: OrbSizeDip, knownHeight: OrbSizeDip, originX: OrbSizeDip / 2.0, originY: OrbSizeDip / 2.0);
    }

    public void HideBar()
    {
        _isShowing = false;
        _clockTimer.Stop();
        AppWindow.Hide();
    }

    public void AllowShutdownClose()
    {
        _allowClose = true;
        _isShowing = false;
        _clockTimer.Stop();
        _islandService.ActivityEngine.ActivitiesChanged -= OnActivitiesChanged;
    }

    public void ApplyTheme(ThemeManifest? theme)
    {
        var p = ShellThemePalette.Resolve(theme);
        RootGrid.RequestedTheme = p.Theme;
        ShellThemePalette.ApplyDropletOrbAppearance(BarCapsule, InnerLensRing, HoverGlow, NotifyUnreadDot, theme, _isHovered);

        var trackColor = ColorConversionHelper.WithOpacity(p.PrimaryText, p.IsLight ? 0.35 : 0.45);
        SliderTrackTop.Background = new SolidColorBrush(trackColor);
        SliderTrackBottom.Background = new SolidColorBrush(trackColor);
        SliderKnobTop.Fill = _isHovered ? p.AccentBrush : p.PrimaryBrush;
        SliderKnobBottom.Fill = p.PrimaryBrush;

        UpdateBatteryArcVisual(p);

        var isGlass = p.StylePreset == ShellStylePreset.Glass
                      || _islandService.GetEffectiveConfig().VisualStyle == IslandVisualStyle.GlassCapsule;
        _isLiquidActive = isGlass;
        FloatingWindowHelper.EnsureScreenshotVisibleTransparency(_hwnd);

        if (isGlass)
        {
            BarCapsule.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
            BarCapsule.BorderThickness = new Thickness(0);
            InnerLensRing.Visibility = Visibility.Collapsed;
            LiquidLensImage.Visibility = Visibility.Visible;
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
            refractionStrength: 1.45f, blurRadius: 3);
        if (ok && _liquidRenderer.Bitmap is { } bmp && !ReferenceEquals(LiquidLensImage.Source, bmp))
        {
            LiquidLensImage.Source = bmp;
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
        AppWindow.MoveAndResize(new RectInt32(x, y, winW, winH));
    }

    public void RefreshClockFormat() => UpdateClockAndStatus();

    private void UpdateClockAndStatus()
    {
        var nextClock = _controller.FormatClockText(DateTime.Now);
        (_batteryPercent, _isAcPower) = WindowsSystemShellActions.ReadQuickBatteryStatus();
        var activeCount = _islandService.ActivityEngine.ActiveActivities.Count;
        var batText = _batteryPercent is int pct ? $"{pct}%" : "AC";
        var activeSuffix = activeCount > 0 ? $" • {activeCount} active" : string.Empty;
        ToolTipService.SetToolTip(BarCapsule, $"{nextClock} • {batText}{(_isAcPower ? " (Charging)" : string.Empty)}{activeSuffix} — Control Center (Right-click: Notifications)");
        NotifyUnreadDot.Visibility = activeCount > 0 ? Visibility.Visible : Visibility.Collapsed;
        UpdateBatteryArcVisual(ShellThemePalette.Resolve(_themeEngine.ActiveTheme));
    }

    private void UpdateBatteryArcVisual(ResolvedShellPalette p)
    {
        if (_batteryPercent is not int pct)
        {
            BatteryArcPath.Data = null;
            return;
        }

        var fraction = Math.Clamp(pct / 100.0, 0.03, 0.999);
        const double center = 15.0;
        const double radius = 13.0;
        var startRad = -Math.PI / 2.0;
        var endRad = startRad + (fraction * Math.PI * 2.0);

        var startPt = new Point(center + (radius * Math.Cos(startRad)), center + (radius * Math.Sin(startRad)));
        var endPt = new Point(center + (radius * Math.Cos(endRad)), center + (radius * Math.Sin(endRad)));

        var figure = new PathFigure { StartPoint = startPt, IsClosed = false };
        figure.Segments.Add(new ArcSegment
        {
            Point = endPt,
            Size = new Size(radius, radius),
            IsLargeArc = fraction > 0.5,
            SweepDirection = SweepDirection.Clockwise
        });

        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        BatteryArcPath.Data = geometry;

        Color arcColor;
        if (pct <= 20 && !_isAcPower)
        {
            arcColor = Color.FromArgb(235, 215, 25, 32);
        }
        else if (_isAcPower)
        {
            arcColor = Color.FromArgb(210, 48, 209, 88);
        }
        else
        {
            arcColor = ColorConversionHelper.WithOpacity(p.PrimaryText, p.IsLight ? 0.30 : 0.38);
        }

        BatteryArcPath.Stroke = new SolidColorBrush(arcColor);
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
            _controller.TogglePopup(ShellPopupKind.Overview, this);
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
        _controller.TogglePopup(ShellPopupKind.Notifications, this);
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
