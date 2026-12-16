using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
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
    private readonly DesktopShellController _controller;
    private readonly IThemeEngine _themeEngine;
    private readonly DynamicIslandService _islandService;
    private readonly IntPtr _hwnd;
    private int _activeWorkspace = 1;
    private bool _allowClose;
    private bool _isShowing;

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
            IslandMotionHelper.AttachTactilePopToAllButtons(RootGrid, () => _islandService.GetEffectiveConfig().ExpansionSpeed);
            if (_isShowing)
            {
                ApplyTheme(_themeEngine.ActiveTheme);
                PositionWindow();
            }
        };

        _islandService.TimerEngine.StateChanged += OnTimerChanged;
        AppWindow.Closing += OnClosing;
    }

    public void ShowBar()
    {
        _isShowing = true;
        ApplyTheme(_themeEngine.ActiveTheme);
        PositionWindow();
        AppWindow.Show(false);
        IslandMotionHelper.AnimatePopIn(BarCapsule, _islandService.GetEffectiveConfig().ExpansionSpeed, startScale: 0.88f, offsetY: -6f, centerTop: true);
    }

    public void HideBar()
    {
        _isShowing = false;
        AppWindow.Hide();
    }

    public void AllowShutdownClose() => _allowClose = true;

    public void ApplyTheme(ThemeManifest? theme)
    {
        var p = ShellThemePalette.Resolve(theme);
        RootGrid.RequestedTheme = p.Theme;

        BarCapsule.Background = p.SurfaceBrush;
        BarCapsule.BorderBrush = p.BorderBrush;
        BarCapsule.BorderThickness = new Thickness(p.OuterBorderThickness);
        BarCapsule.CornerRadius = new CornerRadius(Math.Clamp(p.CapsuleRadius, 10, 18));
        DividerBar1.Background = p.BorderBrush;
        DividerBar2.Background = p.BorderBrush;

        var secBrush = p.SecondaryBrush;
        var idleBg = p.PillIdleBrush;
        foreach (var btn in new[] { PowerBtn, AppsBtn, ClipboardBtn })
        {
            btn.Foreground = secBrush;
            btn.Background = idleBg;
        }

        UpdateWorkspaceButtonStyles(p);

        TasksBtn.Background = p.AccentBrush;
        TasksBtnIcon.Foreground = p.AccentFgBrush;
        TasksBtnLabel.Foreground = p.AccentFgBrush;
    }

    private void UpdateWorkspaceButtonStyles(ResolvedShellPalette p)
    {
        var buttons = new[] { (1, WsBtn1), (2, WsBtn2), (3, WsBtn3) };
        foreach (var (idx, btn) in buttons)
        {
            var isSel = idx == _activeWorkspace;
            btn.Background = isSel ? p.AccentBrush : p.PillIdleBrush;
            btn.Foreground = isSel ? p.AccentFgBrush : p.SecondaryBrush;
        }
    }

    public RectInt32 GetWindowBounds() => new(
        AppWindow.Position.X,
        AppWindow.Position.Y,
        AppWindow.Size.Width,
        AppWindow.Size.Height);

    public void PositionWindow()
    {
        BarCapsule.Measure(new Windows.Foundation.Size(900, 60));
        var widthDip = Math.Max(216, Math.Ceiling(BarCapsule.DesiredSize.Width));
        var scale = WindowChromeUtility.GetScaleForWindow(_hwnd, RootGrid.XamlRoot);
        var pxWidth = (int)Math.Round(widthDip * scale);
        var pxHeight = (int)Math.Round(34 * scale);
        var areas = WindowChromeUtility.GetOrderedDisplayAreas();
        var work = areas.Count > 0 ? areas[0].WorkArea : DisplayArea.Primary.WorkArea;
        var gapPx = (int)Math.Round(10 * scale);
        var fallbackCenter = work.X + (work.Width / 2);
        var fallbackHalfIsland = (int)Math.Round(90 * scale);
        var islandLeft = _controller.TryGetIslandBoundsPx(out var leftPx, out _, out var topPx, out _)
            ? leftPx
            : fallbackCenter - fallbackHalfIsland;
        var x = Math.Max(work.X + (int)Math.Round(8 * scale), islandLeft - pxWidth - gapPx);
        var y = _controller.TryGetIslandBoundsPx(out _, out _, out topPx, out _)
            ? Math.Max(work.Y + (int)Math.Round(6 * scale), topPx)
            : work.Y + (int)Math.Round(8 * scale);
        AppWindow.MoveAndResize(new RectInt32(x, y, pxWidth, pxHeight));
    }

    private void OnTimerChanged(object? sender, EventArgs e)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            var nextText = _islandService.TimerEngine.IsRunning
                ? TimerStopwatchEngine.FormatDuration(_islandService.TimerEngine.CurrentDisplayTime)
                : "Tasks";
            if (!string.Equals(TasksBtnLabel.Text, nextText, StringComparison.Ordinal))
            {
                TasksBtnLabel.Text = nextText;
                if (_isShowing) PositionWindow();
            }
        });
    }

    private void PowerBtn_Click(object sender, RoutedEventArgs e) => _controller.TogglePopup(ShellPopupKind.Power, this);
    private void AppsBtn_Click(object sender, RoutedEventArgs e) => _controller.TogglePopup(ShellPopupKind.Apps, this);
    private void ClipboardBtn_Click(object sender, RoutedEventArgs e) => _controller.TogglePopup(ShellPopupKind.Clipboard, this);
    private void TasksBtn_Click(object sender, RoutedEventArgs e) => _controller.TogglePopup(ShellPopupKind.TasksTimer, this);

    private void WsBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tagStr } && int.TryParse(tagStr, out var target))
        {
            var delta = target - _activeWorkspace;
            _activeWorkspace = target;
            ApplyTheme(_themeEngine.ActiveTheme);
            if (delta != 0)
            {
                Task.Run(() => WindowsSystemShellActions.SwitchVirtualDesktop(delta));
            }
            _controller.ShowBriefDesktopToast($"Desktop {target}");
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
