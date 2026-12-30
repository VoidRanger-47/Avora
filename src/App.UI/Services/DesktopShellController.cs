using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Windows.Graphics;
using WinPersonalization.App.FloatingShell;
using WinPersonalization.App.Helpers;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.App.Services;

public enum ShellPopupKind
{
    Power,
    Apps,
    Clipboard,
    TasksTimer,
    Volume,
    Bluetooth,
    Wifi,
    Battery,
    Calendar,
    Notifications,
    Overview,
    Wallpaper,
    Updates,
    Shortcuts
}

/// <summary>
/// Coordinates the 3-pill floating desktop top bar ecosystem (TopLeft, DynamicIsland, TopRight),
/// contextual spring-animated popups, desktop toasts, and immersive synced-lyrics view.
/// </summary>
public sealed class DesktopShellController : IDisposable
{
    private readonly IThemeEngine _themeEngine;
    private readonly ISettingsStore _settingsStore;
    private readonly IAppAppearanceService _appearanceService;
    private readonly IWallpaperEngine _wallpaperEngine;
    private readonly DynamicIslandService _islandService;
    private readonly IDiagnosticLogger _logger;

    private TopLeftBarWindow? _topLeftWindow;
    private TopRightBarWindow? _topRightWindow;
    private ShellPopupWindow? _popupWindow;
    private DesktopToastWindow? _toastWindow;
    private LyricsOverlayWindow? _lyricsWindow;
    private bool _areBarsVisible;
    private bool _isLeftModuleVisible;
    private bool _isRightModuleVisible;
    private bool _hiddenByIslandAutoHide;
    private bool _isInitialized;

    public bool IsHiddenByIslandAutoHide => _hiddenByIslandAutoHide;
    public bool IsAnyPopupOpen => _popupWindow?.IsShowing == true;

    public void SetAutoHiddenByIsland(bool hidden)
    {
        if (hidden && IsAnyPopupOpen) return;
        if (_hiddenByIslandAutoHide == hidden) return;
        _hiddenByIslandAutoHide = hidden;
        if (hidden)
        {
            _popupWindow?.HidePopup();
            _topLeftWindow?.SetHiddenByAutoHide(true);
            _topRightWindow?.SetHiddenByAutoHide(true);
        }
        else
        {
            if (_isLeftModuleVisible) _topLeftWindow?.SetHiddenByAutoHide(false);
            if (_isRightModuleVisible) _topRightWindow?.SetHiddenByAutoHide(false);
        }
    }

    public event EventHandler? ModuleVisibilityChanged;
    private bool _use24HourClock;
    private DesktopShellSettings _shellSettings = new();
    public event EventHandler? ModuleSettingsChanged;
    public DesktopShellSettings CurrentShellSettings => _shellSettings;
    private Window? _studioWindow;
    private bool _hasIslandBounds;
    private int _islandLeftPx;
    private int _islandRightPx;
    private int _islandTopPx;
    private int _islandCompactHeightPx;
    private double _islandScale = 1.0;

