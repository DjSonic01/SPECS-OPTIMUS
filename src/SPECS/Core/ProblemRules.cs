using System.Globalization;
using System.Xml.Linq;

namespace Specs.Core;

/// <summary>Texto en español (clave de traducción) con sus datos; la pantalla lo traduce con L.F.</summary>
public sealed record Txt(string Key, params object[] Args);

/// <summary>Un evento del registro de Windows, reducido a lo que usan las reglas.</summary>
public sealed class RawEvent
{
    public RawEvent(string provider, int id, int level, DateTime time, params (string Name, string Value)[] data)
    { Provider = provider; Id = id; Level = level; Time = time; Data = data; }

    public string Provider { get; }
    public int Id { get; }
    public int Level { get; }
    public DateTime Time { get; }
    public IReadOnlyList<(string Name, string Value)> Data { get; }

    /// <summary>Dato por nombre y, si el evento no los nombra, por posición.</summary>
    public string Get(string name, int index = -1)
    {
        foreach (var (n, v) in Data) if (n.Equals(name, StringComparison.OrdinalIgnoreCase)) return v.Trim();
        return index >= 0 && index < Data.Count ? Data[index].Value.Trim() : "";
    }
}

public enum ProblemKind
{
    BlueScreen, UnexpectedShutdown, HardwareFatal, HardwareCorrected, DiskBadBlock, DiskFailing, DiskController, DiskRetry,
    FileSystem, DumpFailed, VideoDriver, ServiceCrash, AppCrash, AppHang,
}

public enum ProblemLevel { Info, Warning, Serious }

public sealed record Problem(ProblemKind Kind, ProblemLevel Level, Txt Title, Txt Explanation, IReadOnlyList<Txt> Steps,
                             int Count, DateTime First, DateTime Last, string Detail);

/// <summary>Una consulta al registro de eventos: nombre del registro y filtro XPath.</summary>
public sealed record EventQueryDef(string Log, string XPath);

/// <summary>Reglas de la pestaña «Problemas»: de los eventos de Windows a explicaciones en palabras simples.</summary>
public static class ProblemRules
{
    // ------------------------------------------------------------ consultas

    public static IReadOnlyList<EventQueryDef> Queries(int days)
    {
        long ms = days * 86_400_000L;
        EventQueryDef Q(string log, string provider, int[] ids, bool onlyProblems = false)
        {
            string who = $"Provider[@Name='{provider}']";
            string which = string.Join(" or ", ids.Select(i => $"EventID={i}"));
            string level = onlyProblems ? " and (Level=1 or Level=2 or Level=3)" : "";
            return new(log, $"*[System[{who} and ({which}){level} and TimeCreated[timediff(@SystemTime) <= {ms}]]]");
        }
        return new[]
        {
            Q("System", "Microsoft-Windows-WER-SystemErrorReporting", new[] { 1001 }),
            Q("System", "Microsoft-Windows-Kernel-Power", new[] { 41 }),
            Q("System", "EventLog", new[] { 6008 }),
            Q("System", "Microsoft-Windows-WHEA-Logger", new[] { 1, 17, 18, 19, 46, 47 }),
            Q("System", "disk", new[] { 7, 11, 51, 52, 153 }),
            Q("System", "Ntfs", new[] { 55, 98, 140 }, true),
            Q("System", "Microsoft-Windows-Ntfs", new[] { 55, 98, 140 }, true),
            Q("System", "volmgr", new[] { 161 }),
            Q("System", "Display", new[] { 4101 }),
            Q("System", "Service Control Manager", new[] { 7031, 7034 }),
            Q("Application", "Application Error", new[] { 1000 }),
            Q("Application", "Application Hang", new[] { 1002 }),
        };
    }

    /// <summary>Lee el XML de un evento. Devuelve null si no se entiende.</summary>
    public static RawEvent? ParseXml(string xml)
    {
        try
        {
            var root = XDocument.Parse(xml).Root!;
            XElement? El(XElement? p, string name) => p?.Elements().FirstOrDefault(e => e.Name.LocalName == name);
            var sys = El(root, "System");
            string provider = El(sys, "Provider")?.Attribute("Name")?.Value ?? "";
            if (!int.TryParse(El(sys, "EventID")?.Value, out int id) || provider.Length == 0) return null;
            int.TryParse(El(sys, "Level")?.Value, out int level);
            if (!DateTime.TryParse(El(sys, "TimeCreated")?.Attribute("SystemTime")?.Value, CultureInfo.InvariantCulture,
                                   DateTimeStyles.RoundtripKind, out var time)) return null;
            var holder = El(root, "EventData") ?? El(root, "UserData");
            var data = holder is null ? Array.Empty<(string, string)>()
                : holder.Descendants().Where(e => !e.HasElements)
                        .Select(e => (e.Attribute("Name")?.Value ?? (e.Name.LocalName == "Data" ? "" : e.Name.LocalName), e.Value)).ToArray();
            return new RawEvent(provider, id, level, time.Kind == DateTimeKind.Utc ? time.ToLocalTime() : time, data);
        }
        catch { return null; }
    }

