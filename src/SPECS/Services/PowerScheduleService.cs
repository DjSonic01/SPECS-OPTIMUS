using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Windows.Threading;
using Specs.Core;

namespace Specs.Services;

/// <summary>Planes de la instancia principal: alta, baja, condiciones y los planes sin tarea. Usar desde el hilo de la interfaz.</summary>
public sealed class PowerScheduleService : IDisposable
{
    public static PowerScheduleService Instance { get; } = new();

    private readonly PowerStore _store = PowerStore.Default;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(5) };
    private readonly Dictionary<string, Watch> _watches = new();
    private readonly HashSet<string> _launched = new();
    private PowerData _data = new();
    private DateTime _stamp;
    private bool _sampling;

    /// <summary>Cambiaron los planes, el historial o el estado de una condición.</summary>
    public event Action? Changed;

    private PowerScheduleService()
    {
        _timer.Tick += async (_, _) => await TickAsync();
        PowerFlow.OpenChanged += () => Changed?.Invoke();
    }

    /// <summary>Planes activos.</summary>
    public IReadOnlyList<PowerPlan> Plans => _data.Plans.Where(p => p.Enabled).ToList();
    /// <summary>Lo más nuevo primero, hasta 30.</summary>
    public IReadOnlyList<PowerHistoryEntry> History => _data.History;

    /// <summary>Para cada condición del plan, si ya se cumple.</summary>
    public IReadOnlyList<bool> ConditionsMet(string id) => _watches.TryGetValue(id, out var w) ? w.Met : Array.Empty<bool>();

    public void Start()
    {
        // Tareas elevadas que quedaron de una cancelación sin permiso.
        if (CleanupService.IsAdmin()) Task.Run(DeleteLeftoverTasks);
        Reload();
    }

    /// <summary>Agrega un plan. Con Ok=true, Error puede traer una advertencia para mostrar.</summary>
    public (bool Ok, string Error) Add(PowerPlan plan)
    {
        var result = Register(plan, attended: true);
        if (result.Ok) Reload();
        return result;
    }

    /// <summary>
    /// Deja programado un aviso pospuesto, también desde un proceso corto. Sin tarea de Windows solo sirve si la
    /// instancia principal está abierta para atenderlo.
    /// </summary>
    internal static bool AddPostponed(PowerPlan plan)
    {
        bool main = !PowerProcess.Active;
        if (OtherAccount()) return false; // mejor seguir la cuenta que perderla
        var (ok, error) = Instance.Register(plan, attended: !SafeMode.Active && (main || MainRunning()));
        if (!ok) Log.Warn($"Energía, posponer: {error}");
        else if (main) Instance.Reload();
        return ok;
    }

    private static bool MainRunning()
    {
        try
        {
            if (!Mutex.TryOpenExisting("SPECS-Optimus-Instancia", out var m)) return false;
            m.Dispose();
            return true;
        }
        catch (UnauthorizedAccessException) { return true; } // existe, creado por un proceso elevado
        catch (Exception ex) { Log.Once("Energía: instancia abierta", ex); return false; }
    }

    /// <summary>
    /// Elevado con la cuenta de otro (usuario estándar que puso la clave de un administrador): la tarea correría con el
    /// usuario de la sesión, que lee su propio archivo de planes, donde este no está.
    /// </summary>
    internal static bool OtherAccount()
    {
        using var me = WindowsIdentity.GetCurrent();
        return CleanupService.IsAdmin() && !string.Equals(me.Name, SessionUser(), StringComparison.OrdinalIgnoreCase);
    }

    internal const int OtherAccountCode = 3;
    private const string OtherAccountText = "Para programar el modo seguro o la BIOS/UEFI hay que iniciar sesión en Windows con una cuenta de administrador. Desde esta cuenta podés usarlos con «Ahora mismo».";

    /// <summary>Valida, crea la tarea y guarda. attended: hay quien lo atienda si la tarea no se puede crear.</summary>
    private (bool Ok, string Error) Register(PowerPlan plan, bool attended)
    {
        var now = DateTime.Now;
        if (PowerRules.Validate(plan, now) is { } invalid) return (false, invalid);
        if (!PowerActionService.Supports(plan.Action)) return (false, "Este equipo no admite esa acción.");
        bool admin = CleanupService.IsAdmin(), elevated = PowerRules.NeedsAdmin(plan.Action);
        if (SafeMode.Active && plan.Action is PowerAction.SafeMode or PowerAction.SafeModeNetwork) return (false, "Ya estás en modo seguro.");

        plan.Enabled = true;
        plan.TaskRegistered = false;
        // Si la hora de hoy acaba de pasar, es para la semana que viene: sin tarea de Windows se avisaría en el momento.
        if (PowerRules.DueRun(plan, now) is not null && plan.When == PowerWhen.Weekly) plan.LastRun = now;
        string warning = "";
        if (plan.When != PowerWhen.Conditions)
        {
            var user = SessionUser();
            if (elevated && !admin)
            {
                int? code = PowerActionService.RunElevated(new[] { "--energia-admin", "crear-tarea", plan.Id, "--usuario", user, "--plan", PowerArgs.EncodePlan(plan) });
                if (code == OtherAccountCode) return (false, OtherAccountText);
                if (code != 0) return (false, code is null ? "No se dio el permiso de administrador: no se programó nada." : "No se pudo crear la tarea de Windows.");
                plan.TaskRegistered = true;
            }
            else
            {
                bool other = OtherAccount();
                if (other && elevated) return (false, OtherAccountText);
                plan.TaskRegistered = !other && TaskSchedulerHelper.CreateFromXml(TaskSchedulerHelper.PlanTask(plan.Id),
                    PowerRules.TaskXml(plan, Environment.ProcessPath!, user, elevated, now));
                // Las acciones de administrador solo corren desde su tarea elevada: sin ella no se programa.
                if (!plan.TaskRegistered && (elevated || !attended)) return (false, "No se pudo crear la tarea de Windows.");
                if (!plan.TaskRegistered) warning = "No se pudo crear la tarea de Windows: la programación solo va a funcionar con SPECS OPTIMUS abierto.";
            }
        }
        if (!_store.Update(d => { d.Plans.RemoveAll(p => p.Id == plan.Id); d.Plans.Add(plan); }))
        {
            TaskSchedulerHelper.Delete(TaskSchedulerHelper.PlanTask(plan.Id));
            return (false, "No se pudo guardar la programación.");
        }
        Log.Info($"Energía: plan {plan.Id} {PowerRules.Word(plan.Action)} {plan.When} (tarea: {plan.TaskRegistered}).");
        return (true, warning);
    }

    public void Cancel(string id)
    {
        var cancelled = Disable(p => p.Id == id);
        PowerFlow.Close(id);
        DeleteTasks(cancelled);
        Reload();
    }

    public void CancelAll()
    {
        var cancelled = Disable(_ => true);
        _ = PowerFlow.CancelAllWarnings();
        DeleteTasks(cancelled);
        Reload();
    }

    /// <summary>
    /// Borra la tarea de un plan. Una elevada solo se puede borrar como administrador: si no lo es, se pide permiso.
    /// Sin permiso queda anotada como registrada y se borra cuando SPECS se abra como administrador.
    /// </summary>
    internal static bool DeleteTask(PowerPlan p)
    {
        var name = TaskSchedulerHelper.PlanTask(p.Id);
        bool gone = TaskSchedulerHelper.Delete(name);
        if (!PowerRules.NeedsAdmin(p.Action)) return true;
        if (!gone && !CleanupService.IsAdmin())
            gone = PowerActionService.RunElevated(new[] { "--energia-admin", "borrar-tarea", p.Id }) == 0;
        else if (!gone) gone = !TaskSchedulerHelper.Exists(name);
        if (gone) PowerStore.Default.Update(d => { if (d.Plans.FirstOrDefault(x => x.Id == p.Id) is { } x) x.TaskRegistered = false; });
        return gone;
    }

    private static void DeleteLeftoverTasks()
    {
        if (PowerStore.Default.Load() is not { } data) return;
        foreach (var p in data.Plans.Where(p => !p.Enabled && p.TaskRegistered && PowerRules.NeedsAdmin(p.Action))) DeleteTask(p);
    }

    /// <summary>El usuario de la sesión, que es el de las tareas: un proceso elevado puede correr con otra cuenta.</summary>
    private static string SessionUser()
    {
        string Query(int what)
        {
            if (!WTSQuerySessionInformation(IntPtr.Zero, -1, what, out var p, out _)) return "";
            try { return Marshal.PtrToStringUni(p) ?? ""; }
            finally { WTSFreeMemory(p); }
        }
        try
        {
            string user = Query(5), domain = Query(7); // WTSUserName, WTSDomainName
            var name = domain.Length > 0 ? domain + "\\" + user : user;
            if (user.Length > 0 && PowerArgs.IsUser(name)) return name;
        }
        catch (Exception ex) { Log.Warn($"Energía, usuario de la sesión: {ex.Message}"); }
        using var me = WindowsIdentity.GetCurrent();
        return me.Name;
    }

    /// <summary>
    /// Desactiva planes, sin tocar sus tareas. Va antes de cerrar los avisos, y DeleteTasks después: pedir permiso o
    /// mostrar un mensaje no puede demorar la cancelación.
    /// </summary>
    internal static List<PowerPlan> Disable(Func<PowerPlan, bool> which)
    {
        var cancelled = new List<PowerPlan>();
        PowerStore.Default.Update(d =>
        {
            foreach (var p in d.Plans.Where(p => p.Enabled && which(p)))
            {
                p.Enabled = false;
                p.LastResult = "cancelado";
                d.History.Insert(0, new PowerHistoryEntry { Date = DateTime.Now, Action = p.Action, Origin = Origin(p), Result = "cancelado" });
                cancelled.Add(p);
            }
        });
        return cancelled;
    }

    /// <summary>Borra las tareas de los planes cancelados. Si una elevada no se puede, se avisa: no hace nada al correr.</summary>
    internal static void DeleteTasks(IEnumerable<PowerPlan> cancelled)
    {
        bool left = false;
        // Si se rechaza un permiso, no se vuelve a preguntar por cada tarea.
        foreach (var p in cancelled.Where(p => p.TaskRegistered))
            if (!(left && PowerRules.NeedsAdmin(p.Action)) && !DeleteTask(p)) left = true;
        if (left)
            Msg.Show("La tarea de Windows queda creada porque no se dio el permiso de administrador, pero no va a hacer nada. SPECS OPTIMUS la borra cuando lo abras como administrador.",
                "SPECS OPTIMUS", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information);
    }

    private static string Origin(PowerPlan p) => p.When == PowerWhen.Conditions ? "Condición" : "Programado";

    /// <summary>Botones de «Ahora mismo».</summary>
    public void RunNow(PowerAction action, bool force = false, int seconds = 10, bool openSpecs = false)
    {
        if (PowerRules.NeedsAdmin(action) && !CleanupService.IsAdmin() && !PowerActionService.TestMode)
        {
            var args = new List<string> { "--energia-ahora", PowerRules.Word(action), "--aviso", seconds.ToString() };
            if (force) args.Add("--forzar");
            if (openSpecs) args.Add("--abrir-specs");
            // La contraseña ya se pidió acá: el proceso elevado no la vuelve a pedir.
            PowerLockStore.Default.Update(d => { PowerLockRules.GivePass(d, action, DateTime.UtcNow); return true; });
            if (PowerActionService.RunElevated(args, wait: false) is null)
                PowerLockStore.Default.Update(d => { d.PassUntil = null; return true; });
            return;
        }
        PowerFlow.Start(new(action, seconds, "Ahora mismo") { Force = force, OpenSpecs = openSpecs, Done = _ => Reload() });
    }

    public void TestWarning(PowerAction action, int seconds = 10)
        => PowerFlow.Start(new(action, seconds, "") { Test = true });

    private void Reload()
    {
        // El reloj no se apaga: otro proceso puede agregar un plan (un aviso pospuesto).
        _timer.IsEnabled = !SafeMode.Active;
        var stamp = _store.Stamp;
        if (_store.Load() is not { } data) return; // no se pudo leer: se queda como está y se reintenta
        _stamp = stamp;
        _data = data;
        foreach (var id in _watches.Keys.Where(id => !_data.Plans.Any(p => p.Id == id && p.Enabled)).ToList()) _watches.Remove(id);
        Changed?.Invoke();
    }

    private async Task TickAsync()
    {
        try
        {
            if (_store.Stamp != _stamp) Reload();
            var now = DateTime.Now;
            // Una acción de administrador solo corre desde su tarea elevada; lo demás en el archivo no vale.
            foreach (var p in Plans.Where(p => PowerRules.NeedsAdmin(p.Action) && (!p.TaskRegistered || p.When == PowerWhen.Conditions)))
            {
                Log.Warn($"Energía: el plan {p.Id} pide administrador y no tiene tarea elevada; se desactiva.");
                _store.Record(p.Action, Origin(p), "no se completó", p.Id, x => x.Enabled = false);
                Reload();
            }
            foreach (var p in Plans.Where(p => p.When != PowerWhen.Conditions && !PowerFlow.IsOpen(p.Id)))
            {
                if (p.When != PowerWhen.Weekly && now > p.At.AddMinutes(5))
                {
                    _store.Record(p.Action, "Programado", "tarde", p.Id, x => x.Enabled = false);
                    // Sin pedir permiso: si es elevada y no se es administrador, se borra en el próximo arranque elevado.
                    if (p.TaskRegistered && (!PowerRules.NeedsAdmin(p.Action) || CleanupService.IsAdmin())) DeleteTask(p);
                    Reload();
                }
                else if (!p.TaskRegistered && !PowerRules.NeedsAdmin(p.Action) && PowerRules.DueRun(p, now) is { } run && _launched.Add($"{p.Id} {run:s}"))
                    PowerFlow.Start(new(p.Action, Math.Clamp(p.WarnSeconds, 10, 3600), "Programado")
                    { Force = p.Force, OpenSpecs = p.OpenSpecs, WakeToRun = p.WakeToRun, PlanId = p.Id, RunBefore = p.RunBefore, WatchPlan = true, Done = _ => Reload() });
            }

            var conditional = Plans.Where(p => p.When == PowerWhen.Conditions && p.Conditions.Count > 0 && !PowerRules.NeedsAdmin(p.Action)).ToList();
            if (conditional.Count == 0 || _sampling) return;
            _sampling = true;
            try
            {
                var jobs = conditional.Select(p =>
                {
                    if (!_watches.TryGetValue(p.Id, out var w)) _watches[p.Id] = w = new Watch(p);
                    return (Plan: p, Watch: w);
                }).ToList();
                var utc = DateTime.UtcNow;
                var samples = await Task.Run(() => jobs.Select(j => j.Watch.Sample(utc)).ToList());
                bool changed = false;
                for (int i = 0; i < jobs.Count; i++)
                {
                    var (p, w) = jobs[i];
                    if (!_watches.ContainsKey(p.Id)) continue; // cancelado mientras se medía
                    var met = w.Trackers.Select((t, k) => t.Update(utc, samples[i][k])).ToArray();
                    changed |= !met.SequenceEqual(w.Met);
                    w.Met = met;
                    if (!(p.MatchAll ? met.All(m => m) : met.Any(m => m))) continue;
                    // Se desactiva antes de avisar: si algo falla no vuelve a dispararse solo.
                    if (!_store.Update(d => { if (d.Plans.FirstOrDefault(x => x.Id == p.Id) is { } x) x.Enabled = false; })) continue;
                    _watches.Remove(p.Id);
                    Log.Info($"Energía: se cumplieron las condiciones del plan {p.Id}.");
                    Reload();
                    PowerFlow.Start(new(p.Action, Math.Clamp(p.WarnSeconds, 10, 3600), "Condición")
                    { Force = p.Force, PlanId = p.Id, RunBefore = p.RunBefore, Conditional = true, Done = _ => Reload() });
                }
                if (changed) Changed?.Invoke();
            }
            finally { _sampling = false; }
        }
        catch (Exception ex) { Log.Error("Energía, seguimiento", ex); }
    }

    public void Dispose() => _timer.Stop();

    /// <summary>Seguimiento de un plan con condiciones. Toda lectura que falla es null.</summary>
    private sealed class Watch
    {
        private readonly List<PowerCondition> _conditions;
        private readonly CpuRate _cpu = new();
        private readonly NetRate _net = new();
        public readonly List<ConditionTracker> Trackers;
        public bool[] Met;

        public Watch(PowerPlan p)
        {
            _conditions = p.Conditions;
            Trackers = p.Conditions.Select(c => new ConditionTracker(c)).ToList();
            Met = new bool[p.Conditions.Count];
        }

        public List<double?> Sample(DateTime utc)
        {
            double? cpu = null, net = null;
            bool cpuRead = false, netRead = false;
            return _conditions.Select(c =>
            {
                try
                {
                    switch (c.Kind)
                    {
                        case PowerConditionKind.Idle: return IdleSeconds();
                        case PowerConditionKind.CpuLow:
                            if (!cpuRead) { cpuRead = true; cpu = GetSystemTimes(out var idle, out var kernel, out var user) ? _cpu.Next((ulong)idle, (ulong)(kernel + user)) : null; }
                            return cpu;
                        case PowerConditionKind.NetLow:
                            if (!netRead) { netRead = true; net = _net.Next(utc, NetBytes()); }
                            return net;
                        case PowerConditionKind.ProcessExit: return Running(c.Process);
                        case PowerConditionKind.BatteryLow:
                            // Enchufado (o sin batería) no cuenta.
                            return GetSystemPowerStatus(out var s) && s.AcLine == 0 && s.Flag != 128 && s.Percent <= 100 ? s.Percent : (double?)null;
                        default:
                            var sensors = SensorService.Instance;
                            sensors.Update();
                            var temp = sensors.CpuTemperature();
                            return sensors.CpuTempIsReal ? temp : null;
                    }
                }
                catch (Exception ex) { Log.Once($"Energía: condición {c.Kind}", ex); return (double?)null; }   // sin dato no se cumple
            }).ToList();
        }

        private static double? IdleSeconds()
        {
            var info = new LastInput { Size = (uint)Marshal.SizeOf<LastInput>() };
            return GetLastInputInfo(ref info) ? unchecked((uint)Environment.TickCount - info.Time) / 1000.0 : null;
        }

        private static double Running(string name)
        {
            name = name.Trim();
            if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name[..^4];
            var found = Process.GetProcessesByName(name);
            foreach (var p in found) p.Dispose();
            return found.Length > 0 ? 1 : 0;
        }

        // Atajo: los adaptadores virtuales se reconocen por la descripción; no hay un dato fiable de «físico».
        private static Dictionary<string, long> NetBytes() => NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up
                && n.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                && !new[] { "virtual", "vpn", "tap-", "loopback" }.Any(x => n.Description.Contains(x, StringComparison.OrdinalIgnoreCase)))
            .ToDictionary(n => n.Id, n => { var s = n.GetIPStatistics(); return s.BytesReceived + s.BytesSent; });
    }

    [StructLayout(LayoutKind.Sequential)] private struct LastInput { public uint Size, Time; }
    [StructLayout(LayoutKind.Sequential)] private struct PowerStatus { public byte AcLine, Flag, Percent, Saver; public int Lifetime, FullLifetime; }
    [DllImport("wtsapi32.dll", EntryPoint = "WTSQuerySessionInformationW")] private static extern bool WTSQuerySessionInformation(IntPtr server, int session, int what, out IntPtr buffer, out int bytes);
    [DllImport("wtsapi32.dll")] private static extern void WTSFreeMemory(IntPtr memory);
    [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref LastInput info);
    [DllImport("kernel32.dll")] private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [DllImport("kernel32.dll")] private static extern bool GetSystemPowerStatus(out PowerStatus status);
}
