namespace Specs.Core;

/// <summary>Un proceso en una muestra, con lo que usó desde la muestra anterior.</summary>
public sealed class ProcessUsage
{
    public int Pid { get; init; }
    /// <summary>Nombre del proceso («chrome.exe»).</summary>
    public string Name { get; init; } = "";
    /// <summary>Ruta del ejecutable ("" si Windows no la deja ver).</summary>
    public string Path { get; init; } = "";
    /// <summary>Descripción del ejecutable ("" si no tiene).</summary>
    public string Description { get; init; } = "";
    /// <summary>Porcentaje del procesador completo (0–100).</summary>
    public double Cpu { get; init; }
    public long MemoryBytes { get; init; }
    public double IoBytesPerSec { get; init; }
    public double Gpu { get; init; }
    /// <summary>Uso de cada tipo de motor de la GPU («3D», «VideoDecode»…).</summary>
    public IReadOnlyDictionary<string, double>? GpuEngines { get; init; }
}

/// <summary>Un programa: todos sus procesos juntos.</summary>
public sealed class ProgramUsage
{
    public string Key { get; init; } = "";
    public string Name { get; set; } = "";
    public string Path { get; set; } = "";
    public bool IsWindows { get; init; }
    public int Processes { get; set; }
    public double Cpu { get; set; }
    public long MemoryBytes { get; set; }
    public double IoBytesPerSec { get; set; }
    public double Gpu { get; set; }
    /// <summary>Bytes de red por segundo (sólo si se está midiendo).</summary>
    public double NetBytesPerSec { get; set; }
    public List<int> Pids { get; } = new();
}

/// <summary>Columna por la que se ordena.</summary>
public enum ProgramColumn { Cpu, Memory, Disk, Gpu, Network }

public enum UsageNoticeKind { None, Memory, Cpu, Disk }

/// <summary>Aviso en palabras simples: qué está al límite y qué programa lo explica.</summary>
public readonly record struct UsageNotice(UsageNoticeKind Kind, string Key, string Program)
{
    public static readonly UsageNotice None = new(UsageNoticeKind.None, "", "");
}

public static class ProgramUsageRules
{
    public const string ServicesName = "Servicios de Windows";
    private const string ServicesKey = "*servicios";

