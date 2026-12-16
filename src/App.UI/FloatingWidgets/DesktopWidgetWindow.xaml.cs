using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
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
using WinPersonalization.Platform.Windowing;
using WinRT.Interop;

namespace WinPersonalization.App.FloatingWidgets;

public sealed partial class DesktopWidgetWindow : Window
{
    private static readonly Dictionary<string, DesktopWidgetWindow> LiveWindows = new(StringComparer.OrdinalIgnoreCase);

    private readonly IntPtr _hwnd;
    private readonly DispatcherQueueTimer _clockTimer;
    private readonly Func<DesktopWidgetConfig, Task>? _onPositionMoved;

    private DesktopWidgetConfig _config;
    private IDisposable? _telemetrySubscription;
    private bool _isTelemetryHooked;
    private bool _isMediaHooked;
    private bool _isActivitiesHooked;
    private bool _isClipboardHooked;
    private bool _isNotesHooked;
    private bool _isThemeHooked;
    private bool _isOpen;
    private bool _isDisposed;

    private bool _isDragging;
    private POINT _dragStartCursor;
    private PointInt32 _dragStartWindowPos;

    public DesktopWidgetWindow(DesktopWidgetConfig config, Func<DesktopWidgetConfig, Task>? onPositionMoved = null)
    {
        _config = CloneConfig(config);
        _onPositionMoved = onPositionMoved;

        InitializeComponent();

        _hwnd = WindowNative.GetWindowHandle(this);
        ConfigureBorderlessTransparentWindow();

        _clockTimer = DispatcherQueue.CreateTimer();
        _clockTimer.Interval = TimeSpan.FromSeconds(1);
        _clockTimer.Tick += (_, _) => UpdateClockReadout();

        RootGrid.Loaded += (_, _) => PositionAndResizeWindow();
        Closed += OnWindowClosed;
    }

    public static event EventHandler? OpenWidgetsChanged;

    public static IReadOnlyCollection<string> OpenWidgetIds => LiveWindows.Keys.ToList();

    public static bool IsOpen(string widgetId) =>
        !string.IsNullOrWhiteSpace(widgetId) && LiveWindows.ContainsKey(widgetId);

    public static DesktopWidgetWindow ShowOrUpdate(
        DesktopWidgetConfig config,
        Func<DesktopWidgetConfig, Task>? onPositionMoved = null)
    {
        ArgumentNullException.ThrowIfNull(config);

        if (LiveWindows.TryGetValue(config.Id, out var existing))
        {
            existing.ApplyConfigAndShow(config);
            return existing;
        }

        var window = new DesktopWidgetWindow(config, onPositionMoved);
        LiveWindows[config.Id] = window;
        window.ApplyConfigAndShow(config);
        OpenWidgetsChanged?.Invoke(null, EventArgs.Empty);
        return window;
    }

    public static bool CloseWidget(string widgetId)
    {
        if (string.IsNullOrWhiteSpace(widgetId) || !LiveWindows.TryGetValue(widgetId, out var window))
        {
            return false;
        }

        window.Close();
        return true;
    }

    public static void CloseAll()
    {
        foreach (var win in LiveWindows.Values.ToList())
        {
            win.Close();
        }
    }

    public void ApplyConfigAndShow(DesktopWidgetConfig config)
    {
        if (_isDisposed)
        {
            return;
        }

        _config = CloneConfig(config);
        _isOpen = true;

        ApplyAppearance();
        PositionAndResizeWindow();
        ConfigureActiveSubscriptions();
        RenderActiveMode();
        AppWindow.Show(false);
    }

    private void ConfigureBorderlessTransparentWindow() =>
        WindowChromeUtility.ConfigureFloatingToolWindow(AppWindow, _hwnd, isAlwaysOnTop: _config.AlwaysOnTop);

    private void ApplyAppearance()
    {
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsAlwaysOnTop = _config.AlwaysOnTop;
        }

        AlwaysOnTopBadge.Visibility = _config.AlwaysOnTop ? Visibility.Visible : Visibility.Collapsed;
        WidgetTitleText.Text = string.IsNullOrWhiteSpace(_config.Title) ? _config.WidgetType.ToString() : _config.Title;
        WidgetHeaderIcon.Glyph = GetIconGlyph(_config.WidgetType);

