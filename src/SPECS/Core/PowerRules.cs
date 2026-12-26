using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Specs.Core;

public enum PowerAction { Shutdown, FullShutdown, Restart, Sleep, Hibernate, LogOff, Lock, ScreenOff, SafeMode, SafeModeNetwork, Recovery, Firmware }
public enum PowerWhen { Countdown, At, Weekly, Conditions }
public enum PowerConditionKind { Idle, CpuLow, NetLow, ProcessExit, BatteryLow, CpuTempHigh }

public sealed class PowerCondition
{
    public PowerConditionKind Kind { get; set; }
    /// <summary>Umbral, en la misma unidad que las muestras. No se usa en Idle ni ProcessExit.</summary>
    public double Value { get; set; }
    /// <summary>Tiempo que se tiene que sostener. No se usa en ProcessExit.</summary>
    public int Minutes { get; set; }
    public string Process { get; set; } = "";
}

public sealed class PowerPlan
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public PowerAction Action { get; set; }
    public PowerWhen When { get; set; }
    /// <summary>Hora local de la acción (At y Countdown).</summary>
    public DateTime At { get; set; }
    public TimeSpan Time { get; set; }
    public List<DayOfWeek> Days { get; set; } = new();
    public List<PowerCondition> Conditions { get; set; } = new();
    public bool MatchAll { get; set; }
    public int WarnSeconds { get; set; } = 60;
    public bool Force { get; set; }
    public bool WakeToRun { get; set; }
    /// <summary>Modo seguro: abrir SPECS al entrar.</summary>
    public bool OpenSpecs { get; set; }
    public string RunBefore { get; set; } = "";
    public bool Enabled { get; set; }
    public bool TaskRegistered { get; set; }
    public DateTime? LastRun { get; set; }
    public string LastResult { get; set; } = "";
}

/// <summary>Reglas del apagado programado. Lógica pura: no toca el sistema ni el disco.</summary>
public static class PowerRules
{
    private static readonly TimeSpan MaxDelay = TimeSpan.FromMinutes(5);
    private static readonly string[] Words = { "apagar", "apagar-completo", "reiniciar", "suspender", "hibernar", "cerrar-sesion",
        "bloquear", "apagar-pantalla", "modo-seguro", "modo-seguro-red", "recuperacion", "bios" };

    /// <summary>Próxima hora de la acción; null si ya pasó o no aplica.</summary>
    public static DateTime? NextRun(PowerPlan p, DateTime now) => p.When switch
    {
        PowerWhen.At or PowerWhen.Countdown => p.At > now ? p.At : null,
        PowerWhen.Weekly => Enumerable.Range(0, 8).Select(i => now.Date.AddDays(i) + p.Time)
            .Where(d => d > now && p.Days.Contains(d.DayOfWeek) && !Done(p, d, now)).Select(d => (DateTime?)d).FirstOrDefault(),
        _ => null,
    };

    /// <summary>
    /// LastRun posterior al inicio del aviso: esa vuelta del semanal ya se hizo, se canceló, se pospuso o el plan se creó
    /// después. Un LastRun muy en el futuro es de un reloj mal puesto y no cuenta.
    /// </summary>
    private static bool Done(PowerPlan p, DateTime action, DateTime now)
        => p.LastRun is { } last && last >= action.AddSeconds(-p.WarnSeconds - 60) && last <= now.AddDays(1);

    /// <summary>Cuándo hay que abrir el aviso (puede haber pasado si falta menos que el aviso).</summary>
    public static DateTime? LaunchTime(PowerPlan p, DateTime now) => NextRun(p, now)?.AddSeconds(-p.WarnSeconds);

    /// <summary>Lanzado más de 5 minutos tarde: no se ejecuta.</summary>
    public static bool IsLate(PowerPlan p, DateTime now)
    {
        var warn = TimeSpan.FromSeconds(p.WarnSeconds);
        if (p.When is PowerWhen.At or PowerWhen.Countdown) return now - (p.At - warn) > MaxDelay;
        if (p.When != PowerWhen.Weekly) return false;
        // Último lanzamiento que correspondía; el minuto de margen tolera que la tarea arranque apenas antes.
        for (int i = 1; i >= -7; i--)
        {
            var action = now.Date.AddDays(i) + p.Time;
            var launch = action - warn;
            if (p.Days.Contains(action.DayOfWeek) && launch <= now.AddMinutes(1)) return now - launch > MaxDelay;
        }
        return true;
    }

