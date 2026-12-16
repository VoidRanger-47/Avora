using System.Runtime.InteropServices;
using System.Text;

namespace WinPersonalization.Platform.Interop;

internal static class NativeMethods
{
    private const uint SPI_GETDESKWALLPAPER = 0x0073;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct OSVERSIONINFOEXW
    {
        public int dwOSVersionInfoSize;
        public int dwMajorVersion;
        public int dwMinorVersion;
        public int dwBuildNumber;
        public int dwPlatformId;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szCSDVersion;
        public ushort wServicePackMajor;
        public ushort wServicePackMinor;
        public ushort wSuiteMask;
        public byte wProductType;
        public byte wReserved;
    }

    [DllImport("ntdll.dll", CharSet = CharSet.Unicode)]
    private static extern int RtlGetVersion(ref OSVERSIONINFOEXW versionInfo);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SystemParametersInfoW(uint uiAction, uint uiParam, StringBuilder pvParam, uint fWinIni);

    internal static (int Major, int Minor, int Build) GetAccurateOsVersion()
    {
        var info = new OSVERSIONINFOEXW { dwOSVersionInfoSize = Marshal.SizeOf<OSVERSIONINFOEXW>() };
        if (RtlGetVersion(ref info) == 0)
        {
            return (info.dwMajorVersion, info.dwMinorVersion, info.dwBuildNumber);
        }

        var fallback = Environment.OSVersion.Version;
        return (fallback.Major, fallback.Minor, fallback.Build);
    }

    internal static string? TryGetCurrentWallpaperPath()
    {
        var buffer = new StringBuilder(520);
        if (SystemParametersInfoW(SPI_GETDESKWALLPAPER, (uint)buffer.Capacity, buffer, 0))
        {
            var path = buffer.ToString().Trim();
            return string.IsNullOrWhiteSpace(path) ? null : path;
        }

        return null;
    }
}
