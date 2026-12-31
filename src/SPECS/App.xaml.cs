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
        var scrubber = new Scrubber(Array.Empty<SensitiveValue>());
        Log.Cleaner = text => scrubber.Text(text);
        bool fromStartup = e.Args.Contains(Services.StartupService.StartupArg);
        bool updated = e.Args.Contains(Services.UpdateRelaunch.UpdatedArg);
        // Tras actualizar también hay que esperar a que termine de cerrarse la versión anterior.
        bool relaunch = updated || e.Args.Contains(RelaunchArg);
        OpenConfigOnStart = e.Args.Contains(OpenConfigArg);
        Log.Info($"SPECS starting (args: {PowerArgs.ForLog(e.Args)}; admin: {Services.CleanupService.IsAdmin()}).");

        if (SafeMode.Active)
        {
            // Sin el controlador de video se dibuja por software, y las apariencias quedan quietas.
            System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
            Controls.SkinBackdrop.AnimationsAllowed = false;
            Log.Info($"Safe mode (network: {SafeMode.Network}).");
        }

        // Fin de una actualización: proceso corto que vuelve a abrir el programa.
        if (Services.UpdateRelaunch.TryRun(this, e.Args)) return;

        // Apagado programado: procesos cortos que no toman la instancia única.
        if (Services.PowerProcess.TryRun(this, e.Args)) return;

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
                        Dispatcher.BeginInvoke(() =>
                        {
                            if (Tray is { } tray) tray.ShowWindow();
                            else if (MainWindow is { } w) { w.Show(); w.WindowState = WindowState.Normal; w.Activate(); }
                        });
                }
                catch (Exception ex) { Log.Warn($"Show window signal: {Log.Cause(ex)}"); }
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
        if (fromStartup && !SafeMode.Active)
        {
            for (int i = 0; i < 60 && FindWindow("Shell_TrayWnd", null) == IntPtr.Zero; i++) Thread.Sleep(500);
            Log.Info("Startup launch: explorer ready.");
        }

        // Cada parte del arranque falla por separado: el programa abre igual, sin ella, y queda en el registro.
        if (!Try("Theme", () => Services.ThemeService.Apply(AppSettings.Current.Theme, AppSettings.Current.Accent)))
            Try("Default theme", () => Services.ThemeService.Apply("Medianoche", "Azul"));
        MainWindow window;
        try
        {
            _vm = new MainViewModel();
            window = new MainWindow { DataContext = _vm };
        }
        catch (Exception ex)
        {
            // Sin ventana no hay programa: se avisa y se cierra, para no quedar invisible con la instancia tomada.
            Log.Error("Startup failed", ex);
            Msg.Show(L.F("SPECS OPTIMUS no pudo abrirse:\n{0}\n\nLos detalles se guardaron en el registro.", ex.Message),
                "SPECS OPTIMUS", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }
        MainWindow = window;
        window.Closed += (_, _) => Shutdown();
        Try("Tray icon", () => Tray = new Services.TrayService(window, _vm));
        // Tras actualizar en segundo plano se vuelve como estaba: sin ventana a la vista.
        bool hidden = updated && AppSettings.Current.UpdateReopenHidden;
        if (hidden || (fromStartup && AppSettings.Current.StartMinimized))
        {
            // Arranque con Windows: directo a la bandeja (o minimizado si no hay ícono de bandeja).
            if (Tray is { HasIcon: true })
            {
                window.ShowInTaskbar = false;
                if (!hidden) Tray.Notify("SPECS OPTIMUS se inició con Windows", "Está en la bandeja, junto al reloj. Hacé clic en el ícono para abrirlo.");
            }
            else { window.WindowState = WindowState.Minimized; window.Show(); }
        }
        else window.Show();

        // La bienvenida, solo en una instalación nueva y con la ventana a la vista.
        if (WelcomeRules.ShouldShow(AppSettings.IsNew, AppSettings.Current.WelcomeDone,
                hidden || (fromStartup && AppSettings.Current.StartMinimized), SafeMode.Active, updated))
        {
            var vm = _vm;
            Dispatcher.BeginInvoke(() => Try("Welcome", () => WelcomeWindow.ShowFor(vm.Settings, vm.ConfigExtras)),
                System.Windows.Threading.DispatcherPriority.Loaded);
        }

        // Cómo terminó una actualización, haya vuelto a abrirse sola o no.
        Try("Update result", () => Services.UpdateService.Instance.ResolveAfterUpdate(Services.UpdateRelaunch.CodeFrom(e.Args), hidden));

        // En modo seguro no se inicia nada en segundo plano.
        if (!SafeMode.Active) StartBackground(_vm);
        // Solo cambia colores: también en modo seguro. Después de los perfiles, que tienen prioridad.
        Try("Skin schedule", _vm.SkinSchedule.Start);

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

    private static bool Try(string what, Action step)
    {
        try { step(); return true; }
        catch (Exception ex) { Log.Error($"{what} failed", ex); return false; }
    }

    /// <summary>Todo lo que queda funcionando además de la ventana.</summary>
    private static void StartBackground(MainViewModel vm)
    {
        // Si SPECS se reinstaló en otra carpeta, el inicio automático se actualiza solo.
        Task.Run(Services.StartupService.RepairIfNeeded);

        Try("Power schedule", () => Services.PowerScheduleService.Instance.Start());
        // Restos de un reinicio en modo seguro: solo con permisos y en un arranque normal.
        // Sin marca también se mira: puede haber quedado una entrada huérfana.
        if (Services.CleanupService.IsAdmin())
            Task.Run(Services.BootConfigService.Cleanup);

        // El widget siempre vuelve como quedó en la sesión anterior (visible, lugar, tamaño y diseño).
        Try("Widgets", vm.Widgets.SyncAll);
        if (!AppSettings.Current.FpsEnabled) _ = Task.Run(Services.FpsMonitor.CloseOrphanSession);
        Try("FPS counter start", vm.Fps.Sync);
        Try("Hotkeys", () =>
        {
            var failed = vm.Hotkeys.Apply();
            if (failed.Count > 0) Log.Warn($"Hotkeys in use: {string.Join(", ", failed)}");
        });
        Try("Alerts", vm.Alerts.Sync);
        Try("History", vm.HistoryRecorder.Sync);
        _ = Task.Run(Services.ProgramNetworkService.CloseOrphanSession);
        Try("Game mode", vm.GameMode.Sync);
        // Perfiles antes que el cambio por hora: una skin fijada por un perfil tiene prioridad.
        Try("Profiles", vm.Profiles.Start);
        // Versiones nuevas: al abrir y después cada 6 horas, según el modo elegido
        Try("Updates", Services.UpdateService.Instance.Start);
    }

    /// <summary>true mientras SPECS OPTIMUS se cierra para volver a abrirse (cambio de idioma).</summary>
    public static bool Restarting { get; private set; }

    /// <summary>
    /// Reinicia SPECS OPTIMUS (para aplicar el idioma): guarda las preferencias, abre la instancia nueva y cierra esta.
    /// Si el cierre se trabara, a los 15 s se fuerza para que la nueva no quede esperando.
    /// </summary>
    public static void Restart() => Services.PowerFlow.Leave(RestartNow);

    private static void RestartNow()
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
            try { System.Diagnostics.Process.GetCurrentProcess().Kill(); } catch { /* ya se está cerrando: no hay nada más que hacer */ }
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
        try { if (_ownsMutex) { _single?.ReleaseMutex(); _ownsMutex = false; } } catch (Exception ex) { Log.Warn($"Release single instance: {Log.Cause(ex)}"); }
    }

    /// <summary>Vuelve a tomar la instancia única (si se canceló la elevación).</summary>
    public static void ReacquireSingleInstance()
    {
        try { if (!_ownsMutex && _single is not null) _ownsMutex = _single.WaitOne(0); }
        catch (AbandonedMutexException) { _ownsMutex = true; }
        catch (Exception ex) { Log.Warn($"Reacquire single instance: {Log.Cause(ex)}"); }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // Los procesos de energía no abrieron nada de lo que se cierra acá (y no deben tocar lo de la instancia principal).
        if (Services.PowerProcess.Active || Services.UpdateRelaunch.Active) { base.OnExit(e); return; }
        Try("Exit: keep awake", () => Services.KeepAwakeService.Instance.Stop());
        Try("Exit: settings", () => AppSettings.Current.SaveNow());
        // Las preferencias ya quedaron guardadas: si se está reiniciando, la instancia nueva puede arrancar mientras
        // esta termina de cerrar los sensores (y espera a que se cierre del todo antes de abrirlos).
        if (Restarting) ReleaseSingleInstance();
        Try("Exit: FPS monitor", () => Services.FpsMonitor.Instance.Dispose());              // cierra la sesión ETW (y guarda la partida en curso)
        Try("Exit: game mode", () => _vm?.GameMode.Shutdown());                              // restaura el plan de energía si había un juego abierto
        Try("Exit: profiles", () => _vm?.Profiles.Shutdown());                               // y el que había antes del perfil
        Tray?.Dispose();
        Try("Exit: program usage", () => _vm?.Programs.Shutdown());                          // cierra la sesión de red por programa
        Try("Exit: history", () => _vm?.HistoryRecorder.Shutdown());                         // guarda el minuto empezado
        Try("Exit: live monitor", () => _vm?.LiveMonitor.Dispose());
        Try("Exit: sensors", () => Services.SensorService.Instance.Dispose());
        ReleaseSingleInstance();
        Log.Info("SPECS exiting.");
        base.OnExit(e);
        // El instalador espera que se suelten los archivos: con todo guardado, no se deja nada para después.
        if (Services.UpdateService.Closing) Environment.Exit(0);
    }
}
