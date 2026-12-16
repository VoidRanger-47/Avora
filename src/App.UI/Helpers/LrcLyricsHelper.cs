using System.Globalization;
using System.Text.RegularExpressions;

namespace WinPersonalization.App.Helpers;

/// <summary>
/// Shared local .LRC lyrics parser, sidecar auto-matcher, and sync-offset store
/// shared between the Dynamic Island inline lyrics view and the full-screen LyricsOverlayWindow.
/// </summary>
public static partial class LrcLyricsHelper
{
    public sealed record LrcLine(TimeSpan Timestamp, string Text);

    private static readonly object Sync = new();
    private static readonly List<LrcLine> LoadedLines = [];
    private static string _loadedTrackKey = string.Empty;
    private static TimeSpan _syncOffset = TimeSpan.Zero;

    public static event EventHandler? LyricsChanged;

    public static TimeSpan SyncOffset
    {
        get { lock (Sync) return _syncOffset; }
    }

    public static bool HasLoadedLyrics
    {
        get { lock (Sync) return LoadedLines.Count > 0; }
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

        var trackKey = $"{artist}|{title}".Trim();
        lock (Sync)
        {
            if (string.Equals(_loadedTrackKey, trackKey, StringComparison.OrdinalIgnoreCase) && LoadedLines.Count > 0)
            {
                return true;
            }
        }

        try
        {
            var musicDir = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
            if (string.IsNullOrWhiteSpace(musicDir) || !Directory.Exists(musicDir)) return false;

            var safeTitle = SanitizeFileToken(title);
            var safeArtist = SanitizeFileToken(artist ?? string.Empty);

            var candidates = new List<string>
            {
                Path.Combine(musicDir, $"{safeTitle}.lrc")
            };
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
                        lock (Sync)
                        {
                            LoadedLines.Clear();
                            LoadedLines.AddRange(parsed);
                            _loadedTrackKey = trackKey;
                        }
                        LyricsChanged?.Invoke(null, EventArgs.Empty);
                        return true;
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

    private static string SanitizeFileToken(string value)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return new string(value.Where(c => !invalid.Contains(c)).ToArray()).Trim();
    }

    [GeneratedRegex(@"\[(\d{1,2}):(\d{2}(?:\.\d{1,3})?)\](.*)")]
    private static partial Regex LrcTagRegex();
}
