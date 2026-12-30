using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics;
using Windows.Storage.Pickers;
using Windows.UI;
using WinPersonalization.App.Helpers;
using WinPersonalization.App.Services;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;
using WinPersonalization.DynamicIsland;
using WinPersonalization.Platform.Performance;
using WinPersonalization.Platform.Shell;
using WinPersonalization.Platform.Windowing;
using WinRT.Interop;

namespace WinPersonalization.App.FloatingShell;

public sealed partial class ShellPopupWindow : Window
{
    private readonly DesktopShellController _controller;
    private readonly IThemeEngine _themeEngine;
    private readonly ISettingsStore _settingsStore;
    private readonly DynamicIslandService _islandService;
    private readonly IntPtr _hwnd;

    private ShellPopupKind _currentKind;
    private RectInt32 _anchorBounds;
    private volatile bool _isShowing;
    private bool _allowClose;
    private DateTimeOffset _openedAtUtc;
    private IDisposable? _outsideClickHook;
    private IDisposable? _telemetrySub;
    private DispatcherQueueTimer? _liveRefreshTimer;
    private int _calendarMonthOffset;
    private string _appSearchQuery = string.Empty;
    private string _clipboardSearchQuery = string.Empty;
    private IReadOnlyList<InstalledAppEntry>? _cachedApps;
    private bool _confirmDangerAction;
    private readonly LiquidGlassPhysicsRenderer _liquidRenderer = new();
    private double _lastWidthDip = 360;
    private double _lastHeightDip = 300;

    public ShellPopupWindow(
        DesktopShellController controller,
        IThemeEngine themeEngine,
        ISettingsStore settingsStore,
        DynamicIslandService islandService)
    {
        _controller = controller;
        _themeEngine = themeEngine;
        _settingsStore = settingsStore;
        _islandService = islandService;

        InitializeComponent();

        _hwnd = WindowNative.GetWindowHandle(this);
        WindowChromeUtility.ConfigureFloatingToolWindow(AppWindow, _hwnd, isAlwaysOnTop: true);

        RootGrid.Loaded += (_, _) =>
        {
            IslandMotionHelper.AttachTactilePopToAllButtons(RootGrid, () => _islandService.GetEffectiveConfig().ExpansionSpeed);
        };

        Activated += OnWindowActivated;
        AppWindow.Closing += OnClosing;
    }

    public bool IsShowing => _isShowing;
    public ShellPopupKind CurrentKind => _currentKind;

    public void AllowShutdownClose() => _allowClose = true;

    public async Task ShowPopupAsync(ShellPopupKind kind, RectInt32 anchorBounds)
    {
        _currentKind = kind;
        _anchorBounds = anchorBounds;
        _confirmDangerAction = false;
        _calendarMonthOffset = 0;

        var (widthDip, heightDip) = GetPopupDimensions(kind);
        _lastWidthDip = widthDip;
        _lastHeightDip = heightDip;
        var (originXDip, originYDip) = PositionPopup(kind, anchorBounds, widthDip, heightDip);

        FloatingWindowHelper.SetNoActivate(_hwnd, false);
        _isShowing = true;
        _openedAtUtc = DateTimeOffset.UtcNow;

        if (kind is ShellPopupKind.Overview or ShellPopupKind.Battery or ShellPopupKind.TasksTimer)
        {
            _telemetrySub ??= _islandService.SharedMonitor.AcquireSubscription();
        }
        else
        {
            _telemetrySub?.Dispose();
            _telemetrySub = null;
        }

        await RebuildContentAsync();

        var speed = _islandService.GetEffectiveConfig().ExpansionSpeed;
        var isCentered = IsCenteredPopup(kind);
        var isBottomAnchored = _currentKind == ShellPopupKind.Apps && _anchorBounds.Y > 400;
        var startScale = (!isCentered && !isBottomAnchored) || isBottomAnchored ? 0.74f : 0.84f;

        // Prepare Composition origin & 0 opacity BEFORE Show() so there is zero first-frame flash at 340Hz.
        IslandMotionHelper.PrepareMacWindowOpen(PopupCapsule, speed, widthDip, heightDip, originXDip, originYDip, startScale: 0.88f);

        AppWindow.Show(true);
        Activate();
        InstallOutsideClickHook();

        IslandMotionHelper.AnimateMacWindowOpen(
            PopupCapsule,
            speed,
            fromTop: !isCentered && !isBottomAnchored,
            fromBottom: isBottomAnchored,
            knownWidth: widthDip,
            knownHeight: heightDip,
            originX: originXDip,
            originY: originYDip);
    }

    public void HidePopup()
    {
        if (!_isShowing) return;
        var closedHeavyPopup = _currentKind is ShellPopupKind.Overview or ShellPopupKind.Apps or ShellPopupKind.Shortcuts or ShellPopupKind.Notifications;
        _isShowing = false;
        UninstallOutsideClickHook();
        _liveRefreshTimer?.Stop();
        _telemetrySub?.Dispose();
        _telemetrySub = null;
        TopPinnedHost.Children.Clear();
        ContentHost.Children.Clear();
        FooterHost.Children.Clear();
        _cachedApps = null;
        FloatingWindowHelper.SetNoActivate(_hwnd, true);
        AppWindow.Hide();
        if (closedHeavyPopup)
        {
            ProcessMemoryOptimizer.TrimWorkingSet(includeGcCollect: true, compactLargeObjectHeap: false);
        }
    }

    public void RefreshTheme(ThemeManifest? theme)
    {
        if (!_isShowing) return;
        _ = RebuildContentAsync();
    }

    private static bool IsCenteredPopup(ShellPopupKind kind) => kind switch
    {
        ShellPopupKind.Power or ShellPopupKind.Clipboard or ShellPopupKind.Overview or ShellPopupKind.Wallpaper or ShellPopupKind.Shortcuts => true,
        _ => false
    };

    private static (double Width, double Height) GetPopupDimensions(ShellPopupKind kind) => kind switch
    {
        ShellPopupKind.Power => (410, 198),
        ShellPopupKind.Apps => (430, 500),
        ShellPopupKind.Clipboard => (410, 380),
        ShellPopupKind.TasksTimer => (340, 430),
        ShellPopupKind.Volume => (336, 326),
        ShellPopupKind.Bluetooth => (330, 270),
        ShellPopupKind.Wifi => (330, 240),
        ShellPopupKind.Battery => (336, 260),
        ShellPopupKind.Calendar => (344, 430),
        ShellPopupKind.Notifications => (356, 480),
        ShellPopupKind.Overview => (924, 536),
        ShellPopupKind.Wallpaper => (590, 320),
        ShellPopupKind.Updates => (400, 290),
        ShellPopupKind.Shortcuts => (960, 518),
        _ => (360, 300)
    };

    private (double OriginXDip, double OriginYDip) PositionPopup(ShellPopupKind kind, RectInt32 anchorBounds, double widthDip, double heightDip)
    {
        var scale = WindowChromeUtility.GetScaleForWindow(_hwnd, RootGrid.XamlRoot);
        const double bufferDip = 16.0; // Matches 8px PopupCapsule margin on each side so springs never clip.
        var padPx = (int)Math.Round(8.0 * scale);
        var pxW = (int)Math.Round((widthDip + bufferDip) * scale);
        var pxH = (int)Math.Round((heightDip + bufferDip) * scale);

        var areas = WindowChromeUtility.GetOrderedDisplayAreas();
        var work = areas.Count > 0 ? areas[0].WorkArea : DisplayArea.Primary.WorkArea;
        var gap = (int)Math.Round(10 * scale);
        var margin = (int)Math.Round(12 * scale);

        int x;
        int y;
        if (IsCenteredPopup(kind))
        {
            x = work.X + (work.Width - pxW) / 2;
            y = work.Y + (work.Height - pxH) / 2;
        }
        else if (kind is ShellPopupKind.Apps or ShellPopupKind.TasksTimer)
        {
            if (anchorBounds.Y > work.Y + (work.Height / 2))
            {
                x = anchorBounds.X + (anchorBounds.Width - pxW) / 2;
                y = anchorBounds.Y - pxH - gap + padPx;
            }
            else
            {
                // Left droplet orb: extend leftwards cleanly without covering the Dynamic Island.
                x = anchorBounds.X + anchorBounds.Width - pxW + padPx;
                y = anchorBounds.Y + anchorBounds.Height + gap - padPx;
            }
        }
        else if (kind == ShellPopupKind.Updates)
        {
            x = anchorBounds.X + (anchorBounds.Width - pxW) / 2;
            y = anchorBounds.Y + anchorBounds.Height + gap - padPx;
        }
        else
        {
            // Right droplet orb: extend rightwards cleanly without covering the Dynamic Island.
            x = anchorBounds.X - padPx;
            y = anchorBounds.Y + anchorBounds.Height + gap - padPx;
        }

        x = Math.Clamp(x, work.X + margin - padPx, Math.Max(work.X + margin - padPx, work.X + work.Width - pxW - margin + padPx));
        y = Math.Clamp(y, work.Y + margin - padPx, Math.Max(work.Y + margin - padPx, work.Y + work.Height - pxH - margin + padPx));
        AppWindow.MoveAndResize(new RectInt32(x, y, pxW, pxH));

        if (IsCenteredPopup(kind))
        {
            return (widthDip / 2.0, heightDip / 2.0);
        }

        var safeScale = scale > 0.1 ? scale : 1.0;
        var anchorCenterX = anchorBounds.X + (anchorBounds.Width / 2.0);
        var originX = Math.Clamp(((anchorCenterX - x) / safeScale) - 8.0, 14.0, Math.Max(14.0, widthDip - 14.0));
        var originY = (kind == ShellPopupKind.Apps && anchorBounds.Y > work.Y + (work.Height / 2)) ? heightDip : 0.0;
        return (originX, originY);
    }

