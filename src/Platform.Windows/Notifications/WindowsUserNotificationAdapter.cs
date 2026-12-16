using System.Runtime.InteropServices;
using System.Text;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Platform.Notifications;

/// <summary>
/// Safe adapter for Windows UserNotificationListener.
/// Safely inspects package identity first via GetCurrentPackageFullName so unpackaged runs
/// never crash with 0x80073D54, and activates real toast forwarding when MSIX Sparse Package identity is active.
/// </summary>
public sealed class WindowsUserNotificationAdapter : IOsNotificationFeedProvider
{
    private const int AppModelErrorNoPackage = 15700;

    private readonly IDiagnosticLogger? _logger;
    private readonly HashSet<uint> _seenNotificationIds = [];
    private UserNotificationListener? _listener;
    private bool _isListening;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetCurrentPackageFullName(ref int packageFullNameLength, StringBuilder? packageFullName);

    public WindowsUserNotificationAdapter(IDiagnosticLogger? logger = null)
    {
        _logger = logger;
        HasPackageIdentity = DetectPackageIdentity();
        AccessStatus = HasPackageIdentity
            ? "Available (Pending Permission)"
            : "Requires Sparse MSIX Identity";
    }

    public bool HasPackageIdentity { get; }
    public string AccessStatus { get; private set; }

    public event EventHandler<IslandActivity>? NotificationReceived;

    public async Task<bool> StartAsync(CancellationToken cancellationToken = default)
    {
        if (!HasPackageIdentity)
        {
            AccessStatus = "Requires Sparse MSIX Identity";
            _logger?.Info(nameof(WindowsUserNotificationAdapter),
                "Running unpackaged; UserNotificationListener skipped safely (0x80073D54 avoided). Register Sparse MSIX to enable OS toast forwarding.");
            return false;
        }

        try
        {
            _listener = UserNotificationListener.Current;
            var status = await _listener.RequestAccessAsync().AsTask(cancellationToken).ConfigureAwait(false);
            AccessStatus = status.ToString();
            if (status != UserNotificationListenerAccessStatus.Allowed)
            {
                _logger?.Warning(nameof(WindowsUserNotificationAdapter), $"UserNotificationListener access status: {status}.");
                return false;
            }

            if (!_isListening)
            {
                _listener.NotificationChanged += OnNotificationChanged;
                _isListening = true;
            }

            _ = PollNotificationsAsync(cancellationToken);
            return true;
        }
        catch (Exception ex)
        {
            AccessStatus = "Unavailable";
            _logger?.Warning(nameof(WindowsUserNotificationAdapter), $"UserNotificationListener initialization failed cleanly: {ex.Message}");
            return false;
        }
    }

    public void Stop()
    {
        if (_listener is not null && _isListening)
        {
            try
            {
                _listener.NotificationChanged -= OnNotificationChanged;
            }
            catch
            {
            }
        }

        _isListening = false;
    }

    public void Dispose() => Stop();

    private void OnNotificationChanged(UserNotificationListener sender, UserNotificationChangedEventArgs args)
    {
        if (args.ChangeKind != UserNotificationChangedKind.Added)
        {
            return;
        }

        _ = PollNotificationsAsync(CancellationToken.None);
    }

    private async Task PollNotificationsAsync(CancellationToken cancellationToken)
    {
        if (_listener is null)
        {
            return;
        }

        try
        {
            var items = await _listener.GetNotificationsAsync(NotificationKinds.Toast).AsTask(cancellationToken).ConfigureAwait(false);
            foreach (var note in items)
            {
                lock (_seenNotificationIds)
                {
                    if (!_seenNotificationIds.Add(note.Id))
                    {
                        continue;
                    }
                }

                var appName = note.AppInfo?.DisplayInfo?.DisplayName ?? "Windows Notification";
                var textParts = note.Notification?.Visual?.Bindings
                    .SelectMany(b => b.GetTextElements())
                    .Select(t => t.Text?.Trim())
                    .Where(t => !string.IsNullOrWhiteSpace(t))
                    .ToList() ?? [];

                var title = textParts.FirstOrDefault() ?? appName;
                var body = textParts.Count > 1 ? string.Join(" — ", textParts.Skip(1)) : "New Windows notification";

                NotificationReceived?.Invoke(this, new IslandActivity
                {
                    Id = $"win-toast-{note.Id}",
                    Kind = ActivityKind.Notification,
                    SourceApp = appName,
                    Title = title,
                    Subtitle = body,
                    Priority = ActivityPriority.High,
                    State = ActivityLifecycleState.Active,
                    CreatedUtc = note.CreationTime,
                    ExpiresUtc = DateTimeOffset.UtcNow.AddSeconds(12)
                });
            }
        }
        catch (Exception ex)
        {
            _logger?.Warning(nameof(WindowsUserNotificationAdapter), $"Failed reading toast notifications: {ex.Message}");
        }
    }

    public static bool DetectPackageIdentity()
    {
        try
        {
            var len = 0;
            var rc = GetCurrentPackageFullName(ref len, null);
            return rc != AppModelErrorNoPackage && len > 0;
        }
        catch
        {
            return false;
        }
    }
}
