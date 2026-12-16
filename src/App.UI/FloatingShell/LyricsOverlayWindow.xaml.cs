using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics;
using Windows.Storage.Pickers;
using Windows.Storage.Streams;
using WinPersonalization.App.Helpers;
using WinPersonalization.App.Services;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;
using WinPersonalization.Platform.Windowing;
using WinRT.Interop;

namespace WinPersonalization.App.FloatingShell;

public sealed partial class LyricsOverlayWindow : Window
{
    private readonly IThemeEngine _themeEngine;
    private readonly DynamicIslandService _islandService;
    private readonly IntPtr _hwnd;
    private readonly List<(TimeSpan Timestamp, string Line)> _syncedLines = [];
    private bool _allowClose;
    private bool _isShowing;

    public LyricsOverlayWindow(IThemeEngine themeEngine, DynamicIslandService islandService)
    {
        _themeEngine = themeEngine;
        _islandService = islandService;

        InitializeComponent();

        _hwnd = WindowNative.GetWindowHandle(this);
        WindowChromeUtility.ConfigureFloatingToolWindow(AppWindow, _hwnd, isAlwaysOnTop: true);

        RootGrid.Loaded += (_, _) =>
        {
            IslandMotionHelper.AttachTactilePopToAllButtons(RootGrid, () => _islandService.GetEffectiveConfig().ExpansionSpeed);
        };

        _islandService.MediaProvider.MediaChanged += OnMediaChanged;
        AppWindow.Closing += (_, args) =>
        {
            if (!_allowClose)
            {
                args.Cancel = true;
                HideOverlay();
            }
        };
    }

    public void AllowShutdownClose() => _allowClose = true;

    public void ShowOverlay()
    {
        _isShowing = true;
        FloatingWindowHelper.SetNoActivate(_hwnd, false);

        var areas = WindowChromeUtility.GetOrderedDisplayAreas();
        var work = areas.Count > 0 ? areas[0].WorkArea : DisplayArea.Primary.WorkArea;
        AppWindow.MoveAndResize(new RectInt32(work.X, work.Y, work.Width, work.Height));

        ApplyThemeAndRender(_islandService.MediaProvider.Current);
        AppWindow.Show(true);
        Activate();
        IslandMotionHelper.AnimatePopIn(RootGrid, _islandService.GetEffectiveConfig().ExpansionSpeed, startScale: 0.96f, offsetY: 0f);
    }

    public void HideOverlay()
    {
        _isShowing = false;
        AppWindow.Hide();
    }