    private void RefreshPopupLiquidGlass(bool isLight)
    {
        if (!_isShowing || _hwnd == IntPtr.Zero) return;
        var scale = WindowChromeUtility.GetScaleForWindow(_hwnd, RootGrid.XamlRoot);
        var wDip = Math.Max(180.0, _lastWidthDip);
        var hDip = Math.Max(140.0, _lastHeightDip);
        var renderW = Math.Max(180, Math.Min(560, (int)Math.Round(wDip * 0.65)));
        var renderH = Math.Max(120, Math.Min(360, (int)Math.Round(hDip * 0.65)));
        var renderRadius = (float)(20.0 * (renderW / wDip));

        var areas = WindowChromeUtility.GetOrderedDisplayAreas();
        var outer = areas.Count > 0 ? areas[0].OuterBounds : DisplayArea.Primary.OuterBounds;
        var padPx = (int)Math.Round(8.0 * scale);
        var capX = AppWindow.Position.X + padPx;
        var capY = AppWindow.Position.Y + padPx;
        var normX = Math.Clamp((capX - outer.X) / (double)Math.Max(1, outer.Width), 0.0, 0.99);
        var normY = Math.Clamp((capY - outer.Y) / (double)Math.Max(1, outer.Height), 0.0, 0.99);
        var normW = Math.Clamp((wDip * scale) / Math.Max(1, outer.Width), 0.02, 1.0 - normX);
        var normH = Math.Clamp((hDip * scale) / Math.Max(1, outer.Height), 0.02, 1.0 - normY);

        var ok = _liquidRenderer.RenderFromWallpaperRegion(
            normX, normY, normW, normH,
            renderW, renderH,
            renderRadius,
            isLight,
            -0.58f, -0.68f,
            refractionStrength: 0.90f,
            blurRadius: 12,
            screenX: capX,
            screenY: capY,
            screenW: (int)Math.Round(wDip * scale),
            screenH: (int)Math.Round(hDip * scale));
        if (ok && _liquidRenderer.Bitmap is { } bmp && !ReferenceEquals(PopupLiquidLens.Source, bmp))
        {
            PopupLiquidLens.Source = bmp;
        }
    }