        var activeTheme = App.Services.ThemeEngine.ActiveTheme;
        Color bgColor;
        Color borderColor;
        Color accentColor;
        Color textColor;

        if (_config.FollowActiveTheme && activeTheme is not null)
        {
            bgColor = ColorConversionHelper.ParseHexColor(activeTheme.Colors.Surface, Color.FromArgb(255, 9, 37, 28));
            borderColor = ColorConversionHelper.ParseHexColor(activeTheme.WindowAppearance.BorderColor, Color.FromArgb(255, 43, 98, 79));
            accentColor = ColorConversionHelper.ParseHexColor(activeTheme.Colors.Accent, Color.FromArgb(255, 165, 87, 4));
            textColor = ColorConversionHelper.ParseHexColor(
                activeTheme.Colors.Text,
                ColorConversionHelper.IsLightColor(bgColor)
                    ? Color.FromArgb(255, 9, 37, 28)
                    : Color.FromArgb(255, 248, 234, 220));
        }
        else
        {
            bgColor = ColorConversionHelper.ParseHexColor(_config.CustomBackgroundHex, Color.FromArgb(255, 13, 45, 35));
            accentColor = ColorConversionHelper.ParseHexColor(_config.CustomAccentHex, Color.FromArgb(255, 165, 87, 4));
            borderColor = ColorConversionHelper.Blend(bgColor, accentColor, 0.25);
            textColor = ColorConversionHelper.IsLightColor(bgColor)
                ? Color.FromArgb(255, 9, 37, 28)
                : Color.FromArgb(255, 248, 234, 220);
        }

        var isLight = ColorConversionHelper.IsLightColor(bgColor);
        RootGrid.RequestedTheme = isLight ? ElementTheme.Light : ElementTheme.Dark;
        var readableAccent = ColorConversionHelper.EnsureReadableAccent(accentColor, isLight);

        var opacity = Math.Clamp(_config.Opacity, 0.25, 1.0);
        var radius = Math.Clamp(_config.CornerRadius, 0, 28);

        WidgetSurface.Background = new SolidColorBrush(ColorConversionHelper.WithOpacity(bgColor, opacity));
        WidgetSurface.BorderBrush = new SolidColorBrush(ColorConversionHelper.WithOpacity(borderColor, Math.Min(1.0, opacity + 0.12)));
        WidgetSurface.CornerRadius = new CornerRadius(radius);

        var textBrush = new SolidColorBrush(textColor);
        var accentBrush = new SolidColorBrush(readableAccent);

        WidgetHeaderIcon.Foreground = accentBrush;
        WidgetTitleText.Foreground = textBrush;
        AlwaysOnTopBadge.Foreground = accentBrush;

        ClockTimeText.Foreground = textBrush;
        ClockDateText.Foreground = textBrush;
        ClockSubText.Foreground = accentBrush;

        HeroMetricLabel.Foreground = textBrush;
        HeroMetricValue.Foreground = accentBrush;
        HeroMetricBar.Foreground = accentBrush;
        MetricCell1Text.Foreground = textBrush;
        MetricCell2Text.Foreground = textBrush;
        MetricCell3Text.Foreground = textBrush;
        MetricCell4Text.Foreground = textBrush;

        BatteryValueText.Foreground = accentBrush;
        BatteryProgressBar.Foreground = accentBrush;
        BatteryStatusText.Foreground = textBrush;

