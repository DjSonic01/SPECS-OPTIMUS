using System.Text;
using System.Text.RegularExpressions;
using Specs.Core;

// Lo mínimo de WPF que piden los archivos enlazados.
namespace System.Windows
{
    public sealed class Application { public static Application? Current => null; public Threading.Dispatcher Dispatcher => new(); }
}
namespace System.Windows.Threading { public sealed class Dispatcher { public void BeginInvoke(Action a) => a(); } }

static class P
{
    static int total, fails;
    static void Check(bool ok, string what) { total++; if (!ok) { fails++; Console.WriteLine($"FAIL {what}"); } }
    static void Eq<T>(T got, T want, string what) => Check(EqualityComparer<T>.Default.Equals(got, want), $"{what}: {got} (esperado {want})");

    static int Main()
    {
        Categorias();
        Buscador();
        Horario();
        Prioridad();
        Franjas();
        Restauracion();
        Energia();
        Lista();
        Importacion();
        Console.WriteLine($"{total - fails}/{total} pruebas OK");
        return fails == 0 ? 0 : 1;
    }

    static string Source()
    {
        foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            for (var d = new DirectoryInfo(start); d is not null; d = d.Parent)
                if (Directory.Exists(Path.Combine(d.FullName, "src", "SPECS"))) return Path.Combine(d.FullName, "src", "SPECS");
        throw new DirectoryNotFoundException("src/SPECS");
    }

    // La paleta vive junto a WPF: se lee el código fuente.
    static void Categorias()
    {
        var src = File.ReadAllText(Path.Combine(Source(), "Services", "ThemeService.cs"));
        var list = src.Split("Themes =")[1].Split("AccentOption[] Accents")[0];
        var blocks = Regex.Split(list, @"(?=new\("")").Where(b => b.StartsWith("new(\"", StringComparison.Ordinal)).ToList();
        // en una skin, a la clave de su decoración le sigue IsSkin = true
        var skins = blocks.Where(b => Regex.IsMatch(b, @"""\w+"",\s*true,")).ToList();
        Check(skins.Count >= 37, $"se leyeron las skins: {skins.Count}");
        foreach (var b in skins)
        {
            var name = b.Split('"')[1];
            var m = Regex.Match(b, @"Category: ""([^""]+)""");
            Check(m.Success && SkinRules.Categories.Contains(m.Groups[1].Value), $"«{name}» tiene una categoría conocida");
        }
        foreach (var c in SkinRules.Categories)
            Check(list.Contains($"Category: \"{c}\""), $"la categoría {c} tiene skins");
        foreach (var f in ProfileRules.Factory().Where(p => p.Theme.Length > 0))
            Check(list.Contains($"new(\"{f.Theme}\""), $"el tema de fábrica de {f.Name} existe");
    }

    static void Buscador()
    {
        Check(SkinRules.Matches("", "Cómic Pop"), "búsqueda vacía");
        Check(SkinRules.Matches("comic", "Cómic Pop"), "sin tildes");
        Check(SkinRules.Matches("CÓMIC", "comic pop"), "sin mayúsculas ni tildes de ningún lado");
        Check(SkinRules.Matches("neon violeta", "DJ Neón", "brillo neón violeta/celeste"), "varias palabras, en nombre o descripción");
        Check(!SkinRules.Matches("neon rojo", "DJ Neón", "violeta"), "tienen que estar todas");
        Check(SkinRules.InFilter(SkinRules.All, "DJ", false), "todas");
        Check(SkinRules.InFilter(SkinRules.Favorites, "DJ", true) && !SkinRules.InFilter(SkinRules.Favorites, "DJ", false), "favoritas");
        Check(SkinRules.InFilter("DJ", "DJ", false) && !SkinRules.InFilter("Mar", "DJ", true), "por categoría");
    }

    static TimeSpan H(int h, int m = 0) => new(h, m, 0);
    static DateTime At(int day, int h, int m = 0) => new(2027, 3, day, h, m, 0);   // el 1/3/2027 es lunes