    public void RepositionTopBarsAroundIsland(int leftPx, int rightPx, int topPx, double scale, int compactHeightPx = 0)
    {
        _hasIslandBounds = true;
        _islandLeftPx = leftPx;
        _islandRightPx = rightPx;
        _islandTopPx = topPx;
        _islandScale = scale > 0.1 ? scale : 1.0;
        _islandCompactHeightPx = compactHeightPx > 0 ? compactHeightPx : (int)Math.Round(30 * _islandScale);

        if (_areBarsVisible && !_hiddenByIslandAutoHide)
        {
            if (_isLeftModuleVisible)
            {
                _topLeftWindow?.DispatcherQueue.TryEnqueue(() => _topLeftWindow.PositionWindow());
            }

            if (_isRightModuleVisible)
            {
                _topRightWindow?.DispatcherQueue.TryEnqueue(() => _topRightWindow.PositionWindow());
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowW(string? lpClassName, string? lpWindowName);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool PostMessageW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    private const uint WM_APP_RELOAD_SETTINGS = 0x800E;

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out NativeRect lpRect);

    public void RefreshIslandStyleOnShell()
    {
        ShellThemePalette.InvalidateWindhawkOrbPaletteCache();
        var theme = _themeEngine.ActiveTheme;
        _topLeftWindow?.DispatcherQueue.TryEnqueue(() => _topLeftWindow.ApplyTheme(theme));
        _topRightWindow?.DispatcherQueue.TryEnqueue(() => _topRightWindow.ApplyTheme(theme));
        _popupWindow?.DispatcherQueue.TryEnqueue(() => _popupWindow.RefreshTheme(theme));
    }

    public static (string Look, string? Theme) MapPresetToIslandLookAndTheme(ShellStylePreset preset, bool isLight) => preset switch
    {
        ShellStylePreset.Material => ("Material", null),
        ShellStylePreset.Arcade => ("Arcade", null),
        ShellStylePreset.Windows11 => ("Windows11", null),
        ShellStylePreset.Neo => ("Neo", null),
        ShellStylePreset.Nothing => ("Monochrome", null),
        ShellStylePreset.Matte => ("Matte", null),
        ShellStylePreset.Glass => ("LiquidGlass", null),
        ShellStylePreset.Minecraft => ("Minecraft", null),
        ShellStylePreset.WabiSabi => isLight ? ("None", "Porcelain") : ("None", "Espresso"),
        ShellStylePreset.ForestAmber => isLight ? ("None", "Porcelain") : ("None", "Evergreen"),
        _ => isLight ? ("None", "Porcelain") : ("None", "Obsidian")
    };

    public static void PushIslandLookAndTheme(string look, string? theme = null)
    {
        try
        {
            var iniPath = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "AvoraIslandLite",
                "settings.ini");
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var files = new List<string>();
            var tasks = new List<string>();
            if (File.Exists(iniPath))
            {
                foreach (var line in File.ReadAllLines(iniPath))
                {
                    var eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    var k = line[..eq].Trim();
                    var v = line[(eq + 1)..].Trim();
                    if (k == "file") files.Add(v);
                    else if (k == "task") tasks.Add(v);
                    else dict[k] = v;
                }
            }

            var changed = false;
            if (!dict.TryGetValue("look", out var prevLook) || !string.Equals(prevLook, look, StringComparison.OrdinalIgnoreCase))
            {
                dict["look"] = look;
                changed = true;
            }
            if (!string.IsNullOrEmpty(theme) &&
                (!dict.TryGetValue("theme", out var prevTheme) || !string.Equals(prevTheme, theme, StringComparison.OrdinalIgnoreCase)))
            {
                dict["theme"] = theme;
                changed = true;
            }

            if (changed)
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(iniPath)!);
                var sb = new System.Text.StringBuilder();
                foreach (var kv in dict) sb.AppendLine($"{kv.Key}={kv.Value}");
                foreach (var f in files) sb.AppendLine($"file={f}");
                foreach (var tk in tasks) sb.AppendLine($"task={tk}");
                File.WriteAllText(iniPath, sb.ToString());
                ShellThemePalette.InvalidateWindhawkOrbPaletteCache();

                var hwnd = FindWindowW("AvoraIslandLiteWnd", null);
                if (hwnd != IntPtr.Zero)
                {
                    PostMessageW(hwnd, WM_APP_RELOAD_SETTINGS, IntPtr.Zero, IntPtr.Zero);
                }
            }
        }
        catch { }
    }

    public bool TryGetIslandBoundsPx(out int leftPx, out int rightPx, out int topPx, out double scale, out int compactHeightPx)
    {
        // Prefer the real live AvoraIsland.exe (AvoraIslandLiteWnd) bounds so the companion orbs
        // sit flush alongside the flat Windhawk pill with zero overlap!
        var liteHwnd = FindWindowW("AvoraIslandLiteWnd", null);
        if (liteHwnd != IntPtr.Zero && IsWindowVisible(liteHwnd) && GetWindowRect(liteHwnd, out var lr))
        {
            scale = WindowChromeUtility.GetScaleForWindow(liteHwnd, null);
            var liteScale = scale * (ShellThemePalette.LoadWindhawkOrbPalette().ScalePercent / 100.0);
            var shadowPadPx = (int)Math.Round(14.0 * liteScale);
            var topPadPx = (int)Math.Round(12.0 * liteScale); // matches ShadowPad - 2f in AvoraIslandApp.cs
            leftPx = lr.Left + shadowPadPx;
            rightPx = lr.Right - shadowPadPx;
            topPx = lr.Top + topPadPx;
            compactHeightPx = (int)Math.Round(36.0 * liteScale);
            return rightPx > leftPx;
        }

        leftPx = _islandLeftPx;
        rightPx = _islandRightPx;
        topPx = _islandTopPx;
        scale = _islandScale;
        compactHeightPx = _islandCompactHeightPx > 0 ? _islandCompactHeightPx : (int)Math.Round(30 * _islandScale);
        return _hasIslandBounds;
    }

    public DesktopShellController(
        IThemeEngine themeEngine,
        ISettingsStore settingsStore,
        IAppAppearanceService appearanceService,
        IWallpaperEngine wallpaperEngine,
        DynamicIslandService islandService,
        IDiagnosticLogger logger)
    {
        _themeEngine = themeEngine;
        _settingsStore = settingsStore;
        _appearanceService = appearanceService;
        _wallpaperEngine = wallpaperEngine;
        _islandService = islandService;
        _logger = logger;

        _themeEngine.ActiveThemeChanged += (_, theme) =>
        {
            if (!_isInitialized) return;
            var detectedPreset = ShellThemePalette.DetectPreset(theme);
            var isLight = ShellThemePalette.Resolve(theme).IsLight;
            var (look, minTheme) = MapPresetToIslandLookAndTheme(detectedPreset, isLight);
            var currentIslandTheme = minTheme ?? AvoraIslandLite.IslandSettings.Load().Theme.ToString();
            PushIslandLookAndTheme(look, minTheme);
            _studioWindow?.DispatcherQueue.TryEnqueue(() =>
            {
                _appearanceService.ApplyIslandLookAndTheme(look, currentIslandTheme, overrideLightMode: isLight);
            });
            _topLeftWindow?.DispatcherQueue.TryEnqueue(() => _topLeftWindow.ApplyTheme(theme));
            _topRightWindow?.DispatcherQueue.TryEnqueue(() => _topRightWindow.ApplyTheme(theme));
            _popupWindow?.DispatcherQueue.TryEnqueue(() => _popupWindow.RefreshTheme(theme));
        };

        _themeEngine.PreviewThemeChanged += (_, theme) =>
        {
            _topLeftWindow?.DispatcherQueue.TryEnqueue(() => _topLeftWindow.ApplyTheme(theme));
            _topRightWindow?.DispatcherQueue.TryEnqueue(() => _topRightWindow.ApplyTheme(theme));
            _popupWindow?.DispatcherQueue.TryEnqueue(() => _popupWindow.RefreshTheme(theme));
        };
    }

    public bool AreBarsVisible => _areBarsVisible;
    public bool IsLeftModuleVisible => _isLeftModuleVisible;
    public bool IsRightModuleVisible => _isRightModuleVisible;
    public bool Use24HourClock => _use24HourClock;

    public string FormatClockText(DateTime localTime) =>
        _use24HourClock ? localTime.ToString("ddd HH:mm") : localTime.ToString("ddd h:mm tt");

    public string FormatTimeOnly(DateTime localTime) =>
        _use24HourClock ? localTime.ToString("HH:mm") : localTime.ToString("h:mm tt");

    public void RefreshShellPreferences(AppSettings settings)
    {
        _use24HourClock = settings.DesktopShell.Use24HourClock;
        _topRightWindow?.DispatcherQueue.TryEnqueue(() => _topRightWindow.RefreshClockFormat());
        if (_popupWindow is { IsShowing: true })
        {
            _popupWindow.DispatcherQueue.TryEnqueue(() => _popupWindow.RefreshTheme(_themeEngine.ActiveTheme));
        }
    }

    public void AttachStudioWindow(Window studioWindow) => _studioWindow = studioWindow;

    public async Task InitializeAsync(bool forceShow)
    {
        if (_isInitialized) return;
        _isInitialized = true;

        var settings = await _settingsStore.LoadAsync();
        _shellSettings = settings.DesktopShell;
        _use24HourClock = settings.DesktopShell.Use24HourClock;
        if (forceShow || (settings.DesktopShell.EnableTopShellBars && settings.DesktopShell.ShowOnAppLaunch))
        {
            await ApplyTopModuleVisibilityAsync(
                settings.DesktopShell.EnableLeftModule,
                settings.DesktopShell.EnableRightModule,
                persist: false);
        }
        else
        {
            _areBarsVisible = false;
            _isLeftModuleVisible = false;
            _isRightModuleVisible = false;
        }
    }

    public async Task ApplyModuleSettingsAsync(DesktopShellSettings updated)
    {
        var full = await _settingsStore.LoadAsync();
        full.DesktopShell = updated;
        await _settingsStore.SaveAsync(full);
        _shellSettings = updated;
        _use24HourClock = updated.Use24HourClock;

        await ApplyTopModuleVisibilityAsync(updated.EnableLeftModule, updated.EnableRightModule, persist: false);
        ModuleSettingsChanged?.Invoke(this, EventArgs.Empty);
        _topLeftWindow?.DispatcherQueue.TryEnqueue(() => _topLeftWindow.ReloadModulePreferences());
        _topRightWindow?.DispatcherQueue.TryEnqueue(() => _topRightWindow.ReloadModulePreferences());
    }

    public async Task SetTopShellBarsVisibleAsync(bool visible)
    {
        await ApplyTopModuleVisibilityAsync(visible, visible, persist: true);
    }

    public async Task SetLeftModuleVisibleAsync(bool visible)
    {
        await ApplyTopModuleVisibilityAsync(visible, _isRightModuleVisible, persist: true);
    }

    public async Task SetRightModuleVisibleAsync(bool visible)
    {
        await ApplyTopModuleVisibilityAsync(_isLeftModuleVisible, visible, persist: true);
    }

    public async Task SetAllTopModulesVisibleAsync(bool visible)
    {
        await _islandService.SetIslandVisibleAsync(visible);
        await ApplyTopModuleVisibilityAsync(visible, visible, persist: true);
    }

    private async Task ApplyTopModuleVisibilityAsync(bool showLeft, bool showRight, bool persist)
    {
        var anyVisible = showLeft || showRight;
        if (persist)
        {
            var settings = await _settingsStore.LoadAsync();
            settings.DesktopShell.EnableLeftModule = showLeft;
            settings.DesktopShell.EnableRightModule = showRight;
            settings.DesktopShell.EnableTopShellBars = anyVisible;
            settings.DesktopShell.ShowOnAppLaunch = anyVisible;
            await _settingsStore.SaveAsync(settings);
        }

        _isLeftModuleVisible = showLeft;
        _isRightModuleVisible = showRight;
        _areBarsVisible = anyVisible;

        if (showLeft)
        {
            _topLeftWindow ??= new TopLeftBarWindow(this, _themeEngine, _islandService);
            _topLeftWindow.ShowBar(startHidden: _hiddenByIslandAutoHide);
        }
        else
        {
            _topLeftWindow?.HideBar();
        }

        if (showRight)
        {
            _topRightWindow ??= new TopRightBarWindow(this, _themeEngine, _islandService);
            _topRightWindow.ShowBar(startHidden: _hiddenByIslandAutoHide);
        }
        else
        {
            _topRightWindow?.HideBar();
        }

        if (!anyVisible)
        {
            _popupWindow?.HidePopup();
        }

        ModuleVisibilityChanged?.Invoke(this, EventArgs.Empty);
    }

    public Task SyncBottomDockAsync(bool showDock) => Task.CompletedTask;

    public void TogglePopup(ShellPopupKind kind, Window anchorWindow)
    {
        _popupWindow ??= new ShellPopupWindow(this, _themeEngine, _settingsStore, _islandService);
        if (_popupWindow.IsShowing && _popupWindow.CurrentKind == kind)
        {
            _popupWindow.HidePopup();
            return;
        }

        // Collapse center Dynamic Island if open so only one crisp overlay is active.
        if (_islandService.IsExpanded)
        {
            _islandService.ToggleExpanded(false);
        }

        var bounds = anchorWindow switch
        {
            TopLeftBarWindow left => left.GetWindowBounds(),
            TopRightBarWindow right => right.GetWindowBounds(),
            FloatingIsland.DynamicIslandWindow island when island.AppWindow is not null =>
                new RectInt32(island.AppWindow.Position.X, island.AppWindow.Position.Y, island.AppWindow.Size.Width, island.AppWindow.Size.Height),
            _ => new RectInt32(0, 0, 1920, 60)
        };

        _ = ShowPopupWithLoggingAsync(kind, bounds);
    }

    private async Task ShowPopupWithLoggingAsync(ShellPopupKind kind, RectInt32 bounds)
    {
        try
        {
            await _popupWindow!.ShowPopupAsync(kind, bounds);
        }
        catch (Exception ex)
        {
            _logger.Error(nameof(DesktopShellController), $"ShowPopupAsync failed for {kind}.", ex);
        }
    }

    public async Task ApplyLookStyleAsync(ShellStylePreset preset, bool? lightMode = null, bool applyGeneratedWallpaper = false)
    {
        var preferLight = lightMode ?? ShellThemePalette.Resolve(_themeEngine.ActiveTheme).IsLight;
        var targetThemeId = ShellThemePalette.GetThemeIdForPreset(preset, preferLight);
        await _themeEngine.SetActiveThemeAsync(targetThemeId);

        var settings = await _settingsStore.LoadAsync();
        settings.DesktopShell.StylePreset = preset;
        settings.Personalization.ActiveThemeId = targetThemeId;
        var resolvedLight = ShellThemePalette.Resolve(_themeEngine.ActiveTheme).IsLight;
        settings.General.ApplicationTheme = resolvedLight ? AppThemeMode.Light : AppThemeMode.Dark;
        settings.General.WindowBackdrop = preset switch
        {
            ShellStylePreset.Glass => AppBackdropKind.Acrylic,
            ShellStylePreset.Matte or ShellStylePreset.Nothing or ShellStylePreset.Neo or ShellStylePreset.Arcade or ShellStylePreset.Minecraft => AppBackdropKind.Solid,
            _ => AppBackdropKind.Mica
        };
        await _settingsStore.SaveAsync(settings);

        var (look, minTheme) = MapPresetToIslandLookAndTheme(preset, resolvedLight);
        var currentIslandTheme = minTheme ?? AvoraIslandLite.IslandSettings.Load().Theme.ToString();
        PushIslandLookAndTheme(look, minTheme);
        _appearanceService.ApplyIslandLookAndTheme(look, currentIslandTheme, overrideLightMode: resolvedLight);
        RefreshIslandStyleOnShell();

        if (applyGeneratedWallpaper)
        {
            var path = Customization.ProceduralWallpaperGenerator.EnsureStyleWallpaperGenerated(preset, resolvedLight);
            await ApplyImageWallpaperAsync(path);
        }

        var styleLabel = preset switch
        {
            ShellStylePreset.Glass => "iOS Liquid Glass",
            ShellStylePreset.WabiSabi => "Warm Stone",
            ShellStylePreset.Nothing => "Monochrome",
            _ => preset.ToString()
        };
        ShowBriefDesktopToast($"Style: {styleLabel} ({(resolvedLight ? "Light" : "Dark")})");
    }

    public void ShowBriefDesktopToast(string message)
    {
        _toastWindow ??= new DesktopToastWindow(_themeEngine, _islandService);
        _toastWindow.ShowToast(message);
    }

    public void ShowLyricsOverlay()
    {
        _popupWindow?.HidePopup();
        if (_islandService.IsExpanded) _islandService.ToggleExpanded(false);

        _lyricsWindow ??= new LyricsOverlayWindow(_themeEngine, _islandService);
        _lyricsWindow.ShowOverlay();
    }

    public void BringStudioToFront()
    {
        if (_studioWindow is MainWindow mw) mw.ShowFromTray();
        else _studioWindow?.Activate();
    }

    public void OpenStudioSection(string pageTag)
    {
        _popupWindow?.HidePopup();
        BringStudioToFront();
        App.Services.NavigationService.NavigateTo(pageTag);
    }

    public async Task ToggleLightDarkThemeAsync()
    {
        var palette = ShellThemePalette.Resolve(_themeEngine.ActiveTheme);
        var nextLight = !palette.IsLight;
        var targetThemeId = ShellThemePalette.GetThemeIdForPreset(palette.StylePreset, nextLight);
        await _themeEngine.SetActiveThemeAsync(targetThemeId);

        var appMode = nextLight ? AppThemeMode.Light : AppThemeMode.Dark;
        var settings = await _settingsStore.LoadAsync();
        settings.General.ApplicationTheme = appMode;
        settings.Personalization.ActiveThemeId = targetThemeId;
        await _settingsStore.SaveAsync(settings);

        var (look, minTheme) = MapPresetToIslandLookAndTheme(palette.StylePreset, nextLight);
        var currentIslandTheme = minTheme ?? AvoraIslandLite.IslandSettings.Load().Theme.ToString();
        PushIslandLookAndTheme(look, minTheme);
        _appearanceService.ApplyIslandLookAndTheme(look, currentIslandTheme, overrideLightMode: nextLight);
        RefreshIslandStyleOnShell();
        var styleLabel = palette.StylePreset == ShellStylePreset.Glass ? "iOS Liquid Glass" : palette.StylePreset.ToString();
        ShowBriefDesktopToast($"{styleLabel} ({(nextLight ? "Light" : "Dark")})");
    }

    public async Task ApplyWallpaperPresetThemeAsync(string themeId)
    {
        await _themeEngine.SetActiveThemeAsync(themeId);
        var theme = _themeEngine.ActiveTheme;
        await _wallpaperEngine.ApplyWallpaperAsync(theme.Wallpaper);
        var isLight = ShellThemePalette.Resolve(theme).IsLight;
        var settings = await _settingsStore.LoadAsync();
        settings.General.ApplicationTheme = isLight ? AppThemeMode.Light : AppThemeMode.Dark;
        settings.Personalization.ActiveThemeId = theme.Id;
        await _settingsStore.SaveAsync(settings);
        var preset = ShellThemePalette.DetectPreset(theme);
        var (look, minTheme) = MapPresetToIslandLookAndTheme(preset, isLight);
        var currentIslandTheme = minTheme ?? AvoraIslandLite.IslandSettings.Load().Theme.ToString();
        PushIslandLookAndTheme(look, minTheme);
        _appearanceService.ApplyIslandLookAndTheme(look, currentIslandTheme, overrideLightMode: isLight);
        RefreshIslandStyleOnShell();
    }

    public async Task ApplyImageWallpaperAsync(string imagePath)
    {
        try
        {
            await _wallpaperEngine.ApplyWallpaperAsync(new WallpaperSettings
            {
                Kind = WallpaperKind.StaticImage,
                AssetPath = imagePath,
                FitMode = "Fill"
            });
            ShowBriefDesktopToast("Wallpaper Updated");
        }
        catch (Exception ex)
        {
            _logger.Warning(nameof(DesktopShellController), $"Failed updating wallpaper: {ex.Message}");
        }
    }

    public void OpenCommandPaletteFromShell()
    {
        if (_studioWindow is not MainWindow mainWin)
        {
            return;
        }

        mainWin.DispatcherQueue.TryEnqueue(async () =>
        {
            mainWin.Activate();
            await mainWin.OpenCommandPaletteAsync();
        });
    }

    public void Dispose()
    {
        _popupWindow?.AllowShutdownClose();
        _popupWindow?.Close();
        _topLeftWindow?.AllowShutdownClose();
        _topLeftWindow?.Close();
        _topRightWindow?.AllowShutdownClose();
        _topRightWindow?.Close();
        _toastWindow?.AllowShutdownClose();
        _toastWindow?.Close();
        _lyricsWindow?.AllowShutdownClose();
        _lyricsWindow?.Close();
    }
}
