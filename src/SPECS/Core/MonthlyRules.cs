namespace Specs.Core;

/// <summary>Un programa de los que más consumieron en el mes, con sus promedios mientras estuvo entre ellos.</summary>
public sealed record MonthProgram(string Name, double Cpu, double MemoryMb, double Hours);

/// <summary>Un disco en el mes: salud al empezar y al terminar, y terabytes escritos entre el primer y el último dato.</summary>
public sealed record MonthDisk(string Model, double? HealthStart, double? HealthEnd, double? WrittenTb, double? TotalTb);

/// <summary>Capacidad a plena carga (Wh) al empezar y al terminar el mes.</summary>
public sealed record MonthBattery(double StartWh, double EndWh, double DesignWh);

/// <summary>Lo que pasó en un mes. Lo que no se midió queda vacío.</summary>
public sealed class MonthData
{
    public DateTime Month { get; init; }
    public double Hours { get; init; }
    public int Days { get; init; }
    public Stat? Cpu { get; init; }
    public Stat? Ram { get; init; }
    public Stat? CpuTemp { get; init; }
    public Stat? GpuTemp { get; init; }
    /// <summary>El día de la temperatura más alta (procesador o placa de video).</summary>
    public DateTime? HottestDay { get; init; }
    public double HottestTemp { get; init; }
    public IReadOnlyList<MonthProgram> Programs { get; init; } = Array.Empty<MonthProgram>();
    public IReadOnlyList<MonthDisk> Disks { get; init; } = Array.Empty<MonthDisk>();
    public MonthBattery? Battery { get; init; }

    public bool Enough => Days >= MonthlyRules.MinDays && Hours >= MonthlyRules.MinHours;
}

public enum MonthNote
{
    /// <summary>A = horas de este mes, B = del anterior.</summary>
    MoreUse, LessUse,
    /// <summary>A = grados de diferencia.</summary>
    Hotter, Cooler,
    SameTemps,
    /// <summary>A = temperatura media (no hay mes anterior).</summary>
    Temps,
    /// <summary>A = uso medio.</summary>
    CpuRoomy, CpuBusy, MemoryBusy,
    /// <summary>Name = disco, A = salud inicial, B = final.</summary>
    DiskHealth,
    DisksStable,
    /// <summary>A = Wh al empezar, B = al terminar.</summary>
    Battery,
}

public sealed record MonthConclusion(MonthNote Note, double A = 0, double B = 0, string Name = "");

/// <summary>Reglas del resumen mensual, a partir de lo que guarda el historial.</summary>
public static class MonthlyRules
{
    public const int MinDays = 3, MaxConclusions = 5, TopPrograms = 3;
    public const double MinHours = 5;

    public static DateTime MonthOf(DateTime date) => new(date.Year, date.Month, 1);
    public static string Key(DateTime month) => month.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Los meses con datos de uso, el más nuevo primero.</summary>
    public static List<DateTime> Months(IEnumerable<HistoryPoint> points) =>
        points.Select(p => MonthOf(p.Time)).Distinct().OrderByDescending(m => m).ToList();

    public static int MissingDays(MonthData m) => Math.Max(0, MinDays - m.Days);
    public static double MissingHours(MonthData m) => Math.Max(0, MinHours - m.Hours);

