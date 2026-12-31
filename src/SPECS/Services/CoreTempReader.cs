using System.IO.MemoryMappedFiles;
using System.Text;

namespace Specs.Services;

/// <summary>
/// Fuente alternativa de temperatura del procesador: Core Temp (ALCPU, gratuito) publica sus lecturas en una
/// memoria compartida documentada para otros programas («CoreTempMappingObjectEx»). Si Core Temp está abierto,
/// SPECS OPTIMUS toma de ahí la temperatura de cada núcleo. Sirve cuando el driver PawnIO no se puede instalar
/// (por ejemplo, en algunas notebooks). No hace falta ser administrador para leerla.
/// </summary>
public static class CoreTempReader
{
    // Diseño de la estructura CoreTempSharedData (alineación de 4 bytes), según la documentación de ALCPU.
    private const int OffTjMax = 1024;      // uint[128]
    private const int OffCoreCnt = 1536;    // uint
    private const int OffCpuCnt = 1540;     // uint
    private const int OffTemp = 1544;       // float[256]
    private const int OffName = 2584;       // char[100]
    private const int OffFahrenheit = 2684; // byte
    private const int OffDelta = 2685;      // byte
    private const int MinSize = 2686;

    private static readonly string[] Names = { "CoreTempMappingObjectEx", "CoreTempMappingObject", @"Global\CoreTempMappingObjectEx", @"Global\CoreTempMappingObject" };

    private static DateTime _last = DateTime.MinValue;
    private static CoreTempData? _cache;
    private static readonly object Gate = new();

    /// <summary>Lectura de Core Temp (null si no está abierto). Se consulta como mucho dos veces por segundo.</summary>
    public static CoreTempData? Read()
    {
        lock (Gate)
        {
            if ((DateTime.UtcNow - _last).TotalMilliseconds < 500) return _cache;
            _last = DateTime.UtcNow;
            _cache = null;
            foreach (var name in Names)
            {
                try
                {
                    using var mmf = MemoryMappedFile.OpenExisting(name, MemoryMappedFileRights.Read);
                    using var v = mmf.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
                    if (v.Capacity < MinSize) continue;
                    uint cores = v.ReadUInt32(OffCoreCnt), cpus = v.ReadUInt32(OffCpuCnt);
                    if (cores == 0 || cores > 256 || cpus == 0 || cpus > 128 || cores * cpus > 256) continue;
                    bool fahrenheit = v.ReadByte(OffFahrenheit) == 1, delta = v.ReadByte(OffDelta) == 1;
                    var temps = new List<float>();
                    for (int i = 0; i < cores * cpus; i++)
                    {
                        double t = v.ReadSingle(OffTemp + i * 4);
                        if (fahrenheit) t = delta ? t * 5 / 9 : (t - 32) * 5 / 9;
                        if (delta) t = v.ReadUInt32(OffTjMax + (int)(i / cores) * 4) - t;   // distancia a TjMax → temperatura
                        temps.Add((float)t);
                    }
                    if (temps.Count == 0 || temps.Any(t => float.IsNaN(t) || t < 1 || t > 125)) continue;
                    var bytes = new byte[100];
                    v.ReadArray(OffName, bytes, 0, bytes.Length);
                    string cpu = Encoding.ASCII.GetString(bytes).Split('\0')[0].Trim();
                    _cache = new CoreTempData(temps, cpu);
                    break;
                }
                catch (System.IO.FileNotFoundException) { /* Core Temp no está abierto */ }
                catch (Exception ex) { Specs.Core.Log.Warn($"Core Temp ({name}): {ex.Message}"); }
            }
            return _cache;
        }
    }

    /// <summary>true si Core Temp está abierto y publicando lecturas.</summary>
    public static bool IsRunning => Read() is not null;
}

/// <summary>Temperaturas de cada núcleo según Core Temp (°C).</summary>
public sealed record CoreTempData(IReadOnlyList<float> Cores, string CpuName)
{
    /// <summary>El núcleo más caliente: lo más parecido a la temperatura del encapsulado.</summary>
    public float Max => Cores.Max();
}
