using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using WinPersonalization.Platform.Windowing;

namespace WinPersonalization.App.Helpers;

internal static class WindowChromeUtility
{
    public static double GetScaleForWindow(IntPtr hwnd, XamlRoot? xamlRoot)
    {
        if (xamlRoot is not null && xamlRoot.RasterizationScale > 0)
        {
            return xamlRoot.RasterizationScale;
        }

        if (hwnd != IntPtr.Zero)
        {
            try
            {
                var dpi = GetDpiForWindow(hwnd);
                if (dpi >= 96)
                {
                    return dpi / 96.0;
                }
            }
            catch
            {
            }
        }

        return 1.0;
    }

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    public static void ConfigureFloatingToolWindow(AppWindow appWindow, IntPtr hwnd, bool isAlwaysOnTop = true, bool enableNativeAcrylicPopup = false)
    {
        if (appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.SetBorderAndTitleBar(false, false);
            presenter.IsResizable = false;
            presenter.IsAlwaysOnTop = isAlwaysOnTop;
        }

        try
        {
            // Unpackaged WinUI 3 on certain Windows builds throws E_NOTIMPL on IsShownInSwitchers;
            // WS_EX_TOOLWINDOW in FloatingWindowHelper handles taskbar/Alt-Tab hiding reliably.
            appWindow.IsShownInSwitchers = false;
        }
        catch (NotImplementedException)
        {
        }

        if (enableNativeAcrylicPopup)
        {
            FloatingWindowHelper.ConfigureFrostedPopupWindow(hwnd);
        }
        else
        {
            FloatingWindowHelper.ConfigureTransparentToolWindow(hwnd);
        }
    }

    public static List<DisplayArea> GetOrderedDisplayAreas()
    {
        var list = new List<DisplayArea>();
        try
        {
            var raw = DisplayArea.FindAll();
            for (var i = 0; i < raw.Count; i++)
            {
                list.Add(raw[i]);
            }

            list.Sort((a, b) => b.IsPrimary.CompareTo(a.IsPrimary));
        }
        catch
        {
            try
            {
                if (DisplayArea.Primary is { } primary)
                {
                    list.Add(primary);
                }
            }
            catch
            {
                // Ignore if DisplayArea is unavailable during teardown.
            }
        }

        return list;
    }
}
