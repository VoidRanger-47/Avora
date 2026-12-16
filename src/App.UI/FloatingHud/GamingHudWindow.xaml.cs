using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using Windows.UI;
using WinPersonalization.App.Helpers;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;
using WinPersonalization.Ecosystem;
using WinPersonalization.Platform.Windowing;
using WinRT.Interop;

namespace WinPersonalization.App.FloatingHud;

public sealed partial class GamingHudWindow : Window, IDisposable
{
    private readonly ISharedSystemMonitorService _sharedMonitor;
    private readonly GameDetectionService _gameDetection;
    private readonly IThemeEngine? _themeEngine;
    private readonly IntPtr _hwnd;

    private IDisposable? _telemetryLease;
    private bool _isShowing;
    private bool _allowClose;
    private bool _isDisposed;
    private bool _hasCustomPosition;

    private bool _isDragging;
    private POINT _dragStartCursor;
    private PointInt32 _dragStartWindowPos;

    public GamingHudWindow(
        ISharedSystemMonitorService sharedMonitor,
        GameDetectionService gameDetection,
        IThemeEngine? themeEngine = null)
    {
        ArgumentNullException.ThrowIfNull(sharedMonitor);
        ArgumentNullException.ThrowIfNull(gameDetection);

        _sharedMonitor = sharedMonitor;
        _gameDetection = gameDetection;
        _themeEngine = themeEngine;

        InitializeComponent();

        _hwnd = WindowNative.GetWindowHandle(this);
        ConfigureBorderlessTransparentWindow();

        _gameDetection.ActiveGameChanged += OnActiveGameChanged;
        if (_themeEngine is not null)
        {
            _themeEngine.ActiveThemeChanged += OnActiveThemeChanged;
        }

        AppWindow.Closing += OnAppWindowClosing;
    }

    public bool IsShowing => _isShowing;

    public void ShowHud()
    {
        if (_isDisposed)
        {
            return;
        }

        if (!_isShowing)
        {
            _isShowing = true;
            _sharedMonitor.SnapshotUpdated += OnSnapshotUpdated;
            _telemetryLease ??= _sharedMonitor.AcquireSubscription();
        }

        ApplyThemeColors();
        UpdateHudVisuals(_sharedMonitor.LatestSnapshot);
        if (!_hasCustomPosition)
        {
            PositionTopLeft();
        }

        AppWindow.Show(false);
    }

    public void HideHud()
    {
        if (_isDisposed)
        {
            return;
        }

        _isShowing = false;
        _sharedMonitor.SnapshotUpdated -= OnSnapshotUpdated;
        _telemetryLease?.Dispose();
        _telemetryLease = null;
        AppWindow.Hide();
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _isShowing = false;
        _sharedMonitor.SnapshotUpdated -= OnSnapshotUpdated;
        _telemetryLease?.Dispose();
        _telemetryLease = null;

        _gameDetection.ActiveGameChanged -= OnActiveGameChanged;
        if (_themeEngine is not null)
        {
            _themeEngine.ActiveThemeChanged -= OnActiveThemeChanged;
        }

        _allowClose = true;
        try
        {
            Close();
        }
        catch
        {
            // Ignore close errors if window was never shown or already torn down.
        }
    }

    private void ConfigureBorderlessTransparentWindow() =>
        WindowChromeUtility.ConfigureFloatingToolWindow(AppWindow, _hwnd, isAlwaysOnTop: true);

    private void PositionTopLeft()
    {
        var scale = WindowChromeUtility.GetScaleForWindow(_hwnd, RootGrid.XamlRoot);
        var widthPx = Math.Clamp((int)Math.Round(420 * scale), 300, 620);
        var heightPx = Math.Clamp((int)Math.Round(96 * scale), 78, 160);

        RectInt32 work;
        try
        {
            work = DisplayArea.Primary.WorkArea;
        }
        catch
        {
            work = new RectInt32(0, 0, 1920, 1080);
        }

        var x = work.X + (int)Math.Round(18 * scale);
        var y = work.Y + (int)Math.Round(18 * scale);
        AppWindow.MoveAndResize(new RectInt32(x, y, widthPx, heightPx));
    }

