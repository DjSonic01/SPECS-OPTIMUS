using Specs.Core;
using Specs.Services;

// Contraseña opcional del apagado programado.
static partial class P
{
    static void Clave()
    {
        var utc = new DateTime(2026, 12, 26, 12, 0, 0, DateTimeKind.Utc);

        Eq(PowerLockRules.CheckNew("abc", "abc"), "La contraseña tiene que tener al menos 4 caracteres.", "clave: 3 caracteres no alcanzan");
        Eq(PowerLockRules.CheckNew("abcd", "abcd"), null, "clave: 4 caracteres sirven");
        Eq(PowerLockRules.CheckNew("abcd", "abce"), "Las dos contraseñas no coinciden.", "clave: distintas");
        Eq(PowerLockRules.CheckNew(new string('a', 129), new string('a', 129)), "La contraseña es demasiado larga.", "clave: tope de largo");

        var d = PowerLockRules.Create("secreta-1234");
        Eq(d.Iterations, 600_000, "clave: 600.000 vueltas");
        Eq(Convert.FromBase64String(d.Salt).Length, 16, "clave: sal de 16 bytes");
        Check(Convert.FromBase64String(d.Hash).SequenceEqual(System.Security.Cryptography.Rfc2898DeriveBytes.Pbkdf2(
            "secreta-1234", Convert.FromBase64String(d.Salt), 600_000, System.Security.Cryptography.HashAlgorithmName.SHA256, 32)), "clave: PBKDF2-SHA256");
        Check(PowerLockRules.Matches(d, "secreta-1234"), "clave: la correcta entra");
        Check(!PowerLockRules.Matches(d, "Secreta-1234") && !PowerLockRules.Matches(d, ""), "clave: otra o vacía no entran");
        Check(PowerLockRules.Create("secreta-1234").Hash != d.Hash, "clave: sal nueva cada vez");
        Check(!System.Text.Json.JsonSerializer.Serialize(d).Contains("secreta"), "clave: los datos no contienen la contraseña");
        Check(!PowerLockRules.IsValid(null) && !PowerLockRules.IsValid(new()), "clave: sin datos no vale");
        Check(!PowerLockRules.IsValid(new() { Iterations = 1, Salt = d.Salt, Hash = d.Hash }), "clave: menos vueltas es un archivo retocado");
        Check(!PowerLockRules.IsValid(new() { Iterations = d.Iterations, Salt = "no es base64", Hash = d.Hash }), "clave: sal rota");

        foreach (var (n, s) in new[] { (0, 0), (4, 0), (5, 30), (6, 60), (7, 300), (50, 300) })
            Eq(PowerLockRules.Wait(n), TimeSpan.FromSeconds(s), $"clave: espera tras {n} errores");
        var e = new PowerLockData();
        for (int i = 0; i < 4; i++) PowerLockRules.Fail(e, utc);
        Eq(PowerLockRules.Remaining(e, utc), TimeSpan.Zero, "clave: cuatro errores no bloquean");
        PowerLockRules.Fail(e, utc);
        Eq(PowerLockRules.Remaining(e, utc), TimeSpan.FromSeconds(30), "clave: el quinto bloquea");
        Eq(PowerLockRules.Remaining(e, utc.AddSeconds(31)), TimeSpan.Zero, "clave: la espera termina");
        Eq(PowerLockRules.Remaining(e, utc.AddDays(-3)), TimeSpan.FromSeconds(30), "clave: atrasar el reloj no la alarga");
        PowerLockRules.Succeed(e);
        Check(e.Failures == 0 && e.BlockedUntil is null, "clave: al acertar se reinicia la cuenta");

        var g = new PowerLockData();
        PowerLockRules.GivePass(g, PowerAction.SafeMode, utc);
        Check(!PowerLockRules.TakePass(g, PowerAction.Firmware, utc), "pase: no sirve para otra acción");
        Check(PowerLockRules.TakePass(g, PowerAction.SafeMode, utc.AddSeconds(30)), "pase: sirve para la suya");
        Check(!PowerLockRules.TakePass(g, PowerAction.SafeMode, utc.AddSeconds(31)), "pase: una sola vez");
        PowerLockRules.GivePass(g, PowerAction.SafeMode, utc);
        Check(!PowerLockRules.TakePass(g, PowerAction.SafeMode, utc.AddMinutes(3)), "pase: vence");
        Check(!PowerLockRules.TakePass(g, PowerAction.SafeMode, utc.AddDays(-1)), "pase: atrasar el reloj no lo revive");

        Eq(PowerLockRules.Gate(false, false, false), PowerLockGate.Allow, "puerta: sin contraseña, todo como siempre");
        Eq(PowerLockRules.Gate(true, true, false), PowerLockGate.Allow, "puerta: desbloqueada");
        Eq(PowerLockRules.Gate(true, false, true), PowerLockGate.Ask, "puerta: pide");
        Eq(PowerLockRules.Gate(true, false, false), PowerLockGate.Deny, "puerta: sin pantalla no hace nada");

        // «--energia <id>»: a su hora no es una orden; adelantado sí.
        var now = D(2026, 12, 26, 10, 0);
        var once = At(now.AddMinutes(30)); once.WarnSeconds = 60;
        Check(PowerLockRules.IsEarly(once, now), "adelantado: falta media hora");
        Check(!PowerLockRules.IsEarly(once, now.AddMinutes(29)), "adelantado: a su hora no");
        Check(!PowerLockRules.IsEarly(once, now.AddMinutes(27.5)), "adelantado: la tarea puede llegar apenas antes");
        Check(!PowerLockRules.IsEarly(once, now.AddMinutes(34)), "adelantado: con poco atraso tampoco");
        var week = Weekly(new TimeSpan(10, 0, 30), DayOfWeek.Saturday); week.WarnSeconds = 30;
        Check(!PowerLockRules.IsEarly(week, now), "adelantado: semanal a su hora");
        Check(PowerLockRules.IsEarly(week, now.AddHours(-2)), "adelantado: semanal dos horas antes");
        week.LastRun = now;
        Check(PowerLockRules.IsEarly(week, now.AddSeconds(20)), "adelantado: la vuelta ya cancelada no se repite sin contraseña");

        foreach (var bad in new[] { new[] { "--energia-cancelar", "miclave" }, new[] { "--energia-ahora", "apagar", "miclave" } })
            Check(PowerArgs.Parse(bad)!.Mode == PowerMode.Invalid && !PowerArgs.ForLog(bad).Contains("miclave"), $"la contraseña no es un argumento ni va al registro: {bad[0]}");
        Eq(PowerArgs.ForLog(new[] { "--energia-cancelar" }), "--energia-cancelar", "registro: las órdenes válidas se anotan igual");
        Eq(PowerArgs.Parse(new[] { "--energia-admin", "quitar-clave" })!.Mode, PowerMode.AllowForget, "quitar-clave se reconoce");

        ClaveEnDisco(utc);
    }

