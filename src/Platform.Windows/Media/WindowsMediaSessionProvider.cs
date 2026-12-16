using Windows.Media.Control;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Platform.Media;

public sealed class WindowsMediaSessionProvider : IMediaSessionProvider
{
    private readonly IDiagnosticLogger _logger;
    private readonly SemaphoreSlim _sync = new(1, 1);

    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private GlobalSystemMediaTransportControlsSession? _currentSession;
    private MediaSessionSnapshot _current = CreateEmptySnapshot();
    private bool _disposed;

    public WindowsMediaSessionProvider(IDiagnosticLogger logger)
    {
        _logger = logger;
    }

    public MediaSessionSnapshot Current => _current;

    public event EventHandler<MediaSessionSnapshot>? MediaChanged;

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            _manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            _manager.CurrentSessionChanged += OnCurrentSessionChanged;
            await AttachSessionAsync(_manager.GetCurrentSession()).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Warning(nameof(WindowsMediaSessionProvider), $"SMTC media initialization unavailable: {ex.Message}");
        }
    }

    public async Task TogglePlayPauseAsync()
    {
        if (_currentSession is not null)
        {
            try { await _currentSession.TryTogglePlayPauseAsync(); }
            catch (Exception ex) { _logger.Warning(nameof(WindowsMediaSessionProvider), $"TogglePlayPause failed: {ex.Message}"); }
        }
    }

    public async Task NextTrackAsync()
    {
        if (_currentSession is not null)
        {
            try { await _currentSession.TrySkipNextAsync(); }
            catch (Exception ex) { _logger.Warning(nameof(WindowsMediaSessionProvider), $"NextTrack failed: {ex.Message}"); }
        }
    }

    public async Task PreviousTrackAsync()
    {
        if (_currentSession is not null)
        {
            try { await _currentSession.TrySkipPreviousAsync(); }
            catch (Exception ex) { _logger.Warning(nameof(WindowsMediaSessionProvider), $"PreviousTrack failed: {ex.Message}"); }
        }
    }

    private void OnCurrentSessionChanged(GlobalSystemMediaTransportControlsSessionManager sender, CurrentSessionChangedEventArgs args)
    {
        if (!_disposed)
        {
            _ = AttachSessionAsync(sender.GetCurrentSession());
        }
    }

    private void OnSessionStateChanged(object sender, object args)
    {
        if (!_disposed)
        {
            _ = RefreshSnapshotAsync();
        }
    }

    private async Task AttachSessionAsync(GlobalSystemMediaTransportControlsSession? session)
    {
        await _sync.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_currentSession is not null)
            {
                _currentSession.MediaPropertiesChanged -= OnSessionStateChanged;
                _currentSession.PlaybackInfoChanged -= OnSessionStateChanged;
                _currentSession.TimelinePropertiesChanged -= OnSessionStateChanged;
            }

            _currentSession = session;
            if (_currentSession is not null)
            {
                _currentSession.MediaPropertiesChanged += OnSessionStateChanged;
                _currentSession.PlaybackInfoChanged += OnSessionStateChanged;
                _currentSession.TimelinePropertiesChanged += OnSessionStateChanged;
            }
        }
        finally
        {
            _sync.Release();
        }

        await RefreshSnapshotAsync().ConfigureAwait(false);
    }

    private async Task RefreshSnapshotAsync()
    {
        if (_disposed)
        {
            return;
        }

        var session = _currentSession;
        if (session is null)
        {
            _current = CreateEmptySnapshot();
            MediaChanged?.Invoke(this, _current);
            return;
        }

        try
        {
            var playback = session.GetPlaybackInfo();
            var timeline = session.GetTimelineProperties();
            var mediaProps = await session.TryGetMediaPropertiesAsync();

            byte[]? thumbnailBytes = null;
            if (mediaProps?.Thumbnail is not null)
            {
                try
                {
                    using var stream = await mediaProps.Thumbnail.OpenReadAsync();
                    using var netStream = stream.AsStreamForRead();
                    using var ms = new MemoryStream();
                    await netStream.CopyToAsync(ms).ConfigureAwait(false);
                    thumbnailBytes = ms.ToArray();
                }
                catch
                {
                    thumbnailBytes = null;
                }
            }

            var isPlaying = playback?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            _current = new MediaSessionSnapshot(
                HasActiveSession: !string.IsNullOrWhiteSpace(mediaProps?.Title),
                IsPlaying: isPlaying,
                SourceAppId: session.SourceAppUserModelId ?? string.Empty,
                Title: string.IsNullOrWhiteSpace(mediaProps?.Title) ? "Media Active" : mediaProps.Title,
                Artist: mediaProps?.Artist ?? string.Empty,
                AlbumTitle: mediaProps?.AlbumTitle ?? string.Empty,
                Position: timeline?.Position ?? TimeSpan.Zero,
                Duration: timeline?.EndTime ?? TimeSpan.Zero,
                ThumbnailBytes: thumbnailBytes);

            MediaChanged?.Invoke(this, _current);
        }
        catch (Exception ex)
        {
            _logger.Warning(nameof(WindowsMediaSessionProvider), $"Failed refreshing media metadata: {ex.Message}");
        }
    }

    private static MediaSessionSnapshot CreateEmptySnapshot() =>
        new(false, false, string.Empty, string.Empty, string.Empty, string.Empty, TimeSpan.Zero, TimeSpan.Zero, null);

    public void Dispose()
    {
        _disposed = true;
        if (_manager is not null)
        {
            _manager.CurrentSessionChanged -= OnCurrentSessionChanged;
        }

        if (_currentSession is not null)
        {
            _currentSession.MediaPropertiesChanged -= OnSessionStateChanged;
            _currentSession.PlaybackInfoChanged -= OnSessionStateChanged;
            _currentSession.TimelinePropertiesChanged -= OnSessionStateChanged;
        }

        _sync.Dispose();
    }
}