    private void ApplyThemeColors()
    {
        var theme = _themeEngine?.ActiveTheme;
        var bg = ColorConversionHelper.ParseHexColor(theme?.Colors.Surface, Color.FromArgb(255, 9, 37, 28));
        var isLight = ColorConversionHelper.IsLightColor(bg);
        RootGrid.RequestedTheme = isLight ? ElementTheme.Light : ElementTheme.Dark;

        var border = ColorConversionHelper.ParseHexColor(
            theme?.WindowAppearance.BorderColor,
            isLight ? Color.FromArgb(255, 165, 87, 4) : Color.FromArgb(255, 43, 98, 79));
        var primaryText = ColorConversionHelper.ParseHexColor(
            theme?.Colors.Text,
            isLight ? Color.FromArgb(255, 9, 37, 28) : Color.FromArgb(255, 248, 234, 220));
        var secondaryText = isLight
            ? Color.FromArgb(255, 124, 65, 3)
            : Color.FromArgb(255, 243, 210, 175);
        var mutedText = isLight
            ? Color.FromArgb(255, 62, 74, 68)
            : Color.FromArgb(255, 223, 195, 165);

        HudContainer.Background = new SolidColorBrush(ColorConversionHelper.WithOpacity(bg, 0.92));
        HudContainer.BorderBrush = new SolidColorBrush(ColorConversionHelper.WithOpacity(border, 0.85));

        var primaryBrush = new SolidColorBrush(primaryText);
        var secondaryBrush = new SolidColorBrush(secondaryText);
        var mutedBrush = new SolidColorBrush(mutedText);

        HudHeaderIcon.Foreground = secondaryBrush;
        SessionTitleText.Foreground = primaryBrush;
        HudCloseButton.Foreground = secondaryBrush;

        foreach (var lbl in new[] { CpuLabelText, GpuLabelText, RamLabelText, TempLabelText, NetLabelText })
        {
            lbl.Foreground = secondaryBrush;
        }

        foreach (var val in new[] { CpuValueText, GpuValueText, RamValueText, TempValueText, NetValueText })
        {
            val.Foreground = primaryBrush;
        }

        CapabilityFooterText.Foreground = mutedBrush;
    }

    private void OnSnapshotUpdated(object? sender, SystemTelemetrySnapshot snapshot)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_isShowing && !_isDisposed)
            {
                UpdateHudVisuals(snapshot);
            }
        });
    }

    private void OnActiveGameChanged(object? sender, GameProfile? activeGame)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_isDisposed)
            {
                return;
            }

            if (_isShowing)
            {
                UpdateHudVisuals(_sharedMonitor.LatestSnapshot);
            }
        });
    }

    private void OnActiveThemeChanged(object? sender, ThemeManifest e)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_isShowing && !_isDisposed)
            {
                ApplyThemeColors();
            }
        });
    }

    private void UpdateHudVisuals(SystemTelemetrySnapshot snapshot)
    {
        var state = _gameDetection.BuildHudState(snapshot);

        SessionTitleText.Text = state.IsGameSessionActive
            ? $"Gaming HUD • {state.ActiveGameName}"
            : "Gaming HUD • Out-of-Process Telemetry";

        CpuValueText.Text = $"{state.CpuPercent:F0}%";
        GpuValueText.Text = state.GpuPercent is not null ? $"{state.GpuPercent.Value:F0}%" : "N/A";
        RamValueText.Text = $"{state.RamPercent:F0}%";
        TempValueText.Text = state.TemperatureCelsius is not null ? $"{state.TemperatureCelsius.Value:F0}°C" : "N/A";
        ToolTipService.SetToolTip(TempValueText, state.TemperatureNote);

        NetValueText.Text = state.NetworkDownKbps >= 1024
            ? $"{state.NetworkDownKbps / 1024.0:F1} MB/s"
            : $"{state.NetworkDownKbps:F0} KB/s";

        CapabilityFooterText.Text = state.FpsCapabilityNote;
    }

    private void HideHud_Click(object sender, RoutedEventArgs e) => HideHud();

    private void OnAppWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (!_allowClose)
        {
            args.Cancel = true;
            HideHud();
        }
    }

    private void HeaderDragArea_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (!e.GetCurrentPoint(HeaderDragArea).Properties.IsLeftButtonPressed)
        {
            return;
        }

        if (GetCursorPos(out var pt))
        {
            _isDragging = true;
            _dragStartCursor = pt;
            _dragStartWindowPos = AppWindow.Position;
            HeaderDragArea.CapturePointer(e.Pointer);
        }
    }

    private void HeaderDragArea_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_isDragging || !GetCursorPos(out var pt))
        {
            return;
        }

        var dx = pt.X - _dragStartCursor.X;
        var dy = pt.Y - _dragStartCursor.Y;
        AppWindow.Move(new PointInt32(_dragStartWindowPos.X + dx, _dragStartWindowPos.Y + dy));
        _hasCustomPosition = true;
    }

    private void HeaderDragArea_PointerReleased(object sender, PointerRoutedEventArgs e) => EndDrag(e.Pointer);
    private void HeaderDragArea_PointerCaptureLost(object sender, PointerRoutedEventArgs e) => EndDrag(e.Pointer);

    private void EndDrag(Pointer? pointer)
    {
        if (!_isDragging)
        {
            return;
        }

        _isDragging = false;
        if (pointer is not null)
        {
            HeaderDragArea.ReleasePointerCapture(pointer);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out POINT lpPoint);
}