    static void Horario()
    {
        Check(SkinScheduleRules.TryTime("07:30", out var t) && t == H(7, 30), "hora válida");
        foreach (var bad in new[] { "24:00", "7:00", "aa", "", "12:60", null })
            Check(!SkinScheduleRules.TryTime(bad, out _), $"hora inválida: {bad}");
        Eq(SkinScheduleRules.Current(At(10, 12), H(7), H(20)), (true, At(10, 7)), "de día");
        Eq(SkinScheduleRules.Current(At(10, 20), H(7), H(20)), (false, At(10, 20)), "empieza la noche");
        Eq(SkinScheduleRules.Current(At(10, 3), H(7), H(20)), (false, At(9, 20)), "la noche cruza la medianoche");
        Eq(SkinScheduleRules.Current(At(10, 2), H(9), H(1)), (false, At(10, 1)), "noche que empieza de madrugada");
        Eq(SkinScheduleRules.Current(At(10, 0, 30), H(9), H(1)), (true, At(9, 9)), "día que cruza la medianoche");
        Eq(SkinScheduleRules.Current(At(10, 5), H(8), H(8)).Day, true, "horas iguales: día");
        Check(SkinScheduleRules.Current(At(10, 12), H(7), H(20)).Since == SkinScheduleRules.Current(At(10, 19, 59), H(7), H(20)).Since, "el tramo no cambia: vale lo elegido a mano");
    }

    static Profile Sched(string id, int days, string from, string to) => new() { Id = id, OnSchedule = true, Days = days, From = from, To = to };

    static void Franjas()
    {
        var work = Sched("t", 31, "09:00", "18:00");
        Check(ProfileRules.InSchedule(work, At(1, 9)), "lunes a la hora de entrada");
        Check(!ProfileRules.InSchedule(work, At(1, 18)), "la hora de fin queda afuera");
        Check(!ProfileRules.InSchedule(work, At(6, 10)), "sábado no");
        var night = Sched("n", 1 << 4, "22:00", "07:00");   // viernes
        Check(ProfileRules.InSchedule(night, At(5, 23)), "viernes a la noche");
        Check(ProfileRules.InSchedule(night, At(6, 6)), "sábado de madrugada sigue la del viernes");
        Check(!ProfileRules.InSchedule(night, At(5, 6)), "viernes de madrugada es la del jueves");
        Check(!ProfileRules.InSchedule(night, At(6, 23)), "sábado a la noche no");
        Check(ProfileRules.InSchedule(Sched("d", 64, "23:00", "02:00"), At(8, 1)), "domingo que termina el lunes");
        Check(ProfileRules.InSchedule(Sched("x", 1, "08:00", "08:00"), At(1, 3)), "horas iguales: todo el día");
        Check(!ProfileRules.InSchedule(new Profile { Id = "y", From = "00:00", To = "00:00" }, At(1, 3)), "horario apagado");
        Check(!ProfileRules.InSchedule(Sched("z", 0, "00:00", "00:00"), At(1, 3)), "sin días");
    }

    static void Prioridad()
    {
        var list = new List<Profile>
        {
            new() { Id = "juego", OnGame = true }, Sched("trabajo", 127, "09:00", "18:00"), new() { Id = "noche" },
        };
        var none = new HashSet<string>();
        var noon = At(1, 12);
        Eq(ProfileRules.Decide(list, "", false, At(1, 20), none), "", "nada que active");
        Eq(ProfileRules.Decide(list, "", false, noon, none), "trabajo", "por horario");
        Eq(ProfileRules.Decide(list, "", true, noon, none), "juego", "el juego gana al horario");
        Eq(ProfileRules.Decide(list, "noche", true, noon, none), "noche", "a mano gana a todo");
        Eq(ProfileRules.Decide(list, "borrado", false, noon, none), "trabajo", "un elegido que ya no existe no cuenta");
        Eq(ProfileRules.Decide(list, "", true, noon, new HashSet<string> { "juego" }), "trabajo", "apagado el de juego, queda el del horario");
        Eq(ProfileRules.Decide(list, "", false, noon, new HashSet<string> { "trabajo" }), "", "apagado el del horario no vuelve solo");
        Check(ProfileRules.Triggered(list[0], true, noon) && !ProfileRules.Triggered(list[0], false, noon), "disparador de juego");
        Check(ProfileRules.NeedsGameDetection(list) && !ProfileRules.NeedsGameDetection(ProfileRules.Factory()), "de fábrica no se mira si hay juegos");
    }

