using System.Diagnostics;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using Windows.UI;
using WinPersonalization.App.FloatingShell;
using WinPersonalization.App.Helpers;
using WinPersonalization.App.Services;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;
using WinPersonalization.Platform.Windowing;
using WinRT.Interop;

namespace WinPersonalization.App.FloatingDock;

public sealed partial class AppDockWindow : Window, IDisposable
{
    private readonly IAppDockService _dockService;
    private readonly IShortcutExecutor _shortcutExecutor;
    private readonly IThemeEngine? _themeEngine;
    private readonly IDiagnosticLogger? _logger;
    private readonly IntPtr _hwnd;
    private readonly DispatcherQueueTimer _runningIndicatorTimer;

    private bool _isShowing;
    private bool _allowClose;
    private bool _isDisposed;
    private string? _lastRunningSignature;

    public AppDockWindow(
        IAppDockService dockService,
        IShortcutExecutor shortcutExecutor,
        IThemeEngine? themeEngine = null,
        IDiagnosticLogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(dockService);
        ArgumentNullException.ThrowIfNull(shortcutExecutor);

        _dockService = dockService;
        _shortcutExecutor = shortcutExecutor;
        _themeEngine = themeEngine;
        _logger = logger;

        InitializeComponent();

        _hwnd = WindowNative.GetWindowHandle(this);
        ConfigureBorderlessTransparentWindow();

        _runningIndicatorTimer = DispatcherQueue.CreateTimer();
        _runningIndicatorTimer.Interval = TimeSpan.FromSeconds(6);
        _runningIndicatorTimer.Tick += (_, _) =>
        {
            if (_isShowing && _dockService.Config.ShowRunningIndicators)
            {
                var cfg = _dockService.Config;
                var sig = BuildRunningSignature(cfg);
                if (!string.Equals(sig, _lastRunningSignature, StringComparison.Ordinal))
                {
                    RebuildDockItems(cfg);
                }
            }
        };

        _dockService.ConfigChanged += OnDockConfigChanged;
        if (_themeEngine is not null)
        {
            _themeEngine.ActiveThemeChanged += OnActiveThemeChanged;
        }

        RootGrid.Loaded += (_, _) =>
        {
            if (_isShowing)
            {
                RefreshFromConfig();
            }
        };

        AppWindow.Closing += OnAppWindowClosing;
    }

    public bool IsShowing => _isShowing;

    public RectInt32 GetWindowBounds() => AppWindow is not null
        ? new RectInt32(AppWindow.Position.X, AppWindow.Position.Y, AppWindow.Size.Width, AppWindow.Size.Height)
        : new RectInt32(0, 0, 1920, 60);

    public void ShowDock()
    {
        if (_isDisposed)
        {
            return;
        }

        _isShowing = true;
        RefreshFromConfig();
        AppWindow.Show(false);
        var speed = App.Services.DynamicIslandService.GetEffectiveConfig().ExpansionSpeed;
        IslandMotionHelper.AnimatePopIn(DockCapsule, speed, startScale: 0.90f, offsetY: 8f);
        _runningIndicatorTimer.Start();
    }

    public void HideDock()
    {
        if (_isDisposed)
        {
            return;
        }

        _isShowing = false;
        _runningIndicatorTimer.Stop();
        AppWindow.Hide();
    }

    public void RefreshFromConfig()
    {
        if (_isDisposed)
        {
            return;
        }

        var config = _dockService.Config;
        ApplyAppearance(config);
        RebuildDockItems(config);
        PositionAndResizeWindow(config);
    }

