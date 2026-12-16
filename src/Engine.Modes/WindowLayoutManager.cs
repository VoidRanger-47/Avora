using System.Runtime.InteropServices;
using System.Text;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Modes;

public sealed record MonitorWorkArea(
    int MonitorIndex,
    bool IsPrimary,
    int WorkLeft,
    int WorkTop,
    int WorkWidth,
    int WorkHeight);

public sealed record DesktopWindowInfo(
    IntPtr Handle,
    string ProcessName,
    string ClassName,
    string Title,
    int MonitorIndex,
    bool IsVisible,
    bool IsMinimized,
    bool IsMaximized,
    bool IsToolWindow,
    bool IsChildWindow,
    bool IsCloaked,
    uint ProcessId);

public interface IWindowPlatformAdapter
{
    IReadOnlyList<MonitorWorkArea> GetMonitors();
    IReadOnlyList<DesktopWindowInfo> EnumerateWindows();
    bool RepositionWindow(DesktopWindowInfo window, int x, int y, int width, int height);
}

/// <summary>
/// Phase 4 Window Layout Studio Manager — persists window layout presets and safely repositions
/// visible, non-minimized user windows across monitor work areas via Win32 APIs.
/// </summary>
public sealed class WindowLayoutManager : IWindowLayoutManager
{
    private const string StorageFileName = "window-layouts.json";

