using System.Diagnostics;
using System.Runtime.InteropServices;

namespace WinPersonalization.Platform.Shell;

public sealed record DiskUsageSnapshot(double UsedPercent, string DriveLabel, string DetailText);
public sealed record RecycleBinSnapshot(long ItemCount, long TotalBytes, string SummaryText);

/// <summary>
/// Safe, documented Windows maintenance & Bento hub telemetry helpers
/// (System Drive usage, Uptime, Recycle Bin query/empty, Temp bytes inspect, safe WorkingSet trim).
/// </summary>
public static class SystemMaintenanceActions
{
    private const uint SherbNoConfirmation = 0x00000001;
    private const uint SherbNoProgressUi = 0x00000002;
    private const uint SherbNoSound = 0x00000004;

    [StructLayout(LayoutKind.Sequential, Pack = 8)]
    private struct SHQUERYRBINFO
    {
        public uint cbSize;
        public long i64Size;
        public long i64NumItems;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHQueryRecycleBinW(string? pszRootPath, ref SHQUERYRBINFO pSHQueryRBInfo);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHEmptyRecycleBinW(IntPtr hwnd, string? pszRootPath, uint dwFlags);

    [DllImport("psapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EmptyWorkingSet(IntPtr hProcess);

    public static string GetSystemUptimeFormatted()
    {
        var up = TimeSpan.FromMilliseconds(Environment.TickCount64);
        return up.TotalHours >= 1
            ? $"{(int)up.TotalHours}h {up.Minutes:D2}m"
            : $"{Math.Max(1, up.Minutes)}m";
    }

    public static DiskUsageSnapshot GetSystemDiskUsage()
    {
        try
        {
            var root = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
            var drive = new DriveInfo(root);
            if (drive.IsReady && drive.TotalSize > 0)
            {
                var used = drive.TotalSize - drive.AvailableFreeSpace;
                var pct = Math.Clamp(used * 100.0 / drive.TotalSize, 0, 100);
                var freeGb = drive.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0);
                return new DiskUsageSnapshot(Math.Round(pct, 1), root.TrimEnd('\\'), $"{freeGb:F0} GB free");
            }
        }
        catch
        {
        }

        return new DiskUsageSnapshot(0, "C:", "Disk N/A");
    }

    public static RecycleBinSnapshot ReadRecycleBinInfo()
    {
        try
        {
            var info = new SHQUERYRBINFO { cbSize = (uint)Marshal.SizeOf<SHQUERYRBINFO>() };
            if (SHQueryRecycleBinW(null, ref info) == 0)
            {
                if (info.i64NumItems <= 0)
                {
                    return new RecycleBinSnapshot(0, 0, "Empty");
                }

                return new RecycleBinSnapshot(info.i64NumItems, info.i64Size, $"{info.i64NumItems} items ({FormatBytes(info.i64Size)})");
            }
        }
        catch
        {
        }

        return new RecycleBinSnapshot(0, 0, "Empty");
    }

    public static bool TryEmptyRecycleBin()
    {
        try
        {
            return SHEmptyRecycleBinW(IntPtr.Zero, null, SherbNoConfirmation | SherbNoProgressUi | SherbNoSound) == 0;
        }
        catch
        {
            return false;
        }
    }

    public static string TrimProcessWorkingSet()
    {
        try
        {
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
            GC.WaitForPendingFinalizers();
            using var proc = Process.GetCurrentProcess();
            var beforeMb = proc.WorkingSet64 / (1024.0 * 1024.0);
            _ = EmptyWorkingSet(proc.Handle);
            proc.Refresh();
            var afterMb = proc.WorkingSet64 / (1024.0 * 1024.0);
            var freed = Math.Max(0, beforeMb - afterMb);
            return freed > 1 ? $"Freed {freed:F0} MB" : "Optimized";
        }
        catch
        {
            return "Trimmed";
        }
    }

    public static string EstimateUserTempSize()
    {
        try
        {
            var tempPath = Path.GetTempPath();
            long total = 0;
            var count = 0;
            foreach (var file in Directory.EnumerateFiles(tempPath))
            {
                try
                {
                    total += new FileInfo(file).Length;
                }
                catch
                {
                }

                if (++count >= 250) break;
            }

            return FormatBytes(total);
        }
        catch
        {
            return "Ready";
        }
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F0} KB";
        if (bytes < 1024L * 1024 * 1024) return $"{bytes / (1024.0 * 1024.0):F1} MB";
        return $"{bytes / (1024.0 * 1024.0 * 1024.0):F1} GB";
    }
}
