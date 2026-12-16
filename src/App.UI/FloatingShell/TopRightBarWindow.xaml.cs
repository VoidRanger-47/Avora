using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Graphics;
using WinPersonalization.App.Helpers;
using WinPersonalization.App.Services;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;
using WinPersonalization.Platform.Windowing;
using WinRT.Interop;

namespace WinPersonalization.App.FloatingShell;

public sealed partial class TopRightBarWindow : Window
{
    private readonly DesktopShellController _controller;
    private readonly IThemeEngine _themeEngine;
    private readonly DynamicIslandService _islandService;
    private readonly IntPtr _hwnd;
    private readonly DispatcherQueueTimer _clockTimer;
    private bool _allowClose;
    private bool _isShowing;

    public TopRightBarWindow(DesktopShellController controller, IThemeEngine themeEngine, DynamicIslandService islandService)
    {
        _controller = controller;
        _themeEngine = themeEngine;
        _islandService = islandService;

        InitializeComponent();

        _hwnd = WindowNative.GetWindowHandle(this);
        WindowChromeUtility.ConfigureFloatingToolWindow(AppWindow, _hwnd, isAlwaysOnTop: true);

        _clockTimer = DispatcherQueue.CreateTimer();
        _clockTimer.Interval = TimeSpan.FromSeconds(20);
        _clockTimer.Tick += (_, _) => UpdateClockAndStatus();

        RootGrid.Loaded += (_, _) =>
        {
            IslandMotionHelper.AttachTactilePopToAllButtons(RootGrid, () => _islandService.GetEffectiveConfig().ExpansionSpeed);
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
        ApplyTheme(_themeEngine.ActiveTheme);
        UpdateClockAndStatus();
        PositionWindow();
        AppWindow.Show(false);
        _clockTimer.Start();
        IslandMotionHelper.AnimatePopIn(BarCapsule, _islandService.GetEffectiveConfig().ExpansionSpeed, startScale: 0.88f, offsetY: -6f, centerTop: true);
    }

    public void HideBar()
    {
        _isShowing = false;
        _clockTimer.Stop();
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

        ThemeToggleIcon.Glyph = p.IsLight ? "\uE708" : "\uE706"; // Moon in light mode, Sun in dark mode

        foreach (var btn in new[] { ThemeToggleBtn, BtBtn, WifiBtn, BatteryBtn, VolumeBtn, NotifyBtn, OverviewBtn })
        {
            btn.Foreground = p.SecondaryBrush;
            btn.Background = p.PillIdleBrush;
        }

        BatteryGlyph.Foreground = p.ReadableAccentBrush;
        BatteryLabel.Foreground = p.PrimaryBrush;

        ClockBtn.Background = p.AccentBrush;
        ClockGlyph.Foreground = p.AccentFgBrush;
        ClockLabel.Foreground = p.AccentFgBrush;
    }

    public RectInt32 GetWindowBounds() => new(
        AppWindow.Position.X,
        AppWindow.Position.Y,
        AppWindow.Size.Width,
        AppWindow.Size.Height);

    public void PositionWindow()
    {
        BarCapsule.Measure(new Windows.Foundation.Size(900, 60));
        var widthDip = Math.Max(280, Math.Ceiling(BarCapsule.DesiredSize.Width));
        var scale = WindowChromeUtility.GetScaleForWindow(_hwnd, RootGrid.XamlRoot);
        var pxWidth = (int)Math.Round(widthDip * scale);
        var pxHeight = (int)Math.Round(34 * scale);
        var areas = WindowChromeUtility.GetOrderedDisplayAreas();
        var work = areas.Count > 0 ? areas[0].WorkArea : DisplayArea.Primary.WorkArea;
        var gapPx = (int)Math.Round(10 * scale);
        var fallbackCenter = work.X + (work.Width / 2);
        var fallbackHalfIsland = (int)Math.Round(90 * scale);
        var islandRight = _controller.TryGetIslandBoundsPx(out _, out var rightPx, out var topPx, out _)
            ? rightPx
            : fallbackCenter + fallbackHalfIsland;
        var x = Math.Min(work.X + work.Width - pxWidth - (int)Math.Round(8 * scale), islandRight + gapPx);
        var y = _controller.TryGetIslandBoundsPx(out _, out _, out topPx, out _)
            ? Math.Max(work.Y + (int)Math.Round(6 * scale), topPx)
            : work.Y + (int)Math.Round(8 * scale);
        AppWindow.MoveAndResize(new RectInt32(x, y, pxWidth, pxHeight));
    }

    public void RefreshClockFormat() => UpdateClockAndStatus();

    private void UpdateClockAndStatus()
    {
        var nextClock = _controller.FormatClockText(DateTime.Now);
        var changed = !string.Equals(ClockLabel.Text, nextClock, StringComparison.Ordinal);
        ClockLabel.Text = nextClock;
        var (pct, isAc) = WindowsSystemShellActions.ReadQuickBatteryStatus();
        BatteryLabel.Text = pct is int p ? $"{p}%" : "AC";
        BatteryGlyph.Glyph = isAc ? "\uE83E" : "\uE83F";
        NotifyUnreadDot.Visibility = _islandService.ActivityEngine.ActiveActivities.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (changed && _isShowing) PositionWindow();
    }

    private void OnActivitiesChanged(object? sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(() =>
        {
            NotifyUnreadDot.Visibility = _islandService.ActivityEngine.ActiveActivities.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        });

    private async void ThemeToggleBtn_Click(object sender, RoutedEventArgs e) => await _controller.ToggleLightDarkThemeAsync();
    private void BtBtn_Click(object sender, RoutedEventArgs e) => _controller.TogglePopup(ShellPopupKind.Bluetooth, this);
    private void WifiBtn_Click(object sender, RoutedEventArgs e) => _controller.TogglePopup(ShellPopupKind.Wifi, this);
    private void BatteryBtn_Click(object sender, RoutedEventArgs e) => _controller.TogglePopup(ShellPopupKind.Battery, this);
    private void VolumeBtn_Click(object sender, RoutedEventArgs e) => _controller.TogglePopup(ShellPopupKind.Volume, this);
    private void ClockBtn_Click(object sender, RoutedEventArgs e) => _controller.TogglePopup(ShellPopupKind.Calendar, this);
    private void NotifyBtn_Click(object sender, RoutedEventArgs e) => _controller.TogglePopup(ShellPopupKind.Notifications, this);
    private void OverviewBtn_Click(object sender, RoutedEventArgs e) => _controller.TogglePopup(ShellPopupKind.Overview, this);

    private void OnClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (!_allowClose)
        {
            args.Cancel = true;
            HideBar();
        }
    }
}
