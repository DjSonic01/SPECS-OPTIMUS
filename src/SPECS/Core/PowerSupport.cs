using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Specs.Core;

public enum PowerMode { Invalid, Plan, Now, Cancel, CleanBoot, ClearPermanent, CreateTask, Uninstall, DeleteTask, AllowForget }

/// <summary>Argumentos de los modos de proceso del apagado programado. Todo lo que no se reconoce es Invalid.</summary>
public sealed record PowerArgs(PowerMode Mode)
{
    public string Id { get; init; } = "";
    public PowerAction? Action { get; init; }
    public int WarnSeconds { get; init; } = 60;
    public bool Force { get; init; }
    public bool OpenSpecs { get; init; }
    public string User { get; init; } = "";
    public PowerPlan? Plan { get; init; }

    /// <summary>null si los argumentos no son de energía.</summary>
    public static PowerArgs? Parse(string[] a)
    {
        if (!a.Any(x => x.StartsWith("--energia", StringComparison.OrdinalIgnoreCase) || x.Equals("--desinstalar-energia", StringComparison.OrdinalIgnoreCase)))
            return null;
        var bad = new PowerArgs(PowerMode.Invalid);
        switch (a[0])
        {
            case "--energia-cancelar" when a.Length == 1: return new(PowerMode.Cancel);
            case "--desinstalar-energia" when a.Length == 1: return new(PowerMode.Uninstall);
            case "--energia" when a.Length is 2 or 4 && IsId(a[1]):
                if (a.Length == 2) return new(PowerMode.Plan) { Id = a[1] };
                return a[2] == "--accion" && PowerRules.TryParseAction(a[3], out var x) ? new(PowerMode.Plan) { Id = a[1], Action = x } : bad;
            case "--energia-ahora" when a.Length >= 2 && PowerRules.TryParseAction(a[1], out var now):
                var r = new PowerArgs(PowerMode.Now) { Action = now };
                for (int i = 2; i < a.Length; i++)
                {
                    if (a[i] == "--forzar") r = r with { Force = true };
                    else if (a[i] == "--abrir-specs") r = r with { OpenSpecs = true };
                    else if (a[i] == "--aviso" && i + 1 < a.Length && int.TryParse(a[++i], out var s)) r = r with { WarnSeconds = Math.Clamp(s, 10, 3600) };
                    else return bad;
                }
                return r;
            case "--energia-admin" when a.Length == 2 && a[1] == "limpiar-arranque": return new(PowerMode.CleanBoot);
            case "--energia-admin" when a.Length == 2 && a[1] == "quitar-permanente": return new(PowerMode.ClearPermanent);
            case "--energia-admin" when a.Length == 2 && a[1] == "quitar-clave": return new(PowerMode.AllowForget);
            case "--energia-admin" when a.Length == 3 && a[1] == "borrar-tarea" && IsId(a[2]): return new(PowerMode.DeleteTask) { Id = a[2] };
            case "--energia-admin" when a.Length == 7 && a[1] == "crear-tarea" && IsId(a[2]) && a[3] == "--usuario" && IsUser(a[4]) && a[5] == "--plan":
                var plan = DecodePlan(a[6]);
                return plan?.Id == a[2] ? new(PowerMode.CreateTask) { Id = a[2], User = a[4], Plan = plan } : bad;
        }
        return bad;
    }

    /// <summary>
    /// Para el registro. Lo que no se reconoce no se copia: podría ser una contraseña escrita donde no va.
    /// </summary>
    public static string ForLog(string[] a) => Parse(a) is { Mode: PowerMode.Invalid } ? "(energía: argumentos no válidos)" : string.Join(' ', a);

    public static bool IsId(string s) => Regex.IsMatch(s, @"^[0-9a-fA-F]{8}\z");

    /// <summary>EQUIPO\usuario, sin caracteres que Windows no admite en un nombre de cuenta.</summary>
    public static bool IsUser(string s) => s.Length <= 256 && Regex.IsMatch(s, "^([^\\\\\"/\\[\\]:;|=,+*?<>\\x00-\\x1f]+\\\\)?[^\\\\\"/\\[\\]:;|=,+*?<>\\x00-\\x1f]+\\z");

    public static string EncodePlan(PowerPlan p) => Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(p));

    private static PowerPlan? DecodePlan(string b64)
    {
        try
        {
            var p = JsonSerializer.Deserialize<PowerPlan>(Convert.FromBase64String(b64));
            if (p is null) return null;
            p.Days ??= new(); p.Conditions ??= new(); p.RunBefore ??= "";
            return p;
        }
        catch (Exception ex) { Log.Once("Energía: argumento de programación", ex); return null; }
    }
}

