using System.Diagnostics;
using System.Net.NetworkInformation;
using Specs.Core;

namespace Specs.Services;

public sealed class LiveSample
{
    public double CpuPercent { get; init; }
    public double RamPercent { get; init; }
    public double RamUsedGb { get; init; }
    public double RamTotalGb { get; init; }
    public double DiskPercent { get; init; }
    public double NetDownMbps { get; init; }
    public double NetUpMbps { get; init; }
    public double? CpuTempC { get; init; }
    /// <summary>Temperatura de cada núcleo (o CCD en AMD), si el procesador la informa.</summary>
    public List<(string Name, float Value, int Order)> CoreTemps { get; init; } = new();
    /// <summary>Uso y temperatura de cada núcleo (desglose).</summary>
    public List<CoreReading> Cores { get; init; } = new();
    public double? GpuTempC { get; init; }
    public double? GpuPercent { get; init; }
    /// <summary>Cada placa de video con su temperatura por zona (primero las dedicadas).</summary>
    public List<GpuReading> Gpus { get; init; } = new();
    public int? BatteryPercent { get; init; }
    /// <summary>Actividad (0–100 %) de cada unidad por letra, p. ej. "C:" → 12.</summary>
    public Dictionary<string, double> DrivePercent { get; init; } = new();
    /// <summary>Muestra liviana (nadie mirando): sin unidades, núcleos, zonas de la GPU ni batería.</summary>
    public bool Light { get; init; }
}

/// <summary>1-second sampler built on performance counters. All counters optional.</summary>
public sealed class LiveMonitorService : IDisposable
{
    private PerformanceCounter? _cpu;
    private PerformanceCounter? _disk;
    private PerformanceCounter? _memAvailable;
    // Actividad por unidad: una sola lectura de la categoría «LogicalDisk» por muestra
    // (antes era una lectura completa por cada unidad, 13 por segundo en un equipo con 13 unidades).
    private readonly List<string> _driveLetters = new();
    private readonly Dictionary<string, CounterSample> _drivePrev = new();
    private PerformanceCounterCategory? _logicalDisk;

    /// <summary>Letras de las unidades con contador de actividad (C:, D:, …), ordenadas.</summary>
    public IReadOnlyList<string> DriveLetters => _driveLetters.OrderBy(k => k).ToList();
    private double _totalRamGb;
    private long _lastRx, _lastTx;
    private DateTime _lastNetSample = DateTime.MinValue;

    // Red: la lista de adaptadores se arma una vez y se renueva sólo si Windows avisa un cambio (o cada 2 min).
    // Antes se pedía la lista completa de adaptadores cada segundo.
    private NetworkInterface[] _nics = Array.Empty<NetworkInterface>();
    private long _nicsAt = -1_000_000;
    private volatile bool _nicsDirty = true;

    // Batería: se consulta cada 30 s y nunca más si el equipo no tiene batería.
    private int _batteryState;   // 0 = sin probar, 1 = hay batería, 2 = no hay
    private long _batteryAt = -1_000_000;
    private int? _battery;

    // Uso de GPU por contadores de Windows (sólo si los sensores no lo dan): una lectura de la categoría por muestra.
    private readonly Dictionary<string, CounterSample> _gpuPrev = new();
    private long _gpuAt = -1_000_000;
    private float? _gpuLast;
    private bool _gpuBroken;

    private readonly Dictionary<string, long> _slowLogged = new();

    public LiveMonitorService()
    {
        try { _cpu = new PerformanceCounter("Processor", "% Processor Time", "_Total", true); _cpu.NextValue(); }
        catch (Exception ex) { Log.Warn($"CPU counter: {ex.Message}"); }
        try { _disk = new PerformanceCounter("PhysicalDisk", "% Disk Time", "_Total", true); _disk.NextValue(); }
        catch (Exception ex) { Log.Warn($"Disk counter: {ex.Message}"); }
        // Actividad por unidad: contador "% de tiempo inactivo" de cada disco lógico (uso = 100 − inactivo).
        try
        {
            _logicalDisk = new PerformanceCounterCategory("LogicalDisk");
            foreach (var inst in _logicalDisk.GetInstanceNames())
                if (inst.Length == 2 && inst[1] == ':' && char.IsLetter(inst[0])) _driveLetters.Add(inst.ToUpperInvariant());
            SampleDrives(new Dictionary<string, double>());   // primera muestra de referencia
        }
        catch (Exception ex) { Log.Warn($"LogicalDisk counters: {ex.Message}"); _logicalDisk = null; }
        try { _memAvailable = new PerformanceCounter("Memory", "Available MBytes", true); }
        catch (Exception ex) { Log.Warn($"Memory counter: {ex.Message}"); }

        var os = Wmi.First("SELECT TotalVisibleMemorySize FROM Win32_OperatingSystem");
        if (os is not null) _totalRamGb = Wmi.U64(os, "TotalVisibleMemorySize") / 1024.0 / 1024.0;

        NetworkChange.NetworkAddressChanged += OnNetChanged;
        NetworkChange.NetworkAvailabilityChanged += OnNetAvailability;
    }