        MediaTitleText.Foreground = textBrush;
        MediaArtistText.Foreground = textBrush;
        MediaProgressBar.Foreground = accentBrush;
    }

    private void PositionAndResizeWindow()
    {
        var scale = WindowChromeUtility.GetScaleForWindow(_hwnd, RootGrid.XamlRoot);
        var work = GetPrimaryWorkArea();

        var pxWidth = Math.Max(160, (int)Math.Round(Math.Clamp(_config.Width, 160, 800) * scale));
        var pxHeight = Math.Max(90, (int)Math.Round(Math.Clamp(_config.Height, 90, 600) * scale));

        var rawX = work.X + (int)Math.Round(_config.X * scale);
        var rawY = work.Y + (int)Math.Round(_config.Y * scale);

        var clampedX = Math.Clamp(rawX, work.X, Math.Max(work.X, work.X + work.Width - pxWidth));
        var clampedY = Math.Clamp(rawY, work.Y, Math.Max(work.Y, work.Y + work.Height - pxHeight));

        AppWindow.MoveAndResize(new RectInt32(clampedX, clampedY, pxWidth, pxHeight));
    }

    private void ConfigureActiveSubscriptions()
    {
        if (!_isThemeHooked)
        {
            App.Services.ThemeEngine.ActiveThemeChanged += OnActiveThemeChanged;
            _isThemeHooked = true;
        }

        // Subscribe to ISharedSystemMonitorService ONLY while open AND only for telemetry/battery widget types.
        if (RequiresSystemMonitor(_config.WidgetType))
        {
            var monitor = App.Services.DynamicIslandService.SharedMonitor;
            if (!_isTelemetryHooked)
            {
                monitor.SnapshotUpdated += OnTelemetryUpdated;
                _isTelemetryHooked = true;
            }

            _telemetrySubscription ??= monitor.AcquireSubscription();
        }
        else
        {
            ReleaseTelemetrySubscription();
        }

        // Clock timer ONLY while open & Clock/Calendar mode.
        if (_config.WidgetType is BuiltInWidgetType.Clock or BuiltInWidgetType.Calendar)
        {
            if (!_clockTimer.IsRunning)
            {
                _clockTimer.Start();
            }
        }
        else
        {
            _clockTimer.Stop();
        }

        // Media listener ONLY while open & MediaPlayer mode.
        if (_config.WidgetType == BuiltInWidgetType.MediaPlayer)
        {
            if (!_isMediaHooked)
            {
                App.Services.DynamicIslandService.MediaProvider.MediaChanged += OnMediaChanged;
                _isMediaHooked = true;
            }
        }
        else if (_isMediaHooked)
        {
            App.Services.DynamicIslandService.MediaProvider.MediaChanged -= OnMediaChanged;
            _isMediaHooked = false;
        }

        // Activity feed listener for Downloads / DeveloperStatus.
        if (_config.WidgetType is BuiltInWidgetType.Downloads or BuiltInWidgetType.DeveloperStatus)
        {
            if (!_isActivitiesHooked)
            {
                App.Services.DynamicIslandService.ActivityEngine.ActivitiesChanged += OnActivitiesChanged;
                _isActivitiesHooked = true;
            }
        }
        else if (_isActivitiesHooked)
        {
            App.Services.DynamicIslandService.ActivityEngine.ActivitiesChanged -= OnActivitiesChanged;
            _isActivitiesHooked = false;
        }

        // Clipboard listener.
        if (_config.WidgetType == BuiltInWidgetType.Clipboard)
        {
            if (!_isClipboardHooked)
            {
                App.Services.DynamicIslandService.ClipboardMonitor.HistoryChanged += OnClipboardChanged;
                _isClipboardHooked = true;
            }
        }
        else if (_isClipboardHooked)
        {
            App.Services.DynamicIslandService.ClipboardMonitor.HistoryChanged -= OnClipboardChanged;
            _isClipboardHooked = false;
        }

        // QuickNotes listener if Phase 2 service is registered.
        var notesService = App.Services.ResolvePhaseService<IQuickNotesService>();
        if (_config.WidgetType == BuiltInWidgetType.QuickNotes && notesService is not null)
        {
            if (!_isNotesHooked)
            {
                notesService.NotesChanged += OnNotesChanged;
                _isNotesHooked = true;
            }
        }
        else if (_isNotesHooked && notesService is not null)
        {
            notesService.NotesChanged -= OnNotesChanged;
            _isNotesHooked = false;
        }
    }

    private void ReleaseTelemetrySubscription()
    {
        if (_isTelemetryHooked)
        {
            App.Services.DynamicIslandService.SharedMonitor.SnapshotUpdated -= OnTelemetryUpdated;
            _isTelemetryHooked = false;
        }

        _telemetrySubscription?.Dispose();
        _telemetrySubscription = null;
    }

    private void ReleaseAllSubscriptions()
    {
        ReleaseTelemetrySubscription();
        _clockTimer.Stop();

        if (_isThemeHooked)
        {
            App.Services.ThemeEngine.ActiveThemeChanged -= OnActiveThemeChanged;
            _isThemeHooked = false;
        }

        if (_isMediaHooked)
        {
            App.Services.DynamicIslandService.MediaProvider.MediaChanged -= OnMediaChanged;
            _isMediaHooked = false;
        }

        if (_isActivitiesHooked)
        {
            App.Services.DynamicIslandService.ActivityEngine.ActivitiesChanged -= OnActivitiesChanged;
            _isActivitiesHooked = false;
        }

        if (_isClipboardHooked)
        {
            App.Services.DynamicIslandService.ClipboardMonitor.HistoryChanged -= OnClipboardChanged;
            _isClipboardHooked = false;
        }

        if (_isNotesHooked)
        {
            var notesService = App.Services.ResolvePhaseService<IQuickNotesService>();
            if (notesService is not null)
            {
                notesService.NotesChanged -= OnNotesChanged;
            }
            _isNotesHooked = false;
        }
    }

    private void RenderActiveMode()
    {
        ClockPanel.Visibility = Visibility.Collapsed;
        TelemetryPanel.Visibility = Visibility.Collapsed;
        BatteryPanel.Visibility = Visibility.Collapsed;
        MediaPanel.Visibility = Visibility.Collapsed;
        FeedPanel.Visibility = Visibility.Collapsed;

        switch (_config.WidgetType)
        {
            case BuiltInWidgetType.Clock:
            case BuiltInWidgetType.Calendar:
                ClockPanel.Visibility = Visibility.Visible;
                UpdateClockReadout();
                break;

            case BuiltInWidgetType.SystemMonitor:
            case BuiltInWidgetType.CpuMonitor:
            case BuiltInWidgetType.GpuMonitor:
            case BuiltInWidgetType.RamMonitor:
            case BuiltInWidgetType.NetworkMonitor:
            case BuiltInWidgetType.GamingStats:
                TelemetryPanel.Visibility = Visibility.Visible;
                RenderTelemetry(App.Services.DynamicIslandService.SharedMonitor.LatestSnapshot);
                break;

            case BuiltInWidgetType.Battery:
                BatteryPanel.Visibility = Visibility.Visible;
                RenderBattery(App.Services.DynamicIslandService.SharedMonitor.LatestSnapshot);
                break;

            case BuiltInWidgetType.MediaPlayer:
                MediaPanel.Visibility = Visibility.Visible;
                RenderMedia(App.Services.DynamicIslandService.MediaProvider.Current);
                break;

            default:
                FeedPanel.Visibility = Visibility.Visible;
                RenderFeedPanel();
                break;
        }
    }

    private void UpdateClockReadout()
    {
        var now = DateTime.Now;
        ClockTimeText.Text = now.ToString("HH:mm:ss", CultureInfo.CurrentCulture);
        ClockDateText.Text = now.ToString("dddd, MMM d, yyyy", CultureInfo.CurrentCulture);

        if (_config.WidgetType == BuiltInWidgetType.Calendar)
        {
            var week = CultureInfo.CurrentCulture.Calendar.GetWeekOfYear(
                now, CalendarWeekRule.FirstFourDayWeek, DayOfWeek.Monday);
            ClockSubText.Text = $"Week {week} • {now.ToString("MMMM yyyy", CultureInfo.CurrentCulture)}";
            ClockSubText.Visibility = Visibility.Visible;
        }
        else
        {
            ClockSubText.Visibility = Visibility.Collapsed;
        }
    }

    private void RenderTelemetry(SystemTelemetrySnapshot t)
    {
        switch (_config.WidgetType)
        {
            case BuiltInWidgetType.CpuMonitor:
                HeroMetricLabel.Text = "CPU Utilization";
                HeroMetricValue.Text = $"{t.CpuPercent:F0}%";
                HeroMetricBar.Value = Math.Clamp(t.CpuPercent, 0, 100);
                break;

            case BuiltInWidgetType.GpuMonitor:
                HeroMetricLabel.Text = "GPU Utilization";
                HeroMetricValue.Text = t.GpuPercent is double gpu ? $"{gpu:F0}%" : "N/A";
                HeroMetricBar.Value = Math.Clamp(t.GpuPercent ?? 0, 0, 100);
                break;

            case BuiltInWidgetType.RamMonitor:
                HeroMetricLabel.Text = "Memory In Use";
                HeroMetricValue.Text = $"{t.RamPercent:F0}%";
                HeroMetricBar.Value = Math.Clamp(t.RamPercent, 0, 100);
                break;

            case BuiltInWidgetType.NetworkMonitor:
                HeroMetricLabel.Text = "Network Down";
                HeroMetricValue.Text = FormatSpeed(t.NetworkDownloadKbps);
                HeroMetricBar.Value = Math.Clamp(t.NetworkDownloadKbps / 100.0, 0, 100);
                break;

            default:
                HeroMetricLabel.Text = _config.WidgetType == BuiltInWidgetType.GamingStats ? "System Load (HUD)" : "CPU Load";
                HeroMetricValue.Text = $"{t.CpuPercent:F0}%";
                HeroMetricBar.Value = Math.Clamp(t.CpuPercent, 0, 100);
                break;
        }

        MetricCell1Text.Text = $"CPU {t.CpuPercent:F0}%";
        MetricCell2Text.Text = $"RAM {t.RamUsedGb:F1}/{t.RamTotalGb:F0} GB";
        MetricCell3Text.Text = t.GpuPercent is double g ? $"GPU {g:F0}%" : "GPU N/A";
        MetricCell4Text.Text = $"↓ {FormatSpeed(t.NetworkDownloadKbps)}";
    }

    private void RenderBattery(SystemTelemetrySnapshot t)
    {
        if (t.BatteryPercent is int pct)
        {
            BatteryValueText.Text = $"{pct}%";
            BatteryProgressBar.Value = Math.Clamp(pct, 0, 100);
            var saverTag = t.IsBatterySaverOn ? " • Battery Saver ON" : string.Empty;
            BatteryStatusText.Text = $"{(t.IsOnAcPower ? "Plugged in" : "On Battery")}{saverTag}";
        }
        else
        {
            BatteryValueText.Text = "AC";
            BatteryProgressBar.Value = 100;
            BatteryStatusText.Text = "Desktop AC Power (No battery detected)";
        }
    }

    private void RenderMedia(MediaSessionSnapshot media)
    {
        if (!media.HasActiveSession)
        {
            MediaTitleText.Text = "No active media session";
            MediaArtistText.Text = "Play media to control playback";
            MediaProgressBar.Value = 0;
            MediaPlayPauseIcon.Glyph = "\uE768";
            return;
        }

        MediaTitleText.Text = string.IsNullOrWhiteSpace(media.Title) ? "Playing Media" : media.Title;
        MediaArtistText.Text = string.IsNullOrWhiteSpace(media.Artist) ? media.SourceAppId : media.Artist;
        MediaPlayPauseIcon.Glyph = media.IsPlaying ? "\uE769" : "\uE768";
        MediaProgressBar.Value = media.Duration.TotalSeconds > 1
            ? Math.Clamp(media.Position.TotalSeconds / media.Duration.TotalSeconds, 0, 1)
            : 0;
    }

    private void RenderFeedPanel()
    {
        FeedItemsContainer.Children.Clear();

        switch (_config.WidgetType)
        {
            case BuiltInWidgetType.QuickNotes:
                var notesService = App.Services.ResolvePhaseService<IQuickNotesService>();
                if (notesService is null)
                {
                    AddFeedMessage("Quick Notes provider not registered yet. Configure in Productivity once enabled.");
                    return;
                }

                var notes = notesService.Notes.OrderByDescending(n => n.IsPinned).Take(4).ToList();
                if (notes.Count == 0)
                {
                    AddFeedMessage("No Quick Notes saved yet.");
                    return;
                }

                foreach (var note in notes)
                {
                    AddFeedItem(note.Title, string.IsNullOrWhiteSpace(note.Content) ? note.Category : note.Content);
                }
                break;

            case BuiltInWidgetType.Clipboard:
                var clipItems = App.Services.DynamicIslandService.ClipboardMonitor.History.Take(3).ToList();
                if (clipItems.Count == 0)
                {
                    AddFeedMessage("Clipboard history is empty.");
                    return;
                }

                foreach (var clip in clipItems)
                {
                    AddFeedItem(clip.PreviewText, clip.CapturedAtUtc.LocalDateTime.ToString("HH:mm:ss"));
                }
                break;

            case BuiltInWidgetType.Downloads:
                var downloads = App.Services.DynamicIslandService.ActivityEngine.ActiveActivities
                    .Where(a => a.Kind is ActivityKind.Download or ActivityKind.FileTransfer)
                    .Take(3)
                    .ToList();
                if (downloads.Count == 0)
                {
                    AddFeedMessage("No active downloads detected.");
                    return;
                }

                foreach (var dl in downloads)
                {
                    AddFeedItem(dl.Title, dl.Subtitle);
                }
                break;

            case BuiltInWidgetType.DeveloperStatus:
                var devActs = App.Services.DynamicIslandService.ActivityEngine.ActiveActivities
                    .Where(a => a.Kind is ActivityKind.CodingAgent or ActivityKind.Build or ActivityKind.TestExecution or ActivityKind.Deployment)
                    .Take(3)
                    .ToList();
                if (devActs.Count == 0)
                {
                    AddFeedMessage("No active build or agent sessions.");
                    return;
                }

                foreach (var act in devActs)
                {
                    AddFeedItem(act.Title, act.Subtitle);
                }
                break;

            case BuiltInWidgetType.Weather:
                AddFeedMessage("Offline weather widget — no external weather provider configured.");
                break;
        }
    }

    private void AddFeedMessage(string text)
    {
        FeedItemsContainer.Children.Add(new TextBlock
        {
            Text = text,
            FontSize = 11.5,
            Opacity = 0.72,
            TextWrapping = TextWrapping.Wrap
        });
    }

    private void AddFeedItem(string title, string subtitle)
    {
        var card = new Border
        {
            Padding = new Thickness(8, 5, 8, 5),
            CornerRadius = new CornerRadius(6),
            Background = new SolidColorBrush(Color.FromArgb(20, 255, 255, 255))
        };
        var stack = new StackPanel { Spacing = 1 };
        stack.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 11.5,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            stack.Children.Add(new TextBlock
            {
                Text = subtitle,
                FontSize = 10.5,
                Opacity = 0.72,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
        }
        card.Child = stack;
        FeedItemsContainer.Children.Add(card);
    }

    private void OnActiveThemeChanged(object? sender, ThemeManifest e) =>
        DispatcherQueue.TryEnqueue(ApplyAppearance);

    private void OnTelemetryUpdated(object? sender, SystemTelemetrySnapshot snapshot) =>
        DispatcherQueue.TryEnqueue(() =>
        {
            if (!_isOpen || _isDisposed) return;
            if (_config.WidgetType == BuiltInWidgetType.Battery)
            {
                RenderBattery(snapshot);
            }
            else if (RequiresSystemMonitor(_config.WidgetType))
            {
                RenderTelemetry(snapshot);
            }
        });

    private void OnMediaChanged(object? sender, MediaSessionSnapshot media) =>
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_isOpen && !_isDisposed && _config.WidgetType == BuiltInWidgetType.MediaPlayer)
            {
                RenderMedia(media);
            }
        });

    private void OnActivitiesChanged(object? sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_isOpen && !_isDisposed && _config.WidgetType is BuiltInWidgetType.Downloads or BuiltInWidgetType.DeveloperStatus)
            {
                RenderFeedPanel();
            }
        });

    private void OnClipboardChanged(object? sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_isOpen && !_isDisposed && _config.WidgetType == BuiltInWidgetType.Clipboard)
            {
                RenderFeedPanel();
            }
        });

    private void OnNotesChanged(object? sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_isOpen && !_isDisposed && _config.WidgetType == BuiltInWidgetType.QuickNotes)
            {
                RenderFeedPanel();
            }
        });

    private async void PrevMedia_Click(object sender, RoutedEventArgs e) =>
        await App.Services.DynamicIslandService.MediaProvider.PreviousTrackAsync();

    private async void PlayPauseMedia_Click(object sender, RoutedEventArgs e) =>
        await App.Services.DynamicIslandService.MediaProvider.TogglePlayPauseAsync();

    private async void NextMedia_Click(object sender, RoutedEventArgs e) =>
        await App.Services.DynamicIslandService.MediaProvider.NextTrackAsync();

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private void HeaderDragArea_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (!e.GetCurrentPoint(HeaderDragArea).Properties.IsLeftButtonPressed)
        {
            return;
        }

        if (GetCursorPos(out _dragStartCursor))
        {
            _dragStartWindowPos = AppWindow.Position;
            _isDragging = HeaderDragArea.CapturePointer(e.Pointer);
        }
    }

    private void HeaderDragArea_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_isDragging || !GetCursorPos(out var current))
        {
            return;
        }

        var dx = current.X - _dragStartCursor.X;
        var dy = current.Y - _dragStartCursor.Y;
        AppWindow.Move(new PointInt32(_dragStartWindowPos.X + dx, _dragStartWindowPos.Y + dy));
    }

    private void HeaderDragArea_PointerReleased(object sender, PointerRoutedEventArgs e) => EndDrag(e.Pointer);

    private void HeaderDragArea_PointerCaptureLost(object sender, PointerRoutedEventArgs e) => EndDrag(null);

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

        var scale = WindowChromeUtility.GetScaleForWindow(_hwnd, RootGrid.XamlRoot);
        var work = GetPrimaryWorkArea();
        var pos = AppWindow.Position;

        _config.X = Math.Max(0, Math.Round((pos.X - work.X) / scale));
        _config.Y = Math.Max(0, Math.Round((pos.Y - work.Y) / scale));

        if (_onPositionMoved is not null)
        {
            _ = _onPositionMoved(CloneConfig(_config));
        }
    }

    private void OnWindowClosed(object sender, WindowEventArgs args)
    {
        _isOpen = false;
        _isDisposed = true;
        ReleaseAllSubscriptions();

        if (LiveWindows.TryGetValue(_config.Id, out var current) && ReferenceEquals(current, this))
        {
            LiveWindows.Remove(_config.Id);
            OpenWidgetsChanged?.Invoke(null, EventArgs.Empty);
        }
    }

    private static bool RequiresSystemMonitor(BuiltInWidgetType type) => type is
        BuiltInWidgetType.SystemMonitor or
        BuiltInWidgetType.CpuMonitor or
        BuiltInWidgetType.GpuMonitor or
        BuiltInWidgetType.RamMonitor or
        BuiltInWidgetType.NetworkMonitor or
        BuiltInWidgetType.Battery or
        BuiltInWidgetType.GamingStats;

    private static string FormatSpeed(double kbps) =>
        kbps >= 1024.0 ? $"{kbps / 1024.0:F1} MB/s" : $"{kbps:F0} KB/s";

    private static RectInt32 GetPrimaryWorkArea()
    {
        try
        {
            return DisplayArea.Primary.WorkArea;
        }
        catch
        {
            return new RectInt32(0, 0, 1920, 1080);
        }
    }

    private static string GetIconGlyph(BuiltInWidgetType type) => type switch
    {
        BuiltInWidgetType.Clock => "\uE823",
        BuiltInWidgetType.Calendar => "\uE787",
        BuiltInWidgetType.Weather => "\uE753",
        BuiltInWidgetType.MediaPlayer => "\uE8D6",
        BuiltInWidgetType.QuickNotes => "\uE70B",
        BuiltInWidgetType.Clipboard => "\uE77F",
        BuiltInWidgetType.Battery => "\uE83F",
        BuiltInWidgetType.Downloads => "\uE896",
        BuiltInWidgetType.DeveloperStatus => "\uE943",
        BuiltInWidgetType.GamingStats => "\uE7FC",
        _ => "\uE9D9"
    };

    private static DesktopWidgetConfig CloneConfig(DesktopWidgetConfig w) => new()
    {
        Id = w.Id,
        WidgetType = w.WidgetType,
        Title = w.Title,
        IsEnabled = w.IsEnabled,
        X = w.X,
        Y = w.Y,
        Width = w.Width,
        Height = w.Height,
        Opacity = w.Opacity,
        CornerRadius = w.CornerRadius,
        AlwaysOnTop = w.AlwaysOnTop,
        FollowActiveTheme = w.FollowActiveTheme,
        CustomBackgroundHex = w.CustomBackgroundHex,
        CustomAccentHex = w.CustomAccentHex
    };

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