/// <summary>Tarea de un solo uso que borra la entrada de modo seguro en el siguiente arranque, como SYSTEM.</summary>
public static class BootTasks
{
    public static string CleanupXml(string guid, string system32, string taskName)
    {
        if (SafeBoot.ParseGuid(guid) != guid) throw new ArgumentException("Identificador no válido.", nameof(guid));
        XNamespace ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";
        XElement E(string name, params object[] content) => new(ns + name, content);
        XElement Exec(string exe, string args) => E("Exec", E("Command", Path.Combine(system32, exe)), E("Arguments", args));
        var task = E("Task", new XAttribute("version", "1.2"),
            E("RegistrationInfo", E("Author", "SPECS OPTIMUS"), E("Description", "Borra la entrada de arranque del modo seguro.")),
            E("Triggers", E("BootTrigger", E("Enabled", "true"))),
            E("Principals", E("Principal", new XAttribute("id", "Author"), E("UserId", "S-1-5-18"), E("RunLevel", "HighestAvailable"))),
            E("Settings", E("MultipleInstancesPolicy", "IgnoreNew"), E("DisallowStartIfOnBatteries", "false"),
                E("StopIfGoingOnBatteries", "false"), E("Enabled", "true"), E("ExecutionTimeLimit", "PT5M")),
            E("Actions", new XAttribute("Context", "Author"),
                Exec("bcdedit.exe", $"/delete {guid}"),
                Exec("reg.exe", "delete \"HKLM\\SOFTWARE\\SPECS OPTIMUS\" /v SafeBootEntry /f /reg:64"),
                Exec("schtasks.exe", $"/Delete /TN \"{taskName}\" /F")));
        return "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\n" + task;
    }
}

/// <summary>Uso de CPU a partir de los tiempos acumulados del sistema. La primera muestra no tiene dato.</summary>
public sealed class CpuRate
{
    private (ulong Idle, ulong Total)? _last;

    public double? Next(ulong idle, ulong total)
    {
        var last = _last;
        _last = (idle, total);
        if (last is not { } l || total <= l.Total || idle < l.Idle) return null;
        return Math.Clamp(100.0 * (1 - (double)(idle - l.Idle) / (total - l.Total)), 0, 100);
    }
}

/// <summary>KB/s sumando interfaces. Si cambian las interfaces o un contador retrocede, sin dato.</summary>
public sealed class NetRate
{
    private DateTime _utc;
    private IReadOnlyDictionary<string, long>? _last;

    public double? Next(DateTime utc, IReadOnlyDictionary<string, long> bytes)
    {
        var (last, t) = (_last, _utc);
        (_last, _utc) = (bytes, utc);
        double secs = (utc - t).TotalSeconds;
        if (last is null || secs <= 0 || bytes.Count == 0 || bytes.Count != last.Count) return null;
        long sum = 0;
        foreach (var (id, v) in bytes)
        {
            if (!last.TryGetValue(id, out var prev) || v < prev) return null;
            sum += v - prev;
        }
        return sum / 1024.0 / secs;
    }
}

/// <summary>Textos en español de las acciones (se traducen con L.T).</summary>
public static class PowerText
{
    public static string Name(PowerAction a) => a switch
    {
        PowerAction.Shutdown => "Apagar",
        PowerAction.FullShutdown => "Apagar por completo",
        PowerAction.Restart => "Reiniciar",
        PowerAction.Sleep => "Suspender",
        PowerAction.Hibernate => "Hibernar",
        PowerAction.LogOff => "Cerrar sesión",
        PowerAction.Lock => "Bloquear",
        PowerAction.ScreenOff => "Apagar la pantalla",
        PowerAction.SafeMode => "Reiniciar en modo seguro",
        PowerAction.SafeModeNetwork => "Reiniciar en modo seguro con red",
        PowerAction.Recovery => "Reiniciar al menú de recuperación",
        _ => "Reiniciar a la BIOS/UEFI",
    };

    /// <summary>Frase del aviso: qué va a pasar.</summary>
    public static string Warning(PowerAction a) => a switch
    {
        PowerAction.Shutdown or PowerAction.FullShutdown => "El equipo se va a apagar.",
        PowerAction.Restart => "El equipo se va a reiniciar.",
        PowerAction.Sleep => "El equipo se va a suspender.",
        PowerAction.Hibernate => "El equipo va a hibernar.",
        PowerAction.LogOff => "Se va a cerrar la sesión.",
        PowerAction.Lock => "El equipo se va a bloquear.",
        PowerAction.ScreenOff => "La pantalla se va a apagar.",
        PowerAction.SafeMode => "El equipo se va a reiniciar en modo seguro.",
        PowerAction.SafeModeNetwork => "El equipo se va a reiniciar en modo seguro con red.",
        PowerAction.Recovery => "El equipo se va a reiniciar en el menú de recuperación.",
        _ => "El equipo se va a reiniciar en la BIOS/UEFI.",
    };
}