    private void OnNetChanged(object? s, EventArgs e) => _nicsDirty = true;
    private void OnNetAvailability(object? s, NetworkAvailabilityEventArgs e) => _nicsDirty = true;

    /// <summary>Ejecuta una parte del muestreo midiendo cuánto tarda; si se demora o falla queda en el registro (una vez cada 10 minutos).</summary>
    private T Timed<T>(string name, Func<T> f, T fallback)
    {
        var sw = Stopwatch.StartNew();
        try { return f(); }
        catch (Exception ex) { Note(name, $"falló: {ex.Message}"); return fallback; }
        finally
        {
            if (sw.ElapsedMilliseconds > 1500) Note(name, $"tardó {sw.ElapsedMilliseconds} ms");
        }
    }

    private void Note(string name, string msg)
    {
        long now = Environment.TickCount64;
        lock (_slowLogged)
        {
            if (_slowLogged.TryGetValue(name, out var t) && now - t < 600_000) return;
            _slowLogged[name] = now;
        }
        Log.Warn($"Monitor en vivo · {name} {msg}");
    }

    /// <summary>
    /// Toma una muestra. La liviana (<paramref name="light"/>) es para cuando nadie está mirando y sólo hacen falta los
    /// datos de las alertas y del historial: CPU, RAM, disco total, red, temperaturas y uso de la GPU.
    /// </summary>
    public LiveSample Sample(bool light = false)
    {
        var cfg = AppSettings.Current;
        double cpu = Timed("CPU", () => SafeNext(_cpu), 0);
        double disk = cfg.MonDiskActivity ? Timed("Disco", () => Math.Min(100, SafeNext(_disk)), 0) : 0;
        double availGb = Timed("Memoria", () => SafeNext(_memAvailable), 0) / 1024.0;
        double usedGb = Math.Max(0, _totalRamGb - availGb);
        double ramPct = _totalRamGb > 0 ? usedGb / _totalRamGb * 100 : 0;

        var (down, up) = cfg.MonNetwork ? Timed("Red", SampleNetwork, (0d, 0d)) : (0, 0);

        var drives = new Dictionary<string, double>();
        if (cfg.MonDiskActivity && !light)
            Timed("Unidades", () => { SampleDrives(drives); return 0; }, 0);

        float? cpuTemp = null, gpuTemp = null, gpuLoad = null;
        var coreTemps = new List<(string, float, int)>();
        var cores = new List<CoreReading>();
        var gpus = new List<GpuReading>();
        if (cfg.MonSensors)
        {
            Timed("Sensores", () => { SensorService.Instance.Update(light); return 0; }, 0);
            cpuTemp = Timed("Temp. CPU", () => SensorService.Instance.CpuTemperature(), null);
            if (!light)
            {
                coreTemps = Timed("Temp. núcleos", () => SensorService.Instance.CpuCoreTemperatures(), coreTemps);
                cores = Timed("Núcleos", () => SensorService.Instance.CpuCores(), cores);
            }
            gpus = Timed("Zonas GPU", () => SensorService.Instance.GpuReadings(), gpus);
            // la placa principal (dedicada si hay) da la temperatura y el uso generales; si no informa, como antes
            var main = gpus.FirstOrDefault(g => g.General is not null || g.Load is not null);
            // (la temperatura compartida con la CPU de una integrada sin sensor no cuenta: dispararía alertas de GPU por la CPU)
            float? own = main is null ? null : main.Temps.TryGetValue("core", out var mc) ? mc : main.Temps.Count > 0 ? main.Temps.Values.First() : null;
            gpuTemp = own ?? Timed("Temp. GPU", () => SensorService.Instance.GpuTemperature(), null);
            gpuLoad = main?.Load ?? Timed("GPU", () => SensorService.Instance.GpuLoad() ?? GpuLoadFromCounters(), null);
        }

        int? battery = light ? null : Timed("Batería", SampleBattery, null);

        return new LiveSample
        {
            CpuPercent = cpu,
            RamPercent = ramPct,
            RamUsedGb = usedGb,
            RamTotalGb = _totalRamGb,
            DiskPercent = disk,
            NetDownMbps = down,
            NetUpMbps = up,
            CpuTempC = cpuTemp,
            CoreTemps = coreTemps,
            Cores = cores,
            GpuTempC = gpuTemp,
            GpuPercent = gpuLoad,
            Gpus = light ? new() : gpus,
            BatteryPercent = battery,
            DrivePercent = drives,
            Light = light,
        };
    }

