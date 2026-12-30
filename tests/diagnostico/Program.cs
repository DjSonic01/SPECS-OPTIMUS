using Specs.Core;
using K = Specs.Core.ProblemKind;
using L = Specs.Core.ProblemLevel;

static class P
{
    static int total, fails;
    static readonly HashSet<string> Texts = new(StringComparer.Ordinal);
    static void Check(bool ok, string what) { total++; if (!ok) { fails++; Console.WriteLine($"FAIL {what}"); } }
    static void Eq<T>(T got, T want, string what) => Check(EqualityComparer<T>.Default.Equals(got, want), $"{what}: {got} (esperado {want})");

    static readonly DateTime T0 = new(2026, 12, 1, 10, 0, 0);
    static RawEvent Ev(string provider, int id, int level, double minutes, params (string, string)[] data) => new(provider, id, level, T0.AddMinutes(minutes), data);
    static RawEvent Blue(double m, string code) => Ev("Microsoft-Windows-WER-SystemErrorReporting", 1001, 2, m, ("param1", code), ("param2", @"C:\Windows\MEMORY.DMP"));
    static RawEvent Power(double m, string code) => Ev("Microsoft-Windows-Kernel-Power", 41, 1, m, ("BugcheckCode", code));
    static RawEvent Dirty(double m) => Ev("EventLog", 6008, 2, m, ("", "10:00:00"), ("", "1/12/2026"));
    static RawEvent App(double m, string name, string module = "ntdll.dll") => Ev("Application Error", 1000, 2, m, ("", name), ("", "1.0"), ("", "x"), ("", module));

    static List<Problem> Build(params RawEvent[] e)
    {
        var list = ProblemRules.Build(e);
        foreach (var p in list) { Note(p.Title); Note(p.Explanation); foreach (var s in p.Steps) Note(s); }
        return list;
    }
    static void Note(Txt t) => Texts.Add(t.Key);

    static int Main()
    {
        Crashes(); Kinds(); Xml(); Queries(); Network(); Dns(); Table();
        Console.WriteLine($"{total - fails}/{total} pruebas OK");
        return fails == 0 ? 0 : 1;
    }

    static void Crashes()
    {
        var p = Build(Power(0, "26"), Blue(0.5, "0x0000001a (0x41792, 0x0)"), Dirty(0.2));
        Eq(p.Count, 1, "1001 + 41 + 6008 del mismo corte = un problema");
        Eq(p[0].Kind, K.BlueScreen, "es pantallazo");
        Eq(p[0].Count, 1, "una vez");
        Eq(p[0].Level, L.Serious, "grave");
        Eq((string)p[0].Title.Args[0], "MEMORY_MANAGEMENT (0x1A)", "nombre del código");

        p = Build(Power(0, "0"), Dirty(1));
        Eq(p.Count, 1, "41 + 6008 = un apagado");
        Eq(p[0].Kind, K.UnexpectedShutdown, "apagado inesperado");
        Eq(p[0].Level, L.Warning, "atención");

        p = Build(Power(0, "159"));
        Eq(p[0].Kind, K.BlueScreen, "41 con código es pantallazo");
        Eq((string)p[0].Title.Args[0], "DRIVER_POWER_STATE_FAILURE (0x9F)", "código decimal del 41");

        p = Build(Power(0, "0"), Blue(3, "0x0000009f (0x3)"));
        Eq(p.Count, 1, "41 sin código junto a un 1001 no se cuenta dos veces");

        p = Build(Power(0, "0"), Blue(11, "0x1a"));
        Eq(p.Count, 2, "a más de 10 minutos son dos cortes");

        p = Build(Blue(0, "0x1a"), Power(0, "26"), Blue(5, "0x1a"), Power(5, "26"));
        Eq(p.Count, 1, "mismo código agrupado");
        Eq(p[0].Count, 2, "dos pantallazos seguidos");
        Eq(p[0].First, T0, "primera vez");
        Eq(p[0].Last, T0.AddMinutes(5), "última vez");

        p = Build(Dirty(0));
        Eq(p.Single().Kind, K.UnexpectedShutdown, "6008 suelto");
        Eq(Build(Enumerable.Range(0, 5).Select(i => Dirty(i * 60)).ToArray())[0].Level, L.Serious, "cinco apagados = grave");

        p = Build(Blue(0, "0x000000ff (0)"));
        Check(p[0].Title.Key.Contains("poco frecuente"), "código desconocido");
        Eq(Build(Blue(0, ""))[0].Title.Key, "Pantallazo azul", "sin código");
        Eq(ProblemRules.ParseCode("0x0000009f (0x1, 0x2)"), 0x9Fu, "código con parámetros");
        Eq(ProblemRules.ParseCode("basura"), 0u, "código ilegible");
        Check(ProblemRules.KnownCodes >= 40, "al menos 40 códigos con nombre");
        // cada código de la tabla arma sus textos
        for (uint c = 1; c < 0x200; c++) Build(Blue(0, "0x" + c.ToString("x")));
    }

