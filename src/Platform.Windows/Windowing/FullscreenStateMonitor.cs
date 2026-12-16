using System.Diagnostics;
using System.Text;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;
using WinPersonalization.Platform.Interop;

namespace WinPersonalization.Platform.Windowing;

public sealed class FullscreenStateMonitor : IFullscreenStateMonitor
{
    public (bool ShouldSuppress, string? ForegroundProcessName) EvaluateSuppression(DynamicIslandConfig config)
    {
        var fgProcess = TryGetForegroundProcessName();

        if (!string.IsNullOrWhiteSpace(fgProcess) &&
            config.ExcludedProcessNames.Any(p => string.Equals(p.Trim(), fgProcess, StringComparison.OrdinalIgnoreCase)))
        {
            return (true, fgProcess);
        }

        if (config.SuppressInFullscreen &&
            DynamicIslandNative.SHQueryUserNotificationState(out var quns) == 0)
        {
            // 3 = QUNS_RUNNING_D3D_FULL_SCREEN, 4 = QUNS_PRESENTATION_MODE
            // Avoid suppressing on QUNS_BUSY (2), which Windows sets during Focus Assist or normal maximized apps.
            if (quns is 3 or 4)
            {
                return (true, fgProcess);
            }
        }

        return (false, fgProcess);
    }

    private static string? TryGetForegroundProcessName()
    {
        var hwnd = DynamicIslandNative.GetForegroundWindow();
        if (hwnd == IntPtr.Zero)
        {
            return null;
        }

        _ = DynamicIslandNative.GetWindowThreadProcessId(hwnd, out var pid);
        if (pid == 0 || pid == Environment.ProcessId)
        {
            return null;
        }

        var handle = DynamicIslandNative.OpenProcess(0x1000 /* PROCESS_QUERY_LIMITED_INFORMATION */, false, pid);
        if (handle == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            var sb = new StringBuilder(520);
            var size = (uint)sb.Capacity;
            if (DynamicIslandNative.QueryFullProcessImageNameW(handle, 0, sb, ref size))
            {
                return Path.GetFileName(sb.ToString());
            }
        }
        finally
        {
            DynamicIslandNative.CloseHandle(handle);
        }

        return null;
    }
}

public sealed class WindowsActionExecutor : IShortcutExecutor
{
    private static readonly HashSet<string> AllowedSystemBinaries = new(StringComparer.OrdinalIgnoreCase)
    {
        "notepad.exe",
        "calc.exe",
        "wt.exe",
        "explorer.exe",
        "mspaint.exe",
        "cmd.exe" // Not allowed unless explicitly user file; wait: keep shell tools out of default allowlist!
    };

    static WindowsActionExecutor()
    {
        AllowedSystemBinaries.Remove("cmd.exe");
    }

    public bool TriggerScreenshotOverlay()
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "ms-screenclip:",
                UseShellExecute = true
            });
            return true;
        }
        catch
        {
            return false;
        }
    }

    public (bool Success, string Message) ExecuteTarget(string target, string? arguments = null)
    {
        if (string.IsNullOrWhiteSpace(target))
        {
            return (false, "Shortcut target cannot be empty.");
        }

        var trimmed = target.Trim();

        try
        {
            if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
            {
                if (uri.Scheme is "https" or "http" or "ms-settings" or "ms-screenclip")
                {
                    Process.Start(new ProcessStartInfo { FileName = uri.ToString(), UseShellExecute = true });
                    return (true, $"Opened {uri.Scheme} target.");
                }

                if (uri.Scheme == "file" && (Directory.Exists(uri.LocalPath) || File.Exists(uri.LocalPath)))
                {
                    Process.Start(new ProcessStartInfo { FileName = uri.LocalPath, UseShellExecute = true });
                    return (true, "Opened local file/folder.");
                }
            }

            if (AllowedSystemBinaries.Contains(trimmed) || Directory.Exists(trimmed) || File.Exists(trimmed))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = trimmed,
                    Arguments = arguments ?? string.Empty,
                    UseShellExecute = true
                });
                return (true, $"Launched {Path.GetFileName(trimmed)}.");
            }

            return (false, "Target must be an existing file/folder, allowlisted Windows tool, or https/ms-settings URI.");
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }
}
