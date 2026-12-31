using System.Text.Json;

namespace Specs.Core;

/// <summary>Una toma de medidas. Lo que no se pudo medir queda vacío.</summary>
public sealed class Snapshot
{
    public DateTime Date { get; set; }
    public string Drive { get; set; } = "";
    public string DiskModel { get; set; } = "";
    public long DiskBytes { get; set; }
    public bool? OnBattery { get; set; }
    /// <summary>Uso y temperatura del procesador en reposo, antes de las pruebas.</summary>
    public double? IdleCpu { get; set; }
    public double? IdleTemp { get; set; }
    public double? CpuSingle { get; set; }
    public double? CpuMulti { get; set; }
    public double? RamRead { get; set; }
    public double? RamWrite { get; set; }
    public double? RamCopy { get; set; }
    public double? RamLatency { get; set; }
    public double? SeqRead { get; set; }
    public double? SeqWrite { get; set; }
    public double? RndRead { get; set; }
    public double? RndWrite { get; set; }
}

/// <summary>El antes (con su nota) y, cuando se mide, el después.</summary>
public sealed class Comparison
{
    public string Note { get; set; } = "";
    public Snapshot? Before { get; set; }
    public Snapshot? After { get; set; }
}

public enum Measure { CpuSingle, CpuMulti, RamRead, RamWrite, RamCopy, RamLatency, SeqRead, SeqWrite, RndRead, RndWrite, IdleTemp, IdleCpu }

public enum Verdict { Same, Better, Worse }

/// <summary>Una medida en los dos momentos. <see cref="Change"/> es el porcentaje, o la diferencia en °C o en puntos de uso.</summary>
public sealed record Difference(Measure Measure, double Before, double After, double Change, Verdict Verdict);

/// <summary>Por qué la comparación no es pareja.</summary>
public enum Uneven { OtherDisk, PowerSource, BusyBefore, StartTemperature }

public enum Outcome { Nothing, Same, Better, Worse, Mixed }

/// <summary>Reglas de «Antes y después».</summary>
public static class CompareRules
{
    public const int Max = 20, MaxNote = 120;
    public const double Margin = 5, DiskMargin = 10, TemperatureMargin = 3, BusyPercent = 15, StartTemperatureGap = 8;

    public static bool IsAbsolute(Measure m) => m is Measure.IdleTemp or Measure.IdleCpu;
    private static bool LowerIsBetter(Measure m) => m is Measure.RamLatency or Measure.IdleTemp or Measure.IdleCpu;

    private static double MarginOf(Measure m) => m switch
    {
        Measure.SeqRead or Measure.SeqWrite or Measure.RndRead or Measure.RndWrite => DiskMargin,
        Measure.IdleTemp => TemperatureMargin,
        _ => Margin,
    };

    private static double? Value(Snapshot s, Measure m) => m switch
    {
        Measure.CpuSingle => s.CpuSingle, Measure.CpuMulti => s.CpuMulti,
        Measure.RamRead => s.RamRead, Measure.RamWrite => s.RamWrite, Measure.RamCopy => s.RamCopy, Measure.RamLatency => s.RamLatency,
        Measure.SeqRead => s.SeqRead, Measure.SeqWrite => s.SeqWrite, Measure.RndRead => s.RndRead, Measure.RndWrite => s.RndWrite,
        Measure.IdleTemp => s.IdleTemp, _ => s.IdleCpu,
    };

    /// <summary>La diferencia de cada medida que está en las dos tomas.</summary>
    public static List<Difference> Differences(Snapshot before, Snapshot after)
    {
        var list = new List<Difference>();
        foreach (var m in Enum.GetValues<Measure>())
        {
            if (Value(before, m) is not { } a || Value(after, m) is not { } b) continue;
            // una prueba que falló da cero; en reposo, en cambio, el uso puede ser cero
            if (m != Measure.IdleCpu && (a <= 0 || b <= 0)) continue;
            double change = IsAbsolute(m) ? b - a : (b - a) / a * 100;
            var verdict = Math.Abs(change) <= MarginOf(m) ? Verdict.Same
                : (change > 0) != LowerIsBetter(m) ? Verdict.Better : Verdict.Worse;
            list.Add(new Difference(m, a, b, change, verdict));
        }
        return list;
    }

    public static List<Uneven> Conditions(Snapshot before, Snapshot after)
    {
        var list = new List<Uneven>();
        bool otherModel = before.DiskModel.Length > 0 && after.DiskModel.Length > 0 && before.DiskModel != after.DiskModel;
        bool otherSize = before.DiskBytes > 0 && after.DiskBytes > 0 && before.DiskBytes != after.DiskBytes;
        if (!string.Equals(before.Drive, after.Drive, StringComparison.OrdinalIgnoreCase) || otherModel || otherSize) list.Add(Uneven.OtherDisk);
        if (before.OnBattery is { } a && after.OnBattery is { } b && a != b) list.Add(Uneven.PowerSource);
        if (before.IdleCpu > BusyPercent || after.IdleCpu > BusyPercent) list.Add(Uneven.BusyBefore);
        if (Math.Abs((after.IdleTemp - before.IdleTemp) ?? 0) > StartTemperatureGap) list.Add(Uneven.StartTemperature);
        return list;
    }

    public static (Outcome Outcome, int Better, int Worse, int Total) Conclude(IReadOnlyList<Difference> differences)
    {
        int better = differences.Count(d => d.Verdict == Verdict.Better), worse = differences.Count(d => d.Verdict == Verdict.Worse);
        var outcome = differences.Count == 0 ? Outcome.Nothing
            : better > 0 && worse > 0 ? Outcome.Mixed
            : better > 0 ? Outcome.Better : worse > 0 ? Outcome.Worse : Outcome.Same;
        return (outcome, better, worse, differences.Count);
    }

    // ---------------- archivo ----------------

    /// <summary>Agrega al principio y deja las 20 más nuevas.</summary>
    public static void Add(List<Comparison> list, Comparison item)
    {
        list.Insert(0, item);
        if (list.Count > Max) list.RemoveRange(Max, list.Count - Max);
    }

    public static string CleanNote(string? note)
    {
        var s = new string((note ?? "").Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Trim();
        return s.Length <= MaxNote ? s : s[..MaxNote].TrimEnd();
    }

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static string Write(IEnumerable<Comparison> list) => JsonSerializer.Serialize(list.Take(Max), Options);

    /// <summary>Un archivo dañado o ajeno da una lista vacía o recortada, nunca un error.</summary>
    public static List<Comparison> Read(string json)
    {
        var result = new List<Comparison>();
        try
        {
            foreach (var c in JsonSerializer.Deserialize<List<Comparison?>>(json) ?? new())
            {
                if (c?.Before is null || result.Count >= Max) continue;
                c.Note = CleanNote(c.Note);
                c.Before.Drive ??= ""; c.Before.DiskModel ??= "";
                if (c.After is { } after) { after.Drive ??= ""; after.DiskModel ??= ""; }
                result.Add(c);
            }
        }
        catch (JsonException) { /* archivo dañado: sale lo que se pudo leer; lo anota quien lo carga */ }
        return result;
    }
}