    private void OnMediaChanged(object? sender, MediaSessionSnapshot snapshot) =>
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_isShowing) ApplyThemeAndRender(snapshot);
        });

    private void ApplyThemeAndRender(MediaSessionSnapshot media)
    {
        var p = ShellThemePalette.Resolve(_themeEngine.ActiveTheme);
        RootGrid.RequestedTheme = p.Theme;
        RootGrid.Background = p.StylePreset == ShellStylePreset.Glass
            ? p.SurfaceBrush
            : new SolidColorBrush(ColorConversionHelper.WithOpacity(p.SurfaceBg, 0.92));

        CloseBtn.Background = p.PillIdleBrush;
        CloseBtn.BorderBrush = p.BorderBrush;
        CloseBtn.Foreground = p.SecondaryBrush;

        ArtFrame.Background = p.CardBrush;
        ArtFrame.BorderBrush = p.BorderBrush;
        ArtFallbackIcon.Foreground = p.SecondaryBrush;

        TrackTitleText.Foreground = p.PrimaryBrush;
        TrackArtistText.Foreground = p.SecondaryBrush;
        ProgressBar.Foreground = p.ReadableAccentBrush;
        ElapsedText.Foreground = p.MutedBrush;
        DurationText.Foreground = p.MutedBrush;
        LyricsSourceHint.Foreground = p.MutedBrush;

        PrevBtn.Background = p.PillIdleBrush;
        PrevBtn.Foreground = p.SecondaryBrush;
        NextBtn.Background = p.PillIdleBrush;
        NextBtn.Foreground = p.SecondaryBrush;
        PlayPauseBtn.Background = p.AccentBrush;
        PlayPauseIcon.Foreground = p.AccentFgBrush;
        LoadLrcBtn.Background = p.PillIdleBrush;
        LoadLrcBtn.Foreground = p.SecondaryBrush;

        TrackTitleText.Text = media.HasActiveSession ? media.Title : "No Media Session Active";
        TrackArtistText.Text = media.HasActiveSession ? (string.IsNullOrWhiteSpace(media.Artist) ? media.SourceAppId : media.Artist) : "Play media in Spotify, Edge, or any SMTC player";
        PlayPauseIcon.Glyph = media.IsPlaying ? "\uE769" : "\uE768";
        ProgressBar.Value = media.Duration.TotalSeconds > 1 ? Math.Clamp(media.Position.TotalSeconds / media.Duration.TotalSeconds, 0, 1) : 0;
        ElapsedText.Text = FormatTime(media.Position);
        DurationText.Text = FormatTime(media.Duration);

        _ = LoadAlbumArtAsync(media.ThumbnailBytes);
        RenderLyricsLines(p, media.Position);
    }

    private void RenderLyricsLines(ResolvedShellPalette p, TimeSpan position)
    {
        LyricsLinesHost.Children.Clear();
        if (_syncedLines.Count == 0)
        {
            LyricsLinesHost.Children.Add(new TextBlock
            {
                Text = "No local .LRC file loaded",
                FontSize = 24,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = p.PrimaryBrush
            });
            LyricsLinesHost.Children.Add(new TextBlock
            {
                Text = "Click 'Load Local .LRC Lyrics...' below to synchronize timestamped lyrics from your library.",
                FontSize = 15,
                Foreground = p.SecondaryBrush,
                TextWrapping = TextWrapping.Wrap
            });
            return;
        }

        var activeIndex = _syncedLines.FindLastIndex(l => l.Timestamp <= position);
        if (activeIndex < 0) activeIndex = 0;

        var start = Math.Max(0, activeIndex - 3);
        var end = Math.Min(_syncedLines.Count - 1, activeIndex + 5);
        for (var i = start; i <= end; i++)
        {
            var isCurrent = i == activeIndex;
            LyricsLinesHost.Children.Add(new TextBlock
            {
                Text = _syncedLines[i].Line,
                FontSize = isCurrent ? 28 : 19,
                FontWeight = isCurrent ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal,
                Foreground = isCurrent ? p.PrimaryBrush : p.MutedBrush,
                TextWrapping = TextWrapping.Wrap
            });
        }
    }

    private async Task LoadAlbumArtAsync(byte[]? bytes)
    {
        if (bytes is null || bytes.Length == 0)
        {
            AlbumArtImg.Source = null;
            ArtFallbackIcon.Visibility = Visibility.Visible;
            return;
        }

        try
        {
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
            AlbumArtImg.Source = bmp;
            ArtFallbackIcon.Visibility = Visibility.Collapsed;
        }
        catch
        {
            AlbumArtImg.Source = null;
            ArtFallbackIcon.Visibility = Visibility.Visible;
        }
    }

    private static string FormatTime(TimeSpan t) => t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");

    private async void LoadLrcBtn_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker();
        picker.FileTypeFilter.Add(".lrc");
        picker.FileTypeFilter.Add(".txt");
        InitializeWithWindow.Initialize(picker, _hwnd);
        var file = await picker.PickSingleFileAsync();
        if (file is null) return;

        var lines = await File.ReadAllLinesAsync(file.Path);
        _syncedLines.Clear();
        var regex = new Regex(@"\[(\d{1,2}):(\d{2}(?:\.\d{1,3})?)\](.*)");
        foreach (var raw in lines)
        {
            var m = regex.Match(raw);
            if (m.Success &&
                int.TryParse(m.Groups[1].Value, out var mins) &&
                double.TryParse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var secs))
            {
                var lyric = m.Groups[3].Value.Trim();
                if (!string.IsNullOrWhiteSpace(lyric))
                {
                    _syncedLines.Add((TimeSpan.FromMinutes(mins) + TimeSpan.FromSeconds(secs), lyric));
                }
            }
        }

        _syncedLines.Sort((a, b) => a.Timestamp.CompareTo(b.Timestamp));
        ApplyThemeAndRender(_islandService.MediaProvider.Current);
    }

    private async void PrevBtn_Click(object sender, RoutedEventArgs e) => await _islandService.MediaProvider.PreviousTrackAsync();
    private async void PlayPauseBtn_Click(object sender, RoutedEventArgs e) => await _islandService.MediaProvider.TogglePlayPauseAsync();
    private async void NextBtn_Click(object sender, RoutedEventArgs e) => await _islandService.MediaProvider.NextTrackAsync();
    private void CloseBtn_Click(object sender, RoutedEventArgs e) => HideOverlay();
}
