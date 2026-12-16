using System.Runtime;
using System.Runtime.InteropServices;

namespace WinPersonalization.Platform.Performance;

/// <summary>
/// Safely reduces idle memory and physical working set without degrading active frame rates
/// by completing synchronous Gen2 GC (with optional LOH compaction) before trimming cold OS pages.
/// </summary>
public static class ProcessMemoryOptimizer
{
    private static readonly object TrimGate = new();
    private static DateTimeOffset _lastTrimUtc = DateTimeOffset.MinValue;

    public static void TrimWorkingSet(bool includeGcCollect = true, bool compactLargeObjectHeap = false, bool force = false)
    {
        try
        {
            var now = DateTimeOffset.UtcNow;
            lock (TrimGate)
            {
                if (!force && (now - _lastTrimUtc).TotalMilliseconds < 1500)
                {
                    return;
                }

                _lastTrimUtc = now;
            }

            if (includeGcCollect)
            {
                if (compactLargeObjectHeap)
                {
                    GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
                }

                // Complete collection & compaction synchronously BEFORE EmptyWorkingSet so
                // concurrent GC threads do not fault freed/moved heap pages back into Working Set.
                GC.Collect(
                    generation: 2,
                    mode: compactLargeObjectHeap ? GCCollectionMode.Aggressive : GCCollectionMode.Optimized,
                    blocking: true,
                    compacting: compactLargeObjectHeap);
                GC.WaitForPendingFinalizers();
                if (compactLargeObjectHeap)
                {
                    GC.Collect(generation: 2, mode: GCCollectionMode.Optimized, blocking: true, compacting: false);
                }
            }

            _ = EmptyWorkingSet(GetCurrentProcess());
        }
        catch
        {
            // Non-critical optimization: never fail functional flows if OS declines working set trim.
        }
    }

    public static void ScheduleDelayedTrim(int delayMs = 3200, bool compactLargeObjectHeap = true)
    {
        _ = Task.Run(async () =>
        {
            await Task.Delay(Math.Clamp(delayMs, 300, 30_000)).ConfigureAwait(false);
            TrimWorkingSet(includeGcCollect: true, compactLargeObjectHeap: compactLargeObjectHeap, force: true);
        });
    }

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();

    [DllImport("psapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EmptyWorkingSet(IntPtr hProcess);
}
