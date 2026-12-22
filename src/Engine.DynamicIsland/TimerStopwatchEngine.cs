using System.Diagnostics;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;
using ActivityKind = WinPersonalization.Core.Models.ActivityKind;

namespace WinPersonalization.DynamicIsland;

public sealed class TimerStopwatchEngine : IDisposable
{
    public const string TimerActivityId = "builtin-timer-stopwatch";

    private readonly IActivityManager _activityManager;
    private readonly Stopwatch _stopwatch = new();
    private readonly Timer _tickTimer;

    private bool _isCountdownMode = true;
    private TimeSpan _countdownTarget = TimeSpan.FromMinutes(5);
    private TimeSpan _elapsedBeforePause = TimeSpan.Zero;
    private bool _isRunning;

    public TimerStopwatchEngine(IActivityManager activityManager)
    {
        _activityManager = activityManager;
        _tickTimer = new Timer(_ => OnTick(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    public event EventHandler? StateChanged;

    public bool IsRunning => _isRunning;
    public bool IsCountdownMode => _isCountdownMode;
    public TimeSpan CountdownTarget => _countdownTarget;

    public TimeSpan CurrentDisplayTime
    {
        get
        {
            var elapsed = _elapsedBeforePause + (_isRunning ? _stopwatch.Elapsed : TimeSpan.Zero);
            if (_isCountdownMode)
            {
                var remaining = _countdownTarget - elapsed;
                return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
            }

            return elapsed;
        }
    }

    public void ConfigureCountdown(TimeSpan duration)
    {
        StopAndReset();
        _isCountdownMode = true;
        _countdownTarget = duration > TimeSpan.Zero ? duration : TimeSpan.FromMinutes(1);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ConfigureStopwatch()
    {
        StopAndReset();
        _isCountdownMode = false;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void StartOrResume()
    {
        if (_isRunning)
        {
            return;
        }

        _stopwatch.Restart();
        _isRunning = true;
        _tickTimer.Change(TimeSpan.Zero, TimeSpan.FromMilliseconds(500));
        PublishActivity();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Pause()
    {
        if (!_isRunning)
        {
            return;
        }

        _elapsedBeforePause += _stopwatch.Elapsed;
        _stopwatch.Reset();
        _isRunning = false;
        _tickTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        PublishActivity();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void StopAndReset()
    {
        _stopwatch.Reset();
        _elapsedBeforePause = TimeSpan.Zero;
        _isRunning = false;
        _tickTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _activityManager.Dismiss(TimerActivityId);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnTick()
    {
        if (_isCountdownMode && CurrentDisplayTime <= TimeSpan.Zero)
        {
            _stopwatch.Reset();
            _elapsedBeforePause = _countdownTarget;
            _isRunning = false;
            _tickTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

            _activityManager.PublishOrUpdate(new IslandActivity
            {
                Id = TimerActivityId,
                SourceApp = "Timer",
                SourceModule = IslandModuleId.TimerAndStopwatch,
                Kind = ActivityKind.Timer,
                Priority = ActivityPriority.Critical,
                Title = "Timer Complete",
                Subtitle = $"{FormatDuration(_countdownTarget)} finished",
                IconGlyph = "\uE916",
                Progress = 1.0,
                AutoExpand = true,
                IsTransient = true,
                ExpiresUtc = DateTimeOffset.UtcNow.AddSeconds(10)
            });
        }
        else
        {
            PublishActivity();
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void PublishActivity()
    {
        var display = CurrentDisplayTime;
        double? progress = _isCountdownMode && _countdownTarget.TotalSeconds > 0
            ? Math.Clamp(1.0 - (display.TotalSeconds / _countdownTarget.TotalSeconds), 0, 1)
            : null;

        _activityManager.PublishOrUpdate(new IslandActivity
        {
            Id = TimerActivityId,
            SourceApp = _isCountdownMode ? "Timer" : "Stopwatch",
            SourceModule = IslandModuleId.TimerAndStopwatch,
            Kind = ActivityKind.Timer,
            Priority = ActivityPriority.High,
            Title = $"{(_isCountdownMode ? "Timer" : "Stopwatch")} • {FormatDuration(display)}",
            Subtitle = _isRunning ? "Running" : "Paused",
            IconGlyph = "\uE916",
            Progress = progress,
            IsTransient = false
        });
    }

    public static string FormatDuration(TimeSpan ts) =>
        ts.TotalHours >= 1 ? ts.ToString(@"hh\:mm\:ss") : ts.ToString(@"mm\:ss");

    public void Dispose() => _tickTimer.Dispose();
}
