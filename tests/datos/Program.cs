using Specs.Core;

int total = 0, fails = 0;
void Check(bool ok, string what) { total++; if (!ok) fails++; Console.WriteLine($"{(ok ? "OK  " : "FAIL")} {what}"); }
void Eq<T>(T got, T want, string what) => Check(EqualityComparer<T>.Default.Equals(got, want), $"{what}: {got}" + (EqualityComparer<T>.Default.Equals(got, want) ? "" : $" (esperado {want})"));

// ---------------- antes y después ----------------
static Snapshot Base() => new()
{
    Date = new DateTime(2026, 12, 1, 10, 0, 0), Drive = "C:\\", DiskModel = "SSD", DiskBytes = 1000, OnBattery = false,
    IdleCpu = 4, IdleTemp = 40, CpuSingle = 1000, CpuMulti = 6000, RamRead = 20, RamWrite = 15, RamCopy = 25, RamLatency = 80,
    SeqRead = 500, SeqWrite = 400, RndRead = 40, RndWrite = 80,
};
Difference D(Snapshot a, Snapshot b, Measure m) => CompareRules.Differences(a, b).Single(d => d.Measure == m);

var before = Base();
var same = CompareRules.Differences(before, Base());
Eq(same.Count, 12, "doce medidas");
Check(same.All(d => d.Verdict == Verdict.Same), "lo mismo dos veces no cambia");
Eq(CompareRules.Conclude(same).Outcome, Outcome.Same, "conclusión: sin cambio");

Snapshot With(Action<Snapshot> change) { var s = Base(); change(s); return s; }
Eq(D(before, With(s => s.CpuSingle = 1050), Measure.CpuSingle).Verdict, Verdict.Same, "+5 % de CPU: sin cambio");
Eq(D(before, With(s => s.CpuSingle = 1060), Measure.CpuSingle).Verdict, Verdict.Better, "+6 % de CPU: mejor");
Eq(D(before, With(s => s.CpuMulti = 5600), Measure.CpuMulti).Verdict, Verdict.Worse, "-6,7 % de CPU: peor");
Eq(D(before, With(s => s.RamRead = 22), Measure.RamRead).Change, 10.0, "cambio en porcentaje");
Eq(D(before, With(s => s.RamLatency = 90), Measure.RamLatency).Verdict, Verdict.Worse, "más latencia es peor");
Eq(D(before, With(s => s.RamLatency = 70), Measure.RamLatency).Verdict, Verdict.Better, "menos latencia es mejor");
Eq(D(before, With(s => s.SeqRead = 550), Measure.SeqRead).Verdict, Verdict.Same, "+10 % de disco: sin cambio");
Eq(D(before, With(s => s.SeqWrite = 445), Measure.SeqWrite).Verdict, Verdict.Better, "+11 % de disco: mejor");
Eq(D(before, With(s => s.RndRead = 35), Measure.RndRead).Verdict, Verdict.Worse, "-12 % de disco: peor");
Eq(D(before, With(s => s.IdleTemp = 43), Measure.IdleTemp).Verdict, Verdict.Same, "3 °C: sin cambio");
Eq(D(before, With(s => s.IdleTemp = 44), Measure.IdleTemp).Verdict, Verdict.Worse, "4 °C más: peor");
Eq(D(before, With(s => s.IdleTemp = 36), Measure.IdleTemp).Change, -4.0, "la temperatura cambia en grados");
Eq(D(before, With(s => s.IdleCpu = 9), Measure.IdleCpu).Verdict, Verdict.Same, "5 puntos de uso: sin cambio");
Eq(D(before, With(s => s.IdleCpu = 12), Measure.IdleCpu).Verdict, Verdict.Worse, "8 puntos más de uso: peor");
Eq(D(With(s => s.IdleCpu = 0), before, Measure.IdleCpu).Change, 4.0, "un reposo de 0 % también cuenta");