    static void ClaveEnDisco(DateTime utc)
    {
        var dir = Directory.CreateTempSubdirectory("specs-clave-").FullName;
        var file = Path.Combine(dir, "energia-clave.json");
        var store = new PowerLockStore(file);

        Eq(store.Read().State, PowerLockState.None, "archivo: sin archivo no hay contraseña");
        Check(!store.Update(_ => true) && !File.Exists(file), "archivo: cambiar sin contraseña no crea nada");
        Check(store.Create(PowerLockRules.Create("abcd1234")), "archivo: se crea");
        Check(!store.Create(PowerLockRules.Create("otra")), "archivo: no pisa una puesta");
        Check(!File.ReadAllText(file).Contains("abcd1234") && !File.Exists(file + ".tmp"), "archivo: sin la contraseña en claro ni restos");
        Eq(store.Read().State, PowerLockState.Set, "archivo: puesta");

        for (int i = 0; i < 4; i++) store.Verify("mal", utc);
        var (r, wait) = store.Verify("mal", utc);
        Check(r == PowerLockCheck.Wrong && wait == TimeSpan.FromSeconds(30), "archivo: el quinto error avisa la espera");
        var other = new PowerLockStore(file); // como al volver a abrir el programa
        Eq(other.Verify("abcd1234", utc.AddSeconds(10)).Result, PowerLockCheck.Blocked, "archivo: la espera sobrevive a cerrar el programa");
        Eq(other.Verify("abcd1234", utc.AddSeconds(31)).Result, PowerLockCheck.Ok, "archivo: después entra");
        Eq(other.Read().Data!.Failures, 0, "archivo: y se reinician los errores");

        foreach (var (what, text) in new[] { ("vacío", ""), ("cortado", "{\"Iterations\":6"), ("null", "null"), ("sin datos", "{}") })
        {
            File.WriteAllText(file, text);
            Check(store.Read().State == PowerLockState.Damaged && store.Verify("abcd1234", utc).Result == PowerLockCheck.Damaged
                  && !store.Create(PowerLockRules.Create("nueva")) && !store.Update(_ => true) && File.ReadAllText(file) == text,
                  $"archivo {what}: vale como contraseña olvidada y no se pisa");
        }
        Check(store.Delete() && store.Read().State == PowerLockState.None, "archivo: «olvidé» lo quita");
        Directory.Delete(dir, true);
    }
}
