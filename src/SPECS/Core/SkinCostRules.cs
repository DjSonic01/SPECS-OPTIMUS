namespace Specs.Core;

/// <summary>De menor a mayor consumo.</summary>
public enum SkinCostLevel { VeryLow, Low, Medium, High }

/// <summary>Qué skins se miden: las de todas las categorías, las de una, o favoritas y la que está puesta.</summary>
public readonly record struct SkinCandidate(string Name, string Category, bool Favorite, bool Animated);

/// <summary>Lo medido de una skin: porcentaje del procesador completo y, si se pudo leer, de la placa de video.</summary>
public readonly record struct SkinCost(string Skin, double Cpu, double? Gpu)
{
    // con esto en procesador o en placa de video, el consumo ya es «Alto»
    public const double HighCpu = 7, HighGpu = 25;

    /// <summary>Lo que pesa: el más exigido de los dos, respecto de su tope.</summary>
    public double Weight => Math.Max(Cpu / HighCpu, (Gpu ?? 0) / HighGpu);

    public SkinCostLevel Level => Weight < 0.15 ? SkinCostLevel.VeryLow : Weight < 0.45 ? SkinCostLevel.Low
        : Weight < 1 ? SkinCostLevel.Medium : SkinCostLevel.High;
}

public static class SkinCostRules
{
    /// <summary>Segundos para que la skin se asiente y segundos que se mide.</summary>
    public const int SettleSeconds = 2, MeasureSeconds = 6;

    public const string Mine = "Las que uso";

    /// <summary>Las que se van a medir, en el orden recibido. Las quietas no se miden.</summary>
    public static List<string> Pick(string scope, IEnumerable<SkinCandidate> skins, string current)
        => skins.Where(s => s.Animated && (scope == SkinRules.All || (scope == Mine ? s.Favorite || s.Name == current : s.Category == scope)))
                .Select(s => s.Name).ToList();

    public static TimeSpan Estimate(int skins) => TimeSpan.FromSeconds(skins * (SettleSeconds + MeasureSeconds));

    /// <summary>Procesador usado en el intervalo, como parte de todo el equipo (0–100).</summary>
    public static double CpuPercent(TimeSpan used, TimeSpan elapsed, int processors)
        => elapsed <= TimeSpan.Zero || processors <= 0 ? 0 : Math.Clamp(used / elapsed / processors * 100, 0, 100);

    /// <summary>Promedio de las lecturas; sin ninguna de la placa de video, queda sin dato.</summary>
    public static SkinCost Average(string skin, IReadOnlyCollection<double> cpu, IReadOnlyCollection<double> gpu)
        => new(skin, cpu.Count > 0 ? cpu.Average() : 0, gpu.Count > 0 ? Math.Clamp(gpu.Average(), 0, 100) : null);

    public static IEnumerable<SkinCost> Sort(IEnumerable<SkinCost> costs)
        => costs.OrderBy(c => c.Weight).ThenBy(c => c.Cpu).ThenBy(c => c.Skin, StringComparer.CurrentCulture);

    /// <summary>La palabra, en español (se traduce al mostrarla).</summary>
    public static string Word(SkinCostLevel level) => level switch
    {
        SkinCostLevel.VeryLow => "Muy bajo",
        SkinCostLevel.Low => "Bajo",
        SkinCostLevel.Medium => "Medio",
        _ => "Alto",
    };
}