    /// <summary>«Posponer»: un plan nuevo de una sola vez; el aviso vuelve a los minutos pedidos.</summary>
    public static PowerPlan Postponed(PowerAction action, int minutes, int warnSeconds, bool force, string runBefore, bool openSpecs, bool wake, DateTime now)
    {
        int warn = Math.Clamp(warnSeconds, 10, 3600);
        return new()
        {
            Action = action, When = PowerWhen.At, At = now.AddMinutes(minutes).AddSeconds(warn), WarnSeconds = warn,
            Force = force, RunBefore = runBefore, OpenSpecs = openSpecs, WakeToRun = wake, Enabled = true,
        };
    }

    /// <summary>
    /// Hora de la acción de un aviso que ya tendría que estar abierto: desde que empieza el aviso hasta 5 minutos
    /// después de la acción. Sirve para retomar el que quedó abierto al salir de SPECS.
    /// </summary>
    public static DateTime? DueRun(PowerPlan p, DateTime now)
    {
        var warn = TimeSpan.FromSeconds(p.WarnSeconds);
        bool Due(DateTime action) => action - warn <= now && now <= action + MaxDelay;
        if (p.When is PowerWhen.At or PowerWhen.Countdown) return Due(p.At) ? p.At : null;
        if (p.When != PowerWhen.Weekly) return null;
        for (int i = -1; i <= 1; i++)
        {
            var action = now.Date.AddDays(i) + p.Time;
            if (p.Days.Contains(action.DayOfWeek) && Due(action) && !Done(p, action, now)) return action;
        }
        return null;
    }

    /// <summary>Ruta de red o de dispositivo (\\servidor, \\?\, \\.\).</summary>
    public static bool IsRemotePath(string path) => path.TrimStart() is { Length: > 1 } s && s[0] is '\\' or '/' && s[1] is '\\' or '/';

    /// <summary>Con la hibernación desactivada «/hybrid» falla: el mismo comando sin él, o null si no lo tenía.</summary>
    public static string? WithoutHybrid(string args) => args.Contains(" /hybrid") ? args.Replace(" /hybrid", "") : null;

    /// <summary>Comando de shutdown.exe, o null si la acción se hace de otra forma. Siempre /t 0: un /t mayor fuerza el cierre.</summary>
    public static (string File, string Args)? Command(PowerAction a, bool force)
    {
        string? args = a switch
        {
            PowerAction.Shutdown => "/s /hybrid /t 0",
            PowerAction.FullShutdown => "/s /t 0",
            PowerAction.Restart or PowerAction.SafeMode or PowerAction.SafeModeNetwork => "/r /t 0",
            PowerAction.LogOff => "/l",
            PowerAction.Recovery => "/r /o /t 0",
            PowerAction.Firmware => "/r /fw /t 0",
            _ => null,
        };
        return args is null ? null : (Path.Combine(Environment.SystemDirectory, "shutdown.exe"), force ? args + " /f" : args);
    }

    public static bool NeedsAdmin(PowerAction a) => a is PowerAction.SafeMode or PowerAction.SafeModeNetwork or PowerAction.Firmware;

    /// <summary>Palabra de la acción en la línea de comandos.</summary>
    public static string Word(PowerAction a) => Words[(int)a];

    public static bool TryParseAction(string word, out PowerAction a)
    {
        int i = Array.FindIndex(Words, w => string.Equals(w, word, StringComparison.OrdinalIgnoreCase));
        a = (PowerAction)Math.Max(i, 0);
        return i >= 0;
    }

    private static bool ValidId(string? id) => id is not null && Regex.IsMatch(id, @"^[0-9a-fA-F]{8}\z");

