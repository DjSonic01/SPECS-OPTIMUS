using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Specs.Core;

namespace Specs.Services;

/// <summary>Única puerta hacia las acciones de energía. En una compilación de pruebas, con SPECS_ENERGIA_PRUEBA solo se registra.</summary>
public static class PowerActionService
{
#if PRUEBAS
    public static bool TestMode { get; } = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SPECS_ENERGIA_PRUEBA"));
#else
    public const bool TestMode = false; // la compilación normal no mira la variable
#endif

    [DllImport("powrprof.dll")] private static extern bool SetSuspendState(bool hibernate, bool force, bool wakeupEventsDisabled);
    [DllImport("powrprof.dll")] private static extern bool GetPwrCapabilities([Out] byte[] capabilities);
    [DllImport("user32.dll")] private static extern bool LockWorkStation();
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll")] private static extern bool SetProcessShutdownParameters(uint level, uint flags);
    [DllImport("kernel32.dll")] private static extern uint SetThreadExecutionState(uint flags);

    public static bool Supports(PowerAction a)
    {
        if (a is not (PowerAction.Sleep or PowerAction.Hibernate)) return true;
        try
        {
            if (Capabilities() is not { } c) return true;
            return a == PowerAction.Hibernate ? c[HiberFile] != 0 : c[S3] != 0 || c[AoAc] != 0;
        }
        catch (Exception ex) { Log.Once("Energía: capacidades", ex); return true; }   // ante la duda se ofrece; Windows dirá que no
    }

    // Posiciones dentro de SYSTEM_POWER_CAPABILITIES
    private const int S3 = 5, HiberFile = 8, AoAc = 25;

    private static byte[]? Capabilities()
    {
        var c = new byte[128];
        return GetPwrCapabilities(c) ? c : null;
    }

    /// <summary>
    /// Suspender. Los equipos con «Modern Standby» no tienen S3 y SetSuspendState no los duerme: entran solos en
    /// suspensión al apagarse la pantalla.
    /// </summary>
    private static bool Suspend()
        => Capabilities() is { } c && c[S3] == 0 && c[AoAc] != 0 ? ScreenOff() : SetSuspendState(false, false, false);

    private static bool ScreenOff() => PostMessage((IntPtr)0xFFFF, 0x0112, (IntPtr)0xF170, (IntPtr)2); // SC_MONITORPOWER

    public static (bool Ok, string Error) Execute(PowerAction action, bool force, bool openSpecs = false)
    {
        var cmd = PowerRules.Command(action, force);
        Log.Info($"{(TestMode ? "PRUEBA: " : "")}Energía: {PowerRules.Word(action)} (forzar: {force}){(cmd is { } c ? " · shutdown " + c.Args : "")}");
        bool safe = action is PowerAction.SafeMode or PowerAction.SafeModeNetwork;
        if (safe)
        {
            if (SafeMode.Active) return (false, "Ya estás en modo seguro.");
            var (ok, error) = BootConfigService.Arm(action == PowerAction.SafeModeNetwork, openSpecs);
            if (!ok) return (false, error);
        }
        if (TestMode) return (true, "");

        try
        {
            if (safe) SetProcessShutdownParameters(0x100, 0); // que SPECS se cierre último, para poder deshacer
            bool done = action switch
            {
                PowerAction.Sleep => Suspend(),
                PowerAction.Hibernate => SetSuspendState(true, false, false),
                PowerAction.Lock => LockWorkStation(),
                PowerAction.ScreenOff => ScreenOff(),
                _ => RunShutdown(cmd!.Value),
            };
            if (done)
            {
                if (safe) SafeBootWatch.Start();
                return (true, "");
            }
        }
        catch (Exception ex) { Log.Warn($"Energía: {ex.Message}"); }
        if (safe) BootConfigService.Disarm();
        return (false, "Windows no aceptó la acción.");
    }

    private static bool RunShutdown((string File, string Args) cmd)
    {
        using var p = Process.Start(new ProcessStartInfo(cmd.File, cmd.Args) { UseShellExecute = false, CreateNoWindow = true });
        if (p is null || !p.WaitForExit(20000)) return false;
        if (p.ExitCode == 0) return true;
        Log.Warn($"shutdown.exe devolvió {p.ExitCode}");
        // Con la hibernación desactivada no hay arranque híbrido: se apaga sin él.
        return PowerRules.WithoutHybrid(cmd.Args) is { } plain && RunShutdown((cmd.File, plain));
    }

    /// <summary>Vuelve a abrir SPECS como administrador con esos argumentos. null si se canceló el permiso.</summary>
    public static int? RunElevated(IReadOnlyList<string> args, bool wait = true)
    {
        if (TestMode) { Log.Info($"PRUEBA: elevar {string.Join(' ', args.Take(3))}"); return 0; }
        try
        {
            var psi = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" };
            foreach (var a in args) psi.ArgumentList.Add(a);
            using var p = Process.Start(psi);
            if (p is null) return null;
            if (!wait) return 0;
            return p.WaitForExit(60000) ? p.ExitCode : 1;
        }
        catch (Win32Exception ex) { Log.Info($"Elevación cancelada: {ex.Message}"); return null; }
    }

    /// <summary>Evita que el equipo (y si se pide, la pantalla) se suspenda. Llamar siempre desde el hilo de la interfaz.</summary>
    public static void SetAwake(bool system, bool display)
    {
        uint flags = 0x80000000u | (system ? 1u : 0) | (display ? 2u : 0); // ES_CONTINUOUS
        if (TestMode) Log.Info($"PRUEBA: SetThreadExecutionState 0x{flags:X8}");
        else SetThreadExecutionState(flags);
    }
}

/// <summary>
/// Después de pedir el reinicio en modo seguro: si a los 300 s el equipo sigue encendido, o Windows avisa que el cierre
/// se canceló, se deshace. Usa un hilo propio (no de fondo) porque WPF cierra la aplicación al primer aviso de cierre.
/// </summary>
internal static class SafeBootWatch
{
    public static void Start()
    {
        var t = new Thread(() =>
        {
            var d = Dispatcher.CurrentDispatcher;
            bool done = false;
            void Undo(string why)
            {
                if (done) return;
                done = true;
                Log.Warn($"Modo seguro: {why}; se deshace.");
                bool ok = BootConfigService.Disarm();
                MessageBox.Show(L.T(ok ? "El reinicio en modo seguro no se hizo. El arranque quedó como estaba."
                    : "El reinicio en modo seguro no se hizo y no se pudo deshacer del todo. Abrí SPECS OPTIMUS como administrador."),
                    "SPECS OPTIMUS", MessageBoxButton.OK, MessageBoxImage.Warning, MessageBoxResult.OK, MessageBoxOptions.DefaultDesktopOnly);
                d.InvokeShutdown();
            }
            using var window = new HwndSource(new HwndSourceParameters("SPECS-Energia-Vigia") { Width = 0, Height = 0, WindowStyle = 0 });
            window.AddHook((IntPtr _, int msg, IntPtr w, IntPtr _, ref bool _) =>
            {
                if (msg == 0x0016 && w == IntPtr.Zero) d.BeginInvoke(() => Undo("Windows canceló el cierre")); // WM_ENDSESSION
                return IntPtr.Zero;
            });
            var timer = new DispatcherTimer(TimeSpan.FromSeconds(300), DispatcherPriority.Normal, (_, _) => Undo("el equipo siguió encendido"), d);
            timer.Start();
            Dispatcher.Run();
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
    }
}
