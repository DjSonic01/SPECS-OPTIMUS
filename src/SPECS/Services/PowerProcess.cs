using System.Text.RegularExpressions;
using System.Windows;
using Specs.Core;

namespace Specs.Services;

/// <summary>Modos de proceso corto del apagado programado. No cargan la ventana principal ni guardan preferencias.</summary>
internal static class PowerProcess
{
    public static bool Active { get; private set; }

    public static bool TryRun(Application app, string[] argv)
    {
        if (PowerArgs.Parse(argv) is not { } args) return false;
        Active = true;
        AppSettings.ReadOnly = true; // la instancia principal es la dueña de settings.json
        app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        app.DispatcherUnhandledException += (_, e) => { e.Handled = true; Log.Error("Energía", e.Exception); app.Shutdown(1); };
        try
        {
            L.Init(L.Resolve(AppSettings.Current));
            L.HookUi(app);
            Run(app, args);
        }
        catch (Exception ex) { Log.Error("Energía", ex); app.Shutdown(1); }
        return true;
    }

    /// <summary>Salida cuando hay contraseña y no se escribió: no se hizo nada.</summary>
    private const int LockedCode = 5;

    private static void Ask(Application app, Action then)
    {
        ThemeService.Apply(AppSettings.Current.Theme, AppSettings.Current.Accent);
        PowerLock.Require(then, () => app.Shutdown(LockedCode));
    }

    private static void Run(Application app, PowerArgs a)
    {
        void Exit(int code) => app.Shutdown(code);
        bool admin = CleanupService.IsAdmin();
        var store = PowerStore.Default;

        switch (a.Mode)
        {
            case PowerMode.Plan:
            {
                PowerPlan? p = null;
                bool read = false;
                for (int i = 0; i < 3 && !(read = store.TryFind(a.Id, out p)); i++) Thread.Sleep(1000);
                if (!read) { Exit(1); return; } // no se pudo leer: no se toca la tarea
                if (p is null)
                {
                    Log.Info($"Energía: el plan {a.Id} no existe.");
                    if (admin) TaskSchedulerHelper.Delete(TaskSchedulerHelper.PlanTask(a.Id)); // tarea huérfana
                    Exit(0); return;
                }
                if (!p.Enabled || p.When == PowerWhen.Conditions) { Log.Info($"Energía: el plan {a.Id} está desactivado."); Exit(0); return; }
                var action = a.Action ?? p.Action;
                // La acción de administrador tiene que venir en los argumentos de la tarea elevada, no del archivo.
                if (a.Action is null && PowerRules.NeedsAdmin(action)) { Log.Warn($"Energía: plan {a.Id} sin tarea elevada; no se ejecuta."); Exit(1); return; }
                if (PowerRules.IsLate(p, DateTime.Now))
                {
                    Log.Info($"Energía: el plan {a.Id} llegó tarde; no se ejecuta.");
                    store.Record(action, "Programado", "tarde", p.Id, x => { if (x.When != PowerWhen.Weekly) x.Enabled = false; });
                    Exit(0); return;
                }
                if (NeedsElevation(action, admin))
                {
                    Elevate(app, new[] { "--energia", a.Id, "--accion", PowerRules.Word(action) }, () => store.Record(action, "Programado", "cancelado", p.Id));
                    return;
                }
                var request = new PowerRequest(action, Math.Clamp(p.WarnSeconds, 10, 3600), "Programado")
                { Force = p.Force, OpenSpecs = p.OpenSpecs, WakeToRun = p.WakeToRun, PlanId = p.Id, RunBefore = p.RunBefore, WatchPlan = true, Done = Exit };
                // A su hora no se pide nada. Abierto antes de tiempo (a mano) es una orden más.
                if (PowerLockRules.IsEarly(p, DateTime.Now)) Ask(app, () => Show(app, request));
                else Show(app, request);
                return;
            }
            case PowerMode.Now:
            {
                var action = a.Action!.Value;
                if (NeedsElevation(action, admin)) { Elevate(app, Rebuild(a), null); return; }
                void Start() => Show(app, new(action, a.WarnSeconds, "Línea de comandos") { Force = a.Force, OpenSpecs = a.OpenSpecs, Done = Exit });
                bool passed = false;
                if (admin && PowerRules.NeedsAdmin(action)) PowerLockStore.Default.Update(d => passed = PowerLockRules.TakePass(d, action, DateTime.UtcNow));
                if (passed) Start(); else Ask(app, Start);
                return;
            }
            case PowerMode.Cancel:
                Ask(app, () =>
                {
                    var cancelled = PowerScheduleService.Disable(p => p.When != PowerWhen.Conditions);
                    PowerFlow.CancelAllWarnings().Wait();
                    PowerScheduleService.DeleteTasks(cancelled);
                    Log.Info("Energía: cancelado desde la línea de comandos.");
                    Exit(0);
                });
                return;
            case PowerMode.AllowForget:
                Exit(admin ? 0 : 1); return; // solo confirma el permiso; la quita quien lo pidió
            case PowerMode.CleanBoot:
                Exit(admin && BootConfigService.Cleanup() ? 0 : 1); return;
            case PowerMode.ClearPermanent:
                Exit(admin && BootConfigService.ClearPermanent() ? 0 : 1); return;
            case PowerMode.DeleteTask:
            {
                var name = TaskSchedulerHelper.PlanTask(a.Id);
                Exit(admin && (TaskSchedulerHelper.Delete(name) || !TaskSchedulerHelper.Exists(name)) ? 0 : 1); return;
            }
            case PowerMode.CreateTask:
            {
                var p = a.Plan!;
                // Con la clave de otra cuenta la tarea no serviría: correría sin permisos y sin encontrar el plan.
                if (PowerScheduleService.OtherAccount()) { Exit(PowerScheduleService.OtherAccountCode); return; }
                // La hora del plan ya se validó; acá solo lo que termina dentro de la tarea elevada.
                bool ok = admin && PowerRules.NeedsAdmin(p.Action) && p.When != PowerWhen.Conditions && PowerRules.Validate(p, DateTime.Now) is null
                    && TaskSchedulerHelper.CreateFromXml(TaskSchedulerHelper.PlanTask(p.Id),
                        PowerRules.TaskXml(p, Environment.ProcessPath!, a.User, true, DateTime.Now));
                Exit(ok ? 0 : 1); return;
            }
            case PowerMode.Uninstall:
                // El desinstalador corre como administrador; sin serlo, esta orden sería una forma de saltearse la contraseña.
                if (!admin && PowerLock.Protected) { Exit(LockedCode); return; }
                Uninstall();
                Exit(0); return;
            default:
                Log.Warn("Energía: argumentos no válidos.");
                Exit(1); return;
        }
    }