    // Procesos del sistema de los que Windows no deja ver la ruta.
    private static readonly HashSet<string> SystemNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "System", "Secure System", "Registry", "Memory Compression", "smss.exe", "csrss.exe", "wininit.exe",
        "services.exe", "LsaIso.exe", "vmmem",
    };

    public static bool IsWindows(string name, string path, string windowsDir)
    {
        if (path.Length == 0) return SystemNames.Contains(name);
        var dir = windowsDir.TrimEnd('\\');
        return dir.Length > 0 && path.StartsWith(dir + "\\", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Junta los procesos por ejecutable; los svchost van todos juntos como «Servicios de Windows».</summary>
    public static List<ProgramUsage> Group(IEnumerable<ProcessUsage> processes, string windowsDir)
    {
        var map = new Dictionary<string, ProgramUsage>(StringComparer.OrdinalIgnoreCase);
        var engines = new Dictionary<ProgramUsage, Dictionary<string, double>>();
        foreach (var p in processes)
        {
            bool services = p.Name.Equals("svchost.exe", StringComparison.OrdinalIgnoreCase);
            string key = services ? ServicesKey : p.Path.Length > 0 ? p.Path : "*" + p.Name;
            if (!map.TryGetValue(key, out var g))
            {
                map[key] = g = new ProgramUsage
                {
                    Key = key.ToLowerInvariant(),
                    Name = services ? ServicesName : DisplayName(p.Name, p.Description),
                    Path = p.Path,
                    IsWindows = services || IsWindows(p.Name, p.Path, windowsDir),
                };
            }
            g.Processes++;
            g.Pids.Add(p.Pid);
            g.Cpu += p.Cpu;
            g.MemoryBytes += p.MemoryBytes;
            g.IoBytesPerSec += p.IoBytesPerSec;
            if (p.GpuEngines is { } use)
            {
                if (!engines.TryGetValue(g, out var sum)) engines[g] = sum = new(StringComparer.OrdinalIgnoreCase);
                foreach (var (type, value) in use) sum[type] = sum.GetValueOrDefault(type) + value;
            }
            else g.Gpu = Math.Max(g.Gpu, p.Gpu);
        }
        // como el Administrador de tareas: se suma por tipo de motor y se toma el más usado
        foreach (var (g, sum) in engines)
            if (sum.Count > 0) g.Gpu = sum.Values.Max();
        foreach (var g in map.Values) { g.Cpu = Math.Min(100, g.Cpu); g.Gpu = Math.Min(100, g.Gpu); }
        return map.Values.ToList();
    }

    public static string DisplayName(string process, string description)
    {
        var d = description.Trim();
        if (d.Length > 0) return d;
        return process.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? process[..^4] : process;
    }

    /// <summary>Instancia del contador «GPU Engine»: «pid_1234_luid_0x…_phys_0_eng_3_engtype_3D».</summary>
    public static bool TryParseGpuInstance(string instance, out int pid, out string engine)
    {
        pid = 0; engine = "";
        if (!instance.StartsWith("pid_", StringComparison.OrdinalIgnoreCase)) return false;
        int end = instance.IndexOf('_', 4);
        int type = instance.LastIndexOf("engtype_", StringComparison.OrdinalIgnoreCase);
        if (end < 0 || type < 0 || !int.TryParse(instance.AsSpan(4, end - 4), out pid)) return false;
        engine = instance[(type + 8)..];
        return engine.Length > 0;
    }

    public static double Value(ProgramUsage p, ProgramColumn column) => column switch
    {
        ProgramColumn.Cpu => p.Cpu,
        ProgramColumn.Memory => p.MemoryBytes,
        ProgramColumn.Disk => p.IoBytesPerSec,
        ProgramColumn.Gpu => p.Gpu,
        _ => p.NetBytesPerSec,
    };

    /// <summary>De mayor a menor por la columna; los empates, por memoria y nombre (para que la lista no baile).</summary>
    public static List<ProgramUsage> Sort(IEnumerable<ProgramUsage> programs, ProgramColumn column) =>
        programs.OrderByDescending(p => Math.Round(Value(p, column), 1))
                .ThenByDescending(p => p.MemoryBytes)
                .ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

    /// <summary>
    /// Cuánto pesa un programa sumando todo: su parte del procesador, de la memoria, de la placa de video y del disco
    /// (su parte de la actividad por lo ocupado que está el disco).
    /// </summary>
    public static double Weight(ProgramUsage p, long totalMemory, double totalIo, double diskBusy)
    {
        double mem = totalMemory > 0 ? p.MemoryBytes * 100.0 / totalMemory : 0;
        double disk = totalIo > MinIoBytes ? p.IoBytesPerSec / totalIo * Math.Clamp(diskBusy, 0, 100) : 0;
        return p.Cpu + mem + disk + p.Gpu;
    }

    public static List<ProgramUsage> Top(IReadOnlyCollection<ProgramUsage> programs, int count, long totalMemory, double diskBusy)
    {
        double io = programs.Sum(p => p.IoBytesPerSec);
        return programs.OrderByDescending(p => Weight(p, totalMemory, io, diskBusy)).ThenByDescending(p => p.MemoryBytes).Take(count).ToList();
    }

    /// <summary>Por debajo de esto, la actividad de disco de un programa no explica nada.</summary>
    public const double MinIoBytes = 1024 * 1024;

    /// <summary>El aviso de esta muestra: el más grave (el que más se pasó de su límite) o ninguno.</summary>
    public static UsageNotice Evaluate(IReadOnlyCollection<ProgramUsage> programs, double cpuPercent, long usedMemory, long totalMemory, double diskBusy)
    {
        var best = UsageNotice.None;
        double severity = -1;
        void Consider(UsageNoticeKind kind, double total, double limit, ProgramUsage? program)
        {
            if (program is null || total < limit) return;
            double s = (total - limit) / (100 - limit);
            if (s > severity) { severity = s; best = new(kind, program.Key, program.Name); }
        }

        if (totalMemory > 0)
        {
            var m = programs.MaxBy(p => p.MemoryBytes);
            Consider(UsageNoticeKind.Memory, usedMemory * 100.0 / totalMemory, 85, m is not null && m.MemoryBytes >= totalMemory * 0.25 ? m : null);
        }
        var c = programs.MaxBy(p => p.Cpu);
        Consider(UsageNoticeKind.Cpu, cpuPercent, 80, c is not null && c.Cpu >= 40 ? c : null);
        double io = programs.Sum(p => p.IoBytesPerSec);
        var d = programs.MaxBy(p => p.IoBytesPerSec);
        Consider(UsageNoticeKind.Disk, diskBusy, 80, d is not null && d.IoBytesPerSec >= MinIoBytes && d.IoBytesPerSec >= io * 0.5 ? d : null);
        return best;
    }
}

/// <summary>El aviso cambia sólo cuando lo nuevo se repite 3 muestras seguidas: así no parpadea.</summary>
public sealed class NoticeHold
{
    public const int Samples = 3;
    private UsageNotice _candidate = UsageNotice.None;
    private int _count;

    public UsageNotice Current { get; private set; } = UsageNotice.None;

    public UsageNotice Push(UsageNotice notice)
    {
        if (notice == _candidate) _count++;
        else { _candidate = notice; _count = 1; }
        if (_count >= Samples) Current = _candidate;
        return Current;
    }

    public void Reset() { _candidate = Current = UsageNotice.None; _count = 0; }
}
