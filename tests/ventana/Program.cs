using Specs.Core;

int total = 0, fails = 0;
void Check(bool ok, string what) { total++; if (!ok) fails++; Console.WriteLine($"{(ok ? "OK  " : "FAIL")} {what}"); }
void Eq<T>(T got, T want, string what) => Check(EqualityComparer<T>.Default.Equals(got, want), $"{what}: {got}" + (EqualityComparer<T>.Default.Equals(got, want) ? "" : $" (esperado {want})"));
static string J(IEnumerable<string> list) => string.Join(",", list);

// ---------------- menú: lo guardado ----------------
Eq(J(NavRules.Groups), "GENERAL,HARDWARE,SISTEMA,HERRAMIENTAS", "las cuatro secciones");
Eq(J(NavRules.Clean(null)), "", "sin lista");
Eq(J(NavRules.Clean(new[] { "SISTEMA", "otra", "GENERAL", "SISTEMA", null, "general" })), "GENERAL,SISTEMA", "solo los cuatro nombres, sin repetir");

// ---------------- plegado ----------------
var folded = new List<string> { "HARDWARE" };
Check(NavRules.IsFolded("HARDWARE", folded, folding: true, compact: false), "plegada");
Check(!NavRules.IsFolded("SISTEMA", folded, true, false), "desplegada");
Check(!NavRules.IsFolded("HARDWARE", folded, folding: false, compact: false), "con el plegado apagado, todo a la vista");
Check(!NavRules.IsFolded("HARDWARE", folded, true, compact: true), "menú angosto: todos los íconos");
Eq(J(NavRules.Toggle(folded, "GENERAL")), "GENERAL,HARDWARE", "plegar otra");
Eq(J(NavRules.Toggle(folded, "HARDWARE")), "", "desplegar");
Eq(J(folded), "HARDWARE", "lo recordado no cambia al consultar");
Eq(J(NavRules.Toggle(folded, "cualquiera")), "HARDWARE", "nombre desconocido");

Check(NavRules.Highlight(folded: true, hasSelected: true, hasDot: false), "plegada con la página abierta: resaltada");
Check(NavRules.Highlight(true, false, true), "plegada con el punto: resaltada");
Check(!NavRules.Highlight(true, false, false), "plegada sin nada: igual que las demás");
Check(!NavRules.Highlight(false, true, true), "desplegada: sin resaltar");

// ---------------- flechas ----------------
var seen = new[] { true, true, false, false, true, true };
Eq(NavRules.Step(seen, 1, 1), 4, "abajo salta lo escondido");
Eq(NavRules.Step(seen, 4, -1), 1, "arriba salta lo escondido");
Eq(NavRules.Step(seen, 0, -1), 0, "arriba en el primero");
Eq(NavRules.Step(seen, 5, 1), 5, "abajo en el último");
Eq(NavRules.Step(seen, 3, 1), 4, "desde una opción escondida (página abierta) hacia abajo");
Eq(NavRules.Step(seen, 3, -1), 1, "desde una opción escondida hacia arriba");
Eq(NavRules.Step(seen, 0, 999), 5, "Fin");
Eq(NavRules.Step(seen, 5, -999), 0, "Inicio");
Eq(NavRules.Step(new[] { true, false }, 0, 1), 0, "sin otra a la vista se queda");
Eq(NavRules.Step(seen, 2, 0), 2, "sin moverse");

// ---------------- bienvenida ----------------
Check(WelcomeRules.ShouldShow(isNew: true, done: false, hidden: false, safeMode: false, updated: false), "instalación nueva");
Check(!WelcomeRules.ShouldShow(false, false, false, false, false), "ya había preferencias");
Check(!WelcomeRules.ShouldShow(true, true, false, false, false), "ya se vio");
Check(!WelcomeRules.ShouldShow(true, false, true, false, false), "arranque escondido");
Check(!WelcomeRules.ShouldShow(true, false, false, true, false), "modo seguro");
Check(!WelcomeRules.ShouldShow(true, false, false, false, true), "después de actualizar");
Eq(WelcomeRules.Step(0, -1), 0, "antes del primero");
Eq(WelcomeRules.Step(0, 1), 1, "siguiente");
Eq(WelcomeRules.Step(2, 1), 2, "después del último");
Eq(WelcomeRules.Looks.Length, 8, "ocho apariencias");
Eq(WelcomeRules.Looks.Distinct().Count(), 8, "sin repetir");
Check(WelcomeRules.Looks[0] == "Medianoche" && WelcomeRules.Looks[1] == "Claro", "los dos temas primero");

// cada apariencia ofrecida existe en el programa
static string Source(string file)
{
    foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        for (var d = new DirectoryInfo(start); d is not null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "src", "SPECS", file))) return File.ReadAllText(Path.Combine(d.FullName, "src", "SPECS", file));
    throw new FileNotFoundException(file);
}
var themes = Source("Services/ThemeService.cs");
foreach (var look in WelcomeRules.Looks) Check(themes.Contains($"new(\"{look}\","), $"existe: {look}");

var none = new WelcomeRules.Alerts(false, true, true, true, true);
Check(!none.Temperature && !none.DiskHealth && !none.LowSpace, "con las alertas apagadas se ven apagadas");
var one = none.WithDiskHealth(true);
Check(one is { Enabled: true, DiskHealth: true, Temperature: false, LowSpace: false }, "encender una no enciende las demás");
var all = new WelcomeRules.Alerts(true, true, true, true, true);
Check(all.WithTemperature(false) is { Temperature: false, Cpu: false, Gpu: false, DiskHealth: true, LowSpace: true }, "apagar temperatura");
Check(none.WithLowSpace(false) == none, "apagar lo apagado no cambia nada");
Check(all.WithTemperature(false).WithTemperature(true) == all, "volver a encender");

Eq(WelcomeRules.Notify(UpdateMode.Auto, true), UpdateMode.Auto, "respeta el modo elegido");
Eq(WelcomeRules.Notify(UpdateMode.Off, true), UpdateMode.Notify, "encender: solo avisar");
Eq(WelcomeRules.Notify(UpdateMode.Download, false), UpdateMode.Off, "apagar: no buscar");

Console.WriteLine($"\n{total - fails}/{total} pruebas OK");
return fails == 0 ? 0 : 1;
