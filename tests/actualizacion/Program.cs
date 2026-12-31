using System.Text.Json;
using System.Text.Json.Nodes;
using Specs.Core;

static class P
{
    static int total, fails;
    static void Check(bool ok, string what) { total++; if (!ok) fails++; Console.WriteLine($"{(ok ? "OK  " : "FAIL")} {what}"); }
    static void Eq<T>(T got, T want, string what) => Check(EqualityComparer<T>.Default.Equals(got, want), $"{what}: {got}" + (EqualityComparer<T>.Default.Equals(got, want) ? "" : $" (esperado {want})"));

    const string Base = "https://github.com/DjSonic01/SPECS-OPTIMUS/releases/download/";
    static readonly string Hash = new string('a', 32) + new string('1', 32);

    /// <summary>Respuesta de /releases/latest con la forma que entrega GitHub.</summary>
    const string Real = """
    {
      "url": "https://api.github.com/repos/DjSonic01/SPECS-OPTIMUS/releases/1",
      "html_url": "https://github.com/DjSonic01/SPECS-OPTIMUS/releases/tag/v3.3.0",
      "id": 1, "node_id": "RE_x", "tag_name": "v3.3.0", "target_commitish": "main", "name": "SPECS OPTIMUS 3.3",
      "draft": false, "immutable": false, "prerelease": false,
      "created_at": "2027-01-10T10:00:00Z", "published_at": "2027-01-10T10:05:00Z",
      "author": { "login": "DjSonic01", "id": 2, "type": "User" },
      "assets": [
        { "url": "https://api.github.com/repos/DjSonic01/SPECS-OPTIMUS/releases/assets/3", "id": 3, "name": "SPECS-OPTIMUS-3.3-codigo.zip",
          "content_type": "application/zip", "state": "uploaded", "size": 2000000,
          "digest": "sha256:0000000000000000000000000000000000000000000000000000000000000000",
          "browser_download_url": "https://github.com/DjSonic01/SPECS-OPTIMUS/releases/download/v3.3.0/SPECS-OPTIMUS-3.3-codigo.zip" },
        { "url": "https://api.github.com/repos/DjSonic01/SPECS-OPTIMUS/releases/assets/4", "id": 4, "name": "SPECS-OPTIMUS-3.3-Instalador.exe",
          "label": "", "content_type": "application/x-msdownload", "state": "uploaded", "size": 73400320,
          "digest": "sha256:AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA11111111111111111111111111111111", "download_count": 7,
          "browser_download_url": "https://github.com/DjSonic01/SPECS-OPTIMUS/releases/download/v3.3.0/SPECS-OPTIMUS-3.3-Instalador.exe" }
      ],
      "tarball_url": "https://api.github.com/repos/DjSonic01/SPECS-OPTIMUS/tarball/v3.3.0",
      "body": "## Español\r\n- Actualización desde el programa\r\n\r\n## English\r\n- Updates from inside the app\r\n\r\n## Português\r\n- Atualização pelo programa\r\n"
    }
    """;

    static JsonObject Json(Action<JsonObject>? change = null, Action<JsonObject>? asset = null)
    {
        var o = JsonNode.Parse(Real)!.AsObject();
        change?.Invoke(o);
        if (asset is not null) asset(o["assets"]![1]!.AsObject());
        return o;
    }
    static UpdateInfo? Parse(Action<JsonObject>? change = null, Action<JsonObject>? asset = null) => UpdateRules.Parse(Json(change, asset).ToJsonString());

    /// <summary>Hay versión nueva pero no se instala desde el programa.</summary>
    static void NoInstall(string what, Action<JsonObject> asset)
    {
        var i = Parse(asset: asset);
        Check(i is not null && i.Version == new Version(3, 3, 0) && i.AssetUrl == "" && i.Sha256 == "" && i.Size == 0, $"sin instalación: {what}");
    }
    static void Throws(string json, string what)
    {
        try { UpdateRules.Parse(json); Check(false, what); }
        catch (FormatException) { Check(true, what); }
        catch (Exception ex) { Check(false, $"{what}: {ex.GetType().Name}"); }
    }

    static int Main()
    {
        Releases(); Versions(); Notes(); When();
        Notices(); Gates(); Automatic(); Paths(); Translations();
        Console.WriteLine($"\n{total - fails}/{total} pruebas OK");
        return fails == 0 ? 0 : 1;
    }

