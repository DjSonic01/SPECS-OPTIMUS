using System.Globalization;
using Specs.Core;

int total = 0, fails = 0;
void Check(bool ok, string what) { total++; if (!ok) fails++; Console.WriteLine($"{(ok ? "OK  " : "FAIL")} {what}"); }
void Eq<T>(T got, T want, string what) => Check(EqualityComparer<T>.Default.Equals(got, want), $"{what}: {got}" + (EqualityComparer<T>.Default.Equals(got, want) ? "" : $" (esperado {want})"));

// con una cultura de coma decimal: los archivos igual salen con punto
CultureInfo.CurrentCulture = new CultureInfo("es-AR");

static DateTime D(int mo, int d, int h = 0, int mi = 0, int s = 0) => new(2026, mo, d, h, mi, s);
static double?[] V(double? cpu, double? ram = null, double? temp = null) => new[] { cpu, ram, null, null, temp, null };
static HistoryPoint P(DateTime t, double cpu, double max, int minutes = 1, params HistoryProgram[] programs)
{
    var values = new Stat?[HistoryPoint.Metrics];
    values[0] = new Stat(cpu, max);
    return new HistoryPoint { Time = t, Values = values, Minutes = minutes, Programs = programs };
}

// ---------------- acumular por minuto ----------------
var acc = new MinuteAccumulator();
Check(acc.Add(D(12, 30, 10, 0, 1), V(10, 50)) is null, "la primera lectura no cierra nada");
Check(acc.Add(D(12, 30, 10, 0, 31), V(30, 50, 70)) is null, "mismo minuto");
var closed = acc.Add(D(12, 30, 10, 1, 1), V(99))!;
Eq(closed.Time, D(12, 30, 10, 0), "hora del minuto cerrado");
Eq(closed[HistoryMetric.Cpu], new Stat(20, 30), "promedio y máximo");
Eq(closed[HistoryMetric.CpuTemp], new Stat(70, 70), "una sola lectura de temperatura");
Check(closed[HistoryMetric.Gpu] is null, "sin lecturas queda vacío");
Eq(acc.Close()![HistoryMetric.Cpu], new Stat(99, 99), "cierre al salir");
Check(acc.Close() is null, "sin minuto en curso no hay nada");
acc.Add(D(12, 30, 11, 0), V(double.NaN));
Check(acc.Close()![HistoryMetric.Cpu] is null, "NaN no cuenta");

// ---------------- líneas ----------------
var full = new HistoryPoint
{
    Time = D(12, 30, 9, 5),
    Values = new Stat?[] { new(12.5, 40), new(61.2, 62), new(3, 90), null, new(55.5, 71), null },
    Programs = new[] { new HistoryProgram("Google Chrome", 8.5, 1200.25, 0.5), new HistoryProgram("Juego; con | barras\n", 3, 10, 0) },
};
var line = HistoryRules.Write(full);
Check(line.Contains("12.5/40") && line.EndsWith(";."), "punto decimal y terminador: " + line);
var back = HistoryRules.Parse(line, TimeSpan.FromMinutes(1))!;
Eq(back.Time, full.Time, "ida y vuelta: hora");
Eq(back[HistoryMetric.Ram], new Stat(61.2, 62), "ida y vuelta: RAM");
Check(back[HistoryMetric.Gpu] is null, "ida y vuelta: vacío");
Eq(back.Programs.Count, 2, "ida y vuelta: programas");
Eq(back.Programs[0], full.Programs[0], "ida y vuelta: primer programa");
Eq(back.Programs[1].Name, "Juego  con   barras", "el nombre pierde los separadores");
Check(HistoryRules.Parse(line + "\r", TimeSpan.FromMinutes(1)) is not null, "con fin de línea de Windows");
Check(Enumerable.Range(0, line.Length).All(n => HistoryRules.Parse(line[..n], TimeSpan.FromMinutes(1)) is null), "una línea cortada en cualquier punto se saltea");
foreach (var bad in new[] { "", "basura;.", "2026-13-40T99:99;1;;;;;;;.", "2026-12-30T10:00;x;;;;;;;.", "2026-12-30T10:00;1;a/b;;;;;;.", "2026-12-30T10:00;1;;;;;;;prog|1|2;." })
    Check(HistoryRules.Parse(bad, TimeSpan.FromMinutes(1)) is null, $"línea dañada «{bad}»");