    static void Kinds()
    {
        const string whea = "Microsoft-Windows-WHEA-Logger";
        Eq(Build(Ev(whea, 18, 2, 0))[0].Kind, K.HardwareFatal, "WHEA 18 fatal");
        Eq(Build(Ev(whea, 1, 2, 0))[0].Level, L.Serious, "WHEA 1 error");
        Eq(Build(Ev(whea, 17, 3, 0))[0].Level, L.Info, "WHEA corregido suelto");
        Eq(Build(Enumerable.Range(0, 10).Select(i => Ev(whea, 17, 3, i)).ToArray())[0].Level, L.Warning, "WHEA corregido repetido");

        var disk = Build(Ev("disk", 7, 2, 0, ("", @"\Device\Harddisk0\DR0")), Ev("disk", 7, 2, 1, ("", @"\Device\Harddisk1\DR1")));
        Eq(disk.Count, 2, "un problema por disco");
        Eq(disk[0].Level, L.Serious, "bloque dañado es grave");
        Eq((string)disk[0].Title.Args[0], "1", "número de disco, el más reciente primero");
        Eq(Build(Ev("disk", 52, 3, 0, ("", @"\Device\Harddisk2\DR2")))[0].Kind, K.DiskFailing, "disco que predice falla");
        Eq(Build(Ev("disk", 11, 2, 0, ("", @"\Device\Harddisk0\DR0")))[0].Level, L.Warning, "error de controladora");
        Eq(Build(Ev("disk", 51, 3, 0))[0].Title.Args[0].ToString(), "?", "disco sin identificar");
        Eq(Build(Ev("disk", 153, 3, 0, ("", @"\Device\Harddisk0\DR0")))[0].Level, L.Info, "un reintento es informativo");

        Eq(Build(Ev("Ntfs", 55, 2, 0, ("DriveName", "C:")))[0].Level, L.Serious, "Ntfs 55 grave");
        Eq(Build(Ev("Microsoft-Windows-Ntfs", 98, 4, 0, ("DriveName", "C:"))).Count, 0, "Ntfs informativo se ignora");
        Eq((string)Build(Ev("Microsoft-Windows-Ntfs", 140, 3, 0, ("VolumeId", "x"), ("DeviceName", "d:")))[0].Title.Args[0], "D:", "unidad");
        Eq(Build(Ev("volmgr", 161, 2, 0))[0].Kind, K.DumpFailed, "volcado");
        Eq(Build(Ev("Display", 4101, 3, 0, ("", "nvlddmkm")))[0].Level, L.Info, "video una vez");
        Eq(Build(Ev("Display", 4101, 3, 0), Ev("Display", 4101, 3, 1), Ev("Display", 4101, 3, 2))[0].Level, L.Warning, "video repetido");
        Eq(Build(Ev("Service Control Manager", 7031, 2, 0, ("param1", "Audio")))[0].Kind, K.ServiceCrash, "servicio");

        Eq(Build(App(0, "a.exe"), App(1, "A.exe"))[0].Level, L.Info, "dos cierres = informativo");
        var five = Build(Enumerable.Range(0, 5).Select(i => App(i, "a.exe")).ToArray());
        Eq(five.Single().Level, L.Warning, "cinco cierres = atención");
        Eq((string)five[0].Explanation.Args[0], "ntdll.dll", "módulo que falló");
        Build(App(0, "b.exe", ""));
        Eq(Build(Ev("Application Hang", 1002, 2, 0, ("AppName", "b.exe")))[0].Kind, K.AppHang, "programa colgado");
        Eq(Build(Ev("Otro", 1000, 2, 0)).Count, 0, "origen ajeno se ignora");

        var order = Build(App(100, "a.exe"), Dirty(0), Blue(-60, "0x1a"));
        Check(order.Select(p => p.Level).SequenceEqual(new[] { L.Serious, L.Warning, L.Info }), "orden por gravedad");
        Check(order[0].Detail.Contains("0x0000001A") && order[0].Detail.Contains("MEMORY.DMP"), "detalle técnico");
    }

