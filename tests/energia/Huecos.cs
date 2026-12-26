using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using Specs.Core;
using Specs.Services;

// Huecos de cobertura: límites, datos dañados, propiedades con semilla fija y fallas al azar.
static partial class P
{
    const int Semilla = 20261226;

    static void Huecos() { Limites(); Fechas(); Semana(); SegmentosAlAzar(); BcdAlAzar(); ArchivoCortado(); Hostiles(); DosProcesos(); }

    /// <summary>Una sola comprobación para miles de casos: informa el primero que falla.</summary>
    static void Todos(int casos, string? primera, string que) => Check(primera is null, $"{que} ({casos} casos)" + (primera is null ? "" : $" → {primera}"));

    static void Limites()
    {
        var now = D(2026, 12, 26, 10, 0);
        string? V(PowerPlan p) => PowerRules.Validate(p, now);
        foreach (var (warn, ok) in new[] { (int.MinValue, false), (-1, false), (0, false), (9, false), (10, true), (3600, true), (3601, false), (int.MaxValue, false) })
        { var p = At(now.AddDays(1)); p.WarnSeconds = warn; Eq(V(p) is null, ok, $"aviso {warn}"); }
        var j = At(now.AddSeconds(60));
        Check(V(j) is not null, "lanzamiento == ahora se rechaza");
        j.At = j.At.AddTicks(1);
        Check(V(j) is null, "un tick más tarde se acepta");
        Check(PowerRules.NextRun(At(now), now) is null, "At == ahora ya pasó");
        Eq(PowerRules.NextRun(Weekly(now.TimeOfDay, now.DayOfWeek), now), now.AddDays(7), "semanal == ahora va a la semana que viene");
        Check(V(Weekly(TimeSpan.Zero, DayOfWeek.Monday)) is null && V(Weekly(new TimeSpan(23, 59, 59), DayOfWeek.Monday)) is null, "00:00 y 23:59:59 válidas");
        Check(V(Weekly(TimeSpan.FromTicks(-1), DayOfWeek.Monday)) is not null, "hora negativa");

        PowerPlan C(PowerConditionKind k, double v, int m) => new() { When = PowerWhen.Conditions, Conditions = { new() { Kind = k, Value = v, Minutes = m } } };
        foreach (var (k, min, max) in new[] { (PowerConditionKind.CpuLow, 1d, 100d), (PowerConditionKind.NetLow, 1d, 1e7), (PowerConditionKind.BatteryLow, 1d, 99d), (PowerConditionKind.CpuTempHigh, 40d, 110d) })
        {
            Check(V(C(k, min, 1)) is null && V(C(k, max, 1440)) is null, $"{k}: extremos válidos");
            Check(V(C(k, min - 0.001, 1)) is not null && V(C(k, max + 0.001, 1)) is not null, $"{k}: fuera por poco");
            Check(new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity }.All(v => V(C(k, v, 5)) is not null), $"{k}: no finitos");
        }
        Check(V(C((PowerConditionKind)99, 5, 5)) is not null, "condición desconocida");
        var dos = C(PowerConditionKind.Idle, 0, 5); dos.Conditions.Add(new() { Kind = PowerConditionKind.CpuLow, Value = 0, Minutes = 5 });
        Check(V(dos) is not null, "la segunda condición también se valida");
        foreach (var id in new[] { "", "0a1b2c3", "0a1b2c3d4", "0a1b2c3g", "0a1b2c3d\n", "0a1b2c3d\" /F", "..\\..\\ab", "０a1b2c3d" })
        { var p = At(now.AddHours(1)); p.Id = id; Check(V(p) is not null && !PowerArgs.IsId(id), $"id hostil «{id.ReplaceLineEndings("\\n")}»"); }
        foreach (var user in new[] { "", "a\\b\\c", "a/b", "a&|b|", "Juan\n", "Juan\"", new string('x', 257) })
            Check(!PowerArgs.IsUser(user), $"usuario hostil ({user.Length} car.)");
        var rnd = new Random(Semilla);
        string[] piezas = { "--energia", "--ENERGIA", "--energia-ahora", "--energia-admin", "--energia-cancelar", "--desinstalar-energia", "--accion", "--aviso", "--forzar",
            "--plan", "--usuario", "crear-tarea", "apagar", "bios", "0a1b2c3d", "\"", "", " ", "-1", "99999999999999999999", "bnVsbA==", "e30=", "W10=", "%TEMP%", "..\\x" };
        string? mal = null;
        for (int i = 0; i < 50000; i++)
        {
            var a = Enumerable.Range(0, rnd.Next(0, 8)).Select(_ => piezas[rnd.Next(piezas.Length)]).ToArray();
            try
            {
                var r = PowerArgs.Parse(a);
                if (r is { Mode: PowerMode.Plan or PowerMode.CreateTask } && !PowerArgs.IsId(r.Id)) mal ??= string.Join(' ', a);
                if (r is { Mode: PowerMode.Now } && (r.Action is null || r.WarnSeconds is < 10 or > 3600)) mal ??= string.Join(' ', a);
            }
            catch (Exception ex) { mal ??= $"{string.Join(' ', a)}: {ex.GetType().Name}"; }
        }
        Todos(50000, mal, "argumentos al azar: nunca excepción ni id o aviso fuera de rango");

