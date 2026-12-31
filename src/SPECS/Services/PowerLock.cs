using System.Windows;
using Specs.Core;
using Specs.Views;

namespace Specs.Services;

/// <summary>
/// Puerta de los cambios de energía cuando hay contraseña. Lo programado no pasa por acá: se cumple igual.
/// Usar desde el hilo de la interfaz.
/// </summary>
internal static class PowerLock
{
    private static PowerLockStore Store => PowerLockStore.Default;
    private static string _unlockedHash = "";
    private static long _unlockedAt;
    private static PowerPasswordWindow? _open;

    /// <summary>Cambió la contraseña o la sesión.</summary>
    public static event Action? Changed;

    public static void Notify() => Changed?.Invoke();

    public static bool Protected => Store.Read().State != PowerLockState.None;

    /// <summary>Con el archivo dañado queda en false: cancelar nunca puede volverse imposible.</summary>
    public static bool AlsoCountdown => Store.Read().Data?.AlsoCountdown == true;

    /// <summary>Se escribió hace menos de 5 minutos (reloj que no depende de la hora de Windows).</summary>
    public static bool Unlocked => Store.Read().Data is { } d && d.Hash == _unlockedHash
        && Environment.TickCount64 - _unlockedAt < (long)PowerLockRules.Session.TotalMilliseconds;

    public static void Unlock()
    {
        _unlockedHash = Store.Read().Data?.Hash ?? "";
        _unlockedAt = Environment.TickCount64;
        Notify();
    }

    public static void Lock()
    {
        _unlockedHash = "";
        Notify();
    }

    private static bool CanAsk
    {
        get
        {
#if PRUEBAS
            if (Environment.GetEnvironmentVariable("SPECS_SIN_PANTALLA") is { Length: > 0 }) return false;
#endif
            return Environment.UserInteractive;
        }
    }

    /// <summary>
    /// Hace «then» si no hay contraseña o ya se escribió; si no, la pide en un cuadro que no bloquea a las demás
    /// ventanas (la cuenta regresiva sigue a la vista). «denied»: se cerró el cuadro o no hay pantalla donde mostrarlo.
    /// </summary>
    public static void Require(Action then, Action? denied = null, Window? beside = null)
    {
        switch (PowerLockRules.Gate(Protected, Unlocked, CanAsk))
        {
            case PowerLockGate.Allow: then(); return;
            case PowerLockGate.Deny:
                Log.Warn("Energía: hay contraseña y no hay pantalla para pedirla; no se hace nada.");
                denied?.Invoke();
                return;
        }
        try
        {
            _open?.Close(); // un solo cuadro: vale el último pedido
            var w = new PowerPasswordWindow(beside);
            _open = w;
            w.Closed += (_, _) =>
            {
                if (_open == w) _open = null;
                // El teclado vuelve a la cuenta regresiva: «Escape» sigue siendo «Cancelar».
                if (beside is { IsVisible: true }) beside.Activate();
                if (w.Accepted) { Unlock(); then(); }
                else denied?.Invoke();
            };
            w.Show();
            w.Activate();
        }
        catch (Exception ex) { Log.Error("Energía, cuadro de contraseña", ex); denied?.Invoke(); }
    }

    /// <summary>
    /// «Olvidé la contraseña»: la quita quien tenga permiso de administrador. El proceso elevado solo confirma el permiso;
    /// el archivo lo borra este, que es el de la cuenta correcta. La confirmación ya se pidió.
    /// </summary>
    public static bool Forget()
    {
        if (!CleanupService.IsAdmin() && PowerActionService.RunElevated(new[] { "--energia-admin", "quitar-clave" }) != 0) return false;
        if (!Store.Delete()) return false;
        Log.Info("Energía: contraseña quitada con permiso de administrador.");
        Lock();
        return true;
    }
}
