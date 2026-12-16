using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using WinPersonalization.Core;

namespace WinPersonalization.App.Helpers;

/// <summary>
/// Shared .LRC lyrics parser, local cache, Music-folder sidecar auto-matcher,
/// and automatic keyless LRCLIB synced-lyrics fetcher.
/// </summary>
public static partial class LrcLyricsHelper
{
    public sealed record LrcLine(TimeSpan Timestamp, string Text);

    private static readonly object Sync = new();
    private static readonly List<LrcLine> LoadedLines = [];
    private static string _loadedTrackKey = string.Empty;
    private static string _inFlightTrackKey = string.Empty;
    private static bool _isFetching;
    private static TimeSpan _syncOffset = TimeSpan.Zero;

    private static readonly HttpClient Http = CreateHttpClient();

    public static event EventHandler? LyricsChanged;

    public static TimeSpan SyncOffset
    {
        get { lock (Sync) return _syncOffset; }
    }

    public static bool HasLoadedLyrics
    {
        get { lock (Sync) return LoadedLines.Count > 0; }
    }

    public static bool IsFetchingForTrack(string? title, string? artist)
    {
        var key = BuildTrackKey(title, artist);
        lock (Sync)
        {
            return _isFetching && string.Equals(_inFlightTrackKey, key, StringComparison.OrdinalIgnoreCase);
        }
    }

    public static void NudgeOffset(double deltaSeconds)
    {
        lock (Sync)
        {
            var next = Math.Clamp(_syncOffset.TotalSeconds + deltaSeconds, -15.0, 15.0);
            _syncOffset = TimeSpan.FromSeconds(Math.Round(next, 2));
        }
        LyricsChanged?.Invoke(null, EventArgs.Empty);
    }

    public static void ResetOffset()
    {
        lock (Sync) _syncOffset = TimeSpan.Zero;
        LyricsChanged?.Invoke(null, EventArgs.Empty);
    }

    public static async Task<int> LoadFromFileAsync(string path, string? trackKey = null)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return 0;

        var lines = await File.ReadAllLinesAsync(path);
        var parsed = ParseLrcLines(lines);

        lock (Sync)
        {
            LoadedLines.Clear();
            LoadedLines.AddRange(parsed);
            _loadedTrackKey = trackKey ?? string.Empty;
        }