    private async Task RebuildContentAsync()
    {
        var wp = ShellThemePalette.LoadWindhawkOrbPalette();
        var useIslandLook = !_islandService.IsUsingClassicGlass;
        var isGlass = (useIslandLook && wp.IsLiquidGlassLook)
                      || (!useIslandLook && _islandService.GetEffectiveConfig().VisualStyle == IslandVisualStyle.GlassCapsule);
        ResolvedShellPalette p;
        if (isGlass)
        {
            p = ShellThemePalette.Resolve(_themeEngine.ActiveTheme, ShellStylePreset.Glass);
        }
        else if (useIslandLook)
        {
            p = ShellThemePalette.ResolveFromWindhawkPalette(wp);
        }
        else
        {
            p = ShellThemePalette.Resolve(_themeEngine.ActiveTheme);
        }
        RootGrid.RequestedTheme = p.Theme;

        if (isGlass)
        {
            PopupHardShadow.Visibility = Visibility.Collapsed;
            MinecraftGrassStripHost.Visibility = Visibility.Collapsed;
            PopupCapsule.Margin = new Thickness(8);
            PopupCapsule.Background = new SolidColorBrush(Colors.Transparent);
            PopupCapsule.BorderBrush = null;
            PopupCapsule.BorderThickness = new Thickness(0);
            PopupCapsule.CornerRadius = new CornerRadius(20);
            PopupLiquidLens.Visibility = Visibility.Visible;
            FloatingWindowHelper.EnsureScreenshotVisibleTransparency(_hwnd);
            LiquidGlassPhysicsRenderer.EnsureWallpaperCacheLoadedAsync(() =>
                DispatcherQueue.TryEnqueue(() => RefreshPopupLiquidGlass(p.IsLight)));
            RefreshPopupLiquidGlass(p.IsLight);
        }
        else
        {
            PopupLiquidLens.Visibility = Visibility.Collapsed;
            PopupLiquidLens.Source = null;

            var hardOff = p.HardShadowOffset;
            if (hardOff > 0.5)
            {
                PopupHardShadow.Visibility = Visibility.Visible;
                PopupHardShadow.CornerRadius = new CornerRadius(p.CapsuleRadius);
                PopupHardShadow.Margin = new Thickness(8 + hardOff, 8 + hardOff, Math.Max(2, 8 - hardOff), Math.Max(2, 8 - hardOff));
                PopupCapsule.Margin = new Thickness(8, 8, 8 + hardOff, 8 + hardOff);
            }
            else
            {
                PopupHardShadow.Visibility = Visibility.Collapsed;
                PopupCapsule.Margin = new Thickness(8);
            }

            if (p.HubLayout == AvoraHubLayoutKind.Minecraft)
            {
                if (MinecraftGrassStripHost.Children.Count == 0)
                {
                    MinecraftGrassStripHost.Children.Add(AvoraHubWidgets.BuildMinecraftGrassStrip(54));
                }
                MinecraftGrassStripHost.Visibility = Visibility.Visible;
            }
            else
            {
                MinecraftGrassStripHost.Visibility = Visibility.Collapsed;
            }

            PopupCapsule.Background = p.SurfaceBrush;
            PopupCapsule.BorderBrush = p.BorderBrush;
            PopupCapsule.BorderThickness = new Thickness(p.IsMinimalTheme ? (p.IsLight ? 0.8 : 0.0) : p.OuterBorderThickness);
            PopupCapsule.CornerRadius = new CornerRadius(p.CapsuleRadius);
        }

        // Theme-authentic header chrome for every Island look/theme
        HeaderRow.Margin = p.HubLayout == AvoraHubLayoutKind.Minecraft ? new Thickness(0, 6, 0, 0) : new Thickness(0);
        HeaderIconContainer.CornerRadius = new CornerRadius(p.HubLayout switch
        {
            AvoraHubLayoutKind.Minecraft => 0,
            AvoraHubLayoutKind.Arcade => 4,
            AvoraHubLayoutKind.Neo => 6,
            AvoraHubLayoutKind.Material => 16,
            AvoraHubLayoutKind.Monochrome => 16,
            _ => 10
        });
        HeaderIconContainer.Background = p.HubLayout is AvoraHubLayoutKind.Minecraft or AvoraHubLayoutKind.Arcade or AvoraHubLayoutKind.Neo
            ? p.AccentBrush
            : new SolidColorBrush(ColorConversionHelper.WithOpacity(p.AccentColor, p.HubLayout == AvoraHubLayoutKind.Minimal ? 0.16 : 0.28));
        HeaderIconContainer.BorderBrush = p.HubLayout is AvoraHubLayoutKind.Minecraft or AvoraHubLayoutKind.Arcade or AvoraHubLayoutKind.Neo
            ? p.BorderBrush
            : null;
        HeaderIconContainer.BorderThickness = new Thickness(p.HubLayout is AvoraHubLayoutKind.Minecraft or AvoraHubLayoutKind.Arcade or AvoraHubLayoutKind.Neo ? 1.5 : 0);
        HeaderIconGlyph.Foreground = p.HubLayout is AvoraHubLayoutKind.Minecraft or AvoraHubLayoutKind.Arcade or AvoraHubLayoutKind.Neo
            ? p.AccentFgBrush
            : p.SecondaryBrush;

        HeaderTitleText.FontFamily = p.UseMono ? new FontFamily("Cascadia Mono, Consolas") : new FontFamily("Segoe UI Variable Text, Segoe UI");
        HeaderTitleText.CharacterSpacing = p.HubLayout == AvoraHubLayoutKind.Monochrome ? 120 : (p.UseMono ? 60 : -10);
        HeaderTitleText.Foreground = p.PrimaryBrush;
        HeaderSubtitleText.FontFamily = p.UseMono || p.HubLayout is AvoraHubLayoutKind.LiquidGlass or AvoraHubLayoutKind.Matte
            ? new FontFamily("Cascadia Mono, Consolas")
            : new FontFamily("Segoe UI Variable Text, Segoe UI");
        HeaderSubtitleText.Foreground = p.MutedBrush;

        // Per-look header accent ornaments (red dot for Monochrome, stamp badge for Neo/Minecraft/Minimal, color pips for Arcade)
        HeaderAccentDot.Visibility = p.HubLayout == AvoraHubLayoutKind.Monochrome ? Visibility.Visible : Visibility.Collapsed;
        HeaderAccentDot.Background = p.AccentBrush;

        HeaderColorPips.Children.Clear();
        if (p.HubLayout == AvoraHubLayoutKind.Arcade)
        {
            HeaderColorPips.Visibility = Visibility.Visible;
            foreach (var col in new[] { p.AccentColor, p.Accent2, p.Accent3, p.Accent4 })
            {
                HeaderColorPips.Children.Add(new Border
                {
                    Width = 7,
                    Height = 7,
                    CornerRadius = new CornerRadius(1),
                    Background = new SolidColorBrush(col),
                    BorderBrush = p.BorderBrush,
                    BorderThickness = new Thickness(1)
                });
            }
        }
        else
        {
            HeaderColorPips.Visibility = Visibility.Collapsed;
        }

        if (p.HubLayout is AvoraHubLayoutKind.Neo or AvoraHubLayoutKind.Minecraft or AvoraHubLayoutKind.Minimal)
        {
            HeaderBadgePill.Visibility = Visibility.Visible;
            HeaderBadgePill.CornerRadius = new CornerRadius(p.HubLayout == AvoraHubLayoutKind.Minecraft ? 0 : (p.HubLayout == AvoraHubLayoutKind.Neo ? 3 : 8));
            HeaderBadgePill.Background = p.HubLayout == AvoraHubLayoutKind.Minimal ? p.PillIdleBrush : p.Accent2Brush;
            HeaderBadgeText.Text = p.HubLayout switch
            {
                AvoraHubLayoutKind.Neo => "SYS.INDEX",
                AvoraHubLayoutKind.Minecraft => "OVERWORLD",
                _ => p.ThemeLabel.ToUpperInvariant()
            };
            HeaderBadgeText.Foreground = p.HubLayout == AvoraHubLayoutKind.Minimal
                ? p.SecondaryBrush
                : AvoraHubWidgets.InkBrushFor(p.Accent2);
        }
        else
        {
            HeaderBadgePill.Visibility = Visibility.Collapsed;
        }

        ClosePopupBtn.CornerRadius = new CornerRadius(p.HubLayout switch
        {
            AvoraHubLayoutKind.Minecraft => 0,
            AvoraHubLayoutKind.Arcade => 4,
            AvoraHubLayoutKind.Neo => 6,
            AvoraHubLayoutKind.MicaQuiet => 7,
            _ => 14
        });
        ClosePopupBtn.Background = p.PillIdleBrush;
        ClosePopupBtn.Foreground = p.SecondaryBrush;
        ClosePopupBtn.BorderBrush = p.HubLayout is AvoraHubLayoutKind.Minecraft or AvoraHubLayoutKind.Arcade or AvoraHubLayoutKind.Neo ? p.BorderBrush : null;
        ClosePopupBtn.BorderThickness = new Thickness(p.HubLayout is AvoraHubLayoutKind.Minecraft or AvoraHubLayoutKind.Arcade or AvoraHubLayoutKind.Neo ? 1.5 : 0);

        HeaderRow.Visibility = _currentKind == ShellPopupKind.Apps ? Visibility.Collapsed : Visibility.Visible;
        TopPinnedHost.Children.Clear();
        TopPinnedHost.Visibility = Visibility.Collapsed;
        ContentHost.Children.Clear();
        FooterHost.Children.Clear();
        FooterHost.Visibility = Visibility.Collapsed;
        _liveRefreshTimer?.Stop();

        switch (_currentKind)
        {
            case ShellPopupKind.Power:
                HeaderIconGlyph.Glyph = "\uE7E8";
                HeaderTitleText.Text = "Power";
                HeaderSubtitleText.Text = "Lock, sleep, or restart Windows session";
                BuildPowerUi(p);
                break;

            case ShellPopupKind.Apps:
                HeaderIconGlyph.Glyph = "\uE721";
                HeaderTitleText.Text = "Apps";
                HeaderSubtitleText.Text = "Launch installed Windows applications";
                BuildAppsUi(p);
                break;

            case ShellPopupKind.Clipboard:
                HeaderIconGlyph.Glyph = "\uE77F";
                HeaderTitleText.Text = "Clipboard";
                HeaderSubtitleText.Text = "Recent copied snippets (local-only)";
                BuildClipboardUi(p);
                break;

            case ShellPopupKind.TasksTimer:
                HeaderIconGlyph.Glyph = "\uE762";
                HeaderTitleText.Text = "Tasks & Focus Timer";
                HeaderSubtitleText.Text = "Work checklist and Pomodoro timer";
                await BuildTasksAndTimerUiAsync(p);
                break;

            case ShellPopupKind.Volume:
                HeaderIconGlyph.Glyph = "\uE767";
                HeaderTitleText.Text = "Volume Mixer";
                HeaderSubtitleText.Text = _islandService.AudioMixer.GetDefaultOutputDeviceName();
                BuildVolumeUi(p);
                break;

            case ShellPopupKind.Bluetooth:
                HeaderIconGlyph.Glyph = "\uE702";
                HeaderTitleText.Text = "Bluetooth";
                HeaderSubtitleText.Text = "Paired and connected peripherals";
                await BuildBluetoothUiAsync(p);
                break;

            case ShellPopupKind.Wifi:
                HeaderIconGlyph.Glyph = "\uE701";
                HeaderTitleText.Text = "Wi-Fi & Network";
                HeaderSubtitleText.Text = "Active wireless interface status";
                await BuildWifiUiAsync(p);
                break;

            case ShellPopupKind.Battery:
                HeaderIconGlyph.Glyph = "\uE83F";
                HeaderTitleText.Text = "Battery & Power Plan";
                HeaderSubtitleText.Text = "Windows power mode selector";
                await BuildBatteryUiAsync(p);
                break;

            case ShellPopupKind.Calendar:
                HeaderIconGlyph.Glyph = "\uE787";
                HeaderTitleText.Text = $"Good {GetGreetingPeriod()}, {Environment.UserName}";
                HeaderSubtitleText.Text = DateTime.Now.ToString("dddd, MMMM d, yyyy");
                BuildCalendarUi(p);
                break;

            case ShellPopupKind.Notifications:
                HeaderIconGlyph.Glyph = "\uEA8F";
                HeaderTitleText.Text = "Notifications";
                HeaderSubtitleText.Text = "Universal Activity stream";
                BuildNotificationsUi(p);
                break;

            case ShellPopupKind.Overview:
                HeaderIconGlyph.Glyph = p.HubLayout switch
                {
                    AvoraHubLayoutKind.Arcade => "\uE7FC",
                    AvoraHubLayoutKind.Minecraft => "\uE7B8",
                    AvoraHubLayoutKind.Neo => "\uE943",
                    AvoraHubLayoutKind.Monochrome => "\uE91F",
                    _ => "\uE80A"
                };
                HeaderTitleText.Text = p.HubLayout switch
                {
                    AvoraHubLayoutKind.Arcade => "AVORA HUB // P1 DECK",
                    AvoraHubLayoutKind.Neo => "AVORA_HUB",
                    AvoraHubLayoutKind.Monochrome => "AVORA HUB",
                    AvoraHubLayoutKind.Minecraft => "AVORA HUB [CRAFT]",
                    _ => "Avora Hub"
                };
                HeaderSubtitleText.Text = p.HubLayout switch
                {
                    AvoraHubLayoutKind.Minimal => $"Flat material • {p.ThemeLabel}",
                    AvoraHubLayoutKind.LiquidGlass => "Optical control center • Liquid Glass",
                    AvoraHubLayoutKind.Material => "Expressive botanical control center",
                    AvoraHubLayoutKind.MicaQuiet => "Windows 11 Quick Settings • Mica Quiet",
                    AvoraHubLayoutKind.Matte => "Industrial studio console • Matte",
                    AvoraHubLayoutKind.Arcade => "Retro deck • press triggers or hover controls",
                    AvoraHubLayoutKind.Neo => "Blueprint control grid • modular index",
                    AvoraHubLayoutKind.Monochrome => "OLED dot-matrix console",
                    AvoraHubLayoutKind.Minecraft => "Inventory & jukebox • XP telemetry",
                    _ => $"Control center • {(useIslandLook ? wp.Name : _themeEngine.ActiveTheme.Name)}"
                };
                await BuildAvoraHubUiAsync(p);
                break;

            case ShellPopupKind.Wallpaper:
                HeaderIconGlyph.Glyph = "\uEB9F";
                HeaderTitleText.Text = "Look Style & Wallpapers";
                HeaderSubtitleText.Text = "Switch visual style & matching desktop wallpaper";
                BuildWallpaperUi(p);
                break;

            case ShellPopupKind.Updates:
                HeaderIconGlyph.Glyph = "\uE777";
                HeaderTitleText.Text = "Updates";
                var updCount = _islandService.CachedWingetUpdates.Count;
                HeaderSubtitleText.Text = updCount == 0 ? "All checked packages up to date" : $"{updCount} update{(updCount == 1 ? "" : "s")}";
                ContentHost.Children.Add(AvoraHubBuilder.BuildUpdatesUi(
                    p, _islandService, _controller, RebuildContentAsync, AttachButtonMotion));
                break;

            case ShellPopupKind.Shortcuts:
                HeaderIconGlyph.Glyph = "\uE765";
                HeaderTitleText.Text = "Shortcuts & Visual Keymap";
                HeaderSubtitleText.Text = "Click any lit key or shortcut badge to rebind";
                ContentHost.Children.Add(new Controls.VisualKeymapControl());
                break;
        }
    }

    private void BuildPowerUi(ResolvedShellPalette p)
    {
        var grid = new Grid { ColumnSpacing = 10 };
        for (var i = 0; i < 4; i++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        UIElement MakeTile(string glyph, string label, bool isPrimary, Action action)
        {
            var btn = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                Padding = new Thickness(8, 16, 8, 16),
                CornerRadius = new CornerRadius(12),
                Background = isPrimary ? p.AccentBrush : p.CardBrush,
                BorderBrush = p.BorderBrush,
                BorderThickness = new Thickness(1)
            };
            var stack = new StackPanel { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center };
            stack.Children.Add(new FontIcon { Glyph = glyph, FontSize = 18, Foreground = isPrimary ? p.AccentFgBrush : p.SecondaryBrush });
            stack.Children.Add(new TextBlock { Text = label, FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = isPrimary ? p.AccentFgBrush : p.PrimaryBrush });
            btn.Content = stack;
            btn.Click += (_, _) => action();
            AttachButtonMotion(btn);
            return btn;
        }

        var items = new (string Glyph, string Label, bool Primary, Action Act)[]
        {
            ("\uE72E", "Lock", true, () => { HidePopup(); WindowsSystemShellActions.LockWorkstation(); }),
            ("\uE708", "Sleep", false, () => { HidePopup(); WindowsSystemShellActions.SuspendSleep(); }),
            ("\uE77B", "Sign Out", false, () => { if (_confirmDangerAction) WindowsSystemShellActions.SignOut(); else PromptConfirm("Click Sign Out again to confirm."); }),
            ("\uE777", "Restart", false, () => { if (_confirmDangerAction) WindowsSystemShellActions.Reboot(); else PromptConfirm("Click Restart again to confirm."); })
        };

        for (var i = 0; i < items.Length; i++)
        {
            var tile = MakeTile(items[i].Glyph, items[i].Label, items[i].Primary, items[i].Act);
            Grid.SetColumn((FrameworkElement)tile, i);
            grid.Children.Add(tile);
        }

        ContentHost.Children.Add(grid);
    }

