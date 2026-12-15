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

    /// <summary>
    /// Actualiza los sensores. CPU y GPU en cada muestra; discos (SMART), placa madre, memoria y batería
    /// cada 10 s: cambian lento y consultarlos cada segundo carga los controladores de disco y de la placa sin necesidad.
    /// </summary>
    public void Update()
    {
        lock (_gate)
        {
            if (_computer is null) return;
            long now = Environment.TickCount64;
            foreach (var hw in _computer.Hardware)
            {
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
        catch { }
        return null;
    }

    public float? CpuTemperature()
        => Find(HardwareType.Cpu, SensorType.Temperature, "Package")
           ?? Find(HardwareType.Cpu, SensorType.Temperature, "Tctl")
           ?? Find(HardwareType.Cpu, SensorType.Temperature)
           ?? ThermalZoneTemperature();

    /// <summary>Origen de la última lectura de temperatura de CPU (para mostrar en la interfaz).</summary>
    public string CpuTempSource =>
        (Find(HardwareType.Cpu, SensorType.Temperature) is not null) ? "sensor de la CPU" :
        _zoneValue is not null ? "zona térmica de Windows (aproximada)" : "no disponible";

    private float? _zoneValue;
    private int _zoneMisses;
    private DateTime _zoneTime = DateTime.MinValue;

    /// <summary>
    /// Alternativa sin driver: zonas térmicas ACPI que Windows publica como contador de rendimiento
    /// (no requiere administrador). Es la temperatura del chip/placa según el firmware; suele seguir a la CPU.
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
        catch { }
        _zoneValue = best;
        _zoneMisses = best is null ? _zoneMisses + 1 : 0;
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
        catch { }
        return null;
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
            g.Add("Estado", "Motor de sensores no disponible. Para ver temperaturas de CPU/placa, ventiladores y voltajes ejecutá SPECS como administrador y verificá que el driver PawnIO esté instalado.", Severity.Warning);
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
            g.Add("Estado", "No hay sensores legibles con los permisos actuales. Ejecutá SPECS como administrador y verificá que el driver PawnIO esté instalado.", Severity.Warning);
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
            g.Add($"{TipoSensor(s.SensorType)}: {s.Name}", val, sev);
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
            try { _computer?.Close(); } catch { }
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