var parsed = HistoryRules.ParseAll(new[] { HistoryRules.Write(P(D(12, 30, 10, 1), 5, 5)), "roto", HistoryRules.Write(P(D(12, 30, 10, 0), 1, 1)), HistoryRules.Write(P(D(12, 30, 10, 1), 7, 9)) }, TimeSpan.FromMinutes(1));
Eq(parsed.Count, 2, "se saltean las dañadas y no hay tramos repetidos");
Eq(parsed[0].Time, D(12, 30, 10, 0), "ordenadas");
Eq(parsed[1][HistoryMetric.Cpu], new Stat(7, 9), "vale lo último escrito");

// ---------------- compactar y retener ----------------
var today = D(12, 30);
Check(!HistoryRules.ShouldCompact(D(11, 30), today), "30 días: sigue por minuto");
Check(HistoryRules.ShouldCompact(D(11, 29), today), "31 días: a horas");
Check(!HistoryRules.IsExpired(today.AddDays(-365), today), "un año justo: se queda");
Check(HistoryRules.IsExpired(today.AddDays(-366), today), "más de un año: se borra");
Eq(HistoryRules.MinuteFile(D(1, 5)), "uso-20260105.csv", "archivo del día");
Eq(HistoryRules.HoursFile(2026), "uso-2026-horas.csv", "archivo de horas");
Check(HistoryRules.TryParseMinuteFile("uso-20260105.csv", out var fd) && fd == D(1, 5), "nombre de día");
Check(HistoryRules.TryParseHoursFile("uso-2026-horas.csv", out var fy) && fy == 2026, "nombre de horas");
Check(!HistoryRules.TryParseMinuteFile("uso-2026-horas.csv", out _) && !HistoryRules.TryParseMinuteFile("discos.csv", out _) && !HistoryRules.TryParseHoursFile("uso-20260105.csv", out _), "otros nombres no");

var a1 = new HistoryProgram("A", 10, 100, 1);
var hours = HistoryRules.CompactToHours(new[] { P(D(10, 1, 10, 5), 10, 20, 1, a1), P(D(10, 1, 10, 6), 30, 90), P(D(10, 1, 11, 0), 50, 60) });
Eq(hours.Count, 2, "dos horas");
Eq(hours[0].Time, D(10, 1, 10), "al comienzo de la hora");
Eq(hours[0].Span, TimeSpan.FromHours(1), "dura una hora");
Eq(hours[0].Minutes, 2, "recuerda cuántos minutos resume");
Eq(hours[0][HistoryMetric.Cpu], new Stat(20, 90), "promedio y máximo de la hora");
Eq(hours[0].Programs[0], new HistoryProgram("A", 5, 50, 0.5), "programa promediado en la hora");
Eq(HistoryRules.Merge(new[] { P(D(1, 1), 10, 10, 3), P(D(1, 2), 50, 50, 1) }, D(1, 1), TimeSpan.FromDays(2))[HistoryMetric.Cpu], new Stat(20, 50), "el promedio pesa los minutos");
var many = new[] { P(D(1, 1), 0, 0, 1, a1, new("B", 1, 1, 0), new("C", 2, 1, 0), new("D", 90, 1, 0)) };
Eq(string.Join(",", HistoryRules.Merge(many, D(1, 1), TimeSpan.FromHours(1)).Programs.Select(p => p.Name)), "D,A,C", "quedan los tres que más pesan");

