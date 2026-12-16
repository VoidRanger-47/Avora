using System.Runtime.InteropServices;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Platform.Shell;

/// <summary>
/// Watches Lock Keys (CapsLock, NumLock), Master Volume changes, and screenshot clipboard notifications
/// to emit clean, transient Dynamic Island OSD pills only when transitions occur.
/// </summary>
public sealed class LockKeysAndOsdMonitor : IDisposable
{
    private const int VkCapital = 0x14;
    private const int VkNumLock = 0x90;

    private readonly IUniversalActivityEngine _activityEngine;
    private readonly IDiagnosticLogger? _logger;
    private Timer? _timer;
    private bool _capsOn;
    private bool _numOn;
    private int? _lastVolume;
    private bool _initialized;

    public bool EnableLockKeyOsd { get; set; } = true;
    public bool EnableVolumeOsd { get; set; } = true;

    [DllImport("user32.dll")]
    private static extern short GetKeyState(int nVirtKey);

    public LockKeysAndOsdMonitor(IUniversalActivityEngine activityEngine, IDiagnosticLogger? logger = null)
    {
        _activityEngine = activityEngine;
        _logger = logger;
    }

    public void Start()
    {
        if (_timer is not null)
        {
            return;
        }

        _capsOn = IsToggleKeyOn(VkCapital);
        _numOn = IsToggleKeyOn(VkNumLock);
        _lastVolume = MasterAudioAndBrightnessService.GetMasterVolumePercent();
        _initialized = true;

        _timer = new Timer(_ => PollTransitions(), null, TimeSpan.FromMilliseconds(350), TimeSpan.FromMilliseconds(350));
    }

    public void Stop()
    {
        _timer?.Dispose();
        _timer = null;
    }

    public void Dispose() => Stop();

    private void PollTransitions()
    {
        if (!_initialized)
        {
            return;
        }

        try
        {
            if (EnableLockKeyOsd)
            {
                var capsNow = IsToggleKeyOn(VkCapital);
                if (capsNow != _capsOn)
                {
                    _capsOn = capsNow;
                    PublishOsd(
                        "osd-lock-key",
                        IslandModuleId.LockKeys,
                        ActivityKind.SystemAlert,
                        capsNow ? "Caps Lock On" : "Caps Lock Off",
                        "Lock Key Indicator",
                        "\uE765");
                }

                var numNow = IsToggleKeyOn(VkNumLock);
                if (numNow != _numOn)
                {
                    _numOn = numNow;
                    PublishOsd(
                        "osd-lock-key",
                        IslandModuleId.LockKeys,
                        ActivityKind.SystemAlert,
                        numNow ? "Num Lock On" : "Num Lock Off",
                        "Lock Key Indicator",
                        "\uE765");
                }
            }

            if (EnableVolumeOsd)
            {
                var volNow = MasterAudioAndBrightnessService.GetMasterVolumePercent();
                if (volNow is int v && _lastVolume is int prev && Math.Abs(v - prev) >= 1)
                {
                    _lastVolume = v;
                    PublishOsd(
                        "osd-master-volume",
                        IslandModuleId.VolumeBrightnessOsd,
                        ActivityKind.SystemAlert,
                        $"Volume {v}%",
                        "System Audio Output",
                        v == 0 ? "\uE74F" : "\uE767",
                        progress: v / 100.0);
                }
                else
                {
                    _lastVolume = volNow;
                }
            }
        }
        catch (Exception ex)
        {
            _logger?.Warning(nameof(LockKeysAndOsdMonitor), $"OSD poll warning: {ex.Message}");
        }
    }

    private void PublishOsd(
        string id,
        IslandModuleId module,
        ActivityKind kind,
        string title,
        string subtitle,
        string glyph,
        double? progress = null)
    {
        _activityEngine.PublishOrUpdate(new IslandActivity
        {
            Id = id,
            GroupKey = "osd",
            SourceApp = "Windows",
            SourceModule = module,
            Kind = kind,
            Priority = ActivityPriority.High,
            Title = title,
            Subtitle = subtitle,
            IconGlyph = glyph,
            Progress = progress,
            IsTransient = true,
            ExpiresUtc = DateTimeOffset.UtcNow.AddSeconds(2.5)
        });
    }

    private static bool IsToggleKeyOn(int vk) => (GetKeyState(vk) & 0x0001) != 0;
}