    static void Xml()
    {
        var e = ProblemRules.ParseXml("<Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'><System><Provider Name='disk'/>" +
            "<EventID Qualifiers='32772'>153</EventID><Level>3</Level><TimeCreated SystemTime='2026-12-01T13:00:00.0000000Z'/></System>" +
            "<EventData><Data>\\Device\\Harddisk3\\DR3</Data><Binary>00</Binary></EventData></Event>");
        Check(e is { Id: 153, Level: 3, Provider: "disk" }, "XML: sistema");
        Eq(e!.Time, new DateTime(2026, 12, 1, 13, 0, 0, DateTimeKind.Utc).ToLocalTime(), "XML: hora local");
        Eq((string)Build(e)[0].Title.Args[0], "3", "XML: datos");
        var named = ProblemRules.ParseXml("<Event><System><Provider Name='Application Error'/><EventID>1000</EventID><TimeCreated SystemTime='2026-12-01T13:00:00Z'/></System>" +
            "<EventData><Data Name='AppName'>x.exe</Data><Data Name='ModuleName'>m.dll</Data></EventData></Event>");
        Eq(named!.Get("ModuleName", 3), "m.dll", "XML: dato con nombre");
        Check(ProblemRules.ParseXml("<roto") is null && ProblemRules.ParseXml("<Event/>") is null, "XML ilegible");
    }

    static void Queries()
    {
        var q = ProblemRules.Queries(30);
        Check(q.Count == 12 && q.All(x => x.Log is "System" or "Application"), "consultas");
        Check(q.All(x => x.XPath.Contains("<= 2592000000]")), "30 días en milisegundos");
        Check(ProblemRules.Queries(90)[0].XPath.Contains("7776000000"), "90 días");
        Check(q.Single(x => x.XPath.Contains("'Ntfs'")).XPath.Contains("Level=2"), "Ntfs solo errores y advertencias");
    }

    // ------------------------------------------------------------ red
    const double X = NetDiagRules.Lost;
    static readonly double N = NetDiagRules.Skipped;

    static List<NetSample> Series(int n, Func<int, double> router, Func<int, double> internet, Func<int, double> dns)
        => Enumerable.Range(0, n).Select(i => new NetSample(T0.AddSeconds(i), router(i), internet(i), i % 5 == 0 ? dns(i) : N)).ToList();

    static NetResult Run(List<NetSample> s, bool wifi = false)
    {
        var r = NetDiagRules.Analyze(s, wifi);
        Note(r.Verdict); foreach (var t in r.Notes) Note(t);
        NetDiagRules.Report(s, wifi, t => { Note(t); return t.Key; });
        return r;
    }