// ---------------- reducir y huecos ----------------
var month = Enumerable.Range(0, 30 * 24 * 60).Select(i => P(D(11, 1).AddMinutes(i), i == 12345 ? 100 : 10, i == 12345 ? 100 : 12)).ToList();
var reduced = HistoryRules.Reduce(month, D(11, 1), D(12, 1));
Check(reduced.Count <= HistoryRules.MaxPoints && reduced.Count > 700, $"30 días en {reduced.Count} puntos");
Eq(reduced.Max(p => p[HistoryMetric.Cpu]!.Value.Max), 100d, "el pico no se pierde al reducir");
Eq(HistoryRules.Segments(reduced.Select(p => (p.Time, p.Span)).ToList()).Count, 1, "sin huecos falsos al reducir");
var holed = month.Where(p => p.Time < D(11, 10) || p.Time >= D(11, 12)).ToList();
Eq(HistoryRules.Segments(HistoryRules.Reduce(holed, D(11, 1), D(12, 1)).Select(p => (p.Time, p.Span)).ToList()).Count, 2, "dos días sin datos se ven como hueco");
Eq(HistoryRules.Reduce(month.Take(100).ToList(), D(11, 1), D(11, 2)).Count, 100, "pocos puntos: tal cual");
Eq(HistoryRules.Reduce(month.Take(100).ToList(), D(11, 1, 1), D(11, 2)).Count, 40, "fuera del período no entra");
var min = TimeSpan.FromMinutes(1);
var hour = TimeSpan.FromHours(1);
var segs = HistoryRules.Segments(new[] { (D(1, 1, 10, 0), min), (D(1, 1, 10, 1), min), (D(1, 1, 10, 3), min), (D(1, 1, 10, 4), min) });
Eq(string.Join(" ", segs), "(0, 1) (2, 3)", "falta un minuto: hueco");
Eq(HistoryRules.Segments(new[] { (D(1, 1, 10), hour), (D(1, 1, 11), hour), (D(1, 1, 12), min), (D(1, 1, 12, 1), min) }).Count, 1, "de horas a minutos sin hueco falso");
Eq(HistoryRules.Segments(Array.Empty<(DateTime, TimeSpan)>()).Count, 0, "sin puntos");
Eq(HistoryRules.Summary(new[] { P(D(1, 1), 10, 80, 3), P(D(1, 2), 50, 50) }, HistoryMetric.Cpu), new Stat(20, 80), "resumen del período");
Check(HistoryRules.Summary(Array.Empty<HistoryPoint>(), HistoryMetric.Cpu) is null, "resumen sin datos");

// ---------------- discos y batería ----------------
var disk = new DiskDay(D(12, 30), "0123456789abcdef", "Disco; raro", 97.5, null, 1234, 12.34);
var disk2 = HistoryRules.ParseDisk(HistoryRules.Write(disk))!;
Eq(disk2, disk with { Model = "Disco  raro" }, "disco ida y vuelta");
Check(HistoryRules.ParseDisk("2026-12-30;x;y;1") is null, "disco cortado");
var bat = new BatteryDay(D(12, 30), 50000, 43210.5, null);
Eq(HistoryRules.ParseBattery(HistoryRules.Write(bat)), bat, "batería ida y vuelta");
Check(HistoryRules.ParseBattery("2026-12-30;0;100;;.") is null, "batería sin capacidad de diseño");
var key = DiskHealthRules.Key(" wd-123 ", "Disco X", "100");
Check(key.Length == 16 && key.All(Uri.IsHexDigit) && !key.Contains("123456"), "clave resumida: " + key);
Eq(DiskHealthRules.Key("WD-123", "disco x", "999"), key, "la clave no depende de mayúsculas ni espacios");
Check(DiskHealthRules.Key("WD-124", "Disco X", "100") != key, "otra serie, otro disco");
Check(DiskHealthRules.Key("", "Disco X", "100") != DiskHealthRules.Key("", "Disco X", "200"), "sin serie cuenta el tamaño");

