using System.Runtime.InteropServices;
using Microsoft.Win32;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;
using WinPersonalization.Platform.Interop;

namespace WinPersonalization.Platform.Personalization;

/// <summary>
/// Safe, user-scoped HKCU and documented Win32 adapter for Windows appearance switching,
/// cursor schemes, wallpaper restore, and HKCU startup Run registration.
/// Never requires elevation and never modifies protected system binaries or HKLM.
/// </summary>
public sealed class Win32WindowsOsApplyAdapter : IWindowsOsApplyAdapter
{
    private const string PersonalizeSubKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string CursorsSubKey = @"Control Panel\Cursors";
    private const string DesktopSubKey = @"Control Panel\Desktop";
    private const string RunSubKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    private const uint SPI_SETCURSORS = 0x0057;
    private const uint SPI_SETDESKWALLPAPER = 0x0014;
    private const uint SPIF_UPDATEINIFILE = 0x0001;
    private const uint SPIF_SENDCHANGE = 0x0002;

    private static readonly IntPtr HwndBroadcast = new(0xFFFF);
    private const uint WmSettingChange = 0x001A;
    private const uint SmtoAbortIfHung = 0x0002;

    private static readonly string[] CursorValueNames =
    [
        "Arrow", "Help", "AppStarting", "Wait", "Crosshair", "IBeam", "NWPen",
        "No", "SizeNS", "SizeWE", "SizeNWSE", "SizeNESW", "SizeAll", "UpArrow", "Hand"
    ];

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SystemParametersInfoW(uint uiAction, uint uiParam, IntPtr pvParam, uint fWinIni);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SystemParametersInfoW(uint uiAction, uint uiParam, string pvParam, uint fWinIni);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SendMessageTimeoutW(
        IntPtr hWnd,
        uint msg,
        UIntPtr wParam,
        string lParam,
        uint fuFlags,
        uint uTimeout,
        out UIntPtr lpdwResult);

    public WindowsOsRollbackState ReadCurrentOsState()
    {
        var appsLight = false;
        var sysLight = false;

        try
        {
            using var pKey = Registry.CurrentUser.OpenSubKey(PersonalizeSubKey, writable: false);
            appsLight = Convert.ToInt32(pKey?.GetValue("AppsUseLightTheme", 0)) != 0;
            sysLight = Convert.ToInt32(pKey?.GetValue("SystemUsesLightTheme", 0)) != 0;
        }
        catch
        {
        }

        var cursorValues = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var schemeName = "Windows Default";
        try
        {
            using var cKey = Registry.CurrentUser.OpenSubKey(CursorsSubKey, writable: false);
            if (cKey is not null)
            {
                schemeName = cKey.GetValue(string.Empty)?.ToString() ?? "Windows Default";
                foreach (var valName in CursorValueNames)
                {
                    var val = cKey.GetValue(valName, string.Empty, RegistryValueOptions.DoNotExpandEnvironmentNames)?.ToString();
                    if (val is not null)
                    {
                        cursorValues[valName] = val;
                    }
                }
            }
        }
        catch
        {
        }

        var wallPath = NativeMethods.TryGetCurrentWallpaperPath();
        var style = "10";
        var tile = "0";
        try
        {
            using var dKey = Registry.CurrentUser.OpenSubKey(DesktopSubKey, writable: false);
            if (dKey is not null)
            {
                wallPath ??= dKey.GetValue("Wallpaper")?.ToString();
                style = dKey.GetValue("WallpaperStyle")?.ToString() ?? "10";
                tile = dKey.GetValue("TileWallpaper")?.ToString() ?? "0";
            }
        }
        catch
        {
        }

        return new WindowsOsRollbackState
        {
            AppsUseLightTheme = appsLight,
            SystemUsesLightTheme = sysLight,
            CursorSchemeName = schemeName,
            CursorRegistryValues = cursorValues,
            WallpaperPath = string.IsNullOrWhiteSpace(wallPath) ? null : wallPath,
            WallpaperStyle = style,
            TileWallpaper = tile,
            CapturedAtUtc = DateTimeOffset.UtcNow
        };
    }