        Eq(PowerPhrases.Left(TimeSpan.FromSeconds(59.001)), "1 min 00 s", "59,001 s redondea a un minuto");
        Eq(PowerPhrases.Left(TimeSpan.FromSeconds(3599.5)), "1 h 00 min", "3599,5 s");
        Eq(PowerPhrases.Left(TimeSpan.FromHours(24)), "1 d", "24 h");
        Eq(PowerPhrases.ParseMinutes("10080"), 10080, "7 días justos");
        Eq(PowerPhrases.ParseMinutes("168:00"), 10080, "168:00");
        foreach (var t in new[] { "10081", "168:01", "1:-1", "1:2:3", "2147483648", "1,5", "1.5", "١٠", "10 minutos" }) Eq(PowerPhrases.ParseMinutes(t), null, $"minutos «{t}»");
    }

    static void Fechas()
    {
        var p = At(D(2028, 2, 29, 0, 0, 30));
        Eq(PowerRules.LaunchTime(p, D(2028, 2, 28, 12, 0)), D(2028, 2, 28, 23, 59, 30), "29/02: el aviso empieza el 28");
        var todos = Weekly(new TimeSpan(8, 0, 0), Enum.GetValues<DayOfWeek>());
        Eq(PowerRules.NextRun(todos, D(2028, 2, 28, 9, 0)), D(2028, 2, 29, 8, 0), "bisiesto: 28/02 → 29/02");
        Eq(PowerRules.NextRun(todos, D(2027, 2, 28, 9, 0)), D(2027, 3, 1, 8, 0), "no bisiesto: 28/02 → 01/03");
        var ano = Weekly(new TimeSpan(0, 0, 0), DayOfWeek.Friday); // 01/01/2027 es viernes
        Eq(PowerRules.LaunchTime(ano, D(2026, 12, 31, 12, 0)), D(2026, 12, 31, 23, 59, 0), "fin de año: aviso el 31");
        Check(!PowerRules.IsLate(ano, D(2027, 1, 1, 0, 3, 0)) && PowerRules.IsLate(ano, D(2027, 1, 1, 0, 5, 0)), "fin de año: tolerancia a ambos lados");

        // Cambio de horario: la tarea lleva hora de pared sin zona, así Windows la interpreta como local.
        XNamespace ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";
        foreach (var dia in new[] { D(2027, 3, 14), D(2027, 3, 28), D(2027, 4, 4), D(2027, 9, 5), D(2027, 10, 31), D(2027, 11, 7) })
        {
            var w = Weekly(new TimeSpan(2, 30, 0), dia.DayOfWeek);
            var now = dia.AddHours(-12);
            var sb = XDocument.Parse(PowerRules.TaskXml(w, "a.exe", "u", false, now)).Descendants(ns + "StartBoundary").Single().Value;
            Check(PowerRules.NextRun(w, now) == dia.AddHours(2.5) && sb.Length == 19 && !sb.EndsWith('Z') && sb.EndsWith("T02:29:00"), $"cambio de horario {dia:dd/MM}: hora de pared {sb}");
        }
    }

    /// <summary>Propiedad: NextRun, LaunchTime, IsLate y el disparador de TaskXml contra una lista de ocurrencias, minuto a minuto.</summary>
    static void Semana()
    {
        XNamespace ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";
        var rnd = new Random(Semilla);
        var bases = new[] { D(2026, 12, 28), D(2028, 2, 26), D(2027, 3, 26) }; // fin de año, bisiesto, cambio de horario europeo
        int casos = 0; string? next = null, launch = null, late = null, xml = null;
        for (int n = 0; n < 60; n++)
        {
            var time = n switch { 0 => TimeSpan.Zero, 1 => new TimeSpan(0, 0, 30), 2 => new TimeSpan(23, 59, 59), 3 => new TimeSpan(0, 59, 0), _ => new TimeSpan(rnd.Next(24), rnd.Next(60), n % 3 == 0 ? rnd.Next(60) : 0) };
            var days = Enum.GetValues<DayOfWeek>().Where(_ => rnd.Next(3) == 0).ToList();
            if (days.Count == 0) days.Add((DayOfWeek)rnd.Next(7));
            var p = Weekly(time, days.ToArray());
            p.WarnSeconds = n switch { 0 => 3600, 1 => 60, 2 => 10, 3 => 3600, _ => new[] { 10, 30, 60, 300, 600, 1800, 3600 }[rnd.Next(7)] };
            var from = bases[n % 3].AddSeconds(rnd.Next(60));
            var all = Enumerable.Range(-15, 40).Select(i => from.Date.AddDays(i)).Where(d => days.Contains(d.DayOfWeek)).Select(d => d + time).ToList();
            var warn = TimeSpan.FromSeconds(p.WarnSeconds);
            for (int m = 0; m < 7 * 24 * 60; m++)
            {
                var now = from.AddMinutes(m); casos++;
                var want = all.First(a => a > now);
                if (PowerRules.NextRun(p, now) != want) next ??= $"{time} {now:s}";
                if (PowerRules.LaunchTime(p, now) != want - warn) launch ??= $"{time} {now:s}";
                var prev = all.Last(a => a - warn <= now.AddMinutes(1)) - warn;
                if (PowerRules.IsLate(p, now) != (now - prev > TimeSpan.FromMinutes(5))) late ??= $"{time} aviso {p.WarnSeconds} {now:s}";
            }
            // El disparador, leído como lo haría Windows: desde StartBoundary, esos días, a esa hora.
            var r = XDocument.Parse(PowerRules.TaskXml(p, "a.exe", "u", false, from)).Root!;
            var start = DateTime.Parse(r.Descendants(ns + "StartBoundary").Single().Value);
            var tdays = r.Descendants(ns + "DaysOfWeek").Single().Elements().Select(e => Enum.Parse<DayOfWeek>(e.Name.LocalName)).ToHashSet();
            var fires = Enumerable.Range(0, 15).Select(i => start.AddDays(i)).Where(f => tdays.Contains(f.DayOfWeek)).ToList();
            var expected = all.Select(a => a - warn).Where(l => l >= start && l < start.AddDays(15)).ToList();
            if (!fires.SequenceEqual(expected)) xml ??= $"{time} aviso {p.WarnSeconds} desde {from:s}: {fires.FirstOrDefault():s} vs {expected.FirstOrDefault():s}";
            foreach (var f in fires)
            {
                if (PowerRules.IsLate(p, f) || PowerRules.IsLate(p, f.AddSeconds(-59)) || PowerRules.IsLate(p, f.AddMinutes(5)) || !PowerRules.IsLate(p, f.AddSeconds(301))) late ??= $"disparo {f:s}";
                if (PowerRules.NextRun(p, f) != f + warn || PowerRules.LaunchTime(p, f) != f) next ??= $"disparo {f:s}";
            }
        }
        Todos(casos, next, "semana minuto a minuto: NextRun");
        Todos(casos, launch, "semana minuto a minuto: LaunchTime");
        Todos(casos, late, "semana minuto a minuto y en cada disparo: IsLate");
        Todos(60, xml, "TaskXml semanal dispara exactamente en acción menos aviso");

        string? unico = null;
        for (int n = 0; n < 2000; n++)
        {
            var now = D(2026, 12, 26).AddSeconds(rnd.Next(0, 40_000_000));
            var p = At(now.AddSeconds(rnd.Next(3700, 3_000_000))); p.WarnSeconds = rnd.Next(10, 3601);
            var x = XDocument.Parse(PowerRules.TaskXml(p, "a.exe", "u", false, now));
            var s = DateTime.Parse(x.Descendants(ns + "StartBoundary").Single().Value);
            var e = DateTime.Parse(x.Descendants(ns + "EndBoundary").Single().Value);
            if (PowerRules.Validate(p, now) is not null || s != PowerRules.LaunchTime(p, now) || e - s != TimeSpan.FromMinutes(10)
                || PowerRules.IsLate(p, s) || PowerRules.IsLate(p, s.AddMinutes(5)) || !PowerRules.IsLate(p, s.AddSeconds(301))) unico ??= $"{p.At:s} aviso {p.WarnSeconds}";
        }
        Todos(2000, unico, "plan de una vez: Validate, LaunchTime, IsLate y TaskXml coherentes");
    }

    /// <summary>Lo que dice el diseño, escrito de la forma más tonta: guarda todo desde el último reinicio.</summary>
    sealed class Ingenuo(PowerCondition c)
    {
        readonly List<(DateTime T, double V)> all = new();
        public bool Update(DateTime t, double? v)
        {
            if (v is null || !double.IsFinite(v.Value)) { all.Clear(); return false; }
            if (all.Count > 0 && (t < all[^1].T || (t - all[^1].T).TotalSeconds > 30)) all.Clear();
            all.Add((t, v.Value));
            if (c.Kind == PowerConditionKind.Idle) return Math.Min(v.Value, (t - all[0].T).TotalSeconds) >= c.Minutes * 60; // lo dormido no cuenta
            if (c.Kind == PowerConditionKind.ProcessExit) return v <= 0 && all.Any(s => s.V > 0);
            var span = TimeSpan.FromMinutes(c.Minutes);
            if (t - all[0].T < span) return false;
            var avg = all.Where(s => t - s.T <= span).Average(s => s.V);
            return c.Kind == PowerConditionKind.CpuTempHigh ? avg >= c.Value : avg <= c.Value;
        }
    }

    static void SegmentosAlAzar()
    {
        var rnd = new Random(Semilla);
        foreach (var kind in Enum.GetValues<PowerConditionKind>())
        {
            string? mal = null; int n = 0, si = 0;
            for (int serie = 0; serie < 400; serie++)
            {
                var c = new PowerCondition { Kind = kind, Value = 50, Minutes = rnd.Next(1, 5) };
                var real = new ConditionTracker(c); var naive = new Ingenuo(c);
                var t = new DateTime(2026, 12, 31, 23, 55, 0, DateTimeKind.Utc);
                bool low = rnd.Next(2) == 0;
                for (int i = 0; i < 300; i++)
                {
                    t = t.AddSeconds(rnd.Next(100) switch { 0 => -rnd.Next(1, 100), 1 => 31, 2 => 30, 3 => 0, 4 => rnd.Next(31, 4000), _ => rnd.Next(1, 11) });
                    if (rnd.Next(40) == 0) low = !low;
                    double? v = rnd.Next(150) switch { 0 => null, 1 => double.NaN, 2 => double.PositiveInfinity, _ =>
                        kind == PowerConditionKind.ProcessExit ? (rnd.Next(10) == 0 ? 1 : 0) : kind == PowerConditionKind.Idle ? rnd.Next(400) : (low ? rnd.Next(0, 70) : rnd.Next(30, 101)) };
                    bool a = real.Update(t, v), b = naive.Update(t, v); n++; if (a) si++;
                    if (a != b) mal ??= $"serie {serie} muestra {i} real={a}";
                }
            }
            Todos(n, mal ?? (si == 0 || si == n ? "la serie no ejercita los dos resultados" : null), $"ConditionTracker {kind} contra implementación ingenua ({si} cumplidas)");
        }
    }

    /// <summary>bcdedit que puede fallar en cualquier llamada, antes o después de hacer el cambio.</summary>
    sealed class BcdAzar(Random rnd, int porciento) : IBcd
    {
        public bool Entry, Sequence;
        public (int Code, string Output) Run(string args)
        {
            int f = rnd.Next(100) < porciento ? rnd.Next(1, 5) : 0;
            if (f == 1) return (1, "error");
            if (f == 2) throw new TimeoutException();
            (int, string) r = (0, "ok");
            if (args.StartsWith("/copy")) { Entry = true; r = (0, "copiada en " + Id); }
            else if (args.StartsWith("/bootsequence")) Sequence = true;
            else if (args == "/deletevalue {bootmgr} bootsequence") { r = Sequence ? (0, "ok") : (1, "no"); Sequence = false; }
            else if (args.StartsWith("/delete ")) { r = Entry ? (0, "ok") : (1, "no"); Entry = false; Sequence = false; }
            else if (args == "/enum {current}") r = (0, "identifier {current}");
            else if (args == "/enum all /v") r = (0, (Entry ? Id : "") + (Sequence ? " bootsequence " + Id : ""));
            if (f == 3) return (1, "falló después de hacerlo");
            if (f == 4) throw new TimeoutException();
            return r;
        }
    }

    static void BcdAlAzar()
    {
        var rnd = new Random(Semilla);
        string? secuencia = null, falso = null, excepcion = null; int huerfanas = 0;
        const int n = 100_000;
        for (int i = 0; i < n; i++)
        {
            var b = new BcdAzar(rnd, new[] { 5, 20, 50, 90 }[i % 4]);
            try
            {
                var s = new SafeBoot(b, "bak");
                var (ok, guid, _) = s.Arm(i % 2 == 0);
                if (ok && !(b.Entry && b.Sequence && guid == Id)) falso ??= $"caso {i}: Ok sin armar";
                if (!ok && b.Sequence && guid != Id) secuencia ??= $"caso {i}";
                if (!ok && b.Entry && guid == "") huerfanas++;
                if (guid == Id && s.Disarm(guid) && (b.Entry || b.Sequence)) falso ??= $"caso {i}: Disarm dijo que no quedó nada";
            }
            catch (Exception ex) { excepcion ??= $"caso {i}: {ex.GetType().Name}"; }
        }
        Todos(n, secuencia, "fallas al azar de bcdedit: nunca queda una secuencia armada sin informar");
        Todos(n, falso, "fallas al azar de bcdedit: ni Ok ni Disarm mienten");
        Todos(n, excepcion, "fallas al azar de bcdedit: sin excepciones");
        Console.WriteLine($"     (entradas huérfanas sin informar, solo si /copy crea y falla: {huerfanas})");
    }

    static void ArchivoCortado()
    {
        var dir = Directory.CreateTempSubdirectory("specs-corte-").FullName;
        var file = Path.Combine(dir, "energia.json");
        var store = new PowerStore(file);
        var p = Weekly(new TimeSpan(23, 0, 0), DayOfWeek.Monday); p.Enabled = true; p.RunBefore = "C:\\Música ñ 😀\\a.exe";
        p.Conditions.Add(new() { Kind = PowerConditionKind.ProcessExit, Process = "programa ü" });
        store.Update(d => d.Plans.Add(p)); store.Record(PowerAction.Lock, "Condición", "hecho", p.Id);
        var full = File.ReadAllBytes(file);
        string? mal = null;
        for (int n = 0; n < full.Length; n++)
        {
            var cut = full[..n];
            File.WriteAllBytes(file, cut); File.Delete(file + ".danado");
            var d = store.Load()!;
            if (d.Plans.Count != 0 || d.History.Count != 0 || !File.Exists(file + ".danado") || !File.ReadAllBytes(file + ".danado").SequenceEqual(cut)) mal ??= $"byte {n}";
        }
        Todos(full.Length, mal, "energia.json cortado en cada byte: se parte de cero y queda la copia");
        File.WriteAllBytes(file, full);
        Eq(store.Load()!.Plans.Count, 1, "entero se lee");

        var rnd = new Random(Semilla); mal = null;
        for (int n = 0; n < 4000; n++)
        {
            var roto = full.ToArray();
            for (int k = rnd.Next(1, 4); k > 0; k--) roto[rnd.Next(roto.Length)] = (byte)rnd.Next(256);
            File.WriteAllBytes(file, roto);
            try { var d = store.Load()!; if (d.Plans.Any(x => x is null || x.Days is null || x.Conditions is null || x.Id is null)) mal ??= $"mutación {n}: nulos"; }
            catch (Exception ex) { mal ??= $"mutación {n}: {ex.GetType().Name}"; }
        }
        Todos(4000, mal, "energia.json con bytes cambiados: Load nunca lanza ni deja nulos");

        foreach (var (text, what) in new[] { ("", "vacío"), ("null", "null"), ("[]", "lista"), ("{\"Plans\":\"x\"}", "tipo cambiado"), (new string('[', 100000), "anidado"), ("\0\0\0\0", "ceros"),
            ("{\"Plans\":[{\"Time\":\"99999999999.00:00:00\"}]}", "hora imposible"), ("{\"Plans\":[{\"Action\":\"apagar\"}]}", "acción como texto") })
        {
            File.WriteAllText(file, text);
            var d = store.Load()!;
            Check(d.Plans.Count == 0 && store.Update(x => x.Plans.Add(new PowerPlan { Id = "0a1b2c3d", When = PowerWhen.At, At = D(2027, 1, 1) })) && store.TryFind("0a1b2c3d", out var hay) && hay is not null, $"archivo {what}: se recupera");
        }
        store.Update(x => x.History.Clear());
        var antes = File.ReadAllText(file);
        Check(!store.Update(_ => throw new InvalidOperationException("x")) && File.ReadAllText(file) == antes, "si el cambio falla no se toca el archivo");
        Check(!store.Update(x => x.Plans.Add(new PowerPlan { Conditions = { new() { Value = double.NaN } } })) && File.ReadAllText(file) == antes, "un NaN no rompe el archivo");
        Check(store.Update(x => x.Plans.Add(new PowerPlan { Id = "eeeeeeee", When = PowerWhen.At, At = D(2027, 1, 1) })), "después de esos fallos se puede guardar");
        File.Delete(file);
        var activos = Enumerable.Range(0, 50).Select(i => new PowerPlan { Enabled = true, When = PowerWhen.At, At = D(2027, 1, 1) }).ToList();
        store.Update(x => x.Plans.AddRange(activos));
        Eq(store.Load()!.Plans.Count, 50, "los planes activos nunca se descartan");
        Directory.Delete(dir, true);
    }

    static void Hostiles()
    {
        // Lo que sí aguanta: valores raros pero representables.
        var now = D(2026, 12, 26, 10, 0);
        var p = Weekly(new TimeSpan(23, 0, 0)); p.Days = new() { (DayOfWeek)9, (DayOfWeek)(-1) };
        Check(PowerRules.NextRun(p, now) is null && PowerRules.IsLate(p, now), "días inexistentes: nunca se ejecuta");
        var q = At(now.AddHours(1)); q.RunBefore = "C:\\x\0.exe";
        Check(PowerRules.Validate(q, now) is not null, "RunBefore con carácter nulo");
        var x = At(now.AddHours(1)); var xml = PowerRules.TaskXml(x, "C:\\a\"><x/>.exe", "</UserId><x/>", false, now);
        Check(!XDocument.Parse(xml).Descendants().Any(e => e.Name.LocalName == "x"), "exe y usuario hostiles no inyectan XML");
    }

    static int Escritor(string ruta, string marca, int veces)
    {
        var store = new PowerStore(ruta);
        int mal = 0;
        for (int i = 0; i < veces; i++)
            if (!store.Update(d => d.Plans.Add(new PowerPlan { Id = marca + i.ToString("x4"), Enabled = true, When = PowerWhen.At, At = D(2027, 1, 1) }))) mal++;
        return mal;
    }

    static void DosProcesos()
    {
        var dir = Directory.CreateTempSubdirectory("specs-dos-").FullName;
        var file = Path.Combine(dir, "energia.json");
        const int n = 150;
        var exe = Environment.ProcessPath!;
        var procs = new[] { "aaaa", "bbbb" }.Select(m => Process.Start(exe, new[] { "escritor", file, m, n.ToString() })).ToList();
        var store = new PowerStore(file);
        int vacias = 0, vistos = 0, lecturas = 0;
        while (procs.Any(p => !p.HasExited))
        {
            var c = store.Load()!.Plans.Count; lecturas++;
            if (c < vistos) vacias++;
            vistos = Math.Max(vistos, c);
            Thread.Sleep(2);
        }
        foreach (var p in procs) p.WaitForExit();
        Eq(procs.Sum(p => p.ExitCode), 0, "dos procesos: ningún guardado rechazado");
        Eq(store.Load()!.Plans.Count, 2 * n, "dos procesos escribiendo a la vez: no se pierde nada");
        Eq(vacias, 0, $"un lector simultáneo nunca ve menos que antes ({lecturas} lecturas)");
        Check(!File.Exists(file + ".danado") && !File.Exists(file + ".tmp"), "sin archivo dañado ni temporal");
        Directory.Delete(dir, true);
    }
}