    static void Automatic()
    {
        var v = new Version(3, 3, 0);
        Eq(UpdateRules.Effective(UpdateMode.Auto, true, v, ""), UpdateMode.Auto, "automático con permisos");
        Eq(UpdateRules.Effective(UpdateMode.Auto, false, v, ""), UpdateMode.Download, "automático sin permisos: descarga y pregunta");
        Eq(UpdateRules.Effective(UpdateMode.Auto, true, v, "3.3.0"), UpdateMode.Notify, "versión que ya falló: solo avisa");
        Eq(UpdateRules.Effective(UpdateMode.Auto, false, v, "3.3"), UpdateMode.Notify, "falló y sin permisos: solo avisa");
        Eq(UpdateRules.Effective(UpdateMode.Auto, true, new Version(3, 4), "3.3.0"), UpdateMode.Auto, "la siguiente se intenta");
        Eq(UpdateRules.Effective(UpdateMode.Auto, true, v, "basura"), UpdateMode.Auto, "dato ilegible");
        Eq(UpdateRules.Effective(UpdateMode.Download, false, v, "3.3.0"), UpdateMode.Download, "los otros modos no cambian");
        Eq(UpdateRules.Effective(UpdateMode.Off, true, v, ""), UpdateMode.Off, "apagado sigue apagado");

        var free = new GateState { Idle = TimeSpan.FromHours(1), ConditionalPlan = true };
        Eq(UpdateRules.Gate(free, true), UpdateRules.GateCondition, "apagado por condiciones frena al automático");
        Eq(UpdateRules.Gate(free, false), null, "y no al manual");
        Eq(UpdateRules.Gate(free with { ConditionalPlan = false, NextPlan = TimeSpan.FromMinutes(-2) }, false), UpdateRules.GatePlan, "aviso que ya tendría que estar abierto");
    }

    static void Paths()
    {
        Eq(UpdateRules.TagPage(new Version(3, 2, 0)), "https://github.com/DjSonic01/SPECS-OPTIMUS/releases/tag/v3.2.0", "página de la etiqueta de tres números");
        Eq(UpdateRules.TagPage(UpdateRules.Parse("""{"tag_name":"v3.2.0"}""")!.Version), "https://github.com/DjSonic01/SPECS-OPTIMUS/releases/tag/v3.2.0", "ida y vuelta");
        Eq(UpdateRules.PlainPath(@"\\?\C:\ProgramData\x\a.exe"), @"C:\ProgramData\x\a.exe", "ruta sin prefijo");
        Eq(UpdateRules.PlainPath(@"\\?\UNC\servidor\c\a.exe"), @"\\servidor\c\a.exe", "ruta de red");
        Eq(UpdateRules.PlainPath(@"C:\a.exe"), @"C:\a.exe", "sin prefijo queda igual");
    }

