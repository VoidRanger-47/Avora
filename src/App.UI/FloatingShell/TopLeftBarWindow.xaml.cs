using System.Numerics;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Graphics;
using WinPersonalization.App.Helpers;
using WinPersonalization.App.Services;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;
using WinPersonalization.DynamicIsland;
using WinPersonalization.Platform.Windowing;
using WinRT.Interop;

namespace WinPersonalization.App.FloatingShell;

public sealed partial class TopLeftBarWindow : Window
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

        _hwnd = WindowNative.GetWindowHandle(this);
        WindowChromeUtility.ConfigureFloatingToolWindow(AppWindow, _hwnd, isAlwaysOnTop: true);

        RootGrid.Loaded += (_, _) =>
        {
            if (_isShowing)
            {
                ApplyTheme(_themeEngine.ActiveTheme);
                PositionWindow();
            }
        };

        _islandService.TimerEngine.StateChanged += OnStatusChanged;
        _islandService.ActivityEngine.ActivitiesChanged += OnStatusChanged;
        AppWindow.Closing += OnClosing;
    }

    public void ShowBar()
    {
        _isShowing = true;
        ApplyTheme(_themeEngine.ActiveTheme);
        UpdateStatusVisuals();
        PositionWindow();

        var speed = _islandService.GetEffectiveConfig().ExpansionSpeed;
        IslandMotionHelper.PrepareMacWindowOpen(BarCapsule, speed, OrbSizeDip, OrbSizeDip, OrbSizeDip / 2.0, OrbSizeDip / 2.0, startScale: 0.78f);
        AppWindow.Show(false);
        IslandMotionHelper.AnimateMacWindowOpen(BarCapsule, speed, fromTop: true, knownWidth: OrbSizeDip, knownHeight: OrbSizeDip, originX: OrbSizeDip / 2.0, originY: OrbSizeDip / 2.0);
    }

    public void HideBar()
    {
        _isShowing = false;
        AppWindow.Hide();
    }

    public void AllowShutdownClose()
    {
        _allowClose = true;
        _isShowing = false;
        _islandService.TimerEngine.StateChanged -= OnStatusChanged;
        _islandService.ActivityEngine.ActivitiesChanged -= OnStatusChanged;
    }

    public void ApplyTheme(ThemeManifest? theme)
    {
        var p = ShellThemePalette.Resolve(theme);
        RootGrid.RequestedTheme = p.Theme;
        ShellThemePalette.ApplyDropletOrbAppearance(BarCapsule, InnerLensRing, HoverGlow, null, theme, _isHovered);

        var isLive = _islandService.TimerEngine.IsRunning || _islandService.FocusEngine.IsActive;
        DotTL.Fill = p.PrimaryBrush;
        DotBL.Fill = p.PrimaryBrush;
        DotBR.Fill = p.PrimaryBrush;
        DotTR.Fill = (_isHovered || isLive) ? p.AccentBrush : p.PrimaryBrush;
        StatusRing.Stroke = p.AccentBrush;

        var scale = WindowChromeUtility.GetScaleForWindow(_hwnd, RootGrid.XamlRoot);
        var padX = (int)Math.Round(PadXDip * scale);
        var padY = (int)Math.Round(PadYDip * scale);
        var orbPx = (int)Math.Round(OrbSizeDip * scale);
        var isGlass = p.StylePreset == ShellStylePreset.Glass;
        FloatingWindowHelper.SetRoundedAcrylicBlur(
            _hwnd, isGlass, padX, padY, padX + orbPx, padY + orbPx, orbPx / 2,
            ShellThemePalette.GetLiquidAcrylicTintAbgr(p.IsLight));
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
        var hasBounds = _controller.TryGetIslandBoundsPx(out var islandLeft, out _, out var islandTop, out _, out var compactH);
        var visibleLeft = hasBounds ? islandLeft : (work.X + (work.Width / 2) - (int)Math.Round(89 * scale));
        var visibleY = hasBounds ? islandTop + ((compactH - orbPx) / 2) : work.Y + (int)Math.Round(4 * scale);

        var x = Math.Max(work.X + (int)Math.Round(4 * scale) - padX, visibleLeft - gapPx - orbPx - padX);
        var y = Math.Max(work.Y - padY, visibleY - padY);
        AppWindow.MoveAndResize(new RectInt32(x, y, winW, winH));
    }

    private void OnStatusChanged(object? sender, EventArgs e)
    {
        if (_allowClose) return;
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_allowClose) return;
            UpdateStatusVisuals();
            ApplyTheme(_themeEngine.ActiveTheme);
        });
    }

    private void UpdateStatusVisuals()
    {
        var timerRunning = _islandService.TimerEngine.IsRunning;
        var focusOn = _islandService.FocusEngine.IsActive;
        StatusRing.Visibility = (timerRunning || focusOn) ? Visibility.Visible : Visibility.Collapsed;

        string tip = "Apps & Launcher (Right-click: Tasks & Timer)";
        if (timerRunning)
        {
            tip = $"Timer {TimerStopwatchEngine.FormatDuration(_islandService.TimerEngine.CurrentDisplayTime)} • {tip}";
        }
        else if (focusOn)
        {
            tip = $"Focus On • {tip}";
        }

        ToolTipService.SetToolTip(BarCapsule, tip);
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
            _controller.TogglePopup(ShellPopupKind.Apps, this);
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
        _controller.TogglePopup(ShellPopupKind.TasksTimer, this);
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
