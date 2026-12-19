using System.Runtime.InteropServices;
using System.Windows;
using Specs.Core;
using Specs.ViewModels;
using Specs.Views;

namespace Specs;

public partial class App : Application
{
    private MainViewModel? _vm;
    public static Services.TrayService? Tray { get; private set; }
    private static Mutex? _single;
    private static bool _ownsMutex;
    private static EventWaitHandle? _showSignal;

    /// <summary>Argumento que usa «Ejecutar como administrador» al reiniciar SPECS.</summary>
    public const string RelaunchArg = "--relanzar";
    /// <summary>Al reiniciar por un cambio de idioma se vuelve a abrir Configuración.</summary>
    public const string OpenConfigArg = "--configuracion";
    public static bool OpenConfigOnStart { get; private set; }

    // Control de errores: nunca más de un cuadro de error a la vez y nunca el mismo error repetido.
    private static bool _errorDialogOpen;
    private static readonly HashSet<string> _reportedErrors = new();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string? cls, string? name);

    private void OnStartup(object sender, StartupEventArgs e)
    {
        bool fromStartup = e.Args.Contains(Services.StartupService.StartupArg);
        bool relaunch = e.Args.Contains(RelaunchArg);
        OpenConfigOnStart = e.Args.Contains(OpenConfigArg);
        Log.Info($"SPECS starting (args: {string.Join(' ', e.Args)}; admin: {Services.CleanupService.IsAdmin()}).");

        // ---- Instancia única ----
        _single = new Mutex(false, "SPECS-Optimus-Instancia");
        try
        {
            // Al reiniciar como administrador, la instancia anterior tarda un momento en cerrarse: se la espera.
            _ownsMutex = _single.WaitOne(relaunch ? TimeSpan.FromSeconds(15) : TimeSpan.Zero);
        }
        catch (AbandonedMutexException) { _ownsMutex = true; }   // la anterior se cerró sin liberarlo

        try { _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, "SPECS-Optimus-Mostrar"); }
        catch (Exception ex) { Log.Warn($"Show signal: {ex.Message}"); }

        if (!_ownsMutex)
        {
            // Si el arranque viene de Windows y ya hay una instancia abierta, no se muestra nada (evita ventanas al iniciar sesión).
            Log.Info(fromStartup ? "Another instance is running; startup launch ignored." : "Another instance is running; asking it to show its window.");
            if (!fromStartup) _showSignal?.Set();
            Shutdown();
            return;
        }
        // Al reiniciar (para cambiar el idioma o como administrador) se espera a que la instancia anterior termine de
        // cerrarse: así se leen las preferencias que acaba de guardar y no un archivo a medio reemplazar.
        if (relaunch) WaitForPreviousInstance(TimeSpan.FromSeconds(10));

        // ---- Idioma: el elegido en Configuración o en la instalación; si no hay, el de Windows ----
        string lang = L.Resolve(AppSettings.Current);
        L.Init(lang);
        L.HookUi(this);
        L.RememberForInstaller(lang);
        Log.Info($"Language: {lang}.");

        if (_showSignal is not null)
        {
            var waiter = new Thread(() =>
            {
                try
                {
                    while (_showSignal.WaitOne())
                        Dispatcher.BeginInvoke(() => Tray?.ShowWindow());
                }
                catch { }
            }) { IsBackground = true };
            waiter.Start();
        }

        // ---- Manejo global de errores ----
        DispatcherUnhandledException += (_, args) =>
        {
            args.Handled = true;
            var ex = args.Exception;
            string key = ex.GetType().Name + "|" + ex.Message;
            bool first;
            lock (_reportedErrors) first = _reportedErrors.Add(key);
            Log.Error(first ? "Unhandled UI exception" : "Unhandled UI exception (repetida)", first ? ex : null);
            if (!first || _errorDialogOpen) return;
            _errorDialogOpen = true;
            try
            {
                Msg.Show(L.F("Ocurrió un error inesperado:\n{0}\n\nSPECS OPTIMUS sigue funcionando. Los detalles se guardaron en el registro.", ex.Message),
                    "SPECS OPTIMUS", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            finally { _errorDialogOpen = false; }
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            Log.Error("Unhandled exception", args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Log.Error("Unobserved task exception", args.Exception);
            args.SetObserved();
        };

        // ---- Arranque con Windows: esperar a que el Explorador (barra de tareas y escritorio) esté listo ----
        if (fromStartup)
        {
            for (int i = 0; i < 60 && FindWindow("Shell_TrayWnd", null) == IntPtr.Zero; i++) Thread.Sleep(500);
            Log.Info("Startup launch: explorer ready.");
        }

        Services.ThemeService.Apply(AppSettings.Current.Theme, AppSettings.Current.Accent);
        _vm = new MainViewModel();

        var window = new MainWindow { DataContext = _vm };
        MainWindow = window;
        window.Closed += (_, _) => Shutdown();
        Tray = new Services.TrayService(window, _vm);
        if (fromStartup && AppSettings.Current.StartMinimized)
        {
            // Arranque con Windows: directo a la bandeja (o minimizado si el ícono de bandeja está apagado).
            if (AppSettings.Current.TrayIcon)
            {
                window.ShowInTaskbar = false;
                Tray.Notify("SPECS OPTIMUS se inició con Windows", "Está en la bandeja, junto al reloj. Hacé clic en el ícono para abrirlo.");
            }
            else { window.WindowState = WindowState.Minimized; window.Show(); }
        }
        else window.Show();

        // Si SPECS se reinstaló en otra carpeta, el inicio automático se actualiza solo.
        Task.Run(Services.StartupService.RepairIfNeeded);

        // El widget siempre vuelve como quedó en la sesión anterior (visible, lugar, tamaño y diseño).
        _vm.Widgets.SyncAll();
        if (!AppSettings.Current.FpsEnabled) _ = Task.Run(Services.FpsMonitor.CloseOrphanSession);
        try { _vm.Fps.Sync(); } catch (Exception ex) { Log.Error("FPS counter start failed", ex); }
        try
        {
            var failed = _vm.Hotkeys.Apply();
            if (failed.Count > 0) Log.Warn($"Hotkeys in use: {string.Join(", ", failed)}");
        }
        catch (Exception ex) { Log.Error("Hotkeys failed", ex); }
        try { _vm.Alerts.Sync(); } catch (Exception ex) { Log.Error("Alerts failed", ex); }
        try { _vm.GameMode.Sync(); } catch (Exception ex) { Log.Error("Game mode failed", ex); }
        // Aviso de versión nueva: un minuto después de abrir, sólo si hay un repositorio configurado
        var updTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        updTimer.Tick += async (_, _) => { updTimer.Stop(); await Services.UpdateService.AutoCheckAsync(); };
        updTimer.Start();

        // La recolección de datos empieza después del primer dibujado: el arranque es instantáneo.
        Dispatcher.BeginInvoke(async () =>
        {
            try { await _vm.LoadAsync(); }
            catch (Exception ex)
            {
                Log.Error("Initial scan failed", ex);
                _vm.Status = L.F("El análisis falló: {0}", ex.Message);
                _vm.IsBusy = false;
            }
        }, System.Windows.Threading.DispatcherPriority.Background);
    }

    /// <summary>true mientras SPECS OPTIMUS se cierra para volver a abrirse (cambio de idioma).</summary>
    public static bool Restarting { get; private set; }

    /// <summary>
    /// Reinicia SPECS OPTIMUS (para aplicar el idioma): guarda las preferencias, abre la instancia nueva y cierra esta.
    /// Si el cierre se trabara, a los 15 s se fuerza para que la nueva no quede esperando.
    /// </summary>
    public static void Restart()
    {
        var exe = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exe)) return;
        AppSettings.Current.SaveNow();
        Log.Info($"Restarting to apply language {AppSettings.Current.Language}.");
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe, RelaunchArg + " " + OpenConfigArg) { UseShellExecute = true });
        Restarting = true;
        var guard = new Thread(() =>
        {
            Thread.Sleep(15000);
            Log.Warn("Restart: el cierre tardó demasiado; se fuerza.");
            try { System.Diagnostics.Process.GetCurrentProcess().Kill(); } catch { }
        }) { IsBackground = true };
        guard.Start();
        if (Tray is not null) Tray.Exit(); else Current.Shutdown();
    }

    /// <summary>Espera a que se cierren las otras copias de SPECS OPTIMUS (la que pidió el reinicio).</summary>
    private static void WaitForPreviousInstance(TimeSpan max)
    {
        try
        {
            var me = System.Diagnostics.Process.GetCurrentProcess();
            var until = DateTime.UtcNow + max;
            foreach (var p in System.Diagnostics.Process.GetProcessesByName(me.ProcessName))
            {
                using (p)
                {
                    if (p.Id == me.Id) continue;
                    int left = (int)Math.Max(0, (until - DateTime.UtcNow).TotalMilliseconds);
                    if (left > 0) p.WaitForExit(left);
                }
            }
        }
        catch (Exception ex) { Log.Warn($"Wait previous instance: {ex.Message}"); }
    }

    /// <summary>Libera la instancia única (antes de reiniciar como administrador).</summary>
    public static void ReleaseSingleInstance()
    {
        try { if (_ownsMutex) { _single?.ReleaseMutex(); _ownsMutex = false; } } catch { }
    }

    /// <summary>Vuelve a tomar la instancia única (si se canceló la elevación).</summary>
    public static void ReacquireSingleInstance()
    {
        try { if (!_ownsMutex && _single is not null) _ownsMutex = _single.WaitOne(0); }
        catch (AbandonedMutexException) { _ownsMutex = true; }
        catch { }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try { AppSettings.Current.SaveNow(); } catch { }
        // Las preferencias ya quedaron guardadas: si se está reiniciando, la instancia nueva puede arrancar mientras
        // esta termina de cerrar los sensores (y espera a que se cierre del todo antes de abrirlos).
        if (Restarting) ReleaseSingleInstance();
        try { Services.FpsMonitor.Instance.Dispose(); } catch { }   // cierra la sesión ETW (y guarda la partida en curso)
        try { _vm?.GameMode.Shutdown(); } catch { }                 // restaura el plan de energía si había un juego abierto
        Tray?.Dispose();
        try { _vm?.LiveMonitor.Dispose(); } catch { }
        try { Services.SensorService.Instance.Dispose(); } catch { }
        ReleaseSingleInstance();
        Log.Info("SPECS exiting.");
        base.OnExit(e);
    }
}
