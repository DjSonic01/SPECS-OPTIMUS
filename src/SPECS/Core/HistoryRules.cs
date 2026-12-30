using System.Globalization;
using System.Text;

namespace Specs.Core;

/// <summary>Magnitudes que guarda el historial, en el orden en que van en cada línea.</summary>
public enum HistoryMetric { Cpu, Ram, Disk, Gpu, CpuTemp, GpuTemp }

/// <summary>Promedio y máximo de una magnitud en un tramo (vacío si no hubo lecturas).</summary>
public readonly record struct Stat(double Avg, double Max);

/// <summary>Un programa destacado de un tramo: sólo el nombre visible y sus valores.</summary>
public sealed record HistoryProgram(string Name, double Cpu, double MemoryMb, double IoMbPerSec);

/// <summary>Un tramo del historial: un minuto (o una hora, una vez compactado).</summary>
public sealed class HistoryPoint
{
    public const int Metrics = 6;
    public DateTime Time { get; init; }
    /// <summary>Cuánto tiempo representa: un minuto o una hora.</summary>
    public TimeSpan Span { get; init; } = TimeSpan.FromMinutes(1);
    /// <summary>Cuántos minutos con datos resume.</summary>
    public int Minutes { get; init; } = 1;
    public Stat?[] Values { get; init; } = new Stat?[Metrics];
    public IReadOnlyList<HistoryProgram> Programs { get; init; } = Array.Empty<HistoryProgram>();

    public Stat? this[HistoryMetric m] => Values[(int)m];
}

/// <summary>Junta las lecturas de un mismo minuto.</summary>
public sealed class MinuteAccumulator
{
    private readonly double[] _sum = new double[HistoryPoint.Metrics], _max = new double[HistoryPoint.Metrics];
    private readonly int[] _count = new int[HistoryPoint.Metrics];
    private DateTime? _minute;

    public DateTime? Minute => _minute;

    public static DateTime MinuteOf(DateTime t) => new(t.Year, t.Month, t.Day, t.Hour, t.Minute, 0, t.Kind);

    /// <summary>Suma una lectura. Si empezó otro minuto, devuelve el anterior ya cerrado.</summary>
    public HistoryPoint? Add(DateTime time, IReadOnlyList<double?> values)
    {
        var minute = MinuteOf(time);
        HistoryPoint? closed = null;
        if (_minute is { } m && m != minute) closed = Close();
        _minute = minute;
        for (int i = 0; i < HistoryPoint.Metrics && i < values.Count; i++)
        {
            if (values[i] is not { } v || double.IsNaN(v) || double.IsInfinity(v)) continue;
            _sum[i] += v;
            _max[i] = _count[i] == 0 ? v : Math.Max(_max[i], v);
            _count[i]++;
        }
        return closed;
    }

    /// <summary>Cierra el minuto en curso (null si no hay ninguno).</summary>
    public HistoryPoint? Close()
    {
        if (_minute is not { } m) return null;
        var values = new Stat?[HistoryPoint.Metrics];
        for (int i = 0; i < values.Length; i++)
            if (_count[i] > 0) values[i] = new Stat(_sum[i] / _count[i], _max[i]);
        Reset();
        return new HistoryPoint { Time = m, Values = values };
    }

    public void Reset() { _minute = null; Array.Clear(_sum); Array.Clear(_max); Array.Clear(_count); }
}

/// <summary>Salud de un disco en un día.</summary>
public sealed record DiskDay(DateTime Date, string Key, string Model, double? Health, double? Temperature, double? Hours, double? WrittenTb);

/// <summary>Estado de la batería en un día (capacidades en mWh).</summary>
public sealed record BatteryDay(DateTime Date, double Design, double Full, double? Cycles);

/// <summary>
/// Formato y reglas del historial. Texto plano, una línea por tramo, siempre con cultura invariante. Cada línea
/// termina en «;.»: una línea cortada por un apagón no lo tiene y se saltea.
/// </summary>
public static class HistoryRules
{
    public const int DaysByMinute = 30;
    public const int DaysKept = 365;
    public const int MaxPoints = 800;
    private const string End = ";.";
    private const string TimeFormat = "yyyy-MM-dd'T'HH:mm";
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static string MinuteFile(DateTime day) => "uso-" + day.ToString("yyyyMMdd", Inv) + ".csv";
    public static string HoursFile(int year) => "uso-" + year.ToString("0000", Inv) + "-horas.csv";
    public const string DisksFile = "discos.csv";
    public const string BatteryFile = "bateria.csv";

