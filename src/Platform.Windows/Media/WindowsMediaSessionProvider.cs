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
    private string _cachedTrackKey = string.Empty;
    private byte[]? _cachedThumbnailBytes;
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

    public async Task SeekToAsync(TimeSpan position)
    {
        if (_currentSession is not null)
        {
            try
            {
                var clamped = position < TimeSpan.Zero ? TimeSpan.Zero : position;
                await _currentSession.TryChangePlaybackPositionAsync(clamped.Ticks);
            }
            catch (Exception ex)
            {
                _logger.Warning(nameof(WindowsMediaSessionProvider), $"SeekTo failed: {ex.Message}");
            }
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
            var forceFull = args is MediaPropertiesChangedEventArgs;
            _ = RefreshSnapshotAsync(forceFullMetadata: forceFull);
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

        await RefreshSnapshotAsync(forceFullMetadata: true).ConfigureAwait(false);
    }

    private async Task RefreshSnapshotAsync(bool forceFullMetadata = false)
    {
        if (_disposed)
        {
            return;
        }

        var session = _currentSession;
        if (session is null)
        {
            _cachedTrackKey = string.Empty;
            _cachedThumbnailBytes = null;
            _current = CreateEmptySnapshot();
            MediaChanged?.Invoke(this, _current);
            return;
        }

        try
        {
            var playback = session.GetPlaybackInfo();
            var timeline = session.GetTimelineProperties();
            var isPlaying = playback?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;

            // Fast path: playback/timeline events fire frequently and don't need slow thumbnail stream re-reads.
            if (!forceFullMetadata && _current.HasActiveSession &&
                string.Equals(_current.SourceAppId, session.SourceAppUserModelId ?? string.Empty, StringComparison.Ordinal))
            {
                _current = _current with
                {
                    IsPlaying = isPlaying,
                    Position = timeline?.Position ?? _current.Position,
                    Duration = timeline?.EndTime ?? _current.Duration
                };
                MediaChanged?.Invoke(this, _current);
                return;
            }

            var mediaProps = await session.TryGetMediaPropertiesAsync();
            var title = string.IsNullOrWhiteSpace(mediaProps?.Title) ? "Media Active" : mediaProps.Title;
            var artist = mediaProps?.Artist ?? string.Empty;
            var appId = session.SourceAppUserModelId ?? string.Empty;
            var trackKey = $"{appId}|{title}|{artist}";

            byte[]? thumbnailBytes = _cachedThumbnailBytes;
            if (!string.Equals(trackKey, _cachedTrackKey, StringComparison.Ordinal) || thumbnailBytes is null)
            {
                thumbnailBytes = null;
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
                _cachedTrackKey = trackKey;
                _cachedThumbnailBytes = thumbnailBytes;
            }

            _current = new MediaSessionSnapshot(
                HasActiveSession: !string.IsNullOrWhiteSpace(mediaProps?.Title),
                IsPlaying: isPlaying,
                SourceAppId: appId,
                Title: title,
                Artist: artist,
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
