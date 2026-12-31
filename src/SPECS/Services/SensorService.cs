using LibreHardwareMonitor.Hardware;
using Specs.Core;
using Specs.Models;

namespace Specs.Services;

/// <summary>
/// Wraps LibreHardwareMonitor. Opened once, updated on demand.
/// Without administrator rights many sensors (CPU package temp, fans, voltages)
/// are unavailable — everything here degrades gracefully to "n/a".
/// </summary>
public sealed class SensorService : IDisposable
{
    public static SensorService Instance { get; } = new();

    private Computer? _computer;
    private readonly object _gate = new();
    private bool _openFailed;

    public bool IsAvailable => _computer is not null;

    private SensorService() { }

    public void Open()
    {
        lock (_gate)
        {
            if (_computer is not null || _openFailed) return;
            try
            {
                var c = new Computer
                {
                    IsCpuEnabled = true,
                    IsGpuEnabled = true,
                    IsMemoryEnabled = true,
                    IsMotherboardEnabled = true,
                    IsStorageEnabled = true,
                    IsBatteryEnabled = true,
                };
                c.Open();
                _computer = c;
                Log.Info("LibreHardwareMonitor opened.");
            }
            catch (Exception ex)
            {
                _openFailed = true;
                Log.Warn($"Sensor engine unavailable: {ex.Message}");
            }
        }
    }

    private readonly Dictionary<IHardware, long> _lastUpdate = new();
    private bool _cpuFromBoard;

    /// <summary>
    /// Actualiza los sensores. CPU y GPU en cada muestra; discos (SMART), placa madre, memoria y batería
    /// cada 10 s: cambian lento y consultarlos cada segundo carga los controladores de disco y de la placa sin necesidad.
    /// </summary>
    /// <param name="light">Sólo CPU y placas de video (segundo plano).</param>
    public void Update(bool light = false)
    {
        // si el monitor arrancó antes que el análisis del sistema, el motor de sensores se abre acá
        if (_computer is null && !_openFailed) Open();
        lock (_gate)
        {
            if (_computer is null) return;
            long now = Environment.TickCount64;
            // en segundo plano la placa madre sólo se lee si la temperatura de la CPU sale de ahí
            bool board = !light || _cpuFromBoard;
            foreach (var hw in _computer.Hardware)
            {
                if (light && hw.HardwareType is not (HardwareType.Cpu or HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel)
                    && !(board && hw.HardwareType == HardwareType.Motherboard)) continue;
                try
                {
                    long period = hw.HardwareType is HardwareType.Cpu or HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel ? 0 : 10_000;
                    if (period > 0 && _lastUpdate.TryGetValue(hw, out var last) && now - last < period) continue;
                    _lastUpdate[hw] = now;
                    hw.Update();
                    foreach (var sub in hw.SubHardware) sub.Update();
                }
                catch (Exception ex) { Log.Warn($"Sensor update failed ({hw.HardwareType}): {ex.Message}"); }
            }
        }
    }

    private IEnumerable<(IHardware hw, ISensor s)> AllSensors()
    {
        if (_computer is null) yield break;
        foreach (var hw in _computer.Hardware)
        {
            foreach (var s in hw.Sensors) yield return (hw, s);
            foreach (var sub in hw.SubHardware)
                foreach (var s in sub.Sensors) yield return (sub, s);
        }
    }

    public float? Find(HardwareType hwType, SensorType sType, string? nameContains = null)
    {
        lock (_gate)
        try
        {
            foreach (var (hw, s) in AllSensors())
            {
                if (hw.HardwareType != hwType && !(hwType == HardwareType.GpuNvidia &&
                    (hw.HardwareType is HardwareType.GpuAmd or HardwareType.GpuIntel))) continue;
                if (s.SensorType != sType) continue;
                if (nameContains is not null && !s.Name.Contains(nameContains, StringComparison.OrdinalIgnoreCase)) continue;
                if (s.Value is { } v && !float.IsNaN(v)) return v;
            }
        }
        catch (Exception ex) { Log.Once("Sensors: value", ex); }
        return null;
    }

    // ------------------------------------------------------------ temperatura del procesador
    // Orden de preferencia de los sensores de LibreHardwareMonitor (Intel: «CPU Package»; AMD Ryzen: «Core (Tctl/Tdie)»).
    private static readonly string[] CpuTempNames =
        { "CPU Package", "Tctl/Tdie", "Tdie", "Tctl", "Package", "CCDs Max", "Core Max", "CCDs Average", "Core Average" };

