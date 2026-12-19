using System.Windows.Controls;
using System.Windows.Input;
using Specs.Services;
using Specs.ViewModels;

namespace Specs.Views;

public partial class ConfigExtrasView : UserControl
{
    public ConfigExtrasView() => InitializeComponent();

    private ConfigExtrasViewModel? Vm => DataContext as ConfigExtrasViewModel;

    private void Hotkey_GotFocus(object sender, KeyboardFocusChangedEventArgs e) => Vm?.SuspendHotkeys();   // para poder elegir uno ya usado
    private void Hotkey_LostFocus(object sender, KeyboardFocusChangedEventArgs e) => Vm?.ApplyHotkeys();

    private void Hotkey_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        e.Handled = true;
        if (sender is not TextBox { DataContext: HotkeyItem item }) return;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (HotkeyService.IsModifier(key)) return;
        var mods = Keyboard.Modifiers;
        if (mods == ModifierKeys.None && key is Key.Back or Key.Delete) { item.Combo = ""; return; }
        if (key == Key.Tab || (mods == ModifierKeys.None && key == Key.Escape)) { Keyboard.ClearFocus(); return; }
        // sin modificador sólo se aceptan F1–F24 (si no, una letra suelta dejaría de escribirse en otros programas)
        if (mods == ModifierKeys.None && key is not (>= Key.F1 and <= Key.F24)) return;
        var combo = HotkeyService.Format(mods, key);
        if (!HotkeyService.TryParse(combo, out _, out _)) return;
        item.Combo = combo;
    }
}