    public static MonthData Build(DateTime month, IEnumerable<HistoryPoint> points, IEnumerable<DiskDay> disks, IEnumerable<BatteryDay> battery)
    {
        month = MonthOf(month);
        var mine = points.Where(p => MonthOf(p.Time) == month).ToList();
        DateTime? hottestDay = null;
        double hottest = 0;
        foreach (var p in mine)
            foreach (var t in new[] { p[HistoryMetric.CpuTemp], p[HistoryMetric.GpuTemp] })
                if (t is { } s && (hottestDay is null || s.Max > hottest)) { hottest = s.Max; hottestDay = p.Time.Date; }

        var programs = mine
            .SelectMany(p => p.Programs.Select(g => (g, p.Minutes)))
            .GroupBy(x => x.g.Name)
            .Select(g =>
            {
                double minutes = g.Sum(x => x.Minutes);
                double cpu = g.Sum(x => x.g.Cpu * x.Minutes) / minutes, memory = g.Sum(x => x.g.MemoryMb * x.Minutes) / minutes;
                double io = g.Sum(x => x.g.IoMbPerSec * x.Minutes) / minutes;
                // mismo peso que en el historial: 160 MB de memoria cuentan como 1 % de procesador
                return (Program: new MonthProgram(g.Key, cpu, memory, minutes / 60), Score: (cpu + memory / 160 + io) * minutes);
            })
            .OrderByDescending(x => x.Score).ThenBy(x => x.Program.Name, StringComparer.Ordinal)
            .Take(TopPrograms).Select(x => x.Program).ToList();

        var diskList = disks.Where(d => MonthOf(d.Date) == month).OrderBy(d => d.Date).GroupBy(d => d.Key)
            .Select(g =>
            {
                var health = g.Where(d => d.Health is not null).ToList();
                var written = g.Where(d => d.WrittenTb is not null).ToList();
                double? delta = written.Count > 1 ? written[^1].WrittenTb - written[0].WrittenTb : null;
                return new MonthDisk(g.Last().Model,
                    health.Count > 0 ? health[0].Health : null, health.Count > 0 ? health[^1].Health : null,
                    delta >= 0 ? delta : null,   // un contador que baja es otro disco o una lectura mala
                    written.Count > 0 ? written[^1].WrittenTb : null);
            })
            .Where(d => d.HealthEnd is not null || d.TotalTb is not null)
            .OrderBy(d => d.Model, StringComparer.OrdinalIgnoreCase).ToList();

        var charges = battery.Where(b => MonthOf(b.Date) == month).OrderBy(b => b.Date).ToList();

        return new MonthData
        {
            Month = month,
            Hours = mine.Sum(p => p.Minutes) / 60.0,
            Days = mine.Select(p => p.Time.Date).Distinct().Count(),
            Cpu = HistoryRules.Summary(mine, HistoryMetric.Cpu),
            Ram = HistoryRules.Summary(mine, HistoryMetric.Ram),
            CpuTemp = HistoryRules.Summary(mine, HistoryMetric.CpuTemp),
            GpuTemp = HistoryRules.Summary(mine, HistoryMetric.GpuTemp),
            HottestDay = hottestDay,
            HottestTemp = hottest,
            Programs = programs,
            Disks = diskList,
            Battery = charges.Count > 0 ? new MonthBattery(charges[0].Full / 1000, charges[^1].Full / 1000, charges[^1].Design / 1000) : null,
        };
    }

    /// <summary>Lo más destacable, en orden de interés: como mucho cinco. <paramref name="previous"/> sólo si alcanza.</summary>
    public static List<MonthConclusion> Conclusions(MonthData now, MonthData? previous)
    {
        var list = new List<MonthConclusion>();
        if (!now.Enough) return list;
        if (previous is { Enough: false }) previous = null;

        if (previous is not null && Math.Abs(now.Hours - previous.Hours) > previous.Hours * 0.15)
            list.Add(new(now.Hours > previous.Hours ? MonthNote.MoreUse : MonthNote.LessUse, now.Hours, previous.Hours));

        // la temperatura del procesador; si no se midió, la de la placa de video no la reemplaza
        if (now.CpuTemp is { } temp)
        {
            if (previous?.CpuTemp is { } before)
            {
                double diff = temp.Avg - before.Avg;
                list.Add(Math.Abs(diff) < 3 ? new(MonthNote.SameTemps) : new(diff > 0 ? MonthNote.Hotter : MonthNote.Cooler, Math.Abs(diff)));
            }
            else list.Add(new(MonthNote.Temps, temp.Avg));
        }

        if (now.Cpu is { } cpu)
        {
            if (cpu.Avg < 30) list.Add(new(MonthNote.CpuRoomy, cpu.Avg));
            else if (cpu.Avg >= 70) list.Add(new(MonthNote.CpuBusy, cpu.Avg));
        }
        if (now.Ram is { } ram && ram.Avg >= 80) list.Add(new(MonthNote.MemoryBusy, ram.Avg));

        var lower = now.Disks.Where(d => d.HealthStart - d.HealthEnd >= 1).ToList();
        foreach (var d in lower) list.Add(new(MonthNote.DiskHealth, d.HealthStart!.Value, d.HealthEnd!.Value, d.Model));
        if (lower.Count == 0 && now.Disks.Any(d => d.HealthEnd is not null)) list.Add(new(MonthNote.DisksStable));

        if (now.Battery is { } b && b.StartWh > 0 && Math.Abs(b.EndWh - b.StartWh) >= b.StartWh * 0.02)
            list.Add(new(MonthNote.Battery, b.StartWh, b.EndWh));

        return list.Take(MaxConclusions).ToList();
    }

    /// <summary>
    /// Toca avisar que está el resumen del mes anterior: una sola vez, con datos suficientes.
    /// <paramref name="last"/> es el último mes anunciado.
    /// </summary>
    public static bool ShouldNotify(bool enabled, string last, DateTime today, MonthData previous) =>
        enabled && previous.Month == MonthOf(today).AddMonths(-1) && previous.Enough
        && string.CompareOrdinal(last, Key(previous.Month)) < 0;
}
