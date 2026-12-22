using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace WinPersonalization.Platform.Windowing;

public sealed record InstalledAppEntry(string Name, string LaunchTarget, string Subtitle, string Glyph);

public sealed record WifiStatusInfo(bool HasWifiAdapter, bool IsConnected, string Ssid, string SignalText, string LinkText);

public sealed record QuickNetworkSnapshot(bool IsConnected, bool IsWifi, bool IsEthernet, int SignalPercent, string Name, string QualityLabel);

public sealed record BatteryPlanInfo(int Percent, bool IsPluggedIn, string ActivePlanName, string ActiveTier);

/// <summary>
/// Safe, documented Windows 11 system actions (Start Menu discovery, Wi-Fi inspection,
/// power plan switching, and Lock/Sleep/SignOut helpers) with graceful fallbacks.
/// </summary>
public static class WindowsSystemShellActions
{
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool LockWorkStation();

    [DllImport("powrprof.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetSuspendState(bool hibernate, bool forceCritical, bool disableWakeEvent);

    public static bool LockWorkstation()
    {
        try { return LockWorkStation(); }
        catch { return false; }
    }

    public static bool SuspendSleep()
    {
        try { return SetSuspendState(false, false, false); }
        catch { return false; }
    }

    public static void LaunchShellTarget(string target, string? arguments = null)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = target,
                Arguments = arguments ?? string.Empty,
                UseShellExecute = true
            });
        }
        catch
        {
        }
    }

    public static void SignOut() => LaunchShellTarget("shutdown.exe", "/l");
    public static void Reboot() => LaunchShellTarget("shutdown.exe", "/r /t 0");
    public static void Shutdown() => LaunchShellTarget("shutdown.exe", "/s /t 0");

    public static IReadOnlyList<InstalledAppEntry> DiscoverInstalledApps()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var results = new List<InstalledAppEntry>();

        void TryAdd(string name, string target, string subtitle, string glyph)
        {
            if (string.IsNullOrWhiteSpace(name) || !seen.Add(name)) return;
            results.Add(new InstalledAppEntry(name, target, subtitle, glyph));
        }

        // Core Windows destinations
        TryAdd("Windows Terminal", "wt.exe", "Command Prompt & PowerShell", "\uE756");
        TryAdd("File Explorer", "explorer.exe", "Files, Drives & Libraries", "\uE8B7");
        TryAdd("Windows Settings", "ms-settings:", "System & Network Preferences", "\uE713");
        TryAdd("Task Manager", "taskmgr.exe", "Processes & Performance", "\uE9D9");
        TryAdd("Calculator", "calc.exe", "Windows Calculator", "\uE8EF");

        var folders = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.Programs),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms)
        };

        foreach (var root in folders.Where(d => !string.IsNullOrWhiteSpace(d) && Directory.Exists(d)))
        {
            try
            {
                foreach (var lnk in Directory.EnumerateFiles(root, "*.lnk", SearchOption.AllDirectories))
                {
                    var fileName = Path.GetFileNameWithoutExtension(lnk);
                    if (fileName.Contains("Uninstall", StringComparison.OrdinalIgnoreCase) ||
                        fileName.Contains("Help", StringComparison.OrdinalIgnoreCase) ||
                        fileName.Contains("Readme", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var glyph = GuessGlyph(fileName);
                    TryAdd(fileName, lnk, "Start Menu App", glyph);
                    if (results.Count >= 64) break;
                }
            }
            catch
            {
            }

            if (results.Count >= 64) break;
        }

        return [.. results.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase)];
    }

    private static string GuessGlyph(string name)
    {
        if (name.Contains("Code", StringComparison.OrdinalIgnoreCase) || name.Contains("Studio", StringComparison.OrdinalIgnoreCase)) return "\uE943";
        if (name.Contains("Edge", StringComparison.OrdinalIgnoreCase) || name.Contains("Chrome", StringComparison.OrdinalIgnoreCase) || name.Contains("Firefox", StringComparison.OrdinalIgnoreCase) || name.Contains("Brave", StringComparison.OrdinalIgnoreCase)) return "\uE774";
        if (name.Contains("Spotify", StringComparison.OrdinalIgnoreCase) || name.Contains("Music", StringComparison.OrdinalIgnoreCase) || name.Contains("OBS", StringComparison.OrdinalIgnoreCase)) return "\uE8D6";
        if (name.Contains("Discord", StringComparison.OrdinalIgnoreCase) || name.Contains("Teams", StringComparison.OrdinalIgnoreCase)) return "\uE8BD";
        if (name.Contains("Steam", StringComparison.OrdinalIgnoreCase) || name.Contains("Game", StringComparison.OrdinalIgnoreCase)) return "\uE7FC";
        return "\uE737";
    }

    public static WifiStatusInfo ReadWifiStatus()
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "netsh.exe",
                Arguments = "wlan show interfaces",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var proc = Process.Start(psi);
            if (proc is null)
            {
                return FallbackNetworkStatus();
            }

            var output = proc.StandardOutput.ReadToEnd();
            proc.WaitForExit(1500);

            string ssid = string.Empty;
            string signal = string.Empty;
            string state = string.Empty;
            string speed = string.Empty;

            foreach (var rawLine in output.Split('\n'))
            {
                var line = rawLine.Trim();
                var colon = line.IndexOf(':');
                if (colon <= 0) continue;

                var key = line[..colon].Trim();
                var val = line[(colon + 1)..].Trim();
                if (key.Equals("State", StringComparison.OrdinalIgnoreCase)) state = val;
                else if (key.Equals("SSID", StringComparison.OrdinalIgnoreCase)) ssid = val;
                else if (key.Equals("Signal", StringComparison.OrdinalIgnoreCase)) signal = val;
                else if (key.StartsWith("Receive rate", StringComparison.OrdinalIgnoreCase)) speed = $"{val} Mbps";
            }

            var connected = state.Equals("connected", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(ssid);
            var hasAdapter = !output.Contains("no wireless interface", StringComparison.OrdinalIgnoreCase);
            return new WifiStatusInfo(
                hasAdapter,
                connected,
                connected ? ssid : (hasAdapter ? "Not Connected" : "Ethernet / Offline"),
                string.IsNullOrWhiteSpace(signal) ? (connected ? "Connected" : "--") : $"Signal {signal}",
                string.IsNullOrWhiteSpace(speed) ? "Windows Network" : speed);
        }
        catch
        {
            return FallbackNetworkStatus();
        }
    }

    private static WifiStatusInfo FallbackNetworkStatus()
    {
        var up = NetworkInterface.GetIsNetworkAvailable();
        return new WifiStatusInfo(false, up, up ? "Active Network" : "Offline", up ? "Online" : "No Link", "Network Stack");
    }

    public static string ReadActivePowerPlanName()
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powercfg.exe",
                Arguments = "/getactivescheme",
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var proc = Process.Start(psi);
            if (proc is null) return "Balanced";
            var text = proc.StandardOutput.ReadToEnd();
            proc.WaitForExit(1200);
            var openParen = text.IndexOf('(');
            var closeParen = text.LastIndexOf(')');
            if (openParen >= 0 && closeParen > openParen)
            {
                return text[(openParen + 1)..closeParen].Trim();
            }
        }
        catch
        {
        }

        return "Balanced";
    }

    public static bool SetPowerTier(string tier)
    {
        // Standard built-in Windows Power Plan GUIDs (Power Saver / Balanced / High Performance)
        var guid = tier switch
        {
            "Quiet" => "a1841308-3541-4fab-bc81-f71556f20b4a",
            "Performance" => "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c",
            _ => "381b4222-f694-41f0-9685-ff5bb260df2e"
        };

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powercfg.exe",
                Arguments = $"/setactive {guid}",
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var proc = Process.Start(psi);
            proc?.WaitForExit(1500);
            return proc?.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    public static void SwitchVirtualDesktop(int deltaSteps)
    {
        if (deltaSteps == 0) return;

        // Synthesize documented Windows 11 Ctrl + Win + Left/Right desktop switch hotkey
        var dirVk = deltaSteps > 0 ? (ushort)0x27 /* VK_RIGHT */ : (ushort)0x25 /* VK_LEFT */;
        var count = Math.Clamp(Math.Abs(deltaSteps), 1, 6);
        for (var i = 0; i < count; i++)
        {
            SendDesktopChord(dirVk);
            Thread.Sleep(35);
        }
    }

    private static void SendDesktopChord(ushort arrowVk)
    {
        var inputs = new INPUT[]
        {
            KeyInput(0x11, 0), // VK_CONTROL down
            KeyInput(0x5B, 0), // VK_LWIN down
            KeyInput(arrowVk, 0),
            KeyInput(arrowVk, 2), // KEYEVENTF_KEYUP
            KeyInput(0x5B, 2),
            KeyInput(0x11, 2)
        };
        _ = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
    }

    private static INPUT KeyInput(ushort vk, uint flags) => new()
    {
        type = 1,
        u = new InputUnion { ki = new KEYBDINPUT { wVk = vk, dwFlags = flags } }
    };

    public static (int? Percent, bool IsPluggedIn) ReadQuickBatteryStatus()
    {
        var (pct, plugged, _) = ReadQuickBatteryDetails();
        return (pct, plugged);
    }

    public static (int? Percent, bool IsPluggedIn, int? RemainingMinutes) ReadQuickBatteryDetails()
    {
        try
        {
            if (GetSystemPowerStatus(out var status))
            {
                int? pct = status.BatteryLifePercent <= 100 ? status.BatteryLifePercent : null;
                int? remMins = status.BatteryLifeTime != uint.MaxValue && status.BatteryLifeTime > 0 && status.ACLineStatus == 0
                    ? (int)Math.Round(status.BatteryLifeTime / 60.0)
                    : null;
                return (pct, status.ACLineStatus == 1, remMins);
            }
        }
        catch
        {
        }

        return (null, true, null);
    }

    /// <summary>
    /// Fast, zero-process-spawn native WinRT network &amp; Wi-Fi signal reader.
    /// </summary>
    public static QuickNetworkSnapshot ReadQuickNetworkStatus()
    {
        try
        {
            var profile = Windows.Networking.Connectivity.NetworkInformation.GetInternetConnectionProfile();
            if (profile is null)
            {
                return new QuickNetworkSnapshot(false, false, false, 0, "Offline", "No Link");
            }

            var level = profile.GetNetworkConnectivityLevel();
            var connected = level is Windows.Networking.Connectivity.NetworkConnectivityLevel.InternetAccess
                                  or Windows.Networking.Connectivity.NetworkConnectivityLevel.ConstrainedInternetAccess;
            var name = string.IsNullOrWhiteSpace(profile.ProfileName) ? "Network" : profile.ProfileName.Trim();
            var isWifi = profile.IsWlanConnectionProfile;
            var isEth = profile.NetworkAdapter?.IanaInterfaceType == 6; // IF_TYPE_ETHERNET_CSMACD
            var bars = profile.GetSignalBars();

            int pct;
            if (isWifi && bars is byte b)
            {
                pct = Math.Clamp(b * 20, 0, 100);
            }
            else if (connected)
            {
                pct = 100;
            }
            else
            {
                pct = 0;
            }

            var quality = !connected
                ? "No Internet"
                : isEth
                    ? "Wired"
                    : pct >= 80 ? "Strong"
                    : pct >= 55 ? "Good"
                    : pct >= 35 ? "Fair"
                    : "Weak";

            return new QuickNetworkSnapshot(connected, isWifi, isEth, pct, name, quality);
        }
        catch
        {
            var up = NetworkInterface.GetIsNetworkAvailable();
            return new QuickNetworkSnapshot(up, false, up, up ? 100 : 0, up ? "Online" : "Offline", up ? "Connected" : "No Link");
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS lpSystemPowerStatus);

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public uint BatteryLifeTime;
        public uint BatteryFullLifeTime;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, [In] INPUT[] pInputs, int cbSize);

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public InputUnion u;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx, dy;
        public uint mouseData, dwFlags, time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }
}
