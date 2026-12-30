using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using WinPersonalization.App.Controls;
using WinPersonalization.App.Helpers;
using WinPersonalization.App.ViewModels;
using WinPersonalization.Core;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;
using WinPersonalization.Platform.Performance;
using WinRT.Interop;

namespace WinPersonalization.App;

public sealed partial class MainWindow : Window
{
    private readonly AppServices _services;
    private readonly MainShellViewModel _viewModel;
    private DisplayAreaWatcher? _displayWatcher;
    private Services.SystemTrayIconService? _trayIcon;
    private bool _allowClose;
    private bool _isTerminating;
    private bool _shownTrayBalloon;
    private bool _isSyncingSelection;

    public MainWindow(AppServices services)
    {
        _services = services;
        _viewModel = services.CreateMainShellViewModel();

        InitializeComponent();

        Title = AppMetadata.ApplicationDisplayName;
        TitleBarAppName.Text = AppMetadata.CompactDisplayName;

        ConfigureWindowChrome();

        _services.AppearanceService.AttachWindow(this, RootShellGrid);
        _services.NavigationService.AttachFrame(ContentFrame);
        _services.AttachFloatingControllers(DispatcherQueue);
        _services.DesktopShell?.AttachStudioWindow(this);
        _services.NavigationService.Navigated += OnNavigated;
        _services.ThemeEngine.ActiveThemeChanged += (_, theme) =>
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                TitleBarActiveThemeText.Text = $"Active: {_services.AppearanceService.ActiveIslandStyleLabel ?? theme.Name}";
            });
        };
        _services.ThemeEngine.PreviewThemeChanged += (_, theme) =>
        {
            DispatcherQueue.TryEnqueue(() => TitleBarActiveThemeText.Text = $"Preview: {theme.Name}");
        };
        _services.AppearanceService.IslandStyleApplied += (_, label) =>
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                TitleBarActiveThemeText.Text = $"Active: {label}";
                UpdateTitleBarIslandPill(_services.DynamicIslandService.IsIslandVisible);
            });
        };
        _services.DynamicIslandService.VisibilityChanged += (_, visible) =>
        {
            DispatcherQueue.TryEnqueue(() => UpdateTitleBarIslandPill(visible));
        };

        var hwnd = WindowNative.GetWindowHandle(this);
        var hotkeys = _services.ResolvePhaseService<IGlobalHotkeyService>();
        if (hotkeys is not null)
        {
            hotkeys.AttachWindow(hwnd);
            hotkeys.HotkeyPressed += OnGlobalHotkeyPressed;
            hotkeys.RegisterDefaultHotkeys();
        }

        // Host callbacks so the embedded Island's right-click menu restores Studio from tray, syncs themes, or cleanly exits everything.
        AvoraIslandLite.Program.OpenStudioRequested = () => DispatcherQueue.TryEnqueue(ShowFromTray);
        AvoraIslandLite.Program.QuitAllRequested = () => DispatcherQueue.TryEnqueue(TerminateAllAvora);
        AvoraIslandLite.Program.ThemeChanged = (look, theme) => DispatcherQueue.TryEnqueue(() => ApplyIslandThemeToHubAndShell(look, theme));
        AvoraIslandLite.Program.AutoHideChanged = hidden => DispatcherQueue.TryEnqueue(() => _services.DesktopShell?.SetAutoHiddenByIsland(hidden));
        AvoraIslandLite.Program.ExternalKeepVisible = () => _services.DesktopShell?.IsAnyPopupOpen == true;

        _trayIcon = new Services.SystemTrayIconService();
        _trayIcon.OpenStudioRequested += () => DispatcherQueue.TryEnqueue(ShowFromTray);
        _trayIcon.ToggleIslandRequested += () => DispatcherQueue.TryEnqueue(async () =>
            await _services.DynamicIslandService.SetIslandVisibleAsync(!_services.DynamicIslandService.IsIslandVisible));
        _trayIcon.RestoreTaskbarRequested += () => DispatcherQueue.TryEnqueue(() =>
        {
            AvoraIslandLite.TaskbarStylerOverlay.RestoreAllNativeTaskbars(-1);
            AvoraIslandLite.GenieAnimator.RestoreSystemMinimizeAnimation();
        });
        _trayIcon.QuitAllRequested += () => DispatcherQueue.TryEnqueue(TerminateAllAvora);
        _trayIcon.SessionEnding += () => _allowClose = true;
        var trayIconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Avora.ico");
        _trayIcon.Attach(hwnd, trayIconPath);

        RootShellGrid.Loaded += async (_, _) => await InitializeShellAsync();
        RootShellGrid.SizeChanged += (_, _) => UpdateTitleBarInsets();
        Closed += (_, _) =>
        {
            if (_isTerminating) return;
            _displayWatcher?.Stop();
            _trayIcon?.Dispose();
            _services.DisposeFloatingControllers();
            Application.Current?.Exit();
        };
        if (AppWindow is not null)
        {
            AppWindow.Changed += OnMainWindowChanged;
            AppWindow.Closing += OnMainWindowClosing;
        }
        StartDisplayWatcher();
    }

    private void OnMainWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_allowClose || _isTerminating)
        {
            return;
        }

        // Hide to the Windows System Tray (Hidden Icons) like Discord/WhatsApp so AvoraIsland stays alive.
        args.Cancel = true;
        HideToSystemTray();
    }

    public void HideToSystemTray()
    {
        AppWindow?.Hide();
        if (!_shownTrayBalloon)
        {
            _shownTrayBalloon = true;
            _trayIcon?.ShowBalloonHint(
                "Avora is still running",
                "Hidden in system tray so Avora Island stays active. Press Ctrl+Alt+Shift+Q to quit all Avora programs.");
        }
        ProcessMemoryOptimizer.TrimWorkingSet(includeGcCollect: true, compactLargeObjectHeap: true, force: true);
    }

    public void ShowFromTray()
    {
        AppWindow?.Show();
        if (AppWindow?.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter)
        {
            presenter.Restore();
        }
        Activate();
    }

    public void TerminateAllAvora()
    {
        if (_isTerminating) return;
        _isTerminating = true;
        _allowClose = true;

        try
        {
            AvoraIslandLite.TaskbarStylerOverlay.RestoreAllNativeTaskbars(-1);
            AvoraIslandLite.GenieAnimator.RestoreSystemMinimizeAnimation();
        }
        catch { }

        try { _displayWatcher?.Stop(); } catch { }
        try { _services.ResolvePhaseService<IGlobalHotkeyService>()?.Dispose(); } catch { }
        try { _trayIcon?.Dispose(); } catch { }
        try { _services.DisposeFloatingControllers(); } catch { }

        var myPid = Environment.ProcessId;
        foreach (var procName in new[] { "AvoraIsland", "AvoraIslandLite", "Avora" })
        {
            try
            {
                foreach (var proc in System.Diagnostics.Process.GetProcessesByName(procName))
                {
                    using (proc)
                    {
                        if (proc.Id != myPid)
                        {
                            try { proc.Kill(entireProcessTree: true); } catch { }
                        }
                    }
                }
            }
            catch { }
        }

        try { Close(); } catch { }
        try { Application.Current?.Exit(); } catch { }
        Environment.Exit(0);
    }

    private void StartDisplayWatcher()
    {
        try
        {
            _displayWatcher = DisplayArea.CreateWatcher();
            _displayWatcher.Added += (_, _) => OnDisplayTopologyChanged();
            _displayWatcher.Removed += (_, _) => OnDisplayTopologyChanged();
            _displayWatcher.Updated += (_, _) => OnDisplayTopologyChanged();
            _displayWatcher.Start();
        }
        catch
        {
            // Ignore on environments where DisplayAreaWatcher is unavailable.
        }
    }

    private void OnDisplayTopologyChanged()
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            ClampMainWindowToWorkArea();
            _services.DynamicIslandService.RefreshDisplayLayout();
        });
    }

    private void ClampMainWindowToWorkArea()
    {
        if (AppWindow is null) return;
        var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary);
        var work = area.WorkArea;
        var pos = AppWindow.Position;
        var size = AppWindow.Size;

        var clampedW = Math.Min(size.Width, Math.Max(480, (int)Math.Round(work.Width * 0.96)));
        var clampedH = Math.Min(size.Height, Math.Max(360, (int)Math.Round(work.Height * 0.96)));
        var clampedX = Math.Clamp(pos.X, work.X, Math.Max(work.X, work.X + work.Width - clampedW));
        var clampedY = Math.Clamp(pos.Y, work.Y, Math.Max(work.Y, work.Y + work.Height - clampedH));

        if (clampedW != size.Width || clampedH != size.Height || clampedX != pos.X || clampedY != pos.Y)
        {
            AppWindow.MoveAndResize(new RectInt32(clampedX, clampedY, clampedW, clampedH));
        }
    }

    private void OnMainWindowChanged(AppWindow sender, AppWindowChangedEventArgs args)
    {
        if (args.DidPresenterChange &&
            sender.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized })
        {
            ProcessMemoryOptimizer.TrimWorkingSet(includeGcCollect: true, compactLargeObjectHeap: true, force: true);
        }
    }

    private bool _isCommandDialogOpen;

    private void ConfigureWindowChrome()
    {
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        if (AppWindow is not null)
        {
            var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Avora.ico");
            if (File.Exists(iconPath))
            {
                AppWindow.SetIcon(iconPath);
            }
            var hwnd = WindowNative.GetWindowHandle(this);
            var scale = Helpers.WindowChromeUtility.GetScaleForWindow(hwnd, null);
            var areas = Helpers.WindowChromeUtility.GetOrderedDisplayAreas();
            var work = areas.Count > 0 ? areas[0].WorkArea : DisplayArea.Primary.WorkArea;
            var maxW = Math.Max(520, (int)Math.Round(work.Width * 0.94));
            var maxH = Math.Max(420, (int)Math.Round(work.Height * 0.94));
            var targetW = Math.Clamp((int)Math.Round(1180 * scale), Math.Min(820, maxW), maxW);
            var targetH = Math.Clamp((int)Math.Round(760 * scale), Math.Min(560, maxH), maxH);
            AppWindow.Resize(new SizeInt32(targetW, targetH));
            if (AppWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.IsMaximizable = true;
                presenter.IsMinimizable = true;
            }
        }
    }

    private async Task InitializeShellAsync()
    {
        UpdateTitleBarInsets();
        IslandMotionHelper.AnimateMacWindowOpen(
            RootShellGrid,
            _services.DynamicIslandService.GetEffectiveConfig().ExpansionSpeed,
            knownWidth: RootShellGrid.ActualWidth > 0 ? RootShellGrid.ActualWidth : 1180,
            knownHeight: RootShellGrid.ActualHeight > 0 ? RootShellGrid.ActualHeight : 760);
        await _viewModel.InitializeAsync();

        TitleBarActiveThemeText.Text = $"Active: {_services.AppearanceService.ActiveIslandStyleLabel ?? _services.ThemeEngine.ActiveTheme.Name}";
        UpdateTitleBarIslandPill(_services.DynamicIslandService.IsIslandVisible);
        SelectNavItem("Home");
        _services.NavigationService.NavigateTo("Home");

        if (Environment.GetCommandLineArgs().Any(a => string.Equals(a, "--audit-pages", StringComparison.OrdinalIgnoreCase)))
        {
            var settings = await _services.SettingsStore.LoadAsync();
            var labeled = AccessibilityAuditHelper.ApplyAndAuditTree(RootShellGrid, settings.Accessibility);
            _services.Logger.Info(nameof(MainWindow), $"AUDIT_ACCESSIBILITY labeledControls={labeled} reduceMotion={settings.Accessibility.ReduceMotion}");
            await RunPageAuditAsync();
        }
        else
        {
            var args = Environment.GetCommandLineArgs();
            for (var i = 0; i < args.Length; i++)
            {
                if (args[i].Equals("--look-style", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length &&
                    Enum.TryParse<ShellStylePreset>(args[i + 1], ignoreCase: true, out var stylePreset) &&
                    _services.DesktopShell is not null)
                {
                    var preferLight = args.Any(a => string.Equals(a, "--light-mode", StringComparison.OrdinalIgnoreCase))
                        || (!args.Any(a => string.Equals(a, "--dark-mode", StringComparison.OrdinalIgnoreCase))
                            && stylePreset == ShellStylePreset.WabiSabi);
                    var applyWallpaper = args.Any(a => string.Equals(a, "--apply-wallpaper", StringComparison.OrdinalIgnoreCase));
                    await _services.DesktopShell.ApplyLookStyleAsync(stylePreset, lightMode: preferLight, applyGeneratedWallpaper: applyWallpaper);
                    TitleBarActiveThemeText.Text = $"Active: {_services.AppearanceService.ActiveIslandStyleLabel ?? _services.ThemeEngine.ActiveTheme.Name}";
                }
                else if (args[i].Equals("--open-popup", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length &&
                         Enum.TryParse<Services.ShellPopupKind>(args[i + 1], ignoreCase: true, out var popupKind) &&
                         _services.DesktopShell is not null)
                {
                    _services.DesktopShell.TogglePopup(popupKind, this);
                }
            }

            if (args.Any(a => string.Equals(a, "--expand-island", StringComparison.OrdinalIgnoreCase)))
            {
                _services.DynamicIslandService.ToggleExpanded(true);
            }
        }

        var loadedSettings = await _services.SettingsStore.LoadAsync();
        _ = AccessibilityAuditHelper.ApplyAndAuditTree(RootShellGrid, loadedSettings.Accessibility);
        ProcessMemoryOptimizer.ScheduleDelayedTrim(delayMs: 2600, compactLargeObjectHeap: true);
    }

    private void OnGlobalHotkeyPressed(object? sender, HotkeyAction action)
    {
        DispatcherQueue.TryEnqueue(async () =>
        {
            switch (action)
            {
                case HotkeyAction.OpenCommandPalette:
                    ShowFromTray();
                    await OpenCommandPaletteAsync();
                    break;

                case HotkeyAction.ToggleDynamicIsland:
                    await _services.DynamicIslandService.SetIslandVisibleAsync(!_services.DynamicIslandService.IsIslandVisible);
                    break;

                case HotkeyAction.ToggleTopShellBars:
                    if (_services.DesktopShell is not null)
                    {
                        await _services.DesktopShell.SetTopShellBarsVisibleAsync(!_services.DesktopShell.AreBarsVisible);
                    }
                    break;

                case HotkeyAction.TerminateAllAvora:
                    TerminateAllAvora();
                    break;
            }
        });
    }

    private async Task RunPageAuditAsync()
    {
        var tags = new[]
        {
            "DynamicIsland", "Modules", "ActivityHub", "ThemeStudio", "MyThemes", "Customize",
            "DesktopModes", "Widgets", "Wallpapers", "Productivity", "Automation",
            "Gaming", "Developer", "DeviceHub", "Plugins", "Marketplace", "Support", "Settings", "Home"
        };

        foreach (var tag in tags)
        {
            _services.NavigationService.NavigateTo(tag);
            await Task.Delay(180);
        }

        await _services.DynamicIslandService.SetIslandVisibleAsync(true);
        await Task.Delay(250);
        _services.DynamicIslandService.ToggleExpanded(true);
        await Task.Delay(250);
        _services.DynamicIslandService.ToggleExpanded(false);
        await Task.Delay(150);

        _services.Logger.Info(nameof(MainWindow), $"AUDIT_PAGES_OK visited={tags.Length} islandVisible={_services.DynamicIslandService.IsIslandVisible}");
        TerminateAllAvora();
    }

    private void ApplyIslandThemeToHubAndShell(string look, string theme)
    {
        FloatingShell.ShellThemePalette.InvalidateWindhawkOrbPaletteCache();
        _services.AppearanceService.ApplyIslandLookAndTheme(look, theme);
        var label = _services.AppearanceService.ActiveIslandStyleLabel ?? theme;
        TitleBarActiveThemeText.Text = $"Active: {label}";
        UpdateTitleBarIslandPill(_services.DynamicIslandService.IsIslandVisible);
        _services.DesktopShell?.RefreshIslandStyleOnShell();
    }

    private bool _wasLiquidGlass;

    public void ApplyShellChrome(
        Windows.UI.Color rootBg,
        Windows.UI.Color paneBg,
        Windows.UI.Color contentBg,
        Windows.UI.Color dividerColor,
        bool isLight,
        bool isLiquidGlass = false)
    {
        var reqTheme = isLight ? ElementTheme.Light : ElementTheme.Dark;
        var oppositeTheme = isLight ? ElementTheme.Dark : ElementTheme.Light;
        var glassChanged = _wasLiquidGlass != isLiquidGlass;
        _wasLiquidGlass = isLiquidGlass;

        RootShellGrid.RequestedTheme = reqTheme;
        RootNavigationView.RequestedTheme = reqTheme;
        ContentFrame.RequestedTheme = reqTheme;

        Brush paneBrush = isLiquidGlass
            ? Helpers.LiquidGlassBrushFactory.CreateShellChromeBrush(isLight)
            : new SolidColorBrush(paneBg);
        var contentBrush = new SolidColorBrush(contentBg);
        RootShellGrid.Background = new SolidColorBrush(rootBg);
        RootNavigationView.Background = contentBrush;
        ContentFrame.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);

        // Ambient directional skylight layer + Fresnel chrome pills in Liquid Glass mode.
        if (GlassAmbientLayer is not null)
        {
            if (isLiquidGlass)
            {
                GlassAmbientLayer.Background = Helpers.LiquidGlassBrushFactory.CreateAmbientCanvasWash(isLight);
                GlassAmbientLayer.Visibility = Visibility.Visible;
            }
            else
            {
                GlassAmbientLayer.Visibility = Visibility.Collapsed;
                GlassAmbientLayer.Background = null;
            }
        }
        if (isLiquidGlass)
        {
            var pillBg = Helpers.LiquidGlassBrushFactory.CreateControlWellBrush(isLight);
            var pillRim = Helpers.LiquidGlassBrushFactory.CreateFresnelBorderBrush(isLight);
            CommandPaletteTitleButton.Background = pillBg;
            CommandPaletteTitleButton.BorderBrush = pillRim;
            TitleBarStatusPill.Background = pillBg;
            TitleBarStatusPill.BorderBrush = pillRim;
        }
        else if (ThemeResourceHelper.TryResolveBrush(RootShellGrid, "StudioSurfaceSubtleBrush", out var subBrush) &&
                 ThemeResourceHelper.TryResolveBrush(RootShellGrid, "StudioCardBorderBrush", out var bdrBrush))
        {
            CommandPaletteTitleButton.Background = subBrush;
            CommandPaletteTitleButton.BorderBrush = bdrBrush;
            TitleBarStatusPill.Background = subBrush;
            TitleBarStatusPill.BorderBrush = bdrBrush;
        }

        // Directly update WinUI 3's internal NavigationView SplitView pane & content host so
        // Light <-> Dark and Acrylic <-> Solid switches take effect immediately without stale brushes.
        if (FindVisualDescendantByName(RootNavigationView, "RootSplitView") is SplitView splitView)
        {
            splitView.PaneBackground = paneBrush;
            splitView.Background = contentBrush;
            if (splitView.Content is FrameworkElement svContent)
            {
                SetElementBackground(svContent, contentBrush);
            }
            if (splitView.Pane is FrameworkElement svPane)
            {
                SetElementBackground(svPane, paneBrush);
            }
        }
        if (FindVisualDescendantByName(RootNavigationView, "PaneRoot") is FrameworkElement paneRoot)
        {
            SetElementBackground(paneRoot, paneBrush);
        }
        if (FindVisualDescendantByName(RootNavigationView, "PaneContentGrid") is FrameworkElement paneContent)
        {
            SetElementBackground(paneContent, paneBrush);
        }
        if (FindVisualDescendantByName(RootNavigationView, "ContentGrid") is FrameworkElement contentGrid)
        {
            SetElementBackground(contentGrid, contentBrush);
        }
        if (FindVisualDescendantByName(RootNavigationView, "ContentRoot") is FrameworkElement contentRoot)
        {
            SetElementBackground(contentRoot, contentBrush);
        }

        // Also update the active page's RequestedTheme and direct ScrollViewer transparent backing.
        // When toggling Solid <-> Liquid Glass (Brush type changes), cycle RequestedTheme once so
        // already-mounted {ThemeResource Studio*} cards re-bind to the new optical gradient brushes immediately.
        if (ContentFrame.Content is FrameworkElement page)
        {
            if (glassChanged)
            {
                page.RequestedTheme = oppositeTheme;
            }
            page.RequestedTheme = reqTheme;
            if (page is Page p)
            {
                p.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
                if (p.Content is FrameworkElement pc)
                {
                    SetElementBackground(pc, new SolidColorBrush(Microsoft.UI.Colors.Transparent));
                }
            }
        }
    }

    private static void SetElementBackground(FrameworkElement el, Brush brush)
    {
        if (el is Panel panel) panel.Background = brush;
        else if (el is Border border) border.Background = brush;
        else if (el is Control ctrl) ctrl.Background = brush;
    }

    private static DependencyObject? FindVisualDescendantByName(DependencyObject root, string targetName)
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is FrameworkElement fe && fe.Name == targetName)
            {
                return child;
            }
            var found = FindVisualDescendantByName(child, targetName);
            if (found is not null)
            {
                return found;
            }
        }
        return null;
    }

    private void UpdateTitleBarIslandPill(bool visible)
    {
        TitleBarIslandText.Text = visible ? "Island: On" : "Island: Off";
        var dotBrushKey = visible ? "StudioSuccessDotBrush" : "StudioTextMutedBrush";
        if (ThemeResourceHelper.TryResolveBrush(RootShellGrid, dotBrushKey, out var brush) && brush is not null)
        {
            TitleBarIslandDot.Fill = brush;
        }
    }

    private async void TitleBarIslandToggle_Click(object sender, RoutedEventArgs e)
    {
        var next = !_services.DynamicIslandService.IsIslandVisible;
        await _services.DynamicIslandService.SetIslandVisibleAsync(next);
        UpdateTitleBarIslandPill(_services.DynamicIslandService.IsIslandVisible);
    }

    private async void OpenCommandPalette_Click(object sender, RoutedEventArgs e) =>
        await OpenCommandPaletteAsync();

    private async void CommandPaletteAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        await OpenCommandPaletteAsync();
    }

    public async Task OpenCommandPaletteAsync()
    {
        if (_isCommandDialogOpen || RootShellGrid.XamlRoot is null)
        {
            return;
        }

        _isCommandDialogOpen = true;
        try
        {
            var palette = _services.ResolvePhaseService<ICommandPaletteService>();
            var dialog = new CommandPaletteDialog(palette)
            {
                XamlRoot = RootShellGrid.XamlRoot
            };
            await dialog.ShowAsync();
        }
        finally
        {
            _isCommandDialogOpen = false;
        }
    }

    private void UpdateTitleBarInsets()
    {
        if (AppWindow?.TitleBar is not null)
        {
            var rightInset = Math.Max(144, AppWindow.TitleBar.RightInset + 16);
            TitleBarContainer.Padding = new Thickness(16, 0, rightInset, 0);
        }

        var w = RootShellGrid.ActualWidth;
        if (w > 0)
        {
            var showThemePill = w >= 760;
            TitleBarThemeDivider.Visibility = showThemePill ? Visibility.Visible : Visibility.Collapsed;
            TitleBarActiveThemePanel.Visibility = showThemePill ? Visibility.Visible : Visibility.Collapsed;

            var showFullSearch = w >= 680;
            var showSearchLabel = w >= 500;
            CommandPalettePlaceholderText.Visibility = showSearchLabel ? Visibility.Visible : Visibility.Collapsed;
            CommandPalettePlaceholderText.Text = showFullSearch ? "Search commands, themes..." : "Search...";
            CommandPaletteShortcutBadge.Visibility = showFullSearch ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void RootNavigationView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (_isSyncingSelection)
        {
            return;
        }

        if (args.SelectedItemContainer?.Tag is string tag)
        {
            _services.NavigationService.NavigateTo(tag);
        }
    }

    private async void OnNavigated(object? sender, string pageTag)
    {
        SelectNavItem(pageTag);
        if (ContentFrame.Content is FrameworkElement page)
        {
            var mode = _services.AppearanceService.CurrentThemeMode;
            var isLight = mode == AppThemeMode.Light ||
                          (mode == AppThemeMode.System && RootShellGrid.ActualTheme == ElementTheme.Light);
            page.RequestedTheme = isLight ? ElementTheme.Light : ElementTheme.Dark;
            if (page is Page p)
            {
                p.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
            }
        }
        var settings = await _services.SettingsStore.LoadAsync();
        _ = AccessibilityAuditHelper.ApplyAndAuditTree(RootShellGrid, settings.Accessibility);
    }

    private void SelectNavItem(string tag)
    {
        _isSyncingSelection = true;
        try
        {
            var allItems = RootNavigationView.MenuItems.OfType<NavigationViewItem>()
                .SelectMany(i => i.MenuItems.OfType<NavigationViewItem>().Prepend(i))
                .Concat(RootNavigationView.FooterMenuItems.OfType<NavigationViewItem>());

            foreach (var item in allItems)
            {
                if (string.Equals(item.Tag as string, tag, StringComparison.OrdinalIgnoreCase))
                {
                    RootNavigationView.SelectedItem = item;
                    break;
                }
            }
        }
        finally
        {
            _isSyncingSelection = false;
        }
    }
}