    private static bool NeedsElevation(PowerAction action, bool admin)
        => PowerRules.NeedsAdmin(action) && !admin && !PowerActionService.TestMode;

    private static string[] Rebuild(PowerArgs a)
    {
        var args = new List<string> { "--energia-ahora", PowerRules.Word(a.Action!.Value), "--aviso", a.WarnSeconds.ToString() };
        if (a.Force) args.Add("--forzar");
        if (a.OpenSpecs) args.Add("--abrir-specs");
        return args.ToArray();
    }

    private static void Elevate(Application app, string[] args, Action? cancelled)
    {
        bool ok = PowerActionService.RunElevated(args, wait: false) is not null;
        if (!ok) cancelled?.Invoke();
        app.Shutdown(ok ? 0 : 1);
    }

    private static void Show(Application app, PowerRequest request)
    {
        ThemeService.Apply(AppSettings.Current.Theme, AppSettings.Current.Accent);
        PowerFlow.Start(request);
    }

    /// <summary>Lo llama el desinstalador: borra tareas, entrada de arranque y RunOnce.</summary>
    private static void Uninstall()
    {
        TaskSchedulerHelper.Run("/Query /FO CSV /NH", out var list);
        var names = Regex.Matches(list, TaskSchedulerHelper.Prefix + "[0-9a-fA-F]{8}").Select(m => m.Value).Distinct();
        foreach (var name in names) TaskSchedulerHelper.Delete(name);
        // Si se conservan las preferencias, que al reinstalar no figuren planes sin su tarea.
        PowerScheduleService.Disable(_ => true);
        // En modo seguro la entrada está en uso: se deja la tarea de limpieza, que solo usa programas de Windows.
        if (BootConfigService.Cleanup()) TaskSchedulerHelper.Delete(TaskSchedulerHelper.CleanupTask);
        Log.Info("Energía: limpieza de desinstalación terminada.");
    }
}