    /// <summary>Mensaje en español (se traduce con L.T) o null si el plan es válido.</summary>
    public static string? Validate(PowerPlan p, DateTime now)
    {
        if (CheckShape(p) is { } broken) return broken;
        if (p.RunBefore is { } run && IsRemotePath(run)) return "No se puede abrir un programa de una ruta de red o de dispositivo.";
        if (p.When == PowerWhen.Conditions && NeedsAdmin(p.Action))
            return "Las acciones que necesitan administrador (modo seguro y BIOS/UEFI) solo se pueden programar con hora.";
        if (p.When is PowerWhen.At or PowerWhen.Countdown)
        {
            if (NextRun(p, now) is null) return "La fecha y hora elegidas ya pasaron.";
            if (LaunchTime(p, now) <= now) return "Falta menos que el tiempo de aviso: elegí una hora más tarde.";
        }
        return null;
    }

    /// <summary>Que el plan esté bien armado, sin mirar el reloj: es lo que se exige a lo que se lee del disco.</summary>
    public static string? CheckShape(PowerPlan p)
    {
        if (!ValidId(p.Id) || !Enum.IsDefined(p.Action) || !Enum.IsDefined(p.When)) return "La programación está dañada.";
        if (p.WarnSeconds is < 10 or > 3600) return "El aviso tiene que ser de entre 10 segundos y 60 minutos.";
        if (p.RunBefore is { } run && run.Any(c => c < ' ' || "\"<>|*?".Contains(c))) return "La ruta del programa tiene caracteres que no se permiten.";
        switch (p.When)
        {
            case PowerWhen.At or PowerWhen.Countdown:
                if (p.At.Year is < 2000 or > 9000) return "La programación está dañada.";
                break;
            case PowerWhen.Weekly:
                if (p.Days is not { Count: > 0 }) return "Elegí al menos un día.";
                if (!p.Days.All(d => Enum.IsDefined(d))) return "La programación está dañada.";
                if (p.Time < TimeSpan.Zero || p.Time >= TimeSpan.FromDays(1)) return "La hora no es válida.";
                break;
            default:
                if (p.Conditions is not { Count: > 0 }) return "Elegí al menos una condición.";
                return p.Conditions.Select(Validate).FirstOrDefault(m => m is not null);
        }
        return null;
    }

    private static string? Validate(PowerCondition c)
    {
        if (!Enum.IsDefined(c.Kind)) return "La programación está dañada.";
        if (c.Kind == PowerConditionKind.ProcessExit)
            return string.IsNullOrWhiteSpace(c.Process) ? "Elegí el programa que hay que esperar." : null;
        if (c.Minutes is < 1 or > 1440) return "Los minutos tienen que estar entre 1 y 1440.";
        var (min, max) = c.Kind switch
        {
            PowerConditionKind.CpuLow => (1d, 100d),
            PowerConditionKind.NetLow => (1d, 10_000_000d),
            PowerConditionKind.BatteryLow => (1d, 99d),
            PowerConditionKind.CpuTempHigh => (40d, 110d),
            PowerConditionKind.Idle => (double.MinValue, double.MaxValue),
            _ => (1d, 0d),
        };
        return c.Value >= min && c.Value <= max ? null : "El valor de la condición está fuera de rango.";
    }

