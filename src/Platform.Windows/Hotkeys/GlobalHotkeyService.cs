using System.Runtime.InteropServices;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;
using WinPersonalization.Platform.Interop;

namespace WinPersonalization.Platform.Hotkeys;

/// <summary>
/// Registers lightweight system-wide Win32 hotkeys (Alt+Space Command Palette, Ctrl+Alt+I Dynamic Island, Ctrl+Alt+B Top Shell)
/// via WM_HOTKEY window subclassing without global keyboard hooks.
/// </summary>
public sealed class GlobalHotkeyService : IGlobalHotkeyService
{
    private const uint WmHotkey = 0x0312;
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint ModShift = 0x0004;
    private const uint ModNoRepeat = 0x4000;

    private const uint VkSpace = 0x20;
    private const uint VkI = 0x49;
    private const uint VkB = 0x42;
    private const uint VkQ = 0x51;

    private static readonly UIntPtr SubclassId = new(0x484B4559); // 'HKEY'

    private readonly IDiagnosticLogger? _logger;
    private readonly List<GlobalHotkeyBinding> _bindings = [];
    private readonly DynamicIslandNative.SUBCLASSPROC _subclassProc;
    private IntPtr _hwnd;
    private bool _subclassAttached;

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    public GlobalHotkeyService(IDiagnosticLogger? logger = null)
    {
        _logger = logger;
        _subclassProc = OnSubclassMessage;
    }

    public IReadOnlyList<GlobalHotkeyBinding> Bindings => _bindings;

    public event EventHandler<HotkeyAction>? HotkeyPressed;

    public void AttachWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || _hwnd == hwnd)
        {
            return;
        }

        DetachSubclass();
        _hwnd = hwnd;
        _subclassAttached = DynamicIslandNative.SetWindowSubclass(_hwnd, _subclassProc, SubclassId, UIntPtr.Zero);
    }

    public bool RegisterDefaultHotkeys()
    {
        if (_hwnd == IntPtr.Zero)
        {
            return false;
        }

        UnregisterAll();

        var specs = new (int Id, HotkeyAction Action, uint Modifiers, uint Vk, string Label)[]
        {
            (9101, HotkeyAction.OpenCommandPalette, ModAlt | ModNoRepeat, VkSpace, "Alt+Space"),
            (9102, HotkeyAction.ToggleDynamicIsland, ModControl | ModAlt | ModNoRepeat, VkI, "Ctrl+Alt+I"),
            (9103, HotkeyAction.ToggleTopShellBars, ModControl | ModAlt | ModNoRepeat, VkB, "Ctrl+Alt+B"),
            (9104, HotkeyAction.TerminateAllAvora, ModControl | ModAlt | ModShift | ModNoRepeat, VkQ, "Ctrl+Alt+Shift+Q")
        };

        var registeredAny = false;
        foreach (var spec in specs)
        {
            var ok = RegisterHotKey(_hwnd, spec.Id, spec.Modifiers, spec.Vk);
            _bindings.Add(new GlobalHotkeyBinding(spec.Id, spec.Action, spec.Modifiers, spec.Vk, spec.Label, ok));
            if (ok)
            {
                registeredAny = true;
            }
            else
            {
                _logger?.Warning(nameof(GlobalHotkeyService), $"Global hotkey {spec.Label} could not be registered (already claimed by OS/another app).");
            }
        }

        return registeredAny;
    }

    public void UnregisterAll()
    {
        if (_hwnd == IntPtr.Zero)
        {
            _bindings.Clear();
            return;
        }

        foreach (var binding in _bindings.Where(b => b.IsRegistered))
        {
            _ = UnregisterHotKey(_hwnd, binding.Id);
        }

        _bindings.Clear();
    }

    public void Dispose()
    {
        UnregisterAll();
        DetachSubclass();
    }

    private void DetachSubclass()
    {
        if (_subclassAttached && _hwnd != IntPtr.Zero)
        {
            _ = DynamicIslandNative.RemoveWindowSubclass(_hwnd, _subclassProc, SubclassId);
            _subclassAttached = false;
        }
    }

    private IntPtr OnSubclassMessage(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam, UIntPtr uIdSubclass, UIntPtr dwRefData)
    {
        if (uMsg == WmHotkey)
        {
            var id = wParam.ToInt32();
            var match = _bindings.FirstOrDefault(b => b.Id == id);
            if (match is not null)
            {
                HotkeyPressed?.Invoke(this, match.Action);
                return IntPtr.Zero;
            }
        }
        else if (uMsg == DynamicIslandNative.WM_NCDESTROY)
        {
            UnregisterAll();
            _subclassAttached = false;
        }

        return DynamicIslandNative.DefSubclassProc(hWnd, uMsg, wParam, lParam);
    }
}