// ---------------- consumo por programa ----------------
const string Win = @"C:\Windows";
static ProcessUsage Pr(int pid, string name, string path = "", string desc = "", double cpu = 0, long mem = 0, double io = 0, Dictionary<string, double>? gpu = null)
    => new() { Pid = pid, Name = name, Path = path, Description = desc, Cpu = cpu, MemoryBytes = mem, IoBytesPerSec = io, GpuEngines = gpu };
const long GB = 1L << 30;
var groups = ProgramUsageRules.Group(new[]
{
    Pr(1, "chrome.exe", @"C:\Program Files\Chrome\chrome.exe", "Google Chrome", 10, GB, 100, new() { ["3D"] = 20, ["VideoDecode"] = 5 }),
    Pr(2, "chrome.exe", @"c:\program files\chrome\CHROME.EXE", "Google Chrome", 5, GB, 50, new() { ["3D"] = 15, ["VideoDecode"] = 30 }),
    Pr(3, "svchost.exe", @"C:\Windows\System32\svchost.exe", "Proceso de host", 1, 100),
    Pr(4, "svchost.exe", "", "", 2, 200),
    Pr(5, "explorer.exe", @"C:\Windows\explorer.exe", "Explorador de Windows"),
    Pr(6, "System"),
    Pr(7, "cosa.exe"),
    Pr(8, "falso.exe", @"C:\WindowsFalso\falso.exe"),
}, Win);
Eq(groups.Count, 6, "se agrupa por ejecutable");
var chrome = groups.Single(g => g.Name == "Google Chrome");
Eq(chrome.Processes, 2, "dos procesos del mismo programa");
Eq(chrome.Cpu, 15d, "suma de procesador");
Eq(chrome.MemoryBytes, 2 * GB, "suma de memoria");
Eq(chrome.Gpu, 35d, "GPU: se suma por motor y se toma el mayor");
Check(!chrome.IsWindows, "Chrome no es de Windows");
var svc = groups.Single(g => g.Name == ProgramUsageRules.ServicesName);
Eq(svc.Processes, 2, "los svchost van juntos");
Check(svc.IsWindows && groups.Single(g => g.Name == "Explorador de Windows").IsWindows && groups.Single(g => g.Name == "System").IsWindows, "lo de Windows se marca");
Check(!groups.Single(g => g.Name == "cosa").IsWindows, "sin ruta y desconocido: no es de Windows");
Check(!groups.Single(g => g.Name == "falso").IsWindows, "C:\\WindowsFalso no es la carpeta de Windows");
Check(ProgramUsageRules.TryParseGpuInstance("pid_1234_luid_0x00000000_0x0000D0C1_phys_0_eng_3_engtype_VideoDecode", out var gp, out var ge) && gp == 1234 && ge == "VideoDecode", "instancia de GPU");
Check(!ProgramUsageRules.TryParseGpuInstance("_Total", out _, out _) && !ProgramUsageRules.TryParseGpuInstance("pid_x_engtype_3D", out _, out _) && !ProgramUsageRules.TryParseGpuInstance("pid_5_engtype_", out _, out _), "instancias raras no");

static ProgramUsage G(string name, double cpu = 0, long mem = 0, double io = 0, double gpu = 0)
    => new() { Key = name.ToLowerInvariant(), Name = name, Cpu = cpu, MemoryBytes = mem, IoBytesPerSec = io, Gpu = gpu };
var list = new[] { G("uno", 50, GB), G("dos", 1, 8 * GB), G("tres", 0, GB, 50e6), G("cuatro", 0, 100, 0, 90), G("nada") };
Eq(ProgramUsageRules.Sort(list, ProgramColumn.Cpu)[0].Name, "uno", "orden por procesador");
Eq(ProgramUsageRules.Sort(list, ProgramColumn.Memory)[0].Name, "dos", "orden por memoria");
Eq(ProgramUsageRules.Sort(list, ProgramColumn.Disk)[0].Name, "tres", "orden por disco");
Eq(ProgramUsageRules.Sort(list, ProgramColumn.Gpu)[0].Name, "cuatro", "orden por placa de video");
Eq(string.Join(",", ProgramUsageRules.Top(list, 3, 16 * GB, 90).Select(p => p.Name)), "tres,cuatro,uno", "los tres por peso combinado");
Eq(ProgramUsageRules.Top(Array.Empty<ProgramUsage>(), 3, GB, 0).Count, 0, "sin programas");

