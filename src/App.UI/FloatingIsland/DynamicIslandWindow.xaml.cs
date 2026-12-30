using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.Storage.Streams;
using Windows.UI;
using WinPersonalization.App.Helpers;
using WinPersonalization.App.Services;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;
using WinPersonalization.DynamicIsland;
using WinPersonalization.Platform.Performance;
using WinPersonalization.Platform.Windowing;
using WinRT.Interop;

namespace WinPersonalization.App.FloatingIsland;

public sealed partial class DynamicIslandWindow : Window
{
    private readonly DynamicIslandService _service;
    private readonly IDiagnosticLogger _logger;
    private readonly IntPtr _hwnd;

    private readonly DispatcherQueueTimer _visualizerTimer;
    private readonly DispatcherQueueTimer _suppressionTimer;
    private readonly DispatcherQueueTimer _autoCollapseTimer;
    private readonly DispatcherQueueTimer _idleClockTimer;
    private readonly DispatcherQueueTimer _liquidRefreshTimer;
    private readonly DispatcherQueueTimer _hoverExpandTimer;
    private readonly LiquidGlassPhysicsRenderer _liquidRenderer = new();
    private float _liquidLightX = -0.58f;
    private float _liquidLightY = -0.68f;
    private (byte R, byte G, byte B) _lastAppliedBgAvg = (28, 36, 48);

    private static readonly string[] CompactLenses = ["Clock", "Media", "Vitals", "Focus", "Weather"];
    private static readonly string[] ExpandedTabs = ["Live", "Mixer", "Files", "Stats", "Tools"];
    private static readonly double[] VisEnvelope = [0.55, 0.88, 1.00, 0.92, 0.72, 0.48];
    private readonly double[] _visLevels = new double[6];

    private IDisposable? _telemetrySubscription;
    private DynamicIslandConfig _effectiveConfig = new();
    private bool _isExpanded;
    private bool _isTemporarilySuppressed;
    private bool _isShowing;
    private bool _isPointerHovering;
    private bool _isDragOverActive;
    private DateTimeOffset _expandedAtUtc;
    private DateTimeOffset _lastWheelSwitchUtc;
    private int _compactLensIndex;
    private int _visTickCount;
    private IDisposable? _outsideClickHook;
    private bool _hasCustomDraggedPos;
    private bool _isCompactPointerDown;
    private bool _isCompactDragging;
    private POINT _compactDragStartCursor;
    private PointInt32 _compactDragStartWinPos;
    private bool _allowClose;
    private string _activeTab = "Live";
    private bool _tactileAnimationsInitialized;
    private bool _wasDropBadgeVisible;
    private bool _wasExtraBadgeVisible;
    private bool _wasPrivacyDotVisible;
    private bool _isLiquidGlassActive;
    private bool _liquidSheenRunning;
    private string? _lastPrimaryActivityId;
    private string? _lastThumbSignature;
    private BitmapImage? _cachedThumbBitmap;
    private DateTimeOffset _mediaAnchorUtc = DateTimeOffset.UtcNow;
    private TimeSpan _mediaAnchorPosition = TimeSpan.Zero;
    private readonly Random _rng = new();

    public DynamicIslandWindow(DynamicIslandService service, IDiagnosticLogger logger)
    {
        _service = service;
        _logger = logger;

        InitializeComponent();

        _hwnd = WindowNative.GetWindowHandle(this);
        ConfigureBorderlessTransparentWindow();

        _visualizerTimer = DispatcherQueue.CreateTimer();
        _visualizerTimer.Interval = TimeSpan.FromMilliseconds(33);
        _visualizerTimer.Tick += (_, _) => UpdateVisualizerBars();

        _liquidRefreshTimer = DispatcherQueue.CreateTimer();
        _liquidRefreshTimer.Interval = TimeSpan.FromMilliseconds(180);
        _liquidRefreshTimer.Tick += (_, _) =>
        {
            if (_isShowing && _isLiquidGlassActive)
            {
                Helpers.LiquidGlassPhysicsRenderer.EnsureWallpaperCacheLoadedAsync();
                RefreshLiquidGlassFrame(resampleWallpaper: true);
            }
        };

        _hoverExpandTimer = DispatcherQueue.CreateTimer();
        _hoverExpandTimer.IsRepeating = false;
        _hoverExpandTimer.Interval = TimeSpan.FromMilliseconds(170);
        _hoverExpandTimer.Tick += (_, _) =>
        {
            if (_isShowing && !_isExpanded && _isPointerHovering && _effectiveConfig.ExpandOnHover && !_isCompactDragging)
            {
                ExpandToPreferredLensTab();
            }
        };

        _suppressionTimer = DispatcherQueue.CreateTimer();
        _suppressionTimer.Interval = TimeSpan.FromMilliseconds(1500);
        _suppressionTimer.Tick += (_, _) => EvaluateSuppression();

        _autoCollapseTimer = DispatcherQueue.CreateTimer();
        _autoCollapseTimer.IsRepeating = false;
        _autoCollapseTimer.Tick += (_, _) => SetExpanded(false);

        _idleClockTimer = DispatcherQueue.CreateTimer();
        _idleClockTimer.Interval = TimeSpan.FromSeconds(1);
        _idleClockTimer.Tick += (_, _) =>
        {
            if (!_isShowing) return;
            if (!_isExpanded && _service.ActivityEngine.PrimaryActivity is null)
            {
                RefreshCompactIdleLabel();
            }
            else if (_isExpanded && IdleCommandDeck.Visibility == Visibility.Visible)
            {
                IdleClockLargeText.Text = App.Services.DesktopShell?.Use24HourClock == true
                    ? DateTime.Now.ToString("HH:mm")
                    : DateTime.Now.ToString("h:mm tt");
            }
        };

        RootGrid.Loaded += (_, _) =>
        {
            if (!_tactileAnimationsInitialized)
            {
                _tactileAnimationsInitialized = true;
                IslandMotionHelper.AttachTactilePopToAllButtons(RootGrid, () => _effectiveConfig.ExpansionSpeed);
                IslandMotionHelper.AttachTactilePop(CompactView, () => _effectiveConfig.ExpansionSpeed, pressScale: 0.95f, hoverScale: 1.025f);
            }

            if (_isShowing)
            {
                ApplyAppearance();
                PositionAndResizeWindow();
                RefreshAllContent();
            }
        };

        _service.ActivityEngine.ActivitiesChanged += OnActivitiesChanged;
        _service.MediaProvider.MediaChanged += OnMediaChanged;
        _service.TimerEngine.StateChanged += OnTimerStateChanged;
        _service.ClipboardMonitor.HistoryChanged += OnClipboardChanged;
        _service.DropZoneService.ItemsChanged += OnDropZoneChanged;
        _service.SharedMonitor.SnapshotUpdated += OnTelemetryUpdated;
        _service.WingetUpdatesChanged += (_, _) => DispatcherQueue.TryEnqueue(RefreshAllContent);
        LrcLyricsHelper.LyricsChanged += (_, _) => DispatcherQueue.TryEnqueue(RefreshAllContent);

        Activated += OnWindowActivated;
        AppWindow.Closing += OnAppWindowClosing;
    }

    public void ShowIsland(DynamicIslandConfig config)
    {
        _effectiveConfig = config;
        _isTemporarilySuppressed = false;
        _isShowing = true;
        ApplyAppearance();
        PositionAndResizeWindow();
        SwitchExpandedTab(_activeTab);
        AppWindow.Show(false);
        var isBottom = _effectiveConfig.Anchor == IslandAnchorPosition.BottomCenter;
        IslandMotionHelper.AnimatePopIn(
            IslandCapsule,
            _effectiveConfig.ExpansionSpeed,
            startScale: 0.84f,
            offsetY: isBottom ? 8f : -8f,
            centerTop: !isBottom);
        _suppressionTimer.Start();
        _idleClockTimer.Start();
        if (_isLiquidGlassActive) _liquidRefreshTimer.Start();
        RefreshAllContent();
        _ = LoadShortcutsAsync();
    }

    public void HideIsland()
    {
        _isShowing = false;
        _isExpanded = false;
        UninstallOutsideClickHook();
        _hoverExpandTimer.Stop();
        _visualizerTimer.Stop();
        _suppressionTimer.Stop();
        _autoCollapseTimer.Stop();
        _idleClockTimer.Stop();
        _liquidRefreshTimer.Stop();
        ReleaseTelemetrySubscription();
        ActivitiesContainer.Children.Clear();
        AppWindow.Hide();
        ProcessMemoryOptimizer.TrimWorkingSet(includeGcCollect: true, compactLargeObjectHeap: false);
    }

    public void SetExpanded(bool expand)
    {
        _hoverExpandTimer.Stop();
        _isExpanded = expand;
        FloatingWindowHelper.SetNoActivate(_hwnd, !expand);
        CompactView.Visibility = expand ? Visibility.Collapsed : Visibility.Visible;
        ExpandedView.Visibility = expand ? Visibility.Visible : Visibility.Collapsed;

        ApplyAppearance();
        PositionAndResizeWindow();

        var isBottom = _effectiveConfig.Anchor == IslandAnchorPosition.BottomCenter;
        var morphW = expand ? _effectiveConfig.ExpandedWidth : _effectiveConfig.CompactWidth;
        var morphH = expand ? _effectiveConfig.ExpandedHeight : _effectiveConfig.CompactHeight;
        IslandMotionHelper.AnimateMorphSettle(IslandCapsule, _effectiveConfig.ExpansionSpeed, expanding: expand, anchorBottom: isBottom, knownWidth: morphW, knownHeight: morphH, fluidGlassPhysics: _isLiquidGlassActive);

        if (expand)
        {
            _expandedAtUtc = DateTimeOffset.UtcNow;
            SwitchExpandedTab(_activeTab);
            RefreshExpandedContent();
            RestartAutoCollapseTimer();
            UpdateTelemetrySubscription();
            if (_activeTab == "Mixer") _ = RefreshMixerAndBluetoothAsync();
            if (_activeTab == "Files") RefreshDropZoneUi();
            IslandMotionHelper.AnimateOpacityFadeIn(ExpandedView, _effectiveConfig.ExpansionSpeed, durationMs: 145);
            InstallOutsideClickHook();
            Activate();
        }
        else
        {
            UninstallOutsideClickHook();
            _isDragOverActive = false;
            _activeTab = "Live";
            ReleaseTelemetrySubscription();
            _autoCollapseTimer.Stop();
            SwitchExpandedTab("Live");
            RefreshAllContent();
            IslandMotionHelper.AnimateOpacityFadeIn(CompactView, _effectiveConfig.ExpansionSpeed, durationMs: 130);
        }
    }

    private void InstallOutsideClickHook()
    {
        _outsideClickHook ??= FloatingWindowHelper.AttachOutsideClickDetector(
            _hwnd,
            () => _isExpanded && !_effectiveConfig.PinExpanded && !_isDragOverActive && (DateTimeOffset.UtcNow - _expandedAtUtc).TotalMilliseconds >= 180,
            () => DispatcherQueue.TryEnqueue(() =>
            {
                if (_isExpanded && !_effectiveConfig.PinExpanded && !_isDragOverActive)
                {
                    _service.ToggleExpanded(false);
                }
            }));
    }

    private void UninstallOutsideClickHook()
    {
        _outsideClickHook?.Dispose();
        _outsideClickHook = null;
    }

