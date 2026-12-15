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

    // Control de errores: nunca más de un cuadro de error a la vez y nunca el mismo error repetido.
    private static bool _errorDialogOpen;
    private static readonly HashSet<string> _reportedErrors = new();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string? cls, string? name);

    private void OnStartup(object sender, StartupEventArgs e)
    {
        bool fromStartup = e.Args.Contains(Services.StartupService.StartupArg);
        bool relaunch = e.Args.Contains(RelaunchArg);
        Log.Info($"SPECS starting (args: {string.Join(' ', e.Args)}; admin: {Services.CleanupService.IsAdmin()}).");

        // ---- Instancia única ----
        _single = new Mutex(false, "SPECS-DjSonic-Instancia");
        try
        {
            // Al reiniciar como administrador, la instancia anterior tarda un momento en cerrarse: se la espera.
            _ownsMutex = _single.WaitOne(relaunch ? TimeSpan.FromSeconds(15) : TimeSpan.Zero);
        }
        catch (AbandonedMutexException) { _ownsMutex = true; }   // la anterior se cerró sin liberarlo

        try { _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, "SPECS-DjSonic-Mostrar"); }
        catch (Exception ex) { Log.Warn($"Show signal: {ex.Message}"); }

        if (!_ownsMutex)
        {
            Log.Info("Another instance is running; asking it to show its window.");
            _showSignal?.Set();
            Shutdown();
            return;
        }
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
                MessageBox.Show($"Ocurrió un error inesperado:\n{ex.Message}\n\nSPECS sigue funcionando. Los detalles se guardaron en el registro.",
                    "SPECS — Edición Dj Sonic", MessageBoxButton.OK, MessageBoxImage.Warning);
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
                Tray.Notify("SPECS se inició con Windows", "Está en la bandeja, junto al reloj. Hacé clic en el ícono para abrirlo.");
            }
            else { window.WindowState = WindowState.Minimized; window.Show(); }
        }
        else window.Show();

        // Si SPECS se reinstaló en otra carpeta, el inicio automático se actualiza solo.
        Task.Run(Services.StartupService.RepairIfNeeded);

        // El widget siempre vuelve como quedó en la sesión anterior (visible, lugar, tamaño y diseño).
        _vm.Widget.Sync();
        if (!AppSettings.Current.FpsEnabled) _ = Task.Run(Services.FpsMonitor.CloseOrphanSession);
        try { _vm.Fps.Sync(); } catch (Exception ex) { Log.Error("FPS counter start failed", ex); }

        // La recolección de datos empieza después del primer dibujado: el arranque es instantáneo.
        Dispatcher.BeginInvoke(async () =>
        {
            try { await _vm.LoadAsync(); }
            catch (Exception ex)
            {
                Log.Error("Initial scan failed", ex);
                _vm.Status = $"El análisis falló: {ex.Message}";
                _vm.IsBusy = false;
            }
        }, System.Windows.Threading.DispatcherPriority.Background);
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
        try { Services.FpsMonitor.Instance.Dispose(); } catch { }   // cierra la sesión ETW
        Tray?.Dispose();
        try { _vm?.LiveMonitor.Dispose(); } catch { }
        try { Services.SensorService.Instance.Dispose(); } catch { }
        ReleaseSingleInstance();
        Log.Info("SPECS exiting.");
        base.OnExit(e);
    }
}