    static void Network()
    {
        Func<int, double> good = _ => 10, dead = _ => X, gap = i => i is >= 20 and < 30 ? X : 10, router = _ => 2;

        var r = Run(Series(60, router, good, good));
        Eq(r.Level, NetLevel.Good, "todo bien");
        Check(r.Verdict.Key.StartsWith("No se detectaron") && r.Cuts.Count == 0 && r.Notes.Count == 0, "sin fallas");

        r = Run(Series(60, router, i => i is 5 or 6 or 40 ? X : 10, good));
        Eq(r.Level, NetLevel.Bad, "tres sueltas en un minuto (5 %) ya se informan");
        r = Run(Series(600, router, i => i is 5 or 6 or 400 ? X : 10, good));
        Eq(r.Level, NetLevel.Good, "tres sueltas en diez minutos no");
        r = Run(Series(60, router, i => i is 5 or 6 ? X : 10, good));
        Eq(r.Level, NetLevel.Good, "dos fallas sueltas no son problema");

        var s = Series(60, gap, gap, good);
        r = Run(s, true);
        Check(r.Verdict.Key.Contains("entre tu PC y el router"), "caen los dos: tramo local");
        Check(r.Notes.Any(n => n.Key.Contains("Wi-Fi")), "por Wi-Fi sugiere cable");
        Eq(r.Cuts.Count, 2, "un corte por tramo");
        Eq(r.Cuts[0].Start, T0.AddSeconds(20), "inicio del corte");
        Eq(r.Cuts[0].Duration, TimeSpan.FromSeconds(10), "duración del corte");
        Check(Run(s).Notes.All(n => !n.Key.Contains("Wi-Fi")), "por cable no habla de Wi-Fi");

        r = Run(Series(60, router, gap, good));
        Check(r.Verdict.Key.Contains("proveedor"), "router bien y afuera falla: proveedor");
        r = Run(Series(60, i => i is >= 45 and < 50 ? X : 2, gap, good));
        Check(r.Verdict.Key.Contains("proveedor"), "fallas que no coinciden: no se culpa al router");

        r = Run(Series(60, router, good, i => i is >= 10 and < 30 ? X : 20));
        Check(r.Verdict.Key.Contains("DNS"), "falla el DNS");
        Eq(r.Cuts.Single().Duration, TimeSpan.FromSeconds(20), "corte de DNS medido cada 5 s");

        r = Run(Series(60, dead, good, good));
        Eq(r.Level, NetLevel.Good, "router mudo y afuera bien");
        Check(r.Notes.Any(n => n.Key.Contains("es normal")) && r.Cuts.Count == 0, "router mudo es normal y no lista cortes");

        r = Run(Series(60, dead, gap, good));
        Check(r.Verdict.Key.Contains("no se puede saber"), "router mudo y afuera falla");
        r = Run(Series(60, dead, dead, dead), true);
        Check(r.Verdict.Key.Contains("ningún lado"), "sin conexión");
        Check(Run(Series(60, _ => N, dead, _ => N)).Verdict.Key.Contains("ningún lado"), "sin red desde el principio");
        r = Run(Series(60, router, dead, good));
        Check(r.Verdict.Key.Contains("bloqueen"), "ping bloqueado pero DNS responde");

        r = Run(Series(60, router, i => i % 2 == 0 ? 10 : 90, good), true);
        Check(r.Verdict.Key.Contains("inestable"), "variación alta");
        r = Run(Series(60, _ => N, good, good));
        Check(r.Notes.Any(n => n.Key.Contains("puerta de enlace")), "sin puerta de enlace");
        r = Run(Series(5, router, dead, dead));
        Eq(r.Level, NetLevel.Info, "pocos datos no concluyen");

        var st = NetDiagRules.Stats(Series(4, _ => 1, i => new[] { 10, 20, X, 40 }[i], good), NetChannel.Internet);
        Check(st is { Sent: 4, Lost: 1, LossPercent: 25, Max: 40, Jitter: 15 }, "estadísticas");
        Check(Math.Abs(st.Average - 70 / 3.0) < 0.001, "promedio sin las fallas");
        var open = NetDiagRules.Cuts(Series(10, _ => 1, i => i >= 6 ? X : 1, good), NetChannel.Internet).Single();
        Check(open.Ongoing && open.Duration == TimeSpan.FromSeconds(4), "corte en curso");

        var report = NetDiagRules.Report(Series(60, router, gap, good), false, t => string.Format(t.Key, t.Args));
        Check(report.Contains("Cortes") && report.Contains("01/12/2026 10:00:20 · Internet · 10 s"), "informe con cortes");
        Check(!report.Contains("1.1.1.1") && !report.Contains(Environment.MachineName), "informe sin direcciones ni nombre de equipo");
        Run(new List<NetSample>());
        Run(Series(20, _ => N, _ => N, _ => N));
    }

    static void Dns()
    {
        var q = NetDiagRules.DnsQuery(0x1234, "one.one.one.one");
        Check(q.Length == 12 + 17 + 4 && q[0] == 0x12 && q[1] == 0x34 && q[12] == 3 && q[^3] == 1, "consulta DNS");
        var reply = (byte[])q.Clone(); reply[2] = 0x81; reply[3] = 0x80; reply[7] = 2;
        Check(NetDiagRules.DnsAnswered(reply, reply.Length, 0x1234), "respuesta válida");
        Check(!NetDiagRules.DnsAnswered(reply, reply.Length, 0x1235), "respuesta de otra consulta");
        reply[3] = 0x82;
        Check(!NetDiagRules.DnsAnswered(reply, reply.Length, 0x1234), "error del servidor");
        Check(!NetDiagRules.DnsAnswered(reply, 5, 0x1234), "respuesta cortada");
    }

    /// <summary>Todo texto que pueden devolver las reglas tiene que estar en la tabla de traducción.</summary>
    static void Table()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var f = Path.Combine(d.FullName, "src", "SPECS", "Assets", "Lang", "strings.tsv");
            if (!File.Exists(f)) continue;
            var keys = File.ReadAllLines(f).Where(l => !l.StartsWith('#')).Select(l => l.Split('\t')[0].Replace("\\n", "\n")).ToHashSet(StringComparer.Ordinal);
            var missing = Texts.Where(t => !keys.Contains(t)).ToList();
            foreach (var m in missing) Console.WriteLine("SIN LÍNEA\t" + m);
            Check(missing.Count == 0, $"textos de las reglas en la tabla ({missing.Count} faltan de {Texts.Count})");
            return;
        }
        Check(false, "no se encontró strings.tsv");
    }
}