    /// <summary>Los motivos que devuelve Gate se traducen al mostrarlos: tienen que estar en la tabla.</summary>
    static void Translations()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "src/SPECS/Assets/Lang/strings.tsv"))) dir = dir.Parent;
        var keys = File.ReadAllLines(Path.Combine(dir!.FullName, "src/SPECS/Assets/Lang/strings.tsv")).Select(l => l.Split('\t')[0]).ToHashSet();
        foreach (var reason in new[] { UpdateRules.GateSafeMode, UpdateRules.GateWarning, UpdateRules.GatePlan, UpdateRules.GateProcess, UpdateRules.GateAwake, UpdateRules.GateCondition, UpdateRules.GateInUse })
            Check(keys.Contains(reason), $"traducido: {reason}");
    }

    static void Releases()
    {
        var i = UpdateRules.Parse(Real)!;
        Eq(i.Version, new Version(3, 3, 0), "versión");
        Eq(i.Tag, "v3.3.0", "etiqueta");
        Eq(i.Title, "SPECS OPTIMUS 3.3", "título");
        Eq(i.AssetUrl, Base + "v3.3.0/SPECS-OPTIMUS-3.3-Instalador.exe", "instalador (no el zip)");
        Eq(i.Size, 73400320L, "tamaño");
        Eq(i.Sha256, Hash, "huella en minúsculas");
        Eq(i.PageUrl, "https://github.com/DjSonic01/SPECS-OPTIMUS/releases/tag/v3.3.0", "página");

        var cut = UpdateRules.Parse("""{"tag_name":"v3.3"}""")!;
        Check(cut.Version == new Version(3, 3, 0) && cut.AssetUrl == "" && cut.Title == "v3.3" && cut.Notes == "", "respuesta recortada: hay versión, sin instalación");
        Eq(cut.PageUrl, "https://github.com/DjSonic01/SPECS-OPTIMUS/releases", "página por defecto");
        Check(Parse(o => o["assets"] = "nada")!.AssetUrl == "", "recursos que no son una lista");
        Check(Parse(o => o["assets"] = new JsonArray(1, "x", null))!.AssetUrl == "", "recursos que no son objetos");
        Eq(Parse(o => o["html_url"] = "https://ejemplo.com/x")!.PageUrl, "https://github.com/DjSonic01/SPECS-OPTIMUS/releases", "página ajena: no se usa");

        NoInstall("URL de otro repositorio", a => a["browser_download_url"] = "https://github.com/otro/SPECS-OPTIMUS/releases/download/v3.3.0/SPECS-OPTIMUS-3.3-Instalador.exe");
        NoInstall("http", a => a["browser_download_url"] = "http://github.com/DjSonic01/SPECS-OPTIMUS/releases/download/v3.3.0/SPECS-OPTIMUS-3.3-Instalador.exe");
        NoInstall("dominio parecido", a => a["browser_download_url"] = "https://github.com.ejemplo.net/DjSonic01/SPECS-OPTIMUS/releases/download/v3.3.0/SPECS-OPTIMUS-3.3-Instalador.exe");
        NoInstall("usuario en la URL", a => a["browser_download_url"] = "https://github.com@ejemplo.net/DjSonic01/SPECS-OPTIMUS/releases/download/v3.3.0/SPECS-OPTIMUS-3.3-Instalador.exe");
        NoInstall("puntos para salir del repositorio", a => a["browser_download_url"] = Base + "../../../../otro/repo/releases/download/v1/SPECS-OPTIMUS-3.3-Instalador.exe");
        NoInstall("puntos escapados", a => a["browser_download_url"] = Base + "%2e%2e/%2e%2e/SPECS-OPTIMUS-3.3-Instalador.exe");
        NoInstall("la URL termina en otro archivo", a => a["browser_download_url"] = Base + "v3.3.0/otro.exe");
        NoInstall("URL con consulta", a => a["browser_download_url"] = Base + "v3.3.0/SPECS-OPTIMUS-3.3-Instalador.exe?x=1");
        NoInstall("sin URL", a => a.Remove("browser_download_url"));
        NoInstall("sin huella", a => a.Remove("digest"));
        NoInstall("huella nula", a => a["digest"] = null);
        NoInstall("huella corta", a => a["digest"] = "sha256:abc");
        NoInstall("huella con letras ajenas", a => a["digest"] = "sha256:" + new string('g', 64));
        NoInstall("otro algoritmo", a => a["digest"] = "md5:" + Hash);
        NoInstall("huella con salto final", a => a["digest"] = "sha256:" + Hash + "\n");
        NoInstall("tamaño absurdo", a => a["size"] = 5_000_000_000L);
        NoInstall("tamaño mínimo", a => a["size"] = 1000);
        NoInstall("tamaño negativo", a => a["size"] = -1);
        NoInstall("tamaño con decimales", a => a["size"] = 2000000.5);
        NoInstall("tamaño como texto", a => a["size"] = "2000000");
        NoInstall("nombre raro", a => a["name"] = "SPECS-OPTIMUS-3.3-Instalador.exe.bat");
        NoInstall("nombre con ruta", a => a["name"] = "..\\SPECS-OPTIMUS-3.3-Instalador.exe");

        Check(Parse(o => o["draft"] = true) is null, "borrador");
        Check(Parse(o => o["prerelease"] = true) is null, "versión preliminar");
        foreach (var tag in new[] { "ultima", "v3.3-beta", "", "3.3.0.0.1", "v99999999999.0", "3,3", "v3.3\n" })
            Throws(Json(o => o["tag_name"] = tag).ToJsonString(), $"etiqueta rara «{tag.Trim()}»");
        Throws("<html>portal del hotel</html>", "no es JSON");
        Throws("[]", "no es un objeto");
        Throws("{}", "sin etiqueta");
        Eq(Parse(o => o["tag_name"] = "4")!.Version, new Version(4, 0, 0), "etiqueta de un número");
        Eq(Parse(o => o["name"] = "a\u202eb\u0007c")!.Title, "abc", "título sin caracteres de control");

        // La base de descarga distinta solo la usan las pruebas.
        var local = Json(asset: a => a["browser_download_url"] = "http://127.0.0.1:8000/DjSonic01/SPECS-OPTIMUS/releases/download/v3.3.0/SPECS-OPTIMUS-3.3-Instalador.exe").ToJsonString();
        Eq(UpdateRules.Parse(local)!.AssetUrl, "", "127.0.0.1 no vale en una consulta normal");
        Check(UpdateRules.Parse(local, "http://127.0.0.1:8000/DjSonic01/SPECS-OPTIMUS/releases/download/")!.AssetUrl.StartsWith("http://127.0.0.1:8000/"), "con la base de pruebas sí");
    }

    static void Versions()
    {
        var cur = new Version(3, 2, 0, 0);
        Check(UpdateRules.IsNewer(cur, new Version(3, 3)), "3.3 es nueva");
        Check(UpdateRules.IsNewer(cur, new Version(3, 2, 1)), "3.2.1 es nueva");
        Check(!UpdateRules.IsNewer(cur, new Version(3, 2)), "3.2 es la misma");
        Check(!UpdateRules.IsNewer(cur, new Version(3, 2, 0)), "3.2.0 es la misma");
        Check(!UpdateRules.IsNewer(cur, new Version(3, 1, 9)), "anterior: no se ofrece");
    }

    static void Notes()
    {
        var body = UpdateRules.Parse(Real)!.Notes;
        Eq(UpdateRules.NotesFor(body, "es"), "• Actualización desde el programa", "notas en español");
        Eq(UpdateRules.NotesFor(body, "en"), "• Updates from inside the app", "notas en inglés");
        Eq(UpdateRules.NotesFor(body, "pt"), "• Atualização pelo programa", "notas en portugués");
        Eq(UpdateRules.NotesFor("## English\n- one", "pt"), "• one", "sin el idioma: inglés");
        Eq(UpdateRules.NotesFor("Arreglos varios", "en"), "Arreglos varios", "sin secciones: todo");
        Eq(UpdateRules.NotesFor("## Español\n### Nuevo\n* **Uno** y `dos`\n+ [tres](https://x.y) ![i](http://z)\n> cita\n```\ncodigo\n```", "es"),
            "Nuevo\n• Uno y dos\n• tres i\ncita\ncodigo", "sin marcas");
        Eq(UpdateRules.NotesFor("a<!-- oculto -->b\n\n\n\n\nc", "es"), "ab\n\nc", "comentarios y líneas vacías");
        Eq(UpdateRules.NotesFor("x\u202ey\u0000z", "es"), "xyz", "caracteres de control");
        Eq(UpdateRules.NotesFor("", "es"), "", "vacío");
        Check(UpdateRules.NotesFor(new string('a', 20000), "es").Length == 6000, "recorte a 6000");
        var sw = System.Diagnostics.Stopwatch.StartNew();
        foreach (var bad in new[] { "[", "<!--", "**", "![", "](", "`" })
            UpdateRules.NotesFor(string.Concat(Enumerable.Repeat(bad, 100_000)), "es");
        Check(sw.Elapsed.TotalSeconds < 5, $"texto hostil sin trabarse ({sw.Elapsed.TotalSeconds:0.0} s)");
    }

    static void When()
    {
        var now = new DateTime(2026, 12, 28, 12, 0, 0);
        Check(UpdateRules.ShouldCheck(UpdateMode.Notify, default, now, true), "nunca se consultó");
        Check(UpdateRules.ShouldCheck(UpdateMode.Notify, now.AddHours(-1), now, true), "recién consultado y se abre");
        Check(UpdateRules.ShouldCheck(UpdateMode.Notify, now.AddMinutes(-2), now, true), "se abre a los 2 minutos");
        Check(!UpdateRules.ShouldCheck(UpdateMode.Notify, now.AddSeconds(-90), now, true), "reinicio en cadena: no insiste");
        Check(!UpdateRules.ShouldCheck(UpdateMode.Notify, now.AddHours(-5), now, false), "abierto: a las 5 h no");
        Check(UpdateRules.ShouldCheck(UpdateMode.Auto, now.AddHours(-6), now, false), "abierto: a las 6 h sí");
        Check(UpdateRules.ShouldCheck(UpdateMode.Download, now.AddDays(3), now, false), "fecha en el futuro: no cuenta");
        Check(UpdateRules.ShouldCheck(UpdateMode.Download, now.AddMinutes(1), now, true), "reloj corrido al abrir");
        Check(!UpdateRules.ShouldCheck(UpdateMode.Off, default, now, true), "apagado, al abrir");
        Check(!UpdateRules.ShouldCheck(UpdateMode.Off, default, now, false), "apagado, abierto");
        Eq(UpdateRules.FirstCheck, TimeSpan.FromSeconds(8), "primera consulta a los 8 s");
        Eq(UpdateRules.LookEvery, TimeSpan.FromMinutes(30), "el reloj mira cada 30 min");

        var i = UpdateRules.Parse(Real)!;
        Check(UpdateRules.ShouldOffer(i, "", default, now), "se ofrece");
        Check(!UpdateRules.ShouldOffer(i, "3.3.0", default, now), "omitida");
        Check(UpdateRules.ShouldOffer(i, "3.2.5", default, now), "omitida una anterior");
        Check(UpdateRules.ShouldOffer(i, "basura", default, now), "omitida ilegible");
        Check(!UpdateRules.ShouldOffer(i, "", now.AddHours(10), now), "más tarde");
        Check(UpdateRules.ShouldOffer(i, "", now.AddMinutes(-1), now), "pasó el plazo");
        Check(UpdateRules.ShouldOffer(i, "", now.AddDays(30), now), "plazo imposible: no cuenta");

        Eq(UpdateRules.ModeFrom("", true), UpdateMode.Notify, "de fábrica");
        Eq(UpdateRules.ModeFrom(null, false), UpdateMode.Off, "3.1 sin revisar: apagado");
        Eq(UpdateRules.ModeFrom("Auto", false), UpdateMode.Auto, "guardado");
        Eq(UpdateRules.ModeFrom("7", true), UpdateMode.Notify, "valor ajeno");
        Eq(UpdateRules.ModeFrom("cualquiera", true), UpdateMode.Notify, "texto ajeno");
    }

    static void Notices()
    {
        var now = new DateTime(2026, 12, 28, 12, 0, 0);
        var s = new NoticeState { Mode = UpdateMode.Notify, Version = new Version(9, 9, 0), Now = now };
        Eq(UpdateRules.NoticeAction(s), NoticeStep.Window, "solo avisar: ventana");
        Eq(UpdateRules.NoticeAction(s with { Mode = UpdateMode.Download }), NoticeStep.Window, "descargar y preguntar: ventana");
        Eq(UpdateRules.NoticeAction(s with { Mode = UpdateMode.Off }), NoticeStep.None, "no buscar");
        Eq(UpdateRules.NoticeAction(s with { Mode = UpdateMode.Auto }), NoticeStep.None, "automático que instala: no avisa");
        Eq(UpdateRules.NoticeAction(s with { Mode = UpdateMode.Auto, CanInstall = false }), NoticeStep.Window, "automático sin instalador: ventana");
        Eq(UpdateRules.NoticeAction(s with { Mode = UpdateRules.Effective(UpdateMode.Auto, false, s.Version, "") }), NoticeStep.Window, "automático sin administrador: ventana");
        Eq(UpdateRules.NoticeAction(s with { Mode = UpdateRules.Effective(UpdateMode.Auto, true, s.Version, "9.9.0") }), NoticeStep.Window, "automático que ya falló: ventana");
        Eq(UpdateRules.NoticeAction(s with { Skipped = "9.9.0" }), NoticeStep.None, "omitida");
        Eq(UpdateRules.NoticeAction(s with { Skipped = "9.8.0" }), NoticeStep.Window, "omitida una anterior");
        Eq(UpdateRules.NoticeAction(s with { RemindFrom = now.AddHours(3) }), NoticeStep.None, "más tarde");
        Eq(UpdateRules.NoticeAction(s with { RemindFrom = now.AddMinutes(-1) }), NoticeStep.Window, "pasó el «más tarde»");
        Eq(UpdateRules.NoticeAction(s with { RemindFrom = now.AddDays(9) }), NoticeStep.Window, "«más tarde» con el reloj corrido");
        Eq(UpdateRules.NoticeAction(s with { Shown = "9.9.0" }), NoticeStep.None, "dos veces en la misma sesión");
        Eq(UpdateRules.NoticeAction(s with { Shown = "9.8.0" }), NoticeStep.Window, "otra versión en la misma sesión");
        Eq(UpdateRules.NoticeAction(s with { WindowHidden = true }), NoticeStep.Tray, "escondida: junto al reloj");
        Eq(UpdateRules.NoticeAction(s with { FullScreen = true }), NoticeStep.Wait, "pantalla completa: espera");
        Eq(UpdateRules.NoticeAction(s with { FullScreen = true, WindowHidden = true }), NoticeStep.Wait, "pantalla completa y escondida: espera");
        Eq(UpdateRules.NoticeAction(s with { FullScreen = true, Skipped = "9.9.0" }), NoticeStep.None, "omitida no espera");
        // Sin internet al abrir: alcanza con la versión anotada en una consulta anterior.
        Check(Version.TryParse("9.9.0", out var seen) && UpdateRules.IsNewer(new Version(3, 4), seen), "UpdateSeen es más nueva");
        Eq(UpdateRules.NoticeAction(s with { Version = seen! }), NoticeStep.Window, "sin internet con UpdateSeen: avisa");

        Eq(UpdateRules.FirstLines("a\n\nb\nc", 2), "a\nb\n…", "primeras líneas, recortadas");
        Eq(UpdateRules.FirstLines("a\n\nb", 2), "a\nb", "primeras líneas, enteras");
        Eq(UpdateRules.FirstLines("", 3), "", "sin notas");
    }

    static void Gates()
    {
        var free = new GateState { Idle = TimeSpan.FromHours(1) };
        Eq(UpdateRules.Gate(free, false), null, "libre (manual)");
        Eq(UpdateRules.Gate(free, true), null, "libre (automático)");
        Eq(UpdateRules.Gate(free with { Idle = TimeSpan.Zero }, false), null, "en uso no frena al manual");
        Eq(UpdateRules.Gate(free with { KeepAwake = true }, false), null, "mantener despierto no frena al manual");
        Eq(UpdateRules.Gate(free with { NextPlan = TimeSpan.FromMinutes(10) }, false), null, "plan a 10 minutos");

        // Orden: con todo a la vez se informa el primero; al quitarlo, el siguiente.
        var all = new GateState { SafeMode = true, WarningOpen = true, NextPlan = TimeSpan.FromMinutes(9), OtherProcess = true,
            Busy = "Hay un Speed test en curso.", KeepAwake = true, Idle = TimeSpan.FromMinutes(4) };
        Eq(UpdateRules.Gate(all, true), UpdateRules.GateSafeMode, "1. modo seguro");
        all = all with { SafeMode = false }; Eq(UpdateRules.Gate(all, true), UpdateRules.GateWarning, "2. aviso abierto");
        all = all with { WarningOpen = false }; Eq(UpdateRules.Gate(all, true), UpdateRules.GatePlan, "3. plan cercano");
        all = all with { NextPlan = null }; Eq(UpdateRules.Gate(all, true), UpdateRules.GateProcess, "4. otro proceso");
        all = all with { OtherProcess = false }; Eq(UpdateRules.Gate(all, true), "Hay un Speed test en curso.", "5. tarea en curso");
        all = all with { Busy = null }; Eq(UpdateRules.Gate(all, true), UpdateRules.GateAwake, "6. mantener despierto");
        all = all with { KeepAwake = false }; Eq(UpdateRules.Gate(all, true), UpdateRules.GateInUse, "7. equipo en uso");
        Eq(UpdateRules.Gate(all with { Idle = TimeSpan.FromMinutes(5) }, true), null, "cinco minutos sin uso");
    }
}