    private void PromptConfirm(string message)
    {
        _confirmDangerAction = true;
        HeaderSubtitleText.Text = message;
    }

    private void BuildAppsUi(ResolvedShellPalette p)
    {
        _cachedApps ??= WindowsSystemShellActions.DiscoverInstalledApps();
        TopPinnedHost.Visibility = Visibility.Visible;
        FooterHost.Visibility = Visibility.Visible;

        // Top Search or Type a Sum bar (matches wa.zip 10.16.56 launcher)
        var searchShell = new Border
        {
            CornerRadius = new CornerRadius(12),
            Background = p.CardBrush,
            BorderBrush = p.BorderBrush,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10, 4, 10, 4)
        };
        var searchGrid = new Grid { ColumnSpacing = 8 };
        searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        searchGrid.Children.Add(new FontIcon
        {
            Glyph = "\uE721",
            FontSize = 14,
            Foreground = p.SecondaryAccentBrush,
            VerticalAlignment = VerticalAlignment.Center
        });
        var searchBox = new TextBox
        {
            PlaceholderText = "Search or type a sum",
            Text = _appSearchQuery,
            BorderThickness = new Thickness(0),
            Background = new SolidColorBrush(Colors.Transparent),
            FontSize = 13.5,
            Padding = new Thickness(2, 4, 2, 4)
        };
        Grid.SetColumn(searchBox, 1);
        searchGrid.Children.Add(searchBox);
        searchShell.Child = searchGrid;
        TopPinnedHost.Children.Add(searchShell);

        // "All apps" header + Back button
        var labelRow = new Grid { ColumnSpacing = 8, Margin = new Thickness(2, 2, 2, 0) };
        labelRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        labelRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        labelRow.Children.Add(new TextBlock
        {
            Text = "All apps",
            FontSize = 13,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = p.PrimaryBrush,
            VerticalAlignment = VerticalAlignment.Center
        });
        var backBtn = new Button
        {
            Content = "‹ Back",
            Padding = new Thickness(12, 4, 12, 4),
            CornerRadius = new CornerRadius(12),
            FontSize = 11.5,
            Background = p.CardBrush,
            BorderBrush = p.BorderBrush,
            BorderThickness = new Thickness(1),
            Foreground = p.SecondaryBrush
        };
        backBtn.Click += async (_, _) => await ShowPopupAsync(ShellPopupKind.Overview, _anchorBounds);
        AttachButtonMotion(backBtn);
        Grid.SetColumn(backBtn, 1);
        labelRow.Children.Add(backBtn);
        TopPinnedHost.Children.Add(labelRow);

        var listHost = new StackPanel { Spacing = 4 };
        InstalledAppEntry? topMatch = null;
        string? lastCalcDisplay = null;

        static bool ContainsMathOperator(string text)
        {
            foreach (var ch in text)
            {
                if (ch is '+' or '-' or '*' or '/' or '%' or '(' or ')') return true;
            }

            return false;
        }

        void CopyMathResult(string resultText, Button? copyBtn = null)
        {
            var pkg = new DataPackage();
            pkg.SetText(resultText);
            Clipboard.SetContent(pkg);
            if (copyBtn is not null) copyBtn.Content = "Copied";
            _controller.ShowBriefDesktopToast($"Copied = {resultText}");
        }

