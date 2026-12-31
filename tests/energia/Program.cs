using System.Globalization;
using System.Xml.Linq;
using Specs.Core;
using Specs.Services;

static partial class P
{
    static int total, fails;
    static void Check(bool ok, string what) { total++; if (!ok) fails++; Console.WriteLine($"{(ok ? "OK  " : "FAIL")} {what}"); }
    static void Eq<T>(T got, T want, string what) => Check(EqualityComparer<T>.Default.Equals(got, want), $"{what}: {got}" + (EqualityComparer<T>.Default.Equals(got, want) ? "" : $" (esperado {want})"));

    static DateTime D(int y, int mo, int d, int h = 0, int mi = 0, int s = 0) => new(y, mo, d, h, mi, s);
    static PowerPlan Weekly(TimeSpan time, params DayOfWeek[] days) => new() { When = PowerWhen.Weekly, Time = time, Days = days.ToList() };
    static PowerPlan At(DateTime at) => new() { When = PowerWhen.At, At = at };

    static int Main(string[] args)
    {
        if (args is ["escritor", var ruta, var marca, var veces]) return Escritor(ruta, marca, int.Parse(veces));
        Horarios(); Comandos(); Palabras(); Validacion(); Condiciones(); Xml(); Arranque(); Argumentos(); Datos(); Muestreo(); Palabreo(); Revision();
        Huecos();
        Fallas();
        Clave();
        Console.WriteLine($"\n{total - fails}/{total} pruebas OK");
        return fails == 0 ? 0 : 1;
    }

    // 26/12/2026 es sábado.
    static void Horarios()
    {
        var now = D(2026, 12, 26, 10, 0);
        Eq(PowerRules.NextRun(At(D(2026, 12, 26, 23, 0)), now), D(2026, 12, 26, 23, 0), "hoy más tarde");
        Eq(PowerRules.NextRun(At(D(2026, 12, 26, 9, 0)), now), null, "hora ya pasada");
        Eq(PowerRules.NextRun(new PowerPlan { When = PowerWhen.Countdown, At = now.AddMinutes(30) }, now), now.AddMinutes(30), "cuenta regresiva");
        var sab = Weekly(new TimeSpan(23, 0, 0), DayOfWeek.Saturday);
        Eq(PowerRules.NextRun(sab, now), D(2026, 12, 26, 23, 0), "semanal mismo día antes de la hora");
        Eq(PowerRules.NextRun(sab, D(2026, 12, 26, 23, 30)), D(2027, 1, 2, 23, 0), "semanal mismo día después de la hora, un solo día, cambio de año");
        var todos = Weekly(new TimeSpan(8, 0, 0), Enum.GetValues<DayOfWeek>());
        Eq(PowerRules.NextRun(todos, now), D(2026, 12, 27, 8, 0), "todos los días");
        Eq(PowerRules.NextRun(todos, D(2027, 1, 31, 9, 0)), D(2027, 2, 1, 8, 0), "cambio de mes");
        Eq(PowerRules.NextRun(todos, D(2026, 12, 31, 9, 0)), D(2027, 1, 1, 8, 0), "cambio de año");
        Eq(PowerRules.NextRun(Weekly(new TimeSpan(8, 0, 0)), now), null, "semanal sin días");
        Eq(PowerRules.NextRun(new PowerPlan { When = PowerWhen.Conditions }, now), null, "condiciones no tienen hora");

        var medianoche = Weekly(new TimeSpan(0, 0, 30), DayOfWeek.Sunday);
        Eq(PowerRules.LaunchTime(medianoche, now), D(2026, 12, 26, 23, 59, 30), "aviso cruza la medianoche");
        Eq(PowerRules.LaunchTime(At(D(2026, 12, 26, 9, 0)), now), null, "sin próximo no hay lanzamiento");

        var p = At(D(2026, 12, 26, 23, 0)); // lanzamiento 22:59
        Check(!PowerRules.IsLate(p, D(2026, 12, 26, 23, 3, 59)), "a las 4:59 no llegó tarde");
        Check(PowerRules.IsLate(p, D(2026, 12, 26, 23, 4, 1)), "a las 5:01 llegó tarde");
        var w = Weekly(new TimeSpan(23, 0, 0), DayOfWeek.Saturday);
        Check(!PowerRules.IsLate(w, D(2026, 12, 26, 23, 3, 59)), "semanal 4:59");
        Check(PowerRules.IsLate(w, D(2026, 12, 26, 23, 4, 1)), "semanal 5:01");
        Check(!PowerRules.IsLate(w, D(2026, 12, 26, 22, 58, 59)), "semanal lanzado un segundo antes no es tarde");
        Check(!PowerRules.IsLate(medianoche, D(2026, 12, 26, 23, 59, 40)), "semanal que cruza la medianoche");
        Check(PowerRules.IsLate(Weekly(new TimeSpan(23, 0, 0)), now), "semanal sin días nunca se ejecuta");
        Check(!PowerRules.IsLate(new PowerPlan { When = PowerWhen.Conditions }, now), "condiciones nunca llegan tarde");
    }

