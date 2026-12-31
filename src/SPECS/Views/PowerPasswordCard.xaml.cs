using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Specs.Core;
using Specs.Services;

namespace Specs.Views;

/// <summary>
/// Tarjeta «Contraseña» de Apagado programado. Va con código detrás porque un PasswordBox no se puede enlazar:
/// así la contraseña no queda en ninguna propiedad.
/// </summary>
public partial class PowerPasswordCard : UserControl
{
    private enum FormMode { None, Change, Remove }

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private FormMode _mode;
    private bool _busy;

    private static PowerLockStore Store => PowerLockStore.Default;

    public PowerPasswordCard()
    {
        InitializeComponent();
        _timer.Tick += (_, _) => Refresh();
        Loaded += (_, _) => { PowerLock.Changed += Refresh; Refresh(); };
        Unloaded += (_, _) => { PowerLock.Changed -= Refresh; _timer.Stop(); };
        // Al irse de la página no queda nada escrito.
        IsVisibleChanged += (_, _) => { if (!IsVisible) { Close(FormMode.None); Say(""); _timer.Stop(); } else Refresh(); };
    }

    private void Refresh()
    {
        var (state, data) = Store.Read();
        bool set = state == PowerLockState.Set, damaged = state == PowerLockState.Damaged, unlocked = set && PowerLock.Unlocked;
        if (!set) _mode = FormMode.None;
        var left = data is null ? TimeSpan.Zero : PowerLockRules.Remaining(data, DateTime.UtcNow);

        string text = damaged ? L.T("El archivo de la contraseña está dañado: los cambios quedan bloqueados. Quitala con «Olvidé la contraseña».")
            : !set ? L.T("Sin contraseña.")
            : left > TimeSpan.Zero ? L.F("Demasiados intentos. Probá de nuevo en {0}.", PowerPhrases.Left(left))
            : L.T(unlocked ? "Contraseña puesta. Desbloqueada por unos minutos." : "Contraseña puesta. Bloqueada: se pide antes de cada cambio.");
        if (StateText.Text != text)
        {
            // La cuenta de la espera cambia cada segundo: se anuncia solo al empezar.
            bool counting = left > TimeSpan.Zero && (bool?)StateText.Tag == true;
            StateText.Text = text;
            StateText.Tag = left > TimeSpan.Zero;
            if (!counting && IsVisible) AccessibleNames.Announce(StateText);
        }

        Show(SetPanel, set && _mode == FormMode.None);
        Show(Form, state == PowerLockState.None || _mode != FormMode.None);
        Show(CurrentPanel, set);
        Show(NewPanel, _mode != FormMode.Remove);
        Show(BackButton, set);
        Show(ForgotButton, set || damaged);
        SaveButton.Content = L.T(!set ? "Poner contraseña" : _mode == FormMode.Remove ? "Quitar contraseña" : "Guardar contraseña");
        System.Windows.Automation.AutomationProperties.SetName(SaveButton, (string)SaveButton.Content);
        SaveButton.IsEnabled = !_busy && left <= TimeSpan.Zero;
        CountdownBox.IsChecked = data?.AlsoCountdown == true;
        LockButton.IsEnabled = unlocked;
        _timer.IsEnabled = IsVisible && (unlocked || left > TimeSpan.Zero);
    }

    private static void Show(UIElement element, bool visible) => element.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;

    private void Say(string text)
    {
        Message.Text = text;
        Show(Message, text.Length > 0);
        if (text.Length > 0) AccessibleNames.Announce(Message);
    }

    private void Close(FormMode mode)
    {
        _mode = mode;
        CurrentBox.Clear(); NewBox.Clear(); RepeatBox.Clear();
    }

    private void Open(FormMode mode)
    {
        Close(mode);
        Say("");
        Refresh();
        if (mode != FormMode.None) Dispatcher.BeginInvoke(() => CurrentBox.Focus(), DispatcherPriority.Input);
    }

    private void Change_Click(object sender, RoutedEventArgs e) => Open(FormMode.Change);
    private void Remove_Click(object sender, RoutedEventArgs e) => Open(FormMode.Remove);
    private void Back_Click(object sender, RoutedEventArgs e) => Open(FormMode.None);
    private void Lock_Click(object sender, RoutedEventArgs e) { Say(""); PowerLock.Lock(); }

    private void Box_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        Save_Click(sender, e);
    }

    private void Countdown_Click(object sender, RoutedEventArgs e)
    {
        bool wanted = CountdownBox.IsChecked == true;
        Refresh(); // hasta que se autorice, se ve como estaba
        PowerLock.Require(() =>
        {
            if (!Store.Update(d => { d.AlsoCountdown = wanted; return true; })) Say(L.T("No se pudo guardar la contraseña."));
            else Log.Info($"Energía: pedir la contraseña en la cuenta regresiva: {(wanted ? "sí" : "no")}.");
            PowerLock.Notify();
        });
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var (state, _) = Store.Read();
        var (mode, current, password) = (_mode, CurrentBox.Password, NewBox.Password);
        if (mode != FormMode.Remove && PowerLockRules.CheckNew(password, RepeatBox.Password) is { } invalid) { Say(L.T(invalid)); return; }
        _busy = true;
        SaveButton.IsEnabled = false;
        // Derivar la clave tarda a propósito: fuera del hilo de la interfaz.
        var (ok, error) = await Task.Run(() =>
        {
            if (state == PowerLockState.None) return (Store.Create(PowerLockRules.Create(password)), "No se pudo guardar la contraseña.");
            var (check, _) = Store.Verify(current, DateTime.UtcNow);
            if (check != PowerLockCheck.Ok) return (false, check == PowerLockCheck.Wrong ? "La contraseña actual no es correcta." : "No se pudo comprobar la contraseña. Probá de nuevo.");
            if (mode == FormMode.Remove) return (Store.Delete(), "No se pudo guardar la contraseña.");
            var fresh = PowerLockRules.Create(password);
            return (Store.Update(d =>
            {
                (d.Iterations, d.Salt, d.Hash) = (fresh.Iterations, fresh.Salt, fresh.Hash);
                return true;
            }), "No se pudo guardar la contraseña.");
        });
        _busy = false;
        if (!ok)
        {
            CurrentBox.Clear();
            Refresh();
            // Con la espera en marcha ya lo explica la línea de estado.
            Say(Store.Read().Data is { } d && PowerLockRules.Remaining(d, DateTime.UtcNow) > TimeSpan.Zero ? "" : L.T(error));
            return;
        }
        Close(FormMode.None);
        string done = mode == FormMode.Remove ? "Contraseña quitada." : mode == FormMode.Change ? "Contraseña cambiada." : "Contraseña puesta.";
        Log.Info($"Energía: {done.ToLowerInvariant().TrimEnd('.')}.");
        if (mode == FormMode.Remove) PowerLock.Lock(); else PowerLock.Unlock();
        Say("✓ " + L.T(done));
    }

    private void Forgot_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(L.T("¿Quitar la contraseña? Hace falta permiso de administrador de Windows. Lo programado queda como está."),
                "SPECS OPTIMUS", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        Close(FormMode.None);
        bool ok = PowerLock.Forget();
        Say(L.T(ok ? "Contraseña quitada." : "No se quitó la contraseña: hace falta permiso de administrador."));
    }
}
