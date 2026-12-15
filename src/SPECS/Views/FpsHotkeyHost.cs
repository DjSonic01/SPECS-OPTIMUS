using System.Runtime.InteropServices;
using System.Windows.Interop;
using Specs.Core;
using Specs.ViewModels;

namespace Specs.Views;

/// <summary>Tecla rápida global Ctrl + Shift + F para mostrar u ocultar el contador de FPS mientras se juega.</summary>
public sealed class FpsHotkeyHost
{
    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint mods, uint vk);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private const int Id = 0x5F51;
    private const uint MOD_CONTROL = 0x2, MOD_SHIFT = 0x4, MOD_NOREPEAT = 0x4000, VK_F = 0x46;
    private const int WM_HOTKEY = 0x0312;

    private readonly FpsViewModel _vm;
    private readonly HwndSource _source;
    private bool _registered;

    public FpsHotkeyHost(FpsViewModel vm)
    {
        _vm = vm;
        // Ventana de mensajes invisible (no depende de que la ventana principal esté abierta).
        _source = new HwndSource(new HwndSourceParameters("SPECS-FpsHotkey") { Width = 0, Height = 0, WindowStyle = 0, ParentWindow = new IntPtr(-3) });
        _source.AddHook(WndProc);
    }

    public void ApplyHotkey()
    {
        try
        {
            if (_vm.Hotkey && !_registered)
            {
                _registered = RegisterHotKey(_source.Handle, Id, MOD_CONTROL | MOD_SHIFT | MOD_NOREPEAT, VK_F);
                if (!_registered) Log.Warn("FPS hotkey Ctrl+Shift+F is in use by another program.");
            }
            else if (!_vm.Hotkey && _registered)
            {
                UnregisterHotKey(_source.Handle, Id);
                _registered = false;
            }
        }
        catch (Exception ex) { Log.Warn($"FPS hotkey: {ex.Message}"); }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY && wParam.ToInt32() == Id)
        {
            _vm.IsEnabled = !_vm.IsEnabled;
            handled = true;
        }
        return IntPtr.Zero;
    }
}
