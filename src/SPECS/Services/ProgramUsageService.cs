using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Specs.Core;

namespace Specs.Services;

/// <summary>Lo que se ve en una muestra de programas.</summary>
public sealed class ProgramSample
{
    public List<ProgramUsage> Programs { get; init; } = new();
    public double CpuPercent { get; init; }
    public long UsedMemory { get; init; }
    public long TotalMemory { get; init; }
    /// <summary>Qué tan ocupado está el disco (0–100), o 0 si no se puede leer.</summary>
    public double DiskBusy { get; init; }
    public bool HasGpu { get; init; }
}

/// <summary>
/// Consumo por programa. Una sola llamada a NtQuerySystemInformation trae todos los procesos con sus tiempos, memoria y
/// bytes de E/S, sin abrir ninguno; sólo se abre cada proceso nuevo una vez, para saber la ruta de su ejecutable.
/// Los porcentajes son lo usado desde la muestra anterior de este mismo objeto.
/// </summary>
public sealed class ProgramUsageService : IDisposable
{
    private const int SystemProcessInformation = 5;
    private const int StatusInfoLengthMismatch = unchecked((int)0xC0000004);
    private const uint ProcessQueryLimitedInformation = 0x1000;

    [DllImport("ntdll.dll")] private static extern int NtQuerySystemInformation(int cls, IntPtr buffer, int length, out int needed);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder name, ref int size);

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public int Length, Load;
        public ulong TotalPhys, AvailPhys, TotalPage, AvailPage, TotalVirtual, AvailVirtual, AvailExtended;
    }
    [DllImport("kernel32.dll")] private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx status);

    // Desplazamientos de SYSTEM_PROCESS_INFORMATION en 64 bits.
    private const int PrivateWorkingSet = 8, CreateTime = 32, UserTime = 40, KernelTime = 48, ImageNameLength = 56,
        ImageNameBuffer = 64, ProcessId = 80, WorkingSet = 144, ReadBytes = 232, WriteBytes = 240;

    private readonly record struct Previous(long Created, long Time, long Io);
    private Dictionary<int, Previous> _previous = new();
    private long _previousAt;   // Stopwatch
    private long _previousClock;   // FILETIME, para saber qué procesos nacieron después
    private IntPtr _buffer;
    private int _size = 512 * 1024;

    // Ruta por (pid, creación) y descripción por ruta: se averiguan una sola vez.
    private static readonly Dictionary<(int Pid, long Created), string> Paths = new();
    private static readonly Dictionary<string, string> Descriptions = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object CacheGate = new();

    private readonly bool _withDisk, _withGpu;
    private PerformanceCounter? _disk;
    private bool _diskBroken, _gpuBroken;
    private Dictionary<string, CounterSample> _gpuPrevious = new();
    private bool _failedLogged;

    public ProgramUsageService(bool withDisk = true, bool withGpu = false) { _withDisk = withDisk; _withGpu = withGpu; }

    /// <summary>Toma una muestra. La primera no tiene con qué comparar: sale con los usos en cero.</summary>
    public ProgramSample? Sample()
    {
        lock (this)
        {
            try { return Read(); }
            catch (Exception ex)
            {
                if (!_failedLogged) Log.Warn($"Consumo por programa: {ex.Message}");
                _failedLogged = true;
                return null;
            }
        }
    }

    private ProgramSample? Read()
    {
        if (!Query()) return null;
        long now = Stopwatch.GetTimestamp();
        double seconds = _previousAt == 0 ? 0 : Stopwatch.GetElapsedTime(_previousAt, now).TotalSeconds;
        // tiempo de procesador disponible en el intervalo, en unidades de 100 ns
        double capacity = seconds * TimeSpan.TicksPerSecond * Environment.ProcessorCount;

        var (gpu, hasGpu) = _withGpu ? ReadGpu() : (null, false);
        var current = new Dictionary<int, Previous>(_previous.Count + 16);
        var processes = new List<ProcessUsage>(256);
        double idle = 0;
        var seen = new HashSet<(int, long)>();

        for (IntPtr p = _buffer; ; )
        {
            int next = Marshal.ReadInt32(p);
            int pid = (int)Marshal.ReadInt64(p, ProcessId);
            long created = Marshal.ReadInt64(p, CreateTime);
            long time = Marshal.ReadInt64(p, UserTime) + Marshal.ReadInt64(p, KernelTime);
            long io = Marshal.ReadInt64(p, ReadBytes) + Marshal.ReadInt64(p, WriteBytes);
            current[pid] = new Previous(created, time, io);
            // un proceso que nació después de la muestra anterior gastó todo lo suyo en este intervalo
            bool born = created > _previousClock;
            bool known = _previous.TryGetValue(pid, out var before) && before.Created == created;
            double dt = seconds <= 0 ? 0 : known ? time - before.Time : born ? time : 0;
            double dio = seconds <= 0 ? 0 : known ? io - before.Io : born ? io : 0;

            if (pid == 0) idle = dt;
            else
            {
                int length = Marshal.ReadInt16(p, ImageNameLength) / 2;
                var text = Marshal.ReadIntPtr(p, ImageNameBuffer);
                string name = length > 0 && text != IntPtr.Zero ? Marshal.PtrToStringUni(text, length) : "System";
                long memory = Marshal.ReadInt64(p, PrivateWorkingSet);
                if (memory <= 0) memory = Marshal.ReadInt64(p, WorkingSet);
                seen.Add((pid, created));
                string path = PathOf(pid, created);
                Dictionary<string, double>? engines = null;
                gpu?.TryGetValue(pid, out engines);
                processes.Add(new ProcessUsage
                {
                    Pid = pid,
                    Name = name,
                    Path = path,
                    Description = path.Length > 0 ? DescriptionOf(path) : "",
                    Cpu = capacity > 0 ? Math.Clamp(dt / capacity * 100, 0, 100) : 0,
                    MemoryBytes = memory,
                    IoBytesPerSec = seconds > 0 ? Math.Max(0, dio / seconds) : 0,
                    GpuEngines = engines,
                });
            }
            if (next == 0) break;
            p += next;
        }

        lock (CacheGate)
            if (Paths.Count > seen.Count + 200)
                foreach (var gone in Paths.Keys.Where(k => !seen.Contains(k)).ToList()) Paths.Remove(gone);

        _previous = current;
        _previousAt = now;
        _previousClock = DateTime.UtcNow.ToFileTimeUtc();

        var memoryStatus = new MemoryStatusEx { Length = Marshal.SizeOf<MemoryStatusEx>() };
        GlobalMemoryStatusEx(ref memoryStatus);
        return new ProgramSample
        {
            Programs = ProgramUsageRules.Group(processes, Environment.GetFolderPath(Environment.SpecialFolder.Windows)),
            CpuPercent = capacity > 0 ? Math.Clamp(100 - idle / capacity * 100, 0, 100) : 0,
            UsedMemory = (long)(memoryStatus.TotalPhys - memoryStatus.AvailPhys),
            TotalMemory = (long)memoryStatus.TotalPhys,
            DiskBusy = _withDisk ? ReadDiskBusy() : 0,
            HasGpu = hasGpu,
        };
    }

    private bool Query()
    {
        for (int attempt = 0; attempt < 4; attempt++)
        {
            if (_buffer == IntPtr.Zero) _buffer = Marshal.AllocHGlobal(_size);
            int status = NtQuerySystemInformation(SystemProcessInformation, _buffer, _size, out int needed);
            if (status >= 0) return true;
            if (status != StatusInfoLengthMismatch) throw new InvalidOperationException($"NtQuerySystemInformation 0x{status:X8}");
            Marshal.FreeHGlobal(_buffer);
            _buffer = IntPtr.Zero;
            _size = Math.Max(needed + 64 * 1024, _size * 2);
        }
        return false;
    }

    private static string PathOf(int pid, long created)
    {
        lock (CacheGate)
            if (Paths.TryGetValue((pid, created), out var cached)) return cached;
        string path = "";
        var h = OpenProcess(ProcessQueryLimitedInformation, false, pid);
        if (h != IntPtr.Zero)
        {
            try
            {
                var sb = new StringBuilder(1024);
                int size = sb.Capacity;
                if (QueryFullProcessImageName(h, 0, sb, ref size)) path = sb.ToString();
            }
            finally { CloseHandle(h); }
        }
        lock (CacheGate) Paths[(pid, created)] = path;
        return path;
    }

    private static string DescriptionOf(string path)
    {
        lock (CacheGate)
            if (Descriptions.TryGetValue(path, out var cached)) return cached;
        string description = "";
        try { if (File.Exists(path)) description = FileVersionInfo.GetVersionInfo(path).FileDescription?.Trim() ?? ""; }
        catch { /* sin descripción se muestra el nombre del programa */ }
        lock (CacheGate) Descriptions[path] = description;
        return description;
    }

    private double ReadDiskBusy()
    {
        if (_diskBroken) return 0;
        try
        {
            _disk ??= new PerformanceCounter("PhysicalDisk", "% Disk Time", "_Total", true);
            return Math.Clamp(_disk.NextValue(), 0, 100);
        }
        catch (Exception ex) { _diskBroken = true; Log.Warn($"Consumo por programa, disco: {ex.Message}"); return 0; }
    }

    /// <summary>Uso de cada motor de la GPU por proceso: una lectura de la categoría «GPU Engine» por muestra.</summary>
    private (Dictionary<int, Dictionary<string, double>>?, bool) ReadGpu()
    {
        if (_gpuBroken || SafeMode.Active) return (null, false);
        try
        {
            var coll = new PerformanceCounterCategory("GPU Engine").ReadCategory()["utilization percentage"];
            if (coll is null) { _gpuBroken = true; return (null, false); }
            var map = new Dictionary<int, Dictionary<string, double>>();
            var current = new Dictionary<string, CounterSample>(coll.Count);
            foreach (InstanceData inst in coll.Values)
            {
                if (!ProgramUsageRules.TryParseGpuInstance(inst.InstanceName, out int pid, out string engine)) continue;
                var sample = inst.Sample;
                current[inst.InstanceName] = sample;
                if (!_gpuPrevious.TryGetValue(inst.InstanceName, out var before)) continue;
                double value = CounterSample.Calculate(before, sample);
                if (value <= 0 || double.IsNaN(value)) continue;
                if (!map.TryGetValue(pid, out var engines)) map[pid] = engines = new(StringComparer.OrdinalIgnoreCase);
                engines[engine] = engines.GetValueOrDefault(engine) + value;
            }
            _gpuPrevious = current;
            return (map, true);
        }
        catch (Exception ex)
        {
            _gpuBroken = true;
            Log.Warn($"Consumo por programa, GPU: {ex.Message}");
            return (null, false);
        }
    }

    public void Dispose()
    {
        lock (this)
        {
            if (_buffer != IntPtr.Zero) Marshal.FreeHGlobal(_buffer);
            _buffer = IntPtr.Zero;
            _disk?.Dispose();
            _disk = null;
        }
    }
}