    public void AllowShutdownClose() => _allowClose = true;

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _runningIndicatorTimer.Stop();
        _dockService.ConfigChanged -= OnDockConfigChanged;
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
            // Ignore shutdown close errors if window was never shown or already closed.
        }
    }

    private void ConfigureBorderlessTransparentWindow() =>
        WindowChromeUtility.ConfigureFloatingToolWindow(AppWindow, _hwnd, isAlwaysOnTop: true);

    private void OnDockConfigChanged(object? sender, EventArgs e)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_isDisposed)
            {
                return;
            }

            var cfg = _dockService.Config;
            if (cfg.IsEnabled && !_isShowing)
            {
                ShowDock();
            }
            else if (!cfg.IsEnabled && _isShowing)
            {
                HideDock();
            }
            else if (_isShowing)
            {
                RefreshFromConfig();
            }
        });
    }

    private void OnActiveThemeChanged(object? sender, ThemeManifest e)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_isShowing && !_isDisposed)
            {
                ApplyAppearance(_dockService.Config);
                RebuildDockItems(_dockService.Config);
            }
        });
    }

    private void ApplyAppearance(DockConfiguration config)
    {
        var p = ShellThemePalette.Resolve(_themeEngine?.ActiveTheme);
        RootGrid.RequestedTheme = p.Theme;

        var surfaceWithOpacity = ColorConversionHelper.WithOpacity(p.SurfaceBg, Math.Clamp(config.Opacity, 0.45, 1.0));
        DockCapsule.Background = p.StylePreset == ShellStylePreset.Glass
            ? p.SurfaceBrush
            : new SolidColorBrush(surfaceWithOpacity);
        DockCapsule.BorderBrush = p.BorderBrush;
        DockCapsule.BorderThickness = new Thickness(p.OuterBorderThickness);
        DockCapsule.CornerRadius = new CornerRadius(Math.Clamp(p.CapsuleRadius, 12, 20));

        var isVertical = IsVerticalPosition(config.Position);
        DockItemsPanel.Orientation = isVertical ? Orientation.Vertical : Orientation.Horizontal;
        DockScrollViewer.HorizontalScrollMode = isVertical ? ScrollMode.Disabled : ScrollMode.Auto;
        DockScrollViewer.VerticalScrollMode = isVertical ? ScrollMode.Auto : ScrollMode.Disabled;
    }

    private void RebuildDockItems(DockConfiguration config)
    {
        DockItemsPanel.Children.Clear();
        _lastRunningSignature = BuildRunningSignature(config);

        var p = ShellThemePalette.Resolve(_themeEngine?.ActiveTheme);
        var isVertical = IsVerticalPosition(config.Position);
        var iconSize = Math.Clamp(config.IconSize, 24, 64);
        var tileSize = iconSize + 6;
        var glyphFontSize = Math.Max(14, Math.Round(iconSize * 0.50));
        var tileRadius = Math.Clamp(tileSize * 0.28, 8, 13);

        // 1. Built-in Start/Apps Grid Launcher Button (2x2 dot grid matching wa.zip Dock)
        var appsGridBtn = CreateShellTile(
            tileSize,
            tileRadius,
            p,
            BuildAppsGridGlyph(p.PrimaryBrush),
            "All Apps & Overview",
            () => App.Services.DesktopShell?.TogglePopup(ShellPopupKind.Apps, this));
        DockItemsPanel.Children.Add(appsGridBtn);

        // 2. Built-in Quick Search & Calculator Button ("Search or type a sum")
        var searchBtn = CreateShellTile(
            tileSize,
            tileRadius,
            p,
            new FontIcon
            {
                Glyph = "\uE721",
                FontSize = glyphFontSize,
                Foreground = p.SecondaryBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            },
            "Search apps or type a sum",
            () => App.Services.DesktopShell?.TogglePopup(ShellPopupKind.Apps, this));
        DockItemsPanel.Children.Add(searchBtn);

        // 3. Hairline Separator
        var separator = new Border
        {
            Width = isVertical ? Math.Round(tileSize * 0.62) : 1,
            Height = isVertical ? 1 : Math.Round(tileSize * 0.56),
            Margin = isVertical ? new Thickness(0, 2, 0, 2) : new Thickness(3, 0, 3, 0),
            Background = new SolidColorBrush(ColorConversionHelper.WithOpacity(p.BorderColor, 0.85)),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        DockItemsPanel.Children.Add(separator);

        if (config.PinnedApps.Count == 0)
        {
            var emptyText = new TextBlock
            {
                Text = isVertical ? "+" : "Pin apps",
                FontSize = 11.5,
                Foreground = p.MutedBrush,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(4, 0, 4, 0)
            };
            DockItemsPanel.Children.Add(emptyText);
            return;
        }

        // 4. Pinned Application Icons + Running Indicators
        foreach (var app in config.PinnedApps.OrderBy(a => a.Order))
        {
            var isRunning = config.ShowRunningIndicators && IsTargetRunning(app.Target);

            var contentGrid = new Grid
            {
                Width = tileSize,
                Height = tileSize
            };

            var badgeTint = GetAppTintColor(app.Label, app.Target, p);
            var iconBadge = new Border
            {
                Width = tileSize - 6,
                Height = tileSize - 6,
                CornerRadius = new CornerRadius(Math.Max(6, tileRadius - 2)),
                Background = new SolidColorBrush(ColorConversionHelper.WithOpacity(badgeTint, p.IsLight ? 0.16 : 0.24)),
                BorderBrush = new SolidColorBrush(ColorConversionHelper.WithOpacity(badgeTint, 0.42)),
                BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new FontIcon
                {
                    Glyph = string.IsNullOrWhiteSpace(app.IconGlyph) ? "\uE737" : app.IconGlyph,
                    FontSize = Math.Max(14, glyphFontSize - 1),
                    Foreground = p.IsLight ? new SolidColorBrush(badgeTint) : p.PrimaryBrush,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            contentGrid.Children.Add(iconBadge);

            if (isRunning)
            {
                var indicator = new Border
                {
                    Width = isVertical ? 3.5 : 8,
                    Height = isVertical ? 8 : 3.5,
                    CornerRadius = new CornerRadius(2),
                    Background = p.SecondaryAccentBrush,
                    HorizontalAlignment = isVertical ? HorizontalAlignment.Right : HorizontalAlignment.Center,
                    VerticalAlignment = isVertical ? VerticalAlignment.Center : VerticalAlignment.Bottom,
                    Margin = isVertical ? new Thickness(0, 0, 1, 0) : new Thickness(0, 0, 0, 1)
                };
                contentGrid.Children.Add(indicator);
            }

            var button = new Button
            {
                Width = tileSize,
                Height = tileSize,
                Padding = new Thickness(0),
                CornerRadius = new CornerRadius(tileRadius),
                Background = new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(0),
                Content = contentGrid
            };

            ToolTipService.SetToolTip(
                button,
                string.IsNullOrWhiteSpace(app.Target)
                    ? app.Label
                    : isRunning
                        ? $"{app.Label} (Running)"
                        : app.Label);

            var target = app.Target;
            var label = app.Label;
            button.Click += (_, _) =>
            {
                var (ok, message) = _shortcutExecutor.ExecuteTarget(target);
                if (!ok)
                {
                    _logger?.Warning(nameof(AppDockWindow), $"Failed launching '{label}' ({target}): {message}");
                }
            };

            IslandMotionHelper.AttachTactilePop(
                button,
                () => App.Services.DynamicIslandService.GetEffectiveConfig().ExpansionSpeed,
                pressScale: 0.90f,
                hoverScale: 1.07f);

            DockItemsPanel.Children.Add(button);
        }
    }

    private static UIElement BuildAppsGridGlyph(Brush fillBrush)
    {
        var grid = new Grid
        {
            Width = 14,
            Height = 14,
            RowSpacing = 2.5,
            ColumnSpacing = 2.5,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        for (var r = 0; r < 2; r++)
        {
            for (var c = 0; c < 2; c++)
            {
                var dot = new Border
                {
                    CornerRadius = new CornerRadius(2),
                    Background = fillBrush
                };
                Grid.SetRow(dot, r);
                Grid.SetColumn(dot, c);
                grid.Children.Add(dot);
            }
        }

        return grid;
    }

    private Button CreateShellTile(
        double tileSize,
        double tileRadius,
        ResolvedShellPalette p,
        UIElement content,
        string tooltip,
        Action onClick)
    {
        var button = new Button
        {
            Width = tileSize,
            Height = tileSize,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(tileRadius),
            Background = p.CardBrush,
            BorderBrush = p.BorderBrush,
            BorderThickness = new Thickness(1),
            Content = content
        };

        ToolTipService.SetToolTip(button, tooltip);
        button.Click += (_, _) => onClick();
        IslandMotionHelper.AttachTactilePop(
            button,
            () => App.Services.DynamicIslandService.GetEffectiveConfig().ExpansionSpeed,
            pressScale: 0.90f,
            hoverScale: 1.06f);
        return button;
    }

    private static Color GetAppTintColor(string label, string target, ResolvedShellPalette p)
    {
        var key = $"{label} {target}".ToLowerInvariant();
        if (key.Contains("explorer") || key.Contains("files")) return Color.FromArgb(255, 224, 159, 45);
        if (key.Contains("calc")) return Color.FromArgb(255, 62, 134, 198);
        if (key.Contains("wt") || key.Contains("terminal") || key.Contains("pwsh") || key.Contains("cmd")) return Color.FromArgb(255, 86, 146, 114);
        if (key.Contains("settings")) return Color.FromArgb(255, 110, 128, 152);
        if (key.Contains("edge") || key.Contains("firefox") || key.Contains("chrome") || key.Contains("http")) return p.AccentColor;
        return p.SecondaryAccentColor;
    }

    private void PositionAndResizeWindow(DockConfiguration config)
    {
        var scale = WindowChromeUtility.GetScaleForWindow(_hwnd, RootGrid.XamlRoot);
        var isVertical = IsVerticalPosition(config.Position);

        var iconSize = Math.Clamp(config.IconSize, 24, 64);
        var tileSize = iconSize + 6;
        const double spacing = 6;
        const double capsulePadH = 8;
        const double capsulePadV = 7;
        const double dividerSpan = 10;
        const double borderMargin = 6;

        var pinnedCount = config.PinnedApps.Count;
        var tileCount = 2 + Math.Max(0, pinnedCount);
        var extraEmptyHint = pinnedCount == 0 ? (isVertical ? 26 : 58) : 0;
        var spanDip = (isVertical ? capsulePadV * 2 : capsulePadH * 2)
                      + (tileCount * tileSize)
                      + dividerSpan
                      + (tileCount * spacing)
                      + extraEmptyHint
                      + borderMargin;
        var crossDip = (isVertical ? capsulePadH * 2 : capsulePadV * 2) + tileSize + borderMargin;

        var widthDip = isVertical ? crossDip : spanDip;
        var heightDip = isVertical ? spanDip : crossDip;

        var areas = WindowChromeUtility.GetOrderedDisplayAreas();
        var targetArea = areas.Count > 0
            ? areas[Math.Clamp(config.MonitorIndex, 0, areas.Count - 1)]
            : DisplayArea.Primary;

        var work = targetArea.WorkArea;
        var marginPx = (int)Math.Round(12 * scale);

        var maxWidthPx = Math.Max(140, work.Width - (marginPx * 2));
        var maxHeightPx = Math.Max(90, work.Height - (marginPx * 2));

        var pxWidth = Math.Clamp((int)Math.Round(widthDip * scale), 64, maxWidthPx);
        var pxHeight = Math.Clamp((int)Math.Round(heightDip * scale), 48, maxHeightPx);

        var x = config.Position switch
        {
            IslandAnchorPosition.TopLeft => work.X + marginPx,
            IslandAnchorPosition.TopRight => work.X + work.Width - pxWidth - marginPx,
            _ => work.X + (work.Width - pxWidth) / 2
        };

        var y = config.Position switch
        {
            IslandAnchorPosition.TopCenter => work.Y + marginPx,
            IslandAnchorPosition.TopLeft or IslandAnchorPosition.TopRight => work.Y + (work.Height - pxHeight) / 2,
            _ => work.Y + work.Height - pxHeight - marginPx
        };

        x = Math.Clamp(x, work.X, Math.Max(work.X, work.X + work.Width - pxWidth));
        y = Math.Clamp(y, work.Y, Math.Max(work.Y, work.Y + work.Height - pxHeight));

        AppWindow.MoveAndResize(new RectInt32(x, y, pxWidth, pxHeight));
    }

    private static bool IsVerticalPosition(IslandAnchorPosition position) =>
        position is IslandAnchorPosition.TopLeft or IslandAnchorPosition.TopRight;

    private static string BuildRunningSignature(DockConfiguration config)
    {
        if (!config.ShowRunningIndicators || config.PinnedApps.Count == 0)
        {
            return string.Empty;
        }

        var parts = new char[config.PinnedApps.Count];
        for (var i = 0; i < config.PinnedApps.Count; i++)
        {
            parts[i] = IsTargetRunning(config.PinnedApps[i].Target) ? '1' : '0';
        }

        return new string(parts);
    }

    private static bool IsTargetRunning(string? target)
    {
        if (string.IsNullOrWhiteSpace(target) || target.Contains("://", StringComparison.Ordinal) || target.StartsWith("ms-", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        try
        {
            var stem = Path.GetFileNameWithoutExtension(target.Trim());
            if (string.IsNullOrWhiteSpace(stem))
            {
                return false;
            }

            return Process.GetProcessesByName(stem).Length > 0;
        }
        catch
        {
            return false;
        }
    }

    private void OpenAppsLauncher_Click(object sender, RoutedEventArgs e) =>
        App.Services.DesktopShell?.TogglePopup(ShellPopupKind.Apps, this);

    private void OpenOverview_Click(object sender, RoutedEventArgs e) =>
        App.Services.DesktopShell?.TogglePopup(ShellPopupKind.Overview, this);

    private void OpenShortcuts_Click(object sender, RoutedEventArgs e) =>
        App.Services.DesktopShell?.TogglePopup(ShellPopupKind.Shortcuts, this);

    private async void PositionFlyoutItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuFlyoutItem { Tag: string raw } && Enum.TryParse<IslandAnchorPosition>(raw, out var pos))
        {
            await _dockService.UpdateConfigAsync(c => c.Position = pos);
        }
    }

    private async void HideFlyoutItem_Click(object sender, RoutedEventArgs e)
    {
        await _dockService.UpdateConfigAsync(c => c.IsEnabled = false);
        var settings = await App.Services.SettingsStore.LoadAsync();
        settings.DesktopShell.EnableBottomDockOnLaunch = false;
        await App.Services.SettingsStore.SaveAsync(settings);
        HideDock();
    }

    private void OnAppWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (!_allowClose)
        {
            args.Cancel = true;
            HideDock();
        }
    }
}
