using System.Globalization;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Platform.Telemetry;

/// <summary>
/// Optional out-of-process PresentMon / DXGI ETW FPS provider.
/// Never injects DLLs or hooks DirectX inside game processes; either discovers a user-installed
/// external PresentMon binary/CSV telemetry stream or transparently reports unavailable.
/// </summary>
public sealed class PresentMonFpsProvider : IFpsTelemetryProvider
{
    private readonly IDiagnosticLogger? _logger;
    private readonly object _sync = new();

    private string? _sourcePath;
    private string? _discoveredBinaryPath;
    private string? _lastHeaderLine;
    private FpsTelemetryReading? _lastReading;

    public PresentMonFpsProvider(IDiagnosticLogger? logger = null)
    {
        _logger = logger;
        _discoveredBinaryPath = DiscoverPresentMonBinary();
    }

    public bool IsAvailable
    {
        get
        {
            lock (_sync)
            {
                return !string.IsNullOrWhiteSpace(_sourcePath) && File.Exists(_sourcePath)
                    || !string.IsNullOrWhiteSpace(_discoveredBinaryPath) && File.Exists(_discoveredBinaryPath);
            }
        }
    }

    public string CapabilityNote
    {
        get
        {
            lock (_sync)
            {
                if (!string.IsNullOrWhiteSpace(_sourcePath) && File.Exists(_sourcePath))
                {
                    return $"PresentMon CSV stream connected ({Path.GetFileName(_sourcePath)}).";
                }

                if (!string.IsNullOrWhiteSpace(_discoveredBinaryPath) && File.Exists(_discoveredBinaryPath))
                {
                    return $"PresentMon detected at '{Path.GetFileName(_discoveredBinaryPath)}' (out-of-process ETW ready).";
                }

                return "FPS unavailable — install optional Intel PresentMon or point Gaming settings to a PresentMon CSV stream (zero game injection).";
            }
        }
    }

    public void ConfigureTelemetrySource(string? sourcePathOrPipe)
    {
        lock (_sync)
        {
            _sourcePath = string.IsNullOrWhiteSpace(sourcePathOrPipe) ? null : sourcePathOrPipe.Trim();
            _lastHeaderLine = null;
            _lastReading = null;
        }
    }

    public FpsTelemetryReading? TrySampleForProcess(int processId, string? processName = null)
    {
        string? csvPath;
        lock (_sync)
        {
            csvPath = _sourcePath;
        }

        if (string.IsNullOrWhiteSpace(csvPath) || !File.Exists(csvPath))
        {
            return null;
        }

        try
        {
            using var stream = new FileStream(csvPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = new StreamReader(stream);

            var header = reader.ReadLine();
            if (string.IsNullOrWhiteSpace(header))
            {
                return _lastReading;
            }

            _lastHeaderLine = header;
            string? matchingLine = null;
            string? latestLine = null;
            while (reader.ReadLine() is { } line)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                latestLine = line;
                if (!string.IsNullOrWhiteSpace(processName) && line.Contains(processName, StringComparison.OrdinalIgnoreCase))
                {
                    matchingLine = line;
                }
                else if (processId > 0 && line.Contains($",{processId},", StringComparison.Ordinal))
                {
                    matchingLine = line;
                }
            }

            var targetRow = matchingLine ?? latestLine;
            if (targetRow is not null && TryParsePresentMonCsvLine(_lastHeaderLine, targetRow, out var parsed) && parsed is not null)
            {
                _lastReading = parsed;
            }
        }
        catch (Exception ex)
        {
            _logger?.Warning(nameof(PresentMonFpsProvider), $"Could not read PresentMon telemetry stream '{csvPath}': {ex.Message}");
        }

        return _lastReading;
    }

    public bool TryParsePresentMonCsvLine(string headerCsvLine, string dataCsvLine, out FpsTelemetryReading? reading)
    {
        reading = null;
        if (string.IsNullOrWhiteSpace(headerCsvLine) || string.IsNullOrWhiteSpace(dataCsvLine))
        {
            return false;
        }

        var headers = headerCsvLine.Split(',');
        var cells = dataCsvLine.Split(',');
        if (headers.Length == 0 || cells.Length < headers.Length)
        {
            return false;
        }

        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < headers.Length; i++)
        {
            map[headers[i].Trim()] = cells[i].Trim();
        }

        double? fps = null;
        if (TryGetDouble(map, "DisplayedFps", out var dispFps) && dispFps > 0)
        {
            fps = dispFps;
        }
        else if (TryGetDouble(map, "FPS", out var plainFps) && plainFps > 0)
        {
            fps = plainFps;
        }

        double? frameTimeMs = null;
        if (TryGetDouble(map, "MsBetweenPresents", out var msPresents) && msPresents > 0)
        {
            frameTimeMs = msPresents;
            fps ??= 1000.0 / msPresents;
        }
        else if (TryGetDouble(map, "FrameTimeMs", out var ft) && ft > 0)
        {
            frameTimeMs = ft;
            fps ??= 1000.0 / ft;
        }

        if (fps is null or <= 0 || double.IsNaN(fps.Value) || double.IsInfinity(fps.Value))
        {
            return false;
        }

        var onePctLow = TryGetDouble(map, "1%Low", out var low) ? low : (double?)null;
        var source = map.TryGetValue("Application", out var app) && !string.IsNullOrWhiteSpace(app)
            ? $"PresentMon ETW • {app}"
            : "PresentMon ETW";

        reading = new FpsTelemetryReading(
            Math.Round(fps.Value, 1),
            frameTimeMs is double ms ? Math.Round(ms, 2) : null,
            onePctLow is double lp ? Math.Round(lp, 1) : null,
            source,
            DateTimeOffset.UtcNow);
        return true;
    }

    public void Dispose()
    {
    }

    private static bool TryGetDouble(Dictionary<string, string> map, string key, out double value)
    {
        value = 0;
        return map.TryGetValue(key, out var raw)
            && double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    private static string? DiscoverPresentMonBinary()
    {
        var candidates = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Intel", "PresentMon", "PresentMon.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "PresentMon", "PresentMon.exe")
        };

        return candidates.FirstOrDefault(File.Exists);
    }
}