    // ------------------------------------------------------------ armado

    private sealed record Item(ProblemKind Kind, string Key, string Subject, string Extra, RawEvent Event);

    /// <summary>Agrupa los eventos por tipo y por programa, código o disco, y los ordena por gravedad y fecha.</summary>
    public static List<Problem> Build(IEnumerable<RawEvent> events)
    {
        var all = events.OrderBy(e => e.Time).ToList();
        var items = new List<Item>();
        items.AddRange(Crashes(all));
        foreach (var e in all)
        {
            var i = Classify(e);
            if (i is not null) items.Add(i);
        }
        return items.GroupBy(i => (i.Kind, i.Key.ToLowerInvariant()))
                    .Select(g => Make(g.OrderBy(i => i.Event.Time).ToList()))
                    .OrderByDescending(p => p.Level).ThenByDescending(p => p.Last).ToList();
    }

    private static bool Is(RawEvent e, string provider, params int[] ids)
        => e.Provider.Equals(provider, StringComparison.OrdinalIgnoreCase) && ids.Contains(e.Id);

    /// <summary>
    /// Un mismo corte deja varios eventos (1001, Kernel-Power 41 y 6008) al volver a arrancar:
    /// cada pantallazo absorbe un 41 y un 6008 a menos de 10 minutos, y cada 41 sin código, un 6008.
    /// </summary>
    private static IEnumerable<Item> Crashes(List<RawEvent> all)
    {
        var used = new HashSet<RawEvent>();
        var power = all.Where(e => Is(e, "Microsoft-Windows-Kernel-Power", 41)).ToList();
        var dirty = all.Where(e => Is(e, "EventLog", 6008)).ToList();
        RawEvent? Near(List<RawEvent> list, DateTime t)
        {
            var found = list.Where(x => !used.Contains(x) && (x.Time - t).Duration() < TimeSpan.FromMinutes(10))
                            .OrderBy(x => (x.Time - t).Duration()).FirstOrDefault();
            if (found is not null) used.Add(found);
            return found;
        }
        Item Blue(uint code, RawEvent e) => new(ProblemKind.BlueScreen, code.ToString("X"), code.ToString(CultureInfo.InvariantCulture), "", e);

        foreach (var e in all.Where(e => Is(e, "Microsoft-Windows-WER-SystemErrorReporting", 1001)))
        {
            var k = Near(power, e.Time);
            Near(dirty, e.Time);
            uint code = ParseCode(e.Get("param1", 0));
            if (code == 0 && k is not null) code = ParseCode(k.Get("BugcheckCode"));
            yield return Blue(code, e);
        }
        foreach (var e in power.Where(x => !used.Contains(x)).ToList())
        {
            Near(dirty, e.Time);
            uint code = ParseCode(e.Get("BugcheckCode"));
            yield return code != 0 ? Blue(code, e) : new(ProblemKind.UnexpectedShutdown, "", "", "", e);
        }
        foreach (var e in dirty.Where(x => !used.Contains(x)))
            yield return new(ProblemKind.UnexpectedShutdown, "", "", "", e);
    }

    /// <summary>«0x0000009f (0x…, …)» o «159» → 159.</summary>
    public static uint ParseCode(string text)
    {
        var s = (text ?? "").Trim();
        int cut = s.IndexOfAny(new[] { ' ', '(', ',' });
        if (cut > 0) s = s[..cut];
        if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return uint.TryParse(s[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var h) ? h : 0;
        return uint.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var d) ? d : 0;
    }

