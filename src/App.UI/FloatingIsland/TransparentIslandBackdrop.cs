using System.Runtime.InteropServices;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using Windows.UI;
using WinCompositor = Windows.UI.Composition.Compositor;
using WinColorBrush = Windows.UI.Composition.CompositionColorBrush;

namespace WinPersonalization.App.FloatingIsland;

/// <summary>
/// Custom SystemBackdrop supplying a fully transparent Windows.UI.Composition brush
/// so borderless WinUI 3 floating windows render clean rounded capsules over the desktop.
/// </summary>
public sealed class TransparentIslandBackdrop : SystemBackdrop
{
    private readonly Dictionary<ICompositionSupportsSystemBackdrop, WinColorBrush> _brushes = new();
    private WinCompositor? _compositor;
    private object? _dispatcherQueueController;

    protected override void OnTargetConnected(ICompositionSupportsSystemBackdrop connectedTarget, XamlRoot xamlRoot)
    {
        base.OnTargetConnected(connectedTarget, xamlRoot);

        if (_brushes.ContainsKey(connectedTarget))
        {
            return;
        }

        EnsureWindowsDispatcherQueue();
        _compositor ??= new WinCompositor();

        var brush = _compositor.CreateColorBrush(Color.FromArgb(0, 0, 0, 0));
        _brushes[connectedTarget] = brush;
        connectedTarget.SystemBackdrop = brush;
    }

    protected override void OnTargetDisconnected(ICompositionSupportsSystemBackdrop disconnectedTarget)
    {
        base.OnTargetDisconnected(disconnectedTarget);

        if (_brushes.Remove(disconnectedTarget, out var brush))
        {
            disconnectedTarget.SystemBackdrop = null;
            brush.Dispose();
        }
    }

    private void EnsureWindowsDispatcherQueue()
    {
        if (Windows.System.DispatcherQueue.GetForCurrentThread() is not null || _dispatcherQueueController is not null)
        {
            return;
        }

        var options = new DispatcherQueueOptions
        {
            dwSize = Marshal.SizeOf<DispatcherQueueOptions>(),
            threadType = 2, // DQTYPE_THREAD_CURRENT
            apartmentType = 0 // DQTAT_COM_NONE
        };

        _ = CreateDispatcherQueueController(options, ref _dispatcherQueueController);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DispatcherQueueOptions
    {
        public int dwSize;
        public int threadType;
        public int apartmentType;
    }

    [DllImport("CoreMessaging.dll")]
    private static extern int CreateDispatcherQueueController(
        [In] DispatcherQueueOptions options,
        [In, Out, MarshalAs(UnmanagedType.IUnknown)] ref object? dispatcherQueueController);
}