    /// <summary>XML de la tarea de Windows para un plan con hora.</summary>
    /// <exception cref="ArgumentException">Plan sin hora, sin días o con identificador no válido.</exception>
    public static string TaskXml(PowerPlan p, string exe, string user, bool elevated, DateTime now)
    {
        bool weekly = p.When == PowerWhen.Weekly;
        if (!ValidId(p.Id) || p.When == PowerWhen.Conditions || weekly && p.Days is not { Count: > 0 })
            throw new ArgumentException("El plan no admite una tarea de Windows.", nameof(p));

        XNamespace ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";
        XElement E(string name, params object[] content) => new(ns + name, content);
        string Iso(DateTime d) => d.ToString("s", CultureInfo.InvariantCulture);

        var warn = TimeSpan.FromSeconds(p.WarnSeconds);
        XElement trigger;
        if (weekly)
        {
            var launch = now.Date + p.Time - warn;
            int shift = (launch.Date - now.Date).Days; // -1 si el aviso empieza el día anterior
            trigger = E("CalendarTrigger",
                E("StartBoundary", Iso(now.Date + launch.TimeOfDay)),
                E("Enabled", "true"),
                E("ScheduleByWeek",
                    E("DaysOfWeek", p.Days.Select(d => ((int)d + shift + 7) % 7).Distinct().Order().Select(d => E(((DayOfWeek)d).ToString())).ToArray()),
                    E("WeeksInterval", "1")));
        }
        else
        {
            var launch = p.At - warn;
            trigger = E("TimeTrigger",
                E("StartBoundary", Iso(launch)),
                E("EndBoundary", Iso(launch.AddMinutes(10))),
                E("Enabled", "true"));
        }

        var settings = E("Settings",
            E("MultipleInstancesPolicy", "IgnoreNew"),
            E("DisallowStartIfOnBatteries", "false"),
            E("StopIfGoingOnBatteries", "false"),
            E("AllowHardTerminate", "true"),
            E("StartWhenAvailable", "false"),
            E("RunOnlyIfNetworkAvailable", "false"),
            E("IdleSettings", E("StopOnIdleEnd", "false"), E("RestartOnIdle", "false")),
            E("AllowStartOnDemand", elevated ? "false" : "true"),
            E("Enabled", "true"),
            E("Hidden", "false"),
            E("RunOnlyIfIdle", "false"),
            E("WakeToRun", p.WakeToRun ? "true" : "false"),
            E("ExecutionTimeLimit", "PT0S"),
            weekly ? "" : E("DeleteExpiredTaskAfter", "PT1H"),
            E("Priority", "7"));

        var exec = E("Exec",
            E("Command", exe),
            E("Arguments", $"--energia {p.Id}" + (elevated ? $" --accion {Word(p.Action)}" : "")));
        if (Path.GetDirectoryName(exe) is { Length: > 0 } dir) exec.Add(E("WorkingDirectory", dir));

        var task = E("Task", new XAttribute("version", "1.2"),
            E("RegistrationInfo", E("Author", "SPECS OPTIMUS"), E("Description", "Apagado programado de SPECS OPTIMUS.")),
            E("Triggers", trigger),
            E("Principals", E("Principal", new XAttribute("id", "Author"),
                E("UserId", user), E("LogonType", "InteractiveToken"), E("RunLevel", elevated ? "HighestAvailable" : "LeastPrivilege"))),
            settings,
            E("Actions", new XAttribute("Context", "Author"), exec));
        return "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\n" + task;
    }
}

/// <summary>Sigue una condición a lo largo del tiempo; uno por condición.</summary>
public sealed class ConditionTracker
{
    private static readonly TimeSpan MaxGap = TimeSpan.FromSeconds(30);
    private readonly PowerCondition _c;
    private readonly Queue<(DateTime Utc, double Value)> _window = new();
    private DateTime? _start, _last;
    private bool _seenRunning;

    public ConditionTracker(PowerCondition condition) => _c = condition;

    public void Reset()
    {
        _window.Clear();
        _start = _last = null;
        _seenRunning = false;
    }

    /// <summary>Agrega una muestra (null = sin dato) y dice si la condición se cumple.</summary>
    public bool Update(DateTime utc, double? value)
    {
        // Sin dato, hueco (suspensión) o reloj hacia atrás: se empieza de nuevo.
        if (value is not { } v || !double.IsFinite(v)) { Reset(); return false; }
        if (_last is { } last && (utc < last || utc - last > MaxGap)) Reset();
        _last = utc;

        if (_c.Kind == PowerConditionKind.Idle)
        {
            // Lo anterior a empezar a mirar sin huecos no cuenta: al volver de una suspensión incluye el tiempo dormido.
            _start ??= utc;
            return Math.Min(v, (utc - _start.Value).TotalSeconds) >= _c.Minutes * 60;
        }
        if (_c.Kind == PowerConditionKind.ProcessExit)
        {
            if (v > 0) { _seenRunning = true; return false; }
            return _seenRunning;
        }

        _start ??= utc;
        var span = TimeSpan.FromMinutes(_c.Minutes);
        _window.Enqueue((utc, v));
        while (utc - _window.Peek().Utc > span) _window.Dequeue();
        if (utc - _start < span) return false;
        double avg = _window.Average(s => s.Value);
        return _c.Kind == PowerConditionKind.CpuTempHigh ? avg >= _c.Value : avg <= _c.Value;
    }
}