    private static Item? Classify(RawEvent e)
    {
        if (Is(e, "Microsoft-Windows-WHEA-Logger", 1, 17, 18, 19, 46, 47))
        {
            bool fatal = e.Id == 18 || e.Id is 1 or 46 && e.Level is 1 or 2;
            return new(fatal ? ProblemKind.HardwareFatal : ProblemKind.HardwareCorrected, "", "", "", e);
        }
        if (Is(e, "disk", 7, 11, 51, 52, 153))
        {
            var kind = e.Id switch { 7 => ProblemKind.DiskBadBlock, 52 => ProblemKind.DiskFailing, 153 => ProblemKind.DiskRetry, _ => ProblemKind.DiskController };
            string disk = DiskNumber(e);
            return new(kind, disk, disk, "", e);
        }
        if (Is(e, "Ntfs", 55, 98, 140) || Is(e, "Microsoft-Windows-Ntfs", 55, 98, 140))
        {
            if (e.Level is not (1 or 2 or 3)) return null;
            string vol = Volume(e);
            return new(ProblemKind.FileSystem, vol, vol, e.Id == 55 ? "55" : "", e);
        }
        if (Is(e, "volmgr", 161)) return new(ProblemKind.DumpFailed, "", "", "", e);
        if (Is(e, "Display", 4101))
        {
            string driver = e.Get("param1", 0);
            return new(ProblemKind.VideoDriver, driver, driver, "", e);
        }
        if (Is(e, "Service Control Manager", 7031, 7034))
        {
            string name = e.Get("param1", 0);
            return name.Length == 0 ? null : new(ProblemKind.ServiceCrash, name, name, "", e);
        }
        if (Is(e, "Application Error", 1000))
        {
            string app = e.Get("AppName", 0);
            return app.Length == 0 ? null : new(ProblemKind.AppCrash, app, app, e.Get("ModuleName", 3), e);
        }
        if (Is(e, "Application Hang", 1002))
        {
            string app = e.Get("AppName", 0);
            return app.Length == 0 ? null : new(ProblemKind.AppHang, app, app, "", e);
        }
        return null;
    }

    private static string DiskNumber(RawEvent e)
    {
        foreach (var (_, v) in e.Data)
        {
            int i = v.IndexOf("Harddisk", StringComparison.OrdinalIgnoreCase);
            if (i < 0) continue;
            var digits = new string(v.Skip(i + 8).TakeWhile(char.IsDigit).ToArray());
            if (digits.Length > 0) return digits;
        }
        // el evento 153 trae el número como dato suelto
        var n = e.Get("DiskNumber");
        return n.Length > 0 && n.All(char.IsDigit) ? n : "?";
    }

    private static string Volume(RawEvent e)
    {
        foreach (var (_, v) in e.Data)
        {
            var s = v.Trim();
            if (s.Length >= 2 && s.Length <= 3 && char.IsLetter(s[0]) && s[1] == ':') return s[..2].ToUpperInvariant();
        }
        var named = e.Get("VolumeName");
        if (named.Length == 0) named = e.Get("DriveName");
        return named.Length > 0 ? named : "?";
    }

    private static Problem Make(List<Item> group)
    {
        var last = group[^1];
        var kind = last.Kind;
        int n = group.Count;
        var (title, explanation, steps) = Describe(kind, last.Subject, group.Select(i => i.Extra).LastOrDefault(x => x.Length > 0) ?? "");
        var level = kind switch
        {
            ProblemKind.BlueScreen or ProblemKind.HardwareFatal or ProblemKind.DiskBadBlock or ProblemKind.DiskFailing => ProblemLevel.Serious,
            ProblemKind.FileSystem => group.Any(i => i.Extra == "55") ? ProblemLevel.Serious : ProblemLevel.Warning,
            ProblemKind.UnexpectedShutdown => n >= 5 ? ProblemLevel.Serious : ProblemLevel.Warning,
            ProblemKind.DiskController => ProblemLevel.Warning,
            ProblemKind.DiskRetry or ProblemKind.VideoDriver => n >= 3 ? ProblemLevel.Warning : ProblemLevel.Info,
            ProblemKind.HardwareCorrected => n >= 10 ? ProblemLevel.Warning : ProblemLevel.Info,
            ProblemKind.ServiceCrash or ProblemKind.AppCrash or ProblemKind.AppHang => n >= 5 ? ProblemLevel.Warning : ProblemLevel.Info,
            _ => ProblemLevel.Info,
        };
        var e = last.Event;
        string detail = $"{e.Provider} · ID {e.Id} · {e.Time:yyyy-MM-dd HH:mm:ss}";
        if (kind == ProblemKind.BlueScreen) detail += $"\nBugcheck: 0x{uint.Parse(last.Subject, CultureInfo.InvariantCulture):X8}";
        foreach (var (name, value) in e.Data.Where(d => d.Value.Trim().Length > 0).Take(14))
            detail += "\n" + (name.Length > 0 ? name + ": " : "") + (value.Length > 260 ? value[..260] + "…" : value).Trim();
        return new Problem(kind, level, title, explanation, steps, n, group[0].Event.Time, e.Time, detail);
    }