        void PopulateApps()
        {
            listHost.Children.Clear();
            topMatch = null;
            lastCalcDisplay = null;

            var q = _appSearchQuery.Trim();
            if (!string.IsNullOrWhiteSpace(q) && ContainsMathOperator(q))
            {
                var calc = QuickCalculatorEngine.Evaluate(q);
                if (calc.Success)
                {
                    lastCalcDisplay = calc.Display;
                    var calcCard = new Border
                    {
                        CornerRadius = new CornerRadius(11),
                        Background = new SolidColorBrush(ColorConversionHelper.WithOpacity(p.SecondaryAccentColor, p.IsLight ? 0.14 : 0.22)),
                        BorderBrush = p.SecondaryAccentBrush,
                        BorderThickness = new Thickness(1),
                        Padding = new Thickness(12, 9, 12, 9),
                        Margin = new Thickness(0, 0, 0, 4)
                    };
                    var calcGrid = new Grid { ColumnSpacing = 10 };
                    calcGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    calcGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    calcGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                    calcGrid.Children.Add(new FontIcon { Glyph = "\uE8EF", FontSize = 16, Foreground = p.SecondaryAccentBrush, VerticalAlignment = VerticalAlignment.Center });
                    var txtCol = new StackPanel { Spacing = 1 };
                    txtCol.Children.Add(new TextBlock { Text = $"= {calc.Display}", FontSize = 15.5, FontWeight = Microsoft.UI.Text.FontWeights.Bold, Foreground = p.PrimaryBrush });
                    txtCol.Children.Add(new TextBlock { Text = "Calculator expression • Enter to copy", FontSize = 10.5, Foreground = p.MutedBrush });
                    Grid.SetColumn(txtCol, 1);
                    calcGrid.Children.Add(txtCol);

                    var copyBtn = new Button
                    {
                        Content = "Copy",
                        Padding = new Thickness(10, 4, 10, 4),
                        CornerRadius = new CornerRadius(8),
                        FontSize = 11.5,
                        Background = p.SecondaryAccentBrush,
                        Foreground = p.AccentFgBrush,
                        BorderThickness = new Thickness(0)
                    };
                    copyBtn.Click += (_, _) => CopyMathResult(calc.Display, copyBtn);
                    AttachButtonMotion(copyBtn);
                    Grid.SetColumn(copyBtn, 2);
                    calcGrid.Children.Add(copyBtn);

                    calcCard.Child = calcGrid;
                    listHost.Children.Add(calcCard);
                }
            }

            var filtered = (string.IsNullOrWhiteSpace(q)
                ? _cachedApps
                : _cachedApps.Where(a =>
                    a.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    a.Subtitle.Contains(q, StringComparison.OrdinalIgnoreCase)))
                .OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
                .Take(32)
                .ToList();

            topMatch = filtered.FirstOrDefault();

            string? currentBucket = null;
            foreach (var app in filtered)
            {
                var first = string.IsNullOrWhiteSpace(app.Name) ? '#' : app.Name.TrimStart()[0];
                var bucket = char.IsLetter(first) ? char.ToUpperInvariant(first).ToString() : "#";
                if (!string.Equals(bucket, currentBucket, StringComparison.Ordinal))
                {
                    currentBucket = bucket;
                    listHost.Children.Add(new TextBlock
                    {
                        Text = bucket,
                        FontSize = 11,
                        FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                        Foreground = p.SecondaryAccentBrush,
                        Margin = new Thickness(6, 6, 0, 2)
                    });
                }

                var btn = new Button
                {
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Padding = new Thickness(10, 7, 10, 7),
                    CornerRadius = new CornerRadius(10),
                    Background = new SolidColorBrush(Colors.Transparent),
                    BorderThickness = new Thickness(0)
                };
                var row = new Grid { ColumnSpacing = 12 };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                var iconBadge = new Border
                {
                    Width = 28,
                    Height = 28,
                    CornerRadius = new CornerRadius(7),
                    Background = new SolidColorBrush(ColorConversionHelper.WithOpacity(p.SecondaryAccentColor, p.IsLight ? 0.14 : 0.22)),
                    Child = new FontIcon
                    {
                        Glyph = app.Glyph,
                        FontSize = 13.5,
                        Foreground = p.IsLight ? p.SecondaryAccentBrush : p.PrimaryBrush,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                };
                row.Children.Add(iconBadge);

                var nameText = new TextBlock
                {
                    Text = app.Name,
                    FontSize = 13,
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    Foreground = p.PrimaryBrush,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                Grid.SetColumn(nameText, 1);
                row.Children.Add(nameText);

                btn.Content = row;
                btn.Click += (_, _) =>
                {
                    HidePopup();
                    WindowsSystemShellActions.LaunchShellTarget(app.LaunchTarget);
                };
                AttachButtonMotion(btn);
                listHost.Children.Add(btn);
            }

            if (listHost.Children.Count == 0)
            {
                listHost.Children.Add(new TextBlock
                {
                    Text = $"No apps matching '{q}'. Try a math sum like 24*15+10.",
                    FontSize = 12,
                    Foreground = p.MutedBrush,
                    Margin = new Thickness(6, 12, 6, 4)
                });
            }
        }

        searchBox.TextChanged += (_, _) =>
        {
            _appSearchQuery = searchBox.Text;
            PopulateApps();
        };

        searchBox.KeyDown += (_, args) =>
        {
            if (args.Key == Windows.System.VirtualKey.Enter)
            {
                if (!string.IsNullOrWhiteSpace(lastCalcDisplay))
                {
                    CopyMathResult(lastCalcDisplay);
                }
                else if (topMatch is not null)
                {
                    HidePopup();
                    WindowsSystemShellActions.LaunchShellTarget(topMatch.LaunchTarget);
                }
            }
        };

        ContentHost.Children.Add(listHost);
        PopulateApps();

        // Bottom User + Quick Destination Footer (UserName | Files, Settings, Shortcuts, Power)
        FooterHost.Children.Add(new Border { Height = 1, Background = p.BorderBrush, Opacity = 0.65 });

        var footerGrid = new Grid { ColumnSpacing = 8 };
        footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var userInitial = string.IsNullOrWhiteSpace(Environment.UserName) ? "U" : Environment.UserName[0].ToString().ToUpperInvariant();
        var userAvatar = new Border
        {
            Width = 28,
            Height = 28,
            CornerRadius = new CornerRadius(8),
            Background = p.SecondaryAccentBrush,
            Child = new TextBlock
            {
                Text = userInitial,
                FontSize = 12.5,
                FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                Foreground = p.AccentFgBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
        footerGrid.Children.Add(userAvatar);

        var userText = new TextBlock
        {
            Text = Environment.UserName,
            FontSize = 12.5,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = p.PrimaryBrush,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(userText, 1);
        footerGrid.Children.Add(userText);

        var footerActions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        Button MakeFooterIcon(string glyph, string tip, Action onClick)
        {
            var b = new Button
            {
                Width = 30,
                Height = 30,
                Padding = new Thickness(0),
                CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(0),
                Content = new FontIcon { Glyph = glyph, FontSize = 13.5, Foreground = p.SecondaryBrush }
            };
            ToolTipService.SetToolTip(b, tip);
            b.Click += (_, _) => onClick();
            AttachButtonMotion(b);
            return b;
        }

        footerActions.Children.Add(MakeFooterIcon("\uE8B7", "File Explorer", () => { HidePopup(); WindowsSystemShellActions.LaunchShellTarget("explorer.exe"); }));
        footerActions.Children.Add(MakeFooterIcon("\uE713", "Settings", () => _controller.OpenStudioSection("Settings")));
        footerActions.Children.Add(MakeFooterIcon("\uE765", "Keyboard Shortcuts", async () => await ShowPopupAsync(ShellPopupKind.Shortcuts, _anchorBounds)));
        footerActions.Children.Add(MakeFooterIcon("\uE7E8", "Power Options", async () => await ShowPopupAsync(ShellPopupKind.Power, _anchorBounds)));

        Grid.SetColumn(footerActions, 2);
        footerGrid.Children.Add(footerActions);
        FooterHost.Children.Add(footerGrid);

        DispatcherQueue.TryEnqueue(() => searchBox.Focus(FocusState.Programmatic));
    }

    private void BuildClipboardUi(ResolvedShellPalette p)
    {
        var topRow = new Grid { ColumnSpacing = 8 };
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var searchBox = new TextBox { PlaceholderText = "Search clipboard...", Text = _clipboardSearchQuery, CornerRadius = new CornerRadius(10) };
        var clearBtn = new Button { Content = "Clear", CornerRadius = new CornerRadius(9), Background = p.PillIdleBrush, Foreground = p.SecondaryBrush, BorderThickness = new Thickness(0) };
        Grid.SetColumn(clearBtn, 1);
        topRow.Children.Add(searchBox);
        topRow.Children.Add(clearBtn);

        var itemsHost = new StackPanel { Spacing = 6 };

        void PopulateClipboard()
        {
            itemsHost.Children.Clear();
            var q = _clipboardSearchQuery.Trim();
            var entries = _islandService.ClipboardMonitor.History
                .Where(e => string.IsNullOrWhiteSpace(q) || e.FullText.Contains(q, StringComparison.OrdinalIgnoreCase))
                .Take(12)
                .ToList();

            if (entries.Count == 0)
            {
                var emptyCard = CreateStyledCard(p, 24);
                var stack = new StackPanel { Spacing = 6, HorizontalAlignment = HorizontalAlignment.Center };
                stack.Children.Add(new FontIcon { Glyph = "\uE77F", FontSize = 22, Foreground = p.SecondaryBrush, HorizontalAlignment = HorizontalAlignment.Center });
                stack.Children.Add(new TextBlock { Text = "Clipboard history is empty", FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = p.PrimaryBrush, HorizontalAlignment = HorizontalAlignment.Center });
                stack.Children.Add(new TextBlock { Text = "Copy any text anywhere on Windows to capture it locally.", FontSize = 11, Foreground = p.MutedBrush, TextWrapping = TextWrapping.Wrap, HorizontalAlignment = HorizontalAlignment.Center });
                emptyCard.Child = stack;
                itemsHost.Children.Add(emptyCard);
                return;
            }

            foreach (var entry in entries)
            {
                var btn = new Button
                {
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Padding = new Thickness(12, 9, 12, 9),
                    CornerRadius = new CornerRadius(10),
                    Background = p.CardBrush,
                    BorderBrush = p.BorderBrush,
                    BorderThickness = new Thickness(1)
                };
                btn.Content = new TextBlock { Text = entry.PreviewText, FontSize = 12, Foreground = p.PrimaryBrush, TextTrimming = TextTrimming.CharacterEllipsis };
                btn.Click += (_, _) =>
                {
                    var pkg = new DataPackage();
                    pkg.SetText(entry.FullText);
                    Clipboard.SetContent(pkg);
                    HidePopup();
                };
                AttachButtonMotion(btn);
                itemsHost.Children.Add(btn);
            }
        }

        searchBox.TextChanged += (_, _) =>
        {
            _clipboardSearchQuery = searchBox.Text;
            PopulateClipboard();
        };

        clearBtn.Click += (_, _) =>
        {
            _islandService.ClipboardMonitor.ClearHistory();
            PopulateClipboard();
        };
        AttachButtonMotion(clearBtn);

        ContentHost.Children.Add(topRow);
        ContentHost.Children.Add(itemsHost);
        PopulateClipboard();
    }

    private async Task BuildTasksAndTimerUiAsync(ResolvedShellPalette p)
    {
        var settings = await _settingsStore.LoadAsync();
        var tasksCard = CreateStyledCard(p, 12);
        var tasksStack = new StackPanel { Spacing = 8 };

        var addRow = new Grid { ColumnSpacing = 6 };
        addRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        addRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var taskInput = new TextBox { PlaceholderText = "What needs to be done?", CornerRadius = new CornerRadius(9) };
        var addBtn = new Button { Content = "+ Add", Padding = new Thickness(10, 6, 10, 6), CornerRadius = new CornerRadius(9), Background = p.AccentBrush, Foreground = p.AccentFgBrush, BorderThickness = new Thickness(0) };
        Grid.SetColumn(addBtn, 1);
        addRow.Children.Add(taskInput);
        addRow.Children.Add(addBtn);

        var tasksListPanel = new StackPanel { Spacing = 5 };

        async Task PersistTasksAsync() => await _settingsStore.SaveAsync(settings);

        void RenderTasks()
        {
            tasksListPanel.Children.Clear();
            if (settings.DesktopShell.Tasks.Count == 0)
            {
                tasksListPanel.Children.Add(new TextBlock { Text = "You're all caught up — add a task or start Focus.", FontSize = 11.5, Foreground = p.MutedBrush, Margin = new Thickness(2, 4, 2, 4) });
                return;
            }

            foreach (var item in settings.DesktopShell.Tasks.Take(6).ToList())
            {
                var row = new Grid { ColumnSpacing = 6 };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var cb = new CheckBox { Content = item.Title, IsChecked = item.IsCompleted, FontSize = 12, Foreground = p.PrimaryBrush };
                cb.Checked += async (_, _) => { item.IsCompleted = true; await PersistTasksAsync(); };
                cb.Unchecked += async (_, _) => { item.IsCompleted = false; await PersistTasksAsync(); };

                var delBtn = new Button { Content = "×", Padding = new Thickness(7, 2, 7, 2), FontSize = 11, CornerRadius = new CornerRadius(7), Background = p.PillIdleBrush, Foreground = p.SecondaryBrush, BorderThickness = new Thickness(0) };
                delBtn.Click += async (_, _) =>
                {
                    settings.DesktopShell.Tasks.Remove(item);
                    await PersistTasksAsync();
                    RenderTasks();
                };
                AttachButtonMotion(delBtn);

                Grid.SetColumn(delBtn, 1);
                row.Children.Add(cb);
                row.Children.Add(delBtn);
                tasksListPanel.Children.Add(row);
            }
        }

        async void AddNewTask()
        {
            var title = taskInput.Text.Trim();
            if (string.IsNullOrWhiteSpace(title)) return;
            settings.DesktopShell.Tasks.Insert(0, new ShellTaskItem { Title = title });
            taskInput.Text = string.Empty;
            await PersistTasksAsync();
            RenderTasks();
        }

        addBtn.Click += (_, _) => AddNewTask();
        taskInput.KeyDown += (_, args) => { if (args.Key == Windows.System.VirtualKey.Enter) AddNewTask(); };
        AttachButtonMotion(addBtn);

        tasksStack.Children.Add(addRow);
        tasksStack.Children.Add(tasksListPanel);
        tasksCard.Child = tasksStack;
        ContentHost.Children.Add(tasksCard);
        RenderTasks();

        // Timer card
        var timerCard = CreateStyledCard(p, 12);
        var timerStack = new StackPanel { Spacing = 8 };

        var modeRow = new Grid { ColumnSpacing = 6 };
        for (var i = 0; i < 3; i++) modeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var presets = new[] { ("Focus 25m", 25), ("Break 5m", 5), ("Long 15m", 15) };
        for (var i = 0; i < presets.Length; i++)
        {
            var mins = presets[i].Item2;
            var btn = new Button
            {
                Content = presets[i].Item1,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                FontSize = 11,
                CornerRadius = new CornerRadius(8),
                Background = p.PillIdleBrush,
                Foreground = p.SecondaryBrush,
                BorderThickness = new Thickness(0)
            };
            btn.Click += (_, _) => _islandService.TimerEngine.ConfigureCountdown(TimeSpan.FromMinutes(mins));
            AttachButtonMotion(btn);
            Grid.SetColumn(btn, i);
            modeRow.Children.Add(btn);
        }

        var timerRow = new Grid { ColumnSpacing = 10 };
        timerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        timerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        timerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var timerText = new TextBlock
        {
            Text = TimerStopwatchEngine.FormatDuration(_islandService.TimerEngine.CurrentDisplayTime),
            FontFamily = new FontFamily("Cascadia Mono, Consolas"),
            FontSize = 24,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = p.PrimaryBrush,
            VerticalAlignment = VerticalAlignment.Center
        };

        var startBtn = new Button
        {
            Content = _islandService.TimerEngine.IsRunning ? "Pause" : "Start Focus",
            Padding = new Thickness(12, 6, 12, 6),
            CornerRadius = new CornerRadius(9),
            Background = p.AccentBrush,
            Foreground = p.AccentFgBrush,
            BorderThickness = new Thickness(0)
        };
        var resetBtn = new Button
        {
            Content = "Reset",
            Padding = new Thickness(10, 6, 10, 6),
            CornerRadius = new CornerRadius(9),
            Background = p.PillIdleBrush,
            Foreground = p.SecondaryBrush,
            BorderThickness = new Thickness(0)
        };

        startBtn.Click += (_, _) =>
        {
            if (_islandService.TimerEngine.IsRunning) _islandService.TimerEngine.Pause();
            else _islandService.TimerEngine.StartOrResume();
            startBtn.Content = _islandService.TimerEngine.IsRunning ? "Pause" : "Start Focus";
        };
        resetBtn.Click += (_, _) =>
        {
            _islandService.TimerEngine.StopAndReset();
            timerText.Text = TimerStopwatchEngine.FormatDuration(_islandService.TimerEngine.CurrentDisplayTime);
            startBtn.Content = "Start Focus";
        };
        AttachButtonMotion(startBtn);
        AttachButtonMotion(resetBtn);

        Grid.SetColumn(startBtn, 1);
        Grid.SetColumn(resetBtn, 2);
        timerRow.Children.Add(timerText);
        timerRow.Children.Add(startBtn);
        timerRow.Children.Add(resetBtn);

        timerStack.Children.Add(modeRow);
        timerStack.Children.Add(timerRow);
        timerCard.Child = timerStack;
        ContentHost.Children.Add(timerCard);

        _liveRefreshTimer = DispatcherQueue.CreateTimer();
        _liveRefreshTimer.Interval = TimeSpan.FromMilliseconds(400);
        _liveRefreshTimer.Tick += (_, _) =>
        {
            if (_isShowing && _currentKind == ShellPopupKind.TasksTimer)
            {
                timerText.Text = TimerStopwatchEngine.FormatDuration(_islandService.TimerEngine.CurrentDisplayTime);
                startBtn.Content = _islandService.TimerEngine.IsRunning ? "Pause" : "Start Focus";
            }
        };
        _liveRefreshTimer.Start();
    }

    private void BuildVolumeUi(ResolvedShellPalette p)
    {
        var (brightSupported, curBright) = MasterAudioAndBrightnessService.GetMonitorBrightnessPercent();
        var quickCard = CreateStyledCard(p, 10);
        var quickStack = new StackPanel { Spacing = 4 };
        var volNow = MasterAudioAndBrightnessService.GetMasterVolumePercent() ?? 50;
        var masterHdr = new TextBlock { Text = $"Master Volume ({volNow}%)", FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = p.PrimaryBrush };
        var masterSlider = new Slider { Minimum = 0, Maximum = 100, Value = volNow };
        masterSlider.ValueChanged += (_, args) =>
        {
            var v = (int)Math.Round(args.NewValue);
            masterHdr.Text = $"Master Volume ({v}%)";
            _ = MasterAudioAndBrightnessService.SetMasterVolumePercent(v);
        };
        quickStack.Children.Add(masterHdr);
        quickStack.Children.Add(masterSlider);

        if (brightSupported)
        {
            var brightHdr = new TextBlock { Text = $"Display Brightness ({curBright}%)", FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = p.PrimaryBrush };
            var brightSlider = new Slider { Minimum = 0, Maximum = 100, Value = curBright };
            brightSlider.ValueChanged += (_, args) =>
            {
                var v = (int)Math.Round(args.NewValue);
                brightHdr.Text = $"Display Brightness ({v}%)";
                MasterAudioAndBrightnessService.QueueSetMonitorBrightnessPercent(v);
            };
            quickStack.Children.Add(brightHdr);
            quickStack.Children.Add(brightSlider);
        }

        quickCard.Child = quickStack;
        ContentHost.Children.Add(quickCard);

        var sessions = _islandService.AudioMixer.GetActiveSessions();
        if (sessions.Count == 0)
        {
            var card = CreateStyledCard(p, 16);
            card.Child = new TextBlock { Text = "No active audio streams playing right now.", FontSize = 12, Foreground = p.MutedBrush, HorizontalAlignment = HorizontalAlignment.Center };
            ContentHost.Children.Add(card);
        }
        else
        {
            foreach (var session in sessions.Take(6))
            {
                var card = CreateStyledCard(p, 10);
                var stack = new StackPanel { Spacing = 4 };
                var top = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto } } };

                top.Children.Add(new TextBlock { Text = session.DisplayName, FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = p.PrimaryBrush, VerticalAlignment = VerticalAlignment.Center });

                var muteBtn = new Button
                {
                    Content = session.IsMuted ? "Muted" : "Mute",
                    Padding = new Thickness(8, 2, 8, 2),
                    FontSize = 10.5,
                    CornerRadius = new CornerRadius(7),
                    Background = session.IsMuted ? p.AccentBrush : p.PillIdleBrush,
                    Foreground = session.IsMuted ? p.AccentFgBrush : p.SecondaryBrush,
                    BorderThickness = new Thickness(0)
                };
                var isMutedLocal = session.IsMuted;
                muteBtn.Click += (_, _) =>
                {
                    isMutedLocal = !isMutedLocal;
                    if (_islandService.AudioMixer.SetSessionMute(session.ProcessId, session.SessionId, isMutedLocal))
                    {
                        muteBtn.Content = isMutedLocal ? "Muted" : "Mute";
                        muteBtn.Background = isMutedLocal ? p.AccentBrush : p.PillIdleBrush;
                        muteBtn.Foreground = isMutedLocal ? p.AccentFgBrush : p.SecondaryBrush;
                    }
                };
                AttachButtonMotion(muteBtn);
                Grid.SetColumn(muteBtn, 1);
                top.Children.Add(muteBtn);

                var slider = new Slider { Minimum = 0, Maximum = 100, Value = Math.Round(session.Volume * 100) };
                slider.ValueChanged += (_, args) => _islandService.AudioMixer.SetSessionVolume(session.ProcessId, session.SessionId, (float)(args.NewValue / 100.0));

                stack.Children.Add(top);
                stack.Children.Add(slider);
                card.Child = stack;
                ContentHost.Children.Add(card);
            }
        }

        var openSoundBtn = new Button
        {
            Content = "Open Windows Sound Mixer",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            CornerRadius = new CornerRadius(9),
            Background = p.PillIdleBrush,
            Foreground = p.SecondaryBrush,
            BorderThickness = new Thickness(0)
        };
        openSoundBtn.Click += (_, _) => WindowsSystemShellActions.LaunchShellTarget("ms-settings:apps-volume");
        AttachButtonMotion(openSoundBtn);
        ContentHost.Children.Add(openSoundBtn);
    }

    private async Task BuildBluetoothUiAsync(ResolvedShellPalette p)
    {
        var radioOn = await Platform.Devices.BluetoothCompanionProvider.IsBluetoothRadioEnabledAsync();
        var devices = await _islandService.BluetoothProvider.GetConnectedDevicesAsync();
        if (devices.Count == 0)
        {
            var card = CreateStyledCard(p, 16);
            card.Child = new TextBlock
            {
                Text = radioOn
                    ? "Bluetooth is on • No connected devices reported."
                    : "Bluetooth is turned off in Windows.",
                FontSize = 12,
                Foreground = p.MutedBrush,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            ContentHost.Children.Add(card);
        }
        else
        {
            foreach (var dev in devices.Take(5))
            {
                var card = CreateStyledCard(p, 10);
                var row = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto } } };
                row.Children.Add(new TextBlock { Text = dev.Name, FontSize = 12.5, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = p.PrimaryBrush, TextTrimming = TextTrimming.CharacterEllipsis });
                var badge = new Border { Padding = new Thickness(8, 2, 8, 2), CornerRadius = new CornerRadius(7), Background = p.PillIdleBrush };
                badge.Child = new TextBlock { Text = dev.BatteryPercent is int pct ? $"{pct}%" : "Connected", FontSize = 11, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = p.SecondaryBrush };
                Grid.SetColumn(badge, 1);
                row.Children.Add(badge);
                card.Child = row;
                ContentHost.Children.Add(card);
            }
        }