    private void OnWindowActivated(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState == WindowActivationState.Deactivated &&
            _isExpanded &&
            !_isDragOverActive &&
            (DateTimeOffset.UtcNow - _expandedAtUtc).TotalMilliseconds >= 200)
        {
            _service.ToggleExpanded(false);
        }
    }

    public void RefreshAppearanceFromConfig()
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            var prev = _effectiveConfig;
            var next = _service.GetEffectiveConfig();
            if (prev.Anchor != next.Anchor ||
                prev.MonitorIndex != next.MonitorIndex ||
                Math.Abs(prev.OffsetX - next.OffsetX) > 0.01 ||
                Math.Abs(prev.OffsetY - next.OffsetY) > 0.01)
            {
                _hasCustomDraggedPos = false;
            }

            _effectiveConfig = next;
            if (_isShowing)
            {
                ApplyAppearance();
                PositionAndResizeWindow();
                RefreshAllContent();
            }
        });
    }

    public void AllowShutdownClose() => _allowClose = true;

    private void ConfigureBorderlessTransparentWindow() =>
        WindowChromeUtility.ConfigureFloatingToolWindow(AppWindow, _hwnd, isAlwaysOnTop: true);

    private static FloatingShell.ResolvedShellPalette? ResolveShellPaletteIfFollowing(DynamicIslandConfig cfg) =>
        cfg.FollowActiveTheme
            ? FloatingShell.ShellThemePalette.Resolve(App.Services.ThemeEngine.ActiveTheme)
            : null;

    private static (bool IsLight, Color Bg, Color Border, Color Accent, Color ReadableAccent, Color PrimaryText, Color SecondaryText, Color MutedText, Color IconColor, Color SubCardBg, Color SubCardBorder) ResolvePalette(DynamicIslandConfig cfg)
    {
        if (cfg.FollowActiveTheme)
        {
            var sp = FloatingShell.ShellThemePalette.Resolve(App.Services.ThemeEngine.ActiveTheme);
            var subBorder = sp.IsLight
                ? ColorConversionHelper.WithOpacity(sp.BorderColor, 0.45)
                : ColorConversionHelper.WithOpacity(sp.BorderColor, 0.38);
            return (sp.IsLight, sp.SurfaceBg, sp.BorderColor, sp.AccentColor, sp.ReadableAccent, sp.PrimaryText, sp.SecondaryText, sp.MutedText, sp.PrimaryText, sp.CardBg, subBorder);
        }

        var bg = ColorConversionHelper.ParseHexColor(cfg.BackgroundHex, Color.FromArgb(255, 6, 6, 8));
        var isLight = ColorConversionHelper.IsLightColor(bg);
        var border = ColorConversionHelper.ParseHexColor(
            cfg.BorderHex,
            isLight ? Color.FromArgb(255, 198, 198, 206) : Color.FromArgb(255, 46, 46, 54));
        var accent = ColorConversionHelper.ParseHexColor(cfg.AccentHex, Color.FromArgb(255, 215, 25, 32));
        var primaryText = ColorConversionHelper.ParseHexColor(
            cfg.TextHex,
            isLight ? Color.FromArgb(255, 18, 18, 22) : Color.FromArgb(255, 246, 246, 248));
        var readableAccent = ColorConversionHelper.EnsureReadableAccent(accent, isLight);
        var secondaryText = ColorConversionHelper.ParseHexColor(
            cfg.SecondaryTextHex,
            isLight ? Color.FromArgb(255, 72, 72, 82) : Color.FromArgb(255, 164, 164, 174));
        var mutedText = ColorConversionHelper.WithOpacity(secondaryText, 0.80);
        var iconColor = ColorConversionHelper.ParseHexColor(cfg.IconHex, primaryText);
        var subCardBg = isLight
            ? ColorConversionHelper.Blend(bg, Color.FromArgb(255, 0, 0, 0), 0.05)
            : ColorConversionHelper.Blend(bg, Color.FromArgb(255, 255, 255, 255), 0.06);
        var subCardBorder = ColorConversionHelper.WithOpacity(border, isLight ? 0.50 : 0.65);

        return (isLight, bg, border, accent, readableAccent, primaryText, secondaryText, mutedText, iconColor, subCardBg, subCardBorder);
    }

    private void ApplyCompactSlotLayout(DynamicIslandConfig cfg)
    {
        MoveToSlot(CompactOrbGroup, cfg.OrbSlot);
        MoveToSlot(CompactArtGlyphGroup, cfg.ArtGlyphSlot);
        MoveToSlot(CompactTitleText, cfg.TitleClockSlot);
        MoveToSlot(CompactDateBadgeGroup, cfg.DateBadgeSlot);
        MoveToSlot(CompactVisualizerPanel, cfg.VisualizerSlot);

        // Keep vertical center alignment when slot panels have elements; collapse empty slots to avoid dead padding.
        CompactLeftSlot.Visibility = CompactLeftSlot.Children.Any(c => c.Visibility == Visibility.Visible) || HasNonHiddenSlot(cfg, IslandSlotPosition.Left)
            ? Visibility.Visible : Visibility.Collapsed;
        CompactRightSlot.Visibility = CompactRightSlot.Children.Any(c => c.Visibility == Visibility.Visible) || HasNonHiddenSlot(cfg, IslandSlotPosition.Right)
            ? Visibility.Visible : Visibility.Collapsed;
    }

    private static bool HasNonHiddenSlot(DynamicIslandConfig cfg, IslandSlotPosition pos) =>
        cfg.OrbSlot == pos || cfg.ArtGlyphSlot == pos || cfg.TitleClockSlot == pos || cfg.DateBadgeSlot == pos || cfg.VisualizerSlot == pos;

    private void MoveToSlot(FrameworkElement element, IslandSlotPosition slot)
    {
        if (slot == IslandSlotPosition.Hidden)
        {
            element.Visibility = Visibility.Collapsed;
            return;
        }

        if (element == CompactOrbGroup || element == CompactArtGlyphGroup || element == CompactTitleText || element == CompactDateBadgeGroup)
        {
            element.Visibility = Visibility.Visible;
        }

        var target = slot switch
        {
            IslandSlotPosition.Left => CompactLeftSlot,
            IslandSlotPosition.Right => CompactRightSlot,
            _ => CompactCenterSlot
        };

        if (target.Children.Contains(element))
        {
            return;
        }

        CompactLeftSlot.Children.Remove(element);
        CompactCenterSlot.Children.Remove(element);
        CompactRightSlot.Children.Remove(element);
        target.Children.Add(element);
    }

    private void ApplyExpandedTabBarPlacement(bool barOnTop)
    {
        ExpandedRow0.Height = barOnTop ? GridLength.Auto : new GridLength(1, GridUnitType.Star);
        ExpandedRow1.Height = barOnTop ? new GridLength(1, GridUnitType.Star) : GridLength.Auto;

        var contentRow = barOnTop ? 1 : 0;
        var barRow = barOnTop ? 0 : 1;

        Grid.SetRow(LiveTabPanel, contentRow);
        Grid.SetRow(MixerTabPanel, contentRow);
        Grid.SetRow(FilesTabPanel, contentRow);
        Grid.SetRow(StatsTabPanel, contentRow);
        Grid.SetRow(ToolsTabPanel, contentRow);
        Grid.SetRow(SegmentedTrackBorder, barRow);
    }

    private void ApplyAppearance()
    {
        var cfg = _effectiveConfig;
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsAlwaysOnTop = cfg.AlwaysOnTop;
        }

        var p = ResolvePalette(cfg);
        var shellPalette = cfg.FollowActiveTheme
            ? FloatingShell.ShellThemePalette.Resolve(App.Services.ThemeEngine.ActiveTheme)
            : null;
        var isLiquidGlass = shellPalette?.StylePreset == Core.Models.ShellStylePreset.Glass
                            || cfg.VisualStyle == IslandVisualStyle.GlassCapsule;
        _isLiquidGlassActive = isLiquidGlass;
        RootGrid.RequestedTheme = p.IsLight ? ElementTheme.Light : ElementTheme.Dark;

        if (isLiquidGlass)
        {
            // Zero XAML border/fill so ONLY the anti-aliased SDF optical refraction + Fresnel rim renders (zero boxy corners!).
            IslandCapsule.Background = new SolidColorBrush(Colors.Transparent);
            IslandCapsule.BorderBrush = null;
            LiquidLensImage.Visibility = Visibility.Visible;
            if (_isShowing && !_liquidRefreshTimer.IsRunning) _liquidRefreshTimer.Start();
            MediaCard.CornerRadius = new CornerRadius(18);
            MediaCard.Background = AvoraDesignSystem.CreatePrimaryCardBrush(p.IsLight);
            MediaCard.BorderBrush = AvoraDesignSystem.CreateFresnelBorderBrush(p.IsLight, hover: false);
            MediaCard.BorderThickness = new Thickness(0.95);
        }
        else
        {
            _liquidRefreshTimer.Stop();
            LiquidLensImage.Visibility = Visibility.Collapsed;
            LiquidLensImage.Source = null;
            IslandCapsule.Background = new SolidColorBrush(ColorConversionHelper.WithOpacity(p.Bg, _isPointerHovering ? Math.Min(1.0, cfg.Opacity + 0.04) : cfg.Opacity));
            IslandCapsule.BorderBrush = _isPointerHovering
                ? new SolidColorBrush(ColorConversionHelper.WithOpacity(p.ReadableAccent, 0.85))
                : new SolidColorBrush(p.Border);
            MediaCard.Background = new LinearGradientBrush
            {
                StartPoint = new Windows.Foundation.Point(0, 0),
                EndPoint = new Windows.Foundation.Point(1, 1),
                GradientStops =
                {
                    new GradientStop { Color = Color.FromArgb(230, 8, 8, 10), Offset = 0.0 },
                    new GradientStop { Color = Color.FromArgb(238, 18, 18, 22), Offset = 0.55 },
                    new GradientStop { Color = Color.FromArgb(245, 6, 6, 8), Offset = 1.0 }
                }
            };
        }
        var isBloomNotch = cfg.VisualStyle == IslandVisualStyle.BloomNotch && cfg.Anchor != IslandAnchorPosition.BottomCenter;
        IslandCapsule.BorderThickness = isLiquidGlass
            ? new Thickness(0)
            : (isBloomNotch ? new Thickness(1, 0, 1, 1) : new Thickness(1.0));
        var radius = _isExpanded
            ? Math.Clamp(Math.Max(cfg.CornerRadius, 22), 12, 28)
            : Math.Clamp(isLiquidGlass ? Math.Max(cfg.CornerRadius, Math.Min(28, cfg.CompactHeight / 2.0)) : cfg.CornerRadius, 8, 28);
        IslandCapsule.CornerRadius = isBloomNotch
            ? new CornerRadius(0, 0, radius, radius)
            : new CornerRadius(radius);

        // Toggle living optical Liquid Glass layers (0% CPU via GPU Composition!)
        var liquidCorner = isBloomNotch ? new CornerRadius(0, 0, Math.Max(0, radius - 1), Math.Max(0, radius - 1)) : new CornerRadius(Math.Max(0, radius - 1));
        LiquidOpticalLayer.Visibility = isLiquidGlass ? Visibility.Visible : Visibility.Collapsed;
        var capW = _isExpanded ? cfg.ExpandedWidth : cfg.CompactWidth;
        var capH = _isExpanded ? cfg.ExpandedHeight : cfg.CompactHeight;
        IslandMotionHelper.ApplyRoundedClip(LiquidOpticalLayer, Math.Max(0, capW), Math.Max(0, capH), Math.Max(0, radius), isLiquidGlass);
        if (isLiquidGlass)
        {
            LiquidMeniscusOverlay.Visibility = Visibility.Collapsed; // Rendered analytically inside LiquidLensImage now!
            LiquidSpecOverlay.CornerRadius = liquidCorner;
            LiquidSpecOverlay.Background = FloatingShell.ShellThemePalette.BuildLiquidSpecBrush(p.IsLight, new Windows.Foundation.Point(0.28, 0.22), _isPointerHovering);

            var reduceMotion = cfg.ExpansionSpeed == IslandExpansionSpeed.ReducedMotion;
            if (!_liquidSheenRunning && !reduceMotion)
            {
                _liquidSheenRunning = true;
                IslandMotionHelper.StartLiquidSheenDrift(LiquidCausticStreak, enabled: true, travelX: (float)(_isExpanded ? 175 : 85));
            }
            else if (reduceMotion && _liquidSheenRunning)
            {
                _liquidSheenRunning = false;
                IslandMotionHelper.StartLiquidSheenDrift(LiquidCausticStreak, enabled: false);
            }
        }
        else if (_liquidSheenRunning)
        {
            _liquidSheenRunning = false;
            IslandMotionHelper.StartLiquidSheenDrift(LiquidCausticStreak, enabled: false);
        }

        SyncLiquidGlassState(isLiquidGlass);

        var primaryBrush = new SolidColorBrush(p.PrimaryText);
        var secondaryBrush = new SolidColorBrush(p.SecondaryText);
        var mutedBrush = new SolidColorBrush(p.MutedText);
        var iconBrush = new SolidColorBrush(p.IconColor);
        var readableAccentBrush = new SolidColorBrush(p.ReadableAccent);
        var accentFillBrush = new SolidColorBrush(p.Accent);
        var accentFillFgBrush = new SolidColorBrush(ColorConversionHelper.IsLightColor(p.Accent)
            ? Color.FromArgb(255, 14, 14, 18)
            : Color.FromArgb(255, 248, 248, 250));
        var glassPalette = isLiquidGlass
            ? (shellPalette?.StylePreset == Core.Models.ShellStylePreset.Glass
                ? shellPalette
                : FloatingShell.ShellThemePalette.Resolve(App.Services.ThemeEngine.ActiveTheme, Core.Models.ShellStylePreset.Glass))
            : null;
        Brush subBgBrush = glassPalette is not null ? glassPalette.CardBrush : new SolidColorBrush(p.SubCardBg);
        Brush subBorderBrush = glassPalette is not null ? glassPalette.BorderBrush : new SolidColorBrush(p.SubCardBorder);
        var subtleChipBg = new SolidColorBrush(p.IsLight ? Color.FromArgb(20, 0, 0, 0) : Color.FromArgb(24, 255, 255, 255));

        ApplyCompactSlotLayout(cfg);
        ApplyExpandedTabBarPlacement(cfg.ExpandedTabBarTop);

        CompactTitleText.FontFamily = new FontFamily(string.IsNullOrWhiteSpace(cfg.FontFamily) ? "Segoe UI Variable Text" : cfg.FontFamily);
        CompactTitleText.FontSize = Math.Clamp(cfg.FontSize - 1, 10, 15);
        var glassInk = new SolidColorBrush(p.IsLight ? AvoraDesignSystem.LightTextPrimary : AvoraDesignSystem.DarkTextPrimary);
        var glassSubInk = new SolidColorBrush(p.IsLight ? AvoraDesignSystem.LightTextSecondary : AvoraDesignSystem.DarkTextSecondary);
        CompactTitleText.Foreground = isLiquidGlass ? glassInk : primaryBrush;
        CompactGlyphIcon.Foreground = isLiquidGlass ? glassInk : (cfg.FollowActiveTheme ? readableAccentBrush : iconBrush);
        CompactUpdatesGlyph.Foreground = isLiquidGlass ? glassInk : iconBrush;
        CompactIdleOrbOuter.Background = isLiquidGlass
            ? AvoraDesignSystem.CreateControlWellBrush(p.IsLight)
            : new SolidColorBrush(ColorConversionHelper.WithOpacity(p.Accent, 0.28));
        CompactIdleOrbOuter.BorderBrush = isLiquidGlass
            ? AvoraDesignSystem.CreateFresnelBorderBrush(p.IsLight)
            : new SolidColorBrush(ColorConversionHelper.WithOpacity(p.ReadableAccent, 0.45));
        CompactIdleOrbInner.Background = isLiquidGlass
            ? new SolidColorBrush(p.IsLight ? AvoraDesignSystem.LightAccent : AvoraDesignSystem.DarkAccent)
            : readableAccentBrush;
        CompactIdleDateBadge.Background = isLiquidGlass
            ? AvoraDesignSystem.CreateControlWellBrush(p.IsLight)
            : subtleChipBg;
        CompactIdleDateText.Foreground = isLiquidGlass ? glassSubInk : secondaryBrush;

        CompactExtraCountBadge.Background = accentFillBrush;
        CompactExtraCountText.Foreground = accentFillFgBrush;
        CompactUpdatesButton.Background = subtleChipBg;
        CompactUpdatesButton.Foreground = primaryBrush;
        CompactDropCountBadge.Background = subtleChipBg;
        CompactDropCountBadge.BorderBrush = subBorderBrush;
        CompactDropCountBadge.BorderThickness = new Thickness(1);
        CompactDropCountText.Foreground = primaryBrush;

        SegmentedTrackBorder.Background = subtleChipBg;
        SegmentedTrackBorder.BorderBrush = subBorderBrush;
        ExpandedPrivacyPill.Background = accentFillBrush;
        ExpandedPrivacyText.Foreground = accentFillFgBrush;
        FocusQuickButton.Background = _service.FocusEngine.IsActive ? accentFillBrush : subtleChipBg;
        FocusQuickButton.Foreground = _service.FocusEngine.IsActive ? accentFillFgBrush : iconBrush;
        FocusQuickIcon.Foreground = _service.FocusEngine.IsActive ? accentFillFgBrush : iconBrush;
        CollapseButton.Background = subtleChipBg;
        CollapseButton.Foreground = iconBrush;
        CollapseIcon.Foreground = iconBrush;
        HideButton.Background = subtleChipBg;
        HideButton.Foreground = iconBrush;
        HideIcon.Foreground = iconBrush;

        foreach (var bar in new[] { VisBar1, VisBar2, VisBar3, VisBar4, VisBar5, VisBar6 })
        {
            bar.Background = readableAccentBrush;
        }

        MediaArtContainer.Background = new SolidColorBrush(ColorConversionHelper.WithOpacity(p.Accent, 0.25));
        MediaArtFallbackIcon.Foreground = iconBrush;
        MediaSourceIcon.Foreground = cfg.FollowActiveTheme ? readableAccentBrush : iconBrush;
        var media = _service.MediaProvider.Current;
        if (media.HasActiveSession && media.Duration.TotalSeconds > 1 && IsModuleEnabled(IslandModuleId.MusicPlayer))
        {
            var livePos = GetLiveMediaPosition(media);
            var frac = Math.Clamp(livePos.TotalSeconds / media.Duration.TotalSeconds, 0, 1);
            var usableW = Math.Max(80, _effectiveConfig.CompactWidth - 16);
            CompactMediaProgressFill.Background = new SolidColorBrush(ResolvePalette(_effectiveConfig).ReadableAccent);
            CompactMediaProgressFill.Width = Math.Round(usableW * frac, 1);
            CompactMediaProgressFill.Visibility = Visibility.Visible;
        }
        else
        {
            CompactMediaProgressFill.Visibility = Visibility.Collapsed;
        }

        VinylCenterLabel.Fill = readableAccentBrush;
        MediaProgressFill.Background = readableAccentBrush;
        foreach (var bar in new[] { ExpVisBar1, ExpVisBar2, ExpVisBar3, ExpVisBar4, ExpVisBar5 })
        {
            bar.Background = readableAccentBrush;
        }
        MediaTitleText.Foreground = primaryBrush;
        MediaArtistText.Foreground = secondaryBrush;
        MediaElapsedText.Foreground = mutedBrush;
        MediaDurationText.Foreground = mutedBrush;
        PrevMediaButton.Background = subtleChipBg;
        PrevMediaButton.BorderBrush = subBorderBrush;
        PrevMediaButton.Foreground = iconBrush;
        PrevMediaIcon.Foreground = iconBrush;
        NextMediaButton.Background = subtleChipBg;
        NextMediaButton.BorderBrush = subBorderBrush;
        NextMediaButton.Foreground = iconBrush;
        NextMediaIcon.Foreground = iconBrush;
        PlayPauseHeroButton.Background = accentFillBrush;
        PlayPauseHeroButton.BorderBrush = new SolidColorBrush(p.ReadableAccent);
        PlayPauseGlyph.Foreground = accentFillFgBrush;
        ExpandFocusMediaButton.Background = subtleChipBg;
        ExpandFocusMediaButton.Foreground = iconBrush;
        ExpandFocusMediaIcon.Foreground = iconBrush;
        ExpandLyricsButton.Background = new SolidColorBrush(ColorConversionHelper.WithOpacity(p.Accent, 0.28));
        ExpandLyricsButton.Foreground = iconBrush;
        ExpandLyricsIcon.Foreground = iconBrush;

        IdleDropBanner.Background = subBgBrush;
        IdleDropBanner.BorderBrush = subBorderBrush;
        IdleDropIcon.Foreground = readableAccentBrush;
        IdleDropTitleText.Foreground = primaryBrush;
        IdleDropSubText.Foreground = mutedBrush;
        IdleClockLargeText.Foreground = secondaryBrush;

        UpdateIdleCommandTiles(p, primaryBrush, secondaryBrush, mutedBrush, subBgBrush, subBorderBrush, accentFillBrush, accentFillFgBrush);

        AudioOutputHeaderText.Foreground = primaryBrush;
        MixerEmptyText.Foreground = secondaryBrush;
        MixerDividerBorder.Background = subBorderBrush;
        BtSectionHeaderText.Foreground = primaryBrush;
        BtEmptyText.Foreground = secondaryBrush;
        FilesHeaderText.Foreground = secondaryBrush;

        foreach (var card in new[] { StatCardCpu, StatCardRam, StatCardBattery, StatCardNet, StatCardGpu, StatCardTemp, TimerCard })
        {
            card.Background = subBgBrush;
            card.BorderBrush = subBorderBrush;
        }

        foreach (var lbl in new[] { MetricCpuLabel, MetricRamLabel, MetricBatteryLabel, MetricNetLabel, MetricGpuLabel, MetricTempLabel, QuickLaunchHeaderText, ClipboardHeaderText })
        {
            lbl.Foreground = secondaryBrush;
        }

        foreach (var val in new[] { MetricCpuText, MetricRamText, MetricBatteryText, MetricNetDownText, MetricGpuText, MetricTempText, TimerDisplayText })
        {
            val.Foreground = primaryBrush;
        }

        foreach (var sub in new[] { MetricRamSubText, MetricBatterySubText, MetricNetUpText, MetricTempSubText })
        {
            sub.Foreground = mutedBrush;
        }

        CalcResultText.Foreground = secondaryBrush;

        if (_isExpanded)
        {
            UpdateTabButtonStyles(_activeTab);
        }
    }

    private void UpdateIdleCommandTiles(
        (bool IsLight, Color Bg, Color Border, Color Accent, Color ReadableAccent, Color PrimaryText, Color SecondaryText, Color MutedText, Color IconColor, Color SubCardBg, Color SubCardBorder) p,
        SolidColorBrush primaryBrush,
        SolidColorBrush secondaryBrush,
        SolidColorBrush mutedBrush,
        Brush subBgBrush,
        Brush subBorderBrush,
        SolidColorBrush accentFillBrush,
        SolidColorBrush accentFillFgBrush)
    {
        var iconBrush = new SolidColorBrush(p.IconColor);
        var focusOn = _service.FocusEngine.IsActive;
        IdleFocusTileButton.Background = focusOn ? accentFillBrush : subBgBrush;
        IdleFocusTileButton.BorderBrush = focusOn ? new SolidColorBrush(p.ReadableAccent) : subBorderBrush;
        IdleFocusTileIcon.Foreground = focusOn ? accentFillFgBrush : iconBrush;
        IdleFocusTileTitle.Foreground = focusOn ? accentFillFgBrush : primaryBrush;
        IdleFocusTileTitle.Text = focusOn ? "Focus On" : "Focus";
        IdleFocusTileSub.Foreground = focusOn ? accentFillFgBrush : mutedBrush;
        IdleFocusTileSub.Text = focusOn ? "Alerts muted" : "Mute alerts";

        IdleTimerTileButton.Background = subBgBrush;
        IdleTimerTileButton.BorderBrush = subBorderBrush;
        IdleTimerTileIcon.Foreground = iconBrush;
        IdleTimerTileTitle.Foreground = primaryBrush;
        IdleTimerTileSub.Foreground = mutedBrush;

        IdleSnipTileButton.Background = subBgBrush;
        IdleSnipTileButton.BorderBrush = subBorderBrush;
        IdleSnipTileIcon.Foreground = iconBrush;
        IdleSnipTileTitle.Foreground = primaryBrush;
        IdleSnipTileSub.Foreground = mutedBrush;
    }

    public void RefreshDisplayLayout() => PositionAndResizeWindow();

    private void PositionAndResizeWindow()
    {
        var cfg = _effectiveConfig;
        var scale = WindowChromeUtility.GetScaleForWindow(_hwnd, RootGrid.XamlRoot);

        var widthDip = _isExpanded ? cfg.ExpandedWidth : cfg.CompactWidth;
        var heightDip = _isExpanded ? cfg.ExpandedHeight : cfg.CompactHeight;

        var pxWidth = Math.Max(140, (int)Math.Round(widthDip * scale));
        var pxHeight = Math.Max(26, (int)Math.Round(heightDip * scale));

        var areas = Helpers.WindowChromeUtility.GetOrderedDisplayAreas();
        var targetArea = areas.Count > 0
            ? areas[Math.Clamp(cfg.MonitorIndex, 0, areas.Count - 1)]
            : DisplayArea.Primary;

        var work = targetArea.WorkArea;
        var offsetX = (int)Math.Round(cfg.OffsetX * scale);
        var offsetY = (int)Math.Round(cfg.OffsetY * scale);

        int x;
        int y;
        if (_hasCustomDraggedPos)
        {
            x = AppWindow.Position.X;
            y = AppWindow.Position.Y;
        }
        else
        {
            x = cfg.Anchor switch
            {
                IslandAnchorPosition.TopLeft => work.X + 16 + offsetX,
                IslandAnchorPosition.TopRight => work.X + work.Width - pxWidth - 16 + offsetX,
                _ => work.X + (work.Width - pxWidth) / 2 + offsetX
            };

            y = cfg.Anchor == IslandAnchorPosition.BottomCenter
                ? work.Y + work.Height - pxHeight - 12 - offsetY
                : (cfg.VisualStyle == IslandVisualStyle.BloomNotch ? work.Y : work.Y + offsetY);
        }

        x = Math.Clamp(x, work.X, Math.Max(work.X, work.X + work.Width - pxWidth));
        y = Math.Clamp(y, work.Y, Math.Max(work.Y, work.Y + work.Height - pxHeight));

        AppWindow.MoveAndResize(new RectInt32(x, y, pxWidth, pxHeight));
        SyncLiquidGlassState(_isLiquidGlassActive);
        if (_isLiquidGlassActive) RefreshLiquidGlassFrame(resampleWallpaper: true);
        var compactHPx = Math.Max(26, (int)Math.Round(cfg.CompactHeight * scale));
        App.Services.DesktopShell?.RepositionTopBarsAroundIsland(x, x + pxWidth, y, scale, compactHPx);
    }

    private void SyncLiquidGlassState(bool enabled)
    {
        if (_hwnd == IntPtr.Zero) return;
        // Always keep the Dynamic Island & droplets 100% visible in screenshots (never WDA_EXCLUDEFROMCAPTURE).
        FloatingWindowHelper.EnsureScreenshotVisibleTransparency(_hwnd);

        if (enabled)
        {
            LiquidGlassPhysicsRenderer.EnsureWallpaperCacheLoadedAsync(() =>
                DispatcherQueue.TryEnqueue(() => RefreshLiquidGlassFrame(resampleWallpaper: true)));
            if (_isShowing && !_isTemporarilySuppressed)
            {
                RefreshLiquidGlassFrame(resampleWallpaper: true);
            }
        }
    }

    private void RefreshLiquidGlassFrame(bool resampleWallpaper)
    {
        if (!_isLiquidGlassActive || !_isShowing || _isTemporarilySuppressed || _hwnd == IntPtr.Zero)
        {
            return;
        }

        var cfg = _effectiveConfig;
        var scale = WindowChromeUtility.GetScaleForWindow(_hwnd, RootGrid.XamlRoot);
        var wDip = _isExpanded ? cfg.ExpandedWidth : cfg.CompactWidth;
        var hDip = _isExpanded ? cfg.ExpandedHeight : cfg.CompactHeight;
        var pxW = Math.Max(8.0, wDip * scale);
        var pxH = Math.Max(8.0, hDip * scale);
        var renderW = Math.Max(80, Math.Min(392, (int)Math.Round(wDip * (_isExpanded ? 0.85 : 1.5))));
        var renderH = Math.Max(32, Math.Min(240, (int)Math.Round(hDip * (_isExpanded ? 0.85 : 1.5))));
        var radiusDip = _isExpanded
            ? Math.Clamp(Math.Max(cfg.CornerRadius, 22), 12, 28)
            : Math.Clamp(Math.Max(cfg.CornerRadius, Math.Min(28, cfg.CompactHeight / 2.0)), 8, 28);
        var renderRadius = (float)(radiusDip * (renderW / wDip));
        var isLight = ResolvePalette(cfg).IsLight;

        var areas = Helpers.WindowChromeUtility.GetOrderedDisplayAreas();
        var targetArea = areas.Count > 0
            ? areas[Math.Clamp(cfg.MonitorIndex, 0, areas.Count - 1)]
            : DisplayArea.Primary;
        var outer = targetArea.OuterBounds;
        var normX = Math.Clamp((AppWindow.Position.X - outer.X) / (double)Math.Max(1, outer.Width), 0.0, 0.99);
        var normY = Math.Clamp((AppWindow.Position.Y - outer.Y) / (double)Math.Max(1, outer.Height), 0.0, 0.99);
        var normW = Math.Clamp(pxW / Math.Max(1, outer.Width), 0.01, 1.0 - normX);
        var normH = Math.Clamp(pxH / Math.Max(1, outer.Height), 0.01, 1.0 - normY);

        var ok = resampleWallpaper
            ? _liquidRenderer.RenderFromWallpaperRegion(
                normX, normY, normW, normH,
                renderW, renderH,
                renderRadius,
                isLight,
                _liquidLightX,
                _liquidLightY,
                refractionStrength: _isExpanded ? 0.94f : 1.18f,
                blurRadius: _isExpanded ? 9 : 4,
                screenX: AppWindow.Position.X,
                screenY: AppWindow.Position.Y,
                screenW: (int)Math.Round(pxW),
                screenH: (int)Math.Round(pxH))
            : _liquidRenderer.UpdateLightingOnly(
                renderW, renderH,
                renderRadius,
                isLight,
                _liquidLightX,
                _liquidLightY,
                refractionStrength: _isExpanded ? 1.15f : 1.35f);

        if (ok && _liquidRenderer.Bitmap is { } bmp && !ReferenceEquals(LiquidLensImage.Source, bmp))
        {
            LiquidLensImage.Source = bmp;
        }

        if (ok)
        {
            ApplyAdaptiveGlassTint(_liquidRenderer.LastAverageColor, isLight);
        }
    }

    private void ApplyAdaptiveGlassTint((byte R, byte G, byte B) avg, bool isLight)
    {
        var delta = Math.Abs(avg.R - _lastAppliedBgAvg.R)
                  + Math.Abs(avg.G - _lastAppliedBgAvg.G)
                  + Math.Abs(avg.B - _lastAppliedBgAvg.B);
        if (delta < 8) return;
        _lastAppliedBgAvg = avg;

        // Subtle luminous adaptive tint matching the live window/wallpaper color directly behind the Island
        var tintColor = Color.FromArgb(isLight ? (byte)76 : (byte)88, avg.R, avg.G, avg.B);
        var edgeColor = Color.FromArgb(isLight ? (byte)130 : (byte)120,
            (byte)Math.Min(255, avg.R + 48),
            (byte)Math.Min(255, avg.G + 48),
            (byte)Math.Min(255, avg.B + 48));

        CompactIdleDateBadge.Background = new SolidColorBrush(tintColor);
        CompactIdleDateBadge.BorderBrush = new SolidColorBrush(edgeColor);
        CompactIdleDateBadge.BorderThickness = new Thickness(0.8);

        LiquidMeniscusOverlay.Background = new LinearGradientBrush
        {
            StartPoint = new Windows.Foundation.Point(0, 0),
            EndPoint = new Windows.Foundation.Point(0, 1),
            GradientStops =
            {
                new GradientStop { Color = Color.FromArgb(isLight ? (byte)64 : (byte)54, avg.R, avg.G, avg.B), Offset = 0.0 },
                new GradientStop { Color = Color.FromArgb(0, avg.R, avg.G, avg.B), Offset = 1.0 }
            }
        };
    }

    private void EvaluateSuppression()
    {
        if (!_isShowing) return;

        var (shouldSuppress, reason) = _service.FullscreenMonitor.EvaluateSuppression(_effectiveConfig);
        if (shouldSuppress != _isTemporarilySuppressed)
        {
            _isTemporarilySuppressed = shouldSuppress;
            _service.ActivityEngine.SetEnvironmentalSuppression(shouldSuppress, reason);
            if (shouldSuppress) AppWindow.Hide();
            else AppWindow.Show(false);
        }
    }

    private void OnActivitiesChanged(object? sender, EventArgs e) => DispatcherQueue.TryEnqueue(RefreshAllContent);
    private void OnMediaChanged(object? sender, MediaSessionSnapshot e) => DispatcherQueue.TryEnqueue(() =>
    {
        _mediaAnchorUtc = DateTimeOffset.UtcNow;
        _mediaAnchorPosition = e.Position;
        RefreshAllContent();
    });
    private void OnClipboardChanged(object? sender, EventArgs e) => DispatcherQueue.TryEnqueue(RefreshClipboardUi);
    private void OnDropZoneChanged(object? sender, EventArgs e) => DispatcherQueue.TryEnqueue(() =>
    {
        RefreshAllContent();
        if (_isExpanded && _activeTab == "Files") RefreshDropZoneUi();
    });

    private void OnTimerStateChanged(object? sender, EventArgs e) => DispatcherQueue.TryEnqueue(() =>
    {
        TimerDisplayText.Text = TimerStopwatchEngine.FormatDuration(_service.TimerEngine.CurrentDisplayTime);
        TimerStartPauseBtn.Content = _service.TimerEngine.IsRunning ? "Pause" : "Start";
        if (_isShowing && !_isExpanded && CompactLenses[_compactLensIndex] == "Focus")
        {
            RefreshCompactIdleLabel();
        }
    });

    private void OnTelemetryUpdated(object? sender, SystemTelemetrySnapshot t) => DispatcherQueue.TryEnqueue(() =>
    {
        if (_isExpanded && _activeTab == "Stats") RenderTelemetry(t);
        else if (_isShowing && !_isExpanded && CompactLenses[_compactLensIndex] == "Vitals") RefreshCompactIdleLabel();
    });

    private void RefreshAllContent()
    {
        var primary = _service.ActivityEngine.PrimaryActivity;
        var all = _service.ActivityEngine.ActiveActivities;
        var privacy = _service.PrivacyMonitor.Current;
        var media = _service.MediaProvider.Current;
        var dropCount = _service.DropZoneService.Items.Count;

        if (_effectiveConfig.AutoHideWhenIdle && all.Count == 0 && dropCount == 0 && !_isExpanded && !privacy.IsMicrophoneActive && !privacy.IsCameraActive)
        {
            AppWindow.Hide();
            _visualizerTimer.Stop();
            return;
        }

        if (_isShowing && !_isTemporarilySuppressed) AppWindow.Show(false);

        var showPrivacyDot = privacy.IsMicrophoneActive || privacy.IsCameraActive;
        CompactPrivacyDot.Visibility = showPrivacyDot ? Visibility.Visible : Visibility.Collapsed;
        if (showPrivacyDot && !_wasPrivacyDotVisible)
        {
            IslandMotionHelper.AnimatePopIn(CompactPrivacyDot, _effectiveConfig.ExpansionSpeed, startScale: 0.4f, offsetY: 0f);
        }
        _wasPrivacyDotVisible = showPrivacyDot;

        if (primary is not null)
        {
            CompactTitleText.Text = _effectiveConfig.PrivacyRedactInNotifications && primary.Kind == ActivityKind.Notification
                ? $"{primary.SourceApp}: Notification"
                : primary.Title;
            CompactGlyphIcon.Glyph = primary.IconGlyph;
            if (!string.Equals(_lastPrimaryActivityId, primary.Id, StringComparison.Ordinal))
            {
                _lastPrimaryActivityId = primary.Id;
                IslandMotionHelper.AnimatePopIn(CompactTitleText, _effectiveConfig.ExpansionSpeed, startScale: 0.94f, offsetY: -3f);
            }
        }
        else
        {
            _lastPrimaryActivityId = null;
            RefreshCompactIdleLabel();
        }

        var showDropBadge = dropCount > 0;
        CompactDropCountBadge.Visibility = showDropBadge ? Visibility.Visible : Visibility.Collapsed;
        CompactDropCountText.Text = $"{dropCount}F";
        if (showDropBadge && !_wasDropBadgeVisible)
        {
            IslandMotionHelper.AnimatePopIn(CompactDropCountBadge, _effectiveConfig.ExpansionSpeed, startScale: 0.65f, offsetY: 0f);
        }
        _wasDropBadgeVisible = showDropBadge;

        var extraCount = Math.Max(0, all.Count - 1);
        var showExtraBadge = extraCount > 0;
        CompactExtraCountBadge.Visibility = showExtraBadge ? Visibility.Visible : Visibility.Collapsed;
        CompactExtraCountText.Text = $"+{extraCount}";
        if (showExtraBadge && !_wasExtraBadgeVisible)
        {
            IslandMotionHelper.AnimatePopIn(CompactExtraCountBadge, _effectiveConfig.ExpansionSpeed, startScale: 0.65f, offsetY: 0f);
        }
        _wasExtraBadgeVisible = showExtraBadge;

        var updCount = IsModuleEnabled(IslandModuleId.Updates) ? _service.CachedWingetUpdates.Count : 0;
        CompactUpdatesButton.Visibility = updCount > 0 ? Visibility.Visible : Visibility.Collapsed;
        CompactUpdatesText.Text = updCount.ToString();

        var showVis = IsModuleEnabled(IslandModuleId.AudioVisualizer) && _effectiveConfig.VisualizerSlot != IslandSlotPosition.Hidden && media.IsPlaying && _isShowing && !_isTemporarilySuppressed;
        CompactVisualizerPanel.Visibility = showVis ? Visibility.Visible : Visibility.Collapsed;
        if (showVis)
        {
            if (!_visualizerTimer.IsRunning) _visualizerTimer.Start();
        }
        else
        {
            _visualizerTimer.Stop();
        }

        CompactIdleDateBadge.Visibility = primary is null && dropCount == 0 && extraCount == 0 && updCount == 0 && !showVis && !_service.FocusEngine.IsActive
            ? Visibility.Visible
            : Visibility.Collapsed;

        var hasGlyphOrArt = primary is not null || _service.FocusEngine.IsActive || _compactLensIndex > 0;
        _ = UpdateThumbnailAsync(CompactThumbBorder, null, CompactGlyphIcon, CompactIdleOrbOuter, hasGlyphOrArt, primary?.Kind == ActivityKind.Music ? media.ThumbnailBytes : null);

        if (_isExpanded) RefreshExpandedContent();
    }

    private void RefreshExpandedContent()
    {
        var privacy = _service.PrivacyMonitor.Current;
        if (privacy.IsCameraActive || privacy.IsMicrophoneActive)
        {
            ExpandedPrivacyPill.Visibility = Visibility.Visible;
            ExpandedPrivacyText.Text = privacy.IsCameraActive ? "Cam" : "Mic";
            var fullPrivacyTip = privacy.IsCameraActive
                ? $"Camera active: {privacy.CameraAppName ?? "Active app"}"
                : $"Microphone active: {privacy.MicrophoneAppName ?? "Active app"}";
            ToolTipService.SetToolTip(ExpandedPrivacyPill, fullPrivacyTip);
        }
        else
        {
            ExpandedPrivacyPill.Visibility = Visibility.Collapsed;
        }

        var media = _service.MediaProvider.Current;
        if (media.HasActiveSession && IsModuleEnabled(IslandModuleId.MusicPlayer))
        {
            MediaCard.Visibility = Visibility.Visible;
            MediaTitleText.Text = media.Title;
            MediaArtistText.Text = string.IsNullOrWhiteSpace(media.Artist) ? media.SourceAppId : media.Artist;
            MediaSourceText.Text = FormatMediaSourceLabel(media.SourceAppId);
            PlayPauseGlyph.Glyph = media.IsPlaying ? "\uE769" : "\uE768";

            UpdateMediaTimelineVisuals(media);
            _ = LrcLyricsHelper.EnsureLyricsForTrackAsync(media.Title, media.Artist, media.AlbumTitle, media.Duration);
            RenderInlineLyrics(GetLiveMediaPosition(media));
            _ = UpdateExpandedAlbumArtAsync(media.ThumbnailBytes);
        }
        else
        {
            MediaCard.Visibility = Visibility.Collapsed;
        }

        ActivitiesContainer.Children.Clear();
        var nonMediaActivities = _service.ActivityEngine.ActiveActivities
            .Where(a => a.Kind != ActivityKind.Music)
            .Take(5)
            .ToList();

        foreach (var act in nonMediaActivities)
        {
            ActivitiesContainer.Children.Add(BuildActivityRow(act));
        }

        IdleCommandDeck.Visibility = MediaCard.Visibility == Visibility.Collapsed && nonMediaActivities.Count == 0
            ? Visibility.Visible
            : Visibility.Collapsed;
        IdleClockLargeText.Text = App.Services.DesktopShell?.Use24HourClock == true
            ? DateTime.Now.ToString("HH:mm")
            : DateTime.Now.ToString("h:mm tt");

        var p = ResolvePalette(_effectiveConfig);
        var shellPalette = ResolveShellPaletteIfFollowing(_effectiveConfig);
        var isLiquidGlass = shellPalette?.StylePreset == Core.Models.ShellStylePreset.Glass;
        var primaryBrush = new SolidColorBrush(p.PrimaryText);
        var secondaryBrush = new SolidColorBrush(p.SecondaryText);
        var mutedBrush = new SolidColorBrush(p.MutedText);
        var glassPalette = isLiquidGlass
            ? (shellPalette?.StylePreset == Core.Models.ShellStylePreset.Glass
                ? shellPalette
                : FloatingShell.ShellThemePalette.Resolve(App.Services.ThemeEngine.ActiveTheme, Core.Models.ShellStylePreset.Glass))
            : null;
        Brush subBgBrush = glassPalette is not null ? glassPalette.CardBrush : new SolidColorBrush(p.SubCardBg);
        Brush subBorderBrush = glassPalette is not null ? glassPalette.BorderBrush : new SolidColorBrush(p.SubCardBorder);
        var accentFillBrush = new SolidColorBrush(p.Accent);
        var accentFillFgBrush = isLiquidGlass
            ? shellPalette!.AccentFgBrush
            : new SolidColorBrush(ColorConversionHelper.IsLightColor(p.Accent)
                ? Color.FromArgb(255, 9, 37, 28)
                : Color.FromArgb(255, 248, 234, 220));
        Brush subtleChipBg = isLiquidGlass
            ? shellPalette!.PillIdleBrush
            : new SolidColorBrush(p.IsLight ? Color.FromArgb(24, 9, 37, 28) : Color.FromArgb(28, 243, 210, 175));
        FocusQuickButton.Background = _service.FocusEngine.IsActive ? accentFillBrush : subtleChipBg;
        FocusQuickButton.Foreground = _service.FocusEngine.IsActive ? accentFillFgBrush : secondaryBrush;
        UpdateIdleCommandTiles(p, primaryBrush, secondaryBrush, mutedBrush, subBgBrush, subBorderBrush, accentFillBrush, accentFillFgBrush);

        TimerDisplayText.Text = TimerStopwatchEngine.FormatDuration(_service.TimerEngine.CurrentDisplayTime);
        TimerStartPauseBtn.Content = _service.TimerEngine.IsRunning ? "Pause" : "Start";
        RefreshClipboardUi();
    }

    private UIElement BuildActivityRow(IslandActivity act)
    {
        var p = ResolvePalette(_effectiveConfig);
        var border = new Border
        {
            Padding = new Thickness(10, 8, 10, 8),
            CornerRadius = new CornerRadius(8),
            Background = new SolidColorBrush(p.SubCardBg),
            BorderBrush = new SolidColorBrush(p.SubCardBorder),
            BorderThickness = new Thickness(1)
        };

        var grid = new Grid { ColumnSpacing = 8 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var stack = new StackPanel { Spacing = 3 };
        var titleText = _effectiveConfig.PrivacyRedactInNotifications && act.Kind == ActivityKind.Notification
            ? $"{act.SourceApp} • New notification"
            : act.Title;

        stack.Children.Add(new TextBlock
        {
            Text = titleText,
            FontSize = 12,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = new SolidColorBrush(p.PrimaryText),
            TextTrimming = TextTrimming.CharacterEllipsis
        });

        if (!string.IsNullOrWhiteSpace(act.Subtitle) &&
            !(_effectiveConfig.PrivacyRedactInNotifications && act.Kind == ActivityKind.Notification))
        {
            stack.Children.Add(new TextBlock
            {
                Text = act.Subtitle,
                FontSize = 11,
                Foreground = new SolidColorBrush(p.SecondaryText),
                TextTrimming = TextTrimming.CharacterEllipsis
            });
        }

        if (act.Progress is not null || act.IsIndeterminate)
        {
            stack.Children.Add(new ProgressBar
            {
                Minimum = 0,
                Maximum = 1,
                Value = act.Progress ?? 0,
                IsIndeterminate = act.IsIndeterminate,
                Foreground = new SolidColorBrush(p.ReadableAccent),
                Height = 3,
                Margin = new Thickness(0, 3, 0, 0)
            });
        }

        Grid.SetColumn(stack, 0);
        grid.Children.Add(stack);

        var dismissBtn = new Button { Content = "×", Padding = new Thickness(7, 2, 7, 2), FontSize = 11, CornerRadius = new CornerRadius(6), VerticalAlignment = VerticalAlignment.Center };
        dismissBtn.Click += (_, _) => _service.ActivityEngine.Dismiss(act.Id);
        IslandMotionHelper.AttachTactilePop(dismissBtn, () => _effectiveConfig.ExpansionSpeed, pressScale: 0.88f, hoverScale: 1.06f);
        Grid.SetColumn(dismissBtn, 1);
        grid.Children.Add(dismissBtn);

        border.Child = grid;
        IslandMotionHelper.AnimatePopIn(border, _effectiveConfig.ExpansionSpeed, startScale: 0.96f, offsetY: 6f);
        return border;
    }

    private async Task RefreshMixerAndBluetoothAsync()
    {
        var p = ResolvePalette(_effectiveConfig);
        var shellPalette = ResolveShellPaletteIfFollowing(_effectiveConfig);
        var isLiquidGlass = shellPalette?.StylePreset == Core.Models.ShellStylePreset.Glass;
        var primaryBrush = new SolidColorBrush(p.PrimaryText);
        var secondaryBrush = new SolidColorBrush(p.SecondaryText);
        var glassPalette = isLiquidGlass
            ? (shellPalette?.StylePreset == Core.Models.ShellStylePreset.Glass
                ? shellPalette
                : FloatingShell.ShellThemePalette.Resolve(App.Services.ThemeEngine.ActiveTheme, Core.Models.ShellStylePreset.Glass))
            : null;
        Brush subBgBrush = glassPalette is not null ? glassPalette.CardBrush : new SolidColorBrush(p.SubCardBg);
        Brush subBorderBrush = glassPalette is not null ? glassPalette.BorderBrush : new SolidColorBrush(p.SubCardBorder);

        AudioOutputHeaderText.Text = $"Mixer • {_service.AudioMixer.GetDefaultOutputDeviceName()}";
        var sessions = _service.AudioMixer.GetActiveSessions();

        AudioSessionsContainer.Children.Clear();
        MixerEmptyText.Visibility = sessions.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        foreach (var session in sessions.Take(6))
        {
            var card = new Border
            {
                Padding = new Thickness(10, 6, 10, 6),
                CornerRadius = new CornerRadius(8),
                Background = subBgBrush,
                BorderBrush = subBorderBrush,
                BorderThickness = new Thickness(1)
            };
            var row = new Grid { ColumnSpacing = 8 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            row.Children.Add(new TextBlock
            {
                Text = session.DisplayName,
                FontSize = 11.5,
                Foreground = primaryBrush,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            });

            var slider = new Slider
            {
                Minimum = 0,
                Maximum = 100,
                Value = Math.Round(session.Volume * 100),
                VerticalAlignment = VerticalAlignment.Center
            };
            slider.ValueChanged += (_, args) =>
                _service.AudioMixer.SetSessionVolume(session.ProcessId, session.SessionId, (float)(args.NewValue / 100.0));
            Grid.SetColumn(slider, 1);
            row.Children.Add(slider);

            var muteBtn = new Button
            {
                Content = session.IsMuted ? "Muted" : "Mute",
                Padding = new Thickness(8, 2, 8, 2),
                FontSize = 10.5,
                CornerRadius = new CornerRadius(6),
                VerticalAlignment = VerticalAlignment.Center
            };
            var isMutedLocal = session.IsMuted;
            muteBtn.Click += (_, _) =>
            {
                isMutedLocal = !isMutedLocal;
                if (_service.AudioMixer.SetSessionMute(session.ProcessId, session.SessionId, isMutedLocal))
                {
                    muteBtn.Content = isMutedLocal ? "Muted" : "Mute";
                }
            };
            Grid.SetColumn(muteBtn, 2);
            row.Children.Add(muteBtn);

            card.Child = row;
            AudioSessionsContainer.Children.Add(card);
        }

        var radioOn = await Platform.Devices.BluetoothCompanionProvider.IsBluetoothRadioEnabledAsync();
        var devices = await _service.BluetoothProvider.GetConnectedDevicesAsync();
        BluetoothDevicesContainer.Children.Clear();
        BtEmptyText.Text = radioOn
            ? "No connected Bluetooth peripherals reported."
            : "Bluetooth is turned off in Windows.";
        BtEmptyText.Visibility = devices.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        foreach (var dev in devices.Take(5))
        {
            var btCard = new Border
            {
                Padding = new Thickness(10, 6, 10, 6),
                CornerRadius = new CornerRadius(8),
                Background = subBgBrush,
                BorderBrush = subBorderBrush,
                BorderThickness = new Thickness(1)
            };
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            row.Children.Add(new TextBlock
            {
                Text = $"{dev.Name} ({dev.TransportKind})",
                FontSize = 11.5,
                Foreground = primaryBrush,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            var batText = new TextBlock
            {
                Text = dev.BatteryPercent is int pct ? $"{pct}%" : "Connected",
                FontSize = 11,
                Foreground = secondaryBrush
            };
            Grid.SetColumn(batText, 1);
            row.Children.Add(batText);

            btCard.Child = row;
            BluetoothDevicesContainer.Children.Add(btCard);
        }
    }

    private void RefreshDropZoneUi()
    {
        var p = ResolvePalette(_effectiveConfig);
        var shellPalette = ResolveShellPaletteIfFollowing(_effectiveConfig);
        var isLiquidGlass = shellPalette?.StylePreset == Core.Models.ShellStylePreset.Glass;
        var primaryBrush = new SolidColorBrush(p.PrimaryText);
        var secondaryBrush = new SolidColorBrush(p.SecondaryText);
        var glassPalette = isLiquidGlass
            ? (shellPalette?.StylePreset == Core.Models.ShellStylePreset.Glass
                ? shellPalette
                : FloatingShell.ShellThemePalette.Resolve(App.Services.ThemeEngine.ActiveTheme, Core.Models.ShellStylePreset.Glass))
            : null;
        Brush subBgBrush = glassPalette is not null ? glassPalette.CardBrush : new SolidColorBrush(p.SubCardBg);
        Brush subBorderBrush = glassPalette is not null ? glassPalette.BorderBrush : new SolidColorBrush(p.SubCardBorder);

        DropZoneItemsContainer.Children.Clear();
        var items = _service.DropZoneService.Items;

        if (items.Count == 0)
        {
            DropZoneItemsContainer.Children.Add(new TextBlock
            {
                Text = "Drop files or folders anywhere onto the Dynamic Island to stage them here.",
                FontSize = 11.5,
                Foreground = secondaryBrush,
                TextWrapping = TextWrapping.Wrap
            });
            return;
        }

        foreach (var item in items)
        {
            var card = new Border
            {
                Padding = new Thickness(10, 7, 10, 7),
                CornerRadius = new CornerRadius(8),
                Background = subBgBrush,
                BorderBrush = subBorderBrush,
                BorderThickness = new Thickness(1),
                CanDrag = true
            };

            card.DragStarting += async (_, args) =>
            {
                var deferral = args.GetDeferral();
                try
                {
                    if (item.IsDirectory)
                    {
                        var folder = await StorageFolder.GetFolderFromPathAsync(item.FullPath);
                        args.Data.SetStorageItems([folder]);
                    }
                    else
                    {
                        var file = await StorageFile.GetFileFromPathAsync(item.FullPath);
                        args.Data.SetStorageItems([file]);
                    }
                    args.Data.RequestedOperation = DataPackageOperation.Copy | DataPackageOperation.Move;
                }
                catch { }
                finally
                {
                    deferral.Complete();
                }
            };

            var row = new Grid { ColumnSpacing = 8 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var sizeLabel = item.IsDirectory ? "Folder" : $"{Math.Max(1, item.SizeBytes / 1024)} KB";
            var info = new StackPanel();
            info.Children.Add(new TextBlock { Text = item.FileName, FontSize = 11.5, Foreground = primaryBrush, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            info.Children.Add(new TextBlock { Text = sizeLabel, FontSize = 10, Foreground = secondaryBrush });
            row.Children.Add(info);

            var openBtn = new Button { Content = "Open", Padding = new Thickness(7, 2, 7, 2), FontSize = 10.5 };
            openBtn.Click += (_, _) => _service.ShortcutExecutor.ExecuteTarget(item.FullPath);
            Grid.SetColumn(openBtn, 1);
            row.Children.Add(openBtn);

            var remBtn = new Button { Content = "×", Padding = new Thickness(7, 2, 7, 2), FontSize = 10.5 };
            remBtn.Click += (_, _) => _service.DropZoneService.Remove(item.Id);
            Grid.SetColumn(remBtn, 2);
            row.Children.Add(remBtn);

            card.Child = row;
            DropZoneItemsContainer.Children.Add(card);
        }
    }

    private void RenderTelemetry(SystemTelemetrySnapshot t)
    {
        MetricCpuText.Text = $"{t.CpuPercent:F0}%";
        MetricRamText.Text = $"{t.RamPercent:F0}%";
        MetricRamSubText.Text = $"{t.RamUsedGb:F1}/{t.RamTotalGb:F0} GB";
        MetricBatteryText.Text = t.BatteryPercent is int pct ? $"{pct}%" : "AC";
        MetricBatterySubText.Text = t.IsOnAcPower ? "Plugged in" : (t.IsBatterySaverOn ? "Battery Saver" : "On Battery");
        MetricNetDownText.Text = t.NetworkDownloadKbps >= 1024
            ? $"↓ {t.NetworkDownloadKbps / 1024.0:F1} MB/s"
            : $"↓ {t.NetworkDownloadKbps:F0} KB/s";
        MetricNetUpText.Text = $"↑ {t.NetworkUploadKbps:F0} KB/s";
        MetricGpuText.Text = t.GpuPercent is double gpu ? $"{gpu:F0}%" : "N/A";
        MetricTempText.Text = t.TemperatureCelsius is double temp ? $"{temp:F0}°C" : "N/A";
        MetricTempSubText.Text = t.TemperatureStatusNote;
    }

    private void UpdateVisualizerBars()
    {
        var peak = _service.AudioMeter.GetCurrentPeakLevel();
        var bars = new[] { VisBar1, VisBar2, VisBar3, VisBar4, VisBar5, VisBar6 };
        var expBars = new[] { ExpVisBar1, ExpVisBar2, ExpVisBar3, ExpVisBar4, ExpVisBar5 };
        for (var i = 0; i < bars.Length; i++)
        {
            var jitter = 0.72 + (_rng.NextDouble() * 0.48);
            var target = Math.Clamp(peak * VisEnvelope[i] * jitter, 0.06, 1.0);
            _visLevels[i] += (target - _visLevels[i]) * 0.55;
            var h = Math.Round(3.0 + (_visLevels[i] * 11.0), 1);
            bars[i].Height = h;
            if (i < expBars.Length)
            {
                expBars[i].Height = h;
            }
        }

        _visTickCount++;
        var media = _service.MediaProvider.Current;
        if (media.HasActiveSession && media.IsPlaying)
        {
            if (_isExpanded && _activeTab == "Live" && MediaCard.Visibility == Visibility.Visible)
            {
                VinylSpinTransform.Angle = (VinylSpinTransform.Angle + 1.0) % 360.0;
                if ((_visTickCount % 5) == 0)
                {
                    var livePos = GetLiveMediaPosition(media);
                    UpdateMediaTimelineVisuals(media, livePos);
                    RenderInlineLyrics(livePos);
                }
            }
            else if (!_isExpanded && (_visTickCount % 8) == 0 && media.Duration.TotalSeconds > 1)
            {
                var livePos = GetLiveMediaPosition(media);
                var frac = Math.Clamp(livePos.TotalSeconds / media.Duration.TotalSeconds, 0, 1);
                var usableW = Math.Max(80, _effectiveConfig.CompactWidth - 16);
                CompactMediaProgressFill.Width = Math.Round(usableW * frac, 1);
            }
        }
    }

    private TimeSpan GetLiveMediaPosition(MediaSessionSnapshot media)
    {
        if (!media.HasActiveSession) return TimeSpan.Zero;
        if (!media.IsPlaying) return media.Position;

        var elapsedSinceUpdate = DateTimeOffset.UtcNow - _mediaAnchorUtc;
        if (elapsedSinceUpdate < TimeSpan.Zero) elapsedSinceUpdate = TimeSpan.Zero;
        var pos = _mediaAnchorPosition + elapsedSinceUpdate;
        if (media.Duration > TimeSpan.Zero && pos > media.Duration)
        {
            pos = media.Duration;
        }
        return pos;
    }

    private void UpdateMediaTimelineVisuals(MediaSessionSnapshot media, TimeSpan? overridePos = null)
    {
        var pos = overridePos ?? GetLiveMediaPosition(media);
        var frac = media.Duration.TotalSeconds > 1
            ? Math.Clamp(pos.TotalSeconds / media.Duration.TotalSeconds, 0, 1)
            : 0.35;
        MediaElapsedText.Text = FormatShortTime(pos);
        if (media.Duration.TotalSeconds > 1)
        {
            var remaining = media.Duration - pos;
            if (remaining < TimeSpan.Zero) remaining = TimeSpan.Zero;
            MediaDurationText.Text = $"-{FormatShortTime(remaining)}";
        }
        else
        {
            MediaDurationText.Text = "--:--";
        }
        UpdateMediaProgressWidth(frac);
    }

    private async Task UpdateThumbnailAsync(Border container, Image? image, FontIcon fallbackIcon, Border idleOrb, bool hasGlyphOrArt, byte[]? bytes)
    {
        if (bytes is null || bytes.Length == 0)
        {
            container.Visibility = Visibility.Collapsed;
            fallbackIcon.Visibility = hasGlyphOrArt ? Visibility.Visible : Visibility.Collapsed;
            idleOrb.Visibility = hasGlyphOrArt ? Visibility.Collapsed : Visibility.Visible;
            return;
        }

        try
        {
            var bmp = await GetOrDecodeThumbnailAsync(bytes);
            if (bmp is null)
            {
                container.Visibility = Visibility.Collapsed;
                fallbackIcon.Visibility = hasGlyphOrArt ? Visibility.Visible : Visibility.Collapsed;
                idleOrb.Visibility = hasGlyphOrArt ? Visibility.Collapsed : Visibility.Visible;
                return;
            }
            if (image is not null)
            {
                image.Source = bmp;
            }
            else
            {
                container.Background = new ImageBrush
                {
                    ImageSource = bmp,
                    Stretch = Stretch.UniformToFill
                };
            }
            container.Visibility = Visibility.Visible;
            fallbackIcon.Visibility = Visibility.Collapsed;
            idleOrb.Visibility = Visibility.Collapsed;
        }
        catch
        {
            container.Visibility = Visibility.Collapsed;
            fallbackIcon.Visibility = hasGlyphOrArt ? Visibility.Visible : Visibility.Collapsed;
            idleOrb.Visibility = hasGlyphOrArt ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    private async Task UpdateExpandedAlbumArtAsync(byte[]? bytes)
    {
        if (bytes is null || bytes.Length == 0)
        {
            if (MediaArtImageLayer is not null) MediaArtImageLayer.Background = null;
            if (MediaArtFallbackIcon is not null) MediaArtFallbackIcon.Visibility = Visibility.Visible;
            return;
        }

        try
        {
            var bmp = await GetOrDecodeThumbnailAsync(bytes);
            if (bmp is not null && MediaArtImageLayer is not null)
            {
                MediaArtImageLayer.Background = new ImageBrush { ImageSource = bmp, Stretch = Stretch.UniformToFill };
                if (MediaArtFallbackIcon is not null) MediaArtFallbackIcon.Visibility = Visibility.Collapsed;
            }
            else
            {
                if (MediaArtImageLayer is not null) MediaArtImageLayer.Background = null;
                if (MediaArtFallbackIcon is not null) MediaArtFallbackIcon.Visibility = Visibility.Visible;
            }
        }
        catch
        {
            if (MediaArtImageLayer is not null) MediaArtImageLayer.Background = null;
            if (MediaArtFallbackIcon is not null) MediaArtFallbackIcon.Visibility = Visibility.Visible;
        }
    }

    private async Task<BitmapImage?> GetOrDecodeThumbnailAsync(byte[] bytes)
    {
        var sig = ComputeThumbSignature(bytes);
        if (string.Equals(sig, _lastThumbSignature, StringComparison.Ordinal) && _cachedThumbBitmap is not null)
        {
            return _cachedThumbBitmap;
        }

        var bmp = new BitmapImage();
        using var ras = new InMemoryRandomAccessStream();
        using (var writer = new DataWriter(ras.GetOutputStreamAt(0)))
        {
            writer.WriteBytes(bytes);
            await writer.StoreAsync();
            writer.DetachStream();
        }

        ras.Seek(0);
        await bmp.SetSourceAsync(ras);
        _lastThumbSignature = sig;
        _cachedThumbBitmap = bmp;
        return bmp;
    }

    private static string ComputeThumbSignature(byte[] b)
    {
        if (b.Length == 0) return string.Empty;
        var mid = b[b.Length / 2];
        return $"{b.Length}:{b[0]}:{mid}:{b[^1]}";
    }

    private async Task LoadShortcutsAsync()
    {
        try
        {
            var shortcuts = await _service.PresetStorage.GetCustomShortcutsAsync();
            DispatcherQueue.TryEnqueue(() =>
            {
                ShortcutsWrapPanel.Children.Clear();
                foreach (var sc in shortcuts.Take(5))
                {
                    var btn = new Button { Content = sc.Label, Padding = new Thickness(8, 4, 8, 4), FontSize = 11 };
                    btn.Click += (_, _) => _service.ShortcutExecutor.ExecuteTarget(sc.Target, sc.Arguments);
                    IslandMotionHelper.AttachTactilePop(btn, () => _effectiveConfig.ExpansionSpeed, pressScale: 0.92f, hoverScale: 1.04f);
                    ShortcutsWrapPanel.Children.Add(btn);
                }
            });
        }
        catch (Exception ex)
        {
            _logger.Warning(nameof(DynamicIslandWindow), $"Failed loading shortcuts: {ex.Message}");
        }
    }

    private void RefreshClipboardUi()
    {
        ClipboardListPanel.Children.Clear();
        foreach (var item in _service.ClipboardMonitor.History.Take(3))
        {
            var btn = new Button
            {
                Content = item.PreviewText,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(8, 4, 8, 4),
                FontSize = 11
            };
            btn.Click += (_, _) =>
            {
                var pkg = new DataPackage();
                pkg.SetText(item.FullText);
                Clipboard.SetContent(pkg);
            };
            IslandMotionHelper.AttachTactilePop(btn, () => _effectiveConfig.ExpansionSpeed, pressScale: 0.96f, hoverScale: 1.02f);
            ClipboardListPanel.Children.Add(btn);
        }
    }

    private void UpdateTelemetrySubscription()
    {
        var needVitals = (_isExpanded && _activeTab == "Stats")
                         || (!_isExpanded && _isShowing && CompactLenses[_compactLensIndex] == "Vitals");
        if (needVitals)
        {
            _telemetrySubscription ??= _service.SharedMonitor.AcquireSubscription();
            if (_isExpanded && _activeTab == "Stats")
            {
                RenderTelemetry(_service.SharedMonitor.LatestSnapshot);
            }
        }
        else
        {
            ReleaseTelemetrySubscription();
        }
    }

    private void ReleaseTelemetrySubscription()
    {
        _telemetrySubscription?.Dispose();
        _telemetrySubscription = null;
    }

    private bool IsModuleEnabled(IslandModuleId moduleId) =>
        _effectiveConfig.Modules.FirstOrDefault(m => m.ModuleId == moduleId)?.IsEnabled ?? true;

    private void RestartAutoCollapseTimer()
    {
        _autoCollapseTimer.Stop();
        if (_isExpanded && !_effectiveConfig.PinExpanded && _effectiveConfig.AutoCollapseSeconds > 0)
        {
            _autoCollapseTimer.Interval = TimeSpan.FromSeconds(_effectiveConfig.AutoCollapseSeconds);
            _autoCollapseTimer.Start();
        }
    }

    private void RefreshCompactIdleLabel()
    {
        var lens = CompactLenses[_compactLensIndex];
        var now = DateTime.Now;
        var timeStr = App.Services.DesktopShell?.Use24HourClock == true
            ? now.ToString("HH:mm")
            : now.ToString("h:mm tt");

        switch (lens)
        {
            case "Media":
            {
                var media = _service.MediaProvider.Current;
                CompactTitleText.Text = media.HasActiveSession ? media.Title : "No Media Playing";
                CompactIdleDateText.Text = media.IsPlaying ? "PLAY" : "MEDIA";
                CompactGlyphIcon.Glyph = "\uE8D6";
                break;
            }
            case "Vitals":
            {
                var t = _service.SharedMonitor.LatestSnapshot;
                CompactTitleText.Text = $"CPU {t.CpuPercent:F0}% • {t.RamUsedGb:F1}G";
                CompactIdleDateText.Text = "LIVE";
                CompactGlyphIcon.Glyph = "\uE9D9";
                break;
            }
            case "Focus":
            {
                var running = _service.TimerEngine.IsRunning || _service.TimerEngine.CurrentDisplayTime > TimeSpan.Zero;
                CompactTitleText.Text = running
                    ? $"Focus {TimerStopwatchEngine.FormatDuration(_service.TimerEngine.CurrentDisplayTime)}"
                    : "25:00 Focus";
                CompactIdleDateText.Text = _service.TimerEngine.IsRunning ? "RUN" : "POMO";
                CompactGlyphIcon.Glyph = "\uE916";
                break;
            }
            case "Weather":
            {
                CompactTitleText.Text = $"26° Clear • {now:ddd}";
                CompactIdleDateText.Text = "LOCAL";
                CompactGlyphIcon.Glyph = "\uE753";
                break;
            }
            default:
            {
                ApplyClockCharacterVisual(_effectiveConfig.ClockCharacter);
                var media = _service.MediaProvider.Current;
                if (_effectiveConfig.ShowLyricsInCompact && media.HasActiveSession && media.IsPlaying)
                {
                    var (_, curr, _, hasLyrics) = LrcLyricsHelper.GetThreeLineTriplet(GetLiveMediaPosition(media));
                    CompactTitleText.Text = hasLyrics && !string.IsNullOrWhiteSpace(curr) ? curr : media.Title;
                    CompactIdleDateText.Text = "LYRIC";
                    break;
                }

                if (_effectiveConfig.ShowWeatherInCompact)
                {
                    var cityTemp = App.Services.DesktopShell?.CurrentShellSettings.WeatherTempLabel ?? "26°";
                    CompactIdleDateText.Text = cityTemp;
                }
                else
                {
                    CompactIdleDateText.Text = now.ToString("ddd d");
                }

                if (_service.FocusEngine.IsActive)
                {
                    CompactTitleText.Text = $"Focus • {timeStr}";
                    CompactGlyphIcon.Glyph = "\uE708";
                }
                else
                {
                    CompactTitleText.Text = timeStr;
                }
                break;
            }
        }
    }

    private void ApplyClockCharacterVisual(string? character)
    {
        switch (character)
        {
            case "SkyCat":
                CompactIdleOrbOuter.Background = new SolidColorBrush(Color.FromArgb(255, 24, 32, 68));
                CompactIdleOrbOuter.BorderBrush = new SolidColorBrush(Color.FromArgb(200, 147, 197, 253));
                CompactIdleOrbInner.Width = 7; CompactIdleOrbInner.Height = 7;
                CompactIdleOrbInner.CornerRadius = new CornerRadius(3.5);
                CompactIdleOrbInner.Background = new SolidColorBrush(Color.FromArgb(255, 253, 224, 71));
                break;

            case "AuroraPlanet":
                CompactIdleOrbOuter.Background = new SolidColorBrush(Color.FromArgb(255, 42, 24, 68));
                CompactIdleOrbOuter.BorderBrush = new SolidColorBrush(Color.FromArgb(220, 196, 181, 253));
                CompactIdleOrbInner.Width = 10; CompactIdleOrbInner.Height = 4;
                CompactIdleOrbInner.CornerRadius = new CornerRadius(2);
                CompactIdleOrbInner.Background = new SolidColorBrush(Color.FromArgb(255, 103, 232, 249));
                break;

            case "Astronaut":
                CompactIdleOrbOuter.Background = new SolidColorBrush(Color.FromArgb(255, 232, 238, 248));
                CompactIdleOrbOuter.BorderBrush = new SolidColorBrush(Color.FromArgb(200, 148, 163, 184));
                CompactIdleOrbInner.Width = 9; CompactIdleOrbInner.Height = 6;
                CompactIdleOrbInner.CornerRadius = new CornerRadius(3);
                CompactIdleOrbInner.Background = new SolidColorBrush(Color.FromArgb(255, 245, 158, 11));
                break;

            case "BlackHole":
                CompactIdleOrbOuter.Background = new SolidColorBrush(Color.FromArgb(255, 8, 8, 12));
                CompactIdleOrbOuter.BorderBrush = new SolidColorBrush(Color.FromArgb(230, 251, 146, 60));
                CompactIdleOrbInner.Width = 8; CompactIdleOrbInner.Height = 8;
                CompactIdleOrbInner.CornerRadius = new CornerRadius(4);
                CompactIdleOrbInner.Background = new SolidColorBrush(Color.FromArgb(255, 4, 4, 6));
                break;

            default:
                CompactIdleOrbInner.Width = 6; CompactIdleOrbInner.Height = 6;
                CompactIdleOrbInner.CornerRadius = new CornerRadius(3);
                break;
        }
    }

    private void IslandCapsule_RightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        e.Handled = true;
        var flyout = new MenuFlyout();

        var pinItem = new ToggleMenuFlyoutItem
        {
            Text = "Pin expanded",
            IsChecked = _effectiveConfig.PinExpanded
        };
        pinItem.Click += (_, _) =>
        {
            _effectiveConfig.PinExpanded = pinItem.IsChecked;
            if (_effectiveConfig.PinExpanded)
            {
                _autoCollapseTimer.Stop();
            }
            else if (_isExpanded)
            {
                RestartAutoCollapseTimer();
            }
        };
        flyout.Items.Add(pinItem);

        var lyricsItem = new ToggleMenuFlyoutItem
        {
            Text = "Show lyrics on collapsed pill",
            IsChecked = _effectiveConfig.ShowLyricsInCompact
        };
        lyricsItem.Click += (_, _) =>
        {
            _effectiveConfig.ShowLyricsInCompact = lyricsItem.IsChecked;
            RefreshCompactIdleLabel();
        };
        flyout.Items.Add(lyricsItem);

        var weatherItem = new ToggleMenuFlyoutItem
        {
            Text = "Show weather on collapsed pill",
            IsChecked = _effectiveConfig.ShowWeatherInCompact
        };
        weatherItem.Click += (_, _) =>
        {
            _effectiveConfig.ShowWeatherInCompact = weatherItem.IsChecked;
            RefreshCompactIdleLabel();
        };
        flyout.Items.Add(weatherItem);

        flyout.Items.Add(new MenuFlyoutSeparator());

        // Clock characters submenu (Windhawk v1.5.1 inspired)
        var charSub = new MenuFlyoutSubItem { Text = "Clock character" };
        foreach (var (label, key) in new[] { ("Minimal", "Minimal"), ("Sky Cat", "SkyCat"), ("Aurora Planet", "AuroraPlanet"), ("Astronaut", "Astronaut"), ("Black Hole", "BlackHole") })
        {
            var item = new ToggleMenuFlyoutItem
            {
                Text = label,
                IsChecked = string.Equals(_effectiveConfig.ClockCharacter, key, StringComparison.OrdinalIgnoreCase)
            };
            item.Click += (_, _) =>
            {
                _effectiveConfig.ClockCharacter = key;
                ApplyAppearance();
                RefreshCompactIdleLabel();
            };
            charSub.Items.Add(item);
        }
        flyout.Items.Add(charSub);

        // Quick Look Style submenu
        var styleSub = new MenuFlyoutSubItem { Text = "Theme preset" };
        foreach (var (label, preset) in new[]
        {
            ("Liquid Glass", ShellStylePreset.Glass),
            ("Monochrome", ShellStylePreset.Nothing),
            ("Material", ShellStylePreset.Material),
            ("Arcade", ShellStylePreset.Arcade),
            ("Minecraft", ShellStylePreset.Minecraft),
            ("Neo", ShellStylePreset.Neo),
            ("Matte", ShellStylePreset.Matte),
            ("Windows 11", ShellStylePreset.Windows11),
            ("Warm Stone", ShellStylePreset.WabiSabi),
            ("Forest Amber", ShellStylePreset.ForestAmber)
        })
        {
            var item = new MenuFlyoutItem { Text = label };
            item.Click += async (_, _) =>
            {
                if (App.Services.DesktopShell is not null)
                {
                    await App.Services.DesktopShell.ApplyLookStyleAsync(preset);
                }
            };
            styleSub.Items.Add(item);
        }
        flyout.Items.Add(styleSub);

        // Lyrics sync submenu
        var syncSub = new MenuFlyoutSubItem { Text = "Lyrics sync" };
        foreach (var (label, delta) in new[] { ("-0.50s", -0.50), ("-0.20s", -0.20), ("Reset (0.00s)", 0.0), ("+0.20s", 0.20), ("+0.50s", 0.50) })
        {
            var item = new MenuFlyoutItem { Text = label };
            item.Click += (_, _) =>
            {
                if (delta == 0.0)
                {
                    LrcLyricsHelper.NudgeOffset(-LrcLyricsHelper.SyncOffset.TotalSeconds);
                }
                else
                {
                    LrcLyricsHelper.NudgeOffset(delta);
                }
                RenderInlineLyrics(GetLiveMediaPosition(_service.MediaProvider.Current));
            };
            syncSub.Items.Add(item);
        }
        flyout.Items.Add(syncSub);

        flyout.Items.Add(new MenuFlyoutSeparator());

        var hideItem = new MenuFlyoutItem { Text = "Hide Island" };
        hideItem.Click += async (_, _) => await _service.SetIslandVisibleAsync(false);
        flyout.Items.Add(hideItem);

        flyout.ShowAt(IslandCapsule, e.GetPosition(IslandCapsule));
    }

    private void SwitchExpandedTab(string tab)
    {
        _activeTab = tab;
        LiveTabPanel.Visibility = tab == "Live" ? Visibility.Visible : Visibility.Collapsed;
        MixerTabPanel.Visibility = tab == "Mixer" ? Visibility.Visible : Visibility.Collapsed;
        FilesTabPanel.Visibility = tab == "Files" ? Visibility.Visible : Visibility.Collapsed;
        StatsTabPanel.Visibility = tab == "Stats" ? Visibility.Visible : Visibility.Collapsed;
        ToolsTabPanel.Visibility = tab == "Tools" ? Visibility.Visible : Visibility.Collapsed;

        UpdateTabButtonStyles(tab);
        UpdateTelemetrySubscription();
        if (tab == "Mixer") _ = RefreshMixerAndBluetoothAsync();
        if (tab == "Files") RefreshDropZoneUi();

        if (_isExpanded)
        {
            FrameworkElement activePanel = tab switch
            {
                "Mixer" => MixerTabPanel,
                "Files" => FilesTabPanel,
                "Stats" => StatsTabPanel,
                "Tools" => ToolsTabPanel,
                _ => LiveTabPanel
            };
            IslandMotionHelper.AnimateTabReveal(activePanel, _effectiveConfig.ExpansionSpeed);
        }

        RestartAutoCollapseTimer();
    }

    private void UpdateTabButtonStyles(string activeTab)
    {
        var p = ResolvePalette(_effectiveConfig);
        var activeBg = new SolidColorBrush(p.Accent);
        var activeBorder = new SolidColorBrush(p.ReadableAccent);
        var activeFg = new SolidColorBrush(ColorConversionHelper.IsLightColor(p.Accent)
            ? Color.FromArgb(255, 14, 14, 18)
            : Color.FromArgb(255, 248, 248, 250));
        var idleBg = new SolidColorBrush(Colors.Transparent);
        var idleBorder = new SolidColorBrush(Colors.Transparent);
        var idleFg = new SolidColorBrush(p.SecondaryText);
        var idleIconFg = new SolidColorBrush(p.IconColor);

        var tabs = new (string Name, Button Btn, FontIcon Icon)[]
        {
            ("Live", TabLiveButton, TabLiveIcon),
            ("Mixer", TabMixerButton, TabMixerIcon),
            ("Files", TabFilesButton, TabFilesIcon),
            ("Stats", TabStatsButton, TabStatsIcon),
            ("Tools", TabToolsButton, TabToolsIcon)
        };

        foreach (var (name, btn, icon) in tabs)
        {
            var isSelected = string.Equals(name, activeTab, StringComparison.Ordinal);
            btn.Background = isSelected ? activeBg : idleBg;
            btn.BorderBrush = isSelected ? activeBorder : idleBorder;
            btn.BorderThickness = new Thickness(1);
            btn.Foreground = isSelected ? activeFg : idleFg;
            icon.Foreground = isSelected ? activeFg : idleIconFg;
        }
    }

    private void RootGrid_DragOver(object sender, DragEventArgs e)
    {
        if (e.DataView.Contains(StandardDataFormats.StorageItems))
        {
            _isDragOverActive = true;
            e.AcceptedOperation = DataPackageOperation.Copy;
            if (!_isExpanded) _service.ToggleExpanded(true);
        }
    }

    private void RootGrid_DragLeave(object sender, DragEventArgs e)
    {
        _isDragOverActive = false;
    }

    private async void RootGrid_Drop(object sender, DragEventArgs e)
    {
        _isDragOverActive = false;
        if (!e.DataView.Contains(StandardDataFormats.StorageItems)) return;

        var items = await e.DataView.GetStorageItemsAsync();
        var paths = items.Select(i => i.Path).Where(p => !string.IsNullOrWhiteSpace(p));
        _service.DropZoneService.AddPaths(paths);
        SwitchExpandedTab("Files");
        if (!_isExpanded) _service.ToggleExpanded(true);
    }

    private void CompactView_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (!e.GetCurrentPoint(CompactView).Properties.IsLeftButtonPressed)
        {
            return;
        }

        if (GetCursorPos(out var pt))
        {
            _isCompactPointerDown = true;
            _isCompactDragging = false;
            _compactDragStartCursor = pt;
            _compactDragStartWinPos = AppWindow.Position;
            CompactView.CapturePointer(e.Pointer);
        }
        else
        {
            _service.ToggleExpanded(true);
        }
    }

    private void CompactView_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_isCompactPointerDown || !GetCursorPos(out var pt))
        {
            return;
        }

        var dx = pt.X - _compactDragStartCursor.X;
        var dy = pt.Y - _compactDragStartCursor.Y;
        if (!_isCompactDragging && (Math.Abs(dx) >= 6 || Math.Abs(dy) >= 6))
        {
            _isCompactDragging = true;
        }

        if (_isCompactDragging)
        {
            _hasCustomDraggedPos = true;
            AppWindow.Move(new PointInt32(_compactDragStartWinPos.X + dx, _compactDragStartWinPos.Y + dy));
            if (_isLiquidGlassActive) RefreshLiquidGlassFrame(resampleWallpaper: true);
        }
    }

    private void CompactView_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!_isCompactPointerDown)
        {
            return;
        }

        var wasDragging = _isCompactDragging;
        _isCompactPointerDown = false;
        _isCompactDragging = false;
        CompactView.ReleasePointerCapture(e.Pointer);

        if (!wasDragging)
        {
            ExpandToPreferredLensTab();
        }
    }

    private void ExpandToPreferredLensTab()
    {
        _activeTab = CompactLenses[_compactLensIndex] switch
        {
            "Vitals" => "Stats",
            "Focus" => "Tools",
            _ => "Live"
        };
        _service.ToggleExpanded(true);
    }

    private void CompactView_PointerWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        if ((DateTimeOffset.UtcNow - _lastWheelSwitchUtc).TotalMilliseconds < 150) return;
        var delta = e.GetCurrentPoint(CompactView).Properties.MouseWheelDelta;
        if (delta == 0) return;

        e.Handled = true;
        _lastWheelSwitchUtc = DateTimeOffset.UtcNow;
        var step = delta < 0 ? 1 : -1;
        _compactLensIndex = (_compactLensIndex + step + CompactLenses.Length) % CompactLenses.Length;

        UpdateTelemetrySubscription();
        RefreshAllContent();
        IslandMotionHelper.AnimateLensSwitch(CompactTitleText, _effectiveConfig.ExpansionSpeed, next: delta < 0);
        IslandMotionHelper.AnimateLensSwitch(CompactIdleDateBadge, _effectiveConfig.ExpansionSpeed, next: delta < 0);
    }

    private void SegmentedTrackBorder_PointerWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        if (!_isExpanded || (DateTimeOffset.UtcNow - _lastWheelSwitchUtc).TotalMilliseconds < 160) return;
        var delta = e.GetCurrentPoint(SegmentedTrackBorder).Properties.MouseWheelDelta;
        if (delta == 0) return;

        e.Handled = true;
        _lastWheelSwitchUtc = DateTimeOffset.UtcNow;
        var idx = Array.IndexOf(ExpandedTabs, _activeTab);
        if (idx < 0) idx = 0;
        var step = delta < 0 ? 1 : -1;
        var nextTab = ExpandedTabs[(idx + step + ExpandedTabs.Length) % ExpandedTabs.Length];
        SwitchExpandedTab(nextTab);
    }

    private void CompactView_PointerCaptureLost(object sender, PointerRoutedEventArgs e)
    {
        _isCompactPointerDown = false;
        _isCompactDragging = false;
    }

    private void CollapseButton_Click(object sender, RoutedEventArgs e) => _service.ToggleExpanded(false);
    private async void HideButton_Click(object sender, RoutedEventArgs e) => await _service.SetIslandVisibleAsync(false);

    private void RootGrid_PointerEntered(object sender, PointerRoutedEventArgs e)
    {
        _isPointerHovering = true;
        _autoCollapseTimer.Stop();
        ApplyAppearance();

        // Expand only on click (hover keeps tactile scale & specular lighting without auto-expanding).
    }

    private void RootGrid_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_isLiquidGlassActive || RootGrid.ActualWidth <= 10 || RootGrid.ActualHeight <= 10)
        {
            return;
        }

        var pt = e.GetCurrentPoint(RootGrid).Position;
        var nx = Math.Clamp(pt.X / RootGrid.ActualWidth, 0.05, 0.95);
        var ny = Math.Clamp(pt.Y / RootGrid.ActualHeight, 0.05, 0.95);

        // Orbit the primary light smoothly along the rim instead of parking dead-center behind text.
        var dx = (float)((nx - 0.5) * 2.0);
        var dy = (float)((ny - 0.5) * 2.0);
        var mag = MathF.Sqrt(dx * dx + dy * dy);
        if (mag < 0.05f)
        {
            dx = -0.58f;
            dy = -0.68f;
        }
        else if (mag < 0.62f)
        {
            var scale = 0.62f / mag;
            dx *= scale;
            dy *= scale;
        }

        _liquidLightX = Math.Clamp(dx, -0.95f, 0.95f);
        _liquidLightY = Math.Clamp(dy, -0.95f, 0.95f);
        RefreshLiquidGlassFrame(resampleWallpaper: false);
        var isLight = ResolvePalette(_effectiveConfig).IsLight;
        LiquidSpecOverlay.Background = FloatingShell.ShellThemePalette.BuildLiquidSpecBrush(isLight, new Windows.Foundation.Point(nx, ny), activeHover: true);
    }

    private void RootGrid_PointerExited(object sender, PointerRoutedEventArgs e)
    {
        _isPointerHovering = false;
        _hoverExpandTimer.Stop();
        if (_isLiquidGlassActive)
        {
            _liquidLightX = -0.58f;
            _liquidLightY = -0.68f;
            RefreshLiquidGlassFrame(resampleWallpaper: false);
        }
        ApplyAppearance();
        RestartAutoCollapseTimer();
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

    private void TabLive_Click(object sender, RoutedEventArgs e) => SwitchExpandedTab("Live");
    private void TabMixer_Click(object sender, RoutedEventArgs e) => SwitchExpandedTab("Mixer");
    private void TabFiles_Click(object sender, RoutedEventArgs e) => SwitchExpandedTab("Files");
    private void TabStats_Click(object sender, RoutedEventArgs e) => SwitchExpandedTab("Stats");
    private void TabTools_Click(object sender, RoutedEventArgs e) => SwitchExpandedTab("Tools");

    private async void RefreshMixerAndBt_Click(object sender, RoutedEventArgs e) => await RefreshMixerAndBluetoothAsync();
    private void ClearDropZone_Click(object sender, RoutedEventArgs e) => _service.DropZoneService.Clear();

    private void FocusQuickButton_Click(object sender, RoutedEventArgs e) => _service.FocusEngine.Toggle();
    private async void PrevMedia_Click(object sender, RoutedEventArgs e) => await _service.MediaProvider.PreviousTrackAsync();
    private async void PlayPauseMedia_Click(object sender, RoutedEventArgs e) => await _service.MediaProvider.TogglePlayPauseAsync();
    private async void NextMedia_Click(object sender, RoutedEventArgs e) => await _service.MediaProvider.NextTrackAsync();
    private void CompactUpdatesButton_Click(object sender, RoutedEventArgs e)
    {
        App.Services.DesktopShell?.TogglePopup(ShellPopupKind.Updates, this);
    }

    private static string FormatShortTime(TimeSpan ts) =>
        ts.TotalHours >= 1 ? ts.ToString(@"h\:mm\:ss") : ts.ToString(@"m\:ss");

    private async void MediaProgressScrub_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        var media = _service.MediaProvider.Current;
        if (!media.HasActiveSession || media.Duration.TotalSeconds <= 1 || MediaProgressScrubGrid.ActualWidth <= 10)
        {
            return;
        }

        var pt = e.GetCurrentPoint(MediaProgressScrubGrid).Position;
        var frac = Math.Clamp(pt.X / MediaProgressScrubGrid.ActualWidth, 0.0, 1.0);
        var target = TimeSpan.FromSeconds(media.Duration.TotalSeconds * frac);

        _mediaAnchorPosition = target;
        _mediaAnchorUtc = DateTimeOffset.UtcNow;
        UpdateMediaTimelineVisuals(media, target);
        RenderInlineLyrics(target);
        await _service.MediaProvider.SeekToAsync(target);
    }

    private void ExpandLyrics_Click(object sender, RoutedEventArgs e) => App.Services.DesktopShell?.ShowLyricsOverlay();

    private void LyricsOffsetMinus_Click(object sender, RoutedEventArgs e)
    {
        LrcLyricsHelper.NudgeOffset(-0.25);
        RenderInlineLyrics(GetLiveMediaPosition(_service.MediaProvider.Current));
    }

    private void LyricsOffsetPlus_Click(object sender, RoutedEventArgs e)
    {
        LrcLyricsHelper.NudgeOffset(0.25);
        RenderInlineLyrics(GetLiveMediaPosition(_service.MediaProvider.Current));
    }

    private async void LoadInlineLrc_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker();
        picker.FileTypeFilter.Add(".lrc");
        picker.FileTypeFilter.Add(".txt");
        InitializeWithWindow.Initialize(picker, _hwnd);
        var file = await picker.PickSingleFileAsync();
        if (file is null) return;

        var current = _service.MediaProvider.Current;
        var trackKey = $"{current.Artist}|{current.Title}".Trim();
        await LrcLyricsHelper.LoadFromFileAsync(file.Path, trackKey);
        RenderInlineLyrics(current.Position);
    }

    private void RenderInlineLyrics(TimeSpan position)
    {
        LyricsOffsetText.Text = $"{LrcLyricsHelper.SyncOffset.TotalSeconds:+0.00;-0.00;0.00}s";
        var (prev, curr, next, hasLyrics) = LrcLyricsHelper.GetThreeLineTriplet(position);
        if (!hasLyrics)
        {
            var current = _service.MediaProvider.Current;
            var fetching = LrcLyricsHelper.IsFetchingForTrack(current.Title, current.Artist);
            LyricPrevText.Text = string.Empty;
            LyricCurrentText.Text = fetching
                ? "Fetching synced lyrics..."
                : "No synced lyrics found — click ☰ to load local .LRC";
            LyricNextText.Text = string.Empty;
            return;
        }

        LyricPrevText.Text = prev;
        LyricCurrentText.Text = curr;
        LyricNextText.Text = next;
    }

    private void UpdateMediaProgressWidth(double fraction)
    {
        var trackWidth = MediaProgressTrack.ActualWidth > 20 ? MediaProgressTrack.ActualWidth : 280;
        MediaProgressFill.Width = Math.Clamp(trackWidth * fraction, 6, trackWidth);
    }

    private static string FormatMediaSourceLabel(string? appId)
    {
        if (string.IsNullOrWhiteSpace(appId)) return "Media";
        var clean = appId.Trim();
        if (clean.Contains("spotify", StringComparison.OrdinalIgnoreCase)) return "Spotify";
        if (clean.Contains("edge", StringComparison.OrdinalIgnoreCase)) return "Edge";
        if (clean.Contains("chrome", StringComparison.OrdinalIgnoreCase)) return "Chrome";
        if (clean.Contains("vlc", StringComparison.OrdinalIgnoreCase)) return "VLC";
        if (clean.Contains("music", StringComparison.OrdinalIgnoreCase)) return "Music";
        var dot = clean.LastIndexOf('.');
        if (dot >= 0 && dot + 1 < clean.Length) clean = clean[(dot + 1)..];
        clean = clean.Replace(".exe", "", StringComparison.OrdinalIgnoreCase);
        return clean.Length > 14 ? clean[..14] : clean;
    }

    private void TimerPreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string minsStr } && int.TryParse(minsStr, out var mins))
        {
            _service.TimerEngine.ConfigureCountdown(TimeSpan.FromMinutes(mins));
            _service.TimerEngine.StartOrResume();
        }
    }

    private void StopwatchMode_Click(object sender, RoutedEventArgs e)
    {
        _service.TimerEngine.ConfigureStopwatch();
        _service.TimerEngine.StartOrResume();
    }

    private void TimerStartPause_Click(object sender, RoutedEventArgs e)
    {
        if (_service.TimerEngine.IsRunning) _service.TimerEngine.Pause();
        else _service.TimerEngine.StartOrResume();
    }

    private void TimerReset_Click(object sender, RoutedEventArgs e) => _service.TimerEngine.StopAndReset();
    private void CalcEval_Click(object sender, RoutedEventArgs e) => EvaluateCalculator();

    private void CalcInputBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Enter) EvaluateCalculator();
    }

    private void EvaluateCalculator()
    {
        var (ok, _, display) = QuickCalculatorEngine.Evaluate(CalcInputBox.Text);
        CalcResultText.Visibility = Visibility.Visible;
        CalcResultText.Text = ok ? $"= {display}" : display;
    }

    private void Screenshot_Click(object sender, RoutedEventArgs e)
    {
        _service.ToggleExpanded(false);
        _ = _service.ShortcutExecutor.TriggerScreenshotOverlay();
    }

    private void ClearClipboard_Click(object sender, RoutedEventArgs e) => _service.ClipboardMonitor.ClearHistory();

    private void OnAppWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (!_allowClose)
        {
            args.Cancel = true;
            HideIsland();
        }
    }
}
