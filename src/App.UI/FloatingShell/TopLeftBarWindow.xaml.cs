using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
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
    private readonly DesktopShellController _controller;
    private readonly IThemeEngine _themeEngine;
    private readonly DynamicIslandService _islandService;
    private readonly IntPtr _hwnd;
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

        AppWindow.Closing += OnClosing;
    }

    public void ShowBar()
    {
        _isShowing = true;
        ApplyTheme(_themeEngine.ActiveTheme);
        PositionWindow();
        AppWindow.Show(false);
        IslandMotionHelper.AnimatePopIn(BarCapsule, _islandService.GetEffectiveConfig().ExpansionSpeed, startScale: 0.72f, offsetY: -4f, centerTop: true);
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
        ShellThemePalette.ApplyDropletOrbAppearance(BarCapsule, OrbGlyph, null, theme);
    }

    public RectInt32 GetWindowBounds() => new(
        AppWindow.Position.X,
        AppWindow.Position.Y,
        AppWindow.Size.Width,
        AppWindow.Size.Height);

    public void PositionWindow()
    {
        var scale = WindowChromeUtility.GetScaleForWindow(_hwnd, RootGrid.XamlRoot);
        var pxSize = (int)Math.Round(30 * scale);
        var areas = WindowChromeUtility.GetOrderedDisplayAreas();
        var work = areas.Count > 0 ? areas[0].WorkArea : DisplayArea.Primary.WorkArea;
        var gapPx = (int)Math.Round(10 * scale);
        var fallbackCenter = work.X + (work.Width / 2);
        var fallbackHalfIsland = (int)Math.Round(89 * scale);
        var hasBounds = _controller.TryGetIslandBoundsPx(out var leftPx, out _, out var topPx, out _);
        var islandLeft = hasBounds ? leftPx : fallbackCenter - fallbackHalfIsland;
        var x = Math.Max(work.X + (int)Math.Round(8 * scale), islandLeft - pxSize - gapPx);
        var y = hasBounds ? topPx : work.Y;
        AppWindow.MoveAndResize(new RectInt32(x, y, pxSize, pxSize));
    }

    private void AppsBtn_Click(object sender, RoutedEventArgs e) => _controller.TogglePopup(ShellPopupKind.Apps, this);
    private void Orb_RightTapped(object sender, RightTappedRoutedEventArgs e) => _controller.TogglePopup(ShellPopupKind.TasksTimer, this);

    private void OnClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (!_allowClose)
        {
            args.Cancel = true;
            HideBar();
        }
    }
}