UsageNoticeKind Kind(double cpu, long used, double busy, params ProgramUsage[] p) => ProgramUsageRules.Evaluate(p, cpu, used, 16 * GB, busy).Kind;
Eq(Kind(10, 14 * GB, 0, G("a", 0, 4 * GB)), UsageNoticeKind.Memory, "memoria 87 % y un programa con 25 %");
Eq(Kind(10, 14 * GB, 0, G("a", 0, 3 * GB)), UsageNoticeKind.None, "nadie explica la memoria");
Eq(Kind(10, 13 * GB, 0, G("a", 0, 8 * GB)), UsageNoticeKind.None, "memoria 81 %: no es problema");
Eq(Kind(80, 0, 0, G("a", 40)), UsageNoticeKind.Cpu, "procesador al límite justo");
Eq(Kind(95, 0, 0, G("a", 39)), UsageNoticeKind.None, "procesador repartido");
Eq(Kind(0, 0, 90, G("a", io: 30e6), G("b", io: 10e6)), UsageNoticeKind.Disk, "disco ocupado");
Eq(Kind(0, 0, 90, G("a", io: 1000)), UsageNoticeKind.None, "actividad insignificante no explica el disco");
Eq(Kind(0, 0, 90, G("a", io: 3e6), G("b", io: 3e6), G("c", io: 3e6)), UsageNoticeKind.None, "disco repartido");
Eq(Kind(100, (long)(13.7 * GB), 0, G("a", 90, 5 * GB)), UsageNoticeKind.Cpu, "gana el más grave");

var hold = new NoticeHold();
var cpuNotice = new UsageNotice(UsageNoticeKind.Cpu, "a", "A");
Eq(hold.Push(cpuNotice), UsageNotice.None, "una muestra no alcanza");
Eq(hold.Push(cpuNotice), UsageNotice.None, "dos tampoco");
Eq(hold.Push(cpuNotice), cpuNotice, "tres sí");
Eq(hold.Push(UsageNotice.None), cpuNotice, "no se va al primer respiro");
Eq(hold.Push(cpuNotice), cpuNotice, "sigue");
hold.Push(UsageNotice.None); hold.Push(UsageNotice.None);
Eq(hold.Push(UsageNotice.None), UsageNotice.None, "tres muestras normales lo quitan");

// ---------------- temperaturas por segundos ----------------
foreach (var step in new[] { 1, 2, 5 })
{
    var heat = new HeatTimer();
    var told = new List<int>();
    for (int t = 0; t <= 40; t += step) if (heat.Push(95, 90, D(1, 1).AddSeconds(t))) told.Add(t);
    Eq(string.Join(",", told), "10", $"avisa una vez a los 10 s con lecturas cada {step} s");
}
var h2 = new HeatTimer();
h2.Push(95, 90, D(1, 1)); h2.Push(95, 90, D(1, 1).AddSeconds(5)); h2.Push(80, 90, D(1, 1).AddSeconds(7));
Check(!h2.Push(95, 90, D(1, 1).AddSeconds(10)), "si baja, empieza de nuevo");
Check(!h2.Push(95, 90, D(1, 1).AddSeconds(15)) && h2.Push(95, 90, D(1, 1).AddSeconds(20)), "y avisa 10 s después");
var h3 = new HeatTimer();
h3.Push(95, 90, D(1, 1));
Check(!h3.Push(95, 90, D(1, 1).AddHours(1)), "después de una suspensión no avisa de golpe");
Check(!new HeatTimer().Push(null, 90, D(1, 1)), "sin lectura no hay aviso");

Console.WriteLine($"\n{total - fails}/{total} pruebas OK");
return fails == 0 ? 0 : 1;
