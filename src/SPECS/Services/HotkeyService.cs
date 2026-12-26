using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;
using Specs.Core;

namespace Specs.Services;

/// <summary>Acción que se puede asignar a un atajo de teclado global.</summary>
public sealed record HotkeyAction(string Id, string Label, string Default, Action Run);

/// <summary>
/// Atajos de teclado globales (funcionan aunque SPECS OPTIMUS esté en segundo plano o dentro de un juego).
/// Las combinaciones se guardan como texto («Ctrl+Shift+F») en la configuración.
/// </summary>
public sealed class HotkeyService
{
    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint mods, uint vk);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    private const uint MOD_ALT = 0x1, MOD_CONTROL = 0x2, MOD_SHIFT = 0x4, MOD_WIN = 0x8, MOD_NOREPEAT = 0x4000;
    private const int WM_HOTKEY = 0x0312;

    public static HotkeyService? Instance { get; private set; }

    private readonly HwndSource? _source;   // null si no se pudo crear
    private readonly Dictionary<int, HotkeyAction> _registered = new();
    public IReadOnlyList<HotkeyAction> Actions { get; }

    public HotkeyService(IReadOnlyList<HotkeyAction> actions)
    {
        Actions = actions;
        try
        {
            _source = new HwndSource(new HwndSourceParameters("SPECS-Optimus-Hotkeys") { Width = 0, Height = 0, WindowStyle = 0, ParentWindow = new IntPtr(-3) });
            _source.AddHook(WndProc);
        }
        catch (Exception ex) { Log.Error("Hotkeys failed", ex); }
        var map = AppSettings.Current.Hotkeys;
        foreach (var a in actions)
            if (!map.ContainsKey(a.Id))
                map[a.Id] = a.Id == "fps" && !AppSettings.Current.FpsHotkey ? "" : a.Default;
        Instance = this;
    }

    public static string Get(string id) => AppSettings.Current.Hotkeys.TryGetValue(id, out var c) ? c : "";

    /// <summary>Registra todos los atajos. Devuelve los que no se pudieron registrar (en uso por otro programa).</summary>
    public List<string> Apply()
    {
        Suspend();
        var failed = new List<string>();
        if (_source is null || SafeMode.Active) return failed;   // en modo seguro las acciones no están disponibles
        int id = 0x5100;
        foreach (var a in Actions)
        {
            var combo = Get(a.Id);
            if (string.IsNullOrWhiteSpace(combo) || !TryParse(combo, out var mods, out var vk)) continue;
            if (RegisterHotKey(_source.Handle, ++id, mods | MOD_NOREPEAT, vk)) _registered[id] = a;
            else { failed.Add($"{a.Label} ({combo})"); Log.Warn($"Hotkey in use: {combo}"); }
        }
        return failed;
    }

    /// <summary>Libera los atajos (mientras el usuario elige uno nuevo).</summary>
    public void Suspend()
    {
        foreach (var id in _registered.Keys) UnregisterHotKey(_source!.Handle, id);
        _registered.Clear();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY && _registered.TryGetValue(wParam.ToInt32(), out var a))
        {
            handled = true;
            try { a.Run(); } catch (Exception ex) { Log.Error($"Hotkey {a.Id}", ex); }
        }
        return IntPtr.Zero;
    }

    // ---------- texto ↔ combinación ----------

    public static string Format(ModifierKeys mods, Key key)
    {
        var parts = new List<string>();
        if (mods.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (mods.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (mods.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        if (mods.HasFlag(ModifierKeys.Windows)) parts.Add("Win");
        parts.Add(key switch
        {
            >= Key.D0 and <= Key.D9 => ((char)('0' + (key - Key.D0))).ToString(),
            >= Key.NumPad0 and <= Key.NumPad9 => "Num" + (key - Key.NumPad0),
            _ => key.ToString(),
        });
        return string.Join("+", parts);
    }

    public static bool TryParse(string combo, out uint mods, out uint vk)
    {
        mods = 0; vk = 0;
        var parts = combo.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0) return false;
        foreach (var p in parts[..^1])
            switch (p.ToLowerInvariant())
            {
                case "ctrl": mods |= MOD_CONTROL; break;
                case "alt": mods |= MOD_ALT; break;
                case "shift": mods |= MOD_SHIFT; break;
                case "win": mods |= MOD_WIN; break;
                default: return false;
            }
        string k = parts[^1];
        Key key;
        if (k.Length == 1 && char.IsDigit(k[0])) key = Key.D0 + (k[0] - '0');
        else if (k.StartsWith("Num") && k.Length == 4 && char.IsDigit(k[3])) key = Key.NumPad0 + (k[3] - '0');
        else if (!Enum.TryParse(k, true, out key)) return false;
        vk = (uint)KeyInterop.VirtualKeyFromKey(key);
        return vk != 0;
    }

    /// <summary>Teclas que sólo son modificadores (no forman un atajo por sí solas).</summary>
    public static bool IsModifier(Key k) => k is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift
        or Key.RightShift or Key.LWin or Key.RWin or Key.System or Key.ImeProcessed or Key.DeadCharProcessed;
}