    static Dictionary<string, string> Now(string theme = "Claro", string accent = "Azul", string animate = "", string w0 = "true", string w1 = "false", string fps = "false", string alerts = "true", string? power = "plan:a")
    {
        var d = new Dictionary<string, string> { ["theme"] = theme, ["accent"] = accent, ["animate"] = animate, ["widgets:0"] = w0, ["widgets:1"] = w1, ["fps"] = fps, ["alerts"] = alerts };
        if (power is not null) d["power"] = power;
        return d;
    }

    static string Apply(IEnumerable<(string Key, string Value)> changes) => string.Join(";", changes.Select(c => $"{c.Key}={c.Value}"));

    static void Restauracion()
    {
        var p = new Profile { Id = "u1", Theme = "DJ Neón", Animate = false, Widgets = false, Fps = true, Alerts = true, Power = "alto" };
        var plan = ProfileRules.Plan(p, Now(), 2, "plan:b");
        Eq(string.Join(",", plan.Select(e => e.Key)), "theme,animate,widgets:0,fps,power", "se anota solo lo que cambia");
        var after = Now("DJ Neón", animate: "false", w0: "false", fps: "true", power: "plan:b");
        Eq(Apply(ProfileRules.Restore(plan, after)), "theme=Claro;animate=;widgets:0=true;fps=false;power=plan:a", "vuelve todo lo anterior");
        var touched = Now("Grafito", animate: "false", w0: "true", w1: "true", fps: "true", power: "plan:c");
        Eq(Apply(ProfileRules.Restore(plan, touched)), "animate=;fps=false", "lo que cambió el usuario queda");
        Eq(Apply(ProfileRules.Restore(plan, new Dictionary<string, string>())), "", "lo que no se puede leer no se toca");
        // cierre inesperado: lo guardado se escribió antes de aplicar; si no se llegó a aplicar, no se restaura nada
        Eq(Apply(ProfileRules.Restore(plan, Now())), "", "cortado antes de aplicar");
        Eq(Apply(ProfileRules.Restore(plan, Now("DJ Neón"))), "theme=Claro", "cortado a la mitad: vuelve solo lo aplicado");

        Eq(ProfileRules.Plan(new Profile { Id = "u2" }, Now(), 2, "").Count, 0, "todo en «no cambiar»");
        Eq(ProfileRules.Plan(new Profile { Id = "u2", Widgets = true }, Now(w0: "false", w1: "true"), 2, "").Count, 0, "mostrar: ya hay widgets a la vista");
        Eq(ProfileRules.Plan(new Profile { Id = "u2", Widgets = true }, Now(w0: "false"), 2, "").Count, 2, "mostrar: todos");
        Eq(ProfileRules.Plan(p, Now(power: null), 2, "plan:b").Any(e => e.Key == "power"), false, "sin leer la energía (modo juego u otro) no se toca");
        // ocultar dos y mostrar uno a mano: el otro igual vuelve
        var both = ProfileRules.Plan(new Profile { Id = "u2", Widgets = false }, Now(w1: "true"), 2, "");
        Eq(Apply(ProfileRules.Restore(both, Now(w0: "true", w1: "false"))), "widgets:1=true", "un widget mostrado a mano no deja ocultos a los demás");
        ProfileRules.WidgetRemoved(both, 0);
        Eq(string.Join(",", both.Select(e => e.Key)), "widgets:0", "al quitar un widget se corren los siguientes");
    }