    public void SetPersonalizeTheme(bool appsUseLightTheme, bool systemUsesLightTheme)
    {
        using (var key = Registry.CurrentUser.CreateSubKey(PersonalizeSubKey, writable: true))
        {
            key?.SetValue("AppsUseLightTheme", appsUseLightTheme ? 1 : 0, RegistryValueKind.DWord);
            key?.SetValue("SystemUsesLightTheme", systemUsesLightTheme ? 1 : 0, RegistryValueKind.DWord);
        }

        _ = SendMessageTimeoutW(
            HwndBroadcast,
            WmSettingChange,
            UIntPtr.Zero,
            "ImmersiveColorSet",
            SmtoAbortIfHung,
            250,
            out _);
    }

    public IReadOnlyList<string> GetAvailableCursorSchemes() =>
    [
        "Windows Default Light",
        "Windows Inverted Dark",
        "Windows Black Contrast"
    ];

    public void SetCursorScheme(string schemeName, IReadOnlyDictionary<string, string>? exactCursorMap = null)
    {
        using var key = Registry.CurrentUser.CreateSubKey(CursorsSubKey, writable: true);
        if (key is null)
        {
            return;
        }

        if (exactCursorMap is not null && exactCursorMap.Count > 0)
        {
            key.SetValue(string.Empty, schemeName, RegistryValueKind.String);
            foreach (var kv in exactCursorMap)
            {
                var kind = kv.Value.Contains('%', StringComparison.Ordinal)
                    ? RegistryValueKind.ExpandString
                    : RegistryValueKind.String;
                key.SetValue(kv.Key, kv.Value, kind);
            }
        }
        else
        {
            var cursorsDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Cursors");
            var map = BuildBuiltInCursorMap(schemeName, cursorsDir);
            key.SetValue(string.Empty, schemeName, RegistryValueKind.String);
            foreach (var kv in map)
            {
                key.SetValue(kv.Key, kv.Value, RegistryValueKind.ExpandString);
            }
        }

        _ = SystemParametersInfoW(SPI_SETCURSORS, 0, IntPtr.Zero, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
    }

    public void RestoreWallpaperState(string? wallpaperPath, string wallpaperStyle, string tileWallpaper)
    {
        try
        {
            using var desktopKey = Registry.CurrentUser.CreateSubKey(DesktopSubKey, writable: true);
            desktopKey?.SetValue("WallpaperStyle", wallpaperStyle, RegistryValueKind.String);
            desktopKey?.SetValue("TileWallpaper", tileWallpaper, RegistryValueKind.String);
        }
        catch
        {
        }

        var pathToApply = !string.IsNullOrWhiteSpace(wallpaperPath) && File.Exists(wallpaperPath)
            ? wallpaperPath
            : string.Empty;
        _ = SystemParametersInfoW(SPI_SETDESKWALLPAPER, 0, pathToApply, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
    }

    public bool ReadStartupRunEntry(string valueName)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunSubKey, writable: false);
            var existing = key?.GetValue(valueName)?.ToString();
            return !string.IsNullOrWhiteSpace(existing);
        }
        catch
        {
            return false;
        }
    }

    public bool WriteStartupRunEntry(string valueName, string? commandLine)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunSubKey, writable: true);
            if (key is null)
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(commandLine))
            {
                if (key.GetValue(valueName) is not null)
                {
                    key.DeleteValue(valueName, throwOnMissingValue: false);
                }

                return true;
            }

            key.SetValue(valueName, commandLine, RegistryValueKind.String);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static Dictionary<string, string> BuildBuiltInCursorMap(string schemeName, string cursorsDir)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        static string Pick(string dir, string preferred, string fallback)
        {
            var fullPref = Path.Combine(dir, preferred);
            return File.Exists(fullPref) ? $@"%SystemRoot%\Cursors\{preferred}" : $@"%SystemRoot%\Cursors\{fallback}";
        }

        if (schemeName.Contains("Inverted", StringComparison.OrdinalIgnoreCase))
        {
            result["Arrow"] = Pick(cursorsDir, "arrow_i.cur", "aero_arrow.cur");
            result["Help"] = Pick(cursorsDir, "help_i.cur", "aero_helpsel.cur");
            result["AppStarting"] = Pick(cursorsDir, "wait_i.cur", "aero_working.ani");
            result["Wait"] = Pick(cursorsDir, "busy_i.cur", "aero_busy.ani");
            result["Crosshair"] = Pick(cursorsDir, "cross_i.cur", "cross_r.cur");
            result["IBeam"] = Pick(cursorsDir, "beam_i.cur", "beam_r.cur");
            result["SizeNS"] = Pick(cursorsDir, "size4_i.cur", "aero_ns.cur");
            result["SizeWE"] = Pick(cursorsDir, "size3_i.cur", "aero_ew.cur");
            result["SizeNWSE"] = Pick(cursorsDir, "size2_i.cur", "aero_nwse.cur");
            result["SizeNESW"] = Pick(cursorsDir, "size1_i.cur", "aero_nesw.cur");
            result["SizeAll"] = Pick(cursorsDir, "move_i.cur", "aero_move.cur");
            result["UpArrow"] = Pick(cursorsDir, "up_i.cur", "aero_up.cur");
            result["Hand"] = Pick(cursorsDir, "aero_link.cur", "aero_link.cur");
            return result;
        }

        if (schemeName.Contains("Black", StringComparison.OrdinalIgnoreCase))
        {
            result["Arrow"] = Pick(cursorsDir, "arrow_r.cur", "aero_arrow.cur");
            result["Help"] = Pick(cursorsDir, "help_r.cur", "aero_helpsel.cur");
            result["AppStarting"] = Pick(cursorsDir, "wait_r.cur", "aero_working.ani");
            result["Wait"] = Pick(cursorsDir, "busy_r.cur", "aero_busy.ani");
            result["Crosshair"] = Pick(cursorsDir, "cross_r.cur", "cross_r.cur");
            result["IBeam"] = Pick(cursorsDir, "beam_r.cur", "beam_r.cur");
            result["SizeNS"] = Pick(cursorsDir, "size4_r.cur", "aero_ns.cur");
            result["SizeWE"] = Pick(cursorsDir, "size3_r.cur", "aero_ew.cur");
            result["SizeNWSE"] = Pick(cursorsDir, "size2_r.cur", "aero_nwse.cur");
            result["SizeNESW"] = Pick(cursorsDir, "size1_r.cur", "aero_nesw.cur");
            result["SizeAll"] = Pick(cursorsDir, "move_r.cur", "aero_move.cur");
            result["UpArrow"] = Pick(cursorsDir, "up_r.cur", "aero_up.cur");
            result["Hand"] = Pick(cursorsDir, "aero_link.cur", "aero_link.cur");
            return result;
        }

        // Standard Windows Aero Light scheme
        result["Arrow"] = @"%SystemRoot%\Cursors\aero_arrow.cur";
        result["Help"] = @"%SystemRoot%\Cursors\aero_helpsel.cur";
        result["AppStarting"] = @"%SystemRoot%\Cursors\aero_working.ani";
        result["Wait"] = @"%SystemRoot%\Cursors\aero_busy.ani";
        result["Crosshair"] = string.Empty;
        result["IBeam"] = string.Empty;
        result["NWPen"] = @"%SystemRoot%\Cursors\aero_pen.cur";
        result["No"] = @"%SystemRoot%\Cursors\aero_unavail.cur";
        result["SizeNS"] = @"%SystemRoot%\Cursors\aero_ns.cur";
        result["SizeWE"] = @"%SystemRoot%\Cursors\aero_ew.cur";
        result["SizeNWSE"] = @"%SystemRoot%\Cursors\aero_nwse.cur";
        result["SizeNESW"] = @"%SystemRoot%\Cursors\aero_nesw.cur";
        result["SizeAll"] = @"%SystemRoot%\Cursors\aero_move.cur";
        result["UpArrow"] = @"%SystemRoot%\Cursors\aero_up.cur";
        result["Hand"] = @"%SystemRoot%\Cursors\aero_link.cur";
        return result;
    }
}