Check(!CompareRules.Differences(before, With(s => s.SeqRead = 0)).Any(d => d.Measure == Measure.SeqRead), "una prueba que falló (cero) no se compara");
Check(!CompareRules.Differences(before, With(s => s.IdleTemp = null)).Any(d => d.Measure == Measure.IdleTemp), "sin temperatura no se compara");
Eq(CompareRules.Conclude(CompareRules.Differences(new Snapshot(), new Snapshot())).Outcome, Outcome.Nothing, "sin medidas");

var better = CompareRules.Conclude(CompareRules.Differences(before, With(s => { s.CpuSingle = 1200; s.SeqRead = 900; })));
Eq((better.Outcome, better.Better, better.Worse, better.Total), (Outcome.Better, 2, 0, 12), "mejor en dos");
Eq(CompareRules.Conclude(CompareRules.Differences(before, With(s => s.CpuSingle = 800))).Outcome, Outcome.Worse, "peor");
Eq(CompareRules.Conclude(CompareRules.Differences(before, With(s => { s.CpuSingle = 800; s.RamRead = 30; }))).Outcome, Outcome.Mixed, "de todo");

Eq(CompareRules.Conditions(before, Base()).Count, 0, "mismas condiciones");
Check(CompareRules.Conditions(before, With(s => s.Drive = "D:\\")).SequenceEqual(new[] { Uneven.OtherDisk }), "otra unidad");
Check(CompareRules.Conditions(before, With(s => s.DiskModel = "Otro")).SequenceEqual(new[] { Uneven.OtherDisk }), "otro disco en la misma letra");
Check(CompareRules.Conditions(before, With(s => s.DiskBytes = 2000)).SequenceEqual(new[] { Uneven.OtherDisk }), "otro tamaño");
Eq(CompareRules.Conditions(before, With(s => { s.Drive = "c:\\"; s.DiskModel = ""; s.DiskBytes = 0; })).Count, 0, "lo que no se sabe no cuenta como distinto");
Check(CompareRules.Conditions(before, With(s => s.OnBattery = true)).SequenceEqual(new[] { Uneven.PowerSource }), "batería contra cargador");
Eq(CompareRules.Conditions(before, With(s => s.OnBattery = null)).Count, 0, "sin saber la alimentación");
Eq(CompareRules.Conditions(before, With(s => s.IdleCpu = 15)).Count, 0, "15 % justo es reposo");
Check(CompareRules.Conditions(before, With(s => s.IdleCpu = 16)).SequenceEqual(new[] { Uneven.BusyBefore }), "ocupado después");
Check(CompareRules.Conditions(With(s => s.IdleCpu = 40), before).SequenceEqual(new[] { Uneven.BusyBefore }), "ocupado antes");
Eq(CompareRules.Conditions(before, With(s => s.IdleTemp = 48)).Count, 0, "8 °C de diferencia se aceptan");
Check(CompareRules.Conditions(before, With(s => s.IdleTemp = 31)).SequenceEqual(new[] { Uneven.StartTemperature }), "temperatura de partida muy distinta");

// ---------------- archivo ----------------
var list = new List<Comparison>();
for (int i = 0; i < 25; i++) CompareRules.Add(list, new Comparison { Note = $"n{i}", Before = Base() });
Eq(list.Count, 20, "hasta 20");
Eq((list[0].Note, list[^1].Note), ("n24", "n5"), "quedan las más nuevas, primero la última");
list[0].After = With(s => s.CpuSingle = 1100);
var back = CompareRules.Read(CompareRules.Write(list));
Eq(back.Count, 20, "ida y vuelta");
Eq(back[0].After!.CpuSingle, (double?)1100, "con el después");
Check(back[1].After is null && back[1].Before!.IdleTemp == 40, "y sin él");
foreach (var bad in new[] { "", "basura", "{}", "null", "[1,2]", "[{\"Before\":{\"CpuSingle\":\"x\"}}]" })
    Eq(CompareRules.Read(bad).Count, 0, $"archivo dañado «{bad}»");