    static void Energia()
    {
        string Line(Guid g) => $"GUID: {g}  (x)\n";
        var full = Line(PowerPlanRules.Balanced) + Line(ProfileRules.SaverPlan) + Line(ProfileRules.HighPlan);
        var modern = Line(PowerPlanRules.Balanced);
        Eq(ProfileRules.PowerTarget("ahorro", full), "plan:" + ProfileRules.SaverPlan, "plan de ahorro");
        Eq(ProfileRules.PowerTarget("equilibrado", full), "plan:" + PowerPlanRules.Balanced, "plan equilibrado");
        Eq(ProfileRules.PowerTarget("alto", full), "plan:" + ProfileRules.HighPlan, "plan alto");
        Eq(ProfileRules.PowerTarget("alto", full + Line(ProfileRules.UltimatePlan)), "plan:" + ProfileRules.UltimatePlan, "máximo si está");
        Eq(ProfileRules.PowerTarget("ahorro", modern), "overlay:" + ProfileRules.EfficiencyOverlay, "modo de energía: ahorro");
        Eq(ProfileRules.PowerTarget("equilibrado", modern), "overlay:" + Guid.Empty, "modo de energía: equilibrado");
        Eq(ProfileRules.PowerTarget("alto", modern), "overlay:" + ProfileRules.PerformanceOverlay, "modo de energía: alto");
        Eq(ProfileRules.PowerTarget("alto", ""), "", "sin lista no se cambia");
        Check(ProfileRules.TryPower("overlay:" + Guid.Empty, out var o, out _) && o, "lee un modo");
        Check(ProfileRules.TryPower("plan:" + ProfileRules.HighPlan, out var o2, out var g) && !o2 && g == ProfileRules.HighPlan, "lee un plan");
        Check(!ProfileRules.TryPower("", out _, out _) && !ProfileRules.TryPower("otro:" + Guid.Empty, out _, out _), "rechaza otra cosa");
    }

    static void Lista()
    {
        var def = ProfileRules.Normalize(null);
        Eq(string.Join(",", def.Select(p => p.Name)), "Juego,Trabajo,Noche", "de fábrica");
        Check(def.All(p => !p.OnGame && !p.OnSchedule), "de fábrica, todo a mano");
        var saved = new List<Profile> { new() { Id = "noche", Name = "otro", Power = "xx", From = "99:00", Days = 999 } };
        saved.AddRange(Enumerable.Range(1, 12).Select(i => new Profile { Id = "u" + i, Name = new string('a', 40) }));
        saved.Add(new Profile { Id = "../x", Name = "malo" });
        var n = ProfileRules.Normalize(saved);
        Eq(n.Count, 3 + ProfileRules.MaxUser, "hasta 8 propios");
        Eq(n[2].Name, "Noche", "el nombre de fábrica no cambia");
        Check(n[2].Power == "" && n[2].From == "09:00" && n[2].Days <= 127, "valores inválidos");
        Eq(n[3].Name.Length, ProfileRules.MaxName, "nombre recortado");
        Check(!ProfileRules.CanAdd(n) && ProfileRules.CanAdd(def), "tope");
        Eq(ProfileRules.NewId(new[] { new Profile { Id = "u1" }, new Profile { Id = "u3" } }), "u2", "identificador libre");
        var factory = ProfileRules.Factory()[0];
        var edited = factory.Copy(); edited.Fps = false;
        Eq(factory.Fps, true, "la copia no toca el original");
    }