    static void Palabreo()
    {
        L.Init("es");
        Eq(PowerPhrases.Left(TimeSpan.FromSeconds(-3)), "0 s", "restante negativo");
        Eq(PowerPhrases.Left(TimeSpan.FromSeconds(44.2)), "45 s", "restante en segundos, hacia arriba");
        Eq(PowerPhrases.Left(new TimeSpan(0, 12, 5)), "12 min 05 s", "restante en minutos");
        Eq(PowerPhrases.Left(new TimeSpan(1, 5, 9)), "1 h 05 min", "restante en horas");
        Eq(PowerPhrases.Left(new TimeSpan(2, 3, 0, 0)), "2 d 3 h", "restante en días");
        Eq(PowerPhrases.ParseMinutes(" 90 "), 90, "minutos sueltos");
        Eq(PowerPhrases.ParseMinutes("1:30"), 90, "h:mm");
        Eq(PowerPhrases.ParseMinutes("45 min"), 45, "con unidad");
        foreach (var bad in new[] { "", "0", "-5", "abc", "1:75", "99999" }) Eq(PowerPhrases.ParseMinutes(bad), null, $"minutos «{bad}»");

        var now = D(2026, 12, 26, 10, 0);
        Eq(PowerPhrases.Summary(At(D(2026, 12, 26, 23, 30)), now), "Hoy a las 23:30 el equipo se va a apagar. Te aviso 60 segundos antes.", "resumen de hoy");
        var p = At(D(2026, 12, 27, 7, 0)); p.Action = PowerAction.Restart; p.WarnSeconds = 300;
        Eq(PowerPhrases.Summary(p, now), "Mañana a las 07:00 el equipo se va a reiniciar. Te aviso 5 minutos antes.", "resumen de mañana");
        Check(PowerPhrases.Day(D(2026, 12, 29, 7, 0), now).StartsWith("El mar"), "fecha con día de semana");
        Eq(PowerPhrases.Repeat(Enum.GetValues<DayOfWeek>(), new TimeSpan(8, 0, 0)), "Todos los días a las 08:00", "todos");
        Eq(PowerPhrases.Repeat(new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday }, new TimeSpan(8, 0, 0)),
            "De lunes a viernes a las 08:00", "laborales");
        var c = new PowerPlan { When = PowerWhen.Conditions, Conditions = { new() { Kind = PowerConditionKind.Idle, Minutes = 20 }, new() { Kind = PowerConditionKind.ProcessExit, Process = "steam" } } };
        Eq(PowerPhrases.Summary(c, now), "Cuando pasen 20 min sin usar el teclado ni el mouse o se cierre steam, el equipo se va a apagar. Te aviso 60 segundos antes.", "resumen con condiciones");
        c.Enabled = true;
        var later = At(D(2026, 12, 26, 23, 0)); later.Enabled = true;
        Eq(PowerPhrases.Next(new[] { c, later }, now)?.Plan.Id, later.Id, "lo próximo prefiere el que tiene hora");
        Eq(PowerPhrases.Next(new[] { c }, now)?.At, null, "solo condiciones: sin hora");
        Check(PowerPhrases.Next(new[] { At(D(2026, 12, 26, 23, 0)) }, now) is null, "desactivado no cuenta");
    }

    static void Comandos()
    {
        var args = new Dictionary<PowerAction, string>
        {
            [PowerAction.Shutdown] = "/s /hybrid /t 0", [PowerAction.FullShutdown] = "/s /t 0", [PowerAction.Restart] = "/r /t 0",
            [PowerAction.LogOff] = "/l", [PowerAction.SafeMode] = "/r /t 0", [PowerAction.SafeModeNetwork] = "/r /t 0",
            [PowerAction.Recovery] = "/r /o /t 0", [PowerAction.Firmware] = "/r /fw /t 0",
        };
        foreach (var a in Enum.GetValues<PowerAction>())
            foreach (var force in new[] { false, true })
            {
                var c = PowerRules.Command(a, force);
                if (!args.TryGetValue(a, out var want)) { Check(c is null, $"{a} force={force}: sin shutdown.exe"); continue; }
                Eq(c?.Args, force ? want + " /f" : want, $"{a} force={force}");
                Check(c?.File.EndsWith("shutdown.exe") == true, $"{a}: usa shutdown.exe");
            }
        Eq(string.Join(",", Enum.GetValues<PowerAction>().Where(PowerRules.NeedsAdmin)), "SafeMode,SafeModeNetwork,Firmware", "requieren administrador");
    }

    static void Palabras()
    {
        var words = "apagar apagar-completo reiniciar suspender hibernar cerrar-sesion bloquear apagar-pantalla modo-seguro modo-seguro-red recuperacion bios".Split(' ');
        var all = Enum.GetValues<PowerAction>();
        Eq(all.Length, 12, "doce acciones");
        for (int i = 0; i < all.Length; i++)
        {
            Eq(PowerRules.Word(all[i]), words[i], $"palabra de {all[i]}");
            Check(PowerRules.TryParseAction(words[i], out var a) && a == all[i], $"leer {words[i]}");
            Check(PowerRules.TryParseAction(words[i].ToUpperInvariant(), out a) && a == all[i], $"leer {words[i]} en mayúsculas");
        }
        foreach (var basura in new[] { "", "apagarr", "Shutdown", "3", "apagar /f", null })
            Check(!PowerRules.TryParseAction(basura!, out _), $"basura «{basura}»");
    }

    static void Validacion()
    {
        var now = D(2026, 12, 26, 10, 0);
        PowerPlan Cond(PowerCondition c) => new() { When = PowerWhen.Conditions, Conditions = { c } };
        void Bad(PowerPlan p, string what) { var m = PowerRules.Validate(p, now); Check(m is not null, $"inválido: {what} → {m}"); }
        void Good(PowerPlan p, string what) { var m = PowerRules.Validate(p, now); Check(m is null, $"válido: {what} {m}"); }

        Good(At(now.AddHours(1)), "a una hora");
        Good(Weekly(new TimeSpan(23, 0, 0), DayOfWeek.Monday), "semanal");
        Good(Cond(new() { Kind = PowerConditionKind.CpuLow, Value = 10, Minutes = 5 }), "CPU baja");
        Good(Cond(new() { Kind = PowerConditionKind.ProcessExit, Process = "handbrake" }), "programa");
        Good(Cond(new() { Kind = PowerConditionKind.Idle, Minutes = 30 }), "inactividad");
        Bad(Weekly(new TimeSpan(23, 0, 0)), "sin días");
        Bad(Weekly(new TimeSpan(24, 0, 0), DayOfWeek.Monday), "hora fuera del día");
        Bad(new PowerPlan { When = PowerWhen.Conditions }, "sin condiciones");
        Bad(Cond(new() { Kind = PowerConditionKind.ProcessExit, Process = "  " }), "proceso vacío");
        Bad(Cond(new() { Kind = PowerConditionKind.CpuLow, Value = 10, Minutes = 0 }), "0 minutos");
        Bad(Cond(new() { Kind = PowerConditionKind.Idle, Minutes = 1441 }), "1441 minutos");
        Bad(Cond(new() { Kind = PowerConditionKind.CpuLow, Value = 101, Minutes = 5 }), "CPU 101 %");
        Bad(Cond(new() { Kind = PowerConditionKind.BatteryLow, Value = 0, Minutes = 5 }), "batería 0 %");
        Bad(Cond(new() { Kind = PowerConditionKind.NetLow, Value = double.NaN, Minutes = 5 }), "umbral no numérico");
        var p = At(now.AddHours(1)); p.WarnSeconds = 9; Bad(p, "aviso corto");
        p.WarnSeconds = 3601; Bad(p, "aviso largo");
        Bad(At(now.AddMinutes(-1)), "fecha pasada");
        Bad(At(now.AddSeconds(30)), "no queda tiempo para el aviso");
        foreach (var path in new[] { "C:\\a\"b.exe", "C:\\a|b.exe", "C:\\a\nb.exe", "C:\\*.exe" })
        { var q = At(now.AddHours(1)); q.RunBefore = path; Bad(q, "RunBefore con caracteres inválidos"); }
        var r = At(now.AddHours(1)); r.RunBefore = "Z:\\no existe\\a & b.exe"; Good(r, "RunBefore inexistente no se comprueba");
        var s = At(now.AddHours(1)); s.Id = "x --accion bios"; Bad(s, "identificador raro");
        var t = At(now.AddHours(1)); t.Action = (PowerAction)99; Bad(t, "acción desconocida");
        Check(System.Text.RegularExpressions.Regex.IsMatch(new PowerPlan().Id, "^[0-9a-f]{8}$"), "Id nuevo de 8 hex");
        Eq(new PowerPlan().WarnSeconds, 60, "aviso por defecto");
    }

    static void Condiciones()
    {
        var t0 = new DateTime(2026, 12, 26, 12, 0, 0, DateTimeKind.Utc);
        ConditionTracker T(PowerConditionKind k, double v = 10, int min = 1) => new(new PowerCondition { Kind = k, Value = v, Minutes = min });
        // Muestras cada 5 s desde «from» a «to» (incluidos); devuelve el último resultado.
        bool Feed(ConditionTracker c, int from, int to, double? v) { bool r = false; for (int s = from; s <= to; s += 5) r = c.Update(t0.AddSeconds(s), v); return r; }

        var a = T(PowerConditionKind.CpuLow);
        Check(!Feed(a, 0, 55, 5), "ventana incompleta");
        Check(a.Update(t0.AddSeconds(60), 5), "ventana completa bajo el umbral");
        Check(a.Update(t0.AddSeconds(65), 50), "un pico corto no corta");
        var b = T(PowerConditionKind.CpuLow);
        Feed(b, 0, 55, 80);
        Check(!b.Update(t0.AddSeconds(60), 0), "un pico bajo corto no dispara");

        var n = T(PowerConditionKind.CpuLow);
        Feed(n, 0, 55, 5); n.Update(t0.AddSeconds(60), null);
        Check(!Feed(n, 65, 120, 5), "sin dato reinicia");
        Check(n.Update(t0.AddSeconds(125), 5), "se cumple tras una ventana nueva");

        var h = T(PowerConditionKind.CpuLow);
        Feed(h, 0, 55, 5);
        Check(!h.Update(t0.AddSeconds(86), 5), "hueco de 31 s reinicia");
        var h2 = T(PowerConditionKind.CpuLow);
        Feed(h2, 0, 30, 5);
        Check(h2.Update(t0.AddSeconds(60), 5), "hueco de 30 s no reinicia");
        var back = T(PowerConditionKind.CpuLow);
        Feed(back, 0, 60, 5);
        Check(!back.Update(t0.AddSeconds(59), 5), "reloj hacia atrás reinicia");
        var rs = T(PowerConditionKind.CpuLow);
        Feed(rs, 0, 60, 5); rs.Reset();
        Check(!rs.Update(t0.AddSeconds(65), 5), "Reset");

        Check(Feed(T(PowerConditionKind.CpuLow), 0, 60, 10), "CPU justo en el umbral cumple");
        Check(Feed(T(PowerConditionKind.NetLow), 0, 60, 10), "red justo en el umbral cumple");
        Check(Feed(T(PowerConditionKind.BatteryLow, 20), 0, 60, 20), "batería justo en el umbral cumple");
        Check(!Feed(T(PowerConditionKind.BatteryLow, 20), 0, 60, 21), "batería sobre el umbral");
        Check(Feed(T(PowerConditionKind.CpuTempHigh, 80), 0, 60, 80), "temperatura justo en el umbral cumple");
        Check(!Feed(T(PowerConditionKind.CpuTempHigh, 80), 0, 60, 79), "temperatura bajo el umbral");

        var idle = T(PowerConditionKind.Idle, 0, 10);
        Check(!Feed(idle, 0, 595, 9000), "inactivo: no cuenta lo anterior a empezar a mirar (vuelta de suspensión)");
        Check(idle.Update(t0.AddSeconds(600), 9600), "inactivo 600 s mirados cumple");
        Check(!idle.Update(t0.AddSeconds(605), 3), "tocó el mouse");
        Check(!idle.Update(t0.AddSeconds(610), null), "inactividad sin dato");
        Check(!idle.Update(t0.AddSeconds(3600), 4000), "tras un hueco se vuelve a contar desde cero");

        var x = T(PowerConditionKind.ProcessExit);
        Check(!Feed(x, 0, 120, 0), "programa que nunca corrió");
        x.Update(t0.AddSeconds(125), 1);
        Check(x.Update(t0.AddSeconds(130), 0), "corrió y salió");
        Check(!x.Update(t0.AddSeconds(135), 1), "volvió a abrir");
        Check(x.Update(t0.AddSeconds(140), 0), "volvió a salir");
        x.Update(t0.AddSeconds(145), null);
        Check(!x.Update(t0.AddSeconds(150), 0), "tras sin dato hay que volver a verlo");
        x.Update(t0.AddSeconds(155), 1);
        Check(!x.Update(t0.AddSeconds(200), 0), "tras un hueco hay que volver a verlo");
    }

    static void Xml()
    {
        XNamespace ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";
        var now = D(2026, 12, 26, 10, 0);
        const string exe = @"C:\Mis programas\R&D <x>\SPECS.exe", user = @"PC\Juan & <Ana>";
        XElement Load(string s) => XDocument.Parse(s).Root!;
        string? V(XElement r, string name) => r.Descendants(ns + name).FirstOrDefault()?.Value;

        var prev = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("ar-SA"); // calendario y dígitos distintos
        var once = At(D(2026, 12, 26, 23, 0)); once.Id = "0a1b2c3d";
        var xml = PowerRules.TaskXml(once, exe, user, false, now);
        CultureInfo.CurrentCulture = prev;

        Check(xml.StartsWith("<?xml version=\"1.0\" encoding=\"UTF-16\"?>"), "declaración UTF-16");
        var r = Load(xml);
        Eq(V(r, "StartBoundary"), "2026-12-26T22:59:00", "inicio = acción menos aviso, formato fijo");
        Eq(V(r, "EndBoundary"), "2026-12-26T23:09:00", "EndBoundary");
        Eq(V(r, "DeleteExpiredTaskAfter"), "PT1H", "DeleteExpiredTaskAfter");
        Check(r.Descendants(ns + "TimeTrigger").Any(), "TimeTrigger");
        Eq(V(r, "StartWhenAvailable"), "false", "StartWhenAvailable");
        Eq(V(r, "MultipleInstancesPolicy"), "IgnoreNew", "IgnoreNew");
        Eq(V(r, "DisallowStartIfOnBatteries"), "false", "arranca a batería");
        Eq(V(r, "StopIfGoingOnBatteries"), "false", "sigue a batería");
        Eq(V(r, "WakeToRun"), "false", "sin despertar");
        Eq(V(r, "RunLevel"), "LeastPrivilege", "sin elevar");
        Eq(V(r, "AllowStartOnDemand"), "true", "a pedido");
        Eq(V(r, "Arguments"), "--energia 0a1b2c3d", "sin --accion");
        Eq(V(r, "Command"), exe, "ruta con & < y espacios");
        Check(r.Descendants(ns + "UserId").All(u => u.Value == user), "usuario escapado");

        once.Action = PowerAction.SafeMode; once.WakeToRun = true;
        r = Load(PowerRules.TaskXml(once, exe, user, true, now));
        Eq(V(r, "RunLevel"), "HighestAvailable", "elevada");
        Eq(V(r, "AllowStartOnDemand"), "false", "elevada no se lanza a pedido");
        Eq(V(r, "Arguments"), "--energia 0a1b2c3d --accion modo-seguro", "con --accion");
        Eq(V(r, "WakeToRun"), "true", "despierta");

        var w = Weekly(new TimeSpan(23, 0, 0), DayOfWeek.Monday, DayOfWeek.Saturday);
        r = Load(PowerRules.TaskXml(w, exe, user, false, now));
        Eq(V(r, "StartBoundary"), "2026-12-26T22:59:00", "semanal inicio");
        Eq(string.Join(",", r.Descendants(ns + "DaysOfWeek").Single().Elements().Select(e => e.Name.LocalName)), "Monday,Saturday", "días");
        Eq(V(r, "WeeksInterval"), "1", "cada semana");
        Check(!r.Descendants(ns + "EndBoundary").Any() && !r.Descendants(ns + "DeleteExpiredTaskAfter").Any(), "semanal no vence");

        var m = Weekly(new TimeSpan(0, 0, 30), DayOfWeek.Sunday, DayOfWeek.Wednesday);
        r = Load(PowerRules.TaskXml(m, exe, user, false, now));
        Eq(V(r, "StartBoundary")![10..], "T23:59:30", "semanal cruza medianoche");
        Eq(string.Join(",", r.Descendants(ns + "DaysOfWeek").Single().Elements().Select(e => e.Name.LocalName)), "Tuesday,Saturday", "días corridos");

        bool Throws(PowerPlan p) { try { PowerRules.TaskXml(p, exe, user, true, now); return false; } catch (ArgumentException) { return true; } }
        var bad = At(D(2026, 12, 26, 23, 0)); bad.Id = "x --accion bios";
        Check(Throws(bad), "identificador raro no llega a la tarea");
        Check(Throws(new PowerPlan { When = PowerWhen.Conditions }), "condiciones no tienen tarea");
        Check(Throws(Weekly(new TimeSpan(8, 0, 0))), "semanal sin días no tiene tarea");
    }

    const string Id = "{11111111-2222-3333-4444-555555555555}";

    /// <summary>bcdedit de mentira: guarda la entrada, la secuencia y la marca permanente.</summary>
    sealed class Bcd : IBcd
    {
        public List<string> Log = new();
        public string Others = "";          // bloques extra de /enum all /v
        public bool Entry, Sequence, Permanent, Throw;
        public string? FailOn;                  // prefijo del comando que falla
        public string CopyText = "The entry was successfully copied to " + Id + ".";
        public (int Code, string Output) Run(string args)
        {
            Log.Add(args);
            if (FailOn is not null && args.StartsWith(FailOn)) return Throw ? throw new TimeoutException() : (1, "error");
            if (args.StartsWith("/copy")) { Entry = true; return (0, CopyText); }
            if (args.StartsWith("/bootsequence")) Sequence = true;
            if (args == "/deletevalue {bootmgr} bootsequence") { if (!Sequence) return (1, "no element"); Sequence = false; }
            if (args == "/deletevalue {current} safeboot") { if (!Permanent) return (1, "no element"); Permanent = false; }
            if (args.StartsWith("/delete ")) { if (!Entry) return (1, "not found"); Entry = false; }
            if (args == "/enum {current}") return (0, "identifier {current}\r\ndescription safeboot test\r\n" + (Permanent ? "safeboot                Minimal\r\n" : ""));
            if (args == "/enum all /v") return (0, (Entry ? "identifier " + Id + "\r\n" : "") + (Sequence ? "bootsequence " + Id + "\r\n" : "") + Others);
            return (0, "ok");
        }
    }

    static void Arranque()
    {
        foreach (var network in new[] { false, true })
        {
            var b = new Bcd();
            var r = new SafeBoot(b, @"C:\mi carpeta\bcd.bak").Arm(network);
            Check(r.Ok && r.Guid == Id && r.Error == "", $"camino feliz red={network}");
            Eq(string.Join("|", b.Log), string.Join("|", "/enum {current}", "/export \"C:\\mi carpeta\\bcd.bak\"", "/copy {current} /d \"SPECS OPTIMUS - Modo seguro\"",
                $"/set {Id} safeboot {(network ? "network" : "minimal")}", $"/displayorder {Id} /remove", $"/bootsequence {Id}"), "orden exacto");
        }
        foreach (var step in new[] { "/enum {current}", "/export", "/copy", "/set", "/displayorder", "/bootsequence" })
            foreach (var throws in new[] { false, true })
            {
                var b = new Bcd { FailOn = step, Throw = throws };
                var r = new SafeBoot(b, "bak").Arm(false);
                Check(!r.Ok && r.Guid == "" && r.Error != "" && !b.Entry && !b.Sequence, $"falla en {step} (excepción={throws}): no queda nada");
            }
        var stuck = new Bcd { FailOn = "/delete " };
        var s = new SafeBoot(new Failing(stuck, "/bootsequence"), "bak").Arm(false);
        Check(!s.Ok && s.Guid == Id && s.Error.Contains("deshacer"), "si no se puede deshacer, devuelve el identificador y lo dice");

        foreach (var text in new[] { "La entrada se copió correctamente en {0}.", "The entry was successfully copied to {0}.", "A entrada foi copiada com êxito para {0}." })
        {
            var r = new SafeBoot(new Bcd { CopyText = string.Format(text, Id) }, "bak").Arm(false);
            Check(r.Ok && r.Guid == Id, "identificador en: " + text);
        }
        foreach (var text in new[] { "Listo.", "copied to {1111 & calc}", "copied to {current}", "copied to {11111111-2222-3333-4444-55555555555Z}" })
        {
            var b = new Bcd { CopyText = text };
            var r = new SafeBoot(b, "bak").Arm(false);
            Check(!r.Ok && !b.Sequence && !b.Log.Any(l => l.StartsWith("/set")), "sin identificador válido: " + text);
        }
        Eq(SafeBoot.ParseGuid("x " + Id + " & calc"), Id, "solo se toma el identificador");
        Eq(SafeBoot.ParseGuid(""), null, "salida vacía");

        foreach (var evil in new[] { Id + " & calc", "{current}", "", Id + "\n" })
        {
            var b = new Bcd { Entry = true };
            Check(!new SafeBoot(b, "bak").Disarm(evil) && !b.Log.Any(l => l.StartsWith("/delete ")), "Disarm no borra con identificador malo: " + evil.Trim());
        }

        var f = new Bcd { Permanent = true };
        var pr = new SafeBoot(f, "bak").Arm(false);
        Check(!pr.Ok && pr.Guid == "" && pr.Error != "" && f.Log.Count == 1 && !f.Entry, "Arm con {current} permanente no toca nada");
        var sb = new SafeBoot(f, "bak");
        Check(sb.IsPermanent(), "detecta la marca permanente");
        Check(sb.ClearPermanent() && !sb.IsPermanent(), "quita la marca permanente");
        Check(sb.ClearPermanent(), "quitarla dos veces");
        Check(!new SafeBoot(new Bcd { Permanent = true, FailOn = "/deletevalue" }, "bak").ClearPermanent(), "informa si no pudo quitarla");

        var d = new Bcd { Entry = true, Sequence = true };
        var ds = new SafeBoot(d, "bak");
        Check(ds.Disarm(Id) && !d.Entry && !d.Sequence, "Disarm");
        Check(ds.Disarm(Id), "Disarm dos veces");
        var ns = new Bcd { Entry = true };
        Check(new SafeBoot(ns, "bak").Disarm(Id) && !ns.Entry, "sin secuencia (código 1) igual borra la entrada");
        Check(!new SafeBoot(new Bcd { Entry = true, FailOn = "/delete " }, "bak").Disarm(Id), "informa si la entrada sigue");
        Check(!new SafeBoot(new Bcd { Entry = true, Sequence = true, FailOn = "/deletevalue" }, "bak").Disarm(Id), "informa si la secuencia sigue");
        Check(!new SafeBoot(new Bcd { FailOn = "/enum" }, "bak").Disarm(Id), "sin poder verificar no da por hecho");
    }

    static void Argumentos()
    {
        PowerArgs? P_(string line) => PowerArgs.Parse(line.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        Check(P_("--inicio-windows --relanzar") is null && P_("") is null, "argumentos ajenos");
        var a = P_("--energia 0a1b2c3d")!;
        Check(a.Mode == PowerMode.Plan && a.Id == "0a1b2c3d" && a.Action is null, "--energia");
        a = P_("--energia 0a1b2c3d --accion modo-seguro")!;
        Check(a.Mode == PowerMode.Plan && a.Action == PowerAction.SafeMode, "--accion");
        a = P_("--energia-ahora apagar")!;
        Check(a.Mode == PowerMode.Now && a.Action == PowerAction.Shutdown && a.WarnSeconds == 60 && !a.Force && !a.OpenSpecs, "--energia-ahora");
        a = P_("--energia-ahora reiniciar --aviso 5 --forzar --abrir-specs")!;
        Check(a.WarnSeconds == 10 && a.Force && a.OpenSpecs, "opciones; aviso nunca menor que 10");
        Eq(P_("--energia-ahora reiniciar --aviso 99999")!.WarnSeconds, 3600, "aviso máximo");
        Check(P_("--energia-cancelar")!.Mode == PowerMode.Cancel, "cancelar");
        Check(P_("--desinstalar-energia")!.Mode == PowerMode.Uninstall, "desinstalar");
        Check(P_("--energia-admin limpiar-arranque")!.Mode == PowerMode.CleanBoot, "limpiar");
        Check(P_("--energia-admin quitar-permanente")!.Mode == PowerMode.ClearPermanent, "quitar permanente");
        var plan = At(D(2027, 1, 1, 10, 0)); plan.Id = "0a1b2c3d"; plan.Action = PowerAction.SafeMode;
        a = PowerArgs.Parse(new[] { "--energia-admin", "crear-tarea", plan.Id, "--usuario", @"PC\Juan Pérez", "--plan", PowerArgs.EncodePlan(plan) })!;
        Check(a.Mode == PowerMode.CreateTask && a.User == @"PC\Juan Pérez" && a.Plan!.Action == PowerAction.SafeMode && a.Plan.At == plan.At, "crear-tarea");
        Check(PowerArgs.Parse(new[] { "--energia-admin", "crear-tarea", "ffffffff", "--usuario", "Juan", "--plan", PowerArgs.EncodePlan(plan) })!.Mode == PowerMode.Invalid, "plan de otro id");
        Check(PowerArgs.Parse(new[] { "--energia-admin", "crear-tarea", plan.Id, "--usuario", "a\"b", "--plan", PowerArgs.EncodePlan(plan) })!.Mode == PowerMode.Invalid, "usuario raro");
        Check(PowerArgs.Parse(new[] { "--energia-admin", "crear-tarea", plan.Id, "--usuario", "Juan", "--plan", "no-es-base64" })!.Mode == PowerMode.Invalid, "plan ilegible");
        foreach (var bad in new[] { "--energia", "--energia ../x", "--energia 0a1b2c3d --accion nada", "--energia 0a1b2c3d sobra", "--energia-ahora", "--energia-ahora volar",
            "--energia-ahora apagar --aviso x", "--energia-ahora apagar --otro", "--energia-admin", "--energia-admin formatear", "--energia-cancelar x", "x --energia-cancelar", "--energia-raro" })
            Check(P_(bad)?.Mode == PowerMode.Invalid, "inválido: " + bad);

        var xml = XDocument.Parse(BootTasks.CleanupXml(Id, @"C:\Windows\System32", "SPECS-Energia-Limpieza")).Root!;
        XNamespace ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";
        Check(xml.Descendants(ns + "BootTrigger").Any() && xml.Descendants(ns + "UserId").Single().Value == "S-1-5-18", "limpieza: al iniciar, como SYSTEM");
        var cmds = xml.Descendants(ns + "Command").Select(c => c.Value).ToList();
        Check(cmds.Count == 3 && cmds.All(c => !c.Contains("SPECS.exe", StringComparison.OrdinalIgnoreCase) && c.Contains("System32")), "limpieza: solo programas de Windows");
        Check(xml.Descendants(ns + "Arguments").First().Value == "/delete " + Id, "limpieza: borra la entrada");
        bool threw = false; try { BootTasks.CleanupXml(Id + " & calc", "x", "t"); } catch (ArgumentException) { threw = true; }
        Check(threw, "limpieza: identificador malo");
        Check(Enum.GetValues<PowerAction>().All(x => PowerText.Name(x).Length > 0 && PowerText.Warning(x).EndsWith('.')), "textos de las acciones");
    }

    static PowerPlan Find(PowerStore s, string id) { s.TryFind(id, out var p); return p!; }

    static void Datos()
    {
        var dir = Path.Combine(Path.GetTempPath(), "specs-energia-" + Guid.NewGuid().ToString("N"));
        var file = Path.Combine(dir, "energia.json");
        var store = new PowerStore(file);
        Check(store.Load()!.Plans.Count == 0, "sin archivo");
        var p = Weekly(new TimeSpan(23, 0, 0), DayOfWeek.Monday);
        p.WarnSeconds = 30;
        p.Enabled = true; p.Conditions.Add(new() { Kind = PowerConditionKind.NetLow, Value = 50, Minutes = 5 });
        Check(store.Update(d => d.Plans.Add(p)), "guardar");
        var q = Find(store, p.Id);
        Check(q.Time == p.Time && q.Days.SequenceEqual(p.Days) && q.Conditions.Single().Value == 50 && q.Enabled, "ida y vuelta del plan");
        for (int i = 0; i < 40; i++) store.Record(PowerAction.Lock, "Ahora mismo", "hecho " + i);
        var h = store.Load()!.History;
        Check(h.Count == 30 && h[0].Result == "hecho 39", "historial de 30, lo nuevo primero");
        store.Record(PowerAction.Restart, "Programado", "tarde", p.Id, x => x.Enabled = false);
        q = Find(store, p.Id);
        Check(q.LastResult == "tarde" && q.LastRun is not null && !q.Enabled, "resultado en el plan");
        store.Update(d => { for (int i = 0; i < 40; i++) d.Plans.Add(Weekly(TimeSpan.Zero, DayOfWeek.Monday)); });
        Eq(store.Load()!.Plans.Count, 30, "los desactivados viejos se descartan");
        Check(!File.Exists(file + ".tmp"), "sin temporal");
        File.WriteAllText(file, "{ esto no es json");
        Check(store.Load()!.Plans.Count == 0 && File.Exists(file + ".danado"), "archivo dañado: copia y de cero");
        File.WriteAllText(file, "{\"Plans\":[null,{\"Id\":null,\"Days\":null,\"Conditions\":[null]}],\"History\":null}");
        var d2 = store.Load()!;
        Check(d2.Plans.Count == 0 && d2.History.Count == 0, "nulos saneados");
        Parallel.For(0, 20, i => store.Update(d => d.History.Add(new PowerHistoryEntry { Result = "x" })));
        Eq(store.Load()!.History.Count, 20, "escrituras simultáneas no se pisan");
        Directory.Delete(dir, true);
    }

    static void Revision()
    {
        var now = D(2026, 12, 26, 10, 0);
        // Posponer: un plan nuevo de una sola vez.
        var p = PowerRules.Postponed(PowerAction.Restart, 15, 60, true, @"C:\a.exe", true, true, now);
        Check(p.WakeToRun && p.When == PowerWhen.At && p.At == now.AddMinutes(15).AddSeconds(60) && p.Action == PowerAction.Restart && p.Force && p.OpenSpecs && p.Enabled
            && p.WarnSeconds == 60 && p.RunBefore == @"C:\a.exe" && PowerRules.Validate(p, now) is null, "pospuesto: plan de una vez");
        Eq(PowerRules.LaunchTime(p, now), now.AddMinutes(15), "pospuesto: el aviso vuelve a los minutos pedidos");

        // Administrador: solo con hora.
        foreach (var a in Enum.GetValues<PowerAction>())
        {
            var c = new PowerPlan { Action = a, When = PowerWhen.Conditions, Conditions = { new() { Kind = PowerConditionKind.Idle, Minutes = 5 } } };
            Check((PowerRules.Validate(c, now) is null) == !PowerRules.NeedsAdmin(a), $"{a} con condiciones");
            var t = At(now.AddHours(1)); t.Action = a;
            Check(PowerRules.Validate(t, now) is null, $"{a} con hora");
        }

        // Rutas de red o de dispositivo.
        foreach (var path in new[] { @"\\servidor\x.exe", @"\\?\C:\x.exe", @"\\.\pipe\x", "//servidor/x.exe", @"\/servidor/x" })
        { var q = At(now.AddHours(1)); q.RunBefore = path; Check(PowerRules.IsRemotePath(path) && PowerRules.Validate(q, now) is not null, "ruta rechazada: " + path); }
        Check(!PowerRules.IsRemotePath(@"C:\x.exe") && !PowerRules.IsRemotePath(""), "ruta local");

        // Apagar sin hibernación.
        Eq(PowerRules.WithoutHybrid("/s /hybrid /t 0 /f"), "/s /t 0 /f", "reintento sin /hybrid");
        Eq(PowerRules.WithoutHybrid("/r /t 0"), null, "sin /hybrid no hay reintento");

        // Retomar un aviso que quedó abierto al salir.
        var at = At(D(2026, 12, 26, 10, 0));
        Eq(PowerRules.DueRun(at, D(2026, 12, 26, 9, 58)), null, "todavía no toca");
        Eq(PowerRules.DueRun(at, D(2026, 12, 26, 9, 59)), at.At, "en la ventana del aviso");
        Eq(PowerRules.DueRun(at, D(2026, 12, 26, 10, 5)), at.At, "hasta 5 minutos después");
        Eq(PowerRules.DueRun(at, D(2026, 12, 26, 10, 6)), null, "pasados 5 minutos no");
        var w = Weekly(new TimeSpan(10, 0, 0), DayOfWeek.Saturday);
        Eq(PowerRules.DueRun(w, D(2026, 12, 26, 10, 3)), D(2026, 12, 26, 10, 0), "semanal retomado");
        w.LastRun = D(2026, 12, 26, 9, 59, 30);
        Eq(PowerRules.DueRun(w, D(2026, 12, 26, 10, 3)), null, "semanal ya atendido");
        w.LastRun = D(2026, 12, 19, 9, 59, 30);
        Eq(PowerRules.DueRun(w, D(2026, 12, 26, 10, 3)), D(2026, 12, 26, 10, 0), "semanal atendido la semana anterior");
        Eq(PowerRules.DueRun(new PowerPlan { When = PowerWhen.Conditions }, now), null, "condiciones no");
        w.LastRun = D(2026, 12, 26, 10, 3); // creado a las 10:03 para los sábados a las 10:00
        Eq(PowerRules.DueRun(w, D(2026, 12, 26, 10, 3)), null, "semanal recién creado, con la hora recién pasada: no se dispara");
        w.LastRun = D(2026, 12, 26, 9, 59, 30); // creado dentro del tiempo de aviso
        Eq(PowerRules.NextRun(w, D(2026, 12, 26, 9, 59, 30)), D(2027, 1, 2, 10, 0), "semanal creado dentro del aviso: la próxima es en una semana");
        Eq(PowerRules.NextRun(w, D(2027, 1, 1, 0, 0)), D(2027, 1, 2, 10, 0), "y a la semana siguiente sigue en pie");
        w.LastRun = D(2031, 1, 1);
        Eq(PowerRules.DueRun(w, D(2026, 12, 26, 10, 3)), D(2026, 12, 26, 10, 0), "LastRun de un reloj adelantado no frena el semanal");

        // Argumentos.
        var args = PowerArgs.Parse(new[] { "--energia-admin", "borrar-tarea", "0a1b2c3d" })!;
        Check(args.Mode == PowerMode.DeleteTask && args.Id == "0a1b2c3d", "borrar-tarea");
        foreach (var bad in new[] { "../x", "0a1b2c3d\n", "Limpieza" })
            Check(PowerArgs.Parse(new[] { "--energia-admin", "borrar-tarea", bad })!.Mode == PowerMode.Invalid, "borrar-tarea inválido: " + bad.Trim());

        // Estructura de lo que se lee del disco.
        var dir = Path.Combine(Path.GetTempPath(), "specs-energia-" + Guid.NewGuid().ToString("N"));
        var file = Path.Combine(dir, "energia.json");
        var store = new PowerStore(file);
        PowerPlan Ok() => At(D(2020, 1, 1));   // la hora pasada no importa al leer
        var bads = new List<PowerPlan>();
        void B(Action<PowerPlan> spoil) { var x = Ok(); spoil(x); bads.Add(x); }
        B(x => x.Id = "x --accion bios"); B(x => x.Action = (PowerAction)99); B(x => x.When = (PowerWhen)9); B(x => x.WarnSeconds = 1);
        B(x => x.WarnSeconds = 100000); B(x => x.At = default);
        B(x => x.When = PowerWhen.Weekly);
        B(x => { x.When = PowerWhen.Weekly; x.Days.Add((DayOfWeek)9); });
        B(x => x.When = PowerWhen.Conditions);
        B(x => { x.When = PowerWhen.Conditions; x.Conditions.Add(new() { Kind = PowerConditionKind.CpuLow, Value = 500, Minutes = 5 }); });
        B(x => { x.When = PowerWhen.Conditions; x.Conditions.Add(new() { Kind = (PowerConditionKind)40, Value = 5, Minutes = 5 }); });
        var good = Ok();
        var admin = Ok(); admin.Action = PowerAction.Firmware; admin.When = PowerWhen.Conditions; admin.Conditions.Add(new() { Kind = PowerConditionKind.Idle, Minutes = 5 });
        Directory.CreateDirectory(dir);
        File.WriteAllText(file, System.Text.Json.JsonSerializer.Serialize(new PowerData { Plans = bads.Append(good).Append(admin).ToList() }));
        Eq(string.Join(",", store.Load()!.Plans.Select(x => x.Id)), $"{good.Id},{admin.Id}", "solo pasan los planes bien armados (el de administrador lo apaga la instancia principal)");
        Check(store.TryFind(good.Id, out var found) && found!.Id == good.Id, "TryFind");
        Check(store.TryFind("ffffffff", out found) && found is null, "TryFind: no existe");

        // Las tareas elevadas sin borrar no se descartan.
        store.Update(d => { var k = Ok(); k.Id = "aaaaaaaa"; k.Action = PowerAction.SafeMode; k.TaskRegistered = true; d.Plans.Insert(0, k); for (int i = 0; i < 40; i++) d.Plans.Add(Ok()); });
        Check(store.TryFind("aaaaaaaa", out found) && found is not null, "plan elevado con tarea pendiente de borrar se conserva");

        // No se pudo leer no es lo mismo que vacío.
        File.Delete(file); Directory.CreateDirectory(file);
        using (var locked = new FileStream(Path.Combine(dir, "x"), FileMode.Create)) { }
        var unreadable = new PowerStore(Path.Combine(dir, "x"));
        using (var hold = new FileStream(Path.Combine(dir, "x"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Check(unreadable.Load() is null, "no se pudo leer: null");
            Check(!unreadable.TryFind(good.Id, out _), "no se pudo leer: TryFind false");
            Check(!unreadable.Update(_ => { }), "no se pudo leer: no se pisa");
        }
        Directory.Delete(dir, true);

        // bcdedit: la tarea de limpieza va antes de la secuencia.
        var b = new Bcd();
        int before = -1;
        var r = new SafeBoot(b, "bak").Arm(false, g => { before = b.Log.Count; return g == Id; });
        Check(r.Ok && before >= 0 && b.Log.FindIndex(l => l.StartsWith("/bootsequence")) == before, "gancho justo antes de /bootsequence");
        var b2 = new Bcd();
        r = new SafeBoot(b2, "bak").Arm(false, _ => false);
        Check(!r.Ok && r.Guid == "" && !b2.Entry && !b2.Sequence && !b2.Log.Any(l => l.StartsWith("/bootsequence")), "sin tarea de limpieza no se arma");

        // Huérfanas.
        const string O = "{aaaaaaaa-0000-0000-0000-000000000001}", C = "{aaaaaaaa-0000-0000-0000-000000000002}",
            Df = "{aaaaaaaa-0000-0000-0000-000000000003}", N = "{aaaaaaaa-0000-0000-0000-000000000004}";
        string Block(string g, string desc) => $"\r\nCargador de arranque de Windows\r\n-------------------------------\r\nIdentificador           {g}\r\ndevice                  partition=C:\r\ndescription             {desc}\r\ninherit                 {N}\r\n";
        const string Mine = "SPECS OPTIMUS - Modo seguro";
        var all = Block(O, Mine) + Block(C, Mine) + Block(Df, Mine) + Block(N, Mine + " viejo") + Block(N, "Windows 11");
        var bcd = new Scripted { All = all, Current = Block(C, Mine), Default = Block(Df, "Windows 11") };
        new SafeBoot(bcd, "bak").RemoveOrphans();
        Eq(string.Join("|", bcd.Deleted), "/delete " + O, "solo la huérfana: ni la en uso, ni la predeterminada, ni otras");
        bcd = new Scripted { All = all, Current = null, Default = Block(Df, "Windows 11") };
        new SafeBoot(bcd, "bak").RemoveOrphans();
        Eq(bcd.Deleted.Count, 0, "sin saber cuál está en uso no se borra nada");
    }

    sealed class Scripted : IBcd
    {
        public string All = ""; public string? Current, Default;
        public List<string> Deleted = new();
        public (int Code, string Output) Run(string args)
        {
            if (args == "/enum {current} /v") return Current is null ? (1, "") : (0, Current);
            if (args == "/enum {default} /v") return Default is null ? (1, "") : (0, Default);
            if (args == "/enum all /v") return (0, All);
            if (args.StartsWith("/delete ")) Deleted.Add(args);
            return (0, "");
        }
    }

    static void Muestreo()
    {
        var t = D(2026, 12, 26, 12, 0);
        var cpu = new CpuRate();
        Check(cpu.Next(100, 200) is null, "CPU: la primera sin dato");
        Eq(cpu.Next(175, 300), 25.0, "CPU 25 %");
        Check(cpu.Next(175, 300) is null, "CPU: sin avance");
        Check(cpu.Next(10, 400) is null, "CPU: contador que retrocede");
        var net = new NetRate();
        Dictionary<string, long> N(long a, long? b = null) { var d = new Dictionary<string, long> { ["a"] = a }; if (b is { } v) d["b"] = v; return d; }
        Check(net.Next(t, N(1000, 0)) is null, "red: la primera sin dato");
        Eq(net.Next(t.AddSeconds(5), N(1000 + 5120, 5120)), 2.0, "red: KB/s sumando");
        Check(net.Next(t.AddSeconds(10), N(0, 6000)) is null, "red: contador que retrocede");
        Check(net.Next(t.AddSeconds(15), N(10)) is null, "red: interfaz que se cae");
        Check(net.Next(t.AddSeconds(20), new Dictionary<string, long>()) is null && net.Next(t.AddSeconds(25), new Dictionary<string, long>()) is null, "red: sin interfaces");
    }

    /// <summary>Hace fallar además otro comando.</summary>
    sealed class Failing(IBcd inner, string prefix) : IBcd
    {
        public (int Code, string Output) Run(string args) => args.StartsWith(prefix) ? (1, "error") : inner.Run(args);
    }
}

namespace Specs.Core { public sealed class AppSettings { public string Language { get; set; } = ""; public long InstallerLanguageStamp { get; set; } public void Save() { } public static bool LoadFailed => false; } }

// En Linux no hay permisos de Windows para objetos compartidos: alcanza con un mutex común.
namespace Specs.Services { static class SharedSync { public static System.Threading.Mutex Mutex(string name) => new(false, name); } }