    // ------------------------------------------------------------ textos

    private const string CauseMemory = "Suele deberse a memoria RAM con fallas, a un overclock inestable o a un controlador que escribe donde no debe.";
    private const string CauseDriver = "Suele deberse a un controlador (el programa que maneja una parte de la PC) viejo, dañado o incompatible.";
    private const string CauseDisk = "Suele deberse a un problema del disco, de su cable o del controlador de almacenamiento.";
    private const string CauseVideo = "Suele deberse al controlador de video o a la placa de video, a veces por temperatura alta u overclock.";
    private const string CauseHardware = "Suele deberse a temperatura alta, un overclock, la fuente de alimentación o una pieza con fallas.";
    private const string CauseSystem = "Suele deberse a archivos de Windows dañados, o a una falla del disco o de la memoria.";
    private const string CausePower = "Suele deberse a un controlador que se lleva mal con la suspensión o el ahorro de energía.";

    private const string StepBackup = "Copiá ya tus archivos importantes a otro disco o a la nube.";
    private const string StepUpdate = "Instalá las actualizaciones pendientes de Windows Update.";
    private const string StepDrivers = "Actualizá los controladores desde la sección Controladores o la página del fabricante de la PC.";
    private const string StepVideo = "Actualizá el controlador de video desde la página del fabricante de la placa.";
    private const string StepRecent = "Si empezó después de instalar algo o conectar un aparato nuevo, probá sacarlo.";
    private const string StepMemory = "Probá la memoria: buscá «Diagnóstico de memoria de Windows» en el menú Inicio.";
    private const string StepOverclock = "Si tenés overclock o el perfil XMP activado, probá unos días sin eso.";
    private const string StepTemps = "Mirá las temperaturas en SPECS y limpiá el polvo si están altas.";
    private const string StepSfc = "En un símbolo del sistema abierto como administrador, ejecutá: sfc /scannow";
    private const string StepChkdsk = "Revisá el disco: clic derecho sobre la unidad → Propiedades → Herramientas → Comprobar.";
    private const string StepSmart = "Mirá la salud del disco en Almacenamiento.";
    private const string StepCable = "Si es un disco de escritorio o externo, revisá o cambiá el cable y probá otro puerto.";
    private const string StepTech = "Si se repite, llevá la PC a un técnico con este detalle copiado.";
    private const string StepPower = "Fijate si fue un corte de luz, un botón mantenido apretado o un enchufe flojo.";
    private const string StepOnce = "Si pasó una sola vez, no hace falta hacer nada.";
    private const string StepProgram = "Actualizá el programa o reinstalalo desde su instalador oficial.";
    private const string StepRestart = "Reiniciá la PC y fijate si vuelve a pasar.";

    private sealed record Bug(string Name, string Cause, string[] Steps);

    private static readonly string[] MemorySteps = { StepMemory, StepOverclock, StepDrivers };
    private static readonly string[] DriverSteps = { StepDrivers, StepUpdate, StepRecent };
    private static readonly string[] DiskSteps = { StepBackup, StepSmart, StepChkdsk };
    private static readonly string[] VideoSteps = { StepVideo, StepTemps, StepOverclock };
    private static readonly string[] HardwareSteps = { StepTemps, StepOverclock, StepTech };
    private static readonly string[] SystemSteps = { StepSfc, StepChkdsk, StepMemory };
    private static readonly string[] PowerSteps = { StepDrivers, StepUpdate, StepRecent };

    private static Bug Mem(string n) => new(n, CauseMemory, MemorySteps);
    private static Bug Drv(string n) => new(n, CauseDriver, DriverSteps);
    private static Bug Dsk(string n) => new(n, CauseDisk, DiskSteps);
    private static Bug Vid(string n) => new(n, CauseVideo, VideoSteps);
    private static Bug Hw(string n) => new(n, CauseHardware, HardwareSteps);
    private static Bug Sys(string n) => new(n, CauseSystem, SystemSteps);
    private static Bug Pow(string n) => new(n, CausePower, PowerSteps);