        LyricsChanged?.Invoke(null, EventArgs.Empty);
        return parsed.Count;
    }

    public static bool TryAutoLoadLocalSidecar(string? title, string? artist)
    {
        if (string.IsNullOrWhiteSpace(title)) return false;

        var trackKey = BuildTrackKey(title, artist);
        lock (Sync)
        {
            if (string.Equals(_loadedTrackKey, trackKey, StringComparison.OrdinalIgnoreCase) && LoadedLines.Count > 0)
            {
                return true;
            }
        }

        try
        {
            // 1. Check Avora's local lyrics cache first (instant offline hit).
            var cachedPath = GetCacheFilePath(trackKey);
            if (File.Exists(cachedPath))
            {
                var parsed = ParseLrcLines(File.ReadAllLines(cachedPath));
                if (parsed.Count > 0)
                {
                    SetLoadedLyrics(trackKey, parsed);
                    return true;
                }
            }

            // 2. Check user's Music folder for matching .lrc sidecar files.
            var musicDir = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
            if (!string.IsNullOrWhiteSpace(musicDir) && Directory.Exists(musicDir))
            {
                var safeTitle = SanitizeFileToken(title);
                var safeArtist = SanitizeFileToken(artist ?? string.Empty);

                var candidates = new List<string> { Path.Combine(musicDir, $"{safeTitle}.lrc") };
                if (!string.IsNullOrWhiteSpace(safeArtist))
                {
                    candidates.Insert(0, Path.Combine(musicDir, $"{safeArtist} - {safeTitle}.lrc"));
                }

                foreach (var candidate in candidates)
                {
                    if (File.Exists(candidate))
                    {
                        var parsed = ParseLrcLines(File.ReadAllLines(candidate));
                        if (parsed.Count > 0)
                        {
                            SetLoadedLyrics(trackKey, parsed);
                            return true;
                        }
                    }
                }
            }
        }
        catch
        {
            // Ignore unauthorized subfolders or IO issues gracefully.
        }

        return false;
    }

    public static async Task EnsureLyricsForTrackAsync(
        string? title,
        string? artist,
        string? album,
        TimeSpan duration,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(title)) return;
        if (TryAutoLoadLocalSidecar(title, artist)) return;

        var trackKey = BuildTrackKey(title, artist);
        lock (Sync)
        {
            if (string.Equals(_loadedTrackKey, trackKey, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
            if (_isFetching && string.Equals(_inFlightTrackKey, trackKey, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            // Clear stale lyrics from the previous track immediately so old lines don't linger.
            LoadedLines.Clear();
            _loadedTrackKey = string.Empty;
            _inFlightTrackKey = trackKey;
            _isFetching = true;
        }

        LyricsChanged?.Invoke(null, EventArgs.Empty);

        try
        {
            var rawLrc = await FetchFromLrcLibAsync(title, artist, album, duration, cancellationToken).ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(rawLrc))
            {
                var parsed = ParseLrcLines(rawLrc.Split('\n'));
                if (parsed.Count > 0)
                {
                    TryWriteCache(trackKey, rawLrc);
                    SetLoadedLyrics(trackKey, parsed);
                    return;
                }
            }

            // Mark track attempted so we don't hammer the API on every UI refresh.
            lock (Sync)
            {
                if (string.Equals(_inFlightTrackKey, trackKey, StringComparison.OrdinalIgnoreCase))
                {
                    _loadedTrackKey = trackKey;
                }
            }
        }
        catch
        {
            // Network/timeout failure falls back cleanly to offline state.
        }
        finally
        {
            lock (Sync)
            {
                if (string.Equals(_inFlightTrackKey, trackKey, StringComparison.OrdinalIgnoreCase))
                {
                    _isFetching = false;
                }
            }
            LyricsChanged?.Invoke(null, EventArgs.Empty);
        }
    }

    private static async Task<string?> FetchFromLrcLibAsync(
        string title,
        string? artist,
        string? album,
        TimeSpan duration,
        CancellationToken ct)
    {
        var cleanTitle = CleanTrackTitle(title);
        var cleanArtist = (artist ?? string.Empty).Split([',', '&'], 2)[0].Trim();

        // 1. Exact endpoint with full or cleaned metadata
        if (!string.IsNullOrWhiteSpace(cleanArtist))
        {
            var durParam = duration.TotalSeconds > 5 ? $"&duration={(int)Math.Round(duration.TotalSeconds)}" : string.Empty;
            var albumParam = !string.IsNullOrWhiteSpace(album) ? $"&album_name={Uri.EscapeDataString(album)}" : string.Empty;
            var url = $"https://lrclib.net/api/get?artist_name={Uri.EscapeDataString(cleanArtist)}&track_name={Uri.EscapeDataString(cleanTitle)}{albumParam}{durParam}";
            var synced = await TryGetSyncedFieldAsync(url, ct).ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(synced)) return synced;
        }

        // 2. Search endpoint fallback (handles soundtrack suffixes like "Sunflower - Spider-Man: Into the...")
        var query = string.IsNullOrWhiteSpace(cleanArtist) ? cleanTitle : $"{cleanArtist} {cleanTitle}";
        var searchUrl = $"https://lrclib.net/api/search?q={Uri.EscapeDataString(query)}";
        using var resp = await Http.GetAsync(searchUrl, ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode) return null;

        await using var stream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return null;

        foreach (var item in doc.RootElement.EnumerateArray())
        {
            if (item.TryGetProperty("syncedLyrics", out var syncedProp) &&
                syncedProp.ValueKind == JsonValueKind.String)
            {
                var lrc = syncedProp.GetString();
                if (!string.IsNullOrWhiteSpace(lrc)) return lrc;
            }
        }

        return null;
    }

    private static async Task<string?> TryGetSyncedFieldAsync(string url, CancellationToken ct)
    {
        using var resp = await Http.GetAsync(url, ct).ConfigureAwait(false);
        if (resp.StatusCode == HttpStatusCode.NotFound || !resp.IsSuccessStatusCode) return null;

        await using var stream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);
        if (doc.RootElement.ValueKind == JsonValueKind.Object &&
            doc.RootElement.TryGetProperty("syncedLyrics", out var syncedProp) &&
            syncedProp.ValueKind == JsonValueKind.String)
        {
            return syncedProp.GetString();
        }
        return null;
    }

    private static string CleanTrackTitle(string title)
    {
        // Strip common Spotify/YouTube suffixes such as " - From ...", " - Spider-Man...", "(feat. ...)"
        var t = ParenSuffixRegex().Replace(title, string.Empty).Trim();
        var dashIdx = t.IndexOf(" - ", StringComparison.Ordinal);
        if (dashIdx > 2)
        {
            t = t[..dashIdx].Trim();
        }
        return string.IsNullOrWhiteSpace(t) ? title.Trim() : t;
    }

    public static (IReadOnlyList<LrcLine> Lines, int ActiveIndex) GetWindowedState(TimeSpan playbackPosition)
    {
        lock (Sync)
        {
            if (LoadedLines.Count == 0)
            {
                return (Array.Empty<LrcLine>(), -1);
            }

            var adjusted = playbackPosition + _syncOffset;
            if (adjusted < TimeSpan.Zero) adjusted = TimeSpan.Zero;

            var active = LoadedLines.FindLastIndex(l => l.Timestamp <= adjusted);
            if (active < 0) active = 0;
            return (LoadedLines.ToArray(), active);
        }
    }

    public static (string Prev, string Current, string Next, bool HasLyrics) GetThreeLineTriplet(TimeSpan playbackPosition)
    {
        var (lines, active) = GetWindowedState(playbackPosition);
        if (lines.Count == 0 || active < 0)
        {
            return (string.Empty, string.Empty, string.Empty, false);
        }

        var prev = active > 0 ? lines[active - 1].Text : string.Empty;
        var curr = lines[active].Text;
        var next = active + 1 < lines.Count ? lines[active + 1].Text : string.Empty;
        return (prev, curr, next, true);
    }

    public static List<LrcLine> ParseLrcLines(IEnumerable<string> rawLines)
    {
        var list = new List<LrcLine>();
        var regex = LrcTagRegex();
        foreach (var raw in rawLines)
        {
            var m = regex.Match(raw);
            if (m.Success &&
                int.TryParse(m.Groups[1].Value, out var mins) &&
                double.TryParse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var secs))
            {
                var lyric = m.Groups[3].Value.Trim();
                if (!string.IsNullOrWhiteSpace(lyric))
                {
                    list.Add(new LrcLine(TimeSpan.FromMinutes(mins) + TimeSpan.FromSeconds(secs), lyric));
                }
            }
        }

        list.Sort((a, b) => a.Timestamp.CompareTo(b.Timestamp));
        return list;
    }

    private static void SetLoadedLyrics(string trackKey, List<LrcLine> parsed)
    {
        lock (Sync)
        {
            LoadedLines.Clear();
            LoadedLines.AddRange(parsed);
            _loadedTrackKey = trackKey;
        }
        LyricsChanged?.Invoke(null, EventArgs.Empty);
    }

    private static string BuildTrackKey(string? title, string? artist) =>
        $"{(artist ?? string.Empty).Trim()}|{(title ?? string.Empty).Trim()}";

    private static string GetCacheFilePath(string trackKey)
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            AppMetadata.LocalDataFolderName,
            "lyrics");
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(trackKey.ToLowerInvariant())))[..16];
        return Path.Combine(dir, $"{hash}.lrc");
    }

    private static void TryWriteCache(string trackKey, string rawLrc)
    {
        try
        {
            var path = GetCacheFilePath(trackKey);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, rawLrc);
        }
        catch
        {
            // Cache write failures are non-fatal.
        }
    }

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(6) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Avora", AppMetadata.AppVersion));
        return client;
    }

    private static string SanitizeFileToken(string value)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return new string(value.Where(c => !invalid.Contains(c)).ToArray()).Trim();
    }

    [GeneratedRegex(@"\[(\d{1,2}):(\d{2}(?:\.\d{1,3})?)\](.*)")]
    private static partial Regex LrcTagRegex();

    [GeneratedRegex(@"\s*[\(\[].*?[\)\]]")]
    private static partial Regex ParenSuffixRegex();
}