    /// <summary>Sensores de tipo temperatura que en realidad no son la temperatura del procesador.</summary>
    private static bool NotCpuTemperature(string name) =>
        name.Contains("Distance", StringComparison.OrdinalIgnoreCase) || name.Contains("TjMax", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("Delta", StringComparison.OrdinalIgnoreCase) || name.Contains("Offset", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("Limit", StringComparison.OrdinalIgnoreCase) || name.Contains("Critical", StringComparison.OrdinalIgnoreCase);

    private static bool Plausible(float v) => !float.IsNaN(v) && v is > 1 and < 125;

    private string _cpuSource = "no disponible";
    private bool _cpuReal;

    /// <summary>
    /// Temperatura del procesador. Sólo se usan lecturas reales: los sensores del propio procesador y, si no hay,
    /// el sensor «CPU» de la placa madre. La zona térmica de Windows (ACPI) se usa únicamente si cambia: en muchas
    /// placas de escritorio devuelve un valor fijo (por ejemplo 27,8 °C) que no tiene nada que ver con el procesador.
    /// </summary>
    public float? CpuTemperature()
    {
        var cpu = CpuSensorTemperature();
        _cpuFromBoard = cpu is null;   // sin sensor propio puede hacer falta el de la placa madre
        if (cpu is { } c) { _cpuReal = true; _cpuSource = L.F("sensor de la CPU ({0})", c.name); return c.value; }
        // alternativa sin PawnIO: Core Temp abierto (lee los sensores del procesador con su propio driver)
        if (CoreTempReader.Read() is { } ct) { _cpuReal = true; _cpuSource = "Core Temp (núcleo más caliente)"; return ct.Max; }
        var board = BoardCpuTemperature();
        if (board is { } b) { _cpuReal = true; _cpuSource = L.F("sensor de la placa madre ({0})", b.name); return b.value; }
        _cpuReal = false;
        var zone = ThermalZoneTemperature();
        if (zone is not null && _zoneDynamic) { _cpuSource = "zona térmica de Windows (aproximada)"; return zone; }
        _cpuSource = zone is not null ? "no disponible (la zona térmica de Windows da un valor fijo que no es el del procesador)" : "no disponible";
        return null;
    }

    private (float value, string name)? CpuSensorTemperature()
    {
        lock (_gate)
        try
        {
            var temps = AllSensors().Where(x => x.hw.HardwareType == HardwareType.Cpu && x.s.SensorType == SensorType.Temperature
                                                && x.s.Value is { } v && Plausible(v) && !NotCpuTemperature(x.s.Name))
                                    .Select(x => (value: x.s.Value!.Value, name: x.s.Name)).ToList();
            if (temps.Count == 0) return null;
            foreach (var n in CpuTempNames)
                foreach (var t in temps)
                    if (t.name.Contains(n, StringComparison.OrdinalIgnoreCase)) return t;
            return temps.MaxBy(t => t.value);   // núcleos sueltos: el más caliente
        }
        catch (Exception ex) { Log.Once("Sensors: CPU temperature", ex); return null; }
    }

    private static readonly System.Text.RegularExpressions.Regex CoreRx =
        new(@"^(?:CPU )?(?:(?<k>[PE])-)?Core #(?<n>\d+)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    private static readonly System.Text.RegularExpressions.Regex CcdRx =
        new(@"^CCD ?(?<n>\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    /// <summary>
    /// Temperatura de cada núcleo (Intel: «CPU Core #n», también núcleos P y E) o de cada CCD (AMD Ryzen, que no
    /// informa núcleo por núcleo). Lista vacía si el procesador no los informa o falta el driver.
    /// </summary>
    public List<(string Name, float Value, int Order)> CpuCoreTemperatures()
    {
        var list = new List<(string, float, int)>();
        lock (_gate)
        try
        {
            foreach (var (hw, s) in AllSensors())
            {
                if (hw.HardwareType != HardwareType.Cpu || s.SensorType != SensorType.Temperature) continue;
                if (s.Value is not { } v || !Plausible(v) || NotCpuTemperature(s.Name)) continue;
                var m = CoreRx.Match(s.Name.Trim());
                if (m.Success)
                {
                    int n = int.Parse(m.Groups["n"].Value);
                    string kind = m.Groups["k"].Success ? m.Groups["k"].Value.ToUpperInvariant() : "";
                    list.Add((kind.Length > 0 ? L.F("Núcleo {0}{1}", kind, n) : L.F("Núcleo {0}", n), v, (kind == "E" ? 1000 : 0) + n));
                    continue;
                }
                var c = CcdRx.Match(s.Name.Trim());
                if (c.Success && !s.Name.Contains("Max", StringComparison.OrdinalIgnoreCase) && !s.Name.Contains("Average", StringComparison.OrdinalIgnoreCase))
                    list.Add(($"CCD {c.Groups["n"].Value}", v, 2000 + int.Parse(c.Groups["n"].Value)));
            }
        }
        catch (Exception ex) { Log.Once("Sensors: CCD temperatures", ex); }
        // sin lecturas propias: las de Core Temp, si está abierto (núcleo 1, 2, 3… en el mismo orden)
        if (list.Count == 0 && CoreTempReader.Read() is { } ct)
            for (int i = 0; i < ct.Cores.Count; i++) list.Add((L.F("Núcleo {0}", i + 1), ct.Cores[i], i + 1));
        return list.OrderBy(x => x.Item3).ToList();
    }

    private static readonly System.Text.RegularExpressions.Regex LoadRx =
        new(@"^(?:CPU )?(?:(?<k>[PE])-)?Core #(?<n>\d+)(?: Thread #(?<t>\d+))?$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    /// <summary>
    /// Desglose por núcleo: uso de cada núcleo (y de cada hilo) y su temperatura si el procesador la informa por núcleo.
    /// El uso no necesita driver ni administrador; la temperatura sí (PawnIO).
    /// </summary>
    public List<CoreReading> CpuCores()
    {
        var map = new Dictionary<(string k, int n), CoreReading>();
        lock (_gate)
        try
        {
            foreach (var (hw, s) in AllSensors())
            {
                if (hw.HardwareType != HardwareType.Cpu || s.Value is not { } v || float.IsNaN(v)) continue;
                if (s.SensorType == SensorType.Load)
                {
                    var m = LoadRx.Match(s.Name.Trim());
                    if (!m.Success) continue;
                    var key = (m.Groups["k"].Success ? m.Groups["k"].Value.ToUpperInvariant() : "", int.Parse(m.Groups["n"].Value));
                    if (!map.TryGetValue(key, out var c)) map[key] = c = new CoreReading(key.Item1, key.Item2);
                    c.Threads.Add(Math.Clamp(v, 0, 100));
                }
                else if (s.SensorType == SensorType.Temperature && Plausible(v) && !NotCpuTemperature(s.Name))
                {
                    var m = CoreRx.Match(s.Name.Trim());
                    if (!m.Success) continue;
                    var key = (m.Groups["k"].Success ? m.Groups["k"].Value.ToUpperInvariant() : "", int.Parse(m.Groups["n"].Value));
                    if (!map.TryGetValue(key, out var c)) map[key] = c = new CoreReading(key.Item1, key.Item2);
                    c.Temp = v;
                }
            }
        }
        catch (Exception ex) { Log.Once("Sensors: cores", ex); }
        var cores = map.Values.OrderBy(c => c.Kind == "E" ? 1000 + c.Number : c.Number).ToList();
        // sin temperaturas propias: las de Core Temp, núcleo por núcleo, si coincide la cantidad de núcleos
        if (cores.Count > 0 && cores.All(c => c.Temp is null) && CoreTempReader.Read() is { } ct && ct.Cores.Count == cores.Count)
            for (int i = 0; i < cores.Count; i++) cores[i].Temp = ct.Cores[i];
        return cores;
    }

    /// <summary>
    /// Qué falta para leer la temperatura real: "" (nada), "pawnio" (instalar el driver), "admin" (abrir como
    /// administrador) u "other" (el procesador no la informa).
    /// </summary>
    public string CpuTempMissing
    {
        get
        {
            if (_cpuReal) return "";
            if (!IsPawnIoInstalled()) return "pawnio";
            if (!CleanupService.IsAdmin()) return "admin";
            return "other";
        }
    }

    /// <summary>Sensor «CPU» del chip de la placa madre (Super I/O): mide cerca del zócalo; sirve si el procesador no informa.</summary>
    private (float value, string name)? BoardCpuTemperature()
    {
        lock (_gate)
        try
        {
            var temps = AllSensors().Where(x => x.hw.HardwareType == HardwareType.SuperIO && x.s.SensorType == SensorType.Temperature
                                                && x.s.Value is { } v && Plausible(v))
                                    .Select(x => (value: x.s.Value!.Value, name: x.s.Name)).ToList();
            foreach (var n in new[] { "CPU Core", "PECI", "CPU", "CPUTIN" })
                foreach (var t in temps)
                    if (t.name.Contains(n, StringComparison.OrdinalIgnoreCase)) return t;
        }
        catch (Exception ex) { Log.Once("Sensors: motherboard temperature", ex); }
        return null;
    }

    /// <summary>Origen de la última lectura de temperatura de CPU (para mostrar en la interfaz).</summary>
    public string CpuTempSource => _cpuSource;

    /// <summary>true si la temperatura del procesador viene de un sensor real (no de la zona térmica).</summary>
    public bool CpuTempIsReal => _cpuReal;

    /// <summary>Qué falta para leer la temperatura real del procesador ("" si ya se lee).</summary>
    public string CpuTempHint
    {
        get
        {
            return CpuTempMissing switch
            {
                "" => "",
                "pawnio" => "Para ver la temperatura real del procesador falta el driver PawnIO. Si no se puede instalar (pasa en algunas notebooks), abrí Core Temp y SPECS OPTIMUS toma la temperatura de ahí: tocá «Opciones para la temperatura» para ver cómo.",
                "admin" => "Para ver la temperatura real del procesador, abrí SPECS OPTIMUS como administrador (botón «Ejecutar como administrador» de la barra superior).",
                _ => "El procesador no informó su temperatura. Reiniciá SPECS OPTIMUS; si sigue igual, revisá en Sensores qué lecturas aparecen.",
            };
        }
    }

    private float? _zoneValue;
    private int _zoneMisses;
    private DateTime _zoneTime = DateTime.MinValue;
    private float _zoneMin = float.MaxValue, _zoneMax = float.MinValue;
    private bool _zoneDynamic;

    /// <summary>
    /// Alternativa sin driver: zonas térmicas ACPI que Windows publica como contador de rendimiento
    /// (no requiere administrador). En notebooks suele seguir a la CPU; en muchas PC de escritorio es un valor fijo.
    /// </summary>
    public float? ThermalZoneTemperature()
    {
        // Consulta de WMI costosa: cada 10 s, y si el equipo no publica zonas térmicas se deja de intentar por 10 min.
        double wait = _zoneMisses >= 3 ? 600 : 10;
        if ((DateTime.UtcNow - _zoneTime).TotalSeconds < wait) return _zoneValue;
        _zoneTime = DateTime.UtcNow;
        float? best = null;
        try
        {
            foreach (var z in Wmi.Query("SELECT Name, HighPrecisionTemperature, Temperature FROM Win32_PerfFormattedData_Counters_ThermalZoneInformation"))
            {
                double k = Wmi.I64(z, "HighPrecisionTemperature") / 10.0;
                if (k <= 0) k = Wmi.I64(z, "Temperature");
                double c = k - 273.15;
                if (c is > 5 and < 125) best = (float)Math.Max(best ?? 0, c);
            }
            if (best is null)
            {
                // Variante clásica (en algunos equipos requiere administrador).
                foreach (var z in Wmi.Query("SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature", @"root\wmi"))
                {
                    double c = Wmi.I64(z, "CurrentTemperature") / 10.0 - 273.15;
                    if (c is > 5 and < 125) best = (float)Math.Max(best ?? 0, c);
                }
            }
        }
        catch (Exception ex) { Log.Once("Sensors: thermal zone", ex); }
        _zoneValue = best;
        _zoneMisses = best is null ? _zoneMisses + 1 : 0;
        if (best is { } b)
        {
            _zoneMin = Math.Min(_zoneMin, b); _zoneMax = Math.Max(_zoneMax, b);
            if (_zoneMax - _zoneMin >= 1f) _zoneDynamic = true;   // se movió al menos 1 °C: es una medición viva
        }
        return best;
    }

    public float? CpuPower() => Find(HardwareType.Cpu, SensorType.Power, "Package")
                                ?? Find(HardwareType.Cpu, SensorType.Power);

    public float? CpuLoad() => Find(HardwareType.Cpu, SensorType.Load, "Total");

    public float? GpuTemperature() =>
        FirstGpuSensor(SensorType.Temperature);

    public float? GpuLoad() =>
        FirstGpuSensor(SensorType.Load, "Core");

    private float? FirstGpuSensor(SensorType type, string? name = null)
    {
        try
        {
            foreach (var (hw, s) in AllSensors())
            {
                if (hw.HardwareType is not (HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel)) continue;
                if (s.SensorType != type) continue;
                if (name is not null && !s.Name.Contains(name, StringComparison.OrdinalIgnoreCase)) continue;
                if (s.Value is { } v && !float.IsNaN(v)) return v;
            }
        }
        catch (Exception ex) { Log.Once("Sensors: GPU value", ex); }
        return null;
    }

    // ------------------------------------------------------------ placas de video: temperatura por zona
    // Zonas que informa cada marca a través de LibreHardwareMonitor (NVAPI en NVIDIA, ADL en AMD, IGCL en Intel).
    // Ninguna marca informa la temperatura de cada núcleo de la GPU: los sensores son por zona del chip y de la placa.

    /// <summary>Clave de zona para un sensor de temperatura de la GPU (null = no es una zona conocida).</summary>
    private static string? GpuZoneKey(string name) => name switch
    {
        "GPU Core" => "core",
        "GPU Hot Spot" => "hotspot",
        "GPU Memory Junction" or "GPU Memory" => "memory",
        "GPU VR VDDC" => "vrcore",
        "GPU VR MVDD" => "vrmem",
        "GPU VR SoC" => "vrsoc",
        "GPU Power Supply" => "psu",
        "GPU Board" or "GPU Visual Computing Board" => "board",
        "GPU Visual Computing Inlet" => "inlet",
        "GPU Visual Computing Outlet" => "outlet",
        "GPU Liquid" => "liquid",
        "GPU PLX" => "plx",
        _ => null,
    };

    /// <summary>Motores de la GPU cuyo uso se muestra (los demás, como superposición o cifrado, se omiten).</summary>
    private static string? GpuEngineName(string name)
    {
        switch (name)
        {
            case "GPU Core": return "Uso total";
            case "GPU Memory Controller": return "Controlador de memoria";
            case "GPU Video Engine": return "Motor de video";
            case "GPU Bus": return "Bus PCIe";
            case "GPU Render/Compute": return "Render y cálculo";
            case "GPU Media": return "Multimedia";
            case "D3D 3D": return "3D";
            case "D3D Copy": return "Copia";
            case "D3D Video Decode": return "Decodificación de video";
            case "D3D Video Encode": return "Codificación de video";
            case "D3D Video Processing": return "Procesamiento de video";
        }
        if (name.StartsWith("D3D Compute", StringComparison.OrdinalIgnoreCase) || name.StartsWith("D3D Cuda", StringComparison.OrdinalIgnoreCase))
            return "Cálculo";
        return null;
    }

    /// <summary>Gráficos integrados de AMD (APU): «Radeon(TM) Graphics», «Radeon 780M Graphics», «Vega 8 Graphics»…</summary>
    /// <remarks>Las Ryzen 2000G se llaman «Radeon RX Vega 11 Graphics»: la «RX» no alcanza para decir que es dedicada.</remarks>
    private static bool IsAmdIntegrated(string name)
    {
        bool has(string t) => name.Contains(t, StringComparison.OrdinalIgnoreCase);
        if (!has("Graphics") || has("Pro W") || has("FirePro") || has("Instinct")) return false;
        if (!has("RX ")) return true;
        return has("Vega") && !has("Vega 56") && !has("Vega 64") && !has("Frontier");
    }

    /// <summary>
    /// Lectura de cada placa de video: temperatura por zona (sólo las que el modelo informa), uso por motor,
    /// ventilador, relojes, consumo y memoria. Las integradas al procesador sin sensor propio toman la temperatura de la CPU.
    /// </summary>
    public List<GpuReading> GpuReadings()
    {
        var list = new List<GpuReading>();
        lock (_gate)
        try
        {
            if (_computer is null) return list;
            foreach (var hw in _computer.Hardware)
            {
                if (hw.HardwareType is not (HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel)) continue;
                string name = hw.Name.Trim();
                string vendor = hw.HardwareType switch { HardwareType.GpuNvidia => "NVIDIA", HardwareType.GpuAmd => "AMD", _ => "Intel" };
                bool integrated = hw.HardwareType switch
                {
                    HardwareType.GpuIntel => hw.Identifier.ToString().Contains("integrated", StringComparison.OrdinalIgnoreCase),
                    HardwareType.GpuAmd => IsAmdIntegrated(name),
                    _ => false,
                };
                var g = new GpuReading(hw.Identifier.ToString(), name, vendor, integrated);
                foreach (var s in hw.Sensors)
                {
                    if (s.Value is not { } v || float.IsNaN(v) || float.IsInfinity(v)) continue;
                    switch (s.SensorType)
                    {
                        case SensorType.Temperature:
                            // valores imposibles (255 °C, 216 °C…) aparecen en algunos modelos cuando el sensor no existe
                            if (GpuZoneKey(s.Name) is { } key && v is > 1 and < 135 &&
                                (!g.Temps.ContainsKey(key) || s.Name == "GPU Memory Junction"))
                                g.Temps[key] = v;
                            break;
                        case SensorType.Load:
                            if (s.Name is "GPU Power" or "GPU Board Power") { g.PowerLimitPercent ??= v; break; }
                            if (s.Name == "GPU Core") g.Load ??= v;
                            if (GpuEngineName(s.Name) is { } en)
                            {
                                int i = g.Engines.FindIndex(e => e.Name == en);
                                if (i < 0) g.Engines.Add((en, Math.Clamp(v, 0, 100)));
                                else if (v > g.Engines[i].Value) g.Engines[i] = (en, Math.Clamp(v, 0, 100));
                            }
                            break;
                        case SensorType.Fan: g.FanRpm ??= v; break;
                        case SensorType.Control: g.FanPercent ??= v; break;
                        case SensorType.Clock:
                            if (s.Name == "GPU Core") g.CoreClock ??= v;
                            else if (s.Name == "GPU Memory") g.MemClock ??= v;
                            break;
                        case SensorType.Power:
                            if (s.Name == "GPU Package") g.Power = v;
                            else if (s.Name is "GPU PPT" or "GPU Power" or "GPU Total") g.Power ??= v;
                            break;
                        case SensorType.SmallData:
                            if (s.Name == "GPU Memory Used") g.MemUsedMb = v;
                            else if (s.Name == "GPU Memory Total") g.MemTotalMb = v;
                            else if (s.Name is "D3D Dedicated Memory Used" or "D3D Shared Memory Used") g.MemUsedMb ??= v;
                            break;
                    }
                }
                // sin carga «GPU Core»: el motor 3D es lo más parecido al uso general (gráficos integrados)
                int e3 = g.Engines.FindIndex(e => e.Name == "3D");
                if (g.Load is null && e3 >= 0) g.Load = g.Engines[e3].Value;
                list.Add(g);
            }
        }
        catch (Exception ex) { Log.Warn($"GPU zones: {ex.Message}"); }

        // la temperatura compartida con la CPU sólo hace falta si la integrada se va a mostrar
        bool integratedShown = !list.Any(g => !g.Integrated) || AppSettings.Current.ShowIntegratedGpu;
        if (integratedShown && list.Any(g => g.Integrated && g.Temps.Count == 0))
        {
            float? cpu = CpuTemperature();
            if (cpu is not null && _cpuReal)
                foreach (var g in list.Where(g => g.Integrated && g.Temps.Count == 0)) g.CpuSharedTemp = cpu;
        }
        // primero las dedicadas: son las que tienen zonas y las que usan los juegos
        return list.OrderBy(g => g.Integrated).ToList();
    }

    /// <summary>Storage temps / data written from LHM for a drive model match.</summary>
    public void EnrichStorage(List<StorageDevice> devices)
    {
        if (_computer is null) return;
        Update();
        lock (_gate)
        try
        {
            if (_computer is null) return;
            foreach (var hw in _computer.Hardware.Where(h => h.HardwareType == HardwareType.Storage))
            {
                var dev = devices.FirstOrDefault(d =>
                    d.Model.Contains(hw.Name, StringComparison.OrdinalIgnoreCase) ||
                    hw.Name.Contains(d.Model, StringComparison.OrdinalIgnoreCase) ||
                    Similar(d.Model, hw.Name));
                if (dev is null) continue;

                foreach (var s in hw.Sensors)
                {
                    if (s.Value is not { } v || float.IsNaN(v)) continue;
                    switch (s.SensorType)
                    {
                        case SensorType.Temperature:
                            dev.TemperatureC ??= v;
                            break;
                        case SensorType.Level when s.Name.Contains("Used", StringComparison.OrdinalIgnoreCase):
                            dev.PercentageUsed ??= v;
                            break;
                        case SensorType.Level when s.Name.Contains("Life", StringComparison.OrdinalIgnoreCase):
                            if (dev.RemainingLifePercent < 0) dev.RemainingLifePercent = v;
                            break;
                        case SensorType.Level when s.Name.Contains("Spare", StringComparison.OrdinalIgnoreCase):
                            dev.AvailableSparePercent ??= v;
                            break;
                        case SensorType.Data when s.Name.Contains("Written", StringComparison.OrdinalIgnoreCase):
                            dev.HostWrittenTb ??= v / 1000.0;   // LHM reports GB
                            break;
                        case SensorType.Data when s.Name.Contains("Read", StringComparison.OrdinalIgnoreCase):
                            dev.HostReadsTb ??= v / 1000.0;
                            break;
                    }
                }
            }
        }
        catch (Exception ex) { Log.Warn($"Storage sensor enrich failed: {ex.Message}"); }
    }

    private static bool Similar(string a, string b)
    {
        static string Norm(string s) => new(s.Where(char.IsLetterOrDigit).ToArray());
        var na = Norm(a); var nb = Norm(b);
        return na.Length > 4 && nb.Length > 4 &&
               (na.Contains(nb, StringComparison.OrdinalIgnoreCase) || nb.Contains(na, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Everything LHM sees, grouped per hardware item, for the Sensors page.</summary>
    public List<InfoGroup> CollectAll()
    {
        var groups = new List<InfoGroup>();
        if (_computer is null)
        {
            var g = new InfoGroup("Sensores", "");
            g.Add("Estado", "Motor de sensores no disponible. Para ver temperaturas de CPU/placa, ventiladores y voltajes ejecutá SPECS OPTIMUS como administrador y verificá que el driver PawnIO esté instalado.", Severity.Warning);
            groups.Add(g);
            return groups;
        }
        Update();
        lock (_gate)
        try
        {
            if (_computer is null) return groups;
            foreach (var hw in _computer.Hardware)
            {
                AddHardwareGroup(groups, hw);
                foreach (var sub in hw.SubHardware) AddHardwareGroup(groups, sub);
            }
        }
        catch (Exception ex) { Log.Warn($"Sensor collect failed: {ex.Message}"); }

        if (groups.Count == 0 || groups.All(g => g.Items.Count == 0))
        {
            var g = new InfoGroup("Sensores", "");
            g.Add("Estado", "No hay sensores legibles con los permisos actuales. Ejecutá SPECS OPTIMUS como administrador y verificá que el driver PawnIO esté instalado.", Severity.Warning);
            groups.Add(g);
        }
        return groups.Where(g => g.Items.Count > 0).ToList();
    }

    private static void AddHardwareGroup(List<InfoGroup> groups, IHardware hw)
    {
        var g = new InfoGroup($"{hw.Name}", GlyphFor(hw.HardwareType));
        foreach (var s in hw.Sensors.OrderBy(s => s.SensorType).ThenBy(s => s.Name))
        {
            if (s.Value is not { } v || float.IsNaN(v)) continue;
            string val = s.SensorType switch
            {
                SensorType.Temperature => $"{v:0.0} °C",
                SensorType.Load or SensorType.Level => $"{v:0.0} %",
                SensorType.Fan => $"{v:0} RPM",
                SensorType.Voltage => $"{v:0.###} V",
                SensorType.Power => $"{v:0.0} W",
                SensorType.Clock => $"{v:0} MHz",
                SensorType.Data => $"{v:0.#} GB",
                SensorType.Throughput => Format.MbPerSec(v / 1_000_000.0),
                _ => $"{v:0.##}"
            };
            var sev = s.SensorType == SensorType.Temperature
                ? v >= 85 ? Severity.Critical : v >= 70 ? Severity.Warning : Severity.Good
                : Severity.None;
            g.Add($"{L.T(TipoSensor(s.SensorType))}: {s.Name}", val, sev);
        }
        groups.Add(g);
    }

    private static string GlyphFor(HardwareType t) => t switch
    {
        HardwareType.Cpu => "",
        HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel => "",
        HardwareType.Memory => "",
        HardwareType.Motherboard => "",
        HardwareType.Storage => "",
        HardwareType.Battery => "",
        _ => ""
    };

    public void Dispose()
    {
        lock (_gate)
        {
            try { _computer?.Close(); } catch (Exception ex) { Log.Warn($"Sensors close: {Log.Cause(ex)}"); }
            _computer = null;
        }
    }

    private static string TipoSensor(SensorType t) => t switch
    {
        SensorType.Temperature => "Temperatura",
        SensorType.Load => "Carga",
        SensorType.Fan => "Ventilador",
        SensorType.Voltage => "Voltaje",
        SensorType.Power => "Consumo",
        SensorType.Clock => "Reloj",
        SensorType.Data => "Datos",
        SensorType.SmallData => "Datos",
        SensorType.Level => "Nivel",
        SensorType.Control => "Control",
        SensorType.Throughput => "Transferencia",
        SensorType.Current => "Corriente",
        SensorType.Frequency => "Frecuencia",
        SensorType.Energy => "Energía",
        SensorType.Factor => "Factor",
        SensorType.Noise => "Ruido",
        SensorType.Flow => "Flujo",
        SensorType.TimeSpan => "Tiempo",
        _ => t.ToString(),
    };

    /// <summary>true si el driver PawnIO (reemplazo firmado de WinRing0) está instalado en el sistema.</summary>
    public static bool IsPawnIoInstalled()
    {
        try
        {
            using var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\PawnIO");
            return k is not null;
        }
        catch { return false; }
    }
}

/// <summary>Lectura de un núcleo: número, tipo (P/E en los Intel híbridos), uso de cada hilo y temperatura.</summary>
public sealed class CoreReading
{
    public CoreReading(string kind, int number) { Kind = kind; Number = number; }
    public string Kind { get; }
    public int Number { get; }
    public List<float> Threads { get; } = new();
    public float? Temp { get; set; }
    public float Load => Threads.Count == 0 ? 0 : Threads.Average();
    public string Name => Kind.Length > 0 ? L.F("Núcleo {0}{1}", Kind, Number) : L.F("Núcleo {0}", Number);
    public string Short => Kind + Number;
}

/// <summary>Lectura de una placa de video: zonas de temperatura, uso por motor y datos generales.</summary>
public sealed class GpuReading
{
    public GpuReading(string id, string name, string vendor, bool integrated) { Id = id; Name = name; Vendor = vendor; Integrated = integrated; }
    public string Id { get; }
    public string Name { get; }
    /// <summary>"NVIDIA", "AMD" o "Intel".</summary>
    public string Vendor { get; }
    /// <summary>Gráficos integrados al procesador.</summary>
    public bool Integrated { get; }
    /// <summary>Temperatura por zona: core, hotspot, memory, vrcore, vrmem, vrsoc, psu, board, inlet, outlet, liquid, plx.</summary>
    public Dictionary<string, float> Temps { get; } = new();
    public List<(string Name, float Value)> Engines { get; } = new();
    public float? Load { get; set; }
    public float? FanRpm { get; set; }
    public float? FanPercent { get; set; }
    public float? CoreClock { get; set; }
    public float? MemClock { get; set; }
    public float? Power { get; set; }
    public float? PowerLimitPercent { get; set; }
    public float? MemUsedMb { get; set; }
    public float? MemTotalMb { get; set; }
    /// <summary>Integradas sin sensor propio: temperatura del procesador (comparten el chip).</summary>
    public float? CpuSharedTemp { get; set; }
    /// <summary>Temperatura general: la del chip, o la primera zona disponible, o la compartida con la CPU.</summary>
    public float? General => Temps.TryGetValue("core", out var c) ? c : Temps.Count > 0 ? Temps.Values.First() : CpuSharedTemp;
}