    static void Importacion()
    {
        SkinRules.ThemeExists = n => n is "Claro" or "Medianoche" or "DJ Neón";
        var origen = new AppSettings
        {
            FavoriteSkins = new() { "DJ Neón", "No existe" }, SkinSchedule = true, SkinDay = "Claro", SkinDayAt = "06:30", SkinNight = "DJ Neón", SkinNightAt = "21:00",
            ActiveProfile = "juego", ProfileBackup = new() { new() { Key = "fps", Before = "false", After = "true" } },
            Profiles = new() { new() { Id = "juego", Name = "Juego", Power = "alto", OnGame = true, OnSchedule = true, Theme = "DJ Neón" }, new() { Id = "u1", Name = "Cine", Fps = false, Power = "ahorro", OnSchedule = true } },
        };
        var json = PreferencesPortability.ToJson(origen);
        Check(!json.Contains("ProfileBackup") && !json.Contains("ActiveProfile"), "lo puesto ahora no viaja");
        Check(!json.Contains("\"alto\"") && !json.Contains("\"ahorro\"") && !json.Contains("\"OnGame\": true") && !json.Contains("\"OnSchedule\": true"), "ni energía ni disparadores");

        var (values, _) = PreferencesPortability.Parse(Encoding.UTF8.GetBytes(json));
        Eq(string.Join(",", (List<string>)values["FavoriteSkins"]!), "DJ Neón", "favoritas: solo las que existen");
        Eq((string)values["SkinDayAt"]!, "06:30", "hora");
        var target = new AppSettings { Profiles = new() { new() { Id = "juego", Name = "Juego", Power = "equilibrado", OnGame = false } } };
        PreferencesPortability.Apply(target, new PreferencesPackage { Values = values });
        var game = target.Profiles.First(p => p.Id == "juego");
        Check(game.Theme == "DJ Neón" && game.Power == "equilibrado" && !game.OnGame && !game.OnSchedule, "perfil de fábrica: lo del archivo, con energía y disparadores de acá");
        var cine = target.Profiles.First(p => p.Id == "u1");
        Check(cine.Name == "Cine" && cine.Fps == false && cine.Power == "" && !cine.OnSchedule, "perfil nuevo: sin energía ni disparadores");

        var hostile = """{"SkinDay":"No existe","SkinDayAt":"25:00","SkinNight":"C:\\x","Profiles":[{"Id":"u1","Name":"X","Power":"alto","OnGame":true,"Theme":"nada","Exe":"a"}],"FavoriteSkins":["otra"],"ActiveProfile":"juego","ProfileBackup":[]}""";
        var (h, ignored) = PreferencesPortability.Parse(Encoding.UTF8.GetBytes(hostile));
        Check(!h.ContainsKey("SkinDay") && !h.ContainsKey("SkinDayAt") && !h.ContainsKey("SkinNight") && !h.ContainsKey("ActiveProfile") && !h.ContainsKey("ProfileBackup"), "valores inválidos o que no viajan");
        var x = ((List<Profile>)h["Profiles"]!)[0];
        Check(x.Power == "" && !x.OnGame && x.Theme == "" && ignored >= 5, $"perfil ajeno sin energía ni disparadores ({ignored})");

        // otro perfil propio con el mismo identificador no hereda los disparadores
        var merged = ProfileRules.Merge(new[] { new Profile { Id = "u1", Name = "Mío", OnGame = true, Power = "alto" } }, new[] { new Profile { Id = "u1", Name = "Ajeno" } });
        Check(merged.First(p => p.Name == "Mío") is { Id: "u1", OnGame: true, Power: "alto" }, "el propio de este equipo queda como estaba");
        Check(merged.First(p => p.Name == "Ajeno") is { Id: not "u1", OnGame: false, Power: "" }, "mismo identificador, otro nombre: es otro perfil");
        var mine = Enumerable.Range(1, ProfileRules.MaxUser).Select(i => new Profile { Id = "u" + i, Name = "P" + i }).ToList();
        var full = ProfileRules.Merge(mine, new[] { new Profile { Id = "u1", Name = "Otro" } });
        Check(mine.All(m => full.Any(p => p.Name == m.Name)) && full.All(p => p.Name != "Otro"), "sin lugar, los de este equipo no se pierden");
        // volver a la copia anterior: quedan los de la copia, con lo que ya tenían acá
        var back = ProfileRules.Merge(merged, new[] { new Profile { Id = "u1", Name = "Mío" } }, exact: true).Where(p => !ProfileRules.IsFactory(p.Id)).ToList();
        Check(back.Count == 1 && back[0] is { Name: "Mío", OnGame: true, Power: "alto" }, "copia anterior exacta");
    }
}
