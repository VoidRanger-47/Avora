using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Graphics;
using WinPersonalization.App.Helpers;
using WinPersonalization.App.Services;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Platform.Windowing;
using WinRT.Interop;

namespace WinPersonalization.App.FloatingShell;

public sealed partial class DesktopToastWindow : Window
{
    private readonly IThemeEngine _themeEngine;
    private readonly DynamicIslandService _islandService;
    private readonly IntPtr _hwnd;
    private readonly DispatcherQueueTimer _hideTimer;
    private bool _allowClose;

    public DesktopToastWindow(IThemeEngine themeEngine, DynamicIslandService islandService)
    {
        _themeEngine = themeEngine;
        _islandService = islandService;

        InitializeComponent();

        _hwnd = WindowNative.GetWindowHandle(this);
        WindowChromeUtility.ConfigureFloatingToolWindow(AppWindow, _hwnd, isAlwaysOnTop: true);

        _hideTimer = DispatcherQueue.CreateTimer();
        _hideTimer.Interval = TimeSpan.FromMilliseconds(1400);
        _hideTimer.IsRepeating = false;
        _hideTimer.Tick += (_, _) => AppWindow.Hide();

        AppWindow.Closing += (_, args) =>
        {
            if (!_allowClose)
            {
                args.Cancel = true;
                AppWindow.Hide();
            }
        };
    }

    public void AllowShutdownClose() => _allowClose = true;

    public void ShowToast(string message)
    {
        var p = ShellThemePalette.Resolve(_themeEngine.ActiveTheme);
        RootGrid.RequestedTheme = p.Theme;
        ToastCapsule.Background = p.SurfaceBrush;
        ToastCapsule.BorderBrush = p.BorderBrush;
        ToastCapsule.BorderThickness = new Thickness(p.OuterBorderThickness);
        ToastCapsule.CornerRadius = new CornerRadius(Math.Clamp(p.CapsuleRadius - 3, 10, 16));
        ToastText.Foreground = p.PrimaryBrush;
        ToastText.Text = message;

        var scale = WindowChromeUtility.GetScaleForWindow(_hwnd, RootGrid.XamlRoot);
        var dipW = Math.Clamp(56 + ((message?.Length ?? 0) * 7.4), 136, 360);
        var pxW = (int)Math.Round(dipW * scale);
        var pxH = (int)Math.Round(34 * scale);
        var dockShowing = App.Services.ResolvePhaseService<FloatingDock.AppDockWindow>() is { IsShowing: true };
        var bottomDip = dockShowing ? 84 : 24;
        var areas = WindowChromeUtility.GetOrderedDisplayAreas();
        var work = areas.Count > 0 ? areas[0].WorkArea : DisplayArea.Primary.WorkArea;
        var x = work.X + (work.Width - pxW) / 2;
        var y = work.Y + work.Height - pxH - (int)Math.Round(bottomDip * scale);

        AppWindow.MoveAndResize(new RectInt32(x, y, pxW, pxH));
        AppWindow.Show(false);
        IslandMotionHelper.AnimatePopIn(ToastCapsule, _islandService.GetEffectiveConfig().ExpansionSpeed, startScale: 0.85f, offsetY: 10f);

        _hideTimer.Stop();
        _hideTimer.Start();
    }
}