    private static readonly Dictionary<uint, Bug> Bugs = new()
    {
        [0x0A] = Drv("IRQL_NOT_LESS_OR_EQUAL"), [0x19] = Mem("BAD_POOL_HEADER"), [0x1A] = Mem("MEMORY_MANAGEMENT"),
        [0x1E] = Drv("KMODE_EXCEPTION_NOT_HANDLED"), [0x24] = Dsk("NTFS_FILE_SYSTEM"), [0x3B] = Drv("SYSTEM_SERVICE_EXCEPTION"),
        [0x3D] = Drv("INTERRUPT_EXCEPTION_NOT_HANDLED"), [0x44] = Drv("MULTIPLE_IRP_COMPLETE_REQUESTS"), [0x4E] = Mem("PFN_LIST_CORRUPT"),
        [0x50] = Mem("PAGE_FAULT_IN_NONPAGED_AREA"), [0x51] = Sys("REGISTRY_ERROR"), [0x7A] = Dsk("KERNEL_DATA_INPAGE_ERROR"),
        [0x7B] = Dsk("INACCESSIBLE_BOOT_DEVICE"), [0x7E] = Drv("SYSTEM_THREAD_EXCEPTION_NOT_HANDLED"), [0x7F] = Hw("UNEXPECTED_KERNEL_MODE_TRAP"),
        [0x9C] = Hw("MACHINE_CHECK_EXCEPTION"), [0x9F] = Pow("DRIVER_POWER_STATE_FAILURE"), [0xA0] = Pow("INTERNAL_POWER_ERROR"),
        [0xBE] = Drv("ATTEMPTED_WRITE_TO_READONLY_MEMORY"), [0xC1] = Drv("SPECIAL_POOL_DETECTED_MEMORY_CORRUPTION"), [0xC2] = Drv("BAD_POOL_CALLER"),
        [0xC4] = Drv("DRIVER_VERIFIER_DETECTED_VIOLATION"), [0xC5] = Drv("DRIVER_CORRUPTED_EXPOOL"), [0xD1] = Drv("DRIVER_IRQL_NOT_LESS_OR_EQUAL"),
        [0xEA] = Vid("THREAD_STUCK_IN_DEVICE_DRIVER"), [0xEF] = Sys("CRITICAL_PROCESS_DIED"), [0xF4] = Dsk("CRITICAL_OBJECT_TERMINATION"),
        [0xFC] = Drv("ATTEMPTED_EXECUTE_OF_NOEXECUTE_MEMORY"), [0x101] = Hw("CLOCK_WATCHDOG_TIMEOUT"), [0x109] = Mem("CRITICAL_STRUCTURE_CORRUPTION"),
        [0x113] = Vid("VIDEO_DXGKRNL_FATAL_ERROR"), [0x116] = Vid("VIDEO_TDR_FAILURE"), [0x117] = Vid("VIDEO_TDR_TIMEOUT_DETECTED"),
        [0x119] = Vid("VIDEO_SCHEDULER_INTERNAL_ERROR"), [0x124] = Hw("WHEA_UNCORRECTABLE_ERROR"), [0x133] = Drv("DPC_WATCHDOG_VIOLATION"),
        [0x139] = Drv("KERNEL_SECURITY_CHECK_FAILURE"), [0x13A] = Drv("KERNEL_MODE_HEAP_CORRUPTION"), [0x144] = Drv("BUGCODE_USB3_DRIVER"),
        [0x154] = Dsk("UNEXPECTED_STORE_EXCEPTION"), [0x15F] = Pow("CONNECTED_STANDBY_WATCHDOG_TIMEOUT"), [0x1CA] = Hw("SYNTHETIC_WATCHDOG_TIMEOUT"),
    };

    /// <summary>Cantidad de códigos de pantallazo con nombre.</summary>
    public static int KnownCodes => Bugs.Count;