Eq(CompareRules.Read("[null,{\"Note\":\"sin antes\"},{\"Note\":null,\"Before\":{\"Drive\":null,\"DiskModel\":null}}]").Single().Before!.Drive, "", "entradas incompletas");
Eq(CompareRules.CleanNote("  uno\ndos  "), "uno dos", "nota en una línea");
Eq(CompareRules.CleanNote(new string('a', 500)).Length, 120, "nota recortada");

// ---------------- Panel ----------------
var all = DashboardRules.Blocks;
Eq(all.Count, 7, "siete bloques");
string Order(params string[] saved) => string.Join(",", DashboardRules.Order(saved));
var factory = string.Join(",", all);
Eq(Order(), factory, "sin nada guardado: el de fábrica");
Eq(string.Join(",", DashboardRules.Order(null)), factory, "lista nula");
Eq(Order("hardware", "live", "cores", "gpu", "status", "programs", "disks"), "hardware,live,cores,gpu,status,programs,disks", "un orden completo se respeta");
Eq(Order("disks", "disks", "nada", "live", "DISKS"), "disks,hardware,live,cores,gpu,status,programs", "repetidos y desconocidos se ignoran; lo que falta va detrás de su anterior");
Eq(Order("hardware", "live", "cores", "status", "programs", "disks"), "hardware,live,cores,gpu,status,programs,disks", "un bloque nuevo aparece en su lugar original");
Eq(Order("cores", "gpu", "status", "programs", "disks", "hardware"), factory, "el primero que falta va primero");
foreach (var one in all)
    Check(DashboardRules.Order(new[] { one }).OrderBy(x => x).SequenceEqual(all.OrderBy(x => x)), $"con solo «{one}» guardado salen los siete una vez");

var order = DashboardRules.Order(null);
Eq(DashboardRules.Hidden(null, order).Count, 0, "nada oculto");
Eq(string.Join(",", DashboardRules.Hidden(new[] { "gpu", "gpu", "nada" }, order)), "gpu", "ocultos válidos");
var everything = DashboardRules.Hidden(all, DashboardRules.Move(order, "disks", 0));
Check(everything.Count == 6 && !everything.Contains("disks"), "nunca se oculta todo");
var six = all.Skip(1).ToHashSet();
Check(!DashboardRules.CanHide(six, "live"), "el último visible no se oculta");
Check(DashboardRules.CanHide(new HashSet<string>(), "live"), "habiendo otros, sí");
Check(!DashboardRules.CanHide(new HashSet<string>(), "nada") && !DashboardRules.CanHide(six, "gpu"), "ni un desconocido ni uno ya oculto");
Eq(string.Join(",", DashboardRules.Move(order, "hardware", 0)), "hardware,live,cores,gpu,status,programs,disks", "subir al principio");
Eq(string.Join(",", DashboardRules.Move(order, "live", 1)), "cores,live,gpu,status,programs,disks,hardware", "bajar uno");
Eq(string.Join(",", DashboardRules.Move(order, "live", 99)), "cores,gpu,status,programs,disks,hardware,live", "posición acotada");
Eq(string.Join(",", DashboardRules.Move(order, "nada", 0)), factory, "mover algo que no está no cambia");
Check(DashboardRules.IsDefault(order, new HashSet<string>()) && !DashboardRules.IsDefault(order, new HashSet<string> { "gpu" })
    && !DashboardRules.IsDefault(DashboardRules.Move(order, "gpu", 0), new HashSet<string>()), "reconoce el original");
Check(DashboardRules.NeedsLive(new HashSet<string>()) && DashboardRules.NeedsLive(new HashSet<string> { "live", "cores" }), "con algún bloque en vivo se mide");
Check(!DashboardRules.NeedsLive(new HashSet<string> { "live", "cores", "gpu" }), "sin ninguno no");
Check(DashboardRules.NeedsPrograms(new HashSet<string>()) && !DashboardRules.NeedsPrograms(new HashSet<string> { "programs" }), "los programas solo se miden si se ven");

Console.WriteLine($"\n{total - fails}/{total} pruebas OK");
return fails == 0 ? 0 : 1;