    public static bool TryParseMinuteFile(string name, out DateTime day)
    {
        day = default;
        return name.Length == 16 && name.StartsWith("uso-", StringComparison.OrdinalIgnoreCase) && name.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)
            && DateTime.TryParseExact(name.Substring(4, 8), "yyyyMMdd", Inv, DateTimeStyles.None, out day);
    }

    public static bool TryParseHoursFile(string name, out int year)
    {
        year = 0;
        return name.Length == 18 && name.StartsWith("uso-", StringComparison.OrdinalIgnoreCase) && name.EndsWith("-horas.csv", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(name.AsSpan(4, 4), NumberStyles.None, Inv, out year);
    }

    /// <summary>Un archivo de minutos de hace más de 30 días se compacta a horas.</summary>
    public static bool ShouldCompact(DateTime day, DateTime today) => day.Date < today.Date.AddDays(-DaysByMinute);
    /// <summary>Lo de hace más de un año se borra.</summary>
    public static bool IsExpired(DateTime time, DateTime today) => time.Date < today.Date.AddDays(-DaysKept);

    // ---------------- líneas ----------------

    private static string Num(double v) => Math.Round(v, 2).ToString(Inv);
    private static string Opt(double? v) => v is { } x ? Num(x) : "";
    private static double? ReadOpt(string s) =>
        double.TryParse(s, NumberStyles.Float, Inv, out var v) && !double.IsNaN(v) && !double.IsInfinity(v) ? v : null;

    /// <summary>Un nombre sin los separadores del formato.</summary>
    public static string Clean(string name)
    {
        var chars = name.Select(c => c is ';' or '|' || char.IsControl(c) ? ' ' : c).ToArray();
        var s = new string(chars).Trim();
        return s.Length <= 80 ? s : s[..80].TrimEnd();
    }

    public static string Write(HistoryPoint p)
    {
        var sb = new StringBuilder(128);
        sb.Append(p.Time.ToString(TimeFormat, Inv)).Append(';').Append(p.Minutes.ToString(Inv));
        for (int i = 0; i < HistoryPoint.Metrics; i++)
        {
            sb.Append(';');
            if (p.Values[i] is { } s) sb.Append(Num(s.Avg)).Append('/').Append(Num(s.Max));
        }
        foreach (var g in p.Programs.Take(3))
            sb.Append(';').Append(Clean(g.Name)).Append('|').Append(Num(g.Cpu)).Append('|').Append(Num(g.MemoryMb)).Append('|').Append(Num(g.IoMbPerSec));
        return sb.Append(End).ToString();
    }

    public static HistoryPoint? Parse(string line, TimeSpan span)
    {
        line = line.TrimEnd('\r');
        if (!line.EndsWith(End, StringComparison.Ordinal)) return null;
        var f = line[..^End.Length].Split(';');
        if (f.Length < 2 + HistoryPoint.Metrics) return null;
        if (!DateTime.TryParseExact(f[0], TimeFormat, Inv, DateTimeStyles.None, out var time)) return null;
        if (!int.TryParse(f[1], NumberStyles.None, Inv, out var minutes) || minutes < 1) return null;
        var values = new Stat?[HistoryPoint.Metrics];
        for (int i = 0; i < values.Length; i++)
        {
            var cell = f[2 + i];
            if (cell.Length == 0) continue;
            var pair = cell.Split('/');
            if (pair.Length != 2 || ReadOpt(pair[0]) is not { } avg || ReadOpt(pair[1]) is not { } max) return null;
            values[i] = new Stat(avg, max);
        }
        var programs = new List<HistoryProgram>();
        foreach (var cell in f.Skip(2 + HistoryPoint.Metrics))
        {
            var x = cell.Split('|');
            if (x.Length != 4 || x[0].Length == 0 || ReadOpt(x[1]) is not { } cpu || ReadOpt(x[2]) is not { } mem || ReadOpt(x[3]) is not { } io) return null;
            programs.Add(new HistoryProgram(x[0], cpu, mem, io));
        }
        return new HistoryPoint { Time = time, Span = span, Minutes = minutes, Values = values, Programs = programs };
    }

    /// <summary>Lee las líneas sanas; si un tramo está repetido, vale el último escrito. Ordenadas por hora.</summary>
    public static List<HistoryPoint> ParseAll(IEnumerable<string> lines, TimeSpan span)
    {
        var map = new SortedDictionary<DateTime, HistoryPoint>();
        foreach (var line in lines)
            if (Parse(line, span) is { } p) map[p.Time] = p;
        return map.Values.ToList();
    }

    public static string Write(DiskDay d) => string.Join(";", d.Date.ToString("yyyy-MM-dd", Inv), Clean(d.Key), Clean(d.Model),
        Opt(d.Health), Opt(d.Temperature), Opt(d.Hours), Opt(d.WrittenTb)) + End;

    public static DiskDay? ParseDisk(string line)
    {
        line = line.TrimEnd('\r');
        if (!line.EndsWith(End, StringComparison.Ordinal)) return null;
        var f = line[..^End.Length].Split(';');
        if (f.Length != 7 || f[1].Length == 0 || !DateTime.TryParseExact(f[0], "yyyy-MM-dd", Inv, DateTimeStyles.None, out var date)) return null;
        return new DiskDay(date, f[1], f[2], ReadOpt(f[3]), ReadOpt(f[4]), ReadOpt(f[5]), ReadOpt(f[6]));
    }

    public static string Write(BatteryDay b) => string.Join(";", b.Date.ToString("yyyy-MM-dd", Inv), Num(b.Design), Num(b.Full), Opt(b.Cycles)) + End;

    public static BatteryDay? ParseBattery(string line)
    {
        line = line.TrimEnd('\r');
        if (!line.EndsWith(End, StringComparison.Ordinal)) return null;
        var f = line[..^End.Length].Split(';');
        if (f.Length != 4 || !DateTime.TryParseExact(f[0], "yyyy-MM-dd", Inv, DateTimeStyles.None, out var date)) return null;
        if (ReadOpt(f[1]) is not { } design || ReadOpt(f[2]) is not { } full || design <= 0 || full <= 0) return null;
        return new BatteryDay(date, design, full, ReadOpt(f[3]));
    }

    // ---------------- resumen ----------------

    /// <summary>Resume varios tramos en uno: promedio según los minutos de cada uno, máximo de máximos.</summary>
    public static HistoryPoint Merge(IReadOnlyList<HistoryPoint> points, DateTime time, TimeSpan span)
    {
        var values = new Stat?[HistoryPoint.Metrics];
        for (int i = 0; i < values.Length; i++)
        {
            double sum = 0, max = double.MinValue;
            int n = 0;
            foreach (var p in points)
                if (p.Values[i] is { } s) { sum += s.Avg * p.Minutes; n += p.Minutes; max = Math.Max(max, s.Max); }
            if (n > 0) values[i] = new Stat(sum / n, max);
        }
        int minutes = points.Sum(p => p.Minutes);
        var programs = points
            .SelectMany(p => p.Programs.Select(g => (g, weight: p.Minutes)))
            .GroupBy(x => x.g.Name)
            .Select(g => new HistoryProgram(g.Key, g.Sum(x => x.g.Cpu * x.weight) / minutes,
                g.Sum(x => x.g.MemoryMb * x.weight) / minutes, g.Sum(x => x.g.IoMbPerSec * x.weight) / minutes))
            .OrderByDescending(g => g.Cpu + g.MemoryMb / 160 + g.IoMbPerSec)   // 160 MB pesan como 1 % de procesador
            .Take(3).ToList();
        return new HistoryPoint { Time = time, Span = span, Minutes = Math.Max(1, minutes), Values = values, Programs = programs };
    }

    public static List<HistoryPoint> CompactToHours(IEnumerable<HistoryPoint> minutes) => minutes
        .GroupBy(p => new DateTime(p.Time.Year, p.Time.Month, p.Time.Day, p.Time.Hour, 0, 0))
        .OrderBy(g => g.Key)
        .Select(g => Merge(g.ToList(), g.Key, TimeSpan.FromHours(1)))
        .ToList();

    /// <summary>Como mucho <paramref name="maxPoints"/> puntos entre <paramref name="from"/> y <paramref name="to"/>.</summary>
    public static List<HistoryPoint> Reduce(IReadOnlyList<HistoryPoint> points, DateTime from, DateTime to, int maxPoints = MaxPoints)
    {
        var inside = points.Where(p => p.Time + p.Span > from && p.Time <= to).ToList();
        if (inside.Count <= maxPoints) return inside;
        long width = Math.Max(1, (to - from).Ticks / maxPoints + 1);
        return inside
            .GroupBy(p => Math.Clamp((p.Time - from).Ticks / width, 0, maxPoints - 1))
            .OrderBy(g => g.Key)
            // cada punto reducido queda al comienzo de su tramo y «dura» lo que el tramo: así los huecos siguen viéndose
            .Select(g => Merge(g.ToList(), from.AddTicks(g.Key * width), TimeSpan.FromTicks(Math.Max(width, g.Max(p => p.Span.Ticks)))))
            .ToList();
    }

    /// <summary>
    /// Parte la serie donde faltan datos: un salto mayor que lo que dura un punto y medio es un hueco y se dibuja
    /// como hueco. Devuelve los tramos como índices (primero, último).
    /// </summary>
    public static List<(int First, int Last)> Segments(IReadOnlyList<(DateTime Time, TimeSpan Span)> points)
    {
        var list = new List<(int, int)>();
        if (points.Count == 0) return list;
        int first = 0;
        for (int i = 1; i < points.Count; i++)
        {
            var allowed = points[i - 1].Span > points[i].Span ? points[i - 1].Span : points[i].Span;
            if (points[i].Time - points[i - 1].Time > allowed * 1.5)
            {
                list.Add((first, i - 1));
                first = i;
            }
        }
        list.Add((first, points.Count - 1));
        return list;
    }

    /// <summary>Promedio y máximo de una magnitud en todo lo que se muestra.</summary>
    public static Stat? Summary(IEnumerable<HistoryPoint> points, HistoryMetric metric)
    {
        double sum = 0, max = double.MinValue;
        int n = 0;
        foreach (var p in points)
            if (p[metric] is { } s) { sum += s.Avg * p.Minutes; n += p.Minutes; max = Math.Max(max, s.Max); }
        return n > 0 ? new Stat(sum / n, max) : null;
    }
}