        var settingsBtn = new Button
        {
            Content = "Manage in Windows Bluetooth Settings",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            CornerRadius = new CornerRadius(9),
            Background = p.AccentBrush,
            Foreground = p.AccentFgBrush,
            BorderThickness = new Thickness(0)
        };
        settingsBtn.Click += (_, _) => { HidePopup(); WindowsSystemShellActions.LaunchShellTarget("ms-settings:bluetooth"); };
        AttachButtonMotion(settingsBtn);
        ContentHost.Children.Add(settingsBtn);
    }

    private async Task BuildWifiUiAsync(ResolvedShellPalette p)
    {
        var wifi = await Task.Run(WindowsSystemShellActions.ReadWifiStatus);
        var card = CreateStyledCard(p, 12);
        var stack = new StackPanel { Spacing = 4 };
        stack.Children.Add(new TextBlock { Text = wifi.Ssid, FontSize = 14, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = p.PrimaryBrush });
        stack.Children.Add(new TextBlock { Text = $"{wifi.SignalText} • {wifi.LinkText}", FontSize = 11.5, Foreground = p.SecondaryBrush });
        card.Child = stack;
        ContentHost.Children.Add(card);

        var btn = new Button
        {
            Content = "Open Windows Wi-Fi Settings",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            CornerRadius = new CornerRadius(9),
            Background = p.AccentBrush,
            Foreground = p.AccentFgBrush,
            BorderThickness = new Thickness(0)
        };
        btn.Click += (_, _) => { HidePopup(); WindowsSystemShellActions.LaunchShellTarget("ms-settings:network-wifi"); };
        AttachButtonMotion(btn);
        ContentHost.Children.Add(btn);
    }

    private async Task BuildBatteryUiAsync(ResolvedShellPalette p)
    {
        var snap = _islandService.SharedMonitor.LatestSnapshot;
        var planName = await Task.Run(WindowsSystemShellActions.ReadActivePowerPlanName);

        var heroCard = CreateStyledCard(p, 12);
        var heroGrid = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto } } };
        heroGrid.Children.Add(new TextBlock
        {
            Text = snap.BatteryPercent is int pct ? $"{pct}%" : "AC Power",
            FontFamily = new FontFamily("Cascadia Mono, Consolas"),
            FontSize = 24,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = p.PrimaryBrush
        });
        var stateTxt = new TextBlock
        {
            Text = snap.IsOnAcPower ? "Plugged In" : "On Battery",
            FontSize = 11.5,
            Foreground = p.SecondaryBrush,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(stateTxt, 1);
        heroGrid.Children.Add(stateTxt);
        heroCard.Child = heroGrid;
        ContentHost.Children.Add(heroCard);

        var tierGrid = new Grid { ColumnSpacing = 6 };
        for (var i = 0; i < 3; i++) tierGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var planLabel = new TextBlock { Text = $"Active Plan: {planName}", FontSize = 11.5, Foreground = p.MutedBrush };
        foreach (var (idx, tier) in new[] { (0, "Quiet"), (1, "Balanced"), (2, "Performance") })
        {
            var isSelected = planName.Contains(tier == "Quiet" ? "Saver" : (tier == "Performance" ? "High" : "Balanced"), StringComparison.OrdinalIgnoreCase);
            var btn = new Button
            {
                Content = tier,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                CornerRadius = new CornerRadius(9),
                Background = isSelected ? p.AccentBrush : p.CardBrush,
                Foreground = isSelected ? p.AccentFgBrush : p.PrimaryBrush,
                BorderBrush = p.BorderBrush,
                BorderThickness = new Thickness(1)
            };
            btn.Click += async (_, _) =>
            {
                await Task.Run(() => WindowsSystemShellActions.SetPowerTier(tier));
                await BuildBatteryUiAsync(p);
                await RebuildContentAsync();
            };
            AttachButtonMotion(btn);
            Grid.SetColumn(btn, idx);
            tierGrid.Children.Add(btn);
        }

        ContentHost.Children.Add(tierGrid);
        ContentHost.Children.Add(planLabel);
    }

    private void BuildCalendarUi(ResolvedShellPalette p)
    {
        var targetMonth = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1).AddMonths(_calendarMonthOffset);

        var clockCard = CreateStyledCard(p, 12);
        var clockRow = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto } } };
        clockRow.Children.Add(new TextBlock
        {
            Text = _controller.FormatTimeOnly(DateTime.Now),
            FontFamily = new FontFamily("Cascadia Mono, Consolas"),
            FontSize = 24,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = p.PrimaryBrush
        });
        var snap = _islandService.SharedMonitor.LatestSnapshot;
        var cpuTag = new Border { Padding = new Thickness(8, 4, 8, 4), CornerRadius = new CornerRadius(8), Background = p.PillIdleBrush, VerticalAlignment = VerticalAlignment.Center };
        cpuTag.Child = new TextBlock { Text = $"CPU {snap.CpuPercent:F0}%", FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = 11.5, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = p.SecondaryBrush };
        Grid.SetColumn(cpuTag, 1);
        clockRow.Children.Add(cpuTag);
        clockCard.Child = clockRow;
        ContentHost.Children.Add(clockCard);

        var calCard = CreateStyledCard(p, 12);
        var calStack = new StackPanel { Spacing = 8 };

        var header = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = GridLength.Auto } }, ColumnSpacing = 4 };
        header.Children.Add(new TextBlock { Text = targetMonth.ToString("MMMM yyyy"), FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = p.PrimaryBrush, VerticalAlignment = VerticalAlignment.Center });

        var prevBtn = new Button { Content = "<", Padding = new Thickness(8, 2, 8, 2), CornerRadius = new CornerRadius(6), Background = p.PillIdleBrush, Foreground = p.SecondaryBrush, BorderThickness = new Thickness(0) };
        var nextBtn = new Button { Content = ">", Padding = new Thickness(8, 2, 8, 2), CornerRadius = new CornerRadius(6), Background = p.PillIdleBrush, Foreground = p.SecondaryBrush, BorderThickness = new Thickness(0) };
        prevBtn.Click += async (_, _) => { _calendarMonthOffset--; await RebuildContentAsync(); };
        nextBtn.Click += async (_, _) => { _calendarMonthOffset++; await RebuildContentAsync(); };
        AttachButtonMotion(prevBtn);
        AttachButtonMotion(nextBtn);
        Grid.SetColumn(prevBtn, 1);
        Grid.SetColumn(nextBtn, 2);
        header.Children.Add(prevBtn);
        header.Children.Add(nextBtn);
        calStack.Children.Add(header);

        var calGrid = new Grid { RowSpacing = 4, ColumnSpacing = 4 };
        for (var c = 0; c < 7; c++) calGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (var r = 0; r < 7; r++) calGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var daysOfWeek = new[] { "Su", "Mo", "Tu", "We", "Th", "Fr", "Sa" };
        for (var c = 0; c < 7; c++)
        {
            var hdr = new TextBlock { Text = daysOfWeek[c], FontSize = 10.5, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = p.MutedBrush, HorizontalAlignment = HorizontalAlignment.Center };
            Grid.SetRow(hdr, 0);
            Grid.SetColumn(hdr, c);
            calGrid.Children.Add(hdr);
        }

        var firstDayOfWeek = (int)targetMonth.DayOfWeek;
        var daysInMonth = DateTime.DaysInMonth(targetMonth.Year, targetMonth.Month);
        var today = DateTime.Now.Date;

        for (var d = 1; d <= daysInMonth; d++)
        {
            var cellIdx = firstDayOfWeek + (d - 1);
            var row = 1 + (cellIdx / 7);
            var col = cellIdx % 7;
            var isToday = targetMonth.Year == today.Year && targetMonth.Month == today.Month && d == today.Day;

            var cell = new Border
            {
                Width = 30,
                Height = 28,
                CornerRadius = new CornerRadius(14),
                Background = isToday ? p.AccentBrush : new SolidColorBrush(Colors.Transparent),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            cell.Child = new TextBlock
            {
                Text = d.ToString(),
                FontSize = 11.5,
                FontWeight = isToday ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal,
                Foreground = isToday ? p.AccentFgBrush : p.PrimaryBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetRow(cell, row);
            Grid.SetColumn(cell, col);
            calGrid.Children.Add(cell);
        }

        calStack.Children.Add(calGrid);
        calCard.Child = calStack;
        ContentHost.Children.Add(calCard);
    }

    private void BuildNotificationsUi(ResolvedShellPalette p)
    {
        var active = _islandService.ActivityEngine.ActiveActivities.Take(12).ToList();

        var topBar = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = GridLength.Auto }
            }
        };
        var badgePill = new Border
        {
            Padding = new Thickness(9, 3, 9, 3),
            CornerRadius = new CornerRadius(10),
            Background = active.Count > 0 ? p.AccentBrush : p.PillIdleBrush,
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = new TextBlock
            {
                Text = active.Count > 0 ? $"{active.Count} Active" : "All Clear",
                FontSize = 10.5,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = active.Count > 0 ? p.AccentFgBrush : p.SecondaryBrush
            }
        };
        topBar.Children.Add(badgePill);

        var clearBtn = new Button
        {
            Content = "Clear",
            Padding = new Thickness(10, 4, 10, 4),
            FontSize = 11,
            CornerRadius = new CornerRadius(8),
            Background = p.PillIdleBrush,
            Foreground = p.PrimaryBrush,
            BorderBrush = p.BorderBrush,
            BorderThickness = new Thickness(1),
            IsEnabled = active.Count > 0
        };
        clearBtn.Click += async (_, _) =>
        {
            foreach (var item in active)
            {
                _islandService.ActivityEngine.Dismiss(item.Id);
            }
            await RebuildContentAsync();
        };
        AttachButtonMotion(clearBtn);
        Grid.SetColumn(clearBtn, 1);
        topBar.Children.Add(clearBtn);
        ContentHost.Children.Add(topBar);

        if (active.Count == 0)
        {
            var card = CreateStyledCard(p, 24);
            var stack = new StackPanel { Spacing = 6, HorizontalAlignment = HorizontalAlignment.Center };
            stack.Children.Add(new FontIcon { Glyph = "\uEA8F", FontSize = 22, Foreground = p.SecondaryBrush, HorizontalAlignment = HorizontalAlignment.Center });
            stack.Children.Add(new TextBlock { Text = "You're all caught up!", FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = p.PrimaryBrush, HorizontalAlignment = HorizontalAlignment.Center });
            stack.Children.Add(new TextBlock { Text = "No pending notifications in your feed.", FontSize = 11, Foreground = p.MutedBrush, HorizontalAlignment = HorizontalAlignment.Center });
            card.Child = stack;
            ContentHost.Children.Add(card);
            return;
        }

        foreach (var act in active)
        {
            var card = CreateStyledCard(p, 11);
            var row = new Grid
            {
                ColumnDefinitions =
                {
                    new ColumnDefinition { Width = GridLength.Auto },
                    new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                    new ColumnDefinition { Width = GridLength.Auto }
                },
                ColumnSpacing = 10
            };
            var iconBox = new Border
            {
                Width = 30,
                Height = 30,
                CornerRadius = new CornerRadius(9),
                Background = p.PillIdleBrush,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new FontIcon { Glyph = string.IsNullOrWhiteSpace(act.IconGlyph) ? "\uEA8F" : act.IconGlyph, FontSize = 12.5, Foreground = p.ReadableAccentBrush }
            };
            row.Children.Add(iconBox);

            var stack = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
            var metaRow = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto } } };
            metaRow.Children.Add(new TextBlock { Text = act.SourceApp.ToUpperInvariant(), FontSize = 9.5, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = p.MutedBrush, TextTrimming = TextTrimming.CharacterEllipsis });
            var ts = new TextBlock { Text = _controller.FormatTimeOnly(act.CreatedUtc.ToLocalTime().DateTime), FontSize = 9.5, Foreground = p.MutedBrush };
            Grid.SetColumn(ts, 1);
            metaRow.Children.Add(ts);
            stack.Children.Add(metaRow);

            stack.Children.Add(new TextBlock { Text = act.Title, FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = p.PrimaryBrush, TextTrimming = TextTrimming.CharacterEllipsis });
            if (!string.IsNullOrWhiteSpace(act.Subtitle))
            {
                stack.Children.Add(new TextBlock { Text = act.Subtitle, FontSize = 11, Foreground = p.SecondaryBrush, TextTrimming = TextTrimming.CharacterEllipsis });
            }
            Grid.SetColumn(stack, 1);
            row.Children.Add(stack);

            var dismiss = new Button { Content = "×", Padding = new Thickness(7, 2, 7, 2), CornerRadius = new CornerRadius(7), Background = p.PillIdleBrush, Foreground = p.SecondaryBrush, BorderThickness = new Thickness(0), VerticalAlignment = VerticalAlignment.Top };
            dismiss.Click += async (_, _) => { _islandService.ActivityEngine.Dismiss(act.Id); await RebuildContentAsync(); };
            AttachButtonMotion(dismiss);
            Grid.SetColumn(dismiss, 2);
            row.Children.Add(dismiss);

            card.Child = row;
            ContentHost.Children.Add(card);
        }
    }

    private async Task BuildAvoraHubUiAsync(ResolvedShellPalette p)
    {
        var settings = await _settingsStore.LoadAsync();
        ContentHost.Children.Add(AvoraHubBuilder.BuildAvoraHub(
            p,
            _controller,
            _islandService,
            settings,
            _anchorBounds,
            ShowPopupAsync,
            HidePopup,
            RebuildContentAsync,
            AttachButtonMotion));
    }

    private void BuildWallpaperUi(ResolvedShellPalette p)
    {
        var card = CreateStyledCard(p, 14);
        var stack = new StackPanel { Spacing = 10 };
        stack.Children.Add(new TextBlock { Text = "Look Styles (generates matching wallpaper & updates entire shell)", FontSize = 12, Foreground = p.SecondaryBrush });

        var presetGrid = new Grid { RowSpacing = 8, ColumnSpacing = 8 };
        for (var i = 0; i < 5; i++) presetGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        presetGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        presetGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        presetGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var presets = new (string Name, string BgHex, string AccentHex, ShellStylePreset Style, bool Light)[]
        {
            ("Material", "#1F271A", "#9EE37D", ShellStylePreset.Material, false),
            ("Arcade", "#11151C", "#FF6B9E", ShellStylePreset.Arcade, false),
            ("Minecraft", "#1D1F1C", "#5EA83A", ShellStylePreset.Minecraft, false),
            ("Windows 11", "#202124", "#60CDFF", ShellStylePreset.Windows11, false),
            ("Neo Lavender", "#181724", "#B8B3FF", ShellStylePreset.Neo, false),
            ("Monochrome", "#0A0A0A", "#D71921", ShellStylePreset.Nothing, false),
            ("Matte Obsidian", "#1C1D20", "#E06D53", ShellStylePreset.Matte, false),
            ("Liquid Glass", "#12233C", "#FFFFFF", ShellStylePreset.Glass, false),
            ("Warm Stone", "#ECEAE2", "#C74B37", ShellStylePreset.WabiSabi, true),
            ("Forest Amber", "#09251C", "#A55704", ShellStylePreset.ForestAmber, false),
            ("Ivory Botanical", "#F8EADC", "#A55704", ShellStylePreset.ForestAmber, true)
        };

        for (var i = 0; i < presets.Length; i++)
        {
            var pr = presets[i];
            var btn = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Padding = new Thickness(8, 10, 8, 10),
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(ColorConversionHelper.ParseHexColor(pr.BgHex, Colors.Black)),
                BorderBrush = new SolidColorBrush(ColorConversionHelper.ParseHexColor(pr.AccentHex, Colors.Orange)),
                BorderThickness = new Thickness(1.5)
            };
            var textFg = pr.Light
                ? new SolidColorBrush(Color.FromArgb(255, 24, 24, 24))
                : new SolidColorBrush(Color.FromArgb(255, 248, 244, 240));
            btn.Content = new TextBlock { Text = pr.Name, FontSize = 11, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = textFg, HorizontalAlignment = HorizontalAlignment.Center };
            btn.Click += async (_, _) =>
            {
                await _controller.ApplyLookStyleAsync(pr.Style, lightMode: pr.Light, applyGeneratedWallpaper: true);
                await RebuildContentAsync();
            };
            AttachButtonMotion(btn);
            Grid.SetRow(btn, i / 5);
            Grid.SetColumn(btn, i % 5);
            presetGrid.Children.Add(btn);
        }

        var browseBtn = new Button
        {
            Content = "Choose Custom Wallpaper Image...",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            CornerRadius = new CornerRadius(9),
            Background = p.AccentBrush,
            Foreground = p.AccentFgBrush,
            BorderThickness = new Thickness(0)
        };
        browseBtn.Click += async (_, _) =>
        {
            var picker = new FileOpenPicker();
            picker.FileTypeFilter.Add(".jpg");
            picker.FileTypeFilter.Add(".jpeg");
            picker.FileTypeFilter.Add(".png");
            picker.FileTypeFilter.Add(".bmp");
            InitializeWithWindow.Initialize(picker, _hwnd);
            var file = await picker.PickSingleFileAsync();
            if (file is not null)
            {
                await _controller.ApplyImageWallpaperAsync(file.Path);
                HidePopup();
            }
        };
        AttachButtonMotion(browseBtn);

        stack.Children.Add(presetGrid);
        stack.Children.Add(browseBtn);
        card.Child = stack;
        ContentHost.Children.Add(card);
    }

    private Border CreateStyledCard(ResolvedShellPalette p, double padding) => new()
    {
        Padding = new Thickness(padding),
        CornerRadius = new CornerRadius(p.StylePreset == ShellStylePreset.Glass ? 16 : 12),
        Background = p.CardBrush,
        BorderBrush = p.BorderBrush,
        BorderThickness = new Thickness(p.StylePreset == ShellStylePreset.Glass ? p.OuterBorderThickness : 1)
    };

    private void AttachButtonMotion(FrameworkElement btn) =>
        IslandMotionHelper.AttachTactilePop(btn, () => _islandService.GetEffectiveConfig().ExpansionSpeed);

    private static string GetGreetingPeriod()
    {
        var hr = DateTime.Now.Hour;
        return hr < 12 ? "morning" : (hr < 17 ? "afternoon" : "evening");
    }

    private void InstallOutsideClickHook()
    {
        _outsideClickHook ??= FloatingWindowHelper.AttachOutsideClickDetector(
            _hwnd,
            () => _isShowing && (DateTimeOffset.UtcNow - _openedAtUtc).TotalMilliseconds >= 180,
            () => DispatcherQueue.TryEnqueue(HidePopup));
    }

    private void UninstallOutsideClickHook()
    {
        _outsideClickHook?.Dispose();
        _outsideClickHook = null;
    }

    private void OnWindowActivated(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState == WindowActivationState.Deactivated &&
            _isShowing &&
            (DateTimeOffset.UtcNow - _openedAtUtc).TotalMilliseconds >= 220)
        {
            HidePopup();
        }
    }

    private void ClosePopupBtn_Click(object sender, RoutedEventArgs e) => HidePopup();

    private void OnClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (!_allowClose)
        {
            args.Cancel = true;
            HidePopup();
        }
    }
}