    private void SampleDrives(Dictionary<string, double> into)
    {
        if (_logicalDisk is null || _driveLetters.Count == 0) return;
        var coll = _logicalDisk.ReadCategory()["% idle time"];
        if (coll is null) return;
        foreach (var letter in _driveLetters)
        {
            var key = coll.Contains(letter) ? letter : coll.Contains(letter.ToLowerInvariant()) ? letter.ToLowerInvariant() : null;
            if (key is null) continue;
            var cur = coll[key].Sample;
            if (_drivePrev.TryGetValue(letter, out var prev))
            {
                try { into[letter] = Math.Clamp(100 - CounterSample.Calculate(prev, cur), 0, 100); } catch (Exception ex) { Log.Once("Monitor: disk activity", ex); }
            }
            _drivePrev[letter] = cur;
        }
    }

    private int? SampleBattery()
    {
        if (_batteryState == 2) return null;
        long now = Environment.TickCount64;
        if (_batteryState == 1 && now - _batteryAt < 30_000) return _battery;
        _batteryAt = now;
        var b = Wmi.First("SELECT EstimatedChargeRemaining FROM Win32_Battery");
        if (b is null) { _batteryState = 2; _battery = null; return null; }
        _batteryState = 1;
        _battery = Wmi.I32(b, "EstimatedChargeRemaining");
        return _battery;
    }

    private (double down, double up) SampleNetwork()
    {
        try
        {
            long tick = Environment.TickCount64;
            if (_nicsDirty || tick - _nicsAt > 120_000)
            {
                _nicsDirty = false;
                _nicsAt = tick;
                _nics = NetworkInterface.GetAllNetworkInterfaces()
                    .Where(n => n.OperationalStatus == OperationalStatus.Up &&
                                n.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel))
                    .ToArray();
                _lastNetSample = DateTime.MinValue;   // la lista cambió: nueva base para no mostrar saltos falsos
            }
            long rx = 0, tx = 0;
            foreach (var nic in _nics)
            {
                try
                {
                    var stats = nic.GetIPStatistics();   // lectura liviana de contadores del adaptador
                    rx += stats.BytesReceived;
                    tx += stats.BytesSent;
                }
                catch (Exception ex) { Log.Once("Monitor: network adapter", ex); _nicsDirty = true; }
            }
            var now = DateTime.UtcNow;
            if (_lastNetSample == DateTime.MinValue)
            {
                _lastRx = rx; _lastTx = tx; _lastNetSample = now;
                return (0, 0);
            }
            double dt = (now - _lastNetSample).TotalSeconds;
            if (dt <= 0) return (0, 0);
            double down = (rx - _lastRx) * 8 / dt / 1_000_000;
            double up = (tx - _lastTx) * 8 / dt / 1_000_000;
            _lastRx = rx; _lastTx = tx; _lastNetSample = now;
            return (Math.Max(0, down), Math.Max(0, up));
        }
        catch (Exception ex) { Log.Once("Monitor: network", ex); return (0, 0); }
    }

    /// <summary>
    /// Respaldo cuando los sensores no informan la carga de la GPU: suma la utilización 3D de los contadores
    /// «GPU Engine» de Windows. Lee la categoría completa una sola vez (antes creaba un contador por proceso en
    /// cada muestra, algo lento y que además siempre daba 0) y como mucho cada 2 segundos.
    /// </summary>
    private float? GpuLoadFromCounters()
    {
        if (_gpuBroken) return null;
        long now = Environment.TickCount64;
        if (now - _gpuAt < 2000) return _gpuLast;
        _gpuAt = now;
        try
        {
            var data = new PerformanceCounterCategory("GPU Engine").ReadCategory();
            var coll = data["utilization percentage"];
            if (coll is null) { _gpuBroken = true; return null; }
            double total = 0;
            var seen = new HashSet<string>();
            foreach (InstanceData inst in coll.Values)
            {
                if (!inst.InstanceName.EndsWith("engtype_3D", StringComparison.OrdinalIgnoreCase)) continue;
                seen.Add(inst.InstanceName);
                var cur = inst.Sample;
                if (_gpuPrev.TryGetValue(inst.InstanceName, out var prev)) total += CounterSample.Calculate(prev, cur);
                _gpuPrev[inst.InstanceName] = cur;
            }
            foreach (var gone in _gpuPrev.Keys.Where(k => !seen.Contains(k)).ToList()) _gpuPrev.Remove(gone);
            _gpuLast = (float)Math.Clamp(total, 0, 100);
            return _gpuLast;
        }
        catch (Exception ex)
        {
            _gpuBroken = true;
            Log.Warn($"GPU Engine counters unavailable: {ex.Message}");
            return null;
        }
    }

    private static double SafeNext(PerformanceCounter? c)
    {
        try { return c?.NextValue() ?? 0; }
        catch (Exception ex) { Log.Once("Monitor: performance counter", ex); return 0; }
    }

    public void Dispose()
    {
        NetworkChange.NetworkAddressChanged -= OnNetChanged;
        NetworkChange.NetworkAvailabilityChanged -= OnNetAvailability;
        _cpu?.Dispose();
        _disk?.Dispose();
        _memAvailable?.Dispose();

    }
}