    private static (Txt Title, Txt Explanation, IReadOnlyList<Txt> Steps) Describe(ProblemKind kind, string subject, string extra)
    {
        (Txt, Txt, IReadOnlyList<Txt>) R(Txt title, Txt explanation, params string[] steps)
            => (title, explanation, steps.Select(s => new Txt(s)).ToList());

        switch (kind)
        {
            case ProblemKind.BlueScreen:
                uint code = uint.Parse(subject, CultureInfo.InvariantCulture);
                if (Bugs.TryGetValue(code, out var b))
                    return R(new("Pantallazo azul: {0}", $"{b.Name} (0x{code:X})"), new(b.Cause), b.Steps);
                return R(code == 0 ? new("Pantallazo azul") : new("Pantallazo azul: código poco frecuente (0x{0})", code.ToString("X")),
                         new("Windows se detuvo para protegerse. Suele deberse a un controlador o a una pieza con fallas."), StepUpdate, StepDrivers, StepTech);
            case ProblemKind.UnexpectedShutdown:
                return R(new("La PC se apagó sin avisar"),
                         new("Windows no llegó a cerrarse bien. Suele deberse a un corte de luz, a un apagado forzado, a la fuente, a la batería o a temperatura alta."),
                         StepPower, StepTemps, StepTech);
            case ProblemKind.HardwareFatal:
                return R(new("Windows registró una falla grave de hardware"),
                         new("El propio equipo avisó de un error que no pudo corregir. Suele deberse a temperatura alta, un overclock, la fuente o una pieza con fallas."),
                         StepTemps, StepOverclock, StepTech);
            case ProblemKind.HardwareCorrected:
                return R(new("El equipo corrigió errores de hardware"),
                         new("Se corrigieron solos y no se perdió nada. Unos pocos son normales; si son muchos, suele deberse a un overclock, a un controlador o a una placa mal apoyada."),
                         StepUpdate, StepDrivers, StepOverclock);
            case ProblemKind.DiskBadBlock:
                return R(new("El disco {0} tiene zonas que no se pueden leer", subject),
                         new("Windows no pudo leer una parte del disco. Suele ser señal de desgaste: conviene cuidar los datos cuanto antes."),
                         StepBackup, StepSmart, StepTech);
            case ProblemKind.DiskFailing:
                return R(new("El disco {0} avisa que puede fallar", subject),
                         new("El disco informó que prevé una falla. No siempre ocurre pronto, pero hay que tomarlo en serio."),
                         StepBackup, StepSmart, StepTech);
            case ProblemKind.DiskController:
                return R(new("Errores de comunicación con el disco {0}", subject), new(CauseDisk), StepBackup, StepCable, StepSmart);
            case ProblemKind.DiskRetry:
                return R(new("El disco {0} tardó y Windows tuvo que reintentar", subject),
                         new("Alguna vez suelta es normal, sobre todo al salir de la suspensión. Si es seguido, suele deberse al disco o a su cable."),
                         StepSmart, StepCable, StepBackup);
            case ProblemKind.FileSystem:
                return R(new("Errores en los archivos de la unidad {0}", subject),
                         new("Windows encontró fallas en la organización de la unidad. Suele deberse a apagados bruscos, a sacar un disco sin expulsarlo o a un disco con problemas."),
                         StepBackup, StepChkdsk, StepSmart);
            case ProblemKind.DumpFailed:
                return R(new("No se pudo guardar el informe de un pantallazo"),
                         new("Windows no logró escribir el archivo con los datos de la falla. Suele deberse a poco espacio libre o a la memoria virtual desactivada."),
                         "Dejá libres varios GB en la unidad de Windows.", "Dejá el archivo de paginación (memoria virtual) en automático.");
            case ProblemKind.VideoDriver:
                return R(new("El controlador de video dejó de responder"),
                         new("La pantalla se pudo haber puesto negra un momento y Windows lo reinició. " + CauseVideo), StepVideo, StepTemps, StepOverclock);
            case ProblemKind.ServiceCrash:
                return R(new("El servicio «{0}» se cerró solo", subject),
                         new("Un servicio es un programa que trabaja de fondo. Suele volver a arrancar solo; si se repite, suele deberse al programa que lo instaló."),
                         StepOnce, StepUpdate, StepProgram);
            case ProblemKind.AppCrash:
                return R(new("«{0}» se cerró de golpe", subject),
                         extra.Length > 0
                             ? new("El programa falló dentro de «{0}». Suele deberse al propio programa, a un complemento o a archivos dañados.", extra)
                             : new("Suele deberse al propio programa, a un complemento o a archivos dañados."),
                         StepOnce, StepProgram, StepUpdate);
            default:
                return R(new("«{0}» dejó de responder", subject),
                         new("El programa se quedó colgado. Suele deberse al propio programa, a un disco lento o a poca memoria libre."),
                         StepOnce, StepRestart, StepProgram);
        }
    }
}