    private static readonly HashSet<string> BuiltInPresetIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "layout-split-50-50",
        "layout-focus-center-side",
        "layout-dev-ide-terminal",
        "layout-quad-grid"
    };

    private static readonly HashSet<string> ProtectedShellClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd",
        "Progman",
        "WorkerW",
        "DV2ControlHost",
        "NotifyIconOverflowWindow",
        "TaskListThumbnailWnd",
        "MultitaskingViewFrame",
        "ForegroundStaging",
        "Windows.UI.Core.CoreWindow",
        "EdgeUiInputTopWndClass",
        "EdgeUiInputWndClass",
        "Shell_CharmWindow",
        "ImmersiveLauncher"
    };

    private static readonly HashSet<string> ProtectedSystemProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "searchhost",
        "startmenuexperiencehost",
        "shellexperiencehost",
        "lockapp",
        "textinputhost",
        "dwm",
        "csrss",
        "winlogon",
        "widgets",
        "widgetservice",
        "gamebar",
        "gamebarftserver"
    };

    private readonly string _storageFilePath;
    private readonly IDiagnosticLogger? _logger;
    private readonly IWindowPlatformAdapter _platformAdapter;
    private readonly uint _currentProcessId;

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly object _sync = new();
    private readonly List<WindowLayoutPreset> _presets = [];
    private bool _isLoaded;

    public WindowLayoutManager(
        string storageDirectoryPath,
        IDiagnosticLogger? logger = null,
        IWindowPlatformAdapter? platformAdapter = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storageDirectoryPath);
        Directory.CreateDirectory(storageDirectoryPath);
        _storageFilePath = Path.Combine(storageDirectoryPath, StorageFileName);

        _logger = logger;
        _platformAdapter = platformAdapter ?? new Win32WindowPlatformAdapter();
        _currentProcessId = (uint)Environment.ProcessId;
        _presets.AddRange(CreateBuiltInPresets());
    }

    public IReadOnlyList<WindowLayoutPreset> Presets
    {
        get
        {
            lock (_sync)
            {
                return _presets.Select(ModesPersistenceHelper.ClonePreset).ToList();
            }
        }
    }

    public static bool IsBuiltInPreset(string presetId) => BuiltInPresetIds.Contains(presetId);

    public static bool IsEligibleUserWindow(DesktopWindowInfo window, uint currentProcessId)
    {
        if (window.Handle == IntPtr.Zero ||
            !window.IsVisible ||
            window.IsMinimized ||
            window.IsToolWindow ||
            window.IsChildWindow ||
            window.IsCloaked ||
            window.ProcessId == 0 ||
            window.ProcessId == currentProcessId)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(window.Title) || string.IsNullOrWhiteSpace(window.ProcessName))
        {
            return false;
        }

        if (ProtectedShellClasses.Contains(window.ClassName))
        {
            return false;
        }

        var normalizedProc = ModesPersistenceHelper.NormalizeProcessName(window.ProcessName);
        if (string.IsNullOrEmpty(normalizedProc) || ProtectedSystemProcesses.Contains(normalizedProc))
        {
            return false;
        }

        return true;
    }

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var persisted = await ModesPersistenceHelper
                .ReadJsonOrDefaultAsync<List<WindowLayoutPreset>>(_storageFilePath, _logger, nameof(WindowLayoutManager), cancellationToken)
                .ConfigureAwait(false);

            var seeds = CreateBuiltInPresets();
            var merged = new List<WindowLayoutPreset>();

            if (persisted is not null && persisted.Count > 0)
            {
                foreach (var preset in persisted)
                {
                    if (string.IsNullOrWhiteSpace(preset.Id))
                    {
                        preset.Id = $"layout-{Guid.NewGuid().ToString("N")[..8]}";
                    }

                    preset.Slots ??= [];
                    merged.Add(ModesPersistenceHelper.ClonePreset(preset));
                }

                foreach (var seed in seeds)
                {
                    if (!merged.Any(p => string.Equals(p.Id, seed.Id, StringComparison.OrdinalIgnoreCase)))
                    {
                        merged.Add(seed);
                    }
                }
            }
            else
            {
                merged.AddRange(seeds);
            }

            lock (_sync)
            {
                _presets.Clear();
                _presets.AddRange(merged);
                _isLoaded = true;
            }

            if (persisted is null)
            {
                await SavePresetsUnsafeAsync(cancellationToken).ConfigureAwait(false);
            }

            _logger?.Info(nameof(WindowLayoutManager), $"Loaded {merged.Count} window layout preset(s).");
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SavePresetAsync(WindowLayoutPreset preset, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(preset);

        await EnsureLoadedAsync(cancellationToken).ConfigureAwait(false);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var copy = ModesPersistenceHelper.ClonePreset(preset);
            if (string.IsNullOrWhiteSpace(copy.Id))
            {
                copy.Id = $"layout-{Guid.NewGuid().ToString("N")[..8]}";
            }

            copy.Name = string.IsNullOrWhiteSpace(copy.Name) ? "Custom Layout" : copy.Name.Trim();

            lock (_sync)
            {
                var idx = _presets.FindIndex(p => string.Equals(p.Id, copy.Id, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0)
                {
                    _presets[idx] = copy;
                }
                else
                {
                    _presets.Add(copy);
                }
            }

            await SavePresetsUnsafeAsync(cancellationToken).ConfigureAwait(false);
            _logger?.Info(nameof(WindowLayoutManager), $"Saved window layout preset '{copy.Name}' ({copy.Id}).");
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> DeletePresetAsync(string presetId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(presetId) || BuiltInPresetIds.Contains(presetId))
        {
            return false;
        }

        await EnsureLoadedAsync(cancellationToken).ConfigureAwait(false);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            lock (_sync)
            {
                var removed = _presets.RemoveAll(p => string.Equals(p.Id, presetId, StringComparison.OrdinalIgnoreCase));
                if (removed == 0)
                {
                    return false;
                }
            }

            await SavePresetsUnsafeAsync(cancellationToken).ConfigureAwait(false);
            _logger?.Info(nameof(WindowLayoutManager), $"Deleted window layout preset '{presetId}'.");
            return true;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<(int RepositionedCount, string Message)> ApplyLayoutAsync(string presetId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(presetId))
        {
            return (0, "Layout preset ID is required.");
        }

        await EnsureLoadedAsync(cancellationToken).ConfigureAwait(false);

        WindowLayoutPreset? preset;
        lock (_sync)
        {
            var match = _presets.FirstOrDefault(p => string.Equals(p.Id, presetId, StringComparison.OrdinalIgnoreCase));
            preset = match is null ? null : ModesPersistenceHelper.ClonePreset(match);
        }

        if (preset is null)
        {
            return (0, $"Window layout preset '{presetId}' was not found.");
        }

        if (preset.Slots.Count == 0)
        {
            return (0, $"Layout '{preset.Name}' has no slots defined.");
        }

        var monitors = _platformAdapter.GetMonitors();
        if (monitors.Count == 0)
        {
            return (0, "No active display monitors were detected.");
        }

        var eligibleWindows = _platformAdapter
            .EnumerateWindows()
            .Where(w => IsEligibleUserWindow(w, _currentProcessId))
            .ToList();

        if (eligibleWindows.Count == 0)
        {
            return (0, $"No eligible visible non-minimized user windows found for '{preset.Name}'.");
        }

        var usedHandles = new HashSet<IntPtr>();
        var plannedMoves = new List<(WindowLayoutSlot Slot, DesktopWindowInfo Window)>();

        // Pass 1: Process-targeted slots first so wildcards don't steal explicit targets
        foreach (var slot in preset.Slots.Where(s => !IsWildcardProcess(s.ProcessName)))
        {
            var targets = ParseProcessTargets(slot.ProcessName);
            var candidate = eligibleWindows.FirstOrDefault(w =>
                !usedHandles.Contains(w.Handle) &&
                targets.Contains(ModesPersistenceHelper.NormalizeProcessName(w.ProcessName)));

            if (candidate is not null)
            {
                usedHandles.Add(candidate.Handle);
                plannedMoves.Add((slot, candidate));
            }
        }

        // Pass 2: Wildcard slots match remaining visible user windows
        foreach (var slot in preset.Slots.Where(s => IsWildcardProcess(s.ProcessName)))
        {
            var candidate = eligibleWindows.FirstOrDefault(w => !usedHandles.Contains(w.Handle) && w.MonitorIndex == slot.MonitorIndex)
                            ?? eligibleWindows.FirstOrDefault(w => !usedHandles.Contains(w.Handle));

            if (candidate is not null)
            {
                usedHandles.Add(candidate.Handle);
                plannedMoves.Add((slot, candidate));
            }
        }

        var repositioned = 0;
        foreach (var (slot, window) in plannedMoves)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var monitor = monitors.FirstOrDefault(m => m.MonitorIndex == slot.MonitorIndex) ?? monitors[0];
            var (x, y, width, height) = ComputeSlotBounds(slot, monitor);

            if (_platformAdapter.RepositionWindow(window, x, y, width, height))
            {
                repositioned++;
            }
        }

        var summary = repositioned > 0
            ? $"Applied '{preset.Name}': repositioned {repositioned} window(s)."
            : $"No matching windows were repositioned for '{preset.Name}'.";

        _logger?.Info(nameof(WindowLayoutManager), summary);
        return (repositioned, summary);
    }

    public static (int X, int Y, int Width, int Height) ComputeSlotBounds(WindowLayoutSlot slot, MonitorWorkArea monitor)
    {
        var normX = Math.Clamp(slot.NormalizedX, 0.0, 0.95);
        var normY = Math.Clamp(slot.NormalizedY, 0.0, 0.95);
        var normW = Math.Clamp(slot.NormalizedWidth, 0.05, 1.0 - normX);
        var normH = Math.Clamp(slot.NormalizedHeight, 0.05, 1.0 - normY);

        var x = monitor.WorkLeft + (int)Math.Round(normX * monitor.WorkWidth);
        var y = monitor.WorkTop + (int)Math.Round(normY * monitor.WorkHeight);
        var width = Math.Max(120, (int)Math.Round(normW * monitor.WorkWidth));
        var height = Math.Max(80, (int)Math.Round(normH * monitor.WorkHeight));
        return (x, y, width, height);
    }

    private static bool IsWildcardProcess(string? processName) =>
        string.IsNullOrWhiteSpace(processName) || processName.Trim() == "*";

    private static HashSet<string> ParseProcessTargets(string processList) =>
        processList
            .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(ModesPersistenceHelper.NormalizeProcessName)
            .Where(p => !string.IsNullOrEmpty(p))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    private async Task EnsureLoadedAsync(CancellationToken cancellationToken)
    {
        bool loaded;
        lock (_sync)
        {
            loaded = _isLoaded;
        }

        if (!loaded)
        {
            await LoadAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private Task SavePresetsUnsafeAsync(CancellationToken cancellationToken)
    {
        List<WindowLayoutPreset> snapshot;
        lock (_sync)
        {
            snapshot = _presets.Select(ModesPersistenceHelper.ClonePreset).ToList();
        }

        return ModesPersistenceHelper.WriteJsonAtomicallyAsync(_storageFilePath, snapshot, cancellationToken);
    }

    public static IReadOnlyList<WindowLayoutPreset> CreateBuiltInPresets() =>
    [
        new WindowLayoutPreset
        {
            Id = "layout-split-50-50",
            Name = "50/50 Split",
            Description = "Tiles two active user windows evenly left and right across the primary monitor work area.",
            Slots =
            [
                new WindowLayoutSlot { ProcessName = "*", MonitorIndex = 0, NormalizedX = 0.0, NormalizedY = 0.0, NormalizedWidth = 0.5, NormalizedHeight = 1.0 },
                new WindowLayoutSlot { ProcessName = "*", MonitorIndex = 0, NormalizedX = 0.5, NormalizedY = 0.0, NormalizedWidth = 0.5, NormalizedHeight = 1.0 }
            ]
        },
        new WindowLayoutPreset
        {
            Id = "layout-focus-center-side",
            Name = "Focus Center + Side",
            Description = "Gives the main focus app 68% primary canvas with a 32% side companion pane for notes or reference.",
            Slots =
            [
                new WindowLayoutSlot { ProcessName = "*", MonitorIndex = 0, NormalizedX = 0.0, NormalizedY = 0.0, NormalizedWidth = 0.68, NormalizedHeight = 1.0 },
                new WindowLayoutSlot { ProcessName = "*", MonitorIndex = 0, NormalizedX = 0.68, NormalizedY = 0.0, NormalizedWidth = 0.32, NormalizedHeight = 1.0 }
            ]
        },
        new WindowLayoutPreset
        {
            Id = "layout-dev-ide-terminal",
            Name = "Dev IDE + Terminal",
            Description = "Places IDE/Editor (VS Code, Visual Studio, Rider) on the left 65% and Terminal/PowerShell on the right 35%.",
            Slots =
            [
                new WindowLayoutSlot { ProcessName = "code.exe, devenv.exe, rider64.exe", MonitorIndex = 0, NormalizedX = 0.0, NormalizedY = 0.0, NormalizedWidth = 0.65, NormalizedHeight = 1.0 },
                new WindowLayoutSlot { ProcessName = "wt.exe, WindowsTerminal.exe, powershell.exe, pwsh.exe", MonitorIndex = 0, NormalizedX = 0.65, NormalizedY = 0.0, NormalizedWidth = 0.35, NormalizedHeight = 1.0 }
            ]
        },
        new WindowLayoutPreset
        {
            Id = "layout-quad-grid",
            Name = "2x2 Quad Grid",
            Description = "Organizes up to four visible user windows into equal screen quadrants.",
            Slots =
            [
                new WindowLayoutSlot { ProcessName = "*", MonitorIndex = 0, NormalizedX = 0.0, NormalizedY = 0.0, NormalizedWidth = 0.5, NormalizedHeight = 0.5 },
                new WindowLayoutSlot { ProcessName = "*", MonitorIndex = 0, NormalizedX = 0.5, NormalizedY = 0.0, NormalizedWidth = 0.5, NormalizedHeight = 0.5 },
                new WindowLayoutSlot { ProcessName = "*", MonitorIndex = 0, NormalizedX = 0.0, NormalizedY = 0.5, NormalizedWidth = 0.5, NormalizedHeight = 0.5 },
                new WindowLayoutSlot { ProcessName = "*", MonitorIndex = 0, NormalizedX = 0.5, NormalizedY = 0.5, NormalizedWidth = 0.5, NormalizedHeight = 0.5 }
            ]
        }
    ];
}

public sealed class Win32WindowPlatformAdapter : IWindowPlatformAdapter
{
    public IReadOnlyList<MonitorWorkArea> GetMonitors()
    {
        var rawMonitors = new List<(IntPtr Handle, bool IsPrimary, RECT WorkRect)>();

        _ = Win32Native.EnumDisplayMonitors(
            IntPtr.Zero,
            IntPtr.Zero,
            (IntPtr hMonitor, IntPtr hdcMonitor, ref RECT lprcMonitor, IntPtr dwData) =>
            {
                var mi = new MONITORINFO { cbSize = (uint)Marshal.SizeOf<MONITORINFO>() };
                if (Win32Native.GetMonitorInfoW(hMonitor, ref mi))
                {
                    var isPrimary = (mi.dwFlags & Win32Native.MONITORINFOF_PRIMARY) != 0;
                    rawMonitors.Add((hMonitor, isPrimary, mi.rcWork));
                }

                return true;
            },
            IntPtr.Zero);

        if (rawMonitors.Count == 0)
        {
            var width = Math.Max(800, Win32Native.GetSystemMetrics(Win32Native.SM_CXSCREEN));
            var height = Math.Max(600, Win32Native.GetSystemMetrics(Win32Native.SM_CYSCREEN));
            return [new MonitorWorkArea(0, true, 0, 0, width, height)];
        }

        return rawMonitors
            .OrderByDescending(m => m.IsPrimary)
            .ThenBy(m => m.WorkRect.Left)
            .ThenBy(m => m.WorkRect.Top)
            .Select((m, idx) => new MonitorWorkArea(
                idx,
                m.IsPrimary,
                m.WorkRect.Left,
                m.WorkRect.Top,
                Math.Max(120, m.WorkRect.Right - m.WorkRect.Left),
                Math.Max(80, m.WorkRect.Bottom - m.WorkRect.Top)))
            .ToList();
    }

    public IReadOnlyList<DesktopWindowInfo> EnumerateWindows()
    {
        var monitorHandles = GetMonitorHandleOrderMap();
        var windows = new List<DesktopWindowInfo>();

        _ = Win32Native.EnumWindows((hwnd, lParam) =>
        {
            if (hwnd == IntPtr.Zero || !Win32Native.IsWindowVisible(hwnd))
            {
                return true;
            }

            var style = (long)Win32Native.GetWindowLongPtrCompat(hwnd, Win32Native.GWL_STYLE);
            var exStyle = (long)Win32Native.GetWindowLongPtrCompat(hwnd, Win32Native.GWL_EXSTYLE);
            var isChild = (style & Win32Native.WS_CHILD) != 0;
            var isTool = (exStyle & Win32Native.WS_EX_TOOLWINDOW) != 0 || (exStyle & Win32Native.WS_EX_NOACTIVATE) != 0;
            var isMinimized = Win32Native.IsIconic(hwnd);
            var isMaximized = Win32Native.IsZoomed(hwnd);

            var titleLength = Win32Native.GetWindowTextLengthW(hwnd);
            if (titleLength <= 0)
            {
                return true;
            }

            var titleBuilder = new StringBuilder(titleLength + 1);
            _ = Win32Native.GetWindowTextW(hwnd, titleBuilder, titleBuilder.Capacity);
            var title = titleBuilder.ToString().Trim();

            var classBuilder = new StringBuilder(256);
            _ = Win32Native.GetClassNameW(hwnd, classBuilder, classBuilder.Capacity);
            var className = classBuilder.ToString().Trim();

            var isCloaked = Win32Native.DwmGetWindowAttribute(
                hwnd,
                Win32Native.DWMWA_CLOAKED,
                out var cloakedValue,
                sizeof(int)) == 0 && cloakedValue != 0;

            _ = Win32Native.GetWindowThreadProcessId(hwnd, out var pid);
            var processName = pid > 0 ? TryGetProcessName(pid) : string.Empty;

            var hMon = Win32Native.MonitorFromWindow(hwnd, Win32Native.MONITOR_DEFAULTTONEAREST);
            var monitorIndex = monitorHandles.TryGetValue(hMon, out var idx) ? idx : 0;

            windows.Add(new DesktopWindowInfo(
                hwnd,
                processName,
                className,
                title,
                monitorIndex,
                true,
                isMinimized,
                isMaximized,
                isTool,
                isChild,
                isCloaked,
                pid));

            return true;
        }, IntPtr.Zero);

        return windows;
    }

    public bool RepositionWindow(DesktopWindowInfo window, int x, int y, int width, int height)
    {
        if (window.Handle == IntPtr.Zero || !Win32Native.IsWindowVisible(window.Handle) || Win32Native.IsIconic(window.Handle))
        {
            return false;
        }

        if (window.IsMaximized || Win32Native.IsZoomed(window.Handle))
        {
            _ = Win32Native.ShowWindow(window.Handle, Win32Native.SW_RESTORE);
        }

        return Win32Native.SetWindowPos(
            window.Handle,
            IntPtr.Zero,
            x,
            y,
            width,
            height,
            Win32Native.SWP_NOZORDER | Win32Native.SWP_NOACTIVATE);
    }

    private static Dictionary<IntPtr, int> GetMonitorHandleOrderMap()
    {
        var raw = new List<(IntPtr Handle, bool IsPrimary, RECT WorkRect)>();
        _ = Win32Native.EnumDisplayMonitors(
            IntPtr.Zero,
            IntPtr.Zero,
            (IntPtr hMonitor, IntPtr hdcMonitor, ref RECT lprcMonitor, IntPtr dwData) =>
            {
                var mi = new MONITORINFO { cbSize = (uint)Marshal.SizeOf<MONITORINFO>() };
                if (Win32Native.GetMonitorInfoW(hMonitor, ref mi))
                {
                    raw.Add((hMonitor, (mi.dwFlags & Win32Native.MONITORINFOF_PRIMARY) != 0, mi.rcWork));
                }

                return true;
            },
            IntPtr.Zero);

        var map = new Dictionary<IntPtr, int>();
        var ordered = raw
            .OrderByDescending(m => m.IsPrimary)
            .ThenBy(m => m.WorkRect.Left)
            .ThenBy(m => m.WorkRect.Top)
            .ToList();

        for (var i = 0; i < ordered.Count; i++)
        {
            map[ordered[i].Handle] = i;
        }

        return map;
    }

    private static string TryGetProcessName(uint pid)
    {
        var handle = Win32Native.OpenProcess(Win32Native.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (handle == IntPtr.Zero)
        {
            return string.Empty;
        }

        try
        {
            var sb = new StringBuilder(520);
            var size = (uint)sb.Capacity;
            if (Win32Native.QueryFullProcessImageNameW(handle, 0, sb, ref size))
            {
                return Path.GetFileName(sb.ToString());
            }
        }
        finally
        {
            Win32Native.CloseHandle(handle);
        }

        return string.Empty;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public uint cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    private static class Win32Native
    {
        internal const int GWL_STYLE = -16;
        internal const int GWL_EXSTYLE = -20;
        internal const long WS_CHILD = 0x40000000L;
        internal const long WS_EX_TOOLWINDOW = 0x00000080L;
        internal const long WS_EX_NOACTIVATE = 0x08000000L;

        internal const uint SWP_NOZORDER = 0x0004;
        internal const uint SWP_NOACTIVATE = 0x0010;
        internal const int SW_RESTORE = 9;

        internal const int SM_CXSCREEN = 0;
        internal const int SM_CYSCREEN = 1;
        internal const uint MONITOR_DEFAULTTONEAREST = 2;
        internal const uint MONITORINFOF_PRIMARY = 1;
        internal const int DWMWA_CLOAKED = 14;
        internal const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

        internal delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        internal delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor, ref RECT lprcMonitor, IntPtr dwData);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool IsZoomed(IntPtr hWnd);

        [DllImport("user32.dll")]
        internal static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool SetWindowPos(
            IntPtr hWnd,
            IntPtr hWndInsertAfter,
            int x,
            int y,
            int cx,
            int cy,
            uint uFlags);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        internal static extern int GetSystemMetrics(int nIndex);

        [DllImport("user32.dll")]
        internal static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc lpfnEnum, IntPtr dwData);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GetMonitorInfoW(IntPtr hMonitor, ref MONITORINFO lpmi);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        internal static extern int GetWindowTextLengthW(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        internal static extern int GetWindowTextW(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        internal static extern int GetClassNameW(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
        private static extern IntPtr GetWindowLong32(IntPtr hWnd, int nIndex);

        internal static IntPtr GetWindowLongPtrCompat(IntPtr hWnd, int nIndex) =>
            IntPtr.Size == 8 ? GetWindowLongPtr64(hWnd, nIndex) : GetWindowLong32(hWnd, nIndex);

        [DllImport("dwmapi.dll")]
        internal static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);

        [DllImport("kernel32.dll", SetLastError = true)]
        internal static extern IntPtr OpenProcess(uint dwDesiredAccess, [MarshalAs(UnmanagedType.Bool)] bool bInheritHandle, uint dwProcessId);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool QueryFullProcessImageNameW(IntPtr hProcess, uint dwFlags, StringBuilder lpExeName, ref uint lpdwSize);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool CloseHandle(IntPtr hObject);
    }
}
